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
            if(!DrawStudio(probe,home))Architecture.Draw(probe,Dressed(tile,home),Grid.StyleSeed(home%Grid.N,home/Grid.N),map);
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
            DrawRescueEquipment(rescueMesh);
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
            // Each step moves one boot past the planted one. Evaluate the
            // contacts from the incident clock so scrubbing time is reversible.
            float run=span.magnitude;
            int steps=Max(2,FloorToInt((run-.89f)/.315f));
            float progress=Clamp01((t-28)/16f)-Clamp01((t-52)/21f);
            float step=progress*(steps+1);
            float on=Phase(t,26,28)*(1-Phase(t,73,74));
            float take=Phase(t,44,51),sit=Phase(t,76,79.4f),lay=Phase(t,79.3f,82);
            float turn=Phase(t,73,76);
            var heading=Quaternion.AngleAxis(90*turn*(1-Phase(t,82,86)),up)*face;
            var right=Vector3.Cross(up,heading);
            float Run(int index)=>index<=0?0:.28f+(Min(steps,index)-1)*.315f;
            Vector3 Contact(int s,bool hand){
                // Opposite hand and foot move as a pair. Lift the toe out
                // from the ladder before setting the arch down on the bar.
                float clock=Clamp(step+(hand?.19f:0),0,steps+1);
                int parity=(s>0)^hand?1:0;
                int start=FloorToInt((clock-parity)*.5f)*2+parity;
                float phase=Phase(clock-start,.04f,.94f);
                float a=Run(start-1),b=Run(start+1);

                float lift=Sin(PI*phase)*Clamp01((b-a)*8);
                float at=Lerp(a,b,phase);
                if(hand)at=Min(.28f+Floor((length-.28f)/.315f)*.315f,
                    at+1.26f-.035f*(1-Phase(at,0,.28f)));
                return foot+ray*at-along*(s*(hand?.279f:.141f))
                    -face*((hand?.018f:.054f)+lift*.107f)+up*(hand?0:.029f+lift*.073f);
            }
            var l=Contact(-1,false);var rightFoot=Contact(1,false);
            var mean=(l+rightFoot)*.5f;
            float shift=Clamp((l.y-rightFoot.y)*.187f,-.071f,.071f);
            var startPoint=Vector3.Lerp(stance,foot-face*.31f,Phase(t,17,25));
            var ground=Vector3.Lerp(foot-face*.31f,safe-along*.48f,turn);
            if(t>=73)startPoint=Vector3.Lerp(ground,stance,Phase(t,82,90));
            var hips=Vector3.Lerp(startPoint,mean-face*.282f-along*shift,on);
            float crouch=sit*(1-Phase(t,81,83));
            float walk=t<28?Phase(t,17,25):t<81?turn:Phase(t,82,90);
            float stride=Sin(walk*PI*6)*Sin(walk*PI);
            float sink=.055f+on*(.138f+.41f*Abs(l.y-rightFoot.y))+.414f*crouch+.09f*Sin(take*PI);
            float lean=9+on*17+13*crouch;
            Vector3 Boot(int s)=>Vector3.Lerp(hips+right*(s*.154f)+heading*(s*(stride*.24f+.125f*crouch))
                +up*(.113f*Max(0,s*stride)),s<0?l:rightFoot,on);
            Vector3 Reach(int s){
                var rest=hips+right*(s*.276f)+up*(.891f-sink)+heading*(.173f-s*.18f*stride);
                var hand=Vector3.Lerp(rest,Contact(s,true),on);
                float help=Phase(t,43,46)*(1-Phase(t,48,51));
                if(s>0)hand=Vector3.Lerp(hand,hips+up*1.13f+right*.428f+face*.185f,help);
                return Vector3.Lerp(hand,hips+up*(.94f-sink)-heading*.24f+right*(s*.29f),
                    Phase(t,73,74)*(1-Phase(t,79,81)));
            }
            Responder(g,true,hips,heading,stride,sink,lean,Reach(-1),Reach(1),
                leftBoot:Boot(-1),rightBoot:Boot(1),ladder:true);
            if(t<44)WindowResident(g,r,c,t);
            else if(t>=82)Casualty(g,safe,along,c);
            else {
                // Anchor the seat and both shoulder holds to the same moving
                // torso. The passenger clears the outside rail during transfer.
                var back=rescuePose.Torso(new Vector3(0,1.067f,-.389f));
                var shoulderL=rescuePose.Torso(new Vector3(-.159f,1.431f,.074f));
                var shoulderR=rescuePose.Torso(new Vector3(.159f,1.431f,.074f));
                var resident=view.streetLibrary.Citizen(StreetActor.Look(c),c.Id);
                float scale=c.Age<12?.73f:1;
                float h=resident.material.GetFloat("_Height")*scale;
                float sideArc=Sin(PI*take);
                var sill=top-face*.258f+up*(.091f*h-.217f);
                var pickup=Vector3.Lerp(sill,back,take)+right*(.716f*sideArc)+up*(.162f*sideArc);
                var seat=Vector3.Lerp(pickup,safe+up*(.169f*scale),sit);
                float hold=take*(1-sit);
                float swing=Sin(step*PI+.55f)*on;
                var sitRotation=Quaternion.LookRotation(heading,up)*Quaternion.Euler(-90*lay,180*(1-take),0);
                rescuePose.Supported(resident,seat,sitRotation,scale,6+hold*(18+2*swing)-6*lay,hold*(24+4*swing));
                for(int s=-1;s<=1;s+=2){
                    float thigh=Lerp(56+8*s*swing,83,sit)*(1-lay);
                    float calf=Lerp(-11+6*s*swing,85,Phase(sit,0,.77f))*(1-lay);
                    rescuePose.FoldLeg(s,thigh,calf,hold*11);
                    var lowered=seat+sitRotation*new Vector3(s*.229f,-.025f,.128f)*scale;
                    var support=s<0?shoulderL:shoulderR;
                    var reach=Vector3.Lerp(sill+along*(s*.27f)+up*(s<0?.04f:.83f)-face*.19f,
                        support,Phase(t,44,49.8f));
                    rescuePose.Hand(s,Vector3.Lerp(reach,lowered,Phase(t,76.8f,79.7f)));
                }
                if(t>=48.2f&&t<79.5f){
                    var webbing=C(0xee6722);
                    var middle=rescuePose.Torso(new Vector3(0,.641f,-.132f)*(h/scale));
                    for(int s=-1;s<=1;s+=2){
                        var seam=rescuePose.Torso(new Vector3(s*.072f,.739f,-.12f)*(h/scale));
                        var strap=rescuePose.Torso(new Vector3(s*.095f,.567f,-.104f)*(h/scale));
                        g.Beam(middle,seam,.039f,webbing);
                        g.Beam(middle,strap,.039f,webbing);
                        var belt=seat+right*(s*.196f*scale)-heading*.107f;
                        var anchor=s<0?shoulderL:shoulderR;
                        g.Beam(strap,belt,.048f,webbing);
                        g.Beam(belt,anchor,.052f,webbing);
                        g.Beam(belt,seat-up*.127f,.052f,webbing);
                    }
                }
                rescuePose.Draw(cam,c.Id);
            }
        }

        // The ground and mattress use the same resting pose as the end of
        // the ladder handoff, so there is no flip on the final frame.
        void Casualty(Geo g,Vector3 origin,Vector3 axis,Citizen patient){
            var body=view.streetLibrary.Citizen(StreetActor.Look(patient),patient.Id);
            float size=patient.Age<12?.73f:1;
            var hip=origin+Vector3.up*(.169f*size);
            var rotation=Quaternion.LookRotation(Vector3.up,axis);
            rescuePose.Supported(body,hip,rotation,size,0,0);
            for(int s=-1;s<=1;s+=2)
                rescuePose.Hand(s,hip+rotation*new Vector3(.229f*s,-.025f,.128f)*size);
            rescuePose.Draw(cam,patient.Id);
        }

    }
}
