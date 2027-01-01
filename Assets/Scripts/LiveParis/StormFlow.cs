using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
using Pipe=Haven.LiveDrainage.Kind;

namespace Haven
{
    // Rain-only screening model. One downstream route per junction, no assumed
    // connections across gaps in the register. All storage and fluxes use SI units.
    internal sealed class StormFlow
    {
        [Serializable] internal class Gauge { public string name; public double lat,lon; public float[] mm; }
        [Serializable] internal class Rain {
            public int city,minutes;
            public long start;
            public string source;
            public Gauge[] gauges;
            internal bool observation;
            internal int StepMinutes=>minutes==10?5:6;
            internal void Validate(){
                if((minutes is not (6 or 30 or 60)&&!(observation&&minutes==10))||start<=0||gauges==null||gauges.Length is <1 or >4)
                    throw new InvalidDataException("Invalid rain series");
                foreach(var g in gauges){
                    if(g==null||gauges.Length>1&&!(Math.Abs(g.lat)<=90&&Math.Abs(g.lon)<=180))
                        throw new InvalidDataException("Invalid rain gauge");
                    if(g.mm==null||g.mm.Length*minutes!=(observation?minutes:180))throw new InvalidDataException("Missing rain interval");
                    foreach(float v in g.mm)if(!(v>=0&&v<=250))throw new InvalidDataException("Invalid rainfall");
                }
            }
            internal Vector4 Rates(int frame){
                var rates=Vector4.zero;
                for(int i=0;i<gauges.Length;i++)rates[i]=gauges[i].mm[frame*StepMinutes/minutes]*60/minutes;
                return rates;
            }
        }
        [Serializable] internal class Archive { public Rain[] storms; }

        internal sealed class Basin {
            internal Vector3 p;
            internal int feature=-1,to=-1,downhill=-1,lowRoad=-1;
            internal bool inlet,reverse;
            internal float elevation,area,paved,kerb,capacity,storage,lag,drainArea;
            internal Vector4 weights;
            internal readonly List<int> streets=new();
            internal float Level(float volume,Road[] roads){
                if(volume<=0||paved==0)return 0;
                // Fill low sections first, then widen the pool at each new sill.
                float area=0,level=0;
                foreach(int index in streets){
                    ref var road=ref roads[index];
                    float need=(road.sill-level)*area;
                    if(need>=volume)break;
                    volume-=need;level=road.sill;area+=road.area;
                }
                return level+volume/area;
            }
        }
        internal struct Road {
            internal Vector3 a,b;
            internal float width,area,sill;
            internal int basin,span;
            internal Vector3 Center=>(a+b)*.5f;
        }
        internal sealed class Frame {
            internal readonly float[] flux,spill,depth;
            internal float peak,rain;
            internal int flooded,overflow;
            internal double runoff,outflow,surface,stored,offStreet;
            internal Frame(int n){flux=new float[n];spill=new float[n];depth=new float[n];}
        }
        internal readonly Frame[] frames;
        internal readonly int layout;
        internal readonly Basin[] nodes;
        internal readonly Road[] roads;
        internal readonly int[] byFeature;
        internal readonly Rain rain;
        internal int peak,links;
        internal double residual;
        readonly List<int> order=new();

