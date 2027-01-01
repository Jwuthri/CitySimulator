using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class Transit
    {
        int avoidanceLeft,greetingBudget;
        readonly SocialTie[] greetingTies=new SocialTie[4];
        void PassingGreeting(ref StreetActor a,ref Vector4 pose){
            if(greetingBudget<=0||a.Id<=0||a.Kind!=StreetKind.Walker||a.Activity!=StreetActivity.None||
               a.Outing||a.Phase!=RidePhase.None||a.Stroller||a.Partner!=0||pose.w!=0||a.AtEntrance||a.Hold!=TrafficHold.None)return;
            greetingBudget--;
            int count=sim.Relations(a.Id,greetingTies);
            for(int k=0;k<count;k++){
                var tie=greetingTies[k];
                if(tie.Score<30&&!tie.Partner||!visibleLastFrame.TryGetValue(tie.Other,out var peer)||
                   peer.kind!=StreetKind.Walker)continue;
                var delta=peer.position-a.Position;
                if(Abs(delta.y)>.52f||delta.sqrMagnitude>5.2f*5.2f||delta.sqrMagnitude<.64f||
                   Vector3.Dot(a.Forward,delta)<0||!sim.Geometry.Check(a.Position,peer.position))continue;
                float turn=Atan2(delta.x*a.Forward.z-delta.z*a.Forward.x,Vector3.Dot(delta,a.Forward));
                float weight=SmoothStep(0,1,InverseLerp(5.2f,3.5f,delta.magnitude))*
                             SmoothStep(0,1,InverseLerp(.8f,1.55f,delta.magnitude));
                pose=new Vector4(pose.x,Clamp(turn,-.83f,.83f)*weight,Max(.01f,weight),11);
                a.Partner=tie.Other;a.Activity=StreetActivity.Greeting;
                return;
            }
        }
        static Vector3 WatchGrip(int id,double seconds){
            float t=Repeat((float)(seconds%3600)+id%37,19);
            float u=SmoothStep(0,1,Clamp01(Min(t,3.3f-t)*2));
            return Vector3.Lerp(new Vector3(.235f,.81f,.105f),new Vector3(.115f,1.285f,.317f),u);
        }
        static Vector3 PhoneGrip(int id,double seconds){
            float t=(float)(seconds%3600)+id%19;
            float u=SmoothStep(0,1,Clamp01(Min(Repeat(t,10)-6,9-Repeat(t,10))));
            return new Vector3(.205f+.013f*Sin(2*t),1.19f+.073f*u+.012f*Sin(t),.367f-.042f*u);
        }
        Vector3 sirenPoint;
        bool sirenNear;
        readonly (Vector3 at,Vector3 velocity)[] passingCars=new (Vector3,Vector3)[48];
        int carCount;
        float CrossingGlance(in StreetActor walker,bool walking=false){
            float best=0,look=0;
            for(int i=0;i<carCount;i++){
                var car=passingCars[i];
                var offset=car.at-walker.Position;
                if(Abs(offset.y)>1.7f||offset.sqrMagnitude>24*24||Vector3.Dot(offset,walker.Forward)<-1)continue;
                float speed2=car.velocity.sqrMagnitude;
                float time=-Vector3.Dot(offset,car.velocity)/Max(1,speed2);
                if(time<-.12f||time>3.8f)continue;
                float miss=(offset+time*car.velocity).sqrMagnitude;
                float priority=Clamp01((81-miss)/66)*Clamp01((3.8f-time)*.63f)*Clamp01((time+.12f)*3);
                if(priority<=best)continue;
                best=priority;
                look=Atan2(offset.x*walker.Forward.z-offset.z*walker.Forward.x,Vector3.Dot(offset,walker.Forward));
            }
            if(walking)return Clamp(look,-.52f,.52f)*best;
            // Check the opposite approach during gaps in traffic.
            float scan=.54f*Sin((float)(CitySecond%3600)*1.68f+walker.Id%29);
            return Lerp(scan,Clamp(look,-.82f,.82f),best);
        }
        // Cache only nearby visible walkers. Work stays bounded even at
        // a packed station and never reads the population from a render job.
        readonly (int id,Vector3 pos,Vector3 dir,float speed)[] neighbours=new (int,Vector3,Vector3,float)[80];
        int neighbourCount;
        internal static float PassOffset(Vector3 delta,Vector3 forward,Vector3 dir,float speed,float otherSpeed){
            if(Abs(delta.y)>.84f||delta.sqrMagnitude>3.8f*3.8f)return 0;
            float along=Vector3.Dot(delta,forward);
            if(along<-.88f)return 0;
            float closing=speed-otherSpeed*Vector3.Dot(dir,forward);
            if(closing<.075f)return 0;
            var side=new Vector3(forward.z,0,-forward.x);
            float lead=Clamp(along/closing,0,1.12f);
            float cross=Vector3.Dot(delta+dir*(lead*otherSpeed),side);
            float range=Clamp(closing*1.19f+.78f,1.18f,3.75f);
            float anticipation=SmoothStep(0,1,InverseLerp(range,.29f,along))*
                SmoothStep(0,1,InverseLerp(-.88f,-.08f,along));
            // Face-to-face walkers each keep right. Faster walkers pass
            // stationary people or slower neighbours on the empty side.
            bool meeting=Vector3.Dot(dir,forward)<-.46f&&otherSpeed>.1f;
            float sign=Abs(cross)>.20f?-Sign(cross):meeting?1:-1;
            return sign*anticipation*Clamp01((.96f-Abs(cross))*1.56f)*(meeting?.427f:.76f);
        }
        void PreparePedestrians(){
            greetingBudget=RoundToInt(32*streetQuality);
            avoidanceLeft=RoundToInt(46*streetQuality);
            float nearest=80*80;
            sirenNear=false;
            carCount=neighbourCount=0;
            // Reuse the submitted emergency vehicles from the last tick.
            for(int j=0;j<Street.Count;j++){
                ref var a=ref Street.Items[j];
                if(a.Kind==StreetKind.Walker&&!a.Bicycle&&!a.GardenSeat&&neighbourCount<neighbours.Length&&
                   (a.Position-eye).sqrMagnitude<48*48)
                    neighbours[neighbourCount++]=(a.Id,a.Position-a.PassingShift,a.Forward,Max(0,a.Speed));
                if(a.Kind!=StreetKind.Driver)continue;
                float d=(a.Position-eye).sqrMagnitude;
                if(d<64*64&&a.Speed>.75f&&carCount<passingCars.Length)
                    passingCars[carCount++]=(a.Position,a.Forward*a.Speed);
                if(!a.Urgent)continue;
                if(d>=nearest)continue;
                nearest=d;sirenPoint=a.Position;sirenNear=true;
            }
        }
        internal static float CanopyOpen(float rain,int id){
            float start=.085f+(Hash((uint)id)%100)*.0092f;
            return SmoothStep(0,1,InverseLerp(start,start+.092f,rain));
        }
        bool Umbrella(in StreetActor a)=>a.Id>0&&Rain>.085f&&!a.Stroller&&!a.Bicycle&&
            !a.GardenStop&&!a.GardenSeat&&a.Activity==StreetActivity.None&&
            !(Rain>.38f&&a.ShelterOffset.sqrMagnitude>.22f)&&!a.AtEntrance&&(!a.Shopping||!a.Returning)&&a.Sill<=0&&a.DoorFraction==0&&CanopyOpen(Rain,a.Id)>.02f&&cover?.Under(a.Position)!=true;
        // Offset only the visual pavement pose. Keep the actual queue position,
        // arrival time, doorway and road crossing reservations intact.
        // Carry the last submitted lateral step through the pass. Ignore
        // stale samples after turns, teleports and changes of travel mode.
        static float PassStep(bool outward,float dt)=>(outward?1.65f:1.08f)*Clamp(dt,0,.12f);
        internal static float EasePass(float last,float desired,float dt)=>
            MoveTowards(last,desired,PassStep(Abs(desired)>Abs(last),dt));
        void PassingSpace(ref StreetActor a){
            if(a.GardenSeat||a.GardenStop||a.Bicycle||a.Stroller||a.Partner!=0||
               (a.Phase!=RidePhase.None&&a.Phase!=RidePhase.LastWalk&&a.Phase!=RidePhase.ToStop)||a.Activity!=StreetActivity.None||
               a.AtEntrance||a.Parking!=ParkingPhase.None||a.Position.y<0)return;
            Vector3 last=default;
            if(visibleLastFrame.TryGetValue(a.Id,out var prior)&&prior.kind==a.Kind&&
               (a.Position-prior.position).sqrMagnitude<2.25f)last=prior.shift;
            bool moving=a.Hold==TrafficHold.None&&a.Speed>=.12f;
            bool anticipate=moving&&avoidanceLeft>0;
            if(anticipate)--avoidanceLeft;
            if(!anticipate&&last==Vector3.zero)return;
            var forward=a.Forward;
            var right=new Vector3(forward.z,0,-forward.x);
            Vector3 ahead=a.Position+forward*.68f;
            float amount=0;
            for(int k=0;anticipate&&k<neighbourCount;k++){
                ref var b=ref neighbours[k];
                if(a.Id==b.id)continue;
                float passing=PassOffset(b.pos-a.Position,forward,b.dir,a.Speed,b.speed);
                if(Abs(passing)>Abs(amount))amount=passing;
            }
            if(Abs(amount)<.021f&&!LocalTraffic&&Blocked(ahead,false,true,false))amount=.39f;
            // Fans of passengers leaving the same train clear the entrance
            // in loose files. Fade smoothly before crossing the next street.
            if(Abs(amount)<.021f&&a.Network>=Passengers.M&&a.Network<Passengers.R&&
               (a.Phase==RidePhase.LastWalk||a.Phase==RidePhase.ToStop)&&a.SeatNumber>0)
                amount=StationFile(a.SeatNumber,a.StationDistance,a.Phase==RidePhase.LastWalk);
            if(Abs(amount)<.021f&&Rain>.18f&&!Umbrella(a)){
                for(int j=0;j<shelterCount;j++){
                    float shelter=ShelterStep(shelters[j]-ahead,right,Rain);
                    if(Abs(shelter)>Abs(amount))amount=shelter;
                }
            }
            if(Abs(amount)<.021f&&Film>.3f){
                // The same low drainage basins are projected onto paving.
                float x=Repeat(ahead.x,6)-3,z=Repeat(ahead.z,6)-3;
                float edge=1-SmoothStep(0,1,InverseLerp(.24f,1.35f,x*x+z*z));
                amount=Sign(x*right.x+z*right.z)*edge*.34f*Film;
            }
            if(Abs(amount)<.021f)amount=0;
            // Apply live clearance and visual avoidance as one bounded step.
            // Keep the offset in world space through turns and ease it out at stops.
            if(anticipate&&LocalTraffic&&Street.Traffic!=null)
                amount+=nearby.WalkingClearance(a);
            var desired=anticipate?right*Clamp(amount,-.76f,.76f):Vector3.zero;
            if(desired!=Vector3.zero&&Blocked(a.Position+desired,false,true,false))desired=default;
            float limit=PassStep(desired.sqrMagnitude>last.sqrMagnitude,Time.unscaledDeltaTime);
            var shift=Vector3.MoveTowards(last,desired,limit);
            if(shift.sqrMagnitude<.000001f)return;
            var p=a.Position+shift;
            if(sim.Geometry.Dry(p)&&sim.Geometry.Check(a.Position,p)&&
               sim.Geometry.Check(p,ahead)){
                a.PassingShift=p-a.Position;
                a.Position=p;
            }
        }
        // Both members walk the same clear length and pause to face each other.
        // The inner arms meet only when the available path fits both bodies.
        bool Promenade(ref StreetActor a,ref StreetActor b,out float gait){
            gait=0;
            Vector3 cross=(b.Position-a.Position).normalized;
            var axis=new Vector3(-cross.z,0,cross.x);
            Vector3 left=a.Position+cross*.148f,right=b.Position-cross*.148f;
            float beat=Repeat(PairClock(a.Id,b.Id,CitySecond),24);
            if(beat>=15||!sim.Geometry.Check(left,right))return false;
            float span=4.25f;
            bool Clear(Vector3 start,Vector3 delta)=>sim.Geometry.Dry(start+delta)&&sim.Geometry.Check(start,start+delta);
            if(!Clear(left,axis*span)||!Clear(right,axis*span)){
                axis=-axis;
                if(!Clear(left,axis*span)||!Clear(right,axis*span))return false;
            }
            float u=Min(beat,15-beat);
            float t=Clamp01((u-.55f)/4.15f);
            float d=span*SmoothStep(0,1,t);
            a.Position=left+axis*d;b.Position=right+axis*d;
            var walk=axis*(beat<7.5f?1:-1);
            float face=SmoothStep(0,1,Clamp01(Min(u,5.26f-u)/.55f));
            a.Forward=Vector3.Slerp(cross,walk,face);b.Forward=Vector3.Slerp(-cross,walk,face);
            if(t<=0||t>=1)return true;
            float side=Sign(Vector3.Dot(new Vector3(walk.z,0,-walk.x),cross));
            a.PickupProgress=side;b.PickupProgress=-side;
            a.GardenStop=b.GardenStop=false;
            a.Speed=b.Speed=6*t*(1-t)*span/4.15f;
            gait=(beat<7.5f?d:span*2-d)*6.4f;
            return true;
        }
        void PavementPose(in StreetActor a,int cycle,ref Vector4 pose){
            if(cycle>=0&&!a.GardenStop&&(a.Activity==StreetActivity.Friends||a.Activity==StreetActivity.Couple)&&a.Partner>0){
                pose=new Vector4(pose.x,a.PickupProgress,1,a.Activity==StreetActivity.Couple?6:7);
            }else if(a.Activity==StreetActivity.Refit&&a.GardenStop){
                pose=new Vector4(.19f,a.PickupProgress,.32f,-7);
            }else if((a.Activity is StreetActivity.Receiving or StreetActivity.Removal or StreetActivity.Refit)&&a.Home<0&&a.PickupProgress>0){
                pose=new Vector4(pose.x,0,1,9);
            }else if(a.Activity==StreetActivity.Sanitation&&a.GardenStop){
                pose=new Vector4(.18f,.862f+.14f*a.PickupProgress,.412f-.19f*a.PickupProgress,-6);
            }else if(a.Activity==StreetActivity.None&&!a.Stroller&&a.Sill<=0&&a.DoorFraction==0){
                float turn=0;
                if(sirenNear&&(sirenPoint-a.Position).sqrMagnitude<23*23){
                    var delta=sirenPoint-a.Position;
                    turn=Clamp(Atan2(delta.x*a.Forward.z-delta.z*a.Forward.x,Vector3.Dot(delta,a.Forward)),-.87f,.87f);
                }else if(a.Hold==TrafficHold.Crossing||a.Hold==TrafficHold.Signal){
                    turn=CrossingGlance(a);
                }
                else if(cycle>=0&&a.Phase==RidePhase.None&&carCount>0&&a.Partner==0&&
                    (a.Position-eye).sqrMagnitude<18*18){
                    // Short looks, staggered by resident. Ignore cars behind
                    // the walker or moving away from the pavement.
                    float phase=Repeat((float)(CitySecond%3600)+a.Id%67,9);
                    if(phase<1.6f){
                        float look=CrossingGlance(a,true);
                        turn=look*SmoothStep(0,1,Clamp01(Min(phase,1.6f-phase)*2.4f));
                    }
                }
                if(Umbrella(a)&&propBudget>0)pose=new Vector4(cycle<0?-1:pose.x,turn,1,8);
                else if(Abs(turn)>.001f)pose=cycle<0?new Vector4(turn,0,.056f,-3):new Vector4(pose.x,turn,1,10);
            }
        }
    }
}
