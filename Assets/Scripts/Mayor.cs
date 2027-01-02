using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    [RequireComponent(typeof(Camera))]
    public sealed partial class Mayor : MonoBehaviour
    {
        [Serializable]
        sealed class Snapshot
        {
            internal Snapshot CopyForSave()=>(Snapshot)MemberwiseClone();
            public int version=7;
            public string stylePack;
            [NonSerialized] public DateTime written;
            [NonSerialized] public bool automatic,resumeDirty,foundQuay;
            public Landscape landscape;
            [NonSerialized] public GeneratedMap generated;
            public int[] finishes;
            public PhotoFacade[] photos;
            public BidDecision[] designVotes;
            public CurveParcel[] parcels;
            public byte[] floorStyles;
            public LineDay[] transitDays;
            public LineTrial[] trials;
            public StopHour[] stopHours,stopArchive;
            public int streetWorksVersion;
            public ZonePreset[] codes;
            public AlertCase[] alerts;
            public MayorMemory mayor;
            public StreetReading[] streetReadings;
            public ValueBase values;
            public Decision[] decisions;
            public int[] mutedAlerts;
            public GardenPlan[] gardens;
            public Promenade[] paths;
            public ParkUse[] parks;
            public WasteDay waste;
            public int[] streetDirt;
            public LanePlan[] lanePlans;
            public Grade[] grades;
            public Pool[] runoff;
            public FlowMeter runoffMeter;
            public float waterPhase;
            public RainState rainState;
            public PlantRecord[] planting;
            public bool mixedMap,streetFronts,unionSquare;
            public int[] homeWalks;
            public int[] mappedWaste;
            [NonSerialized] public RealRegion source;
            public RailLine[] railLines;
            public bool delta;
            public int world;
            public BusLine[] lines;
            public MetroLine[] subway;
            public int[] ids;
            public float localTime;
            public Tile[] tiles;
            public CityState state;
            public string city;
            public Vector3 focus;
            public float angle, tilt, distance, clock;
            public bool followSun;
        }
        enum Panel { None, Overview, Events, City, Budget, Census, Goals, Layers, Inspect, Parking, Renovate, Rail, Buses, People, Person, Projects, Study, Street, Occupants, Operations, Care, Metro, Housing, Family, Property, Neighbourhood, LineLab, Help, New, Load, Restore, Legacy, Workshop, ImportStreets, ImportAtlas, Sources, Quit, Generate, Garden, Branches, Preferences, Styles, GraphicsOptions }
        enum Layer { Natural, Zones, Traffic, Power, Water, Value, Pollution, Health, Education, Parks, Waste, Police, Fire, Employment, Productivity, Wealth, Duration, Noise, Mobility }
        class Edit
        {
            public List<int> ids=new List<int>();
            public List<Tile> before=new List<Tile>();
            public int price,saleNumber,rescueDay=-1,reuse=-1;
            public Edit previousInOrder;
            public List<Operations> failedBids;
            public int block,recurring;
            public bool common;
            public int reviewId,valueDate;
            public List<Decision> retiredReviews;
            public List<int> lostValues;
            public List<(StreetReading at,StreetReading prior)> watchBefore;
            public int divided=-1;
            public List<(int row,int index,int fee)> retired;
            public bool street,quayBlock;
            public Grade[] oldGrades;
            public Grade? foundation;
            public Pool[] oldWater;
            public FlowMeter oldMeter;
            public Promenade[] pathsBefore;
            public List<Pool> displacedWater;
            public CurveParcel[] added;
            public List<CurveParcel> removed;
            public bool paintFront;
            public List<(int id,BuildingStyle style,bool front)> painted;
            public int paintLot=-1,renovated=-1,renovationLevel;
            public MapFeature photoPart;
            public PhotoFacade oldPhoto;
            public Dictionary<MapFeature,PhotoFacade> oldDistrict;
            public int itemRoad=-1;
            public uint priorItems;
            public byte paintBefore,bandsBefore;
            public RailLine[] railBefore;
            public int bus=-1,rail=-1;
            public int[] stops;
            public BusLine busBefore;
            public FreightSample? priorSample;
            public int elevated,trainService;
            public bool mains;
        }
        static readonly int[] Rates={0,1,3,8};
        static readonly string[] Months={"Jan","Feb","Mar","Apr","May","Jun","Jul","Aug","Sep","Oct","Nov","Dec"};
        static readonly string[] Names={"Inspect","Roads","Homes","Shops","Industry","Parks","Power","Water","School","Clinic","Bulldoze","Offices","Parking","Curve","Waste","Police","Fire"};
        internal static string KindName(Kind kind)=>Names[kind==Kind.Parking?12:(int)kind];
        readonly List<Edit> history=new List<Edit>();
        readonly List<int> brush=new List<int>();
        readonly Color32[] surface=new Color32[Count];
        readonly Color32[] preview=new Color32[Count];
        readonly Color32[] overview=new Color32[Count];
        Camera cam;
        CitySim sim;
        CityState wallet=>sim.State;
        Tile[] tiles=>sim.Tiles;
        HarborView view;
        Transit traffic;
        Passengers passengers;
        BusNetwork buses;
        MetroNetwork metro;
        int railIndex,pointedTrain=-1,pressedTrain=-1;
        ModelCards cards;
        int busIndex,firstPoint=-1,bend=-1;
        int[] design={0,0,0,0,0,2,2,2,2,2,0,0,0,0,2,2,2};
        int[] tier=new int[Names.Length];
        // Accumulate sub-minute time in double precision. Snapshots and travel
        // routines still read and set local hours in the existing float format.
        double cityHours=7.92;
        float localTime { get=>(float)cityHours; set=>cityHours=value; }
        const string DayLengthKey="Fusion.DayLengthMinutes";
        const int DefaultDayMinutes=24;
        static readonly int[] DayLengths={4,12,DefaultDayMinutes,48};
        int dayMinutes=DefaultDayMinutes;

        void SetDayLength(int minutes){
            if(Array.IndexOf(DayLengths,minutes)<0)return;
            dayMinutes=minutes;
            fastDays=false;
            if(!diagnostic){
                PlayerPrefs.SetInt(DayLengthKey,minutes);
                PlayerPrefs.Save();
            }
        }

        bool streamDays, midnightPending, incidentPending;
        double nextMorning;
        int streamedDays;
        // Only the passive HUD uses the managed snapshot exclusively. The
        // project badge is cached before native arrays pass to the jobs.
        bool PassiveCity => !frozen && panel==Panel.None && tool==0 && !InsideView &&
            tourPlan==null && !Designing && !typing && query==null && pointed.Id<=0;

        bool CanStreamSnapshot=>streamDays&&deferUntilReady&&PassiveCity&&traffic.CanReplay&&
            !Editing&&vessel<0&&!midnightRequested&&!midnightPending&&sim.StreamHousing;

        void FinishMidnight(){
            if(!midnightPending)return;
            if(saveCapture!=null){JoinCapture();return;}
            StartDaySample(false);
            sim.FinishDay();traffic.CompleteStreetIndex();MidnightProbe.Mark("sim");
            FinishResponses(double.PositiveInfinity);
            midnightPending=false;
            if(incidentPending){
                incidentPending=false;
                passengers.Plan(FastRouteRevision);
                view.Changed(false,sim);RefreshMap(false);
                EndDaySample(true);
                return;
            }
            cityHours=nextMorning;
            PublishCityDay();
            MidnightProbe.Mark("city");streamedDays++;
            EndDaySample(true);
        }

        // Keep the existing 60 Hz integration path, including its finer road
        // and coach substeps. A display frame may consume zero or several
        // steps. Only the last step needs scene submission.
        const float TrafficStep=1f/60;
        float probeStep=TrafficStep;
        double trafficRemainder;
        bool StepCityClock(float seconds){
            if(CityRendering.PriorClock||fastDays){
                trafficRemainder=0;
                TickClock(seconds,streamDays);
                return true;
            }
            if(Pace==0)return traffic.RefreshPaused(cam,localTime,FastRouteRevision);
            trafficRemainder+=(double)seconds*60;
            int steps=(int)(trafficRemainder+1e-7);
            trafficRemainder-=steps;
            if(steps==0)return false;
            for(int i=0;i<steps;i++){
                TickClock(TrafficStep,streamDays);
                if(midnightRequested){
                    // Preserve the rest of this frame for the following day.
                    trafficRemainder+=steps-1-i;
                    break;
                }
                if(i==steps-1)break;
                if(IncidentPending()){
                    trafficRemainder+=steps-1-i;
                    return false;
                }
                if(sim.Events.Count>0)traffic.EnsureDay(FastRouteRevision);
                sim.CollectTickets(localTime*60);
                passengers.Dispatch(localTime*60,FastRouteRevision);
                ObserveTransit();
                if(!paintStudy&&!roomActive&&!cabinActive){
                    traffic.LocalTraffic=!skipLocalTraffic&&(onFoot||distance<455||StreetTime);
                    traffic.CitySecond=cityHours*3600;
                    int pinned=panel==Panel.Street?subject.Id:panel==Panel.Person?personId:0;
                    traffic.WeatherStreets(wallet.Day,FastRouteRevision,focus,true);
                    traffic.Tick(0,cam,localTime,FastRouteRevision,pinned,render:false);
                }
                sim.mobility?.Update(localTime*60,traffic.Conditions,ParisPlaying?liveParis.data:null);
                UpdateResponses();
            }
            return true;
        }

        bool IncidentPending(){
            if(sim.AdvanceFire((int)(localTime*60))){
                DrainResponses();
                var sites=wallet.civic.fronts;
                var rescue=wallet.civic.rescue;
                if(rescue.Today(wallet.Day)&&rescue.arrival==(int)(localTime*60))
                    Notify("Ladder rescue at "+Location(rescue.home)+"   ·   Gazette / Dispatch");
                else Notify((sites.Length==1?"Fire at ":"Fire spreads to ")+Location(sites[sites.Length-1].lot)+"   ·   Gazette / Dispatch");
                if(CanStreamSnapshot){
                    StartDaySample(true);
                    IndexProjects();
                    sim.QueueIncident(passengers,FastRouteRevision,PrepareMorning);
                    incidentPending=midnightPending=true;
                    EndDaySample(false);
                    if(ReplayMidnight(0))return true;
                    FinishMidnight();
                }else{
                    sim.Refresh();view.Changed(false,sim);RefreshMap(false);
                }
            }
            return false;
        }

        void TickClock(float seconds,bool allowStreaming=false){
            int speed=Pace;
            if(speed==0)return;
            // One real second per city minute at the default 24-minute day.
            // Fast days and close-up travel keep their independent time scales.
            double hoursPerSecond=PlaybackSeconds(seconds)/3600.0;
            double next=cityHours+(double)seconds*speed*hoursPerSecond;
            if(next>=24 && allowStreaming && (sim.Stats.Population>=12000||sim.Events.Count!=0) && PassiveCity){
                // Render the closing snapshot while the jobs run. Preserve the
                // exact overshoot even when an accelerated frame spans hours.
                nextMorning=next-24;
                midnightRequested=true;
                return;
            }
            cityHours=next;
            if(cityHours>=24){
                cityHours-=24;
                AdvanceCityDay();
            }
        }
        const int CurveTool=13;
        bool ChooseType=>tool>=2&&tool<=9||tool==(int)Kind.Offices||tool==12||Catalog.Response((Kind)tool);
        Tile Choice(){
            if(tool==12){
                var site=Placement();
                if(placeDepot)return new Tile{kind=Kind.Parking,level=1,design=3,decks=1,lotWidth=(byte)site.Width,lotDepth=(byte)site.Depth};
                return new Tile{kind=Kind.Parking,level=1,design=parkFloors==1?1:2,decks=(byte)parkFloors,
                    parkingFee=(byte)parkPrice,lotWidth=(byte)site.Width,lotDepth=(byte)site.Depth};
            }
            Kind k=tool==10?Kind.Empty:tool==CurveTool?Kind.Road:(Kind)tool;
            var t=new Tile{kind=k,design=design[(int)k],income=tier[(int)k],level=1,style=copiedStyle};
            if(k==Kind.Road){
                t.layout=RoadEdge;t.corridor=editLanes?draftWidth:(byte)0;
                if(editLanes){
                    t.lanes=LaneLayout.Backwards(draftLanes)?LaneLayout.Mirror(draftLanes):draftLanes;
                    t.design=LaneLayout.Design(t.lanes);
                }
            }
            if(SingleLot||RowLots){
                var box=Placement();
                if(box.Width<=Footprint.MaxSide && box.Depth<=Footprint.MaxSide){
                    t.lotWidth=(byte)box.Width;t.lotDepth=(byte)box.Depth;
                }
            }
            if(Catalog.StaffLimited(t)&&sim!=null)t.departmentCut=wallet.DepartmentCut(k);
            if(Zoned(k)||Catalog.StaffLimited(t)){
                t.rules=lotSettings[tool];
                if(t.rules.Planned){
                    int floors=Zoned(k)?t.rules.minFloors:Mathf.Clamp(Architecture.Storeys(t),t.rules.minFloors,t.rules.maxFloors);
                    // Offer both street-facing layouts as a single lot moves.
                    int id=SingleLot && hover>=0?Placement().Address:0;
                    t.wings=t.rules.Layout(floors,t.design,((id%N+id/N)&1)!=0);
                }
                else if(brushNext && SingleLot)t.wings=WingPlan.From(t);
            }
            if(activeCode.Active&&Zoned(k)&&!districtBrush)t=DistrictPlan.Apply(t,activeCode,0);
            return t;
        }
        Material finish;
        Texture2D minimap;
        string city;
        Vector3 focus,goal,clickPosition,previousMouse;
        float angle,tilt,distance,goalAngle,goalTilt,goalDistance;
        int rate=1,resume=1;
        float clock=10.5f;
        bool fastDays;
        bool StreetTime=>panel==Panel.Street&&subject.Kind!=StreetKind.Parked&&(subject.Id>0||subject.Through||subject.Kind==StreetKind.Bus)&&subjectVisible;
        bool cinematic;
        Matrix4x4 lastCinemaView;
        bool cycle,hideUI,dragged,orbit,moving,quick,quiet;
        int anchor=-1,hover=-1,selected=-1,tool,price,lastHover=-2;
        Layer layer;
        Panel panel;
        string notice,problem;
        float noticeEnd,autoTime;
        bool frozen=>QuayBlocking||onFoot&&!walkLive||leaveAction!=null||sim!=null && wallet.Insolvent || panel==Panel.City||panel==Panel.Help||panel>=Panel.New;
        int Pace=>frozen?0:onFoot?1:Rates[rate];
        bool diagnostic;
        string SaveFolder=>diagnostic?Path.Combine(Application.temporaryCachePath,"FusionMasterQA"):Application.persistentDataPath;
        string FileName(bool automatic=false)=>BranchFile(branch,automatic);
        int displayLimit;
        bool paceFrames;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("libSystem.B.dylib")]
        static extern int usleep(uint microseconds);

        // Unity's timer can add a whole refresh interval on a late frame.
        // Sleep only for unused budget. Never spin or accumulate catch-up debt.
        IEnumerator PaceDisplay(){
            var end=new WaitForEndOfFrame();
            double period=1.0/displayLimit;
            double last=Time.realtimeSinceStartupAsDouble;
            while(true){
                yield return end;
                double due=last+period,now=Time.realtimeSinceStartupAsDouble;
                if(paceFrames&&now<due)usleep((uint)((due-now)*1000000));
                now=Time.realtimeSinceStartupAsDouble;
                // Keep the schedule through a late wake-up, which otherwise
                // costs 0.6 ms a frame. Restart it after a genuinely slow one.
                last=now-due<.002?due:now;
            }
        }
