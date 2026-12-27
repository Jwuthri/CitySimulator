namespace Haven
{
    public sealed partial class CitySim
    {
        /// <summary>
        /// Find the service location for an inspector click. A negative result means
        /// there is no reachable on-map provider. Utilities pool their production,
        /// so the closest contributing plant is a representative of the district.
        /// </summary>
        internal int Provider(int lot, Kind kind)
        {
            if (!map.IsCreated || (uint)lot >= (uint)map.Length) return -1;
            Site site = sites[lot];
            if (kind == Kind.Road) return site.Front;
            if (site.Group == 0) return -1;

            // Use the same destinations as the resident schedule. A park can
            // improve nearby scenery across a district boundary with no route.
            if (kind == Kind.School) return site.School > 0 ? site.SchoolId : -1;
            if (kind == Kind.Park) return site.Park > 0 ? site.ParkId : -1;

            bool clinic = kind == Kind.Clinic;
            if (!clinic && kind != Kind.Power && kind != Kind.Water) return -1;
            // NetworkJob only applies clinic influence if power and water
            // coverage both reach 60%. Individual rotating outages are separate.
            if (clinic && site.Clinic == 0) return -1;

            int cx = lot % size, cy = lot / size;
            int extra = State.Outreach ? 5 : 0;
            int closest = -1, best = int.MaxValue;
            // The building list is sorted by tile ID, which also breaks ties.
            // Inherited utility mains contribute capacity without a building.
            int count = counts[4];
            for (int j = 0; j < count; j++)
            {
                int id = buildings[j];
                Tile candidate = map[id];
                if (candidate.kind != kind || candidate.build > 0 || candidate.group != site.Group) continue;
                int dx = 2*(id % size - candidate.west - cx) + candidate.Width - 1;
                int dy = 2*(id / size - candidate.south - cy) + candidate.Depth - 1;
                int distance = dx * dx + dy * dy;
                if (distance >= best) continue;
                if (clinic)
                {
                    int radius = Catalog.Radius(candidate) + extra;
                    if (!Catalog.InRange(dx,dy,radius)) continue;
                }
                else if (Catalog.Supply(candidate) == 0) continue;
                best = distance;
                closest = id;
                if (best == 0) break;
            }
            return closest;
        }

        /// <summary>Load and available supply on the lot's own utility network, including inherited mains.</summary>
        internal void CapacityAt(int lot, Kind kind, out int used, out int supplied)
        {
            used = supplied = 0;
            if (!map.IsCreated || (uint)lot >= (uint)map.Length) return;
            int group = sites[lot].Group;
            if (group == 0) return;
            Network net = networks[group];
            if (kind == Kind.Power)
            {
                used = net.PowerLoad;
                supplied = net.Generation;
            }
            else if (kind == Kind.Water)
            {
                used = net.WaterLoad;
                supplied = net.Supply;
            }
        }
    }
}
