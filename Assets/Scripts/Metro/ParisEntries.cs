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
        readonly ushort[][] links;
        readonly ushort[] referenceSeats,origins;
        internal int Hub(int slot,int visit)=>origins[local[slot][visit]];
        readonly int[][] local=new int[MetroNetwork.LineCount][];
        internal int Category{get;private set;}
        internal bool Holiday(DateTime d)=>holidays.Contains(d.Year*10000+d.Month*100+d.Day);
        internal int[] Pattern(int index)=>local[index];
        internal void Select(DateTime date){
            int day=date.Year*10000+date.Month*100+date.Day;
            Category=holidays.Contains(day)||date.DayOfWeek==DayOfWeek.Sunday?4:
                (date.DayOfWeek==DayOfWeek.Saturday?2:0)+(vacation.Contains(day)?1:0);
        }
        internal ParisEntries(ParisRegion region,ParisRail railway){
            using var f=new BinaryReader(File.OpenRead(Path.Combine(Application.streamingAssetsPath,"Regions","ParisEntries.bin")));
            if(f.ReadInt32()!=0x50454e32||f.ReadInt32()!=region.hubs.Length)throw new InvalidDataException("Paris passenger hub index");
            links=new ushort[f.ReadInt32()][];
            referenceSeats=new ushort[links.Length];origins=new ushort[links.Length];
            int patterns=f.ReadInt32();
            foreach(var group in new[]{holidays,vacation})
                for(int i=f.ReadInt32();i>0;i--)group.Add(f.ReadInt32());
            var index=new Dictionary<(int,int,int),int>();
            for(int k=0;k<links.Length;k++){
                index.Add((f.ReadByte(),origins[k]=f.ReadUInt16(),f.ReadUInt16()),k);
                referenceSeats[k]=f.ReadUInt16();
                if(referenceSeats[k]==0)throw new InvalidDataException("Paris train seating");
                var data=links[k]=new ushort[240];
                for(int i=0;i<data.Length;i++)data[i]=f.ReadUInt16();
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
        internal (int riding,int boarding) Estimate(int link,float minute,int capacity,bool local){
            // Interpolate adjacent hour centres, keeping the service-night gap.
            float time=Repeat(minute,1440)/60;
            int h=(int)time,offset=Category*48;
            var data=links[link];
            int a=offset+h*2,b=offset+((h+(time-h<.5f?23:1))%24)*2;
            float mix=Abs(time-h-.5f);
            // Scale the full demand by the ratio of seats. The platform
            // model handles standing space and overflow after interpolation.
            float scale=local?(float)capacity/referenceSeats[link]:1f;
            int load=RoundToInt(scale*Lerp(data[a],data[b],mix));
            if(!local)load=Min(load,capacity);
            int board=RoundToInt(scale*Lerp(data[a+1],data[b+1],mix));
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
                        var target=entries.Estimate(call.demand,call.dep/60f,t.Capacity-call.unavailable,false);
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
            internal int demand,arrivals,aboard,board,exit,cumulative,visitors;
            internal int left,retry,divert,limit;
            internal float late;
        }
        readonly EntryFlow[][] regular=new EntryFlow[MetroNetwork.LineCount][];
        readonly bool[] taken=new bool[162];
        // Anonymous riders have no person record. Distribute across the three
        // cars in a stable order, leaving all ticket holders in their own seats.
        internal void EntrySeats(int network,int vehicle,List<Ticket> tickets,List<int> output){
            output.Clear();
            if(sim.mobility==null||network<M+MetroNetwork.Editable||network>=S)return;
            var table=lines[network];
            int n=Min(table.seats,table.load[vehicle])-tickets.Count;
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
        // One file down the 12 m usable aisle. The game has short cars,
        // so standing room is limited by their geometry, not the full MF01.
        internal const int Aisle=18;
        static int PlatformIndex(int n,int j)=>j<n?j:2*(n-1)-j;

        // Precompute in departure order. Seeking, pausing or replaying a clock
        // minute must never create an extra queue, boarding or taxi trip.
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
                int n=line.visits,runs=2*line.fleet+CeilToInt(1440/line.interval)+2;
                int size=runs*n;
                if(regular[slot]?.Length!=size)regular[slot]=new EntryFlow[size];
                var flows=regular[slot];
                table.standing=new int[line.fleet];
                table.platform=new int[n];
                table.firstRun=-line.fleet;table.runCount=runs;
                table.runArrivals=new float[size];table.extraDwell=new float[size];
                for(int k=0;k<size;k++){
                    int j=k%n,run=table.firstRun+k/n;
                    int key=line.offset+k*line.words;
                    eventSeats.TryGetValue(key,out int change);
                    int prev=j==0?k-line.fleet*n+n-1:k-1;
                    var before=prev>=0?flows[prev]:default;
                    bool boundary=j==0||j==line.stops-1;
                    float scheduled=run*line.interval+table.arrival[j];
                    float late=0;
                    if(prev>=0){
                        // Recover a little running time, with more slack at
                        // terminals. Bound recovery by the available leg time.
                        int pj=prev%n;
                        float leg=(j==0?table.period:table.arrival[j])-table.arrival[pj]-table.dwell[pj];
                        late=Max(0,before.late+table.extraDwell[prev]-leg*(boundary?.35f:.05f));
                    }
                    float time=table.runArrivals[k]=scheduled+late;
                    var target=entries.Estimate(links[j],time,line.seats,true);
                    int fans=Max(0,change),limit=RoundToInt(table.Capacity*(1f+Min(0,change)/(float)line.seats));
                    int demand=target.riding+fans;
                    int entering=target.boarding+Max(0,fans-(boundary?0:before.visitors));
                    int carry=Clamp(demand-entering,0,boundary?demand:before.demand);
                    int arrivals=demand-carry;
                    // Through passengers enter at the map edge. Elsewhere
                    // only riders who actually boarded can continue.
                    int through=boundary?Min(carry,limit):before.demand==0?0:
                        RoundToInt(before.aboard*(carry/(float)before.demand));
                    if(through>limit){arrivals+=through-limit;through=limit;}
                    int prior=k>=n?flows[k-n].left:0;
                    int board=Min(prior+arrivals,limit-through);
                    int aboard=through+board;
                    int exit=boundary?0:before.aboard-through;
                    int missed=prior+arrivals-board;
                    // Older waiters board first. More switch after repeated
                    // misses, especially when the whole departure was lost.
                    int divert=Min(missed,RoundToInt(missed*(limit==0?.38f:.14f)+Max(0,prior-board)*.43f));
                    flows[k]=new EntryFlow{demand=demand,arrivals=arrivals,aboard=aboard,board=board,
                        exit=exit,cumulative=(k>=n?flows[k-n].cumulative:0)+(time>=0?board:0),
                        visitors=Min(fans,aboard),left=missed-divert,retry=Min(board,prior),
                        divert=divert,limit=limit,late=late};
                    // Door throughput falls as the aisle fills. Already
                    // scheduled dwell absorbs the first few exchanges.
                    float cars=line.seats/54f;
                    float extra=Max(0,(board+exit)/cars-5)*.48f+Max(0,aboard-line.seats)/cars*.42f;
                    table.extraDwell[k]=limit==0?0:Clamp(extra/60,0,Min(.5f,line.interval*.82f-late));
                }
                // Feed the same absolute times to the reservation job and
                // the render clock, including inbound trips through stop 0.
                line.firstRun=table.firstRun;line.runCount=runs;line.times=runArrivals.Length;
                runArrivals.ResizeUninitialized(line.times+size);
                Unity.Collections.NativeArray<float>.Copy(table.runArrivals,0,runArrivals.AsArray(),line.times,size);
                services[i]=line;
            }
        }

        void DispatchEntries(int i,float minute){
            var flows=regular[i-M];
            var table=lines[i];var line=services[i];
            table.leftBehind=0;table.delay=0;
            for(int j=0;j<line.visits;j++){
                table.platform[j]=0;
                int run=table.RunAt(j,minute);
                int k=(run-line.First)*line.visits+j;
                if(k<0||table.runArrivals[k]>minute)continue;
                table.boarded+=flows[k].cumulative;
                int next=k+line.visits;
                if((uint)next>=flows.Length)continue;
                float t=InverseLerp(table.runArrivals[k],table.runArrivals[next],minute);
                table.leftBehind+=flows[k].left;
                table.platform[j]=flows[k].left+FloorToInt(t*flows[next].arrivals);
                table.waiting[PlatformIndex(line.stops,j)]+=table.platform[j];
            }
            for(int vehicle=0;vehicle<line.fleet;vehicle++){
                int run=table.VehicleRun(vehicle,minute);
                int j=table.Visit(run,minute);
                int k=(run-line.First)*line.visits+j;
                var flow=flows[k];
                int booked=table.load[vehicle];
                table.load[vehicle]=Max(booked+flow.visitors,flow.aboard);
                VisitorLoad+=flow.visitors;
                table.standing[vehicle]=Max(0,table.load[vehicle]-table.seats);
                float elapsed=minute-table.runArrivals[k];
                table.delay=Max(table.delay,flow.late+Clamp(elapsed-table.dwell[j],0,table.extraDwell[k]));
                if(elapsed<table.Dwell(run,j)){
                    table.entered[vehicle]=Max(table.entered[vehicle],flow.board);
                    table.exited[vehicle]=Max(table.exited[vehicle],flow.exit);
                }
            }
        }
    }
}
