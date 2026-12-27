using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    /// <summary>A square buildable area in one of the original footprints.</summary>
    internal readonly struct SiteFit
    {
        internal readonly Vector3 center;
        internal readonly float yaw,half;

        SiteFit(Vector3 p,float angle,float radius)
        {
            center=new Vector3(p.x,0,p.z);
            yaw=angle;
            // Allow for sub-millimetre roundoff after returning to map coordinates.
            half=Max(0,radius-.252f);
        }

        // The importer stores the exterior first, followed by any holes. A
        // point on the outer wall belongs to the building, a courtyard does not.
        internal static bool Contains(MapFeature f,Vector3 p)
        {
            if(f?.points==null || f.points.Length<3) return false;
            var points=f.points;
            int rings=f.rings?.Length??0;
            for(int k=0;k<Max(1,rings);k++)
            {
                int start=rings==0 ? 0:f.rings[k], end=k+1<rings ? f.rings[k+1]:points.Length;
                if(start<0 || end>points.Length || end-start<3) return false;
                bool inside=false;
                var a=points[end-1];
                for(int j=start;j<end;j++)
                {
                    var b=points[j];
                    float dx=b.x-a.x,dz=b.z-a.z;
                    float side=dx*(p.z-a.z)-dz*(p.x-a.x);
                    if(Abs(side)<=.0001f*(Abs(dx)+Abs(dz)) &&
                       p.x>=Min(a.x,b.x) && p.x<=Max(a.x,b.x) &&
                       p.z>=Min(a.z,b.z) && p.z<=Max(a.z,b.z)) return k==0;
                    if((a.z>p.z)!=(b.z>p.z) && (side>0)==(dz>0)) inside=!inside;
                    a=b;
                }
                if(inside!=(k==0)) return false;
            }
            return true;
        }

        [System.ThreadStatic] static Solver scratch;

        internal static SiteFit Find(MapFeature[] parts)
        {
            if(parts==null || parts.Length==0) return default;
            var solver=scratch??=new Solver();
            SiteFit answer=default;
            float best=0;
            bool located=false;
            foreach(var f in parts)
            {
                if(f?.points==null || f.points.Length==0) continue;
                var p=f.points;
                if(!located) {answer=new SiteFit(p[0],0,0); located=true;}
                int n=f.rings!=null && f.rings.Length>1 ? f.rings[1]:p.Length;
                if(n<3 || n>p.Length) continue;

                // Try the longest frontage and, for skewed or irregular lots,
                // a second substantial edge with a different orientation.
                float length=0,area=0;
                Vector2 axis=default;
                for(int j=0;j<n;j++)
                {
                    var a=p[j];var b=p[(j+1)%n];
                    var v=new Vector2(b.x-a.x,b.z-a.z);
                    area+=(a.x-p[0].x)*v.y-(a.z-p[0].z)*v.x;
                    if(v.sqrMagnitude>length) {length=v.sqrMagnitude;axis=v;}
                }
                if(length<1E-8f || Abs(area)<=8*best*best) continue;
                axis*=Sign(area)/Sqrt(length);
                solver.Fit(f,axis,ref best,ref answer);
                if(Abs(area)<=8*(best+.03f)*(best+.03f)) continue;
                Vector2 alternate=default;
                float score=0;
                for(int j=0;j<n;j++)
                {
                    var a=p[j];var b=p[(j+1)%n];
                    var v=new Vector2(b.x-a.x,b.z-a.z);
                    float alignment=Abs(Vector2.Dot(v,axis));
                    float skew=Abs(v.x*axis.y-v.y*axis.x);
                    float rating=Min(skew,alignment);
                    if(rating>score && rating>.13f*Max(skew,alignment))
                    {score=rating;alternate=v;}
                }
                if(score>0) solver.Fit(f,alternate.normalized*Sign(area),ref best,ref answer);
            }
            return answer;
        }

        // Scratch space is shared across calls on a thread. No map or player
        // data is retained. Coordinates are relative to the first vertex.
        sealed class Solver
        {
            struct Edge
            {
                public float left,right,low,high,nx,nz,b;
            }
            struct Cell
            {
                public float x,z,w,h,upper;
            }
            Edge[] edges=new Edge[32];
            readonly Cell[] heap=new Cell[256];
            int count,size;
            float limit,best,bestX,bestZ;

            public void Fit(MapFeature f,Vector2 axis,ref float incumbent,ref SiteFit answer)
            {
                var p=f.points;
                var origin=p[0];
                Vector2 Project(Vector3 q)
                {
                    float x=q.x-origin.x,z=q.z-origin.z;
                    return new Vector2(x*axis.x+z*axis.y,z*axis.x-x*axis.y);
                }

                if(edges.Length<p.Length) edges=new Edge[p.Length];
                count=size=0;
                best=incumbent;
                float left=0,right=0,low=0,high=0;
                int rings=f.rings?.Length??0;
                for(int k=0;k<Max(1,rings);k++)
                {
                    int start=rings==0 ? 0:f.rings[k], end=k+1<rings ? f.rings[k+1]:p.Length;
                    if(start<0 || end>p.Length || end<=start) return;
                    var a=Project(p[end-1]);
                    for(int j=start;j<end;j++)
                    {
                        var b=Project(p[j]);
                        float dx=b.x-a.x,dz=b.y-a.y;
                        float length=Abs(dx)+Abs(dz);
                        if(length>1E-6f)
                        {
                            float nx=-dz/length,nz=dx/length;
                            edges[count++]=new Edge{
                                left=Min(a.x,b.x),right=Max(a.x,b.x),
                                low=Min(a.y,b.y),high=Max(a.y,b.y),
                                nx=nx,nz=nz,b=-a.x*nx-a.y*nz};
                        }
                        if(k==0)
                        {
                            left=Min(left,b.x);right=Max(right,b.x);
                            low=Min(low,b.y);high=Max(high,b.y);
                        }
                        a=b;
                    }
                }

                float w=(right-left)*.5f,h=(high-low)*.5f;
                limit=Min(w,h);
                if(count<3 || limit<=best) return;
                Probe(left+w,low+h,w,h);

                // Seed deep interiors even when the bounding center lies in
                // a courtyard. The widest triangulation ear is a cheap start.
                if(best+.02f<limit && f.triangles!=null)
                {
                    var t=f.triangles;
                    float widest=0;
                    Vector2 seed=default;
                    for(int j=2;j<t.Length;j+=3)
                    {
                        var a=Project(p[t[j-2]]);var b=Project(p[t[j-1]]);var c=Project(p[t[j]]);
                        float area=Abs((b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x));
                        float span=Max((b-a).sqrMagnitude,Max((c-b).sqrMagnitude,(a-c).sqrMagnitude));
                        if(area*area<=widest*span || span<1E-8f) continue;
                        widest=area*area/span;
                        seed=(a+b+c)/3;
                    }
                    if(widest>0) Probe(seed.x,seed.y,0,0);
                }

                // Best-first subdivision with a fixed work budget per fit.
                // Signed distance changes by at most the larger cell radius.
                int budget=Clamp(5000/count,32,220);
                while(size>0 && budget-->0 && heap[1].upper>best+.02f)
                {
                    var c=Pop();
                    if(c.w>=c.h)
                    {
                        float d=c.w*.5f;
                        Probe(c.x-d,c.z,d,c.h);Probe(c.x+d,c.z,d,c.h);
                    }
                    else
                    {
                        float d=c.h*.5f;
                        Probe(c.x,c.z-d,c.w,d);Probe(c.x,c.z+d,c.w,d);
                    }
                }
                if(best<=incumbent) return;
                // A long strip around a courtyard can have many equally good
                // cells. Refine the winning location rather than subdividing
                // the entire strip to centimetre precision.
                if(budget<=0)
                {
                    for(float step=Min(1,best*.125f);step>.005f;step*=.5f)
                    {
                        float x=bestX,z=bestZ;
                        Probe(x-step,z,0,0);Probe(x+step,z,0,0);
                        Probe(bestX,z-step,0,0);Probe(bestX,z+step,0,0);
                    }
                }
                var pos=origin+new Vector3(bestX*axis.x-bestZ*axis.y,0,bestZ*axis.x+bestX*axis.y);
                answer=new SiteFit(pos,Atan2(-axis.y,axis.x)*Rad2Deg,best);
                incumbent=best;
            }

            void Probe(float x,float z,float w,float h)
            {
                bool inside=false;
                float r=float.MaxValue;
                for(int i=0;i<count;i++)
                {
                    ref Edge e=ref edges[i];
                    float line=x*e.nx+z*e.nz+e.b;
                    if(z>=e.low && z<e.high && (line>0)==(e.nx<0)) inside=!inside;
                    // First contact between an axis-aligned square and a
                    // segment. Test both square axes and the segment normal.
                    // This also catches short notches or entire interior holes
                    // that never intersect any corner of the proposed square.
                    float d=Max(Max(e.left-x,x-e.right),Max(e.low-z,z-e.high));
                    r=Min(r,Max(d,Abs(line)));
                }
                if(!inside) r=-r;
                if(r>best) {best=r;bestX=x;bestZ=z;}
                float upper=Min(limit,r+Max(w,h));
                if(upper<=best+.02f) return;
                int slot=++size;
                while(slot>1 && heap[slot/2].upper<upper)
                {
                    heap[slot]=heap[slot/2];
                    slot/=2;
                }
                heap[slot]=new Cell{x=x,z=z,w=w,h=h,upper=upper};
            }

            Cell Pop()
            {
                var top=heap[1];var last=heap[size--];
                int slot=1;
                while(slot*2<=size)
                {
                    int child=slot*2;
                    if(child<size && heap[child+1].upper>heap[child].upper) child++;
                    if(heap[child].upper<=last.upper) break;
                    heap[slot]=heap[child];slot=child;
                }
                heap[slot]=last;
                return top;
            }
        }
    }
}
