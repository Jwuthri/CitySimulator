using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    // Immutable site coordinates come from the same district build as the
    // slabs and crane. Motion is local to this frontage, independent of LOD.
    internal readonly struct SiteShift
    {
        internal const float PitFloor=-.95f;
        internal static float Ramp(float inward)=>Lerp(.08f,PitFloor,inward/4.3f);
        internal static float BedZ(float depth)=>Clamp(depth*.5f-7.4f,0,1.62f);
        internal readonly Vector3 center;
        internal readonly Bounds bounds;
        readonly float yaw,width,depth,deck,phase,ground,co,si,bay;
        internal readonly SiteTrip trip;
        readonly Rect main;
        readonly int seed,stage,progress;
        readonly bool tipper,flatbed,timber,pit,fork,approach,roofWork,parcel;

        internal SiteShift(Geo g,Tile tile,Tile[] streets,int seed,Rect main,float width,float depth,
            float deck,bool timber,bool tipper,bool flatbed,bool fork,bool approach,bool roofWork=false,float bayDepth=5.52f){
            center=g.origin;yaw=g.yaw;co=Cos(yaw*Deg2Rad);si=Sin(yaw*Deg2Rad);this.width=width;this.depth=depth;
            this.seed=seed;this.main=main;this.deck=deck;this.timber=timber;
            stage=Catalog.Stage(tile);progress=Catalog.Progress(tile);
            phase=SiteMachine.Offset(seed);
            this.tipper=tipper;this.flatbed=flatbed;this.fork=fork;this.approach=approach;this.roofWork=roofWork;
            pit=g.openPit;ground=pit?PitFloor+.012f:stage==0?.15f:.09f;
            parcel=tile.parcel.Active;
            bay=tipper?BedZ(depth)+depth*.5f:flatbed?bayDepth:Max(1.22f,Min(main.yMin-3.12f,-.55f)+depth*.5f);
            trip=null;
            if(g.animateSite&&streets!=null&&approach&&(tipper||flatbed||stage==1&&width>=12&&depth>=13)){
                var inward=V(si,0,co);
                trip=new SiteTrip(streets,seed,parcel?tile.parcel.street:-1,center-inward*(depth*.5f),inward,bay,flatbed);
            }
            float span=Max(width,depth)+46;
            bounds=new Bounds(center+Vector3.up*deck*.5f,new Vector3(span,deck+15,span));
        }
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);

        internal float RigSeconds(float seconds)=>trip?.Road==null?seconds:trip.WorkTime(seconds+phase)-phase;
        internal float Epoch=>-phase;
        internal Bounds VisibleBounds(){
            var box=bounds;
            if(trip?.Road!=null){
                var road=trip.Road.Bounds;road.Expand(12f);
                box.Encapsulate(road);
            }
            return box;
        }

        Vector3 Point(float x,float y,float z)=>center+V(x*co+z*si,y,z*co-x*si);

        internal void Draw(Geo g,float seconds,float night){
            float time=seconds+phase;
            float t=trip?.WorkTime(time)??Repeat(time,18);
            if(tipper||flatbed||stage==1&&approach&&width>=12&&depth>=13)
                Delivery(g,time,t);
            if(tipper)Grade(g,time);
            if(fork){
                // Stay alongside the flatbed and outside the crane's lifting lane.
                float z=-depth*.5f+2.27f+2.92f*(.5f-.5f*Cos(time*.84f));
                g.origin=Point(-2.58f,.09f,z);g.yaw=yaw;
                SiteMachine.Forklift(g,time,z/.33f);
            }
            if(g.low||roofWork||parcel&&stage>0)return;
            if(stage==0){
                if(width<12||depth<12)return;
                g.origin=Point(width*.5f-2.92f,ground,depth*.5f-2.35f);
                g.yaw=yaw+90;
                SiteMachine.DrawCrew(g,time,0,timber,4,4,night);
            }else if(stage<=2){
                float w=main.width,h=main.height;
                if(w<5.8f||h<5.8f)return;
                // A workbench at the front of the working floor, between the
                // banksman and the set-down point. Orient it facing the road.
                float y=stage==1?.397f:deck+.23f;
                g.yaw=yaw+180;
                // Leave the front left of the slab open for the mixer chute.
                float x=stage==1?.82f:-.04f*w;
                float z=stage==1?Min(4.62f,h*.57f):Min(2.68f,h*.32f);
                g.origin=Point(main.center.x+x,y,main.yMin+z);
                float bay=Min(5.4f,w*.39f),length=Min(4.9f,h*.55f);
                // A temporary plank walk over the reinforcement with bearers
                // below it. The crew stays above the advancing wet concrete.
                if(stage==1){
                    for(int end=-1;end<=1;end+=2)
                        g.Box(0,-.155f,end*length*.27f,bay,.245f,.12f,C(0x835534));
                    int boards=CeilToInt(bay/.28f);
                    for(int i=0;i<boards;i++)
                        g.Box((i+.5f)*bay/boards-bay*.5f,-.023f,0,bay/boards-.012f,.046f,
                            length*.81f,C(i%2==0?0xbb8b59:0xc69a69));
                }
                SiteMachine.DrawCrew(g,time,stage,timber,bay,length,night);
            }
        }

        // Both axles sample the ramp while entering or leaving the excavation.
        // On public roads use the actual lane surface, including curved segments.
        internal (Vector3 bed,float heading,float travel,float pitch) Route(float time){
            float offset=stage==1&&trip?.Road==null?Max(bay,3.72f):bay;
            var p=Point(0,ground,offset-depth*.5f);
            float heading=yaw,travel=0;
            if(trip?.Road!=null){
                trip.Position(time,out p,out var forward,out travel);
                heading=Atan2(-forward.x,-forward.z)*Rad2Deg;
                float t=Repeat(time,trip.Period);
                if(t>=trip.Outbound&&t<=trip.Incoming)
                    return (p,heading,travel,0);
                offset=Vector3.Dot(p-trip.Gate,V(si,0,co));
            }
            float y=ground,tilt=0;
            if(pit){
                float front=Ramp(offset-3.06f),rear=Ramp(offset+.53f);
                y=Lerp(rear,front,.53f/3.59f)+.013f;
                tilt=Atan2(front-rear,3.59f)*Rad2Deg;
            }
            if(offset<0)y=Lerp(y,Max(.09f,p.y),Clamp01(-offset/2));
            p.y=y;
            return (p,heading,travel,tilt);
        }

        void Delivery(Geo g,float time,float t){
            var route=Route(time);
            g.origin=route.bed;g.yaw=route.heading;
            if(stage==1){
                float chute=SmoothStep(0,1,InverseLerp(.6f,1.8f,t))-SmoothStep(0,1,InverseLerp(5.5f,6.6f,t));
                g.yaw+=180;
                // Swing clear of the plank walk and pour onto the reinforced bed.
                float across=Clamp(main.width*.32f,1.56f,3.24f);
                float reach=Clamp(main.yMin+1.27f-Vector3.Dot(route.bed-center,V(si,0,co)),3.95f,4.6f);
                var outlet=V(across,.52f,-reach);
                SiteMachine.Mixer(g,time,chute,route.travel,outlet);
                if(chute>.98f){
                    float volume=SmoothStep(.12f,1,InverseLerp(1.8f,5.5f,t));
                    g.Blob(V(across,.166f,-reach),V(.73f*volume,.127f,.94f*volume),C(0x8e918a),(uint)seed);
                }
                return;
            }
            bool unloading=tipper&&progress>=7;
            float tip=unloading?SmoothStep(0,1,InverseLerp(1,3,t))-SmoothStep(0,1,InverseLerp(4.85f,6.54f,t)):0;
            float empty=SmoothStep(0,1,InverseLerp(2.2f,4.7f,t));
            float refill=trip?.Road!=null?trip.Refill(time):SmoothStep(0,1,InverseLerp(11.8f,12.6f,t));
            float fill=unloading?1-empty+refill:Clamp01(.35f+.65f*InverseLerp(5.04f,5.88f,t)-.65f*refill);
            int first=g.Count;
            new Lot(g,seed,1).SiteTruck(Vector3.zero,tipper,tip,fill,-route.travel/.50f);
            SiteMachine.SiteBeacon(g,V(.75f,2.98f,-2.47f),time);
            if(route.pitch>.001f)g.Incline(first,route.pitch);
            if(flatbed&&trip?.Road!=null&&refill>.5f&&t<16.6f){
                g.origin=g.WorldPoint(V(0,2.91f,0));
                SiteMachine.Pallet(g);
            }
            if(!unloading)return;
            float mound=empty*(1-InverseLerp(8,16,t));
            if(mound>0){
                var landing=Point(0,ground,BedZ(depth)+3.06f);
                g.origin=landing;g.yaw=yaw;
                g.Blob(Vector3.zero,V(1.28f*mound,.81f*mound,1.12f*mound),C(0x956341),(uint)seed);
                g.Blob(V(.48f,.015f,.34f),V(.69f*mound,.51f*mound,.69f*mound),C(0xa27850),(uint)seed+3);
            }
            if(t>2.15f&&t<5.18f){
                g.origin=route.bed;g.yaw=route.heading;
                var spill=Lot.TruckSpill(tip);
                int grains=g.low?6:38;
                for(int j=0;j<grains;j++){
                    float f=Repeat(t*1.72f+j*.618f,1);
                    if(t-.58f*f<2.16f||t-.58f*f>4.62f)continue;
                    var p=spill+V(.72f*Sin(j*5.7f),-(spill.y-.39f*mound)*f*f,f*(.58f+.32f*Cos(j)));
                    g.Box(p,V(.125f,.15f,.141f),C(j%2==0?0x956748:0x76492f));
                }
                SiteMachine.SiteDust(g,V(0,.3f,3),time,Sin(PI*InverseLerp(2.15f,5.18f,t)));
            }
        }

        void Grade(Geo g,float time){
            // Narrow jobs use a single machine at a time. On a larger pad
            // each one has an independent strip on either side of the truck.
            bool large=width>=24&&depth>=21;
            if(!large&&progress<7)return;
            float stroke=Min(3.25f,(depth-8)*.23f);
            if(large||progress>=14){
                float phase=time*.54f;
                float z=-.32f+stroke*Sin(phase);
                g.origin=Point(large?-width*.31f:-3.62f,ground,z);
                g.yaw=yaw;
                SiteMachine.WheelLoader(g,time,z/.67f,phase);
                // Excavate from the same spot on each pass.
                float scoop=SmoothStep(0,1,InverseLerp(.68f,1,Sin(phase)));
                g.Blob(V(0,.01f,stroke-z+2.89f),V(1.37f,.76f-.39f*scoop,.85f),C(0x946440),(uint)seed+71);
                if(!g.low)SiteMachine.SiteDust(g,V(0,.11f,2.54f),time,scoop);
            }
            if(large||progress<14){
                float phase=time*.62f;
                float z=stroke*Sin(phase);
                g.origin=Point(large?width*.25f:-3.62f,ground,z);
                g.yaw=yaw;
                float push=SmoothStep(0,1,InverseLerp(-.32f,.25f,Cos(phase)));
                SiteMachine.Bulldozer(g,time,push,z);
                float pile=.36f+.20f*Sin(phase);
                if(push>.01f){
                    g.Blob(V(0,.035f,2.65f),V(1.46f,pile*push,.55f),C(0x805031),(uint)seed+52);
                    if(!g.low)SiteMachine.SiteDust(g,V(.76f,.16f,2.51f),time,push*.79f);
                }
            }
        }
    }

    public sealed partial class Geo
    {
        internal void PlaceShift(SiteShift work){
            if(animateSite){shift=work;return;}
            var saved=origin;var turn=yaw;var size=scale;
            scale=Vector3.one;
            work.Draw(this,0,0);
            origin=saved;yaw=turn;scale=size;
        }


        // Rotate the whole rigid truck around the axle plane on the ramp.
        internal void Incline(int first,float pitch){
            float half=.5f*pitch*Deg2Rad,s=Sin(half);
            var rotation=new Quaternion(cosine*s,0,-sine*s,Cos(half));
            for(int j=first;j<verts.Count;j++){
                verts[j]=origin+rotation*(verts[j]-origin);
                normals[j]=rotation*normals[j];
            }
        }
    }
}
