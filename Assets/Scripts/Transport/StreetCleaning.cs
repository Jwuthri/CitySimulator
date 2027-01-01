using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class CitySim
    {
        internal readonly CleaningBook Cleaning=new();
        void PublishCleaning(int day,bool advance){
            if(size!=N)return;
            Cleaning.Open(Tiles,day,advance,counts[1]);
            for(int j=0;j<counts[1];j++)Cleaning.Road(roads[j]);
            for(int j=0;j<counts[4];j++){
                int lot=buildings[j];
                if(Tiles[lot].kind==Kind.Waste)Cleaning.Yard(lot,Frontage(lot));
            }
            Cleaning.Dispatch();
        }
    }

    // The day starts with one dirt score per street. The timetable and the
    // completed balance are independent of the camera, simulation rate and LOD.
    internal sealed class CleaningBook
    {
        internal sealed class Run {
            internal readonly List<int> cells=new(64),edges=new(64);
            internal int start,depot,end;
            internal int Key;
            internal ThroughTraffic.Trip trip;
            internal int frame;
            // In snow the same crew does another circuit every half hour.
            // Keep normal sweeping accounts and timetable unchanged.
            internal float RouteTime(float now,bool winter)=>winter?start+Repeat(now-start,1800):now;
            internal int Step(int second)=>Clamp((second-start)/Seconds,0,cells.Count-1);
            internal int Pass(int step)=>start+Seconds*(step+1);
        }
        internal const int Seconds=10;
        const int MaxRuns=128;
        readonly List<Run> pool=new();
        readonly List<int> streets=new();
        readonly int[] seeds=new int[MaxRuns],scores=new int[MaxRuns];
        readonly List<(int depot,int front)> yards=new();
        internal byte[] Dirt;
        internal ushort[] Due;
        internal int CountRuns,Planned,Removed,Serviced;
        internal Run Route(int i)=>pool[i];
        int day=-1,baseRuns;
        bool initial;
        Tile[] map;
        MappedStreets atlas;
        internal int Current(int id,float hour)=>Dirt==null?0:Due[id]!=0&&hour*3600>=Due[id]?After(Dirt[id]):Dirt[id];
        static int After(int amount)=>amount/8;
        internal int[] Save(){
            var data=new int[streets.Count];
            for(int j=0;j<data.Length;j++){
                int id=streets[j];
                data[j]=id+Dirt[id]*Grid.Count;
            }
            return data;
        }
        internal void Restore(int[] data){
            if(data==null||Dirt==null)return;
            foreach(int row in data){
                int id=row&(Grid.Count-1);
                if(map[id].kind==Kind.Road&&row>=0&&row/Grid.Count<=100)Dirt[id]=(byte)(row/Grid.Count);
            }
        }

        internal void Open(Tile[] tiles,int today,bool advance,int count){
            map=tiles;
            Dirt??=new byte[Grid.Count];Due??=new ushort[Grid.Count];
            initial=day<0;
            if(advance){
                Removed=Serviced=0;
                foreach(int id in streets)if(Due[id]!=0){
                    int clean=After(Dirt[id]);Removed+=Dirt[id]-clean;Serviced++;
                    Dirt[id]=(byte)clean;
                }
            }
            foreach(int id in streets){
                Due[id]=0;
                if(map[id].kind!=Kind.Road)Dirt[id]=0;
            }
            day=today;streets.Clear();yards.Clear();CountRuns=Planned=0;
            // Public works covers a basic rotation even before the first waste yard.
            baseRuns=Clamp((count+99)/100,1,MaxRuns*3/4);
            System.Array.Clear(scores,0,baseRuns);
            atlas=RealRegion.Active?MappedStreets.For(RealRegion.Current):null;
            add=advance;
        }
        bool add;
        internal void Road(int id){
            ref var t=ref map[id];
            if(t.design==Catalog.Pedestrian||t.submergedRoad||Catalog.RoadFlow(t)<=0){Dirt[id]=0;return;}
            streets.Add(id);
            if(initial)Dirt[id]=(byte)(9+Geo.Hash((uint)id)%24+Clamp(t.traffic,0,100)/5);
            if(add){
                int gain=2+Clamp(t.traffic,0,100)/15+Min(4,Max(0,t.riders)/40)+Min(3,Max(0,t.pollution)/25);
                if(t.busMask!=0||t.metroStop)gain+=2;
                Dirt[id]=(byte)Min(100,Dirt[id]+gain);
            }
            uint hash=Geo.Hash(unchecked((uint)(id+day*9137)));
            int sector=(int)(hash%(uint)baseRuns);
            int score=Dirt[id]*64+(int)((hash>>10)&63);
            if(score>scores[sector]){scores[sector]=score;seeds[sector]=id;}
        }
        internal void Yard(int lot,int front){
            if((uint)front>=Grid.Count||map[front].kind!=Kind.Road)return;
            int crews=Min(3,(Catalog.ReadyCapacity(map[lot])+479)/480);
            for(int j=0;j<crews&&yards.Count<MaxRuns-baseRuns;j++)yards.Add((lot,front));
        }
        internal void Dispatch(){
            for(int j=0;j<yards.Count;j++)Plan(yards[j].front,yards[j].depot,6*3600+j%32*722);
            for(int j=0;j<baseRuns;j++)if(scores[j]>0)
                Plan(seeds[j],-1,j==0?28200:18000+(j*4871%42000));
        }
        int Priority(int id,int turn,uint seed){
            int demand=Due[id]==0?Dirt[id]*4+120:0;
            return demand+(turn==0?23:0)+(int)(Geo.Hash(seed+(uint)id)%31);
        }
        void Plan(int first,int depot,int start){
            if(pool.Count==CountRuns)pool.Add(new Run());
            var r=pool[CountRuns];r.cells.Clear();r.edges.Clear();r.frame=-1;
            r.Key=-710000000-CountRuns;r.depot=depot;r.start=start;
            uint seed=unchecked((uint)(day*113+first*13+CountRuns));
            if(map[first].mapped&&atlas!=null)Measured(r,first,seed);
            else{
                int at=first,heading=-1;
                for(int j=0;j<56;j++){
                    if(map[at].submergedRoad||map[at].design==Catalog.Pedestrian)break;
                    r.cells.Add(at);
                    int best=-1,next=-1,dir=-1;
                    for(int d=0;d<4;d++){
                        if(heading>=0&&(d==(heading^2)||!TurnRules.Allowed(map[at],heading,d)))continue;
                        if(!Curves.Connected(map,at,d))continue;
                        int to=Junction.Neighbour(at,d);
                        if(!Catalog.CanDrive(map[at],map[to],d)||map[to].mapped||r.cells.Contains(to))continue;
                        int score=Priority(to,d-heading,seed);
                        if(score>best){best=score;dir=d;next=to;}
                    }
                    if(next<0)break;
                    at=next;heading=dir;
                }
            }
            if(r.cells.Count<2)return;
            r.end=r.Pass(r.cells.Count-1);
            int useful=0;
            for(int j=0;j<r.cells.Count;j++){
                int id=r.cells[j];
                if(map[id].kind!=Kind.Road||Dirt[id]==0)continue;
                int due=r.Pass(j);
                if(Due[id]!=0&&Due[id]<=due)continue;
                if(Due[id]==0)Planned++;
                Due[id]=(ushort)due;useful++;
            }
            if(useful==0)return;
            CountRuns++;
        }
        void Measured(Run r,int first,uint seed){
            int edge=atlas.Closest(Pos(first%N,first/N),Vector3.forward,out _);
            for(int j=0;j<56&&edge>=0;j++){
                ref var span=ref atlas.spans[edge>>1];
                if(!atlas.CanDrive(edge)||span.underpass)break;
                var mid=span.origin+span.dir*(span.length*.5f);
                int cell=MappedStreets.TileAt(mid);
                if(map[cell].submergedRoad)break;
                r.edges.Add(edge);r.cells.Add(cell);
                int next=-1,best=-1;
                for(int e=atlas.first[edge];e>=0;e=atlas.next[e]){
                    if(!atlas.CanDrive(e)||(e>>1)==(edge>>1)||r.edges.Contains(e))continue;
                    ref var s=ref atlas.spans[e>>1];
                    if(s.underpass||Abs(span.y-s.y)>.25f)continue;
                    float dot=Vector3.Dot(atlas.Dir(edge),atlas.Dir(e));
                    if(dot<-.8f)continue;
                    int id=MappedStreets.TileAt(s.origin+s.dir*(s.length*.5f));
                    int score=Priority(id,dot>.85f?0:1,seed);
                    if(score>best){best=score;next=e;}
                }
                edge=next;
            }
        }
        internal void Sample(Run run,ThroughTraffic traffic){
            var trip=run.trip??=new ThroughTraffic.Trip();
            trip.motion.live=false;
            trip.cells.Clear();trip.points.Clear();trip.meters.Clear();trip.entries.Clear();trip.length=0;
            if(run.edges.Count==0){
                trip.cells.AddRange(run.cells);
                trip.heading=TurnRules.Heading(run.cells[1]-run.cells[0]);
                trip.exit=TurnRules.Heading(run.cells[^1]-run.cells[^2]);
                trip.stream=0;
                traffic.SampleGrid(trip);
            }else{
                for(int j=0;j<run.edges.Count;j++){
                    int e=run.edges[j],prev=j==0?-1:run.edges[j-1],next=j==run.edges.Count-1?-1:run.edges[j+1];
                    trip.entries.Add(trip.length);
                    float length=atlas.spans[e>>1].length;
                    int n=CeilToInt(length/3);
                    for(int k=j==0?0:1;k<=n;k++){
                        atlas.Sample(prev,e,next,length*k/n,false,0,out var p,out _);trip.Point(p);
                    }
                }
            }
            trip.entries.Add(trip.length);
        }
    }

    public sealed partial class Mayor
    {
        string CleaningTime(int id){
            int due=sim.Cleaning.Due[id];
            if(due==0)return "No pass today";
            return (localTime*3600>=due?"Swept ":"Due ")+ClockText(due/60);
        }
        void WatchSweep(int id){
            var book=sim.Cleaning;
            for(int i=0;i<book.CountRuns;i++){
                var r=book.Route(i);
                if(!r.cells.Contains(id)||localTime*3600>=r.end)continue;
                if(localTime*3600<r.start){Notify("Sweeper starts at "+ClockText(r.start/60));return;}
                var a=new StreetActor{Kind=StreetKind.Driver,Id=r.Key,Key=r.Key,Special=3,Home=-1,Slot=-1,Network=-1};
                if(!traffic.Track(ref a)){
                    int at=r.cells[r.Step((int)(localTime*3600))];
                    a.Position=Curves.Center(tiles,at);a.Forward=Vector3.forward;
                }
                Meet(a);FollowStreet();focus=goal;angle=goalAngle;tilt=goalTilt;distance=goalDistance;PlaceCamera();
                return;
            }
            Notify(CleaningTime(id));
        }
    }

    public sealed partial class Transit
    {
        void StageSweepers(int selected,Vector3 target){
            var book=sim.Cleaning;
            for(int i=0;i<book.CountRuns&&bodyCount<moving.Length;i++){
                var r=book.Route(i);
                float at=r.RouteTime(hour*3600,Pack>.15f);
                if(at<r.start||at>=r.end)continue;
                int step=r.Step((int)at),cell=r.cells[step];
                if(selected!=r.Key&&(Pos(cell%N,cell/N)-target).sqrMagnitude>480*480)continue;
                if(r.frame<0)book.Sample(r,through);
                var trip=r.trip;
                if(trip.length<1)continue;
                float fraction=(at-r.start)/CleaningBook.Seconds-step;
                float goal=Lerp(trip.entries[step],trip.entries[step+1],fraction);
                var motor=trip.motion;
                if(r.frame!=frame-1||!motor.live||motor.progress>goal+2){
                    var a=new StreetActor{Id=r.Key,Key=r.Key,Home=-1,Slot=-1,Kind=StreetKind.Driver,Model=6,Special=3,
                        CollectionDepot=r.depot,Network=-1,Line=-1,Speed=1.5f};
                    motor.Start(junctions,trip.points,trip.meters,a,goal);
                    motor.Position(trip.points,trip.meters);
                }
                r.frame=frame;
                motor.pose.Plow=Pack>.15f;
                motor.pose.PickupProgress=Clamp01(motor.progress/trip.length);
                moving[bodyCount++]=new Body{driver=motor,path=trip.points,meters=trip.meters,goal=goal,
                    cruise=Clamp((trip.entries[step+1]-trip.entries[step])/CleaningBook.Seconds+.42f*(goal-motor.progress),.5f,3.4f),selected=selected==r.Key};
            }
        }
    }
}
