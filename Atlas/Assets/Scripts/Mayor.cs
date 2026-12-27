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
            public int version=5;
            public SiteRecord[] sites;
            [NonSerialized] public RealRegion source;
            public RailLine[] railLines;
            public bool delta;
            public int world;
            public BusLine[] lines;
            public int[] ids;
            public float localTime;
            public Tile[] tiles;
            public CityState state;
            public string city;
            public Vector3 focus;
            public float angle, tilt, distance, clock;
        }
        enum Panel { None, Site, ConfirmClear, City, Budget, Census, Goals, Layers, Inspect, Rail, Buses, People, Person, Projects, Study, Help, New, Load, Restore, Legacy, Sources, Quit }
        enum Layer { Natural, Zones, Traffic, Power, Water, Value, Pollution, Health, Education, Parks }
        class Edit
        {
            public List<int> ids=new List<int>();
            public List<Tile> before=new List<Tile>();
            public int price;
            public bool street;
            public RebuildSite removal;
            public RailLine[] railBefore;
            public int bus=-1;
            public int[] stops;
        }
        static readonly int[] Rates={0,1,3,8};
        static readonly string[] Months={"Jan","Feb","Mar","Apr","May","Jun","Jul","Aug","Sep","Oct","Nov","Dec"};
        static readonly string[] Names={"Inspect","Roads","Homes","Shops","Industry","Parks","Power","Water","School","Clinic","Bulldoze","Curve"};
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
        BusNetwork buses;
        ModelCards cards;
        int busIndex,firstPoint=-1,bend=-1;
        int[] design={0,0,0,0,0,2,2,2,2,2};
        int[] tier=new int[10];
        float localTime=7.25f;
        bool ChooseType=>tool>=2&&tool<=9;
        Tile Choice()=>ChoiceFor(tool);
        Tile ChoiceFor(int tool){
            Kind k=tool==10?Kind.Empty:tool==11?Kind.Road:(Kind)tool;
            return new Tile{kind=k,design=design[(int)k],income=tier[(int)k],level=1};
        }
        Material finish;
        Texture2D minimap;
        string city;
        Vector3 focus,goal,clickPosition,previousMouse;
        float angle,tilt,distance,goalAngle,goalTilt,goalDistance;
        int rate=1,resume=1;
        float days,clock=10.5f;
        bool cycle,hideUI,dragged,orbit,moving,quick,quiet;
        BuildingHit inspectedBuilding,pointerBuilding;
        int anchor=-1,hover=-1,selected=-1,tool,price,lastHover=-2;
        Layer layer;
        Panel panel;
        string notice,problem;
        float noticeEnd,autoTime;
        bool frozen=>panel==Panel.City||panel==Panel.Help||panel>=Panel.New;
        int Pace=>frozen?0:Rates[rate];
        bool diagnostic;
        string FileName(bool automatic=false)=>Path.Combine(diagnostic?Application.temporaryCachePath:Application.persistentDataPath,automatic?"Atlas-auto.tide":"Atlas.tide");
        void Start()
        {
            cam=GetComponent<Camera>();
            cam.nearClipPlane=.5f;
            cam.farClipPlane=18200;
            cam.cullingMask &= ~(1<<30);
            cam.fieldOfView=37;
            QualitySettings.vSyncCount=0;
            QualitySettings.antiAliasing=4;
            Application.targetFrameRate=90;
            Application.runInBackground=true;
            finish=new Material(Resources.Load<Shader>("Finish"));
            minimap=new Texture2D(N,N,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            bool denseTest=Array.IndexOf(Environment.GetCommandLineArgs(),"-havenDense")>=0;
            bool realTest=Array.IndexOf(Environment.GetCommandLineArgs(),"-atlasQA")>=0;
            bool selectionTest=Array.IndexOf(Environment.GetCommandLineArgs(),"-selectionQA")>=0;
            diagnostic=selectionTest||realTest||denseTest||Array.IndexOf(Environment.GetCommandLineArgs(),"-havenQA")>=0;
            InitHud();
            InitSound();
            if(denseTest){Begin(false,Eastbank());StartCoroutine(DenseFlight());}
            else{Begin(true);if(selectionTest)StartCoroutine(SelectionFlight());else if(realTest)StartCoroutine(AtlasFlight());else if(diagnostic)StartCoroutine(Capture());}
        }
        void Begin(bool starter,Snapshot data=null,bool delta=false,int world=0)
        {
            int nextWorld=data?.world??world;
            var source=nextWorld>=5?data?.source??new RealRegion(nextWorld):null;
            RealRegion.Current=source;
            Bay.World=nextWorld;
            Bay.Delta=data?.delta??delta;
            var next=new CitySim(data?.tiles??Bay.Generate(starter),N,data?.state);
            rail?.Dispose();rail=null;cards?.Dispose();buses?.Dispose();traffic?.Dispose();view?.Dispose();sim?.Dispose();
            sim=next;
            projectRevision=-1;watchLot=-1;projectPage=0;
            if(starter&&data==null)wallet.Awards=7;
            city=data?.city??(RealRegion.Active?Regions[Bay.World-5]:Bay.World!=0?CityNames[Bay.World]:starter?"Port Azure":Bay.Delta?"Delta Reach":"New Haven");
            Home();
            if(data!=null){goal=data.focus;goalDistance=data.distance;goalAngle=data.angle;goalTilt=data.tilt;}
            clock=data?.clock??10.5f;localTime=data?.localTime??7.25f;days=0;
            focus=goal;distance=goalDistance;angle=goalAngle;tilt=goalTilt;
            PlaceCamera();
            view=new HarborView(tiles,cam){quality=!quick};
            var routes=data?.lines;
            if(starter&&RealRegion.Active)routes=source.Buses();
            else if(starter&&Bay.World!=0){
                int[][] stops=WorldCities.Routes(Bay.World);
                routes=new BusLine[stops.Length];
                for(int i=0;i<stops.Length;i++)routes[i]=new BusLine{stops=stops[i]};
            }
            buses=new BusNetwork(sim,view.material,starter,routes);
            SetupRail(starter||city==DenseName,data?.railLines);
            sim.Refresh();view.Changed();view.Rebuild(true);
            traffic=new Transit(tiles,view.material){BusLanes=buses.Traffic};
            cards=new ModelCards(view.material);
            firstPoint=bend=-1;busIndex=0;personId=personLot=-1;noticeEnd=0;
            SetupGuides();
            panel=Panel.None;layer=Layer.Natural;
            targetSite=null;pressedBuilding=null;inspectedBuilding=pointerBuilding=default;
            rate=1;resume=1;selected=hover=anchor=-1;tool=0;brush.Clear();history.Clear();
            RefreshMap();autoTime=Time.unscaledTime+180;
            if(!starter&&data==null){panel=Panel.Help;rate=0;}
        }
        void Home(){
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
            rail?.Dispose();rail=null;cards?.Dispose();buses?.Dispose();traffic?.Dispose();view?.Dispose();sim?.Dispose();
            Destroy(finish);Destroy(minimap);foreach(var thumb in atlas)if(thumb)Destroy(thumb);DisposeHud();DisposeSound();DisposeGuides();
            FinishSave();
        }
        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            bool clearing=tool==10 && brush.Count==1 && problem==null;
            bool clear=clearing || panel==Panel.ConfirmClear;
            int lot=clearing?brush[0]:ChooseType && targetSite!=null?targetSite.slot:selected;
            if(!hideUI && lot>=0 && view!=null &&
               view.Highlight(src,dst,lot,clearing?pointerBuilding:inspectedBuilding,clear,quick?null:finish))return;
            if(quick||!finish)Graphics.Blit(src,dst);
            else Graphics.Blit(src,dst,finish);
        }
        void Update(){
            if(sim==null)return;
            float dt=Min(Time.unscaledDeltaTime,.1f);
            if(!diagnostic){Keys();Control(dt);}
            days+=dt*Pace;
            localTime=(localTime+dt*Pace*.11f)%24;
            if(cycle)clock=localTime;
            if(days>=1){
                days-=1;
                AdvanceCityDay();
            }
            if(!diagnostic && Time.unscaledTime>=autoTime && !frozen && rate!=0){
                Save(true);autoTime=Time.unscaledTime+180;
            }
            view.Rebuild();
            float sun=Cos((clock-12.5f)*PI/12);
            float night=SmoothStep(0,1,Clamp01(.38f-sun*2.5f));
            float dusk=Clamp01(1-Abs(sun-.2f)*2.4f);
            if(saveTask!=null&&saveTask.IsCompleted)FinishSave();
            buses.Tick(dt*Pace,cam,panel==Panel.Buses,panel==Panel.Buses?busIndex:-1,hover);
            RailTick(dt*Pace);
            traffic.Tick(dt*Pace,cam);
            RenderGuides();
            view.Render(distance,night,dusk,dt*Pace);
            UpdateSound();
        }
        void AdvanceCityDay(){
            sim.Step();
            view.Changed();RefreshMap(false);
            if(wallet.Day%30==0 && sim.Stats.PopulationChange!=0)
                Notify("Monthly census   "+Signed(sim.Stats.PopulationChange)+" residents");
            CheckAwards();
        }
        void Keys(){
            if(Input.GetKeyDown(KeyCode.F2)&&!frozen){
                if(!hideUI){PickTool(0);layer=Layer.Natural;RefreshMap();hideUI=true;}
                else hideUI=false;
            }
            if(Input.GetKeyDown(KeyCode.Escape)){
                if(hideUI)hideUI=false;
                else if(anchor>=0||firstPoint>=0)Cancel();
                else if(panel==Panel.Projects&&watchLot>=0)BackToProjects();
                else if(panel!=Panel.None)Close();
                else if(tool!=0||layer!=Layer.Natural){PickTool(0);layer=Layer.Natural;RefreshMap();}
                else panel=Panel.City;
            }
            if(frozen)return;
            bool mod=Input.GetKey(KeyCode.LeftCommand)||Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightCommand);
            if(mod && Input.GetKeyDown(KeyCode.Z))UndoEdit();
            if(Input.GetKeyDown(KeyCode.F5)||mod&&Input.GetKeyDown(KeyCode.S))Save();
            if(Input.GetKeyDown(KeyCode.F9)){Open(Panel.Load);return;}
            if(Input.GetKeyDown(KeyCode.Space))SetSpeed(rate>0?0:resume);
            if(Input.GetKeyDown(KeyCode.Tab))Open(Panel.Layers);
            if(Input.GetKeyDown(KeyCode.G))Open(Panel.Goals);
            if(!mod&&Input.GetKeyDown(KeyCode.T))Open(Panel.Budget);
            if(!mod&&Input.GetKeyDown(KeyCode.C))Open(Panel.Census);
            if(Input.GetKeyDown(KeyCode.H)||Input.GetKeyDown(KeyCode.Home))Home();
            if(Input.GetKeyDown(KeyCode.N))LightMode();
            if(!mod&&Input.GetKeyDown(KeyCode.B))PickTool(10);
            if(!mod&&Input.GetKeyDown(KeyCode.R))PickTool(11);
            if(!mod&&Input.GetKeyDown(KeyCode.L))OpenRail();
            if(!mod&&Input.GetKeyDown(KeyCode.V))Open(Panel.Buses);
            if(!mod&&Input.GetKeyDown(KeyCode.P))Open(Panel.People);
            if(!mod&&Input.GetKeyDown(KeyCode.J))OpenProjects();
            if(!mod&&Input.GetKeyDown(KeyCode.M))Region();
            if(Input.GetKeyDown(KeyCode.F1))Open(Panel.Help);
            for(int i=0;i<=9;i++)if(Input.GetKeyDown(KeyCode.Alpha0+i))PickTool(i);
        }
        void SetSpeed(int s){rate=s;if(s>0)resume=s;}
        void LightMode(){cycle=false;clock=clock>=8&&clock<16?17.5f:clock>=16&&clock<19?22:10.5f;}
        void Open(Panel p){
            hideUI=false;Cancel();panel=panel==p?Panel.None:p;selected=-1;inspectedBuilding=default;
            if(p==Panel.Rail||p==Panel.Buses||p==Panel.Person||p==Panel.People||p==Panel.Projects){tool=0;layer=Layer.Natural;RefreshMap();}
            else Preview();
        }
        void Region(){
            goal=Pos(N/2,N/2);goalDistance=13100;goalAngle=0;goalTilt=83;
        }
        void Close(){panel=Panel.None;selected=-1;inspectedBuilding=default;Cancel();}
        void PickTool(int kind){
            if(panel==Panel.Site && kind>=2 && kind<=9){replacement=kind;return;}
            hideUI=false;tool=kind;Close();Preview();}
        void Cancel(){targetSite=null;pressedBuilding=null;anchor=firstPoint=bend=-1;moving=false;orbit=false;hover=-1;lastHover=-2;brush.Clear();Preview();}
        void Notify(string s){notice=s;noticeEnd=Time.unscaledTime+3.1f;}
        void PlaceCamera()
        {
            Quaternion rot=Quaternion.Euler(tilt,angle,0);
            Vector3 eye=focus-rot*Vector3.forward*distance;
            float x=eye.x/16,z=eye.z/16;
            eye.y=Max(eye.y,Bay.Height(x,z,Bay.Shore(x,z))+9);
            cam.transform.SetPositionAndRotation(eye,rot);
            cam.nearClipPlane=Clamp(distance*.0055f,.17f,4f);
        }
        Vector3 Ground(Vector3 mouse)
        {
            Ray r=cam.ScreenPointToRay(mouse);
            return r.GetPoint(Max(0,-r.origin.y/Min(-.001f,r.direction.y)));
        }
        int Under(Vector3 mouse,bool inspect)
        {
            pointerBuilding=default;
            targetSite=null;
            if(inspect){
                pointerBuilding=view.PickBuilding(cam.ScreenPointToRay(mouse));
                if(pointerBuilding.lot>=0)return pointerBuilding.lot;
            }
            Vector3 p=Ground(mouse);
            if(RealRegion.Active && (inspect || ChooseType)){
                var site=RealRegion.Current.AtGround(p);
                if(site!=null){
                    if(tiles[site.slot].kind==Kind.Empty){
                        // A zoning cursor behind a tall facade must not place
                        // a replacement on an invisible courtyard.
                        if(!inspect && view.PickBuilding(cam.ScreenPointToRay(mouse)).lot>=0)return -1;
                        targetSite=site;
                    }else if(inspect)pointerBuilding=new BuildingHit{lot=site.slot};
                    return site.slot;
                }
            }
            int x=RoundToInt(p.x/Size),z=RoundToInt(p.z/Size);
            if(!Inside(x,z))return -1;
            int lot=Index(x,z);
            // A shared address may use a spare simulation cell. Only its
            // real geometry and its own paving are interactive.
            if(inspect && RealRegion.Active && RealRegion.Current.Site(lot)!=null)return -1;
            return lot;
        }
        void InspectAtPointer(){
            if(targetSite!=null){ShowSite(targetSite);return;}
            panel=Panel.Inspect;
            selected=hover;
            inspectedBuilding=pointerBuilding;
            // All visible sections share one inspection panel. Keep lot edits
            // independent so a click never silently clears a neighboring site.
            if(pointerBuilding.feature?.parts!=null){
                MapFeature main=null;
                foreach(var part in pointerBuilding.feature.parts){
                    if(part.site!=null || !tiles[part.tile].mapped)continue;
                    if(main==null || part.height>main.height)main=part;
                }
                if(main!=null){
                    selected=inspectedBuilding.lot=main.tile;
                    inspectedBuilding.feature=main;
                }
            }
        }
        void Control(float dt)
        {
            Vector3 mouse=Input.mousePosition;
            Vector3 delta=mouse-previousMouse;
            previousMouse=mouse;
            bool ui=!hideUI&&OverHud(mouse);
            if(frozen){orbit=moving=false;return;}
            if(Input.GetMouseButtonDown(1)&&!ui){
                if(anchor>=0)Cancel();else {orbit=true;clickPosition=mouse;dragged=false;}
            }
            if(Input.GetMouseButtonUp(1)&&orbit){
                orbit=false;
                if(!dragged&&firstPoint>=0){Cancel();return;}
                if(!dragged){PickTool(0);layer=Layer.Natural;RefreshMap();}
            }
            if(Input.GetMouseButtonDown(2)&&!ui)moving=true;
            if(Input.GetMouseButtonUp(2))moving=false;
            if(!ui && !orbit){
                float scroll=Input.mouseScrollDelta.y;
                if(Abs(scroll)>.001f){
                    float old=goalDistance;
                    goalDistance=Clamp(goalDistance*Exp(-Clamp(scroll,-4,4)*.105f),30,14000);
                    if(goalDistance<old){
                        var point=Ground(mouse);point.y=goal.y;
                        goal=Vector3.Lerp(goal,point,.8f*(1-goalDistance/old));
                    }
                }
            }
            if(orbit||anchor>=0)dragged|=(mouse-clickPosition).sqrMagnitude>20;
            if(orbit&&dragged){goalAngle+=delta.x*.24f;goalTilt=Clamp(goalTilt-delta.y*.18f,22,83);}
            if(moving || tool==0&&anchor>=0&&dragged){
                Vector3 d=Ground(mouse-delta)-Ground(mouse);goal+=d;focus+=d;
            }
            int Axis(KeyCode p,KeyCode n)=>(Input.GetKey(p)?1:0)-(Input.GetKey(n)?1:0);
            if(!Input.GetKey(KeyCode.LeftCommand)&&!Input.GetKey(KeyCode.LeftControl)){
                Vector3 move=new Vector3(Axis(KeyCode.D,KeyCode.A)+Axis(KeyCode.RightArrow,KeyCode.LeftArrow),0,Axis(KeyCode.W,KeyCode.S)+Axis(KeyCode.UpArrow,KeyCode.DownArrow));
                goal+=Quaternion.Euler(0,angle,0)*move.normalized*(distance*dt*(Input.GetKey(KeyCode.LeftShift)?1.23f:.62f));
                goalAngle+=Axis(KeyCode.E,KeyCode.Q)*dt*70;
            }
            goal.x=Clamp(goal.x,0,(N-1)*16);goal.z=Clamp(goal.z,0,(N-1)*16);
            float a=1-Exp(-dt*14);
            focus=Vector3.Lerp(focus,goal,a);angle=Lerp(angle,goalAngle,a);tilt=Lerp(tilt,goalTilt,a);distance=Lerp(distance,goalDistance,a);
            PlaceCamera();
            bool inspectClick=tool==0 && panel!=Panel.Buses && panel!=Panel.Rail &&
                (Input.GetMouseButtonDown(0)||Input.GetMouseButtonUp(0));
            var oldTarget=targetSite;
            var oldFeature=pointerBuilding.feature;
            if(ui||moving||orbit){hover=-1;targetSite=null;pointerBuilding=default;}
            else hover=Under(mouse,inspectClick||tool==10);
            if(oldTarget!=targetSite || oldFeature!=pointerBuilding.feature)lastHover=-2;
            if(hover>=0&&Input.GetMouseButtonDown(0)){
                pressedBuilding=pointerBuilding.feature;anchor=hover;clickPosition=mouse;dragged=false;lastHover=-2;
            }
            if(((tool!=0||panel==Panel.Buses)&&hover!=lastHover)||Input.GetKeyDown(KeyCode.LeftShift)||Input.GetKeyUp(KeyCode.LeftShift)){Preview();lastHover=hover;}
            if(Input.GetMouseButtonUp(0)&&anchor>=0){
                if(hover>=0 && !hideUI){
                    if(panel==Panel.Rail&&!dragged)ChangeStation(hover);
                    else if(panel==Panel.Buses&&!dragged)ChangeStop(hover);
                    else if(tool==11)ClickCurve();
                    else if(tool==0&&!dragged)InspectAtPointer();
                    else if(tool==10 && (pressedBuilding!=null || pointerBuilding.feature!=null)){
                        if(!dragged && pressedBuilding==pointerBuilding.feature)Commit();
                    }else if(tool==10 && (tiles[anchor].infill || tiles[hover].infill)){
                        if(!dragged && anchor==hover)Commit();
                    }else if(tool!=0)Commit();
                }
                pressedBuilding=null;anchor=-1;Preview();
            }
        }
        void Preview(){
            if(view==null)return;
            brush.Clear();price=0;problem=null;
            Array.Copy(surface,preview,Count);
            if(selected>=0&&!view.HasShape(selected,inspectedBuilding))preview[selected]=new Color32(58,231,224,64);
            if(tool==11){CurvePreview();}
            else if(panel==Panel.Buses&&hover>=0){
                var line=buses.Lines[busIndex];
                bool remove=Array.IndexOf(line.stops,hover)>=0;
                problem=remove?null:buses.Check(busIndex,hover);
                if(tiles[hover].kind==Kind.Road)preview[hover]=remove?Rose:Mint;
            }
            else if(tool==10 && hover>=0 && (pointerBuilding.feature!=null || pressedBuilding!=null)){
                if(pointerBuilding.feature==null || (pressedBuilding!=null && pointerBuilding.feature!=pressedBuilding))
                    problem="Click a single building";
                else if(!RealRegion.Current.CanClear(pointerBuilding.feature,tiles))problem="Protected landmark";
                else brush.Add(hover);
            }
            else if(tool==10 && anchor>=0 && tiles[anchor].infill && hover!=anchor)
                problem="Click a single building";
            else if(ChooseType && targetSite!=null && hover==targetSite.slot){
                brush.Add(hover);price=Catalog.Price(Choice());
                if(price>wallet.Money)problem="Insufficient funds";
            }
            else if(tool!=0&&hover>=0){
                int a=anchor>=0?anchor:hover;
                int x0=a%N,z0=a/N,x1=hover%N,z1=hover/N;
                Tile choice=Choice();Kind k=choice.kind;
                void Add(int x,int z){
                    int i=Index(x,z);var t=tiles[i];
                    bool valid=tool==10?t.kind!=Kind.Empty:(t.land==Land.Plain||k==Kind.Road&&t.land==Land.Sea)&&t.kind==Kind.Empty;
                    if(valid&&Bay.Protected(i))valid=false;
                    if(RealRegion.Active){
                        // Never let the rectangular brush delete pooled map addresses.
                        if(t.mapped || (t.infill && !(tool==10 && pointerBuilding.lot==i && a==hover)))valid=false;
                        if(k!=Kind.Empty && RealRegion.Current.Reserved(i,tiles))valid=false;
                    }
                    if(valid&&k!=Kind.Road&&k!=Kind.Empty&&Curves.Reserved(tiles,i))valid=false;
                    if(valid){
                        brush.Add(i);
                        price+=Catalog.Price(choice)*(t.land==Land.Sea?5:1);
                        preview[i]=Palette(tool,174);
                    } else if(k!=Kind.Road||t.kind!=Kind.Road){
                        if(tool!=10 || !t.mapped && !t.infill)preview[i]=new Color32(255,85,68,150);
                        if(k==Kind.Road)problem="Clear the route first";
                    }
                }
                if(k==Kind.Road){
                    int dx=x1>=x0?1:-1,dz=z1>=z0?1:-1;
                    bool horizontal=Abs(x1-x0)>=Abs(z1-z0);
                    if(Input.GetKey(KeyCode.LeftShift))horizontal=!horizontal;
                    for(int x=x0;x!=x1+dx;x+=dx)Add(x,horizontal?z0:z1);
                    for(int z=horizontal?z0+dz:z0;z!=(horizontal?z1+dz:z1);z+=dz)Add(horizontal?x1:x0,z);
                }else if(Zoned(k)||tool==10){
                    for(int x=Min(x0,x1);x<=Max(x0,x1);x++)
                        for(int z=Min(z0,z1);z<=Max(z0,z1);z++)Add(x,z);
                }else Add(x1,z1);
                if(brush.Count==0)problem=Bay.Protected(hover)?"Protected landmark":tool==10?"Select a structure":"Needs a clear lot";
                if(price>0&&price>wallet.Money)problem="Insufficient funds";
                if(tool==10 && brush.Count==1 && problem==null && view.HasShape(brush[0],pointerBuilding))
                    preview[brush[0]]=surface[brush[0]];
                if(problem!=null)foreach(var id in brush)preview[id]=new Color32(255,88,70,163);
                if(problem==null && (k==Kind.Clinic||k==Kind.School||k==Kind.Park)){
                    int reach=Catalog.Radius(choice)+(wallet.Outreach&&k!=Kind.Park?5:0);
                    for(int z=Max(0,z1-reach);z<=Min(N-1,z1+reach);z++)
                    for(int x=Max(0,x1-reach);x<=Min(N-1,x1+reach);x++){
                        int i=Index(x,z);
                        if(i==hover || tiles[i].land!=Land.Plain || (x-x1)*(x-x1)+(z-z1)*(z-z1)>reach*reach)continue;
                        if(k!=Kind.Park && tiles[i].group!=tiles[hover].group)continue;
                        preview[i]=Palette(tool,60);
                    }
                }
            }
            Shader.SetGlobalFloat("_ShowGrid",tool==0?0:1);
            Shader.SetGlobalFloat("_InspectGround",RealRegion.Active && selected>=0 &&
                !view.HasShape(selected,inspectedBuilding) && layer==Layer.Natural?1:0);
            view.overlay.SetPixels32(preview);view.overlay.Apply(false);
        }
        void Commit(){
            if(problem!=null){Notify(problem);return;}
            if(tool==10 && pointerBuilding.feature!=null){ClearBuilding(pointerBuilding);return;}
            if(ChooseType && targetSite!=null){BuildHere(targetSite);return;}
            if(brush.Count==0)return;
            if(tool==10 && brush.Count==1 && tiles[brush[0]].infill){
                ClearReplacement(brush[0]);return;
            }
            Tile choice=Choice();Kind k=choice.kind;
            var edit=new Edit{price=price,street=k==Kind.Road};
            foreach(int i in brush){
                var old=tiles[i];edit.ids.Add(i);edit.before.Add(old);
                edit.street|=old.kind==Kind.Road;
                choice.land=old.land;
                choice.level=k==Kind.Empty||Zoned(k)?0:1;
                choice.build=Zoned(k)?0:Catalog.Duration(choice);
                tiles[i]=choice;
            }
            wallet.Money-=price;
            Record(edit);
            ApplyEdit(edit);
            PlayBuild();
            if(k!=Kind.Empty&&k!=Kind.Road && !tiles[edit.ids[0]].connected)
                Notify("Add a street within two lots for road access");
        }
        void UndoEdit(){
            if(history.Count==0){Notify("No recent construction");return;}
            var edit=history[history.Count-1];history.RemoveAt(history.Count-1);
            if(edit.railBefore!=null){UndoRail(edit);return;}
            if(edit.removal!=null || panel==Panel.Site || panel==Panel.ConfirmClear ||
               (selected>=0 && edit.ids.Contains(selected)))PickTool(0);
            if(edit.removal!=null){
                RealRegion.Current.SetSite(edit.removal,false);
                view.InvalidateSite(edit.removal);
            }
            for(int j=0;j<edit.ids.Count;j++)tiles[edit.ids[j]]=edit.before[j];
            if(edit.bus>=0){buses.Lines[edit.bus].stops=edit.stops;buses.Refresh();}
            wallet.Money+=edit.price;ApplyEdit(edit);Notify("Construction undone");
        }
        void ApplyEdit(Edit edit){
            if(edit.street){buses.Refresh();rail.Refresh();}
            sim.Refresh();view.Changed();if(edit.street||edit.bus>=0)traffic.Refresh();RefreshMap();
        }
        void RefreshMap(bool force=true){
            if(!force&&layer==Layer.Natural&&tool==0)return;
            for(int i=0;i<Count;i++){
                Tile t=tiles[i];
                overview[i]=t.kind==Kind.Road?Solid(0xd9e3d7):t.kind!=Kind.Empty?Palette((int)t.kind,255):
                    t.land==Land.Sea?Solid(0x25576e):t.land==Land.Ridge?Solid(0x466950):Solid(0x78a66b);
                bool empty=t.kind==Kind.Empty;
                if(layer==Layer.Natural||empty){surface[i]=default;continue;}
                if(layer==Layer.Zones){surface[i]=Palette((int)t.kind,163);continue;}
                if(layer==Layer.Traffic && t.kind!=Kind.Road){surface[i]=new Color32(37,49,64,114);continue;}
                float health=layer switch{
                    Layer.Traffic=>1-t.traffic*.01f,Layer.Power=>t.power?1:0,Layer.Water=>t.water?1:0,
                    Layer.Value=>t.value*.01f,Layer.Pollution=>1-t.pollution*.01f,
                    Layer.Health=>t.health?1:0,Layer.Education=>t.education?1:0,Layer.Parks=>t.park?1:0,_=>0
                };
                surface[i]=Color32.Lerp(new Color32(248,72,59,189),new Color32(56,217,144,170),health);
            }
            minimap.SetPixels32(overview);minimap.Apply(false);Preview();
        }

    }
}
