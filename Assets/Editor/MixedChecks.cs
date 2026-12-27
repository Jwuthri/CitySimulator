using System;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public static class MixedChecks
    {
        static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Mixed-use check failed for " + message);
        }

        public static void Run()
        {
            // One street with no commercial employers except the shop beneath these apartments.
            var map = new Tile[Count];
            for (int x = 7; x < 26; x++)
                map[Index(x, 16)] = new Tile { kind = Kind.Road, level = 1 };
            int site = Index(10, 17), water = Index(24, 15);
            map[Index(24, 17)] = new Tile { kind = Kind.Power, level = 1 };
            map[water] = new Tile { kind = Kind.Water, level = 1 };
            map[Index(21, 17)] = new Tile { kind = Kind.Homes, level = 4, people = 72 };
            map[site] = new Tile { kind = Kind.Homes, level = 1, design = 4, income = 2, build = 2 };
            using (var sim = new CitySim(map, N, new CityState()))
            {
                sim.Step();
                Check(map[site].build == 1 && map[site].jobs == 0 && map[site].people == 0 && sim.Stats.Jobs == sim.Stats.CivicJobs,
                    "no early opening");
                sim.Step();
                int slots = Catalog.JobCapacity(map[site]);
                Check(slots == 6 && sim.Stats.Jobs == slots + sim.Stats.CivicJobs && sim.Stats.CommercialJobs == slots &&
                      sim.Stats.Employed == slots + sim.Stats.CivicJobs && map[site].jobs == slots, "commercial capacity");
                Check(sim.Stats.Population == map[site].people + map[Index(21, 17)].people &&
                      sim.Stats.Homes == Catalog.Capacity(map[site]) + Catalog.Capacity(map[Index(21, 17)]),
                    "housing and shop head counts");
                Check(sim.TryResident(site, 0, out var resident) && resident.Home == site, "resident address");
                for (int j = 0; j < slots; j++)
                    Check(sim.TryWorker(site, j, out var worker) && worker.Work == site && worker.Employer == Kind.Shops,
                        "retail jobs");
                Check(!sim.TryWorker(site, slots, out _), "employment limit");
                Check(sim.Stats.Income >= (sim.Stats.Population * Catalog.TaxYield(map[site]) + slots * Catalog.ShopTaxYield(map[site]))
                     * sim.State.Tax / 100, "dual revenue");
                sim.Refresh();
                Check(map[site].jobs == slots && sim.TryCitizen(resident.Id, out _), "repeat assignment");
                map[water] = default;
                sim.Refresh();
                Check(map[site].jobs == 0 && sim.Stats.Jobs == 0 && sim.TryCitizen(resident.Id, out _), "utility shutdown");
                map[water] = new Tile { kind = Kind.Water, level = 1 };
                sim.Refresh();
                Check(map[site].jobs == slots && sim.TryCitizen(resident.Id, out _), "reactivation");
                map[site] = default;
                sim.Refresh();
                Check(sim.Stats.Jobs == sim.Stats.CivicJobs && sim.Stats.Employed == sim.Stats.CivicJobs && !sim.TryWorker(site, 0, out _) &&
                      !sim.TryCitizen(resident.Id, out _), "demolition");
            }

            var geometry = new Geo();
            int maxFine=0, maxFar=0;
            for(int tier=0; tier<=3; tier++)
            for(int level=1; level<=5; level++)
            {
                var t = new Tile { kind = Kind.Homes, design = 4, level = level, income = tier };
                geometry.Clear();
                geometry.low=false;
                Architecture.Draw(geometry,t,73+level);
                int fine=geometry.Count;
                float high=geometry.TopSince(0);
                geometry.Clear();
                geometry.low=true;
                Architecture.Draw(geometry,t,73+level);
                maxFine=Math.Max(fine,maxFine);
                maxFar=Math.Max(geometry.Count,maxFar);
                Check(high>12 && Mathf.Abs(high-geometry.TopSince(0))<1.4f && geometry.Count*3<fine,"distant building form");
            }
            Debug.Log($"Haven mixed-use checks passed. Dual occupancy, jobs, taxes, service cuts, demolition. Vertices at most {maxFine} close and {maxFar} distant across test cases.");
        }
    }
}
