using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Collections;
using Unity.Burst;
using Unity.Jobs;
using Unity.Mathematics;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    internal enum RidePhase : byte { None, ToStop, Waiting, Boarding, Riding, Alighting, LastWalk, Transfer }

    internal struct Ticket
    {
        public int id,member,home,network,vehicle,seat,from,to,run;
        public int serviceDay,revision;
        public byte failure; // 1 route unavailable, 2 outside hours, 3 capacity, 4 connection
        public byte leg,queuePlace;
        public bool back,more;
        public bool second => leg>0;
        public float start,queue,doors,enter,aboard,arrive,exit,clear,finish;
        public RidePhase Phase(float minute)
        {
            if(minute<start||minute>=finish)return RidePhase.None;
            if(minute<queue)return second?RidePhase.Transfer:RidePhase.ToStop;
            if(minute<enter)return RidePhase.Waiting;
            if(minute<aboard)return RidePhase.Boarding;
            if(minute<exit)return RidePhase.Riding;
            return minute<clear?RidePhase.Alighting:RidePhase.LastWalk;
        }
    }

    // A deterministic timetable means a pause, camera jump or save/load can't
    // move one passenger to another vehicle. Live queues follow city time
    // while the onboard manifest follows each coach's actual progress.
    internal sealed partial class Passengers : IDisposable
    {
        internal const int M=BusNetwork.LineCount,S=M+MetroNetwork.LineCount,R=S+RailNetwork.Modes,Services=S+RailNetwork.LineCount;
        const int Minutes=12,Buckets=1440/Minutes;
        readonly CitySim sim;
        internal Func<Vector3,Vector3,Vector3> SafePlatform;
        readonly BusNetwork buses;
        // Physics also needs coaches outside the camera frustum.
        internal void IndexBuses(TrafficProximity index){
            for(int i=0;i<M;i++){
                var line=buses.Lines[i];if(!line.scheduled)continue;
                for(int j=0;j<line.Fleet;j++){
                    var p=line.poses[j];
                    index.Add(new StreetActor{Kind=StreetKind.Bus,Key=i*BusNetwork.MaxFleet+j,
                        Position=p.position,Forward=p.forward,Speed=p.speed,Hold=p.hold},p.speed);
                    buses.ReserveTurn(index,line,p);
                }
            }
        }
        // Physics also runs between camera submissions. Test the live fleet
        // directly, including coaches just outside the view.
        internal bool CoachNear(Vector3 position,float radiusSquared){
            foreach(var line in buses.Lines){
                if(!line.scheduled)continue;
                for(int i=0;i<line.Fleet;i++)
                    if((line.poses[i].position-position).sqrMagnitude<radiusSquared)return true;
            }
            return false;
        }
        internal JunctionNetwork RoadSignals=>buses.Signals;
        readonly BusNetwork.FlowBuffers busFlow=new BusNetwork.FlowBuffers();
        readonly MetroNetwork metro;
        readonly RailNetwork rail;
        internal readonly ServicePattern[] lines=new ServicePattern[Services];
        NativeArray<RunInfo> services=new NativeArray<RunInfo>(Services,Allocator.Persistent);
        NativeList<TimetableEntry> calls=new NativeList<TimetableEntry>(Services*32,Allocator.Persistent);
        NativeList<float> runArrivals=new NativeList<float>(512,Allocator.Persistent);
        NativeList<ulong> seats=new NativeList<ulong>(Allocator.Persistent);
        NativeList<int2> soldOut=new NativeList<int2>(Allocator.Persistent);
        NativeList<TripSearch> searches=new NativeList<TripSearch>(Allocator.Persistent);
        NativeList<ushort> windows=new NativeList<ushort>(Allocator.Persistent);
        internal bool SerialReservations;
        NativeList<Ticket> booked=new NativeList<Ticket>(512,Allocator.Persistent);
        const int Stride=Buckets+1;
        NativeList<int> activity=new NativeList<int>(512,Allocator.Persistent);
        NativeArray<int> offsets=new NativeArray<int>(Stride,Allocator.Persistent);
        NativeArray<int> prior=new NativeArray<int>(Services*Stride+1+Services,Allocator.Persistent);
        internal readonly int[] unassignedLine=new int[Services];
        NativeArray<Ticket> tickets;
        int revision=-1,topology=-1,total;
        float now=-1;
        NativeArray<float> busMinutes=new NativeArray<float>(M*BusNetwork.MaxFleet,Allocator.Persistent);
        internal float RideMinute(Ticket t,float minute){
            if(minute!=now||(uint)t.network>=M||minute<t.queue)return minute;
            return Max(t.queue,busMinutes[t.network*BusNetwork.MaxFleet+t.vehicle]);
        }
        public int Count=>total;
        public int Unassigned {get;private set;}
        public Ticket Get(int i)=>tickets[i];

        internal Passengers(CitySim sim,BusNetwork buses,MetroNetwork metro,RailNetwork rail)
        {
            this.sim=sim;this.buses=buses;this.metro=metro;this.rail=rail;
        }

        public void Dispose()
        {
            nextPlan.Complete();
            busFlow.Dispose();busMinutes.Dispose();
            services.Dispose();calls.Dispose();runArrivals.Dispose();seats.Dispose();soldOut.Dispose();booked.Dispose();
            searches.Dispose();windows.Dispose();
            activity.Dispose();offsets.Dispose();prior.Dispose();
            manifest.Dispose();waiting.Dispose();dispatchLines.Dispose();
        }

        internal static int Service(in Citizen c)=>c.Line-1+(c.Travel==TravelMode.Bus?0:
            c.Travel==TravelMode.Train?R:c.AtlasRail?S:M);

        internal bool Find(Citizen c,bool back,out Ticket t,bool second=false) =>
            Find(c,back,out t,second?1:0);

        internal bool Find(Citizen c,bool back,out Ticket t,int leg) =>
            Lookup(tickets,c,back,out t,leg);

        static bool Lookup(NativeArray<Ticket> tickets,Citizen c,bool back,out Ticket t,int leg)
        {
            int count=c.LegCount;
            int i=c.Booking-1+(back?count:0)+leg;
            if(c.Booking>0&&(uint)leg<(uint)count&&(uint)i<(uint)tickets.Length){
                t=tickets[i];
                if(t.id==c.Id&&t.back==back&&t.leg==leg)return t.seat>=0;
            }
            t=default;return false;
        }

        internal bool FindAt(Citizen c,bool back,float minute,out Ticket t) =>
            FindAt(tickets,c,back,minute,out t);

        internal static bool FindAt(NativeArray<Ticket> tickets,Citizen c,bool back,float minute,out Ticket t)
        {
            c=c.ForTrip(minute/60);
            if(!Lookup(tickets,c,back,out t,0))return false;
            while(t.more&&(minute>=t.clear||back&&minute<c.RoadDeparture&&t.start>=c.RoadDeparture)){
                int next=t.leg+1;
                if(!Lookup(tickets,c,back,out t,next))return false;
            }
            return true;
        }

        internal void ScanStreets(StreetCandidatesJob job,NativeList<int2> candidates,int limit){
            job.tickets=booked.AsArray();
            job.services=services;
            job.calls=calls.AsArray();
            sim.ScanStreets(job,candidates,limit);
        }

        int VehicleBucket(int network,int vehicle)=>
            (uint)network<M&&(uint)vehicle<BusNetwork.MaxFleet
                ?Bucket(busMinutes[network*BusNetwork.MaxFleet+vehicle]):Bucket(now);

        internal void VisitOnboard(int network,int vehicle,List<Ticket> result)
        {
            result.Clear();
            int b=VehicleBucket(network,vehicle);
            for(int p=offsets[b];p<offsets[b+1];p++){
                var r=tickets[activity[p]];
                if(r.network==network&&r.vehicle==vehicle&&r.Phase(RideMinute(r,now))==RidePhase.Riding)result.Add(r);
            }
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
            float spacing=end?0:((t.seat%7)-3)*.68f;
            if(t.network<M){
                // Leave an aisle at the rear door for people stepping off.
                int place=t.queuePlace%13;
                spacing=end?BusArt.RearDoor:2.98f-.79f*place-(place>=5?1.42f:0);
            }
            var point=p.platform+p.forward*spacing;
            if(t.network<M&&!end){
                var curb=new Vector3(p.forward.z,0,-p.forward.x);
                float side=Sign(Vector3.Dot(curb,p.door-p.center));
                int row=t.queuePlace/13;
                if(row>0)point+=curb*(side*(row==1?-.73f:(row-1)*.73f));
            }
            if(t.network>=M&&t.network<R){
                // Queue beside the door in two staggered rows, leaving a
                // clear line down the middle for passengers stepping off.
                int slot=t.seat%27;
                var right=new Vector3(p.forward.z,0,-p.forward.x);
                float offset=(slot%2==0?1:-1)*(.62f+slot/4%3*.58f);
                point=end?p.platform:p.platform+p.forward*offset+right*((slot/2)%2==0?-.21f:.35f);
            }
            // A rail platform is on a separate level. Only a bus opens
            // directly onto the surface walk network.
            return t.network>=M||SafePlatform==null?point:SafePlatform(point,end?BusArt.Exit(p):p.door);
        }

        static int Bucket(float minute)=>Clamp((int)(minute/Minutes),0,Buckets-1);

        // Count active legs, then scatter ticket indices in stable order.
        // A busy city can have 130k tickets. Keep a single native copy shared
        // with reservation, lookup, manifests and station dispatch.
        [BurstCompile(CompileSynchronously=true)]
        struct IndexJob : IJob
        {
            public NativeList<Ticket> tickets;
            [ReadOnly] public NativeArray<RunInfo> lines;
            [ReadOnly] public NativeArray<TimetableEntry> calls;
            public NativeArray<int> offsets,prior;
            public NativeList<int> activity;
            public NativeList<ushort> windows;
            // Original linked queues provide an independent reference for QA.
            public bool referenceQueues;
            void ReferenceQueues(int length){
                var heads=new NativeArray<int>(length,Allocator.Temp);
                var next=new NativeArray<int>(tickets.Length,Allocator.Temp,NativeArrayOptions.UninitializedMemory);
                for(int i=0;i<tickets.Length;i++){
                    var t=tickets[i];if(t.seat<0||(uint)t.network>=M)continue;
                    var r=lines[t.network];int row=t.run-r.firstRun;
                    if((uint)row>=r.runCount)continue;
                    int slot=r.times+row*r.visits+t.from;
                    int cursor=heads[slot]-1,prev=-1;
                    while(cursor>=0){
                        var prior=tickets[cursor];
                        if(prior.queue>t.queue||prior.queue==t.queue&&prior.id>t.id)break;
                        prev=cursor;cursor=next[cursor];
                    }
                    next[i]=cursor;
                    if(prev<0)heads[slot]=i+1;else next[prev]=i;
                }
                for(int slot=0;slot<length;slot++){
                    int first=heads[slot]-1;if(first<0)continue;
                    int size=0,place=0;
                    for(int i=first;i>=0;i=next[i])size++;
                    for(int i=first;i>=0;i=next[i]){
                        var t=tickets[i];float dwell=calls[lines[t.network].first+t.from].dwell;
                        float wave=place/(float)math.max(1,size-1);
                        t.queuePlace=(byte)place++;
                        t.enter=t.doors+dwell*(.46f+.18f*wave);
                        t.aboard=t.doors+dwell*(.64f+.28f*wave);
                        tickets[i]=t;
                    }
                }
                next.Dispose();heads.Dispose();
            }

            struct Boarder { internal float time; internal int id,index; }
            // Build a short FIFO per departure without changing ticket order,
            // seat ownership or the transfer windows used by the booking job.
            void QueueBuses(){
                int length=0;
                for(int i=0;i<M;i++){
                    var r=lines[i];
                    if(r.runCount>0)length=math.max(length,r.times+r.runCount*r.visits);
                }
                if(length==0||tickets.Length==0)return;
                if(referenceQueues){ReferenceQueues(length);return;}
                // Group by departure in linear time. Keep the sort keys together
                // so a comparison never has to chase another full Ticket.
                var ends=new NativeArray<int>(length+1,Allocator.Temp);
                var slots=new NativeArray<int>(tickets.Length,Allocator.Temp,NativeArrayOptions.UninitializedMemory);
                for(int i=0;i<tickets.Length;i++){
                    slots[i]=-1;
                    var t=tickets[i];if(t.seat<0||(uint)t.network>=M)continue;
                    var r=lines[t.network];int row=t.run-r.firstRun;
                    if((uint)row>=r.runCount)continue;
                    int slot=r.times+row*r.visits+t.from;
                    slots[i]=slot;
                    ends[slot]++;
                }
                int total=0;
                for(int slot=0;slot<length;slot++){
                    total+=ends[slot];ends[slot]=total;
                }
                ends[length]=total;
                var order=new NativeArray<Boarder>(total,Allocator.Temp,NativeArrayOptions.UninitializedMemory);
                // Reverse scatter preserves original order for equal queue times and IDs.
                for(int i=tickets.Length-1;i>=0;i--){
                    int slot=slots[i];if(slot<0)continue;
                    var t=tickets[i];
                    order[--ends[slot]]=new Boarder{time=t.queue,id=t.id,index=i};
                }
                for(int slot=0;slot<length;slot++){
                    int first=ends[slot],end=ends[slot+1];
                    if(first==end)continue;
                    for(int i=first+1;i<end;i++){
                        var item=order[i];int j=i;
                        while(j>first){
                            var prev=order[j-1];
                            if(!(prev.time>item.time||prev.time==item.time&&prev.id>item.id))break;
                            order[j--]=prev;
                        }
                        order[j]=item;
                    }
                    var head=tickets[order[first].index];
                    float dwell=calls[lines[head.network].first+head.from].dwell;
                    for(int j=first;j<end;j++){
                        int i=order[j].index;
                        var t=tickets[i];
                        float wave=(j-first)/(float)math.max(1,end-first-1);
                        t.queuePlace=(byte)(j-first);
                        t.enter=t.doors+dwell*(.46f+.18f*wave);
                        t.aboard=t.doors+dwell*(.64f+.28f*wave);
                        tickets[i]=t;
                    }
                }
                order.Dispose();slots.Dispose();ends.Dispose();
            }

            public void Execute(){
                QueueBuses();
                windows.ResizeUninitialized(tickets.Length);
                for(int i=0;i<Stride;i++)offsets[i]=0;
                for(int i=0;i<prior.Length;i++)prior[i]=0;
                for(int i=0;i<tickets.Length;i++){
                    var t=tickets[i];
                    if(t.seat<0){
                        prior[Services*Stride]++;
                        if((uint)t.network<Services)prior[Services*Stride+1+t.network]++;
                        windows[i]=1;continue;
                    }
                    var line=lines[t.network];
                    // The reservation bitmap fills in order. Number the physical
                    // seats across all doorways before filling the next row.
                    // This bijection preserves every claim across shared legs.
                    if(t.network>=M&&t.network<R&&(line.seats==54||line.seats==162)){
                        int doors=line.seats/27;
                        int row=t.seat/doors;
                        t.seat=t.seat%doors*27+row;
                        // Give the previous rider time to clear the threshold.
                        // All exits clear by .442 and the doors close at .93.
                        float dwell=calls[line.first+t.from].dwell;
                        float stagger=(row%5)*.0625f;
                        t.enter=t.doors+dwell*(.46f+stagger);
                        t.aboard=t.doors+dwell*(.66f+stagger);
                        tickets[i]=t;
                    }
                    // Door staggering can move a rider across a time bucket.
                    // Dispatch and the cumulative total must use the same instant.
                    prior[t.network*Stride+Bucket(t.aboard)+1]++;
                    int stop=!line.loop&&t.from>t.to?(line.visits-t.to)%line.visits:t.to;
                    int last=Bucket(t.arrive+calls[line.first+stop].dwell);
                    // Allow a local bus queue to run over a bucket boundary.
                    if(t.network<M)last=math.min(Buckets-1,last+1);
                    int start=Bucket(t.queue);
                    // 120 buckets fit in a byte. The scatter pass reads two
                    // bytes per ticket instead of looking up the stop again.
                    windows[i]=(ushort)(start|(last<<8));
                    if(start<=last){offsets[start]++;offsets[last+1]--;}
                }
                int size=0,count=0;
                for(int b=0;b<Buckets;b++){
                    count+=offsets[b];size+=count;offsets[b]=size;
                }
                offsets[Buckets]=size;
                activity.ResizeUninitialized(size);
                for(int i=tickets.Length-1;i>=0;i--){
                    int span=windows[i],last=span>>8;
                    for(int b=span&255;b<=last;b++)activity[--offsets[b]]=i;
                }
                for(int i=0;i<Services*Stride;i+=Stride)
                    for(int b=1;b<Buckets;b++)prior[i+b]+=prior[i+b-1];
            }
        }

        // Research-only load experiments. Defaults retain the interactive seat model.
        internal int RiderWeight=1;
        internal int[] RailSeats;

        JobHandle nextPlan;
        bool scheduled;
        internal int OverlappedPlans { get; private set; }

        ReservationJob Reservations()=>new ReservationJob{serviceDay=sim.State.Day,tariffs=sim.State.BusTariffs,services=services,regional=RealRegion.Active,scanAll=SerialReservations,
            soldOut=soldOut.AsArray(),calls=calls.AsArray(),runArrivals=runArrivals.AsArray(),
            occupied=seats.AsArray(),tickets=booked,searches=searches.AsArray()};

        IndexJob IndexReservations()=>new IndexJob{referenceQueues=Mayor.PerfReference,tickets=booked,lines=services,calls=calls.AsArray(),
            activity=activity,offsets=offsets,prior=prior,windows=windows};

        void PrepareReservations(int population,int expected){
            soldOut.Clear();
            soldOut.Resize(ReservationJob.SpanCount,NativeArrayOptions.ClearMemory);
            booked.Clear();
            if(booked.Capacity<expected)booked.Capacity=Mathf.NextPowerOfTwo(expected);
            searches.ResizeUninitialized(!SerialReservations&&expected>=8192?population:0);
        }

        void PublishReservations(){
            total=booked.Length;
            tickets=booked.AsArray();
            Unassigned=prior[Services*Stride];
            for(int i=0;i<Services;i++)unassignedLine[i]=prior[Services*Stride+1+i];
        }

        // Called only after the last traffic submission. The old vehicle and
        // stop poses stay in managed arrays while the native buffer is reused.
        // No native lookup is allowed until the next Update (or a HUD click).
        internal JobHandle SchedulePlan(int routes,int population,NativeArray<Citizen> residents,
            NativeArray<int> riders,NativeArray<Tile> map,NativeArray<Site> sites,int size,JobHandle ledger){
            if(sim.mobility!=null||sim.Revision!=revision || topology!=routes || SerialReservations || population<1 ||
               RiderWeight!=1 || RailSeats!=null || !buses.HaveFlow(lines,busFlow))return ledger;
            int capacity=seats.Length;
            seats.Clear();seats.Resize(capacity,NativeArrayOptions.ClearMemory);
            PrepareReservations(population,total);
            var job=Reservations();
            var index=IndexReservations();
            nextPlan=buses.ScheduleFlows(busFlow,services,job.runArrivals,map,sites,ledger);
            job.people=residents;job.riders=riders;job.sites=sites;job.size=size;job.count=population;job.serviceDay=sim.State.Day+1;
            nextPlan=job.ScheduleSearch(nextPlan);
            nextPlan=job.Schedule(nextPlan);
            nextPlan=sim.ScheduleVenues(job,map,nextPlan);
            nextPlan=index.Schedule(nextPlan);
            scheduled=true;
            return nextPlan;
        }

        internal void Plan(int routes)
        {
            if(scheduled){
                nextPlan.Complete();
                nextPlan=default;scheduled=false;
                buses.PublishFlows(lines,busFlow);
                revision++;now=-1;
                PublishReservations();
                OverlappedPlans++;
            }
            if(sim.Revision==revision&&topology==routes)return;
            topology=routes;revision=sim.Revision;now=-1;total=Unassigned=0;
            Array.Clear(unassignedLine,0,Services);
            int size=0,fleet=0;
            calls.Clear();runArrivals.Clear();
            buses.Timetables(lines,busFlow);
            for(int i=0;i<Services;i++){
                if(i>=M)lines[i]=i<S?metro.Timetable(i-M):rail.Timetable(i-S);
                var l=lines[i];
                if(l==null){services[i]=default;continue;}
                int capacity=i>=S && RailSeats!=null && RailSeats[i-S]>0?RailSeats[i-S]:l.seats;
                var line=new RunInfo{fleet=l.fleet,seats=capacity,
                    elevated=i<M||i>=R?0:i<S?metro.Lines[i-M].elevated:rail.Lines[i-S].elevated,
                    riderWeight=RiderWeight,loop=l.loop,period=l.period,interval=l.Interval,
                    stops=l.stops.Length,visits=l.arrival.Length,first=calls.Length,words=(capacity+63)/64,offset=size,
                    runCount=l.ScheduledRuns,firstRun=l.firstRun,times=runArrivals.Length};
                if(line.runCount>0){
                    // One contiguous copy per line. Irregular runs can extend
                    // past both ends of the day, including wrapped journeys.
                    int entries=line.runCount*line.visits;
                    // Leave room for an earlier finish on a less congested
                    // day. Its extra runs must never overlap the next line.
                    int reserved=l.runArrivals.Length;
                    runArrivals.Resize(line.times+reserved,NativeArrayOptions.UninitializedMemory);
                    NativeArray<float>.Copy(l.runArrivals,0,runArrivals.AsArray(),line.times,entries);
                    size+=line.words*reserved;
                }else size+=line.words*line.visits*(2*l.fleet+CeilToInt(1440/l.Interval)+2);
                int signature=i+1;
                foreach(int platform in l.stops)signature=unchecked(signature*31+platform);
                line.revision=unchecked((i<M?buses.Lines[i].signature:signature)*31+line.fleet);
                services[i]=line;fleet+=line.fleet;
                for(int j=0;j<line.visits;j++)
                    calls.Add(new TimetableEntry{stop=j<line.stops?l.stops[j]:-1,arrival=l.arrival[j],dwell=l.dwell[j]});
            }
            manifest.ResizeUninitialized(fleet);waiting.ResizeUninitialized(calls.Length);
            seats.Clear();seats.Resize(size,NativeArrayOptions.ClearMemory);
            int expected=(sim.Stats.BusRiders+sim.Stats.MetroRiders+sim.Stats.TrainRiders)*2;
            PrepareReservations(sim.Stats.Population,expected);
            ReserveEvents();
            PlanEntries();
            sim.ReservePassengers(Reservations());
            PlanDetours();
            IndexReservations().Run();
            PublishReservations();
        }

        // One contiguous manifest per timetable. Keep the ticket scan in
        // Burst and only hand the small per-vehicle totals to the renderers.
        struct Manifest
        {
            public ulong occupied;
            public int load,entered,exited;
        }
        NativeList<Manifest> manifest=new NativeList<Manifest>(Allocator.Persistent);
        NativeList<int> waiting=new NativeList<int>(Allocator.Persistent);
        NativeArray<int2> dispatchLines=new NativeArray<int2>(Services,Allocator.Persistent);

        [BurstCompile(CompileSynchronously=true)]
        struct DispatchJob : IJob
        {
            [ReadOnly] public NativeArray<Ticket> tickets;
            [ReadOnly] public NativeArray<int> activity;
            [ReadOnly] public NativeArray<RunInfo> services;
            [ReadOnly] public NativeArray<TimetableEntry> calls;
            [ReadOnly] public NativeArray<float> busMinutes;
            public NativeArray<Manifest> manifest;
            public NativeArray<int> waiting;
            public NativeArray<int2> lines;
            [ReadOnly] public NativeArray<int> offsets;
            [ReadOnly] public NativeArray<ushort> windows;
            public int bucket;
            public float minute;

            public void Execute(){
                int next=0,earliest=bucket;
                for(int i=0;i<Services;i++){
                    if(i<M)for(int j=0;j<services[i].fleet;j++)
                        earliest=math.min(earliest,Bucket(busMinutes[i*BusNetwork.MaxFleet+j])+1);
                    lines[i]=new int2(next,0);
                    next+=services[i].fleet;
                }
                for(int i=0;i<manifest.Length;i++)manifest[i]=default;
                for(int i=0;i<waiting.Length;i++)waiting[i]=0;
                // A bus ticket already extends one bucket beyond its stop.
                // For longer delays also visit expired tickets, once each at
                // their final indexed bucket, without replaying rail service.
                for(int scan=earliest;scan<=bucket;scan++)
                for(int p=offsets[scan];p<offsets[scan+1];p++){
                    int id=activity[p];
                    if(scan!=bucket&&(windows[id]>>8)!=scan)continue;
                    var t=tickets[id];
                    if(scan!=bucket&&t.network>=M)continue;
                    if(minute<t.queue)continue;
                    var l=services[t.network];
                    int2 line=lines[t.network];
                    int index=line.x+t.vehicle;
                    var vehicle=manifest[index];
                    float clock=t.network<M?busMinutes[t.network*BusNetwork.MaxFleet+t.vehicle]:minute;
                    if(clock<t.aboard){
                        waiting[l.first+t.from]++;
                        if(Bucket(t.aboard)<bucket){line.y--;lines[t.network]=line;}
                    }
                    else{
                        if(Bucket(t.aboard)==bucket){line.y++;lines[t.network]=line;}
                        if(clock<t.exit){
                            vehicle.load++;
                            if(t.seat<64)vehicle.occupied|=1UL<<t.seat;
                        }
                    }
                    int a=t.from,b=t.to;
                    if(!l.loop&&a>b){a=l.visits-a;b=(l.visits-b)%l.visits;}
                    // Mono compared the unrounded end of the dwell interval.
                    // A float sum can round down onto the sampled minute.
                    if(clock>=t.doors&&clock<(double)t.doors+calls[l.first+a].dwell)vehicle.entered++;
                    if(clock>=t.arrive&&clock<(double)t.arrive+calls[l.first+b].dwell)vehicle.exited++;
                    manifest[index]=vehicle;
                }
            }
        }

        internal void Dispatch(float minute,int routes)
        {
            Plan(routes);
            if(minute==now)return;
            if(manifest.Length==0){now=minute;return;}
            for(int i=0;i<M;i++){
                var line=lines[i];if(line==null)continue;
                for(int k=0;k<line.fleet;k++){
                    int key=i*BusNetwork.MaxFleet+k;
                    var oldPose=buses.Lines[i].poses[k];
                    float before=busMinutes[key];
                    busMinutes[key]=buses.AdvanceCoach(i,line,k,before,minute-now,minute);
                    if(oldPose.stop>=0)StopDeparture(i,k,oldPose,minute,before);
                }
            }
            PublishDispatch(minute);
        }

        void PublishDispatch(float minute)
        {
            VisitorLoad=0;
            int bucket=Bucket(minute);
            new DispatchJob{busMinutes=busMinutes,offsets=offsets,windows=windows.AsArray(),bucket=bucket,minute=minute,
                tickets=tickets,activity=activity.AsArray(),services=services,calls=calls.AsArray(),
                manifest=manifest.AsArray(),waiting=waiting.AsArray(),lines=dispatchLines}.Run();
            for(int i=0;i<Services;i++){
                var line=lines[i];if(line==null)continue;
                int2 info=dispatchLines[i];
                line.boarded=prior[i*Stride+bucket]+info.y;
                int first=services[i].first;
                for(int j=0;j<line.waiting.Length;j++)line.waiting[j]=waiting[first+j];
                for(int j=0;j<line.fleet;j++){
                    var vehicle=manifest[info.x+j];
                    line.load[j]=vehicle.load;line.occupied[j]=vehicle.occupied;
                    line.entered[j]=vehicle.entered;line.exited[j]=vehicle.exited;
                }
                if(line.standing!=null)DispatchEntries(i,minute);
                else EventManifest(i,minute);
                if(sim.mobility!=null)DispatchDetours(i,minute);
                if(i<M)buses.Dispatch(i,line);
                else if(i<S)metro.Dispatch(i-M,line,minute);
                else rail.Dispatch(i-S,line,minute);
            }
            now=minute;
        }

        internal bool RiderOn(int network,int vehicle,out Ticket rider)
        {
            int b=VehicleBucket(network,vehicle);
            for(int p=offsets[b];p<offsets[b+1];p++){
                var r=tickets[activity[p]];
                if(r.network==network&&r.vehicle==vehicle&&r.Phase(RideMinute(r,now))==RidePhase.Riding){rider=r;return true;}
            }
            rider=default;return false;
        }
    }
}
