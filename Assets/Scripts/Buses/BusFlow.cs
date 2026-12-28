using Unity.Burst;
using Unity.Jobs;
using Unity.Collections;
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
            internal bool approach;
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
            internal Control[] inputs;
            internal int cachedRuns,cachedFleet,cachedStops;
            internal float cachedInterval;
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
                gates.Add(new Gate{cost=cost,stop=-1,arm=mark.arm,tile=MappedStreets.TileAt(bar)});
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

        // Compile a run's time at each control point. No frame stepping and
        // no virtual cameras. Later departures inherit the previous circuit's
        // delay and cannot overtake an earlier departure on the same line.
        void PlanFlow(int line,BusLine l,ServicePattern table,FlowBuffers scratch)
        {
            var plan=trafficPlans[line];
            if(plan==null||plan.route!=l.route)trafficPlans[line]=plan=Trace(l,table);
            var points=plan.gates;
            int n=l.stops.Length,stride=points.Count;
            int count=2*l.Fleet+CeilToInt(1440/table.Interval)+2;
            if(plan.times.Length<count*stride)plan.times=new Passage[count*stride];
            if(plan.arrivals.Length<count*n)plan.arrivals=new float[count*n];
            table.firstRun=-l.Fleet;table.runCount=count;table.runArrivals=plan.arrivals;
            // Gather peak loads once per gate. The inner loop never looks up
            // a tile, follows a managed reference or crosses into the engine.
            // Reuse an entire schedule only if every input to FlowJob
            // matches. Any queue, signal, dwell, fleet or route change
            // rebuilds the whole line because later runs inherit delays.
            int cached=plan.cachedRuns;
            plan.cachedRuns=0;
            bool same=cached>0&&plan.cachedFleet==l.Fleet&&plan.cachedStops==n&&plan.cachedInterval==table.Interval;
            var buffer=plan.inputs??=new Control[stride];
            for(int i=0;i<stride;i++){
                var point=points[i];
                var arm=point.arm>=0?Signals.Arms[point.arm]:default;
                var current=new Control{
                    tile=point.tile,midTile=point.midTile,
                    road=new Profile(sim,point.tile),middle=new Profile(sim,point.midTile),
                    cost=point.cost,free=point.free,stop=point.stop,queue=point.approach?1:0,
                    offset=point.arm>=0?arm.Offset:-1,axis=arm.axis,sign=arm.sign,
                    dwell=point.stop>=0?table.dwell[point.stop]:0
                };
                if(same&&!buffer[i].Matches(current))same=false;
                buffer[i]=current;
            }
            if(same){
                plan.cachedRuns=table.runCount=cached;
                return;
            }
            scratch.Prepare(stride,count,n);
            NativeArray<Control>.Copy(buffer,scratch.controls,stride);
            scratch.job=new FlowJob{points=scratch.controls,times=scratch.times,arrivals=scratch.arrivals,used=scratch.used,
                count=count,n=n,stride=stride,fleet=l.Fleet,interval=table.Interval}.Schedule();
        }

        // No two routes share a scratch array. A vehicle still inherits
        // the exact arrival and departure of the preceding run on its line.
        internal sealed class FlowBuffers : IDisposable
        {
            internal NativeArray<Control> controls;
            internal NativeArray<Passage> times;
            internal NativeArray<float> arrivals;
            internal NativeArray<int> used;
            internal JobHandle job;

            static void Ensure<T>(ref NativeArray<T> values,int length) where T:struct {
                if(values.IsCreated){
                    if(values.Length>=length)return;
                    values.Dispose();
                }
                values=new NativeArray<T>(length,Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
            }

            internal void Prepare(int stride,int count,int stops){
                Ensure(ref controls,stride);
                Ensure(ref times,count*stride);
                Ensure(ref arrivals,count*stops);
                Ensure(ref used,1);
                used[0]=0;
            }

            public void Dispose(){
                job.Complete();
                if(controls.IsCreated)controls.Dispose();
                if(times.IsCreated)times.Dispose();
                if(arrivals.IsCreated)arrivals.Dispose();
                if(used.IsCreated)used.Dispose();
            }
        }

        // Compute independent lines in parallel. Only publish the tables
        // after every job is finished, before the ordered reservation pass.
        internal void Timetables(ServicePattern[] tables, FlowBuffers[] buffers){
            JobHandle all=default;
            try{
                for(int i=0;i<LineCount;i++){
                    var scratch=buffers[i]??=new FlowBuffers();
                    tables[i]=Timetable(i,scratch);
                    if(tables[i]!=null&&trafficPlans[i].cachedRuns==0)
                        all=JobHandle.CombineDependencies(all,scratch.job);
                }
            }finally{
                all.Complete();
            }
            for(int i=0;i<LineCount;i++){
                var table=tables[i];
                if(table==null)continue;
                var scratch=buffers[i];
                var plan=trafficPlans[i];
                if(plan.cachedRuns>0)continue;
                scratch.job=default;
                if(scratch.used[0]>0)table.runCount=scratch.used[0];
                NativeArray<Passage>.Copy(scratch.times,plan.times,table.runCount*plan.gates.Count);
                NativeArray<float>.Copy(scratch.arrivals,plan.arrivals,table.runCount*table.stops.Length);
                plan.cachedFleet=table.fleet;
                plan.cachedStops=table.stops.Length;
                plan.cachedInterval=table.Interval;
                plan.cachedRuns=table.runCount;
            }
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
            internal float cost,free,dwell,offset;
            internal int stop,axis,queue,tile,midTile;
            internal RoadSign sign;
            internal bool Matches(Control other)=>road.Matches(other.road)&&middle.Matches(other.middle)&&
                cost==other.cost&&free==other.free&&dwell==other.dwell&&offset==other.offset&&
                sign==other.sign&&stop==other.stop&&axis==other.axis&&queue==other.queue;
        }

        [BurstCompile(CompileSynchronously=true)]
        struct FlowJob : IJob
        {
            [ReadOnly] internal NativeArray<Control> points;
            internal NativeArray<Passage> times;
            internal NativeArray<float> arrivals;
            internal NativeArray<int> used;
            internal int count,n,stride,fleet;
            internal float interval;
            public void Execute()
            {
                for(int row=0;row<count;row++){
                    int begin=row*stride;
                    float now=row<fleet?(row-fleet)*interval:times[begin-fleet*stride+stride-1].at;
                    float late=0;
                    for(int i=0;i<stride;i++){
                        Control point=points[i];
                        int index=begin+i;
                        float arrival=now;
                        if(i>0){
                            var prev=points[i-1];
                            float travel=point.free;
                            float loss=(prev.road.Loss(now)+2*point.middle.Loss(now)+point.road.Loss(now))*.25f;
                            float extra=loss*math.min(12,(point.cost-prev.cost)/16f)/60f;
                            arrival+=travel+extra;
                            if(row>0)arrival=math.max(arrival,times[index-stride].leave+.065f);
                            late+=math.max(0,arrival-now-travel);
                        }
                        now=arrival;
                        TrafficHold hold=TrafficHold.None;
                        if(point.stop>=0){
                            if(i!=stride-1){
                                arrivals[row*n+point.stop]=arrival;
                                now+=point.dwell;
                            }
                        }else if(point.sign!=RoadSign.Lights){
                            // Off-screen coaches use the local queue as crossing demand.
                            float pressure=point.road.Level(now)*.01f;
                            if(point.sign==RoadSign.Stop || point.sign==RoadSign.Yield&&pressure>.15f){
                                now+=((point.sign==RoadSign.Stop?1.6f:0)+4*pressure)/60;
                                hold=TrafficHold.Sign;
                            }
                        }else if(point.offset>=0){
                            float phase=SignalArm.PhaseAt(arrival*60,point.offset,point.axis);
                            if(phase>=11.7f){
                                now+=(32-phase+.55f)/60;
                                hold=TrafficHold.Signal;
                            }
                        }else if(point.queue!=0){
                            int level=math.max(point.road.Level(now),points[i+1].road.Level(now));
                            if(level>48){
                                now+=math.min(26,(level-48)*.46f)/60;
                                hold=TrafficHold.Queue;
                            }
                        }
                        times[index]=new Passage{at=arrival,leave=now,delay=late,hold=hold};
                        if(hold!=TrafficHold.None)late+=now-arrival;
                    }
                    // All later runs are outside the booking window. Retain one
                    // complete fleet beyond midnight for riders crossing stop 0.
                    if(row>=2*fleet && times[begin-fleet*stride].at>1440){
                        used[0]=row+1;break;
                    }
                }
            }
        }

        // Overnight the street graph and fleet are immutable. Each line has
        // a private native timetable, separate from the last published
        // arrivals and bus poses. Only traffic pressure can change its times.
        [BurstCompile(CompileSynchronously=true)]
        struct NextFlow : IJob
        {
            [ReadOnly] public NativeArray<Tile> map;
            [ReadOnly] public NativeArray<Site> sites;
            public NativeArray<Control> points;
            public NativeArray<Passage> times;
            public NativeArray<float> arrivals;
            public NativeArray<int> used;
            public int stride,count,n,fleet;
            public float interval;

            Profile Road(int i)=> (uint)i<map.Length && map[i].kind==Kind.Road ?
                new Profile(sites[i].Queues) : default;

            public void Execute(){
                bool changed=false;
                for(int j=0;j<stride;j++){
                    var p=points[j];
                    var a=Road(p.tile);var b=Road(p.midTile);
                    if(p.road.Matches(a)&&p.middle.Matches(b))continue;
                    p.road=a;p.middle=b;
                    points[j]=p;changed=true;
                }
                used[0]=0;
                if(!changed)return;
                new FlowJob{points=points,times=times,arrivals=arrivals,used=used,
                    stride=stride,count=count,n=n,fleet=fleet,interval=interval}.Execute();
                if(used[0]==0)used[0]=count;
            }
        }

        // Pack changed rows in a short dependency chain. The much longer
        // propagation pass above runs independently on every line.
        [BurstCompile(CompileSynchronously=true)]
        struct PackFlow : IJob
        {
            [ReadOnly] public NativeArray<float> arrivals;
            [ReadOnly] public NativeArray<int> used;
            public NativeArray<RunInfo> services;
            public NativeArray<float> rows;
            public int line;
            public void Execute(){
                if(used[0]==0)return;
                var l=services[line];
                l.runCount=used[0];
                services[line]=l;
                NativeArray<float>.Copy(arrivals,0,rows,l.times,l.runCount*l.visits);
            }
        }

        internal bool HaveFlow(ServicePattern[] tables,FlowBuffers[] buffers){
            for(int i=0;i<LineCount;i++){
                var l=Lines[i];var table=tables[i];
                if(!l.Active&&table==null)continue;
                var plan=trafficPlans[i];var scratch=buffers[i];
                if(!l.Active || table==null || table!=l.pattern || plan==null || plan.route!=l.route ||
                   plan.cachedRuns<=0 || plan.cachedFleet!=l.Fleet || scratch==null || !scratch.controls.IsCreated)
                    return false;
            }
            return true;
        }

        internal JobHandle ScheduleFlows(ServicePattern[] tables,FlowBuffers[] buffers,
            NativeArray<RunInfo> services,NativeArray<float> rows,NativeArray<Tile> map,NativeArray<Site> sites,
            JobHandle ledger){
            var packed=ledger;
            for(int i=0;i<LineCount;i++){
                var table=tables[i];if(table==null)continue;
                var scratch=buffers[i];var plan=trafficPlans[i];
                scratch.job=new NextFlow{
                    map=map,sites=sites,points=scratch.controls,times=scratch.times,arrivals=scratch.arrivals,
                    used=scratch.used,stride=plan.gates.Count,n=table.stops.Length,
                    count=2*table.fleet+CeilToInt(1440/table.Interval)+2,fleet=table.fleet,interval=table.Interval
                }.Schedule(ledger);
                packed=new PackFlow{line=i,services=services,rows=rows,used=scratch.used,
                    arrivals=scratch.arrivals}.Schedule(JobHandle.CombineDependencies(packed,scratch.job));
            }
            return packed;
        }

        internal void PublishFlows(ServicePattern[] tables,FlowBuffers[] buffers){
            for(int i=0;i<LineCount;i++){
                var table=tables[i];if(table==null)continue;
                var scratch=buffers[i];var plan=trafficPlans[i];
                scratch.job=default;
                int riders=0,first=i*MaxStops*MaxStops,n=table.stops.Length;
                for(int j=0;j<n;j++)for(int k=0;k<n;k++)riders+=sim.BusTrips[first+j*MaxStops+k];
                Lines[i].Riders=riders;
                if(scratch.used[0]==0)continue;
                table.runCount=plan.cachedRuns=scratch.used[0];
                NativeArray<Control>.Copy(scratch.controls,plan.inputs,plan.gates.Count);
                NativeArray<Passage>.Copy(scratch.times,plan.times,table.runCount*plan.gates.Count);
                NativeArray<float>.Copy(scratch.arrivals,plan.arrivals,table.runCount*n);
            }
        }

        CoachPose PoseAt(BusLine l,ServicePattern table,int vehicle,float minute)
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
            var pose=new CoachPose{stop=-1,delay=at.delay*60};
            float cost=a.cost;
            if(minute<at.leave){
                if(a.stop>=0){
                    pose.stop=a.stop;pose.dwell=table.dwell[a.stop];pose.remaining=at.leave-minute;
                }else{
                    pose.hold=at.hold;pose.delay+=Max(0,minute-at.at)*60;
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
                pose.delay=Lerp(at.delay+(at.hold!=TrafficHold.None?at.leave-at.at:0),next.delay,u)*60;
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
            SampleLeg(l.route[pose.leg],pose.t,Lane,out pose.position,out pose.forward);
            return pose;
        }
    }
}
