using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Cursor gestures use a plane through the focus. At street height,
        // tip the plane toward the lens so even a ray aimed above the skyline
        // has a finite intersection. Ground picking still uses the real plane.
        static Vector3 NavigationNormal(Vector3 forward)=>
            Vector3.RotateTowards(-forward,Vector3.up,52*Deg2Rad,0);

        static Vector3 NavigationOffset(Ray ray,Vector3 center,Vector3 normal){
            float height=Vector3.Dot(ray.origin-center,normal);
            float slope=Max(.2f,-Vector3.Dot(ray.direction,normal));
            Vector3 offset=ray.GetPoint(height/slope)-center;
            offset.y=0;
            return offset;
        }

        // When reversing a large pending zoom-out, the destination might be
        // kilometres beyond the displayed view. Keep input local to this view.
        static float ZoomFraction(float from,float to,float shown)=>
            .8f*(from-to)/Max(from,shown);

        // Exact exponential response to a target moving at a constant rate
        // over this frame. Lerp alone treats each key step as an instant jump
        // at the start of the frame, producing uneven travel on mixed deltas.
        static float CameraResponse(float dt,out float correction){
            double t=14.0*dt;
            double blend=1-System.Math.Exp(-t);
            correction=t<1e-6?0:(float)(blend/t+blend-1);
            return (float)blend;
        }

#if UNITY_EDITOR
        public static void VerifyCameraMotion(){
            void Check(bool ok,string reason){
                if(!ok)throw new System.InvalidOperationException("Camera motion: "+reason);
            }
            foreach(int hz in new[]{30,60,120,0}){
                float target=0,position=0;
                for(int tick=0;tick<120;){
                    int ticks=hz==0?(tick%4==0?1:3):120/hz;
                    float dt=ticks/120f;
                    float step=120*dt;
                    target+=step;
                    float blend=CameraResponse(dt,out float correction);
                    position=Lerp(position,target,blend)-step*correction;
                    tick+=ticks;
                    float elapsed=tick/120f;
                    float expected=120*(elapsed-(1-Exp(-14*elapsed))/14);
                    Check(Abs(position-expected)<.001f,"uneven held-key response");
                }
            }
            foreach(int pitch in new[]{12,18,19,32,38,60,83}){
                var rot=Quaternion.Euler(pitch,38,0);
                var forward=rot*Vector3.forward;
                var normal=NavigationNormal(forward);
                var eye=-forward*100;
                var center=new Ray(eye,forward);
                Check(NavigationOffset(center,Vector3.zero,normal).sqrMagnitude<.00001f,"center drift");
                var ray=new Ray(eye,rot*new Vector3(.65f,Tan(18.5f*Deg2Rad),1));
                Check(NavigationOffset(ray,Vector3.zero,normal).magnitude<300,"unstable shallow drag");
            }
            float burst=ZoomFraction(300,250,300)+ZoomFraction(250,200,300);
            Check(Abs(burst-ZoomFraction(300,200,300))<.00001f,"wheel burst");
            Check(ZoomFraction(14000,10000,25)<.25f,"zoom reversal");
            Debug.Log("Camera motion checks passed. Held keys at 30, 60, 120 and mixed rates, zoom centre and shallow edges.");
        }
#endif
    }
}
