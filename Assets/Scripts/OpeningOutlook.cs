using System.Collections.Generic;
using static Haven.Grid;

namespace Haven {
    internal partial struct Network {
        internal void MergeServiceArea(Network n){
            Generation+=n.Generation;Supply+=n.Supply;PowerLoad+=n.PowerLoad;WaterLoad+=n.WaterLoad;
            Population+=n.Population;residents+=n.residents;Shops+=n.Shops;Offices+=n.Offices;Industry+=n.Industry;
            advancedShops+=n.advancedShops;advancedOffices+=n.advancedOffices;advancedIndustry+=n.advancedIndustry;
        }
    }
    public sealed partial class CitySim {
        internal ZoneDemand RemainingDemand(int group)=>networks[group].openings;

        // Everyone asking for an opening, in the order the daily pass admits them.
        List<ulong> Applicants(System.Predicate<int> member,int except=-1){
            var queue=new List<ulong>();
            for(int j=0;j<BuildingCount;j++){
                int id=BuildingId(j);var t=Tiles[id];
                if(id==except||t.group==0||!Zoned(t.kind)||t.build==0&&t.level>0||!member(t.group))continue;
                queue.Add(ZoneDemand.Rank(t,id,ShareAt(id,t.group)));
            }
            queue.Sort();
            return queue;
        }

        // Replay a frozen market. Existing construction and older applicants
        // keep their priority even if a road merges two service areas.
        internal Network ForecastGrid(HashSet<int> groups,int p,int w){
            var n=new Network();
            foreach(int g in groups)if(g!=0)n.MergeServiceArea(networks[g]);
            // A net consumer on a bare street creates load, never negative generation.
            if(p<0)n.PowerLoad-=p;else n.Generation+=p;
            if(w<0)n.WaterLoad-=w;else n.Supply+=w;
            for(int j=0;j<BuildingCount;j++){
                var t=Tiles[BuildingId(j)];
                if(!groups.Contains(t.group)||t.build==0||t.mapped)continue;
                n.PowerLoad+=Catalog.PowerLoad(t);n.WaterLoad+=Catalog.WaterLoad(t);
                if(t.kind==Kind.Power)n.Generation+=Catalog.Supply(t);
                if(t.kind==Kind.Water)n.Supply+=Catalog.Supply(t);
            }
            n.Demand=n.Measure(State.Rates);n.ResetOpenings();
            return n;
        }

        internal ulong Priority(int id,Tile t,int group)=>ZoneDemand.Rank(t,id,ShareAt(id,group));
        // Merge new offers into the live queue without changing the simulation.
        // Cache only the applicant keys. Every drag starts with fresh balances.
        readonly Dictionary<int,List<ulong>> rankedGroups=new();
        int rankedRevision=-1;
        internal sealed class Round {
            internal Network net;
            internal List<ulong> queue;
            internal int cursor;
        }
        internal Round StartRound(int group,HashSet<int> joined=null,int p=0,int w=0,bool funded=false){
            if(rankedRevision!=Revision){rankedGroups.Clear();rankedRevision=Revision;}
            List<ulong> queue;
            if(joined!=null)queue=Applicants(joined.Contains);
            else if(!rankedGroups.TryGetValue(group,out queue))rankedGroups[group]=queue=Applicants(g=>g==group);
            var net=funded?ForecastGrid(joined??new HashSet<int>{group},p,w):networks[group];
            net.ResetOpenings();
            return new Round{net=net,queue=queue};
        }
        internal void Before(Round round,ulong rank){
            while(round.cursor<round.queue.Count&&round.queue[round.cursor]<rank){
                ulong key=round.queue[round.cursor++];
                int id=(int)(uint)key;var t=Tiles[id];
                round.net.Admit(key,t,ShareAt(id,t.group),OfferFor(id,t,t.group,round.net),out _);
            }
        }
    }
    public sealed partial class Mayor {
        int committedCount,afterCount,pAfter,wAfter;
        Permit[] afterPermit;

