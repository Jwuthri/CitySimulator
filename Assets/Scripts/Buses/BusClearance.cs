using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class BusNetwork
    {
        // Even slots describe a stationary bus. The next odd slot covers the
        // sweep from that point to the next, including both end positions.
        // Compare swept bodies once on a route edit, never per screen frame.
        readonly struct FootprintSample
        {
            internal readonly Vector3 p,dir;
            internal readonly int slot;
            internal FootprintSample(int slot,Vector3 p,Vector3 dir){
                this.slot=slot;this.p=p;this.dir=dir;
            }

            internal bool Touches(FootprintSample b)
            {
                Vector3 delta=b.p-p;
                if(Abs(delta.y)>3.65f||delta.sqrMagnitude>145)return false;
                float c=Abs(dir.x*b.dir.x+dir.z*b.dir.z);
                float s=Abs(dir.x*b.dir.z-dir.z*b.dir.x);
                // 8.44 x 2.47 m body, extended for bumpers, mirrors and the
                // space between samples. Parallel opposing lanes still fit.
                float length=4.98f*(1+c)+1.51f*s;
                float width=1.51f*(1+c)+4.98f*s;
                bool Overlap(Vector3 f)=>Abs(delta.x*f.x+delta.z*f.z)<length&&
                    Abs(delta.x*f.z-delta.z*f.x)<width;
                return Overlap(dir)&&Overlap(b.dir);
            }
        }

        void CompileClearance(FlowBuffers scratch,int points)
        {
            const float cell=12;
            var buckets=new Dictionary<Vector2Int,List<FootprintSample>>();
            var links=new HashSet<int>[2*points];
            void Link(int a,int b)=>(links[a]??=new HashSet<int>()).Add(b);
            var lines=new int[points];
            // On imported maps a projected lane can double back through
            // unrelated roads. Reserve every moving sweep, but only queue
            // behind nearby leaders or at stops shared with another route.
            bool Conflicts(int a,int b){
                if(measured==null||(a&b&1)!=0)return true;
                if(((a|b)&1)==0)return true;
                if((a&1)!=0){int t=a;a=b;b=t;}
                int i=lines[a/2];var route=scratch.routes[i];
                if(i==lines[b/2]){
                    int d=(a/2-b/2+route.stride-1)%(route.stride-1);
                    return d<=4;
                }
                var gate=trafficPlans[i].gates[a/2-route.first];
                return gate.stop>=0;
            }
            void Sample(int line,int slot,float cost){
                lines[slot/2]=line;var l=Lines[line];
                cost=Repeat(cost,trafficPlans[line].length);
                int j=LegFor(l,cost);
                float t=InverseLerp(l.costs[j],l.costs[j+1],cost);
                SampleCoach(l.route[j],t,out var p,out var f);
                var sample=new FootprintSample(slot,p,f);
                int x=FloorToInt(p.x/cell),y=FloorToInt(p.z/cell);
                for(int u=x-1;u<=x+1;u++)for(int v=y-1;v<=y+1;v++){
                    if(!buckets.TryGetValue(new Vector2Int(u,v),out var others))continue;
                    foreach(var other in others){
                        if(other.slot==slot||!sample.Touches(other)||!Conflicts(slot,other.slot))continue;
                        Link(slot,other.slot);Link(other.slot,slot);
                    }
                }
                var key=new Vector2Int(x,y);
                if(!buckets.TryGetValue(key,out var list))buckets[key]=list=new List<FootprintSample>();
                list.Add(sample);Link(slot,slot);
            }
            for(int i=0;i<LineCount;i++){
                var info=scratch.routes[i];
                if(info.fleet==0)continue;
                var gates=trafficPlans[i].gates;
                for(int j=0;j<gates.Count-1;j++){
                    int slot=2*(info.first+j);
                    float from=gates[j].cost,to=gates[j+1].cost;
                    Sample(i,slot,from);
                    int n=Max(1,CeilToInt((to-from)/.8f));
                    for(int k=0;k<=n;k++)Sample(i,slot+1,Lerp(from,to,k/(float)n));
                }
            }
            // Two holding points can be far enough apart to park but trap
            // one another on departure. Work back to the last safe entry.
            var previous=new int[points];
            for(int i=0;i<LineCount;i++){
                var r=scratch.routes[i];
                for(int k=0;k<r.stride-1;k++)previous[r.first+k]=r.first+(k==0?r.stride-2:k-1);
            }
            var pending=new Queue<(int a,int b)>();
            void CheckPair(int i,int j){
                if(i!=j&&!links[2*i].Contains(2*j)&&links[2*j+1].Contains(2*i))
                    pending.Enqueue((i,j));
            }
            for(int i=0;i<points;i++){
                var outgoing=links[2*i+1];if(outgoing==null)continue;
                foreach(int slot in outgoing)
                    if((slot&1)==0&&i<slot/2)CheckPair(i,slot/2);
            }
            void Protect(int i,int j){
                Link(2*i,2*j);
                int before=previous[i];
                if(links[2*before+1].Add(2*j))CheckPair(before,j);
            }
            while(pending.Count>0){
                var (a,b)=pending.Dequeue();
                if(links[2*a].Contains(2*b))continue;
                Protect(a,b);Protect(b,a);
            }
            var packed=new List<int>();
            FlowBuffers.Ensure(ref scratch.offsets,links.Length+1);
            for(int j=0;j<links.Length;j++){
                scratch.offsets[j]=packed.Count;
                if(links[j]!=null)packed.AddRange(links[j]);
            }
            scratch.offsets[links.Length]=packed.Count;
            FlowBuffers.Ensure(ref scratch.links,packed.Count);
            Unity.Collections.NativeArray<int>.Copy(packed.ToArray(),scratch.links,packed.Count);
        }
    }
}
