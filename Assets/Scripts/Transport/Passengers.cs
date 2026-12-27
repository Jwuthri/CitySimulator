using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Collections;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    internal enum RidePhase : byte { None, ToStop, Waiting, Boarding, Riding, Alighting, LastWalk }

    internal struct Ticket
    {
        public int id,member,home,network,vehicle,seat,from,to;
        public float start,queue,doors,enter,aboard,arrive,exit,clear,finish;
        public RidePhase Phase(float minute)
        {
            if(minute<start||minute>=finish)return RidePhase.None;
            if(minute<queue)return RidePhase.ToStop;
            if(minute<enter)return RidePhase.Waiting;
            if(minute<aboard)return RidePhase.Boarding;
            if(minute<exit)return RidePhase.Riding;
            return minute<clear?RidePhase.Alighting:RidePhase.LastWalk;
        }
    }

    // A deterministic timetable means a pause, camera jump or save/load can't
    // move one passenger to another vehicle. Only the current time bucket
    // contributes live queues and manifests; daily demand remains separate.
    internal sealed class Passengers : IDisposable
    {
        internal const int M=BusNetwork.LineCount,S=M+MetroNetwork.LineCount,R=S+RailNetwork.Modes,Services=S+RailNetwork.LineCount;
        const int Minutes=12,Buckets=1440/Minutes;
        readonly CitySim sim;
        readonly BusNetwork buses;
        readonly MetroNetwork metro;
        readonly RailNetwork rail;
        internal readonly ServicePattern[] lines=new ServicePattern[Services];
        NativeArray<RunInfo> services=new NativeArray<RunInfo>(Services,Allocator.Persistent);
        NativeList<TimetableEntry> calls=new NativeList<TimetableEntry>(Services*32,Allocator.Persistent);
        NativeList<ulong> seats=new NativeList<ulong>(Allocator.Persistent);
        NativeList<Ticket> booked=new NativeList<Ticket>(512,Allocator.Persistent);
        readonly List<int>[] activity=new List<int>[Buckets];
        readonly int[,] prior=new int[Services,Buckets+1];
        Ticket[] tickets=new Ticket[512];
        int revision=-1,topology=-1,total;
        float now=-1;
        public int Count=>total;
        public int Unassigned {get;private set;}
        public Ticket Get(int i)=>tickets[i];

        internal Passengers(CitySim sim,BusNetwork buses,MetroNetwork metro,RailNetwork rail)
        {
            this.sim=sim;this.buses=buses;this.metro=metro;this.rail=rail;
            for(int i=0;i<Buckets;i++)activity[i]=new List<int>();
        }

        public void Dispose()
        {
            services.Dispose();calls.Dispose();seats.Dispose();booked.Dispose();
        }

        internal static int Service(Citizen c)=>c.Line-1+(c.Travel==TravelMode.Bus?0:
            c.Travel==TravelMode.Train?R:c.AtlasRail?S:M);

        internal bool Find(Citizen c,bool back,out Ticket t)
        {
            int i=c.Booking-1+(back?1:0);
            if(c.Booking>0&&(uint)i<total&&tickets[i].id==c.Id){
                t=tickets[i];return t.seat>=0;
            }
            t=default;return false;
        }

        internal RidePose Pose(Ticket t,float minute)
        {
            int i=t.network;
            if(i<M)return minute==now?buses.Seat(i,t.vehicle,t.seat):buses.SeatAt(i,t.vehicle,t.seat,minute);
            if(i<S)return minute==now?metro.Seat(i-M,t.vehicle,t.seat):metro.SeatAt(i-M,t.vehicle,t.seat,minute);
            return minute==now?rail.Seat(i-S,t.vehicle,t.seat):rail.SeatAt(i-S,t.vehicle,t.seat,minute);
        }

        internal Vector3 Platform(Ticket t,bool end)
        {
            RidePose p=Pose(t,end?t.exit:t.aboard);
            // A staggered queue along the curb leaves the doorway clear for exits.
            float spacing=t.network<M?(end?2.7f:2.53f-t.seat%8*.68f):end?0:((t.seat%7)-3)*.68f;
            return p.platform+p.forward*spacing;
        }

        static int Bucket(float minute)=>Clamp((int)(minute/Minutes),0,Buckets-1);

        void IndexTicket(int idx)
        {
            ref Ticket t=ref tickets[idx];
            if(t.seat<0){Unassigned++;return;}
            prior[t.network,Bucket(t.aboard)+1]++;
            var line=lines[t.network];
            int end=!line.loop&&t.from>t.to?(line.dwell.Length-t.to)%line.dwell.Length:t.to;
            int last=Bucket(t.arrive+line.dwell[end]);
            for(int b=Bucket(t.queue);b<=last;b++)activity[b].Add(idx);
        }

        internal void Plan(int routes)
        {
            if(sim.Revision==revision&&topology==routes)return;
            topology=routes;revision=sim.Revision;now=-1;total=Unassigned=0;
            Array.Clear(prior,0,prior.Length);
            foreach(var list in activity)list.Clear();
            int size=0;
            calls.Clear();
            for(int i=0;i<Services;i++){
                var l=lines[i]=i<M?buses.Timetable(i):i<S?metro.Timetable(i-M):rail.Timetable(i-S);
                if(l==null){services[i]=default;continue;}
                var line=new RunInfo{fleet=l.fleet,seats=l.seats,loop=l.loop,period=l.period,interval=l.Interval,
                    stops=l.stops.Length,visits=l.arrival.Length,first=calls.Length,words=(l.seats+63)/64,offset=size};
                services[i]=line;
                size+=line.words*line.visits*(2*l.fleet+CeilToInt(1440/l.Interval)+2);
                for(int j=0;j<line.visits;j++)
                    calls.Add(new TimetableEntry{stop=j<line.stops?l.stops[j]:-1,arrival=l.arrival[j],dwell=l.dwell[j]});
            }
            seats.Clear();seats.Resize(size,NativeArrayOptions.ClearMemory);
            booked.Clear();
            int expected=(sim.Stats.BusRiders+sim.Stats.MetroRiders+sim.Stats.TrainRiders)*2;
            if(booked.Capacity<expected)booked.Capacity=Mathf.NextPowerOfTwo(expected);
            sim.ReservePassengers(new ReservationJob{services=services,regional=RealRegion.Active,
                calls=calls.AsArray(),occupied=seats.AsArray(),tickets=booked});
            total=booked.Length;
            if(total>tickets.Length)Array.Resize(ref tickets,booked.Capacity);
            if(total>0)NativeArray<Ticket>.Copy(booked.AsArray(),tickets,total);
            for(int i=0;i<total;i++)IndexTicket(i);
            for(int i=0;i<Services;i++)
                for(int b=1;b<Buckets;b++)prior[i,b]+=prior[i,b-1];
        }

        internal void Dispatch(float minute,int routes)
        {
            Plan(routes);
            if(minute==now)return;
            int bucket=Bucket(minute);
            for(int i=0;i<Services;i++){
                var l=lines[i];if(l==null)continue;
                Array.Clear(l.load,0,l.fleet);Array.Clear(l.occupied,0,l.fleet);
                Array.Clear(l.waiting,0,l.waiting.Length);
                Array.Clear(l.entered,0,l.fleet);Array.Clear(l.exited,0,l.fleet);
                l.boarded=prior[i,bucket];
            }
            foreach(int k in activity[bucket]){
                ref Ticket t=ref tickets[k];
                if(minute<t.queue)continue;
                ServicePattern l=lines[t.network];
                if(minute<t.aboard)l.waiting[t.from]++;
                else{
                    if(Bucket(t.aboard)==bucket)l.boarded++;
                    if(minute<t.exit){
                        l.load[t.vehicle]++;
                        if(t.seat<64)l.occupied[t.vehicle]|=1UL<<t.seat;
                    }
                }
                int a=t.from,b=t.to;
                if(!l.loop&&a>b){a=l.dwell.Length-a;b=(l.dwell.Length-b)%l.dwell.Length;}
                if(minute>=t.doors&&minute<t.doors+l.dwell[a])l.entered[t.vehicle]++;
                if(minute>=t.arrive&&minute<t.arrive+l.dwell[b])l.exited[t.vehicle]++;
            }
            for(int i=0;i<Services;i++){
                var line=lines[i];if(line==null)continue;
                if(i<M)buses.Dispatch(i,line,minute);
                else if(i<S)metro.Dispatch(i-M,line,minute);
                else rail.Dispatch(i-S,line,minute);
            }
            now=minute;
        }

        internal bool RiderOn(int network,int vehicle,out Ticket rider)
        {
            foreach(int index in activity[Bucket(now)]){
                ref Ticket r=ref tickets[index];
                if(r.network==network&&r.vehicle==vehicle&&r.Phase(now)==RidePhase.Riding){rider=r;return true;}
            }
            rider=default;return false;
        }
    }
}