        bool IncludesWorks=>works.active&&orderQuote.error==null&&(orderQuote.services.Count>0||orderQuote.road.Count>0);
        int QuoteStarts=>IncludesWorks?afterCount:likelyStarts;
        Permit QuotePermit(int i)=>IncludesWorks?afterPermit[i]:permitList[i];
        readonly Dictionary<int,CitySim.Round> drafts=new();
        int DraftGroup(Tile t,int id)=>sim.DraftGroup(t,Footprint.At(id,t),out _);
        ulong DraftRank(Tile t,int id)=>sim.Priority(id,t,DraftGroup(t,id));
        ulong RowRank(int i)=>DraftRank(reviewTiles[i],RowId(i));
        Permit DraftPermit(Tile t,Footprint box,out int demand,out int street,out int room,bool funded=false,bool proposed=false){
            int id=box.Address,group=sim.DraftGroup(t,box,out street);
            if(group==0){demand=room=0;return Permit.Road;}
            bool combine=proposed&&orderQuote.groups.Contains(group);
            int key=combine?selectedGrid:group;
            if(!drafts.TryGetValue(key,out var round)){
                drafts[key]=round=sim.StartRound(group,combine?orderQuote.groups:null,
                    combine?orderQuote.p:0,combine?orderQuote.w:0,funded);
                if(combine){pAfter=round.net.Generation-round.net.PowerLoad;wAfter=round.net.Supply-round.net.WaterLoad;}
            }
            var share=sim.ShareAt(id,group);
            ulong rank=ZoneDemand.Rank(t,id,share);
            sim.Before(round,rank);
            ref var n=ref round.net;
            t.connected=true;t.power=n.PowerCoverage==100;t.water=n.WaterCoverage==100;
            demand=n.DemandFor(t,share);
            var offer=sim.Offer(id,t,group,n,demand);
            n.Admit(rank,t,share,offer,out room);
            return CitySim.CheckPermit(t,0,n,demand,room,offer);
        }
        static bool Eligible(Permit p)=>p==Permit.Ready||p==Permit.Review;
        void ForecastWorks(List<int> order){
            var o=orderQuote;
            afterPermit=permitList.ToArray();afterCount=committedCount=0;
            pAfter=wAfter=0;
            for(int pass=0;pass<2;pass++){
                bool proposed=pass==1&&o.error==null;
                drafts.Clear();
                foreach(int j in order){
                    int group=PlanGrid(j);
                    if(group==0)continue;
                    var t=reviewTiles[j];
                    var permit=DraftPermit(t,Footprint.At(RowId(j),t),out _,out _,out int room,true,proposed);
                    if(pass==1&&IncludesWorks&&j==rowIndex)selectedRoom=room;
                    if(pass==0){if(Eligible(permit))committedCount++;}
                    else{
                        afterPermit[j]=permit;
                        if(Eligible(permit))afterCount++;
                        if(proposed&&o.groups.Contains(group)){
                            t.level=1;pAfter-=Catalog.PowerLoad(t);wAfter-=Catalog.WaterLoad(t);
                        }
                    }
                }
            }
            QuoteWaste(o);
            bool adjusted=works.active&&(works.powerBudget>0||works.waterBudget>0);
            if(blockTab==14||adjusted)MeasureUtilities();
            if(adjusted&&o.error==null){
                foreach(var site in o.services){
                    var t=site.model;
                    int k=t.kind==Kind.Power?0:t.kind==Kind.Water?1:-1;
                    if(k<0||(k==0?works.powerBudget:works.waterBudget) is 0 or 100)continue;
                    int day=tiles[site.id].kind==t.kind?0:Catalog.Duration(t);
                    int risk=utilityFit[k].Check(day,Catalog.Supply(t)).first;
                    if(risk>=0)rowError??=$"{t.kind} gap on day {risk} · review funding";
                }
            }
        }
        void WorksForecast(float x,float y){
            Txt(R(x,y,300,23),$"Power {pAfter:+#;-#;0}   ·   Water {wAfter:+#;-#;0}   after build",13,pAfter<0||wAfter<0?ErrorInk:TypeInk,true);
            Txt(R(x,y+25,300,23),$"Eligible   {likelyStarts} now   /   {committedCount} funded   /   {afterCount} with works",13,AccentInk,true);
            string reason=QuotePermit(rowIndex) switch{
                Permit.Review=>"2-day review",Permit.Size=>"Too large",Permit.Both=>"No utilities",_=>Short(QuotePermit(rowIndex))};
            Txt(R(x,y+46,300,22),$"Lot {rowIndex+1} · {reason}   ·   Staffed {Money(orderQuote.monthly+orderQuote.extraStaff)}/mo",13,TypeInk);
        }
    }
}
