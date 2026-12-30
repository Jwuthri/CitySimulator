using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
namespace Haven {
    public sealed partial class Mayor {
        bool reviewingRow,paintingRow,holdNextRow,reviewFollow,streetStudy;
        byte[] rowForms;
        int selectedRoom,rowIndex,rowBill,reviewDoors,reviewArea;
        string rowDetail,rowStatus,rowError;
        int rowProblem,loadingStreet,loadingMetres;
        bool walkShop;
        string customerAccess,fireAccess,marketLine;
        ParkingPath customerWalk;
        readonly List<Permit> permitList=new();
        int likelyStarts,initialBill,initialCapacity,reviewCapacity;
        string FireAccess(int id,int front){
            int group=sim.VehicleGroup(front);
            if(group==0)return "Fire access · No vehicle route";
            for(int j=0;j<sim.BuildingCount;j++){
                int source=sim.BuildingId(j);var station=tiles[source];
                if(station.kind!=Kind.Fire||station.build>0||station.jobs<=0||!station.power||!station.water||
                    Catalog.Funding(station)==0||sim.VehicleGroup(sim.Frontage(source))!=group)continue;
                int dx=2*(id%N-source%N+station.west)-station.Width+1;
                int dz=2*(id/N-source/N+station.south)-station.Depth+1;
                if(Catalog.InRange(dx,dz,Catalog.Reach(station,wallet.Outreach)))return "Fire station in range · "+Location(source);
            }
            return "No staffed fire route in range";
        }
        readonly List<Vector3> supplyWalk=new();
        Tile rowBase;
        readonly List<CurveParcel> reviewSites=new(),resetSites=new();
        readonly List<Tile> reviewTiles=new();
        readonly HashSet<int> drawnSites=new();
        bool gridReview,reviewFill;
        readonly List<Footprint> reviewBoxes=new(),resetBoxes=new();
        readonly List<int> gridOwners=new();
        readonly List<(Vector2Int a,Vector2Int b,Vector2Int depth,string reason)> stripGaps=new(),heldGaps=new(),initialGaps=new();
        int RowId(int i)=>reviewSites[i]?.address??reviewBoxes[i].Address;
        readonly List<(Vector3[] points,int length,float area,string reason,Curves.FrontRun run,float edge)> bendGaps=new(),heldBends=new();
        void HoldRow(Tile? singlePlan=null){
            resumedFrom=0;frontageEdit=null;
            rowStop=frontageStop;finishesOpen=choosingForm=false;
            seamUnlocked=AutoSize||Painting;reviewFill=Painting;gridReview=!(FollowRoad||singleBend||FreeLot)||frontParcels.Count==0;
            initialGaps.Clear();initialGaps.AddRange(stripGaps);
            resetBoxes.Clear();
            reviewFollow=FollowRoad;rowBase=singlePlan??(reviewFollow?FrontPlan():Choice());rowBase.level=0;
            resetSites.Clear();undoStreet=null;
            if(gridReview&&SingleLot)resetBoxes.Add(previewLot);
            else if(gridReview){
                foreach(int id in brush){
                    resetBoxes.Add(subdivision.Count>0?subdivision[resetBoxes.Count]:
                        new Footprint(id%N-(rowBase.Width-1)/2,id/N-(rowBase.Depth-1)/2,rowBase.Width,rowBase.Depth));
                }
            }else resetSites.AddRange(frontParcels);
            reviewingRow=true;streetStudy=false;anchor=-1;
            ResetRow();
        }
        void ResetRow(){
            parcelDrag=null;
            showFuture=false;works=new WorkPlan();stageChoice=blockTab=0;foldBlock=false;issueGroup=2;issuePage=0;pinnedLots.Clear();surveyLand=passageArea=0;crossing=null;paired=pickingFront=issueList=false;frontOption=0;
            heldBends.Clear();heldBends.AddRange(bendGaps);
            heldGaps.Clear();heldGaps.AddRange(initialGaps);skipped.Clear();rowIndex=0;drawnSites.Clear();reviewTiles.Clear();reviewSites.Clear();
            reviewBoxes.Clear();undoStreet=null;
            foreach(var b in resetBoxes){
                reviewBoxes.Add(b);reviewSites.Add(null);
                reviewTiles.Add(b.SizeTile(DistrictPlan.Apply(rowBase,tiles[b.Address].district,b.Address),b.Address));
            }
            foreach(var p in resetSites){reviewSites.Add(p);reviewTiles.Add(p.DistrictModel(tiles,rowBase));}
            if(rowPalette!=null)for(int i=0;i<reviewTiles.Count&&i<rowPalette.Length;i++){
                var t=reviewTiles[i];int key=rowPalette[i];
                var style=new BuildingStyle{finish=(byte)key,bands=(byte)(key>>8)};
                if(style.Valid)t.style=style;
                if(rowForms!=null&&i<rowForms.Length&&rowForms[i] is >0 and <4&&reviewSites[i]!=null){
                    t.blockForm=rowForms[i];var shell=reviewSites[i].Envelope(t);
                    if(shell==null||t.blockForm==2&&!shell.ell||t.blockForm==3&&!shell.court)t.blockForm=0;
                }
                reviewTiles[i]=t;
            }
            ReviewQuote();initialBill=rowBill;initialCapacity=reviewCapacity;
        }
        void ReviewQuote(){
            if(guideMode==3)guideMode=0;
            Shader.SetGlobalFloat("_DataLayer",0);Shader.SetGlobalFloat("_OverlayActive",0);
            reviewUpkeep=reviewArea=reviewDoors=reviewCapacity=0;likelyStarts=0;permitList.Clear();surveyMarkets.Clear();rowError=null;rowProblem=-1;rowBill=0;
            // Keep street order for the handles and address order for the permit market.
            var order=new List<int>(reviewSites.Count);
            for(int i=0;i<reviewSites.Count;i++){order.Add(i);permitList.Add(Permit.Review);}
            order.Sort((a,b)=>RowId(a).CompareTo(RowId(b)));

            foreach(int i in order){
                var p=reviewSites[i];var t=reviewTiles[i];int id=RowId(i);
                if(p!=null)reviewTiles[i]=t=p.Measure(t);
                var box=Footprint.At(id,t);
                int road=p?.street??sim.SiteFront(box),yaw=p?.fit.yaw??view.LotFacing(id,t);
                string error=p==null?CheckSite(box):ParcelConflict(tiles,ParcelBook.For(tiles),p);
                if(p!=null&&(tiles[id].kind!=Kind.Empty||tiles[p.street].kind!=Kind.Road||
                    (p.a==p.b?!StraightRoad(p.street):!p.Parent(tiles[p.street]))))error="Site changed";
                if(p!=null)foreach(int cell in p.cells)if(metro.Overhead(cell)||rail.Overhead(cell)||tiles[cell].metroStop)error="Transit clearance";
                var permit=sim.SurveyPermit(t,Footprint.At(id,t),out int demand,out _,out int available,surveyMarkets);
                permitList[i]=permit;reviewCapacity+=CitySim.OpeningSize(t);reviewUpkeep+=Catalog.FullUpkeep(t);
                if(permit==Permit.Ready||permit==Permit.Review)likelyStarts++;
                int cost=Catalog.Price(t);rowBill+=cost;
                t.level=1;
                error??=PolicyIssue(id,p,t,road,yaw);
                if(error!=null&&rowError==null){rowProblem=i;rowError=$"Lot {i+1} · {error}";}
                reviewArea+=WingPlan.From(t).Area(t);
                var lot=SurveyAccessForRow(id,t,road,yaw,p);
                if(lot.fromStreet!=null)reviewDoors++;
                if(i!=rowIndex)continue;
                selectedRoom=available;
                walkShop=t.kind==Kind.Shops&&!Catalog.Office(t)&&road>=0;
                if(walkShop){
                    loadingStreet=sim.LoadingPoint(road,out _);
                    fireAccess="Estimate · "+FireAccess(id,sim.LoadingPoint(road,out _));customerWalk=null;
                    supplyWalk.Clear();
                    loadingMetres=-1;
                    if(loadingStreet>=0&&lot.fromStreet!=null&&
                        AppendWalk(supplyWalk,-1,-1,loadingStreet,road,Curves.Center(tiles,loadingStreet),lot.fromStreet.First)){
                        supplyWalk.AddRange(lot.fromStreet.points);
                        float length=0;
                        for(int j=1;j<supplyWalk.Count;j++)length+=Vector3.Distance(supplyWalk[j-1],supplyWalk[j]);
                        loadingMetres=Mathf.RoundToInt(length);
                    }else supplyWalk.Clear();
                    SurveyParking(id,lot,localTime*60);
                }
                int area=WingPlan.From(t).Area(t);
                rowDetail=$"{area} m²   ·   {lot.usable}/{lot.bays.Count} bays   ·   {Money(cost)}";
                string reason=permit switch{
                    Permit.Both=>"Power + water",Permit.Size=>"Too large",Permit.Review=>"In review",Permit.Demand=>"Low demand",
                    Permit.Road=>"No road",Permit.Power=>"Needs power",Permit.Water=>"Needs water",_=>"Ready"};
                marketLine=$"{Catalog.AllowedTiers(t)} · {demand}% · {CitySim.OpeningSize(t)} needed / {available} open";
                rowStatus=$"{reason}  ·  "+(lot.fromStreet==null?"No walk":"Door linked");
            }
            MeasureBlock(order);
            orderQuote=SurveyWorks();
            ForecastWorks(order);
            if(IncludesWorks){
                rowStatus=QuotePermit(rowIndex)+" after works";
                marketLine="Today · "+marketLine;
            }
            if(crossing!=null){
                rowBill+=crossing.Price;
                if(PathConflict())rowError??="Keep the public passage clear";
            }
            if(works.active)rowError??=orderQuote.error;
            if(rowBill+(works.active?orderQuote.price:0)>wallet.Money)rowError??="Insufficient funds";
            if(gridReview){gridOwners.Clear();foreach(var b in reviewBoxes)gridOwners.Add(b.Address);}
            if(streetStudy)ShowAllStages();
            else if(gridReview){
                view.ShowPlan(default,reviewTiles[0],pinInk,row:gridOwners,plots:reviewBoxes,models:reviewTiles,buildings:streetStudy);
            }else view.ShowPlan(default,reviewTiles[0],pinInk,parcels:reviewSites,models:reviewTiles,buildings:streetStudy);
        }
        void SurveyParking(int id,ParkingLot lot,float minute){
            traffic.EnsureDay(FastRouteRevision);
            customerWalk=null;
            bool nearby=false,open=false,full=false,reserved=false;
            float best=160;
            foreach(var park in traffic.Parking.lots.Values){
                if(!park.Public||Journey.Blocks(park.id,id,N)>12)continue;
                nearby=true;
                if(!park.open||park.usable==0)continue;
                open=true;
                var route=ParkingWalk(park,lot);
                if(route==null||route.Length>best)continue;
                if(park.Taken(minute)>=park.usable){full=true;continue;}
                if(!park.bays.Exists(b=>b.Accessible&&!b.calendar.Exists(v=>v.Here(minute)))){reserved=true;continue;}
                best=route.Length;customerWalk=route;
                customerAccess=$"Free now · {Location(park.id)} · {Money(park.fee)} · {best:0} m";
            }
            if(customerWalk==null)customerAccess=lot.fromStreet==null?"Walk unknown · check door":
                reserved?"Nearby bays reserved":full?"Reachable garage full now":open?"No walk within 160 m":
                nearby?"Garage unavailable":"No nearby public garage";
        }
        System.Action undoStreet;
        bool seamUnlocked,finishesOpen;
        bool choosingForm;
        string rowStop;
        readonly List<(CurveParcel site,Footprint box,Tile plan,int at)> skipped=new();
        readonly List<Vector2> badgePoints=new();
        void SkipLot(){
            if(reviewSites.Count<=1)return;
            if(pinnedLots.Contains(RowId(rowIndex))){Notify("Unpin this title before skipping");return;}
            RememberStreet();
            skipped.Add((reviewSites[rowIndex],gridReview?reviewBoxes[rowIndex]:default,reviewTiles[rowIndex],rowIndex));
            if(gridReview)reviewBoxes.RemoveAt(rowIndex);
            reviewSites.RemoveAt(rowIndex);reviewTiles.RemoveAt(rowIndex);
            rowIndex%=reviewSites.Count;ReviewQuote();
        }
        void ReturnLot(int index){
            var gap=skipped[index];
            if(gap.site!=null)foreach(var p in reviewSites)
                if(p.Overlaps(gap.site)||p.address==gap.site.address){Notify("Restore the original boundary first");return;}
            RememberStreet();
            rowIndex=Mathf.Min(reviewSites.Count,gap.at);
            if(gridReview)reviewBoxes.Insert(rowIndex,gap.box);
            reviewSites.Insert(rowIndex,gap.site);reviewTiles.Insert(rowIndex,gap.plan);
            skipped.RemoveAt(index);ReviewQuote();
        }
        void RememberStreet(){
            var saved=reviewSites.ToArray();var boxes=reviewBoxes.ToArray();var plans=reviewTiles.ToArray();int selectedLot=rowIndex;
            var gaps=skipped.ToArray();var marks=new List<int>(drawnSites);
            int savedArea=passageArea;int oldSurvey=surveyLand;var savedWay=crossing;bool wasPaired=paired;
            var strips=heldGaps.ToArray();var bends=heldBends.ToArray();
            undoStreet=()=>{
                surveyLand=oldSurvey;passageArea=savedArea;crossing=savedWay;paired=wasPaired;
                heldGaps.Clear();heldGaps.AddRange(strips);heldBends.Clear();heldBends.AddRange(bends);
                skipped.Clear();skipped.AddRange(gaps);drawnSites.Clear();drawnSites.UnionWith(marks);
                reviewSites.Clear();reviewSites.AddRange(saved);reviewBoxes.Clear();reviewBoxes.AddRange(boxes);
                reviewTiles.Clear();reviewTiles.AddRange(plans);rowIndex=selectedLot;
                undoStreet=null;ReviewQuote();
            };
        }
        // A row can contain different uses, market bands and floor rules.
        // The row template only describes land that has no individual plan yet.
        Tile RefitTitle(CurveParcel p,int i){
            var t=reviewTiles[i];t.parcel=default;
            return p.Measure(p.Plan(t));
        }
        string BoundaryIssue(CurveParcel p,Tile t){
            if(!t.wings.Valid()||!t.rules.Allows(t.wings)||!p.FitsPlan(t.wings))return "Building no longer fits";
            if(crossing!=null&&crossing.Overlaps(p))return "Keep the passage clear";
            var issue=PolicyIssue(p.address,p,t,p.street,p.fit.yaw);
            if(issue!=null)return issue;
            var lot=new ParkingLot(p.address,t,p.street,p.fit.yaw,p);
            if(lot.fromStreet==null)return "Keep a walk to the entrance";
            return lot.usable<t.district.bays?"Keep the required parking bays":null;
        }
        string seamReason;
        bool MoveSeam(int metres){
            seamReason=null;
            int i=rowIndex;if(gridReview||i+1>=reviewSites.Count||pinnedLots.Contains(RowId(i))||pinnedLots.Contains(RowId(i+1)))return false;
            var a=reviewSites[i];var b=reviewSites[i+1];
            if(reviewTiles[i].blockForm!=0||reviewTiles[i+1].blockForm!=0)return false;
            CurveParcel left,right;
            if(a.free&&b.free){
                if(a.ring.Length!=4||b.ring.Length!=4||a.ring[1]!=b.ring[0]||a.ring[2]!=b.ring[3]&&!(a.RectangleShape&&b.RectangleShape))return false;
                var delta=Vector2Int.RoundToInt(((Vector2)(a.ring[1]-a.ring[0])).normalized*(100*metres));
                CurveParcel Shift(CurveParcel old,int end){
                    var p=new CurveParcel{free=true,streetLot=old.streetLot,compactDrive=old.compactDrive,street=old.street,ring=(Vector2Int[])old.ring.Clone()};
                    p.ring[end]+=delta;
                    var rear=a.ring[2]-a.ring[3];
                    if(rear.x*(b.ring[2]-b.ring[3]).y!=rear.y*(b.ring[2]-b.ring[3]).x)return null;
                    p.ring[3-end]+=Vector2Int.RoundToInt(((Vector2)rear).normalized*(100*metres));
                    return p.SurveyShape()==null&&Curves.AttachShape(tiles,p)?p:null;
                }
                left=Shift(a,1);right=Shift(b,0);
            }else if(!Curves.ResurveyPair(tiles,a,b,metres,out left,out right))return false;
            bool Legal(CurveParcel p,int id){
                if(p==null||!p.cells.Contains(id)||ParcelConflict(tiles,ParcelBook.For(tiles),p)!=null)return false;
                foreach(int cell in p.cells)if(metro.Overhead(cell)||rail.Overhead(cell)||tiles[cell].metroStop)return false;
                foreach(var other in reviewSites)if(other!=a&&other!=b&&p.Overlaps(other))return false;
                p.Assign(id);return true;
            }
            if(!Legal(left,a.address)||!Legal(right,b.address)||left.Overlaps(right))return false;
            ChildSite Model(CurveParcel p,int j){
                var t=RefitTitle(p,j);
                return new ChildSite{shape=p,plan=t};
            }
            var l=Model(left,i);var r=Model(right,i+1);
            for(int j=i;j<=i+1;j++){
                if(!drawnSites.Contains(RowId(j)))continue;
                var old=reviewTiles[j];var generated=RefitTitle(reviewSites[j],j);
                if(old.wings.site.Units>0||!SurfacesOnly(old,generated)){seamReason="Keep painted buildings and parking intact";return false;}
                TransferGround(old,ref l,ref r,RowId(j));
                if(splitLoss>0){seamReason=$"{splitLoss} surface marks would be lost. Boundary unchanged.";return false;}
            }
            seamReason=BoundaryIssue(left,l.plan)??BoundaryIssue(right,r.plan);
            if(seamReason!=null)return false;
            RememberStreet();
            reviewSites[i]=left;reviewSites[i+1]=right;reviewTiles[i]=l.plan;reviewTiles[i+1]=r.plan;
            ReviewQuote();return true;
        }
        static bool SurfacesOnly(Tile old,Tile generated){
            for(int z=0;z<16;z++)for(int x=0;x<16;x++)
                if((old.wings.site[x,z]==SiteUse.Parking)!=(generated.wings.site[x,z]==SiteUse.Parking))return false;
            old.wings.site=generated.wings.site;
            return old.wings.Same(generated.wings);
        }
        void PaintAddress(){paintingRow=true;BeginPlan(reviewSites[rowIndex]);}
        void StyleRow(bool all){
            for(int i=0;i<reviewSites.Count;i++){
                if(!all&&i!=rowIndex)continue;
                var t=reviewTiles[i];var style=t.style;
                style.wall=(byte)(1+(all?(i*5+i/3)%Lot.Masonry.Length:style.wall%Lot.Masonry.Length));
                style.trim=(byte)(1+(all?1:style.trim)%Lot.Joinery.Length);
                style.ground=Facade.Piers;style.middle=(Facade)(1+i%3);style.top=(Facade)(1+(i+1)%3);
                style.roof=(all?i%2==0:style.roof!=RoofStyle.Garden)?RoofStyle.Garden:RoofStyle.Auto;
                t.style=style;
                reviewTiles[i]=t;
            }
            streetStudy=true;ReviewQuote();
        }
        void ApplyRow(){
            int expected=rowBill,shared=orderQuote.price;ReviewQuote();
            if(rowError!=null||rowBill!=expected||works.active&&orderQuote.price!=shared){Notify(rowError??"Review the new total");return;}
            var edit=new Edit{price=rowBill,added=gridReview?null:reviewSites.ToArray()};
            for(int i=0;i<reviewSites.Count;i++){
                var p=reviewSites[i];int id=RowId(i);var before=tiles[id];var t=reviewTiles[i];
                if(gridReview){
                    var box=reviewBoxes[i];t.level=0;
                    for(int j=0;j<box.Area;j++){int cell=box.Cell(j);edit.ids.Add(cell);edit.before.Add(tiles[cell]);}
                    box.Place(tiles,id,t);continue;
                }
                edit.ids.Add(id);edit.before.Add(before);
                t.level=0;t.land=before.land;t.metroMask=before.metroMask;tiles[id]=t;
                ParcelBook.For(tiles).Add(tiles,p);
            }
            if(crossing!=null){
                edit.pathsBefore=Ways.lines;
                var paths=new List<Promenade>(Ways.lines){crossing};
                SetPaths(paths.ToArray());
            }
            reviewingRow=false;TrackBlock(edit,true);wallet.Money-=rowBill;Record(edit);ApplyEdit(edit);
            if(works.active)PurchaseWorks(orderQuote,edit.saleNumber);
            PlayBuild();PickTool(0);
        }
        void RowSheet(){
            if(ZoneCompact){BatchMap();if(reviewingRow||addingLots)ZoneDock();return;}
            if(resumedFrom==0&&DockReturn(W-464,98))return;
            float x=W-350,y=Mathf.Clamp(H-640,58,98);
            int n=reviewSites.Count;
            ParcelPointer(x);
            int keyStep=parcelDrag==null?TitleKey():0;if(keyStep!=0){rowIndex=(rowIndex+n+keyStep)%n;ReviewQuote();}
            if(streetStudy)TraceDoor(RowId(rowIndex),reviewTiles[rowIndex],reviewSites[rowIndex]);
            if(crossing!=null)for(int k=1;k<crossing.trace.Length;k++)
                DesignLine(Project(crossing.trace[k-1]),Project(crossing.trace[k]),4,Gold);
            if(blockTab==4)DrawWorks(x);
            if(pickingFront){
                var pick=R(8,84,x-10,H-176);
                if(frontOption>=4){
                    var hint=R(20,86,340,33);
                    Fill(hint,Ink,6);Txt(hint,"Click the outgoing road where the row should end",13,White,true,1);
                }
                if(Action(pick,frontOption>=4?"Continue around a corner":"Choose the street behind these lots")){
                    pickingFront=false;
                    if(frontOption>=4){
                        if(!TurnRow(Under(Input.mousePosition,false),frontOption==5))Notify("No safe turn · choose a clear side street farther along");
                        return;
                    }
                    if(!OppositeFront(Under(Input.mousePosition,false),frontOption))
                        Notify("No safe rear lots. Choose a facing street or a wider passage.");
                    return;
                }
            }
            if(walkShop){
                PlannerSheet(R(22,100,295,145));
                Txt(R(36,109,270,26),"Shop access",16,TypeInk,true);
                Txt(R(36,138,270,24),loadingStreet<0?"No loading within 96 m":loadingMetres<0?"No walk to door":$"Unload at {Location(loadingStreet)} · walk {loadingMetres} m",14,loadingMetres<0?ErrorInk:AccentInk);
                Txt(R(36,165,270,23),fireAccess,13,SecondaryInk);
                Txt(R(36,186,270,22),customerAccess,13,SecondaryInk);
                var site=reviewSites[rowIndex];int id=RowId(rowIndex);var model=reviewTiles[rowIndex];
                int front=site?.street??sim.SiteFront(Footprint.At(id,model));
                var access=SurveyAccessForRow(id,model,front,site?.fit.yaw??view.LotFacing(id,model),site);
                Txt(R(36,211,270,23),(access.fromStreet==null?"Door blocked":"Door connected")+"   ·   "+access.usable+" on-site bays",13,TypeInk,true);
                if(customerWalk!=null)for(int k=1;k<customerWalk.points.Count;k++)
                    DesignLine(Project(customerWalk.points[k-1]),Project(customerWalk.points[k]),3,Mint);
                if(loadingStreet>=0){
                    var at=Project(Pos(loadingStreet%N,loadingStreet/N));
                    for(int j=1;j<supplyWalk.Count;j++)DesignLine(Project(supplyWalk[j-1]),Project(supplyWalk[j]),3,Gold);
                    Fill(R(at.x-5,at.y-5,10,10),Gold,5);
                }
            }
            foreach(var gap in heldBends){
                var points=gap.points;
                for(int i=0;i<points.Length;i++)DesignLine(Project(points[i]),Project(points[(i+1)%points.Length]),2,Gold);
                var pt=Project(points[points.Length/2]);
                var label=R(Mathf.Clamp(pt.x-68,12,x-140),Mathf.Clamp(pt.y-24,96,H-130),136,24);
                Fill(label,Ink,6);Txt(label,$"{gap.length} m · ≈{gap.area:0} m²",12,Gold,true,1);
                if(Action(label,gap.reason+" · Fit to bend")){FitBend(heldBends.IndexOf(gap));return;}
            }
            foreach(var gap in heldGaps){
                Vector2 ScreenPoint(Vector2Int v)=>Project(new Vector3(v.x,.5f,v.y));
                var a=ScreenPoint(gap.a);var b=ScreenPoint(gap.b);var c=ScreenPoint(gap.b+gap.depth);var d=ScreenPoint(gap.a+gap.depth);
                DesignLine(a,b,2,Gold);DesignLine(b,c,2,Gold);DesignLine(c,d,2,Gold);DesignLine(d,a,2,Gold);
                int len=Mathf.RoundToInt((gap.a-gap.b).magnitude);
                var r=R(c.x-68,c.y-24,136,24);
                if(c.x<x-68&&c.y>115&&(!walkShop||c.x>388||c.y>272)){
                    Fill(r,Ink,6);Txt(r,$"+ {len} m · ≤{len*gap.depth.magnitude:0} m²",12,Gold,true,1);
                    if(Action(r,gap.reason+" · Try fitting a lot")){FitGap(heldGaps.IndexOf(gap));return;}
                }
            }
            bool Covered(Vector2 at,float radius=16)=>at.x<radius||at.x>x-radius||at.y<80+radius||at.y>H-80-radius||
                walkShop&&at.x<318+radius&&at.y<246+radius||
                resumedFrom==0&&at.x>W-465-radius&&at.y<136+radius;
            badgePoints.Clear();
            for(int k=0;k<skipped.Count;k++){
                var hole=skipped[k];var pt=Project(hole.site?.fit.Center??hole.box.Center);
                if(Covered(pt,showFuture?42:17))continue;
                badgePoints.Add(pt);
                if(showFuture&&streetStudy){
                    Fill(R(pt.x-41,pt.y-15,82,30),Gold,7);Txt(R(pt.x-41,pt.y-15,82,30),"Later",14,Ink,true,1);continue;
                }
                var restore=R(pt.x-16,pt.y-16,32,32);Fill(restore,Gold,16);Txt(restore,"+",19,Ink,true,1);
                if(Action(restore,"Restore skipped lot")){ReturnLot(k);return;}
            }
            if(reviewSites[rowIndex] is CurveParcel focusLot)
                for(int j=0;j<focusLot.ring.Length;j++)
                    DesignLine(Project(focusLot.Point(j)),Project(focusLot.Point((j+1)%focusLot.ring.Length)),3,Gold);
            for(int j=0;j<n;j++){
                int i=(j+rowIndex)%n;
                bool group=distance>285&&n>=10&&i!=rowIndex&&i!=rowProblem;
                if(group&&i>0&&i%6!=0&&i-1!=rowIndex&&i-1!=rowProblem&&QuotePermit(i-1)==QuotePermit(i))continue;
                int repeat=1;
                if(group)while(i+repeat<n&&(i+repeat)%6!=0&&i+repeat!=rowIndex&&i+repeat!=rowProblem&&QuotePermit(i+repeat)==QuotePermit(i))repeat++;
                var pos=Project(reviewSites[i]?.fit.Center??reviewBoxes[i].Center);
                if(pos.x<x-20&&pos.y>92&&pos.y<H-95){
                    var origin=pos;
                    for(int shift=1;shift<=n+10&&(Covered(pos)||badgePoints.Exists(p=>(p-pos).sqrMagnitude<1100));shift++)
                        pos.y=origin.y+(shift%2==1?1:-1)*((shift+1)/2)*33;
                    if(Covered(pos)||badgePoints.Exists(p=>(p-pos).sqrMagnitude<1100))continue;
                    if(pos!=origin)DesignLine(origin,pos,1,Gold);
                    badgePoints.Add(pos);
                    var badge=R(pos.x-15,pos.y-15,30,30);
                    Fill(badge,i==rowProblem?Rose:i==rowIndex?Mint:QuotePermit(i)==Permit.Size||QuotePermit(i)==Permit.Demand?Solid(0x985431):QuotePermit(i)==Permit.Review||QuotePermit(i)==Permit.Ready?Solid(0x176758):Solid(0x893e4c),15);Txt(badge,repeat>1?"×"+repeat:(i+1).ToString()+(i==rowProblem?"!":QuotePermit(i)==Permit.Size||QuotePermit(i)==Permit.Demand?"~":QuotePermit(i)==Permit.Ready?"✓":QuotePermit(i)==Permit.Review?"?":"!"),12,i==rowIndex?Ink:White,true,1);
                    if(Action(badge,"Select title "+(i+1)+" · "+QuotePermit(i))){rowIndex=i;foldBlock=false;if(blockTab!=0)blockTab=6;ReviewQuote();return;}
                }
            }
            var mark=Project(reviewSites[rowIndex]?.fit.Center??reviewBoxes[rowIndex].Center);
            if(mark.x>=x-20||mark.x<20||mark.y<90||mark.y>H-90){
                var edge=new Vector2(Mathf.Clamp(mark.x,30,x-32),Mathf.Clamp(mark.y,95,H-94));
                DesignLine(edge,new Vector2(x,y+119),2,Gold);
                Fill(R(edge.x-10,edge.y-10,20,20),Mint,10);
            }
            ParcelGrips(x);
            if(BlockInspector(x,y))return;
            x+=14;y+=101;
            if(PlannerButton(R(x+142,y,60,32),"Find"))FindProposal();
            Txt(R(x,y,142,32),$"Property  {rowIndex+1} / {n}",18,TypeInk,true);
            int step=PlannerButton(R(x+210,y,40,32),"‹")?-1:PlannerButton(R(x+258,y,40,32),"›")?1:0;
            if(step!=0){rowIndex=(rowIndex+n+step)%n;ReviewQuote();}
            Txt(R(x,y+34,300,22),rowDetail,14,TypeInk);
            Txt(R(x,y+57,300,21),rowStatus+" · "+QuoteStarts+"/"+n+" eligible",12,SecondaryInk);
            Txt(R(x,y+76,300,20),marketLine,12,SecondaryInk);
            bool Pair(int side,int line,string label,bool active=false)=>PlannerButton(R(x+side*152,y+line,146,32),label,active);
            if(!gridReview&&!seamUnlocked){if(PlannerButton(R(x,y+98,298,32),"Unlock fixed widths"))seamUnlocked=true;}
            else if(!gridReview&&n==1){
                var site=reviewSites[0];
                Txt(R(x,y+98,298,32),$"{StreetWidth(site)} × {StreetDepth(site)} m   ·   {site.fit.area} m² of land",14,AccentInk,true);
            }else if(!gridReview){
            int move=Pair(0,98,"Seam −1 m")?-1:Pair(1,98,"Seam +1 m")?1:0;
            if(move!=0&&!MoveSeam(move))Notify(seamReason??"Select adjoining lots with a movable boundary");
            }else Txt(R(x,y+98,298,32),"Grid lots · fixed shared edges",13,SecondaryInk);
            if(Pair(0,138,"Paint site")){PaintAddress();return;}
            if(Pair(1,138,"Skip")&&n>1){SkipLot();return;}
            if(Pair(0,178,streetStudy?(showFuture?"Painted plan":"Full build-out"):"First openings",streetStudy)){
                if(streetStudy&&!showFuture)showFuture=true;
                else{streetStudy=!streetStudy;showFuture=false;}
                ReviewQuote();
            }
            if(Pair(1,178,"Finishes",finishesOpen))finishesOpen=!finishesOpen;
            if(finishesOpen){
            if(Pair(0,222,"Street palette"))StyleRow(true);
            if(Pair(1,222,"Vary this lot"))StyleRow(false);
            var t=reviewTiles[rowIndex];
            var style=t.style;
            if(Event.current.type==EventType.Repaint){
                if(style.wall>0)Fill(R(x,y+263,68,3),(Color)new Color32(Lot.Masonry[style.wall-1].r,Lot.Masonry[style.wall-1].g,Lot.Masonry[style.wall-1].b,255));
                if(style.trim>0)Fill(R(x+70,y+263,68,3),(Color)new Color32(Lot.Joinery[style.trim-1].r,Lot.Joinery[style.trim-1].g,Lot.Joinery[style.trim-1].b,255));
            }
            if(PlannerButton(R(x,y+267,68,26),"Wall "+style.wall))style.wall=(byte)((style.wall+1)%(Lot.Masonry.Length+1));
            if(PlannerButton(R(x+70,y+267,68,26),"Trim "+style.trim))style.trim=(byte)((style.trim+1)%(Lot.Joinery.Length+1));
            var roofShape=reviewSites[rowIndex]?.Envelope(t);
            bool shaped=roofShape?.court==true;
            bool unsupported=shaped&&style.roof==RoofStyle.Hip;
            if(PlannerButton(R(x+140,y+267,77,26),unsupported?"Auto*":style.roof.ToString(),false,
                unsupported?"Courtyards use a flat roof.":"Cycle roof treatment"))
                style.roof=(RoofStyle)(((int)style.roof+1)%(shaped?4:5));
            if(PlannerButton(R(x+220,y+267,78,26),"Save",false,"Save all finishes in street order")){
                copiedStyle=t.style;StoreLayout();
            }
            Facade Band(int index,Facade value,string hint)=>PlannerButton(R(x+index*100,y+300,97,28),value.ToString(),false,hint)?
                (Facade)(((int)value+1)%4):value;
            style.ground=Band(0,style.ground,"Ground floor");style.middle=Band(1,style.middle,"Upper floors");style.top=Band(2,style.top,"Top floor");
            if(roofShape!=null&&PlannerButton(R(x+160,y+345,60,28),style.plain?"Plain":"Detail",!style.plain,"Toggle façade and roof decorations"))style.plain=!style.plain;
            if(style.Key!=t.style.Key&&style.Valid){t.style=style;reviewTiles[rowIndex]=t;streetStudy=true;ReviewQuote();}
            }else{
                if(Pair(0,220,n==1?"Reset lot":"Reset row")){if(resumedFrom!=0)ResumeStage(System.Array.Find(wallet.rows,r=>r.number==resumedFrom));else ResetRow();}
                if(Pair(1,220,skipped.Count>0?"Restore last":"Save layout")){
                    if(skipped.Count>0)ReturnLot(skipped.Count-1);else StoreLayout();
                }
                var tile=reviewTiles[rowIndex];
                if(!gridReview&&tile.blockForm!=4){
                    if(Pair(0,259,"Shape · "+Forms[tile.blockForm],choosingForm))choosingForm=!choosingForm;
                    if(choosingForm){
                        PlannerSheet(R(x-245,y+127,219,168));
                        Txt(R(x-232,y+132,197,25),"Building shape",14,TypeInk,true);
                        for(byte form=0;form<4;form++){
                            var candidate=tile;candidate.blockForm=form;
                            var envelope=reviewSites[rowIndex].Envelope(candidate);
                            string reason=drawnSites.Contains(RowId(rowIndex))?"Painted site":
                                form==0?null:envelope==null?"Custom footprint":
                                form==2&&!envelope.ell?"Needs 17 × 18 m":form==3&&!envelope.court?"Needs 23 × 23 m":null;
                            var item=R(x-235,y+159+form*33,199,30);
                            if(reason!=null)Txt(item,Forms[form]+" · "+reason,12,SecondaryInk);
                            else if(PlannerButton(item,Forms[form],form==tile.blockForm)){
                                if(ChooseForm(form))choosingForm=false;
                                else Notify("The door needs a clear route to the street");
                                return;
                            }
                        }
                    }
                    if(tile.kind==Kind.Homes&&reviewSites[rowIndex].RectangleShape&&reviewSites[rowIndex].FrontMetres<=16){
                        if(Pair(1,259,"Share title")&&!ShareTerrace())Notify("Use matching home plans and finishes without parking");
                    }else if(Pair(1,259,"Copy ground"))CopyGround(false);
                }else if(tile.blockForm==4)Txt(R(x,y+258,298,30),"2 doors · 1 sale · Rebuild together",14,Gold,true);
                else if(Pair(0,259,"Copy ground"))CopyGround(false);
                if(!gridReview&&(drawnSites.Contains(RowId(rowIndex))||savedGround?.Length>0)){
                    if(PlannerButton(R(x,y+295,146,24),"Repeat yard"))CopyGround(false);
                    if(PlannerButton(R(x+152,y+295,146,24),"Mirror yard"))CopyGround(true);
                }else if(!gridReview&&heldGaps.Count>0&&reviewFollow&&reviewSites.Count==FollowLimit){
                    if(PlannerButton(R(x,y+295,298,25),"Buy and review remaining frontage")){ContinueStreet();return;}
                }else if(!gridReview&&heldGaps.Count>0&&seamUnlocked){
                    if(PlannerButton(R(x,y+295,298,25),"Spread over unlocked neighbors")&&!SpreadGap(heldGaps.Count-1))
                        Notify("Needs two unpainted neighbors on a straight curb");
                }else if(rowStop!=null&&(!reviewFollow||heldBends.Count>0))Txt(R(x,y+296,300,22),rowStop,12,SecondaryInk);
            }
            if(!gridReview&&!finishesOpen){
                int id=RowId(rowIndex);
                if(PlannerButton(R(x,y+321,68,30),pinnedLots.Contains(id)?"Unpin":"Pin",pinnedLots.Contains(id))){
                    if(!pinnedLots.Add(id))pinnedLots.Remove(id);
                }
                if(!paired){
                    string option=frontOption==0?"More lots":frontOption==1?"Deep yards":frontOption==2?"Walkway":frontOption==3?"Full gap":frontOption==4?"Turn row":"Narrow turn";
                    if(PlannerButton(R(x+72,y+321,101,30),option))frontOption=(frontOption+1)%6;
                    if(PlannerButton(R(x+177,y+321,123,30),pickingFront?"Stop picking":frontOption>=4?"Pick road":"Second street",pickingFront))pickingFront=!pickingFront;
                }else if(PlannerButton(R(x+75,y+321,220,30),crossing==null?$"Land · {Mathf.Max(0,surveyLand-TitleArea()+GapLand(out _)):N0} m² free":$"Walk · {passageArea} m² reserved"))blockTab=5;
            }
            Txt(R(x,y+353,220,27),rowError??$"Floor {reviewArea:N0} m²   ·   {Money(rowBill-initialBill)} change",13,rowError==null?AccentInk:ErrorInk,true);
            if(undoStreet!=null&&PlannerButton(R(x+222,y+352,76,30),"Undo"))undoStreet();
            if(Pair(0,394,"Cancel"))PickTool(0);
            else if(Pair(1,394,works.active?"Buy both":n==1?"Buy lot":"Buy row",rowError==null))ApplyRow();
        }
    }
}
