using System.Collections.Generic;

namespace Haven
{
    // The simulation and the construction inspector use the same permit conditions.
    public enum Permit { Ready, Road, Both, Power, Water, Demand, Review }

    public sealed partial class CitySim
    {
        internal const int DemandFloor = 8, ReviewDays = 2;
        internal int Revision { get; private set; }

        internal static Permit CheckPermit(Tile lot, int age, Network district, int demand)
        {
            if (!lot.connected) return Permit.Road;
            bool power = lot.power && district.Generation > district.PowerLoad;
            bool water = lot.water && district.Supply > district.WaterLoad;
            if (!power && !water) return Permit.Both;
            if (!power) return Permit.Power;
            if (!water) return Permit.Water;
            if (demand < DemandFloor) return Permit.Demand;
            return age < ReviewDays ? Permit.Review : Permit.Ready;
        }

        public Permit WaitingOn(int id, out int demand)
        {
            Tile t = Tiles[id];
            Network district = networks[t.group];
            demand = district.Demand(t.kind, State.Tax);
            return CheckPermit(t, t.age, district, demand);
        }

        // Visit occupied parcels only. The two lists retain their capacity across edits.
        public void ReadProjects(List<int> building, List<int> waiting)
        {
            building.Clear();
            waiting.Clear();
            int n = counts[0];
            for (int j = 0; j < n; j++)
            {
                int id = active[j];
                ref var t = ref Tiles[id];
                if (t.build > 0) building.Add(id);
                else if (t.level == 0 && Grid.Zoned(t.kind)) waiting.Add(id);
            }
        }
    }
}
