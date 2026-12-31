using System.Collections.Generic;
using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    internal readonly partial struct Lot
    {
        void TowerCrane(Vector2 foot,float deck,float enclosed,float reach,float angle,Vector3? signal,Vector3? pickup,Vector3? landing){
            // The climbing frame passes through the open service shaft. Only
            // build exposed mast sections above the last enclosed floor.
            float top=deck+7.85f;
            var yellow=C(0xffb21b);
            var basePoint=AtHeight(foot,enclosed+.23f);
            float height=top-basePoint.y;
            g.Box(basePoint+Vector3.up*.19f,V(1.94f,.4f,1.94f),Lead);
            int bays=CeilToInt(height/1.46f);
            for(int f=0;f<4;f++){
                var a=basePoint+Local(f,-.52f,0,.52f);
                var b=basePoint+Local(f,.52f,0,.52f);
                g.Beam(a,a+Vector3.up*height,Fine?.134f:.19f,yellow);
                for(int j=0;j<bays;j++){
                    float y=j*height/bays;
                    var low=Vector3.up*y;var high=Vector3.up*((j+1)*height/bays);
                    g.Beam(a+low,b+low,.094f,yellow);
                    if(Fine)g.Beam((j%2==0?a:b)+low,(j%2==0?b:a)+high,.085f,yellow);
                }
            }
            g.Box(AtHeight(foot,top-.21f),V(1.61f,.31f,1.61f),Ink);
            g.PlaceMachine(new SiteMachine(g,AtHeight(foot,top),angle,reach,seed,signal,pickup:pickup,landing:landing));
        }
    }

    // The dynamic mesh and the fixed mast are committed from the same lot
    // transform, including rotated parcels and sites narrowed by footpaths.
    internal readonly partial struct SiteMachine
    {
        internal readonly Vector3 pivot;
        readonly float yaw,reach,phase;
        readonly Vector3? banksman,pickup,landing;
        readonly bool hauler;
        readonly float siteYaw;
        static readonly Color32 Yellow=C(0xffb217),Amber=C(0xd57a12),Cable=C(0x302f30),
            Steel=C(0x616b70),Glass=C(0x25485b),White=C(0xfff1cb),Red=C(0xea4422);
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        // Positive reach is a tower jib, zero an excavator, negative a
        // crawler with a telescopic boom sized to the working deck.
        internal SiteMachine(Geo g,Vector3 local,float turn,float reach,int seed,Vector3? signal=null,
            bool hauler=false,Vector3? pickup=null,Vector3? landing=null){
            siteYaw=g.yaw;this.hauler=hauler;
            this.pickup=pickup.HasValue?g.WorldPoint(pickup.Value):null;
            this.landing=landing.HasValue?g.WorldPoint(landing.Value):null;
            banksman=signal.HasValue?g.WorldPoint(signal.Value):null;
            pivot=g.WorldPoint(local);yaw=g.yaw+turn;this.reach=reach;
            phase=Offset(seed);
        }

        internal static float Offset(int seed)=>Lot.Hash(seed,8181)%100*.43f;

        internal void Draw(Geo g,float seconds){
            float time=seconds+phase;
            g.origin=pivot;g.yaw=yaw;
            if(reach>0)Jib(g,time);
            else Crawler(g,time,-reach);
            if(!g.low&&banksman.HasValue){
                g.origin=banksman.Value;
                var direction=pivot-g.origin;
                g.yaw=Atan2(direction.x,direction.z)*Rad2Deg;
                Transit.SignalCrew(g,time,2);
            }
        }

        void Jib(Geo g,float time){
            var lift=LiftAt(time);
            g.yaw=lift.angle;
            float tail=reach*.31f+.9f,head=reach;
            float cap=2.7f+reach*.071f;
            g.Box(0,.14f,0,2.32f,.29f,2.1f,Amber);
            g.Box(-tail/2,.53f,0,tail,.46f,1.13f,Yellow);
            g.Box(-tail+.6f,-.17f,0,1.36f,1.42f,1.24f,Steel);
            g.Box(-tail+.6f,.59f,0,1.48f,.39f,1.32f,Red);
            g.Box(head-.24f,.7f,0,.51f,.87f,.86f,Red);
            g.Beam(V(0,cap,0),V(-tail+.23f,.82f,0),.066f,Cable);
            g.Beam(V(0,cap,0),V(head*.93f,1.12f,0),.062f,Cable);
            g.Beam(V(0,cap,0),V(head*.49f,1.12f,0),.054f,Cable);
            g.Box(0,cap+.13f,0,.19f,.29f,.19f,C(0xff3018,224));
            if(g.low){
                g.Box(head*.5f,.63f,0,head,.64f,.7f,Yellow);
                g.Box(0,cap*.5f,0,.32f,cap,.32f,Yellow);
            }else{
                int bays=CeilToInt(head/1.21f);
                g.Box(head*.5f,1.14f,0,head,.12f,.13f,Yellow);
                for(int s=-1;s<=1;s+=2){
                    float z=.42f*s;
                    g.Beam(V(-.54f,.4f,z),V(0,cap,0),.135f,Yellow);
                    g.Beam(V(.54f,.4f,z),V(0,cap,0),.135f,Yellow);
                    g.Box(head*.5f,.37f,z,head,.15f,.12f,Yellow);
                    for(int j=0;j<bays;j++){
                        float x=j*head/bays,end=(j+1)*head/bays;
                        var peak=V((x+end)*.5f,1.14f,0);
                        g.Beam(V(x,.37f,z),peak,.083f,Yellow);
                        g.Beam(peak,V(end,.37f,z),.083f,Yellow);
                        if(s==1)g.Beam(V(x,.36f,-z),V(x,.36f,z),.09f,Amber);
                    }
                    g.Box(-tail*.5f,1.32f,s*.53f,tail,.054f,.055f,Steel);
                    for(float x=-tail;x<0;x+=1.1f)g.Box(x,1.02f,s*.53f,.049f,.64f,.055f,Steel);
                }
                for(int j=0;j<3;j++)g.Box(-tail+.16f+j*.43f,-.26f,0,.39f,1.38f,1.3f,C(0xa1a4a0));
                g.Box(.71f,-1.22f,-.7f,1.99f,.12f,1.17f,Amber);
                g.Box(.94f,-.48f,-.7f,1.19f,1.32f,.97f,Glass);
                g.Box(.94f,.2f,-.7f,1.37f,.13f,1.11f,White);
                for(int i=-1;i<=1;i++)g.Box(.94f+i*.56f,-.46f,-1.2f,.065f,1.29f,.075f,White);
                g.Box(.94f,-.87f,-1.2f,1.19f,.063f,.059f,White);
            }
            var trolley=V(lift.radius,.18f,0);
            g.Box(trolley,V(.88f,.28f,1.07f),Cable);
            var hook=Hook(g,trolley,lift.drop);
            var point=g.WorldPoint(hook);
            g.origin=point;g.yaw=siteYaw;
            if(lift.loaded)Slings(g);
            if(lift.parked.HasValue)g.origin=lift.parked.Value+Vector3.up*HookHeight;
            Pallet(g);
        }

        static Vector3 Hook(Geo g,Vector3 at,float drop){
            var hook=at-Vector3.up*drop;
            for(int s=-1;s<=1;s+=2){
                var offset=Vector3.right*(s*.13f);
                g.Beam(at+offset,hook+offset,.043f,Cable);
            }
            g.Box(hook,V(.42f,.54f,.38f),Yellow);
            g.Box(hook,V(.43f,.124f,.395f),Cable);
            g.Box(hook+V(0,-.36f,0),V(.11f,.23f,.09f),Cable);
            g.Box(hook+V(.08f,-.45f,0),V(.23f,.082f,.09f),Cable);
            return hook;
        }
        static void Slings(Geo g){
            for(int s=-1;s<=1;s+=2)
                g.Beam(V(0,-.43f,0),V(s*.74f,-1.17f,0),.047f,Cable);
        }
        static void Pallet(Geo g){
            var hook=Vector3.zero;
            g.Box(hook+V(0,-1.33f,0),V(2.16f,.32f,.84f),C(0xc78443));
            if(g.low)return;
            for(int j=0;j<3;j++)g.Box(hook+V(0,-1.16f-j*.16f,0),V(2.22f,.13f,.88f),C(0xe5b77c));
            for(int s=-1;s<=1;s+=2)g.Box(hook+V(s*.74f,-1.33f,0),V(.075f,.54f,.91f),Cable);
        }

        void Crawler(Geo g,float time,float deck){
            if(deck>0)g.yaw+=90;
            for(int s=-1;s<=1;s+=2){
                g.Box(s*.78f,.3f,0,.46f,.55f,2.67f,Cable);
                g.Box(s*.79f,.3f,0,.48f,.3f,2.35f,Steel);
                if(!g.low)for(int j=-4;j<=4;j++){
                    g.Box(.78f*s,.58f,j*.29f,.49f,.075f,.18f,Steel);
                    g.Box(1.04f*s,.3f,j*.25f,.065f,.16f,.154f,Cable);
                }
            }
            g.Cylinder(V(0,.55f,0),.79f,.3f,Steel,10);
            float cycle=Repeat(time,9);
            float swing=Ease(cycle,2.8f,4.7f)-Ease(cycle,5.85f,7.55f);
            g.yaw+=deck>0?-116+Sin(time*.84f)*12:Lerp(-10,hauler?79:38,swing);
            g.Box(0,1.08f,-.27f,1.94f,.59f,2.16f,Yellow);
            g.Box(0,1.45f,-.96f,1.86f,.4f,.69f,Amber);
            g.Box(-.49f,1.89f,-.01f,.92f,1.17f,1.29f,Glass);
            g.Box(-.49f,2.5f,-.01f,1.02f,.14f,1.42f,Yellow);
            if(!g.low){
                for(int s=-1;s<=1;s+=2){
                    g.Box(-.49f,1.93f,.59f*s,.96f,1.16f,.081f,Yellow);
                    g.Box(.69f*s,1.17f,-1.36f,.37f,.12f,.05f,Red);
                }
                g.Box(-.49f,1.93f,.64f,.81f,.97f,.058f,Glass);
                for(int j=-3;j<=3;j++)g.Box(j*.12f,1.45f,-1.32f,.055f,.24f,.084f,Steel);
            }
            var root=V(.37f,1.29f,.4f);
            if(deck>0){
                var tip=V(.37f,deck+5.35f,4.26f+Sin(time*.87f)*.59f);
                g.Beam(root,tip,.28f,Steel);
                g.Beam(root,Vector3.Lerp(root,tip,.59f),.46f,Yellow);
                g.Beam(root+V(0,-.21f,.67f),Vector3.Lerp(root,tip,.5f),.18f,Cable);
                g.Box(tip,V(.55f,.49f,.59f),Yellow);
                g.origin=g.WorldPoint(Hook(g,tip,2.4f+.66f*Sin(time*1.38f)));
                Slings(g);Pallet(g);
                return;
            }
            Dig(g,root,cycle);
        }
    }

    public sealed partial class Geo
    {
        internal bool animateSite;
        internal SiteMachine? machine;
        internal void PlaceMachine(SiteMachine rig){
            if(animateSite){machine=rig;return;}
            // Inspector, selection and model cards also get a complete machine.
            var at=origin;float angle=yaw;var size=scale;
            scale=Vector3.one;
            rig.Draw(this,0);
            origin=at;yaw=angle;scale=size;
        }
    }

    public sealed partial class HarborView
    {
        readonly SiteMachine?[] stagedMachines=new SiteMachine?[Block*Block];
        readonly Dictionary<int,SiteMachine> machines=new();
        readonly Plane[] sitePlanes=new Plane[6];
        readonly Geo movingPlant=new();
        Mesh siteMesh;
        internal float siteSeconds;

        void DrawSiteMachines(float dt){
            if(machines.Count==0)return;
            if(rainfall<.8f)siteSeconds+=Min(dt,.075f);
            GeometryUtility.CalculateFrustumPlanes(cam,sitePlanes);
            var eye=cam.transform.position;
            movingPlant.Clear();
            foreach(var item in machines){
                var rig=item.Value;
                float distance=(eye-rig.pivot).sqrMagnitude;
                if(!GeometryUtility.TestPlanesAABB(sitePlanes,new Bounds(rig.pivot,Vector3.one*62)))continue;
                movingPlant.low=distance>155*155;
                rig.Draw(movingPlant,siteSeconds);
            }
            if(movingPlant.Count==0)return;
            if(!siteMesh){
                siteMesh=new Mesh{name="Working cranes and crawlers"};
                siteMesh.MarkDynamic();statics.Add(siteMesh);
            }
            movingPlant.Write(siteMesh);
            Graphics.DrawMesh(siteMesh,Matrix4x4.identity,material,0,cam);
        }
    }
}
