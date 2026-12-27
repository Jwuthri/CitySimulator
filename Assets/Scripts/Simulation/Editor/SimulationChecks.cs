using System;
using UnityEditor;
using UnityEngine;

namespace Haven
{
    /// <summary>Runs without loading a scene. Also callable via -executeMethod Haven.SimulationChecks.Run.</summary>
    public static partial class SimulationChecks
    {
        [MenuItem("Tidehaven/Verify simulation")]
        public static void Run()
        {
            BridgeCoverage();
            FirstNeighborhood();
            ResidentsAndBuses();
            Construction();
            MunicipalGrid();
            RailService();
            JointServices();
            MixedRetirement();
            StarterCity();
            if (System.IO.File.Exists(Region(5)) && System.IO.File.Exists(Region(9))) MappedRegions();
            Debug.Log("Haven simulation checks passed.");
        }

        static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Haven simulation check failed. " + message);
        }

        static void BridgeCoverage()
        {
            const int n = 13;
            int Index(int x, int y) => x + n * y;
            var map = new Tile[n * n];
            for (int x = 1; x < n - 1; x++) map[Index(x, 6)].kind = Kind.Road;
            int span = Index(6, 6), home = Index(9, 4);
            map[span] = new Tile { land = Land.Sea };
            map[Index(1, 5)].kind = Kind.Power;
            map[Index(2, 5)].kind = Kind.Water;
            map[Index(3, 5)].kind = Kind.Clinic;
            map[home] = new Tile { kind = Kind.Homes, level = 2 };
            using var sim = new CitySim(map, n);

            Check(map[home].connected && !map[home].power && !map[home].water, "The isolated street borrowed utility supply.");
            Check(!map[home].health, "Clinic service crossed disconnected road districts.");
            map[span].kind = Kind.Road;
            sim.Refresh();
            Check(map[home].power && map[home].water && map[home].health, "Bridge did not restore utilities and clinic access.");
            Check(sim.State.Day == 0, "An edit advanced time.");
            map[span].kind = Kind.Empty;
            sim.Refresh();
            Check(sim.Stats.Unserved == 1, "Removing a bridge failed to isolate demand.");
            for (int day = 0; day < 30; day++) sim.Step();
            Check(map[home].people == 0 && map[home].distress == 30, "Prolonged outages had no effect.");
        }

        static void FirstNeighborhood()
        {
            const int n = 24;
            var map = new Tile[n * n];
            for (int x = 1; x <= 20; x++)
            {
                map[5 * n + x].kind = Kind.Road;
                map[6 * n + x].kind = map[7 * n + x].kind = Kind.Homes;
                map[4 * n + x].kind = x < 12 ? Kind.Shops : Kind.Industry;
            }
            map[3 * n + 1].kind = Kind.Power;
            map[3 * n + 3].kind = Kind.Water;
            using var sim = new CitySim(map, n);
            Check(sim.Stats.Population == 0, "Empty zoning started occupied.");
            for (int day = 0; day < 30; day++) sim.Step();
            var s = sim.Stats;
            Check(s.Population > 0 && s.Employed > 0 && s.Net > 0, "First neighborhood failed to grow.");
            Check(s.PopulationChange == s.Population, "First monthly census is incorrect.");
            Check(s.Traffic > 0 && s.Pollution > 0, "Traffic or factory emissions missing.");
            sim.State.Tax = 20;
            sim.Refresh();
            Check(sim.Stats.Happiness < s.Happiness && sim.Stats.Income > s.Income, "Taxes did not affect residents and income.");
            sim.State.Tax = 10;
            sim.Refresh();

            var state = JsonUtility.FromJson<CityState>(JsonUtility.ToJson(sim.CaptureState()));
            using var replay = new CitySim((Tile[])map.Clone(), n, state);
            for (int day = 0; day < 60; day++)
            {
                sim.Step();
                replay.Step();
                Check(sim.Stats.Employed <= sim.Stats.Jobs && sim.Stats.Employed <= sim.Stats.Adults, "Employment exceeds workforce or job supply.");
            }
            Check(sim.State.Money == replay.State.Money && sim.Stats.Equals(replay.Stats), "Reload changed the city economy.");
            for (int i = 0; i < map.Length; i++) Check(map[i].Equals(replay.Tiles[i]), "Reload changed parcel evolution.");
            var records = sim.CaptureState().Citizens;
            var restored = replay.CaptureState().Citizens;
            Check(records.Length == restored.Length && records.Length == sim.Stats.Population, "Roster and census disagree.");
            for (int i = 0; i < records.Length; i++) Check(records[i].Equals(restored[i]), "Reload changed a resident's history.");
        }

