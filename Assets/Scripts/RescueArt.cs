using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class HarborView
    {
        int ladderLot=-1;
        Vector3 ladderAnchor,ladderOrigin;
        internal Vector3 LadderAnchor(int home,Vector3 origin,Vector3 inward,Vector3 fallback){
            if(ladderLot==home&&ladderOrigin==origin)return ladderAnchor;
            ladderLot=home;ladderOrigin=origin;
            var tile=map[home];
            probe.Clear();probe.low=false;probe.streetLibrary=streetLibrary;
            probe.origin=Footprint.At(home,tile).Center;
            probe.yaw=LotFacing(home,tile);
            if(tile.parcel.Active&&ParcelBook.For(map).sites.TryGetValue(home,out var site)){
                probe.origin=site.fit.Center;probe.yaw=site.fit.yaw;
            }
            Architecture.Draw(probe,Dressed(tile,home),Grid.StyleSeed(home%Grid.N,home/Grid.N),map);
            var ray=new Ray(origin,inward);
            float depth=40;
            ladderAnchor=probe.Nearest(ray,ref depth)?ray.GetPoint(depth-.22f):fallback;
            return ladderAnchor;
        }
    }

    public sealed partial class Mayor
    {
        Mesh rescueMesh;
        Geo rescueGeo;
        static float Phase(float t,float start,float finish)=>SmoothStep(0,1,InverseLerp(start,finish,t));
        static float Heading(Vector3 direction)=>Atan2(direction.x,direction.z)*Rad2Deg;

        void DrawRescues(FireRescue rescue,float minute){
            bool active=rescue.Today(wallet.Day)&&wallet.civic.engine>=0&&
                (uint)rescue.home<tiles.Length&&tiles[rescue.home].kind==Kind.Homes;
            if(!active&&traffic.medicalStops.Count==0)return;
            if(!rescueMesh){
                rescueGeo=new Geo();
                rescueMesh=new Mesh{name="Street rescue and medical transfers"};rescueMesh.MarkDynamic();
            }
            var g=rescueGeo;g.Clear();
            if(active&&sim.TryCitizen(rescue.resident,out var person)){
                float t=rescue.arrival==0?0:rescue.Seconds(minute);
                var v=person.Visit;
                if(t<17)WindowResident(g,rescue,person,minute*60);
                else if(t>=FireRescue.ClearLadder&&minute<v.AtScene&&v.Emergency&&v.Unit>0){
                    RescuePoints(rescue.home,out _,out _,out var forward,out var safe);
                    Casualty(g,safe,forward,person);
                }
            }
            foreach(var unit in traffic.medicalStops){
                if((unit.Position-cam.transform.position).sqrMagnitude>220*220||
                    !sim.TryResident(unit.Home,unit.Slot,out var c)||c.Id!=unit.Id)continue;
                Paramedics(g,unit,c,minute);
            }
            if(g.Count==0)return;
            g.Write(rescueMesh);
            Graphics.DrawMesh(rescueMesh,Matrix4x4.identity,view.material,0,cam);
        }

        void RescuePoints(int home,out Vector3 bottom,out Vector3 top,out Vector3 along,out Vector3 safe){
            int street=sim.Frontage(home);
            var box=Footprint.At(home,tiles[home]);
            var curb=street>=0?Curves.Center(tiles,street):box.Center-Vector3.right*16;
            curb.y=.145f;
            var inward=box.Center-curb;inward.y=0;inward.Normalize();
            along=Vector3.Cross(inward,Vector3.up);
            safe=curb+inward*6.05f+along*.28f;
            bottom=curb+inward*7.38f+along*2.14f;
            var door=street>=0?sim.Geometry.Doorstep(home,street):bottom;
            float frontage=Clamp(Vector3.Dot(door-curb,inward)+.72f,9.9f,Max(11.35f,(box.Center-curb).magnitude-3));
            top=curb+inward*frontage+along*2.14f;
            top.y=Clamp(view.heights[home]-2.34f,2.23f,11.8f);
            var origin=bottom;origin.y=top.y;
            top=view.LadderAnchor(home,origin,inward,top);
            // Move a short ladder inside the setback, clear of the boundary fence.
            bottom+=inward*Max(0,Vector3.Dot(top-bottom,inward)-Max(1.46f,top.y*.47f));
        }

        void WindowResident(Geo g,FireRescue r,Citizen c,float time){
            RescuePoints(r.home,out var bottom,out var top,out var along,out _);
            var outwards=Vector3.Cross(along,Vector3.up);
            float yaw=Heading(outwards);
            var sill=top+outwards*.04f;
            g.Box(sill+Vector3.up*.52f,new Vector3(1.14f,1.56f,.17f),C(0x20232c),yaw);
            for(int s=-1;s<=1;s+=2)
                g.Box(sill+Vector3.up*.52f+along*s*.573f,new Vector3(.077f,1.56f,.225f),C(0xd8cdb9),yaw);
            g.Box(sill+Vector3.up*1.3f,new Vector3(1.22f,.076f,.235f),C(0xd8cdb9),yaw);
            g.Box(sill-Vector3.up*.24f,new Vector3(1.35f,.12f,.49f),C(0xb9aca0),yaw);
            var body=view.streetLibrary.Citizen(StreetActor.Look(c),c.Id);
            float h=body.material.GetFloat("_Height");
            var feet=sill+outwards*.218f-Vector3.up*(.425f*h+.217f);
            var rotation=Quaternion.LookRotation(outwards);
            rescuePose.Begin(body,4,feet,rotation,0,6);
            rescuePose.Hand(-1,feet+rotation*new Vector3(-.26f,.51f*h,.29f));
            rescuePose.Hand(1,feet+rotation*new Vector3(.32f+.16f*Sin(time*4),h*1.077f,.226f));
            rescuePose.Draw(cam,c.Id);
        }

        void LadderRescue(Geo g,FireRescue r,Citizen c,float t,Vector3 stance){
            RescuePoints(r.home,out var foot,out var top,out var along,out var safe);
            var up=Vector3.up;
            var face=Vector3.Cross(up,along);
            var steel=C(0xd3dee3);var black=C(0x18202a);
            // Nested fly section extends above the sill before the climb.
            float extend=Phase(t,19,28)*(1-Phase(t,81,89));
            var span=top-foot;
            var ray=span.normalized;
            var end=foot+Vector3.Lerp(along*2.45f+up*.4f,span+ray*1.05f,extend);
            float length=(end-foot).magnitude;
            var cross=Vector3.Cross(face,(end-foot).normalized);
            if(t>19&&t<89){
                for(int s=-1;s<=1;s+=2){
                    var edge=cross*(s*.412f);
                    g.Beam(foot+edge,end+edge,.091f,steel);
                    g.Beam(foot+edge,Vector3.Lerp(foot,end,.1f)+edge,.115f,black);
                    g.Beam(end+edge,Vector3.Lerp(end,foot,.08f)+edge,.103f,C(0xff8726));
                }
                for(float d=.28f;d<length;d+=.315f){
                    var rung=Vector3.Lerp(foot,end,d/length);
                    g.Beam(rung-cross*.415f,rung+cross*.415f,.062f,steel);
                }
            }
            float ascend=Phase(t,28,46),descend=Phase(t,51,73);
            float height=ascend-descend;
            var basePose=Vector3.Lerp(stance,foot-face*.26f,Phase(t,17,23));
            float travel=Max(0,span.magnitude-.84f/Max(.3f,ray.y))*height;
            var climb=basePose+ray*travel;
            var ground=Vector3.Lerp(foot-face*.26f,safe+face*.58f,Phase(t,73,78));
            if(t>73)climb=Vector3.Lerp(ground,stance,Phase(t,81,91));
            float stride=Sin(travel*PI/.315f);
            float onRungs=Phase(t,26,29)*(1-Phase(t,72,74));
            float sink=.045f+.314f*Sin(PI*Phase(t,76,82));
            var chest=climb+up*(1.19f-sink);
            Vector3 Reach(int s){
                var rest=chest+face*.23f-up*.279f;
                // Hands alternate in two-rung increments. Keep the lower hand
                // planted while its partner reaches for the next rung.
                float step=(travel+1.07f)/.315f;
                float start=Floor((step-(s+1)*.5f)*.5f)*2+(s+1)*.5f;
                float rung=start+2*Phase(step-start,.68f,1.87f);
                var contact=foot+ray*(.28f+.315f*rung);
                return Vector3.Lerp(rest,contact,onRungs)-along*(s*.246f);
            }
            Responder(g,true,climb,face,stride,sink,8+sink*39+onRungs*18,Reach(-1),Reach(1),0,onRungs);
            if(t<48)WindowResident(g,r,c,t);
            else{
                var carry=Vector3.Lerp(top+up*.44f,chest-face*.24f+up*.306f,Phase(t,48,51));
                float lower=Phase(t,76,81);
                Casualty(g,Vector3.Lerp(carry,safe,lower),along,c,1-lower);
            }
        }

        // Origin at the mattress, or on the ground before the litter arrives.
        void Casualty(Geo g,Vector3 origin,Vector3 axis,Citizen patient,float overShoulder=0){
            var body=view.streetLibrary.Citizen(StreetActor.Look(patient),patient.Id);
            float size=patient.Age<12?.73f:1;
            float h=body.material.GetFloat("_Height")*size;
            var rotation=Quaternion.AngleAxis(180*overShoulder,axis)*Quaternion.LookRotation(Vector3.up,axis);
            var feet=origin+Vector3.up*(.163f*size)-axis*(h*.51f);
            rescuePose.Begin(body,3,feet,rotation,0,14*overShoulder,size);
            for(int s=-1;s<=1;s+=2){
                var hand=Vector3.Lerp(new Vector3(.235f*s,.49f,.12f),
                    new Vector3(.228f*s,.738f,.399f),overShoulder);
                rescuePose.Hand(s,feet+rotation*Vector3.Scale(hand,new Vector3(size,h,size)));
                if(overShoulder>0)rescuePose.Foot(s,feet+rotation*new Vector3(s*.127f,
                    .163f*overShoulder,.43f*overShoulder)*size);
            }
            rescuePose.Draw(cam,patient.Id);
        }
    }
}
