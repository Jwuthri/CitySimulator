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

        static void Transfers()
        {
            const int n = 80;
            Tile[] tiles = new Tile[n*n];
            int a = 12*n+4, x = a+28, b = x+28;
            for (int i = a; i <= b; i++) tiles[i].kind = Kind.Road;
            tiles[a-n] = new Tile { kind = Kind.Homes, level = 4, people = 100 };
            tiles[b-n] = new Tile { kind = Kind.Shops, level = 5 };
            tiles[a+n].kind = Kind.Power;
            tiles[b+n].kind = Kind.Water;
            tiles[a].busMask = 1;
            tiles[x].busMask = 3;
            tiles[b].busMask = 2;
            using var sim = new CitySim(tiles,n);
            sim.StopOrder[x] = sim.StopOrder[tiles.Length+b] = 1;
            sim.Refresh();
            int riders = sim.Stats.TransferRiders;
            Check(riders > 0 && riders == sim.Stats.TransitRiders && sim.Stats.BusRiders == riders * 2 &&
                sim.Stats.BusRevenue == riders && sim.FareRiders(0) == riders && sim.FareRiders(1) == 0,
                "A two-bus journey must generate two boardings and one fare.");
            Check(sim.BusTrips[1] == riders && sim.BusTrips[24] == riders &&
                sim.BusTrips[24*24+1] == riders && sim.BusTrips[24*24+24] == riders,
                "Bus connection missing from the outbound or return demand.");

            tiles[x].busMask = 1;
            tiles[b].busMask = 0;
            sim.SetRailServices(null, new[] { new[] { b,x+2 } }, 130, new[] { 0,0,0,0,6,0,0,0 });
            sim.Refresh();
            riders = sim.Stats.TransferRiders;
            Check(riders > 0 && sim.Stats.BusRevenue == 0 && sim.Stats.RailRevenue == 4*riders &&
                sim.TrainTrips[0][1] == riders && sim.TrainTrips[0][2] == riders,
                "Bus to reverse express with walking change lost its through ticket.");
            for (int i=0; i<sim.Stats.Population; i++)
            {
                if (!sim.TryScheduled(i, out var c, out _) || !c.Transfer) continue;
                Check(c.Travel == TravelMode.Bus && c.SecondTravel == TravelMode.Train &&
                    c.Board == a && c.Alight == x && c.SecondBoard == x+2 && c.SecondAlight == b &&
                    c.SecondLine == 1 && c.SecondAtlasRail && c.FareMode == TravelMode.Train,
                    "Incorrect endpoints or service on a connecting itinerary.");
            }

            tiles[a].busMask = tiles[x].busMask = 0;
            using var local = new MetroNetwork(sim,null,false,new[] { new MetroLine { stops = new[] { x,a } } });
            sim.SetRailServices(new[] { new[] { x,b } }, null, 70, new[] { 5 });
            sim.Refresh();
            riders = sim.Stats.TransferRiders;
            Check(riders > 0 && sim.Stats.MetroRevenue == 2*riders && sim.Stats.RailRevenue == 0 &&
                sim.MetroRiders[0] == riders && sim.RailRiders[0] == riders,
                "Interchanging between metro operators double charged or dropped passengers.");
            sim.State.TransitPass = true;
            sim.Step();
            Check(sim.Stats.TransferRiders > 0 && sim.Stats.MetroRevenue == 0 && sim.Stats.RailRevenue == 0,
                "A transfer was charged under the free pass.");
            sim.SetRailServices(null,null,0,null);
            sim.Refresh();
            Check(sim.Stats.TransferRiders == 0 && sim.Stats.TransitRiders == 0, "Closed connection survived a network edit.");
        }

        static void JointServices()
        {
            // Distinct job markets. Corridor one has local and infrequent regional
            // subways in competition. The others have a subway and an express.
            const int n = 80;
            Tile[] tiles = new Tile[n*n];
            int a = 12*n+4, b = 12*n+60, gap = n*26;
            for (int d = 0; d < 3*gap; d += gap)
            {
                for (int i = a; i <= b; i++) tiles[i+d].kind = Kind.Road;
                tiles[a+d-n] = new Tile { kind = Kind.Homes, level = 4, people = 100 };
                tiles[b+d-n] = new Tile { kind = Kind.Shops, level = 5 };
                tiles[a+d+n].kind = Kind.Power;
                tiles[b+d+n].kind = Kind.Water;
            }
            using var sim = new CitySim(tiles,n);
            int previous = sim.Stats.Net;
            var lines = new MetroLine[6];
            lines[5] = new MetroLine { stops = new[] { a,b } };
            using var local = new MetroNetwork(sim,null,false,lines);
            sim.SetRailServices(new[] { new[] { a,b }, new[] { a+gap,b+gap } },
                new[] { new[] { a+2*gap,b+2*gap } }, 220, new[] { 120,4,0,0,6,0,0,0 });
            sim.Refresh();
            var s = sim.Stats;
            Check(s.LocalMetroRiders > 0 && s.AtlasMetroRiders > 0 && s.TrainRiders > 0, "A service lost all demand.");
            Check(sim.RailRiders[0] == 0 && sim.MetroRiders[5] == s.LocalMetroRiders &&
                sim.RailRiders[1] == s.AtlasMetroRiders && sim.RailRiders[4] == s.TrainRiders,
                "Competing services recorded inconsistent boardings.");
            Check(s.MetroRiders == s.LocalMetroRiders + s.AtlasMetroRiders &&
                s.MetroRevenue == 2*s.LocalMetroRiders && s.RailRevenue == 2*s.AtlasMetroRiders + 4*s.TrainRiders &&
                s.Net == previous + s.MetroRevenue + s.RailRevenue - 220 - local.Lines[5].Cost, "Transit balance mismatch.");
            Check(!sim.TryScheduled(-1,out _,out _) && !sim.TryScheduled(s.Population,out _,out _),
                "Schedule index outside active population.");
            int riders = 0;
            for (int i = 0; i < s.Population; i++)
            {
                Check(sim.TryScheduled(i,out var c,out int slot), "Missing schedule.");
                Check(sim.TryResident(c.Home,slot,out var member) && member.Id == c.Id &&
                    c.Happiness == c.MoodScore, "Schedule or mood does not match the resident.");
                if (c.Travel != TravelMode.Metro && c.Travel != TravelMode.Train) continue;
                Check(c.AtlasRail == (c.Home != a-n), "The citizen selected the wrong transit network.");
                riders++;
            }
            Check(riders == s.MetroRiders + s.TrainRiders, "A commuter was counted twice.");
            sim.State.TransitPass = true;
            sim.Refresh();
            Check(sim.State.MetroFares == 0 && sim.State.RailIncome == 0, "Pass valid on only one network.");
        }

        static void MixedRetirement()
        {
            const int n = 16;
            var tiles = new Tile[n*n];
            int road = n*8+8, home = road+n;
            tiles[road] = new Tile { kind = Kind.Road, mapped = true };
            tiles[home] = new Tile { kind = Kind.Homes, mapped = true, design = 4, level = 2, people = 1 };
            var person = new CitizenRecord { Home = home, Work = home, Id = 1, BirthDay = 1 - 65*360 };
            using var sim = new CitySim(tiles,n,new CityState { Citizens = new[] { person } });
            Check(tiles[home].jobs == 1 && sim.Stats.Employed == 1, "Mixed shop failed to retain employee.");
            sim.Step();
            Check(tiles[home].jobs == 0 && tiles[home].people == 1 && sim.Stats.Population == 1 &&
                sim.TryScheduled(0,out var c,out _) && c.Work < 0, "Retirement changed mixed-use occupancy.");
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
            // A family from the new house next door may take a spare flat.
            Check(tiles[a+n].people >= 82 && tiles[a+n].level == 4, "Surveyed housing was overwritten.");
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
