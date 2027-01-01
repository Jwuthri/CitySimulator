using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Jobs.LowLevel.Unsafe;
using Unity.Mathematics;

namespace Haven
{
    // Typical one-way minutes from one zone to another. Zero means that the
    // way of travelling is not offered. Fare is in cents, averaged like Transit
    // over the Served sample trips (out of four) that a service reaches.
    internal struct ZoneTrip
    {
        public ushort Walk,Cycle,Car,Transit,Fare;
        public byte Served;
    }

    // Everyone in one home zone who works or studies in the same place.
    internal struct Flow
    {
        public int To;          // Zone index plus one. Zero is outside the zones, such as a regional job.
        public int4x2 People;   // By TravelMode. Home counts those who stay in today.
        public int Students;
        public int Total=>math.csum(People.c0)+math.csum(People.c1);
        public int By(TravelMode mode)=>People[(int)mode>>2][(int)mode&3];
    }

    // Row zero holds homes without a street. Row n+1 is zone n.
    internal struct FlowRow
    {
        public int FirstLot,Lots,First,Count;
        public int4x2 Others; // Trips that are no commute, such as a park or clinic visit.
    }

    // The busiest stretch of one service today.
    internal struct Crowd
    {
        public int HourlySeats,Wanted,Carried,LeftBehind;
        public int Delay; // Mean extra wait there, in 1/64 minute.
    }

    // Door-to-door minutes for each way of travelling. The minutes come from
    // Journey, as in RoutineJob.Commute. Residents then add habit and taste,
    // which these times leave out.
    internal struct TripTimes
    {
        internal const int Unit=64,MaxDelay=60;
        const int Leave=525,Return=1005; // Middle of the shift start and end times.
        [ReadOnly] public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<Site> Sites;
        [ReadOnly] public NativeArray<ushort> Route;
        [ReadOnly] public NativeArray<int> Stops,Metro,MetroHeadways,Delays;
        [ReadOnly] public NativeArray<float> Headways;
        [ReadOnly] public NativeArray<ulong> RailAccess;
        [ReadOnly] public NativeArray<RailStop> Stations;
        [ReadOnly] public NativeArray<ChangePath> Changes;
        [ReadOnly] public NativeArray<WalkLink> Access;
        [ReadOnly] public NativeArray<int2> Ranges;
        public bool RailEnabled,HasChanges,TransitPass;
        public int Size,Tariffs;

        internal static int Cell(int lot,int size)=>lot%size/Zone.Side+lot/size/Zone.Side*((size+Zone.Side-1)/Zone.Side);
        // Comparable costs in tenths of a minute. Keep forecast delays out
        // of the physical timetable used to reserve the actual seats.
        internal static int QueueCost(int delay)=>(delay*10+Unit/2)/Unit;
        internal static int BusWait(float headway)=>headway>0?math.max(1,(int)math.ceil(headway*.5f)):2;
        internal static int RoadMinutes(int blocks,int from,int to)=>math.min(MaxDelay,(int)((long)blocks*(from+to)/(2*Unit*60)));
        float Crowding(int service)=>Delays[service]*(1f/Unit);
        int Fare(int service)=>TransitPass?0:TicketPrice.For(service,Tariffs);

        public int Blocks(int home,int work)=>Journey.Distance(home,work,Size,Sites,Route);
        public int Walk(int home,int blocks)=>math.max(2,Journey.OnFoot(blocks,Sites[home].Group==Map.Length+1));
        public static int Cycle(int blocks)=>blocks<5||blocks>30?0:Journey.Ride(blocks);

        public int Car(int home,int work,int blocks,int start=Leave,int end=Return){
            int from=Sites[home].Front,to=Sites[work].Front;
            if(!Journey.Gateway(ref to,work,Map,Sites,Size)||!Journey.Drivable(from,to,Map,Sites,Route))return 0;
            int minutes=math.min(150,Journey.Drive(blocks,Sites[home].Traffic)+
                Journey.QueueMinutes(home,work,Size,blocks,start,end,Sites,Route));
            // Seconds per block that yesterday's cars lost beyond the forecast.
            return minutes+RoadMinutes(blocks,Delays[Passengers.Services+Cell(home,Size)],Delays[Passengers.Services+Cell(work,Size)]);
        }

