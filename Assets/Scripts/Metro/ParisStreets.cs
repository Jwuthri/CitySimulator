using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using static System.Math;
using static Haven.Grid;

namespace Haven
{
    internal sealed partial class ParisRegion
    {
        // The two branches of a local journey end at their first common
        // intersection. Difference counts give exact daily link loads in
        // a single pass, even for journeys outside the camera.
        int Join(int a,int b){
            // Jump to every twelfth ancestor until the two routes share a
            // branch. The final few links give the exact meeting point.
            if(streets[a].hub!=streets[b].hub)throw new InvalidOperationException("Unlinked commute");
            while(a!=b){
                ref var x=ref streets[a];ref var y=ref streets[b];
                if(x.depth>y.depth)a=x.jump!=y.jump?x.jump:x.parent;
                else b=x.jump!=y.jump?y.jump:y.parent;
            }
            return a;
        }
        float Door(int j)=>Vector3.Distance(places[j].point,streets[places[j].node].point);
        internal float Access(int j)=>streets[places[j].node].length+Door(j);
        internal bool Drives(int j)=>!places[j].Central&&Access(j)>850;
        int AccessSeconds(int j){
            float length=Access(j);
            if(places[j].Central)length*=1.32f;
            return 90+(int)(Drives(j)?length/8+streets[places[j].node].delay:length/1.4f);
        }
        void Flow(int j){
            ref var s=ref streets[j];
            if(s.parent>=0)streets[s.parent].flow+=s.flow;
        }
        void Delay(int j){
            ref var s=ref streets[j];
            if(s.parent<0)return;
            ref var p=ref streets[s.parent];
            float congestion=Min(3f,s.flow/(float)Max(60,s.width*3));
            s.delay=p.delay+(s.length-p.length)*congestion/8;
            var area=areas[s.hub];
            area.traffic=Max(area.traffic,(int)(100*congestion/(1+congestion)));
        }
        int outboundMinutes;
        void ScheduleStreets(){
            outboundMinutes=0;
            for(int j=0;j<streets.Length;j++)streets[j].flow=0;
            for(int i=0;i<personCount;i++){
                ref var r=ref people[i];
                if(r.work<0)continue;
                int a=places[r.home].node,b=places[r.work].node;
                if(r.trip>=0){
                    if(Drives(r.home))streets[a].flow++;
                    if(Drives(r.work))streets[b].flow++;
                }else{
                    int join=Join(a,b);
                    float length=Access(r.home)+Access(r.work)-2*streets[join].length;
                    r.car=r.age>=18&&length>360&&Geo.Hash((uint)r.name)%100<(length>850?91:49);
                    if(r.car){
                        streets[a].flow++;streets[b].flow++;streets[join].flow-=2;
                        drivers++;areas[places[r.home].hub].drivers++;
                    }else{walkers++;areas[places[r.home].hub].walkers++;}
                    r.leave=join;
                }
            }
            // Added roads are appended in save order, so propagate those
            // branches in distance order before the baked parent-first tree.
            var extra=new List<int>();
            foreach(int id in siteIndex.Values)if(places[id].connected&&places[id].kind==Kind.Road)extra.Add(places[id].node);
            extra.Sort((a,b)=>streets[a].length.CompareTo(streets[b].length));
            for(int i=extra.Count-1;i>=0;i--)Flow(extra[i]);
            for(int j=streetCount-1;j>=0;j--)Flow(j);
            for(int j=0;j<streetCount;j++)Delay(j);
            foreach(int j in extra)Delay(j);
            Parallel.For(0,personCount,i=>{
                ref var r=ref people[i];
                if(r.work<0)return;
                if(r.trip>=0){
                    var legs=bookings[r.trip].legs;
                    int mid=legs.Length/2;
                    int start=Start(legs[0]),end=End(legs[legs.Length-1]);
                    int home=Min(AccessSeconds(r.home),Max(90,(86400-(end-start))/2-30));
                    int work=Min(AccessSeconds(r.work),Max(90,(Start(legs[mid])-End(legs[mid-1]))/2-30));
                    r.leave=start-home;r.arrive=End(legs[mid-1])+work;
                    r.back=Start(legs[mid])-work;r.finish=end+home;
                    // Only central residents are in the city's worker count.
                    if(places[r.home].Central)System.Threading.Interlocked.Add(ref outboundMinutes,Max(0,(r.arrive-r.leave+59)/60));
                }else{
                    var join=streets[r.leave];
                    float length=Access(r.home)+Access(r.work)-2*join.length;
                    float delay=streets[places[r.home].node].delay+streets[places[r.work].node].delay-2*join.delay;
                    int duration=30+(int)(r.car?length/8+delay:length/1.38f);
                    uint seed=Geo.Hash((uint)r.name);
                    r.arrive=(r.Adult?25200+(int)(seed%10800):28800+(int)(seed%900));
                    if(r.visit!=Kind.Empty)r.arrive=32400+(int)(seed%32400);
                    r.leave=r.arrive-duration;
                    r.back=r.arrive+(r.visit!=Kind.Empty?1800:r.Adult?28800:25200)+(int)(seed%1800);
                    r.finish=r.back+duration;
                }
            });
        }
        internal static float Today(in Resident r,float time){
            if(r.visit==Kind.Clinic)return time%86400;
            if(r.leave<0&&time<86400&&time>=86400+r.leave)return time-86400;
            if(time<r.leave)time+=86400;
            if(time>r.finish&&time>=86400)time-=86400;
            return time;
        }
        // Sample the same street branches used for congestion. Door/frontage
        // links and station forecourts are traversed continuously in both directions.
        internal Vector3 StreetPoint(int from,int to,float u,out Vector3 dir,bool car,bool returning=false){
            ref var a=ref places[from];
            int root=to<0?streetCount+a.hub:Join(a.node,places[to].node);
            float left=Access(from)-streets[root].length;
            float right=to<0?0:Access(to)-streets[root].length;
            float d=Mathf.Clamp01(u)*(left+right);
            bool reverse=d>left&&to>=0;
            int place=reverse?to:from;
            if(reverse)d=left+right-d;
            int node=places[place].node;
            var p=places[place].point;
            float span=Door(place);
            if(d>span&&node!=root){
                d-=span;
                while(node!=root){
                    int jump=streets[node].jump;
                    float skip=streets[node].length-streets[jump].length;
                    if(streets[jump].depth>streets[root].depth&&skip<d){
                        node=jump;d-=skip;continue;
                    }
                    int parent=streets[node].parent;
                    span=streets[node].length-streets[parent].length;
                    p=streets[node].point;node=parent;
                    if(d<=span||node==root)break;
                    d-=span;
                }
            }
            var end=streets[node].point;
            dir=(end-p).normalized;
            if(reverse)dir=-dir;
            if(dir.sqrMagnitude<.1f)dir=Vector3.forward;
            var result=Vector3.Lerp(p,end,d/Max(.01f,span));
            float offset=car?Min(1.38f,streets[node].width*.021f):streets[node].width*.048f;
            if(returning&&car)offset=-offset;
            return result+Vector3.Cross(Vector3.up,dir)*offset*Min(1,Min(u,1-u)*20);
        }

