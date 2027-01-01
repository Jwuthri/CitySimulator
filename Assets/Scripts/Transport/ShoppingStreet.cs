using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal static class MarketPose
    {
        // Inspect an item from the centre crate. The same curve drives the
        // resident's hand and the fruit, so neither floats when time is paused.
        internal static Vector3 Hand(float t){
            float lift=SmoothStep(0,1,InverseLerp(.10f,.31f,t))*(1-SmoothStep(0,1,InverseLerp(.68f,.91f,t)));
            return Vector3.Lerp(new Vector3(.146f,1.02f,.51f),
                new Vector3(.14f+.041f*Sin(t*15),1.346f,.32f),lift);
        }
    }

    public sealed partial class Transit
    {
        internal int Inspecting,DoorVisitors,Sheltered;
        // Only people recorded at this shop can occupy its threshold. A short
        // crossing leaves the remaining appointment inside the actual building.
        bool Customer(int lot,float minute,bool door,out Citizen c,out int slot,out float progress){
            c=default;slot=0;progress=0;
            if(!SpaceForPerson||!firstVisit.TryGetValue(lot,out int cursor))return false;
            for(int k=0;cursor>0&&k<24;k++){
                var v=visits[cursor-1];cursor=v.previous;
                if(v.activity!=StreetActivity.Shopping||minute<v.start||minute>=v.end)continue;
                float before=(minute-v.start)*60,after=(v.end-minute)*60;
                if(door?Min(before,after)>2.25f:before<4||after<180)continue;
                if(!sim.TravelPlan(v.person,out c,out slot)||!Available(ref c,lot)||c.Age<14)continue;
                var visit=c.CurrentOuting(hour);
                if(!visit.Shopping||visit.Lot!=lot)continue;
                progress=door?(before<after?before:-after):Repeat(before+c.Id%11,9)/9;
                return true;
            }
            return false;
        }

        float DoorVisit(int lot,Vector3 door,float yaw,float minute){
            if(DoorVisitors>=6||(eye-door).sqrMagnitude>40*40||
               !Customer(lot,minute,true,out var c,out int slot,out float elapsed))return 0;
            var outward=Quaternion.Euler(0,yaw,0)*Vector3.back;
            float gap=Lerp(1.38f,-.37f,Abs(elapsed)/2.25f);
            var point=door+outward*gap+Vector3.up*.075f;
            if(gap>.12f&&(!sim.Geometry.Dry(point)||!sim.Geometry.Check(door+outward*.12f,point)))return 0;
            bool entering=elapsed>=0;
            var visitor=PersonAt(c,slot,lot,StreetActivity.Shopping,point,entering?-outward:outward);
            visitor.GardenStop=false;visitor.Speed=.78f;visitor.Shopping=!entering;
            if(!PlacePerson(visitor,(entering?1.38f-gap:gap+.37f)*5.4f))return 0;
            DoorVisitors++;
            return 1-SmoothStep(0,1,InverseLerp(.75f,1.45f,gap));
        }

        bool InspectProduce(int lot,Vector3 p,Vector3 outward,out Vector3 fruit){
            fruit=default;
            if(Inspecting>=3||Rain>.5f||(eye-p).sqrMagnitude>31*31||
               !Customer(lot,hour*60,false,out var c,out int slot,out float cycle))return false;
            var position=p+outward*.66f;
            var geo=sim.Geometry;
            if(!geo.Dry(position)||!geo.Check(p,position))return false;
            var shopper=PersonAt(c,slot,lot,StreetActivity.Inspecting,position,-outward);
            shopper.PickupProgress=cycle;
            if(!PlacePerson(shopper))return false;
            var hand=MarketPose.Hand(cycle);
            fruit=new Vector3(-hand.x,hand.y-.074f,.66f-hand.z);
            Inspecting++;return true;
        }
    }
}
