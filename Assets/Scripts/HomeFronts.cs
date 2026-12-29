using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    // A conventional house faces one actual edge of the site. Use the same
    // tie break as NetworkJob (address first, then cells in row order, then
    // the lowest numbered adjoining street). Corner contact does not count.
    internal static class HomeFronts
    {
        internal static int Street(Tile[] map,int id,Footprint box){
            int Adjacent(int cell){
                int x=cell%N,z=cell/N;
                if(At(map,x,z-1)==Kind.Road)return cell-N;
                if(At(map,x-1,z)==Kind.Road)return cell-1;
                if(At(map,x+1,z)==Kind.Road)return cell+1;
                if(At(map,x,z+1)==Kind.Road)return cell+N;
                return -1;
            }
            int road=Adjacent(id);
            if(road>=0||box.Area==1)return road;
            for(int j=0;j<box.Area;j++){
                road=Adjacent(box.Cell(j));
                if(road>=0)return road;
            }
            return -1;
        }

        internal static int Yaw(Footprint box,int road){
            if(road/N<box.Z)return 0;
            if(road/N>box.North)return 180;
            return road%N<box.X?90:-90;
        }

        // Existing two-deep neighborhoods have a pedestrian right of way
        // along the edge of the intervening plot. Never issue these from
        // zoning, demolition or a normal network refresh.
        internal static void RetainHomes(Tile[] map){
            for(int i=0;i<map.Length;i++){
                ref var t=ref map[i];
                if(t.kind!=Kind.Homes||t.level==0||t.lotParent!=0||t.mapped||
                   t.parcel.Active||t.Area!=1||t.wings.Custom||t.turns!=0)continue;
                if(Street(map,i,Footprint.At(i,t))>=0)continue;
                int x=i%N,z=i/N;
                int best=int.MaxValue;
                for(int d=0;d<4;d++){
                    int step=Step(d,N);
                    int road=i+2*step;
                    if((uint)road>=Count||Abs(road%N-x)+Abs(road/N-z)!=2||map[road].kind!=Kind.Road||
                       !CanShare(map[i+step])||Bay.Protected(i+step)||Curves.Reserved(map,i+step)||
                       ParcelBook.For(map).Occupied(i+step))continue;
                    int cost=map[i+step].kind==Kind.Empty?0:1;
                    if(cost>=best)continue;
                    best=cost;t.homeWalk=(byte)(d+1);
                }
            }
        }

        // Directions are north, east, south, west. A reserved strip takes
        // space from its own lot only. No neighboring geometry is covered.
        internal static int Step(int d,int size)=>d==0?size:d==1?1:d==2?-size:-1;
        internal static bool CanShare(in Tile t)=>!t.mapped&&t.land==Land.Plain&&t.lotParent==0&&
            t.Area==1&&!t.parcel.Active&&!t.wings.Custom&&t.kind!=Kind.Road&&t.kind!=Kind.Parking;
        internal const float Width=2.4f;
        internal const float Line=8-Width*.5f;
        internal static Vector3 Direction(int d)=>d==0?Vector3.forward:d==1?Vector3.right:d==2?Vector3.back:Vector3.left;
        internal static void Bounds(byte edges,out Vector3 offset,out Vector3 scale){
            float n=(edges&1)!=0?Width:0,e=(edges&2)!=0?Width:0;
            float s=(edges&4)!=0?Width:0,w=(edges&8)!=0?Width:0;
            offset=new Vector3(w-e,0,s-n)*.5f;
            scale=new Vector3(1-(w+e)/Size,1,1-(n+s)/Size);
        }

        // The route bends around the neighboring building, from the front
        // walk to the shared side passage and out onto the public pavement.
        internal static void Points(int id,int direction,out Vector3 door,out Vector3 bend,out Vector3 curb){
            var f=Direction(direction);
            door=Pos(id%N,id/N)+f*Line+Vector3.up*Streets.Surface;
            bend=door+Direction((direction+1)&3)*Line;
            curb=bend+f*(Size+2.05f);
        }

        internal static void Pave(Geo g,in Tile t){
            int mask=t.walkEdges;
            for(int d=0;d<4;d++){
                if((mask&(1<<d))==0)continue;
                var f=Direction(d);
                var right=Direction((d+1)&3);
                var p=f*Line;
                bool rear=Rear(t);
                float first=rear?-2.4f:-8;
                const float last=8;
                void Strip(float from,float to,float side,float width,float height,int color){
                    var a=p+right*from+f*(side-width*.5f)+Vector3.up*height;
                    var b=a+f*width;var span=right*(to-from);
                    g.Quad(a,b,b+span,a+span,Geo.C(color));
                }
                Strip(-8,8,0,Width,.032f,0x90ab6c);
                Strip(first,last,0,2.16f,.068f,0x948b7c);
                Strip(first,last,0,1.94f,.076f,0xd9ceba);
                if(!g.low){
                    for(float joint=first+.8f;joint<last-.01f;joint+=.8f)
                        Strip(joint,joint+.02f,0,1.93f,.08f,0xb2ab9e);
                }
                if(rear){
                    Strip(-1.45f,1.45f,-1.03f,.38f,.081f,0xd9ceba);
                    Strip(Line-.97f,Line+.97f,1.05f,.36f,.082f,0xd9ceba);
                }
            }
        }
        // The low bits describe paving. A street-facing host may itself
        // have a dormant right of way from before a new road was built.
        internal const byte RearFlag=16;
        internal static bool Rear(in Tile t)=>(t.walkEdges&RearFlag)!=0;
    }
}
