using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // A short supply trip, sampled on the same lane geometry as street traffic.
    // The first and last poses coincide, so the gate maneuver can join the trip.
    internal sealed class SiteRoadRoute
    {
        readonly List<Vector3> points=new();
        readonly List<float> distances=new();
        internal float Length { get; private set; }
        internal float PickupMeters { get; private set; }
        internal Bounds Bounds { get; private set; }
        static readonly int[] Step={Grid.N,1,-Grid.N,-1};
        const float Lane=1.74f;
        readonly List<int> tiles=new();
        internal bool Blocked(TrafficMonitor monitor){
            if(monitor==null||!monitor.Restricted)return false;
            foreach(int id in tiles)if(monitor.Avoid(id))return true;
            return false;
        }

        void Add(Vector3 p){
            if(points.Count>0){
                float d=Vector3.Distance(points[^1],p);
                if(d<.001f)return;
                Length+=d;Bounds bounds=Bounds;bounds.Encapsulate(p);Bounds=bounds;
            }else Bounds=new Bounds(p,Vector3.zero);
            points.Add(p);distances.Add(Length);
        }

        Vector3 At(float d){
            int k=distances.BinarySearch(d);
            k=Clamp(k<0?~k:k,1,points.Count-1);
            return Vector3.Lerp(points[k-1],points[k],InverseLerp(distances[k-1],distances[k],d));
        }
        internal void Sample(float meters,out Vector3 position,out Vector3 forward){
            float d=Clamp(meters,0,Length);
            position=At(d);
            // Use a wheelbase chord for the cab. Short tessellation edges
            // near a tight turn should not jerk the whole vehicle around.
            forward=(At(Min(Length,d+1.28f))-At(Max(0,d-1.28f))).normalized;
        }

        float[] seconds,speed;
        internal float Duration=>seconds[^1];
        internal float PickupTime { get; private set; }
        SiteRoadRoute Schedule(){
            int count=points.Count;
            speed=new float[count];seconds=new float[count];
            int pickup=distances.BinarySearch(PickupMeters);
            if(pickup<=0||pickup>=count-1)return null;
            // Bound lateral acceleration, then propagate the braking distance
            // back through the preceding straights. Stop to pick up the load.
            for(int j=1;j<count-1;j++){
                if(j==pickup)continue;
                float d=distances[j];
                Sample(d-.9f,out _,out var a);Sample(d+.9f,out _,out var b);
                float curvature=(a-b).magnitude/1.8f;
                float limit=Min(9,Sqrt(2.35f/Max(.01f,curvature)));
                speed[j]=Min(limit,Sqrt(speed[j-1]*speed[j-1]+4*(d-distances[j-1])));
            }
            for(int j=count-2;j>0;j--)
                speed[j]=Min(speed[j],Sqrt(speed[j+1]*speed[j+1]+5.6f*(distances[j+1]-distances[j])));
            for(int j=1;j<count;j++)
                seconds[j]=seconds[j-1]+2*(distances[j]-distances[j-1])/Max(.1f,speed[j]+speed[j-1]);
            PickupTime=seconds[pickup];
            return this;
        }
        internal float MetersAt(float time){
            int j=Array.BinarySearch(seconds,time);
            j=Clamp(j<0?~j:j,1,seconds.Length-1);
            float t=InverseLerp(seconds[j-1],seconds[j],time);
            float v=Lerp(speed[j-1],speed[j],t);
            return distances[j-1]+(speed[j-1]+v)*.5f*t*(seconds[j]-seconds[j-1]);
        }

        internal static SiteRoadRoute Create(Tile[] streets,Vector3 gate,Vector3 inward,int seed,int preferredRoad=-1,TrafficMonitor monitor=null){
            if(streets==null||streets.Length!=Grid.Count)return null;
            if((uint)preferredRoad<streets.Length&&streets[preferredRoad].mapped&&RealRegion.Active)
                return Mapped(streets,gate,inward,seed,preferredRoad,monitor);
            var grid=GridRoute(streets,gate,inward,seed,preferredRoad,monitor);
            if(grid!=null)return grid;
            return RealRegion.Active?Mapped(streets,gate,inward,seed,preferredRoad,monitor):null;
        }

        static bool Road(Tile[] map,int id)=> (uint)id<map.Length && map[id].kind==Kind.Road &&
            !map[id].mapped && map[id].design!=Catalog.Pedestrian && !map[id].submergedRoad;
        static bool Drive(Tile[] map,int id,int dir,TrafficMonitor monitor){
            if(!Road(map,id)||!Curves.Connected(map,id,dir))return false;
            int to=id+Step[dir];
            return Road(map,to)&&Catalog.CanDrive(map[id],map[to],dir)&&
                (monitor==null||!monitor.Restricted||!monitor.Avoid(id)&&!monitor.Avoid(to));
        }

        // Directed states include the arrival heading. Build both forward
        // reachability and its reverse in one bounded local search.
        static List<int> Find(int start,Func<int,IEnumerable<int>> exits,Func<int,bool> near,
            Func<int,float> rank,out int pickup,Func<List<int>,List<int>> turnBack){
            var parent=new Dictionary<int,int>{{start,-1}};
            var reverse=new Dictionary<int,List<int>>();
            var queue=new Queue<int>();queue.Enqueue(start);
            while(queue.Count>0&&parent.Count<1800){
                int here=queue.Dequeue();
                foreach(int next in exits(here)){
                    if(!near(next))continue;
                    if(!reverse.TryGetValue(next,out var list))reverse[next]=list=new List<int>(2);
                    list.Add(here);
                    if(parent.ContainsKey(next))continue;
                    parent.Add(next,here);queue.Enqueue(next);
                }
            }
            var home=new Dictionary<int,int>{{start,-1}};queue.Clear();queue.Enqueue(start);
            while(queue.Count>0){
                int here=queue.Dequeue();
                if(!reverse.TryGetValue(here,out var list))continue;
                foreach(int prev in list)if(!home.ContainsKey(prev)){home.Add(prev,here);queue.Enqueue(prev);}
            }
            var candidates=new List<int>(parent.Keys);candidates.Remove(start);
            var ranks=new Dictionary<int,float>(candidates.Count);
            foreach(int candidate in candidates)ranks.Add(candidate,rank(candidate));
            candidates.Sort((a,b)=>ranks[b].CompareTo(ranks[a]));
            List<int> Out(int target){
                var path=new List<int>();
                for(int k=target;k!=-1;k=parent[k])path.Add(k);
                path.Reverse();return path;
            }
            foreach(int target in candidates){
                if(ranks[target]<16||!home.ContainsKey(target))continue;
                var path=Out(target);pickup=path.Count-1;
                for(int k=home[target];k!=-1;k=home[k])path.Add(k);
                return path;
            }
            foreach(int target in candidates){
                if(ranks[target]<16)break;
                var path=Out(target);int at=path.Count-1;
                var back=turnBack(path);
                if(back==null)continue;
                pickup=at;return back;
            }
            pickup=0;return null;
        }

        static float SourceScore(Tile[] map,int id,int seed){
            int x=id%Grid.N,z=id/Grid.N;float score=0;
            for(int v=Max(0,z-2);v<=Min(Grid.N-1,z+2);v++)
            for(int u=Max(0,x-2);u<=Min(Grid.N-1,x+2);u++){
                ref var t=ref map[Grid.Index(u,v)];
                float bonus=Catalog.Depot(t)?24:t.kind==Kind.Industry?18:0;
                score=Max(score,bonus/(1+Abs(u-x)+Abs(v-z)));
            }
            uint h=unchecked((uint)(id*73856093)^(uint)(seed*19349663));
            return score+(h%1000)*.0008f;
        }

        static SiteRoadRoute GridRoute(Tile[] map,Vector3 gate,Vector3 inward,int seed,int hint,TrafficMonitor monitor){
            bool Connected(int id,int dir)=>Drive(map,id,dir,monitor);
            int gx=RoundToInt(gate.x/Grid.Size),gz=RoundToInt(gate.z/Grid.Size);
            if((uint)hint>=map.Length||Abs(hint%Grid.N-gx)>2||Abs(hint/Grid.N-gz)>2)hint=-1;
            int start=-1;float stage=.5f,best=float.PositiveInfinity;
            for(int z=Max(0,gz-2);z<=Min(Grid.N-1,gz+2);z++)
            for(int x=Max(0,gx-2);x<=Min(Grid.N-1,gx+2);x++){
                int id=Grid.Index(x,z);if(!Road(map,id))continue;
                for(int dir=0;dir<4;dir++){
                    int prev=id-Step[dir];
                    if(!Connected(prev,dir)||!Connected(id,dir)||!TurnRules.Allowed(map[id],dir,dir))continue;
                    for(int j=1;j<10;j++){
                        float t=j*.1f;
                        Curves.Sample(map,id,dir,dir,t,Lane,out var p,out var f);
                        Vector3 delta=p-gate;delta.y=0;
                        if(delta.sqrMagnitude>20*20||Vector3.Dot(delta,inward)>-.75f||Vector3.Dot(delta,f)<2)continue;
                        float along=Vector3.Dot(delta,f),side=Vector3.Dot(-delta,MappedStreets.Right(f));
                        float score=(along-7)*(along-7)*2+delta.sqrMagnitude-along*along;
                        // Prefer the lane nearest the entrance side of the road.
                        if(side<0)score+=12;
                        if((uint)hint<map.Length&&id!=hint)score+=9;
                        if(score>=best)continue;
                        best=score;start=id*4+dir;stage=t;
                    }
                }
            }
            if(start<0)return null;
            int origin=start/4,ox=origin%Grid.N,oz=origin/Grid.N;
            IEnumerable<int> Exits(int state){
                int id=state/4,heading=state&3;
                for(int d=0;d<4;d++){
                    if(d==(heading^2)||state==start&&d!=heading||!TurnRules.Allowed(map[id],heading,d)||!Connected(id,d))continue;
                    yield return (id+Step[d])*4+d;
                }
            }
            bool Near(int s)=>Abs(s/4%Grid.N-ox)<=12&&Abs(s/4/Grid.N-oz)<=12;
            float Rank(int s){
                int id=s/4,dist=Abs(id%Grid.N-ox)+Abs(id/Grid.N-oz);
                return dist<4?0:Min(dist,11)*3+SourceScore(map,id,seed);
            }
            List<int> TurnBack(List<int> path){
                int last=path[^1],id=last/4,h=last&3;
                if(!TurnRules.Allowed(map[id],h,h^2)||!Connected(id,h^2))return null;
                var result=new List<int>(path);
                for(int j=path.Count-2;j>=0;j--){
                    int tile=path[j]/4,back=(path[j+1]&3)^2;
                    int outDir=j>0?(path[j]&3)^2:(start&3)^2;
                    if(!Connected(path[j+1]/4,back)||!TurnRules.Allowed(map[tile],back,outDir))return null;
                    result.Add(tile*4+back);
                }
                int dir=start&3,behind=origin-Step[dir];
                if(!Connected(origin,dir^2)||!Connected(behind,dir)||
                    !TurnRules.Allowed(map[origin],dir^2,dir^2)||!TurnRules.Allowed(map[behind],dir^2,dir))return null;
                result.Add(behind*4+(dir^2));result.Add(start);return result;
            }
            var states=Find(start,Exits,Near,Rank,out int pickup,TurnBack);
            if(states==null)return null;
            var route=new SiteRoadRoute();
            for(int i=0;i<states.Count;i++){
                int id=states[i]/4,enter=states[i]&3;
                route.tiles.Add(id);
                int exit=i+1<states.Count?states[i+1]&3:enter;
                int prev=i>0?states[i-1]&3:states[^2]&3,next=i+2<states.Count?states[i+2]&3:states[1]&3;
                float a=i==0?stage:0,b=i==states.Count-1?stage:1;
                for(int j=0;j<=12;j++){
                    float t=Lerp(a,b,j/12f);
                    Curves.RouteSample(map,id,enter,exit,t,Lane,out var p,out _,0,prev,next);
                    route.Add(p);
                    if(i==pickup&&j==6)route.PickupMeters=route.Length;
                }
            }
            return route.Length>30?route.Schedule():null;
        }

        static SiteRoadRoute Mapped(Tile[] map,Vector3 gate,Vector3 inward,int seed,int hint,TrafficMonitor monitor){
            var graph=MappedStreets.For(RealRegion.Current);
            bool Usable(int edge)=>graph.CanDrive(edge)&&
                (monitor==null||!monitor.Restricted||!monitor.Avoid(graph.spans[edge>>1].tile));
            int gx=Clamp(RoundToInt(gate.x/Grid.Size),0,Grid.N-1);
            int gz=Clamp(RoundToInt(gate.z/Grid.Size),0,Grid.N-1);
            if((uint)hint>=map.Length||Abs(hint%Grid.N-gx)>2||Abs(hint/Grid.N-gz)>2)hint=-1;
            int start=-1;float stage=0,best=float.PositiveInfinity;
            for(int z=Max(0,gz-2);z<=Min(Grid.N-1,gz+2);z++)
            for(int x=Max(0,gx-2);x<=Min(Grid.N-1,gx+2);x++)
            for(int i=graph.streets[Grid.Index(x,z)];i>=0;i=graph.spans[i].link){
                ref var span=ref graph.spans[i];
                if(span.path||span.underpass)continue;
                for(int dir=0;dir<2;dir++){
                    int edge=i*2+dir;if(!Usable(edge))continue;
                    for(int j=1;j<10;j++){
                        float d=span.length*j*.1f;
                        graph.Sample(-1,edge,-1,d,false,0,out var p,out var f);
                        Vector3 delta=p-gate;delta.y=0;
                        if(delta.sqrMagnitude>20*20||Vector3.Dot(delta,inward)>-.75f||Vector3.Dot(delta,f)<2)continue;
                        float along=Vector3.Dot(delta,f),side=Vector3.Dot(-delta,MappedStreets.Right(f));
                        float score=(along-7)*(along-7)*2+delta.sqrMagnitude-along*along+(side*graph.side<0?12:0);
                        if((uint)hint<map.Length&&span.tile!=hint)score+=9;
                        if(score>=best)continue;
                        best=score;start=edge;stage=d;
                    }
                }
            }
            if(start<0)return null;
            Vector3 origin=graph.Origin(start);
            IEnumerable<int> Exits(int e){
                var s=graph.spans[e>>1];
                for(int n=graph.first[e];n>=0;n=graph.next[n]){
                    if((n>>1)==(e>>1)||!Usable(n))continue;
                    var t=graph.spans[n>>1];
                    if(Abs(s.y-t.y)>.25f||t.underpass&&!graph.HasExit(n))continue;
                    yield return n;
                }
            }
            bool Near(int e){
                Vector3 d=graph.Origin(e)-origin;d.y=0;return d.sqrMagnitude<=190*190;
            }
            float Rank(int e){
                ref var s=ref graph.spans[e>>1];
                Vector3 d=graph.Origin(e)-origin;d.y=0;
                float dist=d.magnitude;
                return dist<48?0:Min(dist/5,30)+SourceScore(map,s.tile,seed);
            }
            List<int> TurnBack(List<int> path){
                int last=path[^1];
                if(!Usable(last^1))return null;
                var result=new List<int>(path);
                for(int i=path.Count-1;i>=0;i--){
                    if(!Usable(path[i]^1))return null;
                    result.Add(path[i]^1);
                }
                // Turn on the previous span so the final pose uses the same
                // direction and lane as the gate departure.
                int previous=-1;
                for(int e=graph.first[start^1];e>=0;e=graph.next[e]){
                    if((e>>1)==(start>>1)||!Usable(e)||!Usable(e^1))continue;
                    if(Abs(graph.spans[e>>1].y-graph.spans[start>>1].y)>.25f)continue;
                    previous=e;break;
                }
                if(previous<0)return null;
                result.Add(previous);result.Add(previous^1);result.Add(start);return result;
            }
            var edges=Find(start,Exits,Near,Rank,out int pickup,TurnBack);
            if(edges==null)return null;
            var route=new SiteRoadRoute();
            for(int i=0;i<edges.Count;i++){
                int edge=edges[i],prev=i>0?edges[i-1]:edges.Count>2?edges[^2]:-1;
                int next=i+1<edges.Count?edges[i+1]:edges.Count>2?edges[1]:-1;
                route.tiles.Add(graph.spans[edge>>1].tile);
                float len=graph.spans[edge>>1].length;
                float a=i==0?stage:0,b=i==edges.Count-1?stage:len;
                int steps=Max(2,CeilToInt((b-a)/.75f));
                for(int j=0;j<=steps;j++){
                    graph.Sample(prev,edge,next,Lerp(a,b,j/(float)steps),false,0,out var p,out _);
                    route.Add(p);
                    if(i==pickup&&j==steps/2)route.PickupMeters=route.Length;
                }
            }
            return route.Length>30?route.Schedule():null;
        }
    }
}
