using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal enum Lamp { Red, Amber, Green }

    internal enum RoadSign : byte { Lights, Stop, Yield, Priority }

    internal static class Junction
    {
        internal const int Lights=256,AllStop=0x55;
        internal const float Stop=Grid.Size*.5f-.36f, CrossingInset=1.38f;
        internal static RoadSign Rule(int code,int arm)=>code==0||(code&Lights)!=0
            ? RoadSign.Lights : (RoadSign)((code>>(2*arm))&3);
        internal static int Set(int code,int arm,RoadSign sign)=>
            (code&~(3<<(arm*2)))|((int)sign<<(arm*2));

        internal static int Neighbour(int id,int q)=>id+(q==0?Grid.N:q==1?1:q==2?-Grid.N:-1);
        static bool Automatic(in Tile t)=>t.kind==Kind.Road && !t.mapped && t.design!=Catalog.Pedestrian &&
            !t.roundabout && t.junction==0 && t.protectedLeft==0 && !t.adaptiveSignal;
        internal static bool Node(Tile[] map,int id)=>Automatic(map[id]) &&
            Streets.Intersection(Streets.Links(map,id%Grid.N,id/Grid.N));

        // Adjacent junction tiles leave only 72 cm between opposing stop bars.
        // Treat their shared road as part of the box. A bend can also close
        // the fourth corner of a 2x2 block without itself being a junction.
        // Keep the routing links intact, including access to turn editing.
        internal static int Interior(Tile[] map,int id,int links){
            if(!Automatic(map[id])||!Streets.Intersection(links))return 0;
            int adjacent=0;
            for(int q=0;q<4;q++)
                if((links&(1<<q))!=0&&Node(map,Neighbour(id,q)))adjacent|=1<<q;
            if(adjacent==0)return 0;
            int inner=adjacent;
            for(int q=0;q<4;q++){
                if(((links&~inner)&(1<<q))==0)continue;
                int elbow=Neighbour(id,q);
                if(!Automatic(map[elbow]))continue;
                int exits=Streets.Links(map,elbow%Grid.N,elbow/Grid.N);
                for(int side=(q+1)&1;side<4;side+=2){
                    if((adjacent&(1<<side))==0||exits!=((1<<(q^2))|(1<<side)))continue;
                    if(Node(map,Neighbour(elbow,side)))inner|=1<<q;
                }
            }
            return inner;
        }

        internal static int Approaches(Tile[] map,int id){
            int mask=Streets.Links(map,id%Grid.N,id/Grid.N);
            if(!Streets.Intersection(mask)||map[id].design==Catalog.Pedestrian)return 0;
            for(int q=0;q<4;q++)
                if((mask&(1<<q))!=0&&!Catalog.DirectionAllows(map[Neighbour(id,q)],map[id],q^2))mask&=~(1<<q);
            return mask;
        }
        // Called once when a new street creates a junction. Record ordinary
        // sign codes so routing, rendering, the inspector and saves agree.
        internal static int LocalSigns(Tile[] map,int id){
            if(!Node(map,id)||Curves.Curved(map[id])||map[id].RoadWidth>16||
               map[id].lanes!=0||Catalog.RoadFlow(map[id])>100)return 0;
            int links=Streets.Links(map,id%Grid.N,id/Grid.N);
            if(Approaches(map,id)!=links||Interior(map,id,links)!=0)return 0;
            bool local=map[id].RoadWidth==12;
            for(int q=0;q<4;q++){
                if((links&(1<<q))==0)continue;
                int next=Neighbour(id,q);
                ref var arm=ref map[next];
                if(arm.mapped||arm.lanes!=0||arm.RoadWidth>16||arm.design==Catalog.Pedestrian||
                   Catalog.RoadFlow(arm)>100||Streets.Intersection(Streets.Links(map,next%Grid.N,next/Grid.N)))return 0;
                local|=arm.RoadWidth==12;
            }
            if(links==15)return local?Suggested(map,id,links):0;
            // At a T, stop the side street and leave the through street clear.
            int stem=(links&5)==5?1:0;
            int code=0;
            for(int q=0;q<4;q++)code=Set(code,q,(q&1)==stem?RoadSign.Stop:RoadSign.Priority);
            return code;
        }

        internal static int Suggested(Tile[] map,int id,int mask){
            int ns=0,ew=0;
            for(int q=0;q<4;q++){
                if((mask&(1<<q))==0)continue;
                int flow=Catalog.RoadFlow(map[Neighbour(id,q)]);
                if((q&1)==0)ns=Max(ns,flow);else ew=Max(ew,flow);
            }
            // Equal streets stop on all sides. Opposite arms share a priority axis.
            if(ns==ew)return AllStop;
            int priority=ns>ew?0:1,code=0;
            for(int q=0;q<4;q++)code=Set(code,q,(q&1)==priority?RoadSign.Priority:RoadSign.Yield);
            return code;
        }
    }

    internal partial struct SignalArm
    {
        public Vector3 center, approach;
        public float halfWidth, stop;
        public int id, axis, direction, rules;
        public RoadSign sign;
        public bool mapped, oneWay,circle;
        public int side;
        internal int group;
        internal int Controller=>group==0?id:group;

        // Every approach at a node shares the same offset. Use the city clock
        // directly so time compression, pause and reload preserve the phase.
        internal float Offset=>program?.offset??Repeat((Geo.Hash((uint)Controller^0xe3b98e17u)&65535u)*(32f/65536f)+4*((rules>>9)&7),32f);
        internal static float PhaseAt(float seconds,float offset,int axis)
        {
            float t=seconds-32*Unity.Mathematics.math.floor(seconds/32);
            t=t+offset+axis*16f;
            return t-32*Unity.Mathematics.math.floor(t/32);
        }
        internal float Phase(float seconds)=>PhaseAt(seconds,Offset,axis);
        public Lamp Light(float seconds)
        {
            if(program!=null)return Movement(seconds,false);
            float t=Phase(seconds);
            if(t<12f)return Lamp.Green;
            return t<14.2f?Lamp.Amber:Lamp.Red;
        }
    }

    internal struct StopMark
    {
        public float distance;
        public int arm;
        internal bool left;
        internal float groupSpan;
    }

    // Built once per road edit. Two local indices let a camera query the poles
    // and a route query its stop bars without scanning a whole city's signals.
    internal sealed partial class JunctionNetwork
    {
        internal readonly List<SignalArm> Arms=new List<SignalArm>(512);
        const int Across=Grid.N/2;
        const float Cell=Grid.Size*2;
        const float BarRadius=6.7f;
        readonly int[] centers=new int[Across*Across],bars=new int[Across*Across];
        readonly List<int> nextCenter=new List<int>(512),nextBar=new List<int>(512);
        readonly bool regional;
        internal JunctionNetwork(){regional=true;}
        int CellOf(float v)=>regional?FloorToInt(v/Cell):Clamp(FloorToInt(v/Cell),0,Across-1);
        // Signed world cells share buckets. Every query also tests physical distance.
        static int Bucket(int x,int z)=>(x&(Across-1))+(z&(Across-1))*Across;
        int Bucket(Vector3 p)=>Bucket(CellOf(p.x),CellOf(p.z));
        static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.z*b.z;

        // Keep the physical tile id for buses and road edits. Only the
        // phase clock and right-of-way arbitration belong to the whole box.
        readonly Dictionary<int,int> groups=new();
        readonly Dictionary<int,Bounds> boxes=new();
        internal int Group(int id)=>groups.TryGetValue(id,out int owner)?owner:0;
        void Join(Tile[] tiles,int id,List<int> queue){
            queue.Clear();queue.Add(id);groups.Add(id,id);
            var box=new Bounds(Grid.Pos(id%Grid.N,id/Grid.N),Vector3.zero);
            for(int i=0;i<queue.Count;i++){
                int tile=queue[i],links=Streets.Links(tiles,tile%Grid.N,tile/Grid.N);
                for(int q=0;q<4;q++){
                    if((links&(1<<q))==0)continue;
                    int other=Junction.Neighbour(tile,q);
                    if(groups.ContainsKey(other)||!Junction.Node(tiles,other))continue;
                    groups.Add(other,id);queue.Add(other);
                    box.Encapsulate(Grid.Pos(other%Grid.N,other/Grid.N));
                }
            }
            box.Expand(Grid.Size);
            boxes[id]=box;
        }

        // On a multi-tile junction a winding movement can be much longer
        // than the straight crossing. Measure it once when caching a route.
        float GroupSpan(SignalArm arm,List<Vector3> path,List<float> meters,float distance){
            if(arm.group==0||!boxes.TryGetValue(arm.group,out var box))return 0;
            float end=distance+arm.stop;
            while(end<meters[^1]){
                var delta=RoadMotion.Point(path,meters,end,out _)-box.center;
                if(Abs(delta.x)>box.extents.x||Abs(delta.z)>box.extents.z)break;
                end+=1;
            }
            return end-distance;
        }

        internal JunctionNetwork(Tile[] tiles)
        {
            var queue=new List<int>();
            for(int i=0;i<tiles.Length;i++)
            {
                if(tiles[i].kind!=Kind.Road || tiles[i].mapped || tiles[i].design==Catalog.Pedestrian)continue;
                int x=i%Grid.N,z=i/Grid.N;
                int mask=Junction.Approaches(tiles,i);
                if(mask==0)continue;
                int inner=Junction.Interior(tiles,i,Streets.Links(tiles,x,z));
                if(inner!=0&&!groups.ContainsKey(i))Join(tiles,i,queue);
                mask&=~inner;
                if(mask==0)continue;
                bool bend=Curves.Curved(tiles[i]);
                Vector3 hub=bend?Curves.Center(tiles,i):Grid.Pos(x,z);
                ref var t=ref tiles[i];
                SignalProgram plan=null;
                if(!t.roundabout&&(t.junction==0||((t.junction&Junction.Lights)!=0&&(t.adaptiveSignal||t.protectedLeft!=0)))){
                    var a=new SignalArm{id=i,group=Group(i),rules=t.junction};
                    if(!controlled.TryGetValue(a.Controller,out plan)){
                        float offset=t.junction==0&&a.group==0?CorridorOffset(tiles,i,mask,a.Offset):a.Offset;
                        controlled[a.Controller]=plan=new SignalProgram(t.protectedLeft,t.junction==0||t.adaptiveSignal,offset);
                    }
                }
                for(int q=0;q<4;q++)
                {
                    if((mask&(1<<q))==0)continue;
                    Vector3 inbound=q==0?Vector3.back:q==1?Vector3.left:q==2?Vector3.forward:Vector3.right;
                    float stop=Junction.Stop;
                    Vector3 center=hub;
                    if(bend)Curves.SignalLine(tiles,i,q,hub,out center,out inbound,out stop);
                    center.y=Streets.Surface;
                    var approach=tiles[Junction.Neighbour(i,q)];
                    Add(new SignalArm{program=plan,group=Group(i),center=center,approach=inbound,halfWidth=approach.lanes!=0?LaneLayout.Boundary(approach,4):3.6f,
                        oneWay=approach.lanes!=0&&LaneLayout.Lateral(approach,q^2,1.74f,false,Max(0,LaneConnections.Ports(approach,q^2)-1))<0,
                        circle=tiles[i].roundabout,stop=stop,id=i,axis=q&1,side=1,direction=q,rules=tiles[i].junction,sign=Junction.Rule(tiles[i].junction,q)});
                }
            }
            if(RealRegion.Active)Mapped(MappedStreets.For(RealRegion.Current));
        }

        internal void Add(SignalArm arm)
        {
            if(arm.mapped&&arm.sign==RoadSign.Lights&&arm.program==null){
                // Surveyed roads have arbitrary bearings. Window uses the
                // local signal axis, not a compass heading.
                arm.direction=arm.axis;
                if(!controlled.TryGetValue(arm.id,out arm.program))
                    controlled[arm.id]=arm.program=new SignalProgram(0,true,arm.Offset);
            }
            int origin=Bucket(arm.center),line=Bucket(arm.center-arm.stop*arm.approach);
            nextCenter.Add(centers[origin]);
            nextBar.Add(bars[line]);
            Arms.Add(arm);
            centers[origin]=bars[line]=Arms.Count;
        }

        // A dual carriageway, slip lane or clipped map seam may produce
        // several nodes inside one intersection. Leave space for the stop
        // stripe, crosswalk and a full vehicle between independent signals.
        internal bool Overlap(Vector3 p)
        {
            const float gap=13.5f;
            for(int z=CellOf(p.z-gap);z<=CellOf(p.z+gap);z++)
            for(int x=CellOf(p.x-gap);x<=CellOf(p.x+gap);x++)
                for(int k=centers[Bucket(x,z)]-1;k>=0;k=nextCenter[k]-1)
                {
                    var delta=Arms[k].center-p;
                    if(Dot(delta,delta)<gap*gap)return true;
                }
            return false;
        }

        struct Branch
        {
            internal int edge;
            internal Vector3 inbound;
            internal float half;
            internal bool accepts;
        }

        void Mapped(MappedStreets graph)
        {
            var branches=new Branch[12];
            for(int head=0;head<graph.first.Length;head++)
            {
                // first[e] lists outward edges at the destination of e.
                // Visit each shared endpoint once, ignoring pedestrian paths.
                if(graph.first[head^1]!=head || graph.next[head]<0)continue;
                int n=0;
                for(int e=head;e>=0 && n<branches.Length;e=graph.next[e])
                {
                    ref var span=ref graph.spans[e>>1];
                    if(span.path||span.underpass)continue;
                    Vector3 direction=-graph.Dir(e);
                    bool incoming=graph.CanDrive(e^1);
                    int i=0;
                    while(i<n && Dot(branches[i].inbound,direction)<.951f)i++;
                    if(i<n)
                    {
                        if(branches[i].accepts && !incoming)continue;
                        if(branches[i].accepts==incoming && branches[i].half>=span.half)continue;
                    }
                    else n++;
                    branches[i]=new Branch{edge=e,inbound=direction,half=span.half,accepts=incoming};
                }
                if(n<3)continue;
                Vector3 p=graph.Origin(branches[0].edge);
                if(Overlap(p))continue;
                if(RealRegion.Current?.atlas?.life is DistrictLife survey&&survey.Signals>35&&!survey.Junction(p))continue;

                // The most nearly opposing pair defines the through street,
                // including T junctions, skew streets and one-way outlets.
                float best=1;
                int main=0;
                for(int a=0;a<n;a++)
                for(int b=a+1;b<n;b++)
                {
                    float d=Dot(branches[a].inbound,branches[b].inbound);
                    if(d<best){best=d;main=a;}
                }
                Vector3 axis=branches[main].inbound;
                int active=0;
                for(int a=0;a<n;a++)if(branches[a].accepts)
                    active|=Abs(Dot(axis,branches[a].inbound))>=.735f?1:2;
                if(active!=3)continue; // no conflicting cross traffic

                for(int a=0;a<n;a++)
                {
                    ref Branch arm=ref branches[a];
                    if(!arm.accepts)continue;
                    float clearance=2.6f;
                    for(int b=0;b<n;b++)
                    {
                        float d=Dot(arm.inbound,branches[b].inbound);
                        if(Abs(d)>.86f)continue;
                        clearance=Max(clearance,branches[b].half/Sqrt(1-d*d));
                    }
                    ref var road=ref graph.spans[arm.edge>>1];
                    p.y=road.y;
                    Add(new SignalArm{
                        center=p,approach=arm.inbound,halfWidth=arm.half,
                        stop=Clamp(clearance+3.5f,6.1f,10.4f),
                        axis=Abs(Dot(axis,arm.inbound))>=.735f?0:1,
                        id=Grid.Count+head,mapped=true,
                        oneWay=road.oneWay!=0,side=graph.side
                    });
                }
            }
        }

        internal void Nearby(Vector3 center,float radius,List<int> arms)
        {
            arms.Clear();
            float r2=radius*radius;
            int hiX=CellOf(center.x+radius),hiZ=CellOf(center.z+radius);
            for(int z=CellOf(center.z-radius);z<=hiZ;z++)
            for(int x=CellOf(center.x-radius);x<=hiX;x++)
                for(int j=centers[Bucket(x,z)]-1;j>=0;j=nextCenter[j]-1)
                {
                    Vector3 delta=Arms[j].center-center;
                    if(Dot(delta,delta)<=r2)arms.Add(j);
                }
        }

        // Return an arm of the closest grid junction, preferring a complete
        // four-way crossing if it is within a few blocks of the nearest T.
        internal int Representative(Vector3 near)
        {
            int best=-1;
            float score=float.PositiveInfinity;
            for(int i=0;i<Arms.Count;)
            {
                var arm=Arms[i];
                if(arm.mapped)break;
                int end=i+1;
                while(end<Arms.Count && Arms[end].id==arm.id)end++;
                Vector3 offset=near-arm.center;
                float rank=Dot(offset,offset)+(end-i<4?80*80:0);
                if(rank<score){score=rank;best=i;}
                i=end;
            }
            return best;
        }

        // Called once when caching a journey. A straight route can omit many
        // intermediate grid vertices. Intersect whole segments with transverse
        // stop bars and translate the exact hit back to the route's distance.
        internal void Collect(List<Vector3> path,List<float> meters,List<StopMark> results)
        {
            results.Clear();
            if(Arms.Count==0)return;
            for(int j=1;j<path.Count;j++)
            {
                Vector3 p=path[j-1],q=path[j],d=q-p;
                float length2=Dot(d,d);
                if(length2<.000001f)continue;
                int lowX=CellOf(Min(p.x,q.x)-BarRadius),lowZ=CellOf(Min(p.z,q.z)-BarRadius);
                int highX=CellOf(Max(p.x,q.x)+BarRadius),highZ=CellOf(Max(p.z,q.z)+BarRadius);
                for(int z=lowZ;z<=highZ;z++)
                for(int x=lowX;x<=highX;x++)
                    for(int i=bars[Bucket(x,z)]-1;i>=0;i=nextBar[i]-1)
                    {
                        SignalArm arm=Arms[i];
                        float advance=Dot(d,arm.approach);
                        if(advance<=0 || advance*advance<.44f*length2)continue;
                        Vector3 fromCenter=p-arm.center;
                        float toLine=-arm.stop-Dot(fromCenter,arm.approach);
                        if(toLine<0 || toLine>advance)continue;
                        float t=toLine/advance;
                        Vector3 at=fromCenter+d*t;
                        float lateral=(at.x*arm.approach.z-at.z*arm.approach.x)*arm.side;
                        if(Abs(lateral)>arm.halfWidth+.12f || !arm.oneWay && lateral<-.10f)continue;
                        // Distinguish the elevated decks of the imported map
                        // from a surface road which crosses at the same XZ.
                        if(Abs(at.y)>.12f && (arm.center.y+at.y>.01f||arm.center.y+at.y<-.05f))continue;
                        float distance=meters[j-1]+t*(meters[j]-meters[j-1]);
                        bool left=false;
                        if(arm.program!=null){
                            RoadMotion.Sample(path,meters,Min(meters[meters.Count-1],distance+14),out _,out var exit);
                            left=Vector3.Cross(arm.approach,exit).y<-.5f;
                        }
                        Insert(results,new StopMark{arm=i,distance=distance,left=left,groupSpan=GroupSpan(arm,path,meters,distance)});
                    }
            }
        }

        // Usually an append. A long straight may meet several bars in the
        // opposite order to their spatial buckets. Keep repeated visits on
        // looping routes while coalescing hits exactly on a shared vertex.
        void Insert(List<StopMark> results,StopMark mark)
        {
            int index=results.Count;
            int id=Arms[mark.arm].id;
            for(int k=results.Count-1;k>=0;k--)
            {
                StopMark other=results[k];
                if(other.distance<mark.distance-3)break;
                if(Abs(other.distance-mark.distance)<3 && Arms[other.arm].id==id)return;
                if(other.distance>mark.distance)index=k;
            }
            results.Insert(index,mark);
        }
    }
}
