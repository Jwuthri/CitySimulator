using System.Collections.Generic;

namespace Haven
{
    // The simulation and the construction inspector use the same permit conditions.
    public enum Permit { Ready, Road, Both, Power, Water, Demand, Review }
    public enum BuildingIssue { Road, Both, Power, Water, School, Clinic, Parking, Jobs, Staff }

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
            demand = district.Demand(t.kind, State.Rates.For(t));
            return CheckPermit(t, t.age, district, demand);
        }

        // One primary issue per finished address. Resolve access and actual outages
        // before reporting their effects on hiring. A full grid can still serve
        // today's occupants even when CheckPermit would refuse another building.
        public void ReadProblems(List<(int lot, BuildingIssue issue, int amount)> result,
            IReadOnlyDictionary<int,int> missedParking = null)
        {
            result.Clear();
            int n = BuildingCount;
            for (int j = 0; j < n; j++)
            {
                int id = BuildingId(j);
                ref var t = ref Tiles[id];
                if (t.build > 0 || Catalog.Funding(t)==0 || Grid.Zoned(t.kind) && t.level == 0) continue;
                if (!t.connected) result.Add((id, BuildingIssue.Road, 0));
                else if (t.kind == Kind.Parking) continue;
                else if (!t.power || !t.water)
                    result.Add((id, t.power ? BuildingIssue.Water : t.water ? BuildingIssue.Power : BuildingIssue.Both, 0));
                else if (t.kind == Kind.School && dailyStaff[j].TurnedAway > 0)
                    result.Add((id, BuildingIssue.School, dailyStaff[j].TurnedAway));
                else if (t.kind == Kind.Clinic && dailyStaff[j].Late > 0)
                    result.Add((id, BuildingIssue.Clinic, dailyStaff[j].Late));
                else if (missedParking != null && missedParking.TryGetValue(id, out int missed) && missed > 0)
                    result.Add((id, BuildingIssue.Parking, missed));
                else if (t.kind == Kind.Homes && dailyStaff[j].SeekingWork > 0)
                    result.Add((id, BuildingIssue.Jobs, dailyStaff[j].SeekingWork));
                else if (t.kind != Kind.Homes || Catalog.Mixed(t))
                {
                    var report = Report(id);
                    var crew = report.Crew;
                    // Leave normal turnover to the workforce panel.
                    if (!report.Bankrupt && crew.Positions > 0 && crew.Vacancies * 2 >= crew.Positions)
                        result.Add((id, BuildingIssue.Staff, crew.Vacancies));
                }
            }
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
                else if (Catalog.ForSale(t)) waiting.Add(id);
            }
        }
    }
}