#endif

        void Start()
        {
            cam=GetComponent<Camera>();
            cam.nearClipPlane=.5f;
            cam.farClipPlane=18200;
            cam.cullingMask &= ~(1<<30);
            worldMask=cam.cullingMask;
            cam.fieldOfView=37;
            QualitySettings.antiAliasing=4;
            var options=Environment.GetCommandLineArgs();
            WarmShaders(options);
            Architecture.StreetKit=Array.IndexOf(options,"-classicBuildings")<0;
            if(Array.IndexOf(options,"-localModels")<0)CityKits.Load();
            Architecture.CoastalLight=Array.IndexOf(options,"-classicLighting")<0;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            // On macOS a sync wait sometimes consumes an entire second
            // after rendering, particularly when another window has focus.
            // Pace at the display rate and keep explicit sync for comparisons.
            bool timed=Array.IndexOf(options,"-havenSync")<0;
            int hz=RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
            QualitySettings.vSyncCount=timed?0:1;
            displayLimit=timed?(hz>0?Clamp(hz,30,144):60):-1;
            Application.targetFrameRate=-1;
            paceFrames=timed&&Array.IndexOf(options,"-plantQA")<0;
            if(paceFrames)StartCoroutine(PaceDisplay());
            Debug.Log($"Display {hz} Hz, sync {QualitySettings.vSyncCount}, target {displayLimit}");
#else
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=90;
#endif
            Application.runInBackground=true;
            finish=new Material(Resources.Load<Shader>("Finish"));
            minimap=new Texture2D(N,N,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            bool denseTest=Array.IndexOf(Environment.GetCommandLineArgs(),"-havenDense")>=0;
            bool realTest=Array.IndexOf(options,"-atlasQA")>=0||Array.IndexOf(options,"-parisComparison")>=0;
            bool lotTest=Array.IndexOf(Environment.GetCommandLineArgs(),"-havenLots")>=0;
            bool wingTest=Array.IndexOf(Environment.GetCommandLineArgs(),"-havenWings")>=0;
            paceTest=Array.IndexOf(Environment.GetCommandLineArgs(),"-streetQA")>=0;
            bool greenTest=Array.IndexOf(Environment.GetCommandLineArgs(),"-plantQA")>=0;
            originalPlants=Array.IndexOf(Environment.GetCommandLineArgs(),"-originalPlants")>=0;
            diagnostic=Array.IndexOf(options,"-quayQA")>=0||greenTest||paceTest||wingTest||lotTest||realTest||denseTest||Array.IndexOf(Environment.GetCommandLineArgs(),"-havenQA")>=0;
            streamDays=(!diagnostic || denseTest) && Array.IndexOf(Environment.GetCommandLineArgs(),"-syncDays")<0;
            deferUntilReady=streamDays&&Array.IndexOf(Environment.GetCommandLineArgs(),"-singleFrameDay")<0;
            if(denseTest&&Application.isBatchMode&&Array.IndexOf(Environment.GetCommandLineArgs(),"-havenRender")>=0)
                BeginReplayCamera();
            if(!diagnostic){
                int saved=PlayerPrefs.GetInt(DayLengthKey,DefaultDayMinutes);
                if(Array.IndexOf(DayLengths,saved)>=0)dayMinutes=saved;
            }
            SceneDetail.value=diagnostic?SceneDetail.Default:PlayerPrefs.GetInt(SceneDetail.Key,SceneDetail.Default);
            InitHud();
#if !UNITY_EDITOR
            // Start before the city loads, so this ends while the player still waits.
            MethodWarmup.Start(
                typeof(Mayor),typeof(Transit),typeof(HarborView),typeof(CitySim),typeof(Passengers),
                typeof(BusNetwork),typeof(MetroNetwork),typeof(ParkingBook),typeof(ModelCards),typeof(Lot),
                typeof(Architecture),typeof(Curves),typeof(Streets),typeof(RailNetwork),typeof(ParcelBook),
                typeof(HousingMarket),typeof(HousingBook),typeof(BuildingNames),typeof(LaneConnections),typeof(ThroughTraffic),
                typeof(SignalArt),typeof(ImportedFleet),typeof(CarDoors),typeof(EventView),typeof(Watercraft));
#endif
            StartLiveSearch();
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-havenStats")>=0)StartCounting();
            LoadControls();
            InitSound();
            Application.wantsToQuit+=WantsQuit;
            if(Array.IndexOf(options,"-unionSquare")>=0){
                bool capture=Array.IndexOf(options,"-unionSquareQA")>=0;
                diagnostic|=capture;
                Begin(true);
                StartCoroutine(UnionSquareVisit(capture));
            }
            else if(Array.IndexOf(options,"-liveParis")>=0||Array.IndexOf(options,"-liveParisQA")>=0){
                liveParisQA=Array.IndexOf(options,"-liveParisQA")>=0;
                diagnostic|=liveParisQA;
                Begin(true);
                StartCoroutine(liveParisQA?LiveParisMenuTest():LaunchLiveParis());
            }
            else if(Array.IndexOf(options,"-quayQA")>=0){Begin(true);QuayWelcome();StartCoroutine(QuayFlight());}
            else if(greenTest){
                if(denseTest)Begin(false,Eastbank());else Begin(true);
                StartCoroutine(PlantFlight(denseTest));
            }
            else if(wingTest){Begin(false,Crossbay());StartCoroutine(WingFlight());}
            else if(lotTest)StartCoroutine(LotFlight());
            else if(denseTest){Begin(false,Eastbank(ScaleTarget==0?100000:ScaleTarget));StartCoroutine(DenseFlight());}
            else if(!diagnostic&&Array.IndexOf(options,"-rowanStudio")>=0){
                Begin(true);
                StartCoroutine(OpenRowanStudio());
            }
            else if(!diagnostic&&ScaleTarget!=0)Begin(false,Eastbank(ScaleTarget));
            else{Begin(true);if(paceTest)StartCoroutine(StreetPaceFlight());else if(realTest)StartCoroutine(AtlasFlight());else if(diagnostic)StartCoroutine(Capture());
                else if(!liveControl&&!Application.isBatchMode&&Array.IndexOf(options,"-classicCity")<0)QuayWelcome();}
        }
        void Begin(bool starter,Snapshot data=null,bool delta=false,int world=0,RealRegion loadedRegion=null,bool parisDistricts=false)
        {
            // Synchronous entry for boot, diagnostics and the Live viewer.
            var stages=BuildCity(starter,data,delta,world,loadedRegion,parisDistricts);
            while(stages.MoveNext()){}
        }
        IEnumerator BuildCity(bool starter,Snapshot data,bool delta,int world,RealRegion loadedRegion,bool parisDistricts=false){
            LeaveHistory();FinishMidnight();DrainResponses();FinishSave();
            EndMandate("City changed");mayorReport=false;
            trafficRemainder=0;heldSeconds=0;trackedCitizen=0;liveHistory.Clear();
            int nextWorld=data?.world??world;
            int oldWorld=Bay.World;bool oldDelta=Bay.Delta;
            var oldSource=RealRegion.Current;
            var oldMap=Bay.Generated;
            var source=nextWorld>=5?data?.source??loadedRegion??new RealRegion(nextWorld,unionSquare:data?.unionSquare==true):null;
            RealRegion.Current=source;
            Bay.Generated=data?.generated;
            Bay.World=nextWorld;
            Bay.Delta=data?.delta??delta;
            CitySim next;
            // Loaded transit services only need the saved map. Build their
            // routes before evaluating a large roster to avoid scheduling the
            // same people twice, first with no routes and then with routes.
            bool attachFirst=!starter&&source==null&&data?.ids!=null&&data.state?.Citizens?.Length>=100000&&
                data.state.Properties!=null&&data.state.Accounts!=null&&!string.IsNullOrEmpty(data.state.RoadTraffic);
            try{next=new CitySim(data?.foundQuay==true?QuayTown():data?.tiles??Bay.Generate(starter),N,data?.foundQuay==true?null:data?.state??(starter?null:CityState.Founded()),attachFirst,parisDistricts||nextWorld==5&&data?.state?.rescueLedger.active==true);}
            catch{Bay.Generated=oldMap;RealRegion.Current=oldSource;Bay.World=oldWorld;Bay.Delta=oldDelta;throw;}
            onFoot=false;leaveAction=null;bindingIndex=-1;
            EndPhoto(false);
            LeaveParisRide();sim?.mobility?.walks?.Dispose();outskirts?.Dispose();outskirts=null;
            passengers?.Dispose();passengers=null;rail?.Dispose();rail=null;cards?.Dispose();metro?.Dispose();buses?.Dispose();traffic?.Dispose();view?.Dispose();sim?.Dispose();
            destination=null;MidnightProbe.Mark("release");findingPlace=false;
            charterPage=assetPage=0;sim=next;sim.Blocked=EarthReserved;sim.LastWaste=data?.waste;sim.Cleaning.Restore(data?.streetDirt);centersDirty=true;
            earth=EarthField.For(tiles);earth.reserved=EarthReserved;waterClock=Clamp(data?.waterPhase??0,0,.16f);StopSculpting();
            groundTool=PlantChoice.Auto;paintingGround=false;groundStroke.Clear();tracingPark=outlineDrag=false;
            designGarden=false;garden=priorGarden=copiedGarden=null;gardenUndo.Clear();
            editLanes=copyLanes=singleItem=streetPalette=false;
            ResetResponse();ResetCards();
            RestoreCodes(data?.codes);
            heldServices.Clear();collectionPage=closeDetail=0;returnBlockSite=null;hoverOrder=null;paintingStage=stagePressed=false;
            dockBrush=queuedBrush=-1;zoneSlider=0;addingLots=zoneAdvanced=false;parcelDrag=null;traceReturn=receivingShop=-1;showCash=previousMonth=false;accountTab=linkBlock=returnBlock=0;pendingDepartment=Kind.Empty;resultsOpen=false;reviewingRow=paintingRow=holdNextRow=false;pinnedFacility=-1;editLine=-1;showBill=false;revenueRevision=-1;showDepartments=false;showAccounts=false;contextRevision=budgetRevision=-1;utilityMask=watchedStress=-1;insightRevision=-1;extraLayers=false;wageMap=compareBuses=false;
            wallet.Stars=Mathf.Clamp(wallet.Stars,0,5);
            celebrationEnd=0;newsRevision=story=-1;reportTab=scoreIndex=newsPage=0;
            Array.Clear(storyCount,0,storyCount.Length);
            detail=sourceLot=-1;
            StopTour();DisposeFloor();DisposeCabin();DisposeRoom();DisposeVenue();
            walking=null;roomRequested=roomActive=cabinActive=false;insideOrbit=0;
            projectRevision=-1;watchLot=-1;projectPage=0;compareLot=-1;openIssues=null;ResetProfile();
            if(starter&&data==null)wallet.Awards=7;
            city=data?.city??(source?.unionSquare==true?UnionCityName:RealRegion.Active?Regions[Bay.World-5]:Bay.World!=0?CityNames[Bay.World]:starter?"Port Azure":Bay.Delta?"Delta Reach":"New Haven");
            if(string.IsNullOrEmpty(wallet.ReviewOrigin))wallet.ReviewOrigin=Guid.NewGuid().ToString("N");
            reviewBack=compareBack=0;compareMode=false;reviewCache=null;
            streetPageLot=traceRevision=-1;
            Bay.AzureStreets=(!diagnostic||Array.IndexOf(Environment.GetCommandLineArgs(),"-originalBays")<0);
            if(diagnostic&&starter&&data==null)ModelCoverage();
            Home();
            if(data!=null){goal=data.focus;goalDistance=data.distance;goalAngle=data.angle;goalTilt=data.tilt;}
            viewerSurface=default;previewWeather=-1;seasonPreview=0;cycle=data?.followSun??false;streetSeconds=0;clock=data?.clock??10.5f;localTime=data?.localTime??7.92f;fastDays=false;
            focus=goal;distance=goalDistance;angle=goalAngle;tilt=goalTilt;
            vessel=-1;rosterRevision=-1;subject=pressed=pointed=default;following=subjectVisible=false;pressedLot=-1;streetCycle=0;
            view=null;
            PlaceCamera();
            bool detailedSurfaces=Array.IndexOf(Environment.GetCommandLineArgs(),"-originalSurfaces")<0;
            bool pilotOnly=city==DenseName && Array.IndexOf(Environment.GetCommandLineArgs(),"-pilotSurfaces")>=0;
            yield return "Loading buildings and street assets";
            LoadStyles(data?.stylePack);
            view=new HarborView(tiles,cam,!originalPlants,detailedSurfaces,pilotOnly){quality=!quick,staffReports=sim,
                localStyle=activePack==null?null:catalog[PackIndex]};
            pathMode=false;waypoints.Clear();LoadParks(data?.parks);
            studioBids.Clear();if(data?.designVotes!=null)studioBids.AddRange(data.designVotes);
            LoadPhotos(data?.photos);MidnightProbe.Mark("buildings");
            yield return "Connecting roads and transit";
            var routes=data?.lines;
            if(starter&&RealRegion.Active)routes=source.Buses();
            else if(starter&&Bay.World!=0){
                int[][] stops=WorldCities.Routes(Bay.World);
                routes=new BusLine[stops.Length];
                for(int i=0;i<stops.Length;i++)routes[i]=new BusLine{stops=stops[i]};
            }
            buses=new BusNetwork(sim,view.material,starter,routes){library=view.streetLibrary};
            bool freshDense=Bay.Generated==null&&city==DenseName&&data?.ids==null;
            metro=new MetroNetwork(sim,view.material,!RealRegion.Active&&(starter||freshDense),data?.subway);
            SetupRail(starter&&RealRegion.Active,data?.railLines);MidnightProbe.Mark("transitInit");
            if(sim.Region!=null){
                outskirts=new ParisWorld(sim);
                sim.mobility=new ParisMobility(sim);
                sim.mobility.Read(null);
            }
            regionShown=false;parisPage=-1;serviceSheet=false;railIndex=metroStation=0;workerProfile=false;housingLayer=0;
            yield return "Preparing the camera and city view";
            if(attachFirst)sim.OpenCensus();else sim.Refresh();
            view.Changed();
            if(attachFirst)view.OpenView(focus);else view.Rebuild(true);
            PlaceCamera();MidnightProbe.Mark("view");
            passengers=new Passengers(sim,buses,metro,rail){SafePlatform=SafePlatform};
            traffic=new Transit(sim,view.material,view.streetLibrary,BuildDailyRoute,passengers,new ParkingBook(sim,view.LotFacing,ParkingRoute,ParkingWalk,rail)){Routing=rail,Bypass=DiversionLane,BusLanes=buses.Traffic,Access=AccessStreet,OutingRoute=BuildOutingRoute,SchoolRoute=SchoolRoute,TaxiApproach=TaxiPickupRoute,FreightRoute=BuildFreightRoute,RemovalRoute=BuildRemovalRoute,ReservedFreightRoute=(factory,bay,path)=>RoadLeg(path,AccessStreet(factory),bay,true),CallRoute=(source,incident,path)=>RoadLeg(path,sim.Frontage(source),incident,true),EnginePath=(order,path)=>RoadLeg(path,order[0],order[^1],true,false,order)};
            traffic.dressView=view;
            RestoreRescue();
            view.streetLibrary.Preload();
            buses.Street=traffic.Street;
            cards=new ModelCards(view.material,view.streetLibrary);
            freeShape=false;corners.Clear();frontPress=frontCursor=null;
            firstPoint=bend=-1;busIndex=0;personId=personLot=-1;noticeEnd=0;
            SetupGuides();InvalidateDailyRoutes();
            traffic.LoadRain(data?.rainState,FastRouteRevision,focus);
            passengers.Dispatch(localTime*60,FastRouteRevision);MidnightProbe.Mark("dispatchLoad");
            // Prepare the shared pavement and signal index while the city
            // opens. The first ambulance walk can otherwise build it in play.
            if(sim.StreamHousing)Walking();
            RestoreStreet(data?.streetReadings);
            RestoreReview(data);
            archiveLine=-1;passengers.RestoreStops(data?.stopArchive);passengers.RestoreHours(data?.stopHours);fleetRevision=-1;stopReport=false;pickedHour=-1;
            RestoreTrials(data?.trials);RestoreLineDays(data?.transitDays);RestoreAlerts(data?.alerts,data?.mutedAlerts);RestoreMayorMemory(data?.mayor);
            panel=Panel.None;layer=Layer.Natural;demandPinned=false;dockMenu=-1;
            copiedStyle=default;
            if(data==null)branch=source?.unionSquare==true?NewUnionBranch():"";
            rate=data!=null&&pauseOnLoad?0:1;resume=1;selected=hover=anchor=-1;tool=0;brush.Clear();history.Clear();
            RefreshMap();autoTime=Time.unscaledTime+180;
            if(!starter&&data==null){panel=Panel.Help;rate=0;}
            QuayReset();RestoreSaveStatus(data);
        }
        void Home(){
            destination=null;
            if(Bay.Generated!=null){
                int at=Bay.Generated.center;
                goal=Pos(at%N,at/N);goalDistance=1070;goalAngle=-15;goalTilt=55;
                return;
            }
            if(RealRegion.Active){
                var data=RealRegion.Current;
                goal=data.focal;goalDistance=data.distance;goalAngle=data.angle;goalTilt=data.tilt;
                return;
            }
            if(Bay.Delta&&city==DenseName){
                goal=Pos(DenseScenario.Center%N,DenseScenario.Center/N)+Vector3.up*14;
                goalDistance=475;goalAngle=-25;goalTilt=39;
                return;
            }
            if(Bay.World!=0){
                int tile=WorldCities.Center(Bay.World);
                goal=Pos(tile%N,tile/N)+Vector3.up*14;
                switch(Bay.World){
                    case 1:goalDistance=455;goalAngle=-28;goalTilt=29;break;
                    case 2:goalDistance=620;goalAngle=135;goalTilt=28;break;
                    case 3:goalDistance=565;goalAngle=16;goalTilt=25;break;
                    default:goalDistance=430;goalAngle=-35;goalTilt=29;break;
                }
                return;
            }
            goal=Bay.Delta?new Vector3(106*Size,9,85*Size):new Vector3(57*Size,9,53*Size);
            goalDistance=395;goalAngle=-31;goalTilt=33;
        }
        void OnDestroy(){
            CityGrade.Release();
            meshStudy?.Dispose();
            // Join the roster reader before releasing traffic and seat buffers.
            if(saveCapture!=null)JoinCapture();
            if(midnightPending){sim.FinishDay();traffic?.CompleteStreetIndex();}
            ReleaseSeason();
            Application.wantsToQuit-=WantsQuit;
            DisposeReview();
            liveParis?.Dispose();
            EndPhoto(false);
            if(saveThumbnail)Destroy(saveThumbnail);
            StopLiveSearch();
            StopTranslation();
            EndReplayCamera();
            eventView?.Dispose();
            StopTour();DisposeFloor();DisposeCabin();DisposeRoom();DisposeVenue();
            LeaveParisRide();sim?.mobility?.walks?.Dispose();outskirts?.Dispose();outskirts=null;
            passengers?.Dispose();passengers=null;rail?.Dispose();rail=null;cards?.Dispose();metro?.Dispose();buses?.Dispose();traffic?.Dispose();view?.Dispose();sim?.Dispose();
            if(chart)Destroy(chart);
            if(terrainPreview)Destroy(terrainPreview);
            if(crimeMesh)Destroy(crimeMesh);
            Destroy(finish);Destroy(minimap);foreach(var thumb in atlas)if(thumb)Destroy(thumb);ClearObservations();DisposeHud();DisposeSound();DisposeGuides();
            FinishSave();
        }
        // The generated city (including terrain, towers and construction)
        // stays below 1 km. Require the entire near slice to clear it, even
        // at the lowest viewport corner. Finish's longest filter ends at
        // 2600 m and the adjustable depth-of-field lens needs true depth.
        bool BeyondDepthEffects(){
            if(CityRendering.PriorEastFrame||RealRegion.Active||LiveViewer||meshStudy!=null||
                SceneDetail.Lens!=0||cam.orthographic||cam.transform.position.y<3600)return false;
            for(int i=0;i<4;i++)
                if(cam.ViewportToWorldPoint(new Vector3(i&1,i>>1,2620)).y<=1024)return false;
            return true;
        }
        static readonly int farOverview=Shader.PropertyToID("_FarOverview");
        void OnPreCull(){
            var pose=cam.worldToCameraMatrix;
            bool still=pose==lastCinemaView;
            // Keep cinematic lighting through pans. The moving lens uses a
            // shorter filter, and high travel already uses compact shadows.
            SetLens(!InsideView&&(still||cinematic),!still);
            Shader.SetGlobalFloat("_Cinema",cinematic&&!quick&&!InsideView?1:0);
            lastCinemaView=pose;
            // Fire volumes also clip against the opaque scene in quick mode.
            bool outline=!hideUI&&panel!=Panel.Parking&&(selected>=0||
                tool==10&&clearing.Count==1&&brush.Count>0&&problem==null);
            bool far=!InsideView&&!quick&&!outline&&!fireVisible&&BeyondDepthEffects();
            view?.OverviewShadows(far);
            if(finish)finish.SetFloat(farOverview,far?1:0);
            cam.depthTextureMode=!InsideView&&!far&&(!quick||outline||fireVisible)?DepthTextureMode.Depth:DepthTextureMode.None;
        }
        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if(loadStage!=null||InsideView){Graphics.Blit(src,dst);return;}
            bool clear=tool==10 && clearing.Count==1 && brush.Count>0 && problem==null;
            int lot=clear?Footprint.Owner(tiles,brush[0]):selected;
            if(!hideUI&&panel!=Panel.Parking&&!Styling&&photoDraft==null&&lot>=0&&view!=null&&!view.ShowingDraft&&view.Highlight(src,dst,lot,quick?null:finish,clear))return;
            if(quick||!finish)Graphics.Blit(src,dst);
            else Graphics.Blit(src,dst,finish);
        }
        bool midnightRequested,autosaveRequested,manualRequested;
        void Update(){
            if(sim==null||loadStage!=null)return;
            if(meshStudy!=null){UpdateStudy();return;}
            if(searchJobs!=null&&!ComparingJobs&&!midnightPending)LeaveJobs(false);
            if(holdNoise&&(panel!=Panel.Layers||layer!=Layer.Value||!Input.GetMouseButton(0)||WatchOpen||hideUI)){
                holdNoise=false;if(layer==Layer.Value)RefreshMap();
            }
            if(RealRegion.Current?.unionSquare==true&&liveParis==null&&panel==Panel.None&&
               !typing&&!findingPlace&&!onFoot&&(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift))&&
               Input.GetKeyDown(KeyCode.B)&&File.Exists(StudyPath())){
                BeginMeshStudy(false);return;
            }
            if(placeRequest!=null){VisitRequestedPlace();return;}
            if(LiveViewer){UpdateLiveParis();return;}
            if(ParisPlaying&&liveParis.exit){ExitLiveParis();return;}
            if(UpdateHistory())return;
            if(tokyoProfiling)profileUpdate=System.Diagnostics.Stopwatch.GetTimestamp();
            SamplePerformance();
            cam.cullingMask=worldMask;
            float dt=paceTest?TestStep:fixedTrafficProbe?probeStep:marketCaptureStep>0?marketCaptureStep:Min(Time.unscaledDeltaTime,.1f);
            if(ReplayMidnight(dt))return;
            if(dayUnseen)MidnightProbe.Mark("beforeView");
            ShowCityDay();FinishMidnight();QuayTick();
            if(ParisPlaying){
                if(liveParis.browse){BrowseParis(liveParis);return;}
                TickLiveFeeds(liveParis);
            }
            if(sim.mobility!=null){
                UpdateParisEvents();
                if(emergency!=null&&!midnightPending&&!midnightRequested&&preparing==0)TickParisEmergency();
            }
            MidnightProbe.Mark("beforeResponses");
            UpdateResponses();MidnightProbe.Mark("responses");
            UpdateMayorDesk();
            TickWater(dt);
            if(onFoot&&walkLive)CheckPavement();
            if(!diagnostic&&preparing==0){
                if(leaveAction!=null){
                    if(Input.GetKeyDown(KeyCode.Escape))leaveAction=null;
                }else if(QuayBlocking){
                    if(quayHelp&&Input.GetKeyDown(KeyCode.Escape))quayHelp=false;
                }else if(onFoot)WalkInput(dt);
                else if(panel==Panel.GraphicsOptions){if(Input.GetKeyDown(KeyCode.Escape))FinishGraphics(false);}
                else if(panel==Panel.Preferences)PreferenceKeys();
                else if(panel==Panel.Styles)StyleKeys();
                else if(!mayorEditing&&!FinderKeys()&&!DirectoryKeys()){if(!QuayKeys()&&!SearchKeys()&&!MarketTyping)Keys();Control(dt);}
            }
            PollLiveSearch();PollTalk();
            TrackLiveCitizen();
            // Indoor playback synchronizes with the city at the doorstep.
            float beforeClock=localTime;
            bool advanceTraffic=TourJourney||StepCityClock(Min(.1f,dt+heldSeconds));
            heldSeconds=0;
            if(incidentPending||IncidentPending())return;
            MidnightProbe.Mark("incidents");JourneyCamera();
            if(sim.Events.Count>0)traffic.EnsureDay(FastRouteRevision);
            sim.CollectTickets(localTime*60);
            if(layer==Layer.Traffic && housingLayer==0 && trafficMinute!=(int)(cityHours*12) && Time.unscaledTime>=nextTrafficPaint){
                PaintTraffic();
                minimap.SetPixels32(overview);minimap.Apply(false);Preview();
            }
            if(cycle)clock=localTime;
            if(!diagnostic&&autosaveEnabled&&Time.unscaledTime>=autoTime&&!frozen&&rate!=0&&!midnightRequested){
                if(CanStreamSnapshot)autosaveRequested=true;
                else Save(true);
                autoTime=Time.unscaledTime+180;
            }
            RefreshFinish();
            int cut=-1,floor=0;
            if(panel==Panel.Parking && selected>=0 && tiles[selected].kind==Kind.Parking){
                cut=selected;floor=parkDeck;
            }else if(panel==Panel.Street && subject.Bay>0 && traffic.Parking.Lot(subject.ParkingLot)?.Public==true){
                cut=subject.ParkingLot;floor=Max(0,CeilToInt((subject.Position.y-.15f)/Deck.Pitch));
            }
            traffic.CutGarage=cut;traffic.TopDeck=floor;
            view.SliceParking(cut,floor);
            view.Rebuild();MidnightProbe.Mark("rebuild");
            float sun=Cos((clock-12.5f)*PI/12)+SeasonSun(VisualDay,Bay.World);
            float night=SmoothStep(0,1,Clamp01(.38f-sun*2.5f));
            float dusk=Clamp01(1-Abs(sun-.2f)*2.4f);
            if(saveTask!=null&&saveTask.IsCompleted)FinishSave();
            passengers.Dispatch(localTime*60,FastRouteRevision);
            ObserveTransit();MidnightProbe.Mark("dispatch");
            traffic.BeginFrame();
            if(panel!=Panel.Person||roomOwner!=personId)roomRequested=false;
            roomOwner=personId;
            PrepareDeparture(beforeClock);
            if(venueActive&&RenderVenue(dt))return;
            if(TickIndoor(dt))return;
            // A furnished room fills the screen. Continue the simulation and
            // save clock, but don't stream or draw the neighborhood behind it.
            if(roomRequested&&UpdateRoom(true,insideOrbit)){
                if(cabinActive)UpdateCabin(false);
                roomActive=true;cabinActive=false;insideOrbit=0;
                cam.cullingMask=0;
                UpdateSound();
                return;
            }
            if(roomActive)UpdateRoom(false);
            roomActive=false;
            if(roomRequested&&sim.TryCitizen(personId,out var departing)&&
               (departing.OutingTrip(localTime,out _,out int stop,out _)||
                departing.Work!=departing.Home&&departing.Trip(localTime,out _,out stop,out _))){
                roomRequested=false;
                StartFollowing(departing,stop==departing.Home);
            }
            // A tunnel coach has no exterior pass. Resample the pinned
            // rider and dispatch the timetable, but skip the city draw and
            // street crowd while underground. Fall through on the exit frame.
            if(cabinActive&&preferCabin&&following&&panel==Panel.Street&&
                subject.Network>=Passengers.M&&subject.Network<Passengers.R&&
                sim.TravelerAt(subject.Home,subject.Slot,out var rider)&&rider.Id==subject.Id&&
                traffic.AtTime(rider,localTime,FastRouteRevision,out var seatedActor)&&
                seatedActor.Kind==StreetKind.Passenger&&seatedActor.Network==subject.Network&&
                MetroProfile.Underground(seatedActor.Network,seatedActor.Position.y)){
                subject=seatedActor;subjectVisible=true;
                if(UpdateCabin(true,insideOrbit)){
                    insideOrbit=0;cam.cullingMask=0;UpdateSound();return;
                }
            }
            buses.DisplayMinute=localTime*60;
            buses.Tick(dt*Pace,cam,panel==Panel.Buses,panel==Panel.Buses?busIndex:-1,EditingRoute?-1:hover);
            int live=panel==Panel.Street&&subjectVisible&&subject.Phase>=RidePhase.Waiting&&
                subject.Phase<=RidePhase.Alighting?subject.Network:-1;
            if(!MetroProfile.Underground(live,subject.Position.y))live=-1;
            int m=live>=Passengers.M&&live<Passengers.S?live-Passengers.M:panel==Panel.Metro&&(!ParisOpen||railIndex>=MetroNetwork.Editable)?railIndex:-1;
            metro.paris?.Draw(cam,view.material,localTime,sim.Region,view.streetLibrary);
            metro.Tick(dt*Pace,cam,m>=0,m,panel==Panel.Metro&&!ParisOpen?hover:-1);
            if(live>=Passengers.S&&live<Passengers.R){
                rail.MapDistance=distance;rail.SelectedStation=-1;
                rail.Tick(dt*Pace,cam,live-Passengers.S,-1);
            }else RailTick(dt*Pace);
            traffic.Cutaway=live>=Passengers.M&&live<Passengers.R?live:
                panel==Panel.Metro&&m>=0?Passengers.M+m:
                panel==Panel.Rail&&!hideUI&&(uint)networkIndex<RailNetwork.Modes?Passengers.S+networkIndex:-1;
            int pinned=panel==Panel.Street?subject.Id:panel==Panel.Person?personId:0;
            traffic.Draft=Editing?selected:-1;
            traffic.LocalTraffic=(onFoot||distance<455&&!fastDays)||StreetTime;
            traffic.CitySecond=cityHours*3600;
            UpdateSky();traffic.FrontLightHour=clock;
            traffic.WeatherStreets(wallet.Day,FastRouteRevision,focus,Pace>0);
            long trafficStart=tokyoProfiling?System.Diagnostics.Stopwatch.GetTimestamp():0;
            if(skipLocalTraffic)traffic.LocalTraffic=false;
            MidnightProbe.Mark("preTraffic");
            traffic.AnimateServices=motion;
            if(!paintStudy)traffic.Tick(dt*Pace,cam,localTime,FastRouteRevision,pinned,advanceTraffic);
            if(!paintStudy&&traffic.Cutaway<0)traffic.rainStreets?.Draw(cam,distance);
            MidnightProbe.Mark("traffic");
            if(tokyoProfiling)trafficMs=(System.Diagnostics.Stopwatch.GetTimestamp()-trafficStart)*1000.0/System.Diagnostics.Stopwatch.Frequency;
            DrawLayerArt();
            if(ParisNetworks)DrawParisNetworks();
            if(ParisPlaying&&ParisCounters)liveParis.traffic.DrawCounters(cam,distance);
            if(sim.mobility!=null)DrawParisCrime();
            fireVisible=false;plumeCount=0;
            SeasonView();
            finish.SetFloat("_PlumeCount",plumeCount);
            if(plumeCount>0)finish.SetVectorArray("_Plumes",fireScreens);
            if(!InsideView)DrawEvents();
            if(!InsideView&&distance<=360&&sim.mobility is ParisMobility crowds&&traffic.Cutaway<0&&crowds.HasWalkers(focus)){
                crowds.walks??=new ParisWalks{events=crowds};
                var time=DateTimeOffset.FromUnixTimeMilliseconds((long)(cityHours*3600000));
                crowds.walks.Draw(cam,view.streetLibrary,view.material,focus,distance,time,tiles,traffic.Rain,cover:nearbyRoofs);
            }
            CollectParking(localTime*60);
            if(panel==Panel.Street&&subject.Kind==StreetKind.Parked&&subject.Bay>0)
                subjectVisible=ParkedVisit(subject)!=null;
            if(panel==Panel.Street&&subject.Kind!=StreetKind.Parked){
                var previous=subject.Kind;var oldPhase=subject.Phase;var parking=subject.Parking;
                subjectVisible=traffic.Street.Locate(ref subject)||traffic.Track(ref subject);
                if(subjectVisible&&following&&(subject.Kind!=previous||oldPhase!=subject.Phase||parking!=subject.Parking))FollowStreet();
                if(!subjectVisible&&subject.Through)following=false;
                if(!subjectVisible&&following&&subject.Id>=CitySim.GuestBase){
                    following=false;
                    if(sim.Traveler(subject.Id,out var guest)&&localTime*60>=guest.match.arrive&&localTime*60<guest.match.leave)
                        OpenEvent(guest.match.lot);
                }
                if(!subjectVisible&&following&&subject.Id>0&&sim.TryCitizen(subject.Id,out var person)){
                    following=false;
                    Open(Panel.Person);GoToLot(person.Destination(localTime),149);
                    roomOwner=person.Id;
                    int lot=person.Destination(localTime);
                    if(!person.OutingTrip(localTime,out _,out _,out _)&&!person.Trip(localTime,out _,out _,out _)&&
                       !LeisureVisit(person)&&
                       BeginTour(person,lot,lot==person.Home,IndoorVisit.Arrival)){
                        if(TickIndoor(0))return;
                    }
                    roomRequested=CanViewRoom(person,localTime);
                    if(person.CurrentOuting(localTime).Valid)lifeProfile=person.Id;
                    Notify(person.Name+"   ·   "+person.Activity(localTime));
                }
            }
            if(!InsideView)RenderGuides();
            Shader.SetGlobalFloat("_TransitPlan",m>=0||traffic.Cutaway>=0?1:0);
            bool seated=preferCabin&&following&&panel==Panel.Street&&subject.Kind==StreetKind.Passenger;
            FollowVisibility();
            if(outskirts!=null&&!RegionActive){
                outskirts.Stream(cam,focus,distance,view.material);
                outskirts.Traffic(cam,view.material,view.streetLibrary,focus,ParisTime,rideService,walkModel,walkingAt,walkingDir,metro.paris,driving,atDoor,traffic.IndoorModels,
                    followRun>=0||followPerson>=0&&walkModel<0&&rideVehicle<0&&!atDoor);
            }
            StreetRooms(seated||paintStudy||traffic.Cutaway>=0);
            nearbyRoofs.Publish();
            view.Render(distance,night,dusk,dt*Pace,clock,seated,paintStudy?null:traffic);
            cabinActive=UpdateCabin(seated,insideOrbit);
            // The cabin lens has already drawn the view through the windows.
            if(cabinActive)cam.cullingMask=0;
            insideOrbit=0;
            UpdateSound();
        }

        void LateUpdate(){
            // Finish parking and all other mutations before the roster copy.
            if(manualRequested&&!midnightPending){
                manualRequested=autosaveRequested=false;
                Save(false,true);
            }else if(autosaveRequested){autosaveRequested=false;Save(true,true);}
            // A fire can have its own roster update in flight when a
            // fast clock requests the next day. Preserve that request.
            if(midnightRequested&&!midnightPending)StartMidnight();
            if(replayTarget){
                bool trace=MidnightProbe.Daylight&&!midnightPending;
                if(trace)MidnightProbe.Mark("late");
                cam.Render();
                if(trace)MidnightProbe.Mark("render");
            }
        }

        void PrepareMorning(){
            traffic.PrepareVisits(pendingCalls);
            dispatchCity=sim;dispatchRevision=sim.Revision+1;
        }

        void StartMidnight(){
            DrainResponses();
            midnightRequested=false;ShowCityDay();
            if(!PassiveCity){
                cityHours=nextMorning;
                AdvanceCityDay();
                return;
            }
            RecordJobShifts();
            StartDaySample(true);
            IndexProjects();
            CollectParking(1440);wallet.parkingThrough=0;
            MidnightProbe.Mark("prep");sim.QueueDay(passengers,FastRouteRevision,PrepareMorning);MidnightProbe.Mark("queue");
            midnightPending=true;
            EndDaySample(false);
        }

        void AdvanceCityDay(){
            DrainResponses();
            RecordJobShifts();
            StartDaySample(true);
            CollectParking(1440);wallet.parkingThrough=0;
            sim.Step();
            PublishCityDay();ShowCityDay();
            EndDaySample(true);
        }
        // A streamed midnight repaints the city one frame after its accounts
        // arrive, so the two never share a frame.
        bool dayUnseen;
        void ShowCityDay(){
            if(!dayUnseen)return;
            dayUnseen=false;
            view.Changed(false,sim);MidnightProbe.Mark("dailyView");
            RefreshMap(false);MidnightProbe.Mark("dailyMap");
        }

        void PublishCityDay(){
            CloseTrials();UpdateDecisions();RecordStreetClose();AgeStudios();
            PrepareParks(true);
            MidnightProbe.Mark("parks");passengers.Plan(FastRouteRevision);MidnightProbe.Mark("seats");
            dayUnseen=true;
            CheckResponse();
            if(journal.Count>0)foreach(var c in journal)MeasureCase(c);
            CheckUtilityLimits();CheckRecovery();
            if(wallet.Day%30==0 && sim.Stats.PopulationChange!=0)
                Notify("Monthly census   "+Signed(sim.Stats.PopulationChange)+" residents");
            if(wallet.Insolvent){SetSpeed(0);PickTool(0);return;}
            PlanNotice();CheckDeferred();
            CheckAwards();
            if(wallet.civic.terms>0&&wallet.civic.due==wallet.Day+360)
                Notify(CivicLife.Party(wallet.civic.party)+" wins the election   ·   Gazette");
            CharterNotice();ProtestNotice();
            if(sim.EmergencyLoan>0)Notify("Emergency loan   +"+Money(sim.EmergencyLoan)+"   ·   Open Budget to review");
        }
        bool cabinActive,roomActive,roomRequested,preferCabin=true;
        static readonly int followPoint=Shader.PropertyToID("_FollowPoint"),followRay=Shader.PropertyToID("_FollowRay");
        void FollowVisibility(){
            const string keyword="HAVEN_FOLLOW";
            var m=view.material;
            bool on=StreetTime&&following&&(subject.Kind==StreetKind.Walker||subject.Kind==StreetKind.Driver);
            if(!on){
                if(m.IsKeywordEnabled(keyword))m.DisableKeyword(keyword);
                view.FollowPlanting(false);
                return;
            }
            if(!m.IsKeywordEnabled(keyword))m.EnableKeyword(keyword);
            Vector3 p=subject.Center,d=p-cam.transform.position;
            float inv=1/Max(.1f,d.magnitude);
            m.SetVector(followRay,new Vector4(d.x*inv,d.y*inv,d.z*inv,inv));
            m.SetVector(followPoint,new Vector4(p.x,p.y,p.z,subject.Person?1.16f:subject.Model>=6?4.4f:3.18f));
            view.FollowPlanting(true);
        }

        bool InsideView=>venueActive||cabinActive||roomActive||floorActive;
        int roomOwner,worldMask;
        float insideOrbit;
        void Keys(){
            if(returnBlockSite!=null&&Input.GetKeyDown(KeyCode.Escape)){returnBlockSite(null,default);return;}
            if(parcelTool!=ParcelTool.None){
                if(!LayoutTools||Input.GetKeyDown(KeyCode.Escape)||Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)){
                    ClearParcelTool();return;
                }
            }
            if(zoneSlider!=0){
                if(Input.GetKeyDown(KeyCode.Escape))FinishZoneSlider(true);
                return;
            }
            if(addingLots&&Input.GetKeyDown(KeyCode.Escape)){ResumeBatch();return;}
            if(DrawingZone&&corners.Count>=4&&(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter))){FinishOutline();return;}
            if(reviewingRow&&!paintingStage&&ZoneCompact&&(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter))&&parcelDrag==null){BuyBatch();return;}
            if(parcelDrag!=null){
                if(Input.GetKeyDown(KeyCode.Escape))EndParcelDrag(true);
                return;
            }
            if(showCodes){if(Input.GetKeyDown(KeyCode.Escape))showCodes=false;return;}
            if(panel==Panel.Branches){if(Input.GetKeyDown(KeyCode.Escape)){if(compareMode&&compareSite>=0)compareSite=-1;else if(compareMode)compareMode=false;else Open(Panel.City);}return;}
            if(panel==Panel.Garden){GardenKeys();return;}
            if(panel==Panel.Generate){
                if(Input.GetKeyDown(KeyCode.Escape))Open(Panel.New);
                return;
            }
            if(RidingParis&&Input.GetKeyDown(KeyCode.Escape)){if(ParisIndoor)StopTour();else LeaveParisRide();return;}
            if(RegionActive){
                if(Input.GetKeyDown(KeyCode.Escape)||Pressed(KeyCode.U))regionShown=false;
                if(Pressed(KeyCode.Space))SetSpeed(rate>0?0:resume);
                if(Input.GetKeyDown(KeyCode.F5))RequestCitySave();
                return;
            }
            if(Input.GetKeyDown(KeyCode.O)&&!frozen)OpenPlan();
            if(Input.GetKeyDown(KeyCode.I)){
                if(panel==Panel.Events){ToggleVenue();return;}
                if(tourPlan!=null){EndPreview(tourHasPerson);return;}
                if(panel==Panel.Street&&subjectVisible&&subject.Kind==StreetKind.Passenger){
                    if(!following)FollowStreet();
                    preferCabin=!cabinActive;
                }else if(panel==Panel.Person&&sim.TryCitizen(personId,out var c)&&CanViewRoom(c,localTime))
                    roomRequested=!roomActive;
            }
            if(Input.GetKeyDown(KeyCode.F2)&&!frozen){
                if(!hideUI&&(InsideView||panel==Panel.Street||panel==Panel.Person))hideUI=true;
                else if(!hideUI){PickTool(0);layer=Layer.Natural;RefreshMap();hideUI=true;}
                else hideUI=false;
            }
            if(Input.GetKeyDown(KeyCode.Escape)){
                if(ComparingJobs){LeaveJobs(true);return;}
                if(pathMode){PickTool(5);return;}
                if(dockMenu>=0){dockMenu=-1;return;}
                if(demandPinned && (compactHud||panel==Panel.None)){demandPinned=false;return;}
                if(Designing && dragPart!=Grip.None){EndGrip(true);return;}
                if(hideUI)hideUI=false;
                else if(EmergencyVisible||LocalVisible)CloseEmergency();
                else if(tourPlan!=null)EndPreview();
                else if(TalkOpen)CloseTalk();
                else if(lifeProfile!=0)lifeProfile=0;
                else if(cabinActive)preferCabin=false;
                else if(venueActive)LeaveVenue();
                else if(roomActive)roomRequested=false;
                else if(anchor>=0||firstPoint>=0||corners.Count>0)Cancel();
                else if(panel==Panel.Neighbourhood&&deskTab==1&&careView!=0)careView=0;
                else if(RetraceStreet()||CloseDesk())return;
                else if(remedyLot>=0)ReturnToIssue();
                else if(Placing)FinishPlan(false);
                else if(Editing)DiscardRenovation();
                else if(panel==Panel.Projects&&watchLot>=0)BackToProjects();
                else if(panel==Panel.Parking){if(tiles[selected].kind==Kind.Parking)Close();else InspectLot(selected);}
                else if(detail>=0)BackToLot();
                else if(panel==Panel.Inspect&&profile!=ProfilePage.Facts){ResetProfile();view.ClearDraft();}
                else if(panel==Panel.Layers)DismissLayers(true);
                else if(panel!=Panel.None)Close();
                else if(tool!=0)PickTool(0);
                else if(layer!=Layer.Natural){layer=Layer.Natural;RefreshMap();}
                else {citySettings=false;panel=Panel.City;}
            }
            if(frozen)return;
            bool mod=Input.GetKey(KeyCode.LeftCommand)||Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightCommand);
            if(!mod&&Input.GetKeyDown(KeyCode.Z)&&Zoned((Kind)tool)&&panel==Panel.None&&!districtBrush&&!reviewingRow){
                view.zoneBuildings=!view.zoneBuildings;
                Preview();
            }
            if(mod && Input.GetKeyDown(KeyCode.Z)){
                if(HasBatch&&!Designing){if(ZoneCompact)UndoBatch();else undoStreet?.Invoke();return;}
                if(tracingPark&&outlinePoints.Count>0){outlinePoints.RemoveAt(outlinePoints.Count-1);outlineIssue=null;}
                else if(FreeLot&&corners.Count>0)UndoCorner();else if(Designing)RecallDesign(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift));else UndoEdit();
            }
            if(Input.GetKeyDown(KeyCode.F5)||mod&&Input.GetKeyDown(KeyCode.S)){
                RequestCitySave();
                return;
            }
            if(Input.GetKeyDown(KeyCode.F9)){Open(Panel.Load);return;}
            if(!mod&&Pressed(KeyCode.Space))SetSpeed(rate>0?0:resume);
            if(!mod&&Pressed(KeyCode.Tab))Open(Panel.Layers);
            bool shifted=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);
            if(!mod&&Pressed(KeyCode.G)){if(shifted)Gazette(0);else Open(Panel.Goals);}
            if(!mod&&Pressed(KeyCode.T)){
                if(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift)){
                    bool show=layer!=Layer.Traffic;
                    PickTool(0);layer=show?Layer.Traffic:Layer.Natural;RefreshMap();
                }else Open(Panel.Budget);
            }
            if(!mod&&Pressed(KeyCode.C))Open(Panel.Census);
            if((!mod&&Pressed(KeyCode.H))||Input.GetKeyDown(KeyCode.Home))Home();
            if(!mod&&RealRegion.Active&&Input.GetKeyDown(KeyCode.X)){
                ToggleStreetNames();Notify(showStreetNames?"Street names on":"Street names off");
            }
            if(!mod&&Pressed(KeyCode.N)){if(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift))NextSky();else LightMode();}
            if(!mod&&Pressed(KeyCode.B))PickTool(10);
            if(!mod&&Pressed(KeyCode.R))PickTool(CurveTool);
            if(!mod&&Pressed(KeyCode.Y))OpenRail();
            if(!mod&&Pressed(KeyCode.V))Open(Panel.Buses);
            if(!mod&&Pressed(KeyCode.U)){
                if(shifted){
                    if(ParisPlaying&&!utilitySection){ParisConduits();return;}
                    utilitySection=!utilitySection;
                    if(panel!=Panel.Metro)Open(Panel.Metro);
                    Notify(utilitySection?"Utility section   ·   Water blue / Power amber":"Metro only");
                }else Open(Panel.Metro);
            }
            if(!mod&&Pressed(KeyCode.F))Open(Panel.Housing);
            if(!mod&&Pressed(KeyCode.P))Open(Panel.People);
            if(!mod&&Pressed(KeyCode.J))OpenProjects();
            if(!mod&&Pressed(KeyCode.M))Region();
            if(!mod&&Pressed(KeyCode.L)){
                if(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift))WatchJunction();
                else StreetTour();
            }
            if(!mod&&Pressed(KeyCode.K))FollowVessel();
            if(Input.GetKeyDown(KeyCode.F1))Open(Panel.Help);
            for(int i=0;i<=9;i++)if(!mod&&Pressed(KeyCode.Alpha0+i))
                PickTool(i==3 && (Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift))?(int)Kind.Offices:i);
        }
        void SetSpeed(int s){rate=s;if(s>0)resume=s;}
        bool draggingSun;
        void SetSun(float hour){cycle=false;clock=Clamp(hour,0,23.99f);}
        void SunControl(float x,float y){
            x=Min(x,W-307);
            Card(R(x,y,290,148));
            Txt(R(x+16,y+10,258,28),"Sunlight   ·   "+ClockText((int)(clock*60)),17,White,true);
            var r=R(x+19,y+39,250,30);
            if(Action(r,"Change daylight without changing city time"))draggingSun=true;
            if(draggingSun){
                if(Input.GetMouseButton(0)||Event.current.type==EventType.Used)SetSun(24*(mouseUI.x-r.x)/r.width);
                else draggingSun=false;
            }
            Fill(R(r.x,y+51,250,6),Line,3);
            Fill(R(r.x,y+51,250*clock/24,6),Gold,3);
            Fill(R(r.x+250*clock/24-7,y+47,14,14),White,7);
            Txt(R(x+17,y+66,258,22),"Midnight            Noon             Midnight",12,Muted);
            if(Button(R(x+17,y+96,129,35),cycle?"City time":"Follow clock",cycle)){cycle=true;clock=localTime;}
            if(Button(R(x+152,y+96,121,35),SeasonNames[seasonPreview],seasonPreview!=0))
                seasonPreview=(seasonPreview+1)%SeasonNames.Length;
            if(R(x+152,y+96,121,35).Contains(mouseUI))tip="Preview a season · Calendar follows the city date";
        }
        void LightMode(){cycle=false;clock=clock>=8&&clock<16?17.5f:clock>=16&&clock<19?22:10.5f;}
        void Open(Panel p){
            if(ParisPlaying&&p is Panel.New or Panel.Load or Panel.Restore or Panel.Legacy or Panel.Workshop or Panel.ImportStreets or Panel.ImportAtlas or Panel.Generate or Panel.Branches){
                Open(Panel.City);citySettings=false;
                Notify("Return to your city before switching maps or saves");return;
            }
            showCash=previousMonth=false;
            if(p==Panel.City)citySettings=false;
            showCodes=false;
            editLine=-1;showBill=false;showDepartments=false;showAccounts=false;
            if(sculpt||tracingPark){StopSculpting();tracingPark=outlineDrag=false;tool=0;}
            LeaveParisRide();
            if(p!=Panel.Study)LeaveResponse();
            if(p==Panel.Restore||p==Panel.Load){FinishSave();ReadCard(FileName(p==Panel.Restore));}
            regionShown=false;
            if(p==Panel.Goals||p==Panel.Census){
                int targetTab=p==Panel.Census?2:0;
                if(panel==p&&reportTab!=targetTab)panel=Panel.None;
                reportTab=targetTab;
                tool=0;
            }
            if(p==Panel.Layers){
                if(panel==Panel.Layers){DismissLayers();return;}
                RememberMapOrigin();
            }
            dockMenu=-1;demandPinned=false;railExpanded=false;
            lifeProfile=0;
            ExitDetail();
            explainMood=false;
            if(p==Panel.Family)householdDetails=false;
            EndHousingLayer();
            if(p==Panel.Layers)tool=0;
            hideUI=false;Cancel();panel=panel==p?Panel.None:p;selected=-1;
            if(panel==Panel.Buses){busSettings=false;timetableLine=-1;}
            if(panel==Panel.Rail&&metro?.paris!=null)railExpanded=true;
            if(panel==Panel.Metro&&metro?.paris!=null){railExpanded=true;ParisChoose(0);}
            if(p==Panel.LineLab||p==Panel.Neighbourhood||p==Panel.Budget||p==Panel.Events||p==Panel.Overview||p==Panel.Rail||p==Panel.Street||p==Panel.Metro||p==Panel.Housing||p==Panel.Family||p==Panel.Property||p==Panel.Buses||p==Panel.Person||p==Panel.People||p==Panel.Projects){tool=0;layer=Layer.Natural;RefreshMap();}
            else Preview();
        }
        void Region(){
            goal=Pos(N/2,N/2);goalDistance=13100;goalAngle=0;goalTilt=83;
        }
        void Close(){
            if(WatchOpen){watchMap=false;layer=Layer.Natural;RefreshMap();}
            editLine=-1;LeaveParisRide();LeaveResponse();regionShown=false;dockMenu=-1;demandPinned=false;lifeProfile=0;ExitDetail();EndHousingLayer();panel=Panel.None;selected=-1;Cancel();}
        void PickTool(int kind){
            QuayCancel();
            if(returnBlockSite!=null&&!switchingBlockSite){returnBlockSite(null,default);return;}
            ClearParcelTool();
            StreetTool(kind);
            dockBrush=queuedBrush=-1;zoneSlider=0;addingLots=zoneAdvanced=false;parcelDrag=null;reviewingRow=false;rowPalette=null;rowForms=null;savedGround=null;
            pinnedFacility=-1;
            showCodes=false;activeName=null;activeCode=default;
            districtBrush=false;
            StopSculpting();pathMode=false;waypoints.Clear();
            groundTool=PlantChoice.Auto;paintingGround=false;groundStroke.Clear();tracingPark=outlineDrag=false;
            placeDepot=false;
            singleItem=copyLanes=straightOnly=false;
            if(kind!=1&&kind!=CurveTool){editLanes=false;streetPalette=false;}
            freeShape=false;
            for(int i=1;i<=3;i++)if(Array.IndexOf(BarGroups[i],kind)>=0)lastTool[i]=kind;
            copiedStyle=default;copiedPaint=default;brushNext=false;resurface=false;hideUI=false;tool=kind;Close();Preview();}
        void Cancel(){streetDrag.Clear();corners.Clear();frontCursor=frontPress=null;anchor=firstPoint=bend=-1;moving=false;orbit=false;hover=-1;lastHover=-2;brush.Clear();Preview();}
        void Notify(string s){LogLiveEvent(s);notice=s;noticeEnd=Time.unscaledTime+3.1f;}
        int vessel=-1;
        Vector3 vesselTarget;
        void FollowVessel(){
            if(traffic.VesselCount==0){Notify("No navigable waterways");return;}
            PickTool(0);layer=Layer.Natural;RefreshMap();
            vessel=(vessel+1)%traffic.VesselCount;
            traffic.LocateVessel(vessel,out vesselTarget);
            goal=vesselTarget;goalDistance=47;goalTilt=24;goalAngle=-24;
            Notify("Harbor tour    "+(vessel+1)+" / "+traffic.VesselCount+"    ·    "+Shortcut("K")+" for next boat    ·    Pan to leave");
        }

        // Raise the camera smoothly as it approaches a roof. Keep the point
        // under inspection centered and leave the stored orbit angle intact.
        float RoofClearance(Vector3 eye){
            if(view==null||eye.y>170)return eye.y;
            int a=RoundToInt(eye.x/16),b=RoundToInt(eye.z/16);
            float margin=Lerp(9.25f,14.5f,InverseLerp(14,54,distance));
            float floor=eye.y;
            for(int z=b-1;z<=b+1;z++)for(int x=a-1;x<=a+1;x++){
                if(!Inside(x,z))continue;
                float edge=Max(Abs(eye.x-x*16),Abs(eye.z-z*16));
                if(edge>=margin)continue;
                // A site's tile height includes its tallest wing. Let the
                // camera get close over the open courtyard and parking aisles.
                if(StreetTime && following && subject.Bay>0){
                    int owner=Footprint.Owner(tiles,Index(x,z));
                    if((owner==subject.ParkingLot || owner==subject.VisitLot) &&
                       traffic.Parking.Lot(owner) is ParkingLot lot && lot.ClearAbove(eye))continue;
                }
                int tile=Index(x,z);
                float roof=view.heights[tile]+3.5f;
                // Street-height cameras can pass below the bridge. Above the
                // beams, clear both the moving stock and the station canopy.
                if(eye.y>=MetroProfile.Deck-2 && eye.y<17 && (metro.Overhead(tile)||rail.Overhead(tile)))
                    roof=Max(roof,MetroProfile.Deck+6);
                if(roof<=floor)continue;
                float lift=SmoothStep(1,0,InverseLerp(7.85f,margin,edge));
                floor=Max(floor,Lerp(eye.y,roof,lift));
            }
            return floor;
        }
        void PlaceCamera()
        {
            Quaternion rot=Quaternion.Euler(tilt,angle,0);
            Vector3 eye=focus-rot*Vector3.forward*distance;
            float x=eye.x/16,z=eye.z/16;
            CityGrade.Bind(focus);
            if(liveParis==null&&RealRegion.Active)RealRegion.Current.ApproachRelief(focus,distance);
            float eyeRise=CityGrade.Rise(eye);
            float minimum=RidingParis?Max(2,eye.y):outskirts!=null&&ParisWorld.Outside(eye)?Max(2,eye.y):
                Max(RoofClearance(eye-Vector3.up*eyeRise)+eyeRise,Bay.Height(x,z,Bay.Shore(x,z))+eyeRise+(earth?.Offset(x,z)??0)+Lerp(2.05f,9,InverseLerp(12,38,distance)));

            int eyeTile=MappedStreets.TileAt(eye);
            bool platformView=distance<8&&focus.y>MetroProfile.Deck&&eye.y<MetroProfile.Deck+3.64f&&
                (metro.Overhead(eyeTile)||rail.Overhead(eyeTile))&&
                eye.y>MetroProfile.Deck+1;
            if(platformView || StreetTime&&MetroProfile.Underground(subject.Network,subject.Position.y)&&
                subject.Phase>=RidePhase.Waiting&&subject.Phase<=RidePhase.Alighting)minimum=eye.y;
            if(hillStreetCamera){SetWalkEye();return;}
            if(minimum>eye.y+.0001f){
                eye.y=minimum;
                rot=Quaternion.LookRotation(focus-eye,Vector3.up);
            }

            cam.transform.SetPositionAndRotation(eye,rot);
            cam.nearClipPlane=Clamp(distance*.0055f,.17f,4f);
        }
        Vector3 Ground(Vector3 mouse)
        {
            Ray r=cam.ScreenPointToRay(mouse);
            return CityGrade.Ground(r);
        }
        int Under(Vector3 mouse,bool inspect)
        {
            Vector3 p=Ground(mouse);
            if(inspect){
                Vector3 dir=(cam.transform.position-p).normalized;
                for(float h=RealRegion.Active?840:116;h>=1;h-=h>120?3f:1.15f){
                    Vector3 point=p+dir*(h/Max(.01f,dir.y));
                    int a=RoundToInt(point.x/16),b=RoundToInt(point.z/16);
                    if(!Inside(a,b))continue;
                    int i=Index(a,b);
                    if(RealRegion.Active){int j=RealRegion.Current.Owner(i,tiles);if(view.heights[j]>=h)return Footprint.Owner(tiles,j);}
                    if(view.heights[i]>=h && Abs(point.x-16*a)<7.95f && Abs(point.z-16*b)<7.95f)return Footprint.Owner(tiles,i);
                }
            }
            int x=RoundToInt(p.x/16),z=RoundToInt(p.z/16);
            if(!Inside(x,z))return -1;
            int lot=Index(x,z);
            return inspect?Footprint.Owner(tiles,RealRegion.Active?RealRegion.Current.Owner(lot,tiles):lot):lot;
        }
        void Control(float dt,bool cameraOnly=false)
        {
            Vector3 mouse=Input.mousePosition;
            Vector3 delta=mouse-previousMouse;
            previousMouse=mouse;
            if(RegionActive){RegionControl(mouse,delta,dt);return;}
            if(InsideView){
                if(venueActive)venueZoom=Clamp(venueZoom+Input.mouseScrollDelta.y*2,-15,24);
                if(floorActive)floorZoom+=Input.mouseScrollDelta.y;
                insideOrbit=dt*47*((Input.GetKey(KeyCode.E)?1:0)-(Input.GetKey(KeyCode.Q)?1:0));
                if(Input.GetMouseButton(1))insideOrbit+=delta.x*.26f;
                hover=anchor=-1;moving=orbit=false;pointed=default;
                UpdateStreetCamera(dt);
                focus=goal;angle=goalAngle;tilt=goalTilt;distance=goalDistance;PlaceCamera();
                return;
            }
            DragAddress(mouse);DragServiceDesk(mouse);
            bool ui=dragCard>=0||movingDesk||!hideUI&&OverHud(mouse);
            if(panel==Panel.Garden){ControlGarden(mouse);return;}
            if(frozen){orbit=moving=false;return;}
            if((dockMenu>=0||CityBarVisible&&demandPinned)&&!ui&&(Input.GetMouseButtonDown(0)||Input.GetMouseButtonDown(1))){dockMenu=-1;demandPinned=false;ui=true;}
            if(zoneSlider!=0)return;
            if(parcelTool!=ParcelTool.None&&Input.GetMouseButtonDown(1)){ClearParcelTool();return;}
            if(addingLots&&Input.GetMouseButtonDown(1)&&corners.Count==0){ResumeBatch();return;}
            if(parcelDrag!=null){
                if(Input.GetMouseButtonDown(1))EndParcelDrag(true);
                return;
            }
            if(Designing && ControlDesigner(mouse,ui))return;
            if(Input.GetMouseButtonDown(1)&&!ui){
                if(anchor>=0)Cancel();else {orbit=true;clickPosition=mouse;dragged=false;}
            }
            if(Input.GetMouseButtonUp(1)&&orbit){
                orbit=false;
                if(!dragged&&tracingPark){
                    if(outlinePoints.Count>0)outlinePoints.RemoveAt(outlinePoints.Count-1);
                    outlineIssue=null;return;
                }
                if(!dragged&&pathMode){PopPoint();return;}
                if(!dragged&&sculpt)return;
                if(!dragged && FreeLot && corners.Count>0){UndoCorner();return;}
                if(!dragged&&firstPoint>=0){Cancel();return;}
                if(!dragged&&ComparingJobs){LeaveJobs(true);return;}
                if(!dragged&&!Designing&&RetraceStreet())return;
                if(!dragged && !Designing){PickTool(0);layer=Layer.Natural;RefreshMap();}
            }
            if(Input.GetMouseButtonDown(2)&&!ui)moving=true;
            if(Input.GetMouseButtonUp(2))moving=false;
            // Limit the single step after a stall without discarding scroll
            // or drag input. Follow and simulation clocks use the original dt.
            float step=Min(dt,.05f);
            if(!ui && !orbit){
                float scroll=Input.mouseScrollDelta.y;
                if(Abs(scroll)>.001f){
                    float old=goalDistance;
                    goalDistance=Clamp(goalDistance*Exp(-Clamp(scroll,-4,4)*.105f),5.6f,14000);
                    if(goalDistance<old){
                        var normal=NavigationNormal(cam.transform.forward);
                        var offset=NavigationOffset(cam.ScreenPointToRay(mouse),focus,normal);
                        // Increment the pending target by the actual zoom
                        // change, including during a burst of trackpad events.
                        goal+=offset*ZoomFraction(old,goalDistance,distance);
                    }
                }
            }
            if(orbit||anchor>=0)dragged|=(mouse-clickPosition).sqrMagnitude>20;
            if(orbit&&dragged)DragView(delta,ref angle,ref goalAngle,ref tilt,ref goalTilt);
            if(outerDrag)dragged|=(mouse-outerPress).sqrMagnitude>20;
            if((moving || outerDrag&&dragged || tool==0&&!Editing&&!EditingRoute&&anchor>=0&&dragged)&&delta.sqrMagnitude>0){
                if(RidingParis)LeaveParisRide();
                var normal=NavigationNormal(cam.transform.forward);
                Vector3 d=NavigationOffset(cam.ScreenPointToRay(mouse-delta),focus,normal)
                         -NavigationOffset(cam.ScreenPointToRay(mouse),focus,normal);
                goal+=d;focus+=d;
            }
            int Axis(KeyCode p,KeyCode n)=>(Input.GetKey(p)?1:0)-(Input.GetKey(n)?1:0);
            ParisBounds();
            Vector3 beforeKeys=goal;
            float beforeTurn=goalAngle;
            if(!typing&&!FieldTyping&&!Input.GetKey(KeyCode.LeftCommand)&&!Input.GetKey(KeyCode.LeftControl)){
                Vector3 move=new Vector3(Axis(KeyCode.D,KeyCode.A)+Axis(KeyCode.RightArrow,KeyCode.LeftArrow),0,Axis(KeyCode.W,KeyCode.S)+Axis(KeyCode.UpArrow,KeyCode.DownArrow));
                if(move.sqrMagnitude>0){
                    if(RidingParis)LeaveParisRide();
                    goal+=Quaternion.Euler(0,angle,0)*move.normalized*(distance*step*(Input.GetKey(KeyCode.LeftShift)?1.23f:.62f));
                    ParisBounds();
                }
                goalAngle+=Axis(KeyCode.E,KeyCode.Q)*step*70;
            }
            var keyPan=goal-beforeKeys;
            float keyTurn=goalAngle-beforeTurn;
            if(vessel>=0){
                if(goal!=vesselTarget||!traffic.LocateVessel(vessel,out vesselTarget))vessel=-1;
                else goal=vesselTarget;
            }
            UpdateStreetCamera(dt);
            float a=CameraResponse(following||vessel>=0?dt:step,out float correction);
            focus=Vector3.Lerp(focus,goal,a)-keyPan*correction;
            angle=Lerp(angle,goalAngle,a)-keyTurn*correction;
            tilt=Lerp(tilt,goalTilt,a);distance=Lerp(distance,goalDistance,a);
            PlaceCamera();
            if(cameraOnly||ParisPointer(mouse,ui))return;
            if(quayKit>=0&&QuaySimple){
                if(!ui&&!moving&&!orbit&&Input.GetMouseButtonDown(0)){
                    int at=Under(mouse,false);
                    if(at>=0)QuaySnap(at,4,false);
                }
                return;
            }
            if(reviewingRow)return;
            if(Styling&&finishBrush!=null){FinishPointer(mouse,ui);return;}
            if(Designing||showCodes){hover=anchor=-1;return;}
            // Plain inspect resolves a precise surface on mouse-down via
            // PickStreet. No hover overlay consumes the approximate roof scan.
            if(pathMode&&tool==5){PathInput(mouse,ui||moving||orbit);return;}
            if(sculpt){EarthInput(mouse,ui||moving||orbit);return;}
            if(tracingPark){OutlinePointer(mouse,ui||moving||orbit);return;}
            if(GroundBrush){GroundInput(mouse,ui||moving||orbit);return;}
            if(ui||moving||orbit||CanInspect&&layer==Layer.Natural)hover=-1;
            else if(panel==Panel.Layers&&layer!=Layer.Natural)hover=LayerLot(mouse);
            else if(tool==10&&(anchor<0||!dragged)){
                var none=default(StreetActor);
                hover=Footprint.Owner(tiles,view.PickSurface(cam.ScreenPointToRay(mouse),Under(mouse,false),ref none,float.PositiveInfinity));
            }else hover=Under(mouse,tool==0&&!Editing&&panel!=Panel.Rail&&panel!=Panel.Buses&&panel!=Panel.Metro||tool==10);
            pointed=default;pointedTrain=-1;
            if(panel==Panel.Metro&&!ui&&!moving&&!orbit&&!Input.GetKey(KeyCode.LeftShift)
                &&metro.RollingStock.Pick(cam.ScreenPointToRay(mouse),out var train,out _))pointedTrain=train.Line;
            if(!ui&&!moving&&!orbit&&CanInspect){
                if(Input.GetMouseButtonDown(0))PickStreet(mouse);
                else if(distance<230&&anchor<0)
                    traffic.Street.Pick(cam.ScreenPointToRay(mouse),out pointed,out _);
            }
            if(!ui&&Input.GetMouseButtonDown(0)&&(hover>=0||CanInspect&&pressedLot>=0)){
                pressedTrain=pointedTrain;
                anchor=CanInspect?pressedLot:hover;clickPosition=mouse;dragged=false;lastHover=-2;
                if(DrawingRoad){
                    streetDrag.Begin(anchor);
                    snapSource=snapEnd=-1;
                }
            }
            if(DrawingRoad&&anchor>=0){
                int raw=hover;
                if(!straightOnly)streetDrag.Move(raw);
                if(raw!=lastHover||Input.GetKeyDown(KeyCode.LeftAlt)||Input.GetKeyUp(KeyCode.LeftAlt)||
                   Input.GetKeyDown(KeyCode.RightAlt)||Input.GetKeyUp(KeyCode.RightAlt)||
                   Input.GetKeyDown(KeyCode.LeftShift)||Input.GetKeyUp(KeyCode.LeftShift)||Input.GetKeyDown(KeyCode.RightShift)||Input.GetKeyUp(KeyCode.RightShift)){
                    Preview();
                    if(straightOnly)SnapStreet(raw);
                    lastHover=raw;
                }else if(raw==snapSource&&snapEnd>=0)hover=snapEnd;
            }else if(PlacingItem&&AimItem(Ground(mouse))||MoveFrontPointer(mouse)||((tool!=0||Editing&&anchor>=0||panel==Panel.Buses||panel==Panel.Metro)&&hover!=lastHover)||Input.GetKeyDown(KeyCode.LeftShift)||Input.GetKeyUp(KeyCode.LeftShift)||
               FollowRoad&&(Input.GetKeyDown(KeyCode.RightShift)||Input.GetKeyUp(KeyCode.RightShift))){Preview();lastHover=hover;}
            if(Input.GetMouseButtonUp(0)&&anchor>=0){
                if(Editing){
                    if(!ui && hover>=0){
                        var proposed=Expansion();
                        string blocked=CheckSite(proposed,selected);
                        if(blocked==null)draft=proposed;
                        else Notify(blocked);
                    }
                }
                else if(!ui&&CanInspect&&!dragged)ReleaseStreet();
                else if(hover>=0 && !hideUI){
                    if(panel==Panel.Metro&&!dragged){
                        if(pressedTrain>=0)SelectTrain(pressedTrain);else if(ParisOpen)ParisPick(hover);else ChangeRail(hover);
                    }
                    else if(panel==Panel.Rail&&!dragged)ChangeStation(hover);
                    else if(panel==Panel.Housing&&!dragged&&tiles[hover].kind==Kind.Homes)ShowProperty(hover);
                    else if(EditingRoute){if(!ui)DraftPlace(anchor,hover);}
                    else if(panel==Panel.Buses&&!dragged)ChangeStop(hover);
                    else if(tool==CurveTool)ClickCurve();
                    else if(districtBrush&&Zoned((Kind)tool)){if(!ui)PaintDistrict();}
                    else if(FreeLot)ClickCorner();
                    else if(tool==0&&!dragged)InspectLot(hover);
                    else if(SingleLot && !dragged && tiles[hover].kind>=Kind.Homes){
                        int id=Footprint.Owner(tiles,hover);
                        PickTool(0);InspectLot(id);
                    }
                    else if(tool!=0)Commit(true);
                }
                streetDrag.Clear();
                pressedTrain=-1;pressed=default;pressedLot=-1;anchor=-1;Preview();
            }
        }
        void SelectTrain(int line){
            ChooseMetro(line);
            Notify(MetroNetwork.Name(line)+"   ·   "+metro.Lines[line].Riders.ToString("N0")+" regular riders");
            Preview();
        }
        void Preview()=>Preview(false);
        void Preview(bool probingJunction){
            if(view==null)return;
            if(quayKit>=0&&QuaySimple){QuayOverlay();return;}
            if(reviewingRow){ReviewQuote();return;}
            view.HidePlan();
            if(!Editing){pendingParcel=null;placement=default;RefreshFinish();designMode=false;dragPart=Grip.None;}
            blockedRoadCell=-1;
            diagonal=false;unusedStreet=0;stripGaps.Clear();bendGaps.Clear();brush.Clear();price=0;problem=null;singleBend=straightSurvey=false;
            fitted=default;subdivision.Clear();allocated.Clear();
            Shader.SetGlobalVector("_SiteBounds",Vector4.zero);
            // No overlay pixels in the ordinary city view. Leave the previous
            // texture untouched until a tool, selection or data layer needs it.
            bool active=layer!=Layer.Natural||housingLayer!=0||tool!=0||selected>=0||
                (hover>=0&&(panel==Panel.Buses||panel==Panel.Metro||SingleLot));
            Shader.SetGlobalFloat("_DataLayer",layer!=Layer.Natural && housingLayer==0 && tool==0?(int)layer:0);
            Shader.SetGlobalFloat("_OverlayActive",active?1:0);
            Shader.SetGlobalFloat("_HousingView",housingLayer!=0?1:0);
            if(!active){
                Shader.SetGlobalFloat("_ShowGrid",0);
                return;
            }
            if(ParisNetworkLayer)Array.Clear(preview,0,Count);
            else Array.Copy(PlanningSurface(),preview,Count);
            if(selected>=0){
                var box=Footprint.At(selected,tiles[selected]);
                if(panel==Panel.Inspect && !Styling && detail<0 && !tiles[selected].mapped){
                    ShowReach(box,tiles[selected]);
                    if(box.Area>1&&tiles[selected].garden==0)Outline(box);
                }
                if(!Editing && !Styling && !view.HasShape(selected))ShadeSite(box,new Color32(58,231,224,85));
            }
            if(tool==10){clearing.Clear();removePreview.Clear();}
            if(districtBrush&&Zoned((Kind)tool)){
                DistrictPreview();Shader.SetGlobalFloat("_ShowGrid",1);
                view.overlay.SetPixels32(preview);view.overlay.Apply(false);return;
            }
            if(Editing)ShowExpansion();
            else if(PlacingItem)PreviewFurniture();
            else if(SamplingRoad){
                if(hover>=0)preview[hover]=tiles[hover].kind==Kind.Road&&!tiles[hover].mapped?Mint:Rose;
            }
            else if(tool==CurveTool){CurvePreview();}
            else if(panel==Panel.Metro&&hover>=0&&!ParisOpen){
                bool remove=Array.IndexOf(metro.Lines[railIndex].stops,hover)>=0;
                problem=remove?null:metro.Check(railIndex,hover);
                if(problem==null)preview[hover]=remove?Rose:Mint;
            }
            else if(EditingRoute){
                if(hover>=0&&tiles[hover].kind==Kind.Road)preview[hover]=Mint;
            }
            else if(panel==Panel.Buses&&hover>=0){
                var line=buses.Lines[busIndex];
                bool remove=Array.IndexOf(line.stops,hover)>=0;
                problem=remove?null:buses.Check(busIndex,hover);
                if(tiles[hover].kind==Kind.Road)preview[hover]=remove?Rose:Mint;
            }
            else if(FreeLot)PreviewShape();
            else if((Painting||RowLots&&!FollowRoad&&StreetSizing)&&hover>=0)Subdivide();
            else if(RowLots && hover>=0)PreviewRow();
            else if(SingleLot && hover>=0){if(!TryBend())PreviewSite();}
            else if(tool!=0&&hover>=0){
                int a=anchor>=0?anchor:hover;
                int x0=a%N,z0=a/N,x1=hover%N,z1=hover/N;
                Tile choice=Choice();Kind k=choice.kind;
                void Add(int x,int z){
                    int i=Index(x,z);var t=tiles[i];
                    if(k==Kind.Road){
                        if(t.kind==Kind.Road)return;
                        string obstacle=RoadObstacle(i);
                        if(obstacle!=null){
                            if(blockedRoadCell<0){blockedRoadCell=i;problem=obstacle;}
                            preview[i]=Rose;return;
                        }
                        brush.Add(i);preview[i]=Palette(tool,174);
                        return;
                    }
                    bool valid=tool==10?t.kind!=Kind.Empty:t.land==Land.Plain&&t.kind==Kind.Empty;
                    if(valid&&tool==10&&tiles[Footprint.Owner(tiles,i)].district.historic){valid=false;problem="Remove historic protection first";}
                    if(valid&&(Bay.Protected(i)||t.publicPath||tool!=10&&ParcelBook.For(tiles).Occupied(i)))valid=false;
                    if(RealRegion.Active){
                        if(t.mapped&&t.kind==Kind.Road)valid=false;
                        int owner=RealRegion.Current.owners[i];
                        if(k!=Kind.Empty&&owner>=0&&tiles[owner].mapped)valid=false;
                    }
                    if(valid&&k!=Kind.Road&&k!=Kind.Empty&&Curves.Reserved(tiles,i))valid=false;
                    if(valid&&k!=Kind.Road&&k!=Kind.Empty&&(metro.Overhead(i)||rail.Overhead(i)))valid=false;
                    if(valid && tool==10){ClearSite(i);return;}
                    if(valid){
                        brush.Add(i);
                        price+=Catalog.Price(choice)*(t.land==Land.Sea?5:1);
                        preview[i]=Palette(tool,174);
                    } else {
                        preview[i]=new Color32(255,85,68,150);
                    }
                }
                bool drawn=FollowingStreetDrag&&streetDrag.Matches(anchor,hover);
                if(k==Kind.Road&&!drawn&&!resurface&&x0!=x1&&z0!=z1&&!Input.GetKey(KeyCode.LeftShift)&&!Input.GetKey(KeyCode.RightShift)){
                    diagonal=true;
                    TraceStreet(a,a);
                }else if(k==Kind.Road){
                    int dx=x1>=x0?1:-1,dz=z1>=z0?1:-1;
                    bool horizontal=Abs(x1-x0)>=Abs(z1-z0);
                    if(Input.GetKey(KeyCode.LeftShift))horizontal=!horizontal;
                    roadStroke.Clear();
                    if(drawn)streetDrag.CopyTo(roadStroke);
                    else if(!resurface || a!=hover || !Curves.Section(tiles,a,roadStroke)){
                        int x=x0,z=z0;
                        roadStroke.Add(a);
                        while(x!=x1||z!=z1){
                            if(x!=x1&&(horizontal||z==z1))x+=dx;else z+=dz;
                            roadStroke.Add(Index(x,z));
                        }
                    }
                    if(resurface)UpgradePreview(choice.design);
                    else foreach(int i in roadStroke)Add(i%N,i/N);
                    if(problem==null&&(choice.design==Catalog.OneWay||editLanes)&&roadStroke.Count<2&&!(editLanes&&resurface))
                        problem="Drag to set the travel direction";
                }else if(tool==10){
                    for(int x=Min(x0,x1);x<=Max(x0,x1);x++)
                        for(int z=Min(z0,z1);z<=Max(z0,z1);z++)Add(x,z);
                }else Add(x1,z1);
                if(brush.Count==0&&problem==null)problem=tool==1?(resurface?"This road already matches":"Drag from here to extend the road"):Bay.Protected(hover)?"Protected landmark":tool==10?"Select a structure":"Needs a clear lot";
                if(k!=Kind.Road&&price>0&&price>wallet.Money)problem="Insufficient funds";
                if(problem!=null)foreach(var id in brush)preview[id]=blockedRoadCell>=0?Gold:new Color32(255,88,70,163);
                else if(tool==10&&removePreview.Count>0)view.ShowPlan(default,default,pinInk,parcels:removePreview,clearing:true);

            }
            Shader.SetGlobalFloat("_ShowGrid",tool==0 && (!Editing || Designing) || tool==CurveTool || GroundBrush || sculpt || FreeLot || SingleLot&&AutoSize&&problem==null || subdivision.Count>0 || (FollowRoad||singleBend)&&frontParcels.Count>0?0:1);
            DistrictRows();
            ForecastService();
            if(editLanes&&!singleItem&&!SamplingRoad&&(tool==1||tool==CurveTool)){
                string message=LaneLayout.Error(draftLanes);
                if(message!=null)problem=message;
            }
            SurveyZoning();
            if(addingLots)PreviewBatch();
            MeasureRoadOrder();
            SurveyStreet();
            CheckObliqueJoin();
            CheckRoadSpace();
            if(probingJunction)return;
            if(problem==null&&editLanes&&!SamplingRoad&&!PlacingItem&&brush.Count!=0&&(tool==1||tool==CurveTool)){
                foreach(int id in brush)preview[id]=default;
                PreviewLanePlan();
            }
            view.overlay.SetPixels32(preview);view.overlay.Apply(false);
        }
        void SignNewJunctions(Edit edit){
            var added=new HashSet<int>();
            for(int j=0;j<edit.ids.Count;j++)
                if(edit.before[j].kind!=Kind.Road)added.Add(edit.ids[j]);
            var candidates=new HashSet<int>(added);
            foreach(int i in added){
                int links=Streets.Links(tiles,i%N,i/N);
                for(int q=0;q<4;q++)if((links&(1<<q))!=0)candidates.Add(Junction.Neighbour(i,q));
            }
            foreach(int id in candidates){
                int code=Junction.LocalSigns(tiles,id);
                if(code==0)continue;
                if(!added.Contains(id)){
                    int old=Streets.Links(tiles,id%N,id/N);
                    for(int q=0;q<4;q++)if(added.Contains(Junction.Neighbour(id,q)))old&=~(1<<q);
                    if(Streets.Intersection(old))continue;
                    if(!edit.ids.Contains(id)){edit.ids.Add(id);edit.before.Add(tiles[id]);}
                }
                tiles[id].junction=(ushort)code;
            }
        }
        void Commit(bool fromMap=false){
            if(fromMap&&addingLots){AppendStroke();return;}
            bool reviewPlacement=fromMap&&(!quickZone||ZoneCompact)&&Zoned((Kind)tool)&&!FreeLot&&!brushNext;
            bool reviewSingle=SingleLot&&(singleBend?frontParcels.Count>0:
                problem==null&&previewLot.Area>0&&!earth.grades.ContainsKey(previewLot.Address));
            if(hover>=0&&brush.Count>0&&!studyingFront&&!districtBrush&&
                (Painting&&fillFace!=null||holdNextRow&&(RowLots||Painting)||reviewPlacement&&(RowLots||Painting||reviewSingle))){
                HoldRow();
                if(reviewPlacement){
                    seamUnlocked=true;batchAll=reviewSites.Count>1;
                    if(queuedBrush>=0)BeginBrush(queuedBrush);
                }
                return;
            }
            if(SamplingRoad){CopyLanes();return;}
            if(PlacingItem){PlaceFurniture();return;}
            if(FreeLot){ClickCorner();return;}
            if(FollowRoad||singleBend){
                if(!RevalidateFront()){Notify(problem??"Street changed. Review the new sites.");return;}
            }else Preview();
            if(problem!=null){Notify(problem);return;}
            if(brush.Count==0)return;
            if(diagonal){LayArc(anchor,anchor);Preview();return;}
            if(singleBend&&SingleLot&&brushNext){BeginPlan(frontParcels[0]);return;}
            if(Painting||RowLots||singleBend){BuildRow();return;}
            if(SingleLot){
                if(tool==(int)Kind.Park&&designGarden)StartGarden(previewLot,-1);
                else if(brushNext)BeginPlan();
                else BuildSite(previewLot,Choice(),price);
                return;
            }
            Tile choice=Choice();Kind k=choice.kind;
            var edit=new Edit{price=price,street=k==Kind.Road};
            int step=0;
            foreach(int i in brush){
                var old=tiles[i];edit.ids.Add(i);edit.before.Add(old);
                edit.street|=old.kind==Kind.Road;
                if(old.parcel.Active){
                    var book=ParcelBook.For(tiles);
                    (edit.removed??=new List<CurveParcel>()).Add(book.sites[i]);
                    book.Remove(i);
                }
                if(tool==1&&resurface){tiles[i]=upgrades[i];traffic?.MarkResurfaced(i,localTime);continue;}
                if(k==Kind.Road&&(choice.design==Catalog.OneWay||choice.lanes!=0)){
                    while(roadStroke[step]!=i)step++;
                    choice.turns=RoadTurns(roadStroke,step);
                }
                if(k==Kind.Road)SetRoadLength(ref choice,i);
                choice.district=k==Kind.Empty?old.district:default;
                choice.land=old.land;choice.metroMask=old.metroMask;
                choice.level=k==Kind.Empty||Zoned(k)?0:1;
                choice.build=Zoned(k)?0:Catalog.Duration(choice);
                tiles[i]=choice;
            }
            if(k==Kind.Road&&!resurface)SignNewJunctions(edit);
            wallet.Money-=price;
            Record(edit);
            ApplyEdit(edit);
            PlayBuild();
            if(tool==1&&!resurface)RetireLesson(StreetLesson);
            if(k!=Kind.Empty&&k!=Kind.Road && !tiles[edit.ids[0]].connected)
                Notify(k==Kind.Homes?"Build a street along the edge of the home site":"Add a street within two lots for road access");
        }
        void UndoEdit(){
            if(outskirts!=null&&ParisWorld.Outside(focus)&&outskirts.Undo()){Notify("Regional construction undone");return;}
            if(history.Count==0){Notify("No recent construction");return;}
            var edit=history[history.Count-1];
            if(edit.rescueDay>=0&&wallet.Day!=edit.rescueDay){Notify("Work has already started");return;}
            if(edit.renovated>=0){
                int id=edit.renovated;
                var old=edit.before[edit.ids.IndexOf(id)];var live=tiles[id];
                if(live.kind!=old.kind||live.level!=edit.renovationLevel||live.build>0||live.condition.daysLeft>0){
                    Notify("Building changed since renovation");return;
                }
                string reason=SpaceIssue(id,RestorePlan(live,old));
                if(reason!=null){Notify(reason);return;}
            }
            history.RemoveAt(history.Count-1);cityEdits++;
            if(edit.quayBlock)QuayUndoWard();
            if(edit.oldDistrict!=null){RestoreDistrict(edit.oldDistrict);return;}
            if(edit.photoPart!=null){
                if(edit.price>0){
                    wallet.ApplyCash(edit.price);wallet.editSpend-=edit.price;
                    studioBids.RemoveAll(b=>b.lot==edit.photoPart.tile&&b.approved);
                }
                CommitPhoto(edit.photoPart,edit.oldPhoto,true);return;
            }
            if(edit.pathsBefore!=null){
                SetPaths(edit.pathsBefore);
                if(edit.ids.Count==0){wallet.ApplyCash(edit.price);Notify("Public paths restored");return;}
            }
            if(edit.oldWater!=null){UndoEarth(edit);return;}
            if(edit.itemRoad>=0){
                sim.Furnish(edit.itemRoad,edit.priorItems);wallet.ApplyCash(edit.price);
                view.Changed();Preview();Notify("Furniture restored");return;
            }
            if(edit.paintLot>=0||edit.painted!=null){
                if(edit.painted!=null){
                    RestoreFinishes(edit);
                }else sim.Restyle(edit.paintLot,new BuildingStyle{finish=edit.paintBefore,bands=edit.bandsBefore},edit.paintFront);
                ResetProfile();view.ClearDraft();view.Changed();Notify("Appearance restored");return;
            }
            if(edit.railBefore!=null){UndoRail(edit);return;}
            if(edit.added!=null)foreach(var p in edit.added)ParcelBook.For(tiles).Remove(p.address);
            for(int j=0;j<edit.ids.Count;j++){
                int id=edit.ids[j];
                tiles[id]=id==edit.renovated?RestorePlan(tiles[id],edit.before[j]):edit.before[j];
            }
            if(edit.renovated>=0&&parkingFollow.lot==edit.renovated)parkingFollow=default;
            if(edit.oldGrades!=null){
                foreach(var grade in edit.oldGrades)earth.Set(grade);
                // A curved title can level a cell outside its address tile.
                view.Regrade(System.Array.ConvertAll(edit.oldGrades,g=>g.id));
            }
            if(edit.foundation.HasValue){
                earth.Set(edit.foundation.Value);
                view.Regrade(edit.ids);
            }
            if(edit.removed!=null)foreach(var p in edit.removed)ParcelBook.For(tiles).Add(tiles,p);
            if(edit.rail>=0){metro.Lines[edit.rail].stops=edit.stops;metro.Lines[edit.rail].elevated=edit.elevated;
                metro.Lines[edit.rail].service=edit.trainService;metro.Lines[edit.rail].mains=edit.mains;metro.Refresh();}
            if(edit.bus>=0){editLine=-1;buses.Lines[edit.bus]=edit.busBefore;buses.Refresh();}
            if(Editing || panel==Panel.Inspect || panel==Panel.Parking)Close();
            ReverseBlock(edit.saleNumber);wallet.ApplyCash(edit.price);ApplyEdit(edit,true);
            if(edit.previousInOrder!=null&&history.Count!=0&&history[^1]==edit.previousInOrder){UndoEdit();return;}
            Notify("Construction undone");
        }
        void ApplyEdit(Edit edit,bool undo=false){
            if(edit.street)wallet.ReviewEvents|=ReviewRules.Road;
            if(undo&&edit.priorSample.HasValue)wallet.receivingSample=edit.priorSample.Value;
            StreetEdit(edit,undo);
            wallet.editSpend+=undo?-edit.price:edit.price;
            AccountEdit(edit,undo);
            UpdateTitles(edit,undo);
            ReviewDecision(edit,undo);
            if(edit.street){buses.Refresh();metro.Refresh();rail.Refresh();}
            else for(int i=0;i<edit.ids.Count;i++)if(Catalog.Depot(edit.before[i])||Catalog.Depot(tiles[edit.ids[i]])){buses.Refresh();break;}
            if(undo&&edit.displacedWater!=null){
                foreach(var p in edit.displacedWater)if(earth.Wettable(p.id)){earth.pools[p.id]=p;earth.released-=p.depth;}
                earth.Measure();view.DrawRunoff();
            }
            if(earth.pools.Count>0&&earth.ClearObstructions(ref edit.displacedWater))view.DrawRunoff();
            if(earth.UpdateRoads())buses.Refresh();
            PrepareParks();
            routeId=-1;InvalidateDailyRoutes();
            view.DirtyParcels(edit.added);view.DirtyParcels(edit.removed);
            if(undo&&edit.failedBids!=null)foreach(var past in edit.failedBids)sim.RestoreFailure(past);
            sim.Refresh();if(!undo&&edit.reviewId>0)ReadPermitStart(edit.reviewId);
            view.Changed();if(edit.street||edit.bus>=0)traffic.Refresh();RefreshMap();
        }
        readonly List<int> trafficRoads=new List<int>();
        int trafficMinute,slowRoads,accidents;
        float nextTrafficPaint;

        // Repaint only road pixels on a five-city-minute cadence. The
        // simulation and dispatchers have no dependency on this overlay.
        void PaintTraffic(){
            trafficMinute=(int)(cityHours*12);
            nextTrafficPaint=Time.unscaledTime+.35f;
            slowRoads=accidents=0;
            int bestPressure=0;layerTarget=-1;
            foreach(int i in trafficRoads){
                int pressure=sim.Congestion(i,localTime*60);
                bool crash=sim.CrashMinutes(i,localTime*60)>0;
                if(crash)accidents++;
                int priority=crash?pressure+101:pressure;
                if(priority>bestPressure){bestPressure=priority;layerTarget=i;}
                if(pressure>=60)slowRoads++;
                bool water=traffic?.Conditions.Flooded(i,true)==true;
                var c=MapColor(crash?0xff41a0:water?0x348cfe:TrafficScale[BandIndex(pressure)],tiles[i]);
                surface[i]=c;c.a=255;overview[i]=c;
            }
        }

        // A calendar tick can change service coverage, occupancy and prices.
        // It cannot change a footprint, road layout or land use. Edits and
        // layer switches always go through the complete redraw below.
        void RefreshDailyMap(){
            if(layer==Layer.Value&&housingLayer==0&&!WatchOpen){RefreshMap();return;}
            if(WatchOpen&&watchMode!=2){PaintStreet();Preview();return;}
            if(housingLayer==0 && (layer==Layer.Natural||layer==Layer.Zones)){
                if(tool!=0||selected>=0)Preview();
                return;
            }
            if(housingLayer==0&&layer>=Layer.Employment)MeasureInsight();
            if(housingLayer==0 && layer==Layer.Traffic){
                PaintTraffic();
                minimap.SetPixels32(overview);minimap.Apply(false);
            }else{
                for(int k=0;k<sim.OccupiedCount;k++){
                    int id=sim.OccupiedId(k);
                    ref var t=ref tiles[id];
                    if(housingLayer!=0&&t.kind!=Kind.Homes)continue;
                    var color=housingLayer!=0?HousingColor(id,t):layer>=Layer.Employment?InsightColor(id,t):ServiceColor(t);
                    surface[id]=color;
                    if(t.Area<=1)continue;
                    var box=Footprint.At(id,t);
                    for(int cell=0;cell<box.Area;cell++)if(Footprint.Owner(tiles,box.Cell(cell))==id)surface[box.Cell(cell)]=color;
                }
            }
            SummarizeLayer();RebuildObservations();
            Preview();
        }

        void RefreshMap(bool force=true){
            if(!force){RefreshDailyMap();return;}
            SummarizeLayer();RebuildObservations();
            if(layer==Layer.Value&&!WatchOpen)RankValues();
            trafficRoads.Clear();
            for(int i=0;i<Count;i++){
                int owner=Footprint.Owner(tiles,i);
                Tile t=tiles[owner];
                overview[i]=t.kind==Kind.Road?Solid(0xc0c9ce):t.kind!=Kind.Empty?Color32.Lerp(Solid(0x374048),Palette((int)t.kind),.32f):
                    t.land==Land.Sea?Solid(0x1d3746):t.land==Land.Ridge?Solid(0x293935):Solid(0x46564e);
                bool empty=t.kind==Kind.Empty;
                if(housingLayer!=0){
                    surface[i]=HousingColor(owner,t);
                    continue;
                }
                if(layer==Layer.Natural||empty){surface[i]=default;continue;}
                if(layer==Layer.Zones){surface[i]=MapColor(UseScale[UseIndex(t.kind)],t);continue;}
                if(layer==Layer.Traffic){
                    if(t.kind==Kind.Road)trafficRoads.Add(i);
                    else surface[i]=default;
                    continue;
                }
                surface[i]=layer==Layer.Value&&!WatchOpen?ValueInk(owner,t):layer>=Layer.Employment?InsightColor(owner,t):ServiceColor(t);
            }
            PaintStreet();
            if(layer==Layer.Traffic && housingLayer==0)PaintTraffic();
            minimap.SetPixels32(overview);minimap.Apply(false);Preview();
        }

    }
}
