using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class Mayor
    {
        MaterialPropertyBlock medicPose;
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
            if(doors>0)g.Box(rear+up*1.51f,new Vector3(1.76f,1.56f,.07f),dark,yaw);
            for(int s=-1;s<=1;s+=2){
                if(cab>0){
                    var hinge=unit.Position+f*2.33f+r*(s*.975f);
                    float swing=-s*70*cab;
                    var door=hinge-Quaternion.AngleAxis(swing,up)*f*.63f;
                    g.Box(door+up*.956f,new Vector3(.075f,.81f,1.24f),white,yaw+swing);
                    g.Box(door+up*1.098f,new Vector3(.086f,.19f,1.25f),orange,yaw+swing);
                    g.Box(door+up*1.66f,new Vector3(.061f,.594f,1.24f),C(0x284358),yaw+swing);
                }
                if(doors>0){
                    var hinge=rear+r*(.89f*s);
                    float swing=-s*106*doors;
                    var door=hinge-Quaternion.AngleAxis(swing,up)*r*(s*.435f);
                    g.Box(door+up*1.51f,new Vector3(.87f,1.55f,.052f),white,yaw+swing);
                    g.Box(door+up*1.86f,new Vector3(.69f,.61f,.065f),dark,yaw+swing);
                    g.Box(door+up*1.11f,new Vector3(.87f,.21f,.064f),orange,yaw+swing);
                }
            }

            // Both bearers share the litter transform. Its legs fold only
            // after the front rollers have reached the loading rail.
            var apron=rear-f*1.52f;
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
            int patientStyle=StreetActor.Look(person);
            if(!bay&&!loaded)Casualty(g,destination+up*(.342f*lift),f,person);
            if(deploy>0&&left>0){
                var alloy=C(0xa9bfc8);var yellow=C(0xf4b933);
                g.Box(bed,new Vector3(.688f,.108f,2.03f),yellow,yaw);
                g.Box(bed+up*.094f,new Vector3(.63f,.103f,1.964f),C(0xe9f5f7),yaw);
                g.Box(bed+up*.174f+f*.727f,new Vector3(.47f,.089f,.368f),C(0xc2dce5),yaw);
                for(int s=-1;s<=1;s+=2){
                    var side=bed+r*(s*.326f);
                    g.Beam(side-f*1.164f,side+f*1.164f,.055f,alloy);
                    g.Beam(side+up*.26f-f*.44f,side+up*.26f+f*.44f,.047f,yellow);
                    for(int j=-1;j<=1;j+=2){
                        var joint=side+f*(j*.437f);
                        g.Beam(joint,joint+up*.26f,.043f,alloy);
                        var wheel=side+f*(j*.715f)-up*((bedHeight-.109f)*deploy);
                        g.Beam(side-f*(j*.589f),wheel,.047f,yellow);
                        g.Box(wheel,new Vector3(.073f,.163f,.151f),C(0x1a2634),yaw);
                    }
                }
                if(loaded){
                    Casualty(g,bed+up*.153f,f,person);
                    g.Box(bed+up*.35f-f*.361f,new Vector3(.528f,.271f,1.02f),C(0x69b5c4),yaw);
                    g.Box(bed+up*.486f-f*.324f,new Vector3(.538f,.035f,.105f),dark,yaw);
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
                // Use the textured responder on foot. Keep the two-hand
                // contact solver while kneeling and lifting the stretcher.
                if(carry<.01f&&step>.99f&&face.sqrMagnitude>.9f&&
                   (cam.transform.position-pose).sqrMagnitude<44*44){
                    var crew=view.streetLibrary[84];
                    int frame=round>.01f&&round<.99f?FloorToInt(Repeat(move*42+s*12,48)):-1;
                    medicPose??=new MaterialPropertyBlock();
                    medicPose.SetVector("_Stride",StreetModels.OnShift(StreetModels.Stride(frame),person.Id,84));
                    Graphics.DrawMesh(crew.near,Matrix4x4.TRS(pose,Quaternion.LookRotation(face),Vector3.one),
                        crew.material,0,cam,0,medicPose);
                }else Medic(g,pose,face,stride,kneel,grip,carry,patientStyle+s);
            }
        }

        static void Medic(Geo g,Vector3 feet,Vector3 f,float stride,float crouch,Vector3 grip,float carry,int style){
            var up=Vector3.up;var r=Vector3.Cross(up,f);
            float yaw=Heading(f);
            var navy=C(0x163748);var coat=C(0x00a29a);var band=C(0xe8f4ae,40);
            var gloves=C(0x6adefa);var black=C(0x13202a);
            var hip=feet+up*(.855f-.394f*crouch+.04f*Abs(stride));
            var chest=hip+up*.31f+f*(.044f+.165f*crouch);
            g.Box(chest,new Vector3(.462f,.607f,.316f),coat,yaw);
            g.Box(chest-up*.238f,new Vector3(.474f,.092f,.331f),navy,yaw);
            g.Box(chest+up*.015f,new Vector3(.474f,.066f,.326f),band,yaw);
            g.Box(chest+up*.183f-f*.162f,new Vector3(.19f,.055f,.013f),C(0xffffff),yaw);
            g.Box(chest+up*.183f-f*.162f,new Vector3(.055f,.19f,.013f),C(0xffffff),yaw);
            var head=chest+up*.478f;
            PatientHead(g,head,style&7,yaw);
            g.Box(head+f*.132f-up*.047f,new Vector3(.23f,.116f,.034f),C(0xc7edf0),yaw);
            for(int s=-1;s<=1;s+=2){
                var boot=feet+r*(s*.154f)+f*(s*.31f*stride)+up*(.084f+Max(0,s*stride)*.13f);
                var knee=(hip+boot)*.5f+f*(.108f+.261f*crouch)+r*(s*.095f);
                g.Box(boot,new Vector3(.175f,.177f,.318f),black,yaw);
                g.Beam(hip+r*(s*.11f),knee,.18f,navy);g.Beam(knee,boot,.16f,navy);
                g.Beam(Vector3.Lerp(knee,boot,.52f),Vector3.Lerp(knee,boot,.692f),.175f,band);
                var shoulder=chest+up*.192f+r*(s*.235f);
                var handle=Vector3.ClampMagnitude(grip+r*(s*.261f)-shoulder,.673f);
                var hand=shoulder+Vector3.Lerp(-up*.54f-f*(s*stride*.25f),handle,carry);
                var elbow=(shoulder+hand)*.5f+f*.065f-up*.093f;
                g.Beam(shoulder,elbow,.148f,coat);g.Beam(elbow,hand,.114f,navy);
                g.Box(hand,Vector3.one*.132f,gloves,yaw);
            }
        }
    }
}
