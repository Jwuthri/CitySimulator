using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
namespace Haven {
    public sealed partial class Mayor {
        bool reviewingRow,paintingRow,holdNextRow,reviewFollow,streetStudy;
        int rowIndex,rowBill;
        string rowDetail,rowStatus,rowError;
        int rowProblem,loadingStreet,walkSteps;
        bool walkShop;
        string customerAccess;
        readonly List<Vector3> supplyWalk=new();
        Tile rowBase;
        readonly List<CurveParcel> reviewSites=new(),resetSites=new();
        readonly List<Tile> reviewTiles=new();
        readonly HashSet<int> drawnSites=new();
        bool gridReview,reviewFill;
        readonly List<Footprint> reviewBoxes=new(),resetBoxes=new();
        readonly List<int> gridOwners=new();
        readonly List<(Vector2Int a,Vector2Int b,Vector2Int depth,string reason)> stripGaps=new(),heldGaps=new();
        int RowId(int i)=>reviewSites[i]?.address??reviewBoxes[i].Address;
        readonly List<(Vector3[] points,int length,float area,string reason)> bendGaps=new(),heldBends=new();
        void HoldRow(){
            heldBends.Clear();heldBends.AddRange(bendGaps);
            seamUnlocked=AutoSize||Painting;reviewFill=Painting;gridReview=!(FollowRoad||singleBend)||frontParcels.Count==0;
            heldGaps.Clear();heldGaps.AddRange(stripGaps);
            resetBoxes.Clear();
            reviewFollow=FollowRoad;rowBase=reviewFollow?FrontPlan():Choice();rowBase.level=0;
            resetSites.Clear();undoStreet=null;
            if(gridReview){
                foreach(int id in brush){
                    resetBoxes.Add(subdivision.Count>0?subdivision[resetBoxes.Count]:
                        new Footprint(id%N-(rowBase.Width-1)/2,id/N-(rowBase.Depth-1)/2,rowBase.Width,rowBase.Depth));
                }
            }else resetSites.AddRange(frontParcels);
            reviewingRow=true;streetStudy=false;anchor=-1;
            ResetRow();
        }
        void ResetRow(){
            rowIndex=0;drawnSites.Clear();reviewTiles.Clear();reviewSites.Clear();
            reviewBoxes.Clear();undoStreet=null;
            foreach(var b in resetBoxes){
                reviewBoxes.Add(b);reviewSites.Add(null);
                reviewTiles.Add(b.SizeTile(DistrictPlan.Apply(rowBase,tiles[b.Address].district,b.Address),b.Address));
            }
            foreach(var p in resetSites){reviewSites.Add(p);reviewTiles.Add(p.DistrictModel(tiles,rowBase));}
            if(rowPalette!=null)for(int i=0;i<reviewTiles.Count&&i<rowPalette.Length;i++){
                var t=reviewTiles[i];int key=rowPalette[i];
                var style=new BuildingStyle{finish=(byte)key,bands=(byte)(key>>8)};
                if(style.Valid){t.style=style;reviewTiles[i]=t;}
            }
            ReviewQuote();
        }
        void ReviewQuote(){
            Shader.SetGlobalFloat("_DataLayer",0);Shader.SetGlobalFloat("_OverlayActive",0);
            surveyMarkets.Clear();rowError=null;rowProblem=-1;rowBill=0;
            // Keep street order for the handles and address order for the permit market.
            var order=new List<int>(reviewSites.Count);
            for(int i=0;i<reviewSites.Count;i++)order.Add(i);
            order.Sort((a,b)=>RowId(a).CompareTo(RowId(b)));
            foreach(int i in order){
                var p=reviewSites[i];var t=reviewTiles[i];int id=RowId(i);
                var box=Footprint.At(id,t);
                int road=p?.street??sim.SiteFront(box),yaw=p?.fit.yaw??view.LotFacing(id,t);
                string error=p==null?CheckSite(box):ParcelConflict(tiles,ParcelBook.For(tiles),p);
                if(p!=null&&(tiles[id].kind!=Kind.Empty||tiles[p.street].kind!=Kind.Road||
                    (p.free?!StraightRoad(p.street):!p.Parent(tiles[p.street]))))error="Site changed";
                if(p!=null)foreach(int cell in p.cells)if(metro.Overhead(cell)||rail.Overhead(cell)||tiles[cell].metroStop)error="Transit clearance";
                var permit=sim.SurveyPermit(t,Footprint.At(id,t),out _,out _,out int available,surveyMarkets);
                int cost=Catalog.Price(t);rowBill+=cost;
                t.level=1;
                error??=PolicyIssue(id,p,t,road,yaw);
                if(error!=null&&rowError==null){rowProblem=i;rowError=$"Lot {i+1} · {error}";}
                if(i!=rowIndex)continue;
                var lot=new ParkingLot(id,t,road,yaw,p);
                walkShop=t.kind==Kind.Shops&&road>=0&&tiles[road].design==Catalog.Pedestrian;
                if(walkShop){
                    loadingStreet=sim.LoadingPoint(road,out walkSteps);
                    supplyWalk.Clear();
                    if(loadingStreet>=0&&lot.fromStreet!=null)
                        AppendWalk(supplyWalk,-1,-1,loadingStreet,road,Curves.Center(tiles,loadingStreet),lot.fromStreet.First);
                    customerAccess="No open public bay within 160 m";
                    float best=160;
                    foreach(var park in traffic.Parking.facilities){
                        if(!park.Public||!park.open||park.Taken(localTime*60)>=park.usable||
                            Journey.Blocks(park.id,id,N)>12)continue;
                        var route=ParkingWalk(park,lot);
                        if(route==null||route.Length>best)continue;
                        best=route.Length;
                        customerAccess=$"Parking {Location(park.id)} · {Money(park.fee)} · {best:0} m";
                    }
                }
                int area=p?.Envelope(t) is BlockEnvelope shell?Mathf.RoundToInt(shell.area*t.wings.Tallest):WingPlan.From(t).Area(t);
                rowDetail=$"{area} m²   ·   {lot.usable}/{lot.bays.Count} bays   ·   {Money(cost)}";
                string reason=permit switch{
                    Permit.Both=>"Power + water",Permit.Size=>"Too large",Permit.Review=>"In review",Permit.Demand=>"Low demand",
                    Permit.Road=>"No road",Permit.Power=>"Needs power",Permit.Water=>"Needs water",_=>"Ready"};
                rowStatus=$"{reason}  ·  {available} {(t.kind==Kind.Homes?"residents":"jobs")}  ·  "+(lot.fromStreet==null?"No walk":"Door linked");
            }
            if(rowBill>wallet.Money)rowError??="Insufficient funds";
            if(gridReview){
                gridOwners.Clear();foreach(var b in reviewBoxes)gridOwners.Add(b.Address);
                view.ShowPlan(default,reviewTiles[0],pinInk,row:gridOwners,plots:reviewBoxes,models:reviewTiles,buildings:streetStudy);
            }else view.ShowPlan(default,reviewTiles[0],pinInk,parcels:reviewSites,models:reviewTiles,buildings:streetStudy);
        }
        System.Action undoStreet;
        bool seamUnlocked;
        void RememberStreet(){
            var saved=reviewSites.ToArray();var boxes=reviewBoxes.ToArray();var plans=reviewTiles.ToArray();int selectedLot=rowIndex;
            undoStreet=()=>{
                reviewSites.Clear();reviewSites.AddRange(saved);reviewBoxes.Clear();reviewBoxes.AddRange(boxes);
                reviewTiles.Clear();reviewTiles.AddRange(plans);rowIndex=selectedLot;
                undoStreet=null;ReviewQuote();
            };
        }
        bool MoveSeam(int metres){
            int i=rowIndex;if(gridReview||i+1>=reviewSites.Count)return false;
            var a=reviewSites[i];var b=reviewSites[i+1];
            CurveParcel left,right;
            if(a.free&&b.free){
                if(a.ring.Length!=4||b.ring.Length!=4||a.ring[1]!=b.ring[0]||a.ring[2]!=b.ring[3])return false;
                var delta=Vector2Int.RoundToInt(((Vector2)(a.ring[1]-a.ring[0])).normalized*(100*metres));
                CurveParcel Shift(CurveParcel old,int end){
                    var p=new CurveParcel{free=true,streetLot=old.streetLot,street=old.street,ring=(Vector2Int[])old.ring.Clone()};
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
                var t=p.DistrictModel(tiles,rowBase);t.style=reviewTiles[j].style;
                return new ChildSite{shape=p,plan=t};
            }
            var l=Model(left,i);var r=Model(right,i+1);
            for(int j=i;j<=i+1;j++){
                if(!drawnSites.Contains(RowId(j)))continue;
                var old=reviewTiles[j];var generated=reviewSites[j].DistrictModel(tiles,rowBase);
                if(old.wings.site.Units>0||!SurfacesOnly(old,generated))return false;
                TransferGround(old,ref l,ref r,RowId(j));
                if(splitLoss>0){Notify($"{splitLoss} surface marks would be lost. Boundary unchanged.");return false;}
            }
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
                style.wall=(byte)(1+(all?i%3:style.wall)%Lot.Masonry.Length);
                style.trim=(byte)(1+(all?1:style.trim)%Lot.Joinery.Length);
                style.ground=Facade.Piers;style.middle=Facade.Ribbon;style.top=Facade.Frames;
                style.roof=(all?i%2==0:style.roof!=RoofStyle.Garden)?RoofStyle.Garden:RoofStyle.Auto;
                t.style=style;
                reviewTiles[i]=t;
            }
            streetStudy=true;ReviewQuote();
        }
        void ApplyRow(){
            int expected=rowBill;ReviewQuote();
            if(rowError!=null||rowBill!=expected){Notify(rowError??"Review the new total");return;}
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
            reviewingRow=false;TrackBlock(edit);wallet.Money-=rowBill;Record(edit);ApplyEdit(edit);PlayBuild();PickTool(0);
        }
        void RowSheet(){
            float x=W-350,y=98;
            int n=reviewSites.Count;
            if(walkShop){
                PlannerSheet(R(22,100,295,116));
                Txt(R(36,109,270,26),"Pedestrian shop",16,TypeInk,true);
                Txt(R(36,138,270,24),loadingStreet<0?"No loading within 96 m":$"Unload at {Location(loadingStreet)} · walk {walkSteps*Size} m",14,loadingStreet<0?ErrorInk:AccentInk);
                Txt(R(36,165,270,23),"No direct emergency vehicle access",13,SecondaryInk);
                Txt(R(36,186,270,22),customerAccess,13,SecondaryInk);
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
                if(label.Contains(mouseUI))tip=gap.reason;
            }
            foreach(var gap in heldGaps){
                Vector2 ScreenPoint(Vector2Int v)=>Project(new Vector3(v.x,.5f,v.y));
                var a=ScreenPoint(gap.a);var b=ScreenPoint(gap.b);var c=ScreenPoint(gap.b+gap.depth);var d=ScreenPoint(gap.a+gap.depth);
                DesignLine(a,b,2,Gold);DesignLine(b,c,2,Gold);DesignLine(c,d,2,Gold);DesignLine(d,a,2,Gold);
                int len=Mathf.RoundToInt((gap.a-gap.b).magnitude);
                var r=R(c.x-68,c.y-24,136,24);
                if(c.x<x-68&&c.y>115){Fill(r,Ink,6);Txt(r,$"{len} m · ≤{len*gap.depth.magnitude:0} m²",12,Gold,true,1);if(r.Contains(mouseUI))tip=gap.reason;}
            }
            for(int i=0;i<n;i++){
                var pos=Project(reviewSites[i]?.fit.Center??reviewBoxes[i].Center);
                if(pos.x<x-20&&pos.y>92&&pos.y<H-95){
                    var badge=R(pos.x-15,pos.y-15,30,30);
                    Fill(badge,i==rowProblem?Rose:i==rowIndex?Mint:Ink,15);Txt(badge,(i+1).ToString(),14,i==rowIndex?Ink:White,true,1);
                    if(Action(badge)){rowIndex=i;ReviewQuote();}
                }
            }
            PlannerSheet(R(x,y,328,467));x+=14;y+=12;
            Txt(R(x,y,198,32),$"Property  {rowIndex+1} / {n}",18,TypeInk,true);
            int step=PlannerButton(R(x+210,y,40,32),"‹")?-1:PlannerButton(R(x+258,y,40,32),"›")?1:0;
            if(step!=0){rowIndex=(rowIndex+n+step)%n;ReviewQuote();}
            Txt(R(x,y+40,300,24),rowDetail,14,TypeInk);
            Txt(R(x,y+65,300,24),rowStatus,13,SecondaryInk);
            bool Pair(int side,int line,string label,bool active=false)=>PlannerButton(R(x+side*152,y+line,146,32),label,active);
            if(!gridReview&&!seamUnlocked){if(PlannerButton(R(x,y+98,298,32),"Unlock fixed widths"))seamUnlocked=true;}
            else if(!gridReview){
            int move=Pair(0,98,"Seam −1 m")?-1:Pair(1,98,"Seam +1 m")?1:0;
            if(move!=0&&!MoveSeam(move))Notify("Select adjoining lots with a movable boundary");
            }else Txt(R(x,y+98,298,32),"Grid lots · fixed shared edges",13,SecondaryInk);
            if(Pair(0,138,"Paint site")){PaintAddress();return;}
            if(Pair(1,138,"Skip")&&n>1){
                RememberStreet();if(gridReview)reviewBoxes.RemoveAt(rowIndex);
                reviewSites.RemoveAt(rowIndex);reviewTiles.RemoveAt(rowIndex);rowIndex%=n-1;ReviewQuote();
            }
            if(Pair(0,188,"Street palette"))StyleRow(true);
            if(Pair(1,188,"Vary this lot"))StyleRow(false);
            if(Pair(0,228,"Street view",streetStudy)){streetStudy=!streetStudy;ReviewQuote();}
            if(Pair(1,228,"Reset row"))ResetRow();
            var t=reviewTiles[rowIndex];
            var style=t.style;
            if(PlannerButton(R(x,y+267,68,26),"Wall "+style.wall))style.wall=(byte)((style.wall+1)%(Lot.Masonry.Length+1));
            if(PlannerButton(R(x+70,y+267,68,26),"Trim "+style.trim))style.trim=(byte)((style.trim+1)%(Lot.Joinery.Length+1));
            bool shaped=reviewSites[rowIndex]?.Envelope(t)!=null;
            bool unsupported=shaped&&style.roof==RoofStyle.Hip;
            if(PlannerButton(R(x+140,y+267,77,26),unsupported?"Auto*":style.roof.ToString(),false,
                unsupported?"Hip roofs need a rectangular building. Cycle to a supported finish.":"Cycle roof treatment"))
                style.roof=(RoofStyle)(((int)style.roof+1)%(shaped?4:5));
            if(PlannerButton(R(x+220,y+267,78,26),"Save",false,"Save all finishes in street order")){
                copiedStyle=t.style;StoreLayout();
            }
            Facade Band(int index,Facade value,string hint)=>PlannerButton(R(x+index*100,y+300,97,28),value.ToString(),false,hint)?
                (Facade)(((int)value+1)%4):value;
            style.ground=Band(0,style.ground,"Ground floor");style.middle=Band(1,style.middle,"Upper floors");style.top=Band(2,style.top,"Top floor");
            if(shaped&&PlannerButton(R(x+160,y+345,60,28),style.plain?"Plain":"Detail",!style.plain,"Toggle façade and roof decorations"))style.plain=!style.plain;
            if(style.Key!=t.style.Key&&style.Valid){t.style=style;reviewTiles[rowIndex]=t;streetStudy=true;ReviewQuote();}
            Txt(R(x,y+346,300,26),rowError??$"{reviewSites.Count} titles    ·    {Money(rowBill)}",14,rowError==null?AccentInk:ErrorInk,true);
            if(undoStreet!=null&&PlannerButton(R(x+222,y+344,76,30),"Undo"))undoStreet();
            if(Pair(0,394,"Cancel"))PickTool(0);
            else if(Pair(1,394,"Buy row",rowError==null))ApplyRow();
        }
    }
}
