using System;
using System.Collections.Generic;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    // Fixed Delta Reach stress city for player diagnostics. Uses the same land,
    // parcel capacities, street graph and transit services as a playable city.
    public static class DenseScenario
    {
        const int OriginalPopulation = 100000;
        // Delta Reach repeats its first 256 by 256 lots in the other three
        // quarters. One quarter holds the million, and all four hold this city.
        // The ceiling is the street frontage, near 5.2 million at the present
        // mix of level five homes and workplaces. More needs a larger map.
        const int Metropolis = 5000000;
        public static int Center => Index(101, 80);
        static readonly int[] Steps = { 1, -1, N, -N };

        public static Tile[] Create(out BusLine[] lines, out int focusTile, int population = OriginalPopulation)
        {
            if (!Bay.Delta || Bay.World != 0)
                throw new InvalidOperationException("The dense scenario uses Delta Reach.");
            if (population != OriginalPopulation && population != 250000 && population != 500000 && population != 1000000 && population != Metropolis)
                throw new ArgumentOutOfRangeException(nameof(population));
            bool expanded = population != OriginalPopulation;
            bool metropolis = population == Metropolis;
            bool million = population == 1000000 || metropolis;
            int left = million ? 20 : population == 500000 ? 50 : 60;
            int right = million ? 236 : population == 500000 ? 189 : 170;
            int north = million ? 225 : population == 500000 ? 175 : expanded ? 150 : 142;
            var map = Bay.Generate(false);
            focusTile = Center;
            Streets(map, focusTile, expanded, million, metropolis, left, right, north);
            lines = Routes(map);
            if (metropolis)
            {
                // The city runs eight bus lines at most. Give each quarter two.
                for (int i = 2; i < lines.Length; i++) lines[i] = Across(map, lines[i % 2], i / 2);
                right = N - 1 - left;
                north = N - 1 - 45;
            }
            var plots = new List<int>();
            for (int z = 41; z <= north + (metropolis ? 4 : 6); z++)
            for (int x = left - 6; x <= right + (metropolis ? 6 : 8); x++)
            {
                int i = Index(x, z);
                if (map[i].land != Land.Plain || map[i].kind != Kind.Empty ||
                    !Frontage(map, i) || Curves.Reserved(map, i)) continue;
                plots.Add(i);
                map[i] = Develop(x, z, million, metropolis);
            }
            if (expanded) GrowCenters(map, plots, population);
            Services(map, plots, left, right, north, metropolis);
            MoveIn(map, plots, population);
            HomeFronts.RetainHomes(map);
            return map;
        }

        // The matching coordinate in the first quarter, and a lot of the
        // first quarter in quarter q.
        static int Fold(int x) => x > 255 ? N - 1 - x : x;
        static int Mirror(int i, int q) => Index((q & 1) == 0 ? i % N : N - 1 - i % N, (q & 2) == 0 ? i / N : N - 1 - i / N);
        static BusLine Across(Tile[] map, BusLine line, int q)
        {
            var stops = Array.ConvertAll(line.stops, i => Mirror(i, q));
            foreach (int i in stops)
                if (map[i].kind != Kind.Road || map[i].land != Land.Plain)
                    throw new InvalidOperationException("Dense bus line has no dry stops.");
            return new BusLine { stops = stops };
        }

        static void Streets(Tile[] map, int hub, bool expanded, bool million, bool metropolis, int left, int right, int north)
        {
            // Two-lot setbacks on the minor streets. Only trunk roads cross
            // waterways. The outer districts get their own bridge approaches.
            int[] avenues = { 22, 29, 36, 43, 50, 58, 66, 73, 80, 85, 91, 96, 101, 108, 116, 122, 128, 135, 140, 146, 153, 161, 175, 182, 189,
                196, 203, 210, 217, 224, 231, 236 };
            for (int z = 45; z <= north; z++)
            for (int x = left; x <= right; x++)
            {
                ref var t = ref map[Index(x, z)];
                float u = (x - 115) / 55f, v = (z - 94) / 48f;
                bool district = expanded || u*u + v*v < 1 || x >= 80 && x <= 110 && z >= 55 && z <= 80
                    || x >= 66 && x <= 90 && z >= 95 && z <= 110
                    || x >= 140 && x <= 155 && z >= 65 && z <= 98;
                bool trunk = x == 80 && z >= 74 && z <= 93 || x == 96 && z >= 89 && z <= 105
                    || x == 146 && z >= 105 && z <= 125 || z == 130 && x >= 119 && x <= 146
                    || (z == 65 || z == 80 || z == 95 || z == 110) && x >= 99 && x <= 130;
                if (million)
                    trunk |= (z == 60 || z == 95) && x >= 47 && x <= 85
                        || z == 130 && x >= 70 && x <= 102
                        || (z == 150 || z == 180 || z == 210) && x >= 74 && x <= 166
                        || (x == 36 || x == 189) && z >= 68 && z <= 130;
                if (!trunk && (!district || t.land != Land.Plain ||
                    (z % 5 != 0 && Array.IndexOf(avenues, x) < 0))) continue;
                if (t.land == Land.Ridge) continue;
                t.kind = Kind.Road;
                t.level = 1;
            }

            if (metropolis)
            {
                for (int z = 45; z <= north; z++)
                for (int x = left; x <= right; x++)
                {
                    int i = Index(x, z);
                    if (map[i].kind != Kind.Road) continue;
                    for (int q = 1; q < 4; q++) map[Mirror(i, q)] = map[i];
                }
                // Bridges join the quarters over the two sounds between them.
                void Bridge(int x, int z, int step)
                {
                    int a = Index(x, z), b = Mirror(a, step == 1 ? 1 : 2);
                    if (map[a].kind != Kind.Road) return;
                    for (int i = a; i <= b; i += step)
                        if (map[i].land == Land.Ridge) return;
                    for (int i = a; i <= b; i += step) { map[i].kind = Kind.Road; map[i].level = 1; }
                }
                foreach (int z in new[] { 60, 80, 110, 130, 150, 180, 210 })
                    { Bridge(right, z, 1); Bridge(right, N - 1 - z, 1); }
                foreach (int x in new[] { 50, 80, 101, 122, 146, 175, 203 })
                    { Bridge(x, north, N); Bridge(N - 1 - x, north, N); }
            }
            var arc = new List<int>();
            void Ring(int x, int z, int cx, int cz, int ex, int ez)
            {
                int a = Index(x, z), b = Index(ex, ez), c = Index(cx, cz);
                if (map[a].kind != Kind.Road || map[b].kind != Kind.Road ||
                    !Curves.Plan(map, a, c, b, arc, out _)) return;
                foreach (int i in arc) if (map[i].land != Land.Plain) return;
                Curves.Apply(map, arc, a, c, b);
            }
            for (int q = 0; q < (metropolis ? 4 : 1); q++)
            {
                int X(int x) => (q & 1) == 0 ? x : N - 1 - x;
                int Z(int z) => (q & 2) == 0 ? z : N - 1 - z;
                Ring(X(80), Z(55), X(78), Z(46), X(91), Z(55));
                Ring(X(140), Z(60), X(150), Z(48), X(153), Z(65));
                Ring(X(161), Z(75), X(176), Z(77), X(161), Z(90));
                Ring(X(66), Z(95), X(60), Z(100), X(66), Z(110));
                Ring(X(101), Z(135), X(114), Z(150), X(122), Z(135));
            }

            // Remove street fragments left on the far side of a tidal creek.
            var reached = new bool[Count];
            var queue = new Queue<int>();
            queue.Enqueue(hub);
            reached[hub] = true;
            while (queue.Count > 0)
            {
                int p = queue.Dequeue();
                foreach (int d in Steps)
                {
                    int n = p + d;
                    if (reached[n] || map[n].kind != Kind.Road) continue;
                    reached[n] = true;
                    queue.Enqueue(n);
                }
            }
            for (int i = 0; i < Count; i++)
                if (map[i].kind == Kind.Road && !reached[i]) map[i] = new Tile { land = map[i].land };
        }

        static bool Frontage(Tile[] map, int i)
        {
            foreach (int d in Steps)
                if (map[i + d].kind == Kind.Road ||
                    map[i + d].land == Land.Plain && map[i + 2*d].kind == Kind.Road) return true;
            return false;
        }

        static Tile Develop(int x, int z, bool million, bool metropolis)
        {
            uint r = Geo.Hash((uint)(x + z * 256));
            if (metropolis) { x = Fold(x); z = Fold(z); }
            float Distance(int a, int b) => Sqrt((x-a)*(x-a) + (z-b)*(z-b));
            float core = Min(Distance(99, 80), Distance(127, 91) + 3);
            core = Min(core, Distance(87, 108) + 5);
            core = Min(core, Distance(141, 75) + 9);
            core = Min(core, Distance(102, 123) + 11);
            // The promenade steps down to a four-lot fair on the riverbank.
            if (x >= 102 && x <= 103 && z >= 77 && z <= 78)
                return new Tile { kind = Kind.Park, design = 2, level = 1 };
            if (x >= 102 && z >= 74 && z <= 82 && x <= 106)
                return new Tile { kind = Kind.Park, design = 1, level = 1 };
            if (r % 100 >= (core < 13 || metropolis ? 92 : 85)) return default;
            if (r % 100 < 6)
                return new Tile { kind = Kind.Park, design = (r & 16) == 0 ? 1 : 3, level = 1 };

            int tier = core < 6 ? 3 : 1 + (int)(r >> 24) % 3;
            if (x > 150 && z < 80 && (!million || x < 190) || x < 75 && z > 95 && z < 105)
                return new Tile { kind = Kind.Industry, design = 1 + (int)(r >> 8) % 3,
                    level = 1 + (int)(r >> 16) % 3, income = tier };

            bool shop = (r >> 9) % 100 < (core < 8 ? 60 : metropolis ? 42 : 37);
            int level = Clamp(FloorToInt(5.45f - Min(4.6f, core * .1f) + ((r >> 16) % 170) * .01f - .85f), 1, 5);
            int design = 0;
            if (level == 1 && (r & 8) == 0) design = 1;
            if (level == 2 && (r & 4) == 0) design = shop ? 3 : 2;
            if (level == 3 && (r & 16) == 0) design = shop ? 2 : 3;
            if(!shop && level>=2 && (r>>16)%13==1) design=4;
            return new Tile { kind = shop ? Kind.Shops : Kind.Homes, level = level, design = design,
                income = tier, age = (int)(r >> 20) % 40 };
        }

        // Grow around the original centres first, then along the outer
        // boulevards. The simulator sees ordinary, editable level-five lots.
        // Keep capacity close to the opening census so the first few days
        // still exercise the requested load with normal migration enabled.
        static void GrowCenters(Tile[] map, List<int> plots, int population)
        {
            var homes = new List<int>();
            var jobs = new List<int>();
            int places = 0, posts = 0;
            foreach (int i in plots)
            {
                var t = map[i];
                if (t.kind == Kind.Homes)
                {
                    places += Catalog.Capacity(t);
                    homes.Add(i);
                }
                else if (t.kind == Kind.Industry || t.kind == Kind.Shops) jobs.Add(i);
                posts += Catalog.JobCapacity(t);
            }
            int Score(int i) => map[i].level * 100 + (int)(Geo.Hash((uint)i) % 175);
            int Order(int a, int b)
            {
                int rank = Score(b).CompareTo(Score(a));
                return rank != 0 ? rank : a.CompareTo(b);
            }
            homes.Sort(Order);
            jobs.Sort(Order);
            foreach (int i in homes)
            {
                if (places >= population + population / 50) break;
                ref var t = ref map[i];
                places -= Catalog.Capacity(t);
                posts -= Catalog.JobCapacity(t);
                t.design = 0;
                t.level = 5;
                places += Catalog.Capacity(t);
            }
            foreach (int i in jobs)
            {
                if (posts >= population * 63 / 100) break;
                ref var t = ref map[i];
                posts -= Catalog.JobCapacity(t);
                t.design = 0;
                t.level = 5;
                posts += Catalog.JobCapacity(t);
            }
        }

        static void Services(Tile[] map, List<int> plots, int left, int right, int north, bool metropolis)
        {
            // Fill vacant frontage first to avoid replacing homes or jobs.
            var vacant = new List<int>(plots.Count / 6);
            foreach (int i in plots)
                if (map[i].kind == Kind.Empty) vacant.Add(i);
            bool Place(int x, int z, Kind kind, int design, int radius)
            {
                int pick = -1, best = radius * radius + 1;
                foreach (int i in vacant)
                {
                    if (map[i].kind != Kind.Empty) continue;
                    int dx = i % N - x, dz = i / N - z, score = dx * dx + dz * dz;
                    if (score >= best) continue;
                    best = score;
                    pick = i;
                }
                if (pick < 0) return false;
                map[pick] = new Tile { kind = kind, design = design, level = 1 };
                return true;
            }
            for (int z = 55; z <= north; z += 15)
            for (int x = left + 8; x <= right; x += 14)
            {
                Place(x, z, Kind.School, 2, 7);
                Place(x + 2, z + 2, Kind.Clinic, 2, 7);
            }
            int power = 0, water = 0;
            foreach (int i in plots)
            {
                power += Catalog.PowerLoad(map[i]);
                water += Catalog.WaterLoad(map[i]);
            }
            void Supply(Kind kind, int load)
            {
                // Reserve 20% for infill. Alternate the industrial edge and the
                // upstream treatment district instead of lining the downtown.
                int remaining = load + load / 5;
                for (int j = 0; remaining > 0; j++)
                {
                    int x = j % 2 == 0 ? 157 : 68;
                    int z = j % 2 == 0 ? 66 + (j % 8) * 3 : 95 + j % 20;
                    if (metropolis) { int at = Mirror(Index(x, z), j / 2 % 4); x = at % N; z = at / N; }
                    int design = kind == Kind.Power && j % 4 == 0 ? 2 : 3;
                    if (!Place(x, z, kind, design, 150))
                        throw new InvalidOperationException("Dense city ran out of utility sites.");
                    remaining -= Catalog.Supply(new Tile { kind = kind, design = design });
                }
            }
            Supply(Kind.Power, power);
            Supply(Kind.Water, water);
        }

        static void MoveIn(Tile[] map, List<int> plots, int population)
        {
            int capacity = 0;
            foreach (int i in plots)
                if (map[i].kind == Kind.Homes) capacity += Catalog.Capacity(map[i]);
            if (capacity < population)
                throw new InvalidOperationException($"Dense city has only {capacity} residential places.");
            // Cumulative rounding avoids losing a fraction of a person per lot.
            long weighted = 0;
            int assigned = 0;
            foreach (int i in plots)
            {
                ref var t = ref map[i];
                if (t.kind != Kind.Homes) continue;
                weighted += (long)population * Catalog.Capacity(t);
                int total = (int)(weighted / capacity);
                t.people = total - assigned;
                assigned = total;
            }
        }

        static BusLine[] Routes(Tile[] map)
        {
            BusLine Loop(params int[] points)
            {
                var stops = new List<int>();
                for (int i = 0; i < points.Length; i += 2)
                {
                    int p = Index(points[i], points[i + 1]);
                    if (map[p].kind == Kind.Road && map[p].land == Land.Plain) stops.Add(p);
                }
                if (stops.Count < 2) throw new InvalidOperationException("Dense bus line has no dry stops.");
                return new BusLine { stops = stops.ToArray() };
            }
            return new[] {
                Loop(85,65, 91,65, 96,65, 101,65, 108,65, 128,65, 135,65, 135,70, 135,75, 135,80, 128,80, 122,80, 101,80, 96,80, 91,80, 85,80, 85,75, 85,70),
                Loop(91,55, 96,55, 101,55, 101,60, 101,65, 101,70, 101,75, 101,80, 101,85, 101,90, 96,90, 96,85, 96,80, 96,75, 96,70, 91,65, 91,60),
                Loop(73,95, 80,95, 85,95, 91,95, 96,105, 96,110, 96,115, 91,115, 85,115, 80,115, 80,110, 73,110, 73,105, 73,100),
                Loop(80,70, 85,70, 91,70, 96,70, 96,75, 96,80, 96,85, 96,90, 96,105, 91,105, 85,105, 80,105, 80,100, 80,95, 80,90, 80,75),
                Loop(101,95, 122,95, 128,95, 135,95, 140,95, 146,95, 146,100, 146,105, 140,110, 135,110, 128,110, 122,110, 101,110, 96,110, 96,105, 96,90, 101,90),
                Loop(122,75, 128,75, 135,75, 140,75, 146,75, 153,75, 161,75, 161,80, 161,85, 161,90, 153,90, 146,90, 140,90, 135,90, 128,90, 122,90, 122,85, 122,80),
                Loop(85,110, 91,110, 96,110, 101,110, 101,115, 101,120, 108,120, 108,125, 116,125, 116,130, 116,135, 108,135, 101,135, 96,130, 96,125, 91,125, 91,120, 85,115),
                Loop(122,95, 128,95, 135,95, 140,95, 146,95, 146,100, 146,105, 146,110, 146,125, 146,130, 140,130, 122,130, 116,130, 108,130, 101,125, 101,120, 101,115, 101,110, 122,110, 122,105, 122,100)
            };
        }
    }
}
