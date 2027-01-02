using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class CitySim
    {
        internal void ScanStreets(StreetCandidatesJob job,NativeList<int2> candidates,int limit){
            job.people=residents;
            using var found=new NativeStream((job.words+StreetCandidatesJob.Batch-1)/StreetCandidatesJob.Batch,Allocator.TempJob);
            job.found=found.AsWriter();
            var scan=job.Schedule(found.ForEachCount,1);
            new StreetBandsJob{found=found.AsReader(),candidates=candidates,limit=limit}.Schedule(scan).Complete();
        }

        // Reservation can change the length of a commute. Index only the
        // final schedule and join before parking starts reading the drivers.
        internal int IndexStreetTrips(ref NativeArray<ulong> masks,bool hasParking){
            ScheduleStreetTrips(ref masks,hasParking,out int words).Complete();
            return words;
        }

        internal JobHandle ScheduleStreetTrips(ref NativeArray<ulong> masks,bool hasParking,out int words){
            words=(living+63)/64;
            if(words==0)return default;
            int needed=words*(StreetScheduleJob.Periods+2);
            if(!masks.IsCreated||masks.Length<needed){
                if(masks.IsCreated)masks.Dispose();
                masks=new NativeArray<ulong>(math.ceilpow2(needed),Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
            }
            var job=new StreetScheduleJob{
                people=residents,count=living,masks=masks,words=words,hasParking=hasParking
            };
            if(words>=128)return job.Schedule(words,32);
            job.Run(words);
            return default;
        }
    }

    [BurstCompile(CompileSynchronously=true)]
    internal struct StreetScheduleJob : IJobParallelFor
    {
        internal const int Periods=48;
        [ReadOnly] public NativeArray<Citizen> people;
        public int count,words;
        public bool hasParking;
        // One column per group of 64 residents. Each iteration owns the
        // same word in the half-hour, optional parking and taxi rows.
        [NativeDisableParallelForRestriction] public NativeArray<ulong> masks;

        // Each bit represents a half-hour in which a person could be on
        // the street. Overlapping legs still create only one candidate.
        static ulong Range(int start,int end){
            int first=math.max(0,start/30),last=math.min(Periods-1,(end-1)/30);
            if(last<first)return 0;
            return (1UL<<(last+1))-(1UL<<first);
        }
        static ulong Visit(Outing o)=>o.Valid&&o.Walk>0?
            Range(o.Depart,o.Start)|Range(o.End,o.Return):0;

        public void Execute(int word){
            for(int b=0;b<Periods;b++)masks[b*words+word]=0;
            int start=word*64,end=math.min(count,start+64);
            ulong drivers=0,taxis=0;
            for(int i=start;i<end;i++){
                var c=people[i];
                ulong resident=1UL<<(i-start);
                ulong bits=Visit(c.Shopping)|Visit(c.LeisureTrip)|Visit(c.Duty)|Visit(c.Pickup);
                var fan=c.match;
                if(fan.mode!=0)bits|=Range(fan.Depart,fan.arrive)|Range(fan.leave,fan.Return);
                if(!c.RidingToSchool&&c.Commute!=0&&c.Daytime!=c.Home){
                    if(hasParking&&c.Travel==TravelMode.Car)drivers|=resident;
                    if(c.Travel==TravelMode.Taxi&&(uint)c.Daytime<Grid.Count&&(uint)c.Home<Grid.Count)taxis|=resident;
                    bits|=Range(c.Visit.Emergency?c.Visit.Dispatch:c.RoadArrival-c.Outbound,c.RoadArrival);
                    bits|=Range(c.RoadDeparture,c.RoadDeparture+c.ReturnTime);
                }
                for(;bits!=0;bits&=bits-1)masks[math.tzcnt(bits)*words+word]|=resident;
            }
            if(hasParking)masks[Periods*words+word]=drivers;
            masks[(Periods+1)*words+word]=taxis;
        }
    }

    // Compact a time bucket down to visible journey candidates before
    // crossing back into managed code. Preserve the original population
    // order for ties and leave garage choreography to the parking model.
    [BurstCompile(CompileSynchronously=true)]
    internal struct StreetCandidatesJob : IJobParallelFor
    {
        internal const int Batch=128;
        [ReadOnly] public NativeArray<Citizen> people;
        [ReadOnly] public NativeArray<Ticket> tickets;
        [ReadOnly] public NativeArray<RunInfo> services;
        [ReadOnly] public NativeArray<TimetableEntry> calls;
        [ReadOnly] public NativeArray<ulong> masks;
        [WriteOnly] public NativeStream.Writer found;
        public int first,words;
        public float hour;
        public float2 focus;
        public bool parking,local,regionActive;
        public int cutaway;

        public static int Band(float dx,float dz)=>math.min(47,(int)(math.sqrt(dx*dx+dz*dz)/28));

        public void Execute(int batch){
            found.BeginForEachIndex(batch);
            float minute=hour*60;
            // Ascending words and low bits preserve the original population
            // order even when workers completed in a different order.
            for(int word=batch*Batch,limit=math.min(words,word+Batch);word<limit;word++)
            for(ulong bits=masks[first+word];bits!=0;bits&=bits-1){
                int index=word*64+math.tzcnt(bits);
                var c=people[index];
                if(!Transit.StreetTrip(ref c,hour,out int a,out int b,out float t,out var outing,regionActive))continue;
                float dx=(a%N+(b%N-a%N)*t)*Size-focus.x;
                float dz=(a/N+(b/N-a/N)*t)*Size-focus.y;
                if(!outing.Valid&&c.Booking!=0&&Passengers.FindAt(tickets,c,b==c.Home,minute,out var ride)){
                    var phase=ride.Phase(minute);
                    if(phase==RidePhase.Riding)continue;
                    if(phase==RidePhase.Waiting||phase==RidePhase.Boarding||phase==RidePhase.Alighting||phase==RidePhase.Transfer){
                        // A closed underground platform cannot contribute street actors.
                        int at=phase==RidePhase.Alighting?ride.to:ride.from;
                        var service=services[ride.network];
                        if(local&&phase!=RidePhase.Transfer&&ride.network>=Passengers.M&&ride.network<Passengers.R&&
                            ride.network!=cutaway && (service.elevated&(1<<at))==0)continue;
                        int stop=calls[service.first+at].stop;
                        dx=stop%N*Size-focus.x;dz=stop/N*Size-focus.y;
                    }else if(local&&(phase==RidePhase.ToStop||phase==RidePhase.LastWalk)){
                        // Rank the walk between the building and its stop, not
                        // a fraction of the entire cross-city transit journey.
                        bool last=phase==RidePhase.LastWalk;
                        int stop=calls[services[ride.network].first+(last?ride.to:ride.from)].stop;
                        int start=last?stop:a,end=last?b:stop;
                        float u=math.saturate(last?(minute-ride.clear)/(ride.finish-ride.clear):
                            (minute-ride.start)/(ride.queue-ride.start));
                        dx=(start%N+(end%N-start%N)*u)*Size-focus.x;
                        dz=(start/N+(end/N-start/N)*u)*Size-focus.y;
                        // Reserve close candidate priority for real ticket
                        // holders in the first or last 20 seconds at the stairs.
                        float since=last?minute-ride.clear:ride.queue-minute;
                        if(ride.network>=Passengers.M&&ride.network<Passengers.R&&since>=0&&since<.33334f&&
                           dx*dx+dz*dz<80*80){
                            float priority=math.lerp(.53f,1f,since*3f);
                            dx*=priority;dz*=priority;
                        }
                    }
                }
                int band=Band(dx,dz);
                if(parking&&!outing.Valid&&c.Travel==TravelMode.Car)band=~band;
                found.Write(new int2(index,band));
            }
            found.EndForEachIndex();
        }
    }

    // Join the batches in population order. The pool holds a limited number
    // of trips, so drop those beyond the band where the nearest ones fill it.
    // Garage choreography can move a driver to another band. Keep them all.
    [BurstCompile(CompileSynchronously=true)]
    internal struct StreetBandsJob : IJob
    {
        internal const int Bands=48;
        public NativeStream.Reader found;
        public NativeList<int2> candidates;
        public int limit;
        public void Execute(){
            candidates.Clear();
            var totals=new NativeArray<int>(Bands,Allocator.Temp);
            for(int batch=0;batch<found.ForEachCount;batch++)
                for(int left=found.BeginForEachIndex(batch);left>0;left--){
                    var entry=found.Read<int2>();
                    if(entry.y>=0)totals[entry.y]++;
                }
            int last=0;
            for(int sum=totals[0];sum<limit&&last<Bands-1;)sum+=totals[++last];
            for(int batch=0;batch<found.ForEachCount;batch++)
                for(int left=found.BeginForEachIndex(batch);left>0;left--){
                    var entry=found.Read<int2>();
                    if(entry.y<=last)candidates.Add(entry);
                }
        }
    }

    // One segment per booked departure. A journey retains this small buffer
    // for the lifetime of the pooled actor, including reversals and edits.
    internal struct RideSpan
    {
        public const int Limit=3;
        internal int board,alight;
        internal Ticket ride;
        internal Vector3 door,platform,landing,queueStep,shelter;
        internal Color32 color;
    }

    // All residents have a schedule. Only nearby, active journeys need a polyline
    // and an instance. Moving the camera never changes a resident's clock or ID.
    public sealed partial class Transit : IDisposable
    {
        internal delegate bool Route(Citizen person,bool returning,List<Vector3> path,RideSpan[] rides);
        // Leave room in each instanced batch for through traffic and the pinned actor.
        const int BaseCapacity=576,Capacity=1022-ThroughTraffic.Limit;
        internal const int DrawCapacity=Capacity+ThroughTraffic.Limit;
        int budget=BaseCapacity,lastCutaway=-1;
        float frameCost=.0167f;
        internal int JourneyBudget=>budget;
        internal int ActiveJourneys=>active.Count;
        readonly CitySim sim;
        readonly Route route;
        internal Func<int,int,List<Vector3>,bool> OutingRoute,SchoolRoute;

        // Transit bookings and parking stay attached to the commute. An
        // additional excursion is a separate journey, always on foot.
        internal static bool StreetTrip(ref Citizen c,float hour,out int from,out int to,out float progress,out Outing outing) =>
            StreetTrip(ref c,hour,out from,out to,out progress,out outing,RealRegion.Active);

        // Burst jobs receive the map mode as data from the main thread.
        internal static bool StreetTrip(ref Citizen c,float hour,out int from,out int to,out float progress,out Outing outing,bool regionActive)
        {
            outing=default;
            c=c.ForTrip(hour);
            if(c.RoadTrip(hour,out from,out to,out progress))return (regionActive||!c.Visit.Parked(hour*60))&&!c.RidingToSchool&&c.Daytime!=c.Home;
            if(!c.OutingTrip(hour,out from,out to,out progress))return false;
            outing=c.CurrentOuting(hour);
            return outing.Valid&&from!=to;
        }
        internal readonly ParkingBook Parking;
        internal int Draft=-1,CutGarage=-1,TopDeck;
        readonly Material material,platformMaterial;
        internal int Cutaway=-1;
        readonly int[] platformCounts=new int[TransitModels.Count];
        readonly Matrix4x4[][] platformCrowd=new Matrix4x4[TransitModels.Count][];
        readonly Passengers passengers;
        readonly Mesh[] models;
        internal Mesh[] IndoorModels=>models;
        readonly int[] counts = new int[TransitModels.Count];
        readonly Matrix4x4[][] instances = new Matrix4x4[TransitModels.Count][];
        readonly Plane[] planes = new Plane[6];
        readonly Watercraft boats;
        public bool[] BusLanes {get;set;}
        public int VesselCount=>boats.Count;
        public bool LocateVessel(int index,out Vector3 position)=>boats.Locate(index,out position);
        internal readonly StreetIndex Street=new StreetIndex();
        // Reuse the submitted poses, not every simulated trip. An actor that was
        // off screen or changed travel mode still needs a clear space to enter.
        readonly Dictionary<int,(StreetKind kind,Vector3 position,Vector3 shift)> visibleLastFrame=new(DrawCapacity+1);
        readonly Other[] arrivals=new Other[DrawCapacity+1];
        int arrivalCount;
        internal void BeginFrame(){
            visibleLastFrame.Clear();
            for(int i=0;i<Street.Count;i++){
                ref var a=ref Street.Items[i];
                if(a.Id!=0 && (a.Kind==StreetKind.Driver || a.Kind==StreetKind.Walker))
                    visibleLastFrame[a.Id]=(a.Kind,a.Position,a.PassingShift);
            }
            PreparePedestrians();
            Street.Count=0;Street.Traffic=null;
        }

        sealed class Journey
        {
            public readonly List<Vector3> path=new List<Vector3>(48);
            public readonly List<float> meters=new List<float>(48);
            public int id,home,member,stamp;
            public bool returning;
            public float length,scheduledSpeed;
            internal readonly RoadMotion drive=new RoadMotion();
            internal JunctionNetwork stopNetwork;
            internal bool PrepareStops(JunctionNetwork signals){
                if(id==0||driveCost.Count==0||stopNetwork==signals)return false;
                signals.Collect(path,meters,drive.stops);
                stopNetwork=signals;
                return true;
            }
            internal readonly WalkSignals walk=new WalkSignals();
            // Prefix cost represents travel time. Tight bends cost more per
            // metre than a straight. Reuse it across frames and route queries.
            readonly List<float> driveCost=new List<float>(48);
            float scheduledLength;
            internal void ReviewRoad(Transit city,bool empty){
                if(booked||driveCost.Count<2)return;
                int before=path.Count;
                int stop=empty&&pickup>0?pickup:driveCost.Count-1;
                if(!city.Divert(drive,path,meters,stop,driveCost))return;
                if(stop==pickup)pickup+=path.Count-before;
                length=meters[driveCost.Count-1];stopNetwork=city.junctions;
            }
            readonly Passengers riders;
            readonly ParkingBook parking;
            ParkingVisit origin,destination;
            TaxiFare fare;
            int pickup;
            bool booked;
            readonly RideSpan[] rides=new RideSpan[RideSpan.Limit];
            public Journey(Passengers riders,ParkingBook parking){this.riders=riders;this.parking=parking;}
            Outing outing;
            int address;
            public bool Matches(int lot,bool back,Outing next)=>address==lot&&returning==back&&outing.Valid==next.Valid&&
                (!next.Valid||outing.Lot==next.Lot&&outing.Start==next.Start&&outing.Shopping==next.Shopping);
            public void Plan(Transit owner,Citizen c,int slot,bool back,Outing next)
            {
                address=c.Daytime;id=c.Id;member=slot;home=c.Home;returning=back;
                stopNetwork=null;meters.Clear();walk.Clear();length=0;drive.live=false;driveCost.Clear();resume=0;
                outing=next;fare=default;pickup=0;
                bool cyclingWithChild=c.BikeEscort&&c.OnDutyTrip(outing);
                bool schoolCar=c.SchoolDrive(outing);
                if(schoolCar){
                    origin=destination=null;booked=false;
                    if(owner.SchoolRoute==null||!owner.SchoolRoute(back?outing.Lot:home,back?home:outing.Lot,path))return;
                }else if(cyclingWithChild){
                    // Use the pupil's bike lanes and household door in both directions.
                    origin=destination=null;booked=false;
                    if(!owner.sim.TryResident(home,c.Companion-1,out var pupil)||pupil.Travel!=TravelMode.Bicycle||
                        !owner.route(pupil,back,path,rides))return;
                }else if(!outing.Valid&&!back&&c.Companion<0&&c.Travel==TravelMode.Walk&&owner.OutingRoute!=null){
                    origin=destination=null;booked=false;
                    if(!owner.OutingRoute(home,c.School,path)&&!owner.route(c,back,path,rides))return;
                }else if(outing.Valid){
                    origin=destination=null;booked=false;
                    int source=c.DepartureLot(outing);
                    int from=back?outing.Lot:source,to=back?source:outing.Lot;
                    if(owner.OutingRoute==null||!owner.OutingRoute(from,to,path))return;
                }else{
                    origin=c.Travel==TravelMode.Car?parking.Stay(id,!back):null;
                    if(origin?.Missed==true)origin=null;
                    destination=c.Travel==TravelMode.Car?parking.Stay(id,back):null;
                    if(!owner.route(c,back,path,rides))return;
                    booked=rides[0].board>=0;
                    if(c.Travel==TravelMode.Taxi){
                        fare=owner.taxiDesk.Booking(c.Id,back);
                        if(fare.Number!=0 && owner.TaxiApproach!=null)
                            pickup=owner.TaxiApproach(fare.PreviousLot,back?c.Daytime:home,path);
                    }
                }
                if(booked)for(int i=0;i<c.LegCount;i++){
                    ref var leg=ref rides[i];
                    leg.door=riders.Pose(leg.ride,leg.ride.aboard).door;
                    leg.platform=riders.Platform(leg.ride,false);
                    leg.shelter=leg.queueStep=Vector3.zero;
                    if(leg.ride.network<Passengers.M && leg.ride.queuePlace%13>0){
                        var bus=riders.Pose(leg.ride,leg.ride.aboard);
                        if(leg.ride.queuePlace>=3&&leg.ride.queuePlace<=4){
                            var side=new Vector3(bus.forward.z,0,-bus.forward.x);
                            var step=side*(.68f*Sign(Vector3.Dot(side,bus.door-bus.center)));
                            var spot=leg.platform+step;
                            if(owner.sim.Geometry.Dry(spot)&&owner.sim.Geometry.Check(leg.platform,spot))leg.shelter=step;
                        }
                        float ahead=Vector3.Dot(leg.door-leg.platform,bus.forward);
                        var end=leg.platform+bus.forward*Clamp(ahead,-.66f,.66f);
                        if(owner.sim.Geometry.Dry(end)&&owner.sim.Geometry.Check(leg.platform,end))
                            leg.queueStep=end-leg.platform;
                    }
                    leg.landing=riders.Platform(leg.ride,true);
                }
                if(booked)riders.StationPaths(path,rides,c.LegCount);
                if(outing.Valid?!cyclingWithChild&&!schoolCar:!c.MotorTrip&&c.Travel!=TravelMode.Bicycle)
                    walk.Route(riders.RoadSignals,owner.sim.Geometry,path,rides,booked?c.LegCount:0);
                meters.Add(0);
                for(int j=1;j<path.Count;j++){
                    length+=Vector3.Distance(path[j-1],path[j]);
                    meters.Add(length);
                }
                walk.Distances(meters);scheduledLength=length;
                if((schoolCar||!outing.Valid&&c.MotorTrip)&&!booked&&length>1){
                    driveCost.Add(0);
                    float previous=.6f;
                    for(int j=1;j<path.Count;j++){
                        float turn=.6f;
                        if(j+1<path.Count){
                            var incoming=(path[j]-path[j-1]).normalized;
                            var outgoing=(path[j+1]-path[j]).normalized;
                            turn=Clamp01(1-Vector3.Dot(incoming,outgoing));
                        }
                        driveCost.Add(driveCost[j-1]+(meters[j]-meters[j-1])*(1+.58f*(previous+turn)));
                        previous=turn;
                    }
                    // Looking for a space is part of the drive. It meets the
                    // same signals and queues as the road before it.
                    if(destination?.Away==true){
                        destination.SearchRoute(path[^1],path);
                        for(int j=meters.Count;j<path.Count;j++)meters.Add(meters[j-1]+Vector3.Distance(path[j-1],path[j]));
                    }
                }
            }
            // Still in traffic when the space is due. Finish the drive first,
            // unless too little of the walk would be left to catch up.
            internal bool Behind(in StreetActor a,float minute){
                if(destination==null||a.Parking!=ParkingPhase.Entering||meters[^1]-drive.progress<.5f||
                   minute-destination.Approach>.6f*destination.walkIn)return false;
                destination.late=Max(0,minute-destination.Approach);
                return true;
            }
            internal void OnTime(){if(destination!=null)destination.late=0;}

            // Blend adjacent headings around corners without cutting across
            // the pavement. Position, picking and footfalls stay on the path.
            Vector3 Heading(int k,float d,float reach,int first,int last){
                var segment=path[k]-path[k-1];
                float span=meters[k]-meters[k-1];
                if(span<.0001f)return segment;
                var heading=segment/span;
                float radius=Min(reach,span*.5f);
                if(k>first+1 && d-meters[k-1]<radius){
                    var before=(path[k-1]-path[k-2]).normalized;
                    heading=Vector3.Lerp(heading,before,.5f*(1-SmoothStep(0,1,(d-meters[k-1])/radius)));
                }else if(k<last && meters[k]-d<radius){
                    var after=(path[k+1]-path[k]).normalized;
                    heading=Vector3.Lerp(heading,after,.5f*(1-SmoothStep(0,1,(meters[k]-d)/radius)));
                }
                return heading;
            }

            // A traveler waiting indoors has no street pose until their
            // scheduled exit. Never bypass physical queues, parking, a time
            // rewind, or an explicit request to track the resident.
            float sampled,resume;
            // Bookings can query the live fleet and outings can update family
            // clearance caches. A driver between lots reads only trip times.
            internal bool IndependentTrip(float minute)=>!booked&&!outing.Valid&&member<CitySim.GuestBase&&
                (origin==null||minute>=origin.Clear)&&(destination==null||minute<destination.Enter);
            public bool SampleCrowd(CitySim sim,float hour,out StreetActor actor,out float gait)
            {
                float minute=hour*60;
                if(!walk.Active&&!drive.live&&minute>=sampled&&minute<resume){
                    actor=default;gait=0;return false;
                }
                bool found=Sample(sim,hour,out actor,out gait);
                sampled=minute;
                resume=found&&origin==null&&destination==null?actor.ResumeMinute:0;
                return found;
            }

            public bool Sample(CitySim sim,float hour,out StreetActor actor,out float gait)
            {
                actor=default;gait=0;
                if(length<.05f||!sim.TravelerAt(home,member,out var c)||c.Id!=id||
                    !StreetTrip(ref c,hour,out _,out var to,out float progress,out var trip)||!Matches(c.Daytime,c.BackTo(to,trip),trip))return false;
                float minute=hour*60;
                int index=0;
                if(booked)while(index+1<c.LegCount&&riders.RideMinute(rides[index].ride,minute)>=rides[index].ride.clear)index++;
                ref var leg=ref rides[index];
                var ticket=leg.ride;
                Vector3 door=leg.door,platform=leg.platform,landing=leg.landing;
                int board=leg.board,alight=leg.alight;
                float rideMinute=booked?riders.RideMinute(ticket,minute):minute;
                RidePhase phase=booked?ticket.Phase(rideMinute):RidePhase.None;
                float speed=length/(60*(outing.Valid?outing.Walk:returning?c.ReturnTime:c.Outbound));
                float d=length*progress;
                if(origin!=null||destination!=null){
                    float start=origin?.Clear??(returning?c.RoadDeparture:c.RoadArrival-c.Outbound);
                    float finish=destination?.Enter??(returning?c.RoadDeparture+c.ReturnTime:c.RoadArrival);
                    d=length*InverseLerp(start,finish,minute);
                    speed=length/(Max(.01f,finish-start)*60);
                }
                float resumeMinute=0;
                bool duty=c.OnDutyTrip(outing);
                bool escort=duty&&c.Companion>0;
                bool accompanied=!outing.Valid&&!returning&&c.Companion<0;
                bool ridingBike=escort&&c.BikeEscort||!outing.Valid&&c.Travel==TravelMode.Bicycle;
                bool family=c.ParkPartner!=0&&outing.Valid&&!outing.Shopping&&!duty&&outing.Start==c.LeisureTrip.Start;
                // Both members use the guardian's departure phase and pace.
                int phaseId=family&&c.ParkPartner<0?-c.ParkPartner:id;
                float onFoot=family?.74f:ridingBike&&(escort||accompanied)?3.8f:duty&&c.SiteDuty?1.25f:escort&&!returning?.86f*.86f:.86f*(c.Age>=65?.79f:c.Age<18?.86f:1);
                if(booked){
                    // Leave the entrance in time to join the exact scheduled
                    // queue. Transfers start at the previous platform, with
                    // no changes to the manifest or the boarding window.
                    if(phase==RidePhase.ToStop || phase==RidePhase.Transfer){
                        float from=index==0?0:meters[rides[index-1].alight];
                        float span=Max(0,meters[board]-from);
                        float leave=index==0?Max(ticket.start,ticket.queue-span/(60*onFoot)):ticket.start;
                        d=Lerp(from,meters[board],InverseLerp(leave,ticket.queue,minute));
                        if(minute<leave){speed=0;resumeMinute=leave;}
                        else speed=span/(60*Max(.001f,ticket.queue-leave));
                    }else if(phase==RidePhase.LastWalk){
                        float span=length-meters[alight];
                        float arrive=Min(ticket.finish,ticket.clear+span/(60*onFoot));
                        d=Lerp(meters[alight],length,InverseLerp(ticket.clear,arrive,minute));
                        if(minute>=arrive){speed=0;resumeMinute=ticket.finish;}
                        else speed=span/(60*Max(.001f,arrive-ticket.clear));
                    }else d=meters[board];
                }
                bool drive=driveCost.Count>0;
                float dropoff=fare.Arrival;
                // Spend spare timetable time at the endpoints. A short walk
                // with a long departure window needn't be a slow shuffle.
                // Use a stable share per resident so departures stay staggered.
                if(fare.Number>0&&drive){
                    // Both legs share one physical body and one cumulative
                    // distance. The driver holds the curb briefly at pickup.
                    float total=driveCost[driveCost.Count-1];
                    float stop=driveCost[pickup]/total;
                    bool empty=minute<fare.Pickup;
                    float begin=empty?fare.Dispatched:fare.Pickup;
                    dropoff=fare.Dropoff(length*(1-stop));
                    float end=Max(begin+.01f,(empty?fare.Pickup:dropoff)-.12f);
                    float fraction=InverseLerp(begin,end,minute);
                    float a=empty?0:stop,b=empty?stop:1;
                    d=length*Lerp(a,b,fraction);
                    speed=minute<=begin||minute>=end?0:length*(b-a)/(60*(end-begin));
                    if(minute<fare.Dispatched)resumeMinute=fare.Dispatched;
                    else if(minute>=dropoff)resumeMinute=fare.Arrival;
                }else if(!booked && !c.Visit.Emergency && speed>.001f){
                    float cruise=drive?3.6f:onFoot;
                    float fraction=Clamp(speed/cruise*(drive?scheduledLength/length:1),drive?.065f:.04f,1f);
                    // Drivers spend it before leaving, so that they never stand in
                    // the lane until their parking manoeuvre is due.
                    float start=(1-fraction)*(c.SchoolDrive(outing)?(returning?0:1):(escort&&!returning||accompanied||destination!=null)?1:(.15f+.7f*(Geo.Hash((uint)phaseId)%101)/100f));
                    float t=(d/length-start)/fraction;
                    if(t<0 || t>1){
                        // Use the same timetable as parking and daily routines.
                        // Skip only to the next boundary, never past a booking.
                        float finish=outing.Valid?(returning?outing.Return:outing.Start):destination?.Enter??(returning?c.RoadDeparture+c.ReturnTime:c.RoadArrival);
                        resumeMinute=t<0?finish-(1-start)*length/(speed*60):finish;
                    }
                    t=Clamp01(t);
                    float ramp=Min(.085f,drive?3f/scheduledLength:.55f/length);
                    float end=1-t;
                    d=length*(t<ramp?.5f*t*t/ramp:end<ramp?1-ramp-.5f*end*end/ramp:t-.5f*ramp)/(1-ramp);
                    speed*=Min(1,Min(t,end)/ramp)/(fraction*(1-ramp));
                }
                // Keep a wheelbase of clearance in single file on the outbound leg.
                if(ridingBike&&escort&&!returning)d=Max(0,d-2.35f);
                var prefix=drive?driveCost:meters;
                float cost=drive?d*prefix[prefix.Count-1]/length:d;
                int k=prefix.BinarySearch(cost);
                k=Clamp(k<0?~k:k,1,prefix.Count-1);
                float u=InverseLerp(prefix[k-1],prefix[k],cost);
                if(drive){
                    d=Lerp(meters[k-1],meters[k],u);
                    speed*=prefix[prefix.Count-1]/length*(meters[k]-meters[k-1])/Max(.0001f,prefix[k]-prefix[k-1]);
                }
                Vector3 p=Vector3.Lerp(path[k-1],path[k],u);
                int first=phase==RidePhase.LastWalk?alight:phase==RidePhase.Transfer?rides[index-1].alight:0;
                int last=phase==RidePhase.ToStop||phase==RidePhase.Transfer?board:prefix.Count-1;
                Vector3 dir=Heading(k,d,drive?2.3f:.38f,first,last);
                float tap=0;
                bool riding=phase==RidePhase.Riding;
                // Advance a single position as the doors open. The reserved
                // departure and first point of the boarding path stay continuous.
                if(phase==RidePhase.Waiting||phase==RidePhase.Boarding){
                    float t=InverseLerp(Max(ticket.queue,ticket.doors),ticket.enter,rideMinute);
                    float step=SmoothStep(0,1,t);
                    platform+=leg.queueStep*step;
                    d+=step*leg.queueStep.magnitude;
                }
                if(phase==RidePhase.Waiting){
                    p=platform;dir=door-p;speed=0;
                    if(rideMinute>ticket.doors&&ticket.enter>ticket.doors&&leg.queueStep.sqrMagnitude>.05f){
                        speed=leg.queueStep.magnitude/(60*Max(.001f,ticket.enter-ticket.doors));
                        dir=leg.queueStep;
                    }
                }else if(phase==RidePhase.Boarding){
                    // Walk along the curb before turning into the bus. Keep rail
                    // platform paths and all reservation timings unchanged.
                    float fraction=InverseLerp(ticket.enter,ticket.aboard,rideMinute);
                    if(ticket.network<Passengers.M)tap=SmoothStep(0,1,InverseLerp(.62f,.94f,fraction));
                    Vector3 bend=platform;
                    if(ticket.network<Passengers.M){
                        var bus=riders.Pose(ticket,ticket.aboard);
                        var delta=door-platform;
                        bend+=bus.forward*Vector3.Dot(delta,bus.forward);
                    }
                    float approach=Vector3.Distance(platform,bend);
                    float threshold=Vector3.Distance(bend,door);
                    float travel=fraction*(approach+threshold);
                    if(travel<approach){
                        p=Vector3.Lerp(platform,bend,travel/approach);dir=bend-platform;
                    }else{
                        p=Vector3.Lerp(bend,door,(travel-approach)/Max(.00001f,threshold));dir=door-bend;
                    }
                    speed=(approach+threshold)/(60*Max(.001f,ticket.aboard-ticket.enter));d+=travel;
                }else if(riding){
                    var pose=riders.Pose(ticket,minute);
                    p=pose.center;dir=pose.forward;
                }else if(phase==RidePhase.Alighting){
                    var coach=riders.Pose(ticket,minute);
                    var exit=ticket.network<Passengers.M?BusArt.Exit(coach):coach.door;
                    p=Vector3.Lerp(exit,landing,InverseLerp(ticket.exit,ticket.clear,rideMinute));
                    dir=landing-exit;speed=dir.magnitude/(60*Max(.001f,ticket.clear-ticket.exit));d+=Vector3.Distance(p,exit);
                }
                dir.y=0;
                if(dir.sqrMagnitude<.0001f)dir=Vector3.forward;
                gait=d*6.4f;
                actor=new StreetActor{
                    Activity=duty?(escort?StreetActivity.Escort:StreetActivity.Construction):accompanied?StreetActivity.Pupil:StreetActivity.None,
                    VisitLot=duty?outing.Lot:accompanied?c.School:0,
                    Outing=outing.Valid&&!duty,Shopping=outing.Valid&&outing.Shopping,Returning=returning,
                    Kind=riding?StreetKind.Passenger:(c.SchoolDrive(outing)||!outing.Valid&&c.MotorTrip)?StreetKind.Driver:StreetKind.Walker,
                    Id=id,Home=home,Slot=member,Key=id,Style=StreetActor.Look(c),Line=booked?ServiceId.Line(ticket.network)-1:outing.Valid?-1:c.Line-1,
                    Bicycle=ridingBike,Scooter=ridingBike&&!escort&&c.Scooter,Taxi=!outing.Valid&&c.Travel==TravelMode.Taxi,
                    TaxiNumber=fare.Number,TaxiEmpty=fare.Number>0&&minute<fare.Pickup,
                    TaxiPickup=fare.Pickup,TaxiDispatch=fare.Dispatched,
                    Ambulance=c.Visit.Emergency && minute<c.StartMinute,
                    Model=c.Visit.Emergency&&minute<c.StartMinute?6:!c.SchoolDrive(outing)&&c.Travel==TravelMode.Taxi?4:StreetVehicles.PrivateModel(id,c.IncomeTier),
                    Tile=Index(Clamp(RoundToInt(p.x/Size),0,N-1),Clamp(RoundToInt(p.z/Size),0,N-1)),
                    StationDistance=!booked?0:phase==RidePhase.LastWalk?d-meters[alight]:
                        phase==RidePhase.ToStop?meters[board]-d:0,
                    Phase=phase,Network=booked?ticket.network:-1,SeatNumber=booked?ticket.seat+1:0,
                    VehicleIndex=booked?ticket.vehicle:-1,Load=riding?riders.lines[ticket.network].load[ticket.vehicle]:fare.Number>0&&minute>=fare.Pickup?1:0,
                    ShelterOffset=phase==RidePhase.Waiting?leg.shelter*SmoothStep(0,1,Min(rideMinute-ticket.queue,ticket.doors-rideMinute)*36):default,
                    Position=p,Forward=dir.normalized,Speed=speed,ResumeMinute=resumeMinute,RouteMeter=d
                };
                if(family){
                    actor.VisitLot=returning?home:outing.Lot;actor.Activity=StreetActivity.FamilyWalk;actor.Partner=Abs(c.ParkPartner);
                    actor.Stroller=c.ParkPartner<0?c.Age<=4:sim.ScheduledById(c.ParkPartner,out var little,out _)&&little.Age<=4;
                    actor.FamilyOffset(sim.Geometry);
                }
                if(tap>0){actor.Activity=StreetActivity.Validate;actor.PickupProgress=tap;}
                float curbTime=actor.TaxiEmpty?fare.Pickup:dropoff;
                if(actor.Taxi&&fare.Number>0&&actor.Speed<.01f&&minute>=curbTime-.12f&&minute<curbTime)
                {
                    float wait=actor.TaxiEmpty?minute-curbTime+.12f:curbTime-minute;
                    bool luggage=Geo.Hash((uint)c.Id)%5==0;
                    actor.Boot=luggage&&wait<.053f;
                    actor.RearDoor=!actor.Boot;
                    float pickupPhase=actor.Boot?wait/.053f:luggage?(wait-.053f)/.067f:wait/.12f;
                    actor.PickupProgress=actor.TaxiEmpty?pickupPhase:1-pickupPhase;
                    float side=Bay.World is 4 or 8 or 9?-1:1;
                    actor.DoorFraction=side*SmoothStep(0,1,Min(pickupPhase,1-pickupPhase)*4);
                }
                bool sharedRide=c.SchoolDrive(outing)&&returning==(outing.Start==c.Pickup.Start);
                if(c.SchoolDrive(outing))actor.Load=sharedRide?2:1;
                if((sharedRide||escort&&!c.CarEscort&&!returning||accompanied)&&sim.TryResident(home,Abs(c.Companion)-1,out var companion))
                    actor.Partner=companion.Id;
                if(origin!=null && minute<origin.Clear)origin.Sample(minute,false,path[0],ref actor,out gait);
                else if(destination!=null && minute>=destination.Enter){
                    destination.Sample(destination.Delayed(minute),true,path[prefix.Count-1],ref actor,out gait);
                    if(actor.Parking==ParkingPhase.Searching){
                        actor.RouteMeter=Lerp(length,meters[^1],InverseLerp(destination.Enter,destination.Approach,minute));
                        speed=actor.Speed;
                    }
                }
                if(actor.Parking!=ParkingPhase.None)actor.ResumeMinute=0;
                scheduledSpeed=speed;
                return true;
            }
        }

        readonly List<int>[] bands=new List<int>[StreetBandsJob.Bands];
        NativeArray<ulong> periodMasks;
        int periodWords;
        NativeList<int2> candidates=new NativeList<int2>(Allocator.Persistent);
        readonly Journey[] pool=new Journey[Capacity];
        readonly Journey pin;
        readonly Dictionary<int,Journey> active=new Dictionary<int,Journey>(Capacity);
        readonly int[] want=new int[Capacity];
        readonly Dictionary<int,int> occupied=new Dictionary<int,int>(Capacity);
        readonly Vector3[] occupants=new Vector3[DrawCapacity+1];
        readonly int[] previousOccupant=new int[DrawCapacity+1];
        int occupancy;
        int generation,revision=-1,network=-1,cursor,requested,free;
        float hour,nextScan,scannedHour=-1;
        // A passenger replay can supply the same nearby-traffic work schedule
        // to both forecasts without changing the city or vehicle clocks.
        internal int AuditScanFrames;
        int scanFrame,scanTicks;
        internal bool CoachNear(Vector3 p,float radiusSquared)=>passengers.CoachNear(p,radiusSquared);
        internal int AuditScanCount=>generation;
        internal int AuditMoving=>LocalTraffic?bodyCount:0;
        // 0.38 seconds at the reference 60 Hz, independent of presentations.
        bool ScanDue=>CityRendering.PriorClock
            ?(AuditScanFrames>0?Time.frameCount-scanFrame>=AuditScanFrames:Time.unscaledTime>=nextScan)
            :scanTicks>=(AuditScanFrames>0?AuditScanFrames:23);
        Vector3 center,eye;
        Ray sight;
        float trackedDepth;

        readonly StreetModels streetLibrary;
        internal Transit(CitySim sim,Material material,StreetModels streetLibrary,Route route,Passengers passengers,ParkingBook parking)
        {
            this.sim=sim;this.material=material;this.route=route;this.streetLibrary=streetLibrary;
            this.passengers=passengers;Parking=parking;
            pin=new Journey(passengers,parking);
            platformMaterial=new Material(Resources.Load<Shader>("MetroRail")){renderQueue=3041,enableInstancing=true};
            models=TransitModels.Build();
            actorDispatch=ActorDispatch.Create();
            for(int i=0;i<instances.Length;i++)instances[i]=new Matrix4x4[DrawCapacity+1];
            for(int i=0;i<pool.Length;i++)pool[i]=new Journey(passengers,parking);
            for(int i=0;i<bands.Length;i++)bands[i]=new List<int>();
            boats=new Watercraft(sim.Tiles,material){Street=Street};
            Refresh();
        }

        public void Refresh(){revision=signalRevision=-1;boats.Refresh();}
        // After the census and seat assignments are final, scan the million
        // schedules and dispatch taxis while the previous display is replayed.
        // Event parking can still amend trips, so use the normal path there.
        JobHandle streetIndex;
        bool indexing;
        int preparedRevision=-1,preparedRoutes;
        internal bool WaitForStreetIndex(int routes){
            if(indexing){
                if(!streetIndex.IsCompleted)return true;
                // Finalize parking, collections and frontage schedules while
                // the cached draw lists still cover the previous evening.
                IndexDay(routes);
                MidnightProbe.Mark("streetReady");
                return true;
            }
            if(revision==sim.Revision&&network==routes)return false;
            if(!sim.StreamHousing||sim.Events.Count!=0)return false;
            passengers?.Plan(routes);
            var scan=sim.ScheduleStreetTrips(ref periodMasks,true,out periodWords);
            streetIndex=sim.ScheduleTaxis(taxiDesk,periodMasks,periodWords,scan);
            indexing=true;preparedRevision=sim.Revision;preparedRoutes=routes;
            JobHandle.ScheduleBatchedJobs();
            MidnightProbe.Mark("streetQueue");
            return true;
        }
        internal void CompleteStreetIndex(){
            if(!indexing)return;
            streetIndex.Complete();indexing=false;
            MidnightProbe.Mark("streetWait");
        }
        internal void EnsureDay(int routes){
            if(revision!=sim.Revision||network!=routes)IndexDay(routes);
        }
        void IndexDay(int routes)
        {
            CompleteStreetIndex();
            revision=sim.Revision;network=routes;
            active.Clear();visibleLastFrame.Clear();pin.id=0;scannedHour=-1;
            foreach(var j in pool){j.id=0;j.stopNetwork=null;}
            passengers?.Plan(routes);
            IndexCollection();
            Parking.Begin();
            bool hasParking=Parking.lots.Count!=0;
            sim.RequestFanParking(Parking);
            if(!hasParking)sim.ConfirmFans(Parking);
            if(preparedRevision!=revision||preparedRoutes!=routes||sim.Events.Count!=0){
                periodWords=sim.IndexStreetTrips(ref periodMasks,hasParking);
                sim.DispatchTaxis(taxiDesk,periodMasks,periodWords);
            }
            preparedRevision=-1;
            if(!hasParking){ScheduleFronts();return;}
            int first=StreetScheduleJob.Periods*periodWords;
            for(int word=0;word<periodWords;word++)
            for(ulong drivers=periodMasks[first+word];drivers!=0;drivers&=drivers-1){
                int driver=word*64+math.tzcnt(drivers);
                if(sim.TryScheduled(driver,out var c,out var member))Parking.Request(c,member);
            }
            Parking.Finish();
            sim.ConfirmFans(Parking);
            ScheduleFronts();
            // Parking overflow can change a driver's departure into a longer walk.
            foreach(var e in sim.Events)if(e.fans.Count>0){periodWords=sim.IndexStreetTrips(ref periodMasks,true);break;}
        }

        // Cheap broad phase, then a bounded number of real route searches.
        // The nearest candidates retain their cached geometry from the last pass.
        void Nearby(Vector3 target,bool everyone=false)
        {
            center=target;scannedHour=hour;nextScan=Time.unscaledTime+.38f;lastCutaway=Cutaway;
            scanTicks=0;
            if(AuditScanFrames>0)scanFrame=Time.frameCount;
            foreach(var group in bands)group.Clear();
            int period=Clamp((int)(hour*2),0,StreetScheduleJob.Periods-1);
            if(periodWords==0)candidates.Clear();
            else passengers.ScanStreets(new StreetCandidatesJob{
                hour=hour,focus=new float2(target.x,target.z),parking=Parking.lots.Count!=0,
                local=LocalTraffic,cutaway=Cutaway,regionActive=RealRegion.Active,
                masks=periodMasks,first=period*periodWords,words=periodWords
            },candidates,everyone?int.MaxValue:budget);
            sim.AddGuestCandidates(candidates,hour,target,passengers);
            foreach(var entry in candidates){
                int index=entry.x,band=entry.y;
                if(band<0){
                    band=~band;
                    if(!sim.TravelPlan(index,out var c,out _)||!StreetTrip(ref c,hour,out int a,out int b,out _,out _))continue;
                    bool back=b==c.Home;
                    var dest=Parking.Stay(c.Id,back);
                    var origin=Parking.Stay(c.Id,!back);
                    if(dest!=null && hour*60>=dest.Enter || origin!=null && !origin.Missed && hour*60<origin.Clear){
                        bool arriving=dest!=null && hour*60>=dest.Enter;
                        StreetActor probe=default;
                        (arriving?dest:origin).Sample(hour*60,arriving,
                            Pos((arriving?b:a)%N,(arriving?b:a)/N),ref probe,out _);
                        band=StreetCandidatesJob.Band(probe.Position.x-target.x,probe.Position.z-target.z);
                    }
                }
                bands[band].Add(index);
            }
            generation++;requested=cursor=free=0;
            // Retain continuing trips from the previous physics snapshot.
            // A catch-up tick has no submitted mesh list of its own.
            void Retain(int id,Vector3 position){
                if((position-target).sqrMagnitude>254*254 ||
                   !active.TryGetValue(id,out var trip)||trip.stamp==generation||
                   !sim.TravelerAt(trip.home,trip.member,out var resident) || resident.Id!=trip.id ||
                   !StreetTrip(ref resident,hour,out _,out int destination,out _,out var visit) ||
                   !trip.Matches(resident.Daytime,resident.BackTo(destination,visit),visit))return;
                trip.stamp=generation;
                requested++;
            }
            if(CityRendering.PriorClock){
                foreach(var pair in visibleLastFrame)Retain(pair.Key,pair.Value.position);
            }else if(lastSecond>=0){
                for(int i=0;i<bodyCount;i++){
                    ref var actor=ref moving[i].driver.pose;
                    Retain(actor.Id,actor.Position);
                }
                for(int i=0;i<otherCount;i++){
                    ref var actor=ref others[i].actor;
                    if(actor.Kind==StreetKind.Walker||actor.Kind==StreetKind.Driver)Retain(actor.Id,actor.Position);
                }
            }else if(!everyone){
                foreach(var trip in pool)
                    if(trip.id!=0&&trip.Sample(sim,hour,out var actor,out _) &&
                       (actor.Kind==StreetKind.Walker||actor.Kind==StreetKind.Driver))Retain(actor.Id,actor.Position);
            }
            foreach(var group in bands){
                foreach(int index in group){
                    if(requested>=budget)break;
                    sim.TravelPlan(index,out var c,out _);
                    if(active.TryGetValue(c.Id,out Journey j)&&StreetTrip(ref c,hour,out _,out var to,out _,out var trip)&&j.Matches(c.Daytime,c.BackTo(to,trip),trip)){
                        if(j.stamp==generation)continue;
                        j.stamp=generation;
                    }else want[cursor++]=index;
                    requested++;
                }
                if(requested>=budget)break;
            }
            foreach(var trip in pool)if(trip.id!=0&&trip.stamp!=generation){
                active.Remove(trip.id);trip.id=0;
            }
            requested=cursor;cursor=0;
        }

        void Prepare()
        {
            // Search a bounded number of journeys per simulation step.
            int searches=budget>BaseCapacity&&(!CityRendering.PriorClock||frameCost<.021f)?32:18;
            bool timed=CityRendering.PriorClock&&!CityRendering.Replay;
            double due=timed?Time.realtimeSinceStartupAsDouble+.0016:0;
            for(int k=0;k<searches&&cursor<requested;k++){
                if(!sim.TravelPlan(want[cursor++],out var c,out var slot)||!StreetTrip(ref c,hour,out _,out var to,out _,out var visit))continue;
                while(free<Capacity&&pool[free].id!=0)free++;
                if(free==Capacity)break;
                Journey j=pool[free++];
                j.Plan(this,c,slot,c.BackTo(to,visit),visit);j.stamp=generation;
                active[c.Id]=j;
                if(timed&&Time.realtimeSinceStartupAsDouble>due)break;
            }
        }

        internal bool AtTime(Citizen c,float time,int routes,out StreetActor actor){
            if(c.Visit.Parked(time*60)&&!RealRegion.Active)return MedicalStop(c,time*60,out actor);
            if(c.RidingToSchool&&c.Trip(time,out _,out _,out _)&&
               sim.TryResident(c.Home,-c.Companion-1,out var driver)&&driver.CarEscort)c=driver;
            if(time==hour && routes==network && revision==sim.Revision && PhysicalPose(c.Id,out actor))return true;
            EnsureDay(routes);
            if(parkItinerary.TryGetValue(c.Id,out var park)&&park.Pose(time*60,out actor,out _))return true;
            return SampleAt(c,time,routes,out actor,out _);
        }

        bool SampleAt(Citizen c,float time,int routes,out StreetActor actor,out float gait)
        {
            actor=default;gait=0;
            if(!StreetTrip(ref c,time,out _,out int to,out _,out var visit))return false;
            if(network!=routes||revision!=sim.Revision)IndexDay(routes);
            if(pin.id!=c.Id||!pin.Matches(c.Daytime,c.BackTo(to,visit),visit)){
                int slot=Parking.Member(c);
                if(slot<0)return false;
                pin.Plan(this,c,slot,c.BackTo(to,visit),visit);
            }
            return pin.Sample(sim,time,out actor,out gait);
        }

        internal bool Track(ref StreetActor actor)
        {
            if(actor.FireRun&&EngineOnSite(out var engine)&&actor.orderId==engine.orderId){
                actor=engine;return true;
            }
            if(actor.Through&&(actor.Activity is StreetActivity.MovingVan or StreetActivity.Removal or StreetActivity.FoodTruck))
                return FindRemoval(ref actor);
            if(actor.Through){
                if(!PhysicalPose(actor.Id,out var car))return false;
                actor=car;return true;
            }
            if(actor.Id<=0||!sim.TravelerAt(actor.Home,actor.Slot,out var c)||c.Id!=actor.Id||
                !AtTime(c,hour,network,out var updated))return false;
            actor=updated;
            return true;
        }

        internal bool NearestTrip(StreetKind kind,Vector3 focus,int skip,out StreetActor chosen)
        {
            chosen=default;float best=float.MaxValue;
            if(kind!=StreetKind.Driver&&kind!=StreetKind.Walker)return false;
            // When the nearby pool is dormant an explicit tour still
            // searches current trips using the full schedule below.
            if(scannedHour>=0)foreach(var j in pool){
                if(j.id==0||j.id==skip||!j.Sample(sim,hour,out var a,out _)||a.Kind!=kind||a.AtEntrance)continue;
                float score=(a.Position-focus).sqrMagnitude+(a.Speed<.03f?1e9f:0);
                if(score<best){best=score;chosen=a;}
            }
            if(chosen.Id>0)return true;
            // At regional zoom the pool may contain just one travel mode.
            // On an explicit tour request, also search today's trips by mode.
            Nearby(focus,true);
            int tries=0;
            foreach(var group in bands)
                foreach(var index in group){
                    if(!sim.TravelPlan(index,out var c,out _)||c.Id==skip)continue;
                    bool excursion=c.OutingTrip(hour,out _,out _,out _);
                    if(kind==StreetKind.Walker?!excursion&&c.Travel!=TravelMode.Walk:excursion||c.Travel!=TravelMode.Car||c.Age<18)continue;
                    if(AtTime(c,hour,network,out var a)&&a.Kind==kind&&!a.AtEntrance){chosen=a;return true;}
                    if(++tries>=96)return false;
                }
            return false;
        }

        // Avoid drawing overlapping bodies when a crowd shares one entrance.
        bool Blocked(Vector3 p,bool car,bool entering,bool reserve=true)
        {
            float spacing=car?5.35f:.78f;
            int cell=FloorToInt(p.x/spacing)+FloorToInt(p.z/spacing)*16384+(car?1<<29:0);
            // Two valid diagonal occupants can share a square. Preserve
            // both, otherwise the second hides the first from later queries.
            if(entering)for(int z=-16384;z<=16384;z+=16384)for(int x=-1;x<=1;x++){
                if(!occupied.TryGetValue(cell+z+x,out int index))continue;
                for(;index>=0;index=previousOccupant[index])
                    if((p-occupants[index]).sqrMagnitude<spacing*spacing)return true;
            }
            if(!reserve)return false;
            previousOccupant[occupancy]=occupied.TryGetValue(cell,out int prior)?prior:-1;
            occupants[occupancy]=p;
            occupied[cell]=occupancy++;
            return false;
        }

        // Reserve space for continuing trips before admitting new ones. Never
        // cull a passing car or pedestrian just because another came close.
        void Draw(StreetActor a,float gait,bool priority)
        {
            if(priority || a.Kind==StreetKind.Parked ||
               visibleLastFrame.TryGetValue(a.Id,out var prev) && prev.kind==a.Kind &&
               (prev.position-a.Position).sqrMagnitude<Size*Size){
                Submit(a,gait,priority,false);
            }else if(a.Kind!=StreetKind.Passenger && !a.AtEntrance && arrivalCount<arrivals.Length)
                arrivals[arrivalCount++]=new Other{actor=a,gait=gait};
        }

        void AdmitArrivals(){
            for(int i=0;i<arrivalCount;i++)Submit(arrivals[i].actor,arrivals[i].gait,false,true);
            arrivalCount=0;
        }

        readonly Vector4[][] emergencyMotion={new Vector4[DrawCapacity+1],new Vector4[DrawCapacity+1]};
        readonly Vector4[][] actorStates=new Vector4[16][];
        readonly Vector4[][] extraMotion=new Vector4[TransitModels.Count-TransitModels.Riders][];
        void Extra(int slot,Matrix4x4 transform,Vector4 state){
            if(counts[slot]>=DrawCapacity)return;
            int i=slot-TransitModels.Riders;
            extraMotion[i]??=new Vector4[DrawCapacity+1];
            extraMotion[i][counts[slot]]=state;
            instances[slot][counts[slot]++]=transform;
        }
        int cabinBudget;
        // Original textured cars have transparent windows. Draw only seats
        // that can be seen, sharing the cyclist batches and never registering
        // an extra traveller, contact shadow or pick target.
        void VehicleSeats(in StreetActor a,Matrix4x4 car){
            float fit=a.Model switch{1=>.774f,3=>.945f,_=>.861f};
            bool rightHand=Bay.World==4||Bay.World==8||Bay.World==9;
            float driver=rightHand?.39f:-.39f;
            void Place(int style,int id,float x,float size,float yaw,bool driving=false){
                int index=TransitModels.Riders+style;
                if(cabinBudget<=0||counts[index]>=DrawCapacity-8)return;
                var seat=car*Matrix4x4.TRS(new Vector3(x,.026f,.022f),Quaternion.identity,Vector3.one*size);
                // The driver follows the actual front wheel steering angle.
                // Riders have their own resting hand pose.
                var pose=driving?new Vector4(yaw*.64f,.113f,yaw,-9):
                    new Vector4(.061f*Sin(id%31+(float)(CitySecond%3600)*.81f),.074f,.26f,-2);
                Extra(index,seat,StreetModels.Dress(pose,id));
                cabinBudget--;
            }
            int key=a.Taxi?a.TaxiNumber+91321:a.Id;
            int look=a.Taxi||a.Id<=0?(int)(Geo.Hash((uint)key)%6):Clamp(a.Style,0,7);
            Place(look,key,driver,fit,Clamp(a.Steering,-.37f,.37f),true);
            if(a.Taxi&&!a.TaxiEmpty&&a.DoorFraction==0&&a.Id>0)Place(Clamp(a.Style,0,7),a.Id,-driver,fit,0);
            else if(a.Activity==StreetActivity.Escort&&a.Load==2&&a.Partner>0)
                Place(6,a.Partner,-driver,fit*.89f,0);
        }

        void Submit(StreetActor a,float gait,bool priority,bool entering)
        {
            // Local walks and garden visits bypass Draw. Only test spacing on
            // admission, otherwise passing another walker hides an existing body.
            if(entering&&a.Kind==StreetKind.Walker&&a.Id>0&&
               visibleLastFrame.TryGetValue(a.Id,out var prior)&&prior.kind==a.Kind&&
               (prior.position-a.Position).sqrMagnitude<2.25f)entering=false;
            if(occupancy>=DrawCapacity||a.Kind==StreetKind.Passenger || (!priority && a.AtEntrance)||a.Bay>0&&a.Position.y< -1.8f)return;
            if(a.Activity==StreetActivity.Escort&&!a.Bicycle&&!a.Returning&&!a.GardenStop){
                var offset=new Vector3(a.Forward.z,0,-a.Forward.x)*.88f;
                var side=a.Position+offset;
                if(!sim.Geometry.Dry(side)||!sim.Geometry.Check(a.Position,side))side=a.Position-offset;
                if(sim.Geometry.Dry(side)&&sim.Geometry.Check(a.Position,side))a.Position=side;
            }
            bool walk=a.Person;
            bool serviceHand=walk&&a.Home<0&&(a.Activity is StreetActivity.Receiving or StreetActivity.Refit or StreetActivity.Removal);
            if(walk&&curbEngine.FireRun)a.Position=BypassEngine(a);
            // Distant traffic and newly sampled arrivals can skip the local
            // queue simulation on a clock jump. Reserve the same footprint.
            if(!walk&&(entering||!LocalTraffic||a.Kind==StreetKind.Parked)&&
               (InLoadingArea(a)||curbCount>0&&!a.FireRun&&!a.Ambulance&&IntersectsStop(a)))return;
            Vector3 pos=a.Position;
            float sq=(eye-pos).sqrMagnitude;
            float reach=RealRegion.Active ? (walk?780:1900) : (walk?360:1100);
            if(walk&&!priority)reach*=SceneDetail.Crowds;
            if(sq>reach*reach||!GeometryUtility.TestPlanesAABB(planes,new Bounds(pos,Vector3.one*(walk?4:10))))return;
            if(!LocalTraffic&&entering&&!walk&&a.Bay==0&&BusLanes!=null){
                int k=a.Tile*4;
                if(BusLanes[k]||BusLanes[k+1]||BusLanes[k+2]||BusLanes[k+3])return;
            }
            if(priority&&walk&&sq<40*40){
                var delta=a.Center-eye;
                trackedDepth=delta.magnitude;
                sight=new Ray(eye,delta);
            }else if(!priority&&walk&&trackedDepth>0&&sq<(trackedDepth+1)*(trackedDepth+1)){
                // Other commuters still keep their journey. Avoid drawing a
                // foreground character directly over the one being followed.
                float depth=Vector3.Dot(sight.direction,a.Center-eye);
                if(depth<trackedDepth&&a.Hit(sight,.17f,out _))return;
            }
            if(a.Bay>0 && a.ParkingLot==CutGarage && pos.y>(TopDeck+.5f)*Deck.Pitch)return;
            if(a.Bay>0&&(a.ParkingLot==Draft||a.VisitLot==Draft))return;
            bool platform=MetroProfile.Underground(a.Network,pos.y);
            if(platform && a.Network!=Cutaway)return;
            // Use ordinary traffic spacing while drivers search or manoeuvre.
            // A stationary car always remains visible in its assigned stall.
            if(walk&&a.Phase==RidePhase.Waiting&&Rain>.12f&&a.ShelterOffset.sqrMagnitude>.0001f){
                var shift=a.ShelterOffset*InverseLerp(.12f,.54f,Rain);
                if(!Blocked(pos+shift,false,entering)){
                    a.Position=pos+=shift;
                    if(shift.sqrMagnitude>.17f)Sheltered++;
                }else a.ShelterOffset=default;
            }
            if(walk&&!platform&&!priority&&sq<48*48){
                PassingSpace(ref a);pos=a.Position;
            }
            if(a.Kind!=StreetKind.Parked && Blocked(pos,!walk,entering))return;
            int model=a.Model;
            // Match the baked length of two steps to the size of the figure.
            if(walk)gait/=StreetPeople.StrideScale(a.Style);
            float crowdFactor=walk&&!a.Bicycle&&!priority&&!platform?
                StreetDetailBudget.CrowdDistance(sq,StreetQuality,a.Id):1;
            float detailSq=sq*StreetModels.DistanceFactor*crowdFactor/(walk?SceneDetail.Crowds*SceneDetail.Crowds:1);
            if(walk&&!platform&&!a.Bicycle&&a.Style!=6&&a.Id>0&&propBudget>0&&sq<54*54&&detailSq<60*60&&
               !a.AtEntrance&&Rain<.17f&&(a.Phase==RidePhase.Waiting&&a.Activity==StreetActivity.None||a.Activity==StreetActivity.ClinicQueue||a.Activity==StreetActivity.FoodQueue||
               a.Activity==StreetActivity.Park&&a.GardenStop&&!a.GardenSeat)){
                uint habit=Geo.Hash((uint)a.Id)%7;
                if(a.Speed<.05f){
                    float tempo=Repeat((float)(CitySecond%3600)+a.Id%37,19);
                    if(habit>=3&&tempo<3.3f)a.Activity=StreetActivity.Watch;
                    else if(habit<3&&tempo<14)a.Activity=habit==0?StreetActivity.Reading:StreetActivity.Phone;
                }
            }
            if(a.Activity==StreetActivity.Break&&a.GardenStop&&!a.GardenSeat&&
               sq<42*42&&propBudget>0&&a.Style!=6&&Geo.Hash((uint)a.Id)%3==0)a.Activity=StreetActivity.Coffee;
            int pedal=0,fleet=ImportedFleet.Select(a);
            if(a.Bicycle){
                pedal=FloorToInt(Repeat(a.RouteMeter/4.42f,1)*TransitModels.Pedals)%TransitModels.Pedals;
                model=a.Scooter?TransitModels.Scooter:detailSq<72*72?TransitModels.Cycle+pedal:TransitModels.FarCycle+pedal/3;
            }
            else if(walk)model=(a.GardenStop&&!a.GardenSeat||a.Phase==RidePhase.Waiting||a.AtEntrance||a.Hold!=TrafficHold.None)&&detailSq<94*94?TransitModels.Standing+a.Style:detailSq<94*94?TransitModels.PersonDetail+a.Style*TransitModels.WalkFrames+((int)(gait*2)%TransitModels.WalkFrames)
                :TransitModels.Pedestrian+2*a.Style+((int)(gait*.25f)&1);
            else if(a.Response==ResponseKind.Fire)model=TransitModels.Fire;
            else if(a.Response==ResponseKind.Police)model=TransitModels.Police;
            else if(a.Ambulance)model=TransitModels.Ambulance;
            // StreetModels already has a reduced mesh with the same texture and silhouette.
            else model=TransitModels.CarDetail+model;
            var m=Matrix4x4.identity;
            m.m00=m.m22=a.Forward.z;m.m02=a.Forward.x;m.m20=-a.Forward.x;
            if(!walk && Abs(a.Grade)>.001f){
                Vector3 slope=a.Forward*Sqrt(Max(0,1-a.Grade*a.Grade))+Vector3.up*a.Grade;
                m=Matrix4x4.Rotate(Quaternion.LookRotation(slope,Vector3.up));
            }
            // Keep walkers and cars visible when looking across a whole district.
            if(RealRegion.Active&&a.Bay==0){
                float size=1+SmoothStep(0,walk?.49f:.24f,InverseLerp(85,460,eye.y));
                m.m00*=size;m.m02*=size;m.m11=size;m.m20*=size;m.m22*=size;
            }
            m.m03=pos.x;m.m13=pos.y;m.m23=pos.z;
            // Vary the stride length, keeping feet, handheld props and both
            // levels of detail on the same distance clock.
            if(walk&&!a.Bicycle&&a.Id>0&&a.Activity!=StreetActivity.Running&&a.Partner==0){
                float stride=a.Style==6?1.155f:a.Style==7?1.09f:.958f;
                gait*=stride+(Geo.Hash((uint)a.Id+135u)&31)*.0027f;
            }
            int cycle=walk && (a.Phase!=RidePhase.Waiting||a.Speed>.05f) && !a.AtEntrance && a.Hold==TrafficHold.None?(int)(gait*6)%48:-1;
            Vector4 motion=walk?StreetModels.Stride(cycle):Vector4.zero;
            if(model==TransitModels.Fire||model==TransitModels.Ambulance){
                int chassis=model==TransitModels.Fire?6:7;
                motion=CarMotion.State(chassis,a.RouteMeter,a.Braking,a.Steering);
                // The upper bits normally encode a fleet paint index.
                if(a.RearOpen)motion.z+=2;
                emergencyMotion[chassis-6][counts[model]]=motion;
                if(lampsOn && sq<96*96 && a.Bay==0)CollectBeam(m,chassis);
            }
            else if(!walk && a.Kind==StreetKind.Driver)
            {
                motion=fleet>=0?ImportedFleet.WheelState(fleet,a.RouteMeter,a.Braking,a.Steering):CarMotion.State(a.Model,a.RouteMeter,a.Braking,a.Steering);
                if(lampsOn && sq<96*96 && a.Bay==0)CollectBeam(m,a.Model,a.Special);
            }
            var cabinPose=m;
            if(!walk&&sq<75*75&&motion.w<0&&a.Special==0&&a.DoorFraction==0&&
               (a.Roll!=0||a.Pitch!=0||a.Heave!=0)){
                float fade=1-SmoothStep(0,1,InverseLerp(42*42,75*75,sq));
                cabinPose*=Matrix4x4.TRS(Vector3.up*(a.Heave*fade),Quaternion.Euler(a.Pitch*fade,0,a.Roll*fade),Vector3.one);
                // Wheel vertices remain on the road. Store three signed
                // offsets under the brake bit and the vehicle paint index.
                int Tag(float v)=>Clamp(RoundToInt(v*fade),-15,15)+15;
                motion.z+=(Tag(a.Pitch*10)+32*Tag(a.Roll*8)+1024*Tag(a.Heave*750))/65536f;
                if(model==TransitModels.Fire||model==TransitModels.Ambulance)
                    emergencyMotion[model==TransitModels.Fire?0:1][counts[model]]=motion;
            }
            if(cabinBudget>0&&a.Special==0&&a.Kind==StreetKind.Driver&&fleet<0&&(uint)a.Model<6&&!a.Urgent&&
                a.Response==ResponseKind.None&&sq<24*24&&eye.y-pos.y<9)VehicleSeats(a,cabinPose);
            if(!walk&&a.DoorFraction!=0&&detailSq<47*47)
                motion=a.Boot?new Vector4(Cos(Abs(a.DoorFraction)*1.1f),Sin(Abs(a.DoorFraction)*1.1f),0,7):
                    (a.Freight||a.Activity is StreetActivity.Removal or StreetActivity.Refit)?new Vector4(a.DoorFraction,0,0,4):CarDoors.Motion(a.DoorFraction,
                        a.RearDoor&&CarDoors.Rear(fleet>=0?fleet:a.Model,fleet>=0));
            if(a.Stroller&&walk&&!platform&&detailSq<94*94){
                model=TransitModels.PersonDetail+a.Style*StreetPeople.WalkFrames;
                if(a.Style==6){
                    instances[TransitModels.Pushchair][counts[TransitModels.Pushchair]++]=m;
                    motion=new Vector4(0,-.05f,.54f,-2);
                    m*=Matrix4x4.TRS(Vector3.up*.095f,Quaternion.identity,Vector3.one*.79f);
                }else motion=cycle<0?new Vector4(0,.8f,0,-3):new Vector4(motion.x,0,1,2);
            }else if(walk&&!platform&&!a.Bicycle&&a.Activity==StreetActivity.FamilyWalk&&
                     a.Partner>0&&cycle>=0&&detailSq<48*48){
                // Match the two inside hands at the midpoint of FamilyOffset.
                motion=new Vector4(motion.x,a.Style==6?-1:1,1,3);
            }else if(walk&&a.Activity==StreetActivity.Validate&&detailSq<38*38){
                motion=new Vector4(motion.x,a.PickupProgress,1,4);
            }else if((a.DoorFraction>0||a.Sill>0)&&walk&&detailSq<47*47){
                model=TransitModels.PersonDetail+a.Style*StreetPeople.WalkFrames;
                motion=new Vector4(a.Sill,-.85f*a.DoorFraction,.21f*a.DoorFraction,-5);
            }else if(a.GardenSeat){
                float nod=0,turn=0;
                if(detailSq<60*60){
                    float phase=(float)(CitySecond%3600)+a.Id%113;
                    nod=a.Activity==StreetActivity.Eating?Pow(Max(0,Sin(phase*1.17f)),4)*.142f:.021f*Sin(phase);
                    turn=Sin(phase*.86f)*(a.Partner!=0?.25f:.094f);
                }
                float gesture=a.Activity==StreetActivity.Eating?1+Clamp01(nod*7f):
                    a.Activity==StreetActivity.Ordering||a.Activity==StreetActivity.Paying?.8f:.38f;
                if(a.Activity==StreetActivity.Swing){
                    nod=.14f*Sin((float)(CitySecond%3600)*Sqrt(9.81f/1.65f)+a.Id%17);
                    gesture=.96f;
                }
                motion=new Vector4(turn,nod,gesture,-2);
            }
            else if((a.GardenStop||a.Phase==RidePhase.Waiting)&&a.Person&&detailSq<60*60&&a.Activity!=StreetActivity.None){
                // A small head turn and weight shift on the shared rig. Sample on
                // simulation time so gestures stop on pause and survive camera cuts.
                float phase=(float)(CitySecond%3600)+a.Id%113;
                float turn=a.Activity==StreetActivity.Conversation?.24f:.105f;
                float bow=a.Activity==StreetActivity.Phone||a.Activity==StreetActivity.Reading?.23f:a.Activity==StreetActivity.Escort?.16f:
                    a.Activity==StreetActivity.TakingOrder||a.Activity==StreetActivity.Clearing?.11f:
                    a.Activity==StreetActivity.Construction?.08f:0;
                float gesture=a.Activity switch {
                    StreetActivity.Listening=>.12f+.11f*Sin(phase*3),
                    StreetActivity.Applauding=>1.62f+.38f*Sin(phase*10),
                    StreetActivity.Cashier=>1-.65f*SmoothStep(0,1,InverseLerp(.53f,.78f,a.PickupProgress)),
                    StreetActivity.Checkout=>-SmoothStep(.32f,1,InverseLerp(.23f,.52f,a.PickupProgress)),
                    StreetActivity.Coffee=>-1-.78f*Sip(a.Id),
                    StreetActivity.Phone=>-1, StreetActivity.Reading=>1,
                    StreetActivity.Serving or StreetActivity.TakingOrder or StreetActivity.Clearing or StreetActivity.Takeaway=>1,
                    StreetActivity.Construction or StreetActivity.Sweeping=>.94f+.14f*Sin(phase*3.1f),
                    StreetActivity.Photograph=>1.55f,
                    StreetActivity.Stretch=>1.02f+.43f*Sin(phase*1.9f),
                    StreetActivity.Couple or StreetActivity.Friends or StreetActivity.WatchingSwing=>-.58f-.38f*Sin(phase*1.65f),
                    StreetActivity.Play or StreetActivity.Hopscotch=>.52f+.45f*Sin(phase*3.4f),
                    StreetActivity.Supervising=>-.38f-.37f*Sin(phase*1.7f),
                    StreetActivity.Conversation or StreetActivity.Escort or StreetActivity.School=>-.64f-.39f*Sin(phase*2.1f),
                    StreetActivity.Ordering or StreetActivity.Paying=>-.89f,
                    _=>0
                };
                motion=new Vector4(Sin(phase*1.32f)*turn,gesture,bow*(.7f+.3f*Sin(phase*2.4f)),-3);
                if(detailSq<42*42){
                    motion=a.Activity==StreetActivity.Coffee?GripPose(Drink(Sip(a.Id))+Vector3.up*.06f,false):
                        Interaction(a,CitySecond,motion);
                }
                if(a.Activity==StreetActivity.Balcony&&a.Style!=6&&detailSq<35*35){
                    // The railing is .36 m out from the resident's anchor.
                    // Look down the street and periodically rest both hands.
                    float rest=SmoothStep(0,1,InverseLerp(-.37f,.36f,Sin(phase*.41f)));
                    motion=new Vector4(.31f*Sin(phase*.67f),rest,.15f*rest,-11);
                }
                // Send the pose through the instanced rig on the CPU fallback too.
                if(!platform)model=TransitModels.PersonDetail+a.Style*StreetPeople.WalkFrames;
            }
            if(walk&&!platform&&!a.Bicycle&&detailSq<44*44&&sq<48*48)
            {
                PavementPose(a,cycle,ref motion);
                if(cycle>=0&&a.Phase==RidePhase.Waiting)model=TransitModels.PersonDetail+a.Style*StreetPeople.WalkFrames;
                if(cycle>=0&&detailSq<31*31)PassingGreeting(ref a,ref motion);
            }
            if(a.Outing&&a.Activity==StreetActivity.None&&!a.GardenStop&&walk&&sq<84*84&&(!a.Shopping||a.Returning)){
                int frame=cycle;
                Vector3 grip=m.MultiplyPoint3x4(streetLibrary.Grip(a.Style,frame,a.Id));
                // Keep the bag inside the silhouette of a normal stride.
                float scale=StreetPeople.BodyScale(a.Style)*(a.Shopping?.86f:1);
                var prop=m;
                prop.m00*=scale;prop.m02*=scale;prop.m11*=scale;prop.m20*=scale;prop.m22*=scale;
                prop.m03=grip.x;prop.m13=grip.y;prop.m23=grip.z;
                int mesh=a.Shopping?TransitModels.Groceries:TransitModels.Flask;
                instances[mesh][counts[mesh]++]=prop;
            }
            if(a.Vehicle||a.Bicycle)FleetAudit.current?.Observe(a,fleet,Sqrt(sq));
            Contact(a,m,sq);
            if(a.Bicycle&&Abs(a.Lean)>.001f){
                // Rotate around the wheel contact line, leaving route and clearance untouched.
                m*=Matrix4x4.Rotate(Quaternion.AngleAxis(-a.Lean*Rad2Deg*SmoothStep(0,1,Clamp01(a.Speed/1.5f)),Vector3.forward));
            }
            if(a.Activity==StreetActivity.Running&&a.Speed>2&&cycle>=0)motion.w=1;
            if(walk&&!a.Bicycle&&(a.Id>0||serviceHand)){
                bool female=a.Style is 1 or 2 or 5;
                int uniform=a.Activity switch{
                    StreetActivity.Refit=>female?78:77,
                    StreetActivity.Construction when a.GardenStop=>female?78:77,
                    StreetActivity.Sanitation or StreetActivity.Sweeping=>79,
                    StreetActivity.Serving or StreetActivity.TakingOrder or StreetActivity.Clearing when female=>80,
                    StreetActivity.Cashier=>81,
                    StreetActivity.Running or StreetActivity.Stretch when a.Style<6=>female?82:83,
                    _=>0
                };
                motion=StreetModels.OnShift(motion,a.Id,uniform);
                if(sq<29*29&&a.Id>0&&a.Style!=6&&a.Home>=0&&a.Slot>=0&&
                   sim.TryResident(a.Home,a.Slot,out var wearer)&&wearer.Id==a.Id)
                    motion.w+=StreetModels.Maturity(wearer.Age);
            }
            if(a.Special!=0||a.CargoCycle){
                int special=a.CargoCycle?3:a.Special-1;
                float radius=special switch{0=>.234f,1=>.315f,2=>.454f,_=>.265f};
                float angle=a.RouteMeter/radius;
                if(special<2)m*=Matrix4x4.Rotate(Quaternion.Euler(0,0,-Clamp(a.Steering*a.Speed*5,-12,12)));
                Extra(TransitModels.Special+special,m,new Vector4(Cos(angle),Sin(angle),a.Braking?1:0,a.Steering-1));
                if(special!=2){
                    int fit=a.CargoCycle?a.Style:(int)(Geo.Hash((uint)a.Id)%6);
                    var seated=StreetModels.RiderFit(m,special);
                    var stride=StreetModels.Resident(a.CargoCycle?48+pedal:48,a.Id);
                    if(!a.CargoCycle)stride.w+=5;
                    stride.y=a.Speed<.15f?1:0;
                    if(counts[TransitModels.Riders+fit]<DrawCapacity)Extra(TransitModels.Riders+fit,seated,stride);
                }
            }else if(fleet>=0){
                motion.z+=2*(dressView?.PackAt(a.Tile)?.Paint(a.CarOwner,fleet)??ImportedFleet.Paint(a.CarOwner,fleet));
                Extra(TransitModels.Fleet+fleet,m,motion);
            }else if(platform){
                platformCrowd[model]??=new Matrix4x4[Capacity+1];
                platformCrowd[model][platformCounts[model]++]=m;
            }else if(walk&&!a.Bicycle&&(a.Id>0||serviceHand)&&model>=TransitModels.PersonDetail&&
                     sq*StreetModels.DistanceFactor*crowdFactor<94*94&&counts[TransitModels.Riders+a.Style]<DrawCapacity){
                // This batch survives indirect culling of the distant crowd.
                Extra(TransitModels.Riders+a.Style,m,motion);
            }else{
                // Group all walk phases of a style together. Keep the legacy
                // platform mesh slots intact for the underground cutaway.
                if(model>=TransitModels.CarDetail && model<TransitModels.Ambulance){
                    int key=walk?8+a.Style:a.Model;
                    if(walk)model=TransitModels.PersonDetail+a.Style*StreetPeople.WalkFrames;
                    actorStates[key]??=new Vector4[DrawCapacity+1];
                    actorStates[key][counts[model]]=motion;
                }
                if(a.Scooter){
                    var rider=m;
                    rider.m13+=.166f;
                    Extra(TransitModels.Riders+Clamp(a.Style,0,7),rider,
                        StreetModels.Dress(new Vector4(0,.86f,.04f,-4),a.Id));
                }else if(a.Bicycle){
                    // Keep the same resident, paint and matching crank at both distances.
                    int frame=model<TransitModels.FarCycle?pedal:pedal/3*3;
                    var riding=StreetModels.Resident(48+frame,a.Id);
                    riding.y=a.Hold==TrafficHold.None?0:1;
                    Extra(TransitModels.Riders+Clamp(a.Style,0,7),m,riding);
                }
                instances[model][counts[model]++]=m;
                if(actorDispatch!=null && a.Kind!=StreetKind.Parked && !a.Urgent && !a.Bicycle){
                    int style=walk?8+a.Style:a.Model;
                    int proxy=walk?TransitModels.Pedestrian+2*a.Style+((int)(gait*.25f)&1):a.Model;
                    actorDispatch.Add(m,style,proxy,motion,a.Id,walk,crowdFactor);
                }
            }
            if(a.Outing&&a.Activity==StreetActivity.None&&walk&&!a.Shopping&&!a.GardenStop&&!a.Bicycle&&a.Style!=6&&a.Id>0&&HashDog(a.Id))
                a.Activity=StreetActivity.WalkingDog;
            if(a.Taxi&&!walk)TaxiAtKerb(a,sq);
            if(walk||a.Collecting||a.Special==3)StreetProps(a,m,cycle,sq);
            Street.Add(a);
            if(LocalTraffic&&a.Urgent)lights.Beacon(a);
            if(LocalTraffic&&(a.Braking||a.Indicator!=0&&sq<104*104)&&a.Kind==StreetKind.Driver)lights.Brake(a);
        }

        internal bool RefreshPaused(Camera camera,float time,int routes){
            // Rebuild a new view or edited network even while time is stopped.
            if((camera.transform.position-eye).sqrMagnitude>1)scanTicks=23;
            return routes!=network||revision!=sim.Revision||time!=hour||scannedHour<0||cursor<requested||
                Cutaway!=lastCutaway||(camera.transform.position-eye).sqrMagnitude>1;
        }

        internal void Tick(float simSeconds,Camera camera,float time,int routes,int selected,bool advance=true,bool render=true)
        {
            hour=time;
            Shader.SetGlobalFloat("_StreetSeconds",(float)(CitySecond%3600));
            if(advance){
                UpdateConditions(routes);
                EnsureDay(routes);
                scanTicks++;
            }
            float dt=Clamp(simSeconds,0,.25f);
            eye=camera.transform.position;
            Vector3 look=camera.transform.forward;
            Vector3 target=eye+look*(eye.y/Max(.1f,-look.y));
            if(render){
                cabinBudget=frameCost>.03f?3:frameCost>.019f?7:14;
                sidewalk.Clear();propBudget=frameCost>.032f?12:40;
                frameCost=Lerp(frameCost,Min(.05f,Time.unscaledDeltaTime),.045f);
                LocalConditions(target);
            }
            bool close=LocalTraffic&&(target-eye).sqrMagnitude<305*305;
            int desired=!close?BaseCapacity:CityRendering.PriorClock?
                BaseCapacity+RoundToInt((Capacity-BaseCapacity)*InverseLerp(.032f,.018f,frameCost)):Capacity;
            bool resize=Abs(desired-budget)>=48||desired==BaseCapacity&&budget!=BaseCapacity;
            float moved=(target-center).sqrMagnitude;
            // Only the nearby render pool uses these polylines. Submit
            // rejects even the longest-range Paris cars beyond 1,900 m.
            // Start preparing well before they enter range. Keep timetable,
            // day indexing, fleet, parking and local physics on their usual
            // paths, including when following a traveller or viewing a line.
            bool overview=!CityRendering.PriorOverview&&eye.y>5000&&
                !LocalTraffic&&Cutaway<0&&selected==0&&RealRegion.Active&&RealRegion.Current.world==5;
            if(advance){
                if(overview)scannedHour=-1;
                else if(scannedHour<0||Abs(scannedHour-hour)>.12f||Cutaway!=lastCutaway||
                   ScanDue&&(resize||Abs(scannedHour-hour)>.003f||moved>(close?576:1600))){
                    if(resize)budget=desired;
                    Nearby(target);
                }
                if(!overview)Prepare();
                EngineOnSite(out curbEngine);
                PrepareMedicalStops();
                PrepareStops(target,routes,selected);
                if(LocalTraffic)AdvanceTraffic(target,selected,routes);
                else{lastSecond=-1;Street.Traffic=null;}
            }else if(lastSecond>=0)Street.Traffic=nearby;
            if(!render)return;
            GeometryUtility.CalculateFrustumPlanes(camera,planes);
            Sheltered=poolCount=contactCount=sprayCount=0;
            lampsOn=Rain>.35f || Shader.GetGlobalFloat("_Night")>.01f || Shader.GetGlobalFloat("_Dusk")>.01f;
            if(actorDispatch!=null)actorDispatch.count=0;
            Array.Clear(counts,0,counts.Length);Array.Clear(platformCounts,0,counts.Length);occupied.Clear();occupancy=0;trackedDepth=0;
            arrivalCount=0;
            // Regular-city road and park poses are ground-level. Beyond
            // this altitude even the 1100 m vehicle range cannot reach them.
            // Keep planning, retention, dispatch and physics on the same ticks.
            bool aboveStreets=!CityRendering.PriorEastFrame&&!RealRegion.Active&&
                eye.y>2200&&!LocalTraffic&&Cutaway<0&&selected==0;
            if(LocalTraffic&&lastSecond>=0)DrawTraffic(camera);
            else{
                if(curbEngine.FireRun)Submit(curbEngine,0,true,false);
                foreach(var unit in medicalStops)Submit(unit,0,true,false);
                // The stop lines depend only on the planned path and road
                // geometry. Spread their intersection tests over the approach
                // to street scale. No actor, light or clock is advanced here.
                if((target-eye).sqrMagnitude<720*720 && passengers!=null){
                    var signals=passengers.RoadSignals;
                    double until=CityRendering.Replay?double.PositiveInfinity:Time.realtimeSinceStartupAsDouble+.00125;
                    foreach(var j in pool)
                        if(j.PrepareStops(signals)&&Time.realtimeSinceStartupAsDouble>=until)break;
                }
                if(selected>0&&sim.Traveler(selected,out var c)&&SampleAt(c,hour,routes,out var actor,out float gait))
                    Draw(actor,gait,true);
                if(!overview&&!aboveStreets)foreach(var j in pool)
                    if(j.id!=0&&j.id!=selected&&j.Sample(sim,hour,out var a,out float step))Draw(a,step,false);
                DrawScheduledRemovals(selected);
                AdmitArrivals();
            }
            activeShops=0;
            if(!aboveStreets)DrawGardens(selected);
            if(Cutaway<0&&eye.y<180){
                onScreen.Clear();ExtraPeople=0;
                // Frame time can change mesh detail, but must not change who is outside.
                extraLimit=152;
                for(int k=0;k<Street.Count;k++)if(Street.Items[k].Id>0)onScreen.Add(Street.Items[k].Id);
                DrawEvacuations(target);
                DrawAudience(target);
                ServiceCrews();
                Streetside(camera,target);
                DrawVisits(target);
                NeighbourWalks(target);
            }else{detail.Clear();ExtraPeople=0;}
            Shader.SetGlobalInteger(glowCount,activeShops);
            if(activeShops!=0){
                Shader.SetGlobalVectorArray(glowPositions,shopLights);
                Shader.SetGlobalVectorArray(glowNormals,shopNormals);
            }
            StreetPrints(camera);
            PublishBrushes();
            ShowProps(camera);
            SubmitActors(camera);
            streetLibrary?.RankPortraits(eye,instances,counts,extraMotion);
            DrawMetroRiders(camera);
            DrawBeams(camera);
            boats.Tick(dt,camera);
            var draw=new RenderParams(material){
                camera=camera, layer=0, shadowCastingMode=ShadowCastingMode.On,
                receiveShadows=true, lightProbeUsage=LightProbeUsage.Off,
                motionVectorMode=MotionVectorGenerationMode.ForceNoMotion
            };
            if(Cutaway>=0){
                var under=new RenderParams(platformMaterial){camera=camera,shadowCastingMode=ShadowCastingMode.Off,
                    lightProbeUsage=LightProbeUsage.Off,motionVectorMode=MotionVectorGenerationMode.ForceNoMotion};
                for(int i=0;i<models.Length;i++)if(platformCounts[i]!=0)
                    Graphics.RenderMeshInstanced(under,models[i],0,platformCrowd[i],platformCounts[i]);
            }
            CanReplay=Cutaway<0;
            // Parked vehicles are independent of the bounded moving-trip
            // pool. Submit in batches even when hundreds share one mesh.
            foreach(var lot in Parking.lots.Values){
                if(lot.id==Draft || lot.stays.Count==0&&lot.eventCars.Count==0 ||
                    !GeometryUtility.TestPlanesAABB(planes,new Bounds(lot.center,new Vector3(100,6,100))))continue;
                for(int k=0;k<lot.stays.Count+lot.eventCars.Count;k++){
                    var stay=k<lot.stays.Count?lot.stays[k]:lot.eventCars[k-lot.stays.Count];
                    if(!stay.Here(time*60)||stay.Expected(time*60))continue;
                    var parked=stay.Parked;
                    if((parked.Position-eye).sqrMagnitude<70*70)parked.DoorFraction=stay.DoorAt(time*60);
                    int mesh=TransitModels.CarDetail+parked.Model;
                    int vehicle=ImportedFleet.Select(parked);
                    if(vehicle>=0)mesh=TransitModels.Fleet+vehicle;
                    if(counts[mesh]>=Capacity){CanReplay=false;Flush(draw,mesh);counts[mesh]=0;}
                    Draw(parked,0,false);
                }
            }
            DrawContacts(camera);
            for(int i=0;i<models.Length;i++)if(counts[i]>0)Flush(draw,i);
        }

        // Tick clears the lists before adding the next set of actors.
        // A split parking batch cannot be replayed from the final list.
        internal bool CanReplay{get;private set;}
        internal void ReflectStreet(Camera camera){
            if(Cutaway>=0||material==null)return;
            if(ActorGpuActive)actorDispatch.DrawVisible(camera);
            var draw=new RenderParams(material){camera=camera,layer=0,shadowCastingMode=ShadowCastingMode.Off,
                receiveShadows=false,lightProbeUsage=LightProbeUsage.Off,
                motionVectorMode=MotionVectorGenerationMode.ForceNoMotion};
            if(detail.Count>0&&shopMotion)Graphics.RenderMesh(draw,shopMotion,0,Matrix4x4.identity);
            if(sidewalk.Count>0&&sidewalkMesh)Graphics.RenderMesh(draw,sidewalkMesh,0,Matrix4x4.identity);
            if(streetLibrary!=null)streetLibrary.reflecting=true;
            try{
                for(int i=0;i<models.Length;i++)if(counts[i]>0)Flush(draw,i);
            }finally{
                if(streetLibrary!=null)streetLibrary.reflecting=false;
            }
        }
        internal void Replay(Camera camera){
            if(ActorGpuActive)actorDispatch.Render(this,camera,false);
            streetLibrary?.RankPortraits(eye,instances,counts,extraMotion);
            DrawMetroRiders(camera);
            DrawBeams(camera);DrawContacts(camera);
            // During asynchronous day rollover reuse the submitted geometry
            // without consulting population data owned by the running jobs.
            if(detail.Count>0&&shopMotion)Graphics.RenderMesh(new RenderParams(material){camera=camera},shopMotion,0,Matrix4x4.identity);
            if(sidewalk.Count>0&&sidewalkMesh)Graphics.RenderMesh(new RenderParams(material){camera=camera},sidewalkMesh,0,Matrix4x4.identity);
            boats.Tick(0,camera);
            if(LocalTraffic)lights.Draw(camera,junctions,(float)CitySecond);
            var draw=new RenderParams(material){
                camera=camera,layer=0,shadowCastingMode=ShadowCastingMode.On,
                receiveShadows=true,lightProbeUsage=LightProbeUsage.Off,
                motionVectorMode=MotionVectorGenerationMode.ForceNoMotion
            };
            for(int i=0;i<models.Length;i++)if(counts[i]>0)Flush(draw,i);
        }

        void Flush(RenderParams draw,int i)
        {
            // The second draw carries the light bar, pump and roof hardware.
            if(i==TransitModels.Fire||i==TransitModels.Ambulance){
                bool fire=i==TransitModels.Fire;
                streetLibrary.Emergency(draw,fire,instances[i],counts[i],emergencyMotion[fire?0:1]);
            }
            if(i>=TransitModels.Fleet)
                streetLibrary.FleetBatch(draw,i-TransitModels.Fleet,instances[i],counts[i],extraMotion[i-TransitModels.Riders]);
            else if(i>=TransitModels.Riders){
                int style=i-TransitModels.Riders;
                streetLibrary.Actors(draw,TransitModels.PersonDetail+style*StreetPeople.WalkFrames,
                    instances[i],counts[i],extraMotion[i-TransitModels.Riders]);
            }
            else if(i>=TransitModels.CarDetail && i<TransitModels.Ambulance){
                int key=i<TransitModels.PersonDetail?i-TransitModels.CarDetail:
                    8+(i-TransitModels.PersonDetail)/StreetPeople.WalkFrames;
                streetLibrary.Actors(draw,i,instances[i],counts[i],i<TransitModels.Standing?actorStates[key]:null);
            }
            else if(SystemInfo.supportsInstancing && material.enableInstancing)
                Graphics.RenderMeshInstanced(draw,models[i],0,instances[i],counts[i]);
            else
                for(int j=0;j<counts[i];j++)
                    Graphics.DrawMesh(models[i],instances[i][j],material,0,draw.camera);
        }

        public void Dispose()
        {
            CompleteStreetIndex();
            prints?.Dispose();SnowPrints.Hide();
            rainStreets?.Dispose();gauge?.Dispose();
            Shader.SetGlobalInteger(glowCount,0);
            Shader.SetGlobalInteger(sweepCount,0);
            Shader.SetGlobalVector(roomArea,Vector4.zero);
            if(roomMap)UnityEngine.Object.Destroy(roomMap);
            actorDispatch?.Dispose();
            if(sidewalkMesh)UnityEngine.Object.Destroy(sidewalkMesh);
            if(shopMotion)UnityEngine.Object.Destroy(shopMotion);
            if(contactInk)UnityEngine.Object.Destroy(contactInk);
            Shader.SetGlobalInt(coneCount,0);
            if(sprayInk)UnityEngine.Object.Destroy(sprayInk);
            if(contactQuad)UnityEngine.Object.Destroy(contactQuad);
            if(beams)UnityEngine.Object.Destroy(beams);
            if(footprint)UnityEngine.Object.Destroy(footprint);
            if(periodMasks.IsCreated)periodMasks.Dispose();
            taxiDesk.Dispose();
            candidates.Dispose();
            lights?.Dispose();
            boats.Dispose();
            UnityEngine.Object.Destroy(platformMaterial);
            foreach(Mesh model in models) UnityEngine.Object.Destroy(model);
        }
    }
}
