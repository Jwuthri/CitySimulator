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
        readonly MappedStreets measured;
        int[] edgeQueue,edgeVisits,parentEdges;
        int generation;
        readonly List<int> edges=new List<int>();
        readonly int[] boardingEdge=new int[MaxStops];
        readonly float[] boardingDistance=new float[MaxStops];

        // Route a coach along the actual directed street graph. The grid
        // remains authoritative for stop access and editing. Incomplete imports
        // and routes that mix new and imported roads use the projected fallback.
        bool ConnectEdges(int start,int end)
        {
            if(start==end)return false;
            if(edgeQueue==null)
            {
                int count=measured.first.Length;
                edgeQueue=new int[count];
                edgeVisits=new int[count];
                parentEdges=new int[count];
            }
            if(++generation==int.MaxValue){Array.Clear(edgeVisits,0,edgeVisits.Length);generation=1;}
            int head=0,tail=1;
            edgeQueue[0]=start;edgeVisits[start]=generation;
            while(head<tail)
            {
                int current=edgeQueue[head++];
                for(int e=measured.first[current];e>=0;e=measured.next[e])
                {
                    if(e==(current^1) || !measured.CanDrive(e) || edgeVisits[e]==generation)continue;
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

        static int Cardinal(Vector3 dir)=>Abs(dir.z)>Abs(dir.x)?dir.z>0?0:2:dir.x>0?1:3;

        Leg[] MeasuredRoute(int[] stops)
        {
            int n=stops.Length;
            for(int i=0;i<n;i++)
            {
                if(!tiles[stops[i]].mapped)return null;
                Vector3 p=Curves.Center(tiles,stops[i]);
                Vector3 q=Curves.Center(tiles,stops[(i+1)%n]);
                boardingEdge[i]=measured.Closest(p,(q-p).normalized,out boardingDistance[i]);
                if(boardingEdge[i]<0)return null;
            }
            var result=new List<Leg>(cells.Count);
            for(int i=0;i<n;i++)
            {
                edges.Clear();
                int last=i+1<n?offsets[i+1]:cells.Count;
                if(!ConnectEdges(boardingEdge[i],boardingEdge[(i+1)%n]) ||
                    edges.Count>Max(112,(last-offsets[i])*7))
                {
                    // One clipped or disconnected street should not displace
                    // the rest of a measured line onto the raster.
                    for(int k=offsets[i];k<last;k++)
                        result.Add(Segment(k,k==offsets[i]?i:-1));
                    continue;
                }
                for(int j=0;j<edges.Count;j++)
                {
                    int e=edges[j],a=j==0?-1:edges[j-1];
                    int b=j+1==edges.Count?boardingEdge[(i+1)%n]:edges[j+1];
                    ref var span=ref measured.spans[e>>1];
                    result.Add(new Leg{
                        tile=j==0?stops[i]:span.tile,stop=j==0?i:-1,length=span.length,
                        enter=Cardinal(measured.Dir(e)),exit=Cardinal(measured.Dir(b)),
                        arrival=j==0?Clamp(boardingDistance[i]/span.length,.18f,.82f):.5f,
                        edgeId=e+1,before=a,after=b
                    });
                }
            }
            for(int j=0;j<result.Count;j++)
            {
                Leg step=result[j];
                if(step.edgeId==0 || step.before>=0)continue;
                var previous=result[j==0?result.Count-1:j-1];
                step.before=previous.edgeId-1;
                result[j]=step;
            }
            return result.Count>1?result.ToArray():null;
        }

        void SampleLeg(Leg step,float t,float lane,out Vector3 position,out Vector3 forward)
        {
            if(step.edgeId!=0)
            {
                measured.Sample(step.before,step.edgeId-1,step.after,t*step.length,false,0,out position,out forward);
                return;
            }
            Curves.Sample(tiles,step.tile,step.enter,step.exit,t,lane,out position,out forward);
            if(measured==null || !tiles[step.tile].mapped)return;
            int edge=measured.Closest(position,forward,out float distance);
            if(edge>=0)measured.Sample(-1,edge,-1,distance,false,0,out position,out forward);
        }
    }
}
