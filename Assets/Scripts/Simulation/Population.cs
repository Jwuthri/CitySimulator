using System;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    public sealed partial class CitySim
    {
        const int LineCount = 8, LineLength = 24;
        public int[] StopOrder { get; private set; }
        public int[] BusTrips { get; private set; }
        internal int[] MetroHeadways { get; } = new int[MetroNetwork.LineCount];

        EntityQuery people;
        NativeList<Pickup> pickups;
        NativeList<int> land; // Empty lots that changed today.
        NativeArray<long> refuse;
        internal Pickup[] Dispatch { get; private set; }=Array.Empty<Pickup>();
        internal WasteDay LastWaste;
        NativeArray<int> regionalOffers;
        NativeArray<int> active, prefix, counts, stress, stops, stopOrder, busTrips, employers, clinicQueue, metroAccess, metroCounts, metroHeadways;
        NativeArray<int> buildings, roads, districts, carCounts, pendingAssignments;
        NativeArray<ushort> route;
        NativeArray<Citizen> residents, plans;
        int living, lastLookup;

        internal int OccupiedCount => counts[0];
        internal int BuildingCount => counts[4];
        internal int BuildingId(int index) => buildings[index];
        internal int OccupiedId(int index) => active[index];

        internal int SiteGroup(Footprint box)=>SiteAccess(box).Group;
        internal int SiteFront(Footprint box)=>SiteAccess(box).Front;
        Site SiteAccess(Footprint box){
            var best=sites[box.Address];
            for(int n=0;n<box.Area;n++){
                var s=sites[box.Cell(n)];
                if(s.Group!=0 && (best.Group==0 || s.Depth<best.Depth))best=s;
            }
            return best;
        }

        public int Frontage(int tile) => (uint)tile < (uint)sites.Length ? sites[tile].Front : -1;

        /// <summary>Current day's schedule by population index. Member is the zero-based slot at home.</summary>
        internal ReadOnlySpan<Citizen> ScheduledRoster=>Roster(0,living);
        public bool TryScheduled(int index, out Citizen c, out int member)
        {
            if ((uint)index >= (uint)living)
            {
                c = default;
                member = -1;
                return false;
            }
            c = residents[index];
            member = index - sites[c.Home].Start;
            return true;
        }

        public bool TryResident(int homeTile, int slot, out Citizen citizen)
        {
            citizen = default;
            if ((uint)homeTile >= (uint)map.Length || map[homeTile].kind != Kind.Homes ||
                slot < 0 || slot >= map[homeTile].people) return false;
            citizen = residents[sites[homeTile].Start + slot];
            return true;
        }

        internal bool ScheduledById(int id,out Citizen citizen,out int slot){
            if(socialIndex.IsCreated&&socialIndex.TryGetValue(id,out int index))
                return TryScheduled(index,out citizen,out slot);
            citizen=default;slot=-1;return false;
        }

        public bool TryCitizen(int id, out Citizen citizen)
        {
            citizen = default;
            if (id <= 0 || !socialIndex.IsCreated || !socialIndex.TryGetValue(id, out int index)) return false;
            lastLookup=index;
            citizen = residents[index];
            return true;
        }

        // The address alone, without a copy of the whole record.
        internal bool HomeOf(int id, out int home)
        {
            home = 0;
            if (id <= 0 || !socialIndex.IsCreated || !socialIndex.TryGetValue(id, out int index)) return false;
            home = residents.AsReadOnlySpan()[index].Home;
            return true;
        }

        public bool TryWorker(int workTile, int slot, out Citizen citizen)
        {
            citizen = default;
            if (workTile < 0 || slot < 0) return false;
            var all = residents.AsReadOnlySpan();
            for (int i = 0; i < living; i++)
            {
                if (all[i].Work != workTile || slot-- != 0) continue;
                citizen = all[i];
                return true;
            }
            return false;
        }

        // The population index of the same people TryWorker gives for an
        // ascending list of slots, in one pass. Returns how many there are.
        // ponytail: reads every resident once, index by workplace if a caller needs it each frame.
        public int FindWorkers(int workTile, ReadOnlySpan<int> slots, Span<int> found)
        {
            int n = 0, seen = 0;
            var all = residents.AsReadOnlySpan();
            for (int i = 0; i < living && n < slots.Length; i++)
                if (all[i].Work == workTile && seen++ == slots[n]) found[n++] = i;
            return n;
        }

        /// <summary>Independent compact snapshot. Safe for serialization after the next simulation tick.</summary>
        public CityState CaptureState()
        {
            var snapshot = State.Copy();
            snapshot.Citizens = new CitizenRecord[living];
            // Capture each roster range exclusively, then join its sparse
            // handovers in slot order, independent of completion order.
            int count=living,parts=RestorePartitions(count);
            var ranges=new CaptureRange[parts];
            void Copy(int part){
                var extra=ranges[part]=new CaptureRange();
                int first=part*count/parts,end=(part+1)*count/parts;
                var roster=Roster(first,end-first);
                for(int i=first;i<end;i++){
                    ref readonly var c=ref roster[i-first];
                    snapshot.Citizens[i]=new CitizenRecord(c);
                    if(c.RegionalJob!=0){
                        extra.commuters.Add(i);extra.commuters.Add(c.RegionalJob);
                        extra.commuters.Add(c.StartMinute);extra.commuters.Add(c.EndMinute);
                    }
                    // Clinics here assign their own shifts again.
                    if((c.Shift|c.ClinicalRoom)!=0&&(c.Work<0||c.Employer!=Kind.Clinic)){
                        extra.shifts.Add(i);extra.shifts.Add(c.Shift);extra.shifts.Add(c.ClinicalRoom);
                    }
                    if(c.ClinicAddress>0&&c.Visit.Call<0)
                        extra.cases.Add(new Handover{Slot=i,Id=c.Id,Address=c.ClinicAddress,Visit=c.Visit});
                }
            }
            if(parts==1)Copy(0);
            else System.Threading.Tasks.Parallel.For(0,parts,Copy);
            T[] Join<T>(Func<CaptureRange,System.Collections.Generic.List<T>> pick){
                int length=0;
                foreach(var r in ranges)length+=pick(r).Count;
                if(length==0)return Array.Empty<T>();
                var data=new T[length];int offset=0;
                foreach(var r in ranges){var list=pick(r);list.CopyTo(data,offset);offset+=list.Count;}
                return data;
            }
            snapshot.HospitalCases=Join(r=>r.cases);
            snapshot.RegionalCommuters=Join(r=>r.commuters);
            snapshot.FormerShifts=Join(r=>r.shifts);
            CaptureSocial(snapshot);
            CaptureFamilies(snapshot);
            SaveReports(snapshot);
            CaptureFinances(snapshot);
            snapshot.Markets=markets.AsArray().ToArray();
            Region?.CaptureResidents(snapshot);
            snapshot.CommuteDelays=SaveDelays();
            snapshot.MapLog=Past.Pack();
            return snapshot;
        }

        sealed class CaptureRange{
            internal readonly System.Collections.Generic.List<Handover> cases=new();
            internal readonly System.Collections.Generic.List<int> commuters=new(),shifts=new();
        }

        static int RestorePartitions(int count)=>math.max(1,math.min(count/100000,math.min(12,System.Environment.ProcessorCount-2)));

        void InitCitizens()
        {
            RestoreReports();
            InitFamilies();MidnightProbe.Mark("familiesInit");
            InitInterchanges();
            InitCommutes();
            people = world.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<Resident>());
            int n = map.Length;
            MetroStride = n==Grid.N*Grid.N && ParisRail.Enabled ? MetroNetwork.LineCount : MetroNetwork.Editable;
            metroAccess = new NativeArray<int>(n * MetroStride, Allocator.Persistent);
            metroHeadways = new NativeArray<int>(MetroNetwork.LineCount, Allocator.Persistent);
            metroCounts = new NativeArray<int>(MetroNetwork.LineCount, Allocator.Persistent);
            active = new NativeArray<int>(n, Allocator.Persistent);
            prefix = new NativeArray<int>(n + 1, Allocator.Persistent);
            land = new NativeList<int>(n, Allocator.Persistent);
            counts = new NativeArray<int>(CounterCount, Allocator.Persistent);
            buildings = new NativeArray<int>(n, Allocator.Persistent);
            roads = new NativeArray<int>(n, Allocator.Persistent);
            districts = new NativeArray<int>(n + 1, Allocator.Persistent);
            stress = new NativeArray<int>(n, Allocator.Persistent);
            employers = new NativeArray<int>(n, Allocator.Persistent);
            shelves = new NativeArray<int>(n, Allocator.Persistent);
            patrons = new NativeArray<int>(n, Allocator.Persistent);
            clinicQueue = new NativeArray<int>(n, Allocator.Persistent);
            stops = new NativeArray<int>(n * LineCount, Allocator.Persistent);
            StopOrder = new int[n * LineCount];
            BusTrips = new int[LineCount * LineLength * LineLength];
            stopOrder = new NativeArray<int>(StopOrder.Length, Allocator.Persistent);
            busTrips = new NativeArray<int>(BusTrips.Length, Allocator.Persistent);
            route = new NativeArray<ushort>((int)math.min(1L << 20, (long)n * n), Allocator.Persistent);
            living = State.Citizens?.Length ?? 0;
            EnsureRoom(living);MidnightProbe.Mark("roomInit");
            int next = math.max(1, State.NextCitizen);
            // Disjoint writes into a new roster. Join before applying sparse
            // hospital cases, commuter records or previous shifts by slot.
            int[] ids=new int[RestorePartitions(living)];
            void RestorePeople(int part){
                int start=(int)((long)living*part/ids.Length);
                int end=(int)((long)living*(part+1)/ids.Length);
                var target=residents.AsSpan();
                int last=0;
                for(int i=start;i<end;i++){
                    var saved = State.Citizens[i];
                    if(saved.Career.Field==Kind.Shops && (uint)saved.Work<Tiles.Length && Tiles[saved.Work].kind==Kind.Offices)
                        saved.Career.Field=Kind.Offices;
                    target[i] = new Citizen
                    {
                        Id = saved.Id, ParisName=saved.ParisName,ParisTier=saved.ParisTier,ParisTrip=saved.ParisTrip,BirthDay = saved.BirthDay, Home = saved.Home, Career = saved.Career,
                        Work = saved.Work, Health = saved.Health, Leisure = saved.Leisure,
                        Memory = new CommuteMemory{Low=saved.Trips,High=saved.Trouble}
                    };
                    if(saved.Id<ParisRegion.SuburbId)last = math.max(last, saved.Id + 1);
                }
                ids[part]=last;
            }
            if(ids.Length==1)RestorePeople(0);
            else System.Threading.Tasks.Parallel.For(0,ids.Length,RestorePeople);
            foreach(int id in ids)next=math.max(next,id);
            if(State.HospitalCases!=null)foreach(var h in State.HospitalCases){
                if((uint)h.Slot>=living)continue;
                var c=residents[h.Slot];
                if(c.Id!=h.Id)continue;
                c.ClinicAddress=h.Address;c.Visit=h.Visit;residents[h.Slot]=c;
            }
            State.HospitalCases=null;
            for(int k=0;k+3<State.RegionalCommuters?.Length;k+=4){
                int i=State.RegionalCommuters[k];
                if((uint)i>=living)continue;
                var c=residents[i];
                c.RegionalJob=State.RegionalCommuters[k+1];c.StartMinute=State.RegionalCommuters[k+2];c.EndMinute=State.RegionalCommuters[k+3];
                residents[i]=c;
            }
            State.RegionalCommuters=null;
            for(int k=0;k+2<State.FormerShifts?.Length;k+=3){
                int i=State.FormerShifts[k];
                if((uint)i>=living)continue;
                var c=residents[i];
                c.Shift=State.FormerShifts[k+1];c.ClinicalRoom=State.FormerShifts[k+2];
                residents[i]=c;
            }
            State.FormerShifts=null;
            State.Citizens = null;
            counts[2] = next;
        }

        // Grow small pools geometrically. At city scale allow migration room
        // without doubling every citizen buffer on a single extra arrival.
        // Keep the roster, accounts and social scratch space on the same
        // growth schedule. In Eastbank the first year's growth crosses
        // 2^20, previously triggering three reallocations at one midnight.
        internal static int PopulationCapacity(int needed,int minimum=256) =>
            needed<=131072?math.ceilpow2(math.max(minimum,needed)):
                (needed+needed/16+32767)&~32767;
        void EnsureRoom(int needed)
        {
            int current = residents.IsCreated ? residents.Length : 0;
            if (current != 0 && current >= needed) return;
            int capacity = PopulationCapacity(needed,512);
            var em = world.EntityManager;
            em.CreateEntity(em.CreateArchetype(ComponentType.ReadWrite<Resident>()), capacity - current);
            // Initialize in place. Staging a second full Resident array just
            // to assign slot numbers costs hundreds of MiB at a million people.
            var chunks = people.ToArchetypeChunkArray(Allocator.TempJob);
            try
            {
                var type = em.GetComponentTypeHandle<Resident>(false);
                int next = 0;
                foreach (var chunk in chunks)
                {
                    var slots = chunk.GetNativeArray(ref type);
                    for (int i = 0; i < slots.Length; i++) slots[i] = new Resident { Slot = next++ };
                }
            }
            finally { chunks.Dispose(); }
            // Only the living prefix is read. Employment writes the full
            // current plan before routines consume it.
            var expanded = new NativeArray<Citizen>(capacity, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            if (residents.IsCreated)
            {
                NativeArray<Citizen>.Copy(residents, expanded, living);
                residents.Dispose();
                plans.Dispose();
                pendingAssignments.Dispose();
            }
            residents = expanded;
            plans = new NativeArray<Citizen>(capacity, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            // After hiring, the travel summary reuses these slots as a
            // count followed by citizen indices in reservation priority order.
            pendingAssignments = new NativeArray<int>(capacity + 1, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
        }

        RoadFlowJob PrepareRoadFlows(int population)
        {
            int roadCount = counts[1];
            // Use up to four batches, limiting extra scratch space on very
            // large maps. Reuse the high-water allocation across days.
            int batches = math.min(math.clamp(population / 8192, 1, 4),
                math.max(1, 1048576 / math.max(1, roadCount)));
            if (population == 0 || roadCount == 0) batches = 0;
            int n = math.max(1, roadCount * batches);
            if (!carCounts.IsCreated || carCounts.Length < n)
            {
                if (carCounts.IsCreated) carCounts.Dispose();
                carCounts = new NativeArray<int>(math.ceilpow2(n), Allocator.Persistent,
                    NativeArrayOptions.UninitializedMemory);
            }
            return new RoadFlowJob {
                Size = size, People = residents, Population = population, Route = route,
                Sites = sites, RoadCount = roadCount, CarCounts = carCounts, Batches = batches
            };
        }

        struct PopulationWork
        {
            public JobHandle Ledger;
            public int Population, Day;
            public bool Settle, InitializeHistory,Advanced;
        }

        PopulationWork LiveDay(int day, bool advance, bool stable)
        {
            // A quiet day skips the parcels, so loading ends here as well.
            if (advance) { opening = false; savedTraffic = null; }
            // Growth has planned today's zones and trips already, unless no
            // lot could change or a fire refresh kept the routes it had.
            bool zoned=zonesPlanned;zonesPlanned=false;
            if (!advance&&!zoned) BuildInterchanges();
            int population = stats[0].Population;
            EnsureRoom(population);
            // Snapshot census values and reserve both finance buffers before
            // EmploymentJob takes write access to the population counters.
            int buildingCount = counts[4];
            EnsureStaffRoom(buildingCount);
            var finance = PrepareFinances(day, advance, population, out bool initializeHistory);
            var traffic = PrepareRoadFlows(population);
            if(!advance&&(!opening||unpriced)||day%30==0)MarketPrices();
            if(Region!=null)Region.OpenJobs(ref regionalOffers);
            else if(!regionalOffers.IsCreated)regionalOffers=new NativeArray<int>(0,Allocator.Persistent);
            if(!pickups.IsCreated){
                pickups=new NativeList<Pickup>(512,Allocator.Persistent);
                refuse=new NativeArray<long>(4,Allocator.Persistent);
            }
            MidnightProbe.Mark("parcels");
            var zoning=zoned?default:MidnightProbe.Lap(PlanZones(advance),"zones");
            var matching = ScheduleHiring(new EmploymentJob
            {
                ParisDeaths=ParisDeathList(advance),
                Offers=regionalOffers,Quotes=propertyQuotes,
                Discharged=discharged,Pickups=pickups,Waste=refuse,Families=families, Reports=reports, Map = map, Old = residents, Plans = plans, OldCount = living, Sites = sites, Pending = pendingAssignments,
                Employers = employers, ClinicQueue=clinicQueue, HiringLimits = queue, Networks = networks, Day = day, Size = size, Population = population,
                Buildings = buildings, Counters = counts, Route = route, Stable = stable, Roads = roads, Advance = advance, Outreach = State.Outreach,
                Keep = opening && resumed
            },buildingCount,zoning);
            matching=MidnightProbe.Lap(matching,"employment");
            var routines = new RoutineJob
            {
                CycleWeatherCost=mobility?.CycleCost??0,
                Residents = world.EntityManager.GetComponentTypeHandle<Resident>(false),
                Delays=delays,Headways=serviceHeadways,RepriceServices=serviceCostChanged,RepriceRoads=roadCostChanged,
                Map = map, Plans = plans, Output = residents, Population = population, Advance = advance,
                Rescue=State.civic.rescue,
                Clinics = queue, ClinicQueue=clinicQueue, Outreach = State.Outreach, CarePlan=State.clinicOrder,
                Sites = sites, Stops = stops, Metro = metroAccess, MetroHeadways = metroHeadways,
                Forecast=Mayor.DayForecast(day,State.compact),Tomorrow=State.compact.Weather(day*4+4,Mayor.Forecast(day*4+4)),
                Route = route, Day = day, Size = size, TransitPass = State.TransitPass,
                RailAccess = railAccess, Stations = stations, RailEnabled = railEnabled, Stable = stable,
                HasChanges = hasInterchanges, Nodes = transitNodes, Changes = changes,
                Access = walkLinks.AsArray(), Ranges = walkRanges
            }.ScheduleParallel(people, matching);
            routines=MidnightProbe.Lap(routines,"routines");
            var care = new CareJob { Map = map, People = residents, Count = population, Day=day, Plan=State.clinicOrder }.Schedule(routines);
            care=MidnightProbe.Lap(care,"care");
            // Payroll sees today's absences and closures. Schedule shoppers
            // against those shifts, including the first day after a reload.
            var operations = new OperationsJob {
                ReceivingSample=State.receivingSample,
                OrderIndex=State.compact.Orders(State.economy.activeOrders,day),
                LotIndex=employers, Staff=dailyStaff, Shelves=shelves, Patrons=patrons, Shipments=deliveries, News=firmNews, Route=route, Size=size,
                Reports=reports, People=residents, Map=map, Networks=networks, Buildings=buildings,
                Counters=counts, Sites=sites, Advance=advance, Count=population, Day=day
            }.Schedule(care);
            operations=MidnightProbe.Lap(operations,"operations");
            var outings = ScheduleOutings(day, population, stable, buildingCount, operations);
            outings=MidnightProbe.Lap(outings,"outings");

            // None of these passes consumes today's happiness, road
            // traffic, or stop boardings. They share a read-only city snapshot
            // and write independent account, business and relationship tables.
            var flows = traffic.Batches == 0 ? outings : traffic.Schedule(traffic.Batches, 1, outings);
            flows=MidnightProbe.Lap(flows,"roadFlows");
            var social = MatchNeighbors(day, advance, population, matching, outings, out var estates);
            social=MidnightProbe.Lap(social,"social");
            var accounts = finance.Schedule(marketTotals,Book.closed,Book.arrived,JobHandle.CombineDependencies(outings,estates));
            accounts=MidnightProbe.Lap(accounts,"finance");
            var summary = new TravelSummaryJob {
                People=residents, Results=stats, Boardings=queue, Roads=roads, Counters=counts, Riders=pendingAssignments,
                StopOrder=stopOrder, BusTrips=busTrips, MetroCounts=metroCounts, TransitPass=State.TransitPass,
                Stations=stations, RailFlows=railFlows, Fares=fares,Tariffs=State.BusTariffs
            }.Schedule(outings);
            summary=MidnightProbe.Lap(summary,"travel");
            var commuting = MidnightProbe.Lap(CountCommutes(outings,advance),"commutes");
            var labor=MidnightProbe.Lap(SumLabor(day,buildingCount,outings),"labor");
            social=JobHandle.CombineDependencies(social,labor);
            var readers = JobHandle.CombineDependencies(JobHandle.CombineDependencies(accounts, summary),
                JobHandle.CombineDependencies(social, flows, commuting));
            var moods = ScheduleMood(buildingCount, readers, advance && State.civic.PollDue(day));
            moods=MidnightProbe.Lap(moods,"mood");
            var ledger = new LedgerJob
            {
                Map = map, Sites = sites, Results = stats, Counters = counts,
                Rolls = homeRoll, Boardings = queue, CarCounts = carCounts, Batches = traffic.Batches, Day = day,
                Buildings = buildings, Roads = roads, Fares = fares, TransitPass = State.TransitPass,
                Rates = State.Rates, Staff = dailyStaff,
                Tariffs=State.BusTariffs, LandRate = State.LandRate, BusCost = State.BusCost, MetroCost = State.MetroCost, RailCost = State.RailCost
            }.Schedule(moods);
            ledger=MidnightProbe.Lap(ledger,"ledger");
            ledger=MidnightProbe.Lap(MeasureRoads(ledger,advance),"roadDelay");
            // Both the household ledger and final travel plans must be ready.
            // Chain this work into the day job so there is no render-thread census scan.
            if(population>0)ledger=new DutyJob{
                festival=State.compact.Active&&State.compact.holiday==day,
                people=residents,homes=finance.Next,market=marketTotals,sites=sites,map=map,
                buildings=buildings,count=buildingCount,size=size,population=population,
                relatives=families.Relatives,totals=stats
            }.Plan(ledger);
            ledger=MidnightProbe.Lap(ledger,"duty");
            return new PopulationWork { Ledger=ledger, Population=population, Day=day,
                Advanced=advance, Settle=finance.Settle, InitializeHistory=initializeHistory };
        }

        void FinishPopulation(PopulationWork work)
        {
            work.Ledger.Complete();
            Dispatch=pickups.AsArray().ToArray();
            if(work.Advanced)LastWaste=new WasteDay{day=work.Day,opening=refuse[0],newWaste=refuse[1],backlog=refuse[2],overflow=refuse[3],loads=Dispatch};
            PublishFinances(work.Day, work.Settle, work.InitializeHistory);
            PublishLabor();
            State.HospitalDeaths+=counts[9];
            if(work.Advanced)State.parisPendingDeaths=null;
            State.Milestones=families.Totals[0];
            if(counts[8]==0)stableParcels=false;
            living = work.Population;
            State.NextCitizen = counts[2];
            State.BusFares = stats[0].BusRevenue;
            busTrips.CopyTo(BusTrips);
            State.MetroFares = stats[0].MetroRevenue;
            metroCounts.CopyTo(MetroRiders);
            PublishRail();
        }

        void DisposeCitizens()
        {
            if(parisDeathIds.IsCreated)parisDeathIds.Dispose();
            if(pickups.IsCreated)pickups.Dispose();
            if(refuse.IsCreated)refuse.Dispose();
            if(regionalOffers.IsCreated)regionalOffers.Dispose();
            if(dailyStaff.IsCreated)dailyStaff.Dispose();
            if(homeRoll.IsCreated)homeRoll.Dispose();
            if(reports.IsCreated)reports.Dispose();
            if(deliveries.IsCreated)deliveries.Dispose();
            if(firmNews.IsCreated)firmNews.Dispose();
            if(discharged.IsCreated)discharged.Dispose();
            DisposeSocial();
            DisposeZones();
            DisposeCommutes();
            DisposeLabor();
            families.Dispose();
            DisposeOutings();
            DisposeInterchanges();
            if (metroHeadways.IsCreated) metroHeadways.Dispose();
            if (metroAccess.IsCreated) metroAccess.Dispose();
            if (metroCounts.IsCreated) metroCounts.Dispose();
            if (plans.IsCreated) plans.Dispose();
            if (pendingAssignments.IsCreated) pendingAssignments.Dispose();
            if (residents.IsCreated) residents.Dispose();
            if (active.IsCreated) active.Dispose();
            if (prefix.IsCreated) prefix.Dispose();
            if (land.IsCreated) land.Dispose();
            if (counts.IsCreated) counts.Dispose();
            if (buildings.IsCreated) buildings.Dispose();
            if (roads.IsCreated) roads.Dispose();
            if (carCounts.IsCreated) carCounts.Dispose();
            if (districts.IsCreated) districts.Dispose();
            if (stress.IsCreated) stress.Dispose();
            if (stops.IsCreated) stops.Dispose();
            if (stopOrder.IsCreated) stopOrder.Dispose();
            if (busTrips.IsCreated) busTrips.Dispose();
            if (route.IsCreated) route.Dispose();
            if (employers.IsCreated) employers.Dispose();
            if (shelves.IsCreated) shelves.Dispose();
            if (patrons.IsCreated) patrons.Dispose();
            if (clinicQueue.IsCreated) clinicQueue.Dispose();
        }
    }
}
