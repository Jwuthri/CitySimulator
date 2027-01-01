using System.Collections.Generic;

namespace Haven
{
    // The simulation and the construction inspector use the same permit conditions.
    public enum Growth { Eligible, Limit, Access, Reserve, Mood, Demand, Occupancy, Return, Renewal }
    public enum Permit { Ready, Road, Both, Power, Water, Demand, Review, Size, Staff, Customers, Costs, Failures, Credit }
    public enum BuildingIssue { Road, Both, Power, Water, School, Clinic, Parking, Jobs, Staff, Waste, Police, Fire }

    public sealed partial class CitySim
    {
        internal const int DemandFloor = 8, ReviewDays = 2;
        internal int Revision { get; private set; }

        // The simulation starts at the first check. Inspectors may ask for
        // subsequent failures without reimplementing the thresholds.
        internal static Growth GrowthCheck(Tile t,int level,bool supplied,bool room,int demand,bool pays,Growth after=Growth.Eligible){
            if(after==Growth.Eligible&&t.condition.Active)return Growth.Renewal;
            if(after<Growth.Limit&&level>=t.potential)return Growth.Limit;
            if(after<Growth.Access&&!supplied)return Growth.Access;
            if(after<Growth.Reserve&&!room)return Growth.Reserve;
            if(after<Growth.Mood&&t.mood<60)return Growth.Mood;
            if(after<Growth.Demand&&demand<30)return Growth.Demand;
            if(after<Growth.Occupancy&&t.people*10<7*Catalog.Capacity(t))return Growth.Occupancy;
            if(after<Growth.Return&&!pays)return Growth.Return;
            return Growth.Eligible;
        }
        public Growth NextLevel(int id,out int demand)=>NextConstraint(id,out demand,Growth.Eligible);
        internal Growth NextConstraint(int id,out int demand,Growth after){
            Tile t=Tiles[id];Network n=networks[t.group];
            demand=DemandAt(id,t.group,t);
            return GrowthCheck(t,t.level,t.connected&&t.power&&t.water,
                n.Generation>n.PowerLoad&&n.Supply>n.WaterLoad,demand,UpgradeFor(id,demand).Pays,after);
        }

        internal static Permit CheckPermit(Tile lot, int age, Network district, int demand, int openings, Permit offer)
        {
            if (!lot.connected) return Permit.Road;
            bool power = lot.power && district.Generation > district.PowerLoad;
            bool water = lot.water && district.Supply > district.WaterLoad;
            if (!power && !water) return Permit.Both;
            if (!power) return Permit.Power;
            if (!water) return Permit.Water;
            if (demand < DemandFloor) return Permit.Demand;
            if (offer!=Permit.Ready) return offer;
            if (OpeningSize(lot)>openings) return Permit.Size;
            return age < ReviewDays ? Permit.Review : Permit.Ready;
        }

        public Permit WaitingOn(int id, out int demand)
        {
            Tile t = Tiles[id];
            Network district = networks[t.group];
            demand = DemandAt(id,t.group,t);
            return CheckPermit(t, t.age, district, demand, Openings(id), Offer(id,t,t.group,district,demand));
        }

        internal int JobSeekersAt(int address){
            int lo=0,hi=BuildingCount-1;
            while(lo<=hi){
                int mid=(lo+hi)/2,id=BuildingId(mid);
                if(id==address)return dailyStaff[mid].SeekingWork;
                if(id<address)lo=mid+1;else hi=mid-1;
            }
            return 0;
        }

        readonly HashSet<int> serviceBlocks=new(),wasteBlocks=new();

        // One primary issue per finished address. Resolve access and actual outages
        // before reporting their effects on hiring. A full grid can still serve
        // today's occupants even when CheckPermit would refuse another building.
        public void ReadProblems(List<(int lot, BuildingIssue issue, int amount)> result,
            IReadOnlyDictionary<int,int> missedParking = null)
        {
            result.Clear();
            serviceBlocks.Clear();wasteBlocks.Clear();
            int n = BuildingCount;
            for (int j = 0; j < n; j++)
            {
                int id = BuildingId(j);
                ref var t = ref Tiles[id];
                if (t.build > 0 || Catalog.Funding(t)==0 || Grid.Zoned(t.kind) && t.level == 0) continue;
                int prior=result.Count;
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
                if(!Grid.Zoned(t.kind))continue;
                // A waste warning must not hide a patrol or fire shortage.
                // Without a street no truck can call, so the lost street says it all.
                int block=id/size/6*size+id%size/6;
                int missedWaste=Catalog.ServiceDemand(t,Kind.Waste)-t.coverage.x;
                if(t.connected&&(missedWaste>0||t.refuse>0)&&wasteBlocks.Add(block))
                    result.Add((id,BuildingIssue.Waste,System.Math.Max(missedWaste,t.refuse)));
                if(prior!=result.Count||serviceBlocks.Contains(block))continue;
                for(int offset=0;offset<2;offset++){
                    int channel=1+(id+offset)%2;
                    int gap=Catalog.ServiceDemand(t,(Kind)((int)Kind.Waste+channel))-t.coverage[channel];
                    if(gap<=0)continue;
                    result.Add((id,(BuildingIssue)((int)BuildingIssue.Waste+channel),gap));
                    serviceBlocks.Add(block);
                    break;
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
