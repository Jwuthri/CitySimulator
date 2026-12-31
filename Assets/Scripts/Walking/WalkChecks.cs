using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Independent slab clipping against a known rectangular footprint.
        // A line that just touches an expanded wall is not a valid shortcut.
        static bool WalkCrossesBox(Vector3 p,Vector3 q,Footprint box)
        {
            const float margin=.4f;
            float lo=0,hi=1;
            bool Axis(float a,float b,float min,float max)
            {
                if(Abs(b-a)<.00001f)return a>=min&&a<=max;
                float enter=(min-a)/(b-a),exit=(max-a)/(b-a);
                lo=Max(lo,Min(enter,exit));
                hi=Min(hi,Max(enter,exit));
                return lo<=hi;
            }
            return Axis(p.x,q.x,(box.X-.5f)*Size-margin,(box.Right+.5f)*Size+margin)&&
                   Axis(p.z,q.z,(box.Z-.5f)*Size-margin,(box.North+.5f)*Size+margin);
        }

        static bool WalkDetourClear(List<Vector3> path,Footprint box,Vector3 a,Vector3 b)
        {
            if(path.Count<3||path[0]!=a||path[path.Count-1]!=b)return false;
            float length=0;
            for(int i=1;i<path.Count;i++){
                if(WalkCrossesBox(path[i-1],path[i],box))return false;
                length+=Vector3.Distance(path[i-1],path[i]);
            }
            // Both tests cross the upper row along its midline. A path must
            // reach the two upper corners or take the longer southern route.
            float minimum=box.Width*Size+Size*Sqrt(2);
            return length>=minimum-.01f&&length<minimum*3;
        }

        static void CheckWalkWall()
        {
            // Isolated test fixture. Only the first 24 rows are needed for
            // this local stencil, including the second search's 75 m halo.
            var lots=new Tile[24*N];
            var box=new Footprint(12,12,1,1);
            int owner=box.Address;
            lots[owner]=new Tile{kind=Kind.Shops,level=2};
            var field=new WalkField(lots,null);
            field.Revision(1);
            var a=Pos(11,12)+Vector3.up*Streets.Surface;
            var b=Pos(13,12)+Vector3.up*Streets.Surface;
            var path=new List<Vector3>(16);
            int board=-1,alight=-1;
            bool Route()
            {
                path.Clear();path.Add(a);path.Add(b);
                return field.Route(path,a,b,false,false,ref board,ref alight);
            }
            if(field.Check(a,b)||!Route()||!WalkDetourClear(path,box,a,b)){
                Debug.LogError("Walking detour through synthetic shop wall");
                return;
            }
            var first=path.ToArray();
            if(!Route()||path.Count!=first.Length){Debug.LogError("Cached walking detour changed length");return;}
            for(int k=0;k<first.Length;k++)if(path[k]!=first[k]){
                Debug.LogError("Cached walking detour changed geometry");return;
            }
            lots[owner]=default;
            field.Revision(2);
            if(!Route()||path.Count!=2||path[0]!=a||path[1]!=b)
                Debug.LogError("Walking detour persisted after synthetic demolition");
            else Debug.Log("QA pedestrian wall detour, cache and demolition passed");
            int tested=0;
            for(int x=7;x<=17;x++)lots[Index(x,16)]=new Tile{kind=Kind.Road};
            field.Revision(3);
            for(int x=8;x<17;x++){
                var center=Pos(x,16);
                if(Streets.CurbDirection(lots,Index(x,16))==1){
                    var bay=center+Vector3.back*4.8f;
                    var outside=center+Vector3.back*6.78f;
                    if(field.Check(bay,bay)||!field.Check(outside-Vector3.right*5,outside+Vector3.right*5))
                        Debug.LogError("Curb bay pedestrian clearance failed at "+x);
                    tested++;continue;
                }
                var props=new Streets.PavementProps(Geo.Hash((uint)(Index(x,16)+845)),0,true,0);
                if(!props.bed)continue;
                var planter=center+new Vector3(props.offset,0,-6.85f);
                var lane=center+new Vector3(0,0,-4.89f);
                if(field.Check(planter,planter)||!field.Check(lane-Vector3.right*7,lane+Vector3.right*7))
                    Debug.LogError("Boulevard pedestrian clearance failed at "+x);
                tested++;
            }
            if(tested==0)Debug.LogError("Boulevard fixture failed");
            else Debug.Log("QA checked boulevard planter barriers and clear sidewalk on "+tested+" tiles");
            CheckSpilloverWalk(field);
            lots[Index(12,15)].kind=lots[Index(12,17)].kind=Kind.Road;
            field.Revision(4);
            var crossing=Pos(12,16);
            var junctions=new JunctionNetwork(lots);
            field.IndexSignals(junctions);
            var post=crossing+new Vector3(-4.16f,0,7.25f);
            var oldBeacon=crossing+new Vector3(-4.08f,0,5.55f);
            var lamp=crossing+new Vector3(5.85f,0,5.8f);
            if(field.Check(post,post)||!field.Check(oldBeacon,oldBeacon)||field.Check(lamp,lamp)||
                !field.Check(crossing-Vector3.right*3,crossing+Vector3.right*3))
                Debug.LogError("Junction signal posts, lamps or clear aisle failed");
            lots[Index(12,12)].land=Land.Sea;
            field.Revision(5);
            if(field.Check(a,b))Debug.LogError("Walk cut across open water");
            lots[Index(12,12)].kind=Kind.Road;
            field.Revision(6);
            if(!field.Check(a,b))Debug.LogError("Walk rejected a bridge");
            CheckTransitWalk(field);
        }

        static void CheckTransitWalk(WalkField field)
        {
            // An angled portal with its right foot across a cell edge.
            field.Revision(7);
            var dir=new Vector3(.6f,0,.8f);
            var side=new Vector3(.8f,0,-.6f);
            var center=Pos(12,8)+Vector3.right*4.6f;
            var pier=center+side*4.59f;
            field.Portal(center,dir);
            var a=pier-dir*5;
            var b=pier+dir*5;
            var path=new List<Vector3>{a,b};
            int board=-1,alight=-1;
            if(field.Check(a,b)||field.Check(pier,pier)||!field.Check(a-side*4.59f,b-side*4.59f)||
                !field.Route(path,a,b,false,false,ref board,ref alight)||path.Count<3){
                Debug.LogError("Portal pier or open lane misidentified");return;
            }
            for(int j=1;j<path.Count;j++)if(!field.Check(path[j-1],path[j])){
                Debug.LogError("Walking detour crossed a portal pier");return;
            }
            field.Revision(8);
            if(!field.Check(a,b))Debug.LogError("Deleted portal retained a walking barrier");
            for(int j=0;j<2;j++){
                field.Revision(9+j);
                var facing=j==0?Vector3.forward:Vector3.back;
                var right=Vector3.Cross(Vector3.up,facing);
                field.Shelter(center,facing,j==1);
                var glass=center+facing*(j==0?2.165f:1.435f)-right*.75f;
                var sign=center-right*1.11f+facing*(.31f*(j==0?4.63f:3.17f));
                var door=center-right*3.14f;
                var queue=field.Platform(sign,door);
                if(field.Check(door,center)||field.Check(glass,glass)||field.Check(sign,sign)||
                    !field.Check(door,center-right*.75f)||!field.Check(queue,door)||queue==door){
                    Debug.LogError("Bus shelter glass, bench, sign or boarding path failed");return;
                }
            }
            Debug.Log("QA checked angled rail pier, demolition, both shelters and boarding clearance");
        }

        static void CheckSpilloverWalk(WalkField field)
        {
            // Walk past an adjoining bay on the opposite side, then reverse
            // the same route. Neither the actor nor its address should jump.
            var host=new ParkingLot(Index(12,16),1);
            var target=new ParkingLot(Index(14,16),1);
            var bay=host.bays[0];
            var walk=new ParkingPath();
            foreach(var p in bay.toStreet.points)walk.Add(p);
            var center=host.center+Vector3.up*Streets.Surface;
            walk.Add(center+new Vector3(6,0,-6.78f));
            walk.Add(center+new Vector3(8,0,-4.89f));
            walk.Add(center+new Vector3(24,0,-4.89f));
            walk.Add(center+new Vector3(27,0,-6.78f));
            walk.Add(center+new Vector3(32,0,-6.78f));
            for(int j=1;j<walk.points.Count;j++)
                if(!field.Check(walk.points[j-1],walk.points[j])){
                    Debug.LogError("Spillover walking segment inside a car or street prop at "+j);return;
                }
            var visit=new ParkingVisit{lot=host,bay=bay,destination=target,arrival=10,departure=20,
                driveIn=.2f,driveOut=.2f,walkIn=1,walkOut=1,remoteWalk=walk,search=bay.drive};
            StreetActor a=default,b=default;
            visit.Sample(visit.departure,false,bay.drive.First,ref b,out _);
            if(b.Speed>.001f||Vector3.Distance(b.Position,bay.position)>.01f){
                Debug.LogError("Curb car did not start from rest in its own bay");return;
            }
            visit.Sample(visit.arrival-.0001f,true,bay.drive.First,ref a,out _);
            if(a.Speed>.01f||Vector3.Distance(a.Position,bay.position)>.01f){
                Debug.LogError("Curb car did not brake to a stop");return;
            }
            Vector3 last=walk.First;
            for(int j=1;j<64;j++){
                float t=j/64f;
                visit.Sample(10+t,true,default,ref a,out float outward);
                visit.Sample(20-t,false,default,ref b,out float inward);
                if(!a.Person||!b.Person||a.Tile!=b.Tile||a.VisitLot!=target.id||b.ParkingLot!=host.id||
                    (a.Position-b.Position).sqrMagnitude>.0001f||Vector3.Dot(a.Forward,b.Forward)>-.99f||
                    Vector3.Distance(a.Position,last)>walk.Length/64+.01f||
                    Abs(outward+inward-walk.Length*6.4f)>.01f){
                    Debug.LogError("Spillover walk discontinuity at step "+j);return;
                }
                last=a.Position;
            }
            if(a.Tile!=target.id)Debug.LogError("Remote walker retained the parking address");
            else Debug.Log("QA curb approach, spillover walk and reverse passed");
        }

        void CheckLotWalk(int owner)
        {
            if((uint)owner>=tiles.Length){Debug.LogError("Invalid hospital walk address");return;}
            var box=Footprint.At(owner,tiles[owner]);
            if(!box.Fits||box.Width!=3||box.Depth!=3||tiles[owner].kind!=Kind.Clinic){
                Debug.LogError($"Missing 3x3 hospital for pedestrian test at {owner}");return;
            }
            int access=AccessStreet(owner);
            var door=SafeDoorstep(owner,access);
            if(access<0||!WalkingSegmentClear(door,door)||WalkCrossesBox(door,door,box)){
                Debug.LogError($"Hospital entrance inside lot {owner} at {door}");return;
            }
            for(int i=0;i<box.Area;i++){
                int id=box.Cell(i);
                Vector3 center=Pos(id%N,id/N);
                if(Footprint.Owner(tiles,id)!=owner||WalkingSegmentClear(center,center)||SafeDoorstep(id,access)!=door){
                    Debug.LogError($"Hospital wing {id} has incorrect owner, barrier or doorstep");return;
                }
            }
            // Cross the outermost row of child cells, away from the owner.
            var a=Pos(box.X-1,box.North)+Vector3.up*Streets.Surface;
            var b=Pos(box.Right+1,box.North)+Vector3.up*Streets.Surface;
            var path=new List<Vector3>{a,b};
            int first=-1,last=-1;
            if(WalkingSegmentClear(a,b)||!SafeWalkingPath(path,-1,-1,ref first,ref last)||
               !WalkingPathClear(path)||!WalkDetourClear(path,box,a,b)){
                Debug.LogError($"Hospital pedestrian bypass failed at {owner} with {path.Count} points");return;
            }
            Debug.Log($"QA 3x3 hospital entrance and nine parcel barriers passed, detour {path.Count} points");
        }

        // Probe rendered geometry directly as a guard against an empty or
        // misaligned survey index making every pedestrian segment look clear.
        void CheckSurveyWalkWalls()
        {
            var survey=RealRegion.Current;
            if(survey==null){Debug.LogError("Missing walk survey");return;}
            int tested=0;
            foreach(var district in survey.regions){
                if(district==null)continue;
                foreach(var f in district){
                    if(f.type!=1||!tiles[f.tile].mapped||f.minHeight>.15f||f.triangles.Length<3)continue;
                    Vector3 a=f.points[f.triangles[0]],b=f.points[f.triangles[1]],c=f.points[f.triangles[2]];
                    if(Abs(Vector3.Cross(b-a,c-a).y)<1)continue;
                    var p=(a+b+c)/3f+Vector3.up*Streets.Surface;
                    // One interior sample per district to cover the map.
                    if(WalkingSegmentClear(p,p)){
                        Debug.LogError($"Walk barrier missing inside mapped footprint {f.tile} at {p}");return;
                    }
                    tested++;break;
                }
                if(tested==96)break;
            }
            if(tested==0)Debug.LogError($"No survey obstacles sampled in {city}");
            else Debug.Log($"QA {city} verified {tested} mapped building interiors against rendered triangles");
        }

        // Sample both directions independently. A commuter can be a driver
        // at rush hour, a shopper now and a park visitor this evening.
        void CheckOutingWalks()
        {
            var path=new List<Vector3>(64);
            int shops=0,parks=0,blocked=0,segments=0,violations=0;
            void Check(in Citizen c,Outing visit){
                if(!visit.Valid||visit.Walk<=0)return;
                for(int k=0;k<2;k++){
                    int from=k==0?c.Home:visit.Lot,to=k==0?visit.Lot:c.Home;
                    float t=((k==0?visit.Depart:visit.End)+visit.Walk*.5f)/60;
                    if(!BuildOutingRoute(from,to,path)){
                        blocked++;
                        Debug.Log($"QA outing unavailable {city} resident {c.Id} lots {from}-{to}, streets {AccessStreet(from)}-{AccessStreet(to)}");
                        continue;
                    }
                    bool clear=WalkingPathClear(path);
                    segments+=path.Count-1;
                    if(!traffic.AtTime(c,t,FastRouteRevision,out var actor)){
                        blocked++;
                        Debug.Log($"QA outing missing walker {city} resident {c.Id} lots {from}-{to}, {path.Count} points");
                        continue;
                    }
                    if(!clear||!actor.Outing||actor.Kind!=StreetKind.Walker||actor.Id!=c.Id||
                        actor.Shopping!=visit.Shopping||actor.Returning!=(k==1)||
                        actor.Parking!=ParkingPhase.None||!WalkingSegmentClear(actor.Position,actor.Position)){
                        if(++violations<=3)Debug.LogError($"Outing walk failed {city} resident {c.Id} to {to} path={clear} kind={actor.Kind} outing={actor.Outing} shop={actor.Shopping}/{visit.Shopping} back={actor.Returning}/{k==1} parking={actor.Parking} clear={WalkingSegmentClear(actor.Position,actor.Position)} at={actor.Position}");
                    }
                    if(visit.Shopping)shops++;else parks++;
                }
            }
            int shopSamples=0,parkSamples=0;
            for(int i=0;(shopSamples<24||parkSamples<24)&&sim.TryScheduled(i,out var c,out _);i++){
                if(shopSamples<24&&c.Shopping.Valid){Check(c,c.Shopping);shopSamples++;}
                if(parkSamples<24&&c.LeisureTrip.Valid){Check(c,c.LeisureTrip);parkSamples++;}
            }
            if(shopSamples>0&&shops==0||parkSamples>0&&parks==0)Debug.LogError($"Outing coverage failed {city}");
            Debug.Log($"QA outings {city} shopping {shops}, leisure {parks}, segments {segments}, blocked {blocked}, violations {violations}");
        }

        // Diagnostic-only, stratified by mode. Reservoir sampling avoids
        // testing only the first few households in the city's address order.
        void CheckWalks(bool mapped)
        {
            if(mapped)CheckSurveyWalkWalls();else CheckWalkWall();
            passengers.Dispatch(localTime*60,FastRouteRevision);
            CheckOutingWalks();
            const int limit=20,groups=6;
            var samples=new Citizen[groups,limit];
            var counts=new int[groups];
            for(int i=0;sim.TryScheduled(i,out var person,out _);i++){
                if(person.Commute<=0||person.Work==person.Home||person.Travel==TravelMode.Home||person.MotorTrip)continue;
                int group=person.LegCount==3?5:person.Transfer?4:!person.UsesTransit?0:person.Travel==TravelMode.Bus?1:
                    person.Travel==TravelMode.Metro?2:3;
                int n=++counts[group];
                int sample=n<=limit?n-1:(int)(Geo.Hash((uint)person.Id)%(uint)n);
                if(sample<limit)samples[group,sample]=person;
            }
            var path=new List<Vector3>(384);
            var spans=new RideSpan[RideSpan.Limit];
            int attempts=0,blocked=0,failed=0,segments=0,connections=0;
            int walks=0,direct=0,transfers=0,requestedTransfers=0;
            int firstBlocked=-1,collapsed=0;
            var blockedByGroup=new int[groups];
            for(int group=0;group<groups;group++)
            for(int k=0;k<Min(limit,counts[group]);k++)
            for(int dir=0;dir<2;dir++){
                bool back=dir!=0;
                var c=samples[group,k];
                bool booked=passengers.Find(c,back,out var first);
                bool changes=booked&&first.more;
                if(changes)requestedTransfers++;
                attempts++;
                if(!BuildDailyRoute(c,back,path,spans)){
                    if(firstBlocked<0)firstBlocked=c.Id;
                    if(blocked<6)Debug.Log($"QA no path {c.Id} from {AccessStreet(c.Home)} to {AccessStreet(c.Daytime)}, stops {c.Board} {c.Alight} {c.SecondBoard} {c.SecondAlight}, back {back}");
                    blocked++;blockedByGroup[group]++;continue;
                }
                int count=booked?c.LegCount:0;
                bool shape=path.Count>=2;
                for(int i=0;i<spans.Length;i++){
                    int a=spans[i].board,b=spans[i].alight;
                    if(i>=count){shape&=a==-1&&b==-1;continue;}
                    shape&=a>0&&b>a&&b<path.Count-1&&(i==0||a>=spans[i-1].alight)&&
                        passengers.Find(c,back,out var ride,i)&&
                        (path[a]-StationAccess(ride,false)).sqrMagnitude<.01f&&
                        (path[b]-StationAccess(ride,true)).sqrMagnitude<.01f;
                }
                if(!shape){
                    if(++failed<=4)Debug.LogError($"Pedestrian trip boundaries failed {city} resident {c.Id} return {back} legs {count}");
                    continue;
                }
                float length=0;
                bool collision=false;
                for(int j=1;j<path.Count;j++){
                    length+=Vector3.Distance(path[j-1],path[j]);
                    bool riding=false;
                    for(int i=0;i<count;i++)if(j>spans[i].board&&j<=spans[i].alight)riding=true;
                    if(riding)continue;
                    segments++;
                    if(changes&&j>spans[0].alight&&j<=spans[count-1].board)connections++;
                    if(WalkingSegmentClear(path[j-1],path[j]))continue;
                    collision=true;
                    if(++failed<=4)Debug.LogError($"Pedestrian collision {city} resident {c.Id} return {back} segment {j} from {path[j-1]} to {path[j]}");
                    break;
                }
                if(collision)continue;
                if(length<.05f){
                    if(firstBlocked<0)firstBlocked=c.Id;
                    if(blocked<6)Debug.Log($"QA no path {c.Id} from {AccessStreet(c.Home)} to {AccessStreet(c.Daytime)}, stops {c.Board} {c.Alight} {c.SecondBoard} {c.SecondAlight}, back {back}");
                    blocked++;collapsed++;blockedByGroup[group]++;continue;
                }
                if(changes)transfers++;else if(booked)direct++;else walks++;
            }
            Debug.Log($"QA walks {city} attempted {attempts}, walk {walks}, direct {direct}, transfer {transfers}/{requestedTransfers}, segments {segments} including {connections} at interchanges, violations {failed}");
            Debug.Log($"QA walks {city} blocked {blocked} including {collapsed} zero-length, walk {blockedByGroup[0]}, bus {blockedByGroup[1]}, metro {blockedByGroup[2]}, train {blockedByGroup[3]}, transfer {blockedByGroup[4]}, two changes {blockedByGroup[5]}, first blocked resident {firstBlocked}");
            if(segments==0||walks==0||direct==0||requestedTransfers>0&&(transfers==0||connections==0))
                Debug.LogError($"Insufficient pedestrian coverage in {city}");
        }
    }
}
