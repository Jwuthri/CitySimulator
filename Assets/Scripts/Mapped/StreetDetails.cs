using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class MappedArt
    {
        // Only mark junctions shared by actual surface streets. A survey
        // vertex on a bend isn't a crosswalk, nor is an overpass.
        internal sealed class Corners
        {
            struct Arm { public Vector3 dir; public float width,cross; public int count; }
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
                if(!arms.TryGetValue(p,out var a))a.dir=d;
                a.count++;
                if(Abs(Vector3.Dot(d,a.dir))<.35f)a.cross=Max(a.cross,width);
                else a.width=Max(a.width,width);
                arms[p]=a;
            }
            public float Across(Vector3 p,Vector3 dir){
                if(!arms.TryGetValue(p,out var a)||a.count<3||a.cross==0)return 0;
                return Abs(Vector3.Dot(a.dir,dir))<.35f?a.width:a.cross;
            }
        }

        static readonly Color32 Iron=C(0x283831),Slate=C(0x515953),Oak=C(0x996235);
        internal static void StreetDetails(Geo g,MapFeature f,uint seed){
            var p=f.points;
            var corners=GeometryRegion?.corners;
            for(int j=1;j<p.Length;j++){
                var delta=p[j]-p[j-1];
                float length=delta.magnitude;
                if(length<4)continue;
                var dir=delta/length;
                var normal=Right(dir);
                float half=Max(1.2f,f.width)*.5f;
                var r=Hash(seed+(uint)j);
                // Keep arterial markings off paths and narrow local roads.
                if(f.type==5 || f.width<=5){
                    if(f.height==0 && length<12)continue;
                    float h=(f.type==5?.067f:.085f+f.width*.001f)+f.height;
                    var a=At(p[j-1],h);
                    var b=At(p[j],h);
                    if(f.height>0){
                        // Graded road decks already have their own sloping rails.
                        if(f.type==2 && GeometryRegion is { } region &&
                           h+Max(region.Deck(a),region.Deck(b))>.29f)continue;
                        void Rails(float from,float to){
                            if(to-from<.35f)return;
                            var start=a+dir*from;
                            var end=a+dir*to;
                            for(int s=-1;s<=1;s+=2){
                                var side=normal*(half+.03f)*s;
                                g.Beam(start+side,end+side,.18f,C(0x756c5d));
                                for(int k=0;k<2;k++){
                                    var lift=side+Vector3.up*(.52f+.5f*k);
                                    g.Beam(start+lift,end+lift,.065f,Iron);
                                }
                                int n=CeilToInt((to-from)/3.2f);
                                for(int i=0;i<=n;i++){
                                    var foot=Vector3.Lerp(start,end,(float)i/n)+side;
                                    g.Beam(foot,foot+Vector3.up*1.05f,.078f,Iron);
                                }
                            }
                        }
                        float cursor=0;
                        if(f.clearPaint?[j] is { } cuts)foreach(var cut in cuts){
                            Rails(cursor,cut.x);
                            cursor=cut.y;
                        }
                        Rails(cursor,length);
                    }else if(f.type==2){
                        var site=Planting.Nearby(f);
                        for(int s=-1;s<=1;s+=2){
                            var offset=normal*(half+1.46f)*s;
                            for(float k=5;k<length-3;k+=17){
                                var root=p[j-1]+dir*k+offset;
                                if(!site.Covers(root)||!site.Free(root)||!site.Free(root+dir*1.7f)||!site.Free(root-dir*1.7f))continue;
                                r=Hash(r+31);
                                g.plants?.Row(root,dir*3.6f,.73f,1.22f,r);
                                if(k==5 && s==1 && site.Free(root+dir*2.5f))ParkLantern(g,root+dir*2.5f);
                            }
                        }
                    }else{
                        var site=Planting.Nearby(f);
                        for(float at=6+r%5;at<length-3;at+=24){
                            r=Hash(r+17);
                            var side=(r&1)==0?normal:-normal;
                            var foot=p[j-1]+dir*at+side*(half+.86f);
                            if(!site.Covers(foot)||!site.Free(foot)||!site.Free(foot-dir)||!site.Free(foot+dir))continue;
                            if((r&2)==0)ParkSeat(g,foot,dir,side);
                            else ParkLantern(g,foot);
                        }
                    }
                }else if(f.height==0){
                    var a=At(p[j-1],.085f+f.width*.001f);
                    var b=At(p[j],a.y);
                    float head=corners?.Across(p[j-1],dir)??0,tail=corners?.Across(p[j],dir)??0;
                    if(length<14+(head+tail)*.5f)continue;
                    var site=Planting.Nearby(f);
                    var life=GeometryRegion?.atlas?.life;
                    if(head>0&&life?.NearCrossing(a+dir*(head*.5f+2),7.9f,dir)!=true)Crossing(g,a,dir,half,head);
                    if(tail>0&&life?.NearCrossing(b-dir*(tail*.5f+2),7.9f,dir)!=true)Crossing(g,b,-dir,half,tail);
                    // Widen the pedestrian strip under the street trees.
                    var from=a+dir*(head*.5f+.3f)-Vector3.up*.031f;
                    var to=b-dir*(tail*.5f+.3f)-Vector3.up*.031f;
                    for(int s=-1;s<=1;s+=2){
                        var off=normal*(half+1.96f)*s;
                        Strip(g,from+off,to+off,normal*.63f,Surface(0xb9b3a7,Path));
                        off=normal*(half+.094f)*s-Vector3.up*.012f;
                        Strip(g,from+off,to+off,normal*.103f,C(0xa89f91));
                        var tap=a+dir*(head*.5f+7.8f)+normal*(half+.8f)*s;
                        if(s==1&&length>34&&site.Covers(tap)&&site.Free(tap))Hydrant(g,tap,dir);
                    }
                }
            }
        }

        static void Strip(Geo g,Vector3 a,Vector3 b,Vector3 half,Color32 c)
        {
            // Relief is sampled at vertices. A block-long triangle bridges
            // changes of grade while feet and furniture follow the ground.
            int count=GeometryRegion?.grade==null?1:Max(1,CeilToInt((b-a).magnitude/2));
            var from=a;
            for(int i=1;i<=count;i++){
                var to=i==count?b:Vector3.Lerp(a,b,i/(float)count);
                Pavement(g,from-half,to-half,to+half,from+half,c,GeometryRegion?.grade);
                from=to;
            }
        }

        // Only refine where linear interpolation bridges a change in slope.
        // Keep the original winding and both mitered edges at junctions.
        internal static void Pavement(Geo g,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 tint,byte[] dem,int depth=0){
            if(dem!=null&&depth<4){
                var start=(a+d)*.5f;
                var end=(b+c)*.5f;
                var mid=(start+end)*.5f;
                float h=CityGrade.Sample(dem,mid);
                if(Abs(CityGrade.Sample(dem,start)+CityGrade.Sample(dem,end)-2*h)>.03f){
                    var left=(a+b)*.5f;
                    var right=(c+d)*.5f;
                    Pavement(g,a,left,right,d,tint,dem,depth+1);
                    Pavement(g,left,b,c,right,tint,dem,depth+1);
                    return;
                }
            }
            g.Quad(a,b,c,d,tint);
        }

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

        internal static void Hydrant(Geo g,Vector3 p,Vector3 dir){
            g.Cylinder(p,.172f,.68f,Iron,6);
            g.Cylinder(p+Vector3.up*.65f,.21f,.13f,C(0xb3b5ae),6,.103f);
            var tap=p+Vector3.up*.47f;
            g.Cylinder(p+Vector3.up*.074f,.196f,.087f,Slate,8);
            g.Cylinder(p+Vector3.up*.57f,.188f,.063f,C(0xc9583c),8);
            g.Beam(tap-dir*.234f,tap+dir*.234f,.14f,Slate);
            for(int s=-1;s<=1;s+=2)g.Beam(tap+dir*(s*.22f),tap+dir*(s*.276f),.19f,Iron);
        }
        internal static void ParkLantern(Geo g,Vector3 p){
            if(g.Prop("prop/EuroLight_Prop0",p,0,.57f,3.99f,.57f))return;
            g.Cylinder(p,.17f,.56f,Iron,6,.093f);
            var top=p+Vector3.up*3.35f;
            g.Beam(p+Vector3.up*.49f,top,.105f,Iron);
            g.Cylinder(top,.135f,.46f,C(0xffedc4,217),6,.235f);
            g.Cylinder(top+Vector3.up*.46f,.296f,.192f,Iron,6,.053f);
            if(!g.low){
                for(int i=0;i<6;i++){
                    var axis=new Vector3(Cos(i*PI/3),0,Sin(i*PI/3));
                    g.Beam(top+axis*.137f,top+axis*.24f+Vector3.up*.46f,.028f,Iron);
                }
                g.Cylinder(top+Vector3.up*.65f,.054f,.088f,Iron,6,.026f);
            }
        }
        // Occupies one end of a street planter, clear of the walking lane.
        internal static void ServiceBox(Geo g,Vector3 p,Vector3 along,uint seed){
            var up=Vector3.up;
            var face=Vector3.Cross(along,up);
            float yaw=Atan2(-along.z,along.x)*Rad2Deg;
            var enamel=(seed&1)==0?C(0x727c73):C(0x556462);
            g.Box(p+up*.11f,new Vector3(.76f,.22f,.62f),C(0x918f84),yaw);
            g.Box(p+up*.71f,new Vector3(.69f,1.04f,.53f),enamel,yaw);
            g.Box(p+up*1.24f,new Vector3(.75f,.075f,.61f),C(0x384444),yaw);
            var panel=p+face*.278f;
            g.Box(panel+up*.71f,new Vector3(.59f,.91f,.034f),C(0x95a09a),yaw);
            for(int i=0;i<4;i++)g.Box(panel+up*(.39f+i*.056f)+face*.02f,
                new Vector3(.4f,.028f,.04f),Iron,yaw);
            g.Box(panel+up*.89f+face*.026f,new Vector3(.17f,.14f,.022f),C(0xe4b445),yaw);
            g.Box(panel+up*.73f+along*.23f+face*.037f,new Vector3(.034f,.16f,.046f),Iron,yaw);
        }

        // Both planting systems supply the finished soil height and local axis.
        static void PitDetail(Geo g,Vector3 p,Vector3 along,uint seed){
            var up=Vector3.up;
            var cross=Vector3.Cross(along,up);
            if((seed>>6)%4==1){
                for(int s=-1;s<=1;s+=2){
                    var stake=p+along*(s*.31f);
                    g.Cylinder(stake,.047f,1.61f,C(0x866442),5);
                    g.Beam(stake+up*1.44f,p+up*1.39f,.057f,Iron);
                }
            }
            for(int j=0;j<7;j++){
                uint r=Hash(seed+37u*(uint)j);
                float angle=(r%359)*Deg2Rad;
                var pos=p+along*(((r>>9)%101-50f)*.0097f)+cross*(((r>>17)%101-50f)*.007f);
                var d=(along*Cos(angle)+cross*Sin(angle))*(.067f+.006f*(r%7));
                var w=Vector3.Cross(d,up)*.48f;
                var c=(r&1)==0?C(0xbb8e4a):C(0x978439);
                g.Quad(pos-d,pos+w+up*.009f,pos+d+up*.019f,pos-w+up*.013f,c);
            }
        }

        internal static void ParkSeat(Geo g,Vector3 p,Vector3 along,Vector3 back){
            float yaw=Atan2(-along.z,along.x)*Rad2Deg;
            if(!g.low){
                var world=g.WorldPoint(p);
                uint key=Hash((uint)(RoundToInt(world.x*9)*173+RoundToInt(world.z*9)*317));
                if(key%7<2){
                    // A canvas tote at the foot of the bench. Keep both
                    // the seat and the through path clear of the handles.
                    var u=along*((key&8)==0?1:-1);
                    var up=Vector3.up;
                    var bag=p+u*.523f-back*.208f;
                    var canvas=C((key&4)==0?0xc9ab78:0x6c7666);
                    g.Box(bag+up*.149f,new Vector3(.332f,.297f,.153f),canvas,yaw);
                    g.Box(bag+up*.301f,new Vector3(.302f,.012f,.126f),C(0x403933),yaw);
                    g.Box(bag+up*.061f,new Vector3(.338f,.094f,.162f),C(0x57402e),yaw);
                    for(int s=-1;s<=1;s+=2){
                        var pin=bag+back*(s*.074f);
                        var loop=pin+up*.415f;
                        g.Beam(pin-u*.103f+up*.24f,loop-u*.05f,.021f,canvas);
                        g.Beam(loop-u*.05f,loop+u*.05f,.021f,canvas);
                        g.Beam(loop+u*.05f,pin+u*.103f+up*.24f,.021f,canvas);
                    }
                    var cup=bag-u*.293f;
                    g.Cylinder(cup,.046f,.147f,C(0xede3cd),7,.061f);
                    g.Cylinder(cup+up*.147f,.066f,.018f,Iron,7);
                }
            }
            if(g.Prop("prop/Bench",p,yaw+90,.59f,.96f,1.92f))return;
            var seat=p+Vector3.up*.49f;
            for(int i=-1;i<=1;i++){
                g.Box(seat+back*(i*.16f),new Vector3(1.92f,.07f,.145f),Oak,yaw);
                g.Box(seat+back*(.24f+i*.026f)+Vector3.up*(.31f+i*.136f),
                    new Vector3(1.92f,.118f,.054f),Oak,yaw);
            }
            for(int s=-1;s<=1;s+=2){
                var leg=p+along*(s*.76f);
                if(!g.low){
                    var elbow=leg+Vector3.up*.72f;
                    g.Beam(elbow-back*.172f,elbow+back*.264f,.053f,Iron);
                    g.Beam(elbow-back*.172f,leg+Vector3.up*.483f-back*.172f,.053f,Iron);
                    g.Beam(leg-back*.19f,leg+back*.206f,.09f,Iron);
                }
                g.Beam(leg-back*.12f,leg+Vector3.up*.47f,.085f,Iron);
                g.Beam(leg+back*.12f,leg+back*.308f+Vector3.up*.973f,.074f,Iron);
            }
        }
    }
}
