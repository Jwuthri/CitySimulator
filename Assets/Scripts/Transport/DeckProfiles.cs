using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class RealRegion
    {
        // Grade from the nearest abutment through the whole bridge, not
        // from each vector tile boundary. Coordinates stay planar for turns.
        readonly Dictionary<int,float> rise=new();
        internal int bridges;
        // Westminster's pavement, parapets and carriageway are independent
        // mapped polylines. Use the road abutments for every longitudinal strip.
        internal static bool Westminster(Vector3 p){
            float d=p.x-2981;
            return d>=-3&&d<=253&&Abs(p.z-3054+d*.049f)<15;
        }
        internal static float WestminsterRise(Vector3 p){
            float t=Clamp(p.x-2981,0,248);
            return 5.15f*SmoothStep(0,1,Min(t,248-t)/114);
        }
        internal float Deck(Vector3 p){
            if(world==8&&Westminster(p))return WestminsterRise(p);
            return rise.TryGetValue(MappedStreets.Node(p),out var h)?h:0;
        }
        void GradeBridges(){
            var links=new Dictionary<int,List<(int key,float length)>>();
            var banks=new HashSet<int>();
            foreach(var list in regions)if(list!=null)foreach(var f in list){
                bool sharedWalk=world==8&&f.type==5&&f.height>0&&Westminster(f.points[0])&&Westminster(f.points[^1]);
                if(!sharedWalk&&(f.type!=2||f.width<4||f.height<0))continue;
                if(f.height==0){
                    foreach(var p in f.points)banks.Add(MappedStreets.Node(p));
                    continue;
                }
                bridges++;
                var line=new List<Vector3>{f.points[0]};
                for(int j=1;j<f.points.Length;j++){
                    var a=f.points[j-1];var b=f.points[j];
                    int steps=Max(1,CeilToInt((b-a).magnitude/6));
                    for(int i=1;i<=steps;i++){
                        var q=i==steps?b:Vector3.Lerp(a,b,(float)i/steps);
                        int u=MappedStreets.Node(line[^1]),v=MappedStreets.Node(q);
                        float length=(q-line[^1]).magnitude;
                        if(!sharedWalk&&u!=v){
                            if(!links.TryGetValue(u,out var l))links[u]=l=new();
                            if(!links.TryGetValue(v,out var r))links[v]=r=new();
                            l.Add((v,length));r.Add((u,length));
                        }
                        line.Add(q);
                    }
                }
                f.points=line.ToArray();
            }
            var todo=new Queue<int>();
            foreach(var pair in links){
                bool foot=pair.Value.Count==1||banks.Contains(pair.Key);
                rise[pair.Key]=foot?0:114;
                if(foot)todo.Enqueue(pair.Key);
            }
            while(todo.Count>0){
                int here=todo.Dequeue();
                foreach(var link in links[here]){
                    float d=rise[here]+link.length;
                    if(d>=rise[link.key])continue;
                    rise[link.key]=d;todo.Enqueue(link.key);
                }
            }
            foreach(int key in links.Keys)rise[key]=5.15f*SmoothStep(0,1,rise[key]/114f);
            Arcades(links);
        }
    }
}
