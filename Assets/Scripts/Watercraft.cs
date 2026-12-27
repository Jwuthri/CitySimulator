using System;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Haven.Geo;
using Object=UnityEngine.Object;

namespace Haven
{
    // One fleet is shared by the water reflection and main cameras. All boats
    // travel on the surveyed courses used by the bridge and coastline checks.
    public sealed class Watercraft : IDisposable
    {
        internal const int Sail=0, Launch=2;
        static readonly Color32 White=C(0xfff6e0), Glass=C(0x345967,58), Rail=C(0xc3d3d4),
            Timber=C(0xd79756), Navy=C(0x173954), Life=C(0xff6339), Aqua=C(0x208e99), Yellow=C(0xfdb933);
        internal StreetIndex Street;
        readonly WaterRoutes routes;
        readonly Mesh[] hulls=new Mesh[3];
        readonly Material material;
        readonly Plane[] frustum=new Plane[6];
        readonly Geo foam=new Geo();
        readonly Mesh trail=new Mesh{name="Harbor foam"};
        Vector3 eye;
        float seconds;

        public Watercraft(Tile[] map, Material material)
        {
            this.material=material;
            routes=new WaterRoutes(map);
            var g=new Geo();
            for(int i=0;i<hulls.Length;i++){
                g.Clear();
                bool motor=i==Launch;
                var stripe=motor?Aqua:i==0?C(0xe05940):C(0x2778ad);
                Hull(g,motor,stripe);
                if(motor)Wheelhouse(g);
                else Sloop(g,i==0?1:-1,stripe);
                hulls[i]=g.Bake();
                hulls[i].name=motor?"Harbor launch":"Coastal sloop";
                hulls[i].UploadMeshData(true);
            }
            trail.MarkDynamic();
        }

        public void Refresh()=>routes.Refresh();
        public int Count=>routes.Count;
        public bool Locate(int index,out Vector3 position)=>routes.Locate(index,out position);

        public void Tick(float dt, Camera cam)
        {
            seconds+=dt;
            eye=cam.transform.position;
            GeometryUtility.CalculateFrustumPlanes(cam,frustum);
            foam.Clear();
            routes.Tick(this,dt);
            if(foam.Count==0)return;
            foam.Write(trail);
            Graphics.DrawMesh(trail, Matrix4x4.identity, material, 0, cam, 0, null, ShadowCastingMode.Off, true);
        }

        internal void Submit(in WaterRoutes.Course course,int slot)
        {
            course.Sample(course.travel,out var p,out var forward);
            float distance=(eye-p).sqrMagnitude;
            if(distance>1850*1850 || !GeometryUtility.TestPlanesAABB(frustum,new Bounds(p,new Vector3(50,38,50))))return;
            Street?.Add(new StreetActor{Kind=StreetKind.Boat,Key=slot,Position=p,Forward=forward,Model=course.model});
            bool launch=course.model==Launch;
            float phase=seconds*1.63f+slot*.87f+p.x*.041f+p.z*.053f;
            float swell=Sin(phase);
            p.y+=.065f*swell+.019f*Sin(phase*2.7f);
            var side=new Vector3(forward.z,0,-forward.x);
            course.Sample(course.travel-2,out _,out var last);
            float bank=Atan(Dot(last,side)*course.speed*course.speed/19.62f)*Rad2Deg;
            float heel=launch?0:(course.model==Sail?1:-1)*(2.2f+1.2f*forward.x);
            var rotation=Quaternion.LookRotation(forward)*Quaternion.Euler(.8f*Cos(phase),0,heel+bank+1.36f*Sin(phase*.68f));
            Graphics.DrawMesh(hulls[course.model], Matrix4x4.TRS(p,rotation,Vector3.one), material,0,null);
            if(distance<870*870)Wake(in course,launch,phase);
        }

        static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.z*b.z;

