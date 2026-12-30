using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class Transit
    {
        int avoidanceLeft;
        Vector3 sirenPoint;
        bool sirenNear;
        void PreparePedestrians(){
            avoidanceLeft=RoundToInt(46*streetQuality);
            float nearest=80*80;
            sirenNear=false;
            // Reuse the submitted emergency vehicles from the last tick.
            for(int j=0;j<Street.Count;j++){
                ref var a=ref Street.Items[j];
                if(!a.Urgent||a.Kind!=StreetKind.Driver)continue;
                float d=(a.Position-eye).sqrMagnitude;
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
            !a.AtEntrance&&!a.Shopping&&a.Sill<=0&&a.DoorFraction==0&&CanopyOpen(Rain,a.Id)>.02f;
        // Offset only the visual pavement pose. Keep the actual queue position,
        // arrival time, doorway and road crossing reservations intact.
        void PassingSpace(ref StreetActor a){
            if(avoidanceLeft<=0||a.GardenSeat||a.GardenStop||a.Bicycle||a.Stroller||a.Partner!=0||
               a.Phase!=RidePhase.None||a.Activity!=StreetActivity.None||a.Hold!=TrafficHold.None||
               a.AtEntrance||a.Speed<.12f||a.Parking!=ParkingPhase.None||a.Position.y<0)return;
            --avoidanceLeft;
            var forward=a.Forward;
            var right=new Vector3(forward.z,0,-forward.x);
            Vector3 ahead=a.Position+forward*.68f;
            bool other=!LocalTraffic&&Blocked(ahead,false,true,false);
            float amount=other?.39f:0;
            if(!other&&Rain>.3f){
                // The same low drainage basins are projected onto paving.
                float x=Repeat(ahead.x,6)-3,z=Repeat(ahead.z,6)-3;
                float edge=1-SmoothStep(0,1,InverseLerp(.24f,1.35f,x*x+z*z));
                amount=Sign(x*right.x+z*right.z)*edge*.34f*Rain;
            }
            if(Abs(amount)<.021f)return;
            var p=a.Position+right*amount;
            if(!Blocked(p,false,true,false)&&sim.Geometry.Dry(p)&&sim.Geometry.Check(a.Position,p)&&
               sim.Geometry.Check(p,ahead))a.Position=p;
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
            }else if(a.Activity==StreetActivity.Receiving&&a.Home<0&&a.PickupProgress>0){
                pose=new Vector4(pose.x,0,1,9);
            }else if(a.Activity==StreetActivity.Sanitation&&a.GardenStop){
                pose=new Vector4(.18f,.862f+.14f*a.PickupProgress,.412f-.19f*a.PickupProgress,-6);
            }else if(a.Activity==StreetActivity.None&&!a.Stroller&&a.Sill<=0&&a.DoorFraction==0){
                float turn=0;
                if(sirenNear&&(sirenPoint-a.Position).sqrMagnitude<23*23){
                    var delta=sirenPoint-a.Position;
                    turn=Clamp(Atan2(delta.x*a.Forward.z-delta.z*a.Forward.x,Vector3.Dot(delta,a.Forward)),-.87f,.87f);
                }else if(a.Hold==TrafficHold.Crossing||a.Hold==TrafficHold.Signal){
                    turn=.59f*Sin((float)(CitySecond%3600)*2.18f+a.Id%29);
                }
                if(Umbrella(a)&&propBudget>0)pose=new Vector4(cycle<0?-1:pose.x,turn,1,8);
                else if(Abs(turn)>.001f)pose=cycle<0?new Vector4(turn,0,.056f,-3):new Vector4(pose.x,turn,1,10);
            }
        }
    }
}