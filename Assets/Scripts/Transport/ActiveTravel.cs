using Unity.Mathematics;
using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;
namespace Haven
{
    // Fallback for road commuters after public transport route selection.
    // A stable resident hash keeps mode choice identical after save/load.
    internal static class StreetChoice
    {
        internal static void Choose(ref Citizen person,int blocks,int pressure,uint seed,bool track=false,float rain=0)
        {
            if(person.Travel!=TravelMode.Car || person.Age<13 || person.Commute<=0)return;
            uint draw=math.hash(new uint2(seed,(uint)person.Id+72193u));
            int bike=math.clamp(22-person.IncomeTier*4+pressure/6+(track?18:0),8,60);
            // Only potential cyclists need to revisit road mode on a stable grid.
            person.CanCycleToWork=blocks>=5 && blocks<=30 && person.Age<=66 && (person.Age<18 || draw%100<bike);
            bike=(int)math.round(bike*(1-rain*(track?.27f:.58f)));
            if(person.CanCycleToWork && person.Health>=35 && (person.Age<18 || draw%100<bike)){
                person.Travel=TravelMode.Bicycle;
                person.Commute=2+(blocks*4+4)/5;
            }else if(person.Age<18 || draw%1000>=1000-(person.StartMinute<390||person.EndMinute>=1260?160:
                person.IncomeTier>=2?85:35)){
                person.Travel=TravelMode.Taxi;
                person.Commute=math.min(150,person.Commute+2+(int)((draw>>12)%4)+pressure/35);
            }
        }
    }

    // A complete rider and step-through frame per pedal phase. Wheel spokes
    // and opposing cranks rotate with distance, with no per-rider mesh edits.
    internal static class CycleModel
    {
        internal static void Build(Geo g,int frame,bool separateRider=false)
        {
            float phase=2*PI*frame/TransitModels.Pedals;
            Color32 dark=C(0x162833),alloy=C(0xb9cbd0),paint=C(0x35cfbb),coat=C(0xf06439),skin=C(0xd9956e);
            Vector3 crank=new Vector3(0,.32f,-.05f),seat=new Vector3(0,.91f,-.22f);
            Vector3 fork=new Vector3(0,.78f,.41f),bar=new Vector3(0,1.07f,.37f);
            for(int side=-1;side<=1;side+=2){
                var hub=new Vector3(0,.335f,side*.54f);
                for(int i=0;i<16;i++){
                    Vector3 Rim(float t)=>hub+new Vector3(0,Cos(t)*.31f,Sin(t)*.31f);
                    float a=i*PI/8;
                    g.Beam(Rim(a),Rim(a+PI/8),.052f,dark);
                    if(i%4==0)g.Beam(hub,Rim(a+phase),.012f,alloy);
                }
                g.Beam(hub,side<0?seat:fork,.04f,paint);
                if(side<0)g.Beam(hub,crank,.04f,alloy);
                float p=phase+(side<0?PI:0);
                var pedal=crank+new Vector3(.12f*side,.155f*Sin(p),.155f*Cos(p));
                g.Beam(crank,pedal,.035f,alloy);
                if(separateRider){
                    g.Beam(bar,bar+Vector3.right*(side*.26f),.031f,dark);
                    continue;
                }
                g.Box(pedal+Vector3.up*.048f,new Vector3(.10f,.08f,.22f),dark);
                var hip=seat+new Vector3(.10f*side,.075f,0);
                var knee=new Vector3(.115f*side,.64f+.10f*Sin(p),.145f+.075f*Cos(p));
                g.Beam(hip,knee,.146f,dark);g.Beam(knee,pedal+Vector3.up*.09f,.108f,C(0x324966));
                var hand=bar+Vector3.right*(side*.26f);
                var elbow=new Vector3(.23f*side,1.19f,.14f);
                g.Beam(bar,hand,.035f,dark);g.Beam(hand,elbow,.078f,skin);
                g.Beam(elbow,new Vector3(.14f*side,1.40f,.005f),.112f,coat);
            }
            g.Beam(crank,fork,.054f,paint);g.Beam(fork,bar,.044f,dark);
            g.Beam(seat,crank,.05f,alloy);g.Beam(fork,new Vector3(0,.66f,-.15f),.038f,paint);
            g.Box(seat,new Vector3(.19f,.06f,.23f),dark);
            if(separateRider){
                g.Box(-.143f,.578f,-.588f,.114f,.26f,.235f,C(0x254459));
                g.Box(0,.82f,-.31f,.079f,.05f,.04f,C(0xff3d22,190));
                return;
            }
            g.Beam(seat+Vector3.up*.05f,new Vector3(0,1.46f,.005f),.326f,coat);
            g.Beam(new Vector3(0,1.02f,-.38f),new Vector3(0,1.4f,-.208f),.225f,C(0x184963));
            g.Cylinder(new Vector3(0,1.455f,.07f),.129f,.246f,skin,8);
            g.Cylinder(new Vector3(0,1.64f,.055f),.155f,.125f,C(0xffe8a3),10,.099f);
            g.Box(0,1.627f,.19f,.262f,.05f,.034f,dark);
            g.Box(0,.82f,-.31f,.079f,.05f,.04f,C(0xff3d22,190));
        }
    }
}
