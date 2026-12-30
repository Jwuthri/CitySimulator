using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;
using static Haven.RescueHardware;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Rounded vinyl pads, with a rolled seam between the upper and lower halves.
        static void Pad(Geo g,Vector3 center,Vector3 f,Vector3 r,float width,float length,float height,Color32 color){
            float Power(float x)=>Sign(x)*Pow(Abs(x),.38f);
            Vector3 Surface(int i,int j){
                float lat=PI*(j/8f-.5f),lon=PI*i/12;
                return center+Vector3.up*(Power(Sin(lat))*height)
                    +(r*(Power(Sin(lon))*width)+f*(Power(Cos(lon))*length))*Power(Max(0,Cos(lat)));
            }
            for(int i=0;i<24;i++){
                var a=Surface(i,0);var b=Surface(i+1,0);
                for(int j=1;j<=8;j++){
                    var c=Surface(i+1,j);var d=Surface(i,j);
                    g.Quad(a,b,c,d,color);a=d;b=c;
                }
            }
        }

        // Taper the quilt around the shins. Each strip shares the same
        // pleated cross section as the two retaining straps.
        static void Quilt(Geo g,Vector3 bed,Vector3 f,Vector3 right){
            Vector3 Sew(float a,float t,float offset){
                float fold=.008f*Sin(21*a+5*t)+.006f*Sin(33*t-3*a);
                return bed+f*(.164f-t*1.018f)+right*(Sin(a)*(.297f-.048f*t+offset))
                    +Vector3.up*(.271f+Cos(a)*(.246f-.044f*t+offset+fold));
            }
            for(int i=0;i<16;i++){
                float a=(i-8)*.245f,b=a+.245f;
                for(int j=0;j<20;j++){
                    float u=j*.05f,v=u+.05f;
                    var c=j==0||j==19?C(0x97cada):C(0x4288a2);
                    g.Quad(Sew(a,u,0),Sew(b,u,0),Sew(b,v,0),Sew(a,v,0),c);
                }
                for(int j=0;j<2;j++){
                    float t=.133f+j*.588f;
                    g.Quad(Sew(a,t,.009f),Sew(b,t,.009f),Sew(b,t+.068f,.009f),Sew(a,t+.068f,.009f),C(0x152635));
                }
            }
        }

        Vector3 LitterDestination(StreetActor unit,Citizen person,Vector3 apron,Vector3 r,bool bay){
            var destination=sim.Geometry.Doorstep(unit.VisitLot,sim.Frontage(unit.VisitLot));
            if(!bay&&wallet.civic.rescue.Today(wallet.Day)&&person.Id==wallet.civic.rescue.resident)
                RescuePoints(person.Home,out _,out _,out _,out destination);
            else{
                destination.y=.142f;
                if((destination-apron).sqrMagnitude<9)destination=apron+r*5.3f;
                if(bay){
                    var entrance=Footprint.At(unit.VisitLot,tiles[unit.VisitLot]).Center-r*4.6f;
                    entrance.y=destination.y;
                    if(Vector3.Dot(entrance-destination,r)>0)destination=entrance;
                }
            }
            return destination;
        }

        static void LoadingBay(Geo g,Vector3 rear,Vector3 f,Vector3 r,float yaw){
            var lining=C(0xbdcdd6);var steel=C(0x81929f);var trim=C(0x27394b);
            var up=Vector3.up;
            void Panel(float x,float y,float z,float w,float h,float d,Color32 c)=>
                g.Box(rear+r*x+up*y+f*z,new Vector3(w,h,d),c,yaw);
            Panel(0,1.293f,2.739f,1.394f,1.44f,.066f,trim);
            Panel(0,1.3f,2.69f,1.373f,1.4f,.064f,lining);
            Panel(0,1.72f,2.65f,.74f,.43f,.035f,trim);
            Panel(0,.599f,1.39f,1.52f,.106f,3.12f,trim);
            Panel(0,1.983f,1.39f,1.359f,.039f,2.729f,lining);
            Panel(0,.701f,1.274f,.842f,.071f,2.98f,steel);
            for(int s=-1;s<=1;s+=2){
                Panel(s*.687f,1.27f,1.401f,.036f,1.435f,2.716f,lining);
                Panel(s*.355f,.775f,1.24f,.047f,.095f,2.935f,C(0xffba29));
                Panel(s*.24f,.762f,1.24f,.066f,.052f,2.935f,trim);
                Panel(s*.412f,1.952f,1.24f,.092f,.015f,2.28f,C(0xedfaff,215));
                Panel(s*.61f,.873f,1.44f,.269f,.453f,2.3f,steel);
                Panel(s*.61f,1.129f,1.44f,.272f,.086f,2.32f,C(0x28627b));
                for(int j=0;j<4;j++){
                    Panel(s*.61f,1.762f,.566f+j*.573f,.165f,.386f,.548f,steel);
                    Panel(s*.528f,1.763f,.566f+j*.573f,.021f,.36f,.533f,lining);
                    Panel(s*.509f,1.662f,.566f+j*.573f,.021f,.032f,.132f,trim);
                }
            }
        }

        // Each axle rotates on its own pivot after the head rollers take
        // the weight. The ground end remains planted during the rail lift.
        static void CotFrame(Geo g,Vector3 bed,Vector3 f,Vector3 r,float height,float travel,float rail){
            var steel=C(0xb4c9d2);var yellow=C(0xf9b520);var black=C(0x142735);
            var up=Vector3.up;
            var pushBar=bed-f*1.115f;
            Tube(g,pushBar-r*.393f,pushBar+r*.393f,.025f,black,12);
            for(int s=-1;s<=1;s+=2){
                var side=bed+r*(s*.326f);
                Tube(g,side-f*1.164f,side+f*1.164f,.025f,steel);
                var guard=up*(.028f+.245f*rail)+f*((1-rail)*.247f);
                Tube(g,side+guard-f*.44f,side+guard+f*.44f,.023f,yellow);
                var roller=bed+r*(s*.24f)+f*.93f-up*.102f;
                Tube(g,roller-r*.033f,roller+r*.033f,.063f,black,16);
                for(int j=-1;j<=1;j+=2){
                    var joint=side+f*(j*.437f);
                    Tube(g,joint,joint+guard,.021f,steel);
                    Tube(g,side+f*(j*.97f),side+f*(j*1.158f),.029f,black);
                    float fold=j>0?Phase(travel,-.873f,-.588f):Phase(travel,-.213f,.306f);
                    float drop=height-.089f;
                    float angle=Asin(Clamp01((drop-.067f)/.81f));
                    float pivot=Lerp(angle,.093f,fold);
                    var axle=side-r*(s*(j>0?.051f:.132f))+f*(j*.747f)-up*.064f;
                    var wheel=axle-(up*Sin(pivot)+f*(j*Cos(pivot)))*.81f;
                    var hinge=Vector3.Lerp(axle,wheel,.51f);
                    Tube(g,axle,wheel,.024f,yellow);
                    Tube(g,side-f*(j*.284f)-up*.041f,hinge,.017f,steel);
                    Tube(g,axle-r*.039f,axle+r*.039f,.041f,black);
                    Tube(g,wheel-r*.027f,wheel+r*.027f,.085f,black,16);
                    Tube(g,wheel-r*.031f,wheel+r*.031f,.047f,steel);
                    Tube(g,wheel-r*.039f,wheel+r*.039f,.024f,black);
                }
            }
        }

        void Paramedics(Geo g,StreetActor unit,Citizen person,float minute){
            var v=person.Visit;
            bool bay=minute>=v.AtBay;
            float t=(minute-(bay?v.AtBay:v.AtScene))*60;
            float left=((bay?v.Arrival:v.LeaveScene)-minute)*60;
            var f=unit.Forward;var r=Vector3.Cross(Vector3.up,f);var up=Vector3.up;
            var rear=unit.Position-f*2.69f;
            float yaw=Heading(f);
            var dark=C(0x203343);var white=C(0xf2f4e9);var orange=C(0xef542e);
            float cab=Phase(t,0,.65f)*(1-Phase(t,2.45f,3.3f));
            if(!bay)cab+=Phase(left,0,.7f)*(1-Phase(left,2.45f,3.3f));
            float move=Transit.DoorTime(v,minute);
            float doors=Transit.RearDoors(move);
            if(doors>0)LoadingBay(g,rear,f,r,yaw);
            for(int s=-1;s<=1;s+=2){
                if(cab>0){
                    var hinge=unit.Position+f*1.769f+r*(s*.88f);
                    float swing=-s*70*cab;
                    var door=hinge-Quaternion.AngleAxis(swing,up)*f*.472f;
                    CabDoor(g,door,yaw+swing,false);
                    g.Box(unit.Position+f*1.246f+r*(s*.878f)+up*1.126f,new Vector3(.024f,1.2f,.876f),dark,yaw);
                }
                if(doors>0){
                    var hinge=rear+r*(.782f*s);
                    float swing=-s*116*doors;
                    var wide=Quaternion.AngleAxis(swing,up)*r*s;
                    var door=hinge-wide*.39f;
                    g.Box(door+up*1.298f,new Vector3(.779f,1.526f,.067f),white,yaw+swing);
                    g.Box(door+up*1.627f,new Vector3(.666f,.64f,.071f),dark,yaw+swing);
                    g.Box(door+up*1.627f,new Vector3(.594f,.571f,.074f),C(0x465766),yaw+swing);
                    g.Box(door+up*.897f,new Vector3(.779f,.418f,.072f),orange,yaw+swing);
                    for(int j=-1;j<=1;j+=2)
                        g.Box(door+wide*(j*.195f)+up*(.897f+j*.104f),new Vector3(.39f,.208f,.076f),C(0xefff53),yaw+swing);
                    g.Box(door-wide*.244f+up*1.213f,new Vector3(.174f,.054f,.109f),dark,yaw+swing);
                }
            }

            // Run the same docking sequence backwards at the hospital.
            // Two short holds separate wheel release, rail contact and latch.
            var apron=rear-f*1.79f;
            var destination=LitterDestination(unit,person,apron,r,bay);
            float reach=Phase(move,17,bay?54:34);
            var spot=Vector3.Lerp(apron,destination,reach);
            float travel=1.246f-1.42f*Phase(move,6.25f,9.17f)
                -.671f*Phase(move,9.35f,10.94f)-.945f*Phase(move,11.24f,13.9f);
            float railLift=1-Phase(move,12.06f,13.82f);
            float lower=bay?0:Phase(t,33.3f,35.45f)*(1-Phase(t,40.3f,42.6f));
            float pick=bay?1:Phase(t,35.6f,37.24f);
            float across=bay?1:Phase(t,37.24f,39.24f);
            float settle=bay?1:Phase(t,39.26f,40.3f);
            float tend=bay?0:Phase(t,43,47)*Phase(left,37,42);
            // Park alongside the patient until both attendants have lifted.
            var offset=bay?Vector3.zero:-r*.714f;
            var patientPoint=destination+offset*across;
            spot+=offset*reach;
            var cart=spot+f*(travel+1.79f);
            float bedHeight=.81f+.14f*railLift-.488f*lower;
            var bed=cart+up*bedHeight;
            if(!bay&&t<40.3f){
                var support=Vector3.Lerp(patientPoint+up*(.594f*pick),bed+up*.153f,settle);
                Casualty(g,support,f,person);
            }
            if(move>4.4f){
                Pad(g,bed,f,r,.345f,1.016f,.047f,C(0xf4b933));
                Pad(g,bed+up*.091f,f,r,.316f,.983f,.068f,C(0xe9f5f7));
                Pad(g,bed+up*.169f+f*.727f,f,r,.226f,.208f,.08f,C(0xc2dce5));
                CotFrame(g,bed,f,r,bedHeight,travel,1-lower);
                if(bay||t>=40.3f){
                    Casualty(g,bed+up*.153f,f,person);
                    Quilt(g,bed,f,r);
                }
            }
            if(tend>0){
                var kit=spot-r*.51f-f*.79f+up*.17f;
                g.Box(kit,new Vector3(.31f,.301f,.428f),orange,yaw);
                g.Box(kit+up*.12f,new Vector3(.322f,.062f,.442f),white,yaw);
                var monitor=bed-f*.78f+up*.389f;
                g.Box(monitor,new Vector3(.413f,.364f,.184f),dark,yaw);
                for(int j=-1;j<=1;j+=2){
                    var screen=monitor+f*(j*.104f);
                    g.Box(screen,new Vector3(.332f,.226f,.033f),C(0x092333),yaw);
                    for(int k=0;k<8;k++){
                        float pulse=Abs(k-Repeat(t*5,8));
                        g.Box(screen+r*(k-3.5f)*.036f,new Vector3(.035f,pulse<.62f?.142f:.026f,.041f),C(0x5bfbb6,145),yaw);
                    }
                }
            }
            for(int s=-1;s<=1;s+=2){
                if(move<.42f)continue;
                float step=Phase(move,.42f,2.36f);
                var seat=unit.Position+f*1.38f+r*(s*.78f)+up*.52f;
                var outside=unit.Position+f*1.26f+r*(s*1.49f);
                var back=rear+r*(s*1.385f)-f*.859f;
                float round=Phase(move,2.36f,4.81f);
                var walk=Vector3.Lerp(Vector3.Lerp(seat,outside,step),back,round);
                float push=Phase(move,4.84f,6.56f);
                float escort=Phase(move,13.96f,17);
                // Work in tandem at the foot end. Once clear of the vehicle
                // the guide walks around the side to the head of the cot.
                var dock=cart-f*1.498f+r*(s*.349f);
                var escortPos=cart+f*(s*1.365f);
                var bearer=Vector3.Lerp(dock,escortPos,escort);
                if(s>0)bearer+=r*(.765f*Sin(PI*escort));
                float assist=bay?0:Phase(t,34,35.63f)*(1-Phase(t,40.16f,41.95f));
                var liftPoint=patientPoint+f*(s*.984f);
                bearer=Vector3.Lerp(bearer,liftPoint,assist);
                bearer=Vector3.Lerp(bearer,spot+r*(s*.679f)+f*(s*.354f),tend);
                var pose=Vector3.Lerp(walk,bearer,push);
                var toward=Vector3.Lerp(cart,patientPoint,assist)-bearer;toward.y=0;
                var face=Vector3.Slerp(r*s,-f,round);
                face=Quaternion.AngleAxis(DeltaAngle(Heading(face),Heading(toward))*push,up)*face;
                var side=Vector3.Cross(up,face);
                // Accumulate steps by distance, not elapsed time. Feet stop
                // when the wheels pause and move backwards during unloading.
                float route=round*5.2f+push*1.14f+(1.246f-travel)+escort*(s>0?3.28f:.4f)
                    +reach*(destination+offset-apron).magnitude;
                float gait=Max(Max(Sin(PI*round),Sin(PI*push)),Max(Sin(PI*escort),Sin(PI*reach)));
                gait=Max(gait,Max(Sin(PI*Phase(move,6.25f,9.17f)),Sin(PI*Phase(move,9.35f,10.94f))));
                gait=Max(gait,Sin(PI*Phase(move,11.24f,13.9f)));
                gait=Clamp01(gait*2.8f);
                float stride=Sin(route*PI/.468f)*gait;
                float crouch=Max(lower*(1-.53f*pick*assist),tend*(.155f+.052f*Sin(t*1.45f+s)));
                float sink=.047f+.47f*crouch+.039f*Abs(stride);
                float lean=6+9*push*(1-escort)+37*crouch;
                float doorReach=Sin(PI*Phase(move,4.22f,6.19f));
                Vector3 Hand(int j){
                    var rest=pose+up*.856f+side*(j*.284f)-face*(j*stride*.251f);
                    if(j==s)rest=Vector3.Lerp(rest,rear+r*(s*.85f)-f*(.59f*doors)+up*1.211f,doorReach);
                    var grip=j==s?bed-f*1.006f+r*(s*.343f):bed-f*1.115f+r*(s*.124f);
                    var end=bed+f*(s*1.098f)-r*(j*s*.312f);
                    if(s>0){
                        var rail=bed+r*.326f+f*(Lerp(-.893f,.893f,escort)+j*.159f);
                        grip=Vector3.Lerp(grip,rail,Phase(escort,0,.26f));
                        grip=Vector3.Lerp(grip,end,Phase(escort,.73f,1));
                    }else grip=Vector3.Lerp(grip,end,escort);
                    var patient=patientPoint+up*(.159f+.565f*pick-.125f*settle)
                        +f*(s*.607f)-r*(j*s*.169f);
                    grip=Vector3.Lerp(grip,patient,assist);
                    grip=Vector3.Lerp(grip,bed+up*(.376f+.044f*Sin(t*2.4f+j))+f*(s*.326f+j*.14f),tend);
                    return Vector3.Lerp(rest,grip,Phase(move,5.53f,6.47f));
                }
                var direction=reach>0?(destination+offset-apron).normalized:-f;
                if(move<6)direction=Vector3.Lerp(-f,-r*s,push);
                if(s>0&&escort>0&&escort<1)direction=(f+r*Cos(PI*escort)).normalized;
                Vector3 Sole(int j){
                    float phase=Repeat(route/.468f+(j>0?1:0),2);
                    float foot=phase<1?.5f-phase:Phase(phase,1,2)-.5f;
                    float lift=phase<1?0:Sin((phase-1)*PI);
                    return pose+side*(j*(.136f+.037f*crouch))
                        +(direction*(foot*.468f)+up*(lift*.081f))*gait;
                }
                Responder(g,false,pose,face,stride,sink,lean,Hand(-1),Hand(1),
                    partner:s<0,leftBoot:Sole(-1),rightBoot:Sole(1));
            }
        }
    }
}
