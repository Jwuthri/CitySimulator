using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    public sealed partial class CitySim
    {
        // Daily life has finished writing residents. Publish bookings into the
        // same native array the route index and the inspector use for this day.
        internal void ReservePassengers(ReservationJob job)
        {
            job.serviceDay=State.Day;
            job.people=residents;
            job.riders=pendingAssignments;
            job.sites=sites;
            job.count=living;
            job.size=size;
            // Standalone schedule fixtures can omit the scratch containers.
            bool needRows=!job.runArrivals.IsCreated,needSpans=!job.soldOut.IsCreated;
            bool needSearches=!job.searches.IsCreated;
            if(needRows)job.runArrivals=new NativeArray<float>(1,Allocator.TempJob);
            if(needSpans)job.soldOut=new NativeArray<int2>(ReservationJob.SpanCount,Allocator.TempJob);
            if(needSearches)job.searches=new NativeArray<TripSearch>(0,Allocator.TempJob);
            try {
                job.ScheduleSearch(default).Complete();
                job.Run(); BookFans(job);
            }
            finally {
                if(needSearches)job.searches.Dispose();
                if(needSpans)job.soldOut.Dispose();
                if(needRows)job.runArrivals.Dispose();
            }
        }
    }

    internal struct TimetableEntry
    {
        internal int stop;
        internal float arrival,dwell;
    }

    internal struct RunInfo
    {
        internal int fleet,seats,stops,visits,first,words,offset,elevated;
        internal int times,firstRun,runCount;
        internal int riderWeight,revision;

        // Allocate the fractional last representative across successive departures.
        // For weight 5 and 162 seats the first five runs carry 32,32,33,32,33.
        internal int Slots(int run){
            if(riderWeight<=1)return seats;
            int i=run-First;
            return (i+1)*seats/riderWeight-i*seats/riderWeight;
        }
        internal float period,interval;
        internal bool loop;
        internal int First=>runCount>0?firstRun:-fleet;
    }

    // Only walking times, platforms and first offers are independent.
    // Even on an empty coach the seat decision waits for all earlier riders.
    internal struct TripSearch
    {
        internal float first,last;
        internal int from,to,outward,home;
    }

    [BurstCompile(CompileSynchronously=true)]
    internal struct TripSearchJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<Citizen> people;
        [ReadOnly] public NativeArray<int> riders;
        [ReadOnly] public NativeArray<RunInfo> services;
        [ReadOnly] public NativeArray<TimetableEntry> calls;
        [ReadOnly] public NativeArray<float> arrivals;
        [WriteOnly] public NativeArray<TripSearch> results;
        public int size;
        public bool regional;

        public void Execute(int index)
        {
            // The census may still be running at schedule time. Only the
            // occupied prefix needs to fetch a full citizen or write a result.
            if(index>=riders[0])return;
            var c=people[riders[index+1]];
            if(!c.UsesTransit||c.Transfer)return;
            int network=Passengers.Service(c);
            if((uint)network>=services.Length)return;
            var lookup=new ReservationJob{size=size,regional=regional,calls=calls,runArrivals=arrivals};
            results[index]=lookup.Search(c,services[network]);
        }
    }

    // A single ordered Burst pass makes every seat assignment deterministic
    // across reloads. All scratch arrays are reused between simulation days.
    [BurstCompile(CompileSynchronously=true)]
    internal partial struct ReservationJob : IJob
    {
        public int count,size,tariffs,serviceDay;
        public bool regional;
        public NativeArray<Citizen> people;
        [ReadOnly] public NativeArray<int> riders;
        public bool scanAll;
        [ReadOnly] public NativeArray<Site> sites;
        [ReadOnly] public NativeArray<RunInfo> services;
        [ReadOnly] public NativeArray<TimetableEntry> calls;
        [ReadOnly] public NativeArray<float> runArrivals;
        [ReadOnly] public NativeArray<TripSearch> searches;
        public NativeArray<ulong> occupied;
        public NativeList<Ticket> tickets;
        const int Width=ServiceId.Slots;
        internal const int SpanCount=Passengers.Services*Width*Width*2;
        public NativeArray<int2> soldOut;
        // What went wrong on the journey being booked.
        bool refused,packed;
        byte failedLeg;
        float waited;

        // Replace, never add. A refresh books the same day again, and
        // tomorrow's plan reads the last answer once.
        void Remember(ref Citizen c)
        {
            c.Memory.FailedLeg=failedLeg;
            int late=math.max(c.OutMinutes,c.HomeMinutes)-c.Commute;
            if(c.OutMinutes==0||c.HomeMinutes==0)c.Memory.Record(120,refused?TripTrouble.LeftBehind:TripTrouble.LongWait);
            else if(refused&&late>0)c.Memory.Record(math.min(80,16+2*late),TripTrouble.LeftBehind);
            else if(late>=10&&2*late>=c.Commute)
                c.Memory.Record(math.min(80,2*late),2*waited>=late?TripTrouble.LongWait:TripTrouble.SlowRoad);
            else c.Memory.Record(packed?16:0,TripTrouble.Packed);
        }

        internal JobHandle ScheduleSearch(JobHandle timetable){
            if(scanAll||count==0||searches.Length<count)return timetable;
            return new TripSearchJob{people=people,riders=riders,services=services,calls=calls,
                arrivals=runArrivals,results=searches,size=size,regional=regional}
                .Schedule(count,128,timetable);
        }

        // One bit per seat and route segment. Crossing the end of a loop
        // continues on the next circuit of the same bus, a fleet of runs away.
        int Reserve(RunInfo line,int run,int from,int to,bool commit)
        {
            int start=(run-line.First)*line.visits;
            int wrap=(line.fleet-1)*line.visits;
            int slots=line.Slots(run);
            if(to>line.visits)slots=math.min(slots,line.Slots(run+line.fleet));
            // On a bus the entire seat map fits in one word. A single full
            // segment (or an empty intersection) rules out this departure.
            // Split at the loop boundary once instead of testing every stop.
            if(line.words==1){
                if(slots==0)return -1;
                ulong freeSeats=ulong.MaxValue>>(64-slots);
                int baseIndex=line.offset+start;
                int firstEnd=baseIndex+math.min(to,line.visits);
                int secondStart=baseIndex+line.visits+wrap;
                int secondEnd=baseIndex+to+wrap;
                for(int i=baseIndex+from;i<firstEnd;i++){
                    freeSeats&=~occupied[i];
                    if(freeSeats==0)return -1;
                }
                for(int i=secondStart;i<secondEnd;i++){
                    freeSeats&=~occupied[i];
                    if(freeSeats==0)return -1;
                }
                if(commit){
                    ulong chosen=freeSeats&unchecked(0UL-freeSeats);
                    for(int i=baseIndex+from;i<firstEnd;i++)occupied[i]|=chosen;
                    for(int i=secondStart;i<secondEnd;i++)occupied[i]|=chosen;
                }
                return math.tzcnt(freeSeats);
            }
            for(int w=0;w<line.words;w++){
                ulong mask=0;
                for(int s=from;s<to;s++)mask|=occupied[line.offset+(start+s+(s>=line.visits?wrap:0))*line.words+w];
                if(mask==ulong.MaxValue)continue;
                ulong free=~mask;
                int seat=w*64+math.tzcnt(free);
                if(seat>=slots)return -1;
                if(!commit)return seat;
                ulong bit=free&unchecked(0UL-free);
                for(int s=from;s<to;s++)
                    occupied[line.offset+(start+s+(s>=line.visits?wrap:0))*line.words+w]|=bit;
                return seat;
            }
            return -1;
        }

        float Access(int lot,int stop)
        {
            int blocks=math.abs(lot%size-stop%size)+math.abs(lot/size-stop/size);
            // Mapped trips walk to a real entrance rather than a tile centre.
            // Allow a fifth above the 16 m lot at the 0.86 m/s walking pace,
            // plus the walk from the door and the platform approach.
            return regional?.84f+blocks*.37f:.52f+blocks*.56f;
        }

        // Search a stop column in the rows for which both ends of the trip
        // exist. For an outbound trip this is the destination column on the
        // same coach, possibly a fleet of runs after the boarding row.
        int FirstOffer(RunInfo line,int from,int to,int rows,bool back,float target)
        {
            int lo=0,hi=rows;
            int column=back?from:to<line.visits?to:to+(line.fleet-1)*line.visits;
            int index=line.times+column;
            while(lo<hi){
                int mid=(lo+hi)>>1;
                float visit=runArrivals[index+mid*line.visits];
                if(back?visit<target:visit<=target)lo=mid+1;
                else hi=mid;
            }
            return line.firstRun+lo-(back?0:1);
        }

        internal TripSearch Search(in Citizen c,RunInfo line)
        {
            var trip=new TripSearch{first=Access(c.Home,c.Board),last=Access(c.Daytime,c.Alight),
                outward=int.MinValue,home=int.MinValue};
            Stops(line,c.Board,c.Alight,out trip.from,out trip.to);
            // Absolute timetable rows apply to loop buses only. Regular
            // intervals and connecting legs retain their existing searches.
            if(line.runCount<=0||!line.loop||trip.from<0||trip.to<0||trip.from==trip.to||
               line.fleet<=0||line.visits<=0)return trip;
            int from=trip.from,to=trip.to;
            int rows=line.runCount-(from>to?line.fleet:0);
            if(rows>0)
                trip.outward=FirstOffer(line,from,from>to?to+line.visits:to,rows,false,
                    c.RoadArrival-trip.last-calls[line.first+to].dwell*.45f);
            rows=line.runCount-(to>from?line.fleet:0);
            if(rows>0)
                trip.home=FirstOffer(line,to,to>from?from+line.visits:from,rows,true,
                    c.RoadDeparture+(trip.last+.25f));
            return trip;
        }

        Ticket Book(in Citizen c,int member,int network,RunInfo line,int from,int to,bool back,float first,float last,float anchor,bool connection=false,int offer=int.MinValue)
        {
            var t=new Ticket{id=c.Id,member=member,home=c.Home,seat=-1,back=back,network=network,from=from,to=to,serviceDay=serviceDay,revision=line.revision,failure=1};
            if((uint)from>=line.stops||(uint)to>=line.stops||from==to||line.fleet<=0||line.visits<=0)return t;
            t.failure=2;
            int key=((network*Width+from)*Width+to)*2+(back?1:0);
            var full=soldOut[key];
            if(from>to){
                if(line.loop)to+=line.visits;
                else {from=line.visits-from;to=line.visits-to;}
            }
            var a=calls[line.first+from];
            var b=calls[line.first+to%line.visits];
            float bTime=b.arrival+(to>=line.visits?line.period:0);
            float ready=first+.25f;
            // Outbound journeys work back from shift start, return journeys
            // use the first available seat after work or school.
            bool scheduled=line.runCount>0;
            int wrap=to>=line.visits?line.fleet:0;
            int run,end;
            if(scheduled){
                int rows=line.runCount-wrap;
                if(rows<=0)return t;
                end=line.firstRun+rows;
                run=offer!=int.MinValue?offer:FirstOffer(line,from,to,rows,back,back?anchor+ready:anchor-last-b.dwell*.45f);
            }else{
                if(line.interval<=0)return t;
                end=(int)math.ceil(1440f/line.interval);
                run=back?(int)math.ceil((anchor+ready-a.arrival)/line.interval):
                    (int)math.floor((anchor-last-b.dwell*.45f-bTime)/line.interval);
            }
            for(;run>=line.First&&run<end;run+=back?1:-1){
                // Runs are ordered at every stop, and seats are only claimed,
                // never released, within one day's ordered reservation pass.
                // Jump across [x,y) only after Reserve rejected every run for
                // this exact stop pair. Never cache a timing or transfer miss.
                if(run>=full.x&&run<full.y){
                    refused=true;t.failure=3;
                    run=back?full.y-1:full.x;
                    continue;
                }
                float door,arrival;
                if(scheduled){
                    int row=line.times+(run-line.firstRun)*line.visits;
                    door=runArrivals[row+from];
                    arrival=runArrivals[row+to+(wrap==0?0:(wrap-1)*line.visits)];
                }else{
                    float start=run*line.interval;
                    door=start+a.arrival;arrival=start+bTime;
                }
                if(door-ready<0){if(back)continue;break;}
                if(arrival+b.dwell+last>1440){if(!back)continue;break;}
                if(arrival<door+a.dwell)continue;
                int seat=Reserve(line,run,from,to,!connection);
                if(seat<0){
                    refused=true;t.failure=3;
                    if(run==full.y)full.y++;
                    else if(run+1==full.x)full.x--;
                    else full=new int2(run,run+1);
                    soldOut[key]=full;
                    continue;
                }
                float spread=(seat%5)*.018f;
                t.failure=0;t.run=run;t.seat=seat;t.vehicle=(line.fleet-run%line.fleet)%line.fleet;
                t.doors=door;t.arrive=arrival;
                t.enter=door+a.dwell*(.46f+spread);
                t.aboard=door+a.dwell*(.82f+spread);
                t.exit=arrival+b.dwell*(.07f+spread);
                t.clear=arrival+b.dwell*(.37f+spread);
                t.start=back?anchor:math.max(0,math.floor(door-first-.28f-(c.Id%9)*.12f));
                t.queue=t.start+first;
                t.finish=back?math.ceil(t.clear+last):anchor;
                packed|=10*seat>=9*line.Slots(run);
                waited=math.max(waited,back?t.doors-anchor-ready:anchor-last-t.clear);
                break;
            }
            return t;
        }

        void Stops(RunInfo line,int board,int alight,out int from,out int to)
        {
            from=to=-1;
            for(int j=0;j<line.stops;j++){
                int stop=calls[line.first+j].stop;
                if(board==stop)from=j;
                if(alight==stop)to=j;
            }
        }

        // Every offer for one journey is on a distinct service. No seats
        // change hands until all departures and all walking links fit.
        void Claim(Ticket t)
        {
            RunInfo line=services[t.network];
            int from=t.from,to=t.to;
            if(from>to){
                if(line.loop)to+=line.visits;
                else {from=line.visits-from;to=line.visits-to;}
            }
            // The run was selected before testing the other connections.
            // A delayed door time cannot be divided by a nominal headway.
            int start=(t.run-line.First)*line.visits,wrap=(line.fleet-1)*line.visits;
            ulong bit=1UL<<(t.seat&63);
            for(int k=from;k<to;k++)
                occupied[line.offset+(start+k+(k>=line.visits?wrap:0))*line.words+(t.seat>>6)]|=bit;
        }

        int Connect(in Citizen c,int member,bool back,float first,float last)
        {
            int root=tickets.Length,n=c.LegCount;
            tickets.Resize(root+n,NativeArrayOptions.UninitializedMemory);
            // In both directions visit the far end first. Work backwards
            // from the shift for arrivals, forwards from the bell for returns.
            float anchor=back?c.RoadDeparture:c.RoadArrival;
            bool rolled=false;
            float after=last;
            bool valid=true;
            ulong used=0;
            for(int k=n-1;k>=0;k--){
                int leg=back?n-1-k:k;
                int network=c.ServiceAt(k);
                var line=(uint)network<services.Length?services[network]:default;
                // The transfer graph already resolved both platform ordinals.
                // Do not scan an entire timetable twice per leg per passenger.
                int from=k==0?c.RailFrom:k==1?c.SecondFrom:c.ThirdFrom;
                int to=k==0?c.RailTo:k==1?c.SecondTo:c.ThirdTo;
                if((uint)from>=line.stops||(uint)to>=line.stops||calls[line.first+from].stop!=c.BoardAt(k)||
                   calls[line.first+to].stop!=c.AlightAt(k))valid=false;
                float before=k==0?first:Access(c.AlightAt(k-1),c.BoardAt(k))+.62f;
                if(k>0){
                    int a=c.AlightAt(k-1),b=c.BoardAt(k);
                    int blocks=math.abs(a%size-b%size)+math.abs(a/size-b/size);
                    before+=.1f*ServiceId.TransferExtra(c.ServiceAt(k-1),network,blocks);
                }
                valid&=(used&(1UL<<network))==0;
                used|=1UL<<network;
                var t=valid?Book(c,member,network,line,back?to:from,back?from:to,back,
                    back?after:before,back?before:after,anchor,true):
                    new Ticket{id=c.Id,member=member,home=c.Home,seat=-1,back=back,network=network,
                        from=back?to:from,to=back?from:to};
                // A late connection can use the first departure of the next
                // service day. The recurring timetable owns one physical seat
                // per segment, including those early trips. Claim it only when
                // the ENTIRE chain works, never on a partial offer.
                if(valid&&back&&leg>0&&c.Employer==Kind.Clinic&&!rolled&&anchor>=1320&&t.seat<0){
                    float earliest=math.max(0,anchor+after-1440);
                    var morning=Book(c,member,network,line,to,from,true,earliest,before,0,true);
                    if(morning.seat>=0&&morning.clear+1440-c.RoadDeparture<=180){
                        rolled=true;t=morning;
                    }
                }
                if(rolled)t.serviceDay=serviceDay+1;
                t.leg=(byte)leg;
                t.more=leg+1<n;
                tickets[root+leg]=t;
                if(valid&&t.seat<0&&failedLeg==0)failedLeg=(byte)(network+1);
                valid&=t.seat>=0;
                anchor=back?t.clear:t.doors-.33f;
                after=before;
            }

            // Tickets partition the trip right at each platform exit. A
            // connection includes its walk, then its wait for the next run.
            for(int i=root+1;valid&&i<root+n;i++){
                var previous=tickets[i-1];
                var next=tickets[i];
                float walk=next.queue-next.start;
                previous.finish=previous.clear;
                bool overnight=next.serviceDay!=previous.serviceDay;
                next.start=previous.clear-(overnight?1440:0);
                next.queue=overnight?math.max(0,next.queue):next.start+walk;
                valid=next.queue<=next.doors-.2f;
                tickets[i-1]=previous;
                tickets[i]=next;
            }
            if(!valid)for(int i=root;i<root+n;i++){
                var t=tickets[i];t.seat=-1;if(t.failure==0)t.failure=4;tickets[i]=t;
            }
            if(!valid)return 0;
            return back?(int)tickets[root+n-1].finish+(rolled?1440:0)-c.RoadDeparture:c.RoadArrival-(int)tickets[root].start;
        }

        // Defer the claim so a failed connection can be retried without
        // dropping any working direction. Services are distinct on a trip.
        // Reverse journeys use the complementary segments of each vehicle.
        void Offer(ref Citizen c,int member,int network,int ordinal,bool prepared){
            if(c.Transfer){
                float first=Access(c.Home,c.Board),last=Access(c.Daytime,c.AlightAt(c.LegCount-1));
                c.OutMinutes=Connect(c,member,false,first,last);
                c.HomeMinutes=Connect(c,member,true,first,last);
            }else{
                var line=services[network];
                TripSearch trip;
                if(prepared)trip=searches[ordinal];
                else{
                    trip=new TripSearch{first=Access(c.Home,c.Board),last=Access(c.Daytime,c.Alight),
                        outward=int.MinValue,home=int.MinValue};
                    Stops(line,c.Board,c.Alight,out trip.from,out trip.to);
                }
                var outward=Book(c,member,network,line,trip.from,trip.to,false,trip.first,trip.last,c.RoadArrival,true,trip.outward);
                var home=Book(c,member,network,line,trip.to,trip.from,true,trip.last,trip.first,c.RoadDeparture,true,trip.home);
                c.OutMinutes=outward.seat>=0?c.RoadArrival-(int)outward.start:0;
                c.HomeMinutes=home.seat>=0?(int)home.finish-c.RoadDeparture:0;
                tickets.Add(outward);tickets.Add(home);
            }
        }

        // Same platforms and fare, different train or bus. Only swap if
        // every leg works both ways under the actual seat inventory.
        void Divert(ref Citizen c,int member,int ordinal){
            int legs=c.LegCount,root=c.Booking-1,end=tickets.Length;
            int blocked=failedLeg==0?Passengers.Service(c):failedLeg-1;
            int k=0;
            while(k<legs&&c.ServiceAt(k)!=blocked)k++;
            if(k==legs)return;
            bool oldRefused=refused,oldPacked=packed;
            float oldWait=waited;byte oldFailed=failedLeg;
            for(int alt=0;alt<services.Length;alt++){
                var line=services[alt];
                if(line.fleet<=0||ServiceId.Mode(alt)!=ServiceId.Mode(blocked)||
                   (alt>=Passengers.S)!=(blocked>=Passengers.S)||ServiceId.ParisService(alt)!=ServiceId.ParisService(blocked)||
                   TicketPrice.For(alt,tariffs)!=TicketPrice.For(blocked,tariffs)||
                   alt==c.ServiceAt(0)||alt==c.ServiceAt(1)||alt==c.ServiceAt(2))continue;
                Stops(line,c.BoardAt(k),c.AlightAt(k),out int from,out int to);
                if(from<0||to<0||from==to)continue;
                var choice=c;
                if(k==0){
                    choice.Line=ServiceId.Line(alt);choice.RailFrom=(byte)from;choice.RailTo=(byte)to;
                }else if(k==1){
                    choice.Connection=(byte)(alt+1);choice.SecondFrom=(byte)from;choice.SecondTo=(byte)to;
                }else{
                    choice.Onward=(byte)(alt+1);choice.ThirdFrom=(byte)from;choice.ThirdTo=(byte)to;
                }
                refused=packed=false;waited=0;failedLeg=0;
                Offer(ref choice,member,Passengers.Service(choice),ordinal,false);
                bool works=choice.OutMinutes>0&&choice.HomeMinutes>0;
                if(works)for(int j=0;j<legs*2;j++)tickets[root+j]=tickets[end+j];
                tickets.Resize(end,NativeArrayOptions.UninitializedMemory);
                if(works){c=choice;return;}
            }
            refused=oldRefused;packed=oldPacked;waited=oldWait;failedLeg=oldFailed;
        }

        public void Execute()
        {
            var residents=people.AsSpan();
            bool prepared=!scanAll&&searches.Length>=count;
            // The full scan remains available to the independent replay test.
            int length=scanAll?count:riders[0];
            for(int ordinal=0;ordinal<length;ordinal++){
                int index=scanAll?ordinal:riders[ordinal+1];
                ref var c=ref residents[index];
                int network=Passengers.Service(c);
                if(!c.UsesTransit||(uint)network>=services.Length){
                    if(c.Booking!=0)c.Booking=c.OutMinutes=c.HomeMinutes=0;
                    continue;
                }
                refused=packed=false;waited=0;failedLeg=0;
                int member=index-sites[c.Home].Start;
                c.Booking=tickets.Length+1;
                Offer(ref c,member,network,ordinal,prepared);
                if(c.OutMinutes==0||c.HomeMinutes==0)Divert(ref c,member,ordinal);
                for(int j=c.Booking-1;j<tickets.Length;j++)if(tickets[j].seat>=0)Claim(tickets[j]);
                Remember(ref c);
            }
        }
    }
}
