using Unity.Mathematics;
using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.BusLine;

namespace Haven
{
    public sealed partial class BusNetwork
    {
        JunctionNetwork junctions;
        internal JunctionNetwork Signals=>junctions??=new JunctionNetwork(tiles);
        readonly RouteFlow[] trafficPlans=new RouteFlow[LineCount];

        // Points on the actual lane, in the same cost coordinates as StopCost.
        // A signal controls the front bumper, not the centre of the coach.
        struct Gate
        {
            internal int stop,arm,tile,midTile;
            internal float cost,free;
            internal bool approach,left;
        }
        internal struct Passage
        {
            internal float at,leave,delay;
            internal TrafficHold hold;
        }
        sealed class RouteFlow
        {
            internal readonly List<Gate> gates=new List<Gate>();
            internal Passage[] times=Array.Empty<Passage>();
            internal float[] arrivals=Array.Empty<float>();
            internal float length;
            internal Leg[] route;
        }

        internal TrafficHold Hold(int line,int vehicle)=>
            (uint)line<LineCount&&Lines[line].Active&&(uint)vehicle<Lines[line].Fleet?Lines[line].poses[vehicle].hold:TrafficHold.None;
        internal float DelaySeconds(int line,int vehicle)=>
            (uint)line<LineCount&&Lines[line].Active&&(uint)vehicle<Lines[line].Fleet?Lines[line].poses[vehicle].delay:0;
        internal float NextBusMinutes(int line,int stop,float minute)
        {
            if((uint)line>=LineCount)return -1;
            var pattern=Lines[line].pattern;
            if(pattern==null || (uint)stop>=pattern.stops.Length)return -1;
            int run=pattern.RunAt(stop,minute);
            float at=pattern.Arrival(run,stop);
            if(at<=minute && at+pattern.dwell[stop]>minute)return 0;
            if(at<=minute)run++;
            if(run>=pattern.firstRun+pattern.runCount)return -1;
            return Max(0,pattern.Arrival(run,stop)-minute);
        }

        // Compile the lane once per topology change. Match stop bars against
        // the sampled curved/mapped route, including the seam at stop zero.
        RouteFlow Trace(BusLine l,ServicePattern table)
        {
            var plan=new RouteFlow{route=l.route,length=l.costs[l.route.Length]};
            var path=new List<Vector3>();
            var meters=new List<float>();
            var costs=new List<float>();
            float walked=0;
            for(int j=0;j<l.route.Length;j++){
                var step=l.route[j];
                int samples=step.edgeId!=0||step.enter!=step.exit||Curves.Curved(tiles[step.tile])||tiles[step.tile].Median!=0?7:1;
                for(int s=j==0?0:1;s<=samples;s++){
                    float u=s/(float)samples;
                    SampleLeg(step,u,Lane,out var p,out _);
                    if(path.Count>0)walked+=Vector3.Distance(path[path.Count-1],p);
                    path.Add(p);meters.Add(walked);costs.Add(Lerp(l.costs[j],l.costs[j+1],u));
                }
            }
            var marks=new List<StopMark>();
            Signals.Collect(path,meters,marks);
            int n=l.stopLeg.Length;
            float start=StopCost(l,0);
            var gates=plan.gates;
            for(int i=0;i<=n;i++){
                int stop=i%n;
                gates.Add(new Gate{stop=stop,arm=-1,tile=l.stops[stop],
                    cost=i==n?start+plan.length:StopCost(l,i)});
            }
            foreach(var mark in marks){
                float d=Repeat(mark.distance-5.58f,walked);
                int k=meters.BinarySearch(d);
                k=Clamp(k<0?~k:k,1,path.Count-1);
                float t=InverseLerp(meters[k-1],meters[k],d);
                float cost=Lerp(costs[k-1],costs[k],t);
                if(cost<start)cost+=plan.length;
                cost=Clamp(cost,start+.02f,start+plan.length-.02f);
                var bar=Vector3.Lerp(path[k-1],path[k],t);
                gates.Add(new Gate{cost=cost,stop=-1,arm=mark.arm,left=mark.left,tile=MappedStreets.TileAt(bar)});
            }
            gates.Sort((a,b)=>a.cost.CompareTo(b.cost));
            // An upstream queue can hold the bus before the stop bar. Put
            // that hold on its own lane, never on the opposite approach.
            for(int i=gates.Count-1;i>0;i--){
                var g=gates[i];
                if(g.arm<0||g.cost-gates[i-1].cost<15)continue;
                float cost=g.cost-11.8f;
                int leg=LegFor(l,Repeat(cost,plan.length));
                gates.Insert(i,new Gate{stop=-1,arm=-1,cost=cost,approach=true,tile=l.route[leg].tile});
            }
            // Limit the stretch a coach must clear before another can follow.
            // A city block can otherwise be a single span between two stops.
            for(int i=gates.Count-1;i>0;i--){
                float from=gates[i-1].cost,to=gates[i].cost;
                if(to-from<=26)continue;
                int parts=CeilToInt((to-from)/22);
                for(int k=parts-1;k>0;k--){
                    float cost=Lerp(from,to,k/(float)parts);
                    int leg=LegFor(l,Repeat(cost,plan.length));
                    gates.Insert(i,new Gate{stop=-1,arm=-1,cost=cost,tile=l.route[leg].tile});
                }
            }
            int stopIndex=0;
            for(int i=1;i<gates.Count;i++){
                var g=gates[i];
                float a=StopCost(l,stopIndex),b=stopIndex+1<n?StopCost(l,stopIndex+1):start+plan.length;
                float free=(stopIndex+1<n?table.arrival[stopIndex+1]:table.period)-table.arrival[stopIndex]-table.dwell[stopIndex];
                g.free=Max(.0001f,free*(g.cost-gates[i-1].cost)/Max(.01f,b-a));
                float middle=Repeat((g.cost+gates[i-1].cost)*.5f,plan.length);
                g.midTile=l.route[LegFor(l,middle)].tile;
                gates[i]=g;
                if(g.stop>=0)stopIndex++;
            }
            return plan;
        }

