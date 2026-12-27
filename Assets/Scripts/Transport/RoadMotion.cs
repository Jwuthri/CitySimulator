using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal enum TrafficHold : byte { None, Signal, Crossing, Queue, Junction }

    // A follower advances only along its assigned lane. A snapshot of every
    // vehicle is indexed before movement so pool order never assigns priority.
    internal sealed class RoadMotion
    {
        internal readonly List<StopMark> stops=new List<StopMark>(8);
        internal float progress, speed, wait;
        internal int stamp, committed=-1, next;
        internal StreetActor pose;
        internal bool live;
        internal int blocker;
        float response;

        internal static float Nose(StreetActor a)=>a.Model>=6?2.78f:a.Model==0?2.06f:2.39f;

        internal void Start(JunctionNetwork junctions,List<Vector3> path,List<float> meters,StreetActor a,float d)
        {
            live=true;progress=d;speed=a.Speed;wait=response=0;pose=a;blocker=0;
            junctions.Collect(path,meters,stops);
            committed=-1;next=0;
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
            pose.Position=p;pose.Tile=MappedStreets.TileAt(p);pose.Speed=speed;
            pose.RouteMeter=progress;
        }

        internal void Advance(JunctionNetwork junctions,TrafficProximity index,List<Vector3> path,List<float> meters,
            float dt,float seconds,float cruise,float goal)
        {
            if(dt<=0)return;
            float accel=RealRegion.Active?.68f:1.14f;
            float brake=accel*1.82f;
            float horizon=Clamp(speed*speed/(2*brake)+12,22,46);
            float gap=float.PositiveInfinity,leader=0;
            TrafficHold reason=TrafficHold.None;
            while(next<stops.Count && stops[next].distance<progress+Nose(pose)-.05f)next++;
            var obstacle=index.Ahead(pose,speed,path,meters,progress,horizon);
            blocker=0;
            if(next<stops.Count){
                var mark=stops[next];
                float room=mark.distance-Nose(pose)-progress;
                if(room<horizon && committed!=next){
                    var arm=junctions.Arms[mark.arm];
                    Lamp light=arm.Light(seconds);
                    // An amber dilemma zone: a car that cannot stop without
                    // emergency braking clears the junction before cross flow.
                    if(light==Lamp.Amber && speed>.5f && room<speed*speed/(2*brake)+.15f)committed=next;
                    else if(light!=Lamp.Green){
                        gap=Max(0,room);reason=TrafficHold.Signal;
                    }else if(!obstacle.pedestrian && obstacle.gap>room &&
                        obstacle.gap<room+2*arm.stop+2 && obstacle.speed<.15f){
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
