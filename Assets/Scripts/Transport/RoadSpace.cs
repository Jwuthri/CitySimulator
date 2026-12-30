using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.FrontageStudy;

namespace Haven
{
    // Use the same centimetre separating-axis test as the parcel registry.
    // Edge contact is legal. A widened road cannot acquire part of a title.
    public static partial class Curves
    {
        internal static float PropertyOffset(byte width)=>width==0?PropertyLine:width*.5f+.18f;
        internal static bool CurveForSurvey(List<int> ids,int a,int c,int b){
            if(!Trace(new Arc(a,c,b),a,trace)||ids.Count!=trace.Count)return false;
            for(int j=0;j<ids.Count;j++)if(ids[j]!=trace[j])return false;
            return true;
        }
        internal static void SurveyInterval(ref Tile t,int j,int a,int c,int b){
            t.curveA=a;t.curveC=c;t.curveB=b;t.curveFrom=cuts[j];t.curveTo=cuts[j+1];
        }
        internal static bool RoadOverlap(in Tile road,int id,int cell,CurveParcel title=null){
            bool bend=Curved(road);
            Vector3 axis=Axes[road.turns&3];
            var center=GridPoint(id);
            float half=road.RoadWidth*.5f;
            var at=new Vector2Int(cell%N*1600,cell/N*1600);
            var box=new CurveParcel.Strip(at+new Vector2Int(-800,-800),at+new Vector2Int(800,-800),
                at+new Vector2Int(800,800),at+new Vector2Int(-800,800));
            int count=bend?Clamp(Length(road)/2+1,4,64):1;
            var a=center-axis*8;var u=axis;
            if(bend)PavementAxis(road,0,out a,out u);
            for(int j=1;j<=count;j++){
                var b=center+axis*8;var v=axis;
                if(bend)PavementAxis(road,(float)j/count,out b,out v);
                var left=Side(u)*half;var right=Side(v)*half;
                var band=new CurveParcel.Strip(Cm(a-left),Cm(a+left),Cm(b+right),Cm(b-right));
                if(title==null?band.Overlaps(box):title.Intersects(band))return true;
                u=v;a=b;
            }
            return false;
        }
        internal static bool InBoulevard(Tile[] map,int cell,CurveParcel title=null){
            int x=cell%N,z=cell/N;
            for(int v=Max(0,z-1);v<=Min(N-1,z+1);v++)
            for(int u=Max(0,x-1);u<=Min(N-1,x+1);u++){
                int i=Index(u,v);ref var road=ref map[i];
                if(road.corridor!=20||road.kind!=Kind.Road)continue;
                if(title!=null&&!title.free&&title.Parent(road)&&title.frontageWidth==20)continue;
                if(RoadOverlap(road,i,cell,title))return true;
            }
            return false;
        }
    }

    public sealed partial class Mayor
    {
        readonly HashSet<int> roadConflicts=new();
        void ConflictOutlines(){
            if(Event.current.type!=EventType.Repaint)return;
            var book=ParcelBook.For(tiles);
            foreach(int cell in roadConflicts){
                if(!book.sites.TryGetValue(cell,out var p))continue;
                var last=cam.WorldToScreenPoint(p.Point(p.ring.Length-1));
                for(int i=0;i<p.ring.Length;i++){
                    var next=cam.WorldToScreenPoint(p.Point(i));
                    if(last.z>0&&next.z>0){
                        var a=new Vector2(last.x/scale,H-last.y/scale);
                        var b=new Vector2(next.x/scale,H-next.y/scale);
                        DesignLine(a,b,4,Ink);DesignLine(a,b,2,Rose);
                    }
                    last=next;
                }
            }
        }
        void CheckRoadSpace(){
            roadConflicts.Clear();
            if((tool!=1&&tool!=CurveTool)||SamplingRoad||PlacingItem||brush.Count==0||problem!=null)return;
            bool curve=tool==CurveTool||diagonal;
            int firstPoint=StrokeStart,bend=StrokeHandle;
            var spec=Choice();
            if(spec.corridor!=0){
                problem=LaneLayout.WidthError(spec.lanes,spec.corridor);
                if(problem!=null)return;
                if(curve&&!Curves.CurveForSurvey(brush,firstPoint,bend,hover)){problem="Check curve endpoints";return;}
            }
            var book=ParcelBook.For(tiles);
            for(int j=0;j<brush.Count;j++){
                int id=brush[j];
                var before=tiles[id];
                if(curve&&before.kind!=Kind.Empty)continue;
                var road=spec;
                if(resurface){
                    if(!upgrades.TryGetValue(id,out road)||road.RoadWidth<=before.RoadWidth)continue;
                }else if(road.corridor==0)continue;
                else if(curve)Curves.SurveyInterval(ref road,j,firstPoint,bend,hover);
                else if(roadStroke.Count>1)road.turns=RoadTurns(roadStroke,roadStroke.IndexOf(id));
                if(before.land!=Land.Plain||before.metroStop||before.Median!=0||before.roundabout){
                    roadConflicts.Add(id);continue;
                }
                int x=id%N,z=id/N;
                for(int v=Max(0,z-2);v<=Min(N-1,z+2);v++)
                for(int u=Max(0,x-2);u<=Min(N-1,x+2);u++){
                    int cell=Index(u,v);
                    ref var t=ref tiles[cell];
                    if(book.At(cell,out var sites))foreach(var p in sites){
                        if(roadConflicts.Contains(p.address))continue;
                        if(Curves.RoadOverlap(road,id,cell,p))roadConflicts.Add(p.address);
                    }
                    if(cell==id||t.parcel.Active||t.kind==Kind.Road&&!t.mapped)continue;
                    if(t.kind==Kind.Empty&&t.land==Land.Plain&&!t.district.historic&&!Bay.Protected(cell)&&!t.metroStop&&
                       !metro.Overhead(cell)&&!rail.Overhead(cell)&&(!RealRegion.Active||RealRegion.Current.owners[cell]<0))continue;
                    if(Curves.RoadOverlap(road,id,cell))roadConflicts.Add(Footprint.Owner(tiles,cell));
                }
            }
            if(roadConflicts.Count==0)return;
            problem=roadConflicts.Count+" land conflicts   ·   No demolition";
            foreach(int cell in roadConflicts){
                if(book.sites.TryGetValue(cell,out var plot))foreach(int id in plot.cells)preview[id]=Solid(0xf06053,93);
                else preview[cell]=Rose;
            }
        }
    }
}
