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
    }

    [BurstCompile(CompileSynchronously = true)]
    internal struct EmploymentJob : IJob
    {
        [ReadOnly] public NativeArray<Citizen> Old;
        public NativeArray<Citizen> Plans;
        public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<Site> Sites;
        [ReadOnly] public NativeArray<ushort> Route;
        public NativeArray<Network> Networks;
        public NativeArray<int> Employers, Counters;
        [ReadOnly] public NativeArray<int> Buildings;
        public int OldCount, Day, Size;
        [ReadOnly] public NativeArray<int> Roads;
        public bool Stable;

        public void Execute()
        {
            int previous = 0, count = 0, next = Counters[2];
            if (Stable)
            {
                // The municipal district is the sole employer pool on these days.
                var municipal = Networks[Map.Length + 1];
                municipal.EmployerCount = 0;
                Networks[Map.Length + 1] = municipal;
                for (int j = 0; j < Counters[1]; j++)
                {
                    int address = Roads[j];
                    if (Map[address].riders == 0) continue;
                    Tile road = Map[address];
                    road.riders = 0;
                    Map[address] = road;
                }
                for (int j = 0; j < Counters[4]; j++)
                {
                    int address = Buildings[j];
                    Tile lot = Map[address];
                    if (!Grid.Zoned(lot.kind)) continue;
                    lot.age++;
                    Map[address] = lot;
                }
            }
            // Both snapshots are sorted by address. A linear merge retains individual
            // histories and job slots as families grow or leave a neighborhood.
            for (int j = 0; j < Counters[4]; j++)
            {
                int home = Buildings[j];
                var building = Map[home];
                if (building.kind != Kind.Homes || building.people == 0) continue;
                while (previous < OldCount && Old[previous].Home < home) previous++;
                for (int slot = 0; slot < building.people; slot++)
                {
                    Citizen c;
                    if (previous < OldCount && Old[previous].Home == home)
                    {
                        c = Old[previous++];
                        c.Age = math.max(0, Day - c.BirthDay) / 360;
                        if (c.Age >= 81 + math.hash(new uint2((uint)c.Id, 71)) % 17)
                            c = Newcomer(next++, home, true);
                    }
                    else c = Newcomer(next++, home, false);
                    if (Stable)
                    {
                        if (c.Work >= 0 && c.Age >= 65)
                        {
                            Tile oldJob = Map[c.Work];
                            if (Catalog.Mixed(oldJob)) oldJob.jobs--;
                            else oldJob.people--;
                            Map[c.Work] = oldJob;
                            c.Work = -1;
                        }
                    }
                    else if (c.Work < 0 || c.Age < 18 || c.Age >= 65 || !Hire(c.Work, building.group)) c.Work = -1;
                    Plans[count++] = c;
                }
            }
            Counters[2] = next;

            for (int j = 0; j < Counters[4]; j++)
            {
                int i = Buildings[j];
                Tile t = Map[i];
                if (!Available(t)) continue;
                var net = Networks[t.group];
                Employers[net.EmployerStart + net.EmployerCount++] = i;
                Networks[t.group] = net;
            }

            // Each applicant samples local vacancies and favors shorter commutes.
            // Swap removal keeps selection constant time as the labor market fills.
            for (int i = 0; i < count; i++)
            {
                var c = Plans[i];
                if (c.Work >= 0 || c.Age < 18 || c.Age >= 65) continue;
                int group = Map[c.Home].group;
                var net = Networks[group];
                if (net.EmployerCount == 0) continue;
                int best = -1, shortest = int.MaxValue;
                for (int k = 0; k < math.min(group == Map.Length + 1 ? 8 : 4, net.EmployerCount); k++)
                {
                    uint draw = math.hash(new uint2((uint)c.Id, (uint)k + 113u));
                    int selection = net.EmployerStart + (int)(draw % net.EmployerCount);
                    int distance = Journey.Distance(c.Home, Employers[selection], Size, Sites, Route) + (int)(draw >> 29);
                    if (distance >= shortest) continue;
                    best = selection;
                    shortest = distance;
                }
                int work = Employers[best];
                if (!Hire(work, group)) continue;
                c.Work = work;
                Plans[i] = c;
                if (!Available(Map[work]))
                {
                    Employers[best] = Employers[net.EmployerStart + --net.EmployerCount];
                    Networks[group] = net;
                }
            }
        }

        static bool Available(Tile t) => (t.kind == Kind.Shops || t.kind == Kind.Industry || Catalog.Mixed(t))
            && t.power && t.water && t.build == 0 && t.group != 0 && Catalog.FilledJobs(t) < Catalog.JobCapacity(t);

        bool Hire(int work, int group)
        {
            if ((uint)work >= (uint)Map.Length) return false;
            var t = Map[work];
            if (t.group != group || !Available(t)) return false;
            if (Catalog.Mixed(t)) t.jobs++;
            else t.people++;
            Map[work] = t;
            return true;
        }

        Citizen Newcomer(int id, int home, bool born)
        {
            uint seed = math.hash(new uint2((uint)id, 5423u));
            int ageDays = born ? 0 : (int)(seed % (78 * 360));
            return new Citizen
            {
                Id = id, Home = home, Work = -1, School = -1, Park = -1,
                BirthDay = Day - ageDays, Age = ageDays / 360,
                Health = 70 + (int)((seed >> 16) % 20), Leisure = 56 + (int)((seed >> 21) % 30)
            };
        }
    }

    [BurstCompile(CompileSynchronously = true)]
    internal struct RoutineJob : IJobChunk
    {
        public ComponentTypeHandle<Resident> Residents;
        [ReadOnly] public NativeArray<Citizen> Plans;
        [ReadOnly] public NativeArray<Site> Sites;
        [ReadOnly] public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<int> Stops, Metro, MetroHeadways;
        [ReadOnly] public NativeArray<ulong> RailAccess;
        [ReadOnly] public NativeArray<RailStop> Stations;
        public bool RailEnabled, Stable;
        [ReadOnly] public NativeArray<ushort> Route;
        [NativeDisableParallelForRestriction] public NativeArray<Citizen> Output;
        public int Day, Size, Population;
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
                // Address order can shift after migration. Preserve ECS state in-place
                // for unchanged residents, and carry it with the record on migration.
                // On a fixed municipal grid keep unchanged itineraries. Birthdays,
                // graduations, vacancies, and retirement still update every day.
                bool unchanged = Stable && resident.Person.Id == incoming.Id &&
                    resident.Person.Work == incoming.Work && resident.Person.Age == incoming.Age;
                if (resident.Person.Id != incoming.Id) resident.Person = incoming;
                resident.Person.Work = incoming.Work;
                resident.Person.Age = incoming.Age;
                if (unchanged) UpdateNeeds(ref resident.Person);
                else PlanDay(ref resident.Person);
                residents[i] = resident;
                Output[slot] = resident.Person;
            }
        }

        void PlanDay(ref Citizen c)
        {
            uint seed = math.hash(new uint2((uint)c.Id, 293u));
            var home = Map[c.Home];
            var site = Sites[c.Home];
            c.IncomeTier = home.income > 0 ? home.income : 1 + (int)((seed >> 4) % 3);
            c.School = c.Age >= 6 && c.Age < 18 ? site.SchoolId : -1;
            c.Park = site.ParkId;
            c.Employer = c.Work < 0 ? Kind.Empty : Catalog.Mixed(Map[c.Work]) ? Kind.Shops : Map[c.Work].kind;
            c.StartMinute = c.Work >= 0 ? (c.Employer == Kind.Industry ? 390 : 480) + (int)(seed % 8) * 15 :
                            c.School >= 0 ? 485 + (int)(seed % 3) * 10 : 570 + (int)(seed % 26) * 15;
            c.EndMinute = c.StartMinute + (c.Work >= 0 ? 480 : c.School >= 0 ? 380 : 45 + (int)(seed % 75));
            c.Line = c.Board = c.Alight = -1;
            c.AtlasRail = false;
            c.RailFrom = c.RailTo = 0;
            c.Travel = TravelMode.Home;
            c.Commute = 0;
            int destination = c.Work >= 0 ? c.Work : c.School >= 0 ? c.School : c.Park;
            if (destination >= 0) Commute(ref c, destination, seed, home.traffic);

            int healthGoal = math.clamp(70 + (home.health ? 19 : 0) - home.pollution / 3 - (home.water ? 0 : 30)
                - (c.Age >= 65 ? 10 : 0) + (c.Travel == TravelMode.Walk ? 5 : 0) + (int)(seed % 9), 0, 100);
            int leisureGoal = math.clamp(60 + (home.park ? 27 : 0) - c.Commute / 2
                + (int)((seed >> 8) % 15) + (c.Work < 0 ? 6 : 0), 0, 100);
            c.HealthGoal = (byte)healthGoal;
            c.LeisureGoal = (byte)leisureGoal;
            c.LocalMood = (byte)site.BaseMood;
            c.Outlook = (sbyte)((int)((seed >> 17) % 9) - 4);
            UpdateNeeds(ref c);
        }

        void UpdateNeeds(ref Citizen c)
        {
            if (Advance)
            {
                c.Health += math.clamp(c.HealthGoal - c.Health, -2, 1);
                c.Leisure += math.clamp(c.LeisureGoal - c.Leisure, -3, 3);
            }
            c.Happiness = c.MoodScore;
        }

        void Commute(ref Citizen c, int destination, uint seed, int traffic)
        {
            bool regional = Sites[c.Home].Group == Map.Length + 1;
            int blocks = Journey.Distance(c.Home, destination, Size, Sites, Route);
            if (blocks <= 4 + (int)((seed >> 8) % 4) || (c.Work < 0 && c.School < 0))
            {
                c.Travel = TravelMode.Walk;
                c.Commute = math.clamp(regional ? (blocks + 3) / 4 : blocks * 3, 2, 75);
                return;
            }
            int chance = (TransitPass ? 88 : 64) + (2 - c.IncomeTier) * 10;
            c.Travel = TravelMode.Car;
            c.Commute = math.min(150, 4 + blocks * (45 + traffic) / 100);
            if ((seed >> 10) % 100 < chance)
            {
                int best = int.MaxValue;
                for (int line = 0; line < 8; line++)
                {
                    int start = Stops[c.Home * 8 + line] - 1, end = Stops[destination * 8 + line] - 1;
                    if (start < 0 || end < 0 || start == end) continue;
                    int walk = Journey.Blocks(c.Home, start, Size) + Journey.Blocks(destination, end, Size);
                    if (walk >= best || walk >= blocks) continue;
                    best = walk;
                    c.Line = line + 1;
                    c.Board = start;
                    c.Alight = end;
                }
                if (c.Line > 0)
                {
                    c.Travel = TravelMode.Bus;
                    c.Commute = regional ? math.min(130, 5 + best / 4 + blocks / 3) :
                        math.min(130, 5 + best * 2 + blocks / 2);
                }
            }
            // Compare access walks, average platform wait, station dwells and
            // in-vehicle time against the current car or bus itinerary.
            int bestTime = c.Commute + (c.Travel == TravelMode.Car ? 8 : 2) + (TransitPass ? 5 : 0);
            // Apply one transit preference, then compare both networks on elapsed time.
            int willingness = (TransitPass ? 97 : 81) + (2 - c.IncomeTier) * 6;
            if ((seed >> 16) % 100 >= willingness) return;
            int available = Map[c.Home].metroMask & Map[destination].metroMask;
            if (available != 0 && blocks >= 8)
            {
                for (int line = 0; line < MetroNetwork.LineCount; line++)
                {
                    if ((available & 1 << line) == 0) continue;
                    int from = Metro[c.Home * MetroNetwork.LineCount + line];
                    int to = Metro[destination * MetroNetwork.LineCount + line];
                    int start = (from & 524287) - 1, end = (to & 524287) - 1;
                    if (start < 0 || end < 0 || start == end) continue;
                    int walk = Journey.Blocks(c.Home, start, Size) + Journey.Blocks(destination, end, Size);
                    if (walk >= blocks) continue;
                    int ride = math.abs((int)((uint)from >> 19) - (int)((uint)to >> 19));
                    int wait = math.max(1, (MetroHeadways[line] + 1) / 2);
                    int minutes = 1 + wait + (regional ? (walk + 3) / 4 + (ride + 7) / 8 : walk + (ride + 5) / 6);
                    if (minutes >= bestTime) continue;
                    bestTime = minutes;
                    c.Travel = TravelMode.Metro;
                    c.Commute = minutes;
                    c.Line = line + 1;
                    c.Board = start;
                    c.Alight = end;
                }
            }
            if (!RailEnabled) return;
            ulong origins = RailAccess[c.Home], destinations = RailAccess[destination];
            if (origins == 0 || destinations == 0) return;

            for (int r = 0; r < 8; r++)
            {
                int a = (int)((origins >> (r * 8)) & 255) - 1;
                int b = (int)((destinations >> (r * 8)) & 255) - 1;
                if (a < 0 || b < 0 || a == b) continue;
                RailStop start = Stations[r * 16 + a], end = Stations[r * 16 + b];
                int walk = Journey.Blocks(c.Home, start.Tile, Size) + Journey.Blocks(destination, end.Tile, Size);
                if (walk >= blocks) continue;
                int travel = math.abs(start.Distance - end.Distance);
                // Approximately 64 m/min walking the access legs. Account
                // for slower train movement in the compact scenario maps.
                int access = regional ? (walk + 3) / 4 : walk;
                int speed = regional ? (r < 4 ? 8 : 12) : (r < 4 ? 4 : 7);
                int minutes = 2 + access + (start.Headway + 1) / 2 + math.abs(a - b) + travel / speed;
                if (minutes >= bestTime) continue;
                bestTime = minutes;
                c.AtlasRail = true;
                c.Travel = r < 4 ? TravelMode.Metro : TravelMode.Train;
                c.Board = start.Tile;
                c.Alight = end.Tile;
                c.Line = r % 4 + 1;
                c.RailFrom = (byte)a;
                c.RailTo = (byte)b;
                c.Commute = minutes;
            }
        }
    }
}
