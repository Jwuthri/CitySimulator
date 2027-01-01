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
            cells=source.cells;truck=source.truck;coach=source.coach;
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
        static bool Inside(MapFeature f,Vector3 p){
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
        static bool NearWall(MapFeature f,Vector3 p,Vector3 axis,float length,float width){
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
        internal bool Covered(Vector3 p){
            int key=FloorToInt(p.z/24)*2048+FloorToInt(p.x/24);
            if(!cells.TryGetValue(key,out var list))return false;
            foreach(var f in list)if(f.type==1&&f.minHeight>=3&&p.y<f.minHeight&&Inside(f,p))return true;
            return false;
        }
        // Follow a directed span under a roof to daylight on BOTH sides.
        // Check front and tail as well as centre so a long vehicle straddling
        // a threshold is not counted as having exited.
        internal bool Open(Body body,Pose q)=>!Covered(q.p)&&!Covered(q.p+q.f*body.nose)&&!Covered(q.p-q.f*body.nose);
        List<int> Daylight(Body body,int start,bool reverseTravel){
            var parent=new Dictionary<int,int>{{start,-1}};
            var pending=new Queue<int>();pending.Enqueue(start);
            while(pending.Count>0&&parent.Count<5000){
                int e=pending.Dequeue();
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
            }
            return null;
        }
        internal bool FitsTruck(Vector3 at,Vector3 dir){
            var q=new Pose(at,dir);
            return Clear(truck,q,q);
        }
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
                        if(f.minHeight<roof&&f.height>floor&&inside&&!region.openings.ContainsKey(f))return false;
                        if(!inside&&!NearWall(f,p,dir,length,width))continue;
                    }
                    if(!Touches(Walls(f),p,dir,length,width,floor,roof))continue;
                    if(depth==4||delta.sqrMagnitude<.003f&&swing<.002f)return false;
                    return Clear(body,a,mid,depth+1)&&Clear(body,mid,b,depth+1);
                }
            }
            return true;
        }
    }
}