        // Trace the actual path behind the transom so a wake curls into turns.
        // At most 24 * 14 * 3 quads, below the geometry buffer's fixed capacity.
        void Wake(in WaterRoutes.Course course,bool launch,float phase)
        {
            float halfBeam=launch?1.99f:1.43f;
            float halfLength=launch?5.97f:4.76f;
            Vector3 previous=default,span=default;
            float previousWidth=0;
            const int segments=14;
            for(int j=0;j<=segments;j++){
                float u=j/(float)segments;
                float dist=halfLength*(.55f+u*(launch?4.77f:3.85f));
                course.Sample(course.travel-dist,out var pos,out var heading);
                pos.y=Grid.SeaLevel+.048f;
                Vector3 right=new Vector3(heading.z,0,-heading.x);
                float width=halfBeam*(.92f+1.65f*u)+.14f*Sin(phase+1.81f*j);
                if(j>0){
                    float thickness=(launch?.59f:.45f)*(1-u*.8f);
                    Color32 tint=Color32.Lerp(C(0xf4fffa),C(0x69bdc6),u);
                    if(j<6 || j%3!=1)for(int k=-1;k<=1;k+=2){
                        var a=previous+span*(k*previousWidth);
                        var b=pos+right*(k*width);
                        foam.Quad(a,a+span*thickness,b+right*thickness,b,tint);
                    }
                    if(launch && dist>halfLength && j<10){
                        float w=.67f*(1-u);
                        foam.Quad(previous-span*w,previous+span*w,pos+right*w,pos-right*w,C(0xc6eee4));
                    }
                }
                previousWidth=width;previous=pos;span=right;
            }
        }

        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        static readonly float[] Sections={-1,-.72f,-.27f,.14f,.52f,.82f,1};
        static readonly float[] Beams={.7f,.92f,1,.97f,.77f,.38f,.016f};
        static void Hull(Geo g,bool motor,Color32 stripe)
        {
            float beam=motor?1.99f:1.43f;
            float length=motor?5.97f:4.76f;
            float deck=motor?1.07f:.81f;
            for(int i=1;i<Sections.Length;i++){
                float a=Sections[i-1],b=Sections[i];
                var from=V(beam*Beams[i-1],deck+Max(0,a-.4f)*.46f,length*a);
                var to=V(beam*Beams[i],deck+Max(0,b-.4f)*.46f,length*b);
                var port=V(-from.x,from.y,from.z);var end=V(-to.x,to.y,to.z);
                g.Quad(port,end,to,from,Timber);
                for(int s=-1;s<=1;s+=2){
                    Vector3 p=s>0?from:end,q=s>0?to:port;
                    var keelP=V(p.x*.72f,-.58f,p.z*.92f);
                    var keelQ=V(q.x*.72f,-.58f,q.z*.92f);
                    var lowP=p-Vector3.up*.42f;var lowQ=q-Vector3.up*.42f;
                    var lineP=p-Vector3.up*.17f;var lineQ=q-Vector3.up*.17f;
                    g.Quad(keelP,lowP,lowQ,keelQ,motor?Navy:White);
                    g.Quad(lowP,lineP,lineQ,lowQ,stripe);
                    g.Quad(lineP,p,q,lineQ,White);
                    g.Beam(p,q,.108f,White);
                    if(i>=4 || motor){
                        var rail=Vector3.up*.51f;
                        g.Beam(p+rail,q+rail,.048f,Rail);
                        g.Beam(p,p+rail,.047f,Rail);
                    }
                }
            }
            float width=.7f*beam;
            g.Quad(V(-width*.72f,-.58f,-length*.92f),V(-width,deck,-length),
                   V(width,deck,-length),V(width*.72f,-.58f,-length*.92f),White);
            g.Box(0,deck-.19f,-length,2*width,.16f,.04f,stripe);
            g.Box(0,deck+.3f,length,.12f,.64f,.11f,Rail);
            for(int s=-1;s<=1;s+=2){
                g.Box(.74f*beam*s,deck+.62f,length*.52f,.14f,.12f,.18f,s>0?C(0x64ed92,234):C(0xff5336,255));
                for(int i=-1;i<=1;i++)
                    g.Box(s*beam*.974f,deck-.49f,i*.86f,.11f,.19f,.43f,Glass);
            }
        }

        static void Wheelhouse(Geo g)
        {
            g.Box(0,1.61f,-.59f,3.18f,1.08f,7.42f,White);
            g.Box(0,2.61f,-.59f,3.05f,1.04f,7.31f,Glass);
            g.Box(0,3.17f,-.59f,3.64f,.2f,7.96f,White);
            g.Box(0,3.3f,-.59f,3.55f,.09f,7.84f,Aqua);
            g.Box(0,3.48f,1.21f,2.38f,.43f,2.47f,White);
            g.Box(0,4.1f,1.21f,2.23f,.9f,2.33f,Glass);
            g.Box(0,4.61f,1.21f,2.72f,.19f,2.74f,White);
            g.Box(0,4.13f,2.39f,.12f,.89f,.11f,White);
            g.Box(0,5.07f,1,.09f,.89f,.09f,Rail);
            g.Box(0,5.59f,1,.14f,.2f,.14f,C(0xffefb2,245));
            g.Box(0,5.16f,1,1.17f,.17f,.25f,White);
            g.Cylinder(V(0,3.32f,-2.11f),.62f,1.31f,Life,10,.49f);
            g.Cylinder(V(0,4.57f,-2.11f),.56f,.2f,Navy,10);
            for(int j=-2;j<=2;j++)g.Box(0,2.6f,1.29f*j-.59f,3.13f,1.01f,.11f,White);
            for(int s=-1;s<=1;s+=2){
                g.Box(.55f*s,2.6f,-.59f,.13f,1.01f,7.42f,White);
                g.Box(1.12f*s,4.13f,1.21f,.1f,.9f,.1f,White);
                g.Box(1.61f*s,1.34f,-.59f,.07f,.21f,7.46f,Aqua);
                for(int i=0;i<2;i++){
                    float z=i==0?2.34f:-3.27f;
                    var center=V(1.65f*s,2.06f,z);
                    for(int j=0;j<8;j++){
                        float a=j*PI*.25f,b=a+PI*.25f;
                        g.Beam(center+V(0,Cos(a),Sin(a))*.34f,center+V(0,Cos(b),Sin(b))*.34f,.146f,j%2==0?Life:White);
                    }
                }
            }
        }

