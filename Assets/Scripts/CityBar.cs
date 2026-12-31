using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Logical coordinates are shared by IMGUI, hit-testing and the player replay.
        // The minimum canvas is 1440 × 840. Keep room for design and cabin controls.
        bool compactHud=true;
        bool InteriorBar=>InsideView||tourPlan!=null||venueActive;
        bool CityBarVisible=>compactHud&&!Designing;
        const int RoadsMenu=1,ZoneMenu=2,ServicesMenu=3,TransitMenu=4,MoreMenu=7;
        const float BarHeight=56;
        float BarTop=>H-BarHeight;
        float RightStart=>W-538;
        float MetricsStart=>460;
        float MetricWidth=>(RightStart-MetricsStart-64)/3;
        Rect MetricKey(int index)=>R(MetricsStart+MetricWidth*index,BarTop+3,MetricWidth,BarHeight-6);
        Rect HistoryKey=>R(MetricKey(1).xMax-23,BarTop+4,22,48);
        Rect RateKey(int index)=>R(62+32*index,BarTop+9,31,38);
        Rect FastKey=>R(193,BarTop+7,49,42);
        Rect ProjectKey=>R(RightStart-63,BarTop+3,60,50);
        Rect DialKey(int i)=>R(246+52*i,BarTop+2,52,52);
        Rect BarKey(int index)=>R(RightStart+66*index,BarTop+3,65,50);
        static readonly int[][] BarGroups={new[]{0},new[]{1,CurveTool,12},new[]{2,3,(int)Kind.Offices,4},
            new[]{6,7,8,9,14,15,16},Array.Empty<int>(),new[]{5},new[]{10},Array.Empty<int>()};
        static readonly string[] BarNames={"Inspect","Roads","Zone","Services","Transit","Parks","Clear","All tools"};
        static readonly int[] BarIcons={0,1,21,9,40,5,10,48};
        static readonly string[] BarTips={"Select a building or a traveler   [0]","Roads, curves and parking   ·   Shift for last tool",
            "Draw lots   ·   Shift for more tools","Utilities and public services   ·   Shift for last tool","Buses, metro and regional trains",
            "Parks, public squares and events   [5]","Demolish   [B]","Find any tool or menu   ·   ⌘ K"};
        static readonly string[] TransitLabels={"Bus lines","Metro","Atlas rail","Bus depot"};
        static readonly int[] TransitIcons={33,38,40,33};
        static readonly string[] RateLabels={"","1×","3×","8×"};
        static readonly Color32 DeepHarbor=Solid(0x171c23,249),HoverHarbor=Solid(0x303740),Pearl=Solid(0xc4cbd1);
        readonly int[] lastTool={0,1,2,6,0,5,10,0};
        int demandFocus;
        float menuBegan;
        bool motion=true;
        bool highContrast,largerText;
        void InitBar(){
            compactHud=!Array.Exists(Environment.GetCommandLineArgs(),s=>s=="-classicHud")&&
                (diagnostic||PlayerPrefs.GetInt("HUD.CityBar",1)!=0);
            motion=diagnostic||PlayerPrefs.GetInt("HUD.Motion",1)!=0;
            highContrast=!diagnostic&&PlayerPrefs.GetInt("HUD.Contrast",0)!=0;
            largerText=!diagnostic&&PlayerPrefs.GetInt("HUD.LargeText",0)!=0;
        }
        void SwitchBar(){
            compactHud=!compactHud;dockMenu=-1;demandPinned=false;
            if(!diagnostic)PlayerPrefs.SetInt("HUD.CityBar",compactHud?1:0);
        }
        void Highlight(Rect r,bool on){
            SelectionMark(R(r.x+1,r.y+1,r.width-2,r.height-2),on);
        }
        bool BarButton(Rect r,int glyph,string title,bool on,string hint){
            Highlight(r,on);
            Icon(glyph,r.center.x,r.y+16,21,on?Mint:Pearl);
            Txt(R(r.x,r.y+28,r.width,19),title,12,on?Mint:Pearl,true,1);
            return Action(r,hint);
        }
        void ToggleMenu(int index){
            if(dockMenu==index){dockMenu=-1;return;}
            if(index==MoreMenu){OpenDirectory();return;}
            historyLine=-1;historyOffset=0;
            if(typing)ResetSearch();
            dockMenu=index;demandPinned=false;menuBegan=Time.unscaledTime;transitPage=0;
        }
        float DrawerShift=>motion&&!diagnostic?12*Pow(1-Clamp01((Time.unscaledTime-menuBegan)/.19f),3):0;
        int MenuCount(int menu)=>menu==MoreMenu?directoryItems.Length:menu==TransitMenu?TransitLabels.Length:BarGroups[menu].Length;
        Rect MenuCell(int menu,int i){
            if(menu==MoreMenu)return DirectoryCell(i);
            int columns=MenuCount(menu);
            float w=menu==TransitMenu?114:98;
            float left=Min(W-22-w*columns,BarKey(menu).center.x-w*columns*.5f);
            return R(left+(i%columns)*w,BarTop-82-66*((MenuCount(menu)-1)/columns-i/columns)+DrawerShift,w-3,62);
        }
        // Share actions with the directory without coupling them to its display order.
        static readonly string[][] drawerLinks={
            Array.Empty<string>(),new[]{"Edit lanes","Street furniture","Upgrade roads"},
            new[]{"Paint site","Follow a road","District rules","Saved codes"},
            new[]{"Departments","Map layers","Planting","Trace park","Terrain & water"}
        };
        void DrawerLinks(int menu,Rect a,Rect b){
            var links=drawerLinks[menu];
            float width=(b.xMax-a.x+3)/links.Length;
            for(int i=0;i<links.Length;i++){
                var item=DirectoryEntry(links[i]);
                string title=item.title switch{
                    "Street furniture"=>"Furniture","Upgrade roads"=>"Upgrade",
                    "Follow a road"=>"Follow road","District rules"=>"Districts",_=>item.title
                };
                if(DesignButton(R(a.x+width*i,a.y-43,width-4,36),title,item.description)){LaunchDirectoryItem(item);return;}
            }
        }
        int transitPage;
        readonly int[] linesWithStops=new int[Passengers.Services];
        int StopCount(int line)=>line<Passengers.M?buses.Lines[line].stops.Length:
            line<Passengers.S?metro.Lines[line-Passengers.M].stops.Length:rail.Lines[line-Passengers.S].stops.Length;

        void OpenLine(int line){
            Panel target=line<Passengers.M?Panel.Buses:line<Passengers.S?Panel.Metro:Panel.Rail;
            if(panel!=target)Open(target);else dockMenu=-1;
            if(target==Panel.Buses){busIndex=line;timetableLine=-1;busSettings=false;}
            else if(target==Panel.Metro){ChooseMetro(line-Passengers.M);railExpanded=true;}
            else{networkIndex=line-Passengers.S;railStation=0;railExpanded=true;FocusRail();}
            Preview();
        }

        // Work from the live boarding ledger. The same passenger may wait on
        // several legs of a trip, so compare individual stops, never sum riders.
        (int line,int stop,int count) PeakQueue(int only=-1){
            int network=-1,stop=-1,most=0;
            for(int i=only<0?0:only;i<(only<0?Passengers.Services:only+1);i++){
                var service=passengers.lines[i];
                if(service==null||service.stops.Length!=StopCount(i))continue;
                for(int j=0;j<service.waiting.Length;j++){
                    if(service.waiting[j]<=most)continue;
                    most=service.waiting[j];network=i;stop=j;
                }
            }
            return (network,stop,most);
        }
        void VisitQueue(int line,int stop){
            var service=passengers.lines[line];
            int tile=service.stops[stop];
            OpenLine(line);
            if(line<Passengers.M){timetableLine=busIndex;timetableStop=stop;}
            else if(line<Passengers.S){
                metroStation=stop;
                if(ParisOpen){
                    var route=metro.paris.routes[parisPage];
                    foreach(var run in route.runs)
                        if(run.line==railIndex&&stop<run.indices.Length)parisFirst=run.indices[stop]/8*8;
                }
            }else railStation=stop;
            goal=Grid.Pos(tile%Grid.N,tile/Grid.N);goalDistance=136;goalTilt=53;
            Notify(LineCode(line)+"   ·   Stop "+(stop+1)+"   ·   "+service.waiting[stop]+" waiting");
        }
        bool LiveQueueCard(float x,float y){
            var (line,stop,count)=PeakQueue();
            if(line<0)return false;
            var service=passengers.lines[line];
            int load=0;
            for(int i=0;i<service.fleet;i++)load+=service.load[i];
            int seats=service.seats*service.fleet;
            int cost=line<Passengers.M?buses.Lines[line].Cost:line<Passengers.S?
                metro.Lines[line-Passengers.M].Cost:rail.Lines[line-Passengers.S].Cost;
            LotCard(R(x-12,y-101,462,86));
            Txt(R(x,y-95,328,22),"LARGEST STOP QUEUE    /    "+LineCode(line),12,Gold,true);
            Txt(R(x,y-71,286,23),$"{count} waiting at stop {stop+1}",16,White,true);
            string fee=cost==0?"Preset service":Money(cost)+" / mo";
            Txt(R(x,y-46,315,23),$"{service.fleet} vehicles    ·    {load:N0} / {seats:N0} seats    ·    "+fee,13,Pearl);
            if(!PrimaryButton(R(x+318,y-77,114,38),"Visit stop  ›"))return false;
            VisitQueue(line,stop);return true;
        }

        // Match the detailed schedule views. Bus rider totals contain a
        // round trip, rail totals already count regular passengers.
        void TransitTable(Rect anchor){
            int count=0;
            for(int i=0;i<Passengers.Services;i++)
                if(StopCount(i)>0)linesWithStops[count++]=i;
            if(count==0){
                if(historyLine>=0){LineHistory(anchor);return;}
                for(int i=0;i<Passengers.Services;i++)if(HasRecord(i)){
                    if(Button(R(anchor.x,anchor.y-56,180,38),"Transit history"))historyLine=i;
                    break;
                }
                return;
            }
            const int pageSize=7;
            transitPage=Clamp(transitPage,0,(count-1)/pageSize);
            int first=transitPage*pageSize,last=Min(first+pageSize,count);
            float x=anchor.x-48,y=anchor.y-106-(last-first)*37;
            if(historyLine>=0){LineHistory(anchor);return;}
            if(LiveQueueCard(x,y))return;
            LotCard(R(x-12,y-6,462,87+(last-first)*37));
            Txt(R(x,y+1,139,37),"Transit lines",17,White,true);
            if(LotTab(R(x+137,y+3,104,31),"History",false,"Explore daily peaks and boardings")){
                historyLine=linesWithStops[first];return;
            }
            if(count>pageSize){
                Txt(R(x+260,y+2,90,33),$"{first+1}–{last} of {count}",13,Pearl,false,2);
                if(Button(R(x+360,y+3,33,31),"‹"))transitPage=first==0?(count-1)/pageSize:transitPage-1;
                if(Button(R(x+401,y+3,33,31),"›"))transitPage=last==count?0:transitPage+1;
            }
            y+=40;
            Txt(R(x+6,y,64,24),"Line",12,Pearl);
            Txt(R(x+82,y,125,24),"Service",12,Pearl);
            Txt(R(x+205,y,51,24),"Stops",12,Pearl,false,2);
            Txt(R(x+259,y,71,24),"Waiting",12,Pearl,false,2);
            Txt(R(x+332,y,97,24),"Regular riders",12,Pearl,false,2);
            y+=29;
            for(int i=first;i<last;i++,y+=37){
                int line=linesWithStops[i],waiting,riders;
                bool active,broken;
                string service;
                Color tint;
                if(line<Passengers.M){
                    var bus=buses.Lines[line];
                    active=bus.Active;broken=bus.Broken;tint=BusNetwork.Color(line);
                    waiting=bus.Waiting;riders=bus.Riders/2;
                    service=bus.Express?"Express":active?"Running":"Add stop";
                }else if(line<Passengers.S){
                    int index=line-Passengers.M;
                    var train=metro.Lines[index];tint=MetroNetwork.Color(index);
                    active=train.Active;broken=train.Broken;
                    waiting=train.Waiting;riders=sim.MetroRiders[index];
                    service=active?$"Every {train.Headway} min":"Add station";
                }else{
                    int index=line-Passengers.S;
                    var train=rail.Lines[index];tint=RailNetwork.Color(index);
                    active=train.Active;broken=train.Broken;
                    waiting=train.Waiting;riders=sim.RailRiders[index];
                    service=train.paused?"Suspended":active?$"Every {train.minutes} min":"Add station";
                }
                var r=R(x,y,437,36);
                Highlight(r,false);
                Fill(R(x+3,y+10,5,16),tint,2);
                Txt(R(x+17,y,60,36),LineCode(line),13,White,true);
                Txt(R(x+82,y,123,36),broken?"Missing street":service,13,broken?Rose:active?Mint:Gold,true);
                Txt(R(x+205,y,51,36),StopCount(line).ToString(),14,White,true,2);
                var waitCell=R(x+259,y,71,36);
                Txt(waitCell,waiting.ToString("N0"),14,waiting>0?Mint:White,true,2);
                if(waiting>0&&Action(waitCell,"Visit the busiest stop on this line")){
                    var peak=PeakQueue(line);
                    if(peak.stop>=0)VisitQueue(line,peak.stop);else OpenLine(line);
                    return;
                }
                Txt(R(x+332,y,97,36),riders.ToString("N0"),14,White,true,2);
                if(Action(R(x+332,y,97,36),"Daily history for this line")){historyLine=line;return;}
                if(Action(R(x,y,waiting>0?259:332,36),"Open stops and line controls")){OpenLine(line);return;}
            }
        }

        void ToolDrawer(int menu){
            int count=MenuCount(menu);
            var a=MenuCell(menu,0);var b=MenuCell(menu,count-1);
            if(menu==TransitMenu){
                TransitTable(a);
                if(dockMenu!=menu)return;
            }
            float extra=menu==TransitMenu?0:45;
            LotCard(R(a.x-10,a.y-9-extra,b.xMax-a.x+20,b.yMax-a.y+18+extra));
            if(extra>0){DrawerLinks(menu,a,b);if(dockMenu!=menu)return;}
            for(int i=0;i<count;i++){
                var r=MenuCell(menu,i);
                if(menu==TransitMenu){
                    if(BarButton(r,TransitIcons[i],i==1&&metro.paris!=null?"Paris rail":TransitLabels[i],panel==(i==0?Panel.Buses:i==1?Panel.Metro:Panel.Rail),
                        i==0?"Edit stops and watch buses   [V]":i==1?"Metro lines   [U]":i==3?"Store and dispatch the municipal fleet":"Subway and regional trains   [Y]")){
                        if(i==3)StartDepot();
                        else if(i==2){OpenRail();railExpanded=true;}
                        else {Open(i==0?Panel.Buses:Panel.Metro);if(i==1)railExpanded=true;}
                        return;
                    }
                }else{
                    int id=BarGroups[menu][i];
                    var tint=menu==ZoneMenu?ZoneTints[i]:Gold;
                    if(id==lastTool[menu])Fill(R(r.x+27,r.yMax-5,r.width-54,2),tint,1);
                    if(BarButton(r,ToolIcon(id),id==1?"Straight":Names[id],id==tool,
                        id==12?"Public parking and garages":id==CurveTool?"Draw a curve   [R]":Hints[id])){
                        PickTool(id);
                        if(menu==ZoneMenu)ZoneMode(0);
                        return;
                    }
                    if(menu==ZoneMenu)Fill(R(r.x+24,r.y+1,r.width-48,2),tint,1);
                }
            }
        }
        static readonly string[] BarNumbers=CreateBarRange();
        static string[] CreateBarRange(){
            var range=new string[101];
            for(int i=0;i<range.Length;i++)range[i]=i.ToString();
            return range;
        }
        (int pop,int mood,int day,int minute,int funds,int net) barState;
        string popText,moodText,timeText,fundText,netText;
        void UpdateMetrics(){
            var s=sim.Stats;
            int d=wallet.Day,minute=(int)(localTime*60);
            if(sim.Region!=null){
                s.Happiness=sim.Region.CombinedMood(s);
                s.Population+=sim.Region.population;
            }
            if(popText==null||barState.pop!=s.Population)popText=s.Population.ToString("N0");
            if(moodText==null||barState.mood!=s.Happiness)moodText="Residents  ·  "+s.Happiness+"%";
            if(timeText==null||barState.day!=d||barState.minute!=minute)
                timeText=$"{1+d%30} {Months[d/30%12]}   ·   "+ClockText(minute);
            if(fundText==null||barState.funds!=wallet.Money)fundText=Money(wallet.Money);
            if(netText==null||barState.net!=s.Net)netText=(s.Net>=0?"+":"")+Money(s.Net)+" / mo";
            barState=(s.Population,s.Happiness,d,minute,wallet.Money,s.Net);
        }
        void CityBar(){
            float y=BarTop;
            var bar=R(0,y,W,BarHeight);
            BlockInput(bar);
            Fill(R(0,y-4,W,4),Solid(0x061619,45));Fill(bar,DeepHarbor);
            Fill(R(0,y,W,1),Solid(0xffffff,45));
            Fill(R(0,H-2,W*(wallet.Day%30+localTime/24f)/30,2),Mint);
            if(!InteriorBar&&BarButton(R(5,y+3,55,50),34,"Maps",panel==Panel.Layers||layer!=Layer.Natural,"Minimap and layers   [Tab]"))Open(Panel.Layers);
            for(int i=0;i<4;i++){
                Rect r=RateKey(i);Highlight(r,rate==i);
                if(i==0)Icon(13,r.center.x,r.center.y,18,White);
                else Txt(r,RateLabels[i],14,rate==i?Mint:Pearl,true,1);
                if(Action(r,r.Contains(mouseUI)?SpeedHint(i):null))SetSpeed(i);
            }
            if(InteriorBar){VisitBar(y);return;}
            Highlight(FastKey,fastDays&&!StreetTime);
            Txt(FastKey,StreetTime?"Street":"Fast",12,fastDays?Mint:Pearl,true,1);
            if(Action(FastKey,StreetTime?"Leave street time":fastDays?"Restore daily clock":"Fast days   ·   Accelerate construction")){
                if(StreetTime){following=false;Close();fastDays=false;}else fastDays=!fastDays;
            }
            var s=sim.Stats;
            var pipeline=sim.Pipeline;
            for(int i=0;i<4;i++){
                var r=DialKey(i);
                int value=i==0?s.ResidentialDemand:i==1?s.CommercialDemand:i==2?s.OfficeDemand:s.IndustrialDemand;
                var tint=ZoneTints[i];
                string name=Names[BarGroups[ZoneMenu][i]];
                Highlight(r,demandPinned&&demandFocus==i);
                Icon(200,r.center.x,y+21,35,Line);
                if(value>0)Icon(100+Clamp(value,0,100),r.center.x,y+21,35,tint);
                int planned=pipeline.Dial(i);
                if(pipeline.projects>0&&planned!=value){
                    float angle=planned*.062831853f;
                    Fill(R(r.center.x+17*Sin(angle)-1.5f,y+19.5f-17*Cos(angle),3,3),White,1);
                }
                Txt(R(r.x,y+10,r.width,22),BarNumbers[Clamp(value,0,100)],12,White,true,1);
                Txt(R(r.x,y+33,r.width,18),name,11,Pearl,true,1);
                if(Action(r,r.Contains(mouseUI)?name+"   ·   "+value+"% demand"+(pipeline.projects>0?"   /   "+planned+"% at project capacity":"   /   View all groups"):null)){
                    finderKind=0;if(!demandPinned)supplyTab=false;
                    demandPinned=!demandPinned||demandFocus!=i;demandFocus=i;dockMenu=-1;
                    menuBegan=Time.unscaledTime;
                }
            }
            var cityMenu=MetricKey(1);
            cityMenu.xMax=HistoryKey.xMin;
            void Metric(int i,string main,string sub,Color ink){
                var r=i==1?cityMenu:MetricKey(i);
                Fill(R(r.x-1,y+10,1,36),Line);
                Highlight(r,false);
                Txt(R(r.x,i==0?y+10:y+5,r.width,25),main,main.Length>12?14:17,White,true,1);
                Txt(R(r.x,y+29,r.width,21),sub,12,ink,false,1);
            }
            UpdateMetrics();
            Metric(0,popText,moodText,barState.mood<50?Rose:Pearl);
            var badge=MetricKey(0);
            for(int i=0;i<5;i++)Icon(52,badge.center.x+(i-2)*12,y+7,11,i<wallet.Stars?Gold:Muted);
            Metric(1,city==UnionCityName?"SF - Google Earth":city,timeText,Pearl);
            Metric(2,fundText,netText,s.Net>=0?Mint:Rose);
            if(Action(MetricKey(0),"City scores   [C]     ·     Star goals   [G]"))Open(Panel.Census);
            Icon(70,HistoryKey.center.x,HistoryKey.center.y,16,HistoryKey.Contains(mouseUI)?Mint:Pearl);
            if(Action(HistoryKey,"City history   ·   Rewind the map")){OpenHistory();return;}
            if(Action(cityMenu,cityMenu.Contains(mouseUI)?$"{2026+wallet.Day/360}   ·   Day length and city menu   [Esc]":null))Open(Panel.City);
            if(Action(MetricKey(2),"Treasury, taxes and loans   [T]"))Open(Panel.Budget);
            if(!midnightPending){IndexProjects();UpdateBulletin();}
            if(dockMenu<0&&!demandPinned&&!InteriorBar)Bulletin();
            int n=building.Count+waiting.Count;
            Fill(R(ProjectKey.x-1,y+10,1,36),Line);
            if(BarButton(ProjectKey,35,"Projects",panel==Panel.Projects,ProjectKey.Contains(mouseUI)?$"{building.Count} building   ·   {waiting.Count} waiting   [J]":null))OpenProjects();
            if(n>0)Txt(R(ProjectKey.x+39,y+3,28,19),n>99?"99+":BarNumbers[n],10,Mint,true);
            for(int i=0;i<BarGroups.Length;i++){
                bool current=i==TransitMenu?panel==Panel.Buses||panel==Panel.Metro||panel==Panel.Rail:
                    Array.IndexOf(BarGroups[i],tool)>=0&&(tool!=0||panel==Panel.None);
                if(!BarButton(BarKey(i),BarIcons[i],BarNames[i],dockMenu<0?current:dockMenu==i,BarTips[i]))continue;
                if(i==ZoneMenu&&!current&&!Event.current.shift){
                    PickTool(lastTool[ZoneMenu]);ZoneMode(0);
                }else if(i==ZoneMenu)ToggleMenu(i);
                else if(i>=RoadsMenu&&i<=ServicesMenu&&Event.current.shift)PickTool(lastTool[i]);
                else if(BarGroups[i].Length==1)PickTool(current?0:BarGroups[i][0]);
                else ToggleMenu(i);
            }
            if(rate==0){
                var pause=R(W/2-49,13,98,27);Fill(pause,DeepHarbor,14);Icon(13,pause.x+16,pause.center.y,13,White);
                Txt(R(pause.x+20,13,70,27),"Paused",13,White,true,1);
            }
            if(RealRegion.Active){
                var info=R(9,y-29,199,24);
                Fill(info,Ink,6);Txt(info,"© OpenStreetMap  ·  Credits",12,White,false,1);
                if(Action(info,"Sources and attribution"))Open(Panel.Sources);
            }
            if(dockMenu==MoreMenu)return;
            if(dockMenu>=0)ToolDrawer(dockMenu);
            else if(demandPinned)DemandDrawer(15,y-482+DrawerShift,true);
            else if(layer!=Layer.Natural&&tool==0&&housingLayer==0&&detail<0)LayerLegend(y-9-(StreetInspector?68:0));
            else if(!ZoneCompact&&!reviewingRow&&tool!=0&&panel==Panel.None&&!ShowingFigures&&!showCodes){
                string msg=districtBrush&&Grid.Zoned((Kind)tool)?"Drag to paint district rules  ·  Undo reverses a stroke":pathMode?PathHint:sculpt?earthTool>=EarthTool.Pour?"Paint land or a road   ·   Unpause to run water":"Drag over open land   ·   Right-click cancels":tracingPark?"Trace a park   ·   Enter to close":GroundBrush?"Drag to plant  ·  Undo restores a stroke":tool==12?(placeDepot?"Place a bus depot beside a road":"Place public parking"):tool==CurveTool?CurveHint:tool==1?RoadHint:
                    FreeLot?"Street edge first  ·  Right-click undoes a corner":RowLots?(followRoad?"Drag along a road  ·  24 sites max  ·  Shift to measure":AutoSize?"Drag to divide a row":"Drag to repeat the same lot"):
                    Painting?"Drag a block to divide it into parcels":brushNext?"Choose a site to paint before buying":SingleLot&&AutoSize?"Click to fit a parcel  ·  Drag for exact size":SingleLot?"Click to place  ·  Drag to resize":Hints[tool];
                if(!quickZone&&Grid.Zoned((Kind)tool)&&!districtBrush&&!FreeLot&&!brushNext&&!studyingFront)
                    msg=FollowRoad?"Drag along a road  ·  Release to review  ·  Shift to measure":
                        Painting?"Drag a block  ·  Release to review lots":RowLots?"Drag a row  ·  Release to review lots":"Click or drag a street lot  ·  Adjust edges before buying";
                float w=Min(510,8*msg.Length+32);
                var hint=R(Min(W/2-w/2,UsesShelf?ShelfX-12-w:W-w-12),y-46-(RoadPreview?66:0),w,33);Fill(hint,DeepHarbor,16);Txt(hint,msg,13,White,true,1);
            }
        }
        void GridUsage(float x,float y,Layer type,int used,int capacity){
            var r=R(x,y,328,26);
            if(r.Contains(mouseUI))Fill(r,HoverHarbor,5);
            Txt(R(x+4,y,90,30),type==Layer.Power?"Electricity":type==Layer.Water?"Water":"Waste",13,Pearl,true);
            Fill(R(x+95,y+13,85,5),Recess,2);
            var tint=used>capacity?Rose:used>0&&(long)used*10>=9L*capacity?Gold:Mint;
            if(used>0)Fill(R(x+95,y+13,85*Clamp01(used/(float)Max(capacity,1)),5),tint,2);
            if(capacity>0)Fill(R(x+171,y+10,1.4f,11),Gold);
            Txt(R(x+181,y,142,30),$"{used:N0} / {capacity:N0}  ›",13,tint,true,2);
            ReadLimits();
            int target=bottleneck[(int)type];
            if(target>=0 && margin[(int)type]<=0)Fill(R(x+80,y+11,8,8),margin[(int)type]<0?Rose:Gold,4);
            if(Action(r,target>=0?"Go to the network with least spare supply":"View coverage on the map")){
                if(panel!=Panel.Layers)Open(Panel.Layers);
                demandPinned=false;extraLayers=false;layer=type;RefreshMap();
                if(target>=0)FocusLimit(target);
            }
        }
    }
}
