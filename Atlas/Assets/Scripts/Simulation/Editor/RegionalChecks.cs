using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Haven
{
    public static partial class SimulationChecks
    {
        static void RailService()
        {
            const int n = 48;
            Tile[] tiles = new Tile[n*n];
            int a = 14*n+3, b = 14*n+40;
            for (int i = a; i <= b; i++) tiles[i].kind = Kind.Road;
            tiles[a-n] = new Tile { kind = Kind.Homes, level = 4, people = 100 };
            tiles[b-n] = new Tile { kind = Kind.Shops, level = 5 };
            tiles[a+n].kind = Kind.Power;
            tiles[b+n].kind = Kind.Water;
            using var sim = new CitySim(tiles, n);
            var baseline = sim.Stats;
            int[][] line = { new[] { a,b } };
            int[] minutes = { 4,0,0,0,8,0,0,0 };
            sim.SetRailServices(line, null, 85, minutes);
            sim.Refresh();
            int riders = sim.Stats.MetroRiders;
            Check(riders > 0 && sim.RailRiders[0] == riders && sim.Stats.Drivers < baseline.Drivers,
                "No shift from driving to metro.");
            Check(sim.MetroTrips[0][1] == riders && sim.MetroTrips[0][2] == riders,
                "Metro passenger matrix lost a direction.");
            Check(sim.Stats.RailRevenue == riders * 2 && sim.Stats.Net == baseline.Net + riders * 2 - 85,
                "Metro costs or fares do not reconcile.");
            sim.SetRailServices(null, line, 120, minutes);
            sim.Refresh();
            riders = sim.Stats.TrainRiders;
            Check(riders > 0 && sim.RailRiders[4] == riders && sim.Stats.MetroRiders == 0, "Rail switch failed.");
            Check(sim.TrainTrips[0][1] == riders && sim.TrainTrips[0][2] == riders &&
                sim.Stats.RailExpense == 120 && sim.State.RailIncome == riders * 4, "Train ridership or accounting error.");
            sim.State.TransitPass = true;
            sim.Step();
            Check(sim.State.RailIncome == 0 && sim.Stats.TrainRiders > 0, "Transit passes did not cover rail trips.");
            sim.SetRailServices(null,null,0,null);
            sim.Refresh();
            Check(sim.Stats.TrainRiders == 0 && sim.Stats.RailExpense == 0, "Closed line still active.");
        }

        static void MunicipalGrid()
        {
            const int n = 24;
            Tile[] tiles = new Tile[n*n];
            int a = n*10+4, b = n*10+14;
            tiles[a] = tiles[b] = new Tile { kind = Kind.Road, mapped = true };
            tiles[a+n] = new Tile { kind = Kind.Homes, mapped = true, level = 4, people = 82 };
            tiles[b+n] = new Tile { kind = Kind.Shops, mapped = true, level = 5 };
            tiles[b-n] = new Tile { kind = Kind.School, mapped = true, level = 1 };
            tiles[a-1] = new Tile { kind = Kind.Road };
            tiles[a-1-n] = new Tile { kind = Kind.Homes };
            tiles[n*21] = new Tile { kind = Kind.Road };
            tiles[n*21+1] = new Tile { kind = Kind.Homes };
            using var sim = new CitySim(tiles,n);
            Check(sim.Stats.Employed > 0 && tiles[a+n].education, "Street fragments split the municipal labor or school district.");
            Check(tiles[a-1-n].power && tiles[a-1-n].water && !tiles[n*21+1].power,
                "Player streets did not respect municipal connections.");
            int supply = sim.State.InheritedPower;
            for (int day = 0; day < 100; day++) sim.Step();
            Check(tiles[a+n].people == 82 && tiles[a+n].level == 4, "Surveyed housing was overwritten.");
            Check(sim.State.InheritedPower == supply && tiles[a-1-n].people > 0, "Infill did not use the inherited reserve.");
        }

        static string Region(int id) => Path.Combine(Application.streamingAssetsPath, "Regions", id + ".city");

        [MenuItem("Tidehaven/Verify imported simulation")]
        public static void MappedRegions()
        {
            CheckRegion(5);
            CheckRegion(9);
        }

        // Read only the five simulation grids. Geometry, address labels and GPU resources
        // stay out of this timing to keep the measurement independent of the renderer.
        static void CheckRegion(int id)
        {
            const int n = 512, count = n*n;
            var tiles = new Tile[count];
            int population = 0, roads = 0;
            using (var file = new BinaryReader(File.OpenRead(Region(id))))
            {
                Check(file.ReadUInt32() == 0x31414854 && file.ReadInt32() == id, "Invalid region header.");
                file.BaseStream.Position = 36 + 16*count;
                byte[] land = file.ReadBytes(count), kinds = file.ReadBytes(count), levels = file.ReadBytes(count),
                       designs = file.ReadBytes(count), residents = file.ReadBytes(count);
                for (int i = 0; i < count; i++)
                {
                    var tile = new Tile { kind = (Kind)kinds[i], level = levels[i], design = designs[i],
                        land = (Land)land[i], people = residents[i], mapped = kinds[i] != 0 };
                    if (tile.kind == Kind.Homes) population += tile.people;
                    if (tile.kind == Kind.Road) roads++;
                    tiles[i] = tile;
                }
            }
            var timer = System.Diagnostics.Stopwatch.StartNew();
            using var sim = new CitySim(tiles, n);
            double load = timer.Elapsed.TotalMilliseconds;
            for (int day = 0; day < 3; day++) sim.Step();
            timer.Restart();
            const int days = 10;
            for (int day = 0; day < days; day++) sim.Step();
            timer.Stop();
            var s = sim.Stats;
            Check(population > 0 && population == s.Population && s.Employed > 0, "Imported census changed.");
            Check(s.Unserved == 0 && s.PowerUsed < s.PowerCapacity && s.WaterUsed < s.WaterCapacity,
                "Inherited utility supply is insufficient.");
            Check(s.Net > 0 && s.Net == s.Income - s.Expenses, "Imported city budget mismatch.");
            Debug.Log($"Region {id}: {population} residents, {roads} roads, {s.Employed} workers, " +
                $"power {s.PowerUsed}/{s.PowerCapacity}, water {s.WaterUsed}/{s.WaterCapacity}, net {s.Net}, " +
                $"simulation setup {load:F1} ms, mean day {timer.Elapsed.TotalMilliseconds / days:F2} ms.");
        }
    }
}
