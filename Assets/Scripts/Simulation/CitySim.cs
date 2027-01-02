using System;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    [Serializable]
    public sealed partial class CityState
    {
        public int Money = 65000;
        public int Tax = 10;
        public int Day;
        public bool TransitPass, Filters, Outreach;
        public int Awards;
        public int Stars;
        public CityScores[] ScoreHistory; // Old saves start with the live reading.
        public int BusCost, BusFares, MetroCost, MetroFares, BusTariffs;
        public int RailCost, RailIncome;
        public int InheritedPower, InheritedWater;
        public bool ImportedGrid;
        public int NextCitizen = 1;
        public CitizenRecord[] Citizens;

        internal CityState Copy() => (CityState)MemberwiseClone();
        public int MonthStartPopulation, PopulationChange;
        // Revenue is quoted per 30-day month but paid daily, including fractional dollars.
        public int BalanceRemainder;
    }

    [Serializable]
    public struct CityScores
    {
        public int Education, Affordability, Quality, Business, Environment, Infrastructure, Health;
        public int Productivity=>(Education+Affordability+Quality+Business+Environment+Infrastructure)/6;
        public int this[int i]=>i switch{0=>Education,1=>Affordability,2=>Quality,3=>Business,4=>Environment,5=>Infrastructure,_=>Productivity};
        public static int Percent(int n,int total)=>total<=0?0:Math.Clamp((int)(100L*n/total),0,100);

        public static CityScores Measure(CityStats s,MarketReport market){
            if(s.Population==0)return default;
            int health=(s.MeanHealth+s.HealthCoverage)/2;
            int school=s.SchoolAge>0?Percent(s.Students,s.SchoolAge):s.EducationCoverage;
            int utilities=(Percent(s.PowerCapacity,s.PowerUsed)+Percent(s.WaterCapacity,s.WaterUsed))/2;
            return new CityScores{
                Education=(school+s.EducationCoverage)/2,Health=health,
                Affordability=Percent(market.Households-market.Burdened,market.Households),
                Quality=(s.Happiness+health)/2,
                Business=(Percent(s.Employed,s.Adults)+Percent(s.Employed,s.Jobs))/2,
                Environment=(s.ParkCoverage+100-s.Pollution)/2,
                Infrastructure=(utilities+100-s.Traffic)/2
            };
        }

        // Population, education, health and a strict ceiling on debt as a share of annual output.
        public static (int people,int school,int health,int ceiling) Target(int star)=>star switch{
            1=>(100,0,0,0),2=>(10000,60,50,50),3=>(20000,70,60,40),
            4=>(40000,80,70,30),_=>(80000,90,80,20)
        };
        public static bool DebtWithin(int debt,long gdp,int ceiling)=>gdp>0 && 100L*debt<ceiling*gdp;
        public bool Qualifies(int star,int population,int debt,long gdp){
            var goal=Target(star);
            return population>=goal.people && Education>=goal.school && Health>=goal.health &&
                (star==1 || DebtWithin(debt,gdp,goal.ceiling));
        }
    }

    [Serializable]
    public partial struct CityStats
    {
        public int Population, PopulationChange, Jobs, Employed, Happiness, Traffic, LandValue, Pollution;
        public int PowerUsed, PowerCapacity, WaterUsed, WaterCapacity;
        internal int wasteDemand,wasteCapacity;
        public int Income, Expenses, Net, Policies, TransitCost, FilterCost, OutreachCost;
        public TaxBands Taxes;
        public long Gdp,LandAssessment;
        public int LandTax;
        public int ResidentialDemand, CommercialDemand, OfficeDemand, IndustrialDemand;
        public ZoneDemand Demand;
        public int Disconnected, Unserved, Homes, CivicJobs, CommercialJobs, OfficeJobs, IndustrialJobs;
        public CityScores Scores;
        public int MeanHealth, SchoolAge;
        public int EducationCoverage, HealthCoverage, ParkCoverage;
        public int Adults, Children, Students, Seniors, Walkers, Drivers, Cyclists, TaxiRiders, BusRiders;
        internal int CommuteMinutes;
        public int AverageCommute, BusExpense, BusRevenue;
        public int MetroRiders, TrainRiders, RailExpense, RailRevenue, RegionalCommuters;
        public int LocalMetroRiders, AtlasMetroRiders, MetroExpense, MetroRevenue;
        // Operator totals count line boardings. TransitRiders counts unique people.
        public int TransitRiders, TransferRiders, MultiTransferRiders;
    }

    // One entity per tile. Its rolled-forward state is imported from a save or map edit on Refresh.
    // The managed array is the public snapshot for rendering, inspecting and serializing.
    internal struct Parcel : IComponentData
    {
        public int Id, Level, Residents, Age, Distress;
    }

    /// <summary>
    /// Owns an isolated, explicitly clocked ECS world. A paused city runs no systems. Refresh
    /// after a group of map edits. Parcel keys stay fixed. Resident pools grow in batches.
    /// </summary>
    public sealed partial class CitySim : IDisposable
    {
        public Tile[] Tiles { get; }
        public CityState State { get; }
        CityStats operating;
        public ZoneDemand PreviousDemand { get; private set; }
        public CityStats Stats {
            get {
                var result=operating;
                result.Expenses+=State.DebtService;
                result.Net-=State.DebtService;
                return result;
            }
        }
        public const int PowerOutput = 1800, WaterOutput = 1800;

        readonly int size;
        bool stableParcels;
        long censusPolicy;
        CityStats standingCensus;
        readonly World world;
        readonly EntityQuery parcels;
        NativeArray<Tile> map;
        NativeArray<Site> sites;
        NativeArray<Network> networks;
        NativeArray<int> queue;
        NativeArray<CityStats> stats;

        public CitySim(Tile[] tiles,int size,CityState state=null):this(tiles,size,state,false){}

        // The player can attach transit before the first census of a complete
        // save. Standalone simulations and older saves still open immediately.
        internal CitySim(Tile[] tiles,int size,CityState state,bool attachFirst,bool parisDistricts=false)
        {
            if (tiles == null || size < 1 || (long)size * size != tiles.Length)
                throw new ArgumentException("Expected a square array of city tiles.", nameof(tiles));

            this.size = size;
            Tiles = tiles;
            State = state?.Copy() ?? new CityState();
            State.Debt = Math.Clamp(State.Debt,0,500000000);
            State.RepayPercent = Math.Clamp(State.RepayPercent,0,10);
            if(!State.accountStart.known)State.accountStart=CashBasis.At(State);
            world = new World("Haven simulation");
            try
            {
                var em = world.EntityManager;
                em.CreateEntity(em.CreateArchetype(ComponentType.ReadWrite<Parcel>()), tiles.Length);
                parcels = em.CreateEntityQuery(ComponentType.ReadWrite<Parcel>());
                var ids = new NativeArray<Parcel>(tiles.Length, Allocator.TempJob);
                try
                {
                    for (int i = 0; i < tiles.Length; i++){
                        ids[i] = new Parcel { Id = i };
                        // Promote the address and every reserved cell together, without
                        // remapping designs, residents, or employment addresses.
                        if(tiles[i].kind==Kind.Shops){
                            int owner=Footprint.Owner(tiles,i);
                            if(Catalog.Office(tiles[owner]))tiles[i].kind=Kind.Offices;
                        }
                    }
                    parcels.CopyFromComponentDataArray(ids);
                }
                finally { ids.Dispose(); }
                RestoreParisDamage(tiles,State);
                map = new NativeArray<Tile>(tiles.Length, Allocator.Persistent);
                sites = new NativeArray<Site>(tiles.Length, Allocator.Persistent);
                networks = new NativeArray<Network>(tiles.Length + 2, Allocator.Persistent);
                queue = new NativeArray<int>(tiles.Length, Allocator.Persistent);
                stats = new NativeArray<CityStats>(1, Allocator.Persistent);
                InitRail();MidnightProbe.Mark("parcelsInit");
                InitCitizens();MidnightProbe.Mark("peopleInit");
                InitGroups();MidnightProbe.Mark("groupsInit");
                gridMarket=new HousingMarket(this);gridMarket.LoadRecent();
                Book=new HousingBook(this);MidnightProbe.Mark("propertyInit");
                ImportUtilities();
                if (state == null)
                {
                    for (int i = 0; i < tiles.Length; i++)
                    {
                        ref Tile t = ref tiles[i];
                        if (t.lotParent != 0 || !Grid.Zoned(t.kind) || t.level == 0 || t.build > 0) continue;
                        if (!t.mapped && t.people == 0 && t.kind == Kind.Homes)
                            t.people = Catalog.Capacity(t) * (80 + (int)(math.hash(new uint2((uint)i, 23u)) % 21)) / 100;
                        if (t.age == 0) t.age = (int)(math.hash(new uint2((uint)i, 47u)) % 180);
                    }
                }
                OpenPast();MidnightProbe.Mark("pastInit");
                // Bind the Paris price grid before the very first housing appraisal.
                if(parisDistricts)localParis=new ParisLocalCity(this);
                if(!attachFirst)OpenCensus();
                if (state == null) State.MonthStartPopulation = Stats.Population;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal void OpenCensus(){
            Refresh();
            ReviewZones();MidnightProbe.Mark("zoneReview");
        }

        // Imported utility mains are a fixed asset inherited at the start, not
        // an automatic subsidy for every new building. Persist capacity on save.
        void ImportUtilities()
        {
            if (State.ImportedGrid) return;
            int power = 0, water = 0, generation = 0, supply = 0;
            for (int i = 0; i < Tiles.Length; i++)
            {
                Tile t = Tiles[i];
                if (!t.mapped || t.kind == Kind.Empty) continue;
                State.ImportedGrid = true;
                if (t.kind == Kind.Road || t.build > 0) continue;
                power += Catalog.PowerLoad(t);
                water += Catalog.WaterLoad(t);
                if (t.kind == Kind.Power) generation += Catalog.Supply(t);
                if (t.kind == Kind.Water) supply += Catalog.Supply(t);
            }
            if (!State.ImportedGrid) return;
            State.InheritedPower = math.max(0, power + power * 15 / 100 + 64 - generation);
            State.InheritedWater = math.max(0, water + water * 15 / 100 + 64 - supply);
        }

        public void Dispose()
        {
            if(dayQueued) FinishDay();
            dayQueued=false;
            if(venueHandle.IsAllocated)venueHandle.Free();
            localParis?.Dispose();
            DisposeFinances();
            DisposeRail();
            if(promotionStaff.IsCreated)promotionStaff.Dispose();
            if(promotionBest.IsCreated)promotionBest.Dispose();
            DisposeCitizens();
            if(markets.IsCreated)markets.Dispose();
            if(previousMarkets.IsCreated)previousMarkets.Dispose();
            if (map.IsCreated) map.Dispose();
            if (sites.IsCreated) sites.Dispose();
            if (networks.IsCreated) networks.Dispose();
            if (queue.IsCreated) queue.Dispose();
            if (stats.IsCreated) stats.Dispose();
            if (world.IsCreated) world.Dispose();
        }

        PopulationWork queuedDay;
        bool dayQueued,parcelPhase;
        Task<bool> moves;
        Task accounts;
        long accountsTicks,visitTicks;
        System.Collections.Generic.IEnumerator<JobHandle> weeklyReview;
        int publishedTiles=-1;
        Action prepareStreet;
        internal bool StreamHousing=>Region==null&&living>=100000&&!HousingBook.Proof;
        // The housing worker owns the idle roster and native map exclusively.
        // Only publish changed lot values to the renderer after joining it.
        readonly System.Collections.Generic.List<int> changedHomes=new();
        int ownershipDelta;
        internal void ChangeHome(int lot,Tile t){
            map[lot]=t;
            if(dayQueued)changedHomes.Add(lot);else Tiles[lot]=t;
        }
        void PublishHomes(){
            foreach(int lot in changedHomes)Tiles[lot]=map[lot];
            changedHomes.Clear();
            if(ownershipDelta!=0){
                var m=Market;m.Owners+=ownershipDelta;m.Renters-=ownershipDelta;
                Market=m;ownershipDelta=0;
            }
        }
        Passengers queuedPassengers;
        int queuedRoutes;
        internal int StreamedCensuses { get; private set; }

        public void Refresh() => Evaluate(false);

        // An appearance edit changes neither the census nor the household roster.
        internal void Restyle(int id,BuildingStyle style,bool? priorFront=null){
            if(dayQueued)throw new InvalidOperationException("Complete the active day before restyling");
            var parcel=map[id].Finished(style);
            if(priorFront.HasValue)parcel.keepFront=priorFront.Value;
            map[id]=parcel;
            Tiles[id].style=style;Tiles[id].keepFront=parcel.keepFront;Past.Note(Tiles,id,State.Day);
        }
        public void Step(){if(State.Insolvent)return;EndEventDay();BreakGround();Evaluate(true);}

        // Only the passive city view queues work across a render. Inspection,
        // edits, tests and multi-day jumps still publish synchronously.
        internal void QueueDay(Passengers passengers=null,int routes=0,Action street=null)
        {
            if(dayQueued) throw new InvalidOperationException("Day already queued");
            EndEventDay();BreakGround();
            queuedPassengers=passengers;queuedRoutes=routes;
            prepareStreet=street;
            if(StreamHousing)QueueStreamedDay();
            else StartCensus(null);
        }

        void QueueStreamedDay(){
            SettleFire();OpenMarket();
            dayQueued=true;
            if((State.Day+1)%ReviewEvery==0)weeklyReview=WeeklyReview(true);
            StartMoves(false);
        }

        void StartMoves(bool join){
            if(weeklyReview!=null){
                while(weeklyReview.MoveNext())if(!join)return;
                weeklyReview.Dispose();weeklyReview=null;
                MidnightProbe.Mark("review");
            }
            // Moves read the new pay grades. No housing worker may touch
            // residents while the weekly promotion scan still owns them.
            moves=Task.Run(()=>Homes.MoveWeek(State.Day+1));
        }

        // Fire damage updates the native map in place. No parcel was edited,
        // so the established frontages, site scores and route topology stand.
        // Recompute the same-day census without settling another day's bills.
        internal void QueueIncident(Passengers passengers,int routes,Action street){
            if(dayQueued)throw new InvalidOperationException("Refresh already queued");
            queuedPassengers=passengers;queuedRoutes=routes;prepareStreet=street;
            Evaluate(false,true);
            JobHandle.ScheduleBatchedJobs();
        }

        void StartCensus(bool? moved){
            Evaluate(true,true,moved);
            if(parcelPhase)JobHandle.ScheduleBatchedJobs();
            else QueueBookings(queuedPassengers,queuedRoutes);
        }

        void FinishMoves(){
            bool moved=moves.GetAwaiter().GetResult();
            moves=null;
            PublishHomes();
            dayQueued=false;
            StartCensus(moved);
        }

        // Growth determines the number of resident slots. Only resize the
        // ECS pool after that census completes, between rendered frames.
        void StartRoutines(){
            queuedDay.Ledger.Complete();MidnightProbe.Mark("census");
            RememberCensus();
            queuedDay=LiveDay(queuedDay.Day,queuedDay.Advanced,false);
            parcelPhase=false;
            StreamedCensuses++;
            QueueBookings(queuedPassengers,queuedRoutes);MidnightProbe.Mark("schedule");
            queuedPassengers=null;
        }

        internal bool PollDay(){
            if(!dayQueued||publicationPass!=null)return true;
            if(weeklyReview!=null){
                if(weeklyReview.Current.IsCompleted)StartMoves(false);
                return false;
            }
            if(moves!=null){
                if(!moves.IsCompleted)return false;
                FinishMoves();
                return false;
            }
            if(accounts!=null)return accounts.IsCompleted;
            if(!queuedDay.Ledger.IsCompleted)return false;
            if(parcelPhase){StartRoutines();return false;}
            if(!StreamHousing)return true;
            // No job holds the ledger now. Keep the display lists alive
            // through monthly rent, deeds and the next day's street index.
            if(publishedTiles<0){
                FinishPopulation(queuedDay);MidnightProbe.Mark("simulationWait");
                publishedTiles=0;
            }
            // A cold map can fault in tens of MiB. The replay uses cached
            // meshes until publication, so spread the copy over frames.
            long until=System.Diagnostics.Stopwatch.GetTimestamp()+System.Diagnostics.Stopwatch.Frequency/250;
            while(publishedTiles<map.Length){
                // Check the deadline every few hundred KiB even on a
                // cold map. A single 8192-lot copy could fault for a frame.
                int batch=math.min(1024,map.Length-publishedTiles);
                NativeArray<Tile>.Copy(map,publishedTiles,Tiles,publishedTiles,batch);
                publishedTiles+=batch;
                if(publishedTiles<map.Length&&System.Diagnostics.Stopwatch.GetTimestamp()>=until)return false;
            }
            BeginPublication(queuedDay.Day,queuedDay.Advanced);
            publishedTiles=-1;
            accounts=Task.Run(()=>{
                long start=System.Diagnostics.Stopwatch.GetTimestamp();
                Book.Daily(queuedDay.Day,queuedDay.Advanced,true);
                long settled=System.Diagnostics.Stopwatch.GetTimestamp();
                prepareStreet?.Invoke();
                accountsTicks=settled-start;
                visitTicks=System.Diagnostics.Stopwatch.GetTimestamp()-settled;
            });
            return false;
        }

        void QueueBookings(Passengers passengers,int routes){
            if(passengers!=null)
                queuedDay.Ledger=passengers.SchedulePlan(routes,queuedDay.Population,residents,pendingAssignments,
                    map,sites,size,queuedDay.Ledger);
            JobHandle.ScheduleBatchedJobs();
        }

        // Passive replay can yield between publication steps. A synchronous
        // join (input, save or shutdown) drains the same iterator exactly once.
        System.Collections.Generic.IEnumerator<int> publicationPass;
        System.Collections.Generic.IEnumerator<int> PublishSlices(int day,bool advance){
            PublishHomes();
            dayQueued=false;
            Book.PublishDaily(day,advance);MidnightProbe.Mark("books");
            dayQueued=true;
            yield return 0;

            dayQueued=false;
            PublishWorkforce(day,advance);MidnightProbe.Mark("workforce");
            dayQueued=true;
            yield return 0;

            // A monthly poll and closing the books can each consume a
            // frame. Keep these steps ordered even on a synchronous join.
            if(advance){
                dayQueued=false;
                CloseServiceLedger(day);
                dayQueued=true;
                yield return 0;
                dayQueued=false;
                SettleCivicDay(day);
                dayQueued=true;
                if(day%30==0)yield return 0;
            }
            dayQueued=false;
            SettleServices(day,advance);
            dayQueued=true;
            yield return 0;

            if(State.evacuees?.Length>0){
                using var lodging=LodgingPass(advance);
                while(lodging.MoveNext())yield return lodging.Current;
            }
            dayQueued=false;
            ClosePublication(day,advance);
        }

        internal bool FinishDay(bool slice=false)
        {
            if(!dayQueued)return true;
            if(weeklyReview!=null)StartMoves(true);
            if(moves!=null)FinishMoves();
            if(publicationPass!=null||accounts!=null){
                if(publicationPass==null){
                    accounts.GetAwaiter().GetResult();accounts=null;
                    MidnightProbe.Mark("accountsWait");
                    MidnightProbe.Worker(accountsTicks,visitTicks);
                    publicationPass=PublishSlices(queuedDay.Day,queuedDay.Advanced);
                }
                while(publicationPass.MoveNext())if(slice)return false;
                publicationPass.Dispose();publicationPass=null;
            }else{
                if(parcelPhase)StartRoutines();
                // Input or shutdown during the copy must not settle twice.
                if(publishedTiles<0)FinishPopulation(queuedDay);
                publishedTiles=-1;MidnightProbe.Mark("simulationWait");
                dayQueued=false;
                PublishDay(queuedDay.Day,queuedDay.Advanced);
            }
            prepareStreet=null;queuedPassengers=null;
            if(venueHandle.IsAllocated)PublishVenues();
            else ScheduleEvents(queuedDay.Advanced);
            return true;
        }

        void Evaluate(bool advance, bool background=false,bool? settled=null)
        {
            if(dayQueued) throw new InvalidOperationException("Complete the active day before editing the city");
            if (!map.IsCreated) throw new ObjectDisposedException(nameof(CitySim));
            // Reconcile moving households in the pending census. A second
            // full population pass would rebook a million schedules twice.
            if(advance&&!settled.HasValue){SettleFire();OpenMarket();ReviewFirms();}
            bool moved=settled??(advance&&Homes.MoveWeek(State.Day+1));MidnightProbe.Mark("moves");
            // Moves change trip origins before the network job, even when
            // the previous census was clean (especially on the first day after load).
            if(moved)counts[3]=1;
            State.Tax = math.clamp(State.Tax, 0, 20);
            int day = State.Day + (advance ? 1 : 0);
            if (!advance && !background)
            {
                // An emptied lot, a replacement road or a parcel child will
                // disappear from the building list when the network rebuilds.
                // Retire its ledger while we still have the old addresses.
                for(int j=0;j<counts[4];j++){
                    int lot=buildings[j];
                    ref var t=ref Tiles[lot];
                    if(t.kind==Kind.Empty||t.kind==Kind.Road||t.lotParent!=0)Clear(lot,day);
                    t.brand=reports.TryGetValue(lot,out var firm)&&!firm.Cleared?firm.Brand:0;
                }
                // Derived once per city edit so Burst jobs and inspector quotes share the limit.
                for(int i=0;i<Tiles.Length;i++)if(Catalog.StaffLimited(Tiles[i]))
                    Tiles[i].departmentCut=State.DepartmentCut(Tiles[i].kind);
                map.CopyFrom(Tiles);
                stopOrder.CopyFrom(StopOrder);
                if (MetroAccess != null) metroAccess.CopyFrom(MetroAccess);
                metroHeadways.CopyFrom(MetroHeadways);
            }

            if(mobility!=null){
                mobility.Prepare(day);
                for(int i=0;i<MetroHeadways.Length;i++)
                    metroHeadways[i]=mobility.Headway(i,MetroNetwork.Name(i),MetroHeadways[i]);
            }
            long policy = (State.Filters ? 1 : 0) | (State.Outreach ? 2 : 0) | (State.TransitPass ? 4 : 0);
            var rates=State.Rates;
            for(int i=0;i<9;i++)policy=policy*41+rates[i];
            policy=policy*31+Mark(day);
            bool stable = advance && !moved && stableParcels && policy == censusPolicy && day%30!=1 && (markets.Length>0 || ledgerCount==0);
            if (stable) stats[0] = standingCensus;
            else
            {
                var census=EvaluateParcels(day, advance, moved,background);
                censusPolicy=policy;
                if(background){
                    queuedDay=new PopulationWork{Ledger=census,Day=day,Advanced=advance};
                    parcelPhase=dayQueued=true;
                    return;
                }
                census.Complete();
                RememberCensus();
            }
            var work=LiveDay(day, advance, stable);
            if(background){
                queuedDay=work;
                dayQueued=true;
                return;
            }
            FinishPopulation(work);MidnightProbe.Mark("population");
            PublishDay(day, advance);
            ScheduleEvents(advance);
        }

        void RememberCensus(){
            standingCensus=stats[0];
            stableParcels=State.ImportedGrid && counts[8]==1 && counts[3]==0 &&
                (counts[6]&NetworkJob.RotatingOutages)==0 && standingCensus.Unserved==0;
        }

        JobHandle EvaluateParcels(int day, bool advance, bool moved,bool background)
        {
            var groups=PlanGroups(day,advance);
            var network = new NetworkJob
            {
                Day=day,Markets=markets,UtilityTunnels=UtilityTunnels,
                Map = map, Sites = sites, Networks = networks, Queue = queue, Size = size, Advance = advance, Rates = State.Rates,
                Active = active, ActivePrefix = prefix, Counters = counts, Stops = stops, Route = route,
                Roads = roads, Buildings = buildings, Districts = districts,
                Supply = State.InheritedWater, Generation = State.InheritedPower,
                TransitPass = State.TransitPass, Filters = State.Filters, Outreach = State.Outreach
            }.Schedule(groups);
            // Edits and loads rebuild frontage. Reuse the result on daily
            // ticks and solve the pedestrian route only for changed designs.
            if(!advance && !background && size==Grid.N){
                network.Complete();
                for(int j=0;j<counts[4];j++){
                    int id=buildings[j];
                    var t=map[id];
                    if(Grid.Zoned(t.kind)){
                        t.protectedSite=Bay.Protected(id)||Architecture.RegionalHome(t,Bay.World);
                        map[id]=t;
                    }
                    if(!t.wings.Custom || !t.wings.site.Active){
                        if(t.siteScore.Rated){t.siteScore=default;map[id]=t;}
                        continue;
                    }
                    int front=sites[id].Front,yaw=HarborView.SiteFacing(Tiles,id,t);
                    CurveParcel parcel=null;
                    if(t.parcel.Active)ParcelBook.For(Tiles).sites.TryGetValue(id,out parcel);
                    int key=HashCode.Combine(id,t.wings.Key,front,yaw,t.SiteWidth(yaw),t.SiteDepth(yaw),parcel)|1;
                    if(t.siteScore.key==key)continue;
                    var lot=new ParkingLot(id,t,front,yaw,parcel,entranceOnly:true);
                    t.siteScore=new SiteScore(lot,parcel,key);
                    map[id]=t;
                }
            }
            network=PlanGrowth(network,advance,background);
            land.Clear();
            var growth = new DevelopmentJob
            {
                Parcels = world.EntityManager.GetComponentTypeHandle<Parcel>(false),
                ZoneOf = zoneOf, Shares = shares.AsDeferredJobArray(), Economies = economies.AsDeferredJobArray(),
                Map = map, Sites = sites, Networks = networks, Day = day, Advance = advance, Moved = moved, Rates = State.Rates,
                Unrest = unrest, Stress = stress, Active = active, ActivePrefix = prefix, Counters = counts, Land = land.AsParallelWriter()
            }.ScheduleParallel(parcels, network);
            if(advance)growth=Upgrade(day,growth);
            return new CensusJob
            {
                Map = map, Networks = networks, Results = stats, Rates = State.Rates, Markets=markets,
                Buildings = buildings, Districts = districts, Counters = counts, Sites = sites,
                Supply = State.InheritedWater, Generation = State.InheritedPower,
                TransitPass = State.TransitPass, Filters = State.Filters, Outreach = State.Outreach
            }.Schedule(growth);
        }

        void PublishDay(int day, bool advance)
        {

            BeginPublication(day,advance);
            Book.Daily(day,advance);MidnightProbe.Mark("book");
            PublishWorkforce(day,advance);
            if(advance){CloseServiceLedger(day);SettleCivicDay(day);}
            SettleServices(day,advance);
            CheckLodging(advance);
            ClosePublication(day,advance);
        }

        void BeginPublication(int day,bool advance){
            // Sparse towns generally change only hundreds of tiles. Only a
            // refresh or a dense city justifies copying the entire managed snapshot.
            int used = counts[0];
            if (advance && used < map.Length / 16)
            {
                for (int k = 0; k < used; k++)
                {
                    int i = active[k];
                    Tiles[i] = map[i];
                }
                foreach(int i in land)Tiles[i]=map[i];
            }
            else if(publishedTiles!=map.Length)map.CopyTo(Tiles);
            if(advance)PreviousDemand=operating.Demand;
            else if(Revision==0)PreviousDemand=stats[0].Demand;
            operating = stats[0];
            Region?.Publish(ref operating,day,advance);
            MidnightProbe.Mark("copy");
        }

        void PublishWorkforce(int day,bool advance){
            operating.AverageCommute=operating.CommuteMinutes/Math.Max(1,operating.Students+operating.Employed);
            operating.Scores=CityScores.Measure(operating,Market);
            // Apply a modest productivity adjustment to annual output only, once per snapshot.
            operating.Gdp=operating.Gdp*(450+operating.Scores.Productivity)/500;
            PublishCare(day,advance);
            State.RecordReview(advance,counts[10]!=0);
            counts[10]=0;
            if(!advance)PublishFirms(day);
            if (advance)
            {
                State.Day = day;
                PublishFirms(day);NotePatrons(day);
            }
        }

        void CloseServiceLedger(int day){
            CloseServices(day);
            int priorEvents=State.compact.disasters;
            State.compact.Close(State,operating);
            if(State.compact.disasters>priorEvents)OpenClimateShelters();
            MidnightProbe.Mark("continuity");
        }

        void SettleCivicDay(int day){
            CivicDay();
            SettleBlocks(day);
            SettleTreasury(day,operating);
            MidnightProbe.Mark("civic");
        }

        void SettleServices(int day,bool advance){
            ReadSchool();
            if(advance){
                CharterDay();
                if(!State.schoolTrial.study.recorded)MeasureTrial(ref State.schoolTrial);
                MeasureTrial(ref State.clinicTrial);
                AccrueDepartment();
                if (day % 30 == 0)
                {
                    // Copy on append so an in-flight autosave keeps its own immutable series.
                    var previous=State.ScoreHistory;
                    int keep=Math.Min(239,previous?.Length??0);
                    var series=new CityScores[keep+1];
                    if(keep>0)Array.Copy(previous,previous.Length-keep,series,0,keep);
                    series[keep]=operating.Scores;
                    State.ScoreHistory=series;
                    State.PopulationChange = operating.Population - State.MonthStartPopulation;
                    State.MonthStartPopulation = operating.Population;
                }
            }
            operating.PopulationChange = State.PopulationChange;
            MidnightProbe.Mark("services");
        }

        void ClosePublication(int day,bool advance){
            MidnightProbe.Mark("lodging");
            if(!advance&&State.civic.fireDay>0)CountLosses(ref State.civic);
            PublishCleaning(day,advance);MidnightProbe.Mark("close");
            if(advance)ParisRepairDay();
            RecordMap(advance);MidnightProbe.Mark("history");
            Revision++;
        }

        public static int Price(Kind kind)
        {
            switch (kind)
            {
                case Kind.Road: return 30;
                case Kind.Homes: return 25;
                case Kind.Shops: return 40;
                case Kind.Offices: return 65;
                case Kind.Industry: return 55;
                case Kind.Park: return 450;
                case Kind.Power: return 3200;
                case Kind.Water: return 2400;
                case Kind.School: return 3800;
                case Kind.Clinic: return 4200;
                case Kind.Waste: return 2600;
                case Kind.Police: return 3800;
                case Kind.Fire: return 4400;
                default: return 0;
            }
        }

        public static int Upkeep(Kind kind)
        {
            switch (kind)
            {
                case Kind.Road: return 1;
                case Kind.Park: return 15;
                case Kind.Power: return 135;
                case Kind.Water: return 95;
                case Kind.School: return 220;
                case Kind.Clinic: return 250;
                case Kind.Waste: return 155;
                case Kind.Police: return 210;
                case Kind.Fire: return 245;
                default: return 0;
            }
        }

        public static int Capacity(Kind kind, int level)
        {
            if (level < 1) return 0;
            switch (kind)
            {
                case Kind.Homes: return level == 1 ? 10 : level == 2 ? 24 : level == 3 ? 54 : level == 4 ? 108 : 192;
                case Kind.Offices: return 12+level*12;
                case Kind.Shops: return level == 1 ? 8 : level == 2 ? 20 : level == 3 ? 44 : level == 4 ? 90 : 168;
                case Kind.Industry: return level == 1 ? 18 : level == 2 ? 32 : level == 3 ? 52 : level == 4 ? 76 : 116;
                default: return 0;
            }
        }

        public static int PowerLoad(Kind kind, int level)
        {
            if (level == 0 && Grid.Zoned(kind)) return 0;
            switch (kind)
            {
                case Kind.Homes: return 1 + Capacity(kind, level) / 8;
                case Kind.Offices:
                case Kind.Shops: return 2 + Capacity(kind, level) / 5;
                case Kind.Industry: return 5 + Capacity(kind, level) / 3;
                case Kind.Clinic: return 12;
                case Kind.Waste: return 14;
                case Kind.Police: return 9;
                case Kind.Fire: return 10;
                case Kind.School: return 8;
                default: return 0;
            }
        }

        public static int WaterLoad(Kind kind, int level)
        {
            if (level == 0 && Grid.Zoned(kind)) return 0;
            switch (kind)
            {
                case Kind.Homes: return 2 + Capacity(kind, level) / 6;
                case Kind.Offices:
                case Kind.Shops: return 2 + Capacity(kind, level) / 8;
                case Kind.Industry: return 3 + Capacity(kind, level) / 5;
                case Kind.Clinic: return 8;
                case Kind.Waste: return 6;
                case Kind.Police: return 5;
                case Kind.Fire: return 18;
                case Kind.School: return 6;
                case Kind.Park: return 2;
                default: return 0;
            }
        }
    }
}
