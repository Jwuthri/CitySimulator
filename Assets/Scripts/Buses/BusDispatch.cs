using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class BusNetwork
    {
        internal struct RouteInfo
        {
            internal int first,stride,n,fleet,count,passage,arrival;
            internal float interval;
        }

        // All lines use the same reservation clock. Keep the job's copy apart
        // from the published day, which is still in use during overnight work.
        internal sealed class FlowBuffers : IDisposable
        {
            internal NativeArray<RouteInfo> routes;
            internal NativeArray<Control> controls;
            internal NativeArray<Passage> times;
            internal NativeArray<float> arrivals;
            internal NativeArray<int> offsets,links,used;
            internal JobHandle job;
            internal int version=-1;

            internal static void Ensure<T>(ref NativeArray<T> values,int length) where T:struct {
                if(values.IsCreated){
                    if(values.Length>=length)return;
                    values.Dispose();
                }
                values=new NativeArray<T>(length,Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
            }

            public void Dispose(){
                job.Complete();
                if(routes.IsCreated)routes.Dispose();
                if(controls.IsCreated)controls.Dispose();
                if(times.IsCreated)times.Dispose();
                if(arrivals.IsCreated)arrivals.Dispose();
                if(offsets.IsCreated)offsets.Dispose();
                if(links.IsCreated)links.Dispose();
                if(used.IsCreated)used.Dispose();
            }
        }

        internal void Timetables(ServicePattern[] tables,FlowBuffers scratch){
            bool trace=!scratch.routes.IsCreated||scratch.version!=streetVersion;
            bool changed=trace;
            FlowBuffers.Ensure(ref scratch.routes,LineCount);
            int points=0,passages=0,arrivals=0;
            for(int i=0;i<LineCount;i++){
                var table=tables[i]=Timetable(i);
                var old=scratch.routes[i];
                if(table==null){
                    if(old.fleet!=0)trace=true;
                    scratch.routes[i]=default;
                    continue;
                }
                var l=Lines[i];var plan=trafficPlans[i];
                if(plan==null||plan.route!=l.route){
                    trafficPlans[i]=plan=Trace(l,table);
                    trace=true;
                }
                var r=new RouteInfo{first=points,passage=passages,arrival=arrivals,stride=plan.gates.Count,
                    n=l.stops.Length,fleet=l.Fleet,count=2*l.Fleet+CeilToInt(1440/table.Interval)+2,interval=table.Interval};
                if(old.first!=points||old.stride!=r.stride)trace=true;
                if(old.fleet!=r.fleet||old.interval!=r.interval)changed=true;
                scratch.routes[i]=r;
                points+=r.stride;passages+=r.count*r.stride;arrivals+=r.count*r.n;
                if(plan.times.Length<r.count*r.stride)plan.times=new Passage[r.count*r.stride];
                if(plan.arrivals.Length<r.count*r.n)plan.arrivals=new float[r.count*r.n];
                table.firstRun=-r.fleet;table.runArrivals=plan.arrivals;
            }
            FlowBuffers.Ensure(ref scratch.controls,points);
            FlowBuffers.Ensure(ref scratch.times,passages);
            FlowBuffers.Ensure(ref scratch.arrivals,arrivals);
            FlowBuffers.Ensure(ref scratch.used,LineCount);
            if(trace){
                CompileClearance(scratch,points);
                scratch.version=streetVersion;
                changed=true;
            }
            for(int i=0;i<LineCount;i++){
                var table=tables[i];if(table==null)continue;
                var r=scratch.routes[i];
                for(int j=0;j<r.stride;j++){
                    var point=trafficPlans[i].gates[j];
                    var arm=point.arm>=0?Signals.Arms[point.arm]:default;
                    var current=new Control{
                        tile=point.tile,midTile=point.midTile,
                        road=new Profile(sim,point.tile),middle=new Profile(sim,point.midTile),
                        cost=point.cost,free=point.free,stop=point.stop,queue=point.approach?1:0,
                        offset=point.arm>=0?arm.Offset:-1,axis=arm.axis,sign=arm.sign,
                        dwell=point.stop>=0?table.dwell[point.stop]:0
                    };
                    if(arm.program!=null){
                        current.cycle=arm.program.period;
                        arm.program.Window(arm.direction,point.left,out current.start,out current.green);
                    }
                    if(!changed&&!scratch.controls[r.first+j].Matches(current))changed=true;
                    scratch.controls[r.first+j]=current;
                }
            }
            if(changed&&points>0)DispatchJob(scratch).Run();
            PublishFlows(tables,scratch);
        }

        internal bool HaveFlow(ServicePattern[] tables,FlowBuffers scratch){
            if(!scratch.routes.IsCreated||scratch.version!=streetVersion)return false;
            for(int i=0;i<LineCount;i++){
                var l=Lines[i];var table=tables[i];
                if(!l.Active&&table==null)continue;
                if(!l.Active||table==null||table!=l.pattern||trafficPlans[i]?.route!=l.route||
                    scratch.routes[i].fleet!=l.Fleet)return false;
            }
            return true;
        }

        static FlowJob DispatchJob(FlowBuffers s)=>new FlowJob{
            routes=s.routes,points=s.controls,times=s.times,arrivals=s.arrivals,
            offsets=s.offsets,links=s.links,used=s.used
        };

        [BurstCompile(CompileSynchronously=true)]
        struct OvernightFlow : IJob
        {
            [ReadOnly] public NativeArray<Tile> map;
            [ReadOnly] public NativeArray<Site> sites;
            public NativeArray<RunInfo> services;
            public NativeArray<float> rows;
            public FlowJob flow;

            Profile Road(int i)=>(uint)i<map.Length && map[i].kind==Kind.Road ?
                new Profile(sites[i].Queues) : default;

            public void Execute(){
                bool changed=false;
                for(int i=0;i<LineCount;i++){
                    var route=flow.routes[i];
                    for(int j=route.first;j<route.first+route.stride;j++){
                        var p=flow.points[j];
                        var a=Road(p.tile);var b=Road(p.midTile);
                        if(p.road.Matches(a)&&p.middle.Matches(b))continue;
                        p.road=a;p.middle=b;
                        flow.points[j]=p;changed=true;
                    }
                }
                if(!changed)return;
                flow.Execute();
                for(int i=0;i<LineCount;i++){
                    var r=flow.routes[i];if(r.fleet==0)continue;
                    var l=services[i];
                    l.runCount=flow.used[i];
                    services[i]=l;
                    NativeArray<float>.Copy(flow.arrivals,r.arrival,rows,l.times,l.runCount*r.n);
                }
            }
        }

        internal JobHandle ScheduleFlows(FlowBuffers scratch,
            NativeArray<RunInfo> services,NativeArray<float> rows,NativeArray<Tile> map,NativeArray<Site> sites,
            JobHandle ledger){
            return scratch.job=new OvernightFlow{map=map,sites=sites,services=services,rows=rows,
                flow=DispatchJob(scratch)}.Schedule(ledger);
        }

        internal void PublishFlows(ServicePattern[] tables,FlowBuffers scratch){
            scratch.job=default;
            for(int i=0;i<LineCount;i++){
                var table=tables[i];if(table==null)continue;
                var plan=trafficPlans[i];var r=scratch.routes[i];
                int riders=0,first=i*MaxStops*MaxStops;
                for(int j=0;j<r.n;j++)for(int k=0;k<r.n;k++)riders+=sim.BusTrips[first+j*MaxStops+k];
                Lines[i].Riders=riders;
                table.runCount=scratch.used[i];
                NativeArray<Passage>.Copy(scratch.times,r.passage,plan.times,0,table.runCount*r.stride);
                NativeArray<float>.Copy(scratch.arrivals,r.arrival,plan.arrivals,0,table.runCount*r.n);
            }
        }

        struct Cursor
        {
            internal int line,row,k;
            internal float at,ready,delay;
            internal TrafficHold hold;
        }

        [BurstCompile(CompileSynchronously=true)]
        struct FlowJob : IJob
        {
            [ReadOnly] internal NativeArray<RouteInfo> routes;
            [ReadOnly] internal NativeArray<int> offsets,links;
            internal NativeArray<Control> points;
            internal NativeArray<Passage> times;
            internal NativeArray<float> arrivals;
            internal NativeArray<int> used;

            void Arrive(ref Cursor c,int index,float at){
                c.at=c.ready=at;
                c.hold=TrafficHold.None;
                var p=points[index];
                if(p.stop>=0){
                    c.ready+=p.dwell;
                }else if(p.sign!=RoadSign.Lights){
                    float pressure=p.road.Level(at)*.01f;
                    if(p.sign==RoadSign.Stop||p.sign==RoadSign.Yield&&pressure>.15f){
                        c.ready+=((p.sign==RoadSign.Stop?1.6f:0)+4*pressure)/60;
                        c.hold=TrafficHold.Sign;
                    }
                }else if(p.queue!=0){
                    int level=math.max(p.road.Level(at),points[index+1].road.Level(at));
                    if(level>48){
                        c.ready+=math.min(26,(level-48)*.46f)/60;
                        c.hold=TrafficHold.Queue;
                    }
                }
                CheckLight(ref c,p);
            }

            static void CheckLight(ref Cursor c,Control p){
                if(p.offset<0||p.sign!=RoadSign.Lights)return;
                float cycle=p.cycle>0?p.cycle:32;
                float t=c.ready*60+p.offset-p.start;
                float phase=p.cycle>0?t-cycle*math.floor(t/cycle):SignalArm.PhaseAt(c.ready*60,p.offset,p.axis);
                if(phase<(p.cycle>0?p.green:12)-.3f)return;
                c.ready+=(cycle-phase+.55f)/60;
                if(c.hold==TrafficHold.None)c.hold=TrafficHold.Signal;
            }

            // A departure reserves the swept span until arrival and the next
            // standing place until departure. The tail can still be in the
            // junction after the two routes' centre lines have diverged.
            public void Execute(){
                int fleet=0;
                for(int i=0;i<LineCount;i++){
                    var r=routes[i];fleet+=r.fleet;used[i]=r.count;
                }
                var buses=new NativeArray<Cursor>(fleet,Allocator.Temp);
                var owner=new NativeArray<int>(2*points.Length,Allocator.Temp);
                var until=new NativeArray<float>(2*points.Length,Allocator.Temp);
                int count=0;
                for(int i=0;i<LineCount;i++){
                    var r=routes[i];
                    for(int j=0;j<r.fleet;j++)
                        buses[count++]=new Cursor{line=i,row=j,k=-1,ready=j==0?-r.fleet*r.interval:float.MaxValue};
                }
                int stalled=0;
                while(true){
                    float now=float.MaxValue;int v=-1;
                    for(int j=0;j<count;j++){
                        float t=buses[j].ready;
                        if(t<now){now=t;v=j;}
                    }
                    if(v<0)break;
                    var c=buses[v];var r=routes[c.line];
                    int index=r.first+c.k;
                    int slot=c.k<0?2*r.first:2*index+1;
                    float retry=now;
                    for(int h=offsets[slot];h<offsets[slot+1];h++){
                        int other=links[h],bus=owner[other]-1;
                        if(bus<0||bus==v)continue;
                        if((other&1)!=0)retry=math.max(retry,until[other]);
                        // A custom route can fill a tiny loop completely. If no
                        // bus can advance, release a standing conflict only.
                        // A moving bus always keeps its reservation.
                        else if(stalled<8*count)retry=math.max(retry,buses[bus].ready+.001f);
                    }
                    if(retry>now){
                        stalled++;
                        c.ready=retry;c.hold=TrafficHold.Junction;
                        if(c.k>=0)CheckLight(ref c,points[index]);
                        buses[v]=c;
                        continue;
                    }
                    stalled=0;
                    float at=now;
                    if(c.k>=0){
                        var from=points[index];var to=points[index+1];
                        int pos=r.passage+c.row*r.stride+c.k;
                        times[pos]=new Passage{at=c.at,leave=now,delay=c.delay,hold=c.hold};
                        if(from.stop>=0)arrivals[r.arrival+c.row*r.n+from.stop]=c.at;
                        float loss=(from.road.Loss(now)+2*to.middle.Loss(now)+to.road.Loss(now))*.25f;
                        float extra=loss*math.min(12,(to.cost-from.cost)/16f)/60;
                        at+=to.free+extra;
                        c.delay+=now-(c.at+from.dwell)+extra;
                        owner[slot-1]=0;owner[slot]=v+1;until[slot]=at;
                    }
                    if(c.k<0&&c.row+1<r.fleet){
                        var next=buses[v+1];
                        next.ready=math.max(now+.001f,(next.row-r.fleet)*r.interval);
                        buses[v+1]=next;
                    }
                    c.k++;
                    if(c.k==r.stride-1){
                        times[r.passage+c.row*r.stride+c.k]=new Passage{at=at,leave=at,delay=c.delay};
                        c.row+=r.fleet;c.k=0;c.delay=0;
                    }
                    if(c.row>=used[c.line]){
                        c.ready=float.MaxValue;
                    }else{
                        // Retain one full circuit beyond the booking window.
                        if(c.k==0&&at>1440)used[c.line]=math.min(used[c.line],c.row+r.fleet+1);
                        owner[2*(r.first+c.k)]=v+1;
                        Arrive(ref c,r.first+c.k,at);
                    }
                    buses[v]=c;
                }
                until.Dispose();owner.Dispose();buses.Dispose();
            }
        }
    }
}
