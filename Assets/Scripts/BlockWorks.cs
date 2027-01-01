using UnityEngine;
using System.Collections.Generic;
using static Haven.Grid;
namespace Haven {
    public sealed partial class Mayor {
        // One surveyed connection between existing streets and up to three
        // utility sites. Keep the survey separate from the live city.
        static bool Linkable(Kind k)=>k==Kind.Waste||k==Kind.Power||k==Kind.Water;
        // Unpurchased designs have no entry in the parcel book.
        readonly Dictionary<Kind,(CurveParcel plot,Tile model)> heldServices=new();
        sealed class WorkPlan {
            internal HashSet<Kind> custom=new();
            internal int powerBudget,waterBudget,levy=-1,crew;
            internal bool powerOnly,waterOnly,yardOnly,repay;
            internal bool FundingOnly(Kind k)=>k==Kind.Power?powerOnly:k==Kind.Water?waterOnly:k==Kind.Waste&&yardOnly;
            internal WorkPlan Copy(){
                var next=(WorkPlan)MemberwiseClone();
                next.custom=new HashSet<Kind>(custom);
                return next;
            }
            internal int handle=-1,start=-1,end=-1,power=-1,water=-1,waste=-1,pSize=1,wSize=1,yardSize=1;
            internal int pick,size=1;
            internal bool active;
        }
        sealed class WorkOrder {
            internal readonly List<(Footprint box,int id,Tile model,int cost)> services=new();
            internal readonly Dictionary<int,CurveParcel> shapes=new();
            internal readonly List<int> road=new();
            internal readonly HashSet<int> groups=new();
            internal int price,monthly,p,w,delay,wasteNeed,wasteFull,extraStaff;
            internal string error;
            internal int reserved,crewCost,crewCount,pickups,yardId=-1;
            internal int wasteNow=>rounds[0];
            internal readonly int[] rounds=new int[3],payroll=new int[3];
            internal readonly HashSet<int> unreachable=new();
            internal List<Citizen> candidates=new();
            internal readonly Dictionary<int,int> marks=new();
            internal readonly List<int> alignment=new();
            internal readonly List<Tile> segments=new();
            internal int length,roadCost;
            internal int RoadCost=>roadCost;
            internal static Tile Connector=>new Tile{kind=Kind.Road,level=1};
        }
        WorkPlan works=new();
        void ClearWorks(){
            works=new WorkPlan{levy=works.levy,repay=works.repay};
            ReviewQuote();
        }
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
                CurveParcel plot=null;
                Tile design=default;
                if(works.custom.Contains(kind)){
                    if(!heldServices.TryGetValue(kind,out var held)||held.plot.address!=at){
                        o.error="Choose the held site again";return;
                    }
                    (plot,design)=held;
                    o.error=ParcelConflict(tiles,ParcelBook.For(tiles),plot);
                    if(o.error!=null)return;
                    if(tiles[at].kind!=Kind.Empty||tiles[plot.street].kind!=Kind.Road||
                       Curves.Restore(plot,tiles,design.wings)==null||!plot.FitsPlan(design.wings)){
                        o.error="Held site or street changed";return;
                    }
                    if(crossing!=null&&crossing.Overlaps(plot)||reviewSites.Exists(p=>p!=null&&(p.address==at||p.Overlaps(plot)))||
                        skipped.Exists(h=>h.site!=null&&(h.site.address==at||h.site.Overlaps(plot)))||
                        o.services.Exists(s=>s.id==at||o.shapes.TryGetValue(s.id,out var other)&&plot.Overlaps(other))){
                        o.error="Keep utility land separate";return;
                    }
                    foreach(int cell in plot.cells)if(o.road.Contains(cell)||earth.grades.ContainsKey(cell)||
                        gridReview&&WorkConflict(cell)||o.services.Exists(s=>!o.shapes.ContainsKey(s.id)&&s.box.Contains(cell))){
                        o.error="Keep the utility site clear";return;
                    }
                    o.shapes.Add(at,plot);
                }
                int id=Footprint.Owner(tiles,at);
                var prior=tiles[id];bool expand=prior.kind==kind;
                bool funding=works.FundingOnly(kind);
                if(funding&&!expand){o.error="Reselect the existing plant";return;}
                if(expand&&(prior.mapped||prior.build!=0||(!funding&&prior.quality>=3)||Catalog.Funding(prior)==0||!CanEdit(id))){
                    o.error="Choose an active, expandable site";return;
                }
                var box=plot!=null?Footprint.At(at,design):expand?Footprint.At(id,prior):new Footprint(at%N,at/N,size,size);
                if(!expand&&plot==null){
                    if(CheckSite(box) is string reason){o.error=reason;return;}
                    id=box.Address;
                    for(int k=0;k<box.Area;k++){
                        int cell=box.Cell(k);
                        if(WorkConflict(cell)||o.road.Contains(cell)||o.services.Exists(s=>s.box.Contains(cell)||o.shapes.TryGetValue(s.id,out var custom)&&custom.cells.Contains(cell))||earth.grades.ContainsKey(cell)){
                            o.error="Utility needs a separate level site";return;
                        }
                    }
                }
                var t=plot!=null?design:expand?prior:box.SizeTile(new Tile{kind=kind,design=1,level=1},id);
                if(expand){if(!funding)t.quality++;}
                else if(plot==null)t=DistrictPlan.Apply(t,tiles[id].district,id);
                else if(!tiles[id].district.Equals(t.district)||PolicyIssue(id,plot,t,plot.street,plot.fit.yaw)!=null){
                    o.error="Check current district rules";return;
                }
                int budget=kind==Kind.Power?works.powerBudget:kind==Kind.Water?works.waterBudget:0;
                if(budget>0)t.serviceCut=(byte)(100-budget);
                int group=expand?prior.group:ServiceGroup(t,box);
                if(group==0||!o.groups.Contains(group)){o.error="Site needs a connected street";return;}
                int cost=funding?0:expand?UpgradeCost(t)+Mathf.Max(0,Catalog.Price(t)-Catalog.Price(prior)):Catalog.Price(t);
                int gain=Catalog.Supply(t)-(expand?Catalog.Supply(prior):0);
                o.p+=(kind==Kind.Power?gain:0)-Catalog.PowerLoad(t)+(expand?Catalog.PowerLoad(prior):0);
                o.w+=(kind==Kind.Water?gain:0)-Catalog.WaterLoad(t)+(expand?Catalog.WaterLoad(prior):0);
                if(kind==Kind.Waste){
                    int street=t.parcel.Active?t.parcel.street:sim.SiteFront(box);
                    if(street<0||tiles[street].design==Catalog.Pedestrian||sim.VehicleGroup(street)==0){o.error="Waste trucks need road access";return;}
                    var full=t;full.jobs=Catalog.JobCapacity(t);
                    o.extraStaff=Catalog.Upkeep(full)-Catalog.Upkeep(t);
                    if(expand){
                        var before=prior;before.jobs=Catalog.JobCapacity(prior);
                        o.extraStaff-=Catalog.Upkeep(before)-Catalog.Upkeep(prior);
                    }
                }
                o.price+=cost;o.monthly+=Catalog.Upkeep(t)-(expand?Catalog.Upkeep(prior):0);
                if(!expand)o.delay=Mathf.Max(o.delay,Catalog.Duration(t));
                o.services.Add((box,id,t,cost));
            }
            Site(works.power,Kind.Power,works.pSize);Site(works.water,Kind.Water,works.wSize);Site(works.waste,Kind.Waste,works.yardSize);
            return o;
        }
        // Forecast after construction, at fixed occupancy. Use the same
        // address order and radial sweep as the daily collection pass.
        void QuoteWaste(WorkOrder o,int powerDelta=0,int waterDelta=0){
            if(o.error!=null)return;
            var model=new CollectionStudy(sim,N,wallet.Outreach);
            if(o.road.Count>0){
                foreach(int id in o.alignment){
                    if(tiles[id].kind==Kind.Road)model.Join(id);
                    else for(int d=0;d<4;d++){
                        int side=EarthField.Next(id,d);
                        if(side>=0&&tiles[side].kind==Kind.Road)model.Join(side);
                    }
                }
            }
            foreach(int g in o.groups)model.groups.Add(g);
            for(int i=0;i<reviewTiles.Count;i++){
                if(!o.groups.Contains(PlanGrid(i)))continue;
                int id=RowId(i);var t=reviewTiles[i];t.level=1;
                t.people=Catalog.Capacity(t);
                if(Catalog.Mixed(t))t.jobs=Catalog.JobCapacity(t);
                int load=Catalog.ServiceDemand(t,Kind.Waste);
                model.requests[id]=(load,reviewSites[i]?.street??sim.SiteFront(Footprint.At(id,t)));
                o.wasteNeed+=load;
            }
            var yard=o.services.Find(v=>v.model.kind==Kind.Waste);
            if(yard.model.kind==Kind.Waste){
                var t=yard.model;
                t.connected=true;t.power=pAfter+powerDelta>=0;t.water=wAfter+waterDelta>=0;
                model.candidate=(yard.id,t,t.parcel.Active?t.parcel.street:sim.SiteFront(yard.box));
            }
            ForecastCrew(o,model);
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
                var t=item.model;
                if(works.FundingOnly(t.kind)&&tiles[item.id].serviceCut==t.serviceCut)continue;
                linkBlock=project;
                if(tiles[item.id].kind==Kind.Empty)t.build=Catalog.Duration(t);
                if(works.FundingOnly(t.kind)){
                    var change=new Edit();
                    change.ids.Add(item.id);change.before.Add(tiles[item.id]);
                    tiles[item.id].serviceCut=t.serviceCut;
                    Record(change);ApplyEdit(change);continue;
                }
                if(!o.shapes.TryGetValue(item.id,out var plot)){ChargeSite(item.box,item.id,t,item.cost);continue;}
                int id=item.id;
                var edit=new Edit{price=item.cost,added=new[]{plot}};
                edit.ids.Add(id);edit.before.Add(tiles[id]);
                t.land=tiles[id].land;t.metroMask=tiles[id].metroMask;
                sim.TrackQueue(-1,id,t,ServiceGroup(t,item.box),(int)(localTime*60));
                tiles[id]=t;ParcelBook.For(tiles).Add(tiles,plot);
                wallet.Money-=item.cost;Record(edit);ApplyEdit(edit);
                heldServices.Remove(t.kind);
            }
        }
        void PickWork(int id,bool held=false){
            if((uint)id>=Count)return;
            var kind=works.pick==3?Kind.Power:works.pick==4?Kind.Water:works.pick==6?Kind.Waste:Kind.Empty;
            bool existing=!held&&tiles[Footprint.Owner(tiles,id)].kind==kind;
            if(kind==Kind.Power){works.powerBudget=0;works.powerOnly=existing;}
            if(kind==Kind.Water){works.waterBudget=0;works.waterOnly=existing;}
            if(kind==Kind.Waste){works.yardOnly=existing;works.crew=0;}
            if(held)works.custom.Add(kind);else works.custom.Remove(kind);
            switch(works.pick){
                case 5:works.handle=id;break;
                case 1:works.handle=-1;works.start=id;works.end=-1;works.pick=2;return;
                case 2:works.end=id;break;
                case 3:works.power=id;works.pSize=works.size;break;
                case 6:works.waste=id;works.yardSize=works.size;break;
                case 4:works.water=id;works.wSize=works.size;break;
            }
            works.pick=0;ReviewQuote();
        }
        void DrawWorks(float right){
            if(works.pick>0&&Action(R(6,84,right-10,H-176),"Select the site for this block")){
                PickWork(Under(Input.mousePosition,false));return;
            }
            DrawCollection(right);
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
                bool surveyed=orderQuote.shapes.TryGetValue(item.id,out var shape);
                if(surveyed)for(int j=0;j<shape.ring.Length;j++)
                    DesignLine(Project(shape.Point(j)),Project(shape.Point((j+1)%shape.ring.Length)),3,Gold);
                var pt=Project(surveyed?shape.fit.Center:item.box.Center);
                if(pt.x<60||pt.x>right-60||pt.y<100||pt.y>H-110)continue;
                Fill(R(pt.x-55,pt.y-15,110,30),Ink,6);
                Txt(R(pt.x-55,pt.y-15,110,30),item.model.kind+" "+(surveyed?shape.fit.area+" m²":item.box.Dimensions),13,Gold,true,1);
            }
        }
        void WorksSheet(float x,float y){
            var o=orderQuote;
            if(PlannerButton(R(x,y,146,31),"‹  Estimates")){blockTab=3;works.pick=0;}
            if(PlannerButton(R(x+153,y,147,31),"Clear works")){ClearWorks();return;}
            for(int i=1;i<=3;i++)if(PlannerButton(R(x+101*(i-1),y+39,98,30),i+" × "+i,works.size==i))works.size=i;
            void Pick(int dy,string label,int k,int id,int amount){
                Kind kind=k==3?Kind.Power:k==4?Kind.Water:k==6?Kind.Waste:Kind.Empty;
                bool available=heldServices.TryGetValue(kind,out var held);
                if(available&&PlannerButton(R(x+212,y+dy,88,32),"Use held",works.custom.Contains(kind))){
                    works.pick=k;PickWork(held.plot.address,true);return;
                }
                if(PlannerButton(R(x,y+dy,available?208:300,32),label+"   ·   "+(id<0?"select":Location(id)+"   "+Money(amount)),works.pick==k)){
                    works.pick=works.pick==k?0:k;
                }
            }
            Pick(74,"Link streets",1,works.start,o.RoadCost);
            Pick(108,"Power",3,works.power,o.services.Find(t=>t.model.kind==Kind.Power).cost);
            Pick(142,"Water",4,works.water,o.services.Find(t=>t.model.kind==Kind.Water).cost);
            Pick(176,"Waste",6,works.waste,o.services.Find(t=>t.model.kind==Kind.Waste).cost);
            string hint=works.pick==1?"Click first road":works.pick==2?"Click opposite road":works.pick>0?"Click land or an existing utility":"Select a plant to adjust its budget";
            if(works.pick==5)hint="Click a bend handle on the map";
            if(works.waste>=0&&tiles[works.waste].kind==Kind.Waste&&works.pick==0&&works.end<0){
                if(PlannerButton(R(x,y+210,300,28),works.yardOnly?"Existing yard · switch to expansion":"Expand yard · use current size")){
                    works.yardOnly=!works.yardOnly;ReviewQuote();return;
                }
            }else if(works.end>=0&&works.pick==0){
                if(PlannerButton(R(x,y+210,114,28),works.handle<0?"Add bend":"Straighten")){
                    if(works.handle<0)works.pick=5;else{works.handle=-1;ReviewQuote();}
                }
                Txt(R(x+119,y+210,181,24),$"{o.length*.01f:0} m  ·  Two-way  ·  2 joins",12,AccentInk,true);
            }else Txt(R(x,y+210,300,24),hint,13,AccentInk,true);
            Txt(R(x,y+239,300,23),$"Works {Money(o.price)}  ·  {Money(o.monthly)}/mo   ·  {o.delay} days",13,TypeInk,true);
            if(PlannerButton(R(x,y+262,300,23),$"Waste {o.pickups}/{o.wasteNeed}   ·   Compare crews  ›")){works.pick=0;blockTab=15;return;}
            if(o.error!=null||rowError!=null)Txt(R(x,y+290,300,40),o.error??rowError,13,ErrorInk);
            else WorksForecast(x,y+284);
            if(PlannerButton(R(x,y+353,143,32),"Fit utilities")){works.pick=0;blockTab=14;MeasureUtilities();return;}
            if(PlannerButton(R(x+149,y+353,151,32),works.active?"Remove works":"Include works",works.active)){
                works.active=!works.active;stageChoice=0;ReviewQuote();
            }
        }
    }
}
