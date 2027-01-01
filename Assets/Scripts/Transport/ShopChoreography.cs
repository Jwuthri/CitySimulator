using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;
using static Haven.Grid;

namespace Haven
{
    internal static class ShopPose
    {
        internal static float Raised(float cycle)=>SmoothStep(0,1,InverseLerp(.07f,.29f,cycle))*
            (1-SmoothStep(0,1,InverseLerp(.68f,.9f,cycle)));
        internal static Vector3 LabelHand(float cycle){
            float lift=Raised(cycle);
            return Vector3.Lerp(new Vector3(.16f,1.206f,.512f),
                new Vector3(.094f+.047f*Sin(cycle*12),1.356f,.336f),lift);
        }
        internal static Vector3 MenuHand(float cycle){
            float show=Raised(cycle);
            return Vector3.Lerp(new Vector3(.201f,1.02f,.177f),new Vector3(.12f,1.393f,.36f),show);
        }
        // Progress runs from the kitchen (0) to the table (.5) and back.
        // Put the plate down before retracting both hands.
        internal static float SetDown(float phase)=>SmoothStep(0,1,InverseLerp(.478f,.5f,phase));
        internal static Vector3 Tray(float phase){
            float lean=SetDown(phase)*(1-SmoothStep(0,1,InverseLerp(.5f,.517f,phase)));
            return Vector3.Lerp(new Vector3(.186f,1.052f,.309f),new Vector3(.148f,.814f,.52f),lean);
        }
        internal static float WindowWalk(float seconds,out float speed){
            // One short move, a pause at the glass, then a second stop.
            float beat=Repeat(seconds,18);
            float t=Clamp01((beat<9?beat:beat-9)/1.95f);
            speed=(beat<9?1:-1)*6*t*(1-t)*1.2f/1.95f;
            return SmoothStep(0,1,beat<9?t:1-t);
        }
    }

    public sealed partial class Transit
    {
        internal int Labels,WindowVisits,Meals;

        // A route can end beside a parked vehicle. That is a valid arrival
        // position, but an unsuitable place to set up a queue or a till.
        internal bool RetailEntry(int lot,int street,out Vector3 entry,out Vector3 outward,out bool narrow){
            var map=sim.Tiles;
            ref var t=ref map[lot];
            var road=Curves.Center(map,street);
            entry=sim.Geometry.Doorstep(lot,street);
            outward=road-entry;outward.y=0;
            narrow=false;
            if(t.mapped||map[street].mapped||t.parcel.Active||map[street].curveTo!=0){
                if(outward.sqrMagnitude<1)return false;
                if(t.parcel.Active&&ParcelBook.For(map).sites.TryGetValue(lot,out var site)&&
                   site.Envelope(t) is BlockEnvelope shell){
                    var rot=Quaternion.Euler(0,t.parcel.yaw,0);
                    outward=Quaternion.Euler(0,t.parcel.yaw+shell.doorAngle,0)*Vector3.back;
                    var p=t.parcel.Center+rot*new Vector3(shell.doorX,Streets.Surface,shell.doorZ);
                    entry=p+outward*.71f;
                    if(!sim.Geometry.Dry(entry)||!sim.Geometry.Check(entry,entry))return false;
                }else outward.Normalize();
                narrow=t.mapped||map[street].mapped;
                return true;
            }
            var box=Footprint.At(lot,t);
            var target=new Vector3(Clamp(road.x,box.X*Size,box.Right*Size),road.y,Clamp(road.z,box.Z*Size,box.North*Size));
            outward=(road-target).normalized;
            if(outward.sqrMagnitude<.9f)return false;
            var along=new Vector3(-outward.z,0,outward.x);
            var pavement=road-outward*7.36f+Vector3.up*Streets.Surface;
            narrow=true;
            for(int i=0;i<7;i++){
                var p=pavement+along*((i%2==0?1:-1)*((i+1)/2)*.93f);
                if(!sim.Geometry.Dry(p)||!sim.Geometry.Check(p,p))continue;
                entry=p;return true;
            }
            return false;
        }

