using UnityEngine;
using System.Collections.Generic;
using static Haven.Grid;
namespace Haven {
    public sealed partial class Mayor {
        // One straight connection between existing streets and up to two
        // utility sites. Keep the survey separate from the live city.
        sealed class WorkPlan {
            internal int start=-1,end=-1,power=-1,water=-1,pSize=1,wSize=1;
            internal int pick,size=1;
            internal bool active;
        }
        sealed class WorkOrder {
            internal readonly List<(Footprint box,int id,Tile model,int cost)> services=new();
            internal readonly List<int> road=new();
            internal readonly HashSet<int> groups=new();
            internal int price,monthly,p,w,delay;
            internal string error;
            internal int RoadCost=>road.Count*Catalog.Price(Connector);
            internal static Tile Connector=>new Tile{kind=Kind.Road,level=1};
        }
        WorkPlan works=new();
        WorkOrder orderQuote=new();
        bool WorkConflict(int id){
            for(int j=0;j<reviewSites.Count;j++)
                if(gridReview?reviewBoxes[j].Contains(id):reviewSites[j].cells.Contains(id))return true;
            if(crossing!=null)foreach(var q in crossing.points)if(Promenade.Owner(q)==id)return true;
            return false;
        }
        WorkOrder SurveyWorks(){
            var o=new WorkOrder();
            o.groups.Add(selectedGrid);
            int Group(int id)=>sim.SiteGroup(new Footprint(id%N,id/N,1,1));
            if(selectedGrid==0)o.error="Select a lot with street access";
            if(works.start>=0){
                int a=works.start,b=works.end;
                if(b<0||a==b||a%N!=b%N&&a/N!=b/N||!StraightRoad(a)||!StraightRoad(b)){
                    o.error="Choose two aligned straight streets";return o;
                }
                if(Group(a)!=selectedGrid&&Group(b)!=selectedGrid){o.error="Start on the selected network";return o;}
                int step=(a%N==b%N?N:1)*(a<b?1:-1);
                o.groups.Add(Group(a));o.groups.Add(Group(b));
                for(int i=a+step;i!=b;i+=step){
                    var box=new Footprint(i%N,i/N,1,1);
                    if(CheckSite(box)!=null||WorkConflict(i)||tiles[i].district.historic||tiles[i].metroStop){
                        o.error="Keep the road and its frontage clear";return o;
                    }
                    o.road.Add(i);
                    for(int d=0;d<4;d++){
                        int id=EarthField.Next(i,d);
                        if(id>=0&&tiles[id].kind==Kind.Road)o.groups.Add(Group(id));
                    }
                }
                if(o.road.Count==0)o.error="Already connected";
                o.price=o.RoadCost;o.monthly=o.road.Count*Catalog.FullUpkeep(WorkOrder.Connector);
            }
            void Site(int at,Kind kind,int size){
                if(at<0||o.error!=null)return;
                int id=Footprint.Owner(tiles,at);
                var prior=tiles[id];bool expand=prior.kind==kind;
                if(expand&&(prior.mapped||prior.build!=0||prior.quality>=3||Catalog.Funding(prior)==0||!CanEdit(id))){
                    o.error="Choose an active, expandable site";return;
                }
                var box=expand?Footprint.At(id,prior):new Footprint(at%N,at/N,size,size);
                if(!expand){
                    if(CheckSite(box) is string reason){o.error=reason;return;}
                    id=box.Address;
                    for(int k=0;k<box.Area;k++){
                        int cell=box.Cell(k);
                        if(WorkConflict(cell)||o.road.Contains(cell)||o.services.Exists(s=>s.box.Contains(cell))||earth.grades.ContainsKey(cell)){
                            o.error="Utility needs a separate level site";return;
                        }
                    }
                }
                var t=expand?prior:box.SizeTile(new Tile{kind=kind,design=1,level=1},id);
                if(expand)t.quality++;
                else t=DistrictPlan.Apply(t,tiles[id].district,id);
                int group=expand?prior.group:ServiceGroup(t,box);
                if(group==0||!o.groups.Contains(group)){o.error="Site needs a connected street";return;}
                int cost=expand?UpgradeCost(t)+Mathf.Max(0,Catalog.Price(t)-Catalog.Price(prior)):Catalog.Price(t);
                int gain=Catalog.Supply(t)-(expand?Catalog.Supply(prior):0);
                o.p+=(kind==Kind.Power?gain:0)-Catalog.PowerLoad(t)+(expand?Catalog.PowerLoad(prior):0);
                o.w+=(kind==Kind.Water?gain:0)-Catalog.WaterLoad(t)+(expand?Catalog.WaterLoad(prior):0);
                o.price+=cost;o.monthly+=Catalog.Upkeep(t)-(expand?Catalog.Upkeep(prior):0);
                if(!expand)o.delay=Mathf.Max(o.delay,Catalog.Duration(t));
                o.services.Add((box,id,t,cost));
            }
            Site(works.power,Kind.Power,works.pSize);Site(works.water,Kind.Water,works.wSize);
            return o;
        }
        void PurchaseWorks(WorkOrder o,int project){
            if(o.road.Count>0){
                var edit=new Edit{price=o.RoadCost,street=true};
                int cm=0;
                foreach(int id in o.road){
                    var old=tiles[id];var t=WorkOrder.Connector;
                    t.land=old.land;t.metroMask=old.metroMask;t.roadCm=Size*100;t.roadStartCm=cm;cm+=t.roadCm;
                    t.build=Catalog.Duration(t);
                    edit.ids.Add(id);edit.before.Add(old);tiles[id]=t;
                }
                linkBlock=project;wallet.Money-=edit.price;Record(edit);ApplyEdit(edit);
            }
            foreach(var item in o.services){
                linkBlock=project;var t=item.model;
                if(tiles[item.id].kind==Kind.Empty)t.build=Catalog.Duration(t);
                ChargeSite(item.box,item.id,t,item.cost);
            }
        }
        void PickWork(int id){
            if((uint)id>=Count)return;
            switch(works.pick){
                case 1:works.start=id;works.end=-1;works.pick=2;return;
                case 2:works.end=id;break;
                case 3:works.power=id;works.pSize=works.size;break;
                case 4:works.water=id;works.wSize=works.size;break;
            }
            works.pick=0;ReviewQuote();
        }
        void DrawWorks(float right){
            if(works.pick>0&&Action(R(6,84,right-10,H-176),"Select the site for this block")){
                PickWork(Under(Input.mousePosition,false));return;
            }
            Vector2 Pt(int id)=>Project(Pos(id%N,id/N));
            if(works.start>=0&&works.end>=0)DesignLine(Pt(works.start),Pt(works.end),5,orderQuote.error==null?Gold:Rose);
            foreach(var item in orderQuote.services){
                var pt=Project(item.box.Center);
                Fill(R(pt.x-55,pt.y-15,110,30),Ink,6);
                Txt(R(pt.x-55,pt.y-15,110,30),item.model.kind+" "+item.box.Dimensions,13,Gold,true,1);
            }
        }
        void WorksSheet(float x,float y){
            var o=orderQuote;
            if(PlannerButton(R(x,y,146,31),"‹  Estimates")){blockTab=3;works.pick=0;}
            if(PlannerButton(R(x+153,y,147,31),"Clear works")){works=new WorkPlan();ReviewQuote();}
            for(int i=1;i<=3;i++)if(PlannerButton(R(x+101*(i-1),y+39,98,30),i+" × "+i,works.size==i))works.size=i;
            void Pick(int dy,string label,int k,int id,int amount){
                if(PlannerButton(R(x,y+dy,300,32),label+"   ·   "+(id<0?"select":Location(id)+"   "+Money(amount)),works.pick==k)){
                    works.pick=works.pick==k?0:k;
                }
            }
            Pick(78,"Link streets",1,works.start,o.RoadCost);
            Pick(115,"Power",3,works.power,o.services.Find(t=>t.model.kind==Kind.Power).cost);
            Pick(152,"Water",4,works.water,o.services.Find(t=>t.model.kind==Kind.Water).cost);
            string hint=works.pick==1?"Click first road":works.pick==2?"Click opposite road":works.pick>0?"Click land or a utility to expand":"Click land to build or a plant to expand";
            Txt(R(x,y+188,300,24),hint,13,AccentInk,true);
            Txt(R(x,y+215,300,23),"Works   "+Money(o.price)+"    +"+Money(o.monthly)+" / mo",14,TypeInk,true);
            Txt(R(x,y+243,300,24),"Row and works    "+Money(rowBill+o.price),16,AccentInk,true);
            if(o.error!=null||rowError!=null)Txt(R(x,y+272,300,40),o.error??rowError,13,ErrorInk);
            else WorksForecast(x,y+272);
            if(PlannerButton(R(x,y+353,300,32),works.active?"Remove from purchase":"Include works in purchase",works.active)){
                works.active=!works.active;stageChoice=0;ReviewQuote();
            }
        }
    }
}
