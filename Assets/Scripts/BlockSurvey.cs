using UnityEngine;
using System.Collections.Generic;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven {
    public sealed partial class Mayor {
        readonly HashSet<int> pinnedLots=new();
        int passageArea;
        bool FixedTitle(int i)=>reviewSites[i]?.yardOrigin!=null||pinnedLots.Contains(RowId(i))||drawnSites.Contains(RowId(i))||reviewTiles[i].blockForm==4;

        // Intersect a rear seam with the near sidewalk of the original quadratic.
        // Reject folds and intersections behind the seam. Never extrapolate the bend.
        static bool CurbHit(Tile road,Vector3 q,Vector3 dir,out Vector3 hit){
            Vector3 At(float t)=>Curves.Position(road.curveA,road.curveC,road.curveB,t);
            Vector3 Curb(float t){
                var p=At(t);var axis=(At(t+.0005f)-At(t-.0005f)).normalized;
                var n=new Vector3(axis.z,0,-axis.x);
                return p-n*Sign(Vector3.Dot(dir,n))*(road.RoadWidth*.5f+.65f);
            }
            var across=new Vector3(dir.z,0,-dir.x);
            float Side(float t)=>Vector3.Dot(Curb(t)-q,across);
            hit=default;float best=100;
            float prev=Side(0);
            for(int k=1;k<=64;k++){
                float lo=(k-1)/64f,hi=k/64f,next=Side(hi);
                if(prev*next<=0){
                    for(int j=0;j<14;j++){
                        float mid=(lo+hi)*.5f;
                        if(prev*Side(mid)<=0)hi=mid;else lo=mid;
                    }
                    var p=Curb((hi+lo)*.5f);
                    float depth=Vector3.Dot(p-q,dir);
                    if(depth>=12&&depth<best&&Abs(Vector3.Dot(p-q,across))<.03f){
                        hit=p;best=depth;
                    }
                }
                prev=next;
            }
            return best<100;
        }

        // Follow a snapped 4 m strip between two adjoining properties.
        bool ReserveWalk(Vector3 origin,Vector3 normal,float half,Tile road,bool curve){
            int i=rowIndex;
            if(FixedTitle(i))return false;
            var site=reviewSites[i];
            if(!site.free)return false;
            var along=(site.Point(1)-site.Point(0)).normalized;
            // Only the shared seam must align. The other two sides may taper.
            for(int end=0;end<2;end++){
                var edge=site.Point(end);
                int rear=end==0?site.ring.Length-1:2;
                var dir=(site.Point(rear)-edge).normalized;
                if(Abs(Vector3.Dot(normal,dir))<.999f||Abs(Vector3.Dot(dir,along))>.001f)continue;
                // A chamfer can shorten the shared edge. Require a common
                // curb endpoint and a collinear stretch, not equal rear depths.
                int j=reviewSites.FindIndex(p=>{
                    if(p==null||p==site||!p.free||p.ring[1-end]!=site.ring[end])return false;
                    var other=p.Point(end==0?2:p.ring.Length-1)-edge;
                    return Vector3.Dot(other,dir)>=12&&Vector3.Cross(other,dir).magnitude<.025f;
                });
                if(j<0||FixedTitle(j))continue;
                float offset=Vector3.Dot(Promenade.World(Promenade.Snap(edge))-edge,along);
                var start=edge+along*offset;
                float length=Vector3.Dot(origin-start,dir)-half;
                if(curve){
                    if(!CurbHit(road,start,dir,out var curb))continue;
                    length=Vector3.Dot(curb-start,dir);
                }
                if(length<=site.fit.Depth+12)continue;
                var points=new List<Vector2Int>();
                JoinPath(tiles,points,Promenade.Snap(start-dir*2));
                JoinPath(tiles,points,Promenade.Snap(start+dir*(length+2)));
                // A narrow street fits two snapped path stations inside a
                // single tile. Only the station nearest the curb may remain.
                while(points.Count>1&&Promenade.Owner(points[0])==Promenade.Owner(points[1])&&
                    Promenade.Owner(points[0])>=0&&tiles[Promenade.Owner(points[0])].kind==Kind.Road)points.RemoveAt(0);
                if(curve){
                    while(points.Count>1&&tiles[Promenade.Owner(points[^2])].kind==Kind.Road)points.RemoveAt(points.Count-1);
                    for(int step=0;step<3&&tiles[Promenade.Owner(points[^1])].kind!=Kind.Road;step++)
                        JoinPath(tiles,points,Promenade.Snap(start+dir*(length+6+step*4)));
                    if(!Curves.Curved(tiles[Promenade.Owner(points[^1])]))continue;
                }
                var way=new Promenade{points=points.ToArray(),easement=true};
                if(way.Survey(tiles)!=null)continue;
                CurveParcel Trim(CurveParcel old,int k){
                    var ring=(Vector2Int[])old.ring.Clone();
                    var delta=Vector2Int.RoundToInt(new Vector2(along.x,along.z)*(100*(offset+(k==0?2:-2))));
                    ring[k]+=delta;ring[k==0?ring.Length-1:2]+=delta;
                    var p=new CurveParcel{free=true,streetLot=old.streetLot,ring=ring,street=old.street};
                    if(p.SurveyShape()!=null||!Curves.AttachShape(tiles,p)||ParcelConflict(tiles,ParcelBook.For(tiles),p)!=null)return null;
                    int id=p.cells.Contains(old.address)?old.address:p.cells.Find(cell=>tiles[cell].kind==Kind.Empty&&!reviewSites.Exists(s=>s!=old&&s.address==cell));
                    if(id==0||p.cells.Exists(cell=>metro.Overhead(cell)||rail.Overhead(cell)||tiles[cell].metroStop))return null;
                    p.Assign(id);return p;
                }
                var a=Trim(site,end);var b=Trim(reviewSites[j],1-end);
                if(a==null||b==null||a.address==b.address)continue;
                bool Fits(CurveParcel p,int index,out Tile t){
                    var prior=reviewTiles[index];prior.parcel=default;
                    t=p.Measure(p.Plan(prior));
                    if(BoundaryIssue(p,t)!=null)return false;
                    var lot=new ParkingLot(p.address,t,p.street,p.fit.yaw,p);
                    return t.wings.Valid()&&lot.fromStreet!=null&&lot.usable==lot.bays.Count&&t.rules.Allows(t.wings);
                }
                if(!Fits(a,i,out var first)||!Fits(b,j,out var second))continue;
                reviewSites[i]=a;reviewTiles[i]=first;reviewSites[j]=b;reviewTiles[j]=second;
                crossing=way;passageArea=RoundToInt(length*4);return true;
            }
            return false;
        }
    }
}
