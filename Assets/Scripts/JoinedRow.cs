using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven {
    public static partial class Curves {
        internal static Vector3 RowTangent(Tile t,float u)=>new Arc(t).Tangent(u);
    }
    public sealed partial class Mayor {
        readonly List<int> rowRoads=new();
        readonly List<Curves.Front> rowTarget=new();
        // Preserve the original survey for ordinary single-section strokes.
        bool TryJoinedRow(Tile plan){
            if(anchor<0||hover<0||frontage.Count==0)return false;
            Curves.Frontage(tiles,hover,hover,rowTarget,frontCursor,frontCursor);
            if(rowTarget.Count==0)return false;
            var first=frontage[0];int goalRoad=rowTarget[0].road;
            int id=first.road,prev=-1;
            if(id==goalRoad)return false;
            bool mixed=false;
            rowRoads.Clear();
            while(rowRoads.Count<60){
                rowRoads.Add(id);
                if(id==goalRoad)break;
                int next=-1,choices=0;
                for(int k=0;k<4;k++){
                    if(!Curves.Connected(tiles,id,k))continue;
                    int n=id+(k==0?N:k==1?1:k==2?-N:-1);
                    if(n==prev||tiles[n].mapped||tiles[n].land!=Land.Plain)continue;
                    if(prev<0&&Dot(Coord(n)-Coord(id),Coord(goalRoad)-Coord(id))<=0)continue;
                    next=n;choices++;
                }
                if(choices>1&&prev>=0){
                    // A fork cannot silently turn into a through street on fallback.
                    rowRoads.RemoveAt(rowRoads.Count-1);
                    if(rowRoads.Count<2){problem="Choose a side of the junction";return true;}
                    goalRoad=id=prev;
                    mixed=true;break;
                }
                if(choices!=1||rowRoads.Contains(next))return false;
                if(!Curves.Curved(tiles[id])&&!Curves.Curved(tiles[next])&&prev>=0&&!Curves.Curved(tiles[prev])&&next-id!=id-prev)return false;
                mixed|=tiles[id].corridor!=tiles[next].corridor||tiles[id].curveA!=tiles[next].curveA||Curves.Curved(tiles[id])!=Curves.Curved(tiles[next]);
                prev=id;id=next;
            }
            if(!mixed||id!=goalRoad)return false;
            bool fork=goalRoad!=rowTarget[0].road;
            // Survey the straight section first in either drag direction.
            // Otherwise the curve can take the corner address before the row.
            var press=frontPress;var cursor=frontCursor;var lastFront=rowTarget[0];
            if(!fork&&Curves.Curved(tiles[first.road])&&!Curves.Curved(tiles[goalRoad])){
                rowRoads.Reverse();(first,lastFront)=(lastFront,first);
                goalRoad=lastFront.road;(press,cursor)=(cursor,press);
            }
            var original=frontage.ToArray();
            StartStrip();singleBend=false;
            Vector3 Travel(int i){
                int j=i+1<rowRoads.Count?i:i-1;
                var v=Coord(rowRoads[j+1])-Coord(rowRoads[j]);
                return new Vector3(v.x,0,v.y);
            }
            int side=Vector3.Dot(Vector3.Cross(Vector3.up,Travel(0)),first.outward)<0?-1:1;
            for(int i=0;i<rowRoads.Count&&frontParcels.Count<FollowLimit;){
                int a=rowRoads[i],end=i;var road=tiles[a];
                while(end+1<rowRoads.Count){
                    var b=tiles[rowRoads[end+1]];
                    if(b.corridor!=road.corridor||Curves.Curved(b)!=Curves.Curved(road)||b.curveA!=road.curveA||b.curveB!=road.curveB||b.curveC!=road.curveC)break;
                    end++;
                }
                int last=rowRoads[end];
                var forward=Travel(i);
                if(Curves.Curved(road)){
                    int dir=end>i?(tiles[last].curveFrom>road.curveFrom?1:-1):Vector3.Dot(Curves.RowTangent(road,road.curveFrom),forward)>0?1:-1;
                    float from=i==0?first.u:dir>0?road.curveFrom:road.curveTo;
                    float to=!fork&&last==goalRoad?lastFront.u:dir>0?tiles[last].curveTo:tiles[last].curveFrom;
                    frontage.Clear();
                    frontage.Add(new Curves.Front(default,Vector3.Cross(Vector3.up,Curves.RowTangent(road,from))*side*dir,a,from));
                    frontage.Add(new Curves.Front(default,default,last,to));
                    PreviewParcels(plan,true);
                }else{
                    var along=Mark(forward);
                    var back=new Vector2Int(along.y,-along.x)*side;
                    int start=i==0&&press.HasValue?Clamp(Dot(Mark(press.Value)-Coord(a)*Size,along),-8,8):-8;
                    int stop=(end-i)*Size+(!fork&&last==goalRoad&&cursor.HasValue?Clamp(Dot(Mark(cursor.Value)-Coord(last)*Size,along),-8,8):8);
                    Strip(plan,Coord(a),along,back,start,stop,FollowLimit,96);
                }
                i=end+1;
            }
            if(fork)frontageStop="Stopped at junction · start another row beyond it";
            frontage.Clear();frontage.AddRange(original);FinishStrip(plan);return true;
        }
    }
}
