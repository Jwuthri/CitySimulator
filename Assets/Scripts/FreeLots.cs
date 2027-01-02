using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static Haven.FrontageStudy;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class CurveParcel
    {
        public bool free;
        [NonSerialized] internal int winding;
        [NonSerialized] internal List<Vector3Int> triangles;
        internal const int MaxCorners=24;

        // Clip ears in integer centimetres. Both the ground mesh and the
        // ownership test use these triangles, including around reentrant corners.
        bool Triangulate(){
            long area=0;
            var ids=new List<int>(ring.Length);
            for(int i=0;i<ring.Length;i++){
                ids.Add(i);
                var u=ring[i];var v=ring[(i+1)%ring.Length];
                if((u-v).sqrMagnitude<10000 || Cross(u,v,ring[(i+2)%ring.Length])==0)return false;
                area+=Cross(ring[0],u,v);
            }
            winding=Math.Sign(area);
            if(winding<0)ids.Reverse();
            triangles=new(ring.Length-2);
            while(ids.Count>2){
                int count=ids.Count;
                for(int i=0;i<count;i++){
                    int l=ids[(i+count-1)%count],m=ids[i],r=ids[(i+1)%count];
                    var a=ring[l];var b=ring[m];var c=ring[r];
                    if(Cross(a,b,c)<=0)continue;
                    bool clear=true;
                    foreach(int j in ids){
                        if(j==l||j==m||j==r)continue;
                        var q=ring[j];
                        if(Cross(a,b,q)>=0&&Cross(b,c,q)>=0&&Cross(c,a,q)>=0){clear=false;break;}
                    }
                    if(!clear)continue;
                    triangles.Add(new(l,m,r));ids.RemoveAt(i);break;
                }
                if(ids.Count==count)return false;
            }
            return true;
        }

        internal bool Contains(Vector3 point){
            var q=Cm(point);
            foreach(var f in triangles)
                if(Cross(ring[f.x],ring[f.y],q)>=0&&Cross(ring[f.y],ring[f.z],q)>=0&&
                    Cross(ring[f.z],ring[f.x],q)>=0)return true;
            return false;
        }

        internal bool NearEdge(Vector3 point,float distance){
            for(int i=0;i<ring.Length;i++){
                Vector3 start=Point(i),edge=Point((i+1)%ring.Length)-start;
                Vector3 d=point-start;
                if((d-edge*Clamp01(Vector3.Dot(d,edge)/edge.sqrMagnitude)).sqrMagnitude<distance*distance)return true;
            }
            return false;
        }

        internal const string NoBuildingSpace="Leave 12 × 12 m along a street";
        internal string SurveyShape(){
            if(ring==null||ring.Length<4||ring.Length>MaxCorners)return "Use 4–24 corners";
            var survey=new FrontageStudy();
            survey.ring.AddRange(ring);
            if(!survey.Simple())return "Keep the outline on land without crossing edges";
            var lo=ring[0];var hi=lo;
            foreach(var v in ring){lo=Vector2Int.Min(lo,v);hi=Vector2Int.Max(hi,v);}
            if(hi.x-lo.x>14400||hi.y-lo.y>14400)return "Keep the site within 144 m on each axis";
            if(!Triangulate())return "Move a corner away from the adjacent edge";

            if(sideGarden){
                if(streetLot||painted||ring.Length!=6)return "Invalid garden";
                var frontSpan=ring[1]-ring[0];var gardenDepth=ring[5]-ring[0];
                var strip=ring[3]-ring[2];
                if(frontSpan.x*frontSpan.y!=0||gardenDepth.x*gardenDepth.y!=0||Vector2.Dot(frontSpan,gardenDepth)!=0||
                   Vector2.Dot(strip,frontSpan)<=0||Vector2.Dot(strip,gardenDepth)!=0||strip.magnitude>3200||
                   ring[4]!=ring[1]+gardenDepth+strip||ring[2]!=ring[1]+Vector2Int.RoundToInt(((Vector2)gardenDepth).normalized*100)||
                   frontSpan.magnitude<800||gardenDepth.magnitude<1200||frontSpan.magnitude>9600||gardenDepth.magnitude>9600)return "Invalid garden boundary";
                frame=(Point(1)+Point(5))*.5f;
                fit=new ParcelFit{street=street,span=(ushort)(RoundToInt(frontSpan.magnitude)-200),run=(ushort)(RoundToInt(gardenDepth.magnitude)-200),
                    yaw=(short)RoundToInt(Atan2(gardenDepth.x,gardenDepth.y)*Rad2Deg),area=(ushort)RoundToInt((float)survey.Area())};
                return IndexCells((lo.x+800)/1600,(hi.x+800)/1600,(lo.y+800)/1600,(hi.y+800)/1600)?null:"No usable ground";
            }
            if(streetLot){
                if(!RectangleShape||FrontMetres<8||RearMetres<12||FrontMetres>96||RearMetres>96||
                    System.Array.Exists(ring,v=>v.x%100!=0||v.y%100!=0))return "Invalid street parcel";
                var axisBack=ring[3]-ring[0];
                frame=(Point(0)+Point(2))*.5f;
                fit=new ParcelFit{span=(ushort)((FrontMetres-2)*100),run=(ushort)((RearMetres-2)*100),
                    yaw=(short)RoundToInt(Atan2(axisBack.x,axisBack.y)*Rad2Deg),street=street,
                    area=(ushort)(FrontMetres*RearMetres)};
                return IndexCells((lo.x+800)/1600,(hi.x+800)/1600,(lo.y+800)/1600,(hi.y+800)/1600)?null:"No usable ground";
            }

            // The first side is the frontage. At each candidate depth, project
            // boundary segments onto it. Unobstructed spans can fit a rectangular
            // building and parking court without paving across a notch.
            Vector3 axis=(Point(1)-Point(0)).normalized;
            Vector3 back=new Vector3(-axis.z,0,axis.x)*winding;
            float half=Min(49,Vector3.Distance(Point(1),Point(0))*.5f);
            var local=new Vector2[ring.Length];
            for(int i=0;i<ring.Length;i++){
                var delta=Point(i)-Portal;
                local[i]=new Vector2(Vector3.Dot(delta,axis),Vector3.Dot(delta,back));
            }
            local[0].y=local[1].y=0;
            var spans=new List<Vector2>(ring.Length);
            float width=0,length=0,offset=0;
            // Preserve existing fits. If none worked, allow the rear edge
            // exactly at 12 m since the building already has a 1 m setback.
            for(int pass=0;pass<2&&width==0;pass++)
            for(int run=12;run<=(pass==0?98:12);run++){
                spans.Clear();
                for(int i=1;i<local.Length;i++){
                    var a=local[i];var b=local[(i+1)%local.Length];
                    if(a.y>b.y)(a,b)=(b,a);
                    if(b.y<0||a.y>run||pass==1&&a.y==12)continue;
                    float u=a.y<0?Lerp(a.x,b.x,InverseLerp(a.y,b.y,0)):a.x;
                    float v=b.y>run?Lerp(a.x,b.x,InverseLerp(a.y,b.y,run)):b.x;
                    spans.Add(new(Min(u,v),Max(u,v)));
                }
                spans.Add(new(half,half));
                spans.Sort((a,b)=>a.x.CompareTo(b.x));
                float left=-half;
                foreach(var s in spans){
                    // One metre on all sides covers rounding yaw to a degree.
                    float w=Min(half,s.x)-left-2;
                    if(w>=10 && w*(run-2)>width*length){
                        width=w;length=run-2;offset=left+1+w*.5f;
                    }
                    left=Max(left,s.y);
                }
            }
            if(width==0)return NoBuildingSpace;
            frame=Portal+axis*offset+back*(length*.5f+1);
            fit=new ParcelFit{span=(ushort)FloorToInt(width*100),run=(ushort)FloorToInt(length*100),
                yaw=(short)RoundToInt(Atan2(back.x,back.z)*Rad2Deg),street=street,area=(ushort)RoundToInt((float)survey.Area())};
            return IndexCells((lo.x+800)/1600,(hi.x+800)/1600,(lo.y+800)/1600,(hi.y+800)/1600)?null:"No usable ground";
        }
    }

    public static partial class Curves
    {
        // Only the front edge grants access. An unrelated road behind the
        // building must not take over when its original street is removed.
        internal static bool AttachShape(Tile[] map,CurveParcel p){
            Vector3 door=p.Portal;
            Vector3 outside=Quaternion.Euler(0,p.fit.yaw,0)*Vector3.back;
            int x=RoundToInt(door.x/Size),z=RoundToInt(door.z/Size);
            float best=float.MaxValue;
            for(int j=Max(0,z-2);j<=Min(N-1,z+2);j++)
            for(int i=Max(0,x-2);i<=Min(N-1,x+2);i++){
                int id=Index(i,j);
                ref var t=ref map[id];
                if(t.kind!=Kind.Road||t.land!=Land.Plain||t.mapped)continue;
                var delta=Center(map,id)-door;
                float depth=Vector3.Dot(delta,outside);
                if(depth<(t.corridor==6?2.95f:5)||depth>22||delta.sqrMagnitude-depth*depth>12*12||delta.sqrMagnitude>=best)continue;
                best=delta.sqrMagnitude;
                p.frontageWidth=t.corridor;
                p.street=p.fit.street=id;
                p.a=t.curveA;p.c=t.curveC;p.b=t.curveB;
            }
            return best<float.MaxValue;
        }

        static CurveParcel RestoreShape(CurveParcel saved,Tile[] map,WingPlan? draft){
            if((uint)saved.street>=Count||(uint)saved.address>=Count||
               saved.frontageWidth!=0&&saved.frontageWidth!=6&&saved.frontageWidth!=12&&saved.frontageWidth!=20||
               saved.from!=0||saved.to!=0||saved.side!=0||saved.depth!=0||
               (saved.a==saved.b ? saved.a!=0||saved.c!=0 : saved.b==saved.c)||
               (uint)saved.a>=Count||(uint)saved.b>=Count||(uint)saved.c>=Count)return null;
            var p=new CurveParcel{free=true,frontageWidth=saved.frontageWidth,painted=saved.painted,streetLot=saved.streetLot,compactDrive=saved.compactDrive,sideGarden=saved.sideGarden,ring=saved.ring,street=saved.street,a=saved.a,b=saved.b,c=saved.c};
            if(p.SurveyShape()!=null||!p.cells.Contains(saved.address)||
               (p.Portal-GridPoint(p.street)).sqrMagnitude>42*42)return null;
            var road=map[p.street];
            if(road.kind==Kind.Road && (p.Parent(road)||!Curved(road)&&p.a==p.b)){
                var delta=Center(map,p.street)-p.Portal;
                float depth=Vector3.Dot(delta,Quaternion.Euler(0,p.fit.yaw,0)*Vector3.back);
                if(depth<(p.frontageWidth==6?2.95f:5)||depth>22||delta.sqrMagnitude-depth*depth>144)return null;
            }
            if(p.painted&&(p.streetLot||!p.PrepareBrush()))return null;
            p.Assign(saved.address);
            if(!p.FitsPlan(draft??map[saved.address].wings))return null;
            return p;
        }
    }

    public sealed partial class Mayor
    {
        bool freeShape;
        WingPlan copiedPaint;
        Vector2Int copiedSize;
        Tile FreePlan(CurveParcel p,Tile t){
            if(Catalog.Depot(t))return p.YardPlan(t);
            if(Catalog.ServiceSite(t.kind)&&!t.rules.Planned){
                t.rules=LotRules.Preset(1);
                t.rules.minFloors=(byte)Architecture.Storeys(t);
                t.rules.maxFloors=(byte)Max(8,t.rules.minFloors);
                t.rules.building=45;
            }
            var model=p.DistrictModel(tiles,t);
            if(copiedPaint.Custom&&p.FitsPlan(copiedPaint)&&model.rules.Allows(copiedPaint))
                model.wings=copiedPaint;
            return p.Measure(model);
        }
        bool FreeLot=>freeShape&&ChooseType&&(placeDepot||Zoned((Kind)tool)||Catalog.ServiceSite((Kind)tool));
        void ToggleServiceShape(){
            freeShape=!freeShape;brushNext=freeShape;
            corners.Clear();Preview();
        }
        readonly List<Vector2Int> corners=new(CurveParcel.MaxCorners);
        readonly FrontageStudy outline=new();

        string snapName;
        Vector2Int Corner(){
            Vector3 p=frontCursor??Pos(hover%N,hover/N);
            snapName=null;
            float closeRadius=DrawingZone?Clamp(distance*.011f,.75f,3):Clamp(distance*.023f,2,6);
            if(corners.Count>0&&Vector3.Distance(p,Position(corners[0]))<=closeRadius)return corners[0];
            if(Input.GetKey(KeyCode.LeftAlt)||Input.GetKey(KeyCode.RightAlt))return Cm(p);
            if(ZoneCompact&&snappedNode.HasValue&&snappedNode.Value.point==p){
                snapName=snappedNode.Value.curb?"Curb":"Dot";return Cm(p);
            }
            if(SnapBoundary(p,out var target))return target;
            float Snap(float x){
                float edge=DrawingZone?Round(x):Zoned((Kind)tool)?Round(x/ZoneStep)*ZoneStep:Round((x+8)/16)*16-8;
                return Abs(edge-x)<=1?edge:x;
            }
            p.x=Snap(p.x);p.z=Snap(p.z);
            if(corners.Count>0 && Vector3.Distance(p,Position(corners[0]))<=closeRadius)return corners[0];
            return Cm(p);
        }

        bool Closing=>hover>=0&&corners.Count>=4&&Corner()==corners[0];
        string ShapeHint(){
            if(Closing)return problem??(brushNext?"Close and paint":$"Close and buy   ·   ${price:N0}");
            if(corners.Count==0)return "Start beside a street";
            if(corners.Count==1)return "Mark the other end of the street edge";
            return corners.Count<4?"Add a corner":"Add a corner or click the first to finish";
        }
        void UndoCorner(){
            if(corners.Count>0)corners.RemoveAt(corners.Count-1);
            Preview();
        }
        void ClickCorner(){
            if(hover<0)return;
            if(!Closing){
                var point=Corner();
                if(corners.Contains(point)){Notify("Mark at least four distinct corners");return;}
                if(corners.Count>=CurveParcel.MaxCorners){Notify("Click the first corner to close the lot");return;}
                corners.Add(point);Preview();return;
            }
            FinishOutline();
        }
        bool DrawingZone=>ZoneCompact&&FreeLot&&!reviewingRow;
        void FinishOutline(){
            // A toolbar click has no map hover. Enter may have an unrelated
            // cursor position. Only survey the vertices the player committed.
            if(DrawingZone)hover=-1;
            Preview();
            if(problem!=null||frontParcels.Count!=1){Notify(problem??"Check the outline");return;}
            corners.Clear();
            if(addingLots)AppendStroke();
            else if(ZoneCompact){HoldRow();seamUnlocked=true;batchAll=false;if(queuedBrush>=0)BeginBrush(queuedBrush);}
            else if(brushNext||Catalog.ServiceSite((Kind)tool))BeginPlan(frontParcels[0]);
            else BuildRow();
        }

        CurveParcel SurveyOutline(List<Vector2Int> points,out string issue){
            var p=new CurveParcel{free=true,painted=brushNext||Catalog.ServiceSite((Kind)tool)};
            var vertices=new List<Vector2Int>(points);
            if(Zoned((Kind)tool)){
                // Intermediate dots on a straight boundary don't change ownership.
                for(int i=vertices.Count-1;i>=0&&vertices.Count>=4;i--){
                    var a=vertices[(i+vertices.Count-1)%vertices.Count];
                    var b=vertices[i];var c=vertices[(i+1)%vertices.Count];
                    if(Cross(a,b,c)==0&&Vector2.Dot(b-a,c-b)>0)vertices.RemoveAt(i);
                }
            }
            p.ring=vertices.ToArray();
            issue=p.SurveyShape();
            if(issue!=null&&issue!=CurveParcel.NoBuildingSpace)return p;
            bool fits=issue==null;
            if(fits&&Curves.AttachShape(tiles,p))return p;
            // Rotate only new zoning proposals. Saved titles keep their street.
            if(Zoned((Kind)tool))for(int start=1;start<vertices.Count;start++){
                if((vertices[(start+1)%vertices.Count]-vertices[start]).sqrMagnitude<1200*1200)continue;
                for(int j=0;j<vertices.Count;j++)p.ring[j]=vertices[(start+j)%vertices.Count];
                p.cells.Clear();
                if(p.SurveyShape()!=null)continue;
                fits=true;
                if(Curves.AttachShape(tiles,p)){issue=null;return p;}
            }
            issue=fits?"Put a buildable edge beside a street":CurveParcel.NoBuildingSpace;
            return p;
        }

        void PreviewShape(){
            hoverOrder=null;
            frontParcels.Clear();frontArea=frontBays=0;
            var ring=outline.ring;
            ring.Clear();ring.AddRange(corners);
            // Once the checkmark is available, preview exactly what it will
            // close. Moving to the toolbar must not draw an extra diagonal.
            if(hover>=0 && !Closing && ring.Count<CurveParcel.MaxCorners && !(DrawingZone&&corners.Count>=4)){
                var cursor=Corner();
                if(ring.Count==0||cursor!=ring[ring.Count-1])ring.Add(cursor);
            }
            if(ring.Count==0)return;
            outline.door=ring[0];
            var plan=Choice();
            if(ring.Count>=4){
                var p=SurveyOutline(ring,out problem);
                if(problem==null&&p.painted&&!p.PrepareBrush())problem="Leave more room behind the street edge for the brush";
                if(problem==null)problem=AllocateParcel(p,ParcelBook.For(tiles));
                if(problem==null){
                    var model=FreePlan(p,plan);
                    if(!CheckPolicy(p,model))return;
                    frontParcels.Add(p);brush.Add(p.address);
                    frontArea=p.fit.area;
                    frontBays=ParkingRows.Count(model.wings.site,p.fit.Width,p.fit.Depth);
                    if(Catalog.ServiceSite(model.kind))ShowReach(Footprint.At(p.address,model),model);
                    StudyBlockSite(p,model);
                    price=Catalog.Price(model);
                    if(price>wallet.Money)problem="Insufficient funds";
                    view.ShowPlan(default,model,pinInk,parcels:frontParcels);
                    return;
                }
            }
            view.ShowPlan(default,plan,pinInk,study:outline);
        }

        void CornerHandles(){
            if(Event.current.type!=EventType.Repaint)return;
            if(hover>=0){
                var next=Position(Corner());
                var at=Project(next);
                string length=corners.Count>0?$"  {Vector3.Distance(Position(corners[^1]),next):0.#} m":"";
                Fill(R(at.x-5,at.y-5,10,10),snapName==null?White:Mint,5);
                float left=Clamp(at.x-80,12,W-180),top=Max(84,at.y-44);
                if(UsesShelf&&ShelfBounds.Overlaps(R(left,top,164,26)))left=ShelfX-175;
                Fill(R(left,top,164,26),Ink,6);
                Txt(R(left,top,164,26),(snapName??"Free")+length,13,Mint,true,1);
            }
            for(int i=0;i<corners.Count;i++){
                var p=cam.WorldToScreenPoint(Position(corners[i]));
                if(p.z<=0)continue;
                float x=p.x/scale,y=H-p.y/scale,r=i==0?9:5;
                Fill(R(x-r-2,y-r-2,2*r+4,2*r+4),Ink,r+2);
                Fill(R(x-r,y-r,2*r,2*r),i==0?Gold:Mint,r);
                if(i==0)Fill(R(x-4,y-4,8,8),Ink,4);
            }
        }
    }
}
