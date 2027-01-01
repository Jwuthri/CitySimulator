using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        WalkField walking;
        WalkField Walking()
        {
            walking=sim.Geometry;
            walking.Revision(FastRouteRevision,rail,buses,traffic,metro);
            return walking;
        }

        Vector3 SafeDoorstep(int lot,int access)=>Walking().Doorstep(lot,access);
        Vector3 SafePlatform(Vector3 point,Vector3 door)=>Walking().Platform(point,door);

        // The street solver ends at the gate. The station supplies the
        // remaining walk to the reserved carriage on the correct level.
        Vector3 StationAccess(Ticket t,bool end)
        {
            if(t.network<Passengers.M)return passengers.Platform(t,end);
            int tile=passengers.lines[t.network].stops[end?t.to:t.from];
            var field=Walking();
            if(passengers.Landing(t,end,out var side)&&side.High){
                var gate=side.Gate(!end);
                if(field.Check(gate,gate))return gate;
            }
            return field.Gate(tile,t.network);
        }

        // A -1 endpoint is a fixed stop or interchange. Other endpoints are
        // placeholders for actual street-facing building entrances.
        bool SafeWalkingPath(List<Vector3> path,int from,int to,ref int board,ref int alight)
        {
            var field=Walking();
            Vector3 start=from<0&&path.Count>0?path[0]:from<0?default:field.Doorstep(from,AccessStreet(from));
            Vector3 end=to<0&&path.Count>0?path[path.Count-1]:to<0?default:field.Doorstep(to,AccessStreet(to));
            // Route the public leg curb to curb and join the private
            // approaches afterwards. Don't let smoothing cut the corner.
            bool rearA=from>=0&&HomeFronts.Rear(tiles[from]),rearB=to>=0&&HomeFronts.Rear(tiles[to]);
            if(rearA||rearB){
                var a=start;var b=end;var cornerA=start;var cornerB=end;
                if(rearA)HomeFronts.Points(from,tiles[from].homeWalk-1,out start,out cornerA,out a);
                if(rearB)HomeFronts.Points(to,tiles[to].homeWalk-1,out end,out cornerB,out b);
                if((!rearA||field.Check(start,cornerA)&&field.Check(cornerA,a))&&
                   (!rearB||field.Check(end,cornerB)&&field.Check(cornerB,b))&&
                   field.Route(path,a,b,from>=0&&!rearA,to>=0&&!rearB,ref board,ref alight)){
                    if(rearA){
                        path.Insert(0,cornerA);path.Insert(0,start);
                        if(board>=0){board+=2;alight+=2;}
                    }
                    if(rearB){path.Add(cornerB);path.Add(end);}
                    return true;
                }
            }
            if(field.Route(path,start,end,from>=0,to>=0,ref board,ref alight))return true;
            // A narrow doorway may be reachable from only one search grid.
            // Reverse once, keeping the same physical entry and exit points.
            if(board<0&&alight<0){
                path.Reverse();
                if(field.Route(path,end,start,to>=0,from>=0,ref board,ref alight)){
                    path.Reverse();
                    return true;
                }
            }
            path.Clear();board=alight=-1;return false;
        }

        // Shopping and leisure share many of the same pairs of doorways.
        // Reuse bounded geometry across families and camera sweeps, but never
        // across a city, a changed frontage or a new street layout.
        struct ErrandPath
        {
            internal int from,to,network,day,water;
            internal List<Vector3> points;
        }
        readonly ErrandPath[] errandPaths=new ErrandPath[256];
        WalkField errandField;
        bool BuildOutingRoute(int from,int to,List<Vector3> path)
        {
            path.Clear();
            if((uint)from>=Count||(uint)to>=Count||from==to)return false;
            var field=Walking();
            if(errandField!=field){
                errandField=field;
                System.Array.Clear(errandPaths,0,errandPaths.Length);
            }
            int bucket=(int)(Geo.Hash(unchecked((uint)(from*2399+to)))&255);
            ref var entry=ref errandPaths[bucket];
            if(entry.points!=null&&entry.from==from&&entry.to==to&&
                entry.network==FastRouteRevision&&entry.day==sim.Revision&&entry.water==(traffic?.Conditions.WalkRestrictions??0)){
                path.AddRange(entry.points);
                return path.Count>1;
            }
            int first=AccessStreet(from),last=AccessStreet(to);
            if(!AppendWalk(path,from,to,first,last,default,default)||!HasStride(path)){
                path.Clear();
                if(AppendWalk(path,to,from,last,first,default,default)&&HasStride(path))path.Reverse();
                else{
                    // Dense survey blocks can share a frontage or have a
                    // pedestrian passage between separate road components.
                    var a=field.Doorstep(from,first);
                    var b=field.Doorstep(to,last);
                    if((a-b).sqrMagnitude<.04f||!field.Interchange(path,a,b,true)||!HasStride(path)){
                        path.Clear();
                        if((uint)first<Count&&(uint)last<Count&&RealRegion.Active)
                            field.FrontageWalk(path,from,to,first,last);
                    }
                }
            }
            entry.from=from;entry.to=to;
            entry.network=FastRouteRevision;entry.day=sim.Revision;entry.water=traffic?.Conditions.WalkRestrictions??0;
            entry.points??=new List<Vector3>(32);
            entry.points.Clear();
            entry.points.AddRange(path);
            return path.Count>1;
        }

        static bool HasStride(List<Vector3> path){
            for(int i=1;i<path.Count;i++)
                if((path[i]-path[0]).sqrMagnitude>=.04f)return true;
            return false;
        }

        // QA bypasses the result cache, including at the instant of an edit.
        bool WalkingSegmentClear(Vector3 a,Vector3 b)=>Walking().Check(a,b);
        bool WalkingPathClear(List<Vector3> path,int board=-1,int alight=-1)
        {
            if(path.Count<2||(board<0)!=(alight<0)||board>=0&&(board>=alight||alight>=path.Count))return false;
            var field=Walking();
            for(int i=1;i<path.Count;i++){
                if(board>=0&&i>board&&i<=alight)continue;
                if(!field.Check(path[i-1],path[i]))return false;
            }
            return true;
        }
    }

    internal sealed partial class WalkField
    {
        struct Entrance
        {
            public int lot,street,revision;
            public Vector3 point;
        }

        readonly Entrance[] entrances=new Entrance[4096];
        readonly List<Vector3> result=new List<Vector3>(256);

        // Co-located survey entrances and enclosed yards can use the public
        // pavement at the address. Keep each endpoint on its own frontage.
        internal void FrontageWalk(List<Vector3> path,int from,int to,int first,int last)
        {
            var start=Nearest(Curves.Center(map,first)+Vector3.up*Streets.Surface);
            var end=Nearest(Curves.Center(map,last)+Vector3.up*Streets.Surface);
            for(int side=0;side<2;side++){
                var a=Gate(first,from<to?side:1-side);
                var b=Gate(last,from<to?1-side:side);
                if((a-b).sqrMagnitude>.25f&&Interchange(path,a,b,true))return;
            }
            if((start-end).sqrMagnitude>.25f&&Interchange(path,start,end,true))return;
            path.Clear();
            if(first!=last)return;
            // Resolve a shared curb by projecting the two addresses onto
            // the same short strip of clear pavement in building order.
            var order=Footprint.At(to,map[to]).Center-Footprint.At(from,map[from]).Center;
            for(float d=6;d>=1.5f;d*=.5f){
                for(int i=0;i<directions.Length;i++){
                    // A doorway hard against a wall can still have a clear
                    // path along one side of the street. Use the longest
                    // visible run within the frontage, in either direction.
                    var edge=start+directions[i]*d;
                    if(!Dry(start)||!Dry(edge)||!ClearLink(start,edge,true))continue;
                    var dot=Vector3.Dot(order,directions[i]);
                    bool forward=Abs(dot)<.001f?from<to:dot>0;
                    path.Add(forward?start:edge);path.Add(forward?edge:start);
                    return;
                }
            }
        }

        // Return the last visible point before the first wall. Monotonic
        // segment queries work even when the ray crosses multiple buildings.
        Vector3 Approach(Vector3 street,Vector3 target)
        {
            if(Free(street,target))return target;
            float low=0,high=1;
            for(int j=0;j<8;j++){
                float t=(low+high)*.5f;
                if(Free(street,Vector3.Lerp(street,target,t)))low=t;else high=t;
            }
            float back=.56f/Max(.1f,Vector3.Distance(street,target));
            return Vector3.Lerp(street,target,Max(0,low-back));
        }

        static readonly Vector3[] directions=Compass();
        static Vector3[] Compass()
        {
            var rays=new Vector3[16];
            for(int i=0;i<rays.Length;i++){
                float angle=i*PI/8;
                rays[i]=new Vector3(Cos(angle),0,Sin(angle));
            }
            return rays;
        }
        internal Vector3 Nearest(Vector3 p)
        {
            if(Dry(p)&&Free(p,p))return p;
            for(float d=.72f;d<=53;d*=1.55f)
                for(int j=0;j<directions.Length;j++){
                    Vector3 q=p+directions[j]*d;
                    if(Dry(q)&&Free(q,q))return q;
                }
            return p;
        }

        // Platforms are shared by thousands of journeys. Cache by the
        // physical exit, flushing on any map or network revision.
        readonly Entrance[] gates=new Entrance[512];
        readonly HashSet<int> entranceCells=new HashSet<int>();

        // A mapped street can run diagonally through its lot. Try both actual
        // curbs, then move along the block if a facade or junction is too close.
        internal bool MappedEntrance(int tile,out Vector3 point,out Vector3 forward)
        {
            point=forward=default;
            if(region==null||!map[tile].mapped)return false;
            var roads=MappedStreets.For(region);
            var center=Curves.Center(map,tile);
            int edge=roads.Closest(center,Vector3.zero,out _);
            if(edge<0)return false;
            var span=roads.spans[edge>>1];
            float along=Clamp(Vector3.Dot(center-span.origin,span.dir),0,span.length);
            var foot=span.origin+span.dir*along;
            // Preserve the tree row's spacing across bends and intersection cuts.
            float spacing=MappedArt.TreeSpacing(region.world,span.half*2);
            float gap=spacing*.5f-Repeat(along-span.treeMarker,spacing);
            bool InStreet(Vector3 p){
                int e=roads.Closest(p,Vector3.zero,out _);
                if(e<0)return false;
                var s=roads.spans[e>>1];
                var delta=p-s.origin;
                float d=Clamp(Vector3.Dot(delta,s.dir),0,s.length);
                return (delta-s.dir*d).sqrMagnitude<(s.half+1.54f)*(s.half+1.54f);
            }
            for(int i=0;i<9;i++)for(int sign=1;sign>=-1;sign-=2){
                float offset=i==0?gap:i==1?gap-Sign(gap)*spacing:
                    ((i-1)/2)*3.5f*(i%2==0?1:-1);
                forward=span.dir*sign;
                point=foot+span.dir*offset+MappedStreets.Right(forward)*(span.half+1.82f);
                var end=forward*1.65f;
                if(InStreet(point)||InStreet(point-end)||InStreet(point+end))continue;
                entranceCells.Clear();
                if(RailClear(point-end,point+end,1.62f,entranceCells))return true;
            }
            return false;
        }

        internal Vector3 Gate(int tile,int line)
        {
            int side=line&1;
            int index=(int)(Geo.Hash(unchecked((uint)tile))&255)*2+side;
            ref var gate=ref gates[index];
            if(gate.revision==revision&&gate.lot==tile+1)return gate.point;
            var point=FindGate(tile,side);
            gate=new Entrance{revision=revision,lot=tile+1,point=point};
            return point;
        }

        Vector3 FindGate(int tile,int line)
        {
            if(MappedEntrance(tile,out var entrance,out var forward)){
                var front=entrance-forward*1.88f+Vector3.up*Streets.Surface;
                if(Free(front,front)&&Dry(front))return front;
            }
            Vector3 center=Curves.Center(map,tile)+Vector3.up*Streets.Surface;
            // Choose a stable pavement on the side of a through street.
            // Distinct services at one interchange can use different exits.
            int links=Streets.Links(map,tile%N,tile/N);
            var side=(links&5)==5?Vector3.right:Vector3.forward;
            if((line&1)==1)side=-side;
            var curb=side*(map[tile].mapped?3.6f:4.84f);
            center=Nearest(center);
            if(Free(center,center+curb)&&Dry(center+curb))return center+curb;
            if(Free(center,center-curb)&&Dry(center-curb))return center-curb;
            return center;
        }

        internal bool DryWalk(List<Vector3> path)
        {
            for(int j=1;j<path.Count;j++){
                var a=path[j-1];var b=path[j];
                int steps=Max(1,CeilToInt(Vector3.Distance(a,b)/2));
                for(int k=0;k<=steps;k++)if(!Dry(Vector3.Lerp(a,b,k/(float)steps)))return false;
            }
            return true;
        }

        internal Vector3 Platform(Vector3 point,Vector3 door)
        {
            if(Free(point,door))return point;
            if(Free(door,door)){
                Vector3 p=Approach(door,point);
                p.y=point.y;
                if(Free(door,p))return p;
            }
            // A train can pass deep under a street building. Find a clear
            // surface connection even when the virtual cutaway door is below it.
            return Nearest(point);
        }

        internal Vector3 Doorstep(int lot,int access)
        {
            if((uint)lot>=map.Length)return default;
            lot=Footprint.Owner(map,lot);
            int slot=(int)(Geo.Hash(unchecked((uint)lot*2654435761u^(uint)access))&4095);
            ref var entry=ref entrances[slot];
            if(entry.revision==revision&&entry.lot==lot&&entry.street==access)return entry.point;
            ref var t=ref map[lot];
            if(t.garden!=0&&Gardens.For(map).Get(t.garden) is GardenPlan park){
                int gate=park.Entry(map,access);
                if(gate>=0){
                    var approach=Nearest(park.Door(gate));
                    entry=new Entrance{lot=lot,street=access,revision=revision,point=approach};
                    return approach;
                }
            }
            if(HomeFronts.Rear(t)){
                HomeFronts.Points(lot,t.homeWalk-1,out var door,out _,out _);
                return door;
            }
            var box=Footprint.At(lot,t);
            var center=box.Center+Vector3.up*Streets.Surface;
            bool street=(uint)access<map.Length&&map[access].kind==Kind.Road;
            var anchor=street?Curves.Center(map,access)+Vector3.up*Streets.Surface:center;
            anchor=Nearest(anchor);
            Vector3 target=center;
            if(t.parcel.Active){
                var r=t.wings.Entrance(t.parcel.Width,t.parcel.Depth);
                var door=parcels.sites.TryGetValue(lot,out var plot)&&plot.Envelope(t) is BlockEnvelope block
                    ?new Vector3(block.doorX,0,block.doorZ-.72f):new Vector3(r.center.x,0,Floor((r.yMin-.96f)*2)*.5f);
                target=center+Quaternion.Euler(0,t.parcel.yaw,0)*door;
                if(Free(target,target)){
                    entry=new Entrance{lot=lot,street=access,revision=revision,point=target};
                    return target;
                }
            }else if(!t.mapped){
                // A footprint may extend six cells away from its address.
                // Aim horizontally or vertically at the actual frontage cell.
                target.x=Clamp(anchor.x,box.X*Size,box.Right*Size);
                target.z=Clamp(anchor.z,box.Z*Size,box.North*Size);
            }else if(region!=null){
                // Several survey fragments can share an owner. Aim towards
                // the closest exterior facade, preferring a known storefront.
                var district=region.regions[RealRegion.Chunk(lot)];
                float best=float.PositiveInfinity;
                if(district!=null)foreach(var f in district){
                    if(f.type!=1||f.tile!=lot||f.minHeight>2.05f)continue;
                    int n=f.rings!=null&&f.rings.Length>1?f.rings[1]:f.points.Length;
                    for(int j=0;j<n;j++){
                        Vector3 p=(f.points[j]+f.points[(j+1)%n])*.5f;
                        float score=(p-anchor).sqrMagnitude*(j==f.frontage?.45f:1);
                        if(score>=best)continue;
                        best=score;target=p;target.y=Streets.Surface;
                    }
                }
            }
            // A parked vehicle can stop Approach at the centre of the carriageway.
            // Resolve the gate from the school side of the pavement instead.
            if(street&&t.kind==Kind.School&&!t.mapped&&!t.parcel.Active&&map[access].curveTo==0){
                var road=Curves.Center(map,access)+Vector3.up*Streets.Surface;
                var inward=target-road;inward.y=0;
                if(inward.sqrMagnitude>64){
                    inward.Normalize();
                    var along=new Vector3(-inward.z,0,inward.x);
                    // The collision margin reserves the last .44 m of sidewalk.
                    for(int k=0;k<7;k++){
                        var pavement=road+inward*7.36f+along*((k%2==0?1:-1)*((k+1)/2)*.92f);
                        if(!Dry(pavement)||!Free(pavement,pavement))continue;
                        entry=new Entrance{lot=lot,street=access,revision=revision,point=pavement};
                        return pavement;
                    }
                }
            }
            var point=Approach(anchor,target);
            if(!Free(point,point))point=Nearest(anchor);
            entry=new Entrance{lot=lot,street=access,revision=revision,point=point};
            return point;
        }

        // Move a mapped sidewalk point back toward its own street if the
        // nominal lane offset lands inside a facade. Otherwise omit the
        // obstructed control point and safely bridge to the next usable one.
        bool Retreat(Vector3 before,Vector3 point,Vector3 after,out Vector3 adjusted)
        {
            adjusted=point;
            if(Free(point,point))return true;
            Vector3 d=after-before;d.y=0;
            if(d.sqrMagnitude<.001f)return false;
            d.Normalize();
            var right=new Vector3(d.z,0,-d.x);
            for(float offset=.8f;offset<=4;offset+=.8f){
                Vector3 q=point-right*offset;
                if(Dry(q)&&Free(q,q)){adjusted=q;return true;}
                q=point+right*offset;
                if(Dry(q)&&Free(q,q)){adjusted=q;return true;}
            }
            return false;
        }

        bool Leg(List<Vector3> path,int first,int last,Vector3 start,Vector3 end,bool lotA,bool lotB)
        {
            if(!Free(start,start)||!Free(end,end))return false;
            if(Shortcut(path,first,last,start,end,result))return true;
            int begin=result.Count;
            result.Add(start);
            budget=380;
            for(int j=first+1;j<last;j++){
                var p=path[j];
                var prev=result[result.Count-1];
                if((p-prev).sqrMagnitude<.0009f)continue;
                if(Free(prev,p)){result.Add(p);continue;}
                if(!Retreat(prev,p,j+1==last?end:path[j+1],out p))continue;
                if((p-prev).sqrMagnitude<.0009f)continue;
                if(Connect(prev,p))continue;
                // A surveyed address can be inside a completely enclosed
                // courtyard. Use its adjacent public sidewalk in that case.
                if(lotA&&result.Count==begin+1&&(p-start).sqrMagnitude<30*30){
                    result[begin]=p;
                    lotA=false;
                    budget=160;
                }
            }
            var tail=result[result.Count-1];
            if(result.Count>begin+1&&(tail-end).sqrMagnitude<.0009f){
                if(Free(result[result.Count-2],end)){result[result.Count-1]=end;return true;}
            }
            if(Connect(tail,end))return true;
            // Back out of an inaccessible alley before abandoning a leg.
            int stop=Max(begin,result.Count-12);
            for(int k=result.Count-2;k>=stop;k--){
                if(!Free(result[k],end))continue;
                result.RemoveRange(k+1,result.Count-k-1);
                result.Add(end);return true;
            }
            if(!lotB||(tail-end).sqrMagnitude>30*30)return false;
            var near=Approach(tail,end);
            if(!Free(tail,near))return false;
            result.Add(near);return true;
        }

        internal bool Route(List<Vector3> path,Vector3 start,Vector3 end,bool lotA,bool lotB,ref int board,ref int alight)
        {
            result.Clear();
            if(path.Count<2||(board<0)!=(alight<0))return false;
            if(board>=0){
                if(board>=alight||alight>=path.Count)return false;
                int a=board,b=alight;
                if(!Leg(path,0,a,start,path[a],lotA,false))return false;
                board=result.Count-1;
                for(int i=a+1;i<b;i++)result.Add(path[i]);
                alight=result.Count;
                if(!Leg(path,b,path.Count-1,path[b],end,false,lotB))return false;
            }else if(!Leg(path,0,path.Count-1,start,end,lotA,lotB))return false;
            path.Clear();path.AddRange(result);
            return true;
        }
    }
}
