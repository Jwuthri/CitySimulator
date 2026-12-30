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
            n.Generation+=p;n.Supply+=w;
            for(int j=0;j<BuildingCount;j++){
                var t=Tiles[BuildingId(j)];
                if(!groups.Contains(t.group)||t.build==0||t.mapped)continue;
                n.PowerLoad+=Catalog.PowerLoad(t);n.WaterLoad+=Catalog.WaterLoad(t);
                if(t.kind==Kind.Power)n.Generation+=Catalog.Supply(t);
                if(t.kind==Kind.Water)n.Supply+=Catalog.Supply(t);
            }
            n.Demand=n.Measure(State.Rates);n.ResetOpenings();
            foreach(ulong key in Applicants(groups.Contains)){
                int id=(int)(uint)key;
                n.Admit(key,Tiles[id],ShareAt(id,Tiles[id].group),OfferFor(id,Tiles[id],Tiles[id].group,n),out _);
            }
            return n;
        }
    }
    public sealed partial class Mayor {
        int committedCount,afterCount,pAfter,wAfter;
        Permit[] afterPermit;
        Haven.Network selectedMarket;
        bool IncludesWorks=>works.active&&orderQuote.error==null&&orderQuote.price>0;
        int QuoteStarts=>IncludesWorks?afterCount:likelyStarts;
        Permit QuotePermit(int i)=>IncludesWorks?afterPermit[i]:permitList[i];
        Permit PlannedPermit(ref Haven.Network n,ZoneDemand share,Tile t,int id,out int room){
            t.connected=true;t.level=1;
            t.power=n.PowerCoverage==100;t.water=n.WaterCoverage==100;
            int demand=n.DemandFor(t,share);
            var offer=sim.Offer(id,t,ServiceGroup(t,Footprint.At(id,t)),n,demand);
            room=offer==Permit.Ready&&n.CanReserve(demand)?n.openings.Reserve(t,id,false):0;
            return CitySim.CheckPermit(t,0,n,demand,room,offer);
        }
        static bool Eligible(Permit p)=>p==Permit.Ready||p==Permit.Review;
        void ForecastWorks(List<int> order){
            var o=orderQuote;
            afterPermit=permitList.ToArray();afterCount=committedCount=0;
            pAfter=wAfter=0;
            for(int pass=0;pass<2;pass++){
                bool proposed=pass==1&&o.error==null;
                var models=new Dictionary<int,Haven.Network>();
                foreach(int j in order){
                    int group=PlanGrid(j);
                    if(group==0)continue;
                    bool combine=proposed&&o.groups.Contains(group);
                    int key=combine?selectedGrid:group;
                    if(!models.TryGetValue(key,out var n))
                        n=sim.ForecastGrid(combine?o.groups:new HashSet<int>{group},combine?o.p:0,combine?o.w:0);
                    if(pass==1&&j==rowIndex)selectedMarket=n;
                    var t=reviewTiles[j];t.level=1;
                    var permit=PlannedPermit(ref n,sim.ShareAt(RowId(j),group),t,RowId(j),out int room);
                    if(pass==1&&IncludesWorks&&j==rowIndex)selectedRoom=room;
                    if(pass==0){if(Eligible(permit))committedCount++;}
                    else{
                        afterPermit[j]=permit;
                        if(Eligible(permit))afterCount++;
                        if(combine){
                            if(!models.ContainsKey(key)){pAfter=n.Generation-n.PowerLoad;wAfter=n.Supply-n.WaterLoad;}
                            pAfter-=Catalog.PowerLoad(t);wAfter-=Catalog.WaterLoad(t);
                        }
                    }
                    models[key]=n;
                }
            }
        }
        void WorksForecast(float x,float y){
            Txt(R(x,y,300,23),$"Power {pAfter:+#;-#;0}   ·   Water {wAfter:+#;-#;0}   after build",13,pAfter<0||wAfter<0?ErrorInk:TypeInk,true);
            Txt(R(x,y+25,300,23),$"Eligible   {likelyStarts} now   /   {committedCount} funded   /   {afterCount} with works",13,AccentInk,true);
            string reason=QuotePermit(rowIndex) switch{
                Permit.Review=>"2-day review",Permit.Size=>"Too large",Permit.Both=>"No utilities",_=>Short(QuotePermit(rowIndex))};
            Txt(R(x,y+50,300,23),$"Lot {rowIndex+1} · {reason}   ·   Works {orderQuote.delay} days",13,TypeInk);
        }
    }
}
