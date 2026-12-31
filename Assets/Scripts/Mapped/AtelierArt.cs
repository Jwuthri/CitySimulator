using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class MappedArt
    {
        // Project in elevation space, including the fronts of raised mouldings.
        // After moving an opening, repeat a clean material swatch instead of
        // leaving a photographic ghost of the old window behind.
        static void StonePrint(Geo g,PhotoFacade s,Vector3 start,Vector3 axis,float width,float height,
            float x,float y,float w,float h,float d){
            Vector3 P(float a,float b)=>start+axis*a+Vector3.up*b+Right(axis)*d;
            Color32 UV(float a,float b)=>new Color32((byte)RoundToInt(255*Clamp01(a)),(byte)RoundToInt(255*Clamp01(b)),s.slice,1);
            if(!s.retexture||s.sample.width<.02f){
                g.Quad(P(x,y),P(x,y+h),P(x+w,y+h),P(x+w,y),
                    UV(x/width,y/height),UV(x/width,(y+h)/height),UV((x+w)/width,(y+h)/height),UV((x+w)/width,y/height));return;
            }
            int nx=Clamp(CeilToInt(w/1.8f),1,26),ny=Clamp(CeilToInt(h/1.1f),1,20);
            var t=s.sample;
            for(int j=0;j<ny;j++)for(int i=0;i<nx;i++){
                float l=x+w*i/nx,r=x+w*(i+1)/nx,b=y+h*j/ny,u=y+h*(j+1)/ny;
                float a=i%2==0?t.x:t.xMax,c=t.x+t.xMax-a;
                float e=j%2==0?t.y:t.yMax,f=t.y+t.yMax-e;
                g.Quad(P(l,b),P(l,u),P(r,u),P(r,b),UV(a,e),UV(a,f),UV(c,f),UV(c,e));
            }
        }

        // Narrow, front-facing ribbons keep the scrollwork below the cost
        // of extruding a cylinder for every segment of each volute.
        static void IronLace(Geo g,Vector3 a,Vector3 b,Vector3 normal,float floor,float h,Color32 iron){
            var right=b-a;
            float span=right.magnitude;
            var axis=right.normalized;
            Vector3 Point(float x,float y)=>a+right*x+Vector3.up*(floor+(h-.09f-floor)*y)+normal*.009f;
            void Line(Vector3 p,Vector3 q,float width){
                var t=Vector3.Cross(q-p,normal).normalized*(width*.5f);
                g.Quad(p-t,p+t,q+t,q-t,iron);
            }
            for(int k=0;k<2;k++){
                float sign=k*2-1;
                var p=Point(.5f,.5f);
                for(int i=1;i<=17;i++){
                    float t=i/17f,angle=t*PI*2.35f;
                    var q=Point(.5f+sign*Sin(angle)*(.46f-.35f*t),
                        .5f+sign*(.235f-Cos(angle)*(.235f-.15f*t)));
                    Line(p,q,.022f);p=q;
                }
                if(k==1)continue; // The central oval is shared by both curls.
                var r=Point(.5f+.48f*sign,.5f);
                for(int i=1;i<=10;i++){
                    float angle=i*PI/5f;
                    var q=Point(.5f+sign*.48f*Cos(angle),.5f+.22f*Sin(angle));
                    Line(r,q,.017f);r=q;
                }
            }
            var mid=Point(.5f,.5f);
            float size=Min(.048f,span*.17f);
            g.Quad(mid-axis*size,mid+Vector3.up*size,mid+axis*size,mid-Vector3.up*size,C(0x8e7951));
        }
        static void Rosette(Geo g,Vector3 center,Vector3 axis,Vector3 front,float r,Color32 color){
            var p=center+axis*r;
            for(int i=1;i<=20;i++){
                float t=i*PI*.1f;
                var q=center+(axis*Cos(t)-Vector3.up*Sin(t))*(r*(i%2==0?1:.76f));
                var m=center+front*r*.56f;
                g.Tri(m,p,q,i%2==0?color:C(0xffefca));
                g.Quad(p,p-front*.095f,q-front*.095f,q,color);
                p=q;
            }
        }
        static void Casement(Geo g,PhotoFacade s,Vector3 start,Vector3 axis,Vector3 front,float w,float h,Color32 trim,Color32 metal,bool furnished){
            float yaw=Atan2(-axis.z,axis.x)*Rad2Deg;
            Vector3 P(float x,float y,float d)=>start+axis*x+Vector3.up*y+front*d;
            void B(float x,float y,float z,float width,float height,float depth,Color32 c)=>
                g.Box(P(x+width*.5f,y+height*.5f,z-depth*.5f),new Vector3(width,height,depth),c,yaw);
            float t=Min(w*.075f,.085f),m=w*.5f;
            int seed=Abs(RoundToInt(start.x*31+start.y*173+start.z*47));
            var wood=C(0xe8dec7);
            var glass=Color32.Lerp(C(FacadePlan.Color(s.plan.glass)),C(0x83aec8),.49f);
            glass.a=(byte)(seed%5<2?164:0);
            if(!furnished){
                g.Quad(P(0,0,.029f),P(0,h,.029f),P(w,h,.029f),P(w,0,.029f),
                    C(0x293b43,glass.a),glass,glass,C(0x26333a,glass.a));
                if(s.generated&&g.urbanSurfaces)g.Glazing(7+(seed%16)/32f);
                for(int k=0;k<2;k++){
                    float extent=w*(.09f+.045f*(seed%4));
                    for(int i=0;i<5;i++){
                        float a=extent*i/5,b=extent*(i+1)/5;
                        float F(float v)=>k==0?v:w-v;
                        var color=C(i%2==0?0xd6c5a0:0x92836f,(byte)(glass.a==0?0:102));
                        if(k==0)g.Quad(P(F(a),0,.04f),P(F(a*1.43f),h,.04f),P(F(b*1.43f),h,.04f),P(F(b),0,.04f),color);
                        else g.Quad(P(F(b),0,.04f),P(F(b*1.43f),h,.04f),P(F(a*1.43f),h,.04f),P(F(a),0,.04f),color);
                    }
                }
                // The shadowed reveal sets the glazing behind the dressed stone.
                for(int i=0;i<2;i++)B(i*(w-t),0,.14f,t,h,.14f,metal);
            }
            B(m-.026f,0,.12f,.052f,h,.066f,wood);
            B(.015f,h*.73f,.12f,w-.03f,.038f,.064f,wood);
            for(int i=0;i<2;i++){
                float x=i*(w-t);
                B(x,0,.197f,t,h,.197f,trim);
                B(x+t*.25f,0,.22f,t*.32f,h,.04f,wood);
                if(s.shutters!=0){
                    var blue=C(s.shutters);
                    float sw=Min(.29f,w*.21f),l=i==0?-sw-.014f:w+.014f;
                    B(l,0,.216f,sw,h,.052f,blue);
                    for(int j=1;j<13;j++)B(l+.024f,j*h/14,.241f,sw-.048f,.028f,.036f,Color32.Lerp(blue,metal,.42f));
                }
            }
            B(-.045f,-.016f,.29f,w+.09f,.082f,.29f,trim);
            B(-.056f,h-.066f,.216f,w+.112f,.093f,.216f,trim);
            if(!s.ornate)return;
            B(-.10f,h+.02f,.279f,w+.2f,.041f,.279f,wood);
            B(-.048f,h+.067f,.209f,w+.096f,.033f,.21f,trim);
            Rosette(g,P(m,h+.027f,.322f),axis,front,Min(.112f,w*.1f),trim);
            for(int k=0;k<2;k++){
                float x=k==0?0:w;
                B(x-.073f,h-.15f,.246f,.146f,.16f,.23f,trim);
                Rosette(g,P(x,h-.079f,.279f),axis,front,.066f,wood);
            }
        }
        static void Mansard(Geo g,Vector3 u,Vector3 v,Vector3 center,float rise,int lod,int side){
            var axis=(v-u).normalized;float width=(v-u).magnitude;
            var front=Right(axis);var up=Vector3.up;
            float run=Abs(Vector3.Dot(center-u,front)),scale=Min(.44f,rise*.32f/Max(.1f,run));
            var a=u+(center-u)*scale+up*rise;var b=v+(center-v)*scale+up*rise;
            var zinc=C(0x566472);var lead=C(0x859099);var pale=C(0xf6e4c7);
            g.Quad(u,a,b,v,zinc);
            g.Tri(center+up*rise,b,a,C(0x697580));
            if(lod==Far)return;
            g.Beam(u+front*.13f,v+front*.13f,.24f,pale);
            g.Beam(u+front*.19f-up*.15f,v+front*.19f-up*.15f,.084f,C(0xb29872));
            g.Beam(a,b,.095f,lead);
            float yaw=Atan2(-axis.z,axis.x)*Rad2Deg;
            void Box(Vector3 p,float w,float h,float d,Color32 c)=>g.Box(p,new Vector3(w,h,d),c,yaw);
            if(lod==Close){
                int n=Clamp(CeilToInt(width/.56f),2,90);
                for(int i=0;i<=n;i++)g.Beam(Vector3.Lerp(u,v,(float)i/n),Vector3.Lerp(a,b,(float)i/n),.035f,lead);
                for(int i=0;i<n;i++)Box(u+axis*(width*(i+.5f)/n)+front*.108f-up*.24f,.133f,.18f,.22f,pale);
            }
            if(width<3||rise<1.05f)return;
            int bays=Clamp(RoundToInt(width/2.8f),1,12);
            for(int i=0;i<bays;i++){
                var p=u+axis*(width*(i+.5f)/bays);
                float h=rise*.64f,w=Min(1.24f,h*.92f);
                Box(p+up*h*.63f-front*.25f,w,h,.63f,lead);
                Box(p+up*h*.63f+front*.081f,w*.78f,h*.88f,.06f,C(0x4c7186,(byte)(i%3==0?159:0)));
                Box(p+up*h*.63f+front*.127f,.044f,h*.89f,.05f,pale);
                Box(p+up*h*.71f+front*.127f,w*.85f,.047f,.05f,pale);
                Box(p+up*h*1.14f-front*.17f,w+.17f,.086f,.81f,zinc);
                var peak=p+up*h*1.37f+front*.21f;
                var l=p-axis*(w*.56f)+up*h*1.16f+front*.21f;var r=l+axis*(w*1.12f);
                g.Tri(l,peak,r,lead);
                g.Beam(l,peak,.077f,pale);g.Beam(peak,r,.077f,pale);
            }
            if(side%2==0&&width>5){
                var p=Vector3.Lerp(a,b,.16f);
                Box(p,.85f,1.45f,.46f,C(0xc9b69a));
                Box(p+up*.71f,.97f,.12f,.58f,pale);
                for(int i=-1;i<=1;i++)Box(p+axis*(i*.28f)+up*.92f,.17f,.43f,.17f,C(0xa8654c));
            }
        }
    }
}
