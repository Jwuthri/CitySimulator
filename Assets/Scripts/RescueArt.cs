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
            var chest=top+outwards*.24f+Vector3.up*.36f;
            int style=StreetActor.Look(c);
            var coat=TransitModels.Jacket(style);
            g.Box(chest,new Vector3(.42f,.64f,.3f),coat,yaw);
            PatientHead(g,chest+Vector3.up*.42f,style,yaw);
            for(int s=-1;s<=1;s+=2){
                var shoulder=chest+along*(s*.23f)+Vector3.up*.19f;
                var hand=shoulder+outwards*.27f+Vector3.up*(s<0?-.47f:.44f)+along*(s<0?0:.22f*Sin(time*4));
                g.Beam(shoulder,hand,.128f,coat);
                g.Box(hand,Vector3.one*.13f,TransitModels.Complexion(style),yaw);
            }
        }

        static void PatientHead(Geo g,Vector3 head,int style,float yaw){
            g.Box(head,new Vector3(.252f,.29f,.255f),TransitModels.Complexion(style),yaw);
            g.Box(head+Vector3.up*.122f,new Vector3(.268f,.103f,.27f),style==7?C(0xc6c6bb):C(0x42302b),yaw);
        }

        void LadderRescue(Geo g,FireRescue r,Citizen c,float t,Vector3 stance){
            RescuePoints(r.home,out var foot,out var top,out var along,out var safe);
            var up=Vector3.up;
            var face=Vector3.Cross(up,along);
            var steel=C(0xd3dee3);var black=C(0x18202a);
            var navy=C(0x233344);var band=C(0xe3f747,46);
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
            var climb=Vector3.Lerp(basePose,top-up*.84f-face*.39f,height);
            var ground=Vector3.Lerp(foot-face*.26f,safe+face*.58f,Phase(t,73,78));
            if(t>73)climb=Vector3.Lerp(ground,stance,Phase(t,81,91));
            float stride=Sin(height*Max(3,span.magnitude-.8f)*PI/.315f);
            float yaw=Heading(face);
            var chest=climb+up*(1.19f-.24f*Sin(PI*Phase(t,76,82)));
            g.Box(chest,new Vector3(.49f,.64f,.35f),navy,yaw);
            g.Box(chest-up*.215f,new Vector3(.506f,.077f,.362f),band,yaw);
            g.Box(chest+up*.1f,new Vector3(.506f,.058f,.362f),band,yaw);
            g.Cylinder(chest+up*.306f,.149f,.3f,black,10);
            g.Cylinder(chest+up*.51f,.231f,.048f,C(0xffbd28,32),12);
            g.Cylinder(chest+up*.555f,.186f,.153f,C(0xffbd28,32),12,.112f);
            float onRungs=Phase(t,26,29)*(1-Phase(t,72,74));
            for(int s=-1;s<=1;s+=2){
                var boot=climb+along*(s*.148f)+up*(.094f+.285f*Max(0,stride*s))+face*(.21f*onRungs);
                var hip=chest-up*.3f+along*(s*.13f);
                var knee=Vector3.Lerp(hip,boot,.53f)+face*.205f;
                g.Box(boot,new Vector3(.184f,.177f,.32f),black,yaw);
                g.Beam(hip,knee,.182f,navy);g.Beam(knee,boot,.165f,navy);
                g.Beam(Vector3.Lerp(knee,boot,.51f),Vector3.Lerp(knee,boot,.68f),.178f,band);
                var shoulder=chest+up*.22f+along*(s*.224f);
                var hand=shoulder+face*(.32f+.22f*onRungs)+up*Lerp(-.35f,.093f-.18f*stride*s,onRungs);
                var elbow=Vector3.Lerp(shoulder,hand,.46f)-up*.16f+along*(s*.077f);
                g.Beam(shoulder,elbow,.144f,navy);g.Beam(elbow,hand,.13f,navy);
                g.Box(hand,Vector3.one*.157f,black,yaw);
            }
            if(t<48)WindowResident(g,r,c,t);
            else{
                var carry=Vector3.Lerp(top+up*.44f,chest-face*.41f+up*.17f,Phase(t,48,51));
                float lower=Phase(t,76,81);
                Casualty(g,Vector3.Lerp(carry,safe,lower),along,c,1-lower);
            }
        }

        // Origin at the mattress, or on the ground before the litter arrives.
        static void Casualty(Geo g,Vector3 origin,Vector3 axis,Citizen patient,float overShoulder=0){
            int style=StreetActor.Look(patient);
            float yaw=Heading(axis);
            var side=Vector3.Cross(Vector3.up,axis);
            var coat=TransitModels.Jacket(style);
            float h=patient.Age<12?.73f:1;
            var p=origin+Vector3.up*.156f;
            var bend=Vector3.down*overShoulder*h;
            PatientHead(g,p+axis*(.696f*h)+Vector3.up*.027f+bend*.13f,style,yaw);
            g.Box(p+axis*(.225f*h)+bend*.043f,new Vector3(.403f,.294f,.636f*h),coat,yaw);
            for(int s=-1;s<=1;s+=2){
                var arm=p+side*(s*.228f)+axis*.43f*h;
                var hand=p+side*(s*.249f)-axis*.142f*h+overShoulder*axis*.69f*h+bend*.61f;
                g.Beam(arm,hand,.124f,coat);
                g.Box(hand,Vector3.one*.13f,TransitModels.Complexion(style),yaw);
                var ankle=p+side*(s*.103f)-axis*((.765f-.12f*overShoulder)*h)+bend*.42f;
                var knee=p+side*(s*.109f)-axis*.393f*h+bend*.06f;
                g.Beam(p+side*(s*.109f),knee,.181f,C(0x33475a));
                g.Beam(knee,ankle,.164f,C(0x33475a));
                g.Box(ankle+Vector3.up*.048f,new Vector3(.167f,.261f,.16f),C(0x212b32),yaw);
            }
        }
    }
}
