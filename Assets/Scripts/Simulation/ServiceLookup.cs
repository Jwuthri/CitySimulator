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
            if (kind == Kind.School)
            {
                // A full catchment school can send the whole household
                // elsewhere. Prefer it only when at least one child attends.
                int alternate = -1;
                for (int slot = 0; TryResident(lot, slot, out var pupil); slot++)
                {
                    if (pupil.School < 0) continue;
                    if (pupil.School == site.SchoolId) return pupil.School;
                    if (alternate < 0) alternate = pupil.School;
                }
                return alternate >= 0 ? alternate : site.SchoolId;
            }
            if (kind == Kind.Clinic) return site.ClinicAddress - 1;
            if (kind == Kind.Park) return site.Park > 0 ? site.ParkId : -1;

            if (kind != Kind.Power && kind != Kind.Water) return -1;

            int cx = lot % size, cy = lot / size;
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
                if (Catalog.Supply(candidate) == 0) continue;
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