        // Fastest service including the wait for a seat. Zero when none helps.
        public float Transit(int home,int work,int blocks,out int fare){
            float best=float.MaxValue;
            bool regional=Sites[home].Group==Map.Length+1;
            fare=0;
            for(int line=0;line<Passengers.M;line++){
                int start=Stops[home*Passengers.M+line]-1,end=Stops[work*Passengers.M+line]-1;
                if(start<0||end<0||start==end)continue;
                int walk=Journey.Blocks(home,start,Size)+Journey.Blocks(work,end,Size);
                if(walk>=blocks)continue;
                float minutes=Journey.Bus(walk,blocks,BusWait(Headways[line]),regional)+Crowding(line);
                if(minutes<best){best=minutes;fare=Fare(line);}
            }
            int shared=blocks<8?0:Map[home].metroMask&Map[work].metroMask;
            int stride=Metro.Length/Map.Length;
            for(int line=0;shared!=0;line++,shared=(int)((uint)shared>>1)){
                if((shared&1)==0)continue;
                int from=Metro[home*stride+line],to=Metro[work*stride+line];
                int start=(from&524287)-1,end=(to&524287)-1;
                if(start<0||end<0||start==end)continue;
                int walk=Journey.Blocks(home,start,Size)+Journey.Blocks(work,end,Size);
                if(walk>=blocks)continue;
                int ride=math.abs((int)((uint)from>>19)-(int)((uint)to>>19));
                float minutes=Journey.Metro(walk,ride,math.max(1,(MetroHeadways[line]+1)/2),regional)+Crowding(Passengers.M+line);
                if(minutes<best){best=minutes;fare=Fare(Passengers.M+line);}
            }
            ulong origins=RailAccess[home],ends=RailAccess[work];
            if(RailEnabled&&origins!=0&&ends!=0)
            for(int r=0;r<RailNetwork.LineCount;r++){
                int a=(int)((origins>>(r*8))&255)-1,b=(int)((ends>>(r*8))&255)-1;
                if(a<0||b<0||a==b)continue;
                RailStop start=Stations[r*16+a],end=Stations[r*16+b];
                int walk=Journey.Blocks(home,start.Tile,Size)+Journey.Blocks(work,end.Tile,Size);
                if(walk>=blocks)continue;
                float minutes=Journey.Rail(r,walk,(start.Headway+1)/2,start,end,math.abs(a-b),regional)+Crowding(Passengers.S+r);
                if(minutes<best){best=minutes;fare=Fare(Passengers.S+r);}
            }
            if(HasChanges&&blocks>=10){
                var from=Ranges[home];var to=Ranges[work];
                for(int i=from.x;i<from.y;i++)
                for(int j=to.x;j<to.y;j++){
                    var path=Changes[Access[i].Node*ServiceId.Nodes+Access[j].Node];
                    int time=Access[i].Time+Access[j].Time+path.Time;
                    if(path.Time==0||time>1500||time*.1f>=best)continue;
                    int first=Access[i].Node/ServiceId.Slots,last=Access[j].Node/ServiceId.Slots;
                    float minutes=(time+5)/10+Crowding(first)+Crowding(last)+(path.Via==0?0:Crowding(path.Via-1));
                    if(minutes>=best)continue;
                    best=minutes;
                    fare=math.max(math.max(Fare(first),Fare(last)),path.Via==0?0:Fare(path.Via-1));
                }
            }
            return best==float.MaxValue?0:best;
        }
    }

    // List home lots by zone and reserve room for every possible destination.
    [BurstCompile(CompileSynchronously=true)]
    internal struct FlowPlanJob:IJob
    {
        [ReadOnly] public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<int> Buildings,Counters,ZoneOf;
        [ReadOnly] public NativeList<Zone> Zones;
        public NativeList<FlowRow> Rows;
        public NativeList<int> Lots;
        public NativeList<Flow> Flows;

