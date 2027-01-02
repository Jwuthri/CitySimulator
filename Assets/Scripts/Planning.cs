using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
namespace Haven
{
    // One drag is one ordered road. Fill the grid boundaries crossed between
    // input frames and let the player retrace a section to erase it.
    internal sealed class StreetDrag
    {
        readonly List<int> cells=new();
        readonly Dictionary<int,int> order=new();
        internal void Clear(){cells.Clear();order.Clear();}
        internal void Begin(int id){Clear();Append(id);}
        internal bool Matches(int start,int end)=>cells.Count>0&&cells[0]==start&&cells[^1]==end;
        internal void CopyTo(List<int> path){path.Clear();path.AddRange(cells);}

        void Append(int id){
            if(order.TryGetValue(id,out int at)){
                while(cells.Count>at+1){
                    order.Remove(cells[^1]);cells.RemoveAt(cells.Count-1);
                }
                return;
            }
            order.Add(id,cells.Count);cells.Add(id);
        }
        internal void Move(int id){
            if((uint)id>=Count||cells.Count==0||cells[^1]==id)return;
            int from=cells[^1],x=from%N,z=from/N;
            int dx=id%N-x,dz=id/N-z;
            int w=Math.Abs(dx),h=Math.Abs(dz);
            // Compare distances to the next vertical and horizontal grid lines.
            // At an exact corner reverse the tie break on the return journey.
            for(int i=0,j=0;i<w||j<h;){
                int delta=(2*i+1)*h-(2*j+1)*w;
                if(delta<0||delta==0&&dx>0){x+=Math.Sign(dx);i++;}
                else{z+=Math.Sign(dz);j++;}
                Append(Index(x,z));
            }
        }
    }

    public sealed partial class Mayor
    {
        int personId=-1,personLot=-1,personSlot;
        void Record(Edit edit){
            if(edit.street)ReconcileJunctions(edit);
            if(history.Count>=20)history.RemoveAt(0);
            history.Add(edit);cityEdits++;
        }
        string CurveHint=>firstPoint<0?"1 / 3    Choose the start":bend<0?"2 / 3    Place the bend handle":"3 / 3    Choose the end";
        readonly List<int> roadStroke=new List<int>();
        readonly StreetDrag streetDrag=new();
        bool straightOnly;
        bool DrawingRoad=>tool==1&&!resurface&&!SamplingRoad&&!PlacingItem;
        bool FollowingStreetDrag=>DrawingRoad&&!straightOnly&&!Input.GetKey(KeyCode.LeftShift)&&!Input.GetKey(KeyCode.RightShift);
        int blockedRoadCell=-1;
        string RoadObstacle(int id){
            ref var t=ref tiles[id];
            if(t.kind==Kind.Road)return null;
            if(Bay.Protected(id))return "Route around the protected landmark";
            if(t.publicPath)return "Public path in the way";
            if(RealRegion.Active){
                int owner=RealRegion.Current.owners[id];
                if(owner>=0&&tiles[owner].mapped)return "Mapped building in the way";
            }
            if(ParcelBook.For(tiles).Occupied(id))return "Route around the property boundary";
            if(t.kind!=Kind.Empty){
                if(Zoned(t.kind)&&tiles[Footprint.Owner(tiles,id)].level==0)return "Zoned land · Clear the lot or go around";
                return t.kind==Kind.Park?"Park in the way":"Building in the way";
            }
            if(t.land==Land.Ridge)return "Slope too steep · Level or go around";
            return null;
        }
        readonly Dictionary<int,Tile> upgrades=new Dictionary<int,Tile>();
        bool reverseRoad;
        byte edgeChoice;
        bool EdgeOptions=>!editLanes&&(tool==1||tool==CurveTool)&&design[1]<=4;
        byte RoadEdge=>EdgeOptions?edgeChoice:(byte)0;

        byte RoadTurns(List<int> path,int j){
            int prev=j>0?j-1:0,next=Mathf.Min(path.Count-1,j+1);
            int enter=CommuteDirection(path[prev],path[prev+1]);
            int exit=CommuteDirection(path[next-1],path[next]);
            bool backwards=editLanes?LaneLayout.Backwards(draftLanes):reverseRoad;
            return (byte)(backwards?((exit^2)<<2)|(enter^2):(enter<<2)|exit);
        }

