using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    internal readonly partial struct SiteMachine
    {
        // All vehicle coordinates are in metres. +Z is the direction of travel.
        static Vector3 FleetPitch(Vector3 p,float degrees){
            float a=degrees*Deg2Rad,c=Cos(a),s=Sin(a);
            return V(p.x,p.y*c-p.z*s,p.y*s+p.z*c);
        }

        static void FleetTyre(Geo g,float x,float y,float z,float radius,float width,float roll){
            float sign=x<0?-1:1;
            var center=V(x,y,z);
            var left=center-Vector3.right*width*.5f;
            var right=center+Vector3.right*width*.5f;
            int n=g.low?8:16;
            Tube(g,left,right,radius,radius,Tire,n);
            var hub=center+Vector3.right*(sign*(width*.5f+.007f));
            Tube(g,hub,hub+Vector3.right*(sign*.041f),radius*.59f,radius*.55f,Rim,n);
            if(g.low)return;
            Tube(g,hub+Vector3.right*(sign*.043f),hub+Vector3.right*(sign*.065f),
                radius*.25f,radius*.23f,Shade,8);
            for(int j=0;j<8;j++){
                float a=2*PI*j/8+roll;
                var bolt=hub+V(sign*.046f,radius*.41f*Cos(a),radius*.41f*Sin(a));
                g.Box(bolt,V(.03f,.042f,.042f),Chrome);
            }
            // Raised chevron lugs rotate with the wheel.
            for(int j=0;j<14;j++){
                float a=2*PI*j/14+roll;
                var mid=center+V(0,(radius+.015f)*Cos(a),(radius+.015f)*Sin(a));
                var skew=V(0,-Sin(a),Cos(a))*.087f;
                g.Beam(mid-Vector3.right*width*.46f-skew,mid,.075f,Tread);
                g.Beam(mid,mid+Vector3.right*width*.46f-skew,.075f,Tread);
            }
        }

        static void FleetCab(Geo g,Vector3 p,float w,float d,float h,float time){
            // Raked front glass, opaque lower door and overhanging roof.
            float baseY=p.y, z=p.z;
            g.Box(p+V(0,.22f,0),V(w,.44f,d),Yellow);
            float y=baseY+.44f, top=baseY+h;
            var a=V(p.x-w*.5f,y,z-d*.5f); var b=V(p.x+w*.5f,y,z-d*.5f);
            var c=V(p.x+w*.5f,y,z+d*.5f); var e=V(p.x-w*.5f,y,z+d*.5f);
            var A=V(p.x-w*.47f,top,z-d*.46f);var B=V(p.x+w*.47f,top,z-d*.46f);
            var Cc=V(p.x+w*.47f,top,z+d*.32f);var E=V(p.x-w*.47f,top,z+d*.32f);
            g.Quad(b,a,A,B,Pane);g.Quad(c,b,B,Cc,Pane);
            g.Quad(e,c,Cc,E,Glass);g.Quad(a,e,E,A,Pane);
            g.Box(V(p.x,top+.055f,z-d*.06f),V(w+.14f,.13f,d*.92f),Yellow);
            if(g.low)return;
            g.Beam(a,A,.064f,Yellow);g.Beam(b,B,.064f,Yellow);
            g.Beam(c,Cc,.075f,Yellow);g.Beam(e,E,.075f,Yellow);
            g.Beam(c,e,.06f,Shade);
            g.Beam(V(p.x-.25f*w,y+.02f,z+d*.5f),V(p.x+.02f*w,y+(top-y)*.47f,z+d*.42f),.027f,Seal);
            for(int side=-1;side<=1;side+=2){
                float x=p.x+side*w*.5f;
                g.Box(V(x,y-.11f,z-d*.18f),V(.046f,.054f,.22f),Seal);
                g.Beam(V(x,top-.23f,z+d*.29f),V(x+side*.20f,top-.22f,z+d*.39f),.035f,Seal);
                g.Box(V(x+side*.20f,top-.32f,z+d*.39f),V(.075f,.23f,.13f),Seal);
                g.Box(V(p.x+side*w*.31f,top+.035f,z+d*.39f),V(.19f,.09f,.13f),White);
            }
            SiteBeacon(g,V(p.x+w*.32f,top+.13f,z-d*.31f),time);
        }

        static void FleetGrille(Geo g,Vector3 p,float w,float h){
            g.Box(p,V(w,h,.07f),Seal);
            if(g.low)return;
            for(int j=1;j<=5;j++)
                g.Box(p+V(0,-h*.5f+h*j/6,-.042f),V(w*.91f,.026f,.034f),Tread);
        }

        internal static void Bulldozer(Geo g,float time,float push,float travel){
            // Compact tracked tractor with a curved, hinged blade.
            float lift=Lerp(.34f,-.08f,push);
            for(int s=-1;s<=1;s+=2){
                float x=s*1.04f;
                int steps=g.low?4:8,count=2*(steps+1);
                for(int j=0;j<count;j++){
                    int k=(j+1)%count;
                    var a=ChainPoint(x-.32f,j,steps,.50f,1.30f)+Vector3.up*.16f;
                    var b=ChainPoint(x-.32f,k,steps,.50f,1.30f)+Vector3.up*.16f;
                    var c=ChainPoint(x+.32f,k,steps,.50f,1.30f)+Vector3.up*.16f;
                    var d=ChainPoint(x+.32f,j,steps,.50f,1.30f)+Vector3.up*.16f;
                    g.Quad(a,b,c,d,Tire);
                    for(int side=-1;side<=1;side+=2){
                        float xx=x+side*.32f;
                        var p=ChainPoint(xx,j,steps,.50f,1.30f)+Vector3.up*.16f;
                        var q=ChainPoint(xx,k,steps,.50f,1.30f)+Vector3.up*.16f;
                        var r=ChainPoint(xx,k,steps,.36f,1.30f)+Vector3.up*.16f;
                        var u=ChainPoint(xx,j,steps,.36f,1.30f)+Vector3.up*.16f;
                        if(side>0)g.Quad(p,q,r,u,Tread);else g.Quad(q,p,u,r,Tread);
                    }
                }
                g.Box(x,.51f,0,.55f,.46f,2.62f,Seal);
                if(!g.low){
                    for(int j=0;j<5;j++){
                        float z=Lerp(-1.30f,1.30f,j/4f),r=j==0||j==4?.35f:.25f;
                        Tube(g,V(x-.29f,.50f,z),V(x+.29f,.50f,z),r,r,Rim,10);
                        Tube(g,V(x+s*.30f,.50f,z),V(x+s*.34f,.50f,z),r*.40f,r*.40f,Shade,8);
                    }
                    for(int j=0;j<12;j++){
                        float z=Lerp(-1.32f,1.32f,(j+Repeat(travel/.22f,1))/12);
                        g.Box(x,1.01f,z,.68f,.09f,.16f,Tread);
                        g.Box(x,1.065f,z,.67f,.04f,.063f,Rim);
                    }
                }
            }
            g.Box(0,.87f,-.05f,1.89f,.42f,2.92f,Yellow);
            g.Box(0,1.24f,.84f,1.73f,.68f,1.20f,Yellow);
            g.Box(0,1.61f,.83f,1.65f,.10f,1.13f,Trim);
            g.Box(0,1.13f,-1.29f,1.89f,.42f,.40f,Shade);
            FleetCab(g,V(0,1.08f,-.54f),1.52f,1.42f,1.65f,time);
            FleetGrille(g,V(0,1.30f,1.47f),1.41f,.48f);
            if(!g.low){
                Tube(g,V(.64f,1.61f,.87f),V(.64f,2.31f,.87f),.073f,.061f,Seal,8);
                g.Box(.64f,2.32f,.87f,.19f,.06f,.16f,Tread);
            }
            for(int side=-1;side<=1;side+=2){
                var root=V(side*1.06f,.64f,-.35f);
                var tip=V(side*1.11f,.55f+lift,2.03f);
                g.Beam(root,tip,.21f,Shade);
                Ram(g,V(side*.76f,1.17f,.69f),tip);
            }
            // Continuous rolled blade sheet with replaceable cutting edge.
            for(int j=0;j<4;j++){
                float y0=.14f+j*.20f+lift,y1=y0+.20f;
                float z0=2.35f-.34f*Sin(PI*j/4f);
                float z1=2.35f-.34f*Sin(PI*(j+1)/4f);
                g.Quad(V(-1.54f,y0,z0),V(1.54f,y0,z0),V(1.54f,y1,z1),V(-1.54f,y1,z1),Yellow);
                g.Quad(V(1.54f,y0,z0-.09f),V(-1.54f,y0,z0-.09f),V(-1.54f,y1,z1-.09f),V(1.54f,y1,z1-.09f),Shade);
            }
            g.Box(0,.16f+lift,2.36f,3.17f,.13f,.14f,Rim);
            for(int side=-1;side<=1;side+=2)
                g.Box(side*1.54f,.53f+lift,2.19f,.12f,.82f,.42f,Yellow);
        }

        internal static void WheelLoader(Geo g,float time,float roll,float phase){
            // Scoop at the forward stop, curl back under load and tip on return.
            float load=SmoothStep(0,1,InverseLerp(.26f,-.18f,Cos(phase)));
            float pour=SmoothStep(0,1,InverseLerp(.78f,1,-Sin(phase)));
            float rise=SmoothStep(0,1,InverseLerp(.89f,-.6f,Sin(phase)));
            float tilt=Lerp(9,-18,load)+52*pour;
            for(int s=-1;s<=1;s+=2){
                FleetTyre(g,s*1.03f,.69f,-1.38f,.67f,.47f,roll);
                FleetTyre(g,s*1.03f,.69f,.94f,.67f,.47f,roll);
            }
            g.Box(0,.72f,-.40f,1.70f,.40f,3.45f,Seal);
            g.Box(0,1.10f,-1.40f,1.76f,.66f,1.73f,Yellow);
            g.Box(0,1.48f,-1.49f,1.61f,.12f,1.38f,Trim);
            FleetGrille(g,V(0,1.13f,-2.31f),1.50f,.49f);
            FleetCab(g,V(0,1.34f,-.47f),1.34f,1.33f,1.65f,time);
            if(!g.low){
                Tube(g,V(.69f,1.50f,-1.55f),V(.69f,2.11f,-1.55f),.068f,.05f,Seal,8);
                for(int s=-1;s<=1;s+=2)g.Box(s*.90f,1.15f,-.49f,.27f,.11f,.55f,Rim);
            }
            var pivot=V(0,.91f,.54f);
            var end=V(0,.65f+1.56f*rise,2.13f-.37f*rise);
            for(int s=-1;s<=1;s+=2){
                var off=Vector3.right*(s*.48f);
                g.Beam(pivot+off,end+off,.22f,Yellow);
                Ram(g,V(s*.47f,.75f,.64f),Vector3.Lerp(pivot,end,.73f)+off);
                if(!g.low)Tube(g,end+off-Vector3.right*.09f,end+off+Vector3.right*.09f,.14f,.14f,Rim,8);
            }
            Vector3 Bucket(float x,float y,float z)=>end+FleetPitch(V(x,y,z),tilt);
            var a=Bucket(-1.32f,-.39f,.87f);var b=Bucket(1.32f,-.39f,.87f);
            var c=Bucket(1.32f,-.43f,-.12f);var d=Bucket(-1.32f,-.43f,-.12f);
            var e=Bucket(-1.32f,.47f,-.29f);var f=Bucket(1.32f,.47f,-.29f);
            g.Quad(a,b,c,d,Tread);g.Quad(d,c,f,e,Yellow);
            g.Quad(d,c,b,a,Seal);g.Quad(e,f,c,d,Shade);
            g.Quad(a,d,e,Bucket(-1.32f,.12f,.45f),Shade);
            g.Quad(c,b,Bucket(1.32f,.12f,.45f),f,Shade);
            g.Beam(a,b,.15f,Rim);g.Beam(e,f,.15f,Yellow);
            float contents=load*(1-pour);
            if(contents>.01f)g.Blob(Bucket(0,-.27f+.25f*contents,.21f),V(1.17f,.31f*contents,.46f),C(0x90603c),218);
            if(pour>.05f&&!g.low){
                var lip=(a+b)*.5f;
                for(int j=0;j<17;j++){
                    float t=Repeat(time*1.89f+j*.618f,1);
                    g.Box(lip+V(.82f*Sin(j*5.3f),-t*t*lip.y,t*.63f),Vector3.one*(.12f*pour),C(0x86593a));
                }
                SiteDust(g,V(0,.12f,lip.z+.56f),time,pour);
            }
            if(!g.low)for(int j=-3;j<=3;j++)
                g.Beam(Bucket(j*.34f,-.39f,.77f),Bucket(j*.34f,-.42f,1.00f),.10f,Rim);
        }

        internal static void Forklift(Geo g,float time,float roll){
            float lift=.20f+1.25f*(.5f-.5f*Cos(time*.84f));
            for(int s=-1;s<=1;s+=2){
                FleetTyre(g,s*.55f,.35f,.65f,.33f,.21f,roll);
                FleetTyre(g,s*.49f,.25f,-.91f,.23f,.16f,roll);
            }
            g.Box(0,.51f,-.27f,1.18f,.38f,2.08f,Yellow);
            g.Box(0,.78f,-.85f,1.19f,.58f,.67f,Shade);
            g.Box(0,1.02f,-.44f,1.06f,.18f,.94f,Yellow);
            g.Box(0,1.17f,-.47f,.55f,.18f,.55f,Seal);
            g.Box(0,1.40f,-.72f,.55f,.53f,.15f,Seal);
            for(int s=-1;s<=1;s+=2){
                g.Beam(V(s*.52f,.83f,-.89f),V(s*.52f,2.15f,-.75f),.085f,Yellow);
                g.Beam(V(s*.52f,.77f,.34f),V(s*.52f,2.15f,.29f),.079f,Yellow);
            }
            g.Box(0,2.19f,-.22f,1.26f,.12f,1.29f,Yellow);
            for(int s=-1;s<=1;s+=2){
                g.Box(s*.48f,1.30f,.75f,.13f,2.11f,.17f,Seal);
                if(!g.low)g.Box(s*.37f,1.30f,.79f,.055f,1.91f,.10f,Rim);
                g.Box(s*.37f,.39f+lift,1.06f,.12f,.62f,.11f,Steel);
                g.Box(s*.37f,.11f+lift,1.50f,.14f,.10f,.99f,Steel);
            }
            g.Box(0,.40f+lift,1.00f,1.11f,.17f,.12f,Seal);
            if(!g.low){
                // The open cab exposes the operator, steering column and controls.
                g.Box(0,1.47f,-.48f,.41f,.42f,.26f,CrewVest);
                g.Box(0,1.46f,-.48f,.425f,.055f,.28f,CrewTape);
                g.Cylinder(V(0,1.69f,-.44f),.114f,.203f,CrewSkin,8);
                g.Cylinder(V(0,1.87f,-.43f),.158f,.035f,CrewHat,10);
                g.Cylinder(V(0,1.90f,-.43f),.125f,.11f,CrewHat,10,.075f);
                g.Beam(V(0,.81f,.26f),V(0,1.44f,.06f),.064f,CrewDark);
                g.Cylinder(V(0,1.41f,.06f),.18f,.045f,CrewDark,10);
                for(int s=-1;s<=1;s+=2){
                    var elbow=V(s*.23f,1.35f,-.28f);
                    g.Beam(V(s*.19f,1.61f,-.48f),elbow,.109f,CrewShirt);
                    g.Beam(elbow,V(s*.13f,1.45f,.01f),.084f,CrewBoot);
                    g.Box(s*.13f,1.24f,-.22f,.16f,.16f,.53f,CrewPants);
                    g.Beam(V(s*.13f,1.24f,.01f),V(s*.13f,.78f,.15f),.143f,CrewPants);
                }
                SiteBeacon(g,V(.35f,2.25f,-.57f),time);
            }
            // Timber pallet and strapped supplies move with the carriage.
            float y=.18f+lift;
            for(int s=-1;s<=1;s+=2)g.Box(s*.48f,y,1.56f,.15f,.13f,1.04f,Shade);
            g.Box(0,y+.11f,1.56f,1.32f,.10f,1.05f,DeckColor);
            g.Box(0,y+.48f,1.56f,1.25f,.65f,.98f,White);
            if(!g.low)for(int s=-1;s<=1;s+=2)
                g.Box(s*.39f,y+.48f,1.56f,.066f,.68f,1.01f,Shade);
        }

        static readonly Color32 DeckColor=C(0xb6864c);

        static Vector3 DrumPoint(Vector3 a,Vector3 b,Vector3 u,Vector3 v,float t,float r,float ang){
            return Vector3.Lerp(a,b,t)+(u*Cos(ang)+v*Sin(ang))*r;
        }

        internal static void Mixer(Geo g,float time,float chute,float travel,Vector3 outlet){
            for(int s=-1;s<=1;s+=2){
                FleetTyre(g,s*1.0f,.49f,2.39f,.48f,.32f,travel/.48f);
                FleetTyre(g,s*1.0f,.49f,-1.64f,.48f,.34f,travel/.48f);
                FleetTyre(g,s*1.0f,.49f,-2.75f,.48f,.34f,travel/.48f);
            }
            g.Box(0,.77f,-.15f,1.74f,.35f,6.77f,Seal);
            g.Box(0,1.01f,2.23f,2.17f,.36f,1.83f,Yellow);
            FleetCab(g,V(0,1.14f,2.26f),2.09f,1.73f,1.55f,time);
            FleetGrille(g,V(0,1.10f,3.15f),1.50f,.34f);
            g.Box(0,.83f,3.20f,2.23f,.19f,.17f,Rim);
            g.Box(0,1.10f,-.82f,1.62f,.31f,4.46f,Shade);
            g.Box(0,1.39f,.82f,1.48f,.43f,.56f,Yellow);
            // Drum narrows at the discharge end, rotating its raised helical ribs.
            var a=V(0,2.11f,1.00f);var b=V(0,1.59f,-2.87f);
            var axis=(b-a).normalized;var u=Vector3.right;var v=Vector3.Cross(axis,u).normalized;
            int sides=g.low?8:18;
            float Radius(float t){
                if(t<.19f)return Lerp(.34f,1.02f,t/.19f);
                if(t<.65f)return Lerp(1.02f,.93f,(t-.19f)/.46f);
                return Lerp(.93f,.27f,(t-.65f)/.35f);
            }
            for(int band=0;band<6;band++){
                float t0=band/6f,t1=(band+1)/6f;
                for(int j=0;j<sides;j++){
                    float x=2*PI*j/sides,xx=2*PI*(j+1)/sides;
                    var p=DrumPoint(a,b,u,v,t0,Radius(t0),x);
                    var q=DrumPoint(a,b,u,v,t0,Radius(t0),xx);
                    var r=DrumPoint(a,b,u,v,t1,Radius(t1),xx);
                    var s=DrumPoint(a,b,u,v,t1,Radius(t1),x);
                    g.Quad(p,q,r,s,band==1||band==3?White:Yellow);
                }
            }
            if(!g.low){
                for(int helix=0;helix<2;helix++){
                    for(int j=0;j<22;j++){
                        float t0=.12f+.77f*j/22,t1=.12f+.77f*(j+1)/22;
                        float x=2*PI*(helix*.5f+t0*1.33f)+time*1.10f;
                        float xx=2*PI*(helix*.5f+t1*1.33f)+time*1.10f;
                        var p=DrumPoint(a,b,u,v,t0,Radius(t0)+.021f,x);
                        var q=DrumPoint(a,b,u,v,t1,Radius(t1)+.021f,xx);
                        g.Beam(p,q,.065f,Trim);
                    }
                }
                for(int s=-1;s<=1;s+=2){
                    g.Beam(V(s*.70f,1.03f,-2.53f),V(s*.62f,1.84f,-2.65f),.12f,Yellow);
                    g.Box(s*.85f,.88f,-3.33f,.26f,.18f,.12f,Red);
                    g.Beam(V(s*.60f,1.02f,-3.10f),V(s*.60f,2.05f,-3.10f),.055f,Rim);
                }
                for(int j=0;j<4;j++)g.Box(0,1.12f+j*.25f,-3.10f,1.21f,.06f,.07f,Rim);
            }
            g.Box(0,1.56f,-2.98f,.69f,.36f,.49f,Shade);
            // A hinged trough extends from the hopper. The swinging lip
            // and the stream use one endpoint, even on a constrained site.
            var pivot=V(0,1.54f,-3.29f);
            var lip=Vector3.Lerp(V(0,2.33f,-3.58f),outlet,chute);
            var side=Vector3.Cross(lip-pivot,Vector3.up).normalized;
            var left=pivot-side*.25f;var right=pivot+side*.25f;
            var front=lip-side*.19f;var back=lip+side*.19f;
            g.Quad(left,right,back,front,Rim);
            var wall=Vector3.up*.17f;
            g.Beam(left+wall*.5f,front+wall*.5f,.127f,Yellow);
            g.Beam(right+wall*.5f,back+wall*.5f,.127f,Yellow);
            if(g.low)return;
            g.Beam(V(0,1.16f,-3.31f),Vector3.Lerp(pivot,lip,.47f),.094f,Steel);
            if(chute>.98f){
                var wet=C(0xa1a39c);
                g.Beam(pivot+wall*.36f,lip+wall*.36f,.195f,wet);
                for(int j=0;j<9;j++){
                    float t=Repeat(time*2.57f+j/9f,1);
                    g.Box(lip+V(.05f*Sin(j*7),-t*t*.41f,-t*.093f),V(.126f,.15f,.132f),wet);
                }
            }
        }
    }
}