        public void Execute(){
            int rows=Zones.Length+1,first=0,room=0;
            Rows.Clear();Rows.Resize(rows,NativeArrayOptions.ClearMemory);
            var people=new NativeArray<int>(rows,Allocator.Temp);
            for(int j=0;j<Counters[4];j++){
                int lot=Buildings[j];
                if(Map[lot].kind!=Kind.Homes||Map[lot].people==0)continue;
                Rows.ElementAt(ZoneOf[lot]).Lots++;
                people[ZoneOf[lot]]+=Map[lot].people;
            }
            for(int i=0;i<rows;i++){
                ref var row=ref Rows.ElementAt(i);
                row.FirstLot=first;first+=row.Lots;row.Lots=0;
                row.First=room;room+=math.min(people[i],rows);
            }
            Lots.ResizeUninitialized(first);
            Flows.ResizeUninitialized(room);
            for(int j=0;j<Counters[4];j++){
                int lot=Buildings[j];
                if(Map[lot].kind!=Kind.Homes||Map[lot].people==0)continue;
                ref var row=ref Rows.ElementAt(ZoneOf[lot]);
                Lots[row.FirstLot+row.Lots++]=lot;
            }
        }
    }

    // Count every commuter once from their planned day, and add transit riders
    // to the stretches of line they use. Each home zone is independent and its
    // flows keep resident order, so thread timing cannot change the result.
    [BurstCompile(CompileSynchronously=true)]
    internal struct FlowJob:IJobParallelForDefer
    {
        internal const int Hours=24,Cells=2*Hours*ServiceId.Slots,Stride=Passengers.Services*Cells;
        [ReadOnly] public NativeArray<Citizen> People;
        [ReadOnly] public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<Site> Sites;
        [ReadOnly] public NativeArray<int> ZoneOf,StopOrder,Lots;
        [ReadOnly] public NativeArray<InterchangeStop> Nodes;
        [NativeDisableParallelForRestriction] public NativeArray<FlowRow> Rows;
        [NativeDisableParallelForRestriction] public NativeArray<Flow> Flows;
        // One block per worker thread. Only sums leave it.
        [NativeDisableParallelForRestriction] public NativeArray<int> Load;
        [NativeSetThreadIndex] int thread;

        public void Execute(int index){
            var row=Rows[index];
            var seen=new NativeArray<int>(Rows.Length,Allocator.Temp);
            for(int j=0;j<row.Lots;j++){
                int lot=Lots[row.FirstLot+j],start=Sites[lot].Start;
                for(int i=start;i<start+Map[lot].people;i++){
                    var c=People[i];
                    int mode=(int)c.Travel;
                    if(c.HasJob||c.School>=0){
                        int to=c.Work>=0?ZoneOf[c.Work]:c.RegionalJob!=0?0:ZoneOf[c.School];
                        if(seen[to]==0){
                            Flows[row.First+row.Count]=new Flow{To=to};
                            seen[to]=++row.Count;
                        }
                        bool leaves=c.ClinicAddress==0&&!c.RecoveryDay;
                        int at=row.First+seen[to]-1,shown=leaves?mode:0;
                        var flow=Flows[at];
                        flow.People[shown>>2][shown&3]++;
                        if(!c.HasJob)flow.Students++;
                        Flows[at]=flow;
                        if(!leaves)row.Others[mode>>2][mode&3]++;
                    }else row.Others[mode>>2][mode&3]++;
                    if(c.UsesTransit)Ride(c);
                }
            }
            Rows[index]=row;
        }

        void Ride(in Citizen c){
            int service=Passengers.Service(c),from=c.RailFrom,to=c.RailTo;
            if(!c.Transfer&&service<Passengers.S){
                from=Ordinal(service,c.Board);to=Ordinal(service,c.Alight);
            }
            int leave=(c.StartMinute-c.Outbound+2880)%1440/60,back=c.EndMinute%1440/60;
            Leg(service,from,to,leave,back);
            if(c.Transfer)Leg(c.SecondService,c.SecondFrom,c.SecondTo,leave,back);
            if(c.Onward!=0)Leg(c.ThirdService,c.ThirdFrom,c.ThirdTo,leave,back);
        }

        int Ordinal(int service,int tile){
            if(service<Passengers.M)return StopOrder[service*Map.Length+tile];
            for(int k=0;k<ServiceId.Slots;k++)if(Nodes[service*ServiceId.Slots+k].Tile==tile)return k;
            return -1;
        }

        void Leg(int service,int from,int to,int leave,int back){
            if((uint)from>=ServiceId.Slots||(uint)to>=ServiceId.Slots||from==to)return;
            Mark(service,from,to,leave);
            Mark(service,to,from,back);
        }

