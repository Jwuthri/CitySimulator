using System;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Burst;
using UnityEditor;
using Application = UnityEngine.Application;
using Debug = UnityEngine.Debug;
using static Haven.Grid;

namespace Haven
{
    // Independent of the current scene and player saves. These are editor CPU
    // timings, excluding rendering, real-time vehicle motion, JSON and disk I/O.
    public static class ScaleChecks
    {
        const int Warmup = 10, Samples = 20, Origin = 32;
        const string SyncOption = "--burst-force-sync-compilation";

        [MenuItem("Tidehaven/Benchmark city simulation")]
        public static void Run()
        {
            // The command line option is scoped to this process. Writing to
            // BurstCompiler.Options would also change the user's EditorPrefs.
            var options = BurstCompiler.Options;
            bool sync = options.EnableBurstCompileSynchronously ||
                Array.IndexOf(Environment.GetCommandLineArgs(), SyncOption) >= 0;
            if (!BurstCompiler.IsEnabled || !sync)
            {
                string reason = !BurstCompiler.IsEnabled ? "Burst is disabled." :
                    $"Start Unity with {SyncOption} to avoid timing partially compiled jobs.";
                if (Application.isBatchMode) throw new InvalidOperationException(reason);
                Debug.LogWarning(reason);
                return;
            }
            Debug.Log($"Haven scale checks: {N}x{N} lots, {Warmup} warmup days, {Samples} measured days. Editor CPU only. Synchronous Burst, safety checks {options.EnableBurstSafetyChecks}, debug {options.EnableBurstDebug}.");
            Measure(5, 2);
            Measure(10, 5);
            Measure(10, 10);
            Debug.Log("Haven scale checks passed");
        }

        // Each block has two rows of streets with development two lots deep
        // on each side. The four residential columns hold 1,000 people in
        // total using the current catalog. Actual occupancy changes over time.
        static Tile[] District(int width, int height, out BusLine[] lines)
        {
            var map = new Tile[Count];
            int At(int x, int z) => Index(Origin + x, Origin + z);
            for (int z = 0; z <= 10 * height; z++)
            for (int x = 0; x <= 10 * width; x++)
            {
                if (x % 10 == 0 || z % 5 == 0)
                    map[At(x, z)] = new Tile { kind = Kind.Road, level = 1 };
            }

            for (int row = 0; row < height; row++)
            for (int col = 0; col < width; col++)
            {
                void Place(int x, int z, Kind kind, int design, int level = 1)
                {
                    var t = new Tile { kind = kind, level = level, design = design };
                    if (Zoned(kind)) t.income = 1 + (x + z + col) % 3;
                    if (kind == Kind.Homes) t.people = Catalog.Capacity(t);
                    map[At(col * 10 + x, row * 10 + z)] = t;
                }
                for (int z = 1; z <= 9; z++)
                {
                    if (z == 5) continue;
                    Place(1, z, Kind.Homes, 1, 2);
                    Place(2, z, Kind.Homes, 2, 2);
                    Place(3, z, Kind.Homes, 2, 3);
                    Place(4, z, Kind.Homes, 3, 2);
                    Place(5, z, Kind.Shops, 2, 2);
                    Place(6, z, Kind.Shops, z < 5 ? 1 : 3, 2);
                }
                Place(7, 1, Kind.Power, 1);
                Place(8, 1, Kind.Water, 1);
                Place(7, 4, Kind.School, 1);
                Place(7, 6, Kind.Clinic, 1);
                Place(7, 8, Kind.Park, 2);
                Place(8, 8, Kind.Industry, 1, 3);
                Place(8, 9, Kind.Industry, 1, 3);
            }
            lines = new BusLine[Math.Min(BusNetwork.LineCount, height)];
            for (int i = 0; i < lines.Length; i++)
            {
                int[] stops = new int[2 * width];
                for (int j = 0; j < stops.Length; j++) stops[j] = At(2 + j * 5, 5 + i * 10);
                lines[i] = new BusLine { stops = stops };
            }
            return map;
        }

