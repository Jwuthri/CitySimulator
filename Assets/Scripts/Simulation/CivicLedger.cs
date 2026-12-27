using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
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
        [ReadOnly] public NativeArray<PropertyQuote> Properties;
        [ReadOnly] public NativeArray<int> Buildings, Roads, Counters, StopOrder;
        [ReadOnly] public NativeArray<int> CarCounts;
        public NativeArray<CityStats> Results;
        public int Batches, Tax, BusCost, RailCost, MetroCost;
        [ReadOnly] public NativeArray<RailStop> Stations;
        public NativeArray<int> RailFlows, Fares;
        public bool TransitPass;

        public void Execute()
        {
            var stats = Results[0];
            for (int i = 0; i < BusTrips.Length; i++) BusTrips[i] = 0;
            for (int i = 0; i < MetroCounts.Length; i++) MetroCounts[i] = 0;
            for (int i = 0; i < RailFlows.Length; i++) RailFlows[i] = 0;
            for (int i = 0; i < Fares.Length; i++) Fares[i] = 0;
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
                    if (c.Travel == TravelMode.Car) stats.Drivers++;
                    else if (c.Travel >= TravelMode.Bus)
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
                        if (!TransitPass) Fares[c.FareService]++;
                    }
                    else if (c.Travel == TravelMode.Walk) stats.Walkers++;
                    stress += math.max(0, 60 - c.Health) / 2 + math.max(0, 55 - c.Leisure) / 3;
                    if (c.Age >= 18 && c.Age < 65 && c.Work < 0) stress += 14;
                }
                Stress[address] = stress / math.max(1, t.people) + Properties[address].Stress / 8;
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
                int trips = s.Trips / 4;
                for (int batch = 0; batch < Batches; batch++)
                    trips += CarCounts[batch * Counters[1] + j];
                if (TransitPass) trips = trips * 3 / 5;
                int peak = s.Queues.Publish(trips);
                Sites[i] = s;
                // Retain a daily figure for statistics and persistent overlays.
                road.traffic = (2 * (100 * trips / (110 + trips)) + peak + 1) / 3;
                stats.Traffic += road.traffic;
                Map[i] = road;
            }
            stats.Traffic /= math.max(1, Counters[1]);
            stats.Happiness /= math.max(1, stats.Population);
            stats.AverageCommute /= math.max(1, stats.Students + stats.Employed);
            // A through ticket pays the highest fare once. The first line
            // keeps the payment for an equal-price change.
            for (int line = 0; line < Fares.Length; line++)
            {
                if (line < Passengers.M) stats.BusRevenue += Fares[line];
                else if (line < Passengers.S) stats.MetroRevenue += 2 * Fares[line];
                else stats.RailRevenue += (line < Passengers.R ? 2 : 4) * Fares[line];
            }
            stats.BusExpense = math.max(0, BusCost);
            stats.MetroRiders = stats.LocalMetroRiders + stats.AtlasMetroRiders;
            stats.MetroExpense = math.max(0, MetroCost);
            stats.RailExpense = math.max(0, RailCost);
            stats.Income = (int)(taxable * Tax / 100) + stats.BusRevenue + stats.MetroRevenue + stats.RailRevenue;
            stats.Expenses += stats.BusExpense + stats.MetroExpense + stats.RailExpense;
            stats.Net = stats.Income - stats.Expenses;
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
            int from = StopOrder[line * Map.Length + board];
            int to = StopOrder[line * Map.Length + alight];
            if ((uint)from >= 24 || (uint)to >= 24) return;
            BusTrips[(line * 24 + from) * 24 + to]++;
            BusTrips[(line * 24 + to) * 24 + from]++;
            Tile start = Map[board], end = Map[alight];
            start.riders++;
            end.riders++;
            Map[board] = start;
            Map[alight] = end;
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
                if (c.Travel == TravelMode.Car) Drive(c.Home, c.Daytime, offset);
            }
        }

        void Drive(int home, int goal, int offset)
        {
            int at = Sites[home].Front;
            int finish = Sites[goal].Front;
            if (at < 0 || finish < 0) return;
            int row = Sites[finish].RouteBase;
            // Cached shortest paths cover the busiest districts. Very large graphs
            // fall back to endpoints and the network's multi-source background flow.
            for (int steps = 0; steps < 512; steps++)
            {
                int rank = Sites[at].Rank;
                CarCounts[offset + rank]++;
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
