using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal enum TrafficHold : byte { None, Signal, Crossing, Queue, Junction, Sign, Response, Marshal }

    // Index every vehicle before movement so pool order never assigns priority.
    internal sealed class RoadMotion
    {
        internal readonly List<StopMark> stops=new List<StopMark>(8);
        internal float progress, speed, wait,inspectAfter;
        internal int checkedVersion=-1;
        internal int stamp, committed=-1, next;
        internal StreetActor pose;
        internal HeavyRoads.Course haul;
        internal bool live,entering;
        internal int blocker,request=-1;
        float response,lane,offset;
        Vector3 springRate;
        int passingId,stoppedAt,retreat=-1;
        internal void ResetLane(){
            lane=offset=0;passingId=0;pose.Passing=pose.ReturningToLane=false;
        }

        // Through routes sample each straight grid cell at its boundary.
        // Exclude imported roads, bends, bridges, side streets and stops.
        static bool Straight(Tile[] map,in StreetActor a,float length,bool yielding=false)
        {
            if(map==null)return false;
            int mask=Abs(a.Forward.z)>.999f?5:Abs(a.Forward.x)>.999f?10:0;
            if(mask==0)return false;
            for(float d=0;d<length+Grid.Size;d+=Grid.Size){
                int i=MappedStreets.TileAt(a.Position+a.Forward*d);
                ref var t=ref map[i];
                if(t.kind!=Kind.Road||t.mapped||t.lanes!=0||t.land==Land.Sea||Curves.Curved(t)||t.Median!=0||
                    !yielding&&(t.busMask!=0||t.design==Catalog.Avenue)||
                    Streets.Links(map,i%Grid.N,i/Grid.N)!=mask)return false;
            }
            return true;
        }

        // Imported roads can be narrow, one-way or left-hand traffic.
        // Measure the available space on the road under the vehicle.
        float ResponseOffset(TrafficProximity index,Tile[] map,List<Vector3> path,List<float> meters,out bool yielding,float laneSpace){
            yielding=false;
            if(map==null&&laneSpace>0&&!pose.Passing&&(next==stops.Count||stops[next].distance-progress>15)){
                float shift=Clamp(index.Corridor(pose,offset,1),-laneSpace,laneSpace);
                yielding=shift!=0&&!pose.Urgent;
                return shift;
            }
            if(pose.Passing||map==null||(uint)pose.Tile>=map.Length||
               next<stops.Count&&stops[next].distance-progress<(pose.Urgent?26:11))return 0;
            ref var tile=ref map[pose.Tile];
            var streets=tile.mapped&&RealRegion.Active?MappedStreets.For(RealRegion.Current):null;
            int side=streets?.side??1;
            float desired=index.Corridor(pose,offset,side);
            if(desired==0)return 0;
            float ahead=pose.Urgent?20:1;
            if(streets!=null){
                int edge=streets.Closest(pose.Position,pose.Forward,out _);
                if(edge<0||!streets.CanDrive(edge))return 0;
                ref var span=ref streets.spans[edge>>1];
                if(span.oneWay!=0||span.half<3.86f||Vector3.Dot(pose.Forward,streets.Dir(edge))<.995f)return 0;
                Sample(path,meters,progress+ahead+4,out var p,out var f);
                if(Vector3.Dot(f,pose.Forward)<.994f||Abs(Vector3.Dot(p-pose.Position,MappedStreets.Right(f))+offset)> .45f)return 0;
            }else{
                if(tile.mapped||tile.kind!=Kind.Road||!Straight(map,pose,ahead,true))return 0;
                int dir=Abs(pose.Forward.x)>.9f?(pose.Forward.x>0?1:3):(pose.Forward.z>0?0:2);
                if(!pose.Urgent&&Streets.CurbDirection(map,pose.Tile)==dir)return 0;
            }
            yielding=!pose.Urgent;
            return desired*side;
        }

        void ChangeLane(TrafficProximity index,Tile[] map,Obstacle ahead,float cruise,float goal,float dt)
        {
            if(!pose.Passing){
                if(pose.Urgent||Abs(offset)>.01f||!pose.Through||pose.Model>=6||ahead.pedestrian||ahead.gap>10||ahead.gap<1||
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

        internal static float Nose(in StreetActor a)=>a.Heavy||a.Model>=6?2.78f:a.Model==0?2.06f:2.39f;

        internal bool AtJunction(JunctionNetwork network){
            float nose=Nose(pose);
            if(next<stops.Count&&stops[next].distance-progress-nose<=4)return true;
            if(next==0)return false;
            var last=stops[next-1];
            return progress-nose<last.distance+Max(last.groupSpan,2*network.Arms[last.arm].stop);
        }

        internal void Start(JunctionNetwork junctions,List<Vector3> path,List<float> meters,StreetActor a,float d)
        {
            junctions.Collect(path,meters,stops);
            StartWithStops(a,d);
        }

        // The checked haul was extended or diverted between junctions.
        // Stop indices into the previous polyline no longer identify a signal.
        internal void RefreshHaul(JunctionNetwork junctions,List<Vector3> path,List<float> meters){
            junctions.Collect(path,meters,stops);
            next=0;retreat=stoppedAt=committed=request=-1;
            while(next<stops.Count&&stops[next].distance<progress+Nose(pose)-.04f)next++;
        }

        internal void StartWithStops(StreetActor a,float d){
            springRate=default;
            checkedVersion=-1;entering=live=true;progress=d;speed=a.Speed;wait=response=0;pose=a;blocker=0;ResetLane();request=-1;
            retreat=stoppedAt=committed=-1;next=0;
            while(next<stops.Count && stops[next].distance<d+Nose(a)-.04f)next++;
        }

        // When a trip first comes into range the scheduled position might
        // already belong to a queue. Join at the first free point behind it.
        internal bool Enter(TrafficProximity traffic,List<Vector3> path,List<float> meters){
            var candidate=pose;
            float d=progress;
            while(traffic.Occupied(candidate)){
                if(d<=0||progress-d>22)return false;
                d=Max(0,d-.55f);
                Sample(path,meters,d,out candidate.Position,out candidate.Forward);
            }
            if(d<progress){
                progress=d;speed=0;
                while(next>0&&stops[next-1].distance>=progress+Nose(pose)-.04f)next--;
                Position(path,meters);
            }
            entering=false;
            return true;
        }

        internal void Position(List<Vector3> path,List<float> meters)
        {
            Sample(path,meters,progress,out var p,out var f);
            ApplyPosition(p,f,path,meters);
        }

        void ApplyPosition(Vector3 p,Vector3 f,List<Vector3> path,List<float> meters){
            if(haul!=null){
                var sample=haul.At(progress);
                p=sample.p;f=sample.f;
                offset=lane=0;
            }
            pose.Steering=0;
            if(pose.Kind==StreetKind.Driver&&meters[^1]-progress>.05f){
                const float span=2.65f;
                Sample(path,meters,Min(meters[^1],progress+span),out _,out var nose);
                float turn=f.z*nose.x-f.x*nose.z;
                pose.Steering=Clamp(Atan(turn),-.48f,.48f);
            }
            if(f.sqrMagnitude>.001f)pose.Forward=f;
            if(offset!=0)p+=MappedStreets.Right(pose.Forward)*offset;
            if(lane>0)p-=MappedStreets.Right(pose.Forward)*(3.48f*SmoothStep(0,1,lane));
            // Steering stays horizontal. Pitch the body from the actual wheelbase
            // so a lorry follows both the rising and falling halves of a deck.
            if((p.y>Streets.Surface+.002f||p.y<0)&&pose.Bay==0&&path.Count>1){
                float half=pose.Freight?1.92f:1.34f;
                var front=Point(path,meters,Min(meters[^1],progress+half),out _);
                var back=Point(path,meters,Max(0,progress-half),out _);
                pose.Grade=Clamp((front-back).normalized.y,-.15f,.15f);
            }else if(pose.Bay==0)pose.Grade=0;
            if(haul!=null)pose.Grade=Clamp(pose.Grade,-.06f,.06f);
            pose.Position=p;pose.Tile=MappedStreets.TileAt(p);pose.Speed=speed;
            pose.RouteMeter=progress;
        }

        internal static bool ReferenceSampling,VerifySampling;
        internal static int LookupChecks,WalkChecks;

        // Match List<float>.BinarySearch including its midpoint on duplicate
        // distances. Avoid generic comparer dispatch on every path sample.
        static int Locate(List<float> meters,float d){
            if(ReferenceSampling)return meters.BinarySearch(d);
            int lo=0,hi=meters.Count-1;
            while(lo<=hi){
                int mid=lo+((hi-lo)>>1);
                int order=meters[mid].CompareTo(d);
                if(order<0)lo=mid+1;
                else if(order>0)hi=mid-1;
                else return CheckedIndex(meters,d,mid);
            }
            return CheckedIndex(meters,d,~lo);
        }
        static int CheckedIndex(List<float> meters,float d,int k){
            if(VerifySampling){
                LookupChecks++;
                if(k!=meters.BinarySearch(d))throw new System.InvalidOperationException("Route lookup mismatch");
            }
            return k;
        }

        internal static Vector3 Point(List<Vector3> path,List<float> meters,float progress,out int k){
            k=Locate(meters,progress);
            k=Clamp(k<0?~k:k,1,path.Count-1);
            float t=InverseLerp(meters[k-1],meters[k],progress);
            return Vector3.Lerp(path[k-1],path[k],t);
        }

        internal static void Sample(List<Vector3> path,List<float> meters,float progress,out Vector3 p,out Vector3 heading){
            p=Point(path,meters,progress,out int k);
            Vector3 forward=(path[k]-path[k-1]).normalized;
            float blend=Min(2.2f,.5f*(meters[k]-meters[k-1]));
            if(blend>.001f){
                if(k>1&&progress-meters[k-1]<blend)
                    forward=Vector3.Lerp(forward,(path[k-1]-path[k-2]).normalized,.5f*SmoothStep(1,0,(progress-meters[k-1])/blend));
                else if(k+1<path.Count && meters[k]-progress<blend)
                    forward=Vector3.Lerp(forward,(path[k+1]-path[k]).normalized,.5f*SmoothStep(1,0,(meters[k]-progress)/blend));
            }
            forward.y=0;
            heading=forward.normalized;
        }

        // A camera reseed can put an oncoming driver beyond the bar after
        // a coach has committed. Back along the approach only while that
        // turn owns the junction. Never displace another vehicle or walker.
        bool ClearCoachTurn(JunctionNetwork junctions,TrafficProximity index,List<Vector3> path,List<float> meters,float dt){
            if(retreat<0){
                if(next==0||wait<2||speed>.05f||pose.Hold!=TrafficHold.Queue||pose.Passing||Abs(offset)>.01f)return false;
                var last=stops[next-1];
                var arm=junctions.Arms[last.arm];
                if(!index.CoachTurning(arm.id)||progress-last.distance>arm.stop||
                   Vector3.Dot(arm.approach,pose.Forward)<.5f||!index.FacingStoppedCoach(pose))return false;
                retreat=next-1;
            }
            var bar=stops[retreat];
            if(!index.CoachTurning(junctions.Arms[bar.arm].id)){
                retreat=-1;return false;
            }
            float target=Max(0,bar.distance-Nose(pose)-.05f);
            float at=MoveTowards(progress,target,dt*1.2f);
            var proposed=pose;
            Sample(path,meters,at,out proposed.Position,out proposed.Forward);
            if(!index.Closing(pose,proposed,dt,out _))progress=at;
            speed=0;pose.Braking=true;pose.Hold=TrafficHold.Junction;
            Position(path,meters);
            if(progress<=target){
                next=retreat;retreat=committed=stoppedAt=-1;wait=0;
            }
            return true;
        }

        static float Braking(float rain)=>1.14f*1.82f*(1-.17f*rain);
        internal bool ClearAmber(float room,float rain)=>speed>.5f&&room<speed*speed/(2*Braking(rain))+.15f;

        internal void Advance(JunctionNetwork junctions,TrafficProximity index,List<Vector3> path,List<float> meters,
            float dt,float seconds,float cruise,float goal,Tile[] map=null,float laneSpace=0,float rain=0)
        {
            if(dt<=0)return;
            // A loaded van pulls away more slowly. Taper acceleration
            // close to cruise speed without weakening emergency braking.
            bool heavy=pose.Heavy||pose.Model>=6;
            float accel=(pose.Urgent?1.95f:heavy?1.05f:1.55f)*Lerp(1,.65f,InverseLerp(.60f,1,speed/Max(1,cruise)));
            float slope=CityGrade.Slope(pose.Position,pose.Forward);
            // Limit downhill speed before computing the safe stopping horizon.
            cruise*=1-Min(.35f,Max(0,slope)*(heavy?1.8f:1.05f)+Max(0,-slope)*.55f);
            accel=Max(.42f,accel-Clamp(slope*4,-.45f,.85f));
            float brake=Max(1.2f,Braking(rain)+Clamp(slope*6,-1.1f,.75f));
            float horizon=Clamp(speed*speed/(2*brake)+12,22,46);
            float gap=float.PositiveInfinity,leader=0;
            TrafficHold reason=TrafficHold.None;
            while(next<stops.Count && stops[next].distance<progress+Nose(pose)-.05f)next++;
            if(ClearCoachTurn(junctions,index,path,meters,dt))return;
            float priorOffset=offset;
            float desired=ResponseOffset(index,map,path,meters,out bool yielding,laneSpace);
            if(haul!=null)desired=0;
            offset=MoveTowards(offset,desired,dt*(pose.Urgent?1.18f:.63f));
            var obstacle=index.Ahead(pose,speed,path,meters,progress,horizon);
            if(yielding){
                cruise=Min(cruise,1.15f);reason=TrafficHold.Response;
            }else if(pose.Urgent&&Abs(offset)>1.55f){
                obstacle=index.Ahead(pose,speed,null,null,0,horizon);
            }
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
                    Lamp light=arm.sign==RoadSign.Lights?arm.Movement(seconds,mark.left):Lamp.Green;
                    if(arm.sign!=RoadSign.Lights){
                        if(room<.2f && speed<.1f && wait>=1.2f)stoppedAt=next;
                        bool mustStop=arm.sign==RoadSign.Stop && stoppedAt!=next;
                        if(mustStop || room<10 && index.GiveWay(pose,arm,arm.rules))light=Lamp.Red;
                        else if(arm.sign==RoadSign.Yield && room<7)cruise=Min(cruise,2.5f);
                    }
                    // Check for a stationary tail beyond the far crosswalk
                    // before committing. The ordinary braking horizon can end
                    // inside the junction. Gaps already include car spacing.
                    float exit=room+Max(2*arm.stop,mark.groupSpan)+2*Nose(pose)+1.2f;
                    bool amber=light==Lamp.Amber&&ClearAmber(room,rain);
                    if((light==Lamp.Green||amber) && room<9 && exit>horizon && obstacle.gap>room)
                        obstacle=index.Ahead(pose,speed,path,meters,progress,exit);
                    // An amber dilemma zone: a car that cannot stop without
                    // emergency braking clears the junction before cross flow.
                    if(room<9 && index.CoachTurning(arm.id)){
                        gap=Max(0,room);reason=TrafficHold.Junction;
                    }else if(light!=Lamp.Green&&!amber){
                        gap=Max(0,room);reason=arm.sign==RoadSign.Lights?TrafficHold.Signal:TrafficHold.Sign;
                    }else if(room<9 && index.Denied(this,out var denial)){
                        gap=Max(0,room);reason=denial;
                    }else if(obstacle.gap>room && obstacle.gap<exit &&
                             (obstacle.pedestrian||obstacle.speed<.8f)){
                        gap=Max(0,room);reason=TrafficHold.Junction;
                    }else if(amber)committed=next;
                }
            }
            if(obstacle.gap<gap-.01f){
                gap=Max(0,obstacle.gap);leader=Max(0,obstacle.speed);
                reason=obstacle.pedestrian?TrafficHold.Crossing:TrafficHold.Queue;
                blocker=obstacle.id;
            }
            // Read direction ahead on the actual route, including while queued.
            pose.Indicator=0;
            if(pose.Passing)pose.Indicator=(sbyte)(pose.ReturningToLane?1:-1);
            else if(path.Count>1&&pose.Kind==StreetKind.Driver){
                int ahead=Locate(meters,progress+Clamp(6+speed*1.6f,9,19));
                ahead=Clamp(ahead<0?~ahead:ahead,1,path.Count-1);
                var turnVector=path[ahead]-path[ahead-1];
                float cross=pose.Forward.z*turnVector.x-pose.Forward.x*turnVector.z;
                if(cross*cross>.42f*turnVector.sqrMagnitude)pose.Indicator=(sbyte)(cross>0?1:-1);
                else if(map!=null&&(uint)pose.Tile<map.Length&&map[pose.Tile].lanes!=0&&
                        !Curves.Curved(map[pose.Tile])&&!AtJunction(junctions)){
                    var axis=Abs(pose.Forward.x)>.7f?Vector3.right*Sign(pose.Forward.x):Vector3.forward*Sign(pose.Forward.z);
                    var target=Point(path,meters,progress+10,out _);
                    float shift=Vector3.Dot(target-pose.Position,MappedStreets.Right(axis));
                    if(Abs(shift)>1.25f&&Vector3.Dot(target-pose.Position,axis)>8){
                        pose.Indicator=(sbyte)Sign(shift);
                        if(index.MergeBusy(pose,axis,shift))cruise=Min(cruise,1.25f);
                    }
                }
            }
            float wanted=cruise;
            if(pose.Kind==StreetKind.Driver&&path.Count>1){
                int corner=Locate(meters,progress+Clamp(speed*1.45f,4,10));
                corner=Clamp(corner<0?~corner:corner,1,path.Count-1);
                float alignment=Vector3.Dot(pose.Forward,(path[corner]-path[corner-1]).normalized);
                // Slow for the bend before the front axle enters the turn.
                // Tight corners on fast roads also need an absolute limit.
                float bend=InverseLerp(.99f,.30f,alignment);
                wanted=Lerp(cruise,Min(cruise*.72f,heavy?2.1f:2.8f),bend);
            }
            if(reason!=TrafficHold.None){
                float safe=Sqrt(leader*leader+2*brake*Max(0,gap-(.38f+.27f*rain)*speed));
                wanted=Min(wanted,safe);
                if(gap<.10f && leader<.1f)wanted=0;
                if(wanted<safe-.01f && gap>2.5f&&reason!=TrafficHold.Response)reason=TrafficHold.None;
            }
            float old=speed;
            if(wanted<=.01f && speed<.09f && reason!=TrafficHold.None)
                response=.32f+.025f*(Abs(pose.Key)%11);
            if(response>0){response=Max(0,response-dt);wanted=0;}
            speed=MoveTowards(speed,wanted,dt*(speed>wanted?brake:accel));
            float delta=.5f*(speed+old)*dt;
            float limit=Min(gap,Max(0,goal-progress));
            if(delta>limit){delta=limit;speed=Min(speed,delta/dt);}
            // Check the full body after steering, especially the outside
            // corner of a truck and the tail of a bus leaving our lane.
            bool accepted=false;
            Vector3 center=default,heading=default;
            if(delta>0||offset!=priorOffset){
                var proposed=pose;
                Sample(path,meters,progress+delta,out center,out heading);
                if(haul!=null){
                    var q=haul.At(progress+delta);
                    center=q.p;heading=q.f;
                }
                proposed.Position=center;proposed.Forward=heading;
                proposed.Position+=MappedStreets.Right(proposed.Forward)*(offset-3.48f*SmoothStep(0,1,lane));
                if(index.Closing(pose,proposed,dt,out var hit)){
                    speed=delta=0;offset=priorOffset;
                    reason=hit;
                }else accepted=true;
            }
            progress+=delta;
            if(reason==TrafficHold.None&&response>0)reason=pose.Hold;
            pose.Hold=reason;
            pose.Braking=(old>speed+.001f || reason!=TrafficHold.None&&speed<.55f);
            // Preserve queue age through reaction time and the first few
            // centimetres of acceleration. Otherwise two conflicting drivers
            // can keep giving priority back before either crosses the line.
            bool launching=wait>0&&next<stops.Count&&stops[next].distance-Nose(pose)-progress<.3f;
            wait=launching||speed<.15f&&reason!=TrafficHold.None?wait+dt:0;
            // Reuse the raw centerline, preserving the separate steering and lane offsets.
            var beforeMove=pose.Position;
            if(accepted)ApplyPosition(center,heading,path,meters);
            else Position(path,meters);
            if(accepted&&ParisPassages.active!=null&&pose.Kind==StreetKind.Driver)
                ParisPassages.active.Observe(beforeMove,pose.Position);
            // Suspension settles on simulation time, including after a stop.
            // Preserve path and clearance in the reservation solver.
            if(pose.Kind==StreetKind.Driver&&dt>0){
                float acceleration=Clamp((speed-old)/dt,-4,3);
                float lateral=Clamp(pose.Steering*speed*speed/2.64f,-5,5);
                // Critically damped response, solved directly so accelerated
                // time cannot destabilise a spring. Sample both axles in
                // world space. Road wear increases displacement, never speed.
                float rough=.0025f;
                if(map!=null&&(uint)pose.Tile<map.Length&&map[pose.Tile].kind==Kind.Road)
                    rough+=HarborView.SurfaceWear(map[pose.Tile])*.000115f;
                var p=pose.Position;
                float span=heavy?1.83f:1.34f;
                float Bed(Vector3 at)=>Sin(at.x*1.88f+at.z*1.53f)+.39f*Sin(at.z*4.38f-at.x*3.16f);
                float amp=rough*Clamp01(speed*.36f);
                float front=amp*Bed(p+span*pose.Forward),rear=amp*Bed(p-span*pose.Forward);
                var goalPose=new Vector3(-acceleration*.216f+(rear-front)*Rad2Deg/(span*2),
                                         lateral*.31f,(front+rear)*.5f);
                float w=heavy?9:13;
                var error=new Vector3(pose.Pitch,pose.Roll,pose.Heave)-goalPose;
                var step=(springRate+w*error)*dt;
                float decay=Exp(-w*dt);
                springRate=(springRate-w*step)*decay;
                var settled=goalPose+(error+step)*decay;
                pose.Pitch=settled.x;pose.Roll=settled.y;pose.Heave=settled.z;
            }
        }
    }
}
