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
        Material guideInk,pinInk;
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
                if(bend>=0)GuideTarget(GuidePoint(bend),4.15f*scale,GuideSun);
            }
            if(hover>=0)GuideTarget(GuidePoint(hover),4.7f*scale,
                !invalid && firstPoint>=0 && bend<0?GuideSun:ink);
            guideArt.Write(guideRibbon);
        }

        readonly List<Vector3> routePoints=new List<Vector3>(256);
        readonly List<float> routeDistances=new List<float>(256);
        int routeId=-1,routeFrom,routeTo,routeFirstStop,routeLastStop,routeLine;
        int boardIndex,alightIndex;
        TravelMode routeMode;
        bool routeAtlas;

        // Cache the road cells, not the directional lanes. Returning commuters
        // reuse the same search but drive on the other side of the street.
        struct RoadPair
        {
            public int a,b,revision;
            public List<int> cells;
        }
        readonly RoadPair[] dailyRoads=new RoadPair[1024];
        readonly List<int> roadScratch=new List<int>(512);
        int FastRouteRevision { get; set; }=1;
        void InvalidateDailyRoutes()
        {
            FastRouteRevision++;
            routeId=-1;
        }

        List<int> DailyRoads(int source,int target)
        {
            if((uint)source>=Count || (uint)target>=Count ||
                tiles[source].kind!=Kind.Road || tiles[target].kind!=Kind.Road)return null;
            int a=Min(source,target),b=Max(source,target);
            int key=(int)(Geo.Hash(unchecked((uint)a*2654435761u^(uint)b))&1023);
            ref var pair=ref dailyRoads[key];
            if(pair.revision==FastRouteRevision && pair.a==a && pair.b==b)return pair.cells;
            roadScratch.Clear();
            roadScratch.Add(a);
            if(a!=b && !rail.RoadPath(a,b,roadScratch))roadScratch.Clear();
            // Keep memory bounded even on very long coastal detours.
            if(roadScratch.Count>512)return roadScratch;
            pair.a=a;pair.b=b;pair.revision=FastRouteRevision;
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
            for(int radius=3;radius<=12;radius++)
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

        void LanePoints(List<Vector3> path,int tile,int enter,int exit,float start,float end,float lane)
        {
            bool mapped=tiles[tile].mapped;
            int steps=(enter^2)==exit?12:enter!=exit||Curves.Curved(tiles[tile])?6:mapped?3:1;
            if(steps==1&&lane>4&&Streets.Intersection(Streets.Links(tiles,tile%N,tile/N)))steps=4;
            for(int k=0;k<=steps;k++)
            {
                Curves.Sample(tiles,tile,enter,exit,Lerp(start,end,k/(float)steps),lane,out var p,out var heading);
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

        bool RoadLeg(List<Vector3> path,int source,int target,bool car)
        {
            if(buses.measured!=null && source!=target && (uint)source<Count && (uint)target<Count
                && tiles[source].mapped && tiles[target].mapped && buses.MeasuredJourney(source,target,!car,path))return true;
            var cells=DailyRoads(source,target);
            if(cells==null||cells.Count==0)return false;
            if(source==target)
            {
                if(car)return false;
                AddRoutePoint(path,Curves.Center(tiles,source)+Vector3.up*Streets.Surface);
                return true;
            }
            int delta=source<target?1:-1,first=delta>0?0:cells.Count-1;
            for(int j=0,idx=first;j<cells.Count;j++,idx+=delta)
            {
                int id=cells[idx];
                int enter=j==0?CommuteDirection(id,cells[idx+delta]):CommuteDirection(cells[idx-delta],id);
                int exit=j+1==cells.Count?enter:CommuteDirection(id,cells[idx+delta]);
                // Two adjacent linear cells share a port. Long straight runs
                // need no intermediate waypoints between the junctions.
                if(j>0&&j+1<cells.Count&&enter==exit&&!tiles[id].mapped&&!Curves.Curved(tiles[id])
                    &&(car||!Streets.Intersection(Streets.Links(tiles,id%N,id/N))))continue;
                LanePoints(path,id,enter,exit,j==0?.5f:0,j+1==cells.Count?.5f:1,car?1.74f:4.89f);
            }
            return true;
        }

        bool BusLeg(List<Vector3> path,int number,int board,int alight,int first,int last,
            out int start,out int end)
        {
            start=end=-1;
            if((uint)number>=BusNetwork.LineCount)return false;
            var line=buses.Lines[number];
            if(!line.Active)return false;
            int from=Array.IndexOf(line.stops,board),to=Array.IndexOf(line.stops,alight);
            if(from<0||to<0||from==to||!RoadLeg(path,first,board,false))return false;
            int begin=line.stopLeg[from],finish=line.stopLeg[to];
            Vector3 curb=Vector3.up*(tiles[board].mapped?0:Streets.Surface);
            AddRoutePoint(path,line.platforms[from].center+curb);
            start=path.Count-1;
            // The return journey follows the remainder of the one-way bus
            // loop. Keep the original stop arrival offsets and U-turn arcs.
            for(int j=begin;;j=(j+1)%line.route.Length)
            {
                var leg=line.route[j];
                float t0=j==begin?leg.arrival:0,t1=j==finish?leg.arrival:1;
                int steps=leg.edgeId!=0?5:leg.enter!=leg.exit?10:Curves.Curved(tiles[leg.tile])||tiles[leg.tile].mapped?5:1;
                for(int k=0;k<=steps;k++){
                    buses.SampleLeg(leg,Lerp(t0,t1,k/(float)steps),1.74f,out var p,out _);
                    AddRoutePoint(path,p);
                }
                if(j==finish)break;
            }
            curb.y=tiles[alight].mapped?0:Streets.Surface;
            AddRoutePoint(path,line.platforms[to].center+curb);
            end=path.Count-1;
            return RoadLeg(path,alight,last,false);
        }

        static string CommuteService(Citizen c)
        {
            if(c.Line<=0)return c.Mode;
            if(c.Travel==TravelMode.Metro&&!c.AtlasRail)return "Streets M"+c.Line;
            if(c.Travel==TravelMode.Train||c.Travel==TravelMode.Metro)
                return "Atlas "+RailNetwork.Name(c.Line-1+(c.Travel==TravelMode.Train?RailNetwork.Modes:0));
            return c.Travel==TravelMode.Bus?"Bus "+c.Line:c.Mode;
        }

        // Caller owns path. The trip scheduler and the selected resident's
        // ribbon share this geometry without sharing selection or camera state.
        // Board and alight identify the transit portion. -1 means all street.
        bool BuildDailyRoute(Citizen c,bool returning,List<Vector3> path,out int board,out int alight)
        {
            path.Clear();board=alight=-1;
            int daytime=c.Work>=0?c.Work:c.School>=0?c.School:c.Park;
            int from=returning?daytime:c.Home,to=returning?c.Home:daytime;
            if((uint)from>=Count||(uint)to>=Count||from==to||c.Travel==TravelMode.Home)return false;
            int first=AccessStreet(from),last=AccessStreet(to);
            bool car=c.Travel==TravelMode.Car;
            if(!car)path.Add(Pos(from%N,from/N)+Vector3.up*Streets.Surface);
            int a=returning?c.Alight:c.Board,b=returning?c.Board:c.Alight;
            int line=c.Line-1;
            bool success;
            bool booked=passengers.Find(c,returning,out var ticket);
            // Only the profile ribbon needs the full rail or bus polyline.
            // A moving passenger follows the vehicle itself between platforms.
            if(booked&&path!=routePoints){
                success=RoadLeg(path,first,a,false);
                board=path.Count;path.Add(passengers.Platform(ticket,false));
                alight=path.Count;path.Add(passengers.Platform(ticket,true));
                success=success&&RoadLeg(path,b,last,false);
            }
            else if(!booked&&c.Travel>=TravelMode.Bus)
                success=RoadLeg(path,first,last,false);
            else if(c.Travel==TravelMode.Bus)
                success=BusLeg(path,line,a,b,first,last,out board,out alight);
            else if(c.Travel==TravelMode.Metro||c.Travel==TravelMode.Train)
            {
                success=RoadLeg(path,first,a,false);
                if(success)
                {
                    board=path.Count;
                    bool train=c.Travel==TravelMode.Train;
                    success=train||c.AtlasRail
                        ? (uint)line<RailNetwork.Modes&&rail.Trace(line+(train?RailNetwork.Modes:0),a,b,path)
                        : metro.Path(line,a,b,path);
                    alight=path.Count-1;
                    success=success&&alight>board&&RoadLeg(path,b,last,false);
                }
            }
            else success=RoadLeg(path,first,last,car);
            if(!success){path.Clear();board=alight=-1;return false;}
            if(board>=0&&booked&&path==routePoints){
                path[board]=passengers.Platform(ticket,false);
                path[alight]=passengers.Platform(ticket,true);
            }
            if(!car)AddRoutePoint(path,Pos(to%N,to/N)+Vector3.up*Streets.Surface);
            if(path.Count>1)return true;
            path.Clear();board=alight=-1;return false;
        }

        void FindCommute(Citizen person,bool returning)
        {
            int daytime=person.Work>=0?person.Work:person.School>=0?person.School:person.Park;
            int source=returning?daytime:person.Home,destination=returning?person.Home:daytime;
            int board=returning?person.Alight:person.Board,alight=returning?person.Board:person.Alight;
            if(routeId==person.Id&&routeFrom==source&&routeTo==destination&&routeFirstStop==board
                &&routeLastStop==alight&&routeLine==person.Line&&routeMode==person.Travel&&routeAtlas==person.AtlasRail)return;
            guideMode=0;
            routeId=person.Id;routeFrom=source;routeTo=destination;
            routeFirstStop=board;routeLastStop=alight;routeLine=person.Line;routeMode=person.Travel;
            routeAtlas=person.AtlasRail;
            routeDistances.Clear();
            if(!BuildDailyRoute(person,returning,routePoints,out boardIndex,out alightIndex))return;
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
            traveling=person.Trip(localTime,out int from,out int to,out _);
            int at=person.Destination(localTime);
            bool returning=traveling?to==person.Home:at!=person.Home;
            FindCommute(person,returning);
            if(traveling)return traffic.AtTime(person,localTime,FastRouteRevision,out var actor)?actor.Position:GuidePoint(from);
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
                var ink=boardIndex<0?GuideTeal:routeMode==TravelMode.Bus?BusNetwork.Color(routeLine-1):
                    routeMode==TravelMode.Train?RailNetwork.Color(RailNetwork.Modes+routeLine-1):
                    routeAtlas?RailNetwork.Color(routeLine-1):MetroNetwork.Color(routeLine-1);
                ink.a=255;
                for(int j=1;j<routePoints.Count;j++)
                {
                    Vector3 a=routePoints[j-1]+Vector3.up*.53f,b=routePoints[j]+Vector3.up*.53f;
                    Vector3 n=GuideSide((b-a).normalized);
                    GuideBand(a,b,n,n,-1.04f*scale,1.04f*scale,GuideNavy);
                    GuideBand(a,b,n,n,-.57f*scale,.57f*scale,boardIndex>=0&&(j<=boardIndex||j>alightIndex)?GuideTeal:ink);
                }
                int count=Clamp(RoundToInt(length/(6.2f*scale)),1,1300);
                for(int j=1;j<count;j++)
                {
                    Vector3 p=AlongCommute(j/(float)count)+Vector3.up*.53f;
                    GuideDisk(p,1.13f*scale,GuideNavy,false,9);
                    GuideDisk(p,.76f*scale,GuideIce,false,9);
                }
                if(boardIndex>=0)
                {
                    GuideTarget(routePoints[boardIndex]+Vector3.up*.9f,3.48f*scale,ink);
                    GuideTarget(routePoints[alightIndex]+Vector3.up*.9f,3.48f*scale,ink);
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
                if(tool!=11 || firstPoint<0 && hover<0)return;
                ShowCurve(size);
            }
            Graphics.DrawMesh(guideRibbon,Matrix4x4.identity,guideInk,0,cam,0,null,ShadowCastingMode.Off,false);
        }
    }
}
