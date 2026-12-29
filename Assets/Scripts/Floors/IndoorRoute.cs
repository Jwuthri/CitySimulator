using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal enum IndoorPhase : byte
    {
        Entrance, Lobby, Corridor, Stairs, Landing, LiftWait, LiftBoard, LiftRide, LiftExit, Door, Room, Concourse
    }

    internal struct IndoorPose
    {
        public Vector3 Position,Forward;
        public int Floor,BaseFloor,ActiveRoom;
        public float LiftY,DoorOpen,RoomOpen,EntryOpen;
        public IndoorPhase Phase;
        public bool Moving;
    }

    // A timeline in physical seconds, sampled by the caller's normalized
    // journey clock. Reverse trips visit the same treads and thresholds.
    internal sealed partial class IndoorRoute
    {
        public readonly FloorPlan Plan;
        public readonly int Floor,Room,GroundRoom;
        public readonly bool Entering,UseLift;
        public float Duration{get;private set;}

        internal struct Leg
        {
            public IndoorPhase phase;
            public Vector3 a,b,forward;
            public float start,end,openA,openB;
            public int level;
        }
        readonly List<Leg> legs;
        internal int Count=>legs.Count;
        internal Leg Segment(int i)=>legs[i];
        Vector3 here,heading=Vector3.forward;
        readonly int lowerFloor;
        readonly bool fromPlatform;
        int sourceEnd;

        internal IndoorRoute(FloorPlan plan,bool entering,bool lift,int floor,int room,int groundRoom)
            :this(plan,entering,lift,floor,room,0,
                plan.Mixed&&floor>0&&(uint)groundRoom<plan.RoomCount(0)?groundRoom:-1,false){}

        // Construct once in increasing height order. A reverse trip traverses
        // exactly the same landings, door openings, and stair nosings.
        internal IndoorRoute(FloorPlan plan,bool entering,bool lift,int floor,int room,
            int lower,int origin,bool platform)
        {
            Plan=plan;Entering=entering;Floor=floor;Room=room;
            lowerFloor=lower;fromPlatform=platform;
            UseLift=(lift||plan.Surveyed!=null&&plan.Stairs.width==0)&&floor>lower&&plan.Lift;
            legs=new List<Leg>(UseLift?22:12+8*(floor-lower));
            GroundRoom=origin;
            if(plan.Surveyed!=null){SurveyRoute();return;}
            float y=lower*plan.Pitch;
            if(GroundRoom>=0){
                var shop=plan.Rooms[GroundRoom];
                here=shop.Target+Vector3.up*y;
                if(floor==lower&&room==origin){Add(here,IndoorPhase.Room,.48f);return;}
                Walk(shop.Door+Vector3.up*y,IndoorPhase.Room);
                Walk(new Vector3(0,y,shop.Door.z),IndoorPhase.Door);
                sourceEnd=legs.Count;
            }else{
                here=plan.Platform;
                if(!platform){
                    here=plan.Entrance-Vector3.forward*1.22f;
                    Walk(plan.Entrance,IndoorPhase.Entrance);
                    if(Abs(plan.Entrance.x)>.001f){
                        Walk(new Vector3(plan.Entrance.x,0,plan.Lobby.center.y),IndoorPhase.Lobby);
                        Walk(new Vector3(0,0,plan.Lobby.center.y),IndoorPhase.Lobby);
                    }
                    Walk(plan.Platform,IndoorPhase.Lobby);
                    if(room<0)return;
                }
                if(here.z<plan.Hall.yMin)Walk(new Vector3(0,0,plan.Hall.yMin),IndoorPhase.Lobby);
            }
            if(floor>lower){
                Walk(new Vector3(0,y,plan.Landing.center.y),IndoorPhase.Corridor);
                if(UseLift)LiftTrip();else StairsTrip();
                Walk(new Vector3(0,floor*plan.Pitch,plan.Landing.center.y),IndoorPhase.Landing);
            }
            var destination=plan.Rooms[room];
            Vector3 up=Vector3.up*(floor*plan.Pitch);
            Walk(new Vector3(0,up.y,destination.Door.z),IndoorPhase.Corridor);
            Walk(destination.Door+up,IndoorPhase.Door);
            Walk(destination.Target+up,IndoorPhase.Room);
            Add(here,IndoorPhase.Room,.48f);
        }

        void SurveyRoute(){
            var s=Plan.Surveyed;
            float y=lowerFloor*Plan.Pitch;
            if(GroundRoom>=0){
                var r=Plan.Rooms[GroundRoom];
                here=r.Target+Vector3.up*y;
                if(Floor==lowerFloor&&Room==GroundRoom){Add(here,IndoorPhase.Room,.48f);return;}
                Walk(r.Door+Vector3.up*y,IndoorPhase.Room);
                Walk(s.Threshold(GroundRoom,y),IndoorPhase.Door);
                sourceEnd=legs.Count;
            }else{
                here=Plan.Entrance-Vector3.forward*1.22f;
                Walk(Plan.Entrance,IndoorPhase.Entrance);
                Walk(new Vector3(s.lobby.center.x,0,s.lobby.center.y),IndoorPhase.Lobby);
            }
            void Follow(Vector3 p)=>Walk(p,IndoorPhase.Corridor);
            if(Floor>lowerFloor){
                var threshold=new Vector3(UseLift?Plan.Elevator.center.x:Plan.LeftFlight,y,Plan.Landing.center.y);
                s.Path(here,threshold,Follow);
                if(UseLift)LiftTrip();else StairsTrip();
            }
            y=Floor*Plan.Pitch;
            s.Path(here,s.Threshold(Room,y),Follow);
            Walk(Plan.Rooms[Room].Door+Vector3.up*y,IndoorPhase.Door);
            Walk(Plan.Rooms[Room].Target+Vector3.up*y,IndoorPhase.Room);
            Add(here,IndoorPhase.Room,.48f);
        }

        void Add(Vector3 to,IndoorPhase phase,float seconds,int level=-1,float openA=0,float openB=0)
        {
            Vector3 dir=to-here;dir.y=0;
            if(dir.sqrMagnitude>.000001f)heading=dir.normalized;
            legs.Add(new Leg{phase=phase,a=here,b=to,forward=heading,start=Duration,end=Duration+seconds,
                level=level,openA=openA,openB=openB});
            Duration+=seconds;here=to;
        }

        void Walk(Vector3 to,IndoorPhase phase,int level=-1)
        {
            float d=Vector3.Distance(here,to);
            if(d<.001f)return;
            Add(to,phase,d/(phase==IndoorPhase.Stairs?.85f:phase==IndoorPhase.Corridor?1.39f:1.13f),level);
        }

        void LiftTrip()
        {
            var e=Plan.Elevator;
            Vector3 stop=new Vector3(e.center.x,lowerFloor*Plan.Pitch,Plan.Landing.center.y);
            Vector3 cab=new Vector3(e.center.x,stop.y,e.center.y);
            Vector3 rise=Vector3.up*((Floor-lowerFloor)*Plan.Pitch);
            Walk(stop,IndoorPhase.Landing);
            heading=Vector3.forward;
            Add(here,IndoorPhase.LiftWait,.33f);
            Add(here,IndoorPhase.LiftWait,.64f,-1,0,1);
            Add(cab,IndoorPhase.LiftBoard,1.87f,-1,1,1);
            Add(here,IndoorPhase.LiftWait,.64f,-1,1,0);
            heading=Vector3.back;
            Add(cab+rise,IndoorPhase.LiftRide,1.6f+rise.y/Min(5,2.15f+.1f*Floor));
            Add(here,IndoorPhase.LiftWait,.64f,-1,0,1);
            Add(stop+rise,IndoorPhase.LiftExit,1.87f,-1,1,1);
            Add(here,IndoorPhase.LiftWait,.64f,-1,1,0);
            Add(here,IndoorPhase.LiftWait,.33f);
        }

        void StairsTrip()
        {
            float left=Plan.LeftFlight,right=Plan.RightFlight,front=Plan.Stairs.yMin;
            float rear=Plan.FlightEnd,turn=(rear+Plan.Stairs.yMax)*.5f;
            for(int i=lowerFloor;i<Floor;i++){
                float bottom=i*Plan.Pitch,mid=(i+.5f)*Plan.Pitch,top=(i+1)*Plan.Pitch;
                Walk(new Vector3(left,bottom,Plan.Landing.center.y),IndoorPhase.Landing);
                Walk(new Vector3(left,bottom,front),IndoorPhase.Stairs,i);
                Walk(new Vector3(left,mid,rear),IndoorPhase.Stairs,i);
                Walk(new Vector3(left,mid,turn),IndoorPhase.Stairs,i);
                Walk(new Vector3(right,mid,turn),IndoorPhase.Stairs,i);
                Walk(new Vector3(right,mid,rear),IndoorPhase.Stairs,i);
                Walk(new Vector3(right,top,front),IndoorPhase.Stairs,i);
                Walk(new Vector3(right,top,Plan.Landing.center.y),IndoorPhase.Landing);
            }
        }

        IndoorPhase Direction(IndoorPhase phase)
        {
            if(Entering)return phase;
            return phase==IndoorPhase.LiftExit?IndoorPhase.LiftBoard:
                   phase==IndoorPhase.LiftBoard?IndoorPhase.LiftExit:phase;
        }

        // First continuous group of matching segments, in playback order.
        public float At(IndoorPhase phase,float fraction=.5f)
        {
            int step=Entering?1:-1;
            for(int i=Entering?0:legs.Count-1;(uint)i<legs.Count;i+=step){
                if(Direction(legs[i].phase)!=phase)continue;
                int j=i;
                while((uint)(j+step)<legs.Count&&Direction(legs[j+step].phase)==phase)j+=step;
                float a=Entering?legs[i].start:Duration-legs[i].end;
                float b=Entering?legs[j].end:Duration-legs[j].start;
                return Lerp(a,b,fraction)/Duration;
            }
            return -1;
        }

        static float Opening(float distance,float clearance)=>
            SmoothStep(0,1,InverseLerp(clearance+.63f,clearance,distance));

        public IndoorPose Sample(float normalizedProgress)
        {
            float clock=Duration*Clamp01(Entering?normalizedProgress:1-normalizedProgress);
            int lo=0,hi=legs.Count-1;
            while(lo<hi){
                int mid=(lo+hi)/2;
                if(legs[mid].end<clock)lo=mid+1;else hi=mid;
            }
            var leg=legs[lo];
            float t=InverseLerp(leg.start,leg.end,clock);
            bool lift=leg.phase==IndoorPhase.LiftRide;
            var p=Vector3.Lerp(leg.a,leg.b,lift?SmoothStep(0,1,t):t);
            if(leg.phase==IndoorPhase.Stairs){
                // Lift *before* the nosing. The landing approach covers the
                // first riser. Reverse playback steps down after clearing it.
                if(leg.b.y>leg.a.y){
                    float s=t*Plan.Steps;
                    int step=FloorToInt(s);
                    float rise=Min(Plan.Steps,step+1+SmoothStep(0,1,(s-step-.5f)*2));
                    p.y=leg.a.y+rise*Plan.Riser;
                }else if(lo+1<legs.Count&&legs[lo+1].b.y>leg.b.y){
                    float gap=Abs(leg.b.z-p.z);
                    p.y+=Plan.Riser*SmoothStep(0,1,1-gap/(.5f*Plan.Tread));
                }
            }
            int level=Clamp(RoundToInt(p.y/Plan.Pitch),0,Floor);
            var dir=leg.forward;
            if(lo>0&&clock-leg.start<.14f){
                var prev=legs[lo-1].forward;
                if(Vector3.Dot(prev,dir)>-.95f)dir=Vector3.Lerp(prev,dir,.5f+(clock-leg.start)/.28f).normalized;
            }else if(lo+1<legs.Count&&leg.end-clock<.14f){
                var next=legs[lo+1].forward;
                if(Vector3.Dot(next,dir)>-.95f)dir=Vector3.Lerp(dir,next,.5f-(leg.end-clock)/.28f).normalized;
            }
            if(!Entering)dir=-dir;
            int active=lo<sourceEnd?GroundRoom:level==Floor?Room:level==lowerFloor?GroundRoom:-1;
            var room=active<0?default:Plan.Rooms[active].Door+Vector3.up*(level*Plan.Pitch);
            return new IndoorPose{
                Position=p,Forward=dir,Phase=Direction(leg.phase),Floor=level,
                BaseFloor=leg.level>=0?leg.level:level,
                Moving=!lift&&(leg.a-leg.b).sqrMagnitude>.000001f,
                LiftY=UseLift?p.y:0,DoorOpen=SmoothStep(leg.openA,leg.openB,t),
                ActiveRoom=active,
                EntryOpen=GroundRoom<0&&!fromPlatform?Opening(Vector3.Distance(p,Plan.Entrance),.47f):0,
                RoomOpen=active<0?0:Opening(Vector3.Distance(p,room),.46f)
            };
        }
    }
}
