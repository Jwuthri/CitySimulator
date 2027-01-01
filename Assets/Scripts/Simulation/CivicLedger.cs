using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    public partial struct CityStats
    {
        internal static long Assessment(Tile t)=>Grid.Zoned(t.kind)&&!t.mapped&&t.level>0&&t.build==0
            ? (long)math.max(0,t.value)*(t.parcel.Active?t.parcel.area:t.Area*Grid.Size*Grid.Size):0L;
        internal static int Levy(long basis,int rate)=>(int)math.min(1000000000L,basis*math.clamp(rate,0,20)/12000L);
        internal int seekingToday,nearRetail,repairedAddress,damagedBuildings,damagedSpace,worstFire;
    }

    // Per-address totals. Keep the four commute/job combinations separate
    // because the ballot clamps each individual score before summation.
    internal struct HomeRoll
    {
        public int low,middle,high,happiness,listeners;
        public int employed,seeking,longTrip,both;
        public int Count=>low+middle+high;
        public int Vote(int local)=>(Count-seeking-longTrip-both)*math.clamp(local,0,100)
            +seeking*math.clamp(local-18,0,100)+longTrip*math.clamp(local-6,0,100)
            +both*math.clamp(local-24,0,100);
    }

    // Routines and transfers are final before social and finance processing.
    // Accumulate their totals concurrently with those readers. Boardings reuse
    // the parcel queue after hiring. Bus stops are always indexed by road tile.
    [BurstCompile(CompileSynchronously = true)]
    internal struct TravelSummaryJob : IJob
    {
        [ReadOnly] public NativeArray<Citizen> People;
        [ReadOnly] public NativeArray<int> Roads, Counters, StopOrder;
        [ReadOnly] public NativeArray<RailStop> Stations;
        public NativeArray<int> Boardings, BusTrips, MetroCounts, RailFlows, Fares, Riders;
        public int Tariffs;
        public NativeArray<CityStats> Results;
        public bool TransitPass;

        public void Execute()
        {
            var stats = Results[0];
            for (int i = 0; i < Counters[1]; i++) Boardings[Roads[i]] = 0;
            for (int i = 0; i < BusTrips.Length; i++) BusTrips[i] = 0;
            for (int i = 0; i < MetroCounts.Length; i++) MetroCounts[i] = 0;
            for (int i = 0; i < RailFlows.Length; i++) RailFlows[i] = 0;
            for (int i = 0; i < Fares.Length; i++) Fares[i] = 0;
            // Gather in census order. Include stale bookings for cleanup
            // even if a resident changed mode and no longer needs a seat.
            int riderCount = 0;
            for (int i = 0; i < stats.Population; i++)
            {
                var c = People[i];
                if (c.UsesTransit || c.Booking != 0) Riders[++riderCount] = i;
                if (c.Age < 18) stats.Children++;
                else if (c.Age < 65) stats.Adults++;
                else stats.Seniors++;
                if (c.HasJob) stats.Employed++;
                if (c.School >= 0) stats.Students++;
                if (c.Age>=6 && c.Age<18) stats.SchoolAge++;
                stats.MeanHealth+=c.Health;
                if (c.Work >= 0 || c.School >= 0) stats.CommuteMinutes += c.Commute;
                if (c.Travel == TravelMode.Car) stats.Drivers++;
                else if(c.Travel==TravelMode.Taxi)stats.TaxiRiders++;
                else if(c.Travel==TravelMode.Bicycle)stats.Cyclists++;
                else if (c.UsesTransit)
                {
                    stats.TransitRiders++;
                    CountRide(Passengers.Service(c), c.Board, c.Alight, c.RailFrom, c.RailTo, ref stats);
                    if (c.Transfer)
                    {
                        stats.TransferRiders++;
                        CountRide(c.SecondService, c.SecondBoard, c.SecondAlight, c.SecondFrom, c.SecondTo, ref stats);
                        if (c.Onward != 0)
                        {
                            stats.MultiTransferRiders++;
                            CountRide(c.ThirdService, c.ThirdBoard, c.ThirdAlight, c.ThirdFrom, c.ThirdTo, ref stats);
                        }
                    }
                    if (!TransitPass) {
                        int charged=c.PayingService(Tariffs);
                        if(TicketPrice.For(charged,Tariffs)>0)Fares[charged]++;
                    }
                }
                else if (c.Travel == TravelMode.Walk) stats.Walkers++;
            }
            Riders[0] = riderCount;
            Results[0] = stats;
        }

        void CountRide(int service, int board, int alight, int from, int to, ref CityStats stats)
        {
            if (service < Passengers.M)
            {
                stats.BusRiders++;
                Ride(service, board, alight);
            }
            else if (service < Passengers.S)
            {
                stats.LocalMetroRiders++;
                MetroCounts[service - Passengers.M]++;
            }
            else
            {
                if (service < Passengers.R) stats.AtlasMetroRiders++;
                else stats.TrainRiders++;
                int line = service - Passengers.S;
                int n = Stations[line * 16].Count;
                RailFlows[line]++;
                RailFlows[8 + line * 256 + from * n + to]++;
                RailFlows[8 + line * 256 + to * n + from]++;
            }
        }

        void Ride(int line, int board, int alight)
        {
            int from = StopOrder[line * Boardings.Length + board];
            int to = StopOrder[line * Boardings.Length + alight];
            if ((uint)from >= 24 || (uint)to >= 24) return;
            BusTrips[(line * 24 + from) * 24 + to]++;
            BusTrips[(line * 24 + to) * 24 + from]++;
            Boardings[board]++;
            if (board != alight) Boardings[alight]++;
        }
    }

    [BurstCompile(CompileSynchronously = true)]
    internal struct LedgerJob : IJob
    {
        public NativeArray<Tile> Map;
        public NativeArray<Site> Sites;
        [ReadOnly] public NativeArray<int> Buildings, Roads, Counters, Boardings;
        [ReadOnly] public NativeArray<int> CarCounts, Fares;
        public NativeArray<CityStats> Results;
        [ReadOnly] public NativeArray<HomeRoll> Rolls;
        [ReadOnly] public NativeArray<DailyStaff> Staff;
        public TaxBands Rates;
        public int Day, Batches, BusCost, RailCost, MetroCost, LandRate,Tariffs;
        public bool TransitPass;

        public void Execute()
        {
            var stats = Results[0];
            TaxBands basis=default;
            long monthlyOutput=0;
            int peakLoss=0;
            stats.wasteDemand=stats.wasteCapacity=0;
            stats.seekingToday=stats.Listeners=stats.nearRetail=stats.repairedAddress=stats.damagedBuildings=stats.damagedSpace=stats.worstFire=0;
            for (int j = 0; j < Counters[4]; j++)
            {
                int address = Buildings[j];
                Tile t = Map[address];
                // Avoid a second main-thread construction survey to check waste limits.
                if(t.kind==Kind.Waste)stats.wasteCapacity+=Catalog.ReadyCapacity(t);
                if(Grid.Zoned(t.kind))stats.wasteDemand+=Catalog.ServiceDemand(t,Kind.Waste);
                // Fold charter and damage totals into the existing address walk.
                if(t.condition.damage>0){
                    stats.damagedBuildings++;stats.damagedSpace+=t.condition.unsafeSpace;
                    int score=t.condition.damage+(t.condition.daysLeft==0?100:0);
                    if(score>peakLoss){peakLoss=score;stats.worstFire=address+1;}
                }
                if(t.build==0&&t.level>0){
                    if(t.condition.repaired)stats.repairedAddress=address+1;
                    if(t.kind==Kind.Homes&&t.people>0&&t.power&&t.water&&t.connected&&Sites[address].Retail>0)
                        stats.nearRetail+=t.people;
                }
                var staff=Staff[j];
                stats.seekingToday+=staff.SeekingWork;
                monthlyOutput+=staff.Payroll+30*staff.OperatingProfit;
                if(!t.mapped && Catalog.StaffLimited(t)){
                    int cost=Catalog.Upkeep(t);
                    stats.Expenses+=cost;stats.bills.Add(t.kind,cost);
                }
                if (!Grid.Zoned(t.kind)) continue;
                // A floor-independent site assessment. Irregular parcels carry surveyed square metres.
                stats.LandAssessment+=CityStats.Assessment(t);
                int yieldPerPerson=Catalog.TaxYield(t);
                if (t.kind != Kind.Homes){
                    basis.AddBusiness(t,t.people*yieldPerPerson);
                    continue;
                }
                if (Catalog.Mixed(t)) basis.AddBusiness(t,t.jobs*Catalog.ShopTaxYield(t));
                if (t.people == 0) continue;
                var roll=Rolls[j];
                basis.Low+=roll.low*yieldPerPerson;
                basis.Middle+=roll.middle*yieldPerPerson;
                basis.High+=roll.high*yieldPerPerson;
                stats.Happiness += roll.happiness;
                stats.Listeners+=roll.listeners;
                t.mood = roll.happiness / t.people;
                Map[address] = t;
            }

            for (int j = 0; j < Counters[1]; j++)
            {
                int i = Roads[j];
                Tile road = Map[i];
                road.riders = Boardings[i];
                Site s = Sites[i];
                // Actual car itineraries plus local freight, deliveries and other trips.
                int commuteLegs = 0;
                for (int batch = 0; batch < Batches; batch++)
                    commuteLegs += CarCounts[batch * Counters[1] + j];
                int trips = s.Trips / 4 + (commuteLegs + 1) / 2;
                if (TransitPass) trips = trips * 3 / 5;
                if(road.design==Catalog.Pedestrian)trips=0;
                int peak = s.Queues.Publish(trips);
                s.Queues.CrashStart = RoadQueues.Accident(i,Day,peak);
                Sites[i] = s;
                // Retain a daily figure for statistics and persistent overlays.
                road.traffic = (2 * (100 * trips / (110 + trips)) + peak + 1) / 3;
                stats.Traffic += road.traffic;
                Map[i] = road;
            }
            stats.Traffic /= math.max(1, Counters[1]);
            stats.MeanHealth /= math.max(1, stats.Population);
            stats.Happiness /= math.max(1, stats.Population);
            // A through ticket pays the highest fare once. The first line
            // keeps the payment for an equal-price change.
            for (int line = 0; line < Fares.Length; line++)
            {
                if (line < Passengers.M) stats.BusRevenue += TicketPrice.For(line,Tariffs)*Fares[line];
                else if (line < Passengers.S) stats.MetroRevenue += 2 * Fares[line];
                else stats.RailRevenue += (line < Passengers.R ? 2 : 4) * Fares[line];
            }
            stats.BusExpense = math.max(0, BusCost);
            stats.MetroRiders = stats.LocalMetroRiders + stats.AtlasMetroRiders;
            stats.MetroExpense = math.max(0, MetroCost);
            stats.RailExpense = math.max(0, RailCost);
            // Annual income approach. Profit already excludes payroll. Household and
            // business accounts use dollars at 100 times the municipal scale.
            stats.Gdp=math.max(0L,monthlyOutput)*12/100;
            stats.Taxes=basis.Collect(Rates);
            stats.LandTax=CityStats.Levy(stats.LandAssessment,LandRate);
            stats.Income = stats.Taxes.Total + stats.LandTax + stats.BusRevenue + stats.MetroRevenue + stats.RailRevenue;
            stats.Expenses += stats.BusExpense + stats.MetroExpense + stats.RailExpense;
            stats.Net = stats.Income - stats.Expenses;
            Results[0] = stats;
        }

    }

    [BurstCompile(CompileSynchronously = true)]
    internal struct RoadFlowJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<Site> Sites;
        [ReadOnly] public NativeArray<Citizen> People;
        [ReadOnly] public NativeArray<ushort> Route;
        // Each batch owns one dense row indexed by road rank. This avoids
        // both atomic increments at junctions and writes to the shared Sites.
        [NativeDisableParallelForRestriction] public NativeArray<int> CarCounts;
        public int RoadCount, Population, Size, Batches;

        public void Execute(int batch)
        {
            int offset = batch * RoadCount;
            for (int i = 0; i < RoadCount; i++) CarCounts[offset + i] = 0;
            int start = batch * Population / Batches;
            int end = (batch + 1) * Population / Batches;
            for (int i = start; i < end; i++)
            {
                var c = People[i];
                if (!c.MotorTrip) continue;
                int at = Sites[c.Home].Front, finish = Sites[c.Daytime].Front;
                if (at < 0 || finish < 0) continue;
                // Count both directions in half-trips, keeping total demand
                // unchanged on streets where drivers retrace the same route.
                if (Sites[at].DriveGroup != 0 && Sites[at].RouteBase >= 0 && Sites[finish].RouteBase >= 0)
                {
                    Drive(at, finish, offset, 1);
                    Drive(finish, at, offset, 1);
                }
                else Drive(at, finish, offset, 2);
            }
        }

        void Drive(int at, int finish, int offset, int weight)
        {
            int row = Sites[finish].RouteBase;
            // Cached shortest paths cover the busiest districts. Very large graphs
            // fall back to endpoints and the network's multi-source background flow.
            for (int steps = 0; steps < 512; steps++)
            {
                int rank = Sites[at].Rank;
                CarCounts[offset + rank] += weight;
                if (at == finish) return;
                int direction = row < 0 ? 0 : Route[row + rank];
                if (direction == 0) at = finish;
                else
                {
                    switch (direction & 3)
                    {
                        case 0: at--; break;
                        case 1: at++; break;
                        case 2: at -= Size; break;
                        default: at += Size; break;
                    }
                }
            }
        }
    }
}