        // Record only where riders get on and off. CrowdJob sums along the line.
        // Buses run round a loop. Other services turn back at each end.
        void Mark(int service,int from,int to,int hour){
            bool loop=service<Passengers.M,reverse=!loop&&from>to;
            int at=thread*Stride+service*Cells+((reverse?Hours:0)+hour)*ServiceId.Slots;
            Load[at+(reverse?to:from)]++;
            Load[at+(reverse?from:to)]--;
            if(loop&&from>to)Load[at]++;
        }
    }

    // Queue each stretch hour by hour. Whoever finds no seat waits for the next hour.
    // ponytail: the fullest stretch sets one delay for the whole service. Keep
    // a delay per stop if long lines need quiet ends to stay attractive.
    [BurstCompile(CompileSynchronously=true)]
    internal struct CrowdJob:IJobParallelFor
    {
        [NativeDisableParallelForRestriction] public NativeArray<int> Load;
        [ReadOnly] public NativeArray<float> Headways;
        [ReadOnly] public NativeArray<int> Seats,Delays;
        [NativeDisableParallelForRestriction] public NativeArray<int> Next;
        public NativeArray<Crowd> Crowds;
        public bool Advance;

        // Move a quarter of the way each day. Small gaps still close exactly.
        internal static int Ease(int now,int seen){
            int gap=seen-now;
            return now+(math.abs(gap)<4?(int)math.sign((float)gap):gap/4);
        }

        public void Execute(int service){
            var riders=new NativeArray<int>(FlowJob.Cells,Allocator.Temp);
            for(int at=service*FlowJob.Cells;at<Load.Length;at+=FlowJob.Stride)
            for(int i=0;i<FlowJob.Cells;i++){riders[i]+=Load[at+i];Load[at+i]=0;}
            Crowds[service]=default;
            // A closed line forgets its queue at midnight, not on a refresh. A
            // loading city is refreshed once before its lines are attached.
            if(Advance)Next[service]=0;
            if(Headways[service]<=0)return;
            int seats=math.max(1,(int)(60*Seats[service]/Headways[service]));
            var worst=new Crowd{HourlySeats=seats};
            for(int way=0;way<2;way++){
                for(int stop=0;stop<ServiceId.Slots;stop++){
                    int waiting=0,peak=0,carried=0;
                    long total=0,late=0;
                    for(int hour=0;hour<FlowJob.Hours;hour++){
                        int at=(way*FlowJob.Hours+hour)*ServiceId.Slots+stop;
                        if(stop>0)riders[at]+=riders[at-1];
                        int wanted=waiting+riders[at],board=math.min(wanted,seats);
                        total+=riders[at];waiting=wanted-board;late+=waiting;
                        peak=math.max(peak,riders[at]);carried=math.max(carried,board);
                    }
                    if(total==0)continue;
                    int delay=(int)math.min(TripTimes.MaxDelay*TripTimes.Unit,late*60*TripTimes.Unit/total);
                    if(delay<worst.Delay||delay==worst.Delay&&peak<=worst.Wanted)continue;
                    worst.Delay=delay;worst.Wanted=peak;worst.Carried=carried;worst.LeftBehind=waiting;
                }
            }
            Crowds[service]=worst;
            if(Advance)Next[service]=Ease(Delays[service],worst.Delay);
        }
    }

    // Seconds per block that today's cars lost beyond the forecast which
    // drivers planned with, averaged over the busy streets of each cell.
    [BurstCompile(CompileSynchronously=true)]
    internal struct RoadDelayJob:IJob
    {
        [ReadOnly] public NativeArray<Site> Sites;
        [ReadOnly] public NativeArray<int> Roads,Counters,Delays;
        public NativeArray<int> Next;
        public int Size;
        public void Execute(){
            int cells=Next.Length-Passengers.Services;
            var lost=new NativeArray<float2>(cells,Allocator.Temp);
            for(int j=0;j<Counters[1];j++){
                var q=Sites[Roads[j]].Queues;
                int seen=(q.Morning+q.Evening)/2;
                if(seen==0)continue;
                float extra=RoadQueues.Seconds(seen)-RoadQueues.Seconds((q.ExpectedAM+q.ExpectedPM)/2);
                lost[TripTimes.Cell(Roads[j],Size)]+=new float2(math.max(0,extra)*seen,seen);
            }
            for(int i=0;i<cells;i++){
                int at=Passengers.Services+i;
                Next[at]=CrowdJob.Ease(Delays[at],lost[i].y==0?0:(int)(lost[i].x/lost[i].y*TripTimes.Unit));
            }
        }
    }