        static void ResidentsAndBuses()
        {
            const int n = 28;
            var map = new Tile[n * n];
            int home = 9 * n + 3, work = 9 * n + 23, start = home + n, end = work + n;
            for (int x = 1; x <= 25; x++) map[10 * n + x].kind = Kind.Road;
            map[11 * n + 2].kind = Kind.Power;
            map[11 * n + 4].kind = Kind.Water;
            map[home] = new Tile { kind = Kind.Homes, income = 1, level = 4, people = 108 };
            map[work] = new Tile { kind = Kind.Shops, level = 5 };
            using var sim = new CitySim(map, n, new CityState { Day = 112 });
            var initial = sim.Stats;
            Check(initial.Children + initial.Adults + initial.Seniors == 108, "Legacy save was not populated.");
            Check(initial.Employed == map[work].people && initial.Employed == initial.Adults, "Individual hiring failed.");
            Check(sim.TryResident(home, 0, out Citizen first) && first.Income == "Low", "Income tier was ignored.");
            var names = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < 108; i++)
                Check(sim.TryResident(home, i, out Citizen person) && names.Add(person.Name), "Missing or duplicate resident.");
            map[start].busMask = map[end].busMask = 1;
            sim.StopOrder[start] = 0;
            sim.StopOrder[end] = 1;
            sim.State.BusCost = 250;
            sim.Refresh();
            int riders = sim.Stats.BusRiders;
            Check(riders > 0 && sim.BusTrips[1] == riders && sim.BusTrips[24] == riders, "Bus flows or return rides missing.");
            Check(map[start].riders == riders && map[end].riders == riders, "Stop counts disagree with schedules.");
            Check(sim.Stats.Drivers < initial.Drivers && sim.Stats.Traffic < initial.Traffic, "Bus line failed to relieve congestion.");
            Check(sim.Stats.Net == initial.Net - 250 + sim.State.BusFares, "Transit operating balance is incorrect.");
            Check(sim.TryWorker(work, 0, out Citizen worker), "Missing assigned employee.");
            float departure = (worker.StartMinute - worker.Commute * .5f) / 60f;
            Check(worker.Trip(departure, out int from, out int to, out float progress) &&
                from == home && to == work && progress > .48f && progress < .52f, "Commute time does not match the itinerary.");
            for (int i = 0; i < 360; i++) sim.Step();
            Check(sim.TryCitizen(first.Id, out Citizen aged) && aged.Name == first.Name && aged.Age == first.Age + 1,
                "Resident identity or birthday changed incorrectly.");
            map[work] = default;
            sim.Refresh();
            Check(sim.Stats.Employed == 0 && sim.Stats.BusRiders == 0, "A demolished business retained workers.");
        }

        static void Construction()
        {
            const int n = 10;
            var map = new Tile[n * n];
            for (int i = 0; i < n; i++) map[4 * n + i].kind = Kind.Road;
            int power = 5 * n + 2, home = 5 * n + 4;
            map[power] = new Tile { kind = Kind.Power, design = 1, level = 1, build = 2 };
            map[power + 1].kind = Kind.Water;
            map[home] = new Tile { kind = Kind.Homes, design = 2, income = 3 };
            using var sim = new CitySim(map, n);
            sim.Step();
            Check(sim.Stats.PowerCapacity == 0 && map[power].build == 1, "Unfinished power plant supplied electricity.");
            sim.Step();
            Check(sim.Stats.PowerCapacity == Catalog.Supply(map[power]), "Completed power plant capacity mismatch.");
            for (int i = 0; i < 60 && map[home].level == 0; i++) sim.Step();
            Check(map[home].build == Catalog.Duration(map[home]), "Construction did not start at the catalog duration.");
            while (map[home].build > 0)
            {
                Check(map[home].people == 0, "Unfinished housing is occupied.");
                sim.Step();
            }
            Check(sim.Stats.Homes == Catalog.Capacity(map[home]) && map[home].people > 0, "Completed homes failed to open.");
        }

        static void StarterCity()
        {
            using var sim = new CitySim(Bay.Generate(true), Grid.N);
            var initial = sim.Stats;
            Check(initial.Population > 0 && initial.Jobs > 0, "Starter city was not populated.");
            Check(initial.Unserved == 0 && initial.Disconnected == 0, "Starter city has a broken connection.");
            sim.State.Filters = sim.State.Outreach = sim.State.TransitPass = true;
            sim.Refresh();
            var funded = sim.Stats;
            Check(funded.Traffic < initial.Traffic && funded.Pollution < initial.Pollution, "Transit and filter policies had no effect.");
            Check(funded.HealthCoverage >= initial.HealthCoverage && funded.EducationCoverage >= initial.EducationCoverage, "Outreach reduced coverage.");
            Check(funded.Expenses == initial.Expenses + funded.TransitCost + funded.FilterCost + funded.OutreachCost, "Policy budget mismatch.");
            sim.State.Filters = sim.State.Outreach = sim.State.TransitPass = false;
            sim.Refresh();
            var timer = System.Diagnostics.Stopwatch.StartNew();
            for (int day = 0; day < 30; day++) sim.Step();
            timer.Stop();
            var s = sim.Stats;
            Check(s.Population > initial.Population && s.Net > 0, "Starter city failed to grow profitably.");
            Debug.Log($"Haven ECS, {Grid.Count} parcels. First 30 days in {timer.Elapsed.TotalMilliseconds:F1} ms. Residents {initial.Population} to {s.Population}, jobs {s.Jobs}, happiness {s.Happiness}%, monthly surplus {s.Net}.");
        }
    }
}
