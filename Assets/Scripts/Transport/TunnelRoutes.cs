using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class MappedStreets
    {
        // Join a hanging tip to the road it actually points at. Bound the
        // correction to the rounding error of the two vector-tile extracts.
        // Never bridge a median, connect a footpath or move a tunnel mouth.
        internal int Seams {get;private set;}
        readonly Dictionary<int,int> joins=new();
        void RepairSeams(RealRegion region,Action<int,float> cut){
            var occupied=new HashSet<int>();
            var loose=new Dictionary<int,int>();
            for(int i=0;i<spans.Length;i++){
                ref var s=ref spans[i];
                if(s.path||s.underpass)continue;
                for(int j=0;j<2;j++){
                    int e=2*i+j,key=Node(Origin(e));
                    if(occupied.Add(key))loose[key]=e;
                    else loose.Remove(key);
                }
            }
            foreach(var tip in loose){
                if(region.mouths.Contains(tip.Key)||joins.ContainsKey(tip.Key))continue;
                int e=tip.Value;
                var p=Origin(e);var outward=-Dir(e);
                int tile=TileAt(p),x=tile%Grid.N,z=tile/Grid.N;
                int target=-1;
                float station=0,nearest=.81f*.81f;
                for(int v=Max(0,z-1);v<=Min(Grid.N-1,z+1);v++)
                for(int u=Max(0,x-1);u<=Min(Grid.N-1,x+1);u++)
                for(int k=streets[Grid.Index(u,v)];k>=0;k=spans[k].link){
                    ref var s=ref spans[k];
                    if(k==(e>>1)||s.path||s.underpass||Abs(s.y-spans[e>>1].y)>.025f)continue;
                    float along=Clamp(Dot(p-s.origin,s.dir),0,s.length);
                    if(along<.13f)along=0;
                    if(along>s.length-.13f)along=s.length;
                    var q=s.origin+s.dir*along;
                    float sq=(q-p).sqrMagnitude;
                    if(sq>=nearest||Node(q)==tip.Key||region.mouths.Contains(Node(q)))continue;
                    float facing=Dot((q-p).normalized,outward);
                    if(facing<.68f&&sq>.035f)continue;
                    if(along>0&&along<s.length){
                        if(Abs(Dot(s.dir,outward))>.78f)continue;
                    }else{
                        var away=along==0?s.dir:-s.dir;
                        if(Dot(away,outward)<-.35f)continue;
                        int end=2*k+(along==0?0:1);
                        if(!CanDrive(e^1)&&!CanDrive(end^1)||!CanDrive(e)&&!CanDrive(end))continue;
                    }
                    target=k;station=along;nearest=sq;
                }
                if(target<0)continue;
                ref var dest=ref spans[target];
                int key=Node(dest.origin+dest.dir*station);
                if(joins.ContainsKey(key))continue;
                cut(target,station);
                joins.Add(tip.Key,key);
                Seams++;
            }
        }

        // Index by directed edge. An exit always leads to a surface edge or
        // to a strictly shorter chain, even at an underground fork or loop.
        int firstBore;
        int[] exits;
        internal enum Outlet : byte { Unknown, Surface, Boundary, Access, IncomingOnly }
        Outlet[] outlets;
        internal Outlet Destination(int e)=>outlets[e-firstBore];
        internal readonly HashSet<int> accessMouths=new();
        internal readonly HashSet<int> inboundBlocked=new();
        static bool MapEdge(Vector3 p)=>p.x<=-7.99f||p.z<=-7.99f||p.x>=8183.99f||p.z>=8183.99f;
        float[] depth;
        internal int TunnelExit(int e)=>exits[e-firstBore];
        internal int FirstTunnel=>firstBore;
        internal bool PortalClearance(Vector3 p){
            int tile=TileAt(p),x=tile%Grid.N,z=tile/Grid.N;
            for(int v=Max(0,z-1);v<=Min(Grid.N-1,z+1);v++)
            for(int u=Max(0,x-1);u<=Min(Grid.N-1,x+1);u++)
            for(int k=streets[Grid.Index(u,v)];k>=0;k=spans[k].link){
                ref var road=ref spans[k];
                if(!road.underpass)continue;
                var delta=p-road.origin;
                float d=Clamp(Dot(delta,road.dir),0,road.length);
                if(Min(depth[2*k-firstBore]+d,depth[2*k+1-firstBore]+road.length-d)>13)continue;
                if((delta-road.dir*d).sqrMagnitude<(road.half+2.6f)*(road.half+2.6f))return true;
            }
            return false;
        }
        internal bool HasExit(int e)=>!spans[e>>1].underpass||Destination(e) is Outlet.Surface or Outlet.Boundary;

        void TraceTunnels(){
            int firstSpan=Array.FindIndex(spans,s=>s.underpass);
            firstBore=firstSpan<0?first.Length:firstSpan*2;
            exits=new int[first.Length-firstBore];Array.Fill(exits,-1);
            outlets=new Outlet[exits.Length];
            depth=new float[exits.Length];Array.Fill(depth,64);
            var queue=new Queue<int>();
            var distances=new Queue<int>();
            for(int e=firstBore;e<first.Length;e++){
                if(!spans[e>>1].underpass)continue;
                float best=-.73f;
                for(int j=first[e];j>=0;j=next[j]){
                    if(spans[j>>1].underpass||spans[j>>1].path)continue;
                    depth[(e^1)-firstBore]=0;
                    float turn=Dot(Dir(e),Dir(j));
                    if(!CanDrive(e)||!CanDrive(j)||turn<=best)continue;
                    best=turn;exits[e-firstBore]=j;
                }
                if(TunnelExit(e)>=0){outlets[e-firstBore]=Outlet.Surface;queue.Enqueue(e);}
                if(depth[(e^1)-firstBore]==0)distances.Enqueue(e^1);
            }
            // First exhaust real on-map exits. Only then allow an outbound
            // trip to finish at the clipping plane of this playable region.
            void Propagate(){
              while(queue.Count>0){
                int to=queue.Dequeue();
                for(int j=first[to^1];j>=0;j=next[j]){
                    int from=j^1;
                    if(!spans[from>>1].underpass||!CanDrive(from)||Destination(from)!=Outlet.Unknown||
                       Dot(Dir(from),Dir(to))<-.73f)continue;
                    exits[from-firstBore]=to;
                    outlets[from-firstBore]=Destination(to);
                    queue.Enqueue(from);
                }
              }
            }
            Propagate();
            for(int e=firstBore;e<first.Length;e++){
                if(spans[e>>1].underpass&&CanDrive(e)&&Destination(e)==Outlet.Unknown&&MapEdge(Origin(e^1))){
                    outlets[e-firstBore]=Outlet.Boundary;
                    queue.Enqueue(e);
                }
            }
            Propagate();
            // Private courts and passages fed from both ends are not
            // through roads. Only classify actual terminal nodes.
            for(int e=firstBore;e<first.Length;e++){
                if(!spans[e>>1].underpass||!CanDrive(e)||Destination(e)!=Outlet.Unknown)continue;
                bool continuation=false,surface=false;
                for(int j=first[e];j>=0;j=next[j]){
                    if(j==(e^1)||spans[j>>1].path)continue;
                    if(!spans[j>>1].underpass)surface=true;
                    else if(CanDrive(j)&&Dot(Dir(e),Dir(j))>=-.73f)continuation=true;
                }
                if(continuation)continue;
                if(!surface&&spans[e>>1].half>3.25f)continue;
                outlets[e-firstBore]=surface?Outlet.IncomingOnly:Outlet.Access;
                queue.Enqueue(e);
            }
            Propagate();
            for(int e=firstBore;e<first.Length;e++){
                if(!spans[e>>1].underpass||!CanDrive(e))continue;
                int node=Node(Origin(e));
                if(Destination(e)==Outlet.Access)accessMouths.Add(node);
                if(Destination(e)==Outlet.IncomingOnly)inboundBlocked.Add(node);
            }
            // A shared arch with a usable branch must remain open even
            // if a second spur ends at a courtyard.
            for(int e=firstBore;e<first.Length;e++){
                if(!spans[e>>1].underpass||!CanDrive(e)||!HasExit(e))continue;
                int node=Node(Origin(e));
                accessMouths.Remove(node);
                inboundBlocked.Remove(node);
            }
            while(distances.Count>0){
                int e=distances.Dequeue();
                float d=depth[e-firstBore]+spans[e>>1].length;
                if(d>=64)continue;
                for(int j=first[e];j>=0;j=next[j]){
                    if(!spans[j>>1].underpass||d>=depth[j-firstBore])continue;
                    depth[j-firstBore]=d;
                    distances.Enqueue(j);
                }
            }
        }

        // At this height the entire vehicle is past the lip and inside
        // the lined entrance. Keep simulating it but omit the exterior mesh
        // so the roof cannot break through the plaza above the shallow ramp.
        internal static bool BehindPortal(Vector3 p)=>p.y<.06f;

        float Cover(int e,float metres){
            float a=depth[e-firstBore]+metres,b=depth[(e^1)-firstBore]+spans[e>>1].length-metres;
            if(a+b<=20.01f)return 0;
            float d=Min(a,b);
            // Keep two metres of level deck under the canopy, then a smooth
            // grade. Both travel directions share the same vertical profile.
            return 5.4f*SmoothStep(0,1,InverseLerp(2,62,d));
        }
    }
}
