using UnityEngine;
using UnityEngine.Rendering;
using static Haven.RealRegion;

namespace Haven
{
    public sealed partial class HarborView
    {
        public int OccludedDistricts=>region?.OccludedDistricts??0;
    }

    // A blocker is a pair of real opaque triangles, never a building's box.
    // Keep only large rectangular walls. A missed candidate costs performance,
    // while an oversized proxy could hide a visible street or window.
    internal struct DistrictWall {
        internal Vector3 a,b,c,d,normal;
        internal float area;
    }

    public sealed partial class Geo
    {
        internal DistrictWall[] GatherWalls(){
            DistrictWall[] walls=null;
            int count=0;
            for(int j=0;j+5<indices.Count;j+=3){
                int k=indices[j];
                if(indices[j+3]!=k || indices[j+1]!=k+1 || indices[j+2]!=k+2 ||
                    indices[j+4]!=k+2 || indices[j+5]!=k+3)continue;
                j+=3;
                var a=verts[k];var b=verts[k+1];var c=verts[k+2];var d=verts[k+3];
                var x=b-a;var y=d-a;
                if(x.sqrMagnitude<64 || y.sqrMagnitude<64 ||
                    (a+c-b-d).sqrMagnitude>.000025f)continue;
                var n=Vector3.Cross(x,y);
                float area=n.magnitude;
                if(area<100 || Mathf.Abs(n.y)>.02f*area)continue;
                walls??=new DistrictWall[128];
                walls[count++]=new DistrictWall{a=a,b=b,c=c,d=d,normal=n/area,area=area};
                if(count==walls.Length)break;
            }
            if(walls!=null&&count<walls.Length)System.Array.Resize(ref walls,count);
            return walls;
        }
    }

    sealed partial class RegionView
    {
        readonly DistrictWall[][] walls=new DistrictWall[Chunks][],cachedWalls=new DistrictWall[Chunks][];
        readonly MeshRenderer[] masked=new MeshRenderer[Chunks];
        readonly Cone[] cones=new Cone[8];
        Camera cityCamera;
        int maskedCount;
        internal int OccludedDistricts{get;private set;}

        // In eye-relative space the four edge planes all pass through zero.
        // The fifth plane places the whole target beyond the opaque face.
        struct Cone {
            public Vector3 a,b,c,d,back;
            public float depth,score;
            static Vector3 Edge(Vector3 u,Vector3 v,Vector3 interior){
                var n=Vector3.Cross(u,v).normalized;
                return Vector3.Dot(n,interior)<0?-n:n;
            }
            public Cone(DistrictWall wall,Vector3 eye,float value){
                var p=wall.a-eye;var q=wall.b-eye;var r=wall.c-eye;var s=wall.d-eye;
                var center=(p+r)*.5f;
                a=Edge(p,q,center);b=Edge(q,r,center);c=Edge(r,s,center);d=Edge(s,p,center);
                back=-wall.normal;
                depth=Vector3.Dot(back,p)+.08f;
                score=value;
            }
            static float Minimum(Vector3 n,Vector3 center,Vector3 extent)=>
                Vector3.Dot(n,center)-Mathf.Abs(n.x)*extent.x-Mathf.Abs(n.y)*extent.y-Mathf.Abs(n.z)*extent.z;
            public bool Covers(Vector3 center,Vector3 extent,float margin)=>
                Minimum(back,center,extent)>depth && Minimum(a,center,extent)>margin &&
                Minimum(b,center,extent)>margin && Minimum(c,center,extent)>margin &&
                Minimum(d,center,extent)>margin;
        }

        void WatchDistricts(Camera cam){
            if(cityCamera!=null||System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-noDistrictOcclusion")>=0)return;
            cityCamera=cam;
            Camera.onPreCull+=CullDistricts;
            Camera.onPostRender+=RestoreDistricts;
        }
        void StopWatching(){
            Camera.onPreCull-=CullDistricts;
            Camera.onPostRender-=RestoreDistricts;
            RestoreDistricts(cityCamera);
        }
        void RestoreDistricts(Camera cam){
            if(cam!=cityCamera)return;
            while(maskedCount>0){
                var renderer=masked[--maskedCount];
                if(renderer)renderer.shadowCastingMode=ShadowCastingMode.On;
                masked[maskedCount]=null;
            }
        }

        void CullDistricts(Camera cam){
            if(cam!=cityCamera)return;
            RestoreDistricts(cam);
            OccludedDistricts=0;
            var t=cam.transform;var eye=t.position;var forward=t.forward;
            if(eye.y>135 || cam.orthographic || hiddenLot>=0 || !root.gameObject.activeInHierarchy)return;
            float near=cam.nearClipPlane+.1f;
            // A wall can extend behind the camera. Its entire plane must be
            // beyond the sphere enclosing the near rectangle so no pixel of
            // the visible part of the blocker is clipped away.
            float halfHeight=near*Mathf.Tan(cam.fieldOfView*.5f*Mathf.Deg2Rad);
            float radius=Mathf.Max(1,Mathf.Sqrt(near*near+halfHeight*halfHeight*(1+cam.aspect*cam.aspect)));
            int count=0;
            const int span=Span*Grid.Size;
            int x=Mathf.FloorToInt((eye.x+8)/span),z=Mathf.FloorToInt((eye.z+8)/span);
            for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++){
                if((uint)(x+dx)>=Across||(uint)(z+dz)>=Across)continue;
                int i=x+dx+(z+dz)*Across;
                if(!shown[i]||dirty[i]||walls[i]==null)continue;
                foreach(var wall in walls[i]){
                    var delta=(wall.a+wall.c)*.5f-eye;
                    float distance=delta.sqrMagnitude;
                    if(distance>150*150)continue;
                    float facing=-Vector3.Dot(delta,wall.normal);
                    if(facing<radius)continue;
                    if(Vector3.Dot(wall.a-eye,forward)<near && Vector3.Dot(wall.b-eye,forward)<near &&
                       Vector3.Dot(wall.c-eye,forward)<near && Vector3.Dot(wall.d-eye,forward)<near)continue;
                    float value=wall.area*facing/(distance*Mathf.Sqrt(distance));
                    if(value<.025f)continue;
                    int at=count;
                    while(at>0&&cones[at-1].score<value)at--;
                    if(at==cones.Length)continue;
                    if(count<cones.Length)count++;
                    for(int j=count-1;j>at;j--)cones[j]=cones[j-1];
                    cones[at]=new Cone(wall,eye,value);
                }
            }
            if(count==0)return;
            GeometryUtility.CalculateFrustumPlanes(cam,visiblePlanes);
            for(int i=0;i<Chunks;i++){
                if(!shown[i]||detail[i]<2||!meshes[i])continue;
                var bounds=meshes[i].bounds;
                if(!GeometryUtility.TestPlanesAABB(visiblePlanes,bounds))continue;
                var center=bounds.center-eye;
                float margin=.1f+.002f*(center.magnitude+bounds.extents.magnitude);
                for(int j=0;j<count;j++){
                    if(!cones[j].Covers(center,bounds.extents,margin))continue;
                    var renderer=filters[i].GetComponent<MeshRenderer>();
                    if(renderer.shadowCastingMode==ShadowCastingMode.On){
                        renderer.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
                        masked[maskedCount++]=renderer;
                    }
                    break;
                }
            }
            OccludedDistricts=maskedCount;
        }
    }
}