        void UpgradePreview(int design){
            upgrades.Clear();
            var specification=Choice();
            for(int j=0;j<roadStroke.Count;j++){
                int i=roadStroke[j];
                var t=tiles[i];
                if(t.kind!=Kind.Road||t.mapped||Bay.Protected(i)){
                    problem="Stay on adjoining city roads";
                    preview[i]=Rose;continue;
                }
                if(design==Catalog.Pedestrian && (t.metroStop||t.Median!=0)){
                    problem="Leave the station approach open";
                    preview[i]=Rose;continue;
                }
                if(specification.lanes!=0&&t.Median!=0){problem="Keep the station approach clear";preview[i]=Rose;continue;}
                byte turns=(design==Catalog.OneWay||editLanes)&&roadStroke.Count>1?RoadTurns(roadStroke,j):(byte)0;
                if(editLanes&&roadStroke.Count==1){
                    int mask=Streets.Links(tiles,i%N,i/N);
                    if(Curves.Curved(t)||mask!=5&&mask!=10){problem="Drag along this approach";preview[i]=Rose;continue;}
                    int dir=(t.lanes!=0||t.design==Catalog.OneWay)?t.turns&3:mask==5?0:1;
                    if(LaneLayout.Backwards(draftLanes))dir^=2;
                    turns=(byte)(dir*5);
                }
                byte edge=RoadEdge;
                if(t.design==design&&t.lanes==specification.lanes&&t.corridor==specification.corridor){
                    if(t.layout==edge && (design!=Catalog.OneWay&&!editLanes||turns==t.turns)){
                        if(HarborView.Wear(t)<5)continue;
                        price+=Catalog.RoadShare(t,Mathf.Max(1,Catalog.Price(specification)/4));
                        t.age=0;upgrades.Add(i,t);brush.Add(i);preview[i]=Mint;continue;
                    }
                }else {price+=Catalog.RoadShare(t,Catalog.Price(specification)*(t.land==Land.Sea?5:1));t.age=0;}
                t.lanes=specification.lanes;t.corridor=specification.corridor;
                t.design=design;t.turns=turns;t.layout=edge;
                if(t.furniture!=0&&!Pavement.Fits(tiles,i,t)){
                    problem="Remove conflicting furniture first";preview[i]=Rose;continue;
                }
                upgrades.Add(i,t);brush.Add(i);preview[i]=Mint;
            }
            if(problem==null && brush.Count>0 && (design==Catalog.Pedestrian||design==Catalog.OneWay) &&
               !buses.PreservesLines(upgrades))problem="Keep a route open between all bus stops";
        }

