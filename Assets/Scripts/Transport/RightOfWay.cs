using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class TrafficProximity
    {
        // Separating axes of both oriented bodies. Positive values are
        // clearances. Retain the previous separation so a seeded overlap
        // can unwind instead of pinning both actors in place.
        static float Separation(in StreetActor a,in Entry b,Vector3 at){
            var d=at-a.Position;
            var f=a.Forward;
            float l=HalfLength(a),w=HalfWidth(a);
            if(b.walker)return Max(Abs(Vector3.Dot(d,f))-l-.32f,Abs(d.x*f.z-d.z*f.x)-w-.32f);
            float c=Abs(Vector3.Dot(f,b.f)),s=Abs(f.x*b.f.z-f.z*b.f.x);
            float one=Max(Abs(Vector3.Dot(d,f))-l-b.half*c-b.width*s,
                Abs(d.x*f.z-d.z*f.x)-w-b.width*c-b.half*s);
            float two=Max(Abs(Vector3.Dot(d,b.f))-b.half-l*c-w*s,
                Abs(d.x*b.f.z-d.z*b.f.x)-b.width-w*c-l*s);
            return Max(one,two);
        }

        internal bool Occupied(in StreetActor actor)=>Closing(actor,actor,0,out _,true);

        internal bool Closing(in StreetActor prior,in StreetActor next,float dt,out TrafficHold reason,bool entering=false){
            int cx=FloorToInt(next.Position.x/Cell),cz=FloorToInt(next.Position.z/Cell);
            int id=Identity(next);
            reason=TrafficHold.None;
            for(int z=cz-1;z<=cz+1;z++)
            for(int x=cx-1;x<=cx+1;x++)
            for(int k=heads[Bucket(x,z)];k!=0;k=entries[k].next){
                ref readonly var b=ref entries[k];
                if(b.x!=x||b.z!=z||!b.walker&&b.id==id)continue;
                var delta=b.p-next.Position;
                if(Abs(delta.y)>1.65f||delta.sqrMagnitude>121)continue;
                // Another vehicle might brake before completing its step.
                // Check the current position as well as its projected one.
                float gap=Separation(next,b,b.p);
                if(entering){
                    if(gap>=.35f)continue;
                }else if(gap>=.16f||gap>=Separation(prior,b,b.p)-.0001f){
                    if(dt==0||b.speed==0)continue;
                    var at=b.p+b.f*(dt*b.speed);
                    gap=Separation(next,b,at);
                    if(gap>=.16f||gap>=Separation(prior,b,at)-.0001f)continue;
                }
                reason=b.walker?TrafficHold.Crossing:b.urgent?TrafficHold.Response:TrafficHold.Queue;
                return true;
            }
            return false;
        }

        int urgentCount;
        // Pull towards the curb only when the response unit can use the
        // centre safely. Neither vehicle should move onto a sidewalk.
        internal float Corridor(in StreetActor a,float offset,int drivingSide=1){
            if(urgentCount==0)return 0;
            var f=a.Forward;var right=MappedStreets.Right(f)*drivingSide;
            var home=a.Position-offset*drivingSide*right;
            float reach=a.Urgent?60:32;
            var p=home+f*(a.Urgent?-10:10);
            var q=home+f*(a.Urgent?reach:-reach);
            bool makeRoom=false;
            for(int z=FloorToInt((Min(p.z,q.z)-6)/Cell);z<=FloorToInt((Max(p.z,q.z)+6)/Cell);z++)
            for(int x=FloorToInt((Min(p.x,q.x)-6)/Cell);x<=FloorToInt((Max(p.x,q.x)+6)/Cell);x++)
            for(int k=heads[Bucket(x,z)];k!=0;k=entries[k].next){
                ref readonly var b=ref entries[k];
                if(b.x!=x||b.z!=z||b.id==Identity(a))continue;
                var d=b.p-home;
                float along=Vector3.Dot(f,d),side=Vector3.Dot(right,d);
                if(Abs(d.y)>1.45f||side< -5||side>3)continue;
                float dot=Vector3.Dot(f,b.f);
                if(a.Urgent){
                    if(along< -9||along>reach)continue;
                    if(b.walker||dot<.96f||b.bus||b.passing)return 0;
                    if(!b.urgent&&along<21&&side>.39f)makeRoom=true;
                }else{
                    if(b.walker&&Abs(along)<7&&side>.6f&&side<2.64f)return 0;
                    if(b.urgent&&along>=-reach&&along<8&&dot>.96f&&side>=-2.3f&&side<1.2f)
                        makeRoom=true;
                }
            }
            return makeRoom?(a.Urgent?-1.79f:.67f):0;
        }

        // Take a snapshot of each approaching driver's intended path before
        // any driver moves. Separate parallel lanes can use the same green.
        // Unlike cars, scheduled buses do not run RoadMotion.Request.
        // Reserve a crossing turn from the nose entering until the tail clears.
        readonly HashSet<int> coachTurns=new HashSet<int>();
        internal void ReserveCoachTurn(int node)=>coachTurns.Add(node);
        internal bool CoachTurning(int node)=>coachTurns.Contains(node);

        internal bool FacingStoppedCoach(in StreetActor car){
            int cx=FloorToInt(car.Position.x/Cell),cz=FloorToInt(car.Position.z/Cell);
            for(int z=cz-1;z<=cz+1;z++)
            for(int x=cx-1;x<=cx+1;x++)
            for(int k=heads[Bucket(x,z)];k!=0;k=entries[k].next){
                ref readonly var b=ref entries[k];
                if(b.x!=x||b.z!=z||!b.bus||!b.queued||Vector3.Dot(car.Forward,b.f)>-.35f)continue;
                var d=b.p-car.Position;
                if(Abs(d.y)<1.65f&&Vector3.Dot(d,car.Forward)>0&&Vector3.Dot(d,b.f)<0&&
                   Separation(car,b,b.p)<1.6f)return true;
            }
            return false;
        }

        const int Samples=10;
        struct RequestInfo {
            internal int node,id;
            internal float eta;
            internal bool priority,turn;
            internal TrafficHold blocked;
        }
        readonly RequestInfo[] requests=new RequestInfo[Transit.DrawCapacity+1];
        readonly Vector3[] traces=new Vector3[(Transit.DrawCapacity+1)*Samples];
        int requestCount;

        internal void Request(RoadMotion m,List<Vector3> path,List<float> meters,JunctionNetwork network,float seconds){
            m.request=-1;
            if(m.next>=m.stops.Count||requestCount>=requests.Length)return;
            var stop=m.stops[m.next];var a=m.pose;
            float room=stop.distance-m.progress-RoadMotion.Nose(a);
            if(room>9||room<-.05f)return;
            var arm=network.Arms[stop.arm];
            if(CoachTurning(arm.id))return;
            if(arm.sign==RoadSign.Lights && arm.Movement(seconds,stop.left)!=Lamp.Green)return;
            if(arm.sign==RoadSign.Stop && (room>.2f||m.wait<1.2f))return;
            if(arm.sign!=RoadSign.Lights&&GiveWay(a,arm,arm.rules))return;
            int index=m.request=requestCount++;
            var r=new RequestInfo{node=arm.Controller,id=Identity(a),priority=a.Urgent,
                eta=Max(0,room)/Max(1.4f,m.speed)-Min(2,m.wait*.1f)};
            float reach=room+2*arm.stop+2*RoadMotion.Nose(a)+1.2f;
            var obstacle=Ahead(a,m.speed,path,meters,m.progress,reach);
            if(obstacle.gap<reach&&obstacle.gap>=room-.05f&&(obstacle.speed<.8f||obstacle.pedestrian))
                r.blocked=obstacle.pedestrian?TrafficHold.Crossing:TrafficHold.Junction;
            int start=index*Samples;
            for(int j=0;j<Samples;j++){
                float at=stop.distance+(reach-room-RoadMotion.Nose(a))*j/(Samples-1);
                // Only the exit heading participates in turn priority.
                if(j<Samples-1&&!RoadMotion.ReferenceSampling){
                    traces[start+j]=RoadMotion.Point(path,meters,at,out _);
                    continue;
                }
                RoadMotion.Sample(path,meters,at,out traces[start+j],out var heading);
                if(j==Samples-1)r.turn=Vector3.Dot(heading,arm.approach)<.8f;
            }
            requests[index]=r;
        }

        bool Intersects(int a,int b){
            for(int i=a*Samples;i<(a+1)*Samples;i++)
            for(int j=b*Samples;j<(b+1)*Samples;j++)
                if((traces[i]-traces[j]).sqrMagnitude<2.72f*2.72f)return true;
            return false;
        }

        internal bool Denied(RoadMotion m,out TrafficHold reason){
            reason=TrafficHold.None;
            int slot=m.request;
            if((uint)slot>=requestCount)return false;
            ref readonly var a=ref requests[slot];
            if(a.id!=Identity(m.pose))return false;
            if(a.blocked!=TrafficHold.None){reason=a.blocked;return true;}
            for(int i=0;i<requestCount;i++){
                ref readonly var b=ref requests[i];
                if(i==slot||a.node!=b.node||b.blocked!=TrafficHold.None)continue;
                // No waiting for somebody a full crossing time away. Ties
                // break by service, straight ahead, then stable actor ID.
                if(b.eta>a.eta+2.2f)continue;
                if(a.priority!=b.priority){if(a.priority)continue;}
                else if(a.turn!=b.turn){if(!a.turn)continue;}
                else if(a.eta<b.eta||a.eta==b.eta&&a.id<b.id)continue;
                if(!Intersects(slot,i))continue;
                reason=b.priority?TrafficHold.Response:TrafficHold.Junction;
                return true;
            }
            return false;
        }
    }
}