    public sealed partial class CityState
    {
        // Extra minutes for services, then road cells. The first half is what
        // today was planned with, the second what tomorrow will use. Older
        // saves start without delays.
        public int[] CommuteDelays;
    }

    public sealed partial class CitySim
    {
        // Set by MetroNetwork next to MetroHeadways.
        internal int[] MetroSeats { get; }=new int[MetroNetwork.LineCount];
        NativeArray<int> delays,nextDelays,serviceSeats,serviceLoad;
        NativeArray<float> serviceHeadways;
        NativeArray<Crowd> crowds;
        NativeList<FlowRow> flowRows;
        NativeList<int> flowLots;
        NativeList<Flow> commutes;

        internal int CommuteRows=>flowRows.IsCreated?flowRows.Length:0;
        internal FlowRow CommuteRow(int i)=>flowRows[i];
        internal Flow CommuteFlow(int i)=>commutes[i];
        internal ZoneTrip ZoneTravel(int from,int to)=>zoneTrips[from*zones.Length+to];
        internal Crowd ServiceCrowd(int service)=>crowds[service];
        internal float ServiceHeadway(int service)=>serviceHeadways[service];
        internal int CommuteDelay(int i)=>delays[i];
        internal int RoadCells=>delays.Length-Passengers.Services;
        internal int CommuteDelayNext(int i)=>nextDelays[i];
        // Today's flows are being replaced while the next day is computed.
        internal bool CommutesReady=>!dayQueued&&commutes.IsCreated&&commutes.Length>0;

        // Where the workers of a lot's area live, or where its residents work.
        // Largest first. The key is a zone index, or -1 for outside the city.
        // Ways counts today's trips by car, by transit, and on foot or by bike.
        internal int Commuters(int lot,bool arriving,List<KeyValuePair<int,int>> places,out int3 ways){
            places.Clear();ways=default;
            int zone=ZoneFor(lot),all=0;
            if(zone<0)return 0;
            for(int i=arriving?0:zone+1;i<(arriving?flowRows.Length:zone+2);i++){
                var row=flowRows[i];
                for(int j=row.First;j<row.First+row.Count;j++){
                    var flow=commutes[j];
                    int workers=flow.Total-flow.Students;
                    if(arriving&&flow.To!=zone+1||workers==0)continue;
                    places.Add(new KeyValuePair<int,int>(arriving?i-1:flow.To-1,workers));
                    all+=workers;
                    // ponytail: pupils in the same flow are included. Split them out
                    // if schools and workplaces often share both ends.
                    ways+=new int3(flow.By(TravelMode.Car)+flow.By(TravelMode.Taxi),
                        flow.By(TravelMode.Bus)+flow.By(TravelMode.Metro)+flow.By(TravelMode.Train),
                        flow.By(TravelMode.Walk)+flow.By(TravelMode.Bicycle));
                }
            }
            places.Sort((a,b)=>a.Value!=b.Value?b.Value-a.Value:a.Key-b.Key);
            return all;
        }

        void InitCommutes(){
            int wide=(size+Zone.Side-1)/Zone.Side,n=Passengers.Services+wide*wide;
            delays=new NativeArray<int>(n,Allocator.Persistent);
            nextDelays=new NativeArray<int>(n,Allocator.Persistent);
            serviceSeats=new NativeArray<int>(Passengers.Services,Allocator.Persistent);
            serviceHeadways=new NativeArray<float>(Passengers.Services,Allocator.Persistent);
            crowds=new NativeArray<Crowd>(Passengers.Services,Allocator.Persistent);
            serviceLoad=new NativeArray<int>(JobsUtility.ThreadIndexCount*FlowJob.Stride,Allocator.Persistent);
            flowRows=new NativeList<FlowRow>(Allocator.Persistent);
            flowLots=new NativeList<int>(Allocator.Persistent);
            commutes=new NativeList<Flow>(Allocator.Persistent);
            if(State.CommuteDelays?.Length==2*n)for(int i=0;i<n;i++){
                delays[i]=math.clamp(State.CommuteDelays[i],0,TripTimes.MaxDelay*TripTimes.Unit);
                nextDelays[i]=math.clamp(State.CommuteDelays[n+i],0,TripTimes.MaxDelay*TripTimes.Unit);
            }
            State.CommuteDelays=null;
        }

