using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.MappedStreets;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Geo
    {
        // Compact collision copy. Most of a tower's triangles are above even
        // the highest deck. Keep the actual lower storeys, including fittings.
        internal Vector3 HalfExtents(){
            Vector3 size=default;
            foreach(var v in verts)size=Vector3.Max(size,Vector3.Max(v,-v));
            return size;
        }
        internal Vector3[] LowerFaces(float ceiling){
            var result=new List<Vector3>();
            for(int i=0;i<indices.Count;i+=3){
                if(indices[i]==indices[i+1])continue;
                var a=verts[indices[i]];var b=verts[indices[i+1]];var c=verts[indices[i+2]];
                if(a.y>ceiling&&b.y>ceiling&&c.y>ceiling)continue;
                result.Add(a);result.Add(b);result.Add(c);
            }
            return result.ToArray();
        }
    }

    internal sealed partial class DistrictLife
    {
        internal readonly HeavyRoads heavy;
    }

    // A directed street midpoint has one pose shared by every movement
    // entering or leaving it. Thus checking a link also checks its seams.
    internal sealed partial class HeavyRoads
    {
        internal readonly struct Pose
        {
            internal readonly Vector3 p,f;
            internal Pose(Vector3 p,Vector3 f){this.p=p;this.f=f;}
            internal static Pose Mix(Pose a,Pose b,float u)=>new(Vector3.Lerp(a.p,b.p,u),Vector3.Lerp(a.f,b.f,u).normalized);
        }
        internal readonly struct Body
        {
            internal readonly float nose,side,height;
            internal readonly bool bus;
            internal Body(bool bus,bool london){
                this.bus=bus;
                // BusArt scaled from 8.5 to 12 m, including mirrors. The
                // truck also contains the longer refuse body and its tail lift.
                nose=bus?6.19f:3.67f;
                side=bus?1.54f:1.31f;
                height=bus?(london?4.36f:3.41f):2.83f;
            }
        }
        readonly RealRegion region;
        readonly DistrictLife life;
        readonly MappedStreets map;
        internal readonly Body coach,truck;
        readonly Dictionary<int,List<MapFeature>> cells=new();
        // Consecutive triangles usually describe one piece of furniture or
        // a single bay. Skip whole groups before the more costly slab tests.
        sealed class Shell
        {
            internal const int Stride=72;
            internal readonly Vector3[] points;
            internal readonly Bounds[] batches;
            internal Shell(Vector3[] vertices){
                points=vertices;
                batches=new Bounds[(points.Length+Stride-1)/Stride];
                for(int k=0;k<batches.Length;k++){
                    int start=k*Stride,end=Min(start+Stride,points.Length);
                    var lo=points[start];var hi=lo;
                    for(int i=start+1;i<end;i++){
                        lo=Vector3.Min(lo,points[i]);hi=Vector3.Max(hi,points[i]);
                    }
                    batches[k].SetMinMax(lo-Vector3.one*.002f,hi+Vector3.one*.002f);
                }
            }
        }
        readonly Dictionary<MapFeature,Shell> faces=new();
        readonly Geo geometry=new();
        int vertices;
        internal HeavyRoads(RealRegion r,DistrictLife d,MappedStreets graph){
            region=r;life=d;map=graph;
            coach=new Body(true,r.world==8);truck=new Body(false,false);
            foreach(var list in r.regions)if(list!=null)foreach(var f in list){
                bool rails=f.height>0&&(f.type==5||f.type==2&&f.width<=5);
                if(!rails&&(f.type!=1||f.minHeight>10))continue;
                Bounds b=f.pickBounds;
                if(f.gantry!=null)foreach(var p in f.gantry)b.Encapsulate(p);
                for(int z=FloorToInt((b.min.z-2)/24);z<=FloorToInt((b.max.z+2)/24);z++)
                for(int x=FloorToInt((b.min.x-2)/24);x<=FloorToInt((b.max.x+2)/24);x++){
                    int key=z*2048+x;
                    if(!cells.TryGetValue(key,out var cell))cells[key]=cell=new();
                    cell.Add(f);
                }
            }
        }
        // The spatial index and turn restrictions are immutable after load.
        // Searches own their caches, scratch geometry and open sets.
        HeavyRoads(HeavyRoads source){
            region=source.region;life=source.life;map=source.map;
            cells=source.cells;truck=source.truck;coach=source.coach;network=source.network;
        }
        internal HeavyRoads Fork()=>new(this);
        Shell Walls(MapFeature f){
            if(faces.TryGetValue(f,out var v))return v;
            if(vertices>4500000){faces.Clear();vertices=0;}
            geometry.Clear();geometry.low=false;
            var previous=MappedArt.workerRegion;
            try{
                MappedArt.workerRegion=region;
                if(f.type!=1){
                    // Rails on a narrow raised footway can run between
                    // the wheels of a parallel service road in the survey.
                    MappedArt.StreetDetails(geometry,f,0);
                }else{
                    MappedArt.Draw(geometry,f,region.world);
                    geometry.low=true;
                    MappedArt.Draw(geometry,f,region.world);
                    MappedArt.Distant(geometry,f,region.world);
                }
            }finally{MappedArt.workerRegion=previous;}
            v=new Shell(geometry.LowerFaces(10.4f));
            vertices+=v.points.Length;
            return faces[f]=v;
        }
        // Triangle versus box in the heading frame. First reject faces fully
        // outside a slab. Clip the remaining faces, including long blank walls.
        static bool Touches(Shell shell,Vector3 center,Vector3 forward,float length,float width,float floor,float roof){
            var right=Right(forward);
            Span<Vector3> poly=stackalloc Vector3[10],outp=stackalloc Vector3[10];
            Span<Plane> planes=stackalloc Plane[6];
            planes[0]=new Plane(right,width);planes[1]=new Plane(-right,width);
            planes[2]=new Plane(forward,length);planes[3]=new Plane(-forward,length);
            planes[4]=new Plane(Vector3.up,-floor);planes[5]=new Plane(Vector3.down,roof);
            center.y=0;
            float x=Abs(forward.x)*length+Abs(forward.z)*width;
            float z=Abs(forward.z)*length+Abs(forward.x)*width;
            float xmin=center.x-x,xmax=center.x+x,zmin=center.z-z,zmax=center.z+z;
            var points=shell.points;
            var volume=new Bounds(new Vector3(center.x,(floor+roof)*.5f,center.z),new Vector3(2*x,roof-floor,2*z));
            for(int i=0;i<points.Length;i+=3){
                if(i%Shell.Stride==0&&!volume.Intersects(shell.batches[i/Shell.Stride])){
                    i+=Shell.Stride-3;continue;
                }
                var a=points[i];var b=points[i+1];var c=points[i+2];
                if(a.y>=roof&&b.y>=roof&&c.y>=roof||a.y<=floor&&b.y<=floor&&c.y<=floor)continue;
                if(a.x<xmin&&b.x<xmin&&c.x<xmin||a.x>xmax&&b.x>xmax&&c.x>xmax||
                   a.z<zmin&&b.z<zmin&&c.z<zmin||a.z>zmax&&b.z>zmax&&c.z>zmax)continue;
                poly[0]=a-center;poly[1]=b-center;poly[2]=c-center;
                int n=3;
                foreach(var plane in planes){
                    var last=poly[n-1];
                    float prev=plane.GetDistanceToPoint(last);
                    int m=0;
                    for(int j=0;j<n;j++){
                        var q=poly[j];float d=plane.GetDistanceToPoint(q);
                        if((prev>0)!=(d>0))outp[m++]=Vector3.LerpUnclamped(last,q,prev/(prev-d));
                        if(d>0)outp[m++]=q;
                        last=q;prev=d;
                    }
                    n=m;
                    if(n<3)break;
                    outp.Slice(0,n).CopyTo(poly);
                }
                if(n>=3)return true;
            }
            return false;
        }
        internal static bool Inside(MapFeature f,Vector3 p){
            bool inside=false;
            var v=f.points;
            for(int k=0;k<f.rings.Length;k++){
                int start=f.rings[k],end=k+1<f.rings.Length?f.rings[k+1]:v.Length;
                for(int i=start,j=end-1;i<end;j=i++){
                    var a=v[i];var b=v[j];
                    if((a.z>p.z)!=(b.z>p.z)&&p.x<a.x+(b.x-a.x)*(p.z-a.z)/(b.z-a.z))inside=!inside;
                }
            }
            return inside;
        }
        // Reject a nearby bounding rectangle if the actual ring is far
        // from this lane (courtyards and angled party walls in particular).
        // Procedural shop fronts project up to 1.66 m beyond the ring.
        internal static bool NearWall(MapFeature f,Vector3 p,Vector3 axis,float length,float width){
            float pad=f.streetShell==StreetShell.Support?.3f:1.95f;
            if(f.gantry!=null||f.photo!=null)return true;
            width+=pad;length+=pad;
            var v=f.points;
            for(int r=0;r<f.rings.Length;r++){
                int start=f.rings[r],end=r+1<f.rings.Length?f.rings[r+1]:v.Length;
                var last=v[end-1]-p;
                float x=axis.z*last.x-axis.x*last.z,z=axis.x*last.x+axis.z*last.z;
                for(int k=start;k<end;k++){
                    var t=v[k]-p;
                    float u=axis.z*t.x-axis.x*t.z,w=axis.x*t.x+axis.z*t.z;
                    if(!(x>width&&u>width||x< -width&&u< -width||z>length&&w>length||z< -length&&w< -length))return true;
                    x=u;z=w;
                }
            }
            return false;
        }
        bool InOpening(MapFeature f,Vector3 p,float top){
            if(!region.openings.TryGetValue(f,out var list))return false;
            foreach(var arch in list){
                var a=arch.points[0];var axis=(arch.points[1]-a).normalized;
                float metre=Vector3.Dot(p-a,axis);
                if(metre< -1.25f||metre>(arch.height>0?arch.height*.5f:7.2f))continue;
                if(Abs(Vector3.Dot(p-a,Right(axis)))>arch.width*.5f+.08f)continue;
                if(top<=(arch.type==2?arch.minHeight:4.49f))return true;
            }
            return false;
        }
        internal bool Covered(Vector3 p){
            int key=FloorToInt(p.z/24)*2048+FloorToInt(p.x/24);
            if(!cells.TryGetValue(key,out var list))return false;
            foreach(var f in list){
                if(f.type!=1||f.height<=p.y)continue;
                bool overhead=f.minHeight>=3&&p.y<f.minHeight;
                if((overhead||InOpening(f,p,p.y))&&Inside(f,p))return true;
            }
            return false;
        }
        // Follow a directed span under a roof to daylight on BOTH sides.
        // Check front and tail as well as centre so a long vehicle straddling
        // a threshold is not counted as having exited.
        internal bool Open(Body body,Pose q)=>!Covered(q.p)&&!Covered(q.p+q.f*body.nose)&&!Covered(q.p-q.f*body.nose);
        List<int> Daylight(Body body,int start,bool reverseTravel,Action<int> inspect=null){
            var parent=new Dictionary<int,int>{{start,-1}};
            var pending=new Queue<int>();pending.Enqueue(start);
            while(pending.Count>0&&parent.Count<5000){
                int e=pending.Dequeue();inspect?.Invoke(e);
                if(e!=start&&Open(body,Station(body,e))){
                    var chain=new List<int>();
                    for(int j=e;j>=0;j=parent[j])chain.Add(j);
                    if(!reverseTravel)chain.Reverse();
                    return chain;
                }
                for(int k=map.first[reverseTravel?e^1:e];k>=0;k=map.next[k]){
                    int next=reverseTravel?k^1:k;
                    if(parent.ContainsKey(next)||!BusEdge(next,-1))continue;
                    int a=reverseTravel?next:e,b=reverseTravel?e:next;
                    if(!BusEdge(b,a)||!Link(body,a,b))continue;
                    parent.Add(next,e);pending.Enqueue(next);
                }
                foreach(int next in Joins(e,body,reverseTravel)){
                    if(parent.ContainsKey(next))continue;
                    parent.Add(next,e);pending.Enqueue(next);
                }
            }
            return null;
        }
        // A short seam or a sharp bend can have an impossible midpoint pose.
        // Test the same swept joins the drivers use. Count a passage only when
        // the centre actually crosses the original cross-section on its road.
        bool CrossSection(Body body,int edge,Course course){
            var f=map.Dir(edge);
            ref var road=ref map.spans[edge>>1];
            var center=map.Origin(edge)+f*(road.length*.5f);
            center.y=road.y+.5f*(road.rise+road.fall);
            int tile=TileAt(center),x=tile%Grid.N,z=tile/Grid.N;
            var bridge=new Course();
            for(int v=Max(0,z-3);v<=Min(Grid.N-1,z+3);v++)
            for(int u=Max(0,x-3);u<=Min(Grid.N-1,x+3);u++)
            for(int k=map.streets[Grid.Index(u,v)];k>=0;k=map.spans[k].link)
            for(int i=k*2;i<k*2+2;i++){
                if(!BusEdge(i,-1)||!BusEdge(edge,i))continue;
                var a=Station(body,i);
                float along=Vector3.Dot(center-a.p,f);
                if(a.f==default||along<=0||along>45||Distance(a.p,center)>45)continue;
                foreach(int j in Joins(i,body)){
                    var b=Station(body,j);
                    if(Vector3.Dot(b.p-center,f)<=0||!BusEdge(j,edge))continue;
                    Start(body,i,bridge);
                    Link(body,i,j,bridge);
                    for(int t=1;t<bridge.points.Count;t++){
                        float left=Vector3.Dot(bridge.points[t-1]-center,f);
                        float right=Vector3.Dot(bridge.points[t]-center,f);
                        if(left>0||right<0||right<=left)continue;
                        var q=bridge.At(Lerp(bridge.metres[t-1],bridge.metres[t],-left/(right-left)));
                        if(Abs(q.p.y-center.y)>.5f||Vector3.Dot(q.f,f)<.5f||
                           Distance(q.p,center)>Max(.5f,road.half-body.side))continue;
                        var input=Open(body,a)?new List<int>{i}:Daylight(body,i,true);
                        if(input==null)continue;
                        var output=Open(body,b)?new List<int>{j}:Daylight(body,j,false);
                        if(output==null)continue;
                        input.AddRange(output);
                        return Follow(body,input,course);
                    }
                }
            }
            return false;
        }
        bool Follow(Body body,List<int> links,Course route){
            if(!Start(body,links[0],route))return false;
            for(int i=1;i<links.Count;i++)
                if(!Link(body,links[i-1],links[i],route))return false;
            return true;
        }
        // An access street may end in a loading bay. Back out over exactly
        // the same swept path, preserving orientation at the change of gear.
        bool Access(Body body,List<int> links,bool backIn,Course route){
            if(links==null||!Follow(body,links,route))return false;
            if(backIn){
                route.points.Reverse();route.heading.Reverse();
                float length=route.Length;
                route.metres.Reverse();
                for(int i=0;i<route.metres.Count;i++)route.metres[i]=length-route.metres[i];
            }
            ReturnFromBay(route,backIn);
            return route.bay>0&&Open(body,route.At(0));
        }
        static void ReturnFromBay(Course route,bool backIn){
            route.reverseIn=backIn;
            route.bay=route.Length;
            for(int j=route.points.Count-2;j>=0;j--)route.Add(new Pose(route.points[j],route.heading[j]));
        }
        // Midpoint links can fail at a blind bay with a tight dog-leg.
        // Integrate a low-speed steering arc in either direction, starting
        // on the actual road cross-section. Retain the entire swept course
        // so a van can retrace it without turning around in the building.
        bool BayDrive(Body body,int e,Course route){
            if(!BusEdge(e,-1)||!life.Permitted(e))return false;
            ref var road=ref map.spans[e>>1];
            map.Sample(-1,e,-1,.5f*road.length,false,0,out var p,out var axis);
            p-=Right(axis)*map.Offset(e,false,0);
            float margin=Max(0,road.half-body.side-.08f);
            // Split slivers at the apex of a corner may be much shorter
            // than the wheelbase. Search at finer resolution there, keeping
            // the same turning radius and checking the exact cross-section.
            bool tight=road.length<3;
            float step=tight?.75f:1.25f;
            float bin=tight?3:1.5f;
            float angle=step/(body.bus?4.8f:3.2f);
            Vector3 Turn(Vector3 dir,float delta)=>dir*Cos(delta)+Right(dir)*Sin(delta);
            var nodes=new List<(Pose q,int prev,int lane,int sign,int depth)>();
            var seen=new HashSet<(int,int,int,int)>();
            bool Add(Pose q,int prev,int lane,int sign,int depth){
                var key=(RoundToInt(q.p.x*bin),RoundToInt(q.p.z*bin),
                         RoundToInt(Atan2(q.f.x,q.f.z)*(tight?16:8)),sign);
                if(seen.Contains(key))return false;
                if(!Clear(body,prev<0?q:nodes[prev].q,q))return false;
                seen.Add(key);nodes.Add((q,prev,lane,sign,depth));
                return true;
            }
            for(int i=0;i<=(tight?8:4);i++)
            for(int j=0;j<=(tight?18:4);j++){
                float offset=((i+1)/2)*(i%2==0?1:-1)*(tight?.25f:.48f);
                float yaw=((j+1)/2)*(j%2==0?1:-1)*(tight?.11f:.21f);
                var q=new Pose(p+Right(axis)*(margin*offset),Turn(axis,yaw));
                Add(q,-1,e,1,0);Add(q,-1,e,-1,0);
            }
            var steering=new[]{0,1,-1,2,-2};
            int limit=tight?85000:12000;
            for(int n=0;n<nodes.Count&&n<limit;n++){
                var (a,parent,lane,sign,depth)=nodes[n];
                if(depth>=4&&Distance(p,a.p)>4&&Open(body,a)){
                    route.Reset();
                    for(int k=n;k>=0;k=nodes[k].prev)route.Add(nodes[k].q);
                    ReturnFromBay(route,sign>0);
                    return true;
                }
                if(depth*step>=75)continue;
                foreach(int wheel in steering){
                    var f=Turn(a.f,wheel*.5f*angle);
                    var point=a.p+(a.f+f).normalized*(sign*step);
                    if(!BayLane(ref point,f,lane,sign,out int next))continue;
                    Add(new Pose(point,f),n,next,sign,depth+1);
                }
            }
            return false;
        }
        bool BayLane(ref Vector3 p,Vector3 f,int lane,int sign,out int best){
            int tile=TileAt(p),x=tile%Grid.N,z=tile/Grid.N;
            float score=float.MaxValue,y=p.y;best=-1;
            for(int v=Max(0,z-1);v<=Min(Grid.N-1,z+1);v++)
            for(int u=Max(0,x-1);u<=Min(Grid.N-1,x+1);u++)
            for(int k=map.streets[Grid.Index(u,v)];k>=0;k=map.spans[k].link){
                ref var s=ref map.spans[k];
                if(s.path||s.underpass)continue;
                float along=Clamp(Vector3.Dot(p-s.origin,s.dir),0,s.length);
                float d=Distance(p,s.origin+s.dir*along);
                if(d>s.half-.15f)continue;
                float level=s.y+Lerp(s.rise,s.fall,along/s.length);
                if(Abs(level-p.y)>.11f)continue;
                int j=2*k+(Vector3.Dot(f,s.dir)<0?1:0);
                float dot=Vector3.Dot(f,map.Dir(j));
                if(dot<.35f||!map.CanDrive(j)||!life.Permitted(j))continue;
                if(sign>0?!life.LegalTurn(j,lane):!life.LegalTurn(lane,j))continue;
                float merit=d+2*(1-dot);
                if(merit>=score)continue;
                score=merit;best=j;y=level;
            }
            p.y=y;return best>=0;
        }
        internal bool ServiceAccess(int e,Course route){
            if(!BusEdge(e,-1)||!life.Permitted(e))return false;
            var q=Station(truck,e);
            if(q.f==default||Open(truck,q))return false;
            var input=Daylight(truck,e,true);
            var output=Daylight(truck,e,false);
            if(input==null&&output==null)return BayDrive(truck,e,route);
            if(input!=null&&output!=null)return false;
            var path=input??output;
            for(int k=0;k<path.Count;k++)if(!life.Permitted(path[k],k==0?-1:path[k-1]))return false;
            return Access(truck,path,input==null,route);
        }
        internal bool FitsTruck(Vector3 at,Vector3 dir){
            var q=new Pose(at,dir);
            return Clear(truck,q,q);
        }
        MapFeature obstacle;
        internal bool Clear(Body body,Pose a,Pose b,int depth=0){
            // The centre moves linearly and the heading follows the short arc.
            // Bound all intermediate rotations by projecting the full corner
            // swing on each axis. Bisect only when this bound hits geometry.
            var delta=(b.p-a.p)*.5f;var mid=Pose.Mix(a,b,.5f);
            var dir=mid.f;var right=Right(dir);
            float swing=Abs(Vector3.Dot(right,b.f));
            float length=body.nose+body.side*swing+Abs(Vector3.Dot(dir,delta));
            float width=body.side+body.nose*swing+Abs(Vector3.Dot(right,delta));
            float x=Abs(dir.x)*length+Abs(dir.z)*width;
            float z=Abs(dir.z)*length+Abs(dir.x)*width;
            float floor=Min(a.p.y,b.p.y)-.04f,roof=Max(a.p.y,b.p.y)+body.height;
            var p=mid.p;
            for(int j=FloorToInt((p.z-z)/24);j<=FloorToInt((p.z+z)/24);j++)
            for(int i=FloorToInt((p.x-x)/24);i<=FloorToInt((p.x+x)/24);i++){
                if(!cells.TryGetValue(j*2048+i,out var list))continue;
                foreach(var f in list){
                    if(f.height+2<floor||f.minHeight>roof+.4f&&f.gantry==null)continue;
                    var bb=f.pickBounds;
                    if(f.gantry==null&&(Abs(bb.center.x-p.x)>bb.extents.x+x||Abs(bb.center.z-p.z)>bb.extents.z+z))continue;
                    if(f.type==1){
                        bool inside=Inside(f,p);
                        if(f.minHeight<roof&&f.height>floor){
                            if(inside&&!InOpening(f,p,roof)){obstacle=f;return false;}
                            if(region.openings.ContainsKey(f)&&delta.sqrMagnitude>.01f&&
                               (inside||NearWall(f,p,dir,length,width))){
                                int count=CeilToInt(delta.magnitude/.1f);
                                for(int t=0;t<=count;t++){
                                    var at=Vector3.Lerp(a.p,b.p,t/(float)count);
                                    if(Inside(f,at)&&!InOpening(f,at,roof)){obstacle=f;return false;}
                                }
                            }
                        }
                        if(!inside&&!NearWall(f,p,dir,length,width))continue;
                    }
                    if(!Touches(Walls(f),p,dir,length,width,floor,roof))continue;
                    if(depth==4||delta.sqrMagnitude<.003f&&swing<.002f){obstacle=f;return false;}
                    return Clear(body,a,mid,depth+1)&&Clear(body,mid,b,depth+1);
                }
            }
            return true;
        }
    }
}
