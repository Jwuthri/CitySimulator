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
            float d=delta.magnitude;
            var dir=delta/d;
            float along=(boom*boom-stick*stick+d*d)/(2*d);
            var elbow=root+dir*along+V(0,dir.z,-dir.y)*Sqrt(Max(0,boom*boom-along*along));
            var knee=Vector3.Lerp(root,elbow,.52f)+V(0,.24f,-.08f);
            g.Beam(root,knee,.35f,Yellow);g.Beam(knee,elbow,.31f,Yellow);
            g.Beam(elbow,wrist,.26f,Amber);
            if(!g.low){
                Ram(g,root+V(0,-.11f,.59f),knee);
                Ram(g,knee+V(0,.17f,0),elbow+V(0,.25f,.24f));
                Ram(g,elbow+V(0,.15f,.18f),wrist+V(0,.11f,.22f));
                for(int side=-1;side<=1;side+=2){
                    g.Box(elbow+V(side*.16f,0,0),V(.08f,.19f,.19f),Cable);
                    g.Box(wrist+V(side*.18f,0,0),V(.11f,.15f,.15f),Steel);
                }
            }
            float curl=Ease(t,.46f,1.53f)-Ease(t,6.4f,8.88f);
            var tilt=Quaternion.AngleAxis(-12+48*curl-110*dump,Vector3.right);
            Vector3 Bucket(float x,float y,float z)=>wrist+tilt*V(x,y,z);
            for(int s=-1;s<=1;s+=2){
                float x=.45f*s;
                g.Beam(Bucket(x,0,0),Bucket(x,-.42f,.12f),.105f,Steel);
                g.Beam(Bucket(x,-.38f,.12f),Bucket(x,-.37f,-.51f),.113f,Steel);
                g.Beam(Bucket(x,0,0),Bucket(x,-.37f,-.51f),.095f,Steel);
            }
            g.Beam(Bucket(-.46f,-.21f,.04f),Bucket(.46f,-.21f,.04f),.4f,Cable);
            g.Beam(Bucket(-.46f,-.33f,-.26f),Bucket(.46f,-.33f,-.26f),.26f,Steel);
            if(!g.low)for(int j=-2;j<=2;j++)
                g.Beam(Bucket(j*.19f,-.39f,-.38f),Bucket(j*.19f,-.44f,-.67f),.115f,Cable);
            if(t>.65f&&t<5.3f){
                float h=.23f*(Ease(t,.65f,1.43f)-Ease(t,4.95f,5.3f));
                if(h>.01f)g.Blob(Bucket(0,-.13f,-.34f),V(.45f,h,.33f),C(0x875532),53);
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
            g.Beam(a,b,.084f,White);
            g.Beam(a,Vector3.Lerp(a,b,.61f),.142f,Steel);
        }
    }
}
