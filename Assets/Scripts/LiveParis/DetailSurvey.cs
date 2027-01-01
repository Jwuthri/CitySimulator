using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.MappedStreets;

namespace Haven
{
    internal sealed partial class DistrictLife
    {
        internal byte[] cover,thermal;
        internal int sceneDate;
        internal List<Entry> Strips=>category[48];
        // Score both ends against the observed track. Wind breaks close ties.
        // Never steer an observation, only shape its bounded extrapolation.
        internal Vector3 Approach(ParisFlight plane,Vector3 p,ref float yaw,Vector2 wind,float age){
            if(Strips==null)return p;
            var track=new Vector3(Sin(yaw*Deg2Rad),0,Cos(yaw*Deg2Rad));
            float best=1e6f,turn=0,ground=0,along=0;
            var center=p;
            bool departure=plane.climb>100;
            foreach(var s in Strips){
                var axis=s.q-s.p;float length=axis.magnitude;
                var dir=axis/length;
                float dot=Vector3.Dot(track,dir);
                if(Abs(dot)<.969f)continue;
                var start=dot>0?s.p:s.q;
                if(dot<0)dir=-dir;
                float dist=Vector3.Dot(p-start,dir);
                if(dist<(departure?-500:-18000)||dist>length+(departure?12000:500))continue;
                float cross=Abs(Vector3.Dot(p-start,Right(dir)));
                float alt=Max(0,(dot>0?s.a:s.b)-(city==5?40:0));
                float projected=Max(0,departure?dist-length*.55f:-dist);
                if(cross>85+.038f*projected||Abs(p.y-alt-projected*.056f)>175+projected*.045f)continue;
                float score=cross+1700*(1-Abs(dot))+Abs(p.y-alt-projected*.056f)*.43f+
                    3*Max(0,dir.x*wind.x+dir.z*wind.y);
                if(score>=best)continue;
                best=score;turn=Atan2(dir.x,dir.z)*Rad2Deg;ground=alt;
                along=departure?dist-length*.55f:-dist;
                center=start+dir*dist;
                plane.runway=s.name;
            }
            if(plane.runway==null||age<=0)return p;
            float blend=SmoothStep(0,1,age/12)*InverseLerp(330,55,p.y-ground);
            yaw=LerpAngle(yaw,turn,blend);
            center.y=ground+3.4f+Max(0,along)*(departure?.079f:.0524f);
            return Vector3.Lerp(p,center,blend);
        }
        internal float warm;
        internal float Heat(Vector3 p){
            int t=TileAt(p);
            return thermal==null?0:(thermal[t%512/2+256*(t/1024)]-128)*.125f;
        }
        internal int Cover(Vector3 p)=>cover?[TileAt(p)]??0;
        readonly List<Entry>[] details=new List<Entry>[RealRegion.Chunks];
        readonly List<Entry>[] walks=new List<Entry>[16384];
        readonly HashSet<int> inventory=new(),bays=new();
        readonly List<Entry> destinations=new();
        internal int ShopCount=>destinations.Count;
        internal Entry Shop(int offset){
            for(int j=0;j<destinations.Count;j++){
                var e=destinations[(offset+j)%destinations.Count];
                if(e.kind!=53&&e.edge>=0&&Serving(e)&&!MappedArt.InsideBuilding(e.p))return e;
            }
            return destinations.Count>0?destinations[offset%destinations.Count]:null;
        }
        internal readonly Dictionary<MapFeature,Entry> roofs=new();
        internal readonly Dictionary<MapFeature,List<Entry>> fixtures=new();
        internal IEnumerable<Entry> DetailNear(Vector3 p){
            int t=RealRegion.Chunk(TileAt(p)),x=t%RealRegion.Across,z=t/RealRegion.Across;
            for(int j=Max(0,z-1);j<=Min(RealRegion.Across-1,z+1);j++)
            for(int i=Max(0,x-1);i<=Min(RealRegion.Across-1,x+1);i++){
                var rows=details[i+j*RealRegion.Across];
                if(rows!=null)foreach(var s in rows)yield return s;
            }
        }
        static Vector3 Snap(Vector3 p,Vector3 a,Vector3 b){
            var v=b-a;
            return a+v*Clamp01(Vector3.Dot(p-a,v)/Max(.0001f,v.sqrMagnitude));
        }
        // Index walls by overlapping 64 metre cells once, before streaming starts.
        void IndexDetail(RealRegion region){
            var walls=new List<(Vector3 a,Vector3 b)>[16384];
            var buildings=new List<MapFeature>[16384];
            foreach(var chunk in region.regions)if(chunk!=null)foreach(var f in chunk){
                if(f.type!=1||f.minHeight>.5f||f.height<2.5f||removed.Contains(f))continue;
                var p=f.points;
                int n=f.rings?.Length>1?f.rings[1]:p.Length;
                if(n<3)continue;
                float area=0;
                var bounds=new Bounds(p[0],Vector3.zero);
                for(int i=0;i<n;i++){
                    var a=p[i]-p[0];var b=p[(i+1)%n]-p[0];
                    area+=a.x*b.z-a.z*b.x;bounds.Encapsulate(p[i]);
                }
                int lo=Cell(bounds.min),hi=Cell(bounds.max);
                for(int j=lo/128;j<=hi/128;j++)for(int i=lo%128;i<=hi%128;i++)
                    (buildings[i+128*j]??=new()).Add(f);
                for(int i=0;i<n;i++){
                    var a=p[i];var b=p[(i+1)%n];
                    if((b-a).sqrMagnitude<1)continue;
                    lo=Cell(Vector3.Min(a,b)-Vector3.one*16);hi=Cell(Vector3.Max(a,b)+Vector3.one*16);
                    for(int j=lo/128;j<=hi/128;j++)for(int u=lo%128;u<=hi%128;u++)
                        (walls[u+128*j]??=new()).Add(area<0?(b,a):(a,b));
                }
            }
            var fronts=new HashSet<int>();
            foreach(int k in new[]{49,41,42,43,44,45,46,47,50,51,52,53,54,55,56}){
                if(category[k]==null)continue;
                foreach(var s in category[k]){
                    int c=Cell(s.p);
                    if(k==46||k==47){
                        if(buildings[c]==null)continue;
                        MapFeature winner=null;
                        float best=float.MaxValue;
                        foreach(var f in buildings[c]){
                            var p=f.points;
                            int n=f.rings?.Length>1?f.rings[1]:p.Length;
                            bool inside=false;var mid=Vector3.zero;
                            for(int i=0;i<n;i++){
                                var u=p[i];var v=p[(i+1)%n];mid+=u;
                                if((u.z>s.p.z)!=(v.z>s.p.z)&&s.p.x<u.x+(s.p.z-u.z)*(v.x-u.x)/(v.z-u.z))inside=!inside;
                            }
                            float d=(mid/n-s.p).sqrMagnitude;
                            if(inside&&d<best){best=d;winner=f;}
                        }
                        if(winner==null)continue;
                        if(k==46)roofs[winner]=s;
                        else{
                            if(!fixtures.TryGetValue(winner,out var list))fixtures[winner]=list=new();
                            list.Add(s);
                        }
                        continue;
                    }
                    if(k is 41 or 49||k==42&&s.a<6){
                        if(walls[c]==null)continue;
                        bool door=k==42;
                        var pos=s.p;float best=door?9:256;
                        s.edge=Near(s.p,35,out var curb);
                        foreach(var w in walls[c]){
                            var point=Snap(pos,w.a,w.b);
                            var normal=Right((w.b-w.a).normalized);
                            float d=(pos-point).sqrMagnitude;
                            if(!door&&s.edge>=0)d+=Max(0,-Vector3.Dot(curb-point,normal))*3;
                            if(d>=best)continue;
                            best=d;s.p=point+normal*.16f;s.q=normal;
                        }
                        if(s.q.sqrMagnitude<.9f)continue;
                        float width=door?1.6f:5;
                        if(!fronts.Add(RoundToInt(s.p.x/width)+8192*RoundToInt(s.p.z/width)+(door?60000000:0)))continue;
                        if(!door)destinations.Add(s);
                    }
                    if(k==43){
                        int lo=Cell(Vector3.Min(s.p,s.q)-Vector3.one*3),hi=Cell(Vector3.Max(s.p,s.q)+Vector3.one*3);
                        for(int y=lo/128;y<=hi/128;y++)for(int x=lo%128;x<=hi%128;x++)
                            (walks[x+128*y]??=new()).Add(s);
                    }
                    if(k==45){
                        if(s.a>=4){
                            int edge=Near((s.p+s.q)*.5f,10,out _);
                            if(edge<0||graph.spans[edge].half<3)continue;
                            s.edge=edge;
                            var offset=Right((s.q-s.p).normalized)*s.b*(graph.spans[edge].half-(s.a==4?1:0));
                            s.p+=offset;s.q+=offset;
                            for(float m=0;m<(s.q-s.p).magnitude;m+=8)bays.Add(TileAt(s.p+(s.q-s.p).normalized*m));
                        }
                        bays.Add(TileAt(s.p));
                    }
                    if(k==51){inventory.Add(TileAt(s.p));trees.Add(TreeKey(s.p));}
                    if(k==53)destinations.Add(s);
                    if(k==56&&s.b==1)construction.Add(s.p);
                    (details[RealRegion.Chunk(TileAt(s.p))]??=new()).Add(s);
                }
            }
        }
        internal void Sidewalk(ref Vector3 p,Vector3 dir,float lane){
            var list=walks[Cell(p)];
            if(list==null)return;
            var target=p;float best=6.25f;
            foreach(var s in list){
                if(Abs(Vector3.Dot(dir,(s.q-s.p).normalized))<.76f)continue;
                var foot=Snap(p,s.p,s.q);
                float d=(foot-p).sqrMagnitude;
                if(d>=best)continue;
                best=d;target=foot+Right(dir)*Clamp(lane,-1,1)*Min(.6f,s.a*.0022f);
                target.y=Max(.11f,p.y);
            }
            p=Vector3.Lerp(p,target,.82f*(1-best/6.25f));
        }
        static void Bay(Entry s,out Vector3 dir,out Vector3 step,out int count){
            dir=s.a==3?Vector3.forward:(s.q-s.p).normalized;
            float interval=s.a==4?6:s.a==5?3.65f:2.65f;
            count=s.a<4?1:FloorToInt((s.q-s.p).magnitude/interval);
            step=s.a<4?Vector3.zero:dir*interval;
            if(s.a==5)dir=(dir+Right(dir)*s.b).normalized;
            if(s.a==6)dir=Right(dir)*s.b;
        }
        internal void DetailParking(Vector3 center){
            foreach(var s in DetailNear(center)){
                if(s.kind!=45||s.a==2||(s.p-center).sqrMagnitude>215*215)continue;
                Bay(s,out var dir,out var step,out int n);
                for(int i=0;i<n;i++){
                    var p=s.p+step*(i+.5f);
                    if(Geo.Hash((uint)(p.x*771+p.z*103+hour/4))%100>63)continue;
                    int k=s.edge>=0?s.edge:Near(p,12,out _);
                    if(k>=0&&(NoParking(k,p)||Crossing(p)||(Features(k)&(Cycle|Express|Link))!=0))continue;
                    if(graph.PortalClearance(p)||InBuilding(p))continue;
                    parked.Add(Matrix4x4.TRS(p+Vector3.up*.085f,Quaternion.LookRotation(dir),Vector3.one));
                    if(parked.Count>=300)return;
                }
            }
        }
    }
}
