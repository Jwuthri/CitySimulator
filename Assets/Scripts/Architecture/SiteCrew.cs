using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    internal readonly partial struct SiteMachine
    {
        static readonly Color32 CrewBoot=C(0x292b30), CrewPants=C(0x304b60),
            CrewShirt=C(0x38616b), CrewVest=C(0xf57923), CrewTape=C(0xffe49a),
            CrewSkin=C(0xc68963), CrewHat=C(0xffbf29), CrewDark=C(0x303e45),
            CrewSteel=C(0x78868a), CrewWood=C(0xad7444);

        // Feet are in local coordinates. The hands follow the tool or load.
        static void CrewPerson(Geo g,float time,int job){
            bool working=job==1||job==2;
            float beat=time*(job==1?5.1f:3.3f);
            float step=job==0?Sin(time*3.2f):0;
            float bend=working?.34f:0;
            float hip=.88f-bend, shoulder=hip+.48f;
            float lean=working?.23f:0;
            var pelvis=V(0,hip,0);
            var chest=V(0,shoulder-.15f,lean*.65f);
            for(int s=-1;s<=1;s+=2){
                float leg=s*step*.17f;
                var foot=V(s*.115f,.085f,leg+.035f);
                var knee=V(s*.115f,hip*.51f,leg*.62f+(working?.18f:0));
                g.Box(foot,V(.155f,.145f,.32f),CrewBoot);
                g.Beam(foot+V(0,.05f,-.035f),knee,.132f,CrewPants);
                g.Beam(knee,pelvis+V(s*.11f,0,0),.151f,CrewPants);
            }
            g.Box(chest,V(.42f,.39f,.25f),CrewShirt);
            g.Box(chest+V(0,.014f,.001f),V(.438f,.28f,.27f),CrewVest);
            if(!g.low){
                for(int s=-1;s<=1;s+=2){
                    g.Box(chest+V(s*.125f,.03f,.145f),V(.035f,.28f,.022f),CrewTape);
                    g.Box(chest+V(s*.125f,.03f,-.145f),V(.035f,.28f,.022f),CrewTape);
                }
                g.Box(chest+V(0,-.081f,0),V(.452f,.043f,.284f),CrewTape);
            }
            var head=V(0,shoulder+.155f,lean+.018f);
            g.Cylinder(head-V(0,.105f,0),.112f,.205f,CrewSkin,g.low?5:8,.104f);
            g.Cylinder(head+V(0,.073f,0),.15f,.041f,CrewHat,g.low?5:10);
            g.Cylinder(head+V(0,.112f,0),.124f,.106f,CrewHat,g.low?5:10,.078f);
            if(job==2){
                g.Box(head+V(0,-.004f,.105f),V(.218f,.215f,.061f),CrewDark);
                g.Box(head+V(0,.031f,.14f),V(.139f,.069f,.025f),C(0x395766));
            }
            Vector3 hands;
            if(job==1){
                float lift=.5f-.5f*Cos(beat);
                hands=V(.10f,hip+.08f+lift*.64f,.48f-lift*.16f);
            }else if(job==2){
                hands=V(.13f,hip+.05f+.027f*Sin(beat*1.9f),.53f+.038f*Sin(beat*.63f));
            }else if(job==0){
                hands=V(0,hip+.22f,.35f);
            }else hands=V(0,hip+.18f,.26f);
            for(int s=-1;s<=1;s+=2){
                var sh=V(s*.205f,shoulder-.006f,lean);
                var hand=hands+V(s*.105f,0,0);
                var elbow=Vector3.Lerp(sh,hand,.48f)+V(s*.08f,-.15f,-.055f);
                g.Beam(sh,elbow,.119f,CrewShirt);
                g.Beam(elbow,hand,.101f,CrewShirt);
                g.Box(hand,V(.10f,.095f,.105f),CrewBoot);
            }
            if(job==3){
                g.Box(hands+V(0,.02f,.10f),V(.25f,.042f,.32f),CrewWood);
                g.Box(hands+V(0,.046f,.10f),V(.21f,.015f,.27f),C(0xded5b6));
            }
            if(job==0){
                g.Box(hands+V(0,.10f,.09f),V(.47f,.20f,.29f),CrewWood);
                if(!g.low)g.Box(hands+V(0,.103f,.09f),V(.058f,.208f,.298f),CrewDark);
            }else if(job==1){
                var tip=hands+V(.03f,-.21f,.15f);
                g.Beam(hands,tip,.037f,CrewWood);
                g.Box(tip,V(.21f,.08f,.085f),CrewSteel);
            }else if(job==2){
                var tip=hands+V(.035f,-.19f,.15f);
                g.Beam(hands,tip,.044f,CrewDark);
                float arc=Pow(.5f+.5f*Sin(39.7f*time+Sin(18*time)),2);
                g.Box(tip,V(.089f,.062f,.076f),C(0xc6ecff,238));
                g.WorkLight(tip,-(.42f+.58f*arc));
                if(!g.low)for(int j=0;j<8;j++){
                    float t=Repeat(time*2.9f+j*.127f,1);
                    float a=j*2.399f;
                    var p=tip+V(Cos(a)*t*.27f,t*.20f-t*t*.37f,Sin(a)*t*.28f);
                    g.Beam(p,p+V(Cos(a)*.037f,.027f,Sin(a)*.037f),.014f*(1-t*.6f),C(0xffb83b,195));
                }
            }
        }

        // The hammer and torch contact a supported piece of formwork or steel.
        static void CrewWorkpiece(Geo g,bool timber){
            var material=timber?CrewWood:CrewSteel;
            for(int s=-1;s<=1;s+=2){
                var x=s*.37f;
                g.Beam(V(x,.03f,.62f),V(x,.37f,.81f),.075f,CrewDark);
                g.Beam(V(x,.03f,1.00f),V(x,.37f,.81f),.075f,CrewDark);
            }
            g.Box(0,.405f,.78f,1.09f,.15f,.22f,material);
            if(!timber){
                g.Box(0,.33f,.78f,1.11f,.036f,.30f,CrewSteel);
                g.Box(0,.48f,.78f,1.11f,.036f,.30f,CrewSteel);
            }
        }

        // A portable work light on a tripod. The lamp becomes emissive as
        // daylight fades, and its legs stay planted at every frame.
        static void CrewLight(Geo g,float night){
            g.WorkLight(V(0,2.05f,.24f),night);
            var hub=V(0,.62f,0);
            for(int i=0;i<3;i++){
                float a=i*2*PI/3;
                g.Beam(V(.42f*Cos(a),.035f,.42f*Sin(a)),hub,.046f,CrewDark);
            }
            g.Beam(hub,V(0,1.96f,0),.065f,CrewSteel);
            g.Box(0,1.98f,0,.73f,.075f,.085f,CrewDark);
            for(int s=-1;s<=1;s+=2){
                g.Box(s*.23f,2.11f,0,.33f,.26f,.17f,CrewDark);
                g.Box(s*.23f,2.11f,.092f,.263f,.187f,.028f,
                    C(0xffe8b6,(byte)RoundToInt(Lerp(8,235,night))));
            }
        }

        internal static void DrawCrew(Geo g,float time,int stage,bool timber,float width,float depth,float night){
            var origin=g.origin;float yaw=g.yaw;var scale=g.scale;
            if(width<1.3f||depth<1.4f)return;
            int job=stage==0?0:stage==1?1:stage==2?(timber?1:2):3;
            if(g.low){
                if(job==1||job==2)CrewWorkpiece(g,timber||stage==1);
                CrewPerson(g,time,job);
                g.origin=origin;g.yaw=yaw;g.scale=scale;return;
            }
            // The worker approaches the work point along the length of the bay.
            float span=Min(depth*.23f,1.2f);
            float walk=job==0?Sin(time*.9f)*span*.7f:0;
            g.origin=g.WorldPoint(V(-Min(width*.19f,.8f),0,walk));
            if(job==0)g.yaw=yaw+180*SmoothStep(0,1,InverseLerp(.18f,-.18f,Cos(time*.9f)));
            if(job==1||job==2)CrewWorkpiece(g,timber||stage==1);
            CrewPerson(g,time,job);
            g.origin=origin;g.yaw=yaw;
            if(width>4.7f&&depth>4.5f&&stage>0){
                float route=Sin(time*.99f);
                g.origin=g.WorldPoint(V(width*.30f,0,depth*(route*.2f-.12f)));
                g.yaw=yaw+180*SmoothStep(0,1,InverseLerp(.2f,-.2f,Cos(time*.99f)));
                CrewPerson(g,time*.77f+2,0);
                g.origin=origin;g.yaw=yaw;
            }
            if(night>.16f&&width>2.5f&&depth>2.7f){
                g.origin=g.WorldPoint(V(width*.33f,0,depth*.30f));
                g.yaw=yaw+180;
                CrewLight(g,Clamp01(night));
            }
            g.origin=origin;g.yaw=yaw;g.scale=scale;
        }

        // Local coordinates match the vehicle's current transform.
        internal static void SiteBeacon(Geo g,Vector3 at,float time){
            var origin=g.origin;float yaw=g.yaw;var scale=g.scale;
            g.origin=g.WorldPoint(at);
            g.Cylinder(V(0,0,0),.123f,.055f,CrewDark,g.low?5:8);
            g.Cylinder(V(0,.055f,0),.101f,.162f,C(0xf8991d,85),g.low?5:8,.08f);
            if(!g.low){
                g.yaw=yaw+time*270;
                g.Box(.061f,.133f,0,.077f,.112f,.09f,C(0xffca56,228));
            }
            g.origin=origin;g.yaw=yaw;g.scale=scale;
        }

        internal static void SiteDust(Geo g,Vector3 at,float time,float amount){
            amount=Clamp01(amount);
            if(amount<.015f)return;
            int count=g.low?3:9;
            // Small opaque grains make a soft-edged plume at game scale.
            for(int i=0;i<count;i++){
                float t=Repeat(time*.48f+i*.618034f,1);
                float a=i*2.39996f;
                float radius=(.09f+.13f*t)*amount*Sin(PI*t);
                if(radius<.012f)continue;
                var p=at+V(Cos(a)*t*.82f*amount,t*.60f*amount,Sin(a)*t*.67f*amount);
                g.Blob(p,V(radius,radius*.69f,radius),C(i%2==0?0xb39168:0xc0a07a),(uint)(951+i));
            }
        }
    }
}
