using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.BusLine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class BusNetwork
    {
        internal readonly MappedStreets measured;
        int[] edgeQueue,edgeVisits,parentEdges;
        int generation;
        readonly List<int> edges=new List<int>();
        readonly int[] measuredStops=new int[MaxStops];
        readonly int[] boardingEdge=new int[MaxStops];
        readonly float[] boardingDistance=new float[MaxStops];

        // Route a coach along the actual directed street graph. The grid
        // remains authoritative for stop access and editing. Incomplete imports
        // and routes that mix new and imported roads use the projected fallback.
        void BeginEdgeSearch()
        {
            if(edgeQueue==null)
            {
                int count=measured.first.Length;
                edgeQueue=new int[count];
                edgeVisits=new int[count];
                parentEdges=new int[count];
            }
            if(++generation==int.MaxValue){Array.Clear(edgeVisits,0,edgeVisits.Length);generation=1;}
        }

        bool CanTravel(int edge,bool walk)
        {
            ref var span=ref measured.spans[edge>>1];
            if(!walk&&!measured.CanDrive(edge))return false;
            // Removing an imported road also closes its underlying lanes.
            return tiles[span.tile].mapped || RealRegion.Current.template[span.tile].kind!=Kind.Road;
        }

        bool ConnectEdges(int start,int end)
        {
            if(start==end || !CanTravel(start,false) || !CanTravel(end,false))return false;
            BeginEdgeSearch();
            int head=0,tail=1;
            edgeQueue[0]=start;edgeVisits[start]=generation;
            while(head<tail)
            {
                int current=edgeQueue[head++];
                for(int e=measured.first[current];e>=0;e=measured.next[e])
                {
                    if(e==(current^1) || edgeVisits[e]==generation || !CanTravel(e,false))continue;
                    if(e==end)
                    {
                        int begin=edges.Count;
                        for(int k=current;;k=parentEdges[k])
                        {
                            edges.Add(k);
                            if(k==start)break;
                        }
                        edges.Reverse(begin,edges.Count-begin);
                        return true;
                    }
                    edgeVisits[e]=generation;parentEdges[e]=current;
                    edgeQueue[tail++]=e;
                }
            }
            return false;
        }

        // The same directed graph serves scheduled residents. A small heap
        // prioritises progress toward the destination, keeping long searches
        // bounded even where the imported street graph is fragmented.
        struct Candidate
        {
            internal int edge;
            internal float cost,score;
        }
        Candidate[] pending;
        struct TripPlan
        {
            internal int source,target,version,restrictions;
            internal bool walk;
            internal float start,finish;
            internal List<int> route;
        }
        readonly TripPlan[] journeys=new TripPlan[1024];
        int streetVersion;
        bool PlanMapped(int a,int b,bool walk,List<int> route,out float start,out float finish,TrafficMonitor streets=null)
        {
            Vector3 source=Curves.Center(tiles,a),target=Curves.Center(tiles,b);
            Vector3 heading=(target-source).normalized;
            int first=measured.Closest(source,heading,out start,walk);
            int goal=measured.Closest(target,heading,out finish,walk);
            if(first<0||goal<0||!CanTravel(first,walk)||!CanTravel(goal,walk))return false;
            if(first==goal){
                if(finish<=start+.15f)return false;
                route.Add(first);
                return true;
            }
            BeginEdgeSearch();
            pending??=new Candidate[4096];
            int count=0;
            void Enqueue(int edge,int previous,float cost)
            {
                if(edgeVisits[edge]==generation || !CanTravel(edge,walk) || count+1>=pending.Length)return;
                edgeVisits[edge]=generation;
                parentEdges[edge]=previous;
                ref var s=ref measured.spans[edge>>1];
                cost+=s.length*(walk&&!s.path&&!s.sidewalk?1.17f:1);
                if(streets!=null&&(walk?streets.HasFlood:streets.Restricted)&&previous>=0&&(edge>>1)!=(goal>>1)){
                    // Imported edges may span several simulation cells.
                    int samples=Clamp(CeilToInt(s.length/8),1,64);
                    for(int j=0;j<samples;j++){
                        int cell=MappedStreets.TileAt(s.origin+s.dir*(s.length*(j+.5f)/samples));
                        if(!s.underpass&&s.y<=.13f&&streets.Flooded(cell,walk)){cost+=20000;break;}
                        if(walk||!streets.Avoid(cell))continue;
                        cost+=2000;break;
                    }
                }
                if(previous>=0)cost+=(1-Vector3.Dot(measured.Dir(previous),measured.Dir(edge)))*(walk?1.4f:5);
                float score=cost+1.25f*(target-measured.Origin(edge^1)).magnitude;
                int i=++count;
                while(i>1&&pending[i/2].score>score){pending[i]=pending[i/2];i/=2;}
                pending[i]=new Candidate{edge=edge,cost=cost,score=score};
            }
            Enqueue(first,-1,0);
            Enqueue(first^1,-1,0);
            int limit=Clamp((int)(target-source).magnitude*2,300,3000);
            for(int i=0;i<limit&&count>0;i++)
            {
                var item=pending[1];
                int edge=item.edge;
                if((edge>>1)==(goal>>1)){
                    if(edge!=goal)finish=measured.spans[goal>>1].length-finish;
                    for(int k=edge;k>=0;k=parentEdges[k])route.Add(k);
                    route.Reverse();
                    if(route[0]!=first)start=measured.spans[first>>1].length-start;
                    return true;
                }
                int j=1;
                var last=pending[count--];
                while(2*j<=count){
                    int child=2*j;
                    if(child<count&&pending[child+1].score<pending[child].score)child++;
                    if(last.score<=pending[child].score)break;
                    pending[j]=pending[child];j=child;
                }
                pending[j]=last;
                for(int e=measured.first[edge];e>=0;e=measured.next[e])
                    if(e!=(edge^1))Enqueue(e,edge,item.cost);
            }
            return false;
        }

        internal bool MeasuredJourney(int source,int target,bool walk,List<Vector3> path,TrafficMonitor streets=null)
        {
            int slot=(int)(Geo.Hash(unchecked((uint)source*2654435761u^(uint)target^(walk?0x80000000u:0)))&1023);
            ref var plan=ref journeys[slot];
            int restrictions=walk?streets?.WalkRestrictions??0:streets?.Restrictions??0;
            if(plan.restrictions!=restrictions||plan.route==null||plan.version!=streetVersion||plan.source!=source||plan.target!=target||plan.walk!=walk)
            {
                plan.route??=new List<int>(48);
                plan.route.Clear();plan.source=source;plan.target=target;plan.walk=walk;plan.version=streetVersion;
                plan.restrictions=restrictions;
                PlanMapped(source,target,walk,plan.route,out plan.start,out plan.finish,streets);
            }
            var route=plan.route;
            if(route.Count==0)return false;
            int before=path.Count;
            for(int i=0;i<route.Count;i++){
                int incoming=i>0?route[i-1]:-1,edge=route[i],outgoing=i+1<route.Count?route[i+1]:-1;
                float from=i==0?plan.start:0;
                float to=outgoing<0?plan.finish:measured.spans[edge>>1].length;
                int steps=Clamp(CeilToInt((to-from)/3.8f),1,6);
                for(int j=0;j<=steps;j++){
                    measured.Sample(incoming,edge,outgoing,Lerp(from,to,j/(float)steps),walk,0,out var p,out _);
                    if(path.Count==0||(path[path.Count-1]-p).sqrMagnitude>.0009f)path.Add(p);
                }
            }
            if(path.Count>=before+2)return true;
            path.RemoveRange(before,path.Count-before);
            return false;
        }

        static int Cardinal(Vector3 dir)=>Abs(dir.z)>Abs(dir.x)?dir.z>0?0:2:dir.x>0?1:3;

        Leg[] MeasuredRoute(int[] stops)
        {
            int n=stops.Length;
            foreach(int tile in cells)if(!tiles[tile].mapped)return null;
            for(int i=0;i<n;i++)
            {
                if(!tiles[stops[i]].mapped)return null;
                Vector3 p=Curves.Center(tiles,stops[i]);
                Vector3 q=Curves.Center(tiles,stops[(i+1)%n]);
                boardingEdge[i]=measured.Closest(p,(q-p).normalized,out boardingDistance[i]);
                if(boardingEdge[i]<0)return null;
            }
            edges.Clear();
            for(int i=0;i<n;i++){
                measuredStops[i]=edges.Count;
                if(!ConnectEdges(boardingEdge[i],boardingEdge[(i+1)%n]))return null;
            }
            if(edges.Count>Max(350,cells.Count*8))return null;
            var result=new Leg[edges.Count];
            int station=0;
            for(int j=0;j<edges.Count;j++)
            {
                int e=edges[j],a=edges[j==0?edges.Count-1:j-1],b=edges[(j+1)%edges.Count];
                ref var span=ref measured.spans[e>>1];
                int stop=station<n && measuredStops[station]==j?station++:-1;
                int tile=stop<0?span.tile:stops[stop];
                result[j]=new Leg{
                    tile=tile,stop=stop,length=span.length,enter=Cardinal(measured.Dir(e)),exit=Cardinal(measured.Dir(b)),
                    arrival=stop<0?.5f:Clamp(boardingDistance[stop]/span.length,.18f,.82f),
                    edgeId=e+1,before=a,after=b
                };
            }
            return station==n?result:null;
        }

        internal void SampleLeg(Leg step,float t,float lane,out Vector3 position,out Vector3 forward)
        {
            if(step.edgeId!=0)
            {
                measured.Sample(step.before,step.edgeId-1,step.after,t*step.length,false,0,out position,out forward);
                return;
            }
            Curves.RouteSample(tiles,step.tile,step.enter,step.exit,t,lane,out position,out forward,0,step.before,step.after);
            if(measured==null || !tiles[step.tile].mapped)return;
            int edge=measured.Closest(position,forward,out float distance);
            if(edge>=0)measured.Sample(-1,edge,-1,distance,false,0,out position,out forward);
        }
    }
}
