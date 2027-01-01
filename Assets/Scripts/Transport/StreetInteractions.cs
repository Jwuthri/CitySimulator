using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Transit
    {
        // Both partners read the same simulation clock and pair seed. Pausing,
        // changing LOD or reversing the submission order cannot restart a throw.
        internal static float PairClock(int first,int second,double seconds){
            uint seed=Geo.Hash(unchecked((uint)Min(first,second)*7919u+(uint)Max(first,second)));
            return (float)(seconds%3600)+(seed%3000)*.01f;
        }

        internal static void Conversation(int id,int partner,double seconds,ref Vector4 motion){
            float t=PairClock(id,partner,seconds);
            float beat=Repeat(t+(id<partner?0:4),8);
            float speaking=SmoothStep(0,1,Clamp01(Min(beat,3.73f-beat)*3));
            float nod=Pow(Max(0,Sin(beat*3.2f)),4);
            float answer=SmoothStep(0,1,InverseLerp(7.3f,7.91f,beat));
            motion.x=.084f*Sin(t*1.47f)+.078f*Sin(t*.71f)*(1-speaking);
            motion.y=-speaking*(.52f+.25f*Sin(beat*4.7f)+.14f*Sin(beat*7.6f))-.19f*answer;
            motion.z=(1-speaking)*(.035f+.122f*nod)+speaking*(.05f+.045f*Sin(beat*2.47f));
        }

        // The customer takes the far handle as the cashier lets go. Most
        // of the appointment is for scanning and payment, not a slow-motion pass.
        internal static float Transfer(float progress)=>SmoothStep(0,1,InverseLerp(.977f,.991f,progress));
        internal static Vector3 ParcelGrip(float progress){
            float t=Transfer(progress);
            return new Vector3(0,1.16f+.052f*Sin(t*PI),.321f+.338f*t);
        }

        internal static Vector3 CatchBall(float clock,float spacing){
            // Dwell, underarm release, ballistic flight, reception and return.
            const float flight=.62f;
            float beat=Repeat(clock,3);
            bool returning=beat>=1.5f;
            float t=Clamp01((Repeat(beat,1.5f)-.88f)/flight);
            float u=returning?1-t:t;
            float y=Lerp(.893f,1.061f,u)+4.905f*flight*flight*t*(1-t);
            return new Vector3(0,y,Lerp(.315f,spacing-.369f,u));
        }
        static Vector4 GripPose(Vector3 p,bool both=true)=>new Vector4(p.x,p.y,p.z,both?-6:-7);
        static Vector3 Drink(float sip)=>new Vector3(.226f-.136f*sip,1.074f+.357f*sip,.389f-.179f*sip);
        static Vector3 Brush(float now)=>new Vector3(.31f*Sin(now*3.4f),.064f,.56f+.047f*Cos(now*3.4f));

        internal static Vector4 Interaction(in StreetActor a,double seconds,Vector4 motion){
            switch(a.Activity){
                case StreetActivity.Label:return GripPose(ShopPose.LabelHand(a.PickupProgress),false);
                case StreetActivity.Menu:return GripPose(ShopPose.MenuHand(a.PickupProgress),false);
                case StreetActivity.Inspecting:return GripPose(MarketPose.Hand(a.PickupProgress),false);
                case StreetActivity.Handshake:{
                    float u=a.PickupProgress;
                    float beat=PairClock(a.Id,a.Partner,seconds);
                    return GripPose(Vector3.Lerp(new Vector3(.22f,.91f,.113f),
                        new Vector3(.014f,1.098f+.037f*Sin(beat*8.4f),.41f),u),false);
                }
                case StreetActivity.Embrace:
                    return new Vector4(a.Id<a.Partner?1:-1,a.PickupProgress,0,-12);
                case StreetActivity.Friends:case StreetActivity.Couple:case StreetActivity.Conversation:
                    if(a.Partner>0)Conversation(a.Id,a.Partner,seconds,ref motion);
                    break;
                case StreetActivity.Cashier:case StreetActivity.Checkout:{
                    bool seller=a.Activity==StreetActivity.Cashier;
                    Vector3 p=ParcelGrip(a.PickupProgress);
                    float hold=seller?1-SmoothStep(0,1,InverseLerp(.986f,.995f,a.PickupProgress)):
                        SmoothStep(0,1,InverseLerp(.974f,.983f,a.PickupProgress));
                    var hand=new Vector3(.105f,p.y,Min(.503f,seller?p.z:.98f-p.z));
                    return GripPose(Vector3.Lerp(new Vector3(.196f,1.019f,.216f),hand,hold));
                }
                case StreetActivity.Play:case StreetActivity.Supervising:{
                    if(a.Partner==0||a.PickupProgress<1)break;
                    bool child=a.Activity==StreetActivity.Play;
                    float t=PairClock(a.Id,a.Partner,seconds);
                    var ball=CatchBall(t,a.PickupProgress);
                    float forward=child?ball.z:a.PickupProgress-ball.z;
                    float reach=1-SmoothStep(0,1,InverseLerp(.4f,.81f,forward));
                    var hand=new Vector3(.093f,Min(ball.y-.012f,child?1.06f:1.32f),Min(forward,child?.35f:.44f));
                    return GripPose(Vector3.Lerp(new Vector3(.175f,child?.79f:1.01f,.215f),hand,reach));
                }
                case StreetActivity.School:case StreetActivity.Escort:{
                    if(a.Partner<=0||!a.GardenStop)break;
                    bool pupil=a.Activity==StreetActivity.School;
                    float time=a.PickupProgress;
                    float meet=SmoothStep(0,1,Clamp01(Min(time-1.1f,2.81f-time)*2.45f));
                    float wave=SmoothStep(0,1,Clamp01(Min(time-3,6-time)*1.9f));
                    if(meet+wave<=0){
                        Conversation(a.Id,a.Partner,seconds,ref motion);break;
                    }
                    var start=new Vector3(.238f,pupil?.732f:.98f,.184f);
                    var hand=Vector3.Lerp(start,new Vector3(.012f,1.21f,.447f),meet);
                    return GripPose(Vector3.Lerp(hand,new Vector3(.288f+.094f*Sin(time*9),pupil?1.38f:1.66f,.26f),wave),false);
                }
                case StreetActivity.LockingBike:return GripPose(new Vector3(.126f,.74f+.12f*a.PickupProgress,.445f));
                case StreetActivity.Serving:
                    return GripPose(a.TableService?ShopPose.Tray(a.PickupProgress):
                        new Vector3(.162f,1.04f,.325f),a.TableService);
                case StreetActivity.TakingOrder:case StreetActivity.Clearing:return GripPose(new Vector3(.171f,1.103f,.277f),false);
                case StreetActivity.Phone:return GripPose(PhoneGrip(a.Id,seconds),false);
                case StreetActivity.Watch:return GripPose(WatchGrip(a.Id,seconds),false);
                case StreetActivity.Photograph:return GripPose(new Vector3(.081f,1.455f,.329f));
                case StreetActivity.Reading:return GripPose(new Vector3(.24f,1.142f,.382f));
                case StreetActivity.Sweeping:{
                    Vector3 p=Brush((float)(seconds%3600));
                    return new Vector4(p.x,p.y,p.z,-8);
                }
            }
            return motion;
        }
    }
}
