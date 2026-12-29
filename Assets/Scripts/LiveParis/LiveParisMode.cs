using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class ParisWorld
    {
        internal (ParisSite[],int[],int)[] RegionalUndo()=>history.ToArray();
        internal void RestoreRegionalUndo((ParisSite[],int[],int)[] entries){
            for(int i=entries.Length-1;i>=0;i--)history.Push(entries[i]);
        }
    }

    public sealed partial class Mayor
    {
        // This is a spectator session. The normal city is held as a full
        // in-memory checkpoint, including tile-keyed editors and save branch.
        sealed class LiveParisSession : IDisposable
        {
            internal Snapshot previous;
            internal Edit[] undo;
            internal (ParisSite[],int[],int)[] regional;
            internal double hours;
            internal string branch;
            internal int rate,resume;
            internal bool cycle,fast;
            internal ParisFeeds data;
            internal ParisFlow traffic;
            internal ParisSky sky;
            internal ParisTransitView transit;
            internal DateTimeOffset? testRailTime;
            internal bool Transit=>tab==4&&transit!=null;
            internal bool map,colors=true,showPins=true,daylight,collapsed,exit,tracking;
            internal int page,tab;
            internal float course;
            internal string incident,flight;
            internal ParisArc road;
            internal Vector3 mouseStart,mouseLast;
            internal bool pan;
            internal readonly List<ParisArc> listed=new();
            internal readonly List<Rect> pins=new();
            internal int listRevision=-1;
            internal Vector3 listCenter;
            internal ParisFlight Plane=>flight==null?null:data.planes.Find(p=>p.key==flight);
            internal ParisIncident Report=>incident==null?null:data.reports.Find(p=>p.key==incident);
            public void Dispose(){data?.Dispose();traffic?.Dispose();sky?.Dispose();transit?.Dispose();}
        }
        LiveParisSession liveParis;
        bool liveParisQA;
        IEnumerator LaunchLiveParis(){
            if(preparing!=0||liveParis!=null)yield break;
            preparing=5;panel=Panel.New;
            var source=RealRegion.ReadAsync(5);
            string path=Path.Combine(Application.streamingAssetsPath,"Regions","ParisCounts.bin");
            string servicePath=Path.Combine(Application.streamingAssetsPath,"Regions","ParisTransit.bin");
            string railPath=Path.Combine(Path.GetDirectoryName(servicePath),"ParisMainline.bin");
            var service=Task.Run(()=>new ParisTransit(servicePath));
            var mainline=Task.Run(()=>new ParisTransit(railPath));
            var counters=Task.Run(()=>{
                var rows=ParisArc.Read(path,out var monday);
                return new ParisFeeds(rows,monday);
            });
            while(!counters.IsCompleted||!source.IsCompleted||!service.IsCompleted||!mainline.IsCompleted)yield return null;
            var session=new LiveParisSession{branch=branch,rate=rate,resume=resume,cycle=cycle,fast=fastDays};
            try{
                session.data=counters.GetAwaiter().GetResult();
                var region=source.GetAwaiter().GetResult();
                if(mainline.IsFaulted)Debug.LogWarning("Live Paris · mainline timetable unavailable · "+mainline.Exception.GetBaseException().Message);
                if(service.IsFaulted)Debug.LogWarning("Live Paris · timetable unavailable · "+service.Exception.GetBaseException().Message);
                else session.transit=new ParisTransitView(service.Result,mainline.IsFaulted?null:mainline.Result);
                FinishMidnight();FinishSave();
                session.undo=history.ToArray();
                session.regional=outskirts?.RegionalUndo();
                session.hours=cityHours;
                session.previous=SnapshotNow();
                session.previous.source=RealRegion.Current;
                session.previous.generated=Bay.Generated;
                session.previous.tiles=tiles;
                Begin(true,null,false,5,region);
                session.traffic=new ParisFlow(session.data,sim,passengers,view.material);
                session.sky=new ParisSky(sim.Region);
                liveParis=session;
                rate=0;cycle=false;hideUI=false;orbit=moving=false;
                typing=false;query=null;regionShown=false;
                Shader.SetGlobalFloat("_DataLayer",0);
                Shader.SetGlobalFloat("_TransitPlan",0);
                LiveHome();
                Debug.Log($"Live Paris entered · {session.traffic.matched} matched counter arcs · {session.data.arcs.Count} reference arcs");
                if(liveParisQA)StartCoroutine(LiveParisFlight());
            }catch(Exception ex){
                Debug.LogException(ex);
                if(session.previous!=null&&tiles!=session.previous.tiles){
                    liveParis=session;ExitLiveParis();
                }else{session.Dispose();Close();}
                Notify("Live Paris could not open. Your city has been kept.");
                if(liveParisQA)Application.Quit(1);
            }finally{preparing=0;}
        }
        void ExitLiveParis(){
            var s=liveParis;
            cam.farClipPlane=18200;
            cam.cullingMask=worldMask;
            hideUI=moving=orbit=false;
            liveParis=null;
            s.Dispose();
            Begin(false,s.previous);
            history.AddRange(s.undo);
            if(s.regional!=null)outskirts?.RestoreRegionalUndo(s.regional);
            cityHours=s.hours;
            branch=s.branch;rate=s.rate;resume=s.resume;cycle=s.cycle;fastDays=s.fast;
            previousMouse=Input.mousePosition;
            Notify(city+" resumed");
            Debug.Log("Live Paris returned · "+city);
        }

        void LiveLook(Vector3 point,float range,float yaw,float pitch){
            goal=focus=point;goalDistance=distance=range;goalAngle=angle=yaw;goalTilt=tilt=pitch;
            PlaceCamera();
        }
        void LiveHome(){
            var s=liveParis;
            s.transit?.Clear();
            s.tracking=s.map=s.pan=false;s.incident=s.flight=null;s.road=null;s.page=0;
            LiveLook(ParisGeo.World(48.858,2.333),3340,15,54);
        }
        void LiveMap(bool show){
            var s=liveParis;
            s.map=show;s.pan=false;moving=orbit=false;hideUI=false;
            if(s.Transit){
                var ride=s.transit.selected;
                if(show){
                    var at=ride?.position??focus;
                    atlasCenter=new Vector2(at.x,at.z);
                    atlasScale=ride!=null?(ride.Line.Regional?.083f:.145f):s.transit.mode==ParisTransit.Rer?.023f:.068f;
                    if(ride==null&&s.transit.mode>=ParisTransit.Tram)
                        FrameTransit(s.transit);
                }else if(ride!=null)TransitFocus(s,ride,false);
                else{
                    var p=new Vector3(atlasCenter.x,0,atlasCenter.y);
                    if(outskirts.Surveyed(p))LiveLook(p,2250,0,63);
                    else LiveHome();
                }
                return;
            }
            if(!show)return;
            atlasCenter=new Vector2(4088,4088);
            atlasScale=Min(H,W-GreaterParisWidth)/138000f;
            if(s.tracking){
                s.tracking=false;s.flight=null;
                LiveLook(ParisGeo.World(48.858,2.333),3340,15,54);
            }
        }
        void LiveStreet(ParisArc road,bool jump){
            var s=liveParis;
            s.road=road;s.tab=0;s.incident=s.flight=null;s.tracking=false;s.collapsed=false;
            if(!jump)return;
            LiveMap(false);
            s.traffic.Inspect(road);
            Vector3 dir=road.points[^1]-road.points[0];
            LiveLook(road.Focus,road.lane.HasValue?118:340,Atan2(dir.x,dir.z)*Rad2Deg+18,47);
        }
        void LiveReport(ParisIncident report){
            var s=liveParis;
            s.tab=1;s.incident=report.key;s.tracking=false;s.road=null;s.flight=null;s.collapsed=false;
            if(!outskirts.Surveyed(report.position)){
                LiveMap(true);
                atlasCenter=new Vector2(report.position.x,report.position.z);
                atlasScale=.043f;
                LiveLook(ParisGeo.World(48.858,2.333),3340,15,54);
                return;
            }
            LiveMap(false);
            LiveLook(report.position,370,20,52);
        }
        void LivePlane(ParisFlight plane){
            var s=liveParis;
            LiveMap(false);
            s.tab=2;s.flight=plane.key;s.tracking=true;s.incident=null;s.road=null;s.collapsed=false;
            var p=s.data.Locate(plane,out float yaw);
            s.course=yaw;
            LiveLook(p,Airframe.Length(plane.type)*2.12f,yaw+131,17);
        }
        void LivePan(float dt){
            var s=liveParis;
            var m=Input.mousePosition;
            var delta=m-s.mouseLast;s.mouseLast=m;
            bool ui=OverHud(m)&&!hideUI;
            if(Input.GetMouseButtonDown(0)&&!ui){
                s.pan=true;s.mouseStart=m;
            }
            if(s.map){
                var pos=new Vector2(m.x/scale,H-m.y/scale);
                float old=atlasScale;
                if(!ui)atlasScale=Clamp(old*Pow(1.2f,Input.mouseScrollDelta.y),.0026f,.15f);
                var offset=pos-AtlasOrigin;
                atlasCenter+=new Vector2(offset.x,-offset.y)*(1/old-1/atlasScale);
                if(s.pan||Input.GetMouseButton(2))atlasCenter-=(Vector2)delta/(scale*atlasScale);
                int Axis(KeyCode a,KeyCode b)=>(Input.GetKey(a)?1:0)-(Input.GetKey(b)?1:0);
                atlasCenter+=new Vector2(Axis(KeyCode.D,KeyCode.A),Axis(KeyCode.W,KeyCode.S))*dt*540/atlasScale;
                atlasCenter=Vector2.Min(Vector2.Max(atlasCenter,new Vector2(-128000,-128000)),new Vector2(136000,136000));
                if(Input.GetMouseButtonUp(0)&&s.pan&&!ui&&(s.mouseStart-m).sqrMagnitude<16){
                    var target=atlasCenter+new Vector2(offset.x,-offset.y)/atlasScale;
                    var p=new Vector3(target.x,0,target.y);
                    if(outskirts.Surveyed(p)){s.transit?.Clear();LiveMap(false);LiveLook(p,1850,0,65);}
                }
            }else{
                if(s.pan&&!s.tracking&&(s.mouseStart-m).sqrMagnitude>20){
                    var normal=NavigationNormal(cam.transform.forward);
                    var move=NavigationOffset(cam.ScreenPointToRay(m-delta),focus,normal)-NavigationOffset(cam.ScreenPointToRay(m),focus,normal);
                    goal+=move;focus+=move;
                }
                Control(dt,true);
                if(!s.Transit&&!s.tracking&&s.pan&&Input.GetMouseButtonUp(0)&&!ui&&(s.mouseStart-m).sqrMagnitude<20){
                    var p=Ground(m);
                    ParisArc closest=null;float best=Clamp(distance*.013f,9,115);
                    if(distance<=850&&!ParisWorld.Outside(p))closest=s.traffic.LaneAt(p,best);
                    else foreach(var a in s.data.arcs){
                        if(!a.current.Valid)continue;
                        for(int i=1;i<a.points.Length;i++){
                            var v=a.points[i]-a.points[i-1];var d=p-a.points[i-1];
                            float gap=(d-v*Clamp01(Vector3.Dot(v,d)/Max(.01f,v.sqrMagnitude))).magnitude;
                            if(gap<best){best=gap;closest=a;}
                        }
                    }
                    if(closest!=null)LiveStreet(closest,false);
                }
            }
            if(!Input.GetMouseButton(0))s.pan=false;
        }
        void UpdateLiveParis(){
            var s=liveParis;
            if(s.exit){ExitLiveParis();return;}
            var data=s.data;
            data.Tick(Application.isFocused||liveParisQA||data.airStamp<=0);
            if(s.Transit||!s.map&&!s.tracking&&distance<=570)
                s.transit?.Update(s.testRailTime??data.local,s.map?new Vector3(atlasCenter.x,0,atlasCenter.y):focus,s.Transit);
            if(s.incident!=null&&s.Report==null)s.incident=null;
            float dt=Min(.1f,Time.unscaledDeltaTime);
            if(!liveParisQA&&s.Transit&&s.transit.busInput){
                var transit=s.transit;
                foreach(char c in Input.inputString){
                    if(c=='\r'||c=='\n'){transit.busInput=false;break;}
                    if(c=='\b'&&transit.filter.Length>0)transit.Filter(2,transit.filter[..^1]);
                    else if((char.IsLetterOrDigit(c)||c=='-')&&transit.filter.Length<12)
                        transit.Filter(2,transit.filter+char.ToUpperInvariant(c));
                    transit.busInput=true;s.page=0;
                }
                if(Input.GetKeyDown(KeyCode.Escape)||Input.GetMouseButtonDown(0))transit.busInput=false;
            }else if(!liveParisQA){
                if(Input.GetKeyDown(KeyCode.Escape)){
                    if(hideUI)hideUI=false;
                    else if(s.Transit&&s.transit.selected!=null)s.transit.Clear();
                    else if(s.map||s.tracking)LiveHome();
                    else{ExitLiveParis();return;}
                }
                if(Input.GetKeyDown(KeyCode.H))LiveHome();
                if(Input.GetKeyDown(KeyCode.M))LiveMap(!s.map);
                if(Input.GetKeyDown(KeyCode.N))s.daylight=!s.daylight;
                if(Input.GetKeyDown(KeyCode.F2)&&!s.map)hideUI=!hideUI;
                LivePan(dt);
            }
            if(s.Transit&&s.transit.selected!=null){
                var transit=s.transit;
                if(s.pan&&(Input.mousePosition-s.mouseStart).sqrMagnitude>20||Input.GetMouseButton(2)||
                    Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.D))
                    transit.follow=false;
                if(transit.follow){
                    var pos=transit.selected.position;
                    if(!s.map&&!outskirts.Surveyed(pos))LiveMap(true);
                    if(s.map)atlasCenter=new Vector2(pos.x,pos.z);
                    else FollowTransit(s,transit.selected,dt);
                }
            }
            if(s.map){cam.cullingMask=0;return;}
            if(s.tracking){
                var plane=s.Plane;
                if(plane!=null){
                    goal=focus=s.data.Locate(plane,out var course);
                    float turn=DeltaAngle(s.course,course);
                    angle+=turn;goalAngle+=turn;s.course=course;
                    goalDistance=Clamp(goalDistance,Airframe.Length(plane.type)*.86f,6500);
                    PlaceCamera();
                    if(!hideUI&&!s.collapsed)cam.transform.position+=cam.transform.right*(distance*.059f);
                }else{LiveHome();s.tab=2;}
            }
            cam.cullingMask=s.tracking?1<<ParisSky.Layer:worldMask;
            double hours=data.local.TimeOfDay.TotalHours;
            localTime=(float)hours;
            // Drive the existing lighting curve from solar elevation in Paris.
            float declination=.4091f*Sin(2*PI*(data.local.DayOfYear-81)/365f);
            float latitude=48.859f*Deg2Rad;
            float solar=(float)(hours-data.local.Offset.TotalHours)+2.326f/15;
            float sun=Sin(latitude)*Sin(declination)+Cos(latitude)*Cos(declination)*Cos((solar-12)*PI/12);
            float night=1-SmoothStep(0,1,InverseLerp(-.13f,.095f,sun));
            float dusk=Clamp01(1-Abs(sun-.052f)*5.7f);
            clock=12.5f+(solar<12?-1:1)*Acos(Clamp(sun,-1,1))*12/PI;
            if(s.daylight){clock=12;night=dusk=0;}
            if(!s.tracking){
                var surface=focus;surface.y=0;
                outskirts.Stream(cam,surface,distance,view.material);
                s.traffic.Draw(cam,view.streetLibrary,view.material,surface,distance,dt,
                    (float)data.local.TimeOfDay.TotalSeconds,!s.Transit&&s.colors);
                s.transit?.Draw(cam,view.material,surface,distance,s.Transit);
            }
            view.Rebuild();
            UpdateSky();view.Render(distance,night,dusk,dt,clock,s.tracking);
            // The street renderer sets a short fog-based far plane. A plane
            // can be 12 km above the map even with the camera right behind it.
            if(s.tracking){
                cam.nearClipPlane=Max(2,cam.nearClipPlane);
                cam.farClipPlane=116000;
                s.sky.Aerial(cam);
            }
            s.sky.Draw(cam,data);
            UpdateSound();
        }
    }
}
