using UnityEngine;
using System.Collections.Generic;
using static Haven.Grid;
namespace Haven {
    public sealed partial class Mayor {
        // One surveyed connection between existing streets and up to two
        // utility sites. Keep the survey separate from the live city.
        sealed class WorkPlan {
            internal int handle=-1,start=-1,end=-1,power=-1,water=-1,pSize=1,wSize=1;
            internal int pick,size=1;
            internal bool active;
        }
        sealed class WorkOrder {
            internal readonly List<(Footprint box,int id,Tile model,int cost)> services=new();
            internal readonly List<int> road=new();
            internal readonly HashSet<int> groups=new();
            internal int price,monthly,p,w,delay;
            internal string error;
            internal readonly List<int> alignment=new();
            internal readonly List<Tile> segments=new();
            internal int length,roadCost;
            internal int RoadCost=>roadCost;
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
                if(b<0||a==b||!StraightRoad(a)||!StraightRoad(b)){
                    o.error="Choose two street endpoints";return o;
                }
                if(Group(a)!=selectedGrid&&Group(b)!=selectedGrid){o.error="Start on the selected network";return o;}
                o.groups.Add(Group(a));o.groups.Add(Group(b));
                bool arc=works.handle>=0||a%N!=b%N&&a/N!=b/N;
                int handle=works.handle>=0?works.handle:a;
                var path=o.alignment;
                if(arc){
                    if(!Curves.Plan(tiles,a,handle,b,path,out o.error)||!Curves.CurveForSurvey(path,a,handle,b)){
                        o.error??="Check the street alignment";return o;
                    }
                }else{
                    int step=(a%N==b%N?N:1)*(a<b?1:-1);
                    for(int i=a;i!=b;i+=step)path.Add(i);
                    path.Add(b);
                }
                for(int j=1;j<path.Count-1;j++){
                    int i=path[j];
                    var box=new Footprint(i%N,i/N,1,1);
                    if(CheckSite(box)!=null||WorkConflict(i)||tiles[i].district.historic||tiles[i].metroStop||
                       tiles[i].kind!=Kind.Empty||tiles[i].publicPath||Bay.Protected(i)||Streets.Driveways(tiles,i%N,i/N)!=0){
                        o.error="Keep road, drives and frontage clear";return o;
                    }
                    var road=WorkOrder.Connector;
                    if(arc)Curves.SurveyInterval(ref road,j,a,handle,b);
                    road.roadStartCm=o.length;road.roadCm=arc?ArcCentimetres(road):Size*100;
                    o.length+=road.roadCm;o.monthly+=Catalog.FullUpkeep(road);
                    o.segments.Add(road);o.road.Add(i);
                    for(int d=0;d<4;d++){
                        int id=EarthField.Next(i,d);
                        if(id>=0&&tiles[id].kind==Kind.Road)o.groups.Add(Group(id));
                    }
                }
                if(o.road.Count==0)o.error="Already connected";
                o.price=o.roadCost=(int)(((long)o.length*Catalog.Price(WorkOrder.Connector)+800)/1600);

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
                foreach(int id in o.alignment){edit.ids.Add(id);edit.before.Add(tiles[id]);}
                if(o.segments[0].curveTo>0)Curves.Apply(tiles,o.alignment,works.start,works.handle>=0?works.handle:works.start,works.end);
                for(int j=0;j<o.road.Count;j++){
                    int id=o.road[j];
                    var old=tiles[id];var t=o.segments[j];
                    t.land=old.land;t.metroMask=old.metroMask;
                    t.build=Catalog.Duration(t);
                    tiles[id]=t;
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
                case 5:works.handle=id;break;
                case 1:works.handle=-1;works.start=id;works.end=-1;works.pick=2;return;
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
            if(works.start>=0&&works.end>=0){
                int c=works.handle>=0?works.handle:works.start;
                var last=Pt(works.start);
                for(int i=1;i<=32;i++){
                    var next=Project(Curves.Position(works.start,c,works.end,i/32f));
                    DesignLine(last,next,5,orderQuote.error==null?Gold:Rose);last=next;
                }
            }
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
            if(works.pick==5)hint="Click a bend handle on the map";
            if(works.end>=0&&works.pick==0){
                if(PlannerButton(R(x,y+185,114,28),works.handle<0?"Add bend":"Straighten")){
                    if(works.handle<0)works.pick=5;else{works.handle=-1;ReviewQuote();}
                }
                Txt(R(x+119,y+188,181,24),$"{o.length*.01f:0} m  ·  Two-way  ·  2 joins",12,AccentInk,true);
            }else Txt(R(x,y+188,300,24),hint,13,AccentInk,true);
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
