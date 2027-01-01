using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Transit
    {
        internal static float BinApproach(float t)=>SmoothStep(0,1,InverseLerp(.035f,.286f,Min(t,1-t)));
        internal static float BinRise(float t)=>SmoothStep(0,1,InverseLerp(.306f,.464f,Min(t,1-t)));
        internal static Vector3 BinBase(float t)=>Vector3.Lerp(new Vector3(2.68f,0,-2.38f),
            new Vector3(.328f,0,-3.22f),BinApproach(t));
        void TaxiAtKerb(in StreetActor taxi,float sq){
            if(sq>42*42||taxi.Speed>.18f||taxi.TaxiNumber<=0||taxi.Id<=0||taxi.DoorFraction==0)return;
            int slot=TransitModels.Riders+Clamp(taxi.Style,0,7);
            if(counts[slot]>=DrawCapacity-2)return;
            bool pickup=taxi.TaxiEmpty;
            float side=Sign(taxi.DoorFraction);
            bool bag=Geo.Hash((uint)taxi.Id)%5==0;
            float phase=taxi.PickupProgress;
            float enter=pickup?phase:1-phase;
            var f=taxi.Forward;
            var r=new Vector3(f.z,0,-f.x)*side;
            var rear=taxi.Position-f*2.58f+r*.58f;
            var door=taxi.Position-f*.72f+r*1.48f;
            var p=Vector3.Lerp(door,taxi.Position+r*.47f-f*.64f,SmoothStep(0,1,InverseLerp(.42f,.92f,enter)));
            var axis=Vector3.Slerp(-r,f,InverseLerp(.49f,.92f,enter));
            float sit=SmoothStep(0,1,InverseLerp(.59f,.91f,enter));
            var pose=new Vector4(sit,-.52f*Sin(enter*PI),.21f,-5);
            if(taxi.Boot){
                p=Vector3.Lerp(rear,door,SmoothStep(0,1,InverseLerp(.56f,1,enter)));
                // Walk around the bumper, never through the back seat.
                p+=r*(.53f*Sin(InverseLerp(.56f,1,enter)*PI));
                axis=Vector3.Slerp(f,-r,InverseLerp(.61f,1,enter));
                float loading=SmoothStep(0,1,InverseLerp(.11f,.55f,enter));
                pose=enter<.6f?new Vector4(.21f,.81f+.27f*loading,.39f,-6):StreetModels.Stride((int)(enter*92)%48);
                if(bag){
                    sidewalk.origin=Vector3.Lerp(rear+f*.32f,taxi.Position-f*1.7f,loading)+Vector3.up*(.46f+.27f*loading+.22f*Sin(loading*PI));
                    sidewalk.yaw=Atan2(f.x,f.z)*Rad2Deg;
                    sidewalk.Box(0,0,0,.49f,.61f,.265f,C(0x643932));
                    sidewalk.Box(0,.322f,0,.18f,.034f,.048f,C(0x26303a));
                    for(int j=-1;j<=1;j+=2)sidewalk.Box(j*.164f,0,0,.024f,.625f,.277f,C(0xb99865));
                }
            }
            if(!sim.Geometry.Dry(p))return;
            Extra(slot,Matrix4x4.TRS(p,Quaternion.LookRotation(axis),Vector3.one*(1-.14f*sit)),StreetModels.Dress(pose,taxi.Id));
        }

        // Only park a bike for the scheduled owner during the destination
        // visit. The stand, rider and lock share one coordinate frame.
        bool CycleStop(in Citizen c,int slot,int lot,Vector3 entry,Vector3 along,Vector3 outward,float minute){
            if(c.Travel!=TravelMode.Bicycle||c.Scooter||c.Id<=0||c.Work!=lot&&c.School!=lot||
               c.StartMinute>minute||minute>=c.EndMinute||counts[TransitModels.Cycle]>=DrawCapacity-2)return false;
            var p=entry+along*1.92f+outward*.69f;
            if((p-eye).sqrMagnitude>53*53||!sim.Geometry.Dry(p)||!sim.Geometry.Check(entry,p)||
               !sim.Geometry.Check(p-along*.94f,p+along*.94f))return false;
            bool unlock=minute>c.EndMinute-.21f;
            bool action=minute<c.StartMinute+.21f||unlock;
            var at=p+outward*.64f;
            if(action&&(!sim.Geometry.Dry(at)||!sim.Geometry.Check(p,at)))return false;
            instances[TransitModels.Cycle][counts[TransitModels.Cycle]++]=Matrix4x4.TRS(p,
                Quaternion.LookRotation(along)*Quaternion.Euler(0,0,-5),Vector3.one);
            var g=sidewalk;
            g.origin=p;g.yaw=Atan2(along.x,along.z)*Rad2Deg;
            float side=Sign(Vector3.Dot(new Vector3(along.z,0,-along.x),outward));
            var steel=C(0x606c72);
            for(int i=-1;i<=1;i+=2)g.Cylinder(new Vector3(-side*.19f,0,i*.37f),.034f,.74f,steel,7);
            g.Box(-side*.19f,.742f,0,.066f,.062f,.806f,steel);
            float latch=SmoothStep(0,1,InverseLerp(0,.15f,Min(minute-c.StartMinute,c.EndMinute-minute)));
            g.Beam(new Vector3(-side*.19f,.68f,-.37f),new Vector3(side*Lerp(-.18f,.06f,latch),.52f,-.17f),.04f,C(0xd9a644));
            if(action){
                var cyclist=PersonAt(c,slot,lot,StreetActivity.LockingBike,at,-outward);
                cyclist.PickupProgress=latch;
                PlacePerson(cyclist);
            }
            return true;
        }

        void MarketStand(int lot,Vector3 door,Vector3 along,Vector3 outward,float open){
            if(open<.015f||Rain>.75f)return;
            Vector3 p=door-along*2.57f+outward*.79f;
            if(!sim.Geometry.Dry(p)||!sim.Geometry.Check(door,p)||!sim.Geometry.Check(p-along*.87f,p+along*.87f))return;
            // An assigned shopkeeper may already be serving a customer.
            // PlacePerson enforces one visible instance per citizen.
            var till=p-outward*.57f;
            if(open>.87f&&SpaceForPerson&&sim.Geometry.Dry(till)&&sim.Geometry.Check(door,till)&&
               OnDuty(lot,out var vendor,out int slot))
                PlacePerson(PersonAt(vendor,slot,lot,StreetActivity.Cashier,till,outward));
            var g=detail;
            FurnitureFeet(p,Quaternion.LookRotation(outward),.65f,.47f);
            g.origin=p;g.yaw=Atan2(outward.x,outward.z)*Rad2Deg;
            var timber=C(0x855839);
            var fabric=C(lot%2==0?0xb33828:0x286d60);
            for(int j=-1;j<=1;j+=2)g.Box(.82f*j,1,0,.064f,2,.064f,timber);
            g.Box(0,.736f,0,1.79f,.11f,.72f,timber);
            float depth=.91f*open;
            if(open>.52f){
                cover?.Roof(p+outward*(depth*.5f-.32f)+Vector3.up*2,along,.935f,depth*.5f);
                if(shelterCount<shelters.Length)shelters[shelterCount++]=p+outward*.56f;
            }
            for(int stripe=0;stripe<9;stripe++){
                float x=(stripe-4)*.208f;
                var col=stripe%2==0?fabric:C(0xf6dfb6);
                g.Box(x,2,depth*.5f-.32f,.21f,.057f,depth,col);
                g.Box(x,1.94f,depth-.32f,.21f,.15f,.035f,col);
            }
            Vector3 item=default;
            bool lifting=open>.87f&&InspectProduce(lot,p,outward,out item);
            for(int crate=-1;crate<=1;crate++){
                if(open<.33f+(crate+1)*.18f)continue;
                float x=crate*.55f;
                g.Box(x,.838f,0,.532f,.108f,.55f,C(0xa77748));
                var fruit=C(crate<0?0x7e9b3a:crate>0?0xe99629:0xb53e23);
                for(int k=0;k<9;k++)g.Cylinder(lifting&&crate==0&&k==6?item:new Vector3(x+(k%3-1)*.146f,.889f,(k/3-1)*.148f),
                    .073f,.116f,fruit,6,.048f);
            }
        }

        static void Mixer(Geo g,float phase){
            var dark=C(0x30383f);var paint=C(0xd6891a);
            for(int s=-1;s<=1;s+=2){
                g.Box(s*.338f,.157f,0,.112f,.295f,.305f,dark);
                g.Beam(new Vector3(s*.284f,.16f,0),new Vector3(s*.284f,.768f,0),.069f,dark);
                g.Beam(new Vector3(s*.284f,.699f,0),new Vector3(s*.284f,.05f,-.48f),.06f,dark);
            }
            Vector3 ring(float angle,float radius,float z)=>new Vector3(radius*Cos(angle),
                .834f+radius*Sin(angle)*.925f+z*.38f,z*.925f-radius*Sin(angle)*.38f);
            for(int j=0;j<12;j++){
                float a=j*PI/6+phase,b=a+PI/6;
                var c=j%4==0?C(0xe5bc63):paint;
                g.Quad(ring(a,.19f,-.365f),ring(b,.19f,-.365f),ring(b,.347f,-.057f),ring(a,.347f,-.057f),c);
                g.Quad(ring(a,.347f,-.057f),ring(b,.347f,-.057f),ring(b,.237f,.352f),ring(a,.237f,.352f),c);
                g.Quad(ring(a,.237f,.352f),ring(b,.237f,.352f),ring(b,.213f,.352f),ring(a,.213f,.352f),dark);
                g.Quad(ring(a,.213f,.352f),ring(b,.213f,.352f),ring(b,.29f,0),ring(a,.29f,0),dark);
            }
        }
    }
}