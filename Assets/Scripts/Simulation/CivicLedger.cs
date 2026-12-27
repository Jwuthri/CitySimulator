using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    [BurstCompile(CompileSynchronously = true)]
    internal struct LedgerJob : IJob
    {
        public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<Citizen> People;
        public NativeArray<Site> Sites;
        public NativeArray<int> Stress, BusTrips, MetroCounts;
        [ReadOnly] public NativeArray<int> Buildings, Roads, Counters, StopOrder;
        [ReadOnly] public NativeArray<ushort> Route;
        public NativeArray<CityStats> Results;
        public int Size, Tax, BusCost, RailCost, MetroCost;
        [ReadOnly] public NativeArray<RailStop> Stations;
        public NativeArray<int> RailFlows;
        public bool TransitPass;

        public void Execute()
        {
            var stats = Results[0];
            for (int i = 0; i < BusTrips.Length; i++) BusTrips[i] = 0;
            for (int i = 0; i < MetroCounts.Length; i++) MetroCounts[i] = 0;
            for (int i = 0; i < RailFlows.Length; i++) RailFlows[i] = 0;
            long taxable = 0;
            for (int j = 0; j < Counters[4]; j++)
            {
                int address = Buildings[j];
                Tile t = Map[address];
                if (!Grid.Zoned(t.kind)) continue;
                taxable += (long)t.people * Catalog.TaxYield(t);
                if (t.kind != Kind.Homes) continue;
                if (Catalog.Mixed(t)) taxable += (long)t.jobs * Catalog.ShopTaxYield(t);
                int start = Sites[address].Start, happiness = 0, stress = 0;
                for (int slot = 0; slot < t.people; slot++)
                {
                    var c = People[start + slot];
                    happiness += c.Happiness;
                    if (c.Age < 18) stats.Children++;
                    else if (c.Age < 65) stats.Adults++;
                    else stats.Seniors++;
                    if (c.Work >= 0) stats.Employed++;
                    if (c.School >= 0) stats.Students++;
                    if (c.Work >= 0 || c.School >= 0) stats.AverageCommute += c.Commute;
                    if (c.Travel == TravelMode.Car)
                    {
                        stats.Drivers++;
                        Drive(c.Home, c.Work >= 0 ? c.Work : c.School);
                    }
                    else if (c.Travel == TravelMode.Bus)
                    {
                        stats.BusRiders++;
                        Ride(c);
                    }
                    else if (c.Travel == TravelMode.Metro && !c.AtlasRail)
                    {
                        stats.LocalMetroRiders++;
                        MetroCounts[c.Line - 1]++;
                    }
                    else if (c.Travel == TravelMode.Metro || c.Travel == TravelMode.Train)
                    {
                        bool metro = c.Travel == TravelMode.Metro;
                        if (metro) stats.AtlasMetroRiders++;
                        else stats.TrainRiders++;
                        int line = (metro ? 0 : 4) + c.Line - 1;
                        int n = Stations[line * 16].Count;
                        RailFlows[line]++;
                        RailFlows[8 + line * 256 + c.RailFrom * n + c.RailTo]++;
                        RailFlows[8 + line * 256 + c.RailTo * n + c.RailFrom]++;
                    }
                    else if (c.Travel == TravelMode.Walk) stats.Walkers++;
                    stress += math.max(0, 60 - c.Health) / 2 + math.max(0, 55 - c.Leisure) / 3;
                    if (c.Age >= 18 && c.Age < 65 && c.Work < 0) stress += 14;
                }
                Stress[address] = stress / math.max(1, t.people);
                stats.Happiness += happiness;
                if (t.people == 0) continue;
                t.mood = happiness / t.people;
                Map[address] = t;
            }

            for (int j = 0; j < Counters[1]; j++)
            {
                int i = Roads[j];
                Tile road = Map[i];
                Site s = Sites[i];
                // Actual car itineraries plus local freight, deliveries and other trips.
                int trips = s.Cars + s.Trips / 4;
                if (s.Cars != 0) { s.Cars = 0; Sites[i] = s; }
                if (TransitPass) trips = trips * 3 / 5;
                road.traffic = 100 * trips / (110 + trips);
                stats.Traffic += road.traffic;
                Map[i] = road;
            }
            stats.Traffic /= math.max(1, Counters[1]);
            stats.Happiness /= math.max(1, stats.Population);
            stats.AverageCommute /= math.max(1, stats.Students + stats.Employed);
            stats.BusRevenue = TransitPass ? 0 : stats.BusRiders;
            stats.BusExpense = math.max(0, BusCost);
            stats.MetroRiders = stats.LocalMetroRiders + stats.AtlasMetroRiders;
            stats.MetroExpense = math.max(0, MetroCost);
            stats.MetroRevenue = TransitPass ? 0 : stats.LocalMetroRiders * 2;
            stats.RailExpense = math.max(0, RailCost);
            stats.RailRevenue = TransitPass ? 0 : 2 * stats.AtlasMetroRiders + 4 * stats.TrainRiders;
            stats.Income = (int)(taxable * Tax / 100) + stats.BusRevenue + stats.MetroRevenue + stats.RailRevenue;
            stats.Expenses += stats.BusExpense + stats.MetroExpense + stats.RailExpense;
            stats.Net = stats.Income - stats.Expenses;
            Results[0] = stats;
        }

        void Ride(Citizen c)
        {
            int line = c.Line - 1;
            int from = StopOrder[line * Map.Length + c.Board];
            int to = StopOrder[line * Map.Length + c.Alight];
            if ((uint)from >= 24 || (uint)to >= 24) return;
            BusTrips[(line * 24 + from) * 24 + to]++;
            BusTrips[(line * 24 + to) * 24 + from]++;
            Tile start = Map[c.Board], end = Map[c.Alight];
            start.riders++;
            end.riders++;
            Map[c.Board] = start;
            Map[c.Alight] = end;
        }

        void Drive(int home, int goal)
        {
            int at = Sites[home].Front;
            int finish = Sites[goal].Front;
            if (at < 0 || finish < 0) return;
            int row = Sites[finish].RouteBase;
            // Cached shortest paths cover the busiest districts. Very large graphs
            // fall back to endpoints and the network's multi-source background flow.
            for (int steps = 0; steps < 512; steps++)
            {
                Site road = Sites[at];
                road.Cars++;
                Sites[at] = road;
                if (at == finish) return;
                int direction = row < 0 ? 0 : Route[row + road.Rank];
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
