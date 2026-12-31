using Unity.Mathematics;

namespace Haven
{
    // Same ordering in the Burst job and the planning preview. Capacity runs
    // out in ring order, including when the origin lies between two lots.
    internal struct ServiceRing
    {
        readonly int size,cx,cz,radius;
        int ring,dx,dz;

        internal ServiceRing(int size,int address,Tile station,bool outreach){
            this.size=size;
            cx=2*(address%size-station.west)+station.Width-1;
            cz=2*(address/size-station.south)+station.Depth-1;
            radius=Catalog.Reach(station,outreach);
            ring=1;dx=dz=-1;
        }

        internal bool Next(out int id){
            while(ring<=radius){
                int x=cx/2+dx,z=cz/2+dz;
                dx+=math.abs(dz)==ring?1:2*ring;
                if(dx>ring){
                    if(++dz>ring)dz=-(++ring);
                    dx=-ring;
                }
                if((uint)x>=size||(uint)z>=size||!Catalog.InRange(x*2-cx,z*2-cz,radius))continue;
                id=z*size+x;
                return true;
            }
            id=-1;
            return false;
        }
    }

    public sealed partial class CitySim
    {
        internal int DraftGroup(Tile plan,Footprint box,out int front){
            var access=plan.parcel.Active?sites[plan.parcel.street]:SiteAccess(box);
            if(!plan.parcel.Active&&box.Area==1&&Tiles[box.Address].land==Land.Ridge&&
                EarthField.For(Tiles).grades.ContainsKey(box.Address)){
                int street=TerraceFront(box.Address);
                if(street>=0)access=new Site{Front=street,Depth=1,Group=sites[street].Group};
            }
            if(plan.kind==Kind.Homes&&!plan.parcel.Active&&!plan.mapped&&access.Depth!=1)
                access=new Site{Front=-1};
            front=plan.parcel.Active?plan.parcel.street:access.Front;
            return access.Group;
        }

        // A new lot is evaluated at age zero. Existing connections and reserve
        // describe this snapshot, before the proposed tenants move in.
        internal Permit SurveyPermit(Tile plan,Footprint box,out int demand,out int front)=>
            SurveyPermit(plan,box,out demand,out front,out _,null);
        internal Permit SurveyPermit(Tile plan,Footprint box,out int demand,out int front,out int openings,
            System.Collections.Generic.Dictionary<int,ZoneDemand> row){
            int group=DraftGroup(plan,box,out front);
            var district=networks[group];
            plan.connected=group!=0;
            plan.power=district.PowerCoverage==100;
            plan.water=district.WaterCoverage==100;
            demand=plan.connected?DemandAt(box.Address,group,plan):0;
            openings=0;
            var offer=Offer(box.Address,plan,group,district,demand);
            if(offer==Permit.Ready && plan.connected && district.CanReserve(demand)){
                var pool=district.openings;
                if(row!=null && row.TryGetValue(group,out var remaining))pool=remaining;
                openings=pool.Reserve(plan,box.Address,false);
                if(row!=null)row[group]=pool;
            }
            return CheckPermit(plan,0,district,demand,openings,offer);
        }

        internal int SiteCustomers(int group)=>group<=0?0:networks[group].Population;

        internal void SiteSupply(int group,out int power,out int water){
            var district=networks[group];
            power=district.Generation-district.PowerLoad;
            water=district.Supply-district.WaterLoad;
        }

        internal int VehicleGroup(int street)=>Journey.VehicleGroup(street,sites,map);
        internal bool ServiceRoute(int source,int target){
            int district=VehicleGroup(Frontage(source));
            return district!=0&&VehicleGroup(Frontage(target))==district;
        }

        // Only the affected channel and network need replay. Insert the
        // candidate in the same address order used by NetworkJob. The caller
        // owns the scratch buffer. No change to residents, jobs or the ledger.
        internal void ProjectCoverage(int address,Tile candidate,int[] supplied,bool outreach,int? candidateFront=null){
            int n=BuildingCount;
            for(int j=0;j<n;j++)supplied[BuildingId(j)]=0;
            bool pending=true;
            for(int j=0;j<n||pending;){
                int id=j<n?BuildingId(j):int.MaxValue;
                Tile station;
                if(pending&&address<=id){
                    if(address==id)j++;
                    id=address;station=candidate;pending=false;
                }else{
                    station=Tiles[id];j++;
                    if(station.kind!=candidate.kind||station.group!=candidate.group)continue;
                }
                int front=id==address&&candidateFront.HasValue?candidateFront.Value:Frontage(id);
                int district=VehicleGroup(front);
                if(district==0)continue;
                int left=Catalog.ReadyCapacity(station);
                var ring=new ServiceRing(size,id,station,outreach);
                while(left>0&&ring.Next(out int target)){
                    ref var lot=ref Tiles[target];
                    if(lot.group!=station.group)continue;
                    int take=math.min(left,Catalog.ServiceDemand(lot,station.kind)-supplied[target]);
                    if(take<=0||VehicleGroup(Frontage(target))!=district)continue;
                    supplied[target]+=take;
                    left-=take;
                }
            }
        }
    }
}
