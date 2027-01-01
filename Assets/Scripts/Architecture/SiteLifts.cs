using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    internal readonly partial struct SiteMachine
    {
        const float HookHeight=1.6f;
        static float Ease(float t,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));

        // Resolve each endpoint in polar coordinates about the mast, so
        // rotation and trolley travel agree even across the +/-180 seam.
        internal (float angle,float radius,float drop,bool loaded,Vector3? parked) LiftAt(float time){
            if(!pickup.HasValue||!landing.HasValue){
                float travel=SmoothStep(0,1,.5f-.57f*Cos(time*.42f));
                return (yaw+Lerp(-25,28,travel),reach*Lerp(.37f,.82f,travel),
                    2.05f+3.06f*Pow(Abs(Cos(time*.42f)),5),true,null);
            }
            float t=Repeat(time,18);
            var from=pickup.Value-pivot;var to=landing.Value-pivot;
            float slew=Ease(t,5,8.5f)-Ease(t,12.5f,15);
            float angle=LerpAngle(Atan2(-from.z,from.x)*Rad2Deg,Atan2(-to.z,to.x)*Rad2Deg,slew);
            float radius=Lerp(new Vector2(from.x,from.z).magnitude,new Vector2(to.x,to.z).magnitude,slew);
            float high=1.91f;
            float atTruck=1-Ease(t,1,5)+Ease(t,15,18);
            float atDeck=Ease(t,8.5f,10.5f)-Ease(t,11,12.5f);
            float drop=high+(.18f-from.y-HookHeight-high)*atTruck+(.18f-to.y-HookHeight-high)*atDeck;
            bool loaded=t<10.85f;
            return (angle,radius,drop,loaded,loaded?null:t<16.6f?landing:pickup);
        }

        void Dig(Geo g,Vector3 root,float t){
            float lift=Ease(t,1.36f,3)-Ease(t,7.2f,9);
            float pull=Ease(t,0,1.43f)-Ease(t,1.6f,2.95f);
            float dump=Ease(t,4.75f,5.25f)-Ease(t,5.67f,6.22f);
            var wrist=V(root.x,.57f+2.95f*lift+.1f*pull,3.58f-pull*1.13f);
            // Intersect the two fixed-length arms in the cab's vertical plane.
            const float boom=2.61f,stick=1.95f;
            var delta=wrist-root;
            float distance=delta.magnitude;
            var dir=delta/distance;
            float along=(boom*boom-stick*stick+distance*distance)/(2*distance);
            var elbow=root+dir*along+V(0,dir.z,-dir.y)*Sqrt(Max(0,boom*boom-along*along));
            var knee=Vector3.Lerp(root,elbow,.52f)+V(0,.24f,-.08f);
            Section(g,root,knee,.43f,.50f,.40f,.48f,Yellow);
            Section(g,knee,elbow,.40f,.48f,.32f,.37f,Yellow);
            Section(g,elbow,wrist,.32f,.37f,.23f,.26f,Amber);
            if(!g.low){
                Ram(g,root+V(0,-.11f,.59f),knee+V(0,-.17f,0));
                Ram(g,knee+V(0,.19f,0),elbow+V(0,.20f,.20f));
                Ram(g,elbow+V(0,.15f,.18f),wrist+V(0,.11f,.22f));
                for(int side=-1;side<=1;side+=2){
                    var off=Vector3.right*(side*.23f);
                    Tube(g,root+off-Vector3.right*.043f,root+off+Vector3.right*.043f,.125f,.125f,Shade,10);
                    Tube(g,elbow+off-Vector3.right*.053f,elbow+off+Vector3.right*.053f,.13f,.13f,Seal,10);
                    Tube(g,elbow+off*1.27f-Vector3.right*.029f,elbow+off*1.27f+Vector3.right*.029f,.065f,.065f,Chrome,8);
                    Tube(g,wrist+off*.65f-Vector3.right*.045f,wrist+off*.65f+Vector3.right*.045f,.081f,.081f,Chrome,8);
                }
                // Hydraulic lines follow the outside of each arm through the joint.
                var hose=V(.23f,.11f,0);
                g.Beam(root+hose,knee+hose,.042f,Seal);
                g.Beam(knee+hose,elbow+hose,.042f,Seal);
                g.Beam(elbow+hose,Vector3.Lerp(elbow,wrist,.75f)+hose,.036f,Seal);
            }
            float curl=Ease(t,.46f,1.53f)-Ease(t,6.4f,8.88f);
            float tilt=(-12+48*curl-110*dump)*Deg2Rad;
            float co=Cos(tilt),si=Sin(tilt);
            Vector3 Bucket(float x,float y,float z)=>wrist+V(x,y*co-z*si,y*si+z*co);
            // Three bent plates and a cutting edge form an open bucket.
            var p0=Bucket(0,0,0);
            var p1=Bucket(0,-.36f,.12f);
            var p2=Bucket(0,-.49f,-.13f);
            var p3=Bucket(0,-.43f,-.54f);
            var xw=Vector3.right*.44f;
            g.Quad(p0-xw,p1-xw,p1+xw,p0+xw,Steel);
            g.Quad(p1-xw,p2-xw,p2+xw,p1+xw,Tread);
            g.Quad(p2-xw,p3-xw,p3+xw,p2+xw,Steel);
            // Keep the worn interior visible looking down into the open scoop.
            if(!g.low){
                g.Quad(p0+xw,p1+xw,p1-xw,p0-xw,Tire);
                g.Quad(p1+xw,p2+xw,p2-xw,p1-xw,Seal);
                g.Quad(p2+xw,p3+xw,p3-xw,p2-xw,Tread);
            }
            g.Beam(p3-xw,p3+xw,.10f,Rim);
            for(int side=-1;side<=1;side+=2){
                float x=side*.44f;
                var a=Bucket(x,0,0);var b=Bucket(x,-.36f,.12f);
                var c=Bucket(x,-.49f,-.13f);var d=Bucket(x,-.43f,-.54f);
                if(side>0){g.Tri(a,b,c,Steel);g.Tri(a,c,d,Steel);}
                else{g.Tri(c,b,a,Steel);g.Tri(d,c,a,Steel);}
                if(!g.low){
                    if(side>0)g.Quad(d,c,b,a,Tire);else g.Quad(a,b,c,d,Tire);
                    g.Beam(a,d,.055f,Seal);
                    g.Beam(Bucket(x*.7f,.13f,0),Bucket(x*.7f,-.10f,.13f),.11f,Amber);
                }
            }
            if(!g.low)for(int j=-2;j<=2;j++)
                g.Beam(Bucket(j*.17f,-.43f,-.51f),Bucket(j*.17f,-.48f,-.72f),.092f,Rim);
            if(t>.65f&&t<5.3f){
                float h=.23f*(Ease(t,.65f,1.43f)-Ease(t,4.95f,5.3f));
                if(h>.01f)g.Blob(Bucket(0,-.13f,-.34f),V(.40f,h,.29f),C(0x875532),53);
            }
            if(t<4.95f||t>5.94f)return;
            for(int j=0;j<14;j++){
                float f=(t-4.95f-j*.027f)/.61f;
                if(f<0||f>1)continue;
                var grain=Bucket(.32f*Sin(j*7),-.41f,-.58f)+V(0,-(hauler?1.02f:2.72f)*f*f,.18f*Cos(j));
                g.Box(grain,V(.13f,.14f,.15f),j%2==0?C(0x895637):C(0xb87c4b));
            }
        }
        static void Ram(Geo g,Vector3 a,Vector3 b){
            Tube(g,a,b,.048f,.048f,Chrome,6);
            Tube(g,a,Vector3.Lerp(a,b,.61f),.079f,.079f,Steel,7);
        }
    }
}