        static int LegFor(BusLine line,float cost){
            int leg=Array.BinarySearch(line.costs,cost);
            return Clamp(leg<0?~leg-1:leg,0,line.route.Length-1);
        }

        internal struct Profile
        {
            readonly int morning,evening,crash;
            internal Profile(CitySim city,int tile){
                morning=city.Congestion(tile,510,false);evening=city.Congestion(tile,1050,false);
                crash=city.CrashStart(tile);
            }
            internal Profile(RoadQueues q){
                // At the two peaks RoadQueues.At returns exactly these bytes.
                morning=q.Morning;evening=q.Evening;crash=q.CrashStart;
            }
            internal bool Matches(Profile other)=>morning==other.morning&&evening==other.evening&&crash==other.crash;
            internal int Level(float minute)=>math.min(100,RoadQueues.At(minute,morning,evening)+RoadQueues.Delay(crash,minute));
            internal float Loss(float minute)=>RoadQueues.Seconds(Level(minute))+RoadQueues.ClearanceSeconds(crash,minute);
        }

        internal struct Control
        {
            internal Profile road,middle;
            internal float cost,free,dwell,offset,cycle,start,green;
            internal int stop,axis,queue,tile,midTile;
            internal RoadSign sign;
            internal bool Matches(Control other)=>road.Matches(other.road)&&middle.Matches(other.middle)&&
                cost==other.cost&&free==other.free&&dwell==other.dwell&&offset==other.offset&&cycle==other.cycle&&start==other.start&&green==other.green&&
                sign==other.sign&&stop==other.stop&&axis==other.axis&&queue==other.queue;
        }