        internal StormFlow(LiveDrainage map,MappedStreets streets,DistrictLife relief,LiveLocation city,Rain rain,bool replay=true,byte[] dem=null){
            this.rain=rain;rain.Validate();
            frames=new Frame[rain.observation?rain.minutes/rain.StepMinutes:30];
            float Height(Vector3 p)=>dem!=null?DistrictLife.Height(dem,p):relief?.Height(p)??0;
            if(rain.city!=city.id)throw new InvalidDataException("Wrong rainfall city");
            var items=map.items;
            byFeature=new int[items.Length];Array.Fill(byFeature,-1);
            var list=new List<Basin>();
            var ends=new Dictionary<(int,int,int),int>();
            var adjacent=new List<List<(int node,int line)>>();
            var cells=new Dictionary<Vector2Int,List<int>>();
            Vector2Int Cell(Vector3 p)=>new(FloorToInt(p.x/80),FloorToInt(p.z/80));
            int Add(Vector3 p,int network){
                var key=(RoundToInt(p.x*5),RoundToInt(p.z*5),network);
                if(network>=0&&ends.TryGetValue(key,out int same))return same;
                int j=list.Count;
                if(network>=0)ends[key]=j;
                list.Add(new Basin{p=p,elevation=Height(p)});
                adjacent.Add(new());
                var cell=Cell(p);
                if(!cells.TryGetValue(cell,out var bucket))cells[cell]=bucket=new();
                bucket.Add(j);
                return j;
            }
            int Nearest(Vector3 p,float radius,bool pipesOnly){
                var c=Cell(p);
                float best=radius*radius;
                int found=-1;
                for(int x=c.x-1;x<=c.x+1;x++)for(int z=c.y-1;z<=c.y+1;z++){
                    if(!cells.TryGetValue(new Vector2Int(x,z),out var bucket))continue;
                    foreach(int i in bucket){
                        var b=list[i];
                        if(pipesOnly&&b.inlet)continue;
                        float d=(b.p-p).sqrMagnitude;
                        if(d<best){best=d;found=i;}
                    }
                }
                return found;
            }
            for(int i=0;i<items.Length;i++){
                ref var line=ref items[i];
                // OSM Paris collectors can carry runoff. Exclude dedicated sanitary
                // sewers elsewhere, notably CD92 EU and Waternet foul-water pipes.
                if(line.Point||line.kind==Pipe.Sewer&&!(city.Paris&&line.source==0)||
                   ParisWorld.Outside(line.a)||ParisWorld.Outside(line.b))continue;
                int network=(int)line.kind;
                int a=Add(line.a,network),b=Add(line.b,network);
                if(a==b)continue;
                adjacent[a].Add((b,i));adjacent[b].Add((a,i));
            }
            // For each connected component, choose a low terminal as a proxy
            // outlet and orient a breadth-first tree toward it. Unused cycle edges are omitted.
            var seen=new bool[list.Count];
            var routed=new bool[list.Count];
            var queue=new Queue<int>();
            for(int i=0;i<seen.Length;i++){
                if(seen[i])continue;
                queue.Enqueue(i);seen[i]=true;
                int root=i;
                float best=float.MaxValue;
                while(queue.Count>0){
                    int j=queue.Dequeue();
                    float score=list[j].elevation+(adjacent[j].Count>1?10000:0);
                    if(score<best){root=j;best=score;}
                    foreach(var e in adjacent[j])if(!seen[e.node]){seen[e.node]=true;queue.Enqueue(e.node);}
                }
                queue.Enqueue(root);routed[root]=true;
                while(queue.Count>0){
                    int j=queue.Dequeue();order.Add(j);
                    foreach(var e in adjacent[j]){
                        if(routed[e.node])continue;
                        routed[e.node]=true;queue.Enqueue(e.node);
                        var b=list[e.node];b.to=j;b.feature=e.line;
                        b.reverse=(items[e.line].a-list[j].p).sqrMagnitude<(items[e.line].a-b.p).sqrMagnitude;
                        byFeature[e.line]=e.node;
                    }
                }
            }
            for(int i=0;i<items.Length;i++){
                ref var f=ref items[i];
                if(f.kind!=Pipe.Inlet||ParisWorld.Outside(f.a))continue;
                int to=Nearest(f.a,45,true);
                int k=Add(f.a,-1);order.Add(k);
                list[k].inlet=true;list[k].feature=i;list[k].to=to;byFeature[i]=k;
            }
            order.Reverse();
            nodes=list.ToArray();
            // Indices are safe to restore only for the same ordered drain nodes.
            layout=nodes.Length;
            foreach(var node in nodes)unchecked{
                layout=layout*31+RoundToInt(node.p.x*5);
                layout=layout*31+RoundToInt(node.p.z*5);
                layout=layout*31+node.feature;
            }
            var pavement=new List<Road>();
            var joints=new Dictionary<int,List<int>>();
            for(int id=0;id<streets.spans.Length;id++){
                ref readonly var span=ref streets.spans[id];
                if(span.path||span.underpass||span.y>.13f||span.length<.5f)continue;
                var a=span.origin;var b=a+span.dir*span.length;
                var mid=(a+b)*.5f;
                int j=Nearest(mid,75,false);
                if(j<0)continue;
                var basin=nodes[j];
                float width=2*span.half;
                int index=pavement.Count;
                pavement.Add(new Road{a=a,b=b,span=id,width=width,area=width*span.length,basin=j,sill=Height(mid)});
                basin.streets.Add(index);
                basin.area+=(width+22)*span.length;
                basin.paved+=width*span.length;
                void Joint(Vector3 p){
                    int id=MappedStreets.Node(p);
                    if(!joints.TryGetValue(id,out var group))joints[id]=group=new();
                    if(!group.Contains(j))group.Add(j);
                }
                Joint(a);Joint(b);
            }
            roads=pavement.ToArray();
            foreach(var group in joints.Values)foreach(int i in group)foreach(int j in group){
                var b=nodes[i];
                if(nodes[j].elevation+.03f<b.elevation&&(b.downhill<0||nodes[j].elevation<nodes[b.downhill].elevation))
                    b.downhill=j;
            }
            foreach(int i in order){
                var b=nodes[i];
                if(b.streets.Count>0){
                    b.streets.Sort((x,y)=>roads[x].sill.CompareTo(roads[y].sill));
                    b.lowRoad=b.streets[0];
                    float low=roads[b.lowRoad].sill;
                    foreach(int k in b.streets){
                        roads[k].sill=Min(.18f,(roads[k].sill-low)*.15f);
                        b.kerb+=roads[k].area*Max(0,.15f-roads[k].sill);
                    }
                    float sum=0;
                    for(int k=0;k<rain.gauges.Length;k++){
                        var g=rain.gauges[k];
                        float w=rain.gauges.Length==1?1:1/Max(2500,(city.World(g.lat,g.lon)-b.p).sqrMagnitude);
                        b.weights[k]=w;sum+=w;
                    }
                    b.weights/=sum;
                }
                b.drainArea+=b.area;
                if(b.to>=0)nodes[b.to].drainArea+=b.drainArea;
                if(b.inlet){
                    b.capacity=.014f;b.storage=.45f;b.lag=18;
                }else{
                    // Illustrative round pipe sizes from contributing area. Manning
                    // full-section capacity with nominal roughness and grade bounds.
                    float length=b.to<0?20:Max(1,Vector3.Distance(b.p,nodes[b.to].p));
                    float slope=b.to<0?.003f:Clamp((b.elevation-nodes[b.to].elevation)/length,.0015f,.018f);
                    float diameter=Clamp(.24f*Pow(Max(1,b.drainArea/5000),.36f),.24f,2.4f);
                    float section=PI*diameter*diameter/4;
                    float speed=Pow(diameter/4,2f/3)*Sqrt(slope)/.014f;
                    b.capacity=section*speed;
                    b.storage=section*length+.5f;b.lag=length/speed;
                    if(b.feature>=0&&b.drainArea>0)links++;
                }
            }
            if(roads.Length==0)throw new InvalidDataException("No mapped streets near rain drains");
            if(replay)Solve();
        }

