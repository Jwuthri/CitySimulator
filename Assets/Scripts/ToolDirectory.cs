using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Column order also determines keyboard navigation when browsing.
        readonly struct DirectoryItem {
            public readonly string title,description,shortcut,terms;
            public readonly Action<Mayor> run;
            public DirectoryItem(string title,string description,string shortcut,Action<Mayor> run,string aliases=""){
                this.title=title;this.description=description;this.shortcut=shortcut;this.run=run;
                terms=title+" "+description+" "+aliases;
            }
        }
        const int DirectoryRows=10;
        static readonly string[] directoryGroups={"City & people","Build & zone","Public services","Transport & maps","Game & camera"};
        static readonly int[] directoryIcons={46,2,9,40,11};
        static readonly DirectoryItem[] directoryItems={
            new("Overview","City highlights and places","",m=>{if(m.panel!=Panel.Overview)m.ShowOverview();}),
            new("Find people & places","Search names and addresses","⌘ F",m=>{m.PickTool(0);m.typing=m.focusSearch=true;},"buildings residents"),
            new("Residents","Jobs, families and journeys","P",m=>m.DirectoryPanel(Panel.People),"people citizens workers"),
            new("Housing","Home prices and finances","F",m=>m.DirectoryHousing(0),"rent property household assistance aid"),
            new("Budget","Taxes, loans and spending","T",m=>m.DirectoryBudget(),"treasury money policies"),
            new("Trends & reserves","Compare city accounts","",m=>{m.DirectoryBudget();m.showAccounts=true;},"finance graphs"),
            new("City scores","Population and happiness","C",m=>m.DirectoryReport(2),"statistics"),
            new("Goals","Stars and awards","G",m=>m.DirectoryReport(0)),
            new("Projects","Permits and construction","J",m=>{if(m.panel==Panel.Projects)m.Close();m.OpenProjects();},"waiting development"),
            new("Demand & supply","Growth and utility capacity","",m=>{m.PickTool(0);m.supplyTab=false;m.demandPinned=true;},"forecast"),
            new("Inspect","Select a building or traveler","0",m=>m.PickTool(0),"lot options paint site edit wings floor plan remodel"),
            new("Homes","Residential lots","2",m=>m.PickTool(2),"zone housing apartments"),
            new("Shops","Retail and commercial lots","3",m=>m.PickTool(3),"zone stores"),
            new("Offices","Office buildings","Shift 3",m=>m.PickTool((int)Kind.Offices),"zone"),
            new("Industry","Factories and workshops","4",m=>m.PickTool(4),"industrial zone"),
            new("Paint site","Choose a new lot to paint","",m=>m.StartZoneTool(0),"site brush parking grass paving"),
            new("Follow a road","Divide frontage into lots","",m=>m.StartZoneTool(1),"row street"),
            new("District rules","Paint building restrictions","",m=>m.StartZoneTool(2),"policy historic zoning"),
            new("Saved codes","Reuse neighborhood rules","",m=>m.StartZoneTool(3),"named presets districts"),
            new("Demolish","Select lots to clear","B",m=>m.PickTool(10),"remove bulldoze"),
            new("Departments","Funding and service costs","",m=>{m.DirectoryBudget();m.showDepartments=true;},"staff budget"),
            new("Power","Electricity plants","6",m=>m.PickTool(6)),
            new("Water","Water supply facilities","7",m=>m.PickTool(7)),
            new("Schools","Education and classrooms","8",m=>m.PickTool(8)),
            new("Health care","Clinics and hospitals","9",m=>m.PickTool(9),"medical"),
            new("Waste","Trash and recycling","",m=>m.PickTool(14),"garbage landfill"),
            new("Police","Police stations","",m=>m.PickTool(15),"crime"),
            new("Fire","Fire stations","",m=>m.PickTool(16)),
            new("Parks & venues","Plazas, paths, stadiums and events","5",m=>m.PickTool(5),"garden promenade paths gates fences"),
            new("Terrain & water","Sculpt hills, rivers and lakes","",m=>m.StartEarth(),"landscape level raise lower"),
            new("Draw roads","Streets and bridges","1",m=>m.StartStreetTool(0),"straight drag"),
            new("Curved roads","Draw a bend","R",m=>m.PickTool(CurveTool)),
            new("Edit lanes","Design individual lanes","",m=>m.StartStreetTool(1),"road traffic"),
            new("Street furniture","Benches, trees and lights","",m=>m.StartStreetTool(2),"sidewalk pavement lamps"),
            new("Public parking","Parking lots and garages","",m=>m.PickTool(12)),
            new("Bus lines","Stops, fares and timetables","V",m=>m.DirectoryPanel(Panel.Buses),"transit buses routes"),
            new("Bus depot","Place a municipal fleet yard","",m=>m.StartDepot()),
            new("Metro","Stations and line controls","U",m=>{m.DirectoryPanel(Panel.Metro);m.railExpanded=true;},"transit trains subway paris"),
            new("Regional rail","Subways and trains","Y",m=>{if(m.panel!=Panel.Rail)m.OpenRail();m.railExpanded=true;},"atlas transit"),
            new("Map layers","Traffic, coverage and jobs","Tab",m=>m.DirectoryMap(m.layer),"insights"),
            new("Street life","Follow a traveler","L",m=>{if(Event.current.shift)m.WatchJunction();else m.StreetTour();},"camera pedestrian"),
            new("Watch junction","Follow traffic at a crossing","Shift L",m=>m.WatchJunction(),"intersection camera"),
            new("Daylight","Change the time of day","N",m=>m.LightMode(),"night sun lighting"),
            new("Region view","Zoom out to the whole map","M",m=>m.Region(),"camera"),
            new("Undo","Reverse the last build","⌘ Z",m=>m.UndoEdit()),
            new("Save city","Save the current branch","⌘ S",m=>m.Save()),
            new("Load city","Review a saved game","F9",m=>m.Open(Panel.Load)),
            new("New city & maps","Choose a city or landscape","",m=>m.Open(Panel.New),"cities paris atlas"),
            new("Settings","Display, sound and controls","",m=>{m.Open(Panel.City);m.citySettings=true;},"preferences interface"),
            new("How to play","Controls and shortcuts","F1",m=>m.Open(Panel.Help),"help guide")
        };
        static readonly DirectoryItem[] directoryExtras={
            new("City Hall","Regional compact, ward votes and climate","",m=>m.OpenHall(),"campaign transit festivals climate district"),
            new("City history","Rewind the map and neighborhoods","",m=>m.OpenHistory(),"past timeline rewind years neighborhood story"),
            new("City charter","Seven-chapter campaign","",m=>m.OpenCharter(),"goals mayor"),
            new("Resident letters","Service requests and follow-up","",m=>m.OpenCharter(1),"complaints newspaper"),
            new("Family assets","Household wealth and inheritance","",m=>m.OpenCharter(2),"generations dynasty"),
            new("Visit construction","Find nearby active work","",m=>m.VisitWorks(),"construction equipment"),
            new("Upgrade roads","Resurface existing streets","",m=>m.StartStreetTool(3)),
            new("Planting","Brush trees and shrubs","",m=>{m.PickTool(5);m.designGarden=false;m.groundTool=PlantChoice.Tree;m.Cancel();}),
            new("Trace park","Draw a custom park boundary","",m=>m.TracePark(),"garden plaza"),
            new("Map insights","Jobs, travel time and noise","",m=>m.DirectoryMap(Layer.Employment)),
            new("Save branches","Manage alternate saves","",m=>m.OpenBranches()),
            new("Restore autosave","Review the last autosave","",m=>m.Open(Panel.Restore)),
            new("City menu","Save, load or quit","Esc",m=>m.Open(Panel.City)),
            new("Harbor tour","Follow a boat","K",m=>m.FollowVessel(),"ship"),
            new("Downtown","Center the camera","H",m=>m.Home()),
            new("Weather","Change the sky","Shift N",m=>m.NextSky()),
            new("Live Paris","Open the real maps picker","",m=>{m.mappedPicker=true;m.citySelection=8;m.Open(Panel.New);},"flights incidents"),
            new("Census","Population and city totals","",m=>m.DirectoryReport(3)),
            new("Headlines","Read the city news","",m=>m.DirectoryReport(1)),
            new("Businesses","Largest, growing and failing firms","",m=>m.OpenBusinesses(),"business directory companies shops chains bankrupt rivals jobs"),
            new("Bus timetable","Departures on the active line","",m=>m.DirectoryBus(true),"schedule times"),
            new("Bus service","Fares and frequency","",m=>m.DirectoryBus(false),"routes ticket"),
            new("Browse homes","Inspect an occupied property","",m=>m.VisitNextHome(false),"household budget"),
            new("Mixed-use homes","Find apartments with shops","",m=>m.VisitNextHome(true)),
            new("Home prices map","Compare property values","",m=>m.DirectoryHousing(1),"housing sales"),
            new("Rents map","Compare monthly rents","",m=>m.DirectoryHousing(2),"housing"),
            new("Housing stress map","Find households under pressure","",m=>m.DirectoryHousing(3),"housing affordability"),
            new("Search homes","Filter homes for sale or rent","",m=>m.ShowMarket(SearchPage),"housing property listings buy apartments"),
            new("Property sales","Review bids and sales","",m=>m.ShowMarket(SalesPage),"housing offers"),
            new("Housing trends","Prices, supply, credit and districts","",m=>m.ShowMarket(TrendsPage),"charts affordability vacancy"),
            new("Banks","Mortgage lending and foreclosures","",m=>m.ShowMarket(BanksPage),"loans rates housing"),
            new("Property owners","Landlords, funds and public homes","",m=>m.ShowMarket(OwnersPage),"housing investors"),
            new("Home builders","Developers and building sites","",m=>m.ShowMarket(BuildersPage),"construction housing"),
            new("Building permits","Approve or refuse new homes","",m=>m.ShowMarket(PlansPage),"planning plans refuse developers construction housing"),
            new("Housing policy","Property taxes, rent limits and grants","",m=>m.ShowMarket(PolicyPage),"rules subsidy"),
            new("Housing maps","Owners, empty homes and condition","",m=>m.ShowMarket(MapsPage),"overlay vacancy"),
            new("Neighborhoods","Stages, displacement and protests","",m=>m.ShowMarket(PlacesPage),"gentrification rent protest districts displacement")
        };
        static DirectoryItem DirectoryEntry(string title){
            foreach(var entry in directoryItems)if(entry.title==title)return entry;
            foreach(var entry in directoryExtras)if(entry.title==title)return entry;
            throw new ArgumentException("Unknown directory item "+title);
        }
        void DirectoryHousing(int overlay){
            DirectoryPanel(Panel.Housing);
            ShowMarket(0);suburbanMarket=false;housingLayer=overlay;RefreshMap();
        }
        void DirectoryPanel(Panel target){
            if(panel!=target)Open(target);
        }
        void DirectoryBudget(){
            DirectoryPanel(Panel.Budget);
            showAccounts=showDepartments=false;
        }
        void DirectoryReport(int tab){
            DirectoryPanel(tab==0?Panel.Goals:Panel.Census);reportTab=tab;
        }
        void DirectoryBus(bool times){
            DirectoryPanel(Panel.Buses);
            if(EditingRoute){Notify("Finish editing this route first");return;}
            compareBuses=false;busSettings=!times;timetableLine=-1;
            if(!times)return;
            var line=buses.Lines[busIndex];
            if(line.Active&&line.pattern!=null){timetableLine=busIndex;timetableStop=0;}
            else Notify("Select a running line to see departures");
        }
        void StartDepot(){
            PickTool(12);placeDepot=true;preferredSize[12]=new Vector2Int(2,2);Preview();
        }
        void StartStreetTool(int mode){
            PickTool(1);editLanes=mode==1;streetPalette=mode==2;resurface=mode==3;Preview();
        }
        void StartZoneTool(int mode){
            int kind=Grid.Zoned((Kind)tool)?tool:lastTool[ZoneMenu];
            PickTool(kind);paintLots=false;rowLots=followRoad=mode==1;
            brushNext=mode==0;districtBrush=mode>=2;eraseDistrict=false;
            if(mode==3)OpenCodes();
            Preview();
        }
        void DirectoryMap(Layer mode){
            if(panel!=Panel.Layers)Open(Panel.Layers);
            extraLayers=mode>=Layer.Employment;layer=mode;RefreshMap();
        }
        string toolQuery="";
        int directoryFocus;
        bool focusDirectory;
        GUIStyle directoryStyle;
        Rect DirectoryBounds=>R((W-1270)/2,(H-744)/2,1270,744);
        Rect DirectoryCell(int index){
            var r=DirectoryBounds;
            if(!string.IsNullOrWhiteSpace(toolQuery)&&directoryResults.Count<=DirectoryRows)
                return R(r.x+21,r.y+123+54*index,r.width-42,51);
            return R(r.x+21+247*(index/DirectoryRows),r.y+123+54*(index%DirectoryRows),240,51);
        }
        void OpenDirectory(){
            if(SearchExpanded)ResetSearch();
            moving=orbit=mayorEditing=false;
            dockMenu=MoreMenu;demandPinned=false;toolQuery="";directoryFocus=0;focusDirectory=true;
        }
        bool DirectoryKeys(){
            if(frozen||hideUI||InteriorBar||RegionActive||Designing)return false;
            bool shortcut=Input.GetKeyDown(KeyCode.K)&&(Input.GetKey(KeyCode.LeftCommand)||Input.GetKey(KeyCode.RightCommand)||
                Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl));
            if(dockMenu==MoreMenu){
                if(Input.GetKeyDown(KeyCode.Escape)||shortcut)dockMenu=-1;
                return true;
            }
            if(!typing&&!showCodes&&photoKeyDraft==null&&shortcut){
                OpenDirectory();return true;
            }
            return false;
        }
        void LaunchDirectoryItem(DirectoryItem item){
            dockMenu=-1;GUI.FocusControl(null);
            item.run(this);
        }
        readonly System.Collections.Generic.List<DirectoryItem> directoryResults=new();
        void FilterDirectory(){
            directoryResults.Clear();
            string[] words=toolQuery.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            void Match(DirectoryItem item){
                foreach(string word in words)if(item.terms.IndexOf(word,StringComparison.OrdinalIgnoreCase)<0)return;
                directoryResults.Add(item);
            }
            if(SelectedDesignAvailable){
                Match(new DirectoryItem("Paint site","Edit the selected building","",m=>m.OpenDesigner(true),"parking trees paving"));
                Match(new DirectoryItem("Edit wings","Resize the selected building","",m=>m.OpenDesigner(false),"floors"));
                Match(new DirectoryItem("Lot options","Improve the selected lot","",m=>m.BeginRenovation(),"remodel"));
                if(CanOpenFloor())Match(new DirectoryItem("Floor plan","Explore the selected building","O",m=>m.OpenPlan()));
            }
            foreach(var item in directoryItems)Match(item);
            foreach(var item in directoryExtras)Match(item);
            Match(new DirectoryItem("Shortcuts & audio","Keys, lessons and volume","",m=>m.OpenPreferences(),"controls music help hints"));
            {
                Match(new DirectoryItem("Walking tour","Explore the streets on foot","",m=>m.StartWalk(),"walk camera"));
                Match(new DirectoryItem("Local styles","Preview building finishes","",m=>m.OpenStyles(),"style packs architecture"));
            }
            if(sim.Region!=null){
                Match(new DirectoryItem("Suburban housing","Explore the regional market","",m=>{m.DirectoryHousing(0);m.suburbanMarket=true;}));
            }
            Match(new DirectoryItem("Promenades & fences","Draw public paths around parks","",m=>m.StartPath(),"walkways trails"));
            for(int i=1;i<Layers.Length;i++){
                var mode=(Layer)i;
                Match(new DirectoryItem(Layers[i]+" map",mode>=Layer.Employment?"View in map insights":"View city coverage","",m=>m.DirectoryMap(mode),"layers "+LayerHelp[i]));
            }
            // Stable ordering keeps selected-building actions ahead of placement tools.
            for(int i=1;i<directoryResults.Count;i++){
                var item=directoryResults[i];int j=i;
                while(j>0&&Rank(directoryResults[j-1])>Rank(item)){directoryResults[j]=directoryResults[j-1];j--;}
                directoryResults[j]=item;
            }
            int Rank(DirectoryItem item){
                if(item.title.StartsWith(toolQuery.Trim(),StringComparison.OrdinalIgnoreCase))return 0;
                return item.title.IndexOf(toolQuery.Trim(),StringComparison.OrdinalIgnoreCase)>=0?1:2;
            }
            directoryFocus=0;
        }
        bool SelectedDesignAvailable=>panel==Panel.Inspect&&CanEdit(selected)&&!Architecture.Outdoor(tiles[selected]);
        void ToolDirectory(){
            var box=DirectoryBounds;
            if(!string.IsNullOrWhiteSpace(toolQuery)&&directoryResults.Count<=DirectoryRows)
                box.height=143+54*directoryResults.Count;
            float x=box.x+22,y=box.y;
            var e=Event.current;
            BlockInput(R(0,0,W,H));
            Fill(R(0,0,W,H),Solid(0x050c15,143));
            Card(box,20);
            Txt(R(x+6,y+15,240,44),"All tools",26,White,true);
            Txt(R(x+146,y+23,135,29),"⌘ K",14,Muted,true);
            if(Sym(R(box.xMax-58,y+17,40,40),24,"Close")||
               (e.type==EventType.MouseDown&&!box.Contains(mouseUI))){
                dockMenu=-1;GUI.FocusControl(null);e.Use();return;
            }
            Rect field=R(x+254,y+16,518,44);
            Fill(field,Soft,10);Icon(47,field.x+22,field.center.y,19,Mint);
            directoryStyle??=new GUIStyle(GUI.skin.label){font=normal,fontSize=16,alignment=TextAnchor.MiddleLeft,clipping=TextClipping.Clip,wordWrap=false};
            directoryStyle.normal.textColor=White;
            bool enter=e.type==EventType.KeyDown&&(e.keyCode==KeyCode.Return||e.keyCode==KeyCode.KeypadEnter);
            int step=e.type==EventType.KeyDown?(e.keyCode==KeyCode.DownArrow?1:e.keyCode==KeyCode.UpArrow?-1:0):0;
            if(enter||step!=0)e.Use();
            GUI.SetNextControlName("tool-filter");
            string next=GUI.TextField(R(field.x+42,y+18,434,40),toolQuery,48,directoryStyle);
            if(focusDirectory){GUI.FocusControl("tool-filter");focusDirectory=false;}
            if(next.Length==0)Txt(R(field.x+46,y+18,420,40),"Find a tool, e.g. parking, taxes or traffic",15,Muted);
            else if(Sym(R(field.xMax-40,y+20,36,36),24,"Clear search")){next="";focusDirectory=true;}
            if(next!=toolQuery){toolQuery=next;FilterDirectory();}
            bool filtering=!string.IsNullOrWhiteSpace(toolQuery);
            int count=filtering?Min(directoryItems.Length,directoryResults.Count):directoryItems.Length;
            if(step!=0&&count>0)directoryFocus=(directoryFocus+step+count)%count;
            Txt(R(x+800,y+17,367,40),"↑ ↓   Choose       Return   Open       Esc   Close",14,Pearl);
            Fill(R(x,y+76,1226,1),Line);
            if(filtering){
                Txt(R(x+8,y+82,1050,34),count==0?"No tools found. Try a shorter name or clear the search.":directoryResults.Count>count?"Showing the first 50 matches. Type more to narrow the list.":count==1?"1 match":count+" matches",15,Mint,true);
            }else for(int c=0;c<directoryGroups.Length;c++){
                float left=x+247*c;
                Icon(directoryIcons[c],left+18,y+100,19,Mint);
                Txt(R(left+37,y+82,198,36),directoryGroups[c],16,Mint,true);
                if(c>0)Fill(R(left-5,y+92,1,562),Line);
            }
            for(int i=0;i<count;i++){
                var item=filtering?directoryResults[i]:directoryItems[i];
                Rect r=DirectoryCell(i);
                bool over=r.Contains(mouseUI),focused=i==directoryFocus;
                if(over||focused)Fill(r,over?Soft:Selected,7);
                if(focused)Fill(R(r.x,r.y+7,3,37),Mint,2);
                string shortcut=Shortcut(item.shortcut);
                float keys=shortcut.Length==0?0:52;
                if(filtering&&count<=DirectoryRows){
                    Txt(R(r.x+18,r.y+3,278,45),item.title,16,focused?Mint:White,true);
                    Txt(R(r.x+310,r.y+3,760,45),item.description,15,Pearl);
                    Txt(R(r.xMax-128,r.y+3,104,45),shortcut,14,Muted,true,2);
                }else{
                    Txt(R(r.x+12,r.y+3,r.width-22-keys,23),item.title,15,focused?Mint:White,true);
                    if(keys>0)Txt(R(r.xMax-62,r.y+3,50,23),shortcut,12,Pearl,true,2);
                    Txt(R(r.x+12,r.y+26,r.width-22,21),item.description,13,Muted);
                }
                if(Action(r)||enter&&focused){LaunchDirectoryItem(item);return;}
            }
            if(filtering)return;
            Fill(R(x,y+674,1226,1),Line);
            if(SelectedDesignAvailable){
                Txt(R(x+8,y+686,324,42),"Selected    ·    "+LotTitle(selected),16,Mint,true);
                if(DesignActions(x+350,y+688,tiles[selected])){dockMenu=-1;return;}
                if(CanOpenFloor()&&DesignButton(R(x+670,y+688,120,37),"Floor plan","Explore inside")){dockMenu=-1;OpenPlan();return;}
                if(traffic.Parking.Lot(selected)!=null&&DesignButton(R(x+804,y+688,120,37),"Parking","View parking use")){dockMenu=-1;ShowParking(selected);}
            }else{
                Txt(R(x+8,y+685,130,43),"More tools",15,Mint,true);
                for(int i=0;i<7;i++){
                    var item=directoryExtras[i];
                    if(DesignButton(R(x+137+i*156,y+688,149,37),item.title,item.description)){LaunchDirectoryItem(item);return;}
                }
            }
        }
    }
}
