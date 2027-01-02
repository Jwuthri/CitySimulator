using Unity.Burst;
using Unity.Burst.Intrinsics;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    internal static class Journey
    {
        public static int Blocks(int a, int b, int size) =>
            math.abs(a % size - b % size) + math.abs(a / size - b / size);

        // Elapsed minutes of one trip. Residents and the zone travel times
        // share these. Regional means a mapped city, where a block is shorter
        // on foot. Walk counts the blocks to the first stop and from the last.
        // A mapped lot spans 16 m. Allow about 48 m/min on foot plus
        // one minute for building approaches and crossing waits.
        internal static int OnFoot(int blocks,bool regional)=>regional?(blocks==0?0:1+(blocks+2)/3):blocks*3;
        internal static int Ride(int blocks)=>2+(blocks*4+4)/5;
        internal static int Drive(int blocks,int traffic)=>4+blocks*(45+traffic)/100;
        internal static int Bus(int walk,int blocks,int wait,bool regional)=>
            math.min(130,3+wait+(regional?walk/4+blocks/3:walk*2+blocks/2));
        internal static int Metro(int walk,int ride,int wait,bool regional)=>
            1+wait+(regional?(walk+3)/4+(ride+7)/8:walk+(ride+5)/6);
        // Trains move more slowly in the compact scenario maps.
        internal static int Rail(int line,int walk,int wait,in RailStop from,in RailStop to,int stops,bool regional)=>
            2+(regional?(walk+3)/4:walk)+wait+stops+math.abs(from.Distance-to.Distance)/
                (regional?(line<4?8:12):(line<4?4:7));

        // A pedestrian shop may be reached via a garage at its vehicle
        // gateway. ParkingBook still decides whether this driver gets in.
        internal static bool Gateway(ref int front,int lot,NativeArray<Tile> map,NativeArray<Site> sites,int size){
            if(front<0||map[front].design!=Catalog.Pedestrian||map[lot].kind!=Kind.Shops)return true;
            int gateway=Loading(front,sites,map,size,out _);
            if(gateway<0)return false;
            for(int side=0;side<4;side++){
                int id=gateway+(side==0?1:side==1?-1:side==2?size:-size);
                if((uint)id<map.Length&&Blocks(id,gateway,size)==1&&map[id].kind==Kind.Parking&&
                    map[id].build==0&&sites[id].Front==gateway){front=gateway;break;}
            }
            return true;
        }

        internal static bool Drivable(int from,int to,NativeArray<Tile> map,NativeArray<Site> sites,NativeArray<ushort> route)=>
            from<0||to<0||map[from].design!=Catalog.Pedestrian&&map[to].design!=Catalog.Pedestrian&&
            sites[from].DriveGroup==sites[to].DriveGroup&&
            (from==to||sites[to].RouteBase<0||route[sites[to].RouteBase+sites[from].Rank]!=0);

        // A utility district may contain several separate road networks.
        // A nonzero vehicle group guarantees a way out and a way back.
        internal static int HouseholdTier(in Citizen c,in Tile home){
            return c.Career.Level>0?c.Career.Level:c.ParisTier>0?c.ParisTier:home.income>0?home.income:home.rules.Tier(math.hash(new uint2((uint)c.Id,293u))>>4);
        }
        internal static int VehicleGroup(int front,NativeArray<Site> sites,NativeArray<Tile> map)
        {
            if((uint)front>=map.Length||map[front].kind!=Kind.Road||map[front].submergedRoad||map[front].design==Catalog.Pedestrian)return 0;
            var road=sites[front];
            return road.DriveGroup!=0?road.DriveGroup:road.Group;
        }

        // Search walking links only. Stop at the nearest two-way loading point.
        internal static int Loading(int front,NativeArray<Site> sites,NativeArray<Tile> map,int size,out int steps){
            steps=0;
            if((uint)front>=map.Length||map[front].kind!=Kind.Road||map[front].submergedRoad)return -1;
            if(map[front].design!=Catalog.Pedestrian)return front;
            FixedList512Bytes<int> queue=default;queue.Add(front);
            int head=0;
            for(steps=1;steps<=6;steps++){
                int end=queue.Length;
                while(head<end){
                    int cell=queue[head++];
                    for(int d=0;d<4;d++){
                        int next=cell+(d==0?size:d==1?1:d==2?-size:-1);
                        if((uint)next>=map.Length||Blocks(cell,next,size)!=1||map[next].kind!=Kind.Road||map[next].submergedRoad)continue;
                        if(map[next].design!=Catalog.Pedestrian){
                            if(VehicleGroup(next,sites,map)!=0&&map[next].design!=Catalog.OneWay)return next;
                            continue;
                        }
                        bool seen=false;for(int k=0;k<queue.Length;k++)if(queue[k]==next){seen=true;break;}
                        if(!seen)queue.Add(next);
                    }
                }
            }
            return -1;
        }

        // Doubled coordinates keep the same building centre and radius as
        // the school and clinic catchment pass, including multi-tile sites.
        internal static int ServiceDistance(int home,int id,in Tile provider,int size,bool outreach)
        {
            int dx=2*(id%size-provider.west-home%size)+provider.Width-1;
            int dy=2*(id/size-provider.south-home/size)+provider.Depth-1;
            int reach=Catalog.Reach(provider,outreach);
            return reach>0&&Catalog.InRange(dx,dy,reach)?dx*dx+dy*dy:int.MaxValue;
        }

        public static int Distance(int home, int destination, int size, NativeArray<Site> sites, NativeArray<ushort> route)
        {
            int start = sites[home].Front, end = sites[destination].Front;
            if (start < 0 || end < 0 || start == end) return Blocks(home, destination, size);
            int row = sites[end].RouteBase;
            // For destinations outside the bounded turn cache use a distance estimate.
            int steps = row < 0 ? 0 : route[row + sites[start].Rank] >> 2;
            if (steps == 0) steps = Blocks(start, end, size);
            return steps + Blocks(home, start, size) + Blocks(destination, end, size);
        }

        // Forecast both legs at the resident's own shift times. Sample up to
        // 24 cached turns on local streets. Large regional graphs use the
        // two endpoint districts instead of routing every commuter again.
        public static int QueueMinutes(int home, int destination, int size, int blocks, int start, int end,
            NativeArray<Site> sites, NativeArray<ushort> route)
        {
            int at = sites[home].Front, target = sites[destination].Front;
            if (at < 0 || target < 0 || at == target) return 0;
            var finish = sites[target];
            int row = finish.RouteBase;
            int am = finish.Queues.ExpectedAM, pm = finish.Queues.ExpectedPM, count = 1;
            while (at != target && count <= 24)
            {
                Site road = sites[at];
                am += road.Queues.ExpectedAM;
                pm += road.Queues.ExpectedPM;
                count++;
                if (row < 0) break;
                int next = route[row + road.Rank];
                if (next == 0) break;
                int turn = next & 3;
                at += turn == 0 ? -1 : turn == 1 ? 1 : turn == 2 ? -size : size;
            }
            am /= count;
            pm /= count;
            float outbound = RoadQueues.Seconds(RoadQueues.At(start,am,pm));
            float inbound = RoadQueues.Seconds(RoadQueues.At(end,am,pm));
            return math.min(12, (int)(.5f + blocks * (outbound + inbound) / 120f));
        }
    }

    [BurstCompile(CompileSynchronously = true)]
    internal partial struct EmploymentJob : IJob
    {
        [ReadOnly] public NativeArray<Citizen> Old;
        [ReadOnly] public NativeArray<int> ParisDeaths;
        [ReadOnly] public NativeArray<PropertyQuote> Quotes;
        public FamilyBook Families;
        public NativeHashMap<int,Operations> Reports;
        bool Closed(int lot)=>Closed(lot,out _,out _);
        bool Closed(int lot,out int premium,out int appeal){
            premium=appeal=0;
            if(!Reports.TryGetValue(lot,out var r))return false;
            if(!Catalog.Business(r.Kind))return false;
            if((Catalog.Mixed(Map[lot])?Kind.Shops:Map[lot].kind)!=r.Kind)return false;
            appeal=r.Appeal;
            if(r.Bankrupt)return r.ClosedUntil>Day&&!r.Cleared;
            premium=r.WagePremium;
            return Advance && r.Capital+r.Today.Profit<0;
        }
        public NativeArray<Citizen> Plans;
        public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<Site> Sites;
        [ReadOnly] public NativeArray<ushort> Route;
        public NativeArray<Network> Networks;
        public NativeArray<int> Employers, Counters, HiringLimits, Pending, Offers, ClinicQueue;
        public NativeList<Pickup> Pickups;
        public NativeList<int2> Discharged;
        public NativeArray<long> Waste;
        [ReadOnly] public NativeArray<int> Buildings;
        public int OldCount, Day, Size;
        public bool Outreach;
        [ReadOnly] public NativeArray<int> Roads;
        public bool Stable, Advance;
        public bool Keep; // A loaded day has already hired. Everyone keeps the saved job.
        public bool Opening; // First pass. It only settles who can employ people today.

        void OpenLots()
        {
            Counters[9]=0;
            if (Stable)
            {
                // The municipal district is the sole employer pool on these days.
                var municipal = Networks[Map.Length + 1];
                municipal.EmployerCount = 0;municipal.trading=default;
                Networks[Map.Length + 1] = municipal;
                for (int j = 0; j < Counters[1]; j++)
                {
                    int address = Roads[j];
                    if (Map[address].riders == 0) continue;
                    Tile road = Map[address];
                    road.riders = 0;
                    Map[address] = road;
                }
            }
            // The parcel flood-fill queue is free until the next network pass.
            // An employer's closure and capacity are fixed throughout hiring.
            // Read each report once per lot, even for a tower with many workers.
            for (int j = 0; j < Counters[4]; j++)
            {
                int address = Buildings[j];
                Tile lot = Map[address];
                if (Stable && Grid.Zoned(lot.kind))
                {
                    lot.age++;
                    Map[address] = lot;
                }
                if(lot.kind==Kind.Clinic)ClinicQueue[address]=0;
                Crews[address]=0;
                bool business = Catalog.Business(lot.kind) || Catalog.Mixed(lot);
                // Reuse the vacant-job list as a wage lookup until recruitment.
                int premium=0,appeal=0;
                HiringLimits[address] = business && Closed(address,out premium,out appeal) ? -1 :
                    business || Catalog.Civic(lot) ? Catalog.JobCapacity(lot) : 0;
                // Use the same closure decision as hiring, including today's
                // bankruptcies and reopenings. A closed shop cannot take a
                // share of its neighbours' customers.
                if(business&&HiringLimits[address]>0&&lot.group!=0&&lot.build==0&&lot.power&&lot.water){
                    var district=Networks[lot.group];
                    int weight=district.SalesWeight(lot,HiringLimits[address],appeal);
                    if(lot.kind==Kind.Industry)district.trading.y+=weight;
                    else if(lot.kind==Kind.Offices)district.trading.z+=weight;
                    else district.trading.x+=weight;
                    Networks[lot.group]=district;
                }
                if(Offers.Length>Map.Length&&HiringLimits[address]>0)
                    HiringLimits[address]=math.max(0,HiringLimits[address]-Offers[Offers.Length-Map.Length+address]);
                Employers[address]=premium;
            }
        }

        public void Execute()
        {
            Discharged.Clear();
            if(Opening){OpenLots();return;}
            int count = 0, next = Counters[2];
            if(!Stable)KeepCrews();
            // Both snapshots are sorted by address, which retains individual histories
            // and job slots as families grow or leave a neighborhood. Almost everyone
            // is settled already. Only their exceptions need this serial pass.
            for (int j = 0; j < Counters[4]; j++)
            {
                int home = Buildings[j];
                var building = Map[home];
                if (building.kind != Kind.Homes || building.people == 0) continue;
                if(Next(count,count+building.people,RetainJob.Late)<0){count+=building.people;continue;}
                int householdStart=RetainJob.FirstResident(Old.AsReadOnlySpan(),OldCount,home);
                for (int slot = 0; slot < building.people; slot++)
                {
                    if((Duties[count]&RetainJob.Late)==0){count++;continue;}
                    int previous=householdStart+slot;
                    Citizen c;
                    if (previous < OldCount && Old[previous].Home == home)
                    {
                        c = Old[previous++];
                        if(Advance){
                            bool leaving=c.PlansResignation(Day);
                            c.Career.SettleDay(c,Reports);
                            if(leaving && !Closed(c.Work) &&
                                Reports.TryGetValue(c.Work,out var employer)){
                                employer.Resignations++;
                                Reports[c.Work]=employer;
                                if(Stable)Leave(c.Work);
                                c.Work=-1;
                                c.Career.SearchDay=Day+3;
                            }
                        }
                        bool rescueFatal=Advance&&ParisDeaths.Length>0&&ParisDeaths.Contains(c.Id);
                        if(rescueFatal||Advance && c.ClinicAddress>0){
                            var v=c.Visit;
                            int loss=v.Loss(1440)-v.Loss(0);
                            if(rescueFatal||(v.Leave<=1440 || v.Start==Visit.Pending && v.Call<0) && v.Fatal(c.Id,c.Health,Day-1)){
                                if(Stable && c.Work>=0){
                                    var job=Map[c.Work];
                                    if(Catalog.Civic(job)||Catalog.Mixed(job))job.jobs--;else job.people--;
                                    Map[c.Work]=job;
                                }
                                Counters[9]++;
                                Families.Deaths.Add(new int3(c.Id,home,slot));
                                c=Arrival(next++,home,slot,householdStart,building);
                            }else{
                                c.Health=math.clamp(c.Health-loss+(v.Leave<=1440?v.Benefit:0),0,100);
                                if(v.Leave>1440){v.Roll();c.Visit=v;}
                                else {c.ClinicAddress=0;c.Visit=default;}
                            }
                        }
                        c.Age = math.max(0, Day - c.BirthDay) / 360;
                        if(Advance && Day-c.BirthDay==65*360){
                            var totals=Families.Totals[0];totals.Retirements++;Families.Totals[0]=totals;
                        }
                        if (c.Age >= 81 + math.hash(new uint2((uint)c.Id, 71)) % 17){
                            if(Advance)Families.Deaths.Add(new int3(c.Id,home,slot));
                            c=Arrival(next++,home,slot,householdStart,building);
                        }
                    }
                    else c=Arrival(next++,home,slot,householdStart,building);
                    // Bankruptcy displaces the whole crew. Give them two days to
                    // find a new contract, including on a fixed municipal grid.
                    if((uint)c.Work<(uint)Map.Length && HiringLimits[c.Work]==-1 &&
                        c.Age>=18 && c.Age<65 && Closed(c.Work)){
                        if(Advance)Discharged.Add(new int2(c.Work,c.Id));
                        c.Career.SearchDay=Day+2;
                    }
                    if(c.Age>=65)c.ParisTrip=0;
                    if(!Keep)c.RegionalJob=c.ParisTrip;
                    if(c.RegionalJob!=0)c.Work=-1;
                    if(!Keep&&c.ParisTier==0&&Offers.Length>0 && c.Age>=18 && c.Age<65 && c.Id%12==0 && Day>=c.Career.SearchDay &&
                        c.ClinicAddress==0 && (c.Work<0 || !c.Career.PlayerContract && Catalog.Business(Map[c.Work].kind))){
                        int head=Offers[home];
                        if(head!=0 && Offers[head]!=0){
                            int offer=Offers[head];
                            c.RegionalJob=Offers[offer];
                            c.StartMinute=Offers[offer+2];c.EndMinute=Offers[offer+3];
                            Offers[head]=Offers[offer+1];
                            if(Stable&&c.Work>=0){
                                var job=Map[c.Work];job.people--;Map[c.Work]=job;
                            }
                            c.Work=-1;
                        }
                    }
                    if (Stable)
                    {
                        if (c.Work >= 0 && (c.Age >= 65 || HiringLimits[c.Work] < 0))
                        {
                            Tile oldJob = Map[c.Work];
                            if (Catalog.Mixed(oldJob) || Catalog.Civic(oldJob)) oldJob.jobs--;
                            else oldJob.people--;
                            Map[c.Work] = oldJob;
                            c.Work = -1;
                        }
                    }
                    else if (c.Work < 0 || c.Age < 18 || c.Age >= 65 || !Hire(c.Work, building.group)){
                        if(Advance&&(uint)c.Work<(uint)Map.Length&&c.Age>=18&&c.Age<65&&HiringLimits[c.Work]>0){
                            var job=Map[c.Work];
                            if(job.condition.review==Day&&job.power&&job.water&&job.group==building.group&&
                               Catalog.FilledJobs(job)>=HiringLimits[c.Work]&&Reports.TryGetValue(c.Work,out var firm)){
                                if(firm.cutDay!=Day){firm.cutDay=Day;firm.redundancies=0;}
                                firm.redundancies++;
                                Reports[c.Work]=firm;
                                c.Career.FormerJob=c.Work+1;c.Career.LayoffDay=Day;c.Career.SearchDay=Day+7;
                            }
                        }
                        c.Work=-1;
                    }
                    if(c.Work>=0)c.Career.CompanyRaise=Employers[c.Work];
                    else if(c.ParisTrip==0)c.Career.EndContract();
                    // Count only patients waiting at opening time. This is
                    // also reproducible when reloading today's appointments.
                    if(c.ClinicAddress>0&&c.Visit.Arrival<0&&c.Visit.Start>=0&&(uint)c.ClinicLot<Map.Length)
                        ClinicQueue[c.ClinicLot]++;
                    c.lodging=c.evacuatingUntil=c.rescueUntil=0;
                    c.School=-1;
                    Duties[count]=RetainJob.Duty(c,home,building,Map,Sites,Day,Advance,Keep);
                    Plans[count++] = c;
                }
            }
            Counters[2] = next;

            MatchZones(out var stranded);
            if(Advance)ChangeJobs(stranded);
            PlacePupils();
            AllocateServices();
        }

        // Give each school's own catchment first claim. Only then offer
        // leftover seats to nearby children in stable resident order.
        void PlaceWaitingPupils(int waiting)
        {
            int count=0;
            for(int j=0;j<Counters[4];j++){
                int id=Buildings[j];
                var t=Map[id];
                if(t.kind==Kind.School&&Employers[id]<t.jobs*Catalog.PupilsPerTeacher)
                    HiringLimits[count++]=id;
            }
            // Siblings and neighbours share a search until a school fills.
            int home=-1,best=-1;bool eligible=false;
            for(int k=0;k<waiting&&count>0;k++){
                int index=Pending[k];
                int address=~Workplaces[index];
                bool tuition=(Duties[index]&RetainJob.Fees)!=0;
                if(address!=home||eligible!=tuition){
                    eligible=tuition;
                    home=address;best=-1;
                    int distance=int.MaxValue;
                    for(int j=0;j<count;j++){
                        int id=HiringLimits[j];
                        var school=Map[id];
                        if(school.group!=Map[home].group||!eligible&&Catalog.Independent(school))continue;
                        int d=Journey.ServiceDistance(home,id,school,Size,Outreach);
                        if(d<distance||d==distance&&id<best){distance=d;best=id;}
                    }
                }
                if(best<0)continue;
                Workplaces[index]=best;
                if(++Employers[best]<Map[best].jobs*Catalog.PupilsPerTeacher)continue;
                for(int j=0;j<count;j++)if(HiringLimits[j]==best){
                    HiringLimits[j]=HiringLimits[--count];break;
                }
                home=-1;
            }
        }

        int VehicleGroup(int lot)=>Journey.VehicleGroup(Sites[lot].Front,Sites,Map);

        // Visit successive rings on the same road network. A second station
        // can fill a shortfall but can't bill the same household twice.
        void AllocateServices()
        {
            Pickups.Clear();Waste[0]=Waste[1]=Waste[2]=Waste[3]=0;
            for(int j=0;j<Counters[4];j++){
                int id=Buildings[j];
                Tile lot=Map[id];
                if(Grid.Zoned(lot.kind)){Waste[0]+=lot.refuse;Waste[1]+=Catalog.ServiceDemand(lot,Kind.Waste);}
                lot.coverage=default;lot.collectionStop=lot.cleared=0;Map[id]=lot;
            }
            // Recruitment and school placement have released this scratch
            // array. Keep a compact list of staffed clinics for emergency calls.
            int clinics=0;
            for(int j=0;j<Counters[4];j++){
                int id=Buildings[j];
                Tile station=Map[id];
                if(station.kind==Kind.Clinic&&station.jobs>0&&VehicleGroup(id)!=0)
                    HiringLimits[++clinics]=id;
                if(!Catalog.Response(station.kind))continue;
                int district=VehicleGroup(id);
                if(district==0)continue;
                int left=Catalog.ReadyCapacity(station);
                int channel=station.kind-Kind.Waste,stops=0;
                var ring=new ServiceRing(Size,id,station,Outreach);
                while(left>0&&ring.Next(out int target)){
                    Tile lot=Map[target];
                    if(lot.group!=station.group)continue;
                    int take=math.min(left,Catalog.ServiceDemand(lot,station.kind)-lot.coverage[channel]);
                    if(take<=0||VehicleGroup(target)!=district)continue;
                    if(channel==0){
                        if((Day+target)%++stops==0)station.collectionStop=target+1;
                        Pickups.Add(new Pickup{depot=id,lot=target,units=take});
                    }
                    lot.coverage[channel]+=take;
                    station.coverage[channel]+=take;
                    Map[target]=lot;
                    left-=take;
                }
                Map[id]=station;
            }
            HiringLimits[0]=clinics;
            if(!Advance)return;
            // Clear missed collections only after today's households and
            // employers have had first claim on every available station.
            for(int j=0;j<Counters[4];j++){
                int id=Buildings[j];
                Tile station=Map[id];
                if(station.kind!=Kind.Waste)continue;
                int district=VehicleGroup(id);
                int left=district==0?0:Catalog.ReadyCapacity(station)-station.coverage.x;
                var ring=new ServiceRing(Size,id,station,Outreach);
                while(left>0&&ring.Next(out int target)){
                    Tile lot=Map[target];
                    if(lot.group!=station.group||lot.refuse<=0||!Grid.Zoned(lot.kind)||lot.build!=0||
                        VehicleGroup(target)!=district)continue;
                    int take=math.min(left,lot.refuse);
                    lot.refuse-=take;Map[target]=lot;
                    station.cleared+=take;left-=take;
                    Pickups.Add(new Pickup{depot=id,lot=target,units=take,arrears=true});
                    if(station.collectionStop==0)station.collectionStop=target+1;
                }
                station.processed=station.coverage.x+station.cleared;
                if(Catalog.Landfill(station))station.refuse+=station.processed;
                Map[id]=station;
            }
            for(int j=0;j<Counters[4];j++){
                int id=Buildings[j];
                Tile lot=Map[id];
                if(!Grid.Zoned(lot.kind))continue;
                int missed=Catalog.ServiceDemand(lot,Kind.Waste)-lot.coverage.x;
                if(missed>0){
                    long after=(long)lot.refuse+missed;
                    lot.refuse=(int)math.min(100000000L,after);
                    Waste[3]+=after-lot.refuse;
                    Map[id]=lot;
                }
                Waste[2]+=lot.refuse;
            }
        }
        public bool TransitPass;

        // Old assignments can point at a demolished lot on refresh. Only
        // current building roots have a hiring limit in the scratch array.
        bool Available(int address, Tile t) => t.lotParent == 0 &&
            (Catalog.Business(t.kind) || Catalog.Mixed(t) || Catalog.Civic(t))
            && t.power && t.water && t.build == 0 && t.group != 0 && Catalog.FilledJobs(t) < HiringLimits[address];

        // The best of a few random vacancies, as an index into the open list.
        int BestOffer(in Citizen c,int group,in Network net,uint salt,int avoid,out int cost,out int blocks)
        {
            int best=-1;cost=int.MaxValue;blocks=0;
            for (int k = 0; k < math.min(group == Map.Length + 1 ? 8 : 4, net.EmployerCount); k++)
            {
                uint draw = math.hash(new uint3((uint)c.Id, (uint)k + 113u, salt));
                int selection = net.EmployerStart + (int)(draw % net.EmployerCount);
                int offer = Employers[selection], lot = JobChoice.Lot(offer);
                if(lot==avoid)continue;
                int distance = Journey.Distance(c.Home, lot, Size, Sites, Route);
                int value = JobChoice.Cost(c,lot,JobChoice.Trade(offer),JobChoice.Raise(offer),distance);
                if (value >= cost) continue;
                best = selection;cost = value;blocks = distance;
            }
            return best;
        }

        // Fill the vacancy and drop a full employer from the open list.
        bool Engage(ref Citizen c,int best,int group,ref Network net)
        {
            int offer=Employers[best],work=JobChoice.Lot(offer);
            if (!Hire(work, group)) return false;
            c.Work = work;
            c.Career.CompanyRaise=JobChoice.Raise(offer);
            if (!Available(work,Map[work]))
            {
                Employers[best] = Employers[net.EmployerStart + --net.EmployerCount];
                Networks[group] = net;
            }
            return true;
        }

        void Leave(int work)
        {
            var job=Map[work];
            if(Catalog.Civic(job)||Catalog.Mixed(job))job.jobs--;else job.people--;
            Map[work]=job;
        }

        bool Hire(int work, int group)
        {
            if ((uint)work >= (uint)Map.Length) return false;
            var t = Map[work];
            if (t.group != group || !Available(work,t)) return false;
            if (Catalog.Mixed(t) || Catalog.Civic(t)) t.jobs++;
            else t.people++;
            Map[work] = t;
            return true;
        }

        Citizen Arrival(int id,int home,int slot,int start,Tile tile)
        {
            bool born=Advance && Families.Birth(id,home,slot,Day,start,OldCount,Old,tile);
            uint seed = math.hash(new uint2((uint)id, 5423u));
            int ageDays = born ? 0 : (int)(seed % (78 * 360));
            var career=new Career();
            // Mixed homes draw from the pay levels that can carry the rent.
            // A level the player has set stays, and so does the highest one allowed.
            if(!born&&ageDays>=18*360&&tile.income==0){
                var rules=tile.rules;
                if(rules.bands==0)rules.bands=7;
                int slots=HousingJob.UnitSize(home,tile);
                for(int level=1;level<3;level++)
                    if(rules.bands>>level!=0&&!Carries(level,slots,Quotes[home].Rent))rules.bands&=(byte)~(1<<level-1);
                career.Level=(byte)rules.Tier(math.hash(new uint2((uint)id,293u))>>4);
            }
            return new Citizen
            {
                Id = id, Home = home, Work = -1, School = -1, Park = -1,
                BirthDay = Day - ageDays, Age = ageDays / 360,
                Health = 70 + (int)((seed >> 16) % 20), Leisure = 56 + (int)((seed >> 21) % 30), Career = career
            };
        }

        // Three in five members work. Rent may take 45% of their pay, as at a renewal.
        internal static bool Carries(int level,int slots,int rent)=>rent*100L<=27L*Citizen.PayOf(level)*slots;
    }

    [BurstCompile(CompileSynchronously = true)]
    internal struct RoutineJob : IJobChunk
    {
        public int CycleWeatherCost;
        public CareOrder CarePlan;
        public ComponentTypeHandle<Resident> Residents;
        [ReadOnly] public NativeArray<Citizen> Plans;
        [ReadOnly] public NativeArray<Site> Sites;
        [ReadOnly] public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<int> Stops, Metro, MetroHeadways, Clinics, ClinicQueue;
        public bool Outreach;
        [ReadOnly] public NativeArray<ulong> RailAccess;
        [ReadOnly] public NativeArray<RailStop> Stations;
        public bool RailEnabled, Stable, HasChanges,RepriceServices,RepriceRoads;
        [ReadOnly] public NativeArray<int> Delays;
        [ReadOnly] public NativeArray<float> Headways;
        int QueueCost(int service)=>TripTimes.QueueCost(Delays[service]);
        int ConnectionCost(int first,int last,int via)=>QueueCost(first)+QueueCost(last)+(via==0?0:QueueCost(via-1));
        [ReadOnly] public NativeArray<InterchangeStop> Nodes;
        [ReadOnly] public NativeArray<ChangePath> Changes;
        [ReadOnly] public NativeArray<WalkLink> Access;
        [ReadOnly] public NativeArray<int2> Ranges;
        [ReadOnly] public NativeArray<ushort> Route;
        [NativeDisableParallelForRestriction] public NativeArray<Citizen> Output;
        public float4 Forecast;
        public float Tomorrow;
        public int Day, Size, Population;
        public FireRescue Rescue;
        public bool TransitPass, Advance;

        public void Execute(in ArchetypeChunk chunk, int unfilteredChunkIndex, bool useEnabledMask, in v128 chunkEnabledMask)
        {
            var residents = chunk.GetNativeArray(ref Residents);
            for (int i = 0; i < chunk.Count; i++)
            {
                Resident resident = residents[i];
                int slot = resident.Slot;
                if (slot >= Population)
                {
                    if (resident.Person.Id != 0) residents[i] = new Resident { Slot = slot };
                    continue;
                }
                var incoming = Plans[slot];
                // Contract fields are local to the worker and can be assigned
                // in parallel once all vacancies have been filled.
                if(incoming.Work>=0){
                    var job=Map[incoming.Work];
                    incoming.Career.Assign(Catalog.Mixed(job)?Kind.Shops:job.kind,incoming.Age,incoming.Id);
                }
                // A refresh rebuilds the graph. Invalidate even for people
                // currently staying home, in hospital, or on direct services.
                if(!Advance||RepriceServices)resident.Transfer=default;
                // Address order can shift after migration. Preserve ECS state in-place
                // for unchanged residents, and carry it with the record on migration.
                // On a fixed municipal grid keep unchanged itineraries. Birthdays,
                // graduations, vacancies, and retirement still update every day.
                bool unchanged = Stable && resident.Person.Id == incoming.Id &&
                    resident.Person.School == incoming.School && resident.Person.Work == incoming.Work && resident.Person.RegionalJob==incoming.RegionalJob && resident.Person.Age == incoming.Age;
                if (resident.Person.Id != incoming.Id || resident.Person.Home != incoming.Home || incoming.ClinicAddress>0 || resident.Person.ClinicAddress>0 || incoming.Work>=0 && Map[incoming.Work].kind==Kind.Clinic){
                    resident.Person = incoming;
                    unchanged=false;
                }
                if(resident.Person.RecoveryDay!=incoming.RecoveryDay)unchanged=false;
                // Rain changes the daily choice between driving, taxi and cycling.
                // Reusing yesterday's mode here made a reload change commute costs.
                if(resident.Person.CanCycleToWork)unchanged=false;
                if(unchanged&&(RepriceServices||RepriceRoads)&&incoming.Daytime>=0)unchanged=false;
                // The ledger holds yesterday's bookings. Fold them in once.
                resident.Person.Memory=incoming.Memory;
                if(Advance)resident.Person.Memory.EndDay();
                if(resident.Person.Memory.Affected||Reviews(incoming.Id))unchanged=false;
                // A promotion changes the pay, so the day is planned again.
                if(incoming.Career.Level!=0&&resident.Person.IncomeTier!=incoming.Career.Level)unchanged=false;
                resident.Person.Career=incoming.Career;
                resident.Person.School = incoming.School;
                resident.Person.Work = incoming.Work;
                resident.Person.ParisTrip=incoming.ParisTrip;
                resident.Person.RegionalJob=incoming.RegionalJob;
                if(incoming.RegionalJob!=0){
                    resident.Person.StartMinute=incoming.StartMinute;resident.Person.EndMinute=incoming.EndMinute;
                }
                // A responder may have treated this person since the last census.
                resident.Person.Health = incoming.Health;
                resident.Person.Age = incoming.Age;
                if (unchanged && Sites[incoming.Home].ClinicAddress == 0) UpdateNeeds(ref resident.Person);
                else PlanDay(ref resident.Person,ref resident.Transfer);
                // The prior plan lives in the population ledger, which
                // includes final transit reservations and both outings.
                // Credit a completed day exactly once, including after load.
                if(Advance){
                    int recreation=(incoming.Shopping.Valid?1:0)+(incoming.LeisureTrip.Valid&&!incoming.Viewing?3:0);
                    resident.Person.Leisure=math.clamp(incoming.Leisure+
                        math.clamp(resident.Person.LeisureGoal+recreation-incoming.Leisure,-3,3),0,100);
                    resident.Person.Happiness=resident.Person.MoodScore;
                }
                residents[i] = resident;
                Output[slot] = resident.Person;
            }
        }

        void PlanDay(ref Citizen c,ref TransferChoice transfer)
        {
            uint seed = math.hash(new uint2((uint)c.Id, 293u));
            var home = Map[c.Home];
            var site = Sites[c.Home];
            c.IncomeTier = Journey.HouseholdTier(c,home);

            // Ticketed venues are scheduled separately from drop-in parks.
            c.Park = c.RegionalJob!=0||site.ParkId>=0&&Catalog.Venue(Map[site.ParkId])?-1:site.ParkId;
            c.Employer = c.ParisTrip>0?c.Career.Field:c.Work < 0 ? Kind.Empty : Catalog.Mixed(Map[c.Work]) ? Kind.Shops : Map[c.Work].kind;
            if(c.RegionalJob==0)c.StartMinute = c.Work >= 0 ? (c.Employer == Kind.Industry ? 390 : 480) + (int)(seed % 8) * 15 :
                            c.School >= 0 ? 485 + (int)(seed % 3) * 10 : 570 + (int)(seed % 26) * 15;
            if (c.Work>=0 && c.Employer == Kind.Clinic) c.StartMinute = c.Shift*480;
            else if(c.Work>=0 && c.Career.Schedule>0)
                c.StartMinute=c.Career.Schedule==1?360:c.Career.Schedule==2?480:720;
            c.ShiftStart = c.StartMinute;
            if(c.RegionalJob==0)c.EndMinute = c.StartMinute + (c.Work >= 0 ? 480 : c.School >= 0 ? 380 : 45 + (int)(seed % 75));
            c.Line = c.Board = c.Alight = -1;
            c.AtlasRail = false;
            c.RailFrom = c.RailTo = 0;
            c.Connection = c.SecondFrom = c.SecondTo = 0;
            c.SecondBoard = c.SecondAlight = -1;
            c.Onward = c.ThirdFrom = c.ThirdTo = 0;
            c.ThirdBoard = c.ThirdAlight = -1;
            c.Travel = TravelMode.Home;
            c.CanCycleToWork=false;
            c.Commute = 0;
            c.Booking=c.OutMinutes=c.HomeMinutes=0;
            bool carry=c.ClinicAddress>0 && c.Visit.Call<0 && (uint)c.ClinicLot<Map.Length
                && Map[c.ClinicLot].kind==Kind.Clinic && Map[c.ClinicLot].lotParent==0;
            if(!carry&&Rescue.day==Day&&Rescue.arrival>0&&Rescue.resident==c.Id&&
                (uint)Rescue.clinic<Map.Length&&Map[Rescue.clinic].kind==Kind.Clinic){
                c.ClinicAddress=Rescue.clinic+1;
                c.Visit=new Visit{Priority=Acuity.Critical,Service=Department.Trauma,
                    Call=Rescue.arrival,Travel=MedicalMinutes(c.Home,Rescue.clinic,home.traffic),
                    Dispatch=Visit.Pending,Arrival=Visit.Pending,Start=Visit.Pending,Finish=Visit.Pending,Leave=Visit.Pending};
            }else if(!carry){
                c.ClinicAddress=0;c.Visit=default;
                uint draw=math.hash(new uint2((uint)c.Id,(uint)Day+7001u));
                // Daily incidence per 10,000 people. The same case carries
                // across days until discharge, including an overnight queue.
                int chance=(int)(draw%10000);
                Acuity priority=chance<(c.Age>=65?14:4)?Acuity.Critical:
                    chance<(c.Age>=65?55:18)?Acuity.Urgent:
                    c.Age>=18 && c.Work<0 && chance<190?Acuity.Routine:Acuity.None;
                if(c.RegionalJob==0 && site.ClinicAddress>0 && priority!=Acuity.None && c.Employer!=Kind.Clinic){
                    c.ClinicAddress=site.ClinicAddress;
                    // A staffed clinic can still run out of ward beds.
                    // Refer new urgent inpatients early. Keep waiting patients
                    // in place. Redirect new emergency calls before dispatch only.
                    int waiting=ClinicQueue[c.ClinicLot];
                    bool ward=priority==Acuity.Critical||priority==Acuity.Urgent&&((draw>>25)%3)==0;
                    int threshold=ward?1:math.max(2,Map[c.ClinicLot].jobs);
                    // Route only new calls, never a booked patient or an ambulance in flight.
                    int dest=CarePlan.destination-1;
                    if(CarePlan.Active(Day)&&CarePlan.source==c.ClinicAddress&&(uint)dest<Map.Length&&
                        Map[dest].kind==Kind.Clinic&&Map[dest].build==0&&Map[dest].power&&Map[dest].water&&
                        Map[dest].jobs>0&&Map[dest].group==home.group&&ClinicQueue[dest]==0&&
                        Journey.Blocks(c.Home,dest,Size)<=2*Catalog.Reach(Map[dest],Outreach)&&
                        Journey.VehicleGroup(site.Front,Sites,Map)!=0&&
                        Journey.VehicleGroup(site.Front,Sites,Map)==Journey.VehicleGroup(Sites[dest].Front,Sites,Map)){
                        c.ClinicAddress=dest+1;
                    }else if(waiting>=threshold){
                        int district=Journey.VehicleGroup(site.Front,Sites,Map);
                        if(district!=0){
                            int alternate=ReachableClinic(c.Home,district,waiting,ward);
                            if(alternate>=0)c.ClinicAddress=alternate+1;
                        }
                    }
                    int travel=MedicalMinutes(c.Home,c.ClinicLot,home.traffic);
                    int call=priority==Acuity.Routine?420+(int)((draw>>10)%780):(int)((draw>>10)%1440);
                    Department service=priority==Acuity.Critical?Department.Trauma:c.Age<18?Department.Pediatrics:
                        c.Age>=65?Department.Geriatrics:priority==Acuity.Urgent?Department.Acute:Department.General;
                    c.Visit=new Visit{Priority=priority,Service=service,Call=call,Travel=travel,Dispatch=call,
                        Arrival=call+travel,Start=Visit.Pending,Finish=Visit.Pending,Leave=Visit.Pending,
                        Ward=((draw>>25)%3)==0};
                }
            }
            if(c.ClinicAddress>0){
                PlanCare(ref c,home.traffic);
            }else if (c.Daytime >= 0) {
                int drive=Commute(ref c, c.Daytime, seed, home.traffic,ref transfer);
                if(c.MotorTrip){
                    int blocks=Journey.Distance(c.Home,c.Daytime,Size,Sites,Route);
                    int startRoad=Sites[c.Home].Front,endRoad=Sites[c.Daytime].Front;
                    // A one-way detour can make the trip home much longer.
                    // Reuse the departure estimate when either route is uncached.
                    if(startRoad>=0 && endRoad>=0 && startRoad!=endRoad &&
                       Sites[startRoad].DriveGroup!=0 && Sites[startRoad].RouteBase>=0 && Sites[endRoad].RouteBase>=0){
                        int back=Journey.Distance(c.Daytime,c.Home,Size,Sites,Route);
                        if(back!=blocks){
                            int delay=Journey.QueueMinutes(c.Daytime,c.Home,Size,back,c.EndMinute,c.StartMinute,Sites,Route);
                            int pickup=c.Commute-drive;
                            c.HomeMinutes=math.min(150,4+back*(45+home.traffic)/100+delay)+pickup;
                        }
                    }
                }
            }

            int healthGoal = math.clamp(70 + (home.health ? 19 : 0) - home.pollution / 3 - (home.water ? 0 : 30)
                - (c.Age >= 65 ? 10 : 0) + (c.Travel == TravelMode.Walk ? 5 : c.Travel==TravelMode.Bicycle ? 8 : 0) + (int)(seed % 9), 0, 100);
            int leisureGoal = math.clamp(60 + (home.park ? 27 : 0) - c.Commute / 2
                + (int)((seed >> 8) % 15) + (c.HasJob ? 0 : 6), 0, 100);
            c.HealthGoal = (byte)healthGoal;
            c.LeisureGoal = (byte)leisureGoal;
            c.Outlook = (sbyte)((int)((seed >> 17) % 9) - 4);
            UpdateNeeds(ref c);
        }

        int MedicalMinutes(int from,int to,int traffic) =>
            math.min(90,4+Journey.Distance(from,to,Size,Sites,Route)*(45+traffic)/100);

        int ReachableClinic(int home,int district,int below=int.MaxValue,bool referral=false)
        {
            int nearest=-1,distance=int.MaxValue;
            for(int i=1;i<=Clinics[0];i++){
                int id=Clinics[i];
                if(ClinicQueue[id]>=below||referral&&Map[id].jobs==0)continue;
                var clinic=Map[id];
                if(clinic.group!=Map[home].group||Journey.VehicleGroup(Sites[id].Front,Sites,Map)!=district)continue;
                int d=Journey.ServiceDistance(home,id,clinic,Size,Outreach);
                if(referral){
                    // A referral may cross a catchment boundary on the same
                    // road network. It cannot create coverage for an unserved home.
                    int blocks=Journey.Blocks(home,id,Size);
                    if(blocks>2*Catalog.Reach(clinic,Outreach))continue;
                    d=blocks+ClinicQueue[id]*6;
                }
                if(d<distance){nearest=id;distance=d;}
            }
            return nearest;
        }

        int StretcherLeg(int a,int b,int walkSteps,int congestion){
            int row=Sites[b].RouteBase;
            int steps=row<0?0:Route[row+Sites[a].Rank]>>2;
            if(steps==0)steps=Journey.Blocks(a,b,Size);
            return 4+steps*(45+congestion)/100+(walkSteps+2)/3;
        }
        void PlanCare(ref Citizen c,int traffic)
        {
            c.Visit.Rewind();
            int front=Sites[c.Home].Front;
            int foot=0;
            if(c.Visit.Emergency)front=Journey.Loading(front,Sites,Map,Size,out foot);
            int district=Journey.VehicleGroup(front,Sites,Map);
            bool reachable=district!=0&&Journey.VehicleGroup(Sites[c.ClinicLot].Front,Sites,Map)==district;
            // Only unassigned calls can be transferred. Keep the call time
            // across closures and overnight so waiting still affects health.
            if(c.Visit.Emergency&&c.Visit.Dispatch==Visit.Pending){
                if(district!=0&&(!reachable||Map[c.ClinicLot].jobs==0)){
                    int alternative=ReachableClinic(c.Home,district);
                    if(alternative>=0){
                        c.ClinicAddress=alternative+1;
                        c.Visit.Travel=MedicalMinutes(c.Home,alternative,traffic);
                        reachable=true;
                    }
                }
                if(!reachable){
                    c.Visit.Travel=0;
                    c.Travel=TravelMode.Home;
                    return;
                }
                if(c.Visit.Travel==0)c.Visit.Travel=MedicalMinutes(c.Home,c.ClinicLot,traffic);
            }
            c.Travel=c.Visit.Emergency||c.Visit.Travel>5?TravelMode.Car:TravelMode.Walk;
            if(!c.Visit.Emergency&&!reachable){
                c.Travel=TravelMode.Walk;
                if(c.Visit.Call>=0){
                    c.Visit.Travel=math.clamp(Journey.Blocks(c.Home,c.ClinicLot,Size)*3,2,90);
                    c.Visit.Arrival=c.Visit.Call+c.Visit.Travel;
                }
            }
            // Dispatch runs from the clinic to the home. The patient then
            // makes the opposite trip, which can be shorter on one-way roads.
            int end=Sites[c.ClinicLot].Front;
            if(reachable&&foot>0&&c.Visit.Dispatch==Visit.Pending){
                // Ambulance stops on the vehicle network. Include the stretcher
                // walk on each leg, without accumulating time on refresh.
                c.HomeMinutes=StretcherLeg(end,front,foot,traffic);
                c.Visit.Travel=StretcherLeg(front,end,foot,traffic);return;
            }
            if(reachable&&c.Travel==TravelMode.Car&&Sites[front].DriveGroup!=0&&
                Sites[front].RouteBase>=0&&Sites[end].RouteBase>=0){
                int outward=MedicalMinutes(c.Home,c.ClinicLot,traffic);
                int back=MedicalMinutes(c.ClinicLot,c.Home,traffic);
                if(back!=outward){
                    c.HomeMinutes=back;
                    if(c.Visit.Emergency&&c.Visit.Dispatch==Visit.Pending)c.Visit.Travel=outward;
                }
            }
        }

        void UpdateNeeds(ref Citizen c)
        {
            var home=Map[c.Home];
            int demand=Catalog.ServiceDemand(home,Kind.Waste);
            int missing=3*demand-math.csum(home.coverage);
            c.LocalMood=(byte)math.max(0,Sites[c.Home].BaseMood-2*missing/math.max(1,demand));
            if (Advance)
            {
                c.Health += math.clamp(c.HealthGoal - c.Health, -2, 1);
            }
            c.Happiness = c.MoodScore;
        }

        // About a quarter of residents reconsider their routine on any day.
        bool Reviews(int id)=>(math.hash(new uint2((uint)id,(uint)Day+90021u))&3)==0;

        // Stable preferences within 12 perceived minutes, for one of four
        // kinds of travel. A small change in service moves only some people.
        static int Taste(uint draw,int kind)
        {
            uint bits=draw>>(8*kind);
            return ((int)(bits&15)+(int)(bits>>4&15)-15)*8;
        }

        // Walking in tenths of a minute, on the scale of the transfer graph.
        static int OnFoot(int blocks,bool regional)=>regional?(blocks*5+1)/2:(blocks*28+2)/5;

        // Compare every trip this resident could really make. The constants
        // were tuned to keep mode shares in the default cities sensible, not
        // to a travel survey. Returns the drive time without a taxi pickup.
        int Commute(ref Citizen c, int destination, uint seed, int traffic,ref TransferChoice transfer)
        {
            bool regional = Sites[c.Home].Group == Map.Length + 1;
            int blocks = Journey.Distance(c.Home, destination, Size, Sites, Route);
            int onFoot = math.clamp(Journey.OnFoot(blocks,regional), 2, 75);
            if (c.Work < 0 && c.School < 0)
            {
                c.Travel = TravelMode.Walk;
                c.Commute = onFoot;
                return 0;
            }
            byte place=(byte)math.hash(new uint2((uint)c.Home,(uint)destination));
            var trips=TripChoice.Start(c.Memory.Place==place?c.Memory:new CommuteMemory{Place=place});
            uint taste=math.hash(new uint2((uint)c.Id,60913u));
            // Mapped cities time a stroll at street scale but a drive at the
            // compact scale. Judge a whole walking trip on the driving scale.
            if(blocks<=25)trips.Offer(new TripOption{Code=CommuteMemory.Walk,Mode=TravelMode.Walk,
                Minutes=onFoot,Cost=30*blocks+Taste(taste,0)/2});
            int drive=0;
            if(blocks>4){
                // ReservationJob uses the same civil-day boundaries as walking
                // and driving for the recurring midnight clinic handover.
                OfferTransit(ref trips,c,destination,seed,blocks,regional,taste,ref transfer);
                drive=OfferStreet(ref trips,c,destination,seed,blocks,traffic,taste);
            }
            // Nothing else reaches this address.
            if(trips.Best.Cost==TripChoice.Never)trips.Offer(new TripOption{
                Code=CommuteMemory.Walk,Mode=TravelMode.Walk,Minutes=onFoot,Cost=30*blocks});
            var trip=trips.Decide(Advance,Reviews(c.Id));
            if(Advance)c.Memory=trips.Memory;
            c.Travel=trip.Mode;
            c.Commute=trip.Minutes;
            if(c.UsesTransit){
                c.Line=trip.Line;
                c.Board=trip.Board;
                c.Alight=trip.Alight;
                c.AtlasRail=trip.Atlas;
                c.RailFrom=trip.From;
                c.RailTo=trip.To;
                if(trip.Changes)Connect(ref c,transfer);
            }
            c.CanCycleToWork=trip.Mode==TravelMode.Bicycle;
            if(c.CanCycleToWork)WaitOutRain(ref c,destination,seed,blocks,drive);
            if(Advance){
                // Traffic already counts as time. Remember only a trip that
                // takes half as long again as it would on clear streets.
                int free=Journey.Drive(blocks,0),late=drive-free;
                if(c.MotorTrip&&trip.Mode==c.Travel&&late>=10&&2*late>=free)
                    c.Memory.Record(math.min(80,2*late),TripTrouble.SlowRoad);
            }else if(c.Memory.Cause==TripTrouble.SlowRoad!=c.MotorTrip)c.Memory.Record(0,TripTrouble.None);
            return drive;
        }

        int OfferStreet(ref TripChoice trips,in Citizen c,int destination,uint seed,int blocks,int traffic,uint taste)
        {
            int origin=Sites[c.Home].Front, goal=Sites[destination].Front;
            if(!Journey.Gateway(ref goal,destination,Map,Sites,Size)||!Journey.Drivable(origin,goal,Map,Sites,Route))return 0;
            uint draw=math.hash(new uint2(seed,(uint)c.Id+72193u));
            // Some residents own a bicycle, and some have no car to hand.
            bool track=Track(origin)||Track(goal);
            int owners=18-c.IncomeTier*3+(track?18:0);
            bool cycles=blocks<=30 && c.Age>=13 && c.Age<=66 && c.Health>=35 && (c.Age<18 || draw%100<owners);
            if(cycles){
                int ride=Journey.Ride(blocks);
                trips.Offer(new TripOption{Code=CommuteMemory.Bike,Mode=TravelMode.Bicycle,Minutes=ride,
                    Cost=60+11*ride+Taste(taste,2)+CycleWeatherCost});
            }
            bool taxi=c.Age>=13 && (c.Age<18 || draw%1000>=1000-(c.StartMinute<390||c.EndMinute>=1260?160:c.IncomeTier>=2?85:35));
            int pickup=taxi?2+(int)((draw>>12)%4)+traffic/35:0;
            // Parking, or the fare, weighs more on a low income.
            int cost=(taxi?135:120)-15*(c.IncomeTier-2)+Taste(taste,1)+10*pickup;
            int code=taxi?CommuteMemory.Taxi:CommuteMemory.Car;
            int drive=Journey.Drive(blocks,traffic);
            cost+=10*TripTimes.RoadMinutes(blocks,Delays[Passengers.Services+TripTimes.Cell(c.Home,Size)],
                Delays[Passengers.Services+TripTimes.Cell(destination,Size)]);
            // Trace the queues only while the clear trip could still matter.
            if(cycles||cost+10*drive<trips.Best.Cost||trips.Memory.Habit==code)
                drive+=Journey.QueueMinutes(c.Home,destination,Size,blocks,c.StartMinute,c.EndMinute,Sites,Route);
            drive=math.min(150,drive);
            trips.Offer(new TripOption{Code=(byte)code,Mode=taxi?TravelMode.Taxi:TravelMode.Car,
                Minutes=math.min(150,drive+pickup),Cost=cost+10*drive});
            return drive;
        }

        bool Track(int road)=>(uint)road<Map.Length&&CycleTracks.Active(Map[road]);

        // Some cyclists take a car or taxi on a wet day. The routine stays.
        void WaitOutRain(ref Citizen c,int destination,uint seed,int blocks,int drive)
        {
            if(drive==0)return;
            // Use the saved day, never a player's lighting preview. Sample
            // the same six-hour forecast as the sky without per-trip hashing.
            int departure=math.clamp(c.StartMinute-drive,0,1439);
            int period=departure/360;
            float front=math.lerp(Forecast[period],period==3?Tomorrow:Forecast[period+1],
                math.smoothstep(0f,360f,departure%360));
            float rain=math.smoothstep(.71f,.93f,front);
            bool track=Track(Sites[c.Home].Front)||Track(Sites[destination].Front);
            uint draw=math.hash(new uint2(seed,(uint)c.Id+31847u));
            if(draw%100>=rain*(track?27:58))return;
            bool taxi=c.Age<18;
            c.Travel=taxi?TravelMode.Taxi:TravelMode.Car;
            c.Commute=math.min(150,drive+(taxi?2+(int)((draw>>12)%4):0));
        }

        void OfferTransit(ref TripChoice trips,in Citizen c,int destination,uint seed,int blocks,bool regional,uint taste,ref TransferChoice transfer)
        {
            // Some residents strongly dislike a long approach on foot.
            bool preferShortWalks=(seed >> 19) % 5 == 0;
            int effort=preferShortWalks?15:5;
            int ticket=Taste(taste,3)+12*(c.IncomeTier-2)-(TransitPass?60:0);
            for (int line = 0; line < 8; line++)
            {
                int start = Stops[c.Home * 8 + line] - 1, end = Stops[destination * 8 + line] - 1;
                if (start < 0 || end < 0 || start == end) continue;
                int walk = Journey.Blocks(c.Home, start, Size) + Journey.Blocks(destination, end, Size);
                if (walk >= blocks) continue;
                int minutes = Journey.Bus(walk,blocks,TripTimes.BusWait(Headways[line]),regional);
                trips.Offer(new TripOption{Code=(byte)(CommuteMemory.Transit+line),Mode=TravelMode.Bus,Minutes=minutes,
                    Cost=10*minutes+QueueCost(line)+ticket+OnFoot(walk,regional)*effort/10,
                    Line=line+1,Board=start,Alight=end});
            }
            int available = Map[c.Home].metroMask & Map[destination].metroMask;
            if (available != 0 && blocks >= 8)
            {
                int stride=Metro.Length/Map.Length;
                for (int line = 0; line < MetroNetwork.LineCount; line++)
                {
                    if ((available & 1 << line) == 0) continue;
                    int from = Metro[c.Home * stride + line];
                    int to = Metro[destination * stride + line];
                    int start = (from & 524287) - 1, end = (to & 524287) - 1;
                    if (start < 0 || end < 0 || start == end) continue;
                    int walk = Journey.Blocks(c.Home, start, Size) + Journey.Blocks(destination, end, Size);
                    if (walk >= blocks) continue;
                    int ride = math.abs((int)((uint)from >> 19) - (int)((uint)to >> 19));
                    int wait = math.max(1, (MetroHeadways[line] + 1) / 2);
                    int minutes = Journey.Metro(walk,ride,wait,regional);
                    trips.Offer(new TripOption{Code=(byte)(CommuteMemory.Transit+Passengers.M+line),Mode=TravelMode.Metro,Minutes=minutes,
                        Cost=10*minutes+5*wait+QueueCost(Passengers.M+line)+ticket+OnFoot(walk,regional)*effort/10,
                        Line=line+1,Board=start,Alight=end});
                }
            }
            ulong origins = RailAccess[c.Home], destinations = RailAccess[destination];
            if (RailEnabled && origins != 0 && destinations != 0)
            for (int r = 0; r < 8; r++)
            {
                int a = (int)((origins >> (r * 8)) & 255) - 1;
                int b = (int)((destinations >> (r * 8)) & 255) - 1;
                if (a < 0 || b < 0 || a == b) continue;
                RailStop start = Stations[r * 16 + a], end = Stations[r * 16 + b];
                int walk = Journey.Blocks(c.Home, start.Tile, Size) + Journey.Blocks(destination, end.Tile, Size);
                if (walk >= blocks) continue;
                int wait = (start.Headway + 1) / 2;
                int minutes = Journey.Rail(r,walk,wait,start,end,math.abs(a - b),regional);
                trips.Offer(new TripOption{Code=(byte)(CommuteMemory.Transit+Passengers.S+r),Atlas=true,
                    Mode=r < 4 ? TravelMode.Metro : TravelMode.Train,Minutes=minutes,
                    Cost=10*minutes+5*wait+QueueCost(Passengers.S+r)+ticket+OnFoot(walk,regional)*effort/10,
                    Line=r % 4 + 1,Board=start.Tile,Alight=end.Tile,From=(byte)a,To=(byte)b});
            }
            if (!HasChanges || blocks < 10 || !FindTransfer(c,destination,preferShortWalks,trips.Memory.Detour,ref transfer)) return;
            // ponytail: a journey with changes is remembered by its first
            // service. Remember each leg if riders blame the wrong line.
            int first=transfer.Start/ServiceId.Slots;
            var path=Changes[transfer.Start*ServiceId.Nodes+(preferShortWalks?ServiceId.Pairs:0)+transfer.End];
            int approach=Journey.Blocks(c.Home,Nodes[transfer.Start].Tile,Size)+Journey.Blocks(destination,Nodes[transfer.End].Tile,Size);
            trips.Offer(new TripOption{Code=(byte)(CommuteMemory.Transit+first),Changes=true,Mode=ServiceId.Mode(first),
                Atlas=first>=Passengers.S,Minutes=transfer.Minutes,Line=ServiceId.Line(first),
                Cost=10*transfer.Minutes+ConnectionCost(first,transfer.End/ServiceId.Slots,path.Via)+(path.Via!=0?60:30)+ticket+(OnFoot(approach,regional)+path.Walk)*effort/10,
                Board=Nodes[transfer.Start].Tile,Alight=Nodes[first*ServiceId.Slots+path.Exit].Tile,
                From=(byte)(transfer.Start%ServiceId.Slots),To=path.Exit});
        }

        bool FindTransfer(in Citizen c, int destination, bool preferShortWalks,byte detour,ref TransferChoice transfer)
        {
            var from = Ranges[c.Home];
            var to = Ranges[destination];
            if (from.x == from.y || to.x == to.y) return false;
            // Route ranking reflects a dislike of walking; reported time stays physical.
            int penalty = preferShortWalks ? ServiceId.WalkPenalty : 0;
            int key=preferShortWalks?~destination:destination+1;
            int matrix=preferShortWalks?ServiceId.Pairs:0;
            if(transfer.Destination!=key||transfer.Home!=c.Home||transfer.Detour!=detour){
                transfer=new TransferChoice{Home=c.Home,Destination=key,Detour=detour,Score=ushort.MaxValue};
                for (int i = from.x; i < from.y; i++)
                {
                    var a = Access[i];
                    int row = a.Node * ServiceId.Nodes + matrix;
                    for (int j = to.x; j < to.y; j++)
                    {
                        var b = Access[j];
                        var path = Changes[row + b.Node];
                        if (path.Time == 0) continue;
                        int time = a.Time + b.Time + path.Time;
                        int score = time + (a.Time + b.Time + path.Walk) * penalty+ConnectionCost(a.Node/ServiceId.Slots,b.Node/ServiceId.Slots,path.Via);
                        // Price an unreliable connection as an extra 18-minute
                        // wait. Never add fictional minutes to the timetable.
                        if(detour!=0&&(a.Node/ServiceId.Slots+1==detour||path.Via==detour||
                            b.Node/ServiceId.Slots+1==detour))score+=180;
                        if (score >= transfer.Score || time > 1500) continue;
                        transfer.Start = a.Node;
                        transfer.End = b.Node;
                        transfer.Minutes = (ushort)((time + 5) / 10);
                        transfer.Score = (ushort)score;
                    }
                }
            }
            return transfer.Score!=ushort.MaxValue;
        }

        // The first leg is already set. Add the changes.
        void Connect(ref Citizen c,TransferChoice transfer)
        {
            int start=transfer.Start,end=transfer.End;
            var best=Changes[start*ServiceId.Nodes+(transfer.Destination<0?ServiceId.Pairs:0)+end];
            int last = end / ServiceId.Slots;
            int finalBoard = Nodes[last * ServiceId.Slots + best.Entry].Tile;
            byte finalTo = (byte)(end % ServiceId.Slots);
            if (best.Via != 0)
            {
                int middle = (best.Via - 1) * ServiceId.Slots;
                c.Connection = best.Via;
                c.SecondBoard = Nodes[middle + best.ViaFrom].Tile;
                c.SecondAlight = Nodes[middle + best.ViaTo].Tile;
                c.SecondFrom = best.ViaFrom;
                c.SecondTo = best.ViaTo;
                c.Onward = (byte)(last + 1);
                c.ThirdBoard = finalBoard;
                c.ThirdAlight = Nodes[end].Tile;
                c.ThirdFrom = best.Entry;
                c.ThirdTo = finalTo;
            }
            else
            {
                c.Connection = (byte)(last + 1);
                c.SecondBoard = finalBoard;
                c.SecondAlight = Nodes[end].Tile;
                c.SecondFrom = best.Entry;
                c.SecondTo = finalTo;
            }
        }
    }
}
