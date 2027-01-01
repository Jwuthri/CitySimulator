using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using static Haven.Grid;
using static System.Math;

namespace Haven
{
    public sealed partial class CityState
    {
        // Two digits per station, households first. Copy on write for async saves.
        public int[] Suburbs;
    }
    // Outside the street grid a district has its own pool of households and jobs.
    // A commuter owns seats for a complete itinerary or stays at home.
    internal sealed partial class ParisRegion : HousingMarket
    {
        internal sealed class Hub
        {
            internal Vector2 point;
            internal string name;
            internal bool city;
            internal int tile,homes,jobs,leaving,visiting,boardings,starts,ends;
            internal int concourse=-1;
            internal readonly List<Leg> visits=new List<Leg>();
            internal uint mask;
            internal readonly List<Leg> departures=new List<Leg>();
        }
        internal struct Call
        {
            internal int hub,arr,dep,flags,board,exit,load,unavailable,demand,visitors;
        }
        internal sealed class Train
        {
            internal int line;
            internal Call[] calls;
            internal readonly List<int> manifest=new List<int>();
            internal int Capacity=>line<17?450:line==31?260:800;
            // The feeds mix 00:xx departures and 24:xx continuations.
            // Keep raw times for round trips that start before dawn.
            internal int Clock(int time)=>calls[0].arr<10800?time%86400:time;
            internal int At(int time){
                time=Clock(time);
                if(time<calls[0].arr||time>calls[calls.Length-1].dep)return -1;
                int a=0,b=calls.Length;
                while(b>a+1){
                    int m=(a+b)/2;
                    if(calls[m].arr<=time)a=m;else b=m;
                }
                return a;
            }
        }
        internal struct Leg
        {
            internal int train,from,to;
        }
        internal struct Booking
        {
            internal Leg[] legs;
            internal int home,work,count,first;
        }
        internal sealed class Line
        {
            internal readonly List<int> stops=new List<int>(),trains=new List<int>();
            internal readonly HashSet<int> edges=new HashSet<int>();
            internal int boardings;
        }
        internal readonly Hub[] hubs;
        internal readonly Train[] trains;
        internal readonly Booking[] bookings;
        internal readonly Line[] lines=new Line[32];
        internal readonly int simulated;
        internal int inbound,outbound,outer,changes;
        internal const int Price=1600,Block=200;
        internal static int ServiceTime(int seconds)=>seconds<10800?seconds+86400:seconds;
        internal static int Seconds(float hour)=>ServiceTime(Mathf.FloorToInt(hour*3600));
        readonly int[] district=new int[N*N];
        internal ParisRegion(CitySim sim,MetroNetwork network):base(sim){
            eventCodes=Array.ConvertAll(network.paris.routes,r=>r.Code);
            using var file=new BinaryReader(new MemoryStream(File.ReadAllBytes(
                System.IO.Path.Combine(Application.streamingAssetsPath,"Regions","ParisRegion.bin"))));
            if(file.ReadInt32()!=0x50525331)throw new InvalidDataException("Paris region version");
            hubs=new Hub[file.ReadInt32()];
            trains=new Train[file.ReadInt32()];
            simulated=file.ReadInt32();
            for(int l=0;l<lines.Length;l++)lines[l]=new Line();
            for(int i=0;i<hubs.Length;i++){
                int x=file.ReadInt32(),z=file.ReadInt32(),length=file.ReadUInt16();
                bool hall=file.ReadByte()!=0;
                hubs[i]=new Hub{point=new Vector2(x,z),tile=network.ParisEntrance(x,z),
                    city=hall||x>=0&&x<=(N-1)*Size&&z>=0&&z<=(N-1)*Size,
                    name=Encoding.UTF8.GetString(file.ReadBytes(length))};
            }
            for(int i=0;i<trains.Length;i++){
                int l=file.ReadByte();
                var line=lines[l];
                line.trains.Add(i);
                var calls=new Call[file.ReadUInt16()];
                trains[i]=new Train{line=l,calls=calls};
                for(int j=0;j<calls.Length;j++){
                    int id=file.ReadUInt16();
                    var h=hubs[id];
                    calls[j]=new Call{hub=id,arr=file.ReadInt32(),dep=file.ReadInt32(),flags=file.ReadByte()};
                    if((h.mask&(1u<<l))==0)line.stops.Add(id);
                    h.mask|=1u<<l;
                    h.visits.Add(new Leg{train=i,from=j,to=calls.Length-1});
                    if(j+1<calls.Length&&(calls[j].flags&1)!=0)
                        h.departures.Add(new Leg{train=i,from=j,to=calls.Length-1});
                    if(j==0)continue;
                    int prev=calls[j-1].hub;
                    line.edges.Add(Min(id,prev)*hubs.Length+Max(id,prev));
                }
            }
            entries=new ParisEntries(this,network.paris);
            foreach(int id in lines[31].stops){
                var hall=hubs[id];
                if(!hall.city)continue;
                float nearest=231*231;
                for(int j=0;j<hubs.Length;j++){
                    if((hubs[j].mask&0x7fffffffu)==0)continue;
                    float d=(hubs[j].point-hall.point).sqrMagnitude;
                    if(d>=nearest)continue;
                    nearest=d;hall.concourse=j;
                }
                if(hall.concourse>=0)hubs[hall.concourse].concourse=id;
            }
            foreach(var h in hubs)h.departures.Sort((a,b)=>ServiceTime(Start(a)).CompareTo(ServiceTime(Start(b))));
            foreach(var line in lines)line.stops.Sort((a,b)=>string.CompareOrdinal(hubs[a].name,hubs[b].name));
            bookings=new Booking[file.ReadInt32()];
            for(int i=0;i<bookings.Length;i++){
                var legs=new Leg[file.ReadByte()];
                for(int k=0;k<legs.Length;k++)legs[k]=new Leg{train=file.ReadUInt16(),from=file.ReadByte(),to=file.ReadByte()};
                bookings[i]=new Booking{legs=legs,home=Origin(legs[0]),work=Origin(legs[legs.Length/2])};
                hubs[bookings[i].home].starts++;
                hubs[bookings[i].work].ends++;
            }
            demand=ParisDemand.Load(hubs.Length);
            CommuteWeights();
            // Nearest station within walking distance. Each address contributes once.
            var dist=new float[district.Length];
            for(int i=0;i<hubs.Length;i++){
                if(!hubs[i].city)continue;
                var p=hubs[i].point;
                int a=(int)p.x/Size,b=(int)p.y/Size;
                for(int z=Max(0,b-50);z<=Min(N-1,b+50);z++)
                for(int x=Max(0,a-50);x<=Min(N-1,a+50);x++){
                    int tile=Index(x,z);
                    float d=(p-new Vector2(x*Size,z*Size)).sqrMagnitude;
                    if(d>800*800||district[tile]!=0&&dist[tile]<=d)continue;
                    dist[tile]=d;district[tile]=i+1;
                }
            }
        }
        internal int Origin(Leg l)=>trains[l.train].calls[l.from].hub;
        internal int Destination(Leg l)=>trains[l.train].calls[l.to].hub;
        internal int Start(Leg l)=>trains[l.train].calls[l.from].dep;
        internal int End(Leg l)=>trains[l.train].calls[l.to].arr;
        internal Vector2 Position(Train t,int j,int now){
            now=t.Clock(now);
            var a=t.calls[j];
            var p=hubs[a.hub].point;
            if(j+1==t.calls.Length||now<=a.dep)return p;
            var b=t.calls[j+1];
            return Vector2.Lerp(p,hubs[b.hub].point,Mathf.InverseLerp(a.dep,b.arr,now));
        }
        internal int Levels(int i)=>i<(sim.State.Suburbs?.Length??0)?sim.State.Suburbs[i]:0;
        internal bool Build(int i,bool jobs){
            int level=Levels(i);
            if(hubs[i].city||(jobs?level/10:level%10)>=4||sim.State.Money<Price)return false;
            var next=new int[hubs.Length];
            var old=sim.State.Suburbs;
            if(old!=null)Array.Copy(old,next,Min(old.Length,next.Length));
            next[i]=level+(jobs?10:1);
            sim.State.Money-=Price;
            sim.State.Suburbs=next;
            sim.Refresh();
            return true;
        }
        void Reserve(){
            foreach(var h in hubs)h.visiting=h.leaving=h.boardings=0;
            inbound=outbound=outer=changes=0;
            foreach(var l in lines)l.boardings=0;
            foreach(var t in trains){
                t.manifest.Clear();
                for(int j=0;j<t.calls.Length;j++)t.calls[j].board=t.calls[j].exit=t.calls[j].load=t.calls[j].unavailable=t.calls[j].visitors=0;
            }
            foreach(int trip in reservedTrips)bookings[trip].count=0;
            KeepJobs();
            RegionalEvents();
            adjustedRiders=0;
            for(int pass=0;pass<2;pass++)for(int i=0;i<bookings.Length;i++){
                if(reservedTrips.Contains(i)||preference[i]<=0)continue;
                ref Booking b=ref bookings[i];
                var home=hubs[b.home];var work=hubs[b.work];
                if(home.city!=(pass==0))continue;
                b.count=0;
                if(home.city&&accepted[i]<0)continue;
                // Spread demand across the service day before filling surplus seats.
                int target=Min(home.homes/home.starts,work.jobs/work.ends);
                int depart=Start(b.legs[0]);
                int group=Min(10+i%18,Max(1,target+1)*(depart>=21600&&depart<34200?2:1));
                int original=group;
                group=Max(1,(int)Round(group*preference[i]));
                var residents=areas[b.home].adults;var jobs=areas[b.work].posts;
                int supply=home.city?residents.Count:(residents.Count+1)/2;
                int openings=work.city?jobs.Count:(jobs.Count+1)/2;
                int n=home.city?Min(1,jobs.Count-work.visiting):Min(group,Min(supply-home.leaving,openings-work.visiting));
                if(n<=0)continue;
                foreach(var leg in b.legs){
                    var t=trains[leg.train];
                    for(int j=leg.from;j<leg.to;j++)n=Min(n,t.Capacity-t.calls[j].load-t.calls[j].unavailable);
                }
                if(n<=0)continue;
                if(!home.city&&group!=original)adjustedRiders+=n;
                b.first=riders.Count;b.count=n;
                for(int k=0;k<n;k++)Hire(home.city?accepted[i]:residents[home.leaving+k],jobs[work.visiting+k],i);
                home.leaving+=n;work.visiting+=n;
                if(home.city)outbound+=n;else if(work.city)inbound+=n;else outer+=n;
                if(b.legs.Length>2)changes+=n;
                foreach(var leg in b.legs){
                    var t=trains[leg.train];
                    for(int k=0;k<n;k++)t.manifest.Add(riders[b.first+k]);
                    lines[t.line].boardings+=n;
                    hubs[Origin(leg)].boardings+=n;
                    t.calls[leg.from].board+=n;t.calls[leg.to].exit+=n;
                    for(int j=leg.from;j<leg.to;j++)t.calls[j].load+=n;
                }
            }
        }
        internal static int AidShare(int cost)=>(cost+99)/100;
        internal void Publish(ref CityStats stats,int day,bool advance){
            CentralWorkers();
            Reserve();
            RegionalEntries();
            DailyLife(day);RestorePosts();
            AdvanceRegionalHouseholds(day,advance,stats.ResidentialDemand,ref stats);
            // Same municipal share as the inherited regional tax base.
            int support=AidShare(market.AidPaid)+AidShare(market.Benefits);
            stats.Policies+=support;maintenance+=support;
            stats.CommuteMinutes+=outboundMinutes;
            stats.RegionalCommuters=inbound+outbound+outer;
            stats.Income+=receipts;stats.Expenses+=maintenance;stats.Net+=receipts-maintenance;
            int share=sim.State.TransitPass?0:(inbound+outbound)/12;
            stats.RailRevenue+=share;
            stats.Income+=share;
            stats.Net+=share;
            sim.State.RailIncome=stats.RailRevenue;
        }
    }
}