        // The viewer precomputes a three-hour replay. Playable cities keep
        // the same stores alive and supply the rain for each elapsed minute.
        internal sealed class Run {
            readonly StormFlow model;
            readonly float[] pipe,pool,advance;
            double totalIn,totalOut,offStreet;
            internal Run(StormFlow model){
                this.model=model;
                int n=model.nodes.Length;
                pipe=new float[n];pool=new float[n];advance=new float[n];
            }
            internal void Capture(RainState state){
                int count=0;
                for(int i=0;i<pipe.Length;i++)if(pipe[i]>0||pool[i]>0)count++;
                state.layout=model.layout;
                state.basins=new int[count];state.pipes=new float[count];state.pools=new float[count];
                for(int i=0,j=0;i<pipe.Length;i++){
                    if(pipe[i]<=0&&pool[i]<=0)continue;
                    state.basins[j]=i;state.pipes[j]=pipe[i];state.pools[j++]=pool[i];
                }
            }
            internal bool Restore(RainState state){
                int n=state.basins?.Length??0;
                if(n==0)return true;
                if(state.layout!=model.layout||n>pipe.Length||state.pipes?.Length!=n||state.pools?.Length!=n)return false;
                for(int j=0;j<n;j++){
                    int i=state.basins[j];
                    if((uint)i>=pipe.Length||j>0&&i<=state.basins[j-1]||
                       !(state.pipes[j]>=0&&state.pipes[j]<1e9f)||
                       !(state.pools[j]>=0&&state.pools[j]<=model.nodes[i].kerb+.001f))return false;
                }
                for(int j=0;j<n;j++){
                    int i=state.basins[j];
                    pipe[i]=state.pipes[j];pool[i]=state.pools[j];
                    totalIn+=(double)pipe[i]+pool[i];
                }
                return true;
            }
            internal void Step(Frame f,Vector4 rates,int minutes){
                var nodes=model.nodes;var roads=model.roads;var order=model.order;
                int n=nodes.Length;
                f.rain=f.peak=0;f.stored=f.surface=0;f.flooded=f.overflow=0;
                Array.Clear(f.flux,0,n);Array.Clear(f.spill,0,n);
                int count=model.rain.gauges.Length;
                for(int k=0;k<count;k++)f.rain+=rates[k]/count;
                const float dt=60;
                for(int step=0;step<minutes;step++){
                    foreach(int i in order){
                        var b=nodes[i];
                        if(b.drainArea<=0)continue;
                        float runoff=Vector4.Dot(b.weights,rates)*b.area*.8f*dt/3600000;
                        float back=Min(pool[i],Clamp(b.storage+b.capacity*dt-pipe[i]-runoff,0,b.capacity*dt));
                        pool[i]-=back;pipe[i]+=runoff+back;totalIn+=runoff;
                        float sent=Min(b.capacity*dt,pipe[i]*dt/(dt+b.lag));
                        pipe[i]-=sent;f.flux[i]+=sent/(minutes*dt);
                        if(b.to>=0)pipe[b.to]+=sent;else totalOut+=sent;
                        // A junction without local streets retains surcharge internally.
                        if(pipe[i]>b.storage&&b.paved>0){
                            float excess=pipe[i]-b.storage;
                            pipe[i]=b.storage;pool[i]+=excess;f.spill[i]+=excess/(minutes*dt);
                        }
                        if(b.downhill>=0){
                            float transfer=Max(0,pool[i]-.012f*b.paved)*.3f;
                            pool[i]-=transfer;advance[b.downhill]+=transfer;
                        }
                    }
                    // Above a nominal 15 cm kerb the road-only model loses
                    // containment. Account for the volume leaving this domain.
                    for(int i=0;i<n;i++){
                        pool[i]+=advance[i];advance[i]=0;
                        if(pool[i]>nodes[i].kerb){
                            offStreet+=pool[i]-nodes[i].kerb;pool[i]=nodes[i].kerb;
                        }
                    }
                }
                for(int i=0;i<n;i++){
                    f.stored+=pipe[i];f.surface+=pool[i];
                    float depth=f.depth[i]=nodes[i].Level(pool[i],roads);
                    if(depth>=.01f)f.flooded++;
                    if(f.spill[i]>.00001f)f.overflow++;
                    f.peak=Max(f.peak,depth);
                }
                f.runoff=totalIn;f.outflow=totalOut;f.offStreet=offStreet;
                model.residual=Math.Max(model.residual,Math.Abs(totalIn-totalOut-offStreet-f.surface-f.stored));
            }
        }

        void Solve(){
            var run=new Run(this);
            for(int t=0;t<frames.Length;t++){
                var f=frames[t]=new Frame(nodes.Length);
                run.Step(f,rain.Rates(t),rain.StepMinutes);
                if(f.surface>frames[peak].surface||f.surface==frames[peak].surface&&f.rain>frames[peak].rain)peak=t;
            }
            if(!(residual<=Math.Max(.01,frames[^1].runoff*.0001)))throw new InvalidDataException("Storm water balance failed");
        }
    }
}
