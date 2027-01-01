using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    internal sealed partial class WalkField
    {
        // Only invoke the lattice search when a sidewalk offset or a corner
        // grazes a facade. Its storage is constant even in a region of 100k lots.
        const int Width=81,Middle=Width*Width/2;
        struct Node
        {
            internal Vector3 point;
            internal float cost,priority;
            internal int parent,epoch,slot;
        }
        readonly Node[] nodes=new Node[Width*Width];
        readonly int[] open=new int[Width*Width];
        readonly int[] chain=new int[Width*Width];
        int epoch,queued,budget;

        void Put(int slot,int id){open[slot]=id;nodes[id].slot=slot;}
        void Bubble(int id,int slot)
        {
            while(slot>0){
                int parent=(slot-1)/2;
                if(nodes[open[parent]].priority<=nodes[id].priority)break;
                Put(slot,open[parent]);slot=parent;
            }
            Put(slot,id);
        }

        int Pop()
        {
            int first=open[0],last=open[--queued];
            nodes[first].slot=-1;
            if(queued==0)return first;
            int i=0;
            while(2*i+1<queued){
                int j=2*i+1;
                if(j+1<queued&&nodes[open[j+1]].priority<nodes[open[j]].priority)j++;
                if(nodes[open[j]].priority>=nodes[last].priority)break;
                Put(i,open[j]);i=j;
            }
            Put(i,last);return first;
        }

        internal bool Dry(Vector3 p)
        {
            if(p.x< -7.5f||p.z< -7.5f||p.x>N*Size-8.5f||p.z>N*Size-8.5f)return false;
            int id=Index(Cell(p.x),Cell(p.z));
            return (uint)id<map.Length&&map[id].slip==0&&(map[id].land!=Land.Sea||map[id].kind==Kind.Road);
        }

        bool ClearLink(Vector3 a,Vector3 b,bool crossing,RainStreets avoid=null)
        {
            if(!Free(a,b)||avoid!=null&&avoid.Blocks(a,b))return false;
            if(!crossing)return true;
            int n=CeilToInt(Vector3.Distance(a,b)*.5f);
            for(int j=1;j<n;j++)if(!Dry(Vector3.Lerp(a,b,j/(float)n)))return false;
            return true;
        }

        internal bool AroundWater(Vector3 a,Vector3 b,RainStreets avoid,List<Vector3> path){
            result.Clear();result.Add(a);budget=700;
            if(!Search(a,b,1.65f,700,true,avoid))return false;
            path.Clear();path.AddRange(result);return true;
        }
        bool Search(Vector3 a,Vector3 b,float step,int limit,bool crossing=false,RainStreets avoid=null)
        {
            int pass=unchecked(++epoch);
            if(pass==0){Array.Clear(nodes,0,nodes.Length);pass=++epoch;}
            nodes[Middle]=new Node{epoch=pass,point=a,parent=-1};
            open[0]=Middle;queued=1;
            float dx=b.x-a.x,dz=b.z-a.z,length2=Max(.001f,dx*dx+dz*dz);
            while(queued>0 && limit-- > 0 && budget-- > 0){
                int at=Pop();
                ref var current=ref nodes[at];
                if(at!=Middle&&ClearLink(current.point,b,crossing,avoid)){
                    int n=0;
                    for(int k=at;k!=Middle;k=nodes[k].parent)chain[n++]=k;
                    // Pull the path taut without ever cutting a corner.
                    Vector3 prev=a;
                    for(int k=n-1;k>=0;k--){
                        int front=Max(0,k-7);
                        while(front<k&&!ClearLink(prev,nodes[chain[front]].point,crossing,avoid))front++;
                        k=front;
                        prev=nodes[chain[k]].point;
                        result.Add(prev);
                    }
                    result.Add(b);return true;
                }
                int x=at%Width,z=at/Width;
                for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){
                    if((i|j)==0||(uint)(x+i)>=Width||(uint)(z+j)>=Width)continue;
                    int k=at+i+j*Width;
                    ref var node=ref nodes[k];
                    bool fresh=node.epoch!=pass;
                    float cost=current.cost+step*(i==0||j==0?1:1.414214f);
                    if(!fresh&&(node.slot<0||cost>=node.cost))continue;
                    float u=(x+i-Width/2)*step,v=(z+j-Width/2)*step;
                    var p=new Vector3(a.x+u,Lerp(a.y,b.y,(u*dx+v*dz)/length2),a.z+v);
                    if(!Dry(p)||!ClearLink(current.point,p,crossing,avoid))continue;
                    node.point=p;node.parent=at;node.epoch=pass;node.cost=cost;
                    node.priority=cost+1.24f*Sqrt((dx-u)*(dx-u)+(dz-v)*(dz-v));
                    Bubble(k,fresh?queued++:node.slot);
                }
            }
            return false;
        }

        // A long walk between two platforms can fall outside a single
        // corner repair. Search a wider area once per connection. Success
        // and failure are both memoized until the street layout changes.
        struct Link
        {
            internal Vector3 start,end;
            internal int revision;
            internal bool approach;
            internal List<Vector3> points;
        }
        readonly Link[] links=new Link[256];

        internal bool Interchange(List<Vector3> path,Vector3 start,Vector3 end,bool approach=false)
        {
            path.Clear();
            if(!Free(start,start)||!Free(end,end))return false;
            uint hash=unchecked((uint)(start.GetHashCode()*397+end.GetHashCode()+(approach?31:0)));
            ref Link link=ref links[Geo.Hash(hash)&255];
            if(link.revision==revision&&link.approach==approach&&link.start==start&&link.end==end&&link.points!=null){
                path.AddRange(link.points);
                return path.Count>=2;
            }
            link.start=start;link.end=end;link.revision=revision;link.approach=approach;
            link.points??=new List<Vector3>(24);
            link.points.Clear();
            float span=Vector3.Distance(start,end);
            if(span>(approach?800:512))return false;
            // Search from each pavement so small alleys need only align
            // with one of the two sampling grids. Validate even the final
            // line-of-sight shortcut against the original parcel geometry.
            for(int pass=0;pass<4;pass++){
                bool reverse=(pass&1)!=0;
                var a=reverse?end:start;
                var b=reverse?start:end;
                result.Clear();result.Add(a);
                budget=920;
                float step=pass<2?Max(1.45f,span/36):Max(3f,span/24);
                if(!ClearLink(a,b,true)){
                    if(!Search(a,b,step,920,true))continue;
                }else result.Add(b);
                if(!DryWalk(result))continue;
                if(reverse)result.Reverse();
                link.points.AddRange(result);path.AddRange(result);
                return true;
            }
            return false;
        }

        // Residents on the same street commonly hit the same corner. Reuse
        // short successful repairs without retaining a list per passenger.
        struct Repair
        {
            internal Vector3 a,b;
            internal int revision,length;
        }
        const int Stored=12;
        readonly Repair[] repairs=new Repair[512];
        readonly Vector3[] bends=new Vector3[512*Stored];
        bool Connect(Vector3 a,Vector3 b)
        {
            if(Free(a,b)){result.Add(b);return true;}
            uint key=unchecked((uint)((int)(a.x*16)*73856093^(int)(a.z*16)*19349663^
                (int)(b.x*16)*83492791^(int)(b.z*16)*7907));
            int slot=(int)(Geo.Hash(key)&511);
            ref var cached=ref repairs[slot];
            if(cached.revision==revision&&cached.a.Equals(a)&&cached.b.Equals(b)){
                for(int i=0;i<cached.length;i++)result.Add(bends[slot*Stored+i]);
                return true;
            }
            int before=result.Count;
            if(budget<=0||!Detour(a,b))return false;
            int count=result.Count-before;
            if(count<=Stored){
                cached=new Repair{revision=revision,a=a,b=b,length=count};
                result.CopyTo(before,bends,slot*Stored,count);
            }
            return true;
        }

        bool Detour(Vector3 a,Vector3 b)
        {
            float x=b.x-a.x,z=b.z-a.z;
            float length=Sqrt(x*x+z*z);
            if(length<.001f)return false;
            // A cheap shift back towards the street fixes most surveyed
            // paths that clip a building at a tight turn.
            Vector3 mid=(a+b)*.5f;
            Vector3 side=new Vector3(z,0,-x)/length;
            for(float width=.85f;width<=6;width*=2){
                for(int sign=-1;sign<=1;sign+=2){
                    Vector3 p=mid+side*(sign*width);
                    if(Dry(p)&&Free(a,p)&&Free(p,b)){result.Add(p);result.Add(b);return true;}
                }
            }
            return Search(a,b,Max(1.22f,length/18),104)||
                Search(a,b,Max(3.75f,length/12),175);
        }
    }
}