        static void Measure(int width, int height)
        {
            var tiles = District(width, height, out var lines);
            using var sim = new CitySim(tiles, N, new CityState { Filters = true });
            using var buses = new BusNetwork(sim, null, false, lines);
            sim.Refresh();
            foreach (var line in lines)
                if (!line.Active) throw new InvalidOperationException("Scale check bus line did not start.");
            int start = sim.Stats.Population;
            for (int i = 0; i < Warmup; i++) sim.Step();
            // Exercise the edit and state-copy paths once at full population
            // before measuring. Exclude startup, JIT, and pool growth.
            buses.Refresh();
            sim.Refresh();
            sim.CaptureState();
            var clock = new Stopwatch();
            var day = new double[Samples];
            for (int i = 0; i < day.Length; i++)
            {
                clock.Restart();
                sim.Step();
                clock.Stop();
                day[i] = clock.Elapsed.TotalMilliseconds;
            }
            Array.Sort(day);
            double median = (day[Samples / 2 - 1] + day[Samples / 2]) * .5;
            double p95 = day[(int)Math.Ceiling(Samples * .95) - 1];

            // Extend a side street with no displacement. Recompute the actual bus
            // routes and street network, and check that nobody was reassigned.
            var before = sim.CaptureState();
            var edit = new double[3];
            for (int i = 0; i < edit.Length; i++)
            {
                clock.Restart();
                tiles[Index(Origin - i - 1, Origin)] = new Tile { kind = Kind.Road, level = 1 };
                buses.Refresh();
                sim.Refresh();
                clock.Stop();
                edit[i] = clock.Elapsed.TotalMilliseconds;
            }
            Array.Sort(edit);
            var copy = new double[3];
            CityState snapshot = null;
            for (int i = 0; i < copy.Length; i++)
            {
                clock.Restart();
                snapshot = sim.CaptureState();
                clock.Stop();
                copy[i] = clock.Elapsed.TotalMilliseconds;
            }
            Array.Sort(copy);
            Validate(sim, before, snapshot);
            var s = sim.Stats;
            Debug.Log(FormattableString.Invariant($"Haven scale {start} to {s.Population} residents, {s.Employed} workers, {s.BusRiders} bus commuters. Step median {median:F2} ms, p95 {p95:F2} ms. Road refresh median {edit[1]:F2} ms. State copy median {copy[1]:F2} ms."));
        }

        static void Validate(CitySim sim, CityState before, CityState after)
        {
            var s = sim.Stats;
            int n = s.Population;
            if (n <= 0 || n != s.Children + s.Adults + s.Seniors || n != before.Citizens.Length ||
                n != after.Citizens.Length || s.Disconnected != 0 || s.Unserved != 0 ||
                before.Day != after.Day || after.Day != Warmup + Samples)
                throw new InvalidOperationException("Scale check census or service mismatch.");

            var ids = new HashSet<int>();
            var employed = new int[Count];
            int index = 0, workers = 0;
            for (int home = 0; home < Count; home++)
            {
                var t = sim.Tiles[home];
                if (t.kind != Kind.Homes) continue;
                for (int j = 0; j < t.people; j++, index++)
                {
                    if (index >= n || !sim.TryResident(home, j, out var c) || c.Home != home ||
                        c.Id <= 0 || c.Id >= after.NextCitizen || !ids.Add(c.Id))
                        throw new InvalidOperationException($"Invalid resident at home {home} slot {j}.");
                    var a = before.Citizens[index];
                    var b = after.Citizens[index];
                    if (a.Id != c.Id || b.Id != c.Id || a.Home != home || b.Home != home ||
                        a.BirthDay != c.BirthDay || b.BirthDay != c.BirthDay || b.Work != c.Work)
                        throw new InvalidOperationException($"Resident {c.Id} changed identity during road edits.");
                    if (c.Work < 0) continue;
                    employed[c.Work]++;
                    workers++;
                }
            }
            if (index != n || workers != s.Employed || workers > s.Jobs)
                throw new InvalidOperationException("Scale check household or worker count mismatch.");
            for (int i = 0; i < Count; i++)
            {
                var t = sim.Tiles[i];
                int filled = t.kind == Kind.Shops || t.kind == Kind.Industry ? t.people : 0;
                if (employed[i] != filled)
                    throw new InvalidOperationException($"Scale check job allocation mismatch at {i}.");
            }
        }
    }
}