        static void Sloop(Geo g,int tack,Color32 stripe)
        {
            g.Box(0,1,-.31f,1.94f,.49f,3.44f,White);
            g.Box(0,1.39f,-.31f,1.81f,.37f,3.26f,Glass);
            g.Box(0,1.61f,-.31f,1.9f,.1f,3.32f,White);
            g.Box(0,1.68f,-1.21f,.83f,.1f,.66f,Timber);
            g.Box(0,1.08f,-3.23f,1.64f,.42f,1.69f,Navy);
            for(int s=-1;s<=1;s+=2)g.Box(.86f*s,1.21f,-3.17f,.26f,.24f,1.96f,White);
            // Helm, crew and the masthead pennant.
            g.Box(0,1.45f,-3.61f,.09f,.44f,.09f,Rail);
            g.Box(.4f,1.54f,-3.16f,.37f,.5f,.33f,Life);
            g.Box(.4f,1.91f,-3.16f,.28f,.29f,.27f,C(0xd9996d));
            g.Box(.4f,2.06f,-3.11f,.34f,.1f,.38f,Navy);
            var mast=V(0,12.9f,.63f);
            g.Beam(V(0,.82f,.63f),mast,.142f,Rail);
            g.Box(0,12.96f,.63f,.16f,.17f,.16f,C(0xffebb4,230));
            var boom=V(2.05f*tack,2.34f,-3.84f);
            g.Beam(V(0,2.34f,.63f),boom,.098f,Rail);
            g.Beam(mast,V(0,1.12f,4.72f),.037f,Rail);
            for(int s=-1;s<=1;s+=2)g.Beam(V(1.36f*s,.85f,.48f),mast,.032f,Rail);
            Canopy(g,V(0,2.4f,.63f),boom+Vector3.up*.06f,V(0,12.25f,.63f),tack,.79f,stripe,true);
            Canopy(g,V(0,1.36f,4.61f),V(.45f*tack,1.92f,.88f),V(0,11.61f,.92f),tack,.63f,stripe,false);
            var pennant=V(tack*.65f,12.59f,-.77f);
            g.Tri(mast,pennant,mast-Vector3.up*.53f,Life);
            g.Tri(mast,mast-Vector3.up*.53f,pennant,Life);
        }

        // Double-sided, cambered sailcloth cut into horizontal coloured panels.
        static void Canopy(Geo g,Vector3 foot,Vector3 clew,Vector3 peak,int tack,float camber,Color32 stripe,bool main)
        {
            Vector3 Point(int column,int row)
            {
                float s=column*.2f,v=row*.125f;
                var p=Vector3.Lerp(Vector3.Lerp(foot,clew,s),peak,v);
                p.x+=tack*camber*4*s*(1-s)*(1-v)*(.55f+.45f*Sin(v*PI));
                return p;
            }
            for(int j=0;j<8;j++)for(int k=0;k<5;k++){
                Color32 cloth=main?(j==0||j==2||j>=6?stripe:j==1?Yellow:White)
                    :(j==1||j==7?stripe:White);
                var a=Point(k,j);var b=Point(k+1,j);
                var c=Point(k+1,j+1);var d=Point(k,j+1);
                if(j==7){
                    g.Tri(a,b,c,cloth);g.Tri(c,b,a,cloth);
                }else{
                    g.Quad(a,b,c,d,cloth);g.Quad(d,c,b,a,cloth);
                }
            }
        }

        public void Dispose()
        {
            foreach(var hull in hulls)if(hull)Object.Destroy(hull);
            if(trail)Object.Destroy(trail);
        }
    }
}
