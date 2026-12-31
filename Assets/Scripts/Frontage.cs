using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public static partial class Curves
    {
        public readonly struct Front
        {
            public readonly Vector3 edge,outward;
            public readonly int road;
            public readonly float u;
            public Front(Vector3 curb,Vector3 normal,int lot,float u=0){this.u=u;edge=curb;outward=normal;road=lot;}
        }
        // Walk one edge, never across to a parallel segment or around an intersection.
        // Each Bezier interval belongs to one graph tile. Deleted intervals break the trace.
        public static void Frontage(Tile[] map,int start,int end,List<Front> points,Vector3? press=null,Vector3? cursor=null,bool exact=false){
            points.Clear();
            if((uint)start>=Count||(uint)end>=Count)return;
            var at=press??GridPoint(start);var target=cursor??GridPoint(end);var drag=target-at;
            int first=-1,dir=0;float best=float.MaxValue,parameter=0,side=1;
            for(int z=Max(0,start/N-4);z<=Min(N-1,start/N+4);z++)
            for(int x=Max(0,start%N-4);x<=Min(N-1,start%N+4);x++){
                int id=Index(x,z);ref var t=ref map[id];
                if(t.kind!=Kind.Road||t.mapped||t.land!=Land.Plain)continue;
                bool bend=Curved(t);var arc=bend?new Arc(t):default;
                for(int k=0;k<(bend?7:2);k++){
                    if(!bend&&!Connected(map,id,k)&&!Connected(map,id,k+2))continue;
                    float u=Lerp(t.curveFrom,t.curveTo,k/6f);
                    var tangent=bend?arc.Tangent(u):Axes[k];
                    var normal=Side(tangent);
                    var offset=at-(bend?arc.Point(u):GridPoint(id));
                    float lateral=Vector3.Dot(offset,normal);
                    if(Abs(lateral)<(bend?4.8f:t.corridor==0?WalkEdge:t.RoadWidth*.5f)||Abs(lateral)>65)continue;
                    float along=Vector3.Dot(offset,tangent);
                    if(!bend&&Abs(along)>Size*.5f)continue;
                    float score=offset.sqrMagnitude+along*along-64*Abs(Vector3.Dot(tangent,drag.normalized));
                    if(score>=best)continue;
                    best=score;first=id;parameter=u;side=Sign(lateral);
                    dir=Vector3.Dot(tangent,drag)<0?-1:1;
                    if(!bend)dir*=k+1;
                }
            }
            if(first<0)return;
            ref var initial=ref map[first];
            if(!Curved(initial)){
                int axis=Abs(dir)-1;
                var normal=Side(Axes[axis])*side;
                int step=dir<0?axis+2:axis;
                int count=Min(60,RoundToInt(Abs(Vector3.Dot(drag,Axes[axis]))/Size)+1);
                if(exact)count=Clamp(CeilToInt((Vector3.Dot(target-GridPoint(first),Axes[axis])*Sign(dir)+Size*.5f)/Size),1,60);
                for(int j=0,id=first;j<count;j++){
                    var t=map[id];
                    if(t.mapped||t.land!=Land.Plain||Curved(t))break;
                    points.Add(new Front(GridPoint(id)+normal*(t.corridor==0?WalkEdge:t.RoadWidth*.5f),normal,id));
                    if(!Connected(map,id,step))break;
                    id+=Offsets[step];
                }
                return;
            }
            var curve=new Arc(initial);
            // Project the actual press to the chosen street. Grid centres
            // remain the fallback for keyboard and diagnostic gestures.
            if(press.HasValue){
                for(int k=0;k<4;k++){
                    var tangent=curve.Derivative(parameter);
                    parameter=Clamp(parameter+Vector3.Dot(at-curve.Point(parameter),tangent)/
                        Max(1,tangent.sqrMagnitude),initial.curveFrom,initial.curveTo);
                }
            }
            int nearest=0;
            float distance=float.MaxValue;
            Vector3 last=default;
            for(int id=first,j=0;j<96;j++){
                ref var t=ref map[id];
                if(t.corridor!=initial.corridor||!Same(initial,t)||t.mapped||t.land!=Land.Plain)break;
                float from=j==0?parameter:dir>0?t.curveFrom:t.curveTo;
                float to=dir>0?t.curveTo:t.curveFrom;
                for(int k=0;k<=8;k++){
                    float u=Lerp(from,to,k/8f);
                    var normal=Side(curve.Tangent(u))*side;
                    var p=curve.Point(u)+normal*(t.corridor==0?WalkEdge:t.RoadWidth*.5f);
                    if(points.Count>0&&(p-last).sqrMagnitude<36)continue;
                    last=p;points.Add(new Front(p,normal,id,u));
                    float d=(p-target).sqrMagnitude;
                    if(d<distance){distance=d;nearest=points.Count-1;}
                }
                int next=-1;
                for(int k=0;k<4;k++){
                    if(!Connected(map,id,k))continue;
                    int other=id+Offsets[k];
                    if(Same(initial,map[other])&&(dir>0?map[other].curveFrom:map[other].curveTo)==to){
                        next=other;break;
                    }
                }
                if(next<0)break;
                id=next;
            }
            if(points.Count>nearest+1)points.RemoveRange(nearest+1,points.Count-nearest-1);
            if(exact&&nearest>0){
                // Refine the coarse road walk at the actual release point.
                var lastPoint=points[nearest];
                var tile=map[lastPoint.road];
                float u=lastPoint.u;
                for(int k=0;k<4;k++){
                    var tangent=curve.Derivative(u);
                    u=Clamp(u+Vector3.Dot(target-curve.Point(u),tangent)/Max(1,tangent.sqrMagnitude),
                        tile.curveFrom,tile.curveTo);
                }
                var normal=Side(curve.Tangent(u))*side;
                points[nearest]=new Front(curve.Point(u)+normal*PropertyOffset(tile.corridor),normal,lastPoint.road,u);
            }
        }
    }

    public sealed partial class Mayor
    {
        readonly List<Curves.Front> frontage=new(128);
        readonly List<Footprint> frontLots=new(8);
        readonly List<int> quotedLots=new(8);
        readonly List<Footprint> quotedBoxes=new(8);
        string frontageStop;
        readonly FrontageStudy frontStudy=new();
        bool studyingFront,singleBend;
        bool FollowRoad=>RowLots&&followRoad;
        bool AlignedLot=>SingleLot && Zoned((Kind)tool);
        bool TryBend(){
            if(!AlignedLot||earth.grades.ContainsKey(hover))return false;
            bool drag=anchor>=0&&anchor!=hover;
            if(DotStroke)drag=(frontCursor.Value-frontPress.Value).sqrMagnitude>=64;
            if(drag&&(!frontPress.HasValue||!StreetSizing))return false;
            int first=drag?anchor:hover;
            if(tiles[first].kind>=Kind.Homes&&!tiles[first].parcel.Active)return false;
            var press=drag?frontPress:frontCursor;
            Curves.Frontage(tiles,first,first,frontage,press,press);
            if(frontage.Count==0)return false;
            if(!Curves.Curved(tiles[frontage[0].road])){
                if(!StreetSizing||tiles[first].kind==Kind.Road&&!DotStroke)return false;
                if(tiles[first].parcel.Active&&(!press.HasValue||ParcelBook.For(tiles).sites.TryGetValue(first,out var own)&&(!own.free||own.Contains(press.Value))))return false;
                if(drag&&Abs(Vector3.Dot((frontCursor??press.Value)-press.Value,Vector3.Cross(Vector3.up,frontage[0].outward)))<
                    (tool==(int)Kind.Homes?8:12))return false;
                StraightFront(Choice(),true);return true;
            }
            if(drag&&!DotStroke||tiles[first].kind>=Kind.Homes)return false;
            if(drag)Curves.Frontage(tiles,first,hover,frontage,press,frontCursor,true);
            var point=drag?press.Value:frontCursor??Pos(hover%N,hover/N);
            if((frontage[0].edge-point).sqrMagnitude>24*24)return false;
            singleBend=true;studyingFront=false;frontageStop=null;
            frontParcels.Clear();frontArea=frontBays=0;
            PreviewParcels(Choice());
            return true;
        }
        Tile FrontPlan(){
            var plan=Choice();
            // Follow measures width along the curb, regardless of compass direction.
            if(frontage.Count>0 && !Curves.Curved(tiles[frontage[0].road]) &&
                Abs(frontage[0].outward.x)>.5f)
                (plan.lotWidth,plan.lotDepth)=(plan.lotDepth,plan.lotWidth);
            return plan;
        }
        bool measureReplay;
        Vector3? frontPress,frontCursor;
        bool MoveFrontPointer(Vector3 mouse){
            if(!(RowLots||AlignedLot||FreeLot)||diagnostic||hover<0){
                if(anchor<0)frontPress=null;
                frontCursor=null;return false;
            }
            var point=Ground(mouse);
            // Quantize hover at a metre to avoid rebuilding the city overlay
            // for sub-pixel camera drift. Freeze the press throughout the drag.
            var mark=SurveyPointer(UIPosition(mouse),point,anchor<0||Input.GetMouseButtonDown(0));
            bool moved=!frontCursor.HasValue||frontCursor.Value!=mark;
            frontCursor=mark;
            if(anchor<0||Input.GetMouseButtonDown(0))frontPress=mark;
            return moved;
        }
        bool StudyKey=>diagnostic?measureReplay:Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);
        bool AvailableFront(Footprint candidate){
            foreach(var prior in frontLots){
                if(prior.X<=candidate.Right&&candidate.X<=prior.Right&&prior.Z<=candidate.North&&candidate.Z<=prior.North)return false;
            }
            return true;
        }
        void PreviewFront(Tile plan){
            frontLots.Clear();frontageStop=null;frontParcels.Clear();frontArea=frontBays=0;
            Curves.Frontage(tiles,anchor>=0?anchor:hover,hover,frontage,anchor>=0?frontPress:frontCursor,frontCursor,DotStroke);
            plan=FrontPlan();
            studyingFront=FollowRoad&&StudyKey;
            if(studyingFront){
                // Study an offset over the same road. No ownership, price or
                // placement preview can survive a mouse-up in measure mode.
                int start=anchor>=0?anchor:hover;
                if(frontage.Count<2){problem="Drag along a road to measure a strip";return;}
                float depth=SmallPlots?SmallStreetSize(frontage[0].road).y:16*plan.Depth;
                if(!frontStudy.Measure(start,frontage,frontage.Count-1,depth)){
                    problem="Try a shorter or shallower strip";return;
                }
                view.ShowPlan(default,plan,pinInk,study:frontStudy);
                return;
            }
            if(FollowRoad&&StreetSizing&&TryJoinedRow(plan))return;
            if(frontage.Count>0&&Curves.Curved(tiles[frontage[0].road])){
                PreviewParcels(plan);return;
            }
            if(StreetSizing&&frontage.Count>0){StraightFront(plan,false);return;}
            int end=-1;
            for(int i=0;i<frontage.Count&&brush.Count<FollowLimit;i++){
                var sample=frontage[i];
                Vector3 normal=sample.outward;
                int w=plan.Width,d=plan.Depth;
                float support=8*(Abs(normal.x)*w+Abs(normal.z)*d);
                bool overlap=false,placed=false;
                string blocked=null;
                for(int setback=0;setback<=16;setback+=4){
                    Vector3 center=sample.edge+normal*(support+setback);
                    int x=FloorToInt(center.x/Size-(w-1)*.5f+.5f);
                    int z=FloorToInt(center.z/Size-(d-1)*.5f+.5f);
                    var b=new Footprint(x,z,w,d);
                    if(!AvailableFront(b)){overlap=true;break;}
                    if(!b.Fits){blocked="Map boundary";break;}
                    int road=sample.road;
                    int dx=Max(0,Max(b.X-road%N,road%N-b.Right)),dz=Max(0,Max(b.Z-road/N,road/N-b.North));
                    if(dx+dz>(plan.kind==Kind.Homes?1:2)||dx*dz!=0){blocked="No direct street access";continue;}
                    blocked=CheckSite(b);
                    if(blocked!=null){
                        if(blocked=="Leave space for the curved street"||b.Contains(road))continue;
                        break;
                    }
                    frontLots.Add(b);brush.Add(b.Address);
                    ShadeSite(b,Palette(tool,(byte)(brush.Count%2==0?82:49)));
                    end=i;placed=true;break;
                }
                if(!placed&&!overlap){
                    // Along a diagonal the next interval can meet the same site
                    // edge where this one only touches an inaccessible corner.
                    if(blocked=="No direct street access"&&end>=0&&i-end<=4)continue;
                    frontageStop=blocked??"No room at the curb";break;
                }
            }
            price=brush.Count*Catalog.Price(plan);
            if(brush.Count==0)problem=frontageStop??"Start beside a built street on dry land";
            else if(price>wallet.Money)problem="Insufficient funds";
            else view.ShowPlan(default,plan,pinInk,row:brush,front:frontage,through:end);
        }
        string FrontHint(){
            if(problem!=null)return problem;
            if(straightSurvey&&frontParcels.Count==1){
                var p=frontParcels[0];
                return $"{p.FrontMetres} × {p.RearMetres} m   ·   {frontArea:N0} m²   ·   ${price:N0}";
            }
            if(studyingFront)return $"Measure only   ·   {frontStudy.Area():N1} m²   ·   No purchase";
            string reason=frontageStop==null?"":"   ·   Stops here — "+frontageStop;
            if(subdivision.Count>0)return PlotSummary()+reason;
            return brush.Count+(brush.Count==1?" site":" sites")+(frontArea>0?$"   ·   {frontArea:N0} m²":"")+"   ·   $"+price.ToString("N0")+reason;
        }
        bool RevalidateFront(){
            if(FollowRoad&&(studyingFront||StudyKey)){Notify("Measurement only. Release Shift to place lots.");return false;}
            int oldPrice=price;
            quotedLots.Clear();quotedLots.AddRange(brush);
            quotedBoxes.Clear();quotedBoxes.AddRange(subdivision);
            quotedParcels.Clear();quotedParcels.AddRange(frontParcels);
            Preview();
            if(problem!=null||price!=oldPrice||quotedLots.Count!=brush.Count)return false;
            if(quotedParcels.Count!=frontParcels.Count||quotedBoxes.Count!=subdivision.Count)return false;
            for(int j=0;j<quotedBoxes.Count;j++){
                var a=quotedBoxes[j];var b=subdivision[j];
                if(a.X!=b.X||a.Z!=b.Z||a.Width!=b.Width||a.Depth!=b.Depth)return false;
            }
            for(int j=0;j<frontParcels.Count;j++)if(!frontParcels[j].SameQuote(quotedParcels[j]))return false;
            for(int j=0;j<brush.Count;j++)if(brush[j]!=quotedLots[j])return false;
            return true;
        }
    }
}
