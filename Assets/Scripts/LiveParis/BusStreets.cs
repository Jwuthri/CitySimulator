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
        static float Distance(Vector3 a,Vector3 b){
            float x=a.x-b.x,z=a.z-b.z;
            return Sqrt(x*x+z*z);
        }
        int Begin(Vector3 target,Vector3 dir,HashSet<int> skip){
            int tile=TileAt(target),x=tile%Grid.N,z=tile/Grid.N;
            float best=240;int edge=-1;
            for(int ring=0;ring<=15&&ring*16<best+16;ring++)
            for(int v=Max(0,z-ring);v<=Min(Grid.N-1,z+ring);v++)
            for(int u=Max(0,x-ring);u<=Min(Grid.N-1,x+ring);u++){
                if(Max(Abs(u-x),Abs(v-z))!=ring)continue;
                for(int k=map.streets[Grid.Index(u,v)];k>=0;k=map.spans[k].link){
                    for(int e=k*2;e<k*2+2;e++){
                        if(!BusEdge(e,-1)||skip.Contains(e))continue;
                        float score=Distance(target,map.Origin(e)+map.Dir(e)*(map.spans[k].length*.5f))
                            +17*(1-Vector3.Dot(dir,map.Dir(e)))+Max(0,3.5f-map.spans[k].half)*3;
                        if(score>=best)continue;
                        for(int j=map.first[e];j>=0;j=map.next[j]){
                            if(!BusEdge(j,e)||!Link(coach,e,j)||!Open(coach,Station(coach,e)))continue;
                            edge=e;best=score;break;
                        }
                    }
                }
            }
            return edge;
        }
        // Tiny split edges sometimes leave no room for the wheelbase between
        // two junctions. Check one continuous steering curve across the split.
        // Require real paved road under each sample, never bridge open space.
        readonly Dictionary<int,List<int>> repairs=new();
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
        List<int> Joins(int start){
            if(repairs.TryGetValue(start,out var result))return result;
            repairs[start]=result=new();
            var a=Station(coach,start);
            int tile=TileAt(a.p),x=tile%Grid.N,z=tile/Grid.N;
            for(int v=Max(0,z-2);v<=Min(Grid.N-1,z+2);v++)
            for(int u=Max(0,x-2);u<=Min(Grid.N-1,x+2);u++)
            for(int k=map.streets[Grid.Index(u,v)];k>=0;k=map.spans[k].link){
                for(int j=k*2;j<k*2+2;j++){
                    if(!BusEdge(j,start))continue;
                    var d=map.Origin(j)+map.Dir(j)*(map.spans[k].length*.5f)-a.p;
                    if(d.sqrMagnitude>29*29||Vector3.Dot(a.f+map.Dir(j),d)<d.magnitude*1.18f)continue;
                    var b=Station(coach,j);
                    if(b.f==default||Abs(a.p.y-b.p.y)>.65f||!Link(coach,start,j))continue;
                    Start(coach,start,probe);Link(coach,start,j,probe);
                    bool paved=true;
                    for(float m=1;m<probe.Length;m+=1.6f){
                        var q=probe.At(m);
                        if(!Pavement(q.p,q.f)){paved=false;break;}
                    }
                    if(paved)result.Add(j);
                }
            }
            return result;
        }
        int Reach(int start,Vector3 target,Vector3 dir,List<int> path,int budget=240,bool repair=false){
            heap.Clear();cost.Clear();
            Push(start,0);cost[start]=(0,-1);
            float initial=Distance(Station(coach,start).p,target);
            float best=initial+12;
            int found=start;
            for(int n=0;heap.Count>0&&n<budget;n++){
                var (priority,e)=Pop();
                var q=Station(coach,e);float d=Distance(q.p,target);
                float g=cost[e].g;
                if(priority>g+1.23f*d+.1f)continue;
                if(g>initial*2.2f+(repair?320:135))continue;
                if(e!=start){
                    float quality=d+10*(1-Vector3.Dot(q.f,dir))+(repair?.035f:.09f)*g;
                    if(quality<best){best=quality;found=e;}
                    if(d<11&&Vector3.Dot(q.f,dir)>.53f||found!=start&&priority>best+initial+(repair?230:60))break;
                }
                for(int j=map.first[e];j>=0;j=map.next[j]){
                    if(!BusEdge(j,e))continue;
                    float width=map.spans[j>>1].half;
                    float step=(map.spans[e>>1].length+map.spans[j>>1].length)*.5f;
                    float next=g+step*(1+.17f*Max(0,3.7f-width))+5*(1-Vector3.Dot(q.f,map.Dir(j)));
                    if(cost.TryGetValue(j,out var was)&&was.g<=next)continue;
                    if(!Link(coach,e,j))continue;
                    cost[j]=(next,e);
                    Push(j,next+1.23f*Distance(Station(coach,j).p,target));
                }
                if(repair)foreach(int j in Joins(e)){
                    var b=Station(coach,j);
                    float via=g+Distance(q.p,b.p)+12+10*(1-Vector3.Dot(q.f,b.f));
                    if(cost.TryGetValue(j,out var was)&&was.g<=via)continue;
                    cost[j]=(via,e);Push(j,via+1.23f*Distance(b.p,target));
                }
            }
            reverse.Clear();
            for(int i=found;i!=start;i=cost[i].parent)reverse.Add(i);
            for(int i=reverse.Count-1;i>=0;i--)path.Add(reverse[i]);
            return found;
        }

        static bool InCity(Vector3 p)=>p.x>=-4&&p.z>=-4&&p.x<=8196&&p.z<=8196;
        internal int busPaths,matchedPaths,busLinks,misses,detours;
        internal float worstMatch;
        // Preserve the original distance axis, including all scheduled calls.
        // Only the portion passing through this survey needs street matching.
        internal void Match(ParisTransit.Path path){
            float start=float.MaxValue,end=-1;
            for(int i=1;i<path.points.Length;i++){
                var a=path.points[i-1];var b=path.points[i];
                if(Max(a.x,b.x)<-4||Max(a.z,b.z)<-4||Min(a.x,b.x)>8196||Min(a.z,b.z)>8196)continue;
                int steps=Max(1,CeilToInt((path.length[i]-path.length[i-1])/12));
                for(int k=0;k<=steps;k++){
                    float u=(float)k/steps;
                    if(!InCity(Vector3.Lerp(a,b,u)))continue;
                    float d=Lerp(path.length[i-1],path.length[i],u);
                    start=Min(start,d);end=Max(end,d);
                }
            }
            if(end<=start)return;
            busPaths++;path.surveyStart=start;path.surveyEnd=end;
            // GTFS can cover an entire region. Keep the original running
            // times and outside geometry separate from the playable road run.
            var anchors=new List<float>();
            for(float m=start;;){
                anchors.Add(m);
                if(m>=end)break;
                float next=Min(end,m+110);
                var heading=path.Tangent(m,17);
                for(float t=m+30;t<next;t+=30)
                    if(Vector3.Dot(heading,path.Tangent(t,12))<.80f){next=t;break;}
                m=next;
            }
            var road=new List<int>();var fixedAt=new List<(int index,float m)>();
            var skip=new HashSet<int>();
            var breaks=new HashSet<int>();
            int section=0;
            float last=start;
            for(int aim=0;aim<anchors.Count;aim++){
                float m=anchors[aim];
                var goal=path.Point(m);var heading=path.Tangent(m,17);
                if(road.Count==0){
                    int first=Begin(goal,heading,skip);
                    if(first<0)continue;
                    road.Add(first);fixedAt.Add((0,start));last=m;
                    continue;
                }
                int original=road.Count;
                int found=Reach(road[^1],goal,heading,road);
                float error=Distance(Station(coach,found).p,goal);
                if(error>52&&m-last>35){
                    // Prefer correcting a bad early turn to interpolating a
                    // straight line from a dead end through the next block.
                    var alt=new List<int>();
                    for(int step=1;error>52&&step<=48;step*=6){
                        int back=Max(section,Min(original,road.Count)-step);
                        alt.Clear();
                        int other=Reach(road[back],goal,heading,alt,550,true);
                        float improvement=Distance(Station(coach,other).p,goal);
                        if(improvement+18<error&&alt.Count>0){
                            road.RemoveRange(back+1,road.Count-back-1);
                            while(fixedAt.Count>0&&fixedAt[^1].index>back)fixedAt.RemoveAt(fixedAt.Count-1);
                            road.AddRange(alt);error=improvement;
                        }
                        if(back==section)break;
                    }
                    if(error>100&&section==0&&original<26&&skip.Count<3&&m-start<330){
                        skip.Add(road[0]);road.Clear();fixedAt.Clear();
                        aim=-1;continue;
                    }
                    if(error>110&&m-last>=95&&InCity(goal)){
                        // A one-way pair or a depot entrance can strand a
                        // greedy search. Re-enter the route on the far side
                        // from a point before the missed junction.
                        int limit=Min(aim+4,anchors.Count-1);
                        while(limit>aim&&anchors[limit]>m+275)limit--;
                        // The shorter search above may already have replaced
                        // the last 36 links with only a handful of new ones.
                        int available=Min(original,road.Count);
                        int back=Max(section,available-18);
                        for(int attempt=0;attempt<2;attempt++){
                            if(attempt==1)back=Max(section,available-68);
                            float resumed=anchors[limit];
                            var dest=path.Point(resumed);
                            if(!InCity(dest))break;
                            alt.Clear();
                            int other=Reach(road[back],dest,path.Tangent(resumed,17),alt,1800,true);
                            if(alt.Count==0||Distance(Station(coach,other).p,dest)>70)continue;
                            road.RemoveRange(back+1,road.Count-back-1);
                            while(fixedAt[^1].index>back)fixedAt.RemoveAt(fixedAt.Count-1);
                            road.AddRange(alt);
                            aim=limit;m=resumed;error=0;
                            break;
                        }
                    }
                    if(error>135&&m-last>=110){
                        // Outside the survey or disconnected. Never interpolate
                        // an unverified line from the last stop across a block.
                        int restart=Begin(goal,heading,new HashSet<int>());
                        int kept=fixedAt[^1].index+1;road.RemoveRange(kept,road.Count-kept);
                        if(restart<0||Distance(Station(coach,restart).p,goal)>100)continue;
                        if(road.Count==section+1){
                            road[section]=restart;
                            fixedAt[^1]=(section,m);
                        }else{
                            section=road.Count;breaks.Add(section);
                            road.Add(restart);fixedAt.Add((section,m));
                        }
                        last=m;
                        continue;
                    }
                }
                if(fixedAt[^1].index<road.Count-1){fixedAt.Add((road.Count-1,m));last=m;}
            }
            if(road.Count==1){
                int first=road[0];
                for(int j=map.first[first];j>=0;j=map.next[j]){
                    if(!BusEdge(j,first)||!Link(coach,first,j))continue;
                    float limit=Min(end,Max(start,fixedAt[0].m)+Max(1,Distance(Station(coach,first).p,Station(coach,j).p)));
                    if(limit<=fixedAt[0].m)fixedAt[0]=(0,Max(start,limit-12));
                    road.Add(j);fixedAt.Add((1,limit));last=limit;break;
                }
            }
            if(road.Count<2){misses++;Debug.LogWarning($"Bus match missing {path.line.name} {start:F0} to {end:F0}");return;}
            // Complete each covered movement before a gap or terminus.
            // Use the next open station, or stop short of an impassable roof.
            for(int k=fixedAt.Count-1;k>0;k--){
                if(k+1<fixedAt.Count&&!breaks.Contains(fixedAt[k+1].index))continue;
                int i=fixedAt[k].index;
                var exit=Station(coach,road[i]);
                if(Open(coach,exit))continue;
                var outflow=Daylight(coach,road[i],false);
                if(outflow==null){
                    while(i>0&&!Open(coach,Station(coach,road[i])))i--;
                    while(k>0&&fixedAt[k-1].index>=i){
                        fixedAt.RemoveAt(k--);
                    }
                    if(fixedAt[k].index!=i)fixedAt[k]=(i,fixedAt[k].m);
                    continue;
                }
                int added=outflow.Count-1;
                road.InsertRange(i+1,outflow.GetRange(1,added));
                for(int t=fixedAt.Count-1;t>=k;t--){
                    var old=fixedAt[t];
                    if(breaks.Remove(old.index))breaks.Add(old.index+added);
                    fixedAt[t]=(old.index+added,old.m);
                }
            }
            var course=new Course();
            var timing=new List<float>();
            course.Add(Station(coach,road[0]));timing.Add(fixedAt[0].m);
            for(int k=1;k<fixedAt.Count;k++){
                float a=timing[^1],b=k==fixedAt.Count-1&&end-last<135?end:fixedAt[k].m;
                if(breaks.Contains(fixedAt[k].index)){
                    var restart=Station(coach,road[fixedAt[k].index]);
                    if((restart.p-course.points[^1]).sqrMagnitude<.0001f)continue;
                    path.breaksBefore??=new();
                    path.breaksBefore.Add(course.points.Count);
                    course.Add(restart);timing.Add(b);detours++;
                    continue;
                }
                float from=course.Length;
                for(int j=fixedAt[k-1].index+1;j<=fixedAt[k].index;j++){
                    Link(coach,road[j-1],road[j],course);
                    busLinks++;
                }
                for(int j=timing.Count;j<course.points.Count;j++){
                    float m=Lerp(a,b,InverseLerp(from,course.Length,course.metres[j]));
                    // The timetable can span tens of kilometres. Roundoff
                    // cannot collapse two knots onto the same float metre.
                    timing.Add(Max(m,timing[^1]+.01f));
                }
            }
            if(end-last>=135){
                detours++;
                Debug.LogWarning($"Bus street gap {path.line.name} last={last:F0} end={end:F0} location={course.points[^1]}");
            }
            path.sourcePoints=path.points;path.sourceLength=path.length;
            path.points=course.points.ToArray();path.length=timing.ToArray();
            path.bearing=course.heading.ToArray();matchedPaths++;
            worstMatch=Max(worstMatch,end-last);
        }
    }
}