        void DisposeCommutes(){
            if(!delays.IsCreated)return;
            delays.Dispose();nextDelays.Dispose();serviceSeats.Dispose();serviceHeadways.Dispose();crowds.Dispose();
            serviceLoad.Dispose();flowRows.Dispose();flowLots.Dispose();commutes.Dispose();
        }

        int[] SaveDelays(){
            var all=new int[2*delays.Length];
            NativeArray<int>.Copy(delays,all,delays.Length);
            NativeArray<int>.Copy(nextDelays,0,all,delays.Length,delays.Length);
            return all;
        }

        // Yesterday's crowding becomes today's planning input exactly once. Only
        // a completed day sets tomorrow's, because a refresh or a reload plans
        // the streets again after the day's growth and would measure another day.
        internal TripTimes TripRules { get; private set; }
        bool serviceCostChanged,roadCostChanged;
        TripTimes PlanTrips(bool advance){
            serviceCostChanged=roadCostChanged=false;
            if(advance){
                for(int i=0;i<delays.Length;i++){
                    if(delays[i]==nextDelays[i])continue;
                    if(i<Passengers.Services)serviceCostChanged|=TripTimes.QueueCost(delays[i])!=TripTimes.QueueCost(nextDelays[i]);
                    else roadCostChanged=true;
                }
                delays.CopyFrom(nextDelays);
            }
            for(int s=0;s<Passengers.Services;s++){
                if(s<Passengers.M){
                    int n=serviceCounts[s],first=s*ServiceId.Slots;
                    serviceSeats[s]=BusNetwork.Seats;
                    serviceHeadways[s]=n<2?0:InterchangeGraph.BusCycle(transitNodes[first+n-1].Offset+
                        math.max(1,Journey.Blocks(transitNodes[first+n-1].Tile,transitNodes[first].Tile,size)),n,busTimings[s])/
                        math.max(1,busTimings[s].x);
                    if(n>=2&&busTimings[s].x==0)serviceHeadways[s]=4;
                }else if(s<Passengers.S){
                    serviceSeats[s]=math.max(MetroLine.ShortTrain,MetroSeats[s-Passengers.M]);
                    serviceHeadways[s]=metroHeadways[s-Passengers.M];
                }else{
                    serviceSeats[s]=RailNetwork.Seats(s-Passengers.S);
                    serviceHeadways[s]=railEnabled?stations[(s-Passengers.S)*16].Headway:0;
                }
            }
            return TripRules=new TripTimes{Map=map,Sites=sites,Route=route,Stops=stops,Metro=metroAccess,MetroHeadways=metroHeadways,
                Delays=delays,Headways=serviceHeadways,RailAccess=railAccess,Stations=stations,Changes=changes,
                Access=walkLinks.AsArray(),Ranges=walkRanges,RailEnabled=railEnabled,HasChanges=hasInterchanges,
                TransitPass=State.TransitPass,Size=size,Tariffs=State.BusTariffs};
        }

        JobHandle CountCommutes(JobHandle planned,bool advance){
            var plan=new FlowPlanJob{Map=map,Buildings=buildings,Counters=counts,ZoneOf=zoneOf,Zones=zones,
                Rows=flowRows,Lots=flowLots,Flows=commutes}.Schedule(planned);
            var count=new FlowJob{People=residents,Map=map,Sites=sites,ZoneOf=zoneOf,StopOrder=stopOrder,
                Lots=flowLots.AsDeferredJobArray(),Nodes=transitNodes,Rows=flowRows.AsDeferredJobArray(),
                Flows=commutes.AsDeferredJobArray(),Load=serviceLoad}.Schedule(flowRows,1,plan);
            return new CrowdJob{Load=serviceLoad,Headways=serviceHeadways,Seats=serviceSeats,Delays=delays,
                Next=nextDelays,Crowds=crowds,Advance=advance}.Schedule(Passengers.Services,4,count);
        }

        JobHandle MeasureRoads(JobHandle ledger,bool advance)=>!advance?ledger:new RoadDelayJob{Sites=sites,Roads=roads,Counters=counts,
            Delays=delays,Next=nextDelays,Size=size}.Schedule(ledger);
    }
}
