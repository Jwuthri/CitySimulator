using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // A quick coverage check may temporarily replace an inspector or housing
        // view. Remember its source only until a different action is chosen.
        (Panel from,int lot,Layer overlay,int housing,int service,Layer prior,ProfilePage tab,BuildingStyle draft,bool savedView) beforeMap;
        int issueOrigin=-1;
        void RememberMapOrigin(){
            watchMap=false;
            returnToCards=ShowingCards;
            if(returnToCards)RememberCardCamera();
            issueOrigin=openIssues!=null&&panel==Panel.Inspect?selected:-1;
            beforeMap=(panel,selected,layer,housingLayer,detail,priorLayer,profile,draftStyle,compareStyle);
        }
        void DismissLayers(bool escape=false){
            var saved=beforeMap;
            Close();
            if(!compactHud){
                if(escape){layer=Layer.Natural;RefreshMap();}
                return;
            }
            layer=saved.overlay;
            if(saved.from==Panel.Housing){
                panel=Panel.Housing;housingLayer=saved.housing;
            }else if(saved.from==Panel.Inspect&&(uint)saved.lot<Count&&
                Footprint.Owner(tiles,saved.lot)==saved.lot&&tiles[saved.lot].kind!=Kind.Empty){
                InspectLot(saved.lot);
                if(panel==Panel.Inspect){
                    profile=saved.tab;cardsOpen=returnToCards;if(cardsOpen&&!showReports)serviceTab=-1;
                    if(returnToCards)ResumeCardCamera();
                    if(issueOrigin==selected&&profile==ProfilePage.Summary)RestoreIssue(selected);
                    if(profile==ProfilePage.Architecture){finishLot=selected;draftStyle=saved.draft;compareStyle=saved.savedView;RefreshFinish();}
                    if(saved.service>=0){
                        detail=saved.service;priorLayer=saved.prior;
                        serviceRevision=-1;ReadSource();
                    }
                }
            }
            RefreshMap();
        }

        static readonly Layer[] LayerOrder={
            Layer.Natural,Layer.Zones,Layer.Traffic,Layer.Value,
            Layer.Pollution,Layer.Parks,Layer.Power,Layer.Water,Layer.Health,Layer.Education,
            Layer.Waste,Layer.Police,Layer.Fire
        };
        static readonly int[] LayerIcons={34,21,1,6,7,20,4,9,8,5,49,50,51,2,4,20,1,21,9};
        static readonly string[] LayerHelp={
            "Choose a layer to explore the city.",
            "See how each lot is used.",
            "Find roads where traffic is queuing.",
            "Find homes without power.",
            "Find homes without water.",
            "Compare land values across the city.",
            "Find homes exposed to high pollution.",
            "Find homes outside clinic coverage.",
            "Find homes outside school coverage.",
            "Find homes beyond the reach of a park.",
            "Industry needs double waste collection.",
            "Patrols cover residents and jobs.",
            "Industry needs double fire protection.",
            "Working adults or filled positions.",
            "Work output per budgeted position.",
            "Savings plus equity less arrears.",
            "One-way journeys or inbound deliveries.",
            "Relative exposure from roads, rail and industry.",
            "Share gaining assets since settlement."
        };
        static readonly int[] ValueScale={0x8062ca,0x568ce6,0x36c5d3,0x5ae5a2,0xffdb64};
        static readonly int[] PollutionScale={0x54d5be,0xa5db76,0xffd35c,0xff884f,0xed416e};
        static readonly int[] TrafficScale={0x39ddab,0xa4df70,0xffc54a,0xff7747,0xf23862};
        static readonly int[] ResponseScale={0xff785e,0x42dec1,0xffd575};
        static readonly string[] ResponseLabels={"Shortfall","Covered","Station"};
        static readonly int[] CareScale={0xff785e,0x42dec1,0xffd575};
        static readonly string[] CareLabels={"Out of reach","In reach","Staff gap"};
        static readonly int[] ServiceScale={0xff785e,0x42dec1};
        static readonly int[] UseScale={0x94aebe,0x63dd98,0x57b5ff,0xffb452,0xb1da55,0xe381a0,0x6cdae3,0xb88bff};
        static readonly string[] Uses={"Road","Homes","Shops","Industry","Parks","Services","Parking","Offices"};
        static int UseIndex(Kind kind)=>kind==Kind.Offices?7:kind==Kind.Parking?6:Min(5,(int)kind-1);
        static int BandIndex(int score)=>Clamp(score/20,0,4);
        int[] LayerScale=>layer switch {
            Layer.Duration or Layer.Noise=>PollutionScale,
            Layer.Employment or Layer.Productivity or Layer.Wealth or Layer.Mobility=>ValueScale,
            Layer.Value=>ValueScale,Layer.Traffic=>TrafficScale,Layer.Pollution=>PollutionScale,
            Layer.Health or Layer.Education=>CareScale,Layer.Zones=>UseScale,Layer.Waste or Layer.Police or Layer.Fire=>ResponseScale,_=>ServiceScale
        };
        bool Covered(Tile t)=>CoveredBy(t,layer);
        static bool CoveredBy(Tile t,Layer mode)=>mode switch {
            Layer.Power=>t.power, Layer.Water=>t.water,Layer.Health=>t.health,
            Layer.Education=>t.education,Layer.Parks=>t.park,_=>false
        };
        // Addressed surfaces have a dedicated alpha range so the shader can
        // leave surrounding terrain neutral without another lookup texture.
        static Color32 MapColor(int rgb,Tile t)=>Solid(rgb,t.mapped||t.parcel.Active?(byte)236:(byte)218);
        Color32 ServiceColor(Tile t)=>ServiceColor(t,layer);
        static Color32 ServiceColor(Tile t,Layer mode){
            if(t.kind==Kind.Road||t.kind==Kind.Empty)return default;
            if(mode>=Layer.Waste){
                var kind=(Kind)((int)Kind.Waste+(mode-Layer.Waste));
                int demand=Catalog.ServiceDemand(t,kind);
                if(t.kind==kind)return MapColor(Catalog.ReadyCapacity(t)>0?ResponseScale[2]:ResponseScale[0],t);
                if(demand==0)return default;
                return MapColor(ServiceScale[t.coverage[mode-Layer.Waste]>=demand?1:0],t);
            }
            if((mode==Layer.Education&&t.kind==Kind.School || mode==Layer.Health&&t.kind==Kind.Clinic)
                && t.build==0 && t.jobs<Catalog.Posts(t))return MapColor(CareScale[2],t);
            if(mode==Layer.Value)return MapColor(ValueScale[BandIndex(t.value)],t);
            if(mode==Layer.Pollution)return MapColor(PollutionScale[BandIndex(t.pollution)],t);
            return MapColor(ServiceScale[CoveredBy(t,mode)?1:0],t);
        }

        Kind LayerService=>(Kind)((int)Kind.Waste+(layer-Layer.Waste));
        void ShowCoverage(Kind kind){
            Open(Panel.Layers);
            layer=Layer.Waste+(kind-Kind.Waste);
            RefreshMap();
        }

        int layerTarget=-1;
        string layerSummary;
        void SummarizeLayer(){
            if(layer==Layer.Traffic && housingLayer==0)return;
            layerTarget=-1;layerSummary=null;
            if(housingLayer!=0||layer==Layer.Natural||layer==Layer.Zones)return;
            if(layer>=Layer.Employment){MeasureInsight();return;}
            int homes=0,total=0,best=-1;
            if(layer>=Layer.Waste){
                int capacity=0,demand=0;
                for(int i=0;i<sim.OccupiedCount;i++){
                    int id=sim.OccupiedId(i);
                    ref var lot=ref tiles[id];
                    if(lot.lotParent!=0)continue;
                    if(lot.kind==LayerService)capacity+=Catalog.ReadyCapacity(lot);
                    int load=Catalog.ServiceDemand(lot,LayerService);
                    if(load==0)continue;
                    int served=lot.coverage[layer-Layer.Waste];
                    demand+=load;total+=served;
                    if(load-served>0 && load-served>best){best=load-served;layerTarget=id;}
                }
                layerSummary=$"{total:N0} / {demand:N0} served  ·  {capacity:N0} capacity";
                return;
            }
            for(int i=0;i<sim.OccupiedCount;i++){
                int id=sim.OccupiedId(i);
                ref var t=ref tiles[id];
                if(t.kind!=Kind.Homes||t.lotParent!=0||t.people<=0)continue;
                homes++;
                int score=layer==Layer.Value?t.value:layer==Layer.Pollution?t.pollution:Covered(t)?1:0;
                total+=score;
                int need=layer==Layer.Value?100-score:layer==Layer.Pollution?score:1-score;
                if(need>best && (need>0 || layer==Layer.Value)){best=need;layerTarget=id;}
            }
            if(homes==0){layerSummary="No occupied homes";return;}
            layerSummary=layer==Layer.Value?$"Residential average   {total/(float)homes:0.#} / 100":
                layer==Layer.Pollution?$"Average at homes   {total/(float)homes:0.#}%":
                $"{total*100f/homes:0.#}% of occupied homes covered";
        }

        float savedLayerTilt=40;
        void LayerSheet(){
            if(returnBlock>0&&(layer==Layer.Mobility||layer==Layer.Employment)&&Button(R(388,100,204,36),"Return to block "+returnBlock)){
                int number=returnBlock;returnBlock=0;
                bool employer=layer==Layer.Employment;int lot=workplaceAddress;
                DismissLayers();OpenProjects();accountTab=2;streetFocus=employer;
                blockPage=Mathf.Max(0,System.Array.FindIndex(wallet.rows,r=>r.number==number));
                if(employer)blockTitle=Mathf.Max(0,System.Array.IndexOf(wallet.rows[blockPage].lots,lot));
                return;
            }
            const float x=22,y=100,w=350;
            ReadLimits();
            Card(R(x,y,w,555));
            Icon(21,x+29,y+30,23,Mint);
            Txt(R(x+49,y+12,100,36),compactHud?"Map":"Map layers",17,White,true);
            if(Sym(R(x+w-48,y+12,35,35),24,"Hide layers   /   Tab")){DismissLayers();return;}
            Fill(R(x+17,y+57,w-34,1),Line);
            float top=y+66;
            bool azure=compactHud;
            if(azure&&LotTab(R(x+88,y+13,64,34),"Street",WatchOpen,"Watch addresses or view building form")&&!WatchOpen){OpenWatch(-1);return;}
            if(LotTab(R(x+156,y+13,55,34),"City",!WatchOpen&&!extraLayers,"Utilities, traffic and service coverage")){
                extraLayers=false;if(WatchOpen){watchMap=false;RefreshMap();}
            }
            if(LotTab(R(x+214,y+13,83,34),"Insights",!WatchOpen&&extraLayers,"Employment, mobility, noise and travel time")){
                extraLayers=true;if(WatchOpen){watchMap=false;RefreshMap();}
            }
            if(WatchOpen){StreetSheet(x,top);return;}
            if(extraLayers)InsightSheet(x,top);
            else for(int row=0;row<7;row++){
                if(row==0||row==2||row==3){
                    Txt(R(x+19,top,306,21),row==0?"CITY":row==2?"ENVIRONMENT":"UTILITIES & SERVICES",11,Muted,true);
                    top+=24;
                }
                for(int col=0;col<2 && 2*row+col<LayerOrder.Length;col++){
                    var mode=LayerOrder[2*row+col];
                    var r=R(x+16+col*163,top,155,38);
                    bool on=layer==mode;
                    SelectionMark(r,on);
                    Icon(LayerIcons[(int)mode],r.x+21,r.center.y,19,on?Mint:White);
                    Txt(R(r.x+40,r.y,114,r.height),Layers[(int)mode],14,on?Mint:White,true);
                    LayerGauge(mode,r);
                    if(Action(r,mode==Layer.Traffic?"Traffic   /   [Shift T]":null)&&!on){layer=mode;RefreshMap();}
                }
                top+=45;
            }
            if(layer==Layer.Value)ValueControls();
            if(!ParisNetworkLayer&&Utility(layer)&&bottleneck[(int)layer]>=0)NetworkCard(W-338,y,bottleneck[(int)layer],false);
            if(Care(layer))OutcomeCard(W-338,y,bottleneck[(int)layer]);
            Fill(R(x+17,y+459,w-34,1),Line);
            Txt(R(x+18,y+467,w-36,23),ParisNetworkLayer?"Hover over a line to inspect the flow.":TradeMap?"Hover over a business for its local reading.":layer==Layer.Mobility&&wageMap?"Share moving up a wage band over 3 months.":LayerHelp[(int)layer],13,White,true);
            bool above=goalTilt>=75;
            if(Button(R(x+16,y+500,155,38),above?"Angled view":"View from above",above)){
                if(!above)savedLayerTilt=goalTilt;
                goalTilt=above?savedLayerTilt:82;
            }
            if(ParisNetworkLayer){
                if(Button(R(x+179,y+500,155,38),"Find a line  ›"))ParisNearestLine();
            }else if(layerTarget>=0){
                string label=layer>=Layer.Employment?"Find outlier":layer==Layer.Value?"Lowest value":layer==Layer.Pollution?"Most polluted":layer==Layer.Traffic?(accidents>0?"Find accident":"Busiest road"):"Find a gap";
                if(Button(R(x+179,y+500,155,38),label+"  ›")){
                    FocusLimit(layerTarget);
                }
            }else if(Button(R(x+179,y+500,155,38),layer==Layer.Natural?"Done":"Clear layer")){
                if(layer==Layer.Natural)Close();else{layer=Layer.Natural;RefreshMap();}
            }
        }

        static readonly string[] ScoreLabels={"0–19","20–39","40–59","60–79","80–100"};
        static readonly string[] PercentLabels={"0–19%","20–39%","40–59%","60–79%","80–100%"};
        static readonly string[] CoverageLabels={"Not covered","Covered"};
        void LayerLegend(float bottom){
            if(ParisNetworkLayer){ParisNetworkLegend(bottom);return;}
            if(WatchOpen&&watchMode!=2){StreetLegend(bottom);return;}
            var colors=LayerScale;
            var labels=layer>=Layer.Employment?InsightLabels:colors==CareScale?CareLabels:colors==ResponseScale?ResponseLabels:layer==Layer.Zones?Uses:layer==Layer.Value?ScoreLabels:colors==ServiceScale?CoverageLabels:PercentLabels;
            if(layer==Layer.Value){
                if(holdNoise){colors=PollutionScale;labels=ScoreLabels;}
                else if(valueMode!=0)labels=valueMode==1?RankLabels:ChangeLabels;
            }
            float width=layer==Layer.Zones?576:488,x=(W-width)/2,y=bottom-93;
            if(layer==Layer.Traffic&&traffic?.gauge is RainGauge gauge){
                float top=y-(traffic.Conditions.HasFlood?130:84);
                Card(R(x,top,width,33),9);
                Txt(R(x+12,top,width-24,33),gauge.automatic?"Rain gauge  ·  "+gauge.Status:"Weather preset  ·  Live rain paused",13,
                    gauge.automatic&&gauge.Fresh?Mint:Muted,true);
            }
            if(layer==Layer.Traffic&&traffic?.Conditions.HasFlood==true&&traffic.rainStreets!=null){
                var water=traffic.Conditions;
                Card(R(x,y-92,width,41),10);
                Fill(R(x+13,y-78,14,14),Solid(0x348cfe),3);
                Txt(R(x+36,y-88,width-161,32),$"Flood detours  ·  {water.WetStreets:N0} tiles on foot  ·  {water.ClosedRoads:N0} by car",13,White,true);
                if(Button(R(x+width-116,y-87,109,31),"View flood")&&traffic.rainStreets.FindPool(out var pool,out var dir)){
                    Close();layer=Layer.Natural;RefreshMap();
                    LiveLook(pool+Vector3.up*.25f,14,Atan2(dir.x,dir.z)*Rad2Deg+6,16);
                    return;
                }
            }
            ObservationLegend(x,y,width);
            Card(R(x,y,width,82),14);
            Icon(LayerIcons[(int)layer],x+25,y+22,18,Mint);
            Txt(R(x+42,y+6,135,30),layer==Layer.Value?holdNoise?"Noise":valueModes[valueMode]:InsightName,15,White,true);
            string summary=layer==Layer.Traffic?$"{slowRoads*100f/Max(1,trafficRoads.Count):0.#}% congested  ·  {accidents} accidents":
                layerSummary??"Hover over a lot to see its use";
            if(layer==Layer.Value)summary=holdNoise?"Hold · estimated points at homes":ValueSummary();
            Txt(R(x+164,y+7,width-213,28),summary,13,Muted,true,2);
            if(Sym(R(x+width-40,y+6,30,29),24,"Clear layer   /   Esc")){
                watchMap=false;layer=Layer.Natural;RefreshMap();return;
            }
            float step=(width-30)/colors.Length;
            for(int i=0;i<colors.Length;i++){
                Fill(R(x+16+i*step,y+41,step-3,8),Solid(colors[i]),3);
                Txt(R(x+15+i*step,y+51,step,24),labels[i],12,White,true,1);
            }
        }

        Ray lastLayerRay;
        int lastLayerLot;
        float nextLayerPick;
        int LayerLot(Vector3 mouse){
            var ray=cam.ScreenPointToRay(mouse);
            if(!Input.GetMouseButtonDown(0) && !Input.GetMouseButtonUp(0) &&
               Time.unscaledTime<nextLayerPick && (lastLayerRay.direction-ray.direction).sqrMagnitude<.0004f)
                return lastLayerLot;
            nextLayerPick=Time.unscaledTime+.08f;
            lastLayerRay=ray;
            var none=default(StreetActor);
            lastLayerLot=Footprint.Owner(tiles,view.PickSurface(ray,Under(mouse,false),ref none,float.PositiveInfinity,roads:true));
            return lastLayerLot;
        }

        void LayerReadout(){
            if(ParisNetworkLayer)return;
            if(ObservationTip())return;
            if(hover<0 || layer==Layer.Natural || Event.current.type!=EventType.Repaint || OverHud(Input.mousePosition))return;
            var t=tiles[hover];
            if(t.kind==Kind.Empty || layer==Layer.Traffic && t.kind!=Kind.Road ||
                layer!=Layer.Traffic && layer!=Layer.Zones && layer!=Layer.Waste && t.kind==Kind.Road)return;
            int left=layer==Layer.Traffic?sim.CrashMinutes(hover,localTime*60):0;
            string value=layer switch{
                Layer.Waste when t.kind==Kind.Road=>(100-sim.Cleaning.Current(hover,localTime))+"% clean",
                Layer.Waste or Layer.Police or Layer.Fire=>t.kind==LayerService?Catalog.ReadyCapacity(t)+" capacity":
                    Catalog.ServiceDemand(t,LayerService)==0?"No demand":t.coverage[layer-Layer.Waste]+" / "+Catalog.ServiceDemand(t,LayerService),
                Layer.Value=>ValueReading(hover,t),Layer.Pollution=>t.pollution+"%",
                Layer.Traffic when traffic.Conditions.Flooded(hover,false)=>"Flood · detour",
                Layer.Traffic when traffic.Conditions.Flooded(hover,true)=>"Flood · walk detour",
                Layer.Traffic=>left>0
                    ? $"Crash · {left} min" : sim.Congestion(hover,localTime*60)+"%",
                Layer.Zones=>t.kind==Kind.Parking?"Parking":Names[(int)t.kind],
                _=>Covered(t)?"Covered":"Not covered"
            };
            string source=layer==Layer.Value?ValueSource(hover,t):Location(hover);
            if(layer>=Layer.Employment){
                if(!insights.TryGetValue(hover,out var metric))return;
                value=metric.Value(layer);source=metric.Note(layer,t);
                if(TradeMap){
                    var firm=sim.Report(hover);
                    int demand=sim.TradeDemand(hover);
                    value=firm.TradingState;
                    source=firm.Kind+"   ·   "+(demand<0?"Disconnected":demand+"% local demand");
                }
            }else if(layer==Layer.Power||layer==Layer.Water){
                Kind utility=layer==Layer.Power?Kind.Power:Kind.Water;
                sim.CapacityAt(hover,utility,out int used,out int supplied);
                source=t.group==0?"No road connection":$"Network   ·   {used:N0} / {supplied:N0} used";
            }else if(layer==Layer.Education&&educationView==2&&t.kind==Kind.Homes){
                source=LessonTip(hover);
            }else if(layer==Layer.Health||layer==Layer.Education||layer==Layer.Parks){
                int facility=sim.Provider(hover,layer==Layer.Health?Kind.Clinic:layer==Layer.Education?Kind.School:Kind.Park);
                source=facility<0?"No linked facility":"Nearby facility   ·   "+Location(facility);
                if(Care(layer)){
                    if(t.kind==(layer==Layer.Health?Kind.Clinic:Kind.School))facility=hover;
                    if(facility>=0){
                        var provider=tiles[facility];
                        source=$"{Location(facility)}   ·   {provider.jobs}/{Catalog.Posts(provider)} staff";
                    }
                }
            }else if(layer>=Layer.Waste){
                source=t.kind==Kind.Road?CleaningTime(hover):t.kind==LayerService?$"{t.jobs} staff   ·   {t.coverage[layer-Layer.Waste]:N0} units served":
                    layer==Layer.Waste?$"Missed   {Shortfall(t,LayerService):N0}   ·   Waiting   {t.refuse:N0}":
                    $"Shortfall   ·   {Shortfall(t,LayerService):N0} units";
            }else if(layer==Layer.Zones&&Zoned(t.kind)){
                sim.WaitingOn(hover,out int demand);
                source=Location(hover)+"   ·   "+demand+"% local demand";
            }else if(layer==Layer.Traffic)source=traffic.Conditions.Alert(hover)?.Label??(t.lanes==0?Catalog.Choice(Kind.Road,t.design):"Custom · "+LaneLayout.Cars(t.lanes)+" motor lanes")+"   ·   "+Catalog.RoadSpeed(t.design)+" km/h";
            float x=mouseUI.x+290>W?mouseUI.x-286:mouseUI.x+18,y=Clamp(mouseUI.y+18,93,H-226);
            Fill(R(x,y,268,Utility(layer)?90:65),Solid(0x0d2232,249),10);
            if(Utility(layer)){
                var room=new UtilityRoom(sim,t.group);
                Txt(R(x+14,y+56,245,24),$"+{room.Residents:N0} people · "+room.Constraint,12,room.Residents>0?White:Gold,true);
            }
            var swatch=surface[hover];swatch.a=255;
            Fill(R(x+13,y+13,12,12),swatch,4);
            Txt(R(x+34,y,104,38),layer==Layer.Value&&holdNoise?"Noise":InsightName,13,Muted,true);
            Txt(R(x+131,y,124,38),value,14,White,true,2);
            Txt(R(x+14,y+32,245,25),source,13,Mint,true);
        }
    }
}
