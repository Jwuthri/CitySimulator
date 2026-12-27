using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class MappedArt
    {
        // Survey metres in the Manhattan extract. Use the local street grid
        // so the pilot boundary follows the avenues instead of true north.
        static bool InPark(Vector3 p){
            float x=p.x-5190,z=p.z-6541;
            return Abs(.874f*x-.486f*z)<410 && Abs(.486f*x+.874f*z)<1550;
        }
        static bool Midtown(Vector3 p){
            float x=p.x-4244,z=p.z-4231;
            return Abs(.874f*x-.486f*z)<900 && Abs(.486f*x+.874f*z)<745;
        }

        // Only mark junctions shared by actual surface streets. A survey
        // vertex on a bend isn't a crosswalk, nor is an overpass.
        internal sealed class Corners
        {
            struct Arm { public Vector3 dir; public float width,cross; }
            readonly Dictionary<Vector3,Arm> arms=new Dictionary<Vector3,Arm>();
            public void Add(MapFeature f){
                if(f.height!=0 || f.width<5)return;
                var p=f.points;
                for(int i=1;i<p.Length;i++){
                    var d=(p[i]-p[i-1]).normalized;
                    if(d.sqrMagnitude<.9f)continue;
                    Add(p[i-1],d,f.width);Add(p[i],d,f.width);
                }
            }
            void Add(Vector3 p,Vector3 d,float width){
                if(!Midtown(p))return;
                if(!arms.TryGetValue(p,out var a))a.dir=d;
                if(Abs(Vector3.Dot(d,a.dir))<.35f)a.cross=Max(a.cross,width);
                else a.width=Max(a.width,width);
                arms[p]=a;
            }
            public float Across(Vector3 p,Vector3 dir){
                if(!arms.TryGetValue(p,out var a)||a.cross==0)return 0;
                return Abs(Vector3.Dot(a.dir,dir))<.35f?a.width:a.cross;
            }
        }

        static readonly Color32 Iron=C(0x283831),Slate=C(0x515953),Oak=C(0x996235);
        static void Manhattan(Geo g,MapFeature f,uint seed){
            var p=f.points;
            var corners=GeometryRegion?.corners;
            for(int j=1;j<p.Length;j++){
                var delta=p[j]-p[j-1];
                float length=delta.magnitude;
                if(length<4)continue;
                var dir=delta/length;
                var normal=Right(dir);
                var middle=(p[j]+p[j-1])*.5f;
                float half=Max(1.2f,f.width)*.5f;
                var r=Hash(seed+(uint)j);
                if(InPark(middle)){
                    if(f.width>5)continue;
                    float h=(f.type==5?.067f:.085f+f.width*.001f)+f.height;
                    var a=At(p[j-1],h);
                    var b=At(p[j],h);
                    if(f.height>0){
                        // Open rails above the transverse, clear of the path.
                        for(int s=-1;s<=1;s+=2){
                            var side=normal*(half+.03f)*s;
                            g.Beam(a+side,b+side,.18f,C(0x756c5d));
                            for(int k=0;k<2;k++){
                                var lift=side+Vector3.up*(.52f+.5f*k);
                                g.Beam(a+lift,b+lift,.065f,Iron);
                            }
                            int n=CeilToInt(length/2.9f);
                            for(int i=0;i<=n;i++){
                                var foot=Vector3.Lerp(a,b,(float)i/n)+side;
                                g.Beam(foot,foot+Vector3.up*1.05f,.078f,Iron);
                            }
                        }
                    }else if(f.type==2 && length>=12){
                        var site=Planting.Nearby(f);
                        for(int s=-1;s<=1;s+=2){
                            var offset=normal*(half+1.46f)*s;
                            for(float k=5;k<length-3;k+=12){
                                var root=p[j-1]+dir*k+offset;
                                if(!site.Free(root)||!site.Free(root+dir*1.7f)||!site.Free(root-dir*1.7f))continue;
                                r=Hash(r+31);
                                g.plants?.Row(root,dir*3.6f,.73f,1.22f,r);
                                if(k==5 && s==1 && site.Free(root+dir*2.5f))ParkLantern(g,root+dir*2.5f);
                            }
                        }
                    }else if(f.type==5 && length>=12){
                        var site=Planting.Nearby(f);
                        for(float at=6+r%5;at<length-3;at+=19){
                            r=Hash(r+17);
                            var side=(r&1)==0?normal:-normal;
                            var foot=p[j-1]+dir*at+side*(half+.86f);
                            if(!site.Free(foot)||!site.Free(foot-dir)||!site.Free(foot+dir))continue;
                            if((r&2)==0)ParkSeat(g,foot,dir,side);
                            else ParkLantern(g,foot);
                        }
                    }
                }else if(Midtown(middle)&&f.type==2&&f.height==0&&f.width>5){
                    var a=At(p[j-1],.085f+f.width*.001f);
                    var b=At(p[j],a.y);
                    float head=corners?.Across(p[j-1],dir)??0,tail=corners?.Across(p[j],dir)??0;
                    if(length<14+(head+tail)*.5f)continue;
                    var site=Planting.Nearby(f);
                    if(head>0)Crossing(g,a,dir,half,head);
                    if(tail>0)Crossing(g,b,-dir,half,tail);
                    // Widen the pedestrian strip under the street trees.
                    var from=a+dir*(head*.5f+.3f)-Vector3.up*.031f;
                    var to=b-dir*(tail*.5f+.3f)-Vector3.up*.031f;
                    for(int s=-1;s<=1;s+=2){
                        var off=normal*(half+1.96f)*s;
                        Strip(g,from+off,to+off,normal*.63f,Surface(0xb9b3a7,Path));
                        off=normal*(half+.094f)*s-Vector3.up*.012f;
                        Strip(g,from+off,to+off,normal*.103f,C(0xa89f91));
                        var tap=a+dir*(head*.5f+7.8f)+normal*(half+.8f)*s;
                        if(s==1&&length>34&&site.Free(tap))Hydrant(g,tap,dir);
                    }
                }
            }
        }

        static void Strip(Geo g,Vector3 a,Vector3 b,Vector3 half,Color32 c)
            =>g.Quad(a-half,b-half,b+half,a+half,c);

        static void Crossing(Geo g,Vector3 p,Vector3 dir,float half,float width){
            var side=Right(dir);
            var start=p+dir*(width*.5f+.55f)+Vector3.up*.018f;
            var end=start+dir*2.93f;
            var chalk=C(0xe2dfd1);
            int n=FloorToInt(2*half/.96f);
            for(int i=0;i<n;i++){
                var offset=side*((i-(n-1)*.5f)*.96f);
                Strip(g,start+offset,end+offset,side*.246f,chalk);
            }
            // The live junction renderer owns the lights and their timing.
        }

        static void Hydrant(Geo g,Vector3 p,Vector3 dir){
            g.Cylinder(p,.172f,.68f,Iron,6);
            g.Cylinder(p+Vector3.up*.65f,.21f,.13f,C(0xb3b5ae),6,.103f);
            var tap=p+Vector3.up*.47f;
            g.Beam(tap-dir*.234f,tap+dir*.234f,.14f,Slate);
        }
        static void ParkLantern(Geo g,Vector3 p){
            g.Cylinder(p,.17f,.56f,Iron,6,.093f);
            var top=p+Vector3.up*3.35f;
            g.Beam(p+Vector3.up*.49f,top,.105f,Iron);
            g.Cylinder(top,.135f,.46f,C(0xffedc4,217),6,.235f);
            g.Cylinder(top+Vector3.up*.46f,.296f,.192f,Iron,6,.053f);
        }
        static void ParkSeat(Geo g,Vector3 p,Vector3 along,Vector3 back){
            float yaw=Atan2(-along.z,along.x)*Rad2Deg;
            var seat=p+Vector3.up*.49f;
            for(int i=-1;i<=1;i++){
                g.Box(seat+back*(i*.16f),new Vector3(1.92f,.07f,.145f),Oak,yaw);
                g.Box(seat+back*(.24f+i*.026f)+Vector3.up*(.31f+i*.136f),
                    new Vector3(1.92f,.118f,.054f),Oak,yaw);
            }
            for(int s=-1;s<=1;s+=2){
                var leg=p+along*(s*.76f);
                g.Beam(leg-back*.12f,leg+Vector3.up*.47f,.085f,Iron);
                g.Beam(leg+back*.12f,leg+back*.308f+Vector3.up*.973f,.074f,Iron);
            }
        }
    }
}
