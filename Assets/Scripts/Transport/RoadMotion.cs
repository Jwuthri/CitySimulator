using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal enum TrafficHold : byte { None, Signal, Crossing, Queue, Junction, Sign }

    // Index every vehicle before movement so pool order never assigns priority.
    internal sealed class RoadMotion
    {
        internal readonly List<StopMark> stops=new List<StopMark>(8);
        internal float progress, speed, wait;
        internal int stamp, committed=-1, next;
        internal StreetActor pose;
        internal bool live;
        internal int blocker;
        float response,lane;
        int passingId,stoppedAt;
        internal void ResetLane(){
            lane=0;passingId=0;pose.Passing=pose.ReturningToLane=false;
        }

        // Through routes sample each straight grid cell at its boundary.
        // Exclude imported roads, bends, bridges, side streets and stops.
        static bool Straight(Tile[] map,StreetActor a,float length)
        {
            if(map==null)return false;
            int mask=Abs(a.Forward.z)>.999f?5:Abs(a.Forward.x)>.999f?10:0;
            if(mask==0)return false;
            for(float d=0;d<length+Grid.Size;d+=Grid.Size){
                int i=MappedStreets.TileAt(a.Position+a.Forward*d);
                ref var t=ref map[i];
                if(t.kind!=Kind.Road||t.mapped||t.land==Land.Sea||Curves.Curved(t)||t.busMask!=0||t.design==Catalog.Avenue||
                    Streets.Links(map,i%Grid.N,i/Grid.N)!=mask)return false;
            }
            return true;
        }

        void ChangeLane(TrafficProximity index,Tile[] map,Obstacle ahead,float cruise,float goal,float dt)
        {
            if(!pose.Passing){
                if(!pose.Through||pose.Model>=6||ahead.pedestrian||ahead.gap>10||ahead.gap<1||
                    ahead.speed<1.5f||ahead.speed>3.1f||cruise-ahead.speed<1.45f||speed<2)return;
                // Allow for acceleration and the distance an opposing car
                // could cover during the pass. Never overtake a stopped queue.
                const float sight=110;
                if(goal-progress<60||next<stops.Count&&stops[next].distance-progress<60||
                    !Straight(map,pose,64)||!index.ClearPass(pose,ahead.id,sight,out float lead)||lead<7)return;
                passingId=ahead.id;pose.Passing=true;
            }
            var home=pose;
            home.Position+=MappedStreets.Right(pose.Forward)*(3.48f*SmoothStep(0,1,lane));
            if(!pose.ReturningToLane){
                bool clear=index.ClearPass(home,passingId,55,out float lead);
                // Abort behind the truck while there is room. Once level,
                // keep the adjacent lane until the rear bumper is clear.
                if(lead<=-8 || (!clear && lead>=7))pose.ReturningToLane=true;
            }
            lane=MoveTowards(lane,pose.ReturningToLane?0:1,dt/1.65f);
            if(lane==0)ResetLane();
        }

        internal static float Nose(StreetActor a)=>a.Model>=6?2.78f:a.Model==0?2.06f:2.39f;

        internal void Start(JunctionNetwork junctions,List<Vector3> path,List<float> meters,StreetActor a,float d)
        {
            live=true;progress=d;speed=a.Speed;wait=response=0;pose=a;blocker=0;ResetLane();
            junctions.Collect(path,meters,stops);
            stoppedAt=committed=-1;next=0;
            while(next<stops.Count && stops[next].distance<d+Nose(a)-.04f)next++;
        }

        internal void Position(List<Vector3> path,List<float> meters)
        {
            int k=meters.BinarySearch(progress);
            k=Clamp(k<0?~k:k,1,path.Count-1);
            float t=InverseLerp(meters[k-1],meters[k],progress);
            Vector3 p=Vector3.Lerp(path[k-1],path[k],t);
            Vector3 forward=(path[k]-path[k-1]).normalized;
            float blend=Min(2.2f,.5f*(meters[k]-meters[k-1]));
            if(blend>.001f){
                if(k>1&&progress-meters[k-1]<blend)
                    forward=Vector3.Lerp(forward,(path[k-1]-path[k-2]).normalized,.5f*SmoothStep(1,0,(progress-meters[k-1])/blend));
                else if(k+1<path.Count && meters[k]-progress<blend)
                    forward=Vector3.Lerp(forward,(path[k+1]-path[k]).normalized,.5f*SmoothStep(1,0,(meters[k]-progress)/blend));
            }
            forward.y=0;
            if(forward.sqrMagnitude>.001f)pose.Forward=forward.normalized;
            if(lane>0)p-=MappedStreets.Right(pose.Forward)*(3.48f*SmoothStep(0,1,lane));
            pose.Position=p;pose.Tile=MappedStreets.TileAt(p);pose.Speed=speed;
            pose.RouteMeter=progress;
        }

        internal void Advance(JunctionNetwork junctions,TrafficProximity index,List<Vector3> path,List<float> meters,
            float dt,float seconds,float cruise,float goal,Tile[] map=null)
        {
            if(dt<=0)return;
            const float accel=1.14f;
            float brake=accel*1.82f;
            float horizon=Clamp(speed*speed/(2*brake)+12,22,46);
            float gap=float.PositiveInfinity,leader=0;
            TrafficHold reason=TrafficHold.None;
            while(next<stops.Count && stops[next].distance<progress+Nose(pose)-.05f)next++;
            var obstacle=index.Ahead(pose,speed,path,meters,progress,horizon);
            if(pose.Through){
                float previousLane=lane;
                ChangeLane(index,map,obstacle,cruise,goal,dt);
                if(pose.Passing){
                    var opposite=pose;
                    opposite.Position-=MappedStreets.Right(pose.Forward)*(3.48f*SmoothStep(1,0,previousLane));
                    var left=index.Ahead(opposite,speed,null,null,0,horizon);
                    if(lane>=.6f||left.gap<obstacle.gap)obstacle=left;
                    if(!pose.ReturningToLane && lane>=.6f)cruise=Max(cruise,5.9f);
                }
            }
            blocker=0;
            if(next<stops.Count){
                var mark=stops[next];
                float room=mark.distance-Nose(pose)-progress;
                if(room<horizon && committed!=next){
                    var arm=junctions.Arms[mark.arm];
                    Lamp light=arm.sign==RoadSign.Lights?arm.Light(seconds):Lamp.Green;
                    if(arm.sign!=RoadSign.Lights){
                        if(room<.2f && speed<.1f && wait>=1.2f)stoppedAt=next;
                        bool mustStop=arm.sign==RoadSign.Stop && stoppedAt!=next;
                        if(mustStop || room<10 && index.GiveWay(pose,arm,arm.rules))light=Lamp.Red;
                        else if(arm.sign==RoadSign.Yield && room<7)cruise=Min(cruise,2.5f);
                    }
                    // Check for a stationary tail beyond the far crosswalk
                    // before committing. The ordinary braking horizon can end
                    // inside the junction. Gaps already include car spacing.
                    float exit=room+2*arm.stop+2*Nose(pose)+1;
                    if(light==Lamp.Green && room<9 && exit>horizon && obstacle.gap>room)
                        obstacle=index.Ahead(pose,speed,path,meters,progress,exit);
                    // An amber dilemma zone: a car that cannot stop without
                    // emergency braking clears the junction before cross flow.
                    if(light==Lamp.Amber && speed>.5f && room<speed*speed/(2*brake)+.15f)committed=next;
                    else if(light!=Lamp.Green){
                        gap=Max(0,room);reason=arm.sign==RoadSign.Lights?TrafficHold.Signal:TrafficHold.Sign;
                    }else if(!obstacle.pedestrian && obstacle.gap>room &&
                        obstacle.gap<exit && obstacle.speed<.35f){
                        gap=Max(0,room);reason=TrafficHold.Junction;
                    }
                }
            }
            if(obstacle.gap<gap-.01f){
                gap=Max(0,obstacle.gap);leader=Max(0,obstacle.speed);
                reason=obstacle.pedestrian?TrafficHold.Crossing:TrafficHold.Queue;
                blocker=obstacle.id;
            }
            // Allow for reaction time and the braking distance of the leader.
            // Read the next few metres of lane so through traffic also
            // eases into a tight turn before changing heading.
            float wanted=cruise;
            if(pose.Through){
                int corner=meters.BinarySearch(progress+5.5f);
                corner=Clamp(corner<0?~corner:corner,1,path.Count-1);
                float alignment=Vector3.Dot(pose.Forward,(path[corner]-path[corner-1]).normalized);
                wanted*=Lerp(.57f,1,InverseLerp(.28f,.99f,alignment));
            }
            if(reason!=TrafficHold.None){
                float safe=Sqrt(leader*leader+2*brake*Max(0,gap-.38f*speed));
                wanted=Min(wanted,safe);
                if(gap<.10f && leader<.1f)wanted=0;
                if(wanted<safe-.01f && gap>2.5f)reason=TrafficHold.None;
            }
            float old=speed;
            if(wanted<=.01f && speed<.09f && reason!=TrafficHold.None)
                response=.32f+.025f*(Abs(pose.Key)%11);
            if(response>0){response=Max(0,response-dt);wanted=0;}
            speed=MoveTowards(speed,wanted,dt*(speed>wanted?brake:accel));
            float delta=.5f*(speed+old)*dt;
            float limit=Min(gap,Max(0,goal-progress));
            if(delta>limit){delta=limit;speed=Min(speed,delta/dt);}
            progress+=delta;
            if(reason==TrafficHold.None&&response>0)reason=pose.Hold;
            pose.Hold=reason;
            pose.Braking=(old>speed+.001f || reason!=TrafficHold.None&&speed<.55f);
            wait=speed<.15f && reason!=TrafficHold.None?wait+dt:0;
            Position(path,meters);
        }
    }
}
