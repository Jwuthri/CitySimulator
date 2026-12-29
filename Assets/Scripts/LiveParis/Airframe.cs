using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    // Aircraft in local metres, nose along +Z. The paint shader uses the
    // same local coordinates, so windows and seams turn with the aircraft.
    internal static class Airframe
    {
        internal enum Family { Airliner, Heavy, Regional, Light }
        internal static Family Kind(string code)=>code switch {
            "A388" or "A343" or "A346" or "B744" or "B748" or "B742"=>Family.Heavy,
            "AT43" or "AT45" or "AT46" or "AT72" or "AT75" or "AT76" or "DH8C" or "DH8D"=>Family.Regional,
            "C172" or "C152" or "C182" or "PA28" or "DR40" or "DA40" or "SR22"=>Family.Light,
            _=>Family.Airliner
        };
        internal static float Size(string code)=>code switch {
            "A388"=>1.98f,"B748" or "A346" or "B77W" or "A35K"=>1.95f,
            "B744" or "B742" or "A359" or "B772" or "B773" or "A343" or "B78X"=>1.78f,
            "A332" or "A333" or "A339" or "B789" or "B788"=>1.6f,"B752" or "A321" or "A21N"=>1.18f,
            "A306" or "A310" or "B763"=>1.41f,"E170" or "E190" or "CRJ9" or "A319"=>.87f,
            "AT43" or "AT45" or "AT46" or "DH8C"=>.6f,"AT72" or "AT75" or "AT76"=>.715f,"DH8D"=>.865f,
            _=>1
        };
        internal static float Length(string code)=>Kind(code)==Family.Light?10:38*Size(code);
        // Alpha encodes the surface finish for LiveAircraft.shader.
        static readonly Color32 shell=C(0xf0f5fa,1),tail=C(0x133872,2),color=C(0x174075,3),
            silver=C(0xbcc8d2,4),rim=C(0xd7e3e9,4),titanium=C(0x617187,4),dark=C(0x152133),
            glass=C(0x17344e,5),ice=C(0xe1ebf0),panel=C(0xc6d1dc),teal=C(0x2cc6bb),
            beacon=C(0xff3012,7);
        static Color32 Nav(int sign)=>C(sign<0?0xff2821:0x20ff89,6);

        // A succession of elliptical sections. Reversing the longitudinal
        // direction rolls the front lip back into the engine inlet.
        static void Loft(Geo g,float x,float y,float z,float w,float h,int sides,
            params (float z,float r,float lift,Color32 paint)[] sections){
            int first=g.Count;
            Vector3 Point(int row,int k){
                var v=sections[row];
                float theta=2*PI*(k%sides)/sides;
                return new Vector3(x+w*v.r*Cos(theta),y+h*(v.lift+v.r*Sin(theta)),z+v.z);
            }
            for(int r=1;r<sections.Length;r++)
            for(int k=0;k<sides;k++)
                g.Quad(Point(r-1,k),Point(r-1,k+1),Point(r,k+1),Point(r,k),sections[r].paint);
            g.SmoothPanel(first);
        }

        // Build each lifting surface from tapered cambered profiles with
        // a rounded leading edge, thin trailing edge and separate flaps.
        static void Foil(Geo g,int side,bool fin,bool main,Color32 paint,
            params (float span,float rise,float front,float chord,float half)[] ribs){
            float[] t={0,.012f,.04f,.11f,.14f,.31f,.56f,.72f,.733f,.933f,1};
            float[] shape={0,.34f,.61f,.84f,.91f,1,.81f,.57f,.55f,.18f,.024f};
            Vector3 P(int r,int j,int surface){
                var rib=ribs[r];
                float offset=(surface*shape[j]+.18f*Sin(t[j]*PI))*rib.half;
                float z=rib.front-t[j]*rib.chord;
                return fin?new Vector3(offset,rib.span,z):
                    new Vector3(side*rib.span,rib.rise+offset,z);
            }
            int start=g.Count;
            for(int s=-1;s<=1;s+=2)
            for(int i=1;i<ribs.Length;i++)
            for(int j=1;j<t.Length;j++){
                var a=P(i-1,j-1,s);var b=P(i,j-1,s);var c=P(i,j,s);var d=P(i-1,j,s);
                Color32 mat=j<=2?silver:j==8?titanium:j==4?panel:paint;
                if(main&&j>4&&j<8&&i<ribs.Length-1)mat=panel;
                if(!fin&&side*s>0||fin&&s<0)g.Quad(a,b,c,d,mat);
                else g.Quad(d,c,b,a,mat);
            }
            g.SmoothPanel(start);
            int end=ribs.Length-1;
            for(int j=1;j<t.Length;j++)g.Quad(P(end,j-1,1),P(end,j,1),P(end,j,-1),P(end,j-1,-1),paint);
            for(int i=1;i<ribs.Length;i++)
                g.Quad(P(i-1,t.Length-1,1),P(i,t.Length-1,1),P(i,t.Length-1,-1),P(i-1,t.Length-1,-1),titanium);
        }

        static void Turbofan(Geo g,int side,float span,float y,float z,float r){
            float x=side*span;
            FoilPylon(g,x,y,z,r);
            Loft(g,x,y,z,r,r,36,
                (-2.7f,.75f,0,titanium),(-2.62f,.79f,0,silver),(-2.35f,.83f,0,titanium),
                (-1.85f,.94f,.015f,color),(-1.78f,.95f,.015f,teal),(-1.4f,.985f,.018f,color),
                (-.85f,1,.015f,color),(-.36f,.994f,0,color),(-.26f,.987f,0,color),
                (-.11f,.968f,0,rim),(-.025f,.932f,0,rim),(0,.89f,0,rim),
                (-.026f,.849f,0,silver),(-.1f,.815f,0,silver),(-.23f,.802f,0,titanium),
                (-.52f,.79f,0,dark),(-.54f,.001f,0,dark));
            Loft(g,x,y,z,r,r,28,(-4.25f,.012f,0,dark),(-3.5f,.29f,0,titanium),
                (-3.5f,.47f,0,dark),(-3.37f,.5f,0,silver),(-2.71f,.62f,0,titanium),
                (-2.68f,.75f,0,dark),(-1.92f,.72f,0,dark));
            // Fan blades, central spinner and polished lip.
            for(int k=0;k<24;k++){
                Vector3 F(float n,float radius)=>new(x+r*radius*Cos(n*PI/12),y+r*radius*Sin(n*PI/12),z-.48f);
                g.Quad(F(k,.14f),F(k+.76f,.14f),F(k+1.55f,.78f),F(k+.99f,.78f),C(0x344356));
            }
            Loft(g,x,y,z,r,r,20,(-.52f,.19f,0,dark),(-.42f,.185f,0,titanium),(-.18f,.025f,0,dark));
        }
        static void FoilPylon(Geo g,float x,float y,float z,float r){
            float deck=Abs(x)<6.5f?-.54f:0;
            Vector3 P(int sign,float dy,float dz)=>new(x+.13f*sign*r,dy>1?deck:y+dy*r,z+dz*r);
            for(int s=-1;s<=1;s+=2)
                g.Quad(P(s,.7f,-.75f),P(s,2,-2.95f),P(s,2,-4.5f),P(s,.56f,-3.25f),panel);
            g.Quad(P(-1,.7f,-.75f),P(1,.7f,-.75f),P(1,2,-2.95f),P(-1,2,-2.95f),silver);
            g.Quad(P(-1,.56f,-3.25f),P(-1,2,-4.5f),P(1,2,-4.5f),P(1,.56f,-3.25f),titanium);
        }
        internal static Mesh Gear(){
            var g=new Geo();
            void Leg(float x,float z,float radius){
                float y=-4.17f+radius;
                var axle=new Vector3(x,y,z);
                g.Beam(new Vector3(x,-1.18f,z+.22f),axle,.146f,silver);
                g.Beam(new Vector3(x*.6f,-1.36f,z-1.27f),axle+Vector3.up*.63f,.113f,titanium);
                g.Beam(axle-Vector3.right*radius*.75f,axle+Vector3.right*radius*.75f,.15f,titanium);
                for(int side=-1;side<=1;side+=2){
                    var hub=axle+Vector3.right*(side*radius*.55f);
                    Vector3 Point(int k,float r,float w){
                        float a=k*PI/10;
                        return hub+new Vector3(side*w,Cos(a)*r,Sin(a)*r)*radius;
                    }
                    int start=g.Count;
                    for(int j=0;j<20;j++){
                        g.Quad(Point(j,1,-.32f),Point(j+1,1,-.32f),Point(j+1,1,.32f),Point(j,1,.32f),dark);
                        g.Quad(Point(j,1,.32f),Point(j+1,1,.32f),Point(j+1,.46f,.39f),Point(j,.46f,.39f),dark);
                        g.Tri(Point(j,.46f,.39f),Point(j+1,.46f,.39f),Point(j,0,.4f),silver);
                        g.Tri(Point(j,1,-.32f),Point(j+1,1,-.32f),Point(j,0,-.32f),dark);
                    }
                    g.SmoothPanel(start);
                }
            }
            Leg(-3.2f,-1.57f,.54f);Leg(3.2f,-1.57f,.54f);Leg(0,13.48f,.366f);
            return g.Bake();
        }
        internal static Mesh Propeller(){
            var g=new Geo();
            for(int k=0;k<6;k++){
                float theta=k*PI/3;
                Vector3 d=new(Cos(theta),Sin(theta),0),t=new(-d.y*.145f,d.x*.145f,0);
                var a=d*.2f;var b=d*2.28f+t*.75f;
                g.Quad(a-t,a+t,b+t*.62f,b-t*.62f,dark);
                g.Quad(b-t*.62f,b+t*.62f,b+t*.58f+d*.15f,b-t*.54f+d*.15f,ice);
            }
            return g.Bake();
        }

        internal static Mesh Build(Family family){
            if(family==Family.Light)return LightPlane();
            var g=new Geo();
            bool high=family==Family.Regional,heavy=family==Family.Heavy;
            Loft(g,0,0,0,1,1,48,(-19,.02f,.94f,dark),(-18.94f,.21f,.93f,titanium),
                (-18.54f,.29f,.88f,shell),(-16.9f,.62f,.71f,shell),(-15,1.04f,.48f,shell),
                (-12.5f,1.62f,.24f,shell),(-10.4f,1.865f,.064f,shell),(-8,1.955f,0,shell),
                (11.6f,1.955f,0,shell),(13.45f,1.924f,-.025f,shell),(14.8f,1.813f,-.087f,shell),
                (15.74f,1.68f,-.164f,shell),(16.44f,1.50f,-.267f,shell),(17.06f,1.286f,-.386f,shell),
                (17.67f,1.065f,-.46f,shell),(18.25f,.841f,-.48f,shell),(18.61f,.637f,-.48f,shell),
                (18.86f,.411f,-.475f,shell),(18.97f,.22f,-.47f,shell),(19,.018f,-.47f,shell));
            Foil(g,1,true,false,tail,(.64f,0,-7.6f,10.28f,.26f),(2.21f,0,-11.5f,6.67f,.23f),
                (6.88f,0,-15.48f,3.32f,.104f),(7.35f,0,-16.03f,2.78f,.06f));
            // Shaped fairing where the wing spar passes through the belly.
            float deck=high?1.55f:-1.25f;
            Loft(g,0,deck,0,2.24f,.85f,24,(-7,.01f,0,ice),(-4.6f,.76f,0,ice),(-2,1,0,ice),
                (2.7f,1,0,ice),(4.6f,.68f,0,ice),(6.32f,.05f,0,ice));
            for(int s=-1;s<=1;s+=2){
                if(high){
                    Foil(g,s,false,true,ice,(0,1.82f,3.9f,5.5f,.38f),(6,1.95f,3.61f,4.62f,.31f),
                        (12,2.18f,3.26f,3.37f,.2f),(18.5f,2.68f,2.38f,1.64f,.08f));
                    Foil(g,s,false,false,ice,(0,7.02f,-14.74f,3.63f,.21f),(6.63f,7.35f,-16.85f,1.34f,.05f));
                    Loft(g,s*6,1.13f,0,1,1,28,(-2.78f,.13f,0,titanium),(-1.1f,.79f,0,ice),
                        (2.4f,.93f,0,ice),(4.63f,.89f,0,color),(4.78f,.87f,0,teal),
                        (5.52f,.72f,0,color),(5.8f,.39f,0,dark),(6.13f,.29f,0,silver),(6.65f,.01f,0,silver));
                    g.Box(s*18.45f,2.68f,2.31f,.18f,.15f,.29f,Nav(s));
                }else{
                    Foil(g,s,false,true,ice,(0,-1.04f,5.37f,9.55f,.55f),(2,-.91f,4.38f,8.37f,.5f),
                        (6,-.54f,2.33f,6.17f,.355f),(10,-.09f,.27f,4.21f,.24f),
                        (14,.49f,-1.83f,2.84f,.15f),(17.13f,1.13f,-3.53f,1.54f,.08f),
                        (17.54f,1.32f,-3.82f,1.23f,.063f));
                    Foil(g,s,false,false,ice,(0,.84f,-11.72f,5.58f,.31f),(2,1.15f,-12.97f,4.46f,.25f),
                        (6.45f,2.18f,-15.92f,1.55f,.063f));
                    // Raised blended wingtip, with a contrasting cap.
                    Vector3 Tip(float u,float v)=>new(s*(17.52f+.77f*Pow(u,.56f)),1.3f+2.26f*u,
                        -3.77f-1.55f*u-v*(1.32f-.86f*u));
                    for(int j=0;j<8;j++){
                        float u=j/8f,v=u+.125f;
                        g.Quad(Tip(u,0),Tip(u,1),Tip(v,1),Tip(v,0),j==6?teal:color);
                    }
                    g.Box(Tip(.05f,.07f),new Vector3(.19f,.19f,.32f),Nav(s));
                    for(int j=0;j<3;j++){
                        float x=5.4f+3.94f*j;
                        Loft(g,s*x,-.72f+.45f*j,-3.8f-.21f*j,.17f,.23f,10,(-1.35f,.1f,0,titanium),
                            (-.47f,.96f,0,ice),(.56f,1,0,ice),(2.56f,.1f,0,panel));
                    }
                    if(heavy){
                        Turbofan(g,s,5.57f,-2.09f,4.9f,.94f);
                        Turbofan(g,s,10.72f,-1.34f,2.19f,.88f);
                    }else Turbofan(g,s,6.07f,-2.35f,5.1f,1.24f);
                }
                g.Box(.67f*s,1.83f,11.9f,.075f,.16f,.42f,silver);
            }
            g.Box(0,high?2.34f:1.98f,2.86f,.18f,.115f,.23f,beacon);
            var mesh=g.Bake();mesh.name="Live Paris • "+family;return mesh;
        }
        static Mesh LightPlane(){
            var g=new Geo();
            Loft(g,0,0,0,1,1,24,(-4.7f,.07f,.26f,silver),(-3.65f,.18f,.24f,color),
                (-1.5f,.41f,.1f,ice),(-.74f,.625f,.01f,ice),(.88f,.65f,0,ice),(1.38f,.48f,-.1f,ice),
                (2.15f,.41f,-.11f,color),(2.32f,.17f,-.08f,silver),(2.65f,.01f,-.08f,silver));
            Foil(g,1,true,false,tail,(.24f,0,-2.45f,2.03f,.078f),(1.9f,0,-4.06f,.56f,.035f));
            for(int s=-1;s<=1;s+=2){
                Foil(g,s,false,true,ice,(0,.71f,1.15f,1.82f,.128f),(3.58f,.77f,1.12f,1.63f,.11f),
                    (5.57f,.9f,.92f,1.13f,.065f));
                Foil(g,s,false,false,ice,(0,.25f,-3.19f,1.17f,.08f),(1.92f,.31f,-3.67f,.73f,.045f));
                g.Beam(new Vector3(s*.46f,-.28f,.54f),new Vector3(s*3.56f,.75f,.51f),.065f,silver);
                g.Quad(new Vector3(s*.645f,.084f,-.83f),new Vector3(s*.515f,.63f,-.49f),
                    new Vector3(s*.52f,.63f,.83f),new Vector3(s*.655f,.07f,1.02f),glass);
                g.Quad(new Vector3(0,.49f,1.5f),new Vector3(0,.73f,.8f),
                    new Vector3(s*.52f,.63f,.83f),new Vector3(s*.655f,.07f,1.02f),glass);
                g.Box(s*5.56f,.91f,.82f,.078f,.072f,.2f,Nav(s));
            }
            return g.Bake();
        }
    }
}
