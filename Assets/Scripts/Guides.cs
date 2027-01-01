using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // One cached ribbon and one camera-facing pin. Reposition the latter
        // every frame without re-running the path search or rebuilding a mesh.
        readonly Geo guideArt=new Geo();
        Mesh guideRibbon,guidePin;
        Material guideInk,pinInk,surveyInk;
        int guideMode,guideStart,guideBend,guideEnd,guideSize;
        bool guideError;
        static readonly Color32 GuideNavy=Geo.C(0x103043,245);
        static readonly Color32 GuideIce=Geo.C(0xf2fffd,255);
        static readonly Color32 GuideTeal=Geo.C(0x33e6c6,255);
        static readonly Color32 GuideSun=Geo.C(0xffbc49,255);
        static readonly Color32 GuideRed=Geo.C(0xff6158,255);

        void SetupGuides()
        {
            DisposeGuides();
            var shader=Resources.Load<Shader>("GuideInk");
            guideInk=new Material(shader);
            pinInk=new Material(shader){renderQueue=3050};
            pinInk.SetFloat("_Through",1);
            surveyInk=new Material(Resources.Load<Shader>("SurveyInk")){renderQueue=3055};
            guideRibbon=new Mesh {name="Planning guide"};
            guideRibbon.MarkDynamic();
            guideArt.Clear();
            // Build the locator in a local XY plane, in pixel-sized units.
            Vector3 p=Vector3.up*24;
            guideArt.Tri(new Vector3(-11,17,0),Vector3.zero,new Vector3(11,17,0),GuideNavy);
            GuideDisk(p,15,GuideNavy,true);
            guideArt.Tri(new Vector3(-9,18,0),Vector3.up*3.8f,new Vector3(9,18,0),GuideTeal);
            GuideDisk(p,13,GuideTeal,true);
            GuideDisk(p,10.6f,GuideNavy,true);
            GuideDisk(p+Vector3.up*3.5f,3.4f,GuideIce,true);
            GuideDisk(p-Vector3.up*5.4f,4.1f,GuideIce,true);
            guideArt.Quad(p+new Vector3(-6,-5,0),p+new Vector3(-3,-1.7f,0),
                          p+new Vector3(3,-1.7f,0),p+new Vector3(6,-5,0),GuideIce);
            guidePin=guideArt.Bake();
            guidePin.name="Resident locator";
            guidePin.UploadMeshData(true);
        }

        void DisposeGuides()
        {
            if(guideRibbon)Destroy(guideRibbon);
            if(guidePin)Destroy(guidePin);
            if(guideInk)Destroy(guideInk);
            if(pinInk)Destroy(pinInk);
            if(surveyInk)Destroy(surveyInk);
            guideMode=0;
            InvalidateDailyRoutes();
            routePoints.Clear();
            routeDistances.Clear();
        }

        static Vector3 GuidePoint(int id)=>Pos(id%N,id/N)+Vector3.up*.46f;
        static Vector3 GuideSide(Vector3 dir)=>new Vector3(dir.z,0,-dir.x);

        void GuideDisk(Vector3 p,float radius,Color32 color,bool billboard=false,int steps=24)
        {
            Vector3 axis=billboard?Vector3.up:Vector3.forward;
            Vector3 last=p+axis*radius;
            for(int i=1;i<=steps;i++)
            {
                float a=i*(2*PI/steps);
                Vector3 next=p+(Vector3.right*Sin(a)+axis*Cos(a))*radius;
                guideArt.Tri(p,last,next,color);
                last=next;
            }
        }

        void GuideTarget(Vector3 p,float r,Color32 ink)
        {
            GuideDisk(p,r,GuideNavy);
            GuideDisk(p,r*.81f,GuideIce);
            GuideDisk(p,r*.63f,ink);
            GuideDisk(p,r*.25f,GuideNavy);
        }

        void GuideBand(Vector3 a,Vector3 b,Vector3 n,Vector3 m,float left,float right,Color32 ink)
        {
            guideArt.Quad(a+n*left,b+m*left,b+m*right,a+n*right,ink);
        }

        void HandleLine(Vector3 a,Vector3 b,float scale)
        {
            Vector3 n=GuideSide((b-a).normalized);
            int count=Max(1,RoundToInt((b-a).magnitude/(5.75f*scale)));
            for(int j=0;j<count;j++)
            {
                var start=Vector3.Lerp(a,b,(j+.1f)/count);
                var end=Vector3.Lerp(a,b,(j+.7f)/count);
                GuideBand(start,end,n,n,-.56f*scale,.56f*scale,GuideNavy);
                GuideBand(start,end,n,n,-.23f*scale,.23f*scale,GuideSun);
            }
        }

        void ShowCurve(int size)
        {
            int firstPoint=StrokeStart,bend=StrokeHandle;
            bool invalid=problem!=null;
            if(guideMode==1 && guideStart==firstPoint && guideBend==bend && guideEnd==hover
               && guideSize==size && guideError==invalid)return;
            guideMode=1;guideStart=firstPoint;guideBend=bend;guideEnd=hover;
            guideSize=size;guideError=invalid;
            float scale=size*.25f;
            Color32 ink=invalid?GuideRed:GuideTeal;
            guideArt.Clear();
            if(firstPoint>=0)
            {
                int control=bend>=0?bend:hover;
                if(control>=0 && control!=firstPoint)
                    HandleLine(GuidePoint(firstPoint),GuidePoint(control),scale);
                if(bend>=0 && hover>=0 && hover!=bend)
                    HandleLine(GuidePoint(bend),GuidePoint(hover),scale);
                if(bend>=0 && hover>=0 && hover!=firstPoint && hover!=bend)
                {
                    Vector3 a=GuidePoint(firstPoint),c=GuidePoint(bend),b=GuidePoint(hover);
                    if(diagonal)c=(a+b)*.5f;
                    float length=(c-a).magnitude+(b-c).magnitude;
                    int steps=Clamp(CeilToInt(length/(1.87f*scale)),18,1800);
                    Vector3 last=a,normal=GuideSide((c-a).normalized);
                    var fill=new Color32(ink.r,ink.g,ink.b,93);
                    float outline=Min(1.85f,scale*.76f);
                    for(int j=1;j<=steps;j++)
                    {
                        float t=j/(float)steps;
                        Vector3 point=Curves.Position(firstPoint,bend,hover,t)+Vector3.up*.46f;
                        Vector3 next=GuideSide(Vector3.Lerp(c-a,b-c,t).normalized);
                        GuideBand(last,point,normal,next,-6.66f,6.66f,fill);
                        GuideBand(last,point,normal,next,-3.65f,3.65f,GuideNavy);
                        GuideBand(last,point,normal,next,-7.1f,-7.1f+outline,ink);
                        GuideBand(last,point,normal,next,7.1f-outline,7.1f,ink);
                        if((j&3)<2)GuideBand(last,point,normal,next,-.35f*scale,.35f*scale,GuideIce);
                        last=point;normal=next;
                    }
                }
                GuideTarget(GuidePoint(firstPoint),4.7f*scale,GuideTeal);
                if(!diagonal&&bend>=0)GuideTarget(GuidePoint(bend),4.15f*scale,GuideSun);
            }
            if(hover>=0)GuideTarget(GuidePoint(hover),4.7f*scale,
                !invalid && firstPoint>=0 && bend<0?GuideSun:ink);
            guideArt.Write(guideRibbon);
        }

        readonly List<Vector3> routePoints=new List<Vector3>(256);
        readonly List<float> routeDistances=new List<float>(256);
        int routeId=-1,routeFrom,routeTo,routeRevision;
        readonly RideSpan[] routeLegs=new RideSpan[RideSpan.Limit];
        readonly RideSpan[] testLegs=new RideSpan[RideSpan.Limit];


        // Cache the road cells, not the directional lanes. Returning commuters
        // reuse the same search but drive on the other side of the street.
        struct RoadPair
        {
            public int a,b,revision,window,restrictions;
            public List<int> cells;
        }
        readonly RoadPair[] dailyRoads=new RoadPair[1024],walkRoads=new RoadPair[256],cycleRoads=new RoadPair[256];
        readonly List<int> roadScratch=new List<int>(512);
        int FastRouteRevision { get; set; }=1;
        void InvalidateDailyRoutes()
        {
            FastRouteRevision++;
            routeId=-1;
        }

        List<int> DailyRoads(int source,int target,bool bike=false,bool walk=false)
        {
            if((uint)source>=Count || (uint)target>=Count ||
                tiles[source].kind!=Kind.Road || tiles[target].kind!=Kind.Road)return null;
            int a=source,b=target;
            int key=(int)(Geo.Hash(unchecked((uint)a*2654435761u^(uint)b))&1023);
            var cache=bike?cycleRoads:walk?walkRoads:dailyRoads;
            ref var pair=ref cache[key&(cache.Length-1)];
            // Stagger rechecks so a queue does not divert the entire city at once.
            // Existing journeys own their geometry until their next trip.
            int window=bike||walk?0:FloorToInt((localTime*3600+key%30)/30);
            int restrictions=bike||walk?traffic?.Conditions.WalkRestrictions??0:traffic?.Conditions.Restrictions??0;
            if(pair.restrictions==restrictions&&pair.revision==FastRouteRevision && pair.a==a && pair.b==b&&pair.window==window)return pair.cells;
            roadScratch.Clear();
            roadScratch.Add(a);
            if(a!=b && !rail.RoadPath(a,b,roadScratch,bike,walk,traffic?.Conditions)){
                if(bike)return DailyRoads(source,target,false,true);
                // A different incoming heading may be needed to reach a
                // restricted turn. Bound the initial search on disconnected maps.
                if(walk||!rail.RoadPath(a,b,roadScratch))roadScratch.Clear();
            }
            if(!bike&&!walk)for(int i=1;i+1<roadScratch.Count;i++){
                int cell=roadScratch[i];
                if(tiles[cell].noTurns==0||TurnRules.Allowed(tiles[cell],CommuteDirection(roadScratch[i-1],cell),CommuteDirection(cell,roadScratch[i+1])))continue;
                if(!TurnRules.Detour(tiles,a,b,roadScratch))roadScratch.Clear();
                break;
            }
            // Keep memory bounded even on very long coastal detours.
            if(roadScratch.Count>512)return roadScratch;
            pair.restrictions=restrictions;pair.a=a;pair.b=b;pair.revision=FastRouteRevision;pair.window=window;
            pair.cells??=new List<int>(64);
            pair.cells.Clear();
            pair.cells.AddRange(roadScratch);
            return pair.cells;
        }

        int AccessStreet(int lot)
        {
            int front=sim.Frontage(lot);
            if(front>=0 || !tiles[lot].mapped)return front;
            // Surveyed buildings can sit farther back than a regular parcel.
            int x=lot%N,z=lot/N;
            for(int radius=3;radius<=24;radius++)
            {
                int best=-1,score=int.MaxValue;
                for(int k=-radius;k<=radius;k++)for(int side=0;side<4;side++)
                {
                    int u=x+(side==0?-radius:side==1?radius:k);
                    int v=z+(side==2?-radius:side==3?radius:k);
                    int d=radius*radius+k*k;
                    if(d>=score||At(tiles,u,v)!=Kind.Road||Streets.Links(tiles,u,v)==0)continue;
                    best=Index(u,v);score=d;
                }
                if(best>=0)return best;
            }
            return -1;
        }

        static int CommuteDirection(int from,int to)
        {
            int d=to-from;
            return d==N?0:d==1?1:d==-N?2:3;
        }

        static void AddRoutePoint(List<Vector3> path,Vector3 p)
        {
            if(path.Count==0 || (path[path.Count-1]-p).sqrMagnitude>.0009f)path.Add(p);
        }

        void LanePoints(List<Vector3> path,int tile,int enter,int exit,float start,float end,float lane,bool ridingBike=false,int stream=0,int previousEnter=-1,int nextExit=-1,int? priorLane=null,int? nextLane=null)
        {
            bool mapped=tiles[tile].mapped;
            int steps=(enter^2)==exit?12:enter!=exit||Curves.Curved(tiles[tile])?6:mapped?3:1;
            if(tiles[tile].lanes!=0 || tiles[tile].Median!=0 || lane>4&&CycleTracks.Active(tiles[tile]))steps=Max(steps,6);
            if(lane<=4&&LaneConnections.JunctionPath(tiles[tile]))steps=tiles[tile].roundabout?28:12;
            if(steps==1&&lane>4){
                if(Streets.CurbDirection(tiles,tile)==enter)steps=6;
                else if(Streets.Intersection(Streets.Links(tiles,tile%N,tile/N)))steps=4;
            }
            for(int k=0;k<=steps;k++)
            {
                Curves.RouteSample(tiles,tile,enter,exit,Lerp(start,end,k/(float)steps),lane,out var p,out var heading,stream,previousEnter,nextExit,ridingBike,priorLane,nextLane);
                if(mapped&&buses.measured!=null){
                    // Mixed or incomplete imports keep their grid connection,
                    // projecting each sample back onto the local pavement.
                    var graph=buses.measured;
                    bool walk=lane>4;
                    int edge=graph.Closest(p,heading,out float metres,walk);
                    if(edge>=0)graph.Sample(-1,edge,-1,metres,walk,0,out p,out _);
                }
                AddRoutePoint(path,p);
            }
        }

        bool RoadLeg(List<Vector3> path,int source,int target,bool car,bool ridingBike=false,IReadOnlyList<int> ordered=null)
        {
            if(ordered==null&&buses.measured!=null && source!=target && (uint)source<Count && (uint)target<Count
                && tiles[source].mapped && tiles[target].mapped && buses.MeasuredJourney(source,target,!car,path,ridingBike?null:traffic?.Conditions))return true;
            IReadOnlyList<int> cells=ordered!=null?ordered:DailyRoads(source,target,ridingBike,!car);
            if(ordered==null&&car&&!ridingBike&&view!=null&&view.spans.Count!=0&&cells!=null&&cells.Count>11){
                cells=new List<int>(cells);
                if(SpanLeg(path,source,target,cells.Count-1))return true;
            }
            if(cells==null||cells.Count==0)return false;
            if(source==target)
            {
                if(car)return false;
                AddRoutePoint(path,Curves.Center(tiles,source)+Vector3.up*Streets.Surface);
                return true;
            }
            for(int j=0;j<cells.Count;j++)
            {
                int id=cells[j];
                int enter=j==0?CommuteDirection(id,cells[j+1]):CommuteDirection(cells[j-1],id);
                int exit=j+1==cells.Count?enter:CommuteDirection(id,cells[j+1]);
                // Two adjacent linear cells share a port. Long straight runs
                // need no intermediate waypoints between the junctions.
                if(j>0&&j+1<cells.Count&&enter==exit&&!LaneConnections.JunctionPath(tiles[id])&&tiles[id].lanes==0&&!tiles[id].mapped&&!Curves.Curved(tiles[id])
                    &&tiles[id].Median==0&&(car||!CycleTracks.Active(tiles[id])&&!Streets.Intersection(Streets.Links(tiles,id%N,id/N))&&Streets.CurbDirection(tiles,id)!=enter))continue;
                int Lane(int at)=>car?LaneConnections.SelectStream(tiles,cells,at,source*31+target):0;
                LanePoints(path,id,enter,exit,j==0?.5f:0,j+1==cells.Count?.5f:1,car?1.74f:CycleTracks.Offset,ridingBike,Lane(j),
                    j>=2?CommuteDirection(cells[j-2],cells[j-1]):enter,j+2<cells.Count?CommuteDirection(cells[j+1],cells[j+2]):exit,Lane(j-1),Lane(j+1));
            }
            return true;
        }

        bool BusLeg(List<Vector3> path,int number,int board,int alight)
        {
            if((uint)number>=BusNetwork.LineCount)return false;
            var line=buses.Lines[number];
            if(!line.Active)return false;
            int from=Array.IndexOf(line.stops,board),to=Array.IndexOf(line.stops,alight);
            if(from<0||to<0||from==to)return false;
            int begin=line.stopLeg[from],finish=line.stopLeg[to];
            // The return journey follows the remainder of the one-way bus
            // loop. Keep the original stop arrival offsets and U-turn arcs.
            for(int j=begin;;j=(j+1)%line.route.Length)
            {
                var leg=line.route[j];
                float t0=j==begin?leg.arrival:0,t1=j==finish?leg.arrival:1;
                int steps=leg.edgeId!=0?5:leg.enter!=leg.exit?10:Curves.Curved(tiles[leg.tile])||tiles[leg.tile].mapped||tiles[leg.tile].Median!=0?6:1;
                for(int k=0;k<=steps;k++){
                    buses.SampleLeg(leg,Lerp(t0,t1,k/(float)steps),1.74f,out var p,out _);
                    AddRoutePoint(path,p);
                }
                if(j==finish)break;
            }
            return true;
        }

        static string LineCode(int net)=>net>=Passengers.M&&net<Passengers.S?MetroNetwork.Name(net-Passengers.M):(net<Passengers.M?"Bus ":net<Passengers.R?"S":"R")+ServiceId.Line(net);
        static Color32 NetworkTint(int net)=>net<0?GuideTeal:net<Passengers.M?BusNetwork.Color(net):
            net<Passengers.S?MetroNetwork.Color(net-Passengers.M):RailNetwork.Color(net-Passengers.S);
        internal static string CommuteService(Citizen c)
        {
            if(c.LegCount==0)return c.Mode;
            string lines=LineCode(c.ServiceAt(0));
            for(int i=1;i<c.LegCount;i++)lines+=" → "+LineCode(c.ServiceAt(i));
            return lines;
        }
        // Why this resident last changed their routine, for about a month.
        internal static string CommuteNote(Citizen c)
        {
            int option=c.Memory.Habit;
            return c.Commute==0?null:c.Memory.Explain(option>=CommuteMemory.Transit?LineCode(option-CommuteMemory.Transit):
                option==CommuteMemory.Walk?"walking":option==CommuteMemory.Bike?"cycling":option==CommuteMemory.Taxi?"taxis":"driving");
        }
        static bool UsesMode(Citizen c,TravelMode mode)
        {
            for(int i=0;i<c.LegCount;i++)if(ServiceId.Mode(c.ServiceAt(i))==mode)return true;
            return false;
        }
        static bool UsesService(Citizen c,int net)
        {
            for(int i=0;i<c.LegCount;i++)if(c.ServiceAt(i)==net)return true;
            return false;
        }

        // Validate one pedestrian section at a time. Never send a rail or
        // bus segment through the sidewalk solver, even on a shared road.
        readonly List<Vector3> walkLeg=new List<Vector3>(128);
        bool AppendWalk(List<Vector3> path,int from,int to,int first,int last,Vector3 a,Vector3 b,bool ridingBike=false)
        {
            walkLeg.Clear();
            walkLeg.Add(a);
            if(first==last&&from>=0&&to>=0&&(uint)first<Count)
                walkLeg.Add(Curves.Center(tiles,first)+Vector3.up*Streets.Surface);
            // Some station pairs are walkable across a plaza even when a
            // vehicle cannot drive from one road component to the other.
            bool localLink=first!=last&&!RoadLeg(walkLeg,first,last,false,ridingBike);
            if(localLink){
                walkLeg.Clear();
                if(from>=0)a=SafeDoorstep(from,first);
                if(to>=0)b=SafeDoorstep(to,last);
                if((a-b).sqrMagnitude>144*144&&(from>=0||to>=0)){
                    // A rail entrance can be across a pedestrian-only link
                    // between disconnected vehicle networks. Require a dry,
                    // wall-checked route all the way to the fixed platform.
                    if(from>=0&&to>=0||!Walking().Interchange(walkLeg,a,b,true))return false;
                    int firstPoint=path.Count>0&&path[path.Count-1]==walkLeg[0]?1:0;
                    for(int k=firstPoint;k<walkLeg.Count;k++)path.Add(walkLeg[k]);
                    return true;
                }
                walkLeg.Add(a);
            }
            walkLeg.Add(b);
            int start=-1,end=-1;
            bool done=SafeWalkingPath(walkLeg,from,to,ref start,ref end)&&(!(localLink||from<0&&to<0)||Walking().DryWalk(walkLeg));
            // A survey can put the forward pavement in a sealed courtyard.
            // Try the other side of the road, still checking every segment
            // and keeping the original platform end points.
            if(!done&&first!=last&&buses.measured!=null){
                walkLeg.Clear();walkLeg.Add(b);
                if(RoadLeg(walkLeg,last,first,false,ridingBike)){
                    walkLeg.Add(a);
                    done=SafeWalkingPath(walkLeg,to,from,ref start,ref end)&&
                        (!(localLink||from<0&&to<0)||Walking().DryWalk(walkLeg));
                    if(done)walkLeg.Reverse();
                }
            }
            if(!done){
                if(from>=0&&to>=0)return false;
                if(from>=0)a=SafeDoorstep(from,first);
                if(to>=0)b=SafeDoorstep(to,last);
                if(!Walking().Interchange(walkLeg,a,b,from>=0||to>=0))return false;
            }
            int skip=path.Count>0&&path[path.Count-1]==walkLeg[0]?1:0;
            for(int i=skip;i<walkLeg.Count;i++)path.Add(walkLeg[i]);
            return true;
        }

        bool AppendRide(List<Vector3> path,Ticket ride,out int board,out int alight)
        {
            board=path.Count-1;alight=-1;
            // Only the profile ribbon needs a full polyline. A seated
            // passenger is positioned by the actual vehicle transform.
            if(path==routePoints){
                int net=ride.network;
                var stops=passengers.lines[net].stops;
                int a=stops[ride.from],b=stops[ride.to];
                bool ok=net<Passengers.M?BusLeg(path,net,a,b):
                    net<Passengers.S?metro.Path(net-Passengers.M,a,b,path):rail.Trace(net-Passengers.S,a,b,path);
                if(!ok)return false;
            }
            alight=path.Count;
            path.Add(StationAccess(ride,true));
            return true;
        }

        readonly List<Vector3> parkingCheck=new List<Vector3>();
        int VehicleAccess(int lot){
            int at=AccessStreet(lot);
            return at>=0&&tiles[lot].kind==Kind.Shops&&tiles[at].design==Catalog.Pedestrian?
                sim.LoadingPoint(at,out _):at;
        }
        bool ParkingRoute(Citizen c){
            int a=VehicleAccess(c.Home),b=VehicleAccess(c.Daytime);
            if(a<0||b<0)return false;
            if(a==b)return true;
            parkingCheck.Clear();
            if(!RoadLeg(parkingCheck,a,b,true)||parkingCheck.Count<2)return false;
            parkingCheck.Clear();
            return RoadLeg(parkingCheck,b,a,true)&&parkingCheck.Count>=2;
        }

        ParkingPath ParkingWalk(ParkingLot host,ParkingLot target){
            if(target.addressOnly && target.fromStreet==null){
                target.fromStreet=new ParkingPath();
                target.fromStreet.Add(SafeDoorstep(target.id,target.front));
            }
            var bay=host.bays.Find(b=>b.Accessible && b.toStreet!=null);
            if(bay==null || target.fromStreet==null)return null;
            var a=bay.toStreet.Last;
            var b=target.fromStreet.First;
            // The end of a deck's authored walkway may be inside a pavement
            // prop. Find the first open spot beside the gate before routing.
            if(host.Public){
                var gate=Walking().Nearest(a);
                if((gate-a).sqrMagnitude>9)return null;
                a=gate;
            }
            var points=new List<Vector3>();
            // Keep the walk on the sidewalk beside this car. Reverse the
            // street path when necessary so nobody walks through the bay.
            if(host.curb && Vector3.Dot(b-a,bay.forward)<0){
                if(!AppendWalk(points,-1,-1,target.front,host.front,b,a))return null;
                points.Reverse();
            }else if(!AppendWalk(points,-1,-1,host.front,target.front,a,b))return null;
            // When the building faces a bay on the opposite pavement,
            // cross at the gap between cars, clear of both bumpers.
            void Crossing(int road){
                int heading=Streets.CurbDirection(tiles,road);
                if(heading<0 || points.Count<2)return;
                Vector3 axis=heading%2==0?Vector3.forward:Vector3.right;
                Vector3 side=Vector3.Cross(Vector3.up,axis);
                var gate=points[0];
                var opposite=points[1];
                if(Abs(Vector3.Dot(opposite-gate,side))<9)return;
                float along=Vector3.Dot(points[Min(2,points.Count-1)]-gate,axis);
                var offset=axis*(along<0?-5f:5f);
                if(points.Count==2)points.Add(opposite);
                while(points.Count>3 && Abs(Vector3.Dot(points[2]-gate,axis))<5f)points.RemoveAt(2);
                points[1]=opposite+offset;
                points.Insert(1,gate+offset);
            }
            Crossing(host.front);
            points.Reverse();Crossing(target.front);points.Reverse();
            if(points.Count==1 && (a-b).sqrMagnitude<.01f)points.Add(b);
            if(!Walking().DryWalk(points)||!WalkingPathClear(points)){
                // A curb crossing inserted above may hit a bench or a bollard.
                if(!Walking().Interchange(points,a,b,true)||!WalkingPathClear(points))return null;
            }
            var walk=new ParkingPath();
            foreach(var point in points)walk.Add(point);
            return walk;
        }

        static void LeaveCurb(ParkingBay bay,List<Vector3> path){
            Vector3 start=bay.pullOut.Last;
            var forward=bay.forward;
            if(Vector3.Dot(path[1]-path[0],forward)>.01f){
                path[0]=start;
                return;
            }
            // Pull out forwards and turn across the centre line to return
            // along the opposite lane. Keep the turn on the road.
            var side=Vector3.Cross(Vector3.up,forward);
            for(int i=12;i>=0;i--){
                float t=PI*i/12;
                path.Insert(0,start+1.74f*((Cos(t)-1)*side+Sin(t)*forward));
            }
        }

        void ParkingRibbon(Citizen c,bool back,List<Vector3> path){
            var origin=traffic.Parking.Stay(c.Id,!back);
            var dest=traffic.Parking.Stay(c.Id,back);
            if(origin!=null&&!origin.Missed){
                if(origin.lot.curb)path.InsertRange(0,origin.bay.pullOut.points);
                else{
                    path.InsertRange(0,origin.bay.drive.points);
                    path.Reverse(0,origin.bay.drive.points.Count);
                }
                path.InsertRange(0,origin.Walk.points);
                path.Reverse(0,origin.Walk.points.Count);
            }
            if(dest?.Away==true){
                Vector3 curb=path[path.Count-1];
                if(dest.TurnAtEntrance(curb,out var side,out var forward)){
                    for(int j=1;j<12;j++){
                        float theta=PI*j/12;
                        path.Add(curb+side*(Cos(theta)-1)+forward*Sin(theta));
                    }
                }
                path.AddRange(dest.search.points);
            }
            if(dest!=null&&!dest.Missed){
                path.AddRange(dest.bay.drive.points);path.AddRange(dest.Walk.points);
            }
        }

        // Caller owns path. The trip scheduler and the selected resident's
        // ribbon share this geometry without sharing selection or camera state.
        // Board and alight identify the transit portion. -1 means all street.
        void UseHouseholdDoor(Citizen c,List<Vector3> path,bool returning){
                if(path.Count>1&&tiles[c.Home].blockForm==4&&SecondDoor(c)&&
                    ParcelBook.For(tiles).sites.TryGetValue(c.Home,out var lot)&&lot.Envelope(tiles[c.Home]) is BlockEnvelope home){
                    var alternate=lot.fit.Center+Quaternion.Euler(0,lot.fit.yaw,0)*new Vector3(home.secondDoor,Streets.Surface,home.doorZ-.72f);
                    int end=returning?path.Count-1:0;
                    var next=path[returning?end-1:1];
                    if(Walking().Dry(alternate)&&Walking().Check(alternate,next))path[end]=alternate;
                }
        }

        bool BuildDailyRoute(Citizen c,bool returning,List<Vector3> path,out int board,out int alight)
        {
            bool ok=BuildDailyRoute(c,returning,path,testLegs);
            board=testLegs[0].board;alight=testLegs[0].alight;
            return ok;
        }

        bool BuildDailyRoute(Citizen c,bool returning,List<Vector3> path,RideSpan[] spans)
        {
            path.Clear();
            for(int i=0;i<spans.Length;i++)spans[i].board=spans[i].alight=-1;
            int daytime=c.Daytime;
            int from=returning?daytime:c.Home,to=returning?c.Home:daytime;
            if((uint)from>=Count||(uint)to>=Count||from==to||c.Travel==TravelMode.Home)return false;
            int first=AccessStreet(from),last=AccessStreet(to);
            bool ok;
            if(c.MotorTrip){
                first=VehicleAccess(from);last=VehicleAccess(to);
                if(c.Visit.Emergency){
                    if(from==c.Home)first=sim.LoadingPoint(first,out _);
                    if(to==c.Home)last=sim.LoadingPoint(last,out _);
                }
                if(first<0||last<0)return false;
                var origin=c.Travel==TravelMode.Car?traffic?.Parking.Stay(c.Id,!returning):null;
                if(origin?.Away==true && !origin.Missed)first=origin.lot.front;
                if(first>=0&&first==last){
                    var p=Curves.Center(tiles,first)+Vector3.up*Streets.Surface;
                    var tangent=(Footprint.At(to,tiles[to]).Center-Footprint.At(from,tiles[from]).Center).normalized;
                    path.Add(p-tangent*1.6f);path.Add(p+tangent*1.6f);
                    ok=true;
                }else ok=RoadLeg(path,first,last,true);
                if(ok && origin?.lot.curb==true && path.Count>=2)LeaveCurb(origin.bay,path);
                if(ok&&c.Travel==TravelMode.Car&&path==routePoints)ParkingRibbon(c,returning,path);
            }
            else if(!passengers.Find(c,returning,out var ride))
                ok=AppendWalk(path,from,to,first,last,default,default,c.Travel==TravelMode.Bicycle);
            else{
                int street=first;
                ok=c.LegCount>0&&c.LegCount<=spans.Length;
                for(int i=0;ok&&i<c.LegCount;i++){
                    if(i>0&&!passengers.Find(c,returning,out ride,i)){ok=false;break;}
                    var stops=passengers.lines[ride.network].stops;
                    ref var span=ref spans[i];
                    span.ride=ride;
                    ok=AppendWalk(path,i==0?from:-1,-1,street,stops[ride.from],
                        i==0?default:path[path.Count-1],StationAccess(ride,false))
                        &&AppendRide(path,ride,out span.board,out span.alight);
                    street=stops[ride.to];
                }
                if(ok)ok=AppendWalk(path,-1,to,street,last,path[path.Count-1],default);
            }
            if(ok&&path.Count>1){
                if(!c.MotorTrip){
                    UseHouseholdDoor(c,path,returning);
                    // Separate addresses on a mapped block may share the
                    // same entrance. A pair of coincident door points is
                    // not a drawable journey. Try the pedestrian network.
                    if(c.Travel==TravelMode.Walk&&!HasStride(path))
                        return BuildOutingRoute(from,to,path)&&HasStride(path);
                }
                return true;
            }
            path.Clear();
            for(int i=0;i<spans.Length;i++)spans[i].board=spans[i].alight=-1;
            return false;
        }

        bool SchoolRoute(int from,int to,List<Vector3> path){
            path.Clear();
            int first=VehicleAccess(from),last=VehicleAccess(to);
            if(first<0||last<0||first==last)return false;
            return RoadLeg(path,first,last,true)&&path.Count>=2;
        }

        bool ribbonOuting;
        int ribbonRestrictions,ribbonDiversions;
        void FindCommute(Citizen person,bool returning)
        {
            person=person.ForTrip(localTime);
            var excursion=person.CurrentOuting(localTime);
            int daytime=excursion.Valid?excursion.Lot:person.Daytime;
            int origin=person.DepartureLot(excursion);
            int source=returning?daytime:origin,destination=returning?origin:daytime;
            int revision=traffic?.Conditions.Restrictions??0,diverted=traffic?.Diversions??0;
            if(routeId==person.Id&&routeFrom==source&&routeTo==destination&&routeRevision==sim.Revision&&
               ribbonOuting==excursion.Valid&&revision==ribbonRestrictions&&diverted==ribbonDiversions)return;
            ribbonRestrictions=revision;ribbonDiversions=diverted;
            ribbonOuting=excursion.Valid;
            guideMode=0;
            routeId=person.Id;routeFrom=source;routeTo=destination;routeRevision=sim.Revision;
            routeDistances.Clear();
            if(traffic!=null&&traffic.DiversionPath(person,returning,excursion,routePoints)){
                for(int i=0;i<routeLegs.Length;i++)routeLegs[i].board=routeLegs[i].alight=-1;
                if(!excursion.Valid&&person.Travel==TravelMode.Car)ParkingRibbon(person,returning,routePoints);
            }else if(ribbonOuting){
                for(int i=0;i<routeLegs.Length;i++)routeLegs[i].board=routeLegs[i].alight=-1;
                if(person.SchoolDrive(excursion)){
                    if(!SchoolRoute(source,destination,routePoints))return;
                }else if(person.BikeEscort&&person.OnDutyTrip(excursion)){
                    if(!sim.TryResident(person.Home,person.Companion-1,out var pupil)||
                       !BuildDailyRoute(pupil,returning,routePoints,routeLegs))return;
                }else if(!BuildOutingRoute(source,destination,routePoints))return;
            }else if(!BuildDailyRoute(person,returning,routePoints,routeLegs))return;
            for(int i=0;i<routeLegs.Length&&routeLegs[i].board>=0;i++){
                routeLegs[i].color=NetworkTint(routeLegs[i].ride.network);
                routeLegs[i].color.a=255;
            }
            float distanceAlong=0;
            for(int j=0;j<routePoints.Count;j++)
            {
                var p=routePoints[j];
                if(j>0)distanceAlong+=Vector3.Distance(routePoints[j-1],p);
                routeDistances.Add(distanceAlong);
            }
        }

        Vector3 AlongCommute(float progress)
        {
            if(routePoints.Count<2)return GuidePoint(routeFrom);
            float d=Clamp01(progress)*routeDistances[routeDistances.Count-1];
            int index=routeDistances.BinarySearch(d);
            if(index>=0)return routePoints[index];
            int j=Clamp(~index,1,routePoints.Count-1);
            float t=InverseLerp(routeDistances[j-1],routeDistances[j],d);
            return Vector3.Lerp(routePoints[j-1],routePoints[j],t);
        }

        Vector3 PersonPosition()
        {
            if(!sim.TryCitizen(personId,out var person))return focus;
            return PersonPosition(person,out _);
        }

        Vector3 PersonPosition(Citizen person,out bool traveling)
        {
            traveling=person.Trip(localTime,out int from,out int to,out _)||person.OutingTrip(localTime,out from,out to,out _);
            int at=person.Destination(localTime);
            int origin=person.DepartureLot(person.CurrentOuting(localTime));
            bool returning=traveling?to==origin:at!=origin;
            FindCommute(person,returning);
            if(traveling)return traffic.AtTime(person,localTime,FastRouteRevision,out var actor)?actor.Position:SafeDoorstep(from,AccessStreet(from));
            Vector3 p=GuidePoint(at);
            p.y=Min(10f,view.heights[at]*.43f);
            return p;
        }

        void ShowCommute(Citizen person,int size)
        {
            if(guideMode==2 && guideSize==size)return;
            guideMode=2;guideSize=size;
            guideArt.Clear();
            float scale=size*.25f;
            if(routePoints.Count>1)
            {
                float length=routeDistances[routeDistances.Count-1];
                int stage=0;
                for(int j=1;j<routePoints.Count;j++)
                {
                    Vector3 a=routePoints[j-1]+Vector3.up*.53f,b=routePoints[j]+Vector3.up*.53f;
                    Vector3 n=GuideSide((b-a).normalized);
                    GuideBand(a,b,n,n,-1.04f*scale,1.04f*scale,GuideNavy);
                    while(stage<routeLegs.Length&&routeLegs[stage].board>=0&&j>routeLegs[stage].alight)stage++;
                    var tint=GuideTeal;
                    if(stage<routeLegs.Length&&routeLegs[stage].board>=0)
                        tint=j>routeLegs[stage].board?routeLegs[stage].color:stage==0?GuideTeal:GuideSun;
                    GuideBand(a,b,n,n,-.57f*scale,.57f*scale,tint);
                }
                int count=Clamp(RoundToInt(length/(6.2f*scale)),1,1300);
                for(int j=1;j<count;j++)
                {
                    Vector3 p=AlongCommute(j/(float)count)+Vector3.up*.53f;
                    GuideDisk(p,1.13f*scale,GuideNavy,false,9);
                    GuideDisk(p,.76f*scale,GuideIce,false,9);
                }
                for(int i=0;i<routeLegs.Length&&routeLegs[i].board>=0;i++){
                    ref var leg=ref routeLegs[i];
                    GuideTarget(routePoints[leg.board]+Vector3.up*.9f,3.48f*scale,leg.color);
                    GuideTarget(routePoints[leg.alight]+Vector3.up*.9f,3.48f*scale,leg.color);
                }
                int daytime=routeFrom==person.Home?routeTo:routeFrom;
                var end=GuidePoint(daytime);
                end.y=Max(1,view.heights[daytime]+.5f);
                GuideTarget(end,4.25f*scale,GuideSun);
            }
            var origin=GuidePoint(person.Home);
            origin.y=Max(1,view.heights[person.Home]+.5f);
            GuideTarget(origin,4.25f*scale,GuideTeal);
            guideArt.Write(guideRibbon);
        }

        void RenderGuides()
        {
            if(hideUI || guideInk==null)return;
            int size=Clamp(RoundToInt(distance*.0115f),2,20);
            if(Zoned((Kind)tool)&&!districtBrush&&!Editing&&panel==Panel.None){
                if(showCodes||(HasBatch?streetStudy:view.zoneBuildings)||distance>680)return;
                ShowSurvey();
                if(guideRibbon.vertexCount>0)
                    Graphics.DrawMesh(guideRibbon,Matrix4x4.identity,surveyInk,0,cam,0,null,ShadowCastingMode.Off,false);
                return;
            }
            if(panel==Panel.Person && sim.TryCitizen(personId,out var person))
            {
                Vector3 pin=PersonPosition(person,out bool traveling);
                ShowCommute(person,size);
                if(!traveling)pin.y=view.heights[person.Destination(localTime)]+1.8f;
                else pin.y+=1.6f;
                float depth=Vector3.Dot(pin-cam.transform.position,cam.transform.forward);
                if(depth>cam.nearClipPlane)
                {
                    float unit=2*depth*Tan(cam.fieldOfView*Deg2Rad*.5f)/Max(1,cam.pixelHeight);
                    var matrix=Matrix4x4.TRS(pin,cam.transform.rotation,Vector3.one*unit);
                    Graphics.DrawMesh(guidePin,matrix,pinInk,0,cam,0,null,ShadowCastingMode.Off,false);
                }
            }
            else
            {
                routeId=-1;
                if(!diagonal&&tool!=CurveTool || firstPoint<0 && hover<0)return;
                ShowCurve(size);
            }
            Graphics.DrawMesh(guideRibbon,Matrix4x4.identity,guideInk,0,cam,0,null,ShadowCastingMode.Off,false);
        }
    }
}