        // Central streets belong to the native grid. Build a pedestrian
        // route on demand for the followed traveller, never during a native job.
        int centralAddress=-1,centralVersion=-1;
        readonly List<Vector3> accessPath=new();
        readonly int[] parent=new int[N*N];
        readonly Queue<int> search=new();
        void CentralPath(int id){
            centralAddress=id;centralVersion=version;
            var a=places[id];
            int lot=(int)(-1-a.key),target=hubs[a.hub].tile;
            accessPath.Clear();accessPath.Add(a.point);
            int first=sim.Frontage(lot);
            if(first>=0&&target>=0){
                Array.Fill(parent,-1);search.Clear();parent[first]=first;search.Enqueue(first);
                while(search.Count>0&&parent[target]<0){
                    int q=search.Dequeue();
                    void Visit(int x){
                        if(x<0||x>=parent.Length||parent[x]>=0||sim.Tiles[x].kind!=Kind.Road)return;
                        parent[x]=q;search.Enqueue(x);
                    }
                    if(q%N>0)Visit(q-1);
                    if(q%N<N-1)Visit(q+1);
                    Visit(q-N);Visit(q+N);
                }
                if(parent[target]>=0){
                    for(int q=target;;q=parent[q]){
                        accessPath.Add(Pos(q%N,q/N)+Vector3.up*.18f);
                        if(q==first)break;
                    }
                    accessPath.Reverse(1,accessPath.Count-1);
                }
            }
            accessPath.Add(streets[a.node].point);
        }
        internal Vector3 AccessPoint(int id,float u,out Vector3 dir,bool returning=false){
            if(!places[id].Central)return StreetPoint(id,-1,u,out dir,Drives(id),returning);
            if(id!=centralAddress||version!=centralVersion)CentralPath(id);
            float total=0;
            for(int k=1;k<accessPath.Count;k++)total+=Vector3.Distance(accessPath[k-1],accessPath[k]);
            float left=Mathf.Clamp01(u)*total;
            for(int k=1;k<accessPath.Count;k++){
                var a=accessPath[k-1];var b=accessPath[k];
                float d=Vector3.Distance(a,b);
                if(left<=d||k==accessPath.Count-1){
                    dir=(b-a).normalized;
                    if(dir.sqrMagnitude<.1f)dir=Vector3.forward;
                    return Vector3.Lerp(a,b,left/Max(.01f,d));
                }
                left-=d;
            }
            dir=Vector3.forward;return accessPath[0];
        }
    }
}
