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
