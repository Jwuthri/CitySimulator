using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    // Local-space artwork. The caller supplies Geo's origin and yaw.
    internal static class UnionSquareArt
    {
        static readonly Color32 Granite=C(0xbab3a5), LightStone=C(0xd3cbbd),
            ShadeStone=C(0x958f84), Joint=C(0x817a6d),
            Bronze=C(0x548375), BronzeLight=C(0x72988a), BronzeDark=C(0x365c52),
            Gilt=C(0xbca16a);
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);

        static void Slab(Geo g,float y,float w,float h,Color32 c)
            =>g.Box(0,y+h*.5f,0,w,h,w,c);

        // A tapered tube oriented between two points.
        static void Tube(Geo g,Vector3 a,Vector3 b,float ra,float rb,Color32 c,int sides=7)
        {
            var axis=(b-a).normalized;
            if(axis.sqrMagnitude<.5f)return;
            var u=Vector3.Cross(axis,Abs(axis.y)>.92f?Vector3.right:Vector3.up).normalized;
            var v=Vector3.Cross(axis,u);
            for(int i=0;i<sides;i++){
                float t=2*PI*i/sides, q=2*PI*(i+1)/sides;
                var d=u*Cos(t)+v*Sin(t);
                var e=u*Cos(q)+v*Sin(q);
                g.Quad(a+d*ra,a+e*ra,b+e*rb,b+d*rb,c);
            }
        }

        static void Oval(Geo g,Vector3 center,Vector3 size,Color32 c,int sides=10,int rings=6)
        {
            for(int j=0;j<rings;j++){
                float a=-PI*.5f+PI*j/rings,b=-PI*.5f+PI*(j+1)/rings;
                Vector3 Point(float t,float p)=>center+V(size.x*Cos(t)*Cos(p),size.y*Sin(t),size.z*Cos(t)*Sin(p));
                for(int i=0;i<sides;i++){
                    float t=2*PI*i/sides,q=2*PI*(i+1)/sides;
                    g.Quad(Point(a,t),Point(b,t),Point(b,q),Point(a,q),c);
                }
            }
        }

        static void Ring(Geo g,Vector3 c,Vector3 u,Vector3 v,float r,float width,Color32 color,int n)
        {
            for(int i=0;i<n;i++){
                float a=2*PI*i/n,b=2*PI*(i+1)/n;
                Tube(g,c+r*(u*Cos(a)+v*Sin(a)),c+r*(u*Cos(b)+v*Sin(b)),width,width,color,5);
            }
        }

        internal static void Monument(Geo g,bool close)
        {
            // Granite steps, dressed pedestal and mouldings.
            Slab(g,0,6.6f,.23f,ShadeStone);
            Slab(g,.23f,6.05f,.22f,LightStone);
            Slab(g,.45f,5.5f,.22f,Granite);
            Slab(g,.67f,4.8f,.31f,LightStone);
            Slab(g,.98f,4.28f,.28f,ShadeStone);
            Slab(g,1.26f,3.88f,3.23f,Granite);
            Slab(g,4.49f,4.15f,.18f,ShadeStone);
            Slab(g,4.67f,4.54f,.25f,LightStone);
            Slab(g,4.92f,4.72f,.19f,Granite);
            Slab(g,5.11f,3.42f,.28f,LightStone);
            if(close){
                for(int side=0;side<4;side++){
                    float a=side*PI*.5f;
                    var outward=V(Sin(a),0,Cos(a));
                    var along=V(Cos(a),0,-Sin(a));
                    var p=outward*1.952f+V(0,2.85f,0);
                    g.Box(p,V(2.62f,2.29f,.038f),ShadeStone,side*90);
                    g.Box(p+outward*.026f,V(2.39f,2.06f,.026f),Granite,side*90);
                    // Shallow engraved inscription lines on each face.
                    for(int j=0;j<7;j++)
                        g.Box(p+outward*.044f+V(0,.72f-j*.235f,0),
                            V(j==0?1.65f:1.77f-(j%3)*.14f,.025f,.015f),Joint,side*90);
                    for(int j=-1;j<=1;j+=2){
                        var corner=outward*1.97f+along*(j*1.66f);
                        g.Box(corner+V(0,2.88f,0),V(.18f,3.1f,.12f),LightStone,side*90);
                    }
                }
            }
            g.Cylinder(V(0,5.39f,0),1.62f,.29f,ShadeStone,20);
            g.Cylinder(V(0,5.68f,0),1.51f,.24f,LightStone,20);
            g.Cylinder(V(0,5.92f,0),1.42f,.42f,Granite,20,1.19f);
            g.Cylinder(V(0,6.34f,0),1.22f,.17f,LightStone,20);
            // A gently tapered, fluted shaft.
            int n=close?80:32;
            for(int i=0;i<n;i++){
                float a=2*PI*i/n,b=2*PI*(i+1)/n;
                float ra=close?1.15f-.047f*(.5f+.5f*Cos(20*a)):1.13f;
                float rb=close?1.15f-.047f*(.5f+.5f*Cos(20*b)):1.13f;
                var da=V(Cos(a),0,Sin(a));var db=V(Cos(b),0,Sin(b));
                g.Quad(da*ra+V(0,6.51f,0),da*(ra*.78f)+V(0,25.25f,0),
                    db*(rb*.78f)+V(0,25.25f,0),db*rb+V(0,6.51f,0),Granite);
            }
            g.Cylinder(V(0,25.25f,0),.98f,.24f,LightStone,20);
            g.Cylinder(V(0,25.49f,0),1.02f,.83f,Granite,20,1.48f);
            if(close)for(int i=0;i<12;i++){
                float a=2*PI*i/12;
                var p=V(Cos(a),0,Sin(a));
                Tube(g,p*.98f+V(0,25.58f,0),p*1.45f+V(0,26.22f,0),.10f,.15f,LightStone);
            }
            Slab(g,26.32f,3.15f,.26f,LightStone);
            Slab(g,26.58f,3.42f,.19f,ShadeStone);
            Slab(g,26.77f,2.48f,.28f,Granite);
            g.Cylinder(V(0,27.05f,0),1.11f,.26f,BronzeDark,16,.88f);
            Figure(g,27.31f,close);
        }

        static void Figure(Geo g,float y,bool close)
        {
            Vector3 P(float x,float h,float z)=>V(x,y+h,z);
            // Draped bronze figure with radial folds and an asymmetric hem.
            int n=close?24:12;
            for(int i=0;i<n;i++){
                float a=2*PI*i/n,b=2*PI*(i+1)/n;
                Vector3 R(float t,float h,float r,float d,float shift){
                    float fold=1+.09f*Cos(12*t);
                    return P(shift+Cos(t)*r*fold,h,Sin(t)*d*fold);
                }
                var a0=R(a,.11f+.05f*Sin(a),.51f,.37f,0);
                var b0=R(b,.11f+.05f*Sin(b),.51f,.37f,0);
                var a1=R(a,1.64f,.35f,.24f,.08f);
                var b1=R(b,1.64f,.35f,.24f,.08f);
                g.Quad(a0,a1,b1,b0,Bronze);
                g.Quad(a1,R(a,2.32f,.47f,.26f,0),R(b,2.32f,.47f,.26f,0),b1,BronzeLight);
            }
            Oval(g,P(-.23f,.12f,.12f),V(.17f,.13f,.31f),BronzeDark);
            Oval(g,P(.23f,.13f,.02f),V(.16f,.13f,.28f),BronzeDark);
            Tube(g,P(0,2.27f,0),P(0,2.56f,0),.19f,.15f,Bronze);
            Oval(g,P(0,2.77f,.015f),V(.235f,.31f,.23f),BronzeLight,12,8);
            Oval(g,P(0,2.87f,-.105f),V(.25f,.25f,.21f),BronzeDark);
            Oval(g,P(0,2.85f,-.27f),V(.14f,.17f,.15f),Bronze);
            if(close){
                Ring(g,P(0,2.96f,0),Vector3.right,Vector3.forward,.20f,.035f,Gilt,12);
                Oval(g,P(0,2.75f,.23f),V(.065f,.10f,.09f),BronzeLight,7,4);
            }
            Tube(g,P(-.38f,2.25f,0),P(-.69f,1.92f,.08f),.16f,.13f,Bronze);
            Tube(g,P(-.69f,1.92f,.08f),P(-.91f,2.24f,.23f),.13f,.085f,BronzeLight);
            Oval(g,P(-.91f,2.24f,.23f),V(.11f,.14f,.10f),BronzeLight);
            Tube(g,P(.39f,2.24f,0),P(.70f,2.58f,.03f),.16f,.12f,Bronze);
            Tube(g,P(.70f,2.58f,.03f),P(.91f,2.97f,.10f),.12f,.085f,BronzeLight);
            Oval(g,P(.91f,2.97f,.10f),V(.10f,.13f,.10f),BronzeLight);
            // Laurel wreath and the slender ceremonial emblem.
            Ring(g,P(-1.02f,2.57f,.22f),Vector3.right,Vector3.up,.27f,.045f,Gilt,12);
            Tube(g,P(.93f,1.55f,.12f),P(.93f,3.48f,.12f),.038f,.038f,Gilt,6);
            for(int k=-1;k<=1;k++)
                Tube(g,P(.93f,3.39f,.12f),P(.93f+k*.14f,3.65f-Abs(k)*.05f,.12f),.043f,.012f,Gilt,5);
            // Swept wings, built from a central web and layered feathers.
            for(int s=-1;s<=1;s+=2){
                var root=P(s*.24f,2.09f,-.18f);
                var shoulder=P(s*.63f,2.80f,-.30f);
                var tip=P(s*1.30f,3.17f,-.42f);
                Tube(g,root,shoulder,.15f,.13f,Bronze);
                Tube(g,shoulder,tip,.13f,.055f,BronzeLight);
                g.Tri(root,shoulder,tip,Bronze);
                int count=close?9:5;
                for(int i=0;i<count;i++){
                    float t=i/(float)(count-1);
                    var a=Vector3.Lerp(root,shoulder,t);
                    var b=P(s*(.46f+.87f*t),1.65f+1.46f*t,-.40f-.08f*t);
                    var mid=Vector3.Lerp(a,b,.52f)+V(s*.10f,0,-.08f);
                    Tube(g,a,mid,.087f,.07f,BronzeLight,5);
                    Tube(g,mid,b,.07f,.015f,Bronze,5);
                }
            }
        }

        static uint Mix(uint x)
        {
            x^=x>>16;x*=0x7feb352du;x^=x>>15;x*=0x846ca68bu;return x^(x>>16);
        }
        static float Noise(uint x)=>(Mix(x)&65535)/65535f;

        internal static void Palm(Geo g,int seed,bool close)
        {
            uint k=unchecked((uint)seed);
            float h=10.8f+Noise(k+1)*2.8f;
            var bend=V((Noise(k+2)-.5f)*.78f,0,(Noise(k+3)-.5f)*.78f);
            var bark=C(0x826449);var scar=C(0xa18460);var dark=C(0x65513d);
            int rings=close?16:8;
            Vector3 Trunk(float t)=>V(0,h*t,0)+bend*t*t;
            float Radius(float t)=>.43f+.17f*Pow(1-t,3)+.13f*Pow(t,9);
            for(int i=0;i<rings;i++){
                float t=i/(float)rings,u=(i+1)/(float)rings;
                Tube(g,Trunk(t),Trunk(u),Radius(t),Radius(u),i%3==0?dark:bark,close?10:7);
            }
            if(close)for(int row=0;row<17;row++){
                float t=(row+.5f)/17;
                var c=Trunk(t);float r=Radius(t)+.014f;
                for(int j=0;j<8;j++){
                    float a=2*PI*(j+(row%2)*.5f)/8;
                    var outwards=V(Cos(a),0,Sin(a));
                    var side=V(-Sin(a),0,Cos(a));
                    var p=c+outwards*r;
                    var top=p+V(0,.18f,0);var bottom=p-V(0,.18f,0);
                    var left=p-side*.16f;var right=p+side*.16f;
                    var ridge=p+outwards*.045f;
                    g.Tri(top,left,ridge,scar);g.Tri(left,bottom,ridge,bark);
                    g.Tri(bottom,right,ridge,dark);g.Tri(right,top,ridge,scar);
                }
            }
            var crown=Trunk(1);
            Oval(g,crown,V(.62f,.79f,.62f),C(0x617440),8,5);
            int fronds=close?24:15;
            for(int i=0;i<fronds;i++){
                uint s=k+(uint)i*719u;
                float a=i*2.3999632f+Noise(s+7)*.17f;
                var dir=V(Cos(a),0,Sin(a));var side=V(-Sin(a),0,Cos(a));
                float layer=i/(float)fronds;
                float len=Lerp(4.9f,2.4f,layer)+Noise(s+8)*.62f;
                float rise=Lerp(.9f,3.1f,layer);
                float fall=Lerp(2.25f,.62f,layer);
                Color32 leaf=i%3==0?C(0x668542):i%3==1?C(0x78954c):C(0x58783c);
                Color32 vein=C(0x879653);
                Vector3 Curve(float t)=>crown+dir*(len*t)+V(0,rise*Sin(t*PI*.72f)-fall*t*t,0);
                // A continuous folded leaf under the individual leaflets keeps
                // the canopy solid when the pinnae become smaller than a pixel.
                int seg=close?7:4;
                for(int j=0;j<seg;j++){
                    float t=j/(float)seg,u=(j+1)/(float)seg;
                    var a0=Curve(t);var b0=Curve(u);
                    Vector3 Edge(float q)=>side*((.08f+.58f*Sin(q*PI))*(1-.29f*layer));
                    var droop=V(0,-.17f,0);
                    g.Quad(a0,a0+Edge(t)+droop,b0+Edge(u)+droop,b0,leaf);
                    g.Quad(a0,b0,b0-Edge(u)+droop,a0-Edge(t)+droop,leaf);
                    if(close)Tube(g,a0,b0,.05f*(1-t)+.009f,.05f*(1-u)+.009f,vein,3);
                }
                int pairs=close?11:5;
                for(int j=0;j<pairs;j++){
                    float t=.15f+.80f*j/(pairs-1);
                    var root=Curve(t);
                    float reach=(.24f+.72f*Sin(PI*t))*Lerp(1,.69f,layer);
                    for(int sign=-1;sign<=1;sign+=2){
                        var end=root+side*(sign*reach)+dir*(reach*.48f)+V(0,-reach*(.20f+.22f*t),0);
                        var mid=Vector3.Lerp(root,end,.49f)+V(0,.09f,0);
                        float width=close?.109f:.17f;
                        var l=mid-dir*width;var r=mid+dir*width;var ridge=mid+V(0,.048f,0);
                        if(sign<0)(l,r)=(r,l);
                        g.Tri(root,l,ridge,leaf);g.Tri(l,end,ridge,leaf);
                        g.Tri(root,ridge,r,leaf);g.Tri(ridge,end,r,leaf);
                    }
                }
            }
        }
        internal static void UnionRoofPlant(Geo g, Vector3 seat, Vector3 x, Vector3 z,
            float room, int lod, uint seed)
        {
            // The caller supplies a clear roof circle. Keep every corner inside it.
            if(lod>1 || room<=3)return;
            var up=Vector3.up;
            float yaw=Atan2(-x.z,x.x)*Rad2Deg;
            float r=Min(room,22);
            var pad=C(0x77736b);
            var wall=C(0xb5aa96);
            var cap=C(0xd1c7b6);
            var metal=C(0x8a918b);
            var recess=C(0x59615e);
            var glass=C(0x638391);
            void Box(Vector3 p,float w,float h,float d,Color32 c)
                =>g.Box(p,new Vector3(w,h,d),c,yaw);
            // Offset the plant from the center, leaving a clear maintenance strip.
            float sign=(seed&1)==0?1:-1;
            var p=seat+x*(sign*r*.16f)+z*(r*.13f);
            float w=r*.91f,d=r*.48f,h=Min(3.1f,1.12f+r*.16f);
            Box(p+up*.035f,w+.38f,.07f,d+.38f,pad);
            Box(p+up*(.07f+h*.5f),w,h,d,wall);
            Box(p+up*(h+.10f),w+.22f,.18f,d+.22f,cap);
            if(r>8)
            {
                var step=p+x*(sign*w*.21f)+up*(h+.19f);
                Box(step+up*.36f,w*.48f,.72f,d*.77f,wall);
                Box(step+up*.76f,w*.51f,.12f,d*.81f,cap);
            }
            // Recessed louver panels on the exposed service-room wall.
            if(lod==0){
                var face=p-z*(d*.5f+.012f)+up*(h*.53f);
                Box(face,w*.73f,h*.53f,.035f,recess);
                for(int j=-1;j<=1;j++)
                    Box(face-z*.026f+up*(j*h*.145f),w*.72f,.035f,.055f,metal);
            }
            if((seed>>3)%3==0){
                // A low glazed roof light on the opposite side of the plant.
                var q=seat-x*(sign*r*.35f)-z*(r*.35f);
                float sw=r*.54f,sd=r*.25f;
                Box(q+up*.15f,sw,.30f,sd,recess);
                Box(q+up*.32f,sw+.08f,.12f,sd+.08f,cap);
                Box(q+up*.39f,sw-.14f,.045f,sd-.12f,glass);
                if(lod==0)for(int j=-1;j<=1;j++)
                    Box(q+x*(j*sw*.23f)+up*.425f,.035f,.035f,sd-.1f,metal);
                return;
            }
            // Two low condenser cabinets and their circular fan housings.
            int count=r>7?2:1;
            for(int j=0;j<count;j++){
                float offset=count==1?0:(j-.5f)*r*.39f;
                var q=seat+x*offset-z*(r*.45f);
                float cw=r*(count==1?.38f:.32f),cd=r*.23f;
                Box(q+up*.06f,cw+.14f,.12f,cd+.14f,pad);
                Box(q+up*.43f,cw,.62f,cd,metal);
                Box(q+up*.75f,cw+.06f,.08f,cd+.06f,cap);
                float radius=Min(cw,cd)*.34f;
                g.Cylinder(q+up*.79f,radius,.11f,recess,8);
                if(lod==0){
                    g.Cylinder(q+up*.90f,radius*.24f,.065f,metal,6);
                    for(int k=-1;k<=1;k++)
                        Box(q+up*.911f+z*(k*radius*.43f),radius*1.55f,.025f,.035f,metal);
                }
            }
        }
    }
}
