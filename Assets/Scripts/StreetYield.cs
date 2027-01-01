using System;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace Haven {
    public sealed partial class Mayor {
        struct StreetYield {
            internal int eligible,funded,ceiling,blocked;
            internal Permit reason;
            internal long land;
            internal int unknown;
            internal string Gap(int cost)=>ceiling<cost?"Even full occupancy falls short":
                eligible<cost?"Needs more eligible lots":cost<=0?"No new upkeep":
                $"Cover upkeep at {((long)cost*100+eligible-1)/eligible}% of tax";
        }
        StreetYield? stageYield;
        // Opening wave only. Count each applicant once within its connected
        // network. The low end is zero because a local move can displace tax.
        StreetYield ProjectStreet(WorkOrder order){
            var rates=wallet.Rates;
            var grants=new Dictionary<int,int>();
            var sequence=new List<int>();
            for(int i=0;i<reviewTiles.Count;i++)sequence.Add(i);
            sequence.Sort((a,b)=>RowRank(a).CompareTo(RowRank(b)));
            int Group(int i){
                int group=PlanGrid(i);
                return works.active&&order!=null&&order.groups.Contains(group)?selectedGrid:group;
            }
            var plans=new List<(Tile t,int group,int homes,int jobs)>();
            var rounds=new Dictionary<int,CitySim.Round>();
            int blocked=-1;Permit reason=Permit.Road;
            long full=0,likely=0,land=0;int unknown=0;
            // Use local completed land as a comparable for unassessed titles.
            var values=new Dictionary<int,(long total,int area)>();
            for(int j=0;j<sim.BuildingCount;j++){
                var at=tiles[sim.BuildingId(j)];
                long amount=CityStats.Assessment(at);
                if(amount==0)continue;
                var v=values.GetValueOrDefault(at.group);
                values[at.group]=(v.total+amount,v.area+(at.parcel.Active?at.parcel.area:at.Area*Grid.Size*Grid.Size));
            }
            long Revenue(Tile t,int residents,int jobs){
                int highest=0;
                if(t.kind==Kind.Homes)for(int b=0;b<3;b++)
                    if((ZoneDemand.Bands(t)&(1<<b))!=0)highest=Max(highest,rates[b]);
                var bands=new TaxBands();
                if(jobs>0)bands.AddBusiness(t,jobs*(Catalog.Mixed(t)?Catalog.ShopTaxYield(t):Catalog.TaxYield(t)));
                long sum=(long)residents*highest*Catalog.TaxYield(t);
                for(int b=3;b<9;b++)sum+=(long)bands[b]*rates[b];
                return sum;
            }
            foreach(int i in sequence){
                int id=RowId(i),g=Group(i),original=PlanGrid(i);
                var t=reviewTiles[i];
                t.level=1;
                int homes=t.kind==Kind.Homes?Catalog.Capacity(t):0;
                int jobs=Catalog.JobCapacity(t);
                full+=Revenue(t,homes,jobs);
                bool merged=works.active&&order!=null&&order.groups.Contains(original);
                if(g==0){if(blocked<0)blocked=id;continue;}
                if(!rounds.TryGetValue(g,out var round)){
                    round=rounds[g]=sim.StartRound(g,merged?order.groups:null,merged?order.p:0,merged?order.w:0,true);
                    var net=round.net;
                    grants[g]=net.Jobs;
                }
                var lot=reviewTiles[i];
                var share=sim.ShareAt(id,original);
                ulong rank=ZoneDemand.Rank(lot,id,share);
                sim.Before(round,rank);
                ref var n=ref round.net;
                lot.connected=true;lot.power=n.PowerCoverage==100;lot.water=n.WaterCoverage==100;
                int demand=n.DemandFor(lot,share);
                var offer=sim.Offer(id,lot,original,n,demand);
                n.Admit(rank,lot,share,offer,out int room);
                var permit=CitySim.CheckPermit(lot,0,n,demand,room,offer);
                if(!Eligible(permit)){
                    if(blocked<0){blocked=id;reason=permit;}
                    continue;
                }
                if(CityStats.Assessment(tiles[id])==0){
                    var projected=t;projected.build=0;
                    if(values.TryGetValue(original,out var v))projected.value=(int)(v.total/v.area);
                    if(projected.value>0)land+=CityStats.Assessment(projected);else unknown++;
                }
                int shareOfLot=Clamp(demand,0,100);
                int take=Min(room,CitySim.OpeningSize(lot))*shareOfLot/100;
                if(homes>0)homes=Min(homes,take);else jobs=Min(jobs,take);
                grants[g]+=jobs;
                plans.Add((t,g,homes,jobs));
            }
            var workers=new Dictionary<int,int>();
            foreach(var pair in rounds){
                int g=pair.Key;
                int count=0;
                if(works.active&&order!=null&&order.groups.Contains(g)){
                    foreach(int source in order.groups)count+=sim.LocalApplicants(source);
                }else count=sim.LocalApplicants(g);
                workers[g]=count;
                var net=pair.Value.net;
                grants[g]=Max(0,Haven.Network.SupplyTarget(net.Population,grants[g]).x-net.Population);
            }
            foreach(var p in plans){
                int residents=Min(p.homes,grants[p.group]);
                grants[p.group]-=residents;
                workers[p.group]+=Haven.Network.Workers(residents);
                likely+=Revenue(p.t,residents,0);
            }
            // Keep funded municipal vacancies out of the pool available to firms
            // in that scenario. Never reserve the same expanded yard twice.
            var funded=new Dictionary<int,int>(workers);
            if(order!=null&&workers.ContainsKey(selectedGrid))
                for(int j=0;j<order.crewCount;j++)if(order.candidates[j].Work<0)
                    workers[selectedGrid]=Max(0,workers[selectedGrid]-1);
            void Reserve(Tile t,int g){
                if(!Catalog.StaffLimited(t)||!funded.ContainsKey(g))return;
                funded[g]=Max(0,funded[g]-Max(0,Catalog.JobCapacity(t)-t.jobs));
            }
            bool linked=works.active&&order!=null;
            for(int i=0;i<sim.BuildingCount;i++){
                int id=sim.BuildingId(i);var t=tiles[id];
                if(t.mapped||!Catalog.StaffLimited(t)||linked&&order.services.Exists(s=>s.id==id))continue;
                Reserve(t,linked&&order.groups.Contains(t.group)?selectedGrid:t.group);
            }
            if(linked)foreach(var s in order.services)Reserve(s.model,selectedGrid);
            long staffed=likely;
            foreach(var p in plans){
                int hired=Min(p.jobs,workers[p.group]),remaining=Min(p.jobs,funded[p.group]);
                workers[p.group]-=hired;funded[p.group]-=remaining;
                likely+=Revenue(p.t,0,hired);
                staffed+=Revenue(p.t,0,remaining);
            }
            return new StreetYield{land=land,unknown=unknown,eligible=(int)((likely+199)/200),funded=(int)((staffed+199)/200),
                ceiling=(int)((full+199)/200),blocked=blocked,reason=reason};
        }
        StreetYield SelectionYield=>stageYield??=ProjectStreet(orderQuote);
    }
}
