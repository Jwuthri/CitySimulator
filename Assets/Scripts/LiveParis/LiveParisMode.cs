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
        // The previous city is held as a full
        // in-memory checkpoint, including tile-keyed editors and save branch.
        sealed class LiveParisSession : IDisposable
        {
            internal ParisEmergency emergency;
            internal ParisLocalCity districts;
            internal Snapshot previous;
            internal readonly DataHealth health=new();
            internal bool playable,playing,resumeGame,browse;
            internal double gameHours;
            internal float gameLight;
            internal ParisPower power;
            internal ParisUtilities utilities;
            internal LiveDrainage drains;
            internal bool Drainage=>tab==9&&drains!=null;
            internal bool counters=true;
            internal Layer pinLayer;
            internal Edit[] undo;
            internal (ParisSite[],int[],int)[] regional;
            internal double hours;
            internal string branch;
            internal int rate,resume;
            internal bool cycle,fast;
            internal ParisUpdates updates;
            internal Task<Action> loading;
            internal string loadingJob,pendingFolder,rejectedJob;
            internal LiveLocation place;
            internal bool Paris=>place.Paris;
            internal ParisHistory history;
            internal ParisWeather weather;
            internal CityPulse pulse;
            internal ParisWalks walks;
            internal bool conditions,openedNetwork,weatherHistory;
            internal int poiKind;
            internal Vector3 lastLocation=new(-5000,0,0);
            internal readonly List<ParisWalks.Place> nearby=new();
            internal string worldFolder;
            internal int seek;
            internal ParisFeeds data;
            internal ParisFlow traffic;
            internal ParisSky sky;
            internal ParisTransitView transit;
            internal ParisLayers layers;
            internal bool Layers=>tab==7&&layers!=null;
            internal ParisVelib velib;
            internal bool Bikes=>tab==6&&velib!=null;
            internal ParisSeine seine;
            internal bool Boats=>tab==5&&seine!=null;
            internal bool riverPreview;
            internal double previewStart;
            internal DateTimeOffset DisplayTime {
                get {
                    var time=testRailTime??data.local;
                    if(!Boats||!riverPreview)return time;
                    return time.AddHours(14+(data.now-previewStart)/3600-time.TimeOfDay.TotalHours);
                }
            }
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
            public void Dispose(){drains?.Dispose();utilities?.Dispose();power?.Dispose();walks?.Dispose();pulse?.Dispose();weather?.Dispose();data?.Dispose();traffic?.Dispose();sky?.Dispose();transit?.Dispose();seine?.Dispose();velib?.Dispose();layers?.Dispose();}
        }
        LiveParisSession liveParis;
        bool liveParisQA;
        bool ParisPlaying=>liveParis?.playing==true;
        bool LiveViewer=>liveParis!=null&&!liveParis.playing;
        bool LiveSurveyed(Vector3 point)=>liveParis.Paris?outskirts.Surveyed(point):!ParisWorld.Outside(point);
        IEnumerator LaunchLiveParis(int world=5,PlaceIndex.Place arrival=null,bool unionSquare=false){
            if(preparing!=0||liveParis!=null)yield break;
            preparing=world;panel=Panel.New;
            var place=LiveLocation.Cities[world-5];
            var updates=new ParisUpdates();
            string folder=updates.seed;
            if(place.Paris){
                updates.Start();
                while(!updates.Ready){yield return null;updates.Poll(0);}
                foreach(var job in ParisUpdates.Groups)updates.loaded[job]=updates.Folder(job);
            }else{
                if(world!=12){
                    updates.StartWorld(world);
                    folder=updates.WorldFolder(world);
                }
            }
            var paths=updates.loaded;
            string root=Path.Combine(Application.persistentDataPath,"LiveParis","History",world.ToString());
            var source=place.Paris?Task.Run(()=>RealRegion.ReadLiveSurvey(paths["map"],updates.seed)):RealRegion.ReadAsync(world,unionSquare);
            var atlas=Task.Run(async ()=>world==12?null:new LiveAtlas(updates.seed,await source.ConfigureAwait(false),root));
            var drainage=Task.Run(()=>LiveDrainage.Load(updates.seed,world));
            var utilities=Task.Run(()=>place.Paris?new ParisUtilities(updates.seed):null);
            var catalog=Task.Run(()=>place.Paris?new ParisLayers(paths["layers"],updates.seed):null);
            var bicycles=Task.Run(()=>world==12?null:new ParisVelib(place.Paris?paths["bikes"]:folder,place));
            // Build the first timetable window on the loader threads. The
            // first approach to street scale must not index every GTFS trip.
            ParisTransit ReadService(string path){
                var timetable=new ParisTransit(path,place);
                timetable.Tick(place.Local(DateTimeOffset.UtcNow));
                return timetable;
            }
            var service=Task.Run(async ()=>{
                if(world==12)return null;
                var timetable=new ParisTransit(place.Paris?Path.Combine(paths["transit"],"ParisTransit.bin"):
                    Path.Combine(folder,$"World{world}.bin"),place);
                var streets=await source.ConfigureAwait(false);
                if(!atlas.IsFaulted){
                    streets.atlas=await atlas.ConfigureAwait(false);
                    timetable.FitBuses(streets.atlas?.life?.heavy);
                }
                timetable.Tick(place.Local(DateTimeOffset.UtcNow));
                return timetable;
            });
            var mainline=Task.Run(()=>place.Paris?ReadService(Path.Combine(paths["trains"],"ParisMainline.bin")):null);
            var walks=Task.Run(()=>place.Paris?ParisWalks.Load(paths["footfall"]):null);
            var pois=Task.Run(()=>place.Paris?null:ParisWalks.Places(folder,world));
            var counters=Task.Run(()=>{
                if(!place.Paris)return new ParisFeeds(new List<ParisArc>(),default,place){volumes=ParisFeeds.Counts.Read(folder,world)};
                var rows=ParisArc.Read(Path.Combine(paths["counts"],"ParisCounts.bin"),out var monday);
                return new ParisFeeds(rows,monday);
            });
            while(!drainage.IsCompleted||!utilities.IsCompleted||!atlas.IsCompleted||!catalog.IsCompleted||!bicycles.IsCompleted||!counters.IsCompleted||!source.IsCompleted||
                !walks.IsCompleted||!pois.IsCompleted||!service.IsCompleted||!mainline.IsCompleted)yield return null;
            var session=new LiveParisSession{updates=updates,branch=branch,rate=rate,resume=resume,cycle=cycle,fast=fastDays,
                place=place,colors=place.Paris,worldFolder=folder};
            try{
                session.data=counters.GetAwaiter().GetResult();
                session.history=session.data.history=new ParisHistory(root);
                session.weather=new ParisWeather(root,place);
                T Optional<T>(Task<T> task) where T:class{
                    if(!task.IsFaulted)return task.Result;
                    Debug.LogWarning("Live "+place.name+" · "+task.Exception.GetBaseException().Message);return null;
                }
                session.utilities=Optional(utilities);
                session.layers=Optional(catalog);
                session.velib=Optional(bicycles);
                if(session.velib!=null)session.velib.history=session.history;
                var region=source.GetAwaiter().GetResult();
                region.atlas=Optional(atlas);
                region.drainage=session.drains=Optional(drainage);
                session.pulse=new CityPulse(region.atlas,session.history,place,updates.seed);
                var network=Optional(service);
                if(network!=null){
                    session.transit=new ParisTransitView(network,Optional(mainline));
                    if(!place.Paris)session.transit.mode=network.lines[0].mode;
                }
                if(place.Paris){
                    try{session.seine=new ParisSeine(Path.Combine(paths["map"],"ParisSeine.json"));session.seine.ReadCalendar(paths["boats"]);}
                    catch(Exception e){Debug.LogWarning("Live Paris · Seine service unavailable · "+e.Message);}
                    foreach(var pair in paths)if(pair.Value!=updates.seed)Debug.Log("Live Paris · loaded "+Path.GetFileName(pair.Value));
                }
                FinishMidnight();FinishSave();
                session.undo=history.ToArray();
                session.regional=outskirts?.RegionalUndo();
                session.hours=cityHours;
                FinishSave();
                session.previous=SnapshotNow();
                session.previous.written=lastWritten;session.previous.automatic=lastAutomatic;
                session.previous.resumeDirty=Unsaved;
                session.previous.source=RealRegion.Current;
                session.previous.generated=Bay.Generated;
                session.previous.tiles=tiles;
                Begin(true,null,false,world,region,place.Paris);
                session.walks=new ParisWalks{places=Optional(pois),pulse=session.pulse};
                session.walks.Set(Optional(walks));
                if(session.pulse.atlas?.life is DistrictLife area)area.vacation=session.walks.profiles?.vacation;
                session.traffic=new ParisFlow(session.data,sim,passengers,view.material);
                if(session.data.forecast!=null&&sim.mobility!=null){
                    sim.mobility.forecastSource=session.data;
                    sim.mobility.roadHour=-1;
                    sim.mobility.MeasureRoads((int)localTime);
                }
                session.sky=new ParisSky(place.Paris?sim.Region:null);
                liveParis=session;
                rate=0;cycle=false;hideUI=false;orbit=moving=false;
                typing=false;query=null;regionShown=false;
                Shader.SetGlobalFloat("_DataLayer",0);
                Shader.SetGlobalFloat("_TransitPlan",0);
                if(region.unionSquare)session.daylight=true;
                LiveHome();
                if(arrival!=null)CenterPlace(arrival);
                Debug.Log($"Live {place.name} entered · {session.traffic.matched} matched counter arcs · {session.data.arcs.Count} reference arcs");
                if(place.Paris){
                    session.districts=sim.localParis;
                    session.playable=true;
                    session.power=new ParisPower();
                    try{session.emergency=new ParisEmergency(updates.seed,buses,traffic.Conditions,sim.Tiles);}
                    catch(Exception ex){Debug.LogWarning("Paris rescue unavailable · "+ex.Message);}
                    branch=UnusedBranch("Live Paris");
                    session.playing=true;
                    Home();LiveLook(goal,goalDistance,goalAngle,goalTilt);
                    if(arrival!=null)CenterPlace(arrival);
                    if(liveParisQA){
                        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-parisForecastQA")>=0)StartCoroutine(ParisForecastFlight());
                        else if(Array.IndexOf(Environment.GetCommandLineArgs(),"-parisGameQA")>=0)StartCoroutine(ParisGameFlight());
                        else{BrowseParis(session);StartCoroutine(LiveParisFlight());}
                    }
                }else if(liveParisQA)StartCoroutine(LiveParisFlight());
            }catch(Exception ex){
                Debug.LogException(ex);
                if(session.previous!=null&&tiles!=session.previous.tiles){
                    liveParis=session;ExitLiveParis();
                }else{session.Dispose();Close();}
                Notify("Live "+place.name+" could not open. Your city has been kept.");
                if(liveParisQA)Application.Quit(1);
            }finally{preparing=0;}
        }
        void ExitLiveParis(){
            var s=liveParis;
            cam.farClipPlane=18200;
            cam.cullingMask=worldMask;
            hideUI=moving=orbit=false;
            CloseEmergency();liveParis=null;
            displayedDistrict=null;localSite=null;detailCard=indoorPlan=streetInfo=false;
            s.Dispose();
            Begin(false,s.previous);
            history.AddRange(s.undo);
            if(s.regional!=null)outskirts?.RestoreRegionalUndo(s.regional);
            cityHours=s.hours;
            branch=s.branch;rate=s.rate;resume=s.resume;cycle=s.cycle;fastDays=s.fast;
            RestoreSaveStatus(s.previous);
            previousMouse=Input.mousePosition;
            Notify(city+" resumed");
            Debug.Log("Live Paris returned · "+city);
        }

        void LiveLook(Vector3 point,float range,float yaw,float pitch){
            goal=focus=point;goalDistance=distance=range;goalAngle=angle=yaw;goalTilt=tilt=pitch;
            PlaceCamera();
        }
        void LiveHome(){
            destination=null;
            var s=liveParis;
            if(s.Layers)s.layers.selected=null;
            s.transit?.Clear();s.seine?.Clear();s.velib?.Clear();
            s.tracking=s.map=s.pan=false;s.incident=s.flight=null;s.road=null;s.page=0;
            var region=RealRegion.Current;
            if(region.unionSquare)LiveLook(region.focal,region.distance,region.angle,region.tilt);
            else LiveLook(s.Paris?ParisGeo.World(48.858,2.333):ParisGeo.Centre,s.Paris?3340:1950,15,54);
        }
        void LiveMap(bool show){
            var s=liveParis;
            s.map=show;s.pan=false;moving=orbit=false;hideUI=false;
            if(s.Layers){
                if(show){
                    atlasCenter=new Vector2(focus.x,focus.z);
                    atlasScale=.09f;
                }else{
                    var at=s.layers.selected?.position??new Vector3(atlasCenter.x,0,atlasCenter.y);
                    if(LiveSurveyed(at))LiveLook(at,1150,8,61);
                    else LiveHome();
                }
                return;
            }
            if(s.Bikes){
                BikeMap(s,show);
                return;
            }
            if(s.Boats){
                var vessel=s.seine.selected;
                if(show){
                    atlasCenter=vessel==null?new Vector2(4210,3610):new Vector2(vessel.position.x,vessel.position.z);
                    atlasScale=Min(.15f,(W-GreaterParisWidth-90)/6100f);
                }else if(vessel!=null)BoatFocus(s,vessel,false);
                else LiveLook(new Vector3(4430,0,3650),4620,0,58);
                return;
            }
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
                    if(LiveSurveyed(p))LiveLook(p,2250,0,63);
                    else LiveHome();
                }
                return;
            }
            if(destination!=null&&!s.tracking){
                var at=destination.point;
                if(show){atlasCenter=new Vector2(at.x,at.z);atlasScale=.13f;}
                else CenterPlace(destination);
                return;
            }
            if(!show)return;
            atlasCenter=new Vector2(4088,4088);
            atlasScale=Min(H,W-GreaterParisWidth)/(s.Paris?138000f:9700f);
            if(s.tracking){
                s.tracking=false;s.flight=null;
                LiveLook(s.Paris?ParisGeo.World(48.858,2.333):ParisGeo.Centre,s.Paris?3340:1950,15,54);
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
            if(!LiveSurveyed(report.position)){
                LiveMap(true);
                atlasCenter=new Vector2(report.position.x,report.position.z);
                atlasScale=.043f;
                LiveLook(s.Paris?ParisGeo.World(48.858,2.333):ParisGeo.Centre,s.Paris?3340:1950,15,54);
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
                    if(LiveSurveyed(p)){s.transit?.Clear();s.seine?.Clear();s.velib?.Clear();LiveMap(false);LiveLook(p,1850,0,65);}
                }
            }else{
                if(s.pan&&!s.tracking&&(s.mouseStart-m).sqrMagnitude>20){
                    var normal=NavigationNormal(cam.transform.forward);
                    var move=NavigationOffset(cam.ScreenPointToRay(m-delta),focus,normal)-NavigationOffset(cam.ScreenPointToRay(m),focus,normal);
                    goal+=move;focus+=move;
                }
                Control(dt,true);
                if(s.Drainage&&s.drains.overlay&&s.pan&&Input.GetMouseButtonUp(0)&&!ui&&(s.mouseStart-m).sqrMagnitude<20)
                {
                    var d=s.drains;
                    int hit=d.Pick(cam,s.pulse.atlas?.life,m,10*scale);
                    if(d.storm.active){d.storm.selected=hit;d.storm.playing=false;}
                    else d.selected=hit;
                }
                if(s.Paris&&!s.Drainage&&!s.Layers&&!s.Bikes&&!s.Boats&&!s.Transit&&!s.tracking&&s.pan&&Input.GetMouseButtonUp(0)&&!ui&&(s.mouseStart-m).sqrMagnitude<20){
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
        void TickLiveFeeds(LiveParisSession s){
            var data=s.data;
            data.Tick(Application.isFocused||liveParisQA||data.airStamp<=0);
            if(s.Paris)RefreshLiveData(s);else RefreshWorld(s);
            if(s.seek!=s.history.seek){
                if(s.tracking)LiveHome();
                s.seek=s.history.seek;s.traffic.ResetTime();s.transit?.Clear();s.seine?.Clear();s.velib?.Clear();
                s.tracking=s.riverPreview=false;s.incident=s.flight=null;s.road=null;
                if(s.history.Replay&&s.Layers){s.layers.Clear();s.tab=0;}
            }
            s.weather.Tick(data.now,data.ViewNow,Application.isFocused||liveParisQA);
            s.pulse.Tick(data,s.weather,Application.isFocused||liveParisQA);
            s.traffic.pulse=s.pulse;
            s.pulse.Terrain(s.map||s.tracking?0:distance,focus);
            if(s.playing){
                bool foreground=Application.isFocused||liveParisQA;
                s.power.Tick(data.now,foreground);
                s.seine?.GaugeTick(data.now,foreground);
            }else{
                // A request started in play can complete while its status is visible.
                s.power?.Tick(data.now,false);
            }
            if(s.transit!=null){
                var observations=s.testRailTime.HasValue?null:s.pulse.service;
                if(s.Paris&&!s.testRailTime.HasValue)s.transit.localNetwork.Interruptions(s.pulse);
                s.transit.localNetwork.Observe(observations);
                s.transit.mainline?.Observe(observations);
            }
            if(s.seine!=null){s.seine.levelOffset=s.pulse.stage;s.seine.wave=s.pulse.waveState;s.seine.waveClock=(float)(data.ViewNow%86400);}
            if(!s.Boats)s.riverPreview=false;
            if(!s.Paris&&s.transit!=null&&!s.openedNetwork){
                var network=s.transit.localNetwork;network.Tick(data.local);
                if(network.counts[s.transit.mode]==0){
                    for(int m=0;m<5;m++)if(network.counts[m]>0){s.transit.mode=m;break;}
                }
                s.openedNetwork=true;
            }
            if(s.playing?panel==Panel.Metro:s.Transit||!s.map&&!s.tracking&&distance<=570)
                s.transit?.Update(s.DisplayTime,s.map?new Vector3(atlasCenter.x,0,atlasCenter.y):focus,s.Transit);
            if(s.incident!=null&&s.Report==null)s.incident=null;
            float dt=Min(.1f,Time.unscaledDeltaTime);
            s.velib?.UpdateWorks(data);
            s.velib?.Tick(data.now,Application.isFocused||liveParisQA,s.Bikes);
            if(!s.playing)s.seine?.GaugeTick(data.now,s.Boats&&!data.Replay&&!s.riverPreview&&(liveParisQA||Application.isFocused));
            s.seine?.Tick(s.DisplayTime,data.now,!data.Replay&&!liveParisQA&&!s.riverPreview&&Application.isFocused&&s.Boats,dt);
            if(s.playing&&s.layers?.active!=null){
                if(panel!=Panel.Layers||WatchOpen||layer!=s.pinLayer)s.layers.Clear();
                else s.layers.feed.Poll(data.now);
            }else if(s.Layers)s.layers.feed.Poll(data.now);
        }
        void UpdateLiveParis(){
            var s=liveParis;
            if(s.exit){ExitLiveParis();return;}
            if(s.resumeGame){ResumeParis(s);return;}
            TickLiveFeeds(s);
            var data=s.data;
            float dt=Min(.1f,Time.unscaledDeltaTime);
            if(!liveParisQA&&FinderKeys()){s.pan=false;}
            else if(!liveParisQA&&!s.health.open&&s.Layers&&s.layers.typing){
                var layers=s.layers;
                foreach(char c in Input.inputString){
                    if(c=='\r'||c=='\n'){layers.typing=false;break;}
                    if(c=='\b'&&layers.search.Length>0)layers.search=layers.search[..^1];
                    else if((char.IsLetterOrDigit(c)||c==' '||c=='-')&&layers.search.Length<40)layers.search+=c;
                    layers.Filter();
                }
                if(Input.GetKeyDown(KeyCode.Escape)||Input.GetMouseButtonDown(0))layers.typing=false;
            }else if(!liveParisQA&&!s.health.open&&s.Transit&&s.transit.busInput){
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
                    else if(s.health.open)s.health.open=false;
                    else if(s.Layers&&s.layers.selected!=null)s.layers.selected=null;
                    else if(s.Layers&&s.layers.active!=null)s.layers.Clear();
                    else if(s.Bikes&&(s.velib.selected!=null||s.velib.station>=0))s.velib.Clear();
                    else if(s.Boats&&s.seine.selected!=null)s.seine.Clear();
                    else if(s.Transit&&s.transit.selected!=null)s.transit.Clear();
                    else if(s.map||s.tracking)LiveHome();
                    else{if(s.playable)ResumeParis(s);else ExitLiveParis();return;}
                }
                if(Input.GetKeyDown(KeyCode.H))LiveHome();
                if(Input.GetKeyDown(KeyCode.M))LiveMap(!s.map);
                if(Input.GetKeyDown(KeyCode.N))s.daylight=!s.daylight;
                if(Input.GetKeyDown(KeyCode.F2)&&!s.map)hideUI=!hideUI;
                LivePan(dt);
            }
            if(s.Bikes&&s.velib.follow)FollowBike(s,dt);
            if(s.Boats&&s.seine.follow)FollowBoat(s,dt);
            if(s.Transit&&s.transit.selected!=null){
                var transit=s.transit;
                if(!findingPlace&&(s.pan&&(Input.mousePosition-s.mouseStart).sqrMagnitude>20||Input.GetMouseButton(2)||
                    Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.D)))
                    transit.follow=false;
                if(transit.follow){
                    var pos=transit.selected.position;
                    if(!s.map&&!LiveSurveyed(pos))LiveMap(true);
                    if(s.map)atlasCenter=new Vector2(pos.x,pos.z);
                    else FollowTransit(s,transit.selected,dt);
                }
            }
            if(s.map||s.tracking)s.walks.visible=0;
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
            double hours=s.DisplayTime.TimeOfDay.TotalHours;
            localTime=(float)hours;
            // Drive the existing lighting curve from solar elevation in Paris.
            float declination=.4091f*Sin(2*PI*(data.local.DayOfYear-81)/365f);
            float latitude=(float)s.place.lat*Deg2Rad;
            float solar=(float)(hours-data.local.Offset.TotalHours)+(float)s.place.lon/15;
            float sun=Sin(latitude)*Sin(declination)+Cos(latitude)*Cos(declination)*Cos((solar-12)*PI/12);
            float night=1-SmoothStep(0,1,InverseLerp(-.13f,.095f,sun));
            float dusk=Clamp01(1-Abs(sun-.052f)*5.7f);
            clock=12.5f+(solar<12?-1:1)*Acos(Clamp(sun,-1,1))*12/PI;
            if(s.daylight){clock=12;night=dusk=0;}
            UpdateSky();
            var prints=traffic?.BeginPrints(cam,data.ViewNow,s.tracking);
            if(!s.tracking){
                var surface=focus;surface.y=0;
                traffic?.LiveConditions(cam,surface,localTime);
                MidnightProbe.Mark("inputs");
                outskirts?.Stream(cam,surface,distance,view.material);
                float motion=data.Replay?s.history.playing?Min(.25f,dt*s.history.speed):0:dt;
                MidnightProbe.Mark("outskirts");
                var storm=s.Drainage?s.drains.storm:null;
                storm?.Tick(s.drains,s.place,RealRegion.Current,traffic.gauge,data.Replay);
                var flood=storm?.Current!=null?storm.flood:null;
                flood?.Begin(storm.Current,surface);
                s.walks.flow=s.traffic;s.traffic.walkers=s.walks;s.traffic.optics=traffic;
                s.walks.Draw(cam,view.streetLibrary,view.material,surface,distance,s.DisplayTime,sim.Tiles,s.pulse.exposure,flood,prints,nearbyRoofs);
                s.pulse.street.Draw(cam,view.streetLibrary,view.material,surface,distance,s.DisplayTime,sim.Tiles,
                    s.pulse,s.transit?.localNetwork,s.walks.enabled,sim.Cleaning,prints,traffic!=null&&traffic.Pack>.15f);
                MidnightProbe.Mark("walks");
                traffic?.BeginLiveLights(s.pulse.exposure);
                s.traffic.Draw(cam,view.streetLibrary,view.material,surface,distance,motion,
                    (float)data.local.TimeOfDay.TotalSeconds,!s.Drainage&&!s.Transit&&!s.Boats&&!s.Bikes&&s.colors,flood,prints);
                traffic?.EndLiveLights(cam);
                if(s.Drainage){
                    flood?.Draw(cam,distance);
                    s.drains.Draw(cam,surface,distance);
                }
                MidnightProbe.Mark("cars");
                s.velib?.Neighbourhood(s.pulse.atlas?.life,s.DisplayTime,surface,distance);
                s.velib?.Draw(cam,view.streetLibrary,view.material,surface,distance,s.Bikes);
                MidnightProbe.Mark("bikes");
                s.seine?.Draw(cam,surface,distance,s.Boats);
                s.transit?.Draw(cam,view.material,surface,distance,s.Transit);
            }
            MidnightProbe.Mark("transit");
            view.Rebuild();
            MidnightProbe.Mark("rebuild");
            nearbyRoofs.Publish();
            prints?.End();StreetRooms(s.tracking);view.Render(distance,night,dusk,dt,clock,s.tracking);
            // The street renderer sets a short fog-based far plane. A plane
            // can be 12 km above the map even with the camera right behind it.
            if(s.tracking){
                cam.nearClipPlane=Max(2,cam.nearClipPlane);
                cam.farClipPlane=116000;
                s.sky.Aerial(cam);
            }
            MidnightProbe.Mark("render");
            s.sky.Draw(cam,data);
            UpdateSound();
        }
    }
}