        void CurvePreview(){
            // ShowCurve draws the ribbon and handles, including invalid paths.
            // The brush only records which cells the transaction will change.
            if(hover<0)return;
            if(firstPoint<0||bend<0){
                if(firstPoint<0&&(tiles[hover].land==Land.Ridge||tiles[hover].kind!=Kind.Empty&&tiles[hover].kind!=Kind.Road))problem="Start on open land or a street";
                if(hover==firstPoint)problem="Move the bend away from the start";
                return;
            }
            TraceStreet(firstPoint,bend);
        }
        bool diagonal;
        int StrokeStart=>diagonal?anchor:firstPoint;
        int StrokeHandle=>diagonal?anchor:bend;
        // A two-by-two square of connected cells beside a diagonal makes
        // several junctions where the player intended a single turn.
        readonly HashSet<int> plannedRoad=new();
        int snapSource=-1,snapEnd=-1;
        readonly List<(int score,int id)> snapChoices=new();
        void SnapStreet(int raw){
            snapSource=snapEnd=-1;
            if(raw<0||anchor<0||raw==anchor||resurface||PlacingItem||SamplingRoad||
                Input.GetKey(KeyCode.LeftAlt)||Input.GetKey(KeyCode.RightAlt)||Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift))return;
            var start=Coord(anchor);var end=Coord(raw);
            if((end-start).sqrMagnitude<9)return;
            if(tiles[raw].kind==Kind.Road&&problem==null)return;
            // Only widen the search when the pointer is already beside a road.
            // Try the shortest displacements first and break ties at street ends.
            snapChoices.Clear();
            bool nearby=tiles[raw].kind==Kind.Road;
            for(int radius=1;radius<=3;radius++){
                if(radius>1&&!nearby)break;
                for(int dz=-radius;dz<=radius;dz++)for(int dx=-radius;dx<=radius;dx++){
                    if(Math.Max(Math.Abs(dx),Math.Abs(dz))!=radius)continue;
                    var point=end+new Vector2Int(dx,dz);
                    if(!Inside(point.x,point.y))continue;
                    int id=Index(point.x,point.y);
                    if(id==anchor)continue;
                    bool road=tiles[id].kind==Kind.Road;
                    if(!road&&(radius>1||point.x!=start.x&&point.y!=start.y))continue;
                    nearby|=road;
                    int links=road?Streets.Links(tiles,point.x,point.y):0;
                    snapChoices.Add(((dx*dx+dz*dz)*2+(road?((links&(links-1))==0?0:1):50),id));
                }
            }
            if(snapChoices.Count==0)return;
            snapChoices.Sort();
            foreach(var candidate in snapChoices){
                hover=candidate.id;
                Preview(true);
                if(problem!=null||brush.Count==0)continue;
                snapSource=raw;snapEnd=hover;break;
            }
            hover=snapEnd>=0?snapEnd:raw;
            Preview();
        }
        void CheckObliqueJoin(){
            if(tool!=1||resurface||SamplingRoad||PlacingItem||problem!=null)return;
            plannedRoad.Clear();plannedRoad.UnionWith(diagonal?brush:roadStroke);
            bool Road(int i)=>tiles[i].kind==Kind.Road||plannedRoad.Contains(i);
            bool Chord(int i)=>Curves.Curved(tiles[i])&&tiles[i].curveA==tiles[i].curveC;
            foreach(int id in brush){
                if(tiles[id].kind!=Kind.Empty)continue;
                for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2){
                    if((uint)(id%N+x)>=N||(uint)(id/N+z)>=N)continue;
                    int a=id+x,b=id+z*N,c=b+x;
                    if(!Road(a)||!Road(b)||!Road(c)||!diagonal&&!Chord(a)&&!Chord(b)&&!Chord(c))continue;
                    problem="Overlapping turns · approach at a wider angle";preview[id]=Rose;return;
                }
            }
        }
        void TraceStreet(int firstPoint,int bend){
            if(Curves.Plan(tiles,firstPoint,bend,hover,brush,out problem)){
                var choice=Choice();
                foreach(int id in brush)if(tiles[id].kind==Kind.Empty)price+=Catalog.Price(choice)*(tiles[id].land==Land.Sea?5:1);
                foreach(int id in brush)if(Bay.Protected(id))problem="Protected landmark";
                if(RealRegion.Active)foreach(int i in brush){
                    int owner=RealRegion.Current.owners[i];
                    if(owner>=0&&tiles[owner].mapped&&tiles[i].kind!=Kind.Road)problem="Clear mapped buildings first";
                    if(tiles[i].mapped&&i!=firstPoint&&i!=hover)problem="End the curve at the mapped street";
                }

            }
        }
        void ClickCurve(){
            if(hover<0)return;
            Preview();
            if(problem!=null){Notify(problem);return;}
            if(firstPoint<0)firstPoint=hover;
            else if(bend<0)bend=hover;
            else{
                LayArc(firstPoint,bend);
                firstPoint=bend=-1;
                RetireLesson(BendLesson);
            }
            Preview();
        }
        void LayArc(int firstPoint,int bend){
                var edit=new Edit{price=price,street=true};
                foreach(int i in brush){edit.ids.Add(i);edit.before.Add(tiles[i]);}
                Curves.Apply(tiles,brush,firstPoint,bend,hover);
                var choice=Choice();
                for(int j=0;j<edit.ids.Count;j++)
                    if(edit.before[j].kind==Kind.Empty){
                        ref Tile road=ref tiles[edit.ids[j]];
                        road.design=choice.design;road.lanes=choice.lanes;road.corridor=choice.corridor;
                        road.layout=RoadEdge;SetRoadLength(ref road,edit.ids[j]);
                        if(road.design==Catalog.OneWay||editLanes)road.turns=RoadTurns(brush,j);
                    }
                wallet.Money-=price;
                Record(edit);ApplyEdit(edit);PlayBuild();
        }
        void ChangeStop(int tile){
            if(buses.Lines[busIndex].surveyed){Notify("Surveyed route is read-only");return;}
            var stops=buses.Lines[busIndex].stops;
            bool remove=Array.IndexOf(stops,tile)>=0;
            if(tile<0&&stops.Length==0)return;
            var edit=new Edit{bus=busIndex,busBefore=buses.Lines[busIndex].Snapshot(),price=remove||tile<0?0:BusNetwork.StopPrice};
            if(tile<0){buses.Clear(busIndex);ForgetCosts(busIndex);}
            else{
                string error=remove?buses.Remove(busIndex,tile):buses.Add(busIndex,tile);
                if(error!=null){Notify(error);return;}
            }
            Record(edit);ApplyEdit(edit);PlayBuild();
        }
    }
}
