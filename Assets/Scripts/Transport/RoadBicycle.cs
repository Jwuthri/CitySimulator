using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    // Shared crank and saddle coordinates with the seated clip in ResidentRig.
    // The bicycle is batched by crank phase. Riders share the walking rigs.
    internal static class RoadBicycle
    {
        static readonly Color32 metal=C(0xbccacc),tyre=C(0x161e22),frame=C(0x1b989a),
            rubber=C(0x302c29),saddle=C(0x693a27),brass=C(0xd1965a);
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        static Vector3 Rim(float t,float r)=>V(0,Cos(t)*r,Sin(t)*r);
        static void Ring(Geo g,Vector3 hub,float radius,float tube,int segments,Color32 tint){
            for(int i=0;i<segments;i++){
                float a=i*2*PI/segments,b=(i+1)*2*PI/segments;
                for(int k=0;k<6;k++){
                    Vector3 P(float t,int j){
                        float angle=j*PI/3;
                        return hub+Rim(t,radius+tube*Cos(angle))+Vector3.right*(tube*Sin(angle));
                    }
                    g.Quad(P(a,k),P(b,k),P(b,k+1),P(a,k+1),tint);
                }
            }
        }
        internal static void Stroller(Geo g){
            var seat=C(0x305672);
            g.Box(0,.419f,.018f,.41f,.072f,.408f,seat);
            g.Box(0,.63f,-.157f,.42f,.48f,.071f,seat);
            g.Box(0,.248f,.018f,.391f,.137f,.406f,rubber);
            g.Box(0,.202f,.302f,.376f,.043f,.165f,tyre);
            for(int s=-1;s<=1;s+=2){
                float x=s*.221f;
                for(int k=-1;k<=1;k+=2){
                    var at=V(x,.094f,k*.238f);
                    Ring(g,at,.072f,.022f,12,tyre);
                    Ring(g,at,.041f,.018f,10,metal);
                    g.Beam(at,V(x,.488f,-k*.161f),.028f,metal);
                }
                g.Beam(V(x,.395f,-.108f),V(x,1.059f,-.492f),.03f,metal);
                g.Box(x,.476f,0,.035f,.134f,.37f,seat);
            }
            g.Box(0,1.06f,-.492f,.503f,.036f,.043f,rubber);
            g.Box(0,.953f,-.134f,.49f,.048f,.247f,seat);
            g.Box(0,.91f,-.233f,.483f,.112f,.052f,seat);
        }
        internal static void Scooter(Geo g){
            var lime=C(0x93c452);
            g.Box(0,.114f,0,.174f,.082f,.778f,rubber);
            g.Box(0,.158f,0,.166f,.014f,.744f,tyre);
            g.Box(0,.102f,0,.181f,.018f,.74f,lime);
            for(int s=-1;s<=1;s+=2){
                var hub=V(0,.124f,s*.477f);
                Ring(g,hub,.092f,.032f,16,tyre);
                Ring(g,hub,.052f,.026f,12,metal);
                g.Beam(hub-Vector3.right*.052f,hub+Vector3.right*.052f,.079f,rubber);
                for(int j=-1;j<=1;j+=2){
                    var axle=hub+Vector3.right*(.045f*j);
                    g.Beam(axle,V(axle.x,.14f,.33f*s),.028f,rubber);
                    if(s>0)g.Beam(axle,V(0,.33f,.452f),.029f,rubber);
                }
                g.Box(.216f*s,1.246f,.344f,.141f,.038f,.043f,tyre);
            }
            var stem=V(0,.285f,.458f);
            g.Beam(V(0,.135f,.312f),stem,.056f,metal);
            g.Beam(stem,V(0,1.25f,.344f),.048f,lime);
            g.Beam(V(-.26f,1.246f,.344f),V(.26f,1.246f,.344f),.031f,metal);
            g.Box(0,1.25f,.34f,.09f,.053f,.099f,rubber);
            g.Box(0,1.219f,.388f,.069f,.038f,.021f,C(0xfff6d3,196));
            g.Box(0,.283f,-.47f,.089f,.041f,.18f,tyre);
            g.Box(0,.283f,-.566f,.062f,.028f,.021f,C(0xe74224,130));
        }
        internal static void Build(Geo g,int step){
            float phase=step*2*PI/TransitModels.Pedals;
            var bottom=V(0,.32f,-.05f);
            var head=V(0,.72f,.411f);
            var stem=V(0,.89f,.366f);
            var post=V(0,.77f,-.185f);
            var seat=V(0,.876f,-.213f);
            var bar=V(0,1.086f,.405f);
            var rear=V(0,.337f,-.54f);
            for(int side=-1;side<=1;side+=2){
                var hub=V(0,.337f,side*.54f);
                Ring(g,hub,.315f,.022f,40,tyre);
                Ring(g,hub,.29f,.010f,40,metal);
                g.Beam(hub-Vector3.right*.068f,hub+Vector3.right*.068f,.041f,metal);
                for(int i=0;i<20;i++){
                    float a=i*PI*.1f+phase*2;
                    g.Beam(hub+Vector3.right*((i%2==0?1:-1)*.029f),hub+Rim(a,.287f),.0039f,metal);
                    if(i%10==0)g.Beam(hub+Rim(a,.198f),hub+Rim(a,.254f),.013f,brass);
                }
                var lateral=V(side*.041f,0,0);
                g.Beam(rear+lateral,post,.021f,frame);
                g.Beam(rear+lateral,bottom+lateral,.023f,frame);
                g.Beam(V(0,.337f,.54f)+lateral,head+lateral*.55f,.026f,frame);
                float theta=phase+(side<0?PI:0);
                var pivot=bottom+V(.08f*side,0,0);
                var pedal=pivot+V(0,.155f*Sin(theta),.155f*Cos(theta));
                g.Beam(pivot,pedal,.023f,metal);
                g.Box(pedal+Vector3.right*(side*.046f),V(.108f,.023f,.084f),tyre);
                var bend=bar+V(.168f*side,0,-.012f);
                var grip=bar+V(.318f*side,.001f,-.058f);
                g.Beam(bar,bend,.024f,metal);
                g.Beam(bend,grip,.034f,rubber);
                g.Beam(bend,grip+V(-.01f*side,-.033f,.053f),.012f,metal);
                var cable=V(side*.118f,.899f,.491f);
                g.Beam(bend,cable,.006f,tyre);
                g.Beam(cable,head,.006f,tyre);
            }
            // Full city-bike mudguards follow the hubs, with stays, rack,
            // pannier buckles and a frame-mounted bottle clear of the cranks.
            for(int side=-1;side<=1;side+=2){
                var hub=V(0,.337f,.54f*side);
                for(int j=0;j<14;j++){
                    float t=-1.39f+j*.174f;
                    var a=hub+Rim(t,.356f);var b=hub+Rim(t+.174f,.356f);
                    g.Beam(a,b,.035f,metal);
                    if(j==1||j==12)g.Beam(hub,a,.009f,tyre);
                }
                float x=.088f*side;
                g.Beam(rear+V(x,0,0),V(x,.725f,-.73f),.015f,tyre);
                g.Beam(V(x,.725f,-.76f),V(x,.725f,-.33f),.022f,tyre);
                g.Beam(V(x,.725f,-.33f),post,.015f,tyre);
            }
            g.Box(-.143f,.578f,-.588f,.114f,.26f,.235f,C(0x254459));
            g.Box(-.145f,.69f,-.588f,.13f,.067f,.249f,saddle);
            g.Box(-.208f,.645f,-.59f,.012f,.05f,.035f,brass);
            g.Box(0,.711f,-.762f,.115f,.038f,.017f,C(0xfb4736,210));
            g.Cylinder(V(0,.463f,-.012f),.036f,.189f,C(0xe7ebe9),8);
            g.Cylinder(V(0,.651f,-.012f),.025f,.026f,brass,8);
            // Glass lens, forward reflector and cable housing share the steering stem.
            g.Box(0,.926f,.421f,.105f,.093f,.136f,rubber);
            g.Box(0,.926f,.497f,.084f,.07f,.017f,C(0xfff2c8,211));
            g.Beam(post,bottom,.039f,frame);
            g.Beam(post,stem,.031f,frame);
            g.Beam(bottom,head,.046f,frame);
            g.Beam(head,stem,.052f,frame);
            g.Beam(stem,V(0,1.055f,.317f),.033f,metal);
            g.Beam(V(0,1.055f,.317f),bar,.032f,metal);
            g.Beam(seat,post,.032f,metal);
            g.Blob(seat,V(.17f,.064f,.235f),saddle,923);
            g.Beam(bottom-Vector3.right*.081f,bottom+Vector3.right*.081f,.057f,metal);
            var gear=bottom+Vector3.right*.073f;
            Ring(g,gear,.092f,.01f,20,metal);
            for(int k=0;k<5;k++)g.Beam(gear,gear+Rim(phase+2*PI*k/5,.088f),.012f,tyre);
            for(int s=-1;s<=1;s+=2)
                g.Beam(gear+V(0,s*.094f,0),rear+V(.073f,s*.045f,0),.009f,tyre);
            g.Box(0,.812f,-.238f,.064f,.038f,.032f,C(0xff3418,186));
            g.Cylinder(V(0,.92f,.414f),.035f,.071f,tyre,8);
            g.Box(0,.956f,.448f,.054f,.049f,.021f,C(0xffefbc,220));
        }
    }
}
