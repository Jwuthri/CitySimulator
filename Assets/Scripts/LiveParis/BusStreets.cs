using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.MappedStreets;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class HeavyRoads
    {
        // A bounded directed search to the next shape anchor. Several lines
        // often share a corridor. Reuse the checked turns between searches.
        readonly List<(float priority,int edge)> heap=new();
        readonly Dictionary<int,(float g,int parent)> cost=new();
        readonly List<int> reverse=new();
        void Push(int e,float p){
            int i=heap.Count;
            heap.Add(default);
            while(i>0){
                int parent=(i-1)/2;
                if(heap[parent].priority<=p)break;
                heap[i]=heap[parent];i=parent;
            }
            heap[i]=(p,e);
        }
        (float priority,int edge) Pop(){
            var top=heap[0];var tail=heap[^1];heap.RemoveAt(heap.Count-1);
            if(heap.Count==0)return top;
            int i=0;
            while(2*i+1<heap.Count){
                int j=2*i+1;
                if(j+1<heap.Count&&heap[j+1].priority<heap[j].priority)j++;
                if(tail.priority<=heap[j].priority)break;
                heap[i]=heap[j];i=j;
            }
            heap[i]=tail;
            return top;
        }
        bool BusEdge(int e,int prev){
            ref var s=ref map.spans[e>>1];
            if(s.underpass||!map.CanDrive(e)||!life.LegalTurn(e,prev))return false;
            return prev<0||Abs(s.y-map.spans[prev>>1].y)<=.25f&&Vector3.Dot(map.Dir(e),map.Dir(prev))>-.72f;
        }
        // Only follow tunnel links supplied by the survey topology. Never
        // use a proximity join to jump between the deck and the road below.
        bool CoachLane(int e,int prev){
            ref var s=ref map.spans[e>>1];
            if(!s.underpass)return BusEdge(e,prev);
            return region.world==11&&s.half>=2.5f&&map.CanDrive(e)&&map.HasExit(e)
                &&life.LegalTurn(e,prev)&&(prev<0||Vector3.Dot(map.Dir(e),map.Dir(prev))>0);
        }
        bool Daylight(int e)=>!map.spans[e>>1].underpass&&Open(coach,network.poses[e]);
        static float Distance(Vector3 a,Vector3 b){
            float x=a.x-b.x,z=a.z-b.z;
            return Sqrt(x*x+z*z);
        }
        // Tiny split edges sometimes leave no room for the wheelbase between
        // two junctions. Check one continuous steering curve across the split.
        // Require real paved road under each sample, never bridge open space.
        readonly Dictionary<(int,bool,bool),List<int>> repairs=new();
        readonly Course probe=new();
        bool Pavement(Vector3 p,Vector3 forward){
            int tile=TileAt(p),x=tile%Grid.N,z=tile/Grid.N;
            for(int v=Max(0,z-1);v<=Min(Grid.N-1,z+1);v++)
            for(int u=Max(0,x-1);u<=Min(Grid.N-1,x+1);u++)
            for(int k=map.streets[Grid.Index(u,v)];k>=0;k=map.spans[k].link){
                ref var s=ref map.spans[k];
                if(s.path||s.underpass)continue;
                float a=Clamp(Vector3.Dot(p-s.origin,s.dir),0,s.length);
                if(Abs(s.y+Lerp(s.rise,s.fall,a/s.length)-p.y)>.6f)continue;
                if(Distance(p,s.origin+s.dir*a)>s.half+.15f)continue;
                if(s.oneWay*Vector3.Dot(forward,s.dir)<-.4f)continue;
                return true;
            }
            return false;
        }
        internal List<int> TruckContinuations(int e)=>Joins(e,truck);
        List<int> Joins(int start,Body body,bool incoming=false){
            if(repairs.TryGetValue((start,body.bus,incoming),out var result))return result;
            repairs[(start,body.bus,incoming)]=result=new();
            var a=Station(body,start);
            int tile=TileAt(a.p),x=tile%Grid.N,z=tile/Grid.N;
            // A divided Dubai interchange may have several short splits
            // before the next legal lane. Keep the pavement and sweep tests.
            bool ramp=body.bus&&region.world==11;
            bool roof=Covered(a.p);
            float reach=ramp?50:roof?45:32;
            int radius=ramp?4:roof?3:2;
            for(int v=Max(0,z-radius);v<=Min(Grid.N-1,z+radius);v++)
            for(int u=Max(0,x-radius);u<=Min(Grid.N-1,x+radius);u++)
            for(int k=map.streets[Grid.Index(u,v)];k>=0;k=map.spans[k].link){
                for(int j=k*2;j<k*2+2;j++){
                    int from=incoming?j:start,to=incoming?start:j;
                    if(!BusEdge(j,-1)||!BusEdge(to,from))continue;
                    var d=map.Origin(j)+map.Dir(j)*(map.spans[k].length*.5f)-a.p;
                    if(d.sqrMagnitude>reach*reach||Vector3.Dot(a.f+map.Dir(j),incoming?-d:d)<d.magnitude*.92f)continue;
                    var b=Station(body,j);
                    if(b.f==default||Abs(a.p.y-b.p.y)>Max(.65f,Distance(a.p,b.p)*.07f)||!Link(body,from,to))continue;
                    Start(body,from,probe);Link(body,from,to,probe);
                    bool paved=true;
                    for(float m=1;m<probe.Length;m+=1.6f){
                        var q=probe.At(m);
                        if(!Pavement(q.p,q.f)){paved=false;break;}
                    }
                    // Small seams between two co-linear bridge sections
                    // are sometimes absent from the road paint layer.
                    if(!paved&&map.spans[start>>1].y>.14f&&map.spans[k].y>.14f&&
                       Vector3.Dot(a.f,b.f)>.99f&&Abs(Vector3.Dot(Right(a.f),b.p-a.p))<.65f&&
                       Distance(a.p,b.p)<19&&Abs(a.p.y-b.p.y)<.35f)paved=true;
                    if(paved)result.Add(j);
                }
            }
            return result;
        }
        // The bus graph has a vertex per directed lane, including heading.
        // Compute its connected components once, before choosing stop anchors.
        // An individual movement must be legal and clear in its own direction.
        sealed class CoachGraph
        {
            internal readonly List<(int to,float metres)>[] next;
            internal List<(int to,float metres)>[] incoming;
            internal readonly Pose[] poses;
            internal readonly int[] component;
            internal readonly List<int> sizes=new(){0};
            internal CoachGraph(int n){
                next=new List<(int,float)>[n];poses=new Pose[n];component=new int[n];
            }
            internal void Components(){
                // Iterative Kosaraju. A main avenue can be thousands of edges long.
                int n=next.Length;
                var previous=new List<int>[n];
                for(int e=0;e<n;e++)if(next[e]!=null)
                    foreach(var link in next[e])(previous[link.to]??=new()).Add(e);
                var seen=new bool[n];var order=new List<int>();
                var todo=new Stack<int>();
                for(int root=0;root<n;root++){
                    if(seen[root]||next[root]==null)continue;
                    todo.Push(root);
                    while(todo.Count>0){
                        int e=todo.Pop();
                        if(e<0){order.Add(~e);continue;}
                        if(seen[e])continue;
                        seen[e]=true;todo.Push(~e);
                        if(next[e]!=null)foreach(var link in next[e])if(!seen[link.to])todo.Push(link.to);
                    }
                }
                for(int k=order.Count-1;k>=0;k--){
                    int root=order[k];
                    if(component[root]!=0)continue;
                    int id=sizes.Count,count=0;
                    todo.Push(root);
                    while(todo.Count>0){
                        int e=todo.Pop();
                        if(component[e]!=0)continue;
                        component[e]=id;count++;
                        if(previous[e]!=null)foreach(int j in previous[e])if(component[j]==0)todo.Push(j);
                    }
                    sizes.Add(count);
                }
            }
        }
        CoachGraph network;
        internal HeavyRoads WithCoachGraph(){
            var search=Fork();
            var g=new CoachGraph(map.first.Length);
            // The native NYC crash occurred inside Station during parallel
            // graph construction. Keep that map on its loading thread.
            int workers=region.world==7?1:7;
            void BuildLanes(int k){
                var local=Fork();
                int n=map.first.Length;
                for(int e=n*k/workers;e<n*(k+1)/workers;e++){
                    if(!CoachLane(e,-1))continue;
                    var a=g.poses[e]=local.Station(coach,e);
                    if(a.f==default)continue;
                    var row=g.next[e]=new();
                    for(int j=map.first[e];j>=0;j=map.next[j]){
                        if(!CoachLane(j,e)||!local.Link(coach,e,j))continue;
                        var b=local.Station(coach,j);
                        float penalty=5*(1-Vector3.Dot(a.f,b.f));
                        row.Add((j,Distance(a.p,b.p)*(1+.18f*Max(0,3.7f-map.spans[j>>1].half))+penalty));
                    }
                    if(map.spans[e>>1].underpass)continue;
                    foreach(int j in local.Joins(e,coach)){
                        var b=local.Station(coach,j);
                        row.Add((j,Distance(a.p,b.p)+12+10*(1-Vector3.Dot(a.f,b.f))));
                    }
                }
            }
            if(!ReadSurvey(g)){
                if(workers==1){
                    g=new CoachGraph(map.first.Length);
                    BuildLanes(0);
                }else System.Threading.Tasks.Parallel.For(0,workers,BuildLanes);
            }
            ExportSurvey(g);
            g.Components();
            if(region.world==11){
                g.incoming=new List<(int,float)>[g.next.Length];
                for(int e=0;e<g.next.Length;e++)if(g.next[e]!=null)
                    foreach(var arc in g.next[e])(g.incoming[arc.to]??=new()).Add((e,arc.metres));
            }
            search.network=g;
            return search;
        }

        // Pick a component which can serve both ends and the interior of the
        // source shape. This also works on islands with their own bus network.
        readonly Dictionary<int,float> scores=new(),nearest=new();
        int Nearest(Vector3 goal,Vector3 dir,int component,bool daylight){
            int tile=TileAt(goal),x=tile%Grid.N,z=tile/Grid.N;
            float best=component==0?160:float.MaxValue;
            int pick=-1;
            for(int ring=0;ring<Grid.N&&ring*16<best+32;ring++)
            for(int v=Max(0,z-ring);v<=Min(Grid.N-1,z+ring);v++)
            for(int u=Max(0,x-ring);u<=Min(Grid.N-1,x+ring);u++){
                if(Max(Abs(u-x),Abs(v-z))!=ring)continue;
                for(int k=map.streets[Grid.Index(u,v)];k>=0;k=map.spans[k].link)
                for(int e=k*2;e<k*2+2;e++){
                    int group=network.component[e];
                    if(group==0||component!=0&&group!=component||network.sizes[group]<3)continue;
                    var q=network.poses[e];
                    float score=Distance(goal,q.p)+15*(1-Vector3.Dot(q.f,dir))+Max(0,3.6f-map.spans[k].half)*3;
                    if(component==0){
                        if(score<160&&(!nearest.TryGetValue(group,out float prev)||score<prev))nearest[group]=score;
                    }else if(score<best&&(!daylight||Daylight(e))){
                        best=score;pick=e;
                    }
                }
            }
            return pick;
        }
        int Corridor(ParisTransit.Path path,float start,float end){
            scores.Clear();
            int n=Clamp(CeilToInt((end-start)/300),2,40);
            for(int j=0;j<=n;j++){
                float m=Lerp(start,end,j/(float)n);
                nearest.Clear();Nearest(path.Point(m),path.Tangent(m,16),0,false);
                foreach(var item in nearest){
                    scores.TryGetValue(item.Key,out float v);
                    scores[item.Key]=v+(160-item.Value)*Min(1f,network.sizes[item.Key]*14f/(end-start));
                }
            }
            int component=0;float best=-1;
            foreach(var score in scores)if(score.Value>best){component=score.Key;best=score.Value;}
            if(component==0){
                for(int k=1;k<network.sizes.Count;k++)
                    if(network.sizes[k]>network.sizes[component])component=k;
            }
            return component;
        }
        // Stop near an anchor if it lies inside a block or on the wrong side
        // of a one-way pair. A full search can always reach the chosen lane.
        int Connect(int start,int target,Vector3 goal,Vector3 heading,bool last,List<int> path,bool local=false){
            heap.Clear();cost.Clear();
            Push(start,0);cost[start]=(0,-1);
            int component=network.component[start],found=start;
            float best=float.MaxValue;
            float initial=Distance(network.poses[start].p,goal);
            float tolerance=Distance(network.poses[target].p,goal)+42;
            for(int n=0;heap.Count>0;n++){
                var (priority,e)=Pop();
                var q=network.poses[e];float d=Distance(q.p,goal);
                float g=cost[e].g;
                if(priority>g+1.22f*d+.2f)continue;
                if(e!=start&&(!last||Daylight(e))){
                    float quality=d+12*(1-Vector3.Dot(q.f,heading))+(local?.44f:.08f)*g;
                    if(quality<best){best=quality;found=e;}
                    if(e==target){if(!local)found=e;break;}
                    if(local&&g>initial*1.3f+75&&priority>initial+80)break;
                    if(d<10&&Vector3.Dot(q.f,heading)>.55f)break;
                    if(found!=start&&priority>initial+best+100&&Distance(network.poses[found].p,goal)<tolerance)break;
                }
                if(n>480&&found!=start&&Distance(network.poses[found].p,goal)<tolerance)break;
                foreach(var link in network.next[e]){
                    int j=link.to;
                    if(network.component[j]!=component)continue;
                    float via=g+link.metres;
                    if(cost.TryGetValue(j,out var old)&&old.g<=via)continue;
                    cost[j]=(via,e);
                    Push(j,via+1.22f*Distance(network.poses[j].p,goal));
                }
            }
            if(found==start)return start;
            reverse.Clear();
            for(int j=found;j!=start;j=cost[j].parent)reverse.Add(j);
            for(int j=reverse.Count-1;j>=0;j--)path.Add(reverse[j]);
            return found;
        }
        static bool InCity(Vector3 p)=>p.x>=-4&&p.z>=-4&&p.x<=8196&&p.z<=8196;
        internal int busPaths,matchedPaths,busLinks,misses;
        // Preserve the original distance axis, including all scheduled calls.
        // Only the portion passing through this survey needs street matching.
        internal void Match(ParisTransit.Path path){
            float start=float.MaxValue,end=-1;
            List<(float exit,float entry)> excursions=null;
            for(int i=1;i<path.points.Length;i++){
                var a=path.points[i-1];var b=path.points[i];
                if(Max(a.x,b.x)<-4||Max(a.z,b.z)<-4||Min(a.x,b.x)>8196||Min(a.z,b.z)>8196)continue;
                // Clip exactly at the survey boundary, including a short
                // corner crossing with neither endpoint inside the city.
                float lo=0,hi=1;
                bool Axis(float origin,float delta){
                    if(Abs(delta)<1e-6f)return origin>=-4&&origin<=8196;
                    float u=(-4-origin)/delta,v=(8196-origin)/delta;
                    lo=Max(lo,Min(u,v));hi=Min(hi,Max(u,v));
                    return hi>=lo;
                }
                if(!Axis(a.x,b.x-a.x)||!Axis(a.z,b.z-a.z))continue;
                float entry=Lerp(path.length[i-1],path.length[i],lo);
                if(region.world==11&&end>=0&&entry-end>70)
                    (excursions??=new()).Add((end,entry));
                start=Min(start,entry);
                end=Max(end,Lerp(path.length[i-1],path.length[i],hi));
            }
            if(end<=start)return;
            busPaths++;path.surveyStart=start;path.surveyEnd=end;
            // GTFS can cover an entire region. Keep the original running
            // times and outside geometry separate from the playable road run.
            int group=Corridor(path,start,end);
            var best=Resolve(path,start,end,group,110);
            // Re-evaluate difficult shapes at a longer spacing. A short
            // anchor inside an intersection can otherwise force a complete
            // circuit of a one-way block. Compare the actual timed positions.
            if(best.error>48){
                var alternative=Resolve(path,start,end,group,310);
                if(alternative.error<best.error)best=alternative;
            }
            if(best.error>120&&end-start>600){
                var alternative=Resolve(path,start,end,group,640);
                if(alternative.error<best.error)best=alternative;
            }
            if(best.course.Length>1.45f*(end-start)+100){
                // A geographically closer path is sometimes a repeated
                // circuit of the same ramps. Cost distance as well as drift.
                var alternative=Resolve(path,start,end,group,240,true);
                if(alternative.error<best.error)best=alternative;
            }
            if(region.world==11&&best.error>20){
                var track=TrackShape(path,start,end,false);
                if(track.course!=null&&track.error<best.error)best=track;
                if(best.error>55){
                    var back=TrackShape(path,start,end,true);
                    if(back.course!=null&&back.error<best.error)best=back;
                }
            }
            // A regional service may leave the map and enter again. Match
            // both drives independently only if they reach the actual edge.
            if(excursions!=null&&best.error>35&&TryExcursions(path,start,end,excursions,best.error))return;
            if(region.world==11&&best.error>35){
                var direct=FitDrive(path,start,end,best.error);
                if(direct.course!=null&&direct.error<best.error)best=direct;
            }
            busLinks+=best.links;
            path.sourcePoints=path.points;path.sourceLength=path.length;
            path.points=best.course.points.ToArray();path.length=best.timing;
            path.bearing=best.course.heading.ToArray();matchedPaths++;
        }
        // GTFS centre lines and individual carriageways intersect the city
        // limits at different distances along a shallow-angle interchange.
        // Preserve a tight perpendicular bound and require the correct heading.
        // A return ramp can feed a parallel carriageway up to one
        // interchange away. Only extend the search at the actual map edge.
        const float MaxCrossingOffset=225;
        static bool Crossing(Vector3 p,Vector3 forward,Vector3 reported,bool entry){
            if(Distance(p,reported)<=25)return true;
            if(Distance(p,reported)>MaxCrossingOffset)return false;
            float sign=entry?-1:1;
            return reported.x>8195&&p.x>8162&&forward.x*sign>.025f
                ||reported.x< -3&&p.x<14&&forward.x*sign<-.025f
                ||reported.z>8195&&p.z>8162&&forward.z*sign>.025f
                ||reported.z< -3&&p.z<14&&forward.z*sign<-.025f;
        }
        // A single spacing can miss the approach to a short slip lane.
        // Keep the candidate with the lowest timed positional error.
        (Course course,float[] timing,int links,float error) FitDrive(ParisTransit.Path path,float a,float b,float limit){
            var best=FollowCorridor(path,a,b);
            if(best.course!=null)limit=Min(limit,best.error);
            foreach(int step in new[]{32,98}){
                if(limit<=35)break;
                for(int i=0;i<2;i++){
                    var choice=TrackShape(path,a,b,i==1,true,step);
                    if(choice.course==null||choice.error>=limit)continue;
                    best=choice;limit=best.error;
                }
            }
            return best;
        }
        bool TryExcursions(ParisTransit.Path path,float start,float end,
            List<(float exit,float entry)> excursions,float baseline){
            var points=new List<Vector3>();
            var heading=new List<Vector3>();
            var times=new List<float>();
            float a=start,sum=0,weight=0;
            int links=0;
            for(int i=0;i<=excursions.Count;i++){
                float b=i==excursions.Count?end:excursions[i].exit;
                if(b-a<12)return false;
                var best=TrackShape(path,a,b,false,true);
                var back=TrackShape(path,a,b,true,true);
                if(back.course!=null&&(best.course==null||back.error<best.error))best=back;
                if(best.course==null||best.error>35){
                    var direct=FitDrive(path,a,b,best.course==null?float.MaxValue:best.error);
                    if(direct.course!=null&&(best.course==null||direct.error<best.error))best=direct;
                }
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"-heavyQA")>=0)
                    Debug.Log($"Bus section {path.line.name} {a:F0}-{b:F0} fit={best.course!=null} score={best.error:F1}");
                if(best.course==null)return false;
                points.AddRange(best.course.points);
                heading.AddRange(best.course.heading);
                times.AddRange(best.timing);
                sum+=best.error*(b-a);weight+=b-a;
                links+=best.links;
                if(i<excursions.Count)a=excursions[i].entry;
            }
            if(sum>=baseline*weight)return false;
            path.sourcePoints=path.points;path.sourceLength=path.length;
            path.excursions=excursions;
            path.points=points.ToArray();path.length=times.ToArray();
            path.bearing=heading.ToArray();matchedPaths++;busLinks+=links;
            return true;
        }
        (Course course,float[] timing,int links,float error) Resolve(ParisTransit.Path path,
            float start,float end,int group,int spacing,bool local=false){
            var anchors=new List<float>();
            for(float m=start;;){
                if(m==start||m==end||InCity(path.Point(m)))anchors.Add(m);
                if(m>=end)break;
                float next=Min(end,m+spacing);
                var heading=path.Tangent(m,17);
                for(float t=m+30;spacing<=110&&t<next;t+=30)
                    if(Vector3.Dot(heading,path.Tangent(t,12))<.80f){next=t;break;}
                m=next;
            }
            int first=Nearest(path.Point(start),path.Tangent(start,17),group,true);
            if(first<0)throw new InvalidOperationException("No reachable bus entry");
            var road=new List<int>{first};
            var fixedAt=new List<(int index,float m)>{(0,start)};
            var trial=new List<int>();
            float Length(List<int> chain,int i){
                float d=0;
                for(int j=i+1;j<chain.Count;j++)d+=Distance(network.poses[chain[j-1]].p,network.poses[chain[j]].p);
                return d;
            }
            for(int aim=1;aim<anchors.Count;aim++){
                float m=anchors[aim];
                bool last=aim==anchors.Count-1;
                var goal=path.Point(m);var heading=path.Tangent(m,17);
                int target=Nearest(goal,heading,group,last);
                int from=road[^1];
                if(target==from&&(!last||road.Count>1&&Daylight(from)))continue;
                int reached=Connect(from,target,goal,heading,last,road,local);
                if(reached==from)continue;
                // Undo an early commitment to the wrong branch of a one-way
                // pair. A later anchor often disambiguates a fork. Compare
                // both paths over the same distance, preserving prior calls.
                float extra=Length(road,fixedAt[^1].index);
                float error=Distance(network.poses[reached].p,goal);
                if(extra>(m-fixedAt[^1].m)*1.65f+44||error>42){
                    int anchor=Max(0,fixedAt.Count-5);
                    while(anchor+1<fixedAt.Count&&m-fixedAt[anchor].m>330)anchor++;
                    int cut=fixedAt[anchor].index;
                    if(anchor<fixedAt.Count-1){
                        trial.Clear();trial.Add(road[cut]);
                        int alt=Connect(road[cut],target,goal,heading,last,trial,local);
                        float shorter=Length(trial,0);
                        if(alt!=road[cut]&&shorter>=(m-fixedAt[anchor].m)*.45f&&shorter+2*Distance(network.poses[alt].p,goal)+38<Length(road,cut)+2*error){
                            road.RemoveRange(cut,road.Count-cut);
                            road.AddRange(trial);
                            fixedAt.RemoveRange(anchor+1,fixedAt.Count-anchor-1);
                            extra=shorter;
                        }
                    }
                    // Try the next shape point before accepting a circuit
                    // around a block just to visit a single bad anchor.
                    if(!last&&extra>1.9f*(m-fixedAt[^1].m)+90&&m-fixedAt[^1].m<320){
                        int keep=fixedAt[^1].index+1;
                        road.RemoveRange(keep,road.Count-keep);continue;
                    }
                }
                fixedAt.Add((road.Count-1,m));
            }
            if(road.Count<2)throw new InvalidOperationException("No moving road segment");
            return Timed(path,start,end,road,fixedAt,spacing==110?2.2f:3.3f);
        }
        // Dubai has long divided highways that leave the survey. A one-way
        // entry or exit need not belong to the same cycle as the city centre.
        // Keep competing approaches until later shape samples resolve forks.
        // Recover when the local beam runs out of candidates around a
        // long ramp. Search the complete directed corridor, penalizing
        // distance from the published shape and opposing directions.
        (Course course,float[] timing,int links,float error) FollowCorridor(
            ParisTransit.Path path,float start,float end){
            var from=path.Point(start);var to=path.Point(end);
            int count=CeilToInt((end-start)/16);
            var samples=new Vector3[count+1];
            var headings=new Vector3[count+1];
            var tiles=new Dictionary<int,List<int>>();
            int Cell(Vector3 p)=>FloorToInt(p.x/128)+256*FloorToInt(p.z/128);
            for(int i=0;i<=count;i++){
                float at=Lerp(start,end,i/(float)count);
                var p=samples[i]=path.Point(at);
                headings[i]=path.Tangent(at,10);
                for(int x=-2;x<=2;x++)for(int z=-2;z<=2;z++){
                    int cell=Cell(p)+x+256*z;
                    if(!tiles.TryGetValue(cell,out var ids))tiles[cell]=ids=new();
                    ids.Add(i);
                }
            }
            var projections=new Dictionary<int,(float deviation,int sample)>();
            (float deviation,int sample) Project(int e){
                if(projections.TryGetValue(e,out var old))return old;
                var q=network.poses[e];
                float best=265;int sample=-1;
                if(tiles.TryGetValue(Cell(q.p),out var ids))foreach(int i in ids){
                    float d=Distance(q.p,samples[i])+20*(1-Vector3.Dot(q.f,headings[i]));
                    if(d<best){best=d;sample=i;}
                }
                return projections[e]=(best,sample);
            }
            heap.Clear();cost.Clear();
            for(int e=0;e<network.next.Length;e++){
                if(network.next[e]==null)continue;
                var q=network.poses[e];
                float d=Distance(q.p,from);
                if(d>(start>path.surveyStart?MaxCrossingOffset:160)||!Daylight(e)||start>path.surveyStart&&!Crossing(q.p,q.f,from,true))continue;
                float price=10*d+50*(1-Vector3.Dot(q.f,headings[0]));
                cost[e]=(price,-1);Push(e,price);
            }
            float winner=float.MaxValue;int finish=-1;
            while(heap.Count>0){
                var (g,e)=Pop();
                if(g>=winner)break;
                if(cost[e].g!=g)continue;
                var q=network.poses[e];
                float d=Distance(q.p,to);
                if(cost[e].parent>=0&&d<(end<path.surveyEnd?MaxCrossingOffset:160)&&Daylight(e)&&
                    (end==path.surveyEnd||Crossing(q.p,q.f,to,false))){
                    float price=g+10*d+50*(1-Vector3.Dot(q.f,headings[count]));
                    if(price<winner){winner=price;finish=e;}
                }
                foreach(var arc in network.next[e]){
                    var next=Project(arc.to);
                    if(next.sample<0)continue;
                    float price=g+arc.metres*(1+next.deviation*next.deviation/900);
                    if(cost.TryGetValue(arc.to,out var prior)&&prior.g<=price)continue;
                    cost[arc.to]=(price,e);Push(arc.to,price);
                }
            }
            if(finish<0)return default;
            var road=new List<int>();
            for(int e=finish;e>=0;e=cost[e].parent)road.Add(e);
            road.Reverse();
            var anchors=new List<(int,float)>{(0,start)};
            for(int i=1;i<road.Count-1;i++){
                var m=Project(road[i]);
                float at=Lerp(start,end,m.sample/(float)count);
                if(m.deviation<55&&at>anchors[^1].Item2+32&&at<end-24)anchors.Add((i,at));
            }
            anchors.Add((road.Count-1,end));
            return Timed(path,start,end,road,anchors,3);
        }
        sealed class Trace
        {
            internal int edge;
            internal Trace previous;
            internal float price,run,at;
        }
        (Course course,float[] timing,int links,float error) TrackShape(ParisTransit.Path path,float start,float end,bool backwards,bool boundaries=false,int spacing=55){
            var graph=backwards?network.incoming:network.next;
            var choices=new List<Trace>();
            var fronts=new Dictionary<int,Trace>();
            float first=backwards?end:start,last=backwards?start:end;
            var origin=path.Point(first);
            var dir=path.Tangent(first,20);
            for(int e=0;e<graph.Length;e++){
                if(graph[e]==null||graph[e].Count==0)continue;
                var q=network.poses[e];
                float d=Distance(q.p,origin);
                if(boundaries&&first!=path.surveyStart&&first!=path.surveyEnd&&!Crossing(q.p,q.f,origin,!backwards))continue;
                if(d<(spacing==55?450:boundaries?MaxCrossingOffset:170)&&Daylight(e))
                    choices.Add(new Trace{edge=e,price=d*2+35*(1-Vector3.Dot(q.f,dir)),at=first});
            }
            int count=Max(1,CeilToInt((end-start)/spacing));
            float step=(end-start)/count;
            for(int i=1;i<=count;i++){
                if(choices.Count==0)return default;
                choices.Sort((a,b)=>a.price.CompareTo(b.price));
                heap.Clear();fronts.Clear();
                float at=Lerp(first,last,i/(float)count);
                var goal=path.Point(at);
                var heading=path.Tangent(at,20);
                void Advance(Trace source,float basePrice,float run){
                    if(graph[source.edge]==null)return;
                    foreach(var arc in graph[source.edge]){
                        var q=network.poses[arc.to];
                        float travel=run+Distance(network.poses[source.edge].p,q.p);
                        if(travel>step*2.7f+32)continue;
                        float price=basePrice+.34f*arc.metres;
                        if(fronts.TryGetValue(arc.to,out var prior)&&prior.price<=price)continue;
                        fronts[arc.to]=new Trace{previous=source,edge=arc.to,price=price,run=travel,at=at};
                        Push(arc.to,price);
                    }
                }
                for(int j=0;j<Min(128,choices.Count);j++)
                    Advance(choices[j],choices[j].price-choices[0].price,0);
                while(heap.Count>0){
                    var hit=Pop();
                    var node=fronts[hit.edge];
                    if(node.price==hit.priority)Advance(node,node.price,node.run);
                }
                choices.Clear();
                foreach(var node in fronts.Values){
                    var q=network.poses[node.edge];
                    if(i==count&&!Daylight(node.edge))continue;
                    float diff=Distance(goal,q.p);
                    if(boundaries&&i==count&&last!=path.surveyStart&&last!=path.surveyEnd&&!Crossing(q.p,q.f,goal,backwards))continue;
                    if(spacing!=55&&i==count)node.price+=diff*4;
                    node.price+=Min(diff,240)+.22f*diff+1.35f*Abs(step-node.run)+20*(1-Vector3.Dot(q.f,heading));
                    choices.Add(node);
                }
            }
            if(choices.Count==0)return default;
            choices.Sort((a,b)=>a.price.CompareTo(b.price));
            var chain=new List<Trace>();
            for(var node=choices[0];node!=null;node=node.previous)chain.Add(node);
            if(!backwards)chain.Reverse();
            var road=new List<int>();
            var fixedAt=new List<(int index,float m)>();
            for(int k=0;k<chain.Count;k++){
                road.Add(chain[k].edge);
                if(backwards?k==0||chain[k].at!=chain[k-1].at:k==chain.Count-1||chain[k].at!=chain[k+1].at)
                    fixedAt.Add((k,chain[k].at));
            }
            return Timed(path,start,end,road,fixedAt,3);
        }
        (Course course,float[] timing,int links,float error) Timed(ParisTransit.Path path,
            float start,float end,List<int> road,List<(int index,float m)> fixedAt,float limit){
            // A timetable has its own distance axis. Keep that axis continuous,
            // including the very first and last call. Prevent a short source
            // interval from absorbing an entire detour around a one-way block.
            fixedAt[^1]=(road.Count-1,end);
            var course=new Course();
            var knots=new List<int>{0};
            Start(coach,road[0],course);
            for(int k=1;k<fixedAt.Count;k++){
                for(int j=fixedAt[k-1].index+1;j<=fixedAt[k].index;j++){
                    if(!Link(coach,road[j-1],road[j],course))throw new InvalidOperationException("Stale steering link");
                }
                knots.Add(course.points.Count-1);
            }
            var timing=new float[course.points.Count];
            timing[0]=start;
            float scale=Max(limit,course.Length/(end-start)*1.1f);
            for(int i=1;i<knots.Count;i++){
                int lo=knots[i-1],hi=knots[i];
                float a=course.metres[lo],b=course.metres[hi];
                float min=timing[lo]+(b-a)/scale,max=end-(course.Length-b)/scale;
                float until=i==knots.Count-1?end:Clamp(fixedAt[i].m,min,max);
                for(int k=lo+1;k<=hi;k++)
                    timing[k]=Lerp(timing[lo],until,InverseLerp(a,b,course.metres[k]));
                timing[hi]=until;
            }
            // Long regional trips can lose precision to float rounding.
            for(int k=1;k<timing.Length-1;k++)timing[k]=Max(timing[k],timing[k-1]+.02f);
            for(int k=timing.Length-2;k>0;k--)timing[k]=Min(timing[k],timing[k+1]-.02f);
            float cost=0;int samples=0;
            for(float m=start;m<=end;m+=40){
                var target=path.Point(m);
                if(!InCity(target))continue;
                int i=Array.BinarySearch(timing,m);
                i=Clamp(i>=0?i:~i,1,timing.Length-1);
                var position=Vector3.Lerp(course.points[i-1],course.points[i],InverseLerp(timing[i-1],timing[i],m));
                cost+=Distance(target,position);samples++;
            }
            float ratio=course.Length/(end-start);
            float penalty=Max(0,.72f-ratio)*900+Max(0,ratio-1.35f)*420
                +Max(0,ratio-2)*1250;
            return (course,timing,road.Count-1,cost/Max(1,samples)+penalty);
        }
    }
}
