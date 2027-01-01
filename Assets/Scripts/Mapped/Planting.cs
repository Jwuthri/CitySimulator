using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public static partial class MappedArt
    {
        // A district at a time, index only nearby edges. The paths in the
        // source map are independent linework, not holes in the lawns.
        // Nothing here retains the map, its polygons or individual trees.
        [System.ThreadStatic] static Planting planting;

        // A worker can still be unwinding a district after a map switch.
        // Use its captured survey for coastline, tree species and obstacle tests.
        [System.ThreadStatic] internal static RealRegion workerRegion;
        static RealRegion GeometryRegion=>workerRegion??RealRegion.Current;

        // Shore is measured in 16 m tiles with its zero crossing at 0.6.
        // Require a little more than one 4 m sample of dry ground. This also
        // leaves room for the bank smoothing and the edges of street grates.
        static bool DryGround(Vector3 p)
        {
            var map=GeometryRegion;
            return map==null || map.Shore(p.x/16f,p.z/16f)>=.9125f;
        }

        sealed class Planting
        {
            const int Size=32;
            struct Edge
            {
                public float x,z,dx,dz,inverse,radius;
                public int next;
            }
            int world,chunk=-1,count;
            float west,south;
            readonly int[] bins=new int[Size*Size];
            Edge[] edges=new Edge[4096];

            public static Planting Nearby(MapFeature f)
            {
                var site=planting??=new Planting();
                var map=GeometryRegion;
                if(map==null) return site;
                int chunk=RealRegion.Chunk(f.tile);
                if(map.world!=site.world || chunk!=site.chunk) site.Index(map,chunk);
                return site;
            }

            public void IndexDistrict(RealRegion map,int id){
                if(world!=map.world||chunk!=id)Index(map,id);
            }
            public bool InBuilding(Vector3 p,RealRegion map,int id)=>InBuilding(p,map,id,false,out _);
            public bool InBuilding(Vector3 p,RealRegion map,int id,bool streetTest,out bool nearStreet){
                nearStreet=false;
                int cx=id%RealRegion.Across,cz=id/RealRegion.Across;
                for(int z=Max(0,cz-1);z<=Min(RealRegion.Across-1,cz+1);z++)
                for(int x=Max(0,cx-1);x<=Min(RealRegion.Across-1,cx+1);x++){
                    var district=map.regions[z*RealRegion.Across+x];
                    if(district==null)continue;
                    foreach(var f in district){
                        if(f.type!=1||f.minHeight>5||f.streetShell is StreetShell.Overhead or StreetShell.Canopy)continue;
                        var bounds=f.pickBounds;
                        float dx=Abs(bounds.center.x-p.x)-bounds.extents.x;
                        float dz=Abs(bounds.center.z-p.z)-bounds.extents.z;
                        if(streetTest&&!nearStreet&&dx<9&&dz<9){
                            int end=f.rings.Length>1?f.rings[1]:f.points.Length;
                            for(var wall=map.surveyedStreets.Find(f);wall!=null;wall=wall.otherEdge){
                                var a=f.points[wall.edge];var b=f.points[(wall.edge+1)%end];
                                float vx=b.x-a.x,vz=b.z-a.z;
                                float u=Clamp01(((p.x-a.x)*vx+(p.z-a.z)*vz)/(vx*vx+vz*vz));
                                float ex=p.x-a.x-vx*u,ez=p.z-a.z-vz*u;
                                if(ex*ex+ez*ez<81f){nearStreet=true;break;}
                            }
                        }
                        if(dx>0||dz>0)continue;
                        bool inside=false;
                        for(int k=0;k<f.rings.Length;k++){
                            int start=f.rings[k],end=k+1<f.rings.Length?f.rings[k+1]:f.points.Length;
                            for(int i=start,j=end-1;i<end;j=i++){
                                var a=f.points[j];var b=f.points[i];
                                if((a.z>p.z)!=(b.z>p.z)&&p.x<a.x+(b.x-a.x)*(p.z-a.z)/(b.z-a.z))inside=!inside;
                            }
                        }
                        if(inside)return true;
                    }
                }
                return false;
            }
            void Index(RealRegion map,int id)
            {
                world=map.world;
                chunk=id;
                count=0;
                System.Array.Clear(bins,0,bins.Length);
                const int across=RealRegion.Across;
                int x=id%across,z=id/across;
                west=256*x-136;
                south=256*z-136;
                for(int j=Max(z-1,0);j<=Min(z+1,across-1);j++)
                for(int i=Max(x-1,0);i<=Min(x+1,across-1);i++)
                {
                    var features=map.regions[j*across+i];
                    if(features==null) continue;
                    foreach(var f in features)
                    {
                        if(f.type==3 || (f.type==1 && f.minHeight>5)) continue;
                        var p=f.points;
                        if(f.type==1)
                        {
                            int n=f.rings.Length>1 ? f.rings[1]:p.Length;
                            for(int k=0;k<n;k++) Add(p[k],p[(k+1)%n],1.84f);
                        }
                        else
                        {
                            float width=f.width*.5f+(f.type==5?.18f:.63f);
                            for(int k=1;k<p.Length;k++) Add(p[k-1],p[k],width);
                        }
                    }
                }
            }

            void Add(Vector3 a,Vector3 b,float r)
            {
                int x0=Max(0,FloorToInt((Min(a.x,b.x)-r-west)/16));
                int x1=Min(Size-1,FloorToInt((Max(a.x,b.x)+r-west)/16));
                int z0=Max(0,FloorToInt((Min(a.z,b.z)-r-south)/16));
                int z1=Min(Size-1,FloorToInt((Max(a.z,b.z)+r-south)/16));
                if(x0>x1 || z0>z1) return;
                var e=new Edge{x=a.x,z=a.z,dx=b.x-a.x,dz=b.z-a.z,
                    inverse=1/Max(.00001f,(a-b).sqrMagnitude),radius=r*r};
                for(int j=z0;j<=z1;j++)
                for(int i=x0;i<=x1;i++)
                {
                    int bin=j*Size+i;
                    if(++count==edges.Length) System.Array.Resize(ref edges,count*2);
                    e.next=bins[bin];
                    edges[count]=e;
                    bins[bin]=count;
                }
            }

            // Long features can extend beyond the surveyed bins. Do not
            // assume unchecked space is suitable for new furniture.
            public bool Covers(Vector3 p)=>p.x>=west+2 && p.z>=south+2 &&
                p.x<west+Size*16-2 && p.z<south+Size*16-2;

            public bool Free(Vector3 p)
            {
                if(!DryGround(p)) return false;
                int x=FloorToInt((p.x-west)/16),z=FloorToInt((p.z-south)/16);
                if((uint)x>=Size || (uint)z>=Size) return true;
                for(int i=bins[z*Size+x];i!=0;)
                {
                    ref Edge e=ref edges[i];
                    float u=p.x-e.x,v=p.z-e.z;
                    float t=Clamp01((u*e.dx+v*e.dz)*e.inverse);
                    u-=t*e.dx;v-=t*e.dz;
                    if(u*u+v*v<e.radius) return false;
                    i=e.next;
                }
                return true;
            }
        }
    }
}
