using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class MappedArt
    {
        // Origin is the OSM Goddess of Victory point. X follows Post, Z follows
        // Powell. All dimensions are metres in the local SF survey.
        static readonly Vector3 UnionCenter=new(4446.8f,0,4425.6f);
        const float SquareYaw=-9.2f, PlazaY=1.16f;
        // Incircles of separate survey triangles cannot overlap. This also
        // keeps roof equipment out of courtyards and the Westin light wells.
        static void UnionServices(Geo g,MapFeature f,int lod){
            if(lod==Far||f.triangles==null)return;
            var tri=f.triangles;
            var p=f.points;
            float best=0,second=0;
            Vector3 seat=default,other=default;
            for(int j=2;j<tri.Length;j+=3){
                var a=p[tri[j-2]];var b=p[tri[j-1]];var c=p[tri[j]];
                float x=(b-c).magnitude,y=(a-c).magnitude,z=(a-b).magnitude;
                float sum=x+y+z;
                if(sum<.01f)continue;
                float radius=Abs(Cross(b-a,c-a))/sum;
                if(radius<=second)continue;
                Vector3 center=At((x*a+y*b+z*c)/sum,f.height);
                if(radius>best){
                    other=seat;second=best;
                    seat=center;best=radius;
                }else{other=center;second=radius;}
            }
            uint seed=Hash((uint)f.seed);
            if(best>3)UnionSquareArt.UnionRoofPlant(g,seat,UnionEast,UnionNorthDir,best,lod,seed);
            if(second>6)UnionSquareArt.UnionRoofPlant(g,other,UnionEast,UnionNorthDir,second*.77f,lod,Hash(seed));
        }

        static void UnionCornice(Geo g,Vector3 a,Vector3 b,float height,int lod,uint seed){
            var d=b-a;
            float span=d.magnitude;
            if(span<6)return;
            var x=d/span;var z=Right(x);var up=Vector3.up;
            float yaw=Atan2(-x.z,x.x)*Rad2Deg;
            var stone=(seed&1)==0?C(0xdccab1):C(0xc8c6bc);
            var edge=(a+b)*.5f-z*.16f;
            g.Box(edge+up*.26f,new(span,.52f,.31f),stone,yaw);
            if(lod!=Close)return;
            g.Box(edge+up*.54f,new(span,.10f,.42f),Trim,yaw);
            if(span<10||height<13)return;
            // Shadow line just above the commercial ground floor.
            var course=edge-up*(height-4.65f)+z*.31f;
            g.Box(course,new(span,.36f,.42f),stone,yaw);
            g.Box(course-up*.25f,new(span,.13f,.34f),C(0x746454),yaw);
            if((seed&2)==0||span<15)return;
            for(int k=-1;k<=1;k+=2)
                g.Box(edge+x*(k*(span*.5f-.42f))+z*.22f-up*((height-4.6f)*.5f),
                    new(.66f,height-5.1f,.32f),stone,yaw);
        }

        static Vector3 SquareLocal(Vector3 world){
            var p=world-UnionCenter;
            return new Vector3(.98714f*p.x+.15988f*p.z,p.y,.98714f*p.z-.15988f*p.x);
        }
        internal static bool InUnionSquare(Vector3 p){
            var q=SquareLocal(p);
            return Abs(q.x)<60.8f && Abs(q.z)<39.8f;
        }

        // Follow the raised paving and stairs on the live map. The survey
        // routes are flat and one of the old paths crosses the plinth.
        internal static void UnionWalk(ref Vector3 p){
            var q=SquareLocal(p);
            if(Abs(q.x)>61 || Abs(q.z)>40)return;
            if(Abs(q.z)<4.1f && Abs(q.x)<9){
                float offset=(4.1f-Abs(q.z))*SmoothStep(0,1,InverseLerp(9,3.5f,Abs(q.x)));
                p+=UnionNorthDir*(q.z<0?-offset:offset);
            }
            float t=Max((Abs(q.x)-39)/2.8f,(Abs(q.z)-17.4f)/3.3f);
            p.y=Max(p.y,Lerp(PlazaY+.05f,.15f,t));
        }

        static bool UnionGround(Geo g,MapFeature f,int lod){
            if(f.type==3){
                // Two clipped pieces from the same garden in 6.city. Render the
                // terrace just once, from the half that contains the monument.
                if(f.seed!=312163993 && f.seed!=829147340)return false;
                g.SurveyCap(f,.128f,C(0xc6b9a6),false);
                if(f.seed==829147340){
                    var old=g.origin;float yaw=g.yaw;
                    g.origin=old+UnionCenter;g.yaw=SquareYaw;
                    SquareTerrace(g,lod);
                    g.origin=old;g.yaw=yaw;
                }
                return true;
            }
            if(f.type!=5)return false;
            // Keep through sidewalks and connectors to other blocks.
            foreach(var p in f.points){
                var q=SquareLocal(p);
                if(Abs(q.x)>64 || Abs(q.z)>44)return false;
            }
            return true;
        }

        static bool UnionBuilding(Geo g,MapFeature f,int lod){
            if(UnionNorth(g,f,lod)||UnionWest(g,f,lod))return true;
            foreach(var p in f.points)if(!InUnionSquare(p))return false;
            // Keep each surveyed cafe, lift and gallery independently selectable.
            var q0=SquareLocal(f.points[0]);
            bool stage=Abs(q0.x)<10,entry=q0.z< -26;
            float ground=stage?PlazaY:entry?.17f:.28f;
            float top=ground+(stage?4.45f:entry?3.3f:3.76f);
            var roof=stage?C(0x70999d):entry?C(0x96b5b7):C(0xe2d5be);
            g.SurveyCap(f,top,roof,false);
            var p0=f.points[f.points.Length-1];
            foreach(var p1 in f.points){
                var d=p1-p0;
                var l=d.magnitude;
                if(l>.1f){
                    float a=Atan2(-d.z,d.x)*Rad2Deg;
                    var p=(p0+p1)*.5f;
                    g.Box(At(p,(top+ground)*.5f),new Vector3(l,top-ground,.11f),C(0x486570,134),a);
                    g.Box(At(p,top-.14f),new Vector3(l+.22f,.32f,.57f),Trim,a);
                    if(lod!=Far){
                        g.Box(At(p,ground+.29f),new Vector3(l,.63f,.2f),Stone,a);
                        int n=CeilToInt(l/1.65f);
                        for(int i=0;i<n;i++)
                            g.Box(At(p0+d*((float)i/n),.5f*(top+ground)),new Vector3(.12f,top-ground,.15f),Metal,a);
                        g.Box(At(p,top-.55f),new Vector3(l,.085f,.22f),Light,a);
                    }
                }
                p0=p1;
            }
            return true;
        }

        static void SquareTerrace(Geo g,int lod){
            var granite=C(0xb3a899);var curb=C(0xe1d8c7);
            var steel=C(0x48565a);var slate=C(0x79838a);var sand=C(0xe3bb95);
            bool close=lod==Close,detail=lod!=Far;
            void Deck(float x,float z,float w,float d,float top,Color32 color){
                g.Box(x,top*.5f,z,w,top,d,color);
            }
            // Wide, level gathering floor with alternating stone courses,
            // wider central axis and fine expansion joints.
            Deck(0,0,78,35,PlazaY-.04f,granite);
            void Pave(float x,float z,float w,float d,float y,Color32 c){
                float a=x-w*.5f,b=x+w*.5f,l=z-d*.5f,h=z+d*.5f;
                g.Quad(new(a,y,l),new(a,y,h),new(b,y,h),new(b,y,l),c);
            }
            for(int row=-4;row<=4;row++){
                var z=row*3.86f;
                Pave(0,z,77.94f,3.86f,PlazaY,(row&1)==0?slate:sand);
                Pave(0,z,20,3.86f,PlazaY+.012f,Abs(row)<=1?sand:(row&1)==0?C(0x959999):C(0xe6c4a3));
                if(close){
                    Pave(0,z+1.89f,77.9f,.054f,PlazaY+.025f,C(0x635f5b));
                    for(int col=-12;col<=12;col++)
                        Pave(col*3.1f+(row&1)*1.5f,z,.038f,3.78f,PlazaY+.022f,C(0x958f82));
                }
            }
            var origin=g.origin;
            g.origin=origin+Vector3.up*(PlazaY+.034f);
            UnionSquareArt.Monument(g,close);
            g.origin=origin;
            // Stairs on all four sides, with handrails along the broad landings.
            for(int s=-1;s<=1;s+=2){
                for(int j=0;j<6;j++){
                    float rise=PlazaY-(j+1)*.144f;
                    Deck(s*(39.22f+j*.45f),0,.455f,34.8f,rise,j%2==0?curb:granite);
                    Deck(0,s*(17.7f+j*.51f),s<0?15:76,.515f,rise-.012f,j%2==0?curb:granite);
                }
                if(detail){
                    for(int rail=-1;rail<=1;rail++){
                        float z=rail*13;
                        var a=new Vector3(s*38.6f,PlazaY,z);var b=new Vector3(s*42.3f,.2f,z);
                        g.Beam(a,a+Vector3.up,.065f,steel);g.Beam(b,b+Vector3.up,.065f,steel);
                        g.Beam(a+Vector3.up,b+Vector3.up,.086f,steel);
                    }
                }
                // South-facing seats, flowering borders and clipped trees.
                Deck(23*s,-19.8f,30,4.48f,1.46f,curb);
                Deck(23*s,-19.8f,29.55f,3.93f,1.5f,C(0x598040));
                for(int j=0;j<6;j++){
                    float x=s*(10.9f+4.85f*j);
                    if(detail)g.Tree(new Vector3(x,1.52f,-20),4.7f+(j%3)*.4f,1317+j*719+s);
                    if(close)for(int k=-1;k<=1;k++)
                        g.Blob(new(x+1.42f*k,1.79f,-18.8f),new(.88f,.52f,.54f),C(0x6f912d),(uint)(207+j*13+k));
                }
                // Paired lawns at Post and the terraced gardens on Geary.
                Deck(s*31,31,28,13.6f,.49f,curb);
                Deck(s*31,31,27.5f,13.15f,.53f,Surface(0x80a050,Lawn));
                Deck(s*24.5f,22,34,2.35f,1.45f,granite);
                Deck(s*24.5f,22,33.6f,2.1f,1.47f,C(0x516b32));
                for(int i=0;i<3;i++){
                    float x=s*(13.5f+i*10.1f);
                    for(int j=0;j<(s>0&&i==2?1:2);j++){
                        float z=-26.1f-j*7.3f;
                        Deck(x,z,8.95f,5.92f,.84f-j*.29f,curb);
                        Deck(x,z,8.48f,5.46f,.87f-j*.29f,C(0x779343));
                        if(detail && (s<0||i==0))g.Tree(new(x,.88f-j*.29f,z),5.15f+j*.46f,5273+i*103+j*89+s);
                    }
                }
                if(detail){
                    for(int j=0;j<5;j++){
                        var x=s*(10.4f+j*6.94f);
                        g.Blob(new(x,1.88f,22),new(3.4f,.72f,1.08f),C(0x547535),(uint)(537+j*157+s));
                        if(close)ParkSeat(g,new(x,PlazaY,16.43f),Vector3.right,Vector3.forward);
                    }
                    for(int j=-1;j<=1;j++){
                        float x=s*(50+j*5.7f);
                        foreach(int end in new[]{-1,1}){
                            var pt=new Vector3(x,.15f,end*(j==1?23:29.4f)-j*1.45f);
                            g.Cylinder(pt,1.64f,.16f,curb,12);
                            g.origin=g.WorldPoint(pt+Vector3.up*.16f);
                            UnionSquareArt.Palm(g,213+s*17+j*31+end*23,close);
                            g.origin=origin;
                        }
                    }
                    for(int i=0;i<3;i++){
                        var x=s*(12+11*i);
                        ParkLantern(g,new(x,PlazaY,14.9f));
                        ParkLantern(g,new(x,PlazaY,-15.8f));
                    }
                }
                // Entrances to the below-grade garage, including the approach
                // slabs which meet the existing access roads at both curbs.
                foreach(int end in new[]{-1,1}){
                    float x=s*(end<0?7.3f:14.6f);
                    Deck(x,end*33,4.95f,14,.171f,C(0x535659));
                    Deck(x,end*27.8f,4.9f,4.2f,.207f,C(0x293136));
                    for(int side=-1;side<=1;side+=2)
                        Deck(x+side*2.52f,end*33,.28f,14,1.06f,granite);
                    Deck(x,end*25.9f,5.3f,.37f,1.36f,granite);
                    if(detail)g.Box(x,1.09f,end*26.17f,3.4f,.085f,.11f,Light);
                }
                if(detail)for(int r=-1;r<=1;r++)for(int i=0;i<3;i++){
                    float x=s*(13.3f+5.64f*i+(r==0?1.8f:0));
                    SquareCafe(g,x,r*6.45f,close,i==0&&r==0);
                }
            }
        }

        static void SquareCafe(Geo g,float x,float z,bool close,bool gold){
            var steel=C(0x424d52);var wood=C(0xb9814e);
            var foot=new Vector3(x,PlazaY+.045f,z);
            g.Cylinder(foot,.055f,2.75f,steel,6);
            g.Cylinder(foot+Vector3.up*2.46f,1.58f,.48f,gold?C(0xe6aa33):C(0x315b99),10,.13f);
            if(!close)return;
            g.Cylinder(foot+Vector3.up*.72f,.65f,.095f,wood,10);
            g.Cylinder(foot,.28f,.075f,steel,8);
            for(int i=0;i<4;i++){
                var a=(i*90+12)*Deg2Rad;
                var dir=new Vector3(Sin(a),0,Cos(a));
                var seat=foot+dir*1.04f;
                g.Box(seat+Vector3.up*.44f,new(.48f,.095f,.49f),wood,i*90+12);
                g.Box(seat+Vector3.up*.72f+dir*.21f,new(.47f,.36f,.071f),wood,i*90+12);
                g.Beam(seat,seat+Vector3.up*.41f,.085f,steel);
            }
        }
    }
}
