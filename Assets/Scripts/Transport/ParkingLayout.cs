using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // One path is used in both directions. Distances are in metres, so a
    // driver's speed is independent of the number of points around a bend.
    internal sealed class ParkingPath
    {
        internal readonly List<Vector3> points=new List<Vector3>();
        readonly List<float> meters=new List<float>();
        internal float Length=>meters.Count==0?0:meters[meters.Count-1];
        internal void Reset(){points.Clear();meters.Clear();}
        internal Vector3 First=>points[0];
        internal Vector3 Last=>points[points.Count-1];
        internal void Add(Vector3 p){
            float d=points.Count==0?0:Vector3.Distance(p,Last);
            if(points.Count>0 && d<.01f)return;
            meters.Add(Length+d);points.Add(p);
        }
        internal Vector3 Point(float d){
            if(d<=0)return First;
            if(d>=Length)return Last;
            int i=meters.BinarySearch(d);
            if(i>=0)return points[i];
            i=~i;
            return Vector3.Lerp(points[i-1],points[i],InverseLerp(meters[i-1],meters[i],d));
        }
        internal Vector3 Direction(float d,float look){
            Vector3 v=Point(d+look)-Point(d-look);v.y=0;
            return v.sqrMagnitude<.0001f?Vector3.forward:v.normalized;
        }
    }

    internal sealed class ParkingBay
    {
        internal int number,floor;
        internal Vector2 local,nose;
        internal float sideGap;
        internal Vector3 position,forward;
        internal ParkingPath drive,walk,toStreet,pullOut;
        internal readonly List<ParkingVisit> calendar=new List<ParkingVisit>();
        internal bool Accessible=>drive!=null && walk!=null;
    }

    // Flood once from the road and once from the entrance, regardless of the
    // number of spaces. Treat all rows as occupied so paths remain valid when
    // another car arrives. Only the final manoeuvre enters the assigned stall.
    internal sealed class LotPaths
    {
        const float Step=.5f;
        readonly int width,depth;
        readonly Vector2 origin;
        readonly int[] parent;
        readonly int root;
        readonly Vector2 start;
        int Cell(Vector2 p)=>Clamp(RoundToInt((p.x-origin.x)/Step),0,width-1)+
            width*Clamp(RoundToInt((p.y-origin.y)/Step),0,depth-1);
        Vector2 At(int i)=>origin+new Vector2(i%width,i/width)*Step;
        internal LotPaths(Rect bounds,List<Rect> walls,List<Rect> rows,Vector2 source,bool car,BlockEnvelope shape=null){
            start=source;origin=bounds.min;
            width=RoundToInt(bounds.width/Step)+1;depth=RoundToInt(bounds.height/Step)+1;
            parent=new int[width*depth];
            void Block(Rect r,float space){
                int left=Max(0,CeilToInt((r.xMin-space-origin.x)/Step));
                int right=Min(width-1,FloorToInt((r.xMax+space-origin.x)/Step));
                int lo=Max(0,CeilToInt((r.yMin-space-origin.y)/Step));
                int hi=Min(depth-1,FloorToInt((r.yMax+space-origin.y)/Step));
                for(int y=lo;y<=hi;y++)for(int x=left;x<=right;x++)parent[x+y*width]=-1;
            }
            foreach(var rect in walls)Block(rect,car?1.18f:.37f);
            foreach(var rect in rows)Block(rect,car?1.05f:.12f);
            if(shape!=null)for(int i=0;i<parent.Length;i++){
                var point=At(i);
                if(parent[i]==0&&shape.Hits(point,point,car?1.18f:.37f))parent[i]=-1;
            }
            root=Cell(source);
            if(parent[root]!=0)return;
            int[] queue=new int[parent.Length];
            queue[0]=root;parent[root]=root+1;
            int next=1;
            void Visit(int from,int to){
                if(parent[to]!=0)return;
                parent[to]=from+1;queue[next++]=to;
            }
            for(int j=0;j<next;j++){
                int i=queue[j];
                if(i%width>0)Visit(i,i-1);
                if(i%width<width-1)Visit(i,i+1);
                if(i>=width)Visit(i,i-width);
                if(i+width<parent.Length)Visit(i,i+width);
            }
        }
        // The vehicle flood starts on the road. If it never reaches the
        // inside of the lot, fix the curb connection before checking aisles.
        internal bool Enters(float w,float d){
            bool side=Abs(start.x)-w/2>Abs(start.y)-d/2;
            float span=(side?d:w)*.5f-1.2f;
            float inset=Sign(side?start.x:start.y)*((side?w:d)*.5f-1.5f);
            for(float t=-span;t<=span;t+=Step){
                var p=side?new Vector2(inset,t):new Vector2(t,inset);
                if(parent[Cell(p)]>0)return true;
            }
            return false;
        }
        bool Clear(Vector2 a,Vector2 b){
            int n=CeilToInt((b-a).magnitude/(Step*.5f));
            for(int k=1;k<n;k++)if(parent[Cell(Vector2.Lerp(a,b,(float)k/n))]<=0)return false;
            return true;
        }
        // Pull the path taut around buildings and parked cars.
        internal List<Vector2> Trace(Vector2 end){
            int i=Cell(end);
            if(parent[i]<=0 || (At(i)-end).sqrMagnitude>.26f)return null;
            var result=new List<Vector2>{end};
            while(i!=root){
                int corner=parent[i]-1;
                while(corner!=root && Clear(At(i),At(parent[corner]-1)))corner=parent[corner]-1;
                i=corner;
                if(i!=root)result.Add(At(i));
            }
            result.Add(start);
            return result;
        }
    }

    internal sealed partial class ParkingLot
    {
        internal readonly int id,front,yaw;
        internal readonly float width,depth;
        internal readonly Vector3 center,entrance;
        internal readonly WingPlan plan;
        internal readonly bool curb;
        internal ParkingPath fromStreet;
        internal readonly List<ParkingBay> bays=new List<ParkingBay>();
        internal int usable;
        internal bool driveway;
        internal int noDrive,noWalk;
        internal readonly CurveParcel boundary;
        internal readonly BlockEnvelope block;
        internal readonly bool belowStreet;
        // The lift descends once the car is entirely inside the opening.
        // Walking routes use the same lower deck, returning to grade at
        // their final lobby or pavement connection.
        static ParkingPath BasementPath(ParkingPath path,bool walking){
            if(path==null)return null;
            var output=new ParkingPath();
            var down=Vector3.down*3.25f;
            if(walking){
                foreach(var p in path.points)output.Add(p+down);
                output.Add(path.Last);
            }else{
                float stop=Min(10.25f,path.Length*.82f);
                float d=0;
                for(int i=0;i<path.points.Count;i++){
                    var p=path.points[i];
                    float next=d+(i==0?0:Vector3.Distance(p,path.points[i-1]));
                    if(d<stop&&next>=stop){
                        var lift=path.Point(stop);output.Add(lift);output.Add(lift+down);
                    }
                    output.Add(next<stop?p:p+down);d=next;
                }
            }
            return output;
        }
        readonly List<Rect> roofs=new List<Rect>();
        internal bool ClearAbove(Vector3 eye){
            var p=Quaternion.Inverse(Quaternion.Euler(0,yaw,0))*(eye-center);
            if(block!=null){var v=new Vector2(p.x,p.z);return !block.Solid(v,v,.9f);}
            foreach(var rect in roofs)
                if(p.x>rect.xMin-.9f && p.x<rect.xMax+.9f && p.z>rect.yMin-.9f && p.z<rect.yMax+.9f)return false;
            return true;
        }
        internal bool Matches(int street,int angle,Tile t,CurveParcel parcel=null)=>block==parcel?.Envelope(t)&&belowStreet==t.district.basement&&street==front && yaw==angle && plan.Same(t.wings)
            && width==t.SiteWidth(angle) && depth==t.SiteDepth(angle)
            && center==Footprint.At(id,t).Center
            && (parcel?.painted==true?boundary==parcel||boundary!=null&&boundary.SameQuote(parcel):boundary==null);

        internal ParkingLot(int lot,Tile t,int street,int angle,CurveParcel parcel=null,bool entranceOnly=false){
            id=lot;front=street;yaw=angle;plan=t.wings;belowStreet=t.district.basement;
            boundary=parcel?.painted==true?parcel:null;
            width=t.SiteWidth(angle);
            depth=t.SiteDepth(angle);
            center=Footprint.At(id,t).Center;
            var q=Quaternion.Euler(0,angle,0);
            Vector3 World(Vector2 p)=>center+q*new Vector3(p.x,.096f,p.y);
            var entry=plan.Entrance(width,depth);
            // Designed() puts the door jamb 0.51 m in front of the wing.
            // Stop one pedestrian radius outside it, on a safe grid row.
            var door=new Vector2(entry.center.x,Floor((entry.yMin-.96f)*2)*.5f);
            block=parcel?.Envelope(t);
            if(block!=null)door=new Vector2(block.doorX,block.doorZ-.72f);
            entrance=World(door);
            var walls=new List<Rect>();
            var rows=new List<Rect>();
            for(int i=0;i<plan.Count;i++)walls.Add(plan[i].Rect(width,depth));
            var extra=new SitePatches(plan.site,width,depth);
            while(extra.Next(SiteUse.Building,out var wall))walls.Add(wall);
            roofs.AddRange(walls);
            float doorWidth=Min(4.3f,entry.width*.7f);
            walls.Add(new Rect(entry.center.x-doorWidth*.5f,entry.yMin-.51f,doorWidth,.51f));
            if(block!=null)walls.Clear();
            var patches=new SitePatches(plan.site,width,depth);
            while(patches.Next(SiteUse.Parking,out var rect)){
                var p=new ParkingRows(rect,plan.site.parkingAngle);
                if(p.columns==0)continue;
                Vector2 axis=p.sideways?Vector2.right:Vector2.up;
                Vector2 across=p.sideways?Vector2.down:Vector2.right;
                for(int j=0;j<p.rows;j++){
                    Vector2 middle=rect.center+axis*p.RowZ(j);
                    Vector2 span=axis*ParkingRows.Length+across*(p.Step*p.columns);
                    span=new Vector2(Abs(span.x),Abs(span.y));
                    rows.Add(new Rect(middle-span*.5f,span));
                    for(int k=0;k<p.columns;k++){
                        Vector2 pos=middle+across*(p.Offset(k)+p.Step*.5f),nose=axis*p.SignFor(j);
                        bays.Add(new ParkingBay{number=bays.Count+1,local=pos,nose=nose,sideGap=Min(1.45f,p.Step*.5f),position=World(pos),
                            forward=q*new Vector3(nose.x,0,nose.y)});
                    }
                }
            }
            if(front<0){noDrive=bays.Count;return;}
            var streetLocal=Quaternion.Inverse(q)*(Grid.Pos(front%Grid.N,front/Grid.N)-center);
            var gate=t.parcel.Active?new Vector2(entry.center.x,-depth/2-(parcel?.frontageWidth>0?parcel.frontageWidth*.5f:7.4f)):new Vector2(streetLocal.x,streetLocal.z);
            var bounds=new Rect(-width/2,-depth/2,width,depth);
            int seed=Grid.StyleSeed(id%Grid.N,id/Grid.N);
            float dx=(width-2)/16,dz=(depth-2)/16;
            for(int z=0;z<16;z++)for(int x=0;x<16;x++){
                if(parcel?.Editable(x,z)==false){
                    walls.Add(new Rect((x-8)*dx,(z-8)*dz,dx,dz));continue;
                }
                if(block!=null){
                    if(plan.site.At(x,z)!=PlantChoice.Tree||!block.Plantable(new Vector2((x-7.5f)*dx,(z-7.5f)*dz)))continue;
                }else if(plan.site[x,z]!=SiteUse.Grass || plan.Owner(x,z)>=0 ||
                   !Lot.HasTree(plan,seed,x,z,dx,dz,t.parcel.Active))continue;
                walls.Add(new Rect((x-7.5f)*dx-.17f,(z-7.5f)*dz-.17f,.34f,.34f));
            }
            if(block?.GardenTree==true)walls.Add(new Rect(block.garden.x-.17f,block.garden.y-.17f,.34f,.34f));
            // The first step alongside a parked car is inside a parking
            // row, outside the ordinary flood field. Check it independently
            // against the same buildings, tree trunks and door jamb.
            var shell=block;
            int barriers=walls.Count;
            bool StepClear(Vector2 a,Vector2 b){
                if(shell!=null&&shell.Hits(a,b,.37f))return false;
                float x0=Min(a.x,b.x)-.37f,x1=Max(a.x,b.x)+.37f;
                float z0=Min(a.y,b.y)-.37f,z1=Max(a.y,b.y)+.37f;
                for(int i=0;i<barriers;i++){
                    var wall=walls[i];
                    if(wall.xMin<=x1&&wall.xMax>=x0&&wall.yMin<=z1&&wall.yMax>=z0)return false;
                }
                return true;
            }
            // The city-wide walk solver stops outside reserved parcels.
            // Join it at the sidewalk and use the lot solver inside the site.
            Rect apron=bounds;
            Vector2 crossing=gate;
            if(Abs(gate.x)-width/2>Abs(gate.y)-depth/2){
                crossing.x=Sign(gate.x)*(width*.5f+1.35f);
                crossing.y=Clamp(gate.y,bounds.yMin+.6f,bounds.yMax-.6f);
                if(gate.x<0)apron.xMin-=1.5f;else apron.xMax+=1.5f;
            }else{
                crossing.y=Sign(gate.y)*(depth*.5f+1.35f);
                crossing.x=Clamp(gate.x,bounds.xMin+.6f,bounds.xMax-.6f);
                if(gate.y<0)apron.yMin-=1.5f;else apron.yMax+=1.5f;
            }
            if(block!=null){
                apron.yMin=Min(apron.yMin,door.y-.6f);
                crossing.y=apron.yMin;
            }
            var outside=new LotPaths(apron,walls,rows,crossing,false,block);
            var entryPath=outside.Trace(door);
            if(entryPath!=null){
                fromStreet=new ParkingPath();
                for(int j=entryPath.Count-1;j>=0;j--)fromStreet.Add(World(entryPath[j]));
            }
            if(entranceOnly||bays.Count==0)return;
            var foot=new LotPaths(block!=null?apron:bounds,walls,rows,door,false,block);
            // Walkers can cross the lawn. Vehicles need a paved driveway,
            // an aisle or a direct connection to the street.
            for(int z=0;z<16;z++)for(int x=0;x<16;x++)
                if(plan.site[x,z]==SiteUse.Grass && plan.Owner(x,z)<0)
                    walls.Add(new Rect((x-8)*dx,(z-8)*dz,dx,dz));
            // Include the curb on the side serving this parcel, even for
            // rotated plans. Do not drive around through a neighbouring lot.
            if(Abs(gate.x)-width/2>Abs(gate.y)-depth/2){
                if(gate.x<0)bounds.xMin=gate.x;else bounds.xMax=gate.x;
                gate.x-=Sign(gate.x)*2.3f;
                gate.y=Clamp(gate.y,bounds.yMin,bounds.yMax);
            }else{
                if(gate.y<0)bounds.yMin=gate.y;else bounds.yMax=gate.y;
                gate.y-=Sign(gate.y)*2.3f;
                gate.x=Clamp(gate.x,bounds.xMin,bounds.xMax);
            }
            var lane=new LotPaths(bounds,walls,rows,gate,true,block);
            driveway=lane.Enters(width,depth);
            foreach(var bay in bays){
                var pos=bay.local;var nose=bay.nose;
                var turn=pos-nose*4.3f;
                var line=lane.Trace(turn);
                if(line==null){noDrive++;continue;}
                line.Reverse();line.Add(pos);
                var path=new ParkingPath();
                path.Add(World(line[0]));
                for(int k=1;k<line.Count-1;k++){
                    var corner=line[k];
                    var a=Vector2.MoveTowards(corner,line[k-1],Min(1.65f,Vector2.Distance(corner,line[k-1])*.45f));
                    var b=Vector2.MoveTowards(corner,line[k+1],Min(1.65f,Vector2.Distance(corner,line[k+1])*.45f));
                    for(int n=0;n<=5;n++){
                        float u=n*.2f;
                        path.Add(World(Vector2.Lerp(Vector2.Lerp(a,corner,u),Vector2.Lerp(corner,b,u),u)));
                    }
                }
                path.Add(bay.position);
                bay.drive=path;
                var side=new Vector2(-nose.y,nose.x)*bay.sideGap;
                // Step out alongside the car, then pass the nearest reachable
                // bumper before crossing the courtyard to the entrance.
                ParkingPath Footpath(LotPaths field){
                    ParkingPath best=null;
                    // Prefer the driver's side, then try the opposite side
                    // when a wall or a planter pinches the usual exit.
                    for(int attempt=0;attempt<2&&best==null;attempt++)
                    for(int i=0;i<2;i++){
                        var start=attempt==0?pos+side:pos-side;
                        var bumper=start+nose*(i==0?2.8f:-2.8f);
                        if(!StepClear(start,bumper))continue;
                        var walk=field.Trace(bumper);
                        if(walk==null)continue;
                        var route=new ParkingPath();route.Add(World(start));
                        foreach(var point in walk)route.Add(World(point));
                        if(best==null || route.Length<best.Length)best=route;
                    }
                    return best;
                }
                bay.walk=Footpath(foot);bay.toStreet=Footpath(outside);
                if(belowStreet){
                    bay.position-=Vector3.up*3.25f;
                    bay.drive=BasementPath(bay.drive,false);
                    bay.walk=BasementPath(bay.walk,true);
                    bay.toStreet=BasementPath(bay.toStreet,true);
                }
                if(bay.Accessible)usable++;else noWalk++;
            }
        }
    }
}
