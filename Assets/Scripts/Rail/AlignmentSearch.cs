using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class RailNetwork
    {
        // Commuters share the indexed search buffers with the rail tool. All calls
        // finish on the main thread and each search starts a new visitation epoch.
        internal bool RoadPath(int source,int target,List<int> cells,bool bike=false,bool walk=false,TrafficMonitor conditions=null)
            => search.Connect(source,target,cells,true,bike,walk,conditions);

#if UNITY_EDITOR
        internal static void CheckCycleRoute(Tile[] map,int origin){
            // Two parallel roads. The protected one costs two extra blocks.
            for(int z=0;z<=12;z++)for(int x=0;x<2;x++)
                map[origin+z*N+x]=new Tile{kind=Kind.Road,design=x*5};
            int target=origin+12*N;
            var route=new List<int>{origin};
            var finder=new AlignmentSearch(map);
            if(!finder.Connect(origin,target,route,true,true)||!route.Contains(origin+6*N+1))
                throw new System.InvalidOperationException("Missing cycle route preference");
            route.Clear();route.Add(origin);
            if(!finder.Connect(origin,target,route,true)||route.Count!=13)
                throw new System.InvalidOperationException("Bike routing affected drivers");
        }
#endif

        // Direction-change penalties keep elevated rails on long avenues.
        // A single indexed heap is recycled across previews and road edits.
        sealed class AlignmentSearch
        {
            readonly Tile[] map;
            readonly int[] heap=new int[Count+1],state=new int[Count],slot=new int[Count];
            readonly int[] previous=new int[Count],distance=new int[Count],priority=new int[Count];
            int token,tail;
            internal AlignmentSearch(Tile[] map){this.map=map;}
            void Push(int id)
            {
                int j=state[id]==token?slot[id]:++tail;
                state[id]=token;
                while(j>1 && priority[heap[j/2]]>priority[id])
                {
                    heap[j]=heap[j/2];slot[heap[j]]=j;j/=2;
                }
                heap[j]=id;slot[id]=j;
            }
            int Pop()
            {
                int first=heap[1],last=heap[tail--],j=1;
                state[first]=-token;
                while(j*2<=tail)
                {
                    int c=j*2;
                    if(c<tail && priority[heap[c+1]]<priority[heap[c]])c++;
                    if(priority[heap[c]]>=priority[last])break;
                    heap[j]=heap[c];slot[heap[j]]=j;j=c;
                }
                heap[j]=last;slot[last]=j;
                return first;
            }
            internal bool Connect(int a,int b,List<int> route,bool commuter=false,bool bike=false,bool walk=false,TrafficMonitor conditions=null)
            {
                if(a==b)return false;
                if(++token==int.MaxValue){System.Array.Clear(state,0,Count);token=1;}
                for(int j=0;j+1<route.Count;j++)state[route[j]]=-token;
                previous[a]=a;priority[a]=distance[a]=0;tail=0;Push(a);
                int bx=b%N,bz=b/N;
                // A disconnected imported street must never trigger a map-wide
                // flood for every passing citizen. Prioritise forward progress.
                int budget=commuter?Clamp((Abs(a%N-bx)+Abs(a/N-bz))*24,800,5000):Count;
                while(tail>0 && budget-- > 0)
                {
                    int tile=Pop();
                    if(tile==b)
                    {
                        int start=route.Count;
                        for(int j=b;j!=a;j=previous[j]) route.Add(j);
                        route.Reverse(start,route.Count-start);return true;
                    }
                    for(int d=0;d<4;d++)
                    {
                        if(!Curves.Connected(map,tile,d))continue;
                        int next=tile+Step[d];
                        if(state[next]==-token || !commuter && Bay.Protected(next))continue;
                        if((walk||bike)&&(map[next].slip!=0||map[tile].slip!=0))continue;
                        bool driving=commuter&&!walk&&!bike;
                        if(driving&&!Catalog.CanDrive(map[tile],map[next],d))continue;
                        int change=tile!=a && next-tile!=tile-previous[tile] ? (commuter?2:26):0;
                        int cost=driving&&!map[next].mapped?300/Catalog.RoadSpeed(map[next].design):10;
                        int g=distance[tile]+cost+change+(!commuter&&map[next].land==Land.Sea?30:0);
                        // Keep the same bounded search and heap. Cyclists accept
                        // short detours to spend less time in mixed traffic.
                        if(bike&&!LaneLayout.BikeFor(map[next],d))g+=4;
                        // Keep an inaccessible destination in the search. A
                        // local traveller waits at the water if no dry way exists.
                        if(commuter&&conditions!=null&&conditions.HasFlood&&next!=b&&conditions.Flooded(next,!driving))g+=20000;
                        if(driving&&conditions!=null){
                            int from=tile==a?(route.Count>1?route[^2]:-1):previous[tile];
                            if(from>=0&&!TurnRules.Allowed(map[tile],TurnRules.Heading(tile-from),d))continue;
                            g+=conditions.Cost(next);
                        }
                        if(state[next]==token && distance[next]<=g)continue;
                        distance[next]=g;
                        previous[next]=tile;
                        priority[next]=g+(driving?6:10)*(Abs(next%N-bx)+Abs(next/N-bz));
                        Push(next);
                    }
                }
                return false;
            }
        }

        // Use actual built jobs and homes, including those on imported maps.
        // Summed-area tables let us score every road in linear time.
        void Seed()
        {
            int pitch=N+1;
            int[] residents=new int[pitch*pitch], jobs=new int[pitch*pitch];
            var streets=new List<int>();
            int x0=N,z0=N,x1=0,z1=0;
            double totalX=0,totalZ=0,weight=0;
            for(int z=0;z<N;z++)for(int x=0;x<N;x++)
            {
                int tile=Index(x,z),q=x+1+(z+1)*pitch;
                ref Tile t=ref tiles[tile];
                int h=0,w=0;
                if(t.level>0 && t.build==0 && Zoned(t.kind))
                {
                    int people=Max(1,t.people);
                    if(t.kind==Kind.Homes)h=people;
                    else w=Max(people,Catalog.Capacity(t)/2);
                    x0=Min(x0,x);x1=Max(x1,x);z0=Min(z0,z);z1=Max(z1,z);
                    totalX+=x*(h+w);totalZ+=z*(h+w);weight+=h+w;
                }
                if(t.kind==Kind.Road && Suitable(tile) && Streets.Links(tiles,x,z)!=0)streets.Add(tile);
                residents[q]=h+residents[q-1]+residents[q-pitch]-residents[q-pitch-1];
                jobs[q]=w+jobs[q-1]+jobs[q-pitch]-jobs[q-pitch-1];
            }
            if(streets.Count<5 || weight<1)return;
            int Sum(int[] a,int i,int radius)
            {
                int l=Max(0,i%N-radius),r=Min(N,i%N+radius+1);
                int bottom=Max(0,i/N-radius)*pitch,top=Min(N,i/N+radius+1)*pitch;
                return a[r+top]-a[l+top]-a[r+bottom]+a[l+bottom];
            }
            int Pick(float u,float v,bool employment,float radius,int group=0)
            {
                int best=-1;
                float rank=0;
                foreach(int tile in streets)
                {
                    if(group!=0 && tiles[tile].group!=group)continue;
                    float dx=tile%N-u,dz=tile/N-v;
                    int local=Sum(employment?jobs:residents,tile,5);
                    int other=Sum(employment?residents:jobs,tile,5);
                    if(local+other==0)continue;
                    float score=(30+Sqrt(local*4+other))/(1+(dx*dx+dz*dz)/(radius*radius));
                    if(score>rank){rank=score;best=tile;}
                }
                return best;
            }
            float cx=(float)(totalX/weight),cz=(float)(totalZ/weight);
            float wSpan=Clamp((x1-x0)*.38f,6,84),hSpan=Clamp((z1-z0)*.38f,6,84);
            int hub=Pick(cx,cz,true,Min(28,wSpan*.6f));
            if(hub<0)return;
            int group=tiles[hub].group;
            cx=hub%N;cz=hub/N;
            var metro=new List<int>();
            int legs=Clamp(RoundToInt((wSpan+hSpan)*.065f)+2,2,10);
            for(int j=0;j<=legs;j++)
            {
                float f=j*2f/legs-1;
                int tile=Pick(cx+f*wSpan,cz+f*hSpan*.56f,j>legs/3,5,group);
                if(tile<0 || metro.Contains(tile))continue;
                if(metro.Count>0 && (Point(tile)-Point(metro[metro.Count-1])).sqrMagnitude<48*48)continue;
                metro.Add(tile);
            }
            if(metro.Count>=2) Lines[0].stops=metro.ToArray();
            // The simulated Paris service has an elevated station
            // along the open western alignment.
            if(Bay.World==5 && metro.Count>=3)Lines[0].elevated=0b10;

            // Find a connected cross-town alignment, then sample intermediate
            // platforms along the same avenue instead of guessing coordinates.
            var corridor=new List<int>();
            for(int pass=0;pass<6;pass++)
            {
                float x=pass%3==0?-.58f:pass%3==1?1:0;
                float z=pass%3==0?1:pass%3==1?-.15f:1;
                float f=pass<3?1:.57f;
                int a=Pick(cx+x*wSpan*f,cz+z*hSpan*f,false,5,group);
                int b=Pick(cx-x*wSpan*f,cz-z*hSpan*f,true,5,group);
                if(a<0 || b<0 || a==b)continue;
                corridor.Clear();corridor.Add(a);
                if(!search.Connect(a,b,corridor) || corridor.Count<7 || corridor.Count>560)continue;
                var stops=new List<int>{a};
                int gap=Max(9,(corridor.Count+10)/11);
                for(int j=gap;j<corridor.Count-5;j+=gap)
                {
                    int id=corridor[j];
                    if(!Suitable(id) || corridor[j+1]-id!=id-corridor[j-1])continue;
                    stops.Add(id);
                }
                stops.Add(b);
                if(!Build(trial,4,stops.ToArray()))continue;
                Lines[4].stops=stops.ToArray();
                break;
            }
            // A fragmented road import can put the most attractive hub in
            // an isolated block. Search outward on legal streets, trying the
            // next component if this one cannot support a regional service.
            if(Lines[4].stops.Length<2 || Lines[0].stops.Length<2)
            {
                var seen=new bool[Count];
                var queue=new List<int>();
                int bestStart=-1,bestEnd=-1;
                float bestScore=0;
                for(int j=-1;j<streets.Count;j++)
                {
                    int start=j<0?hub:streets[j];
                    if(seen[start])continue;
                    queue.Clear();queue.Add(start);seen[start]=true;
                    for(int q=0;q<queue.Count;q++)
                    {
                        int id=queue[q];
                        int dx=id%N-start%N,dz=id/N-start/N;
                        int squared=dx*dx+dz*dz;
                        if(squared>=36 && squared<=14400 && Suitable(id))
                        {
                            float score=Min(36,Sqrt(squared))*(1+Sqrt(Sum(residents,start,6)+Sum(jobs,id,6)));
                            if(score>bestScore){bestScore=score;bestStart=start;bestEnd=id;}
                        }
                        for(int d=0;d<4;d++)
                        {
                            int next=id+Step[d];
                            if(!Curves.Connected(tiles,id,d) || seen[next] || Bay.Protected(next))continue;
                            seen[next]=true;queue.Add(next);
                        }
                    }
                }
                if(bestStart>=0)
                {
                    if(Lines[4].stops.Length<2)Lines[4].stops=new[]{bestStart,bestEnd};
                    if(Lines[0].stops.Length<2)Lines[0].stops=new[]{bestStart,bestEnd};
                }
            }
            // A dense metropolis gets an additional north–south tunnel.
            if(streets.Count>1700)
            {
                metro.Clear();
                for(int j=-4;j<=4;j++)
                {
                    int i=Pick(cx-j*wSpan*.08f,cz+j*hSpan*.23f,j>=0,7,group);
                    if(i<0 || metro.Contains(i))continue;
                    if(metro.Count>0 && (Point(i)-Point(metro[metro.Count-1])).sqrMagnitude<48*48)continue;
                    metro.Add(i);
                }
                if(metro.Count>=2)Lines[1].stops=metro.ToArray();
            }
        }
    }
}
