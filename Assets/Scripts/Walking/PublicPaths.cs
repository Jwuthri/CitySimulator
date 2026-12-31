using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    // Integer points are landscape grid coordinates at the garden's 4 m pitch.
    [Serializable] internal sealed class Promenade
    {
        public Vector2Int[] points;
        public int width=2,rail,spacing=4,fixture,opening=-1;
        public bool shut,easement;
        // A two metre half-width includes the planting setback. Use the
        // same swept strip for the draft and restored parcel registry.
        internal bool Overlaps(CurveParcel site){
            if(!easement)return Array.Exists(points,q=>site.cells.Contains(Owner(q)));
            for(int j=1;j<points.Length;j++){
                var a=World(points[j-1]);var b=World(points[j]);var m=(a+b)*.5f;
                float x=Abs(a.x-b.x)*.5f+1.98f,z=Abs(a.z-b.z)*.5f+1.98f;
                if(site.free&&site.Contains(m))return true;
                for(int k=0;k<site.ring.Length;k++)
                    if(WalkField.Box(site.Point(k),site.Point((k+1)%site.ring.Length),m.x,m.z,x,z))return true;
            }
            return false;
        }
        [NonSerialized] internal bool open;
        [NonSerialized] internal float length;
        [NonSerialized] internal Vector3[] trace;
        internal static Vector3 World(Vector2Int q)=>new Vector3(q.x*4-6,.115f,q.y*4-6);
        internal static Vector2Int Snap(Vector3 v)=>new Vector2Int(RoundToInt((v.x+6)/4),RoundToInt((v.z+6)/4));
        internal static int Owner(Vector2Int q)=>((uint)q.x>=4*N||(uint)q.y>=4*N)?-1:Index(q.x/4,q.y/4);
        internal float Breadth=>width==1?1.5f:width==2?2.4f:3.4f;
        internal int Price=>points.Length<2?0:(points.Length-1)*((width==0?0:width*4+2)+rail*3)+(fixture==0?0:((points.Length-1)/spacing)*14);
        internal Promenade Copy()=>(Promenade)MemberwiseClone();
        internal static GardenPlan At(Tile[] map,Vector2Int q,out int cell){
            cell=-1;
            int id=Owner(q);
            if(id<0||map[id].kind!=Kind.Park)return null;
            var p=Gardens.For(map).Get(map[Footprint.Owner(map,id)].garden);
            if(p==null)return null;
            var o=Snap(p.Center+p.Local(0));
            int x=q.x-o.x,y=q.y-o.y;
            if((uint)x>=p.width||(uint)y>=p.depth)return null;
            cell=x+y*p.width;return p;
        }
        internal string Survey(Tile[] map){
            open=false;length=0;
            if(points==null||points.Length<2||points.Length>256||width<0||width>3||rail<0||rail>2||
               width+rail==0||fixture<0||fixture>2||spacing<2||spacing>8||opening< -1||opening>=points.Length)
                return "Choose two points up to 1 km apart";
            trace=new Vector3[points.Length];
            bool closed=shut;
            for(int i=0;i<points.Length;i++){
                var q=points[i];int id=Owner(q);
                if(id<0||i>0&&(points[i-1]-q).sqrMagnitude!=1)return "Keep the path connected";
                ref var t=ref map[id];
                if(t.mapped||t.land!=Land.Plain||Bay.Protected(id)||t.district.historic||t.walkEdges!=0||
                    t.metroStop||t.Median!=0||RealRegion.Active&&RealRegion.Current.owners[id]>=0)return "Keep protected sites clear";
                trace[i]=World(q);
                if(i>0)length+=4;
                if(easement&&(t.kind==Kind.Empty||t.parcel.Active)&&ParcelBook.For(map).At(id,out var sites)){
                    foreach(var s in sites)if(Overlaps(s))return "Keep passage clear of private land";
                    continue;
                }
                if(t.kind==Kind.Empty&&!ParcelBook.For(map).Occupied(id)){
                    if(Curves.InBoulevard(map,id)||Ring.Corner(map,id))return "Keep the road edge clear";
                    continue;
                }
                if(t.kind==Kind.Road&&width!=0&&(i==0||i==points.Length-1)){
                    var other=points[i==0?1:i-1];
                    if(Owner(other)==id||!easement&&Curves.Curved(t)||t.slip!=0||t.roundabout)return "End at the nearest straight curb";
                    closed|=t.submergedRoad;continue;
                }
                var p=At(map,q,out int cell);
                if(p==null||width==0)return "Use public land or a designed plaza";
                int k=p.Item(cell);
                if(!GardenPlan.Paved(k))return "Follow paving between two entrances";
                for(int d=-1;d<=1;d+=2){
                    if(i+d<0||i+d>=points.Length||At(map,points[i+d],out _)==p)continue;
                    if(k!=GardenPlan.Gate||Vector3.Dot(GardenPlan.Dir(p.Edge(cell)),World(points[i+d])-World(q))<3)
                        return "Cross the boundary at a marked entrance";
                }
                closed|=t.build>0||Catalog.Funding(t)==0||p.privateGate||p.Closed(cell);
            }
            open=width!=0&&!closed;return null;
        }
    }

    internal sealed class PublicPaths
    {
        static readonly ConditionalWeakTable<Tile[],PublicPaths> all=new();
        internal static PublicPaths For(Tile[] map)=>all.GetValue(map,_=>new PublicPaths());
        internal static void Share(Tile[] map,Tile[] past)=>all.Add(past,For(map));
        internal Promenade[] lines=Array.Empty<Promenade>();
        internal readonly HashSet<int> occupied=new();
        readonly HashSet<(Vector2Int,Vector2Int)> segments=new();
        internal void Refresh(Tile[] map){
            foreach(int id in occupied)map[id].publicPath=false;
            occupied.Clear();segments.Clear();
            foreach(var path in lines){
                if(path.Survey(map)!=null){path.trace=null;continue;}
                if(path.open)for(int n=1;n<path.points.Length;n++){
                    segments.Add((path.points[n-1],path.points[n]));
                    segments.Add((path.points[n],path.points[n-1]));
                }
                foreach(var q in path.points){
                    int id=Promenade.Owner(q);
                    if(map[id].kind==Kind.Empty||map[id].parcel.Active){map[id].publicPath=true;occupied.Add(id);}
                }
            }
        }
        internal bool Entrance(int street,int neighbour){
            foreach(var path in lines){
                if(path.width==0||path.trace==null)continue;
                var q=path.points;
                if(Promenade.Owner(q[0])==street&&Promenade.Owner(q[1])==neighbour||
                   Promenade.Owner(q[^1])==street&&Promenade.Owner(q[^2])==neighbour)return true;
            }
            return false;
        }
        internal bool PublicSegment(Vector3 a,Vector3 b){
            if(segments.Count==0||(a-b).sqrMagnitude>16.1f)return false;
            var u=Promenade.Snap(a);var v=Promenade.Snap(b);
            return segments.Contains((u,v))&&(a-Promenade.World(u)).sqrMagnitude<.05f&&(b-Promenade.World(v)).sqrMagnitude<.05f;
        }
        internal bool Crosses(Vector3 a,Vector3 b){
            // A freestanding fence has a single optional 4 m opening.
            foreach(var path in lines){
                if(path.width!=0||path.trace==null)continue;
                for(int k=1;k<path.trace.Length;k++){
                    if(!path.shut&&k==path.opening)continue;
                    var u=path.trace[k-1];var v=path.trace[k];
                    if(WalkField.Box(a,b,(u.x+v.x)/2,(u.z+v.z)/2,Abs(u.x-v.x)/2+.23f,Abs(u.z-v.z)/2+.23f))return true;
                }
            }
            return false;
        }
        internal void Restore(Tile[] map,Promenade[] saved){
            if(saved==null)return;
            if(saved.Length>256)throw new System.IO.InvalidDataException("Too many public paths");
            foreach(var path in saved)
                if(path?.points==null||path.points.Length<2||path.points.Length>256||path.spacing<2||path.spacing>8||
                    Array.Exists(path.points,q=>Promenade.Owner(q)<0))throw new System.IO.InvalidDataException("Invalid public path");
            lines=saved;Refresh(map);
        }
    }

    internal sealed partial class WalkField
    {
        readonly PublicPaths publicPaths;
        // Splice a public crossing into an outbound, inbound or ordinary foot
        // leg. A closed entrance removes the whole crossing from consideration.
        // Short access legs may need to turn at the edge of a block.
        // Validate both pieces with the same wall and water checks as a direct walk.
        bool Approach(Vector3 a,Vector3 b,out Vector3 elbow,ref float length){
            elbow=a;
            if(length<=.001f||Free(a,b))return true;
            for(int i=0;i<2;i++){
                var p=i==0?new Vector3(a.x,a.y,b.z):new Vector3(b.x,b.y,a.z);
                if(!Free(a,p)||!Free(p,b))continue;
                length=Vector3.Distance(a,p)+Vector3.Distance(p,b);elbow=p;return true;
            }
            return false;
        }
        internal bool Shortcut(List<Vector3> path,int first,int last,Vector3 start,Vector3 end,List<Vector3> target){
            if(publicPaths.lines.Length==0)return false;
            float best=0;Vector3 prev=start;
            for(int k=first+1;k<=last;k++){var p=k==last?end:path[k];best+=Vector3.Distance(prev,p);prev=p;}
            Promenade picked=null;bool reverse=false;Vector3 entry=start,exit=end;
            foreach(var link in publicPaths.lines){
                if(!link.open||link.trace==null||link.length>best+.25f)continue;
                var a=link.trace[0];var b=link.trace[^1];
                bool backwards=(start-b).sqrMagnitude+(end-a).sqrMagnitude<(start-a).sqrMagnitude+(end-b).sqrMagnitude;
                if(backwards)(a,b)=(b,a);
                float approach=Vector3.Distance(start,a),departure=Vector3.Distance(end,b);
                float total=approach+link.length+departure;
                // An exact endpoint already passed the promenade survey. There
                // is no approach segment to test against a nearby parcel.
                if(Max(approach,departure)>128||total>best+.25f||
                    !Approach(start,a,out var incoming,ref approach)||!Approach(end,b,out var outgoing,ref departure))continue;
                total=approach+link.length+departure;
                if(total>best+.25f)continue;
                bool legal=true;
                for(int i=1;i<link.trace.Length;i++)if(publicPaths.Crosses(link.trace[i-1],link.trace[i])){legal=false;break;}
                if(!legal)continue;
                best=total;picked=link;reverse=backwards;entry=incoming;exit=outgoing;
            }
            if(picked==null)return false;
            target.Add(start);if(entry!=start)target.Add(entry);
            for(int i=0;i<picked.trace.Length;i++){
                var p=picked.trace[reverse?picked.trace.Length-1-i:i];
                if((p-target[^1]).sqrMagnitude>.001f)target.Add(p);
            }
            if(exit!=end)target.Add(exit);
            if((end-target[^1]).sqrMagnitude>.001f)target.Add(end);
            return true;
        }
    }
}