        // Only fit a dry standing bay on an uninterrupted stretch of the
        // actual entrance wall. Leave garages and terrace seats clear.
        void RainAwning(int lot,BlockEnvelope shell,float blind){
            if(cover==null||!cover.Active||blind>.85f||shell.hasCafe||
               (detail.origin-eye).sqrMagnitude>21*21||Rain<=.05f||Snow>.15f)return;
            var door=new Vector2(shell.doorX,shell.doorZ);
            float width=0;
            foreach(var edge in shell.walls){
                if(!edge.front||edge.a.x>door.x||edge.b.x<door.x)continue;
                var span=edge.b-edge.a;
                float length=span.magnitude;
                if(length<3)continue;
                float along=Vector2.Dot(door-edge.a,span)/length;
                if((edge.a+span*(along/length)-door).sqrMagnitude>.012f)continue;
                width=Min(2.16f,length-along-1.18f);
                if(shell.garageRight>shell.garageLeft&&shell.garageRight>door.x)
                    width=Min(width,shell.garageLeft-door.x-1.2f);
                break;
            }
            if(width<1.15f)return;
            float spread=SmoothStep(0,1,InverseLerp(.05f,.36f,Rain))*(1-blind);
            float reach=.21f+1.07f*spread;
            float y=2.78f-.27f*spread;
            var fabric=C((lot%3) switch{0=>0x844137,1=>0x24565a,_=>0x384455});
            var hem=C(0xc7b99e);
            var g=detail;
            var a=new Vector3(1.08f,2.78f,-.14f);
            var b=new Vector3(1.08f,y,-reach);
            int stripes=streetQuality<.67f?1:7;
            var step=Vector3.right*(width/stripes);
            for(int k=0;k<stripes;k++){
                var at=a+step*k;var end=b+step*k;
                var tone=(k&1)==0?fabric:hem;
                g.Quad(at,end,end+step,at+step,tone);
                g.Quad(at,at+step,end+step,end,tone);
            }
            g.Box(1.08f+width*.5f,y-.045f,-reach,width,.094f,.041f,fabric);
            g.Box(1.08f+width*.5f,y-.09f,-reach,width,.013f,.047f,hem);
            var rot=Quaternion.Euler(0,g.yaw,0);
            cover.Roof(g.WorldPoint(new Vector3(1.08f+width*.5f,y,-reach*.5f)),rot*Vector3.right,width*.5f,reach*.5f);
            if(streetQuality<.74f||spread<.77f||(g.origin-eye).sqrMagnitude>14*14)return;
            // Water sheds along the low edge. Time is shared with street
            // motion so droplets stop in a paused cinematic.
            for(int j=0;j<4;j++){
                float age=Repeat((float)(CitySecond%3600)+lot%11*.17f+j*.219f,.94f);
                float h=y-.11f-4.905f*age*age;
                if(h<.31f)continue;
                var tip=new Vector3(1.08f+width*(j+.43f)*.25f,h,-reach-.032f);
                g.Beam(tip,tip-Vector3.up*(.022f+.131f*age),.009f,C(0x82969e));
            }
        }

        // The object leaves its shelf exactly once. Keep both it and the
        // hand in the same frame, including the yaw of an angled shopfront.
        bool ReadLabel(int lot,out Vector3 item){
            item=default;
            if(Labels>=3||Rain>.46f||Snow>.16f||(detail.origin-eye).sqrMagnitude>29*29||
               !Customer(lot,hour*60,false,out var shopper,out int slot,out float phase))return false;
            var pos=detail.WorldPoint(new Vector3(-2.14f,.072f,-.682f));
            var forward=Quaternion.Euler(0,detail.yaw,0)*Vector3.forward;
            if(!sim.Geometry.Dry(pos)||!sim.Geometry.Check(pos-forward*.3f,pos))return false;
            var a=PersonAt(shopper,slot,lot,StreetActivity.Label,pos,forward);
            a.PickupProgress=phase;
            if(!PlacePerson(a))return false;
            var hand=ShopPose.LabelHand(phase);
            item=new Vector3(-2.14f,.072f,-.682f)+hand-Vector3.up*.077f;
            Labels++;
            return true;
        }
        bool WindowVisit(Citizen c,int slot,int lot,Vector3 entry,Vector3 along,Vector3 outward,
                         float elapsed,int place,float inset){
            if(place>=4||WindowVisits>=12||(entry-eye).sqrMagnitude>58*58||c.Age<13)return false;
            float side=(place&1)==0?1:-1;
            var start=entry+outward*(.71f-inset)+along*(side*(1.35f+place/2*2.21f));
            var end=start+along*(1.2f*side);
            var walk=sim.Geometry;
            if(!walk.Dry(start)||!walk.Check(entry,start))return false;
            bool covered=cover?.Under(start)==true;
            if(Rain>.38f&&!covered)return false;
            float phase=elapsed+c.Id%17;
            float t=ShopPose.WindowWalk(phase,out float speed);
            if(covered||!walk.Dry(end)||!walk.Check(start,end)){t=0;speed=0;}
            var p=Vector3.Lerp(start,end,t);
            bool moving=Abs(speed)>.08f;
            float look=SmoothStep(0,1,InverseLerp(.01f,.65f,Abs(speed)));
            var dir=Vector3.Lerp(-outward,along*side*Sign(speed),look).normalized;
            var activity=!moving&&Repeat(phase,9)>3&&Repeat(phase,9)<8&&propBudget>0&&
                (eye-p).sqrMagnitude<27*27?StreetActivity.Menu:StreetActivity.Shopping;
            var a=PersonAt(c,slot,lot,activity,p,dir);
            a.GardenStop=!moving;a.Speed=Abs(speed);
            a.PickupProgress=InverseLerp(3,8,Repeat(phase,9));
            if(!PlacePerson(a,(speed<0?1-t:t)*7.68f))return false;
            WindowVisits++;return true;
        }
        void ServerTray(in StreetActor a){
            var g=sidewalk;
            var grip=ShopPose.Tray(a.PickupProgress);
            float served=ShopPose.SetDown(a.PickupProgress);
            g.Box(0,grip.y+.006f,grip.z,.41f,.028f,.31f,C(0x65442c));
            if(a.PickupProgress>=.5f)return;
            var plate=new Vector3(0,grip.y+.024f,grip.z+served*.11f);
            g.Cylinder(plate,.13f,.016f,C(0xf1eadb),10);
            g.Cylinder(plate+Vector3.up*.017f,.1f,.041f,C(0xdca45b),8);
            g.Cylinder(plate+new Vector3(.058f,.054f,.025f),.041f,.02f,C(0x659640),6);
        }
    }
}
