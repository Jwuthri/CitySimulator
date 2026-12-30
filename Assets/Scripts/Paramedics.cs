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
            float doors=Phase(t,5,6.3f)*(1-Phase(t,12,13)+Phase(13-left,0,1.4f));
            doors=Clamp01(doors)*(1-Phase(6-left,0,1.3f));
            if(bay)doors=Phase(t,5,6.3f)*(1-Phase(t,14,16));
            if(doors>0){
                g.Box(rear+up*1.308f,new Vector3(1.545f,1.526f,.048f),C(0x0e151e),yaw);
                g.Box(rear+up*.924f-f*.039f,new Vector3(1.509f,.078f,.117f),C(0x8f9ead),yaw);
            }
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
                    float swing=-s*106*doors;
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

            // Both bearers share the litter transform. Its legs fold only
            // after the front rollers have reached the loading rail.
            var apron=rear-f*1.52f;
            var destination=LitterDestination(unit,person,apron,r,bay);
            float depart=bay?0:Phase(36-left,0,22);
            float approach=Phase(t,12,bay?54:32);
            float reach=approach-depart;
            var spot=Vector3.Lerp(apron,destination,reach);
            float deploy=Phase(t,7,12)*(bay?1:Phase(left,7,12));
            var cart=spot+f*((1-deploy)*2.83f);
            float lift=bay?1:Phase(t,33,37);
            bool loaded=bay||t>=35;
            float bedHeight=Lerp(.972f,.81f,deploy)-.48f*reach*(1-lift);
            var bed=cart+up*bedHeight;
            if(!bay&&!loaded)Casualty(g,destination+up*(.342f*lift),f,person);
            if(deploy>0&&left>0){
                var alloy=C(0xa9bfc8);var yellow=C(0xf4b933);
                Pad(g,bed,f,r,.345f,1.016f,.047f,yellow);
                Pad(g,bed+up*.091f,f,r,.316f,.983f,.068f,C(0xe9f5f7));
                Pad(g,bed+up*.169f+f*.727f,f,r,.226f,.208f,.08f,C(0xc2dce5));
                for(int s=-1;s<=1;s+=2){
                    var side=bed+r*(s*.326f);
                    Tube(g,side-f*1.164f,side+f*1.164f,.025f,alloy);
                    Tube(g,side+up*.26f-f*.44f,side+up*.26f+f*.44f,.023f,yellow);
                    for(int j=-1;j<=1;j+=2){
                        var joint=side+f*(j*.437f);
                        Tube(g,joint,joint+up*.26f,.021f,alloy);
                        Tube(g,side+f*(j*.97f),side+f*(j*1.158f),.029f,dark);
                        var wheel=side+f*(j*.715f)-up*((bedHeight-.089f)*deploy);
                        Tube(g,side-f*(j*.589f),wheel,.024f,yellow);
                        Tube(g,wheel-r*.027f,wheel+r*.027f,.085f,C(0x16202c),16);
                        Tube(g,wheel-r*.031f,wheel+r*.031f,.047f,alloy);
                        Tube(g,wheel-r*.039f,wheel+r*.039f,.024f,dark);
                    }
                }
                if(loaded){
                    Casualty(g,bed+up*.153f,f,person);
                    Quilt(g,bed,f,r);
                }
            }
            // During the scheduled on-site interval the pair work alongside
            // the patient. Return to the handles before wheeling away.
            float tend=bay?0:Phase(t,39,44)*Phase(left,38,43);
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
                float move=bay?t:Min(t,left);
                if(move<.42f)continue;
                float step=Phase(move,.42f,2.36f);
                var seat=unit.Position+f*1.38f+r*(s*.78f)+up*.52f;
                var outside=unit.Position+f*1.26f+r*(s*1.49f);
                var back=rear+r*(s*1.47f)-f*.65f;
                float round=Phase(move,2.36f,5.9f);
                var pose=Vector3.Lerp(Vector3.Lerp(seat,outside,step),back,round);
                float carry=Phase(move,6,12);
                // Stand at either end on the pavement, then flank the back
                // doors to avoid walking through the ambulance while loading.
                var bearer=Vector3.Lerp(apron+r*(s*.66f)-f*.11f,spot+f*(s*1.33f),Phase(reach,0,.54f));
                bearer=Vector3.Lerp(bearer,spot+r*(s*.673f)+f*(s*.354f),tend);
                pose=Vector3.Lerp(pose,bearer,carry);
                var face=Vector3.Slerp(r*s,-f,round);
                face=Vector3.Slerp(face,(cart-pose).normalized,carry);
                face.y=0;face.Normalize();
                float stride=Sin((move+3*s)*7.7f)*Max(Sin(PI*round),Max(Sin(PI*reach),Sin(PI*carry)));
                float kneel=reach*(1-lift)+tend*(.11f+.09f*Sin(t*1.45f+s));
                var grip=Vector3.Lerp(bed+f*(s*1.09f),bed+up*(.38f+.046f*Sin(t*2.4f))+f*(s*.326f),tend);
                var side=Vector3.Cross(up,face);
                var handle=Vector3.Lerp(cart+r*(s*.325f)+up*bedHeight,grip,Phase(reach,0,.54f));
                handle=Vector3.Lerp(handle,grip,tend);
                Vector3 Hand(int j){
                    var spacing=Vector3.Lerp(f*(j*.205f),r*(j*.306f*(Vector3.Dot(side,r)<0?-1:1)),Phase(reach,0,.54f));
                    var rest=pose+up*.856f+side*(j*.284f)-face*(j*stride*.251f);
                    return Vector3.Lerp(rest,handle+spacing,carry);
                }
                Responder(g,false,pose,face,stride,.033f+.374f*kneel,4+32*kneel,
                    Hand(-1),Hand(1),partner:s<0);
            }
        }
    }
}
