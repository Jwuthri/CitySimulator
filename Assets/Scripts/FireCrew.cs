using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class Mayor
    {
        Mesh turnout,spray;
        Geo crewGeo;
        Material sprayMaterial;
        MaterialPropertyBlock jet;
        readonly (int lot,Vector3 point,float flow)[] impacts=new (int,Vector3,float)[2];
        int sprayLines;

        void ReleaseCrew(){
            if(turnout)Destroy(turnout);
            if(spray)Destroy(spray);
            if(sprayMaterial)Destroy(sprayMaterial);
        }

        void DrawHoseCrew(CivicLife call,float minute){
            sprayLines=0;
            if(!traffic.EngineOnSite(out var engine)||call.fronts.Length==0||
                (engine.Position-cam.transform.position).sqrMagnitude>480*480)return;
            if(!turnout){
                crewGeo=new Geo();
                turnout=new Mesh{name="Engine company"};turnout.MarkDynamic();
                spray=ParticleQuads("Pressurised water",640,new Bounds(Vector3.zero,Vector3.one*2));
                sprayMaterial=new Material(Resources.Load<Shader>("HoseSpray"));
                jet=new MaterialPropertyBlock();
            }
            float elapsed=call.CrewSeconds(minute),remaining=call.RemainingSeconds(minute);
            var g=crewGeo;g.Clear();
            g.origin=engine.Position;g.yaw=Atan2(engine.Forward.x,engine.Forward.z)*Rad2Deg;
            // On the way back, the last person out boards first.
            float stage=Min(elapsed,remaining);
            int crew=call.order.Crew;
            float open=SmoothStep(0,1,stage/.65f)*SmoothStep(1,0,stage-2.6f-(crew-1)*2);
            if(open>0){
                float swing=open*76;
                var hinge=new Vector3(1.11f,0,2.25f);
                var mid=hinge+Quaternion.Euler(0,-swing,0)*Vector3.back*.66f;
                g.Box(mid+Vector3.up*.97f,new Vector3(.086f,.71f,1.31f),C(0xbc2424),-swing);
                g.Box(mid+Vector3.up*1.68f,new Vector3(.05f,.71f,1.31f),C(0x30485a),-swing);
                g.Box(mid+Vector3.up*.91f,new Vector3(.094f,.13f,1.31f),C(0xffdc36),-swing);
                g.Box(1.11f,1.4f,1.56f,.06f,1.2f,1.23f,C(0x161d26));
            }
            var right=Vector3.Cross(Vector3.up,engine.Forward);
            var exit=g.WorldPoint(new Vector3(1.86f,.07f,1.26f));
            g.origin=default;g.yaw=0;
            for(int i=0;i<crew;i++){
                float t=stage-i*2;
                if(t<=.46f)continue;
                float step=SmoothStep(0,1,(t-.46f)/1.48f);
                float walk=SmoothStep(0,1,(t-1.8f)/(i==0?3.2f:4.2f));
                var stance=engine.Position+right*(i==0?4.52f:4.12f)+engine.Forward*(i==0?2.25f:5.86f)+Vector3.up*.07f;
                var feet=Vector3.Lerp(exit-right*.98f+Vector3.up*.62f,exit,step);
                feet=Vector3.Lerp(feet,stance,walk);
                float stride=Sin(PI*walk);
                feet+=right*(.61f*stride);
                var path=(stance-exit+right*(1.92f*Cos(PI*walk))).normalized;
                if(remaining<elapsed)path=-path;
                // Sweep between active roofs when there are more fronts than lines.
                int count=call.fronts.Length;
                float cycle=Max(0,elapsed-CivicLife.DeploySeconds)/13;
                int which=count<=crew?i%count:(i+FloorToInt(cycle)*crew)%count;
                int lot=call.fronts[which].lot;
                if((uint)lot>=tiles.Length)continue;
                var hit=FirePoint(lot,out _)+Vector3.up*.26f;
                hit+=engine.Forward*((i==0?-.82f:.82f)+.49f*Sin(fireTime*1.32f+i));
                hit.y+=.12f*Sin(fireTime*2.27f+i);
                if(count>crew){
                    int next=call.fronts[(which+crew)%count].lot;
                    if((uint)next<tiles.Length)hit=Vector3.Lerp(hit,FirePoint(next,out _)+Vector3.up*.26f,SmoothStep(0,1,(cycle%1-.89f)/.11f));
                }
                Vector3 aim=hit-feet;aim.y=0;aim.Normalize();
                float brace=SmoothStep(0,1,(walk-.72f)/.28f);
                var facing=Vector3.Slerp(Vector3.Slerp(right,path,walk*6),aim,brace);
                var side=Vector3.Cross(Vector3.up,facing);
                var grip=feet+Vector3.up*(1.03f+.09f*brace)+facing*.34f+side*.16f;
                float lift=Max(3.5f,hit.y-grip.y+3.2f);
                var dir=Vector3.Slerp(facing,(hit-grip+Vector3.up*lift).normalized,brace);
                var tip=grip+dir*.58f;
                var pump=engine.Position+right*1.13f+engine.Forward*(-1.72f+i*.72f)+Vector3.up*.71f;
                var rescue=call.rescue;
                if(i==crew-1&&rescue.Today(wallet.Day)&&rescue.arrival>0&&sim.TryCitizen(rescue.resident,out var patient)){
                    float seconds=rescue.Seconds(minute);
                    if(seconds>=FireRescue.Begin&&seconds<FireRescue.ClearLadder){
                        var rest=stance+right*.42f+Vector3.up*.08f;
                        Hose(g,pump,rest,right,engine.Forward,walk,i);
                        g.Beam(rest,rest+right*.55f,.105f,C(0x333a44));
                        LadderRescue(g,rescue,patient,seconds,stance);
                        continue;
                    }
                }
                Firefighter(g,feet,facing,grip,dir,Sin(15*walk+i)*stride,brace);
                if(t<1.5f)continue;
                Hose(g,pump,grip,right,engine.Forward,walk,i);
                float pressure=call.hydrant?1:.68f;
                float start=elapsed-CivicLife.DeploySeconds-i*2;
                if(i==crew-1&&rescue.Today(wallet.Day)&&rescue.arrival>0&&rescue.Seconds(minute)>=FireRescue.ClearLadder)
                    start=rescue.Seconds(minute)-FireRescue.ClearLadder;
                float stop=remaining-CivicLife.PackSeconds-i*2;
                if(start<=0||stop< -4)continue;
                float travel=Sqrt(2*lift/9.81f);
                float head=Clamp01(start/travel),tail=Clamp01(-stop/travel);
                float steam=pressure*SmoothStep(0,1,(start-travel)*2)*SmoothStep(0,1,(stop+4)/3);
                impacts[sprayLines++]=(lot,hit,steam);
                if(head<=tail)continue;
                var delta=hit-tip;
                jet.SetVector("_Arc",new Vector4(delta.x,delta.y,delta.z,lift));
                jet.SetVector("_Flow",new Vector4(fireTime/travel+i*37,head,tail,pressure));
                // Vertices encode particle seeds. The object transform bounds the entire arc.
                var matrix=Matrix4x4.TRS(tip,Quaternion.identity,Vector3.one*(delta.magnitude+lift*.25f+4));
                Graphics.DrawMesh(spray,matrix,sprayMaterial,0,cam,0,jet,ShadowCastingMode.Off,false);
            }
            g.Write(turnout);
            if(turnout.vertexCount>0)Graphics.DrawMesh(turnout,Matrix4x4.identity,view.material,0,cam);
        }

        static void Firefighter(Geo g,Vector3 foot,Vector3 front,Vector3 grip,Vector3 aim,float gait,float brace){
            var up=Vector3.up;
            var side=Vector3.Cross(up,front);
            float yaw=Atan2(front.x,front.z)*Rad2Deg;
            var navy=C(0x1d2836);var black=C(0x111823);var band=C(0xe5fa4e,46);
            var steel=C(0xbdced1);var gold=C(0xffb51c,32);
            var hip=foot+up*(.87f-.14f*brace+.04f*Abs(gait));
            var chest=hip+up*.37f+front*.075f;
            var head=chest+up*.355f+front*.049f;
            g.Box(chest-up*.083f,new Vector3(.48f,.63f,.337f),navy,yaw);
            g.Box(hip+up*.075f,new Vector3(.49f,.087f,.35f),black,yaw);
            for(int j=0;j<2;j++)
                g.Box(hip+up*(.316f*j-.012f)+front*.07f,new Vector3(.49f,.06f,.35f),band,yaw);
            // Harness, air bottle, collar, face shield and helmet.
            var pack=chest-front*.264f;
            g.Box(pack,new Vector3(.32f,.46f,.19f),black,yaw);
            var tank=pack-front*.104f-up*.24f;
            g.Cylinder(tank,.099f,.45f,steel,10);
            g.Cylinder(tank+up*.45f,.099f,.066f,steel,10,.052f);
            g.Cylinder(tank+up*.196f,.104f,.092f,black);
            g.Cylinder(chest+up*.21f,.152f,.29f,black,10);
            g.Box(head+front*.13f,new Vector3(.23f,.165f,.089f),C(0x557484),yaw);
            g.Box(head+front*.173f-up*.081f,new Vector3(.134f,.091f,.073f),black,yaw);
            g.Cylinder(head+up*.086f,.237f,.042f,gold,12,.215f);
            g.Cylinder(head+up*.124f,.193f,.121f,gold,12,.139f);
            g.Cylinder(head+up*.244f,.139f,.044f,gold,12,.074f);
            g.Box(head+up*.175f+front*.181f,new Vector3(.088f,.096f,.035f),steel,yaw);
            for(int s=-1;s<=1;s+=2){
                var leg=hip+side*(s*.123f);
                var boot=foot+side*(s*(.142f+.09f*brace))+front*(s*(gait*.36f-.21f*brace))+up*(.099f+.17f*Max(0,s*gait));
                var knee=(leg+boot)*.5f+front*(.119f+brace*.11f);
                g.Box(boot+front*.042f,new Vector3(.185f,.18f,.327f),black,yaw);
                g.Beam(leg,knee,.196f,navy);g.Beam(knee,boot,.17f,navy);
                g.Beam(Vector3.Lerp(knee,boot,.43f),Vector3.Lerp(knee,boot,.65f),.18f,band);
                var shoulder=chest+side*(s*.236f)+up*.096f;
                var elbow=shoulder+side*(s*.114f)-up*.278f+front*(s<0?.246f:.012f);
                var hand=grip+aim*(s<0?.23f:-.108f);
                g.Beam(shoulder,elbow,.16f,navy);g.Beam(elbow,hand,.144f,navy);
                g.Beam(Vector3.Lerp(elbow,hand,.54f),Vector3.Lerp(elbow,hand,.73f),.157f,band);
                g.Box(hand,Vector3.one*.16f,black,yaw);
            }
            g.Beam(grip-aim*.18f,grip+aim*.58f,.093f,black);
            g.Beam(grip+aim*.29f,grip+aim*.44f,.121f,C(0xdd4221));
            g.Beam(grip+aim*.46f,grip+aim*.58f,.135f,steel);
        }

        static Vector3 Bend(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float t){
            float u=1-t;
            return a*(u*u*u)+3*u*t*(u*b+t*c)+d*(t*t*t);
        }
        static void Hose(Geo g,Vector3 pump,Vector3 grip,Vector3 right,Vector3 forward,float payout,int i){
            var up=Vector3.up;
            var rubber=C(i==0?0xffaf20:0xe84a1a);
            var coupling=C(0xcfdde5);
            g.Beam(pump,pump+right*.18f,.175f,coupling);
            var low=pump-up*.569f+right*(.72f+.49f*payout);
            var end=grip-right*(.55f+.16f*payout);
            end.y=low.y;
            // Transport a circular section around the hose bends so the jacket
            // stays continuous when the hose comes off the ground.
            const int segments=40,sides=8;
            System.Span<Vector3> path=stackalloc Vector3[segments+1];
            System.Span<Vector3> ring=stackalloc Vector3[sides];
            for(int k=0;k<=segments;k++){
                path[k]=k<=8?Bend(pump,pump+right*.62f,low-forward*.38f,low,k/8f):
                    k<=32?Bend(low,low+forward*1.72f+right*(i==0?1.62f:-.6f)*payout,
                        end-forward*1.26f-right*(i==0?1.45f:.45f)*payout,end,(k-8)/24f):
                    Bend(end,end+forward*.33f,grip-right*.58f,grip,(k-32)/8f);
            }
            var radial=forward;
            for(int k=0;k<=segments;k++){
                var tangent=(path[Min(k+1,segments)]-path[Max(0,k-1)]).normalized;
                var across=Vector3.Cross(tangent,radial).normalized;
                radial=Vector3.Cross(across,tangent);
                bool collar=k==39||k==18;
                float radius=collar||k==38||k==17?.069f:.053f;
                var prev=ring[sides-1];
                var last=path[k]+radius*(radial-across)*.707107f;
                for(int j=0;j<sides;j++){
                    float angle=j*(2*PI/sides);
                    var point=path[k]+radius*(radial*Cos(angle)+across*Sin(angle));
                    if(k>0)g.Quad(prev,ring[j],point,last,collar?coupling:rubber);
                    prev=ring[j];ring[j]=point;last=point;
                }
            }
        }
    }
}