        // A coach eases to the curb on a straight stop leg. The cubic
        // has zero slope both at the doors and at the lane boundaries.
        // Rendering, seats, picking and swept reservations use this pose.
        internal void SampleCoach(Leg leg,float t,out Vector3 position,out Vector3 forward){
            SampleLeg(leg,t,Lane,out position,out forward);
            if(leg.stop<0||leg.enter!=leg.exit||leg.length<11||leg.arrival<.35f||leg.arrival>.65f)return;
            ref var road=ref tiles[leg.tile];
            if(Curves.Curved(road)||road.Median!=0||CycleTracks.Active(road))return;
            float shift=.49f;int side=1;
            if(road.mapped){
                if(measured==null||leg.edgeId==0)return;
                int edge=leg.edgeId-1;
                shift=Min(shift,measured.spans[edge>>1].half-Abs(measured.Offset(edge,false,0))-1.36f);
                if(shift<=0)return;
                side=measured.side;
            }
            float distance=(t-leg.arrival)*leg.length;
            float reach=Min(11,leg.length*(distance<0?leg.arrival:1-leg.arrival));
            float u=Clamp01(Abs(distance)/reach);
            var curb=Side(forward)*side;
            position+=curb*(shift*SmoothStep(1,0,u));
            forward=(forward-curb*(Sign(distance)*6*shift*u*(1-u)/reach)).normalized;
        }

        // A procedural leg covers one road tile. Include the adjacent leg
        // while the body straddles a tile boundary. Imported edges use their
        // own junction IDs, so never treat their tile numbers as signal IDs.
        static bool AcrossTraffic(Leg leg)=>leg.edgeId==0&&((leg.exit-leg.enter)&3)>=2;
        internal void ReserveTurn(TrafficProximity traffic,BusLine line,CoachPose pose){
            var route=line.route;
            var leg=route[pose.leg];
            if(AcrossTraffic(leg))traffic.ReserveCoachTurn(leg.tile);
            if(pose.t*leg.length<5.4f){
                var before=route[(pose.leg+route.Length-1)%route.Length];
                if(AcrossTraffic(before))traffic.ReserveCoachTurn(before.tile);
            }
            if((1-pose.t)*leg.length<5.4f){
                var after=route[(pose.leg+1)%route.Length];
                if(AcrossTraffic(after))traffic.ReserveCoachTurn(after.tile);
            }
        }

        // A driver already past the opposing stop bar must be able to finish.
        // Check the turning body before leaving the signal, not halfway around.
        bool TurnOccupied(TrafficProximity traffic,BusLine line,CoachPose pose,int node,StreetActor coach){
            var leg=line.route[pose.leg];
            if(leg.tile!=node)leg=line.route[(pose.leg+1)%line.route.Length];
            if(leg.tile!=node||!AcrossTraffic(leg))return false;
            for(int i=0;i<=10;i++){
                SampleCoach(leg,i*.1f,out coach.Position,out coach.Forward);
                if(traffic.Occupied(coach))return true;
            }
            return false;
        }

        // The published schedule is immutable. During continuous street
        // playback each coach can fall behind and recover at a bounded rate.
        // Sample the actual curve so even a short turn checks the rear corner.
        internal float AdvanceCoach(int line,ServicePattern table,int vehicle,float clock,float elapsed,float minute){
            var l=Lines[line];
            var traffic=Street?.Traffic;
            if(traffic==null||elapsed<=0||elapsed>2f/60||!l.scheduled||clock>minute){
                l.poses[vehicle]=PoseAt(l,table,vehicle,minute);
                return minute;
            }
            var pose=l.poses[vehicle];
            int key=line*MaxFleet+vehicle;
            var current=new StreetActor{Kind=StreetKind.Bus,Key=key,Position=pose.position,Forward=pose.forward};
            float end=Min(minute,clock+1.35f*elapsed);
            if(sim.mobility!=null){
                int pressure=sim.mobility.Road(MappedStreets.TileAt(pose.position));
                end=Min(end,clock+elapsed*Lerp(1.35f,.4f,pressure*.01f));
            }
            float start=clock;
            int steps=Max(1,CeilToInt((end-start)*60/.22f));
            for(int i=1;i<=steps;i++){
                float at=Lerp(start,end,i/(float)steps);
                var sample=PoseAt(l,table,vehicle,at,out int arm,out float gate,out bool left);
                if(sim.mobility?.closed.Count>0&&sim.mobility.closed.Contains(MappedStreets.TileAt(sample.position))
                    &&!sim.mobility.closed.Contains(MappedStreets.TileAt(current.Position))){
                    pose.speed=0;pose.hold=TrafficHold.Junction;break;
                }
                // A late coach can miss the green used by the timetable.
                if(arm>=0&&clock<=gate&&at>gate){
                    var approach=Signals.Arms[arm];
                    if(approach.sign==RoadSign.Lights&&approach.Movement(minute*60,left)!=Lamp.Green){
                        pose.speed=0;pose.hold=TrafficHold.Signal;break;
                    }
                    if(!approach.mapped&&TurnOccupied(traffic,l,pose,approach.id,current)){
                        pose.speed=0;pose.hold=TrafficHold.Junction;break;
                    }
                }
                var next=current;next.Position=sample.position;next.Forward=sample.forward;
                if(traffic.Closing(current,next,0,out var reason)){
                    pose.speed=0;pose.hold=reason;break;
                }
                current=next;pose=sample;clock=at;
            }
            if(clock<minute){
                pose.delay=PoseAt(l,table,vehicle,clock).delay+(minute-clock)*60;
                if(pose.speed>0)pose.speed*=(clock-start)/elapsed;
            }
            l.poses[vehicle]=pose;
            // A following coach must also respect a late coach on a
            // different route that has just entered a shared intersection.
            traffic.Add(current,pose.speed);
            return clock;
        }

