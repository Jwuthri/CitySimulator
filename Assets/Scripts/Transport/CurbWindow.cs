using Unity.Mathematics;
namespace Haven
{
    internal static class CurbWindow
    {
        internal const int Price=180;
        internal static bool Ordinary(in Tile t)=>t.kind==Kind.Road&&t.land==Land.Plain&&t.build==0&&!t.mapped&&!t.retainShell&&
            t.spanRoot==0&&!t.submergedRoad&&!t.metroStop&&t.busMask==0&&!t.publicPath&&t.walkEdges==0&&t.slip==0&&!t.roundabout&&
            !t.district.historic&&t.RoadWidth==16&&t.design!=Catalog.Pedestrian&&t.design!=Catalog.OneWay&&t.curveTo==0;
        internal static bool Pair(int id,in Tile road,int mate,in Tile other,int size)=>
            road.loadingMate==mate+1&&other.loadingMate==id+1&&road.loadingSide<4&&road.loadingStart<road.loadingEnd&&
            road.loadingEnd<=24&&road.loadingSide==other.loadingSide&&road.loadingStart==other.loadingStart&&
            road.loadingEnd==other.loadingEnd&&Ordinary(road)&&Ordinary(other)&&Journey.Blocks(id,mate,size)==1&&
            math.abs(id-mate)==((road.loadingSide&1)==0?size:1);
        internal static bool Serves(int road,int heading,int lot,int size){
            int dx=lot%size-road%size,dz=lot/size-road/size;
            return (heading==0?dx:heading==1?-dz:heading==2?-dx:dz)>0;
        }
        internal static bool Overlaps(float start,float end,int from,int to)=>
            start>end?start<to||end>from:start<to&&end>from;
        internal static bool Blocks(Tile[] map,int road,float start,float end){
            var t=map[road];int other=t.loadingMate-1;
            return (uint)other<map.Length&&Pair(road,t,other,map[other],Grid.N)&&
                Overlaps(start,end,t.loadingStart*60,t.loadingEnd*60);
        }
    }
    internal sealed partial class ParkingBook
    {
        internal int Displaced(int first,int second,int from,int to,out float minutes){
            int count=0;minutes=0;
            foreach(var v in visits.Values){
                if(v.Missed||!v.lot.curb||v.lot.id!=first&&v.lot.id!=second||
                    !CurbWindow.Overlaps(v.Approach,v.Clear,from,to))continue;
                count++;minutes+=v.walkIn+v.walkOut;
            }
            return count;
        }
    }
}
