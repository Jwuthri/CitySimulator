using Unity.Mathematics;

namespace Haven
{
    internal struct ConstructionDemand
    {
        internal ZoneDemand demandAtCapacity;
        internal int projects,demand,capacity,served;
        internal long backlog;
        // Component order follows the four dials. Homes use places for
        // residents. Businesses use positions. Never add those units together.
        internal int4 supply,occupied,building,target,plannedTarget;
        internal int4 Gap=>supply-target;
        internal int4 PlannedGap=>supply+building-plannedTarget;
        internal void AddSupply(Tile t){
            if(t.level<=0||!Grid.Zoned(t.kind))return;
            bool underway=t.build>0;
            if(!underway&&(!t.power||!t.water||!t.connected))return;
            if(t.kind==Kind.Homes){
                int places=Catalog.Capacity(t);
                if(underway)building.x+=places;
                else{supply.x+=places;occupied.x+=t.people;}
                if(!Catalog.Mixed(t))return;
            }
            int k=t.kind==Kind.Industry?3:Catalog.Office(t)?2:1;
            int posts=Catalog.JobCapacity(t);
            if(underway)building[k]+=posts;
            else{supply[k]+=posts;occupied[k]+=Catalog.FilledJobs(t);}
        }
        internal void Balance(int population,GroupMarket groups=default){
            population+=(groups.purchases-100*groups.People)/100;
            int jobs=math.csum(supply.yzw);
            target=Network.SupplyTarget(population,jobs);
            plannedTarget=Network.SupplyTarget(population+building.x,jobs+math.csum(building.yzw));
        }
        internal int Group(int i)=>i<3?demandAtCapacity.Homes[i]:i<5?demandAtCapacity.Shops[i-3]:
            i<7?demandAtCapacity.Offices[i-5]:demandAtCapacity.Industry[i-7];
        internal int Dial(int i)=>i==0?math.csum(demandAtCapacity.Homes)/3:i==1?math.csum(demandAtCapacity.Shops)/2:
            i==2?math.csum(demandAtCapacity.Offices)/2:math.csum(demandAtCapacity.Industry)/2;
    }
    public sealed partial class CitySim
    {
        ConstructionDemand pipeline;
        int pipelineRevision=-1;
        // Reuse the permit equations, changing only supply committed to
        // construction. This is a full-occupancy scenario, with taxes held fixed.
        internal ConstructionDemand Pipeline{
            get{
                if(pipelineRevision==Revision)return pipeline;
                var network=new Network();
                pipeline=default;
                for(int j=0;j<BuildingCount;j++){
                    var t=Tiles[BuildingId(j)];
                    if(t.kind==Kind.Waste)pipeline.capacity+=Catalog.ReadyCapacity(t);
                    if(!Grid.Zoned(t.kind))continue;
                    pipeline.demand+=Catalog.ServiceDemand(t,Kind.Waste);
                    pipeline.served+=t.coverage.x;
                    pipeline.backlog+=t.refuse;
                    if(t.level==0)continue;
                    pipeline.AddSupply(t);
                    bool building=t.build>0;
                    if(building){
                        pipeline.projects++;
                        if(t.kind==Kind.Homes)t.people=Catalog.Capacity(t);
                    }
                    if(t.kind==Kind.Homes){
                        network.AddHomes(t);
                        if(!building)network.Groups.Add(sites[BuildingId(j)].Groups);
                    }
                    if((building||t.power&&t.water)&&(t.kind!=Kind.Homes||Catalog.Mixed(t)))
                        network.AddJobs(t,Catalog.JobCapacity(t));
                }
                pipeline.Balance(Stats.Population,network.Groups);
                pipeline.demandAtCapacity=pipeline.projects==0?Stats.Demand:network.Measure(State.Rates);
                pipelineRevision=Revision;
                return pipeline;
            }
        }
    }

    public sealed partial class Mayor
    {
        int utilityMask=-1;
        void CheckUtilityLimits(){
            var s=sim.Stats;var p=sim.Pipeline;
            static bool Tight(int used,int cap)=>used>0&&(long)used*10>=9L*cap;
            int active=(Tight(s.PowerUsed,s.PowerCapacity)?1:0)|(Tight(s.WaterUsed,s.WaterCapacity)?2:0)|(Tight(p.demand,p.capacity)?4:0);
            int crossed=utilityMask<0?active:active&~utilityMask;
            utilityMask=active;
            if(crossed==0)return;
            string warning="";
            if((crossed&1)!=0)warning+="  Electricity";
            if((crossed&2)!=0)warning+="  Water";
            if((crossed&4)!=0)warning+="  Waste";
            Notify("At or above 90% capacity   ·"+warning);
        }
    }
}
