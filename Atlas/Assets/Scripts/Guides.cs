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
            routeId=-1;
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

        readonly List<int> commuteCells=new List<int>(128);
        readonly List<Vector3> routePoints=new List<Vector3>(256);
        readonly List<float> routeDistances=new List<float>(256);
        static readonly int[] CommuteStep={N,1,-N,-1};
        int[] commutePrevious,commuteOpen;
        int routeId=-1,routeFrom,routeTo,routeFirstStop,routeLastStop,routeLine;
        int boardIndex,alightIndex;
        TravelMode routeMode;

        // Append one shortest path to the existing itinerary. A trip with
        // transit has two independent walks joined by a directed line segment.
        bool RouteWalk(int source,int target)
        {
            if((uint)source>=Count || (uint)target>=Count ||
                tiles[source].kind!=Kind.Road || tiles[target].kind!=Kind.Road) return false;
            commutePrevious??=new int[Count];
            commuteOpen??=new int[Count];
            Array.Fill(commutePrevious,-1);
            commutePrevious[source]=source;
            commuteOpen[0]=source;
            int head=0,tail=1;
            while(head<tail && commutePrevious[target]<0)
            {
                int i=commuteOpen[head++];
                for(int dir=0;dir<4;dir++)
                {
                    if(!Curves.Connected(tiles,i,dir))continue;
                    int next=i+CommuteStep[dir];
                    if(commutePrevious[next]>=0) continue;
                    commutePrevious[next]=i;
                    commuteOpen[tail++]=next;
                }
            }
            if(commutePrevious[target]<0)return false;
            int start=commuteCells.Count;
            for(int i=target;i!=source;i=commutePrevious[i]) commuteCells.Add(i);
            if(start==0 || commuteCells[start-1]!=source)commuteCells.Add(source);
            commuteCells.Reverse(start,commuteCells.Count-start);
            return true;
        }

        bool RouteCoach(int board,int alight,int line)
        {
            if((uint)line>=BusNetwork.LineCount || !buses.Lines[line].Active) return false;
            var legs=buses.Lines[line].route;
            int begin=-1;
            for(int i=0;i<legs.Length;i++)
                if(legs[i].stop>=0 && legs[i].tile==board){begin=i;break;}
            if(begin<0)return false;
            for(int k=1;k<legs.Length;k++)
            {
                var leg=legs[(begin+k)%legs.Length];
                commuteCells.Add(leg.tile);
                if(leg.stop>=0 && leg.tile==alight)return true;
            }
            return false;
        }

        static int CommuteDirection(int from,int to)
        {
            int d=to-from;
            return d==N?0:d==1?1:d==-N?2:3;
        }

        void RoutePoint(Vector3 p)
        {
            p.y=Max(p.y,.59f);
            int j=routePoints.Count;
            float span=j>0?(p-routePoints[j-1]).magnitude:0;
            if(j>0 && span<.032f)return;
            routePoints.Add(p);
            routeDistances.Add(j==0?0:routeDistances[j-1]+span);
        }

        void FindCommute(Citizen person,bool returning)
        {
            int daytime=person.Work>=0?person.Work:person.School>=0?person.School:person.Park;
            int source=returning?daytime:person.Home,destination=returning?person.Home:daytime;
            int board=returning?person.Alight:person.Board,alight=returning?person.Board:person.Alight;
            if(routeId==person.Id && routeFrom==source && routeTo==destination && routeFirstStop==board
                && routeLastStop==alight && routeLine==person.Line && routeMode==person.Travel)return;
            guideMode=0;
            routeId=person.Id;routeFrom=source;routeTo=destination;
            routeFirstStop=board;routeLastStop=alight;routeLine=person.Line;routeMode=person.Travel;
            routePoints.Clear();routeDistances.Clear();commuteCells.Clear();
            boardIndex=alightIndex=-1;
            if(source<0 || destination<0 || person.Commute==0)return;
            if(person.Travel==TravelMode.Metro||person.Travel==TravelMode.Train){
                var points=new List<Vector3>();
                int line=(person.Travel==TravelMode.Metro?0:4)+person.Line-1;
                if(rail.Trace(line,board,alight,points)){
                    RoutePoint(GuidePoint(source));
                    foreach(var node in points)RoutePoint(node);
                    RoutePoint(GuidePoint(destination));
                    return;
                }
            }
            int first=sim.Frontage(source),last=sim.Frontage(destination);
            if(person.Travel==TravelMode.Bus && RouteWalk(first,board))
            {
                int boarding=commuteCells.Count-1;
                if(RouteCoach(board,alight,person.Line-1))
                {
                    int leaving=commuteCells.Count-1;
                    if(RouteWalk(alight,last)){boardIndex=boarding;alightIndex=leaving;}
                }
            }
            if(boardIndex<0)
            {
                commuteCells.Clear();
                if(!RouteWalk(first,last))return;
            }

            RoutePoint(GuidePoint(source));
            for(int j=0;j<commuteCells.Count;j++)
            {
                int tile=commuteCells[j];
                if(commuteCells.Count==1){RoutePoint(Curves.Center(tiles,tile));break;}
                int incoming=j==0?CommuteDirection(tile,commuteCells[1]):CommuteDirection(commuteCells[j-1],tile);
                int outgoing=j+1==commuteCells.Count?incoming:CommuteDirection(tile,commuteCells[j+1]);
                bool coach=j>=boardIndex && j<=alightIndex;
                float lane=coach || person.Travel==TravelMode.Car ? 1.74f : 4.89f;
                int steps=Curves.Curved(tiles[tile]) || incoming!=outgoing ? 7 : 1;
                float t0=j==0?.5f:0,t1=j+1==commuteCells.Count?.5f:1;
                for(int k=0;k<=steps;k++)
                {
                    float t=Lerp(t0,t1,k/(float)steps);
                    Curves.Sample(tiles,tile,incoming,outgoing,t,lane,out var p,out _);
                    RoutePoint(p);
                }
            }
            RoutePoint(GuidePoint(destination));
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
            traveling=person.Trip(localTime,out _,out int to,out float progress);
            int at=person.Destination(localTime);
            bool returning=traveling?to==person.Home:at!=person.Home;
            FindCommute(person,returning);
            if(traveling && routePoints.Count>1)return AlongCommute(progress);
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
                var ink=boardIndex>=0?BusNetwork.Color(routeLine-1):GuideTeal;
                ink.a=255;
                for(int j=1;j<routePoints.Count;j++)
                {
                    Vector3 a=routePoints[j-1],b=routePoints[j];
                    Vector3 n=GuideSide((b-a).normalized);
                    GuideBand(a,b,n,n,-1.04f*scale,1.04f*scale,GuideNavy);
                    GuideBand(a,b,n,n,-.57f*scale,.57f*scale,ink);
                }
                int count=Clamp(RoundToInt(length/(6.2f*scale)),1,1300);
                for(int j=1;j<count;j++)
                {
                    Vector3 p=AlongCommute(j/(float)count);
                    GuideDisk(p,1.13f*scale,GuideNavy,false,9);
                    GuideDisk(p,.76f*scale,GuideIce,false,9);
                }
                if(boardIndex>=0)
                {
                    GuideTarget(Curves.Center(tiles,routeFirstStop)+Vector3.up*.9f,3.48f*scale,ink);
                    GuideTarget(Curves.Center(tiles,routeLastStop)+Vector3.up*.9f,3.48f*scale,ink);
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
