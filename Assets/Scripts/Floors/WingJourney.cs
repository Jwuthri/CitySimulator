using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal struct WingPose
    {
        public FloorPlan Plan;
        public IndoorPose Pose;
        public bool Concourse;
        public Vector3 WorldPosition,WorldForward;
        public float Distance;
    }

    // A journey is always sampled in travel order. At most two indoor
    // routes and one straight below-grade connector are needed. The latter
    // is in the axes of the first wing, with no world-origin precision loss.
    internal sealed partial class WingJourney
    {
        public const float PassageWidth=2.8f,Basement=-4.2f;
        const float Gate=.56f,Travel=3.28f,Ride=Gate+Travel+Gate,WalkSpeed=1.34f;
        public readonly FloorPlan StartPlan,EndPlan;
        public readonly int StartFloor,StartRoom,EndFloor,EndRoom;
        public readonly Vector3 EndOffset;
        public readonly Vector3[] Passage;
        public readonly float Duration,ConcourseStart=-1,ConcourseEnd=-1;
        public readonly bool UseLift;
        readonly IndoorRoute first,last;
        readonly float length,walk;
        readonly Vector3 forward;

        public static WingJourney Street(FloorPlan plan,bool entering,bool lift,int floor=-1,int room=-1)
        {
            int f=Level(plan,floor),r=Unit(plan,f,room);
            var main=plan.ForWing(0);
            return entering?new WingJourney(main,-1,-1,plan,f,r,lift)
                           :new WingJourney(plan,f,r,main,-1,-1,lift);
        }
        public static WingJourney Between(FloorPlan from,int fromFloor,int fromRoom,
            FloorPlan to,int toFloor,int toRoom,bool lift)
        {
            if(from.Lot!=to.Lot)throw new System.ArgumentException("Indoor transfers must share one site");
            return new WingJourney(from,Level(from,fromFloor),Unit(from,Level(from,fromFloor),fromRoom),
                to,Level(to,toFloor),Unit(to,Level(to,toFloor),toRoom),lift);
        }
        public static WingJourney Between(FloorPlan from,FloorPlan to,bool lift)=>
            Between(from,-1,-1,to,-1,-1,lift);
        static int Level(FloorPlan p,int n)=>n<0?p.TargetFloor:Clamp(n,0,p.Floors-1);
        static int Unit(FloorPlan p,int floor,int n)=>Clamp(n<0?p.TargetRoom:n,0,p.RoomCount(floor)-1);

        WingJourney(FloorPlan a,int af,int ar,FloorPlan b,int bf,int br,bool lift)
        {
            StartFloor=af;EndFloor=bf;StartRoom=ar;EndRoom=br;
            if(a.WingIndex==b.WingIndex){
                StartPlan=a;EndPlan=b;
                if(ar<0||br<0){
                    bool enter=ar<0;
                    first=(enter?b:a).Route(enter,lift,enter?bf:af,enter?br:ar);
                }else{
                    first=af<=bf?new IndoorRoute(a,true,lift,bf,br,af,ar,false)
                                :new IndoorRoute(a,false,lift,af,ar,bf,br,false);
                }
                Duration=first.Duration;UseLift=first.UseLift;
                return;
            }
            // Reconstruct the other wing in this plan's frame. Moving between
            // asymmetric floor plates never passes through an exterior wall.
            EndOffset=Quaternion.Euler(0,-a.Yaw,0)*(b.Origin-a.Origin);
            Separate(ref a,ref b,EndOffset);
            StartPlan=a;EndPlan=b;
            first=ar<0?new IndoorRoute(a,true,false,0,-1,0,-1,false):
                       new IndoorRoute(a,false,lift,af,ar,0,-1,true);
            last=br<0?new IndoorRoute(b,false,false,0,-1,0,-1,false):
                      new IndoorRoute(b,true,lift,bf,br,0,-1,true);
            Passage=new[]{a.Platform+Vector3.up*Basement,b.Platform+EndOffset+Vector3.up*Basement};
            var delta=Passage[1]-Passage[0];
            length=delta.magnitude;forward=delta/length;walk=length/WalkSpeed;
            Duration=first.Duration+2*Ride+walk+last.Duration;
            UseLift=first.UseLift||last.UseLift;
            ConcourseStart=first.Duration/Duration;
            ConcourseEnd=(first.Duration+2*Ride+walk)/Duration;
        }

        // Small adapted wings can be narrower than two lift cars. Keep the
        // floor outline and its real centre unchanged and move one hatch
        // along its own clear aisle, never sideways through a partition.
        static void Separate(ref FloorPlan a,ref FloorPlan b,Vector3 offset)
        {
            a=a.MovePlatform(0);b=b.MovePlatform(0);
            const float clearance=3.82f;
            Vector3 d=offset+b.Platform-a.Platform;
            if(d.sqrMagnitude>=clearance*clearance)return;
            float target=Sqrt(Max(0,clearance*clearance-d.x*d.x));
            float moveA=target+d.z,moveB=target-d.z;
            bool preferA=moveA<moveB||moveA==moveB&&a.WingIndex<b.WingIndex;
            if((preferA&&moveA<=a.PlatformRange)||moveB>b.PlatformRange&&moveA<=a.PlatformRange+.3f){
                a=a.MovePlatform(moveA);
                b=b.MovePlatform(Min(0,a.PlatformRange-moveA));
            }else{
                b=b.MovePlatform(moveB);
                a=a.MovePlatform(Min(0,b.PlatformRange-moveB));
            }
        }

        public WingPose Sample(float normalizedProgress)
        {
            float t=Clamp01(normalizedProgress);
            if(Passage==null)return Local(t>=1?EndPlan:StartPlan,first.Sample(t));
            if(t<ConcourseStart)return Local(StartPlan,first.Sample(t/ConcourseStart));
            if(t>ConcourseEnd)return Local(EndPlan,last.Sample(InverseLerp(ConcourseEnd,1,t)));
            float elapsed=InverseLerp(ConcourseStart,ConcourseEnd,t)*(2*Ride+walk);
            float progress=Clamp01((elapsed-Ride)/walk);
            var position=Vector3.Lerp(Passage[0],Passage[1],progress);
            bool walking=elapsed>=Ride&&elapsed<=Ride+walk;
            float edge=Min(elapsed,2*Ride+walk-elapsed);
            float gate=SmoothStep(0,1,(edge-Gate-Travel)/Gate);
            position.y=SmoothStep(0,Basement,(edge-Gate)/Travel);
            var phase=walking?IndoorPhase.Concourse:
                edge<=Gate||edge>=Gate+Travel?IndoorPhase.LiftWait:IndoorPhase.LiftRide;
            var pose=new IndoorPose{Position=position,Forward=forward,Moving=walking,Phase=phase,
                LiftY=position.y,DoorOpen=gate,ActiveRoom=-1};
            var result=Local(StartPlan,pose);
            result.Concourse=true;
            result.Distance=length*progress;
            return result;
        }

        static WingPose Local(FloorPlan plan,IndoorPose pose)
        {
            Quaternion q=Quaternion.Euler(0,plan.Yaw,0);
            return new WingPose{Plan=plan,Pose=pose,WorldPosition=plan.Origin+q*pose.Position,
                WorldForward=q*pose.Forward};
        }

        public float At(IndoorPhase phase,float fraction=.5f)
        {
            float t=first.At(phase,fraction);
            if(Passage==null)return t;
            if(t>=0)return t*ConcourseStart;
            t=last.At(phase,fraction);
            if(t>=0)return Lerp(ConcourseEnd,1,t);
            // Prefer the regular building elevator for LiftRide queries.
            // Concourse always means the horizontal walking section.
            if(phase==IndoorPhase.Concourse)
                return (first.Duration+Ride+walk*Clamp01(fraction))/Duration;
            if(phase==IndoorPhase.LiftRide)
                return (first.Duration+Gate+Travel*Clamp01(fraction))/Duration;
            if(phase==IndoorPhase.LiftWait)
                return (first.Duration+Gate*Clamp01(fraction))/Duration;
            return -1;
        }
    }
}