        CoachPose PoseAt(BusLine l,ServicePattern table,int vehicle,float minute)=>
            PoseAt(l,table,vehicle,minute,out _,out _,out _);

        CoachPose PoseAt(BusLine l,ServicePattern table,int vehicle,float minute,out int arm,out float gate,out bool left)
        {
            var plan=trafficPlans[Array.IndexOf(Lines,l)];
            int run=table.RunAt(0,minute);
            run-=(run+vehicle+table.fleet)%table.fleet;
            int stride=plan.gates.Count;
            int row=Clamp(run-table.firstRun,0,table.runCount-1);
            int first=row*stride;
            int lo=0,hi=stride-1;
            while(lo+1<hi){
                int mid=(lo+hi)/2;
                if(plan.times[first+mid].at<=minute)lo=mid;else hi=mid;
            }
            Gate a=plan.gates[lo],b=plan.gates[lo+1];
            Passage at=plan.times[first+lo],next=plan.times[first+lo+1];
            arm=a.arm;gate=at.leave;left=a.left;
            var pose=new CoachPose{stop=-1,delay=at.delay*60};
            float cost=a.cost;
            float doorsClose=at.at+(a.stop>=0?table.dwell[a.stop]:0);
            if(minute<at.leave){
                if(a.stop>=0&&minute<doorsClose){
                    pose.stop=a.stop;pose.dwell=table.dwell[a.stop];pose.remaining=doorsClose-minute;
                }else{
                    pose.hold=at.hold;pose.delay+=Max(0,minute-doorsClose)*60;
                }
            }else{
                float duration=Max(.0001f,next.at-at.leave);
                float u=Clamp01((minute-at.leave)/duration);
                float span=Max(.001f,b.cost-a.cost);
                float ramp=Clamp(6/span,.04f,.35f);
                float r0=at.leave>at.at?ramp:0,r1=next.leave>next.at||b.stop>=0?ramp:0;
                float rate=1/(1-(r0+r1)*.5f),v=1-u;
                float progress=u<r0?.5f*u*u/r0:v<r1?1-.5f*(r0+r1)-.5f*v*v/r1:u-.5f*r0;
                cost+=span*Clamp01(progress*rate);
                float ease=u<r0?u/r0:v<r1?v/r1:1;
                pose.speed=span*rate*ease/(60*duration);
                pose.delay=Lerp(at.delay+at.leave-doorsClose,next.delay,u)*60;
            }
            if(pose.stop>=0){
                pose.leg=l.stopLeg[pose.stop];pose.t=l.route[pose.leg].arrival;
            }else{
                cost=Repeat(cost,plan.length);
                pose.leg=LegFor(l,cost);
                float span=Max(.001f,l.costs[pose.leg+1]-l.costs[pose.leg]);
                pose.t=Clamp01((cost-l.costs[pose.leg])/span);
                pose.speed*=l.route[pose.leg].length/span;
            }
            SampleCoach(l.route[pose.leg],pose.t,out pose.position,out pose.forward);
            return pose;
        }
    }
}
