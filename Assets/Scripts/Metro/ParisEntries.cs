using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // Station validations are entries, not measured train loads. The importer
    // apportions them to directed links using the city's GTFS timetable.
    internal sealed class ParisEntries
    {
        readonly HashSet<int> holidays=new(),vacation=new();
        readonly byte[][] links;
        readonly int[][] local=new int[MetroNetwork.LineCount][];
        internal int Category{get;private set;}
        internal int[] Pattern(int index)=>local[index];
        internal void Select(DateTime date){
            int day=date.Year*10000+date.Month*100+date.Day;
            Category=holidays.Contains(day)||date.DayOfWeek==DayOfWeek.Sunday?4:
                (date.DayOfWeek==DayOfWeek.Saturday?2:0)+(vacation.Contains(day)?1:0);
        }
        internal ParisEntries(ParisRegion region,ParisRail railway){
            using var f=new BinaryReader(File.OpenRead(Path.Combine(Application.streamingAssetsPath,"Regions","ParisEntries.bin")));
            if(f.ReadInt32()!=0x50454e31||f.ReadInt32()!=region.hubs.Length)throw new InvalidDataException("Paris passenger hub index");
            links=new byte[f.ReadInt32()][];
            int patterns=f.ReadInt32();
            foreach(var group in new[]{holidays,vacation})
                for(int i=f.ReadInt32();i>0;i--)group.Add(f.ReadInt32());
            var index=new Dictionary<(int,int,int),int>();
            for(int k=0;k<links.Length;k++){
                index.Add((f.ReadByte(),f.ReadUInt16(),f.ReadUInt16()),k);
                links[k]=f.ReadBytes(240);
            }
            int seen=0;
            for(int r=0;r<railway.routes.Length;r++)foreach(var run in railway.routes[r].runs){
                if(f.ReadByte()!=r||f.ReadByte()!=2*(run.indices.Length-1))throw new InvalidDataException("Paris passenger route index");
                var map=local[run.line]=new int[2*(run.indices.Length-1)];
                for(int i=0;i<map.Length;i++)map[i]=f.ReadUInt16();
                seen++;
            }
            if(seen!=patterns||f.BaseStream.Position!=f.BaseStream.Length)throw new InvalidDataException("Paris passenger patterns");
            foreach(var train in region.trains){
                if(train.line>=railway.routes.Length)continue;
                var calls=train.calls;
                for(int j=0;j+1<calls.Length;j++)
                    calls[j].demand=index[(train.line,calls[j].hub,calls[j+1].hub)];
            }
        }
        internal (int riding,int boarding) Estimate(int link,float minute,int capacity){
            // Interpolate adjacent hour centres, keeping the service-night gap.
            float time=Repeat(minute,1440)/60;
            int h=(int)time,offset=Category*48;
            var data=links[link];
            int a=offset+h*2,b=offset+((h+(time-h<.5f?23:1))%24)*2;
            float mix=Abs(time-h-.5f);
            int load=RoundToInt(capacity*Lerp(data[a],data[b],mix)/255f);
            int board=RoundToInt(capacity*Lerp(data[a+1],data[b+1],mix)/255f);
            return (load,Min(load,board));
        }
    }

    internal sealed partial class ParisRegion
    {
        internal readonly ParisEntries entries;
        // Existing contracts and reservations have priority. Only fill the gap
        // between observed demand and residents already riding. Fans are extra.
        void RegionalEntries(){
            if(sim.mobility==null)return;
            entries.Select(sim.mobility.date);
            foreach(var t in trains){
                if(t.line>=eventCodes.Length)continue;
                int prior=0;
                for(int j=0;j<t.calls.Length;j++){
                    ref var call=ref t.calls[j];
                    int add=0,boarding=0;
                    if(j+1<t.calls.Length){
                        var target=entries.Estimate(call.demand,call.dep/60f,t.Capacity-call.unavailable);
                        int booked=call.load-call.visitors;
                        add=Clamp(target.riding-booked,0,t.Capacity-call.unavailable-call.load);
                        boarding=Clamp(target.boarding-call.board,Max(0,add-prior),add);
                    }
                    call.load+=add;
                    call.board+=boarding;
                    call.exit+=prior+boarding-add;
                    lines[t.line].boardings+=boarding;
                    hubs[call.hub].boardings+=boarding;
                    prior=add;
                }
            }
        }
    }

    internal sealed partial class Passengers
    {
        struct EntryFlow
        {
            internal int aboard,board,exit,cumulative;
        }
        readonly EntryFlow[][] regular=new EntryFlow[MetroNetwork.LineCount][];
        readonly bool[] taken=new bool[162];
        // Anonymous riders have no person record. Distribute across the three
        // cars in a stable order, leaving all ticket holders in their own seats.
        internal void EntrySeats(int network,int vehicle,List<Ticket> tickets,List<int> output){
            output.Clear();
            if(sim.mobility==null||network<M+MetroNetwork.Editable||network>=S)return;
            var table=lines[network];
            int n=table.load[vehicle]-tickets.Count;
            if(n<=0||table.seats>taken.Length)return;
            Array.Clear(taken,0,table.seats);
            foreach(var t in tickets)if((uint)t.seat<table.seats)taken[t.seat]=true;
            // 67 is coprime to both 54 and 162.
            for(int k=0;k<table.seats&&output.Count<n;k++){
                int seat=(67*k+vehicle*11+network*7)%table.seats;
                if(!taken[seat])output.Add(seat);
            }
        }
        internal static int EntryLook(int network,int vehicle,int seat)=>
            1+(int)(Geo.Hash((uint)(network*65536+vehicle*256+seat))%10000000);
        void PlanEntries(){
            if(sim.mobility==null||sim.Region==null)return;
            var entries=sim.Region.entries;
            entries.Select(sim.mobility.date);
            for(int slot=MetroNetwork.Editable;slot<MetroNetwork.LineCount;slot++){
                int i=M+slot;
                var table=lines[i];
                var links=entries.Pattern(slot);
                if(table==null||links==null||links.Length!=table.arrival.Length){regular[slot]=null;continue;}
                var line=services[i];
                int n=line.visits;
                int size=(2*line.fleet+CeilToInt(1440/line.interval)+2)*n;
                if(regular[slot]?.Length!=size)regular[slot]=new EntryFlow[size];
                var flows=regular[slot];
                for(int k=0;k<size;k++){
                    int j=k%n,run=line.First+k/n;
                    float minute=table.Arrival(run,j);
                    int key=line.offset+k*line.words;
                    eventSeats.TryGetValue(key,out int change);
                    int available=line.seats+Min(0,change);
                    var target=entries.Estimate(links[j],minute,available);
                    // Read real reservations, excluding the upper event/loss
                    // bits and padding. Never count a booked commuter twice.
                    int open=line.seats-Abs(change),bookedCount=0;
                    for(int word=0;word*64<open;word++){
                        ulong mask=ulong.MaxValue>>Max(0,64*(word+1)-open);
                        bookedCount+=Unity.Mathematics.math.countbits(seats[key+word]&mask);
                    }
                    int aboard=Clamp(target.riding-bookedCount,0,open-bookedCount);
                    int previous=k==0?0:flows[k-1].aboard;
                    // Endpoints can be map boundaries. Through riders entering
                    // the grid are already seated and never queue at that stop.
                    bool boundary=j==0||j==line.stops-1;
                    int board=Clamp(target.boarding,boundary?0:Max(0,aboard-previous),aboard);
                    flows[k]=new EntryFlow{aboard=aboard,board=board,exit=boundary?0:previous+board-aboard,
                        cumulative=(k>=n?flows[k-n].cumulative:0)+(minute>=0?board:0)};
                }
            }
        }
        void DispatchEntries(int i,float minute){
            var flows=regular[i-M];
            if(flows==null)return;
            var table=lines[i];var line=services[i];
            for(int j=0;j<line.visits;j++){
                int run=table.RunAt(j,minute);
                int k=(run-line.First)*line.visits+j;
                if(k>=0)table.boarded+=flows[k].cumulative;
                int next=k+line.visits;
                if((uint)next>=flows.Length)continue;
                float t=Clamp01((minute-table.Arrival(run,j))/line.interval);
                int stop=j<line.stops?j:line.visits-j;
                table.waiting[stop]+=FloorToInt(t*flows[next].board);
            }
            for(int vehicle=0;vehicle<line.fleet;vehicle++){
                int run=table.RunAt(0,minute);
                run-=(run+vehicle+line.fleet)%line.fleet;
                int j=0;
                while(j+1<line.visits&&table.Arrival(run,j+1)<=minute)j++;
                var flow=flows[(run-line.First)*line.visits+j];
                int n=Min(flow.aboard,line.seats-table.load[vehicle]);
                table.load[vehicle]+=n;
                if(minute<table.Arrival(run,j)+table.dwell[j]){
                    table.entered[vehicle]+=flow.board;
                    table.exited[vehicle]+=flow.exit;
                }
            }
        }
    }
}
