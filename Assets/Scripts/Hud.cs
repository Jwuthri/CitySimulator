using System;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Haven
{
    public sealed partial class Mayor
    {
        static Color32 Solid(int hex, byte alpha=255)=>Geo.C(hex,alpha);
        static readonly int[] Colors={0x74efde,0xdde9ef,0x78d69a,0x6bbaff,0xffc468,0x8ad78a,0xffd366,0x62d7fe,0xbbafff,0xff858a,0xff9374,0xc8a6ff,0xdde9ef,0xdde9ef,0xb2df77,0x75bcff,0xff8166};
        static Color32 Palette(int index,byte alpha=255)=>Solid(Colors[index],alpha);
        static string Signed(int val)=>(val>0?"+":"")+val.ToString("N0");
        static readonly Color32 Ink=Solid(0x171c23,244),Soft=Solid(0x303740),Muted=Solid(0xbac1c8),
            White=Solid(0xf7f5ee),Mint=Solid(0x8bdcc1),Line=Solid(0xffffff,31),Rose=Solid(0xff998c),Gold=Solid(0xecc889);
        static readonly string[] Layers={"Natural","Land use","Traffic","Power","Water","Land value","Pollution","Health care","Education","Park access","Waste","Police","Fire","Employment","Productivity","Net assets","Travel time","Noise index","Mobility"};
        static readonly string[] speeds={"Pause  /  [Space]","Normal speed","3× speed","8× speed"};
        static readonly string[] Hints={
            "Select a lot to inspect it. Drag to pan.",
            "Drag to draw · Trace back to shorten · Release to build",
            "Zone homes along a street. Each site needs a street edge.",
            "Drag to zone shops where people live.",
            "Drag to zone workshops. Leave a buffer around homes.",
            "Place four City parks in a 2 × 2 square for a fairground.",
            "Connect a power plant to the street network.",
            "Connect a water facility to the street network.",
            "Provide schools near family housing.",
            "Provide local health care.",
            "Drag over lots to clear them. Undo with ⌘Z.",
            "Drag to zone office jobs near housing.",null,null,
            "Collect waste from homes and workplaces.","Provide police patrols.","Provide fire protection."
        };
        Font normal,bold;
        GUIStyle label;
        Rect[] hits=new Rect[64];
        int hitCount;
        float scale,W,H;
        Vector2 mouseUI;
        string tip;
        void InitHud(){
            InitBar();
            showStreetNames=diagnostic||PlayerPrefs.GetInt(StreetNameKey,1)!=0;
            showSearch=!diagnostic&&PlayerPrefs.GetInt(SearchShortcutKey,0)!=0;
            normal=Resources.Load<Font>("Inter-Regular");
            bold=Resources.Load<Font>("Inter-SemiBold");
        }
        void DisposeHud(){Glyphs.Dispose();}
        bool OverHud(Vector3 p){
            var m=new Vector2(p.x,Screen.height-p.y)/Max(.1f,scale);
            for(int i=0;i<hitCount;i++)if(hits[i].Contains(m))return true;
            return false;
        }
        static Rect R(float x,float y,float w,float h)=>new Rect(x,y,w,h);
        void Fill(Rect r,Color c,float radius=0){
            if(Event.current.type!=EventType.Repaint)return;
            GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,c,0,radius);
        }
        void BlockInput(Rect r){
            if(hitCount==hits.Length)Array.Resize(ref hits,hits.Length*2);
            hits[hitCount++]=r;
        }
        void Card(Rect r,float round=16){
            if(auditPage!=null&&Event.current.type==EventType.Repaint)AuditCard(r);
            BlockInput(r);
            float radius=Min(10,round*.6f);
            Fill(R(r.x-1,r.y+2,r.width+2,r.height+2),Solid(0x070a10,46),radius+1);
            Fill(r,highContrast?Solid(0x09131a):Ink,radius);
            Outline(r,Solid(0xffffff,highContrast?(byte)118:(byte)30),radius);
        }
        void Outline(Rect r,Color c,float radius){
            if(Event.current.type==EventType.Repaint)
                GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,c,1,radius);
        }
        readonly GUIContent measuredLabel=new GUIContent();
        void Txt(Rect r,string s,float size,Color c,bool heavy=false,int align=0){
            if(Event.current.type!=EventType.Repaint)return;
            label.font=heavy?bold:normal;label.fontSize=RoundToInt(size);
            label.alignment=align==1?TextAnchor.MiddleCenter:align==2?TextAnchor.MiddleRight:TextAnchor.MiddleLeft;
            // Respect wrapped paragraphs. For variable-length values use the largest
            // fitting size, keeping the full text available on hover for long names.
            if(!string.IsNullOrEmpty(s)&&!label.wordWrap&&(largerText||s.Length*size>r.width)){
                measuredLabel.text=s;
                if(largerText&&size<20)label.fontSize+=2;
                var fits=label.CalcSize(measuredLabel);
                if(fits.x>r.width-2||fits.y>r.height){
                    label.fontSize=Max(Min(11,RoundToInt(size)),FloorToInt(label.fontSize*Min((r.width-2)/Max(1,fits.x),r.height/Max(1,fits.y))));
                    if(r.Contains(mouseUI)&&label.CalcSize(measuredLabel).x>r.width)tip=s;
                }
            }
            if(highContrast&&c.grayscale>.58f)c=Color.Lerp(c,Color.white,.26f);
            if(auditPage!=null)AuditText(r,s,align);
            label.normal.textColor=c;GUI.Label(r,s,label);
        }
        // Drawing a character for the first time can take 6 to 10 ms, for
        // example when the clock reaches a new digit. Prepare them all at once.
        // One font size is enough, because the sizes share their letter shapes.
        void CreateLabel(){
            label=new GUIStyle{clipping=TextClipping.Clip,richText=false};
            string letters="·–—…›éèêàâçîôûö°";
            for(char c=' ';c<='~';c++)letters+=c;
            measuredLabel.text=letters;
            foreach(var font in new[]{normal,bold}){label.font=font;label.CalcSize(measuredLabel);}
        }
        void Icon(int icon,float cx,float cy,float d,Color c){
            if(Event.current.type==EventType.Repaint)GUI.DrawTexture(R(cx-d/2,cy-d/2,d,d),Glyphs.Get(icon),ScaleMode.StretchToFill,true,0,c,0,0);
        }
        bool Action(Rect r,string hint=null){
            if(auditPage!=null&&Event.current.type==EventType.Repaint)AuditControl(r,hint);
            if(!r.Contains(mouseUI))return false;
            if(hint!=null)tip=ShortcutHint(hint);
            if(Event.current.type!=EventType.MouseDown||Event.current.button!=0)return false;
            Event.current.Use();Click();return true;
        }
        void ListRow(Rect r,bool selected=false,bool enabled=true){
            if(selected||enabled&&r.Contains(mouseUI))Fill(r,selected?Selected:Soft,6);
            if(selected)Fill(R(r.x,r.y+5,3,r.height-10),Mint,1);
            Fill(R(r.x+4,r.yMax-1,r.width-8,1),Line);
        }
        // A selected mode stays visible without giving it the weight of a command.
        void SelectionMark(Rect r,bool active){
            if(r.Contains(mouseUI))Fill(r,Soft,7);
            if(active)Fill(R(r.x+3,r.yMax-3,r.width-6,2),Mint,1);
            if(highContrast)Outline(r,active?Mint:Muted,6);
        }
        bool HudTab(Rect r,string title,bool active,string hint=null,int size=14){
            SelectionMark(r,active);
            Txt(r,title,size,active?Mint:r.Contains(mouseUI)?White:Muted,true,1);
            return Action(r,hint);
        }
        bool HudLink(Rect r,string title,Color tint){
            if(r.Contains(mouseUI))Fill(r,Soft,7);
            if(highContrast)Outline(r,Muted,6);
            Txt(r,title,14,tint,true,1);
            return Action(r);
        }
        bool Button(Rect r,string s,bool active)=>HudTab(r,s,active);
        bool Button(Rect r,string s)=>HudLink(r,s,White);
        bool PrimaryButton(Rect r,string s){
            Fill(r,r.Contains(mouseUI)?Solid(0xaaf1da):Mint,7);
            Txt(r,s,14,Ink,true,1);
            return Action(r);
        }
        bool Sym(Rect r,int icon,string hint,bool active=false){
            SelectionMark(r,active);
            Icon(icon,r.center.x,r.center.y,20,active?Mint:White);
            return Action(r,hint);
        }
        void RouteBadge(Rect r,string title,Color32 tint,bool active){
            tint.a=255;
            if(active||r.Contains(mouseUI))Fill(r,active?tint:Soft,r.height/2);
            if(!active)Fill(R(r.center.x-5,r.yMax-5,10,3),tint,1.5f);
            Txt(r,title,14,active?Ink:White,true,1);
        }
        void JourneyStrip()
        {
            Citizen c=default;
            bool transfer=panel==Panel.Street&&subjectVisible&&subject.Id>0;
            Ticket t=default;
            transfer=transfer&&sim.TryCitizen(subject.Id,out c)&&c.Transfer&&LiveRide(c,out t);
            if(!InsideView&&!transfer)return;
            float h=transfer&&InsideView?97:63;
            float y=InsideView?(CityBarVisible?BarTop:H)-h-24:149;
            Card(R(22,y,336,h));
            if(transfer){
                float width=c.LegCount==3?84:128;
                float gap=(304-c.LegCount*width)/(c.LegCount-1);
                for(int i=0;i<c.LegCount;i++){
                    int service=c.ServiceAt(t.back?c.LegCount-1-i:i);
                    float x=38+i*(width+gap);
                    bool active=t.leg==i;
                    Fill(R(x,y+14,width,34),active?Gold:Soft,5);
                    Txt(R(x,y+14,width,34),LineCode(service),15,active?Ink:White,true,1);
                    if(i+1<c.LegCount)Txt(R(x+width,y+14,gap,34),"→",17,Gold,true,1);
                }
                y+=35;
            }
            if(InsideView){
                Txt(R(39,y+13,172,36),"Q / E    Look around",14,White,true);
                Fill(R(203,y+22,1,18),Line);
                Txt(R(212,y+13,132,36),"F2    Hide UI",14,Mint,true,1);
            }
        }

        void OnGUI(){
            if(meshStudy!=null){StudyHud();return;}
            if(!tokyoProfiling){DrawMayorHud();return;}
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            DrawMayorHud();
            hudMs+=ProfileElapsed(start);
        }
        // Text boxes that the HUD draws outside search. Add new ones here, or
        // the filter below drops their key presses.
        bool FieldTyping=>MarketTyping||writingBrief||showCodes||panel==Panel.Branches;
        bool HudEvent(Event e)=>ZoneGesture(e)||findingPlace||dockMenu==MoreMenu||panel==Panel.Generate||FieldTyping||
            e.type==EventType.Repaint||e.type==EventType.MouseDown&&e.button==0;
        void DrawMayorHud(){
            if(loadStage!=null){LoadingSheet();return;}
            if(reviewActive){DrawReview();return;}
            // All controls use fixed rectangles. Synthetic QA clicks and
            // keystrokes use Layout to inject their events.
            var evt=Event.current;
            // Passive re-paints use yesterday's managed snapshot. Any click
            // must see the published day before inspecting or changing it.
            if(midnightPending && (evt.type==EventType.MouseDown || !PassiveCity))FinishMidnight();
            if(!quayLobby&&!QuaySimple&&!findingPlace&&leaveAction==null&&!onFoot&&!LiveViewer&&dockMenu!=MoreMenu&&MayorDeskInput(evt))return;
            // Captured zoning gestures must receive the release even when
            // the pointer moves away from a button or over the dock.
            if(!HudEvent(evt)&&!(diagnostic&&(hudTestClick.HasValue||testDirectoryKey!=null)&&evt.type==EventType.Layout)){
                if(typing&&SearchAvailable){
                    GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
                    DrawSearch();
                    GUI.matrix=Matrix4x4.identity;
                }
                return;
            }
            DrawCabin();DrawRoom();DrawFloor();
            if(venueActive&&Event.current.type==EventType.Repaint)venueStudio?.Draw();
            if(sim==null||hideUI)return;
            if(label==null)CreateLabel();
            scale=Min(Screen.width/1440f,Screen.height/840f);
            scale=Min(2.5f,scale);
            W=Screen.width/scale;H=Screen.height/scale;
            Event original=null;
            if(diagnostic&&testDirectoryKey!=null&&Event.current.type==EventType.Layout){
                original=new Event(Event.current);Event.current=testDirectoryKey;testDirectoryKey=null;
            }else if(diagnostic && hudTestClick.HasValue && Event.current.type==EventType.Layout){
                original=new Event(Event.current);
                Event.current=new Event{type=EventType.MouseDown,button=0,mousePosition=hudTestClick.Value*scale};
                hudTestClick=null;
            }
            mouseUI=diagnostic&&original==null?new Vector2(-100,-100):Event.current.mousePosition/scale;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            hitCount=0;tip=null;
            if(QuayHud()){
                GUI.matrix=Matrix4x4.identity;
                if(original!=null)Event.current=original;
                return;
            }
            if(findingPlace){
                if(liveParis?.map==true&&Event.current.type==EventType.Repaint)RegionTerrain();
                PlaceDialog();
                GUI.matrix=Matrix4x4.identity;
                if(original!=null)Event.current=original;
                return;
            }
            if(LiveViewer){
                LiveParisHud();
                GUI.matrix=Matrix4x4.identity;
                if(original!=null)Event.current=original;
                return;
            }
            if(leaveAction==null&&(rewind!=null||returning)){
                HistoryHud();
                GUI.matrix=Matrix4x4.identity;
                if(original!=null)Event.current=original;
                return;
            }
            if(leaveAction!=null||onFoot||panel==Panel.GraphicsOptions||panel==Panel.Styles||panel==Panel.Preferences){
                if(leaveAction!=null){Fill(R(0,0,W,H),Solid(0x051624,151));LeaveSheet();}
                else if(onFoot)WalkHud();
                else if(panel==Panel.GraphicsOptions)GraphicsSheet();
                else if(panel==Panel.Styles)StyleSheet();
                else{Fill(R(0,0,W,H),Solid(0x051624,135));PreferenceSheet();}
                GUI.matrix=Matrix4x4.identity;
                if(original!=null)Event.current=original;
                return;
            }
            if(panel==Panel.Garden){
                GardenHud();GUI.matrix=Matrix4x4.identity;
                if(original!=null)Event.current=original;
                return;
            }
            if(RegionActive){
                RegionHud();
                GUI.matrix=Matrix4x4.identity;
                if(original!=null)Event.current=original;
                return;
            }
            if(!frozen&&dockMenu==MoreMenu){
                ToolDirectory();
                GUI.matrix=Matrix4x4.identity;
                if(original!=null)Event.current=original;
                return;
            }
            if(!frozen){
                TraceOverlay();
                if(layer==Layer.Value&&!WatchOpen&&housingLayer==0&&tool==0)HatchValues();
                if(CityBarVisible&&!InteriorBar&&dockMenu<0&&!demandPinned&&!Designing)StreetWorkOutlines();
                if(EditingRoute)RouteOverlay();
                if((tool==1||tool==CurveTool)&&roadConflicts.Count>0)ConflictOutlines();
                if(DrawingRoad&&blockedRoadCell>=0&&Event.current.type==EventType.Repaint){
                    var center=Grid.Pos(blockedRoadCell%Grid.N,blockedRoadCell/Grid.N);
                    center.y+=CityGrade.Rise(center);
                    var p=cam.WorldToScreenPoint(center);
                    if(p.z>0){
                        var mark=R(p.x/scale-12,H-p.y/scale-12,24,24);
                        Fill(mark,Ink,12);Outline(mark,Rose,12);Txt(mark,"×",19,Rose,true,1);
                    }
                }
                if(Designing)DrawHandles();else if(!InsideView){ServicePins();StreetLabel();}
                if(SearchAvailable){SearchPins();DrawSearch();}
                if(PlaceButtonVisible){PlacePin();PlaceControls();}
                bool bar=CityBarVisible;
                if(bar)CityBar();else Header();
                ParisBar();QuayReturn();
                if(!Designing&&!InteriorBar)ComparisonReturn();
                StarCelebration();
                EventNotice();
                if(tourPlan==null&&!venueActive)JourneyStrip();
                if(!Designing&&!InsideView){
                    if(!bar){
                        Dock();Navigation();Demand();
                        StreetButton();ProjectButton();
                    }else if(panel==Panel.Layers&&dockMenu<0&&!demandPinned)Navigation();
                }
                bool drawer=bar&&!InteriorBar&&(dockMenu>=0||demandPinned);
                if(venueActive)VenueBar();
                else if(tourPlan!=null)FloorSheet();
                else if(panel!=Panel.None&&!drawer)Sidebar();
                if(!drawer&&!reviewingRow){
                    if(FreeLot)CornerHandles();
                    if(ZoneCompact)SurveyHover();
                }
                if(!drawer&&ChooseType&&panel!=Panel.Layers){Picker();CompareCandidate();}
                if(!drawer&&(tool==1||tool==CurveTool)&&panel==Panel.None)RoadPicker();
                if(!drawer&&Catalog.Response((Kind)tool)&&panel==Panel.None)CoverageCard();
                if(bar&&!InteriorBar&&!drawer&&panel==Panel.None&&tool!=0){
                    ContextKey();
                    if(!Grid.Zoned((Kind)tool))SupplyCard();
                }
                if(bar&&!InteriorBar&&!drawer&&!profileNoPins){
                    long start=tokyoProfiling?System.Diagnostics.Stopwatch.GetTimestamp():0;
                    ProblemPins();ProtestPins();
                    if(tokyoProfiling)pinsMs+=ProfileElapsed(start);
                }
                if(residentTab>=0)ParisProfile();
                if(!Designing&&!InteriorBar&&!profileNoNames){
                    long start=tokyoProfiling?System.Diagnostics.Stopwatch.GetTimestamp():0;
                    StreetNames();
                    if(tokyoProfiling)namesMs+=ProfileElapsed(start);
                }
                if(bar&&!InteriorBar&&!drawer&&!Designing){if(!SimpleCard&&!ComparingJobs){StreetContext();ServiceDesk();}StreetTasks();ResumeJobButton();}
                if(!ZoneCompact&&!reviewingRow&&!EditingRoute&&(tool!=0||panel==Panel.Buses||panel==Panel.Metro&&!ParisOpen)&&hover>=0&&(!OverHud(Input.mousePosition)||diagnostic&&SingleLot&&earth.grades.ContainsKey(hover))){
                    string hint=districtBrush&&Grid.Zoned((Kind)tool)?problem??($"{brush.Count} sites   ·   "+(eraseDistrict?"Remove district rules":"Apply district rules")):subdivision.Count>0&&!FollowRoad?problem??PlotSummary():FreeLot?ShapeHint():FollowRoad||singleBend?FrontHint():SingleLot?SizeHint():problem??(panel==Panel.Metro?RailHint():panel==Panel.Buses?(Array.IndexOf(buses.Lines[busIndex].stops,hover)>=0?"Remove stop":"Add stop   $250"):tool==CurveTool&&bend<0?CurveHint:tool==10?"Clear "+brush.Count+" lots":("$"+price.ToString("N0")+(brush.Count>1?"   /   "+brush.Count+" lots":"")));
                    if(tool==1 && problem==null && brush.Count>0){
                        string count=streetQuote.count==1?"tile":"tiles";
                        int metres=streetQuote.metres;
                        hint=$"{streetQuote.count} {count}   ·   {metres} m   ·   ${price:N0}";
                    }
                    if(PlacingItem)hint=problem??ItemHint;
                    if(SamplingRoad)hint="Copy lanes";
                    bool train=panel==Panel.Metro&&pointedTrain>=0;
                    if(train)hint="Inspect "+MetroNetwork.Name(pointedTrain)+"   /   Shift to edit station";
                    float tw=Max(92,hint.Length*8.1f+25);
                    var pointer=mouseUI;
                    if(diagnostic){
                        var pixel=cam.WorldToScreenPoint(Grid.Pos(hover%Grid.N,hover/Grid.N));
                        pointer=new Vector2(pixel.x,Screen.height-pixel.y)/scale;
                    }
                    Rect r=R(Clamp(pointer.x+20,12,W-tw-10),Clamp(pointer.y+22,90,H-156),tw,34);
                    if(UsesShelf && r.Overlaps(ShelfBounds)){
                        r.x=Max(10,ShelfX-tw-9);
                        if(FollowRoad)r.y=Clamp(pointer.y+58,90,H-156);
                    }
                    // Keep the live quote clear of the open drawers, including
                    // the zoning forecast, map legend and furniture palette.
                    for(int i=0;i<hitCount;i++){
                        Rect card=hits[i];
                        if(card.x>=W*.5f&&r.Overlaps(card))r.x=Max(10,card.x-tw-9);
                    }
                    bool quoted=!districtBrush&&Grid.Zoned((Kind)tool)&&!drawer&&quote.sites>0&&problem==null&&!FreeLot&&!studyingFront;
                    if(ShowingFigures&&r.Overlaps(FigureBounds)){
                        r.y=FigureBounds.y-r.height-10;
                        r.x=Max(10,Min(r.x,ShelfX-tw-10));
                    }
                    if(!quoted || frontageStop!=null || SingleLot){
                        Fill(r,Ink,14);Txt(r,hint,14,problem!=null&&!train?Rose:Mint,true,1);
                        if(problem==null&&SingleLot&&!singleBend&&previewLot.Area==1&&earth.grades.ContainsKey(hover)
                           &&Terrace(previewLot,Choice(),out var terrace)==null)DrawTerrace(r,terrace);
                    }
                }
                if(!drawer&&panel==Panel.None){
                    DrawLesson();
                    LetterPin();
                    if(PassiveCity&&anchor<0&&firstPoint<0&&!moving&&!orbit&&!hideUI&&!performanceVisible)ReviewNotice();
                }
                if(ParisPlaying&&!drawer&&!InteriorBar&&!Designing)ParisGameBar(liveParis);
                if(sim.mobility!=null&&!drawer&&!InteriorBar&&!Designing&&!LiveViewer&&panel==Panel.None&&tool==0&&!SearchExpanded&&!RegionActive)
                    ParisEventHud(sim.mobility);
                if(tip!=null){
                    label.font=bold;label.fontSize=largerText?15:13;
                    measuredLabel.text=tip;
                    float w=Clamp(Ceil(label.CalcSize(measuredLabel).x)+32,88,575);
                    label.wordWrap=true;
                    float h=Max(36,Ceil(label.CalcHeight(measuredLabel,w-28))+16);
                    float top=mouseUI.y<h+30?mouseUI.y+20:mouseUI.y-h-17;
                    var r=R(Clamp(mouseUI.x-w*.5f,12,W-w-12),Clamp(top,12,(bar?BarTop:H)-h-8),w,h);
                    Fill(r,Ink,10);Txt(R(r.x+14,r.y+6,w-28,h-12),tip,label.fontSize,White,true,1);
                    label.wordWrap=false;
                }
                if(Time.unscaledTime<noticeEnd){
                    float w=Min(W-32,Max(180,notice.Length*8+36));
                    Rect r=R((W-w)*.5f,bar?48:99,w,40);
                    Fill(r,Ink,20);Txt(r,notice,14,White,true,1);
                }
            }else{
                Fill(R(0,0,W,H),Solid(0x051624,135));
                if(preparing!=0){
                    var box=R((W-412)/2,(H-114)/2,412,114);
                    Card(box);Txt(R(box.x,box.y+20,412,40),"Loading "+Regions[preparing-5],23,White,true,1);
                    Txt(R(box.x,box.y+60,412,28),"Building the city and its transit network…",14,Mint,true,1);
                }else Modal();
            }
            if(performanceVisible&&!frozen)DrawPerformance();
            if(ShowingMayorDesk)DrawMayorDesk();
            GUI.matrix=Matrix4x4.identity;
            if(original!=null)Event.current=original;
        }

        string SpeedHint(int index){
            if(index==0 || StreetTime || NearStreet)return speeds[index];
            if(fastDays)return speeds[index]+"   ·   "+(index==1?"1 day":Rates[index]+" days")+" per second";
            int seconds=dayMinutes*60/Rates[index];
            return speeds[index]+"   ·   "+(seconds<60?seconds+" sec":(seconds/60f).ToString("0.#")+" min")+" per day";
        }

        void Header(){
            Card(R(22,18,W-44,60));
            Icon(46,53,48,33,Gold);
            Txt(R(83,24,128,25),city==UnionCityName?"SF - Google Earth":city,city==UnionCityName?13:city.Length>11?15:18,White,true);
            int d=wallet.Day;
            Txt(R(84,48,130,21),$"{1+d%30:00} {Months[d/30%12]} {2026+d/360}",12,Muted);
            Icon(12,217,48,15,Muted);
            Icon(70,190,58,15,Muted);
            if(Action(R(179,47,22,22),"City history   ·   Rewind the map")){OpenHistory();return;}
            if(Action(R(22,18,210,60),"City menu  /  Esc"))Open(Panel.City);
            Fill(R(236,33,1,30),Line);
            for(int i=0;i<=3;i++){
                var key=R(247+36*i,32,33,32);
                if(Sym(key,13+i,key.Contains(mouseUI)?SpeedHint(i):speeds[i],rate==i))SetSpeed(i);
            }
            if(panel!=Panel.Layers&&!ChooseType){
                bool close=StreetZoom;
                var r=R(22,88,ClockWidth,38);
                Card(r,11);
                var clockRect=R(24,88,70,38);
                Txt(clockRect,ClockText((int)(localTime*60)),15,White,true,1);
                if(Action(clockRect,"Day length at 1×   ·   "+dayMinutes+" min   /   Change"))Open(Panel.City);
                if(close){
                    var pace=R(94,88,84,38);
                    Txt(pace,fastDays?"City time":"Street pace",13,Muted,false,1);
                    if(!fastDays&&pace.Contains(mouseUI))tip="Zoom out to return to city time";
                }
                float left=close?184:96;
                Fill(R(left,98,1,18),Line);
                var toggle=R(left+1,88,113,38);
                bool fast=fastDays&&!StreetTime;
                Txt(R(left+10,88,StreetTime?94:74,38),StreetTime?"Street time":"Fast days",13,fast?Gold:White,false,1);
                if(!StreetTime){
                    Fill(R(left+85,101,21,12),fast?Gold:Solid(0x535c67),6);
                    Fill(R(left+(fast?96:87),103,8,8),fast?Ink:White,4);
                }
                if(Action(toggle,StreetTime?"Close street view for city time":fastDays?"Return to the daily clock":"Fast forward construction and the calendar")){
                    if(StreetTime){following=false;Close();fastDays=false;}
                    else fastDays=!fastDays;
                }
            }
            QuickMenu();
            var s=sim.Stats;
            float x=W-530;
            void Metric(float left,float width,string top,string bottom,Color sub){
                Fill(R(x+left,33,1,30),Line);
                Txt(R(x+left+20,24,width-25,25),top,top.Length>12?14:17,White,true);
                Txt(R(x+left+20,48,width-25,21),bottom,12,sub);
            }
            Metric(0,183,"$"+wallet.Money.ToString("N0"),(s.Net>=0?"+$":"−$")+Abs(s.Net).ToString("N0")+" / mo",s.Net>=0?Mint:Rose);
            Metric(183,147,(s.Population+(sim.Region?.population??0)).ToString("N0"),"Residents",Muted);
            if(sim.Region!=null)s.Happiness=sim.Region.CombinedMood(s);
            Metric(330,127,s.Happiness+"%","Happiness",Muted);
            Icon(18,x+421,37,17,s.Happiness<50?Rose:Mint);
            if(Action(R(x,18,183,60),"Treasury & taxes  /  T"))Open(Panel.Budget);
            if(Action(R(x+184,18,265,60),"Open city statistics  /  C"))Open(Panel.Census);
            if(Sym(R(x+458,29,38,38),25,"How to play  /  F1"))Open(Panel.Help);
        }
        float ClockWidth=>StreetZoom?298:210;
        // Single-entry groups act immediately. The others open a second row.
        static readonly int[][] DockGroups={
            new[]{0},new[]{1,CurveTool,12},new[]{2,3,(int)Kind.Offices,4,5},new[]{6,7,8,9,14,15,16},new[]{10}
        };
        static readonly string[] DockTitles={"Inspect","Roads","Zoning","Services","Demolish"};
        static readonly int[] DockIcons={0,1,21,7,10};
        static readonly Color32 Selected=Solid(0x29443f,250);
        static readonly Color32[] ZoneTints={Mint,Solid(0x65bffa),Solid(0xc8a6ff),Solid(0xffc75f),Solid(0x89da86)};
        int dockMenu=-1;

        static int ToolIcon(int i)=>i==CurveTool?32:i==12?42:Catalog.Response((Kind)i)?49+i-(int)Kind.Waste:i;
        bool DockKey(Rect r,int icon,string title,bool active,string hint,bool sub=false,int zone=-1){
            SelectionMark(r,active);
            Color tint=active?Mint:White;
            float cx=r.center.x;
            if(sub){
                Icon(icon,cx,r.y+19,22,tint);
                Txt(R(r.x,r.y+32,r.width,21),title,13,tint,true,1);
            }else{
                float left=cx-(title.Length*7+29)*.5f;
                Icon(icon,left+10,r.center.y,21,active?Mint:Muted);
                Txt(R(left+26,r.y,r.xMax-left-27,r.height),title,14,tint,true);
            }
            if(zone>=0){
                float w=zone==0?35:28;
                Fill(R(cx-w/2,r.yMax-13,w,3),ZoneTints[zone],2);
            }
            return Action(r,hint);
        }
        bool resurface;
        static readonly int[] RoadOptions={0,Catalog.Avenue,Catalog.OneWay,Catalog.Pedestrian,5,2,1,4};
        string RoadHint=>diagonal&&hover>=0&&anchor>=0?
            $"{(Atan2(hover%Grid.N-anchor%Grid.N,hover/Grid.N-anchor/Grid.N)*Rad2Deg+360)%360:0}°  ·  {streetQuote.metres:0} m  ·  ${price}  ·  ${streetQuote.upkeep}/mo  ·  "+(tiles[hover].kind==Kind.Road?"Join street":"Grid"):SamplingRoad?"Select the street to copy":PlacingItem?"Click a sidewalk bay   ·   One item per click":editLanes?"Drag along the street   ·   Arrows follow your stroke":design[1]==Catalog.OneWay
            ? (reverseRoad?"Drag from destination to start":"Drag in the direction of travel")
            : resurface?"Drag along a street or click a curve to upgrade":straightOnly?"Drag a line · Shift for a corner · Option disables snapping":Hints[1];

        float RoadX=>CityBarVisible?38:278;
        const float RoadY=150;
        Rect RoadTypeRect(int row)=>row<4?R(RoadX,RoadY+116+row*46,346,42):
            R(RoadX+88*(row-4),RoadY+326,82,34);
        void RoadPicker(){
            float x=RoadX,y=RoadY;
            LotCard(R(x-16,y-14,378,612));
            Icon(1,x+13,y+17,24,Gold);
            Txt(R(x+36,y,174,34),"Street designer",20,White,true);
            if(LotTab(R(x+205,y,97,34),"Furniture",streetPalette,"Choose a pavement treatment")){
                streetPalette=!streetPalette;singleItem=false;Preview();
            }
            if(Sym(R(x+310,y,36,34),24,"Cancel construction")){PickTool(0);return;}
            if(Button(R(x,y+44,82,34),"Draw",tool==1&&!resurface&&!straightOnly))PickTool(1);
            if(Button(R(x+88,y+44,82,34),"Straight",tool==1&&!resurface&&straightOnly)){PickTool(1);straightOnly=true;}
            if(Button(R(x+176,y+44,82,34),"Curve",tool==CurveTool))PickTool(CurveTool);
            if(Button(R(x+264,y+44,82,34),"Upgrade",resurface)){PickTool(1);resurface=true;Preview();}
            if(singleItem){ItemInstructions(x,y);StreetPalette();return;}
            if(editLanes){LaneEditor(x,y);StreetEstimate(x,y+505);if(streetPalette)StreetPalette();return;}
            if(LotTab(R(x,y+85,131,28),"Edit lanes   ›",false,"Design the four lanes independently")){
                editLanes=true;streetPalette=false;Preview();return;
            }
            Txt(R(x+142,y+91,64,20),"KM/H",11,Muted,true,1);
            Txt(R(x+206,y+91,72,20),"CAR FLOW",11,Muted,true,1);
            Txt(R(x+278,y+91,59,20),"PER 16 M",11,Muted,true,2);
            for(int row=0;row<RoadOptions.Length;row++){
                int d=RoadOptions[row];
                bool active=design[1]==d;
                string label=d==0?"Two-lane":Catalog.Choice(Kind.Road,d);
                if(row>=4){
                    if(Button(RoadTypeRect(row),label,active)){design[1]=d;Preview();}
                    continue;
                }
                var r=RoadTypeRect(row);
                SelectionMark(r,active);
                float v=r.y+10;
                var color=Streets.SurfaceColor(d);color.a=255;
                Fill(R(x+9,v,41,22),color,3);
                if(d==Catalog.Avenue){
                    Fill(R(x+9,v+8,41,6),Mint,1);
                    for(int j=0;j<3;j++)Fill(R(x+13+13*j,v+8,6,6),Selected,3);
                }else if(d==Catalog.OneWay)Txt(R(x+9,v-3,41,26),reverseRoad?"←":"→",21,White,true,1);
                else if(d==Catalog.Pedestrian){
                    for(int j=0;j<4;j++)Fill(R(x+14+9*j,v+3,5,16),White,1);
                }else for(int j=0;j<3;j++)Fill(R(x+12+13*j,v+10,9,2),Gold);
                Txt(R(x+58,r.y,94,42),label,15,active?Mint:White,true);
                Txt(R(x+142,r.y,64,42),Catalog.RoadSpeed(d).ToString(),14,White,true,1);
                Txt(R(x+206,r.y,72,42),d==Catalog.Pedestrian?"None":Catalog.RoadFlow(d)+"%",14,active?Mint:Muted,true,1);
                Txt(R(x+278,r.y,59,42),"$"+Catalog.RoadCost(d),15,Gold,true,2);
                if(Action(r,d==Catalog.Pedestrian?"Walking speed  ·  Closed to motor vehicles":"Capacity compared with a two-lane street")){
                    design[1]=d;Preview();
                }
            }
            Txt(R(x+5,y+301,328,21),"MORE DESIGNS",11,Muted,true);
            int chosen=design[1];
            Fill(R(x,y+373,346,1),Line);
            if(EdgeOptions){
                Txt(R(x+4,y+383,73,30),"Edges",14,White,true);
                for(byte i=0;i<3;i++)
                    if(Button(R(x+74+92*i,y+383,88,30),i==0?"Auto":i==Streets.Trees?"Trees":"Parking",edgeChoice==i)){
                        edgeChoice=i;Preview();
                    }
            }else if(chosen==Catalog.OneWay){
                Txt(R(x+4,y+383,233,30),reverseRoad?"End to start   ·   Free reversal":"Start to end   ·   Free reversal",14,White,true);
                if(Button(R(x+245,y+383,101,30),"Reverse",reverseRoad)){reverseRoad=!reverseRoad;Preview();}
            }else Txt(R(x+4,y+383,336,30),chosen==Catalog.Pedestrian?"Walkways keep lot access. Move bus stops first.":
                Catalog.RoadSpeed(chosen)+" km/h   ·   "+Catalog.RoadFlow(chosen)+"% flow   ·   $"+Catalog.RoadCost(chosen)+" / 16 m",14,White);
            StreetSection(x,y+425,chosen);
            StreetEstimate(x,y+505);
            if(streetPalette)StreetPalette();
        }

        void Dock(){
            if(dockMenu==MoreMenu)return;
            float x=W/2-290,y=H-82;
            Card(R(x-6,y,592,60),16);
            for(int g=0;g<DockGroups.Length;g++){
                int[] items=DockGroups[g];
                bool expands=items.Length>1;
                bool current=Array.IndexOf(items,tool)>=0;
                bool active=dockMenu>=0?dockMenu==g:current;
                float left=x+116*g;
                string title=current&&expands&&dockMenu<0?Names[tool]:DockTitles[g];
                int icon=current&&expands&&dockMenu<0?ToolIcon(tool):DockIcons[g];
                if(DockKey(R(left+1,y+7,114,46),icon,title,active,
                    expands?null:g==0?"Inspect  [0]":"Bulldoze  [B]")){
                    if(expands)dockMenu=dockMenu==g?-1:g;
                    else PickTool(current?0:items[0]);
                }
            }
            if(dockMenu>=0){
                var items=DockGroups[dockMenu];
                float width=84*items.Length;
                float center=W/2+(dockMenu-2)*116;
                float left=Clamp(center-width/2,W/2-290,W/2+290-width);
                Card(R(left-6,y-92,width+12,80),17);
                for(int j=0;j<items.Length;j++){
                    int i=items[j];
                    string hint=Catalog.Response((Kind)i)?Hints[i]:i==12?"Public parking lots and garages":Names[i]+"  ["+(i==CurveTool?"R":i==(int)Kind.Offices?"Shift+3":i.ToString())+"]"+(i==1||i==CurveTool?"    $"+Catalog.RoadCost(design[1])+" per lot":"");
                    if(j>0)Fill(R(left+84*j,y-77,1,37),Line);
                    if(DockKey(R(left+84*j+1,y-87,82,70),ToolIcon(i),i==1?"Draw":Names[i],tool==i,hint,true,dockMenu==2?j:-1))
                        PickTool(tool==i?0:i);
                }
                return;
            }
            if(layer!=Layer.Natural && tool==0 && housingLayer==0 && detail<0){
                LayerLegend(y);
            }else if(tool!=0){
                string msg=pathMode?PathHint:sculpt?"Drag to sculpt   ·   Release to apply   ·   ⌘Z to undo":tracingPark?"Draw the boundary    /    Enter to close":GroundBrush?"Drag across open land to paint":tool==1?RoadHint:tool==CurveTool?CurveHint+"     /     Right-click to restart":tool==12?"Place a public parking lot or garage":RowLots?"Drag along a street to divide the frontage":brushNext?"Choose a site  ·  Paint the plan  ·  Confirm to buy":SingleLot?"Click to place  ·  Drag corners to size one building  ·  Up to 6 × 6":Hints[tool];
                float w=Min(680,msg.Length*7.5f+44);
                float left=(W-w)/2;
                if(tool==1||tool==CurveTool){
                    left=Max(left,RoadX+372);
                    w=Min(w,W-392-left);
                }
                var r=R(left,y-49,w,38);Fill(r,Ink,10);Txt(r,msg,13,White,true,1);
            }
        }
        bool demandPinned;
        void Demand(){
            if(panel!=Panel.None && panel!=Panel.Layers)return;
            var s=sim.Stats;
            float x=W-382,y=H-126;
            var bounds=R(x,y,360,104);
            bool hot=bounds.Contains(mouseUI);
            bool show=(hot||demandPinned) && dockMenu<0 && panel==Panel.None;
            LotCard(bounds);
            Txt(R(x+15,y+6,156,23),"ZONE DEMAND",11,Muted,true);
            Txt(R(x+174,y+6,170,23),demandPinned?"Hide groups":"View 9 groups",12,show?Gold:Mint,true,2);
            var kinds=DockGroups[2];
            for(int i=0;i<4;i++){
                float left=x+15+85*i;
                int value=i==0?s.ResidentialDemand:i==1?s.CommercialDemand:i==2?s.OfficeDemand:s.IndustrialDemand;
                var tint=ZoneTints[i];
                Icon(kinds[i],left+9,y+44,17,tint);
                Txt(R(left+22,y+31,57,26),Names[kinds[i]],12,White,true);
                Txt(R(left,y+54,74,27),value+"%",18,tint,true);
                Fill(R(left,y+86,74,5),Recess,3);
                if(value>0)Fill(R(left,y+86,74*value/100f,5),tint,3);
            }
            if(Action(bounds)){
                if(panel==Panel.Layers)Open(Panel.Census);
                else demandPinned=!demandPinned;
                return;
            }
            if(!show)return;
            DemandDrawer(UsesShelf?22:W-443,H-516,false);
        }
        void DemandDrawer(float x,float y,bool interactive){
            var s=sim.Stats;
            var kinds=DockGroups[2];
            if(interactive&&finderKind!=0&&!supplyTab){SiteResults(x,y);return;}
            LotCard(R(x,y,interactive&&!supplyTab?445:360,interactive?455:378));
            Txt(R(x+16,y+10,interactive?159:214,31),interactive&&supplyTab?"Supply gap":"Demand by group",17,White,true);
            if(interactive&&LotTab(R(x+174,y+10,71,30),supplyTab?"Groups":"Supply",supplyTab))supplyTab=!supplyTab;
            if(LotTab(R(x+245,y+10,97,30),"City stats")){Open(Panel.Census);return;}
            if(interactive&&supplyTab){SupplyComparison(x,y,sim.Pipeline);return;}
            var groups=s.Groups;
            var summary=R(x+16,y+43,193,22);
            Txt(summary,groups.Count==0?"Citywide":$"{groups.Count:N0} groups  ·  Spend {groups.Spending}%",12,Muted,true);
            if(groups.Count>0 && summary.Contains(mouseUI))
                tip=$"Opening budgets   ·   {groups.People:N0} residents   ·   Low {groups.Residents.x:N0}   /   Middle {groups.Residents.y:N0}   /   High {groups.Residents.z:N0}   ·   100% is normal spending";
            Txt(R(x+181,y+43,84,22),"Demand",12,Muted,true,2);
            Txt(R(x+263,y+43,79,22),"Daily Δ",12,Muted,true,2);
            var now=s.Demand;var was=sim.PreviousDemand;var pipeline=sim.Pipeline;int segment=0;
            float row=y+69;
            void Group(int index,string name,int value,int previous,bool first=false){
                var tint=ZoneTints[index];
                if(interactive){
                    int group=index==0?(name=="Low"?1:name=="Middle"?2:3):name=="Basic"?0:3;
                    if(LotTab(R(x+354,row+1,81,28),"Find sites",false)){
                        FindSites(kinds[index],group,name);
                        return;
                    }
                    var r=R(x+10,row,340,30);
                    if(r.Contains(mouseUI)||index==demandFocus)Fill(r,r.Contains(mouseUI)?HoverHarbor:Selected,5);
                    if(Action(r,"Zone "+Names[kinds[index]]+"   ·   "+name)){
                        int id=kinds[index];
                        tier[id]=group;
                        lotSettings[id].bands=(byte)(tier[id]==0?3:0);
                        PickTool(id);
                    }
                }
                if(first){
                    Fill(R(x+16,row,326,1),Line);
                    Icon(kinds[index],x+25,row+16,17,tint);
                    Txt(R(x+41,row,72,32),Names[kinds[index]],13,tint,true);
                }
                Txt(R(x+118,row,77,32),name,13,White);
                Fill(R(x+198,row+15,31,4),Recess,2);
                if(value>0)Fill(R(x+198,row+15,31*value/100f,4),tint,2);
                int forecast=pipeline.Group(segment++);
                if(pipeline.projects>0)Fill(R(x+197+31*forecast/100f,row+11,2,12),White,1);
                Txt(R(x+229,row,51,32),value+"%",14,White,true,2);
                int delta=value-previous;
                Txt(R(x+284,row,54,32),delta==0?"–":Signed(delta),14,delta>0?Mint:delta<0?Rose:Muted,true,2);
                row+=30;
            }
            Group(0,"Low",now.Homes.x,was.Homes.x,true);
            Group(0,"Middle",now.Homes.y,was.Homes.y);
            Group(0,"High",now.Homes.z,was.Homes.z);
            Group(1,"Basic",now.Shops.x,was.Shops.x,true);
            Group(1,"Advanced",now.Shops.y,was.Shops.y);
            Group(2,"Basic",now.Offices.x,was.Offices.x,true);
            Group(2,"Advanced",now.Offices.y,was.Offices.y);
            Group(3,"Basic",now.Industry.x,was.Industry.x,true);
            Group(3,"Advanced",now.Industry.y,was.Industry.y);
            Txt(R(x+16,row+4,329,24),pipeline.projects==0?"Daily change in points   ·   No projects building":$"White mark   ·   {pipeline.projects} projects at full occupancy",12,Muted);
            if(interactive){
                GridUsage(x+16,row+26,Layer.Power,s.PowerUsed,s.PowerCapacity);
                GridUsage(x+16,row+53,Layer.Water,s.WaterUsed,s.WaterCapacity);
                GridUsage(x+16,row+80,Layer.Waste,pipeline.demand,pipeline.capacity);
                if(R(x+16,row+80,328,26).Contains(mouseUI))tip=$"Waste   ·   {pipeline.served:N0} covered   ·   {pipeline.backlog:N0} waiting for collection";
            }
        }
        void Navigation(){
            float x=22,y=CityBarVisible?Max(663,BarTop-151):H-134;
            Card(R(x,y,176,112),17);
            Rect map=R(x+6,y+6,164,100);
            GUI.DrawTexture(map,minimap,ScaleMode.StretchToFill,true,0,Color.white,0,5);
            if(SearchAvailable&&results.Count>0)SearchOverview(map);
            var p=map.min+new Vector2(focus.x/(16*Grid.N)*map.width,(1-focus.z/(16*Grid.N))*map.height);
            p.x=Clamp(p.x,map.x+5,map.xMax-5);p.y=Clamp(p.y,map.y+5,map.yMax-5);
            var matrix=GUI.matrix;
            GUIUtility.RotateAroundPivot(angle,p);
            Icon(27,p.x,p.y,18,White);
            GUI.matrix=matrix;
            Fill(R(x+9,y+70,25,33),Ink,7);
            Txt(R(x+9,y+71,25,14),"N",10,White,true,1);
            Icon(27,x+21.5f,y+93,14,White);
            var info=R(x+144,y+80,23,23);
            if(RealRegion.Active){
                Fill(info,info.Contains(mouseUI)?Soft:Ink,12);
                Txt(info,"i",15,White,true,1);
                if(Action(info,"Map sources and credits"))Open(Panel.Sources);
            }
            if((!RealRegion.Active||!info.Contains(mouseUI))&&Action(map,"Click to move the camera")){
                goal=new Vector3((mouseUI.x-map.x)/map.width*Grid.N*16,7,(map.yMax-mouseUI.y)/map.height*Grid.N*16);
                if(goalDistance>1750){goalDistance=480;goalTilt=42;}
            }
            x+=185;
            float row=CityBarVisible?35:42,top=CityBarVisible?y:H-156;
            Card(R(x,top,45,3*row+7),13);
            if(Sym(R(x+4,top+4,37,row-1),34,"See the entire region  /  M"))Region();
            if(Sym(R(x+4,top+4+row,37,row-1),21,"Map layers  /  Tab",panel==Panel.Layers||layer!=Layer.Natural))Open(Panel.Layers);
            if(Sym(R(x+4,top+4+2*row,37,row-1),26,"Undo construction  /  Ctrl or Cmd + Z"))UndoEdit();
            if(LocalVisible||EmergencyVisible||CrimeVisible||UsesShelf || streetPalette&&(tool==1||tool==CurveTool) || panel!=Panel.None && panel!=Panel.Layers)return;
            x=(ShowingMayorDesk&&mayorOpen?MayorBox.x:W)-69;y=H-340;
            Card(R(x,y,47,191),17);
            var pivot=new Vector3(x+23.5f,y+28,0);
            GUI.matrix=GUI.matrix * Matrix4x4.Translate(pivot)*Matrix4x4.Rotate(Quaternion.Euler(0,0,-angle))*Matrix4x4.Translate(-pivot);
            Icon(27,x+23.5f,y+28,24,Mint);
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            if(Action(R(x,y,47,50),"Return downtown  /  H"))Home();
            Fill(R(x+9,y+52,29,1),Line);
            if(Sym(R(x+4,y+58,39,39),22,"Zoom in"))goalDistance=Max(5.6f,goalDistance*.77f);
            if(Sym(R(x+4,y+98,39,39),23,"Zoom out"))goalDistance=Min(14000,goalDistance*1.3f);
            Fill(R(x+9,y+141,29,1),Line);
            Icon(clock>=8&&clock<16?17:clock>=16&&clock<19?31:29,x+23.5f,y+165,23,Gold);
            if(Action(R(x,y+142,47,47),"Change lighting  /  N"))LightMode();
        }

        bool railExpanded;
        void RailStrip(){
            bool atlasRail=panel==Panel.Rail;
            float x=W-442,y=100;
            Card(R(x,y,420,46),14);
            Icon(40,x+23,y+23,23,White);
            foreach(int offset in RailDividers)Fill(R(x+offset,y+13,1,20),Line);
            Txt(R(x+50,y,103,46),atlasRail?"Rail controls":"Metro controls",14,White,true,1);
            Icon(12,x+162,y+23,19,White);
            if(Action(R(x,y,179,46),"Expand line controls"))railExpanded=true;
            Txt(R(x+179,y,77,46),atlasRail?(networkIndex<4?"$1,400":"$2,400"):"$3,500",14,White,true,1);
            if(R(x+179,y,77,46).Contains(mouseUI))tip="Station cost before track or tunnel";
            if(PrimaryButton(R(x+265,y+8,116,30),"Watch boarding"))
                WatchLine(atlasRail?Passengers.S+networkIndex:Passengers.M+railIndex);
            if(Sym(R(x+384,y+7,31,32),24,"Close"))Close();
        }
        static readonly int[] RailDividers={46,179,256};
        bool junctionFacts;

        void SetJunction(int code){
            if(tiles[selected].roundabout||tiles[selected].junction==code)return;
            var edit=new Edit{street=true};
            edit.ids.Add(selected);edit.before.Add(tiles[selected]);
            tiles[selected].junction=(ushort)code;
            Record(edit);ApplyEdit(edit);
        }

        void JunctionPanel(float x,float y,int mask){
            var road=tiles[selected];
            if(road.slip!=0||previewSlip==selected){SlipSheet(x,y);return;}
            if(editingLinks){LanePanel(x,y,mask,road);return;}
            if(signalEditor){GeometrySheet(x,y,road,mask);return;}
            int code=road.junction;
            bool lights=code==0||(code&Junction.Lights)!=0;
            int inner=Junction.Interior(tiles,selected,Streets.Links(tiles,selected%Grid.N,selected/Grid.N));
            int suggested=Junction.Suggested(tiles,selected,mask);
            LotCard(R(x,y,351,road.mapped?471:517));
            x+=16;
            Icon(1,x+13,y+30,23,Gold);
            Txt(R(x+36,y+11,183,36),"Junction control",18,White,true);
            if(!road.mapped&&LotTab(R(x+209,y+14,72,31),"Turns",editTurns))editTurns=!editTurns;
            if(Sym(R(x+286,y+12,34,34),24,"Close")){Close();return;}
            Fill(R(x,y+59,319,40),Recess,7);
            if(editTurns){
                if(Button(R(x+4,y+63,311,32),"Individual lane connectors   ›"))OpenLanePanel(mask);
            }else if(road.roundabout)Txt(R(x+5,y+63,310,32),"Give way to circulating vehicles",14,Gold,true,1);
            else if(LotTab(R(x+4,y+63,154,32),"Traffic lights",lights)&&!lights)SetJunction(code|Junction.Lights);
            if(!editTurns&&!road.roundabout&&LotTab(R(x+161,y+63,154,32),"Road signs",!lights)&&lights)SetJunction((code&3584)|((code&255)==0?suggested:code&255));
            Txt(R(x,y+110,140,22),"APPROACH",11,Muted,true);
            Txt(R(x+152,y+110,166,22),"QUEUE PRESSURE",11,Muted,true,2);
            for(int q=0;q<4;q++){
                int id=Junction.Neighbour(selected,q);
                float top=y+137+q*54;
                string name=q==0?"North":q==1?"East":q==2?"South":"West";
                if((mask&(1<<q))==0){
                    Txt(R(x,top,240,32),name+"   ·   No incoming lane",13,Muted);
                    continue;
                }
                int pressure=sim.Congestion(id,localTime*60);
                var sign=Junction.Rule(code,q);
                Color Tint(RoadSign s)=>s==RoadSign.Stop?Rose:s==RoadSign.Yield?Gold:Mint;
                Txt(R(x,top,57,32),name,14,White,true);
                if(editTurns)TurnRow(x,top,q,road);
                else if(road.roundabout)Txt(R(x+70,top,180,32),"Yield on entry",14,Gold,true);
                else if((inner&(1<<q))!=0)Txt(R(x+70,top,180,32),"Inside junction",14,Muted);
                else if(lights){
                    var arm=new SignalArm{id=selected,group=buses.Signals.Group(selected),axis=q&1,rules=code,direction=q,program=buses.Signals.Timing(selected)};
                    var lamp=arm.Light((float)traffic.CitySecond);
                    Fill(R(x+70,top+11,10,10),lamp==Lamp.Red?Rose:lamp==Lamp.Amber?Gold:Mint,5);
                    bool arrow=(road.protectedLeft&(1<<q))!=0&&arm.Movement((float)traffic.CitySecond,true)==Lamp.Green;
                    Txt(R(x+89,top,160,32),arrow?"Left turn only":lamp.ToString()+" light",14,arrow?Mint:White);
                }else for(int j=1;j<=3;j++){
                    var option=(RoadSign)j;
                    var r=R(x+59+(j-1)*69,top,66,31);
                    Fill(r,option==sign?Tint(option):r.Contains(mouseUI)?Selected:Recess,5);
                    Txt(r,option.ToString(),13,option==sign?Ink:White,true,1);
                    if(Action(r,j==1?"Stop, then give way":j==2?"Give way to crossing vehicles":"Cross streets switch to yield")){
                        int change=Junction.Set(code,q,option);
                        if(option==RoadSign.Priority)for(int k=1;k<4;k+=2){
                            int cross=(q+k)&3;
                            if(Junction.Rule(change,cross)==RoadSign.Priority)change=Junction.Set(change,cross,RoadSign.Yield);
                        }
                        SetJunction(change);
                    }
                }
                Txt(R(x+265,top,54,32),pressure+"%",14,White,true,2);
                Fill(R(x,top+38,319,3),Recess);
                Fill(R(x,top+38,3.19f*pressure,3),pressure>70?Rose:pressure>40?Gold:Mint);
                var screen=cam.WorldToScreenPoint(Curves.Center(tiles,id)+Vector3.up*1.8f);
                float u=screen.x/scale,v=(Screen.height-screen.y)/scale;
                if(screen.z>0&&distance<235&&u>57&&u<x-79&&v>20&&v<H-74){
                    var badge=R(u-53,v-14,106,28);
                    Fill(badge,Ink,6);
                    Txt(badge,lights?name:name+"  ·  "+sign,12,lights?White:Tint(sign),true,1);
                }
            }
            if(editTurns){
                if(Button(R(x,y+355,319,33),"Reset turn restrictions"))ChangeTurns(0);
            }else if(road.roundabout){
                if(Button(R(x,y+355,319,33),"Individual lane connectors   ›"))OpenLanePanel(mask);
            }else if(lights){
                int shift=code>>9&7;
                if(Button(R(x,y+355,319,33)," "+(buses.Signals.Timing(selected)?.period??32)+" s cycle   ·   Offset +"+shift*4+" s     ›"))
                    SetJunction((code&255)|Junction.Lights|(((shift+1)&7)<<9));
            }
            else if(LotTab(R(x,y+355,319,33),suggested==Junction.AllStop?"Reset to all-way stop":"Reset to main road priority",false))SetJunction(suggested);
            Fill(R(x,y+399,319,1),Line);
            if(LotTab(R(x,y+413,125,39),"Street details"))junctionFacts=true;
            if(!road.mapped&&Button(R(x+129,y+413,190,39),"Timing & geometry"))OpenGeometry(mask);
            else if(road.mapped&&PrimaryButton(R(x+163,y+413,156,39),"Done"))Close();
            if(!road.mapped&&!road.roundabout&&Button(R(x,y+463,132,36),"Merge / exit"))previewSlip=selected;
            if(!road.mapped&&Button(R(road.roundabout?x:x+135,y+463,road.roundabout?319:184,36),road.roundabout?"Restore original junction":"Mini roundabout"))ToggleCircle();
        }

        void Sidebar(){
            if(panel==Panel.LineLab){LineLabSheet();return;}
            if(panel==Panel.Neighbourhood){NeighbourhoodSheet();return;}
            if(panel==Panel.Events){EventSheet();return;}
            if(panel==Panel.Overview){OverviewSheet();return;}
            if(!railExpanded&&(panel==Panel.Metro||panel==Panel.Rail)){RailStrip();return;}
            if(panel==Panel.Layers){LayerSheet();LayerReadout();return;}
            float x=W-373,y=100;
            if(explainMood&&(panel==Panel.Street||panel==Panel.Person)){Wellbeing(x,y);return;}
            if(panel==Panel.Street){StreetPanel(x,y);return;}
            if((panel==Panel.Inspect||panel==Panel.Parking)&&selected>=0&&tiles[selected].kind==Kind.Parking){ParkManager(x,y);return;}
            if(panel==Panel.Parking){ParkingSheet(x,y);return;}
            if(panel==Panel.Operations){OperationsPanel(x,y);return;}
            if(panel==BusinessesPanel){BusinessPanel(x,y);return;}
            if(panel==Panel.Care){CarePanel(x,y);return;}
            if(panel==Panel.Occupants){OccupantPanel(x,y);return;}
            if(panel==Panel.Metro){RailSheet(x,y);return;}
            if(panel==Panel.Housing||panel==Panel.Property||panel==Panel.Family){FinanceSheet(x,y);return;}
            if(panel==Panel.Projects){ProjectSheet(x,y);return;}
            if(panel==Panel.Budget){BudgetSheet();return;}
            if(panel==Panel.Study){StudySheet(x,y);return;}
            if(panel==Panel.Rail){RailPanel();return;}
            if(panel==Panel.Buses||panel==Panel.People||panel==Panel.Person){Community(x,y);return;}
            if(panel==Panel.Renovate){if(Designing)WingSheet(x,y);else RenovationSheet(x,y);return;}
            bool inspect=panel==Panel.Inspect;
            if(inspect&&detail>=0){LocalSheet(x,y);return;}
            int approaches=inspect&&selected>=0&&tiles[selected].kind==Kind.Road&&!tiles[selected].mapped&&!Bay.Protected(selected)
                ? Junction.Approaches(tiles,selected):0;
            if(approaches!=0&&!junctionFacts){JunctionPanel(x,y,approaches);return;}
            if(ComparingJobs){JobsCard();return;}
            if(ShowingCards){AddressCards();return;}
            if(inspect&&ProfileSheet(x,y))return;
            bool report=panel==Panel.Goals||panel==Panel.Census;
            var t=tiles[Max(selected,0)];
            if(report){
                x=W-738;
                if(CityReport(x,y))return;
                x+=24;y+=124;
            }else{
                float ht=inspect&&CanEdit(selected)&&tiles[selected].build>0?591:560;
                if(inspect&&tiles[selected].wings.site.HasParking)ht+=29;
                if(inspect&&tiles[selected].kind==Kind.Clinic&&tiles[selected].build==0)ht+=17;
                if(inspect&&Catalog.Venue(tiles[selected])&&tiles[selected].build==0)ht+=48;
                Card(R(x,y,351,ht));
                string heading=IsLandmark(selected)?LandmarkName: view.fair.Has(Max(selected,0))?"Fairground":Catalog.Venue(t)?Catalog.Choice(t.kind,t.design):t.kind!=Kind.Empty?Names[(int)t.kind]:t.land==Land.Plain?"Vacant land":t.land==Land.Sea?"Waterfront":"Highlands";
                if(inspect && CanEdit(selected) && !t.mapped && t.design>0)heading=Catalog.Choice(t.kind,t.design);
                if(inspect&&t.kind==Kind.Road&&!t.mapped)heading=Catalog.Choice(t.kind,t.design);
                if(inspect&&t.kind>=Kind.Homes&&!Catalog.Venue(t)&&!Catalog.ForSale(t)&&!view.fair.Has(selected)&&!IsLandmark(selected)){
                    // A mapped lot can hold several footprints. Name the one the player clicked.
                    var part=t.mapped?view.SurveyBuilding(selected):null;
                    heading=part!=null&&(part.name??part.shops?[0])!=null?RealRegion.Title(part,t):LotTitle(selected);
                }
                int icon=ToolIcon((int)t.kind);
                Icon(icon,x+32,y+32,24,inspect?Palette((int)t.kind):Mint);
                bool floor=inspect&&CanOpenFloor();
                // Long real names take two lines next to the floor plan button.
                int split=floor&&heading.Length>17?heading.LastIndexOf(' ',Min(heading.Length-1,20)):-1;
                if(split>0){
                    Txt(R(x+54,y+13,136,20),heading[..split],14,White,true);
                    Txt(R(x+54,y+31,136,20),heading[(split+1)..],14,White,true);
                }else Txt(R(x+54,y+15,floor?136:233,34),heading,floor?Clamp(230f/Max(heading.Length,1),12,19):19,White,true);
                if(floor&&FloorShortcut(x,y))return;
                if(Sym(R(x+299,y+13,38,38),24,"Close")){Close();return;}
                Fill(R(x+21,y+61,309,1),Line);
                x+=22;y+=76;
            }
            string clicked=null;
            void Row(string k,string v,Color? color=null){
                var r=R(x-6,y-2,317,28);
                if(inspect){
                    if(r.Contains(mouseUI))Fill(r,Solid(0x294b5d),7);
                    Txt(R(x+294,y-2,15,26),"›",16,r.Contains(mouseUI)?Mint:Muted,true,1);
                    if(Action(r,"Explore   /   "+k))clicked=k;
                }
                Txt(R(x,y,190,24),k,14,Muted);
                Txt(R(x+139,y,inspect?147:166,24),v,14,color??White,true,2);y+=29;
            }
            void Rule(){Fill(R(x,y+6,306,1),Line);y+=20;}
            void Bar(string metric,int current,int cap,Color color){
                Row(metric,current.ToString("N0")+" / "+cap.ToString("N0"));
                Fill(R(x,y,306,6),Solid(0x395366),3);
                if(cap>0)Fill(R(x,y,306*Clamp01(current/(float)cap),6),current>cap?Rose:color,3);
                y+=17;
            }
            var s=sim.Stats;
            if(report){
                Row(sim.Region==null?"Residents":"Central residents",s.Population.ToString("N0"));
                Row("Last month",Signed(s.PopulationChange),s.PopulationChange<0?Rose:Mint);
                Row("Jobs filled",(s.Employed+(sim.Region?.inbound??0)-(sim.Region?.outbound??0)).ToString("N0")+" / "+s.Jobs.ToString("N0"));
                Row("Health coverage",s.HealthCoverage+"%");
                Row("Schools",s.EducationCoverage+"%");
                Row("Parks",s.ParkCoverage+"%");
                Row("Traffic",s.Traffic+"%");
                Row("Pollution",s.Pollution+"%");
                Rule();
                Bar("Electricity",s.PowerUsed,s.PowerCapacity,Gold);
                Bar("Water",s.WaterUsed,s.WaterCapacity,Palette(7));
                Row("No road access",s.Disconnected+" lots",s.Disconnected==0?Mint:Rose);
                Row("Missing utilities",s.Unserved+" lots",s.Unserved==0?Mint:Rose);
                y+=12;
                if(PrimaryButton(R(x,y,306,38),"View city goals   /   G"))reportTab=0;
            }else if(inspect){
                bool service=Catalog.Civic(t)&&!Catalog.Venue(t)&&t.build==0&&!t.mapped&&CanEdit(selected);
                if(service&&!showLotStats){ServiceSheet(x,y,t);return;}
                if(RealRegion.Active&&t.mapped){
                    string street=SurveyAddress(t);
                    var where=R(x-6,y-2,318,28);
                    if(where.Contains(mouseUI))Fill(where,Soft,7);
                    if(Action(where,street+"   ·   Locate on map"))clicked="Lot";
                    Txt(R(x+294,y-2,15,26),"›",16,Muted,true,1);
                    Txt(R(x,y,288,24),street,Clamp(492f/street.Length,11,14),Mint,true);y+=29;
                }else if(t.kind>=Kind.Homes && !IsLandmark(selected)){
                    Row(t.parcel.Active?"Parcel":"Footprint",t.parcel.Active?t.LandSize:t.LandSize+" tiles");
                    var lot=traffic.Parking.Lot(selected);
                    if(lot!=null){
                        int taken=lot.Taken(localTime*60);
                        Row("Parking",taken+" / "+lot.bays.Count+" occupied",taken<lot.usable?Mint:Gold);
                    }
                }
                else Row("Lot",(selected%Grid.N+1)+"  /  "+(selected/Grid.N+1));
                if(t.mapped&&RealRegion.Active&&view.heights[selected]>0)Row("Mapped height",RoundToInt(view.heights[selected])+" m",Gold);
                else if(t.wings.Custom)Row("Design",(t.wings.HandDrawn?"Hand drawn":t.wings.Count+(t.wings.Count==1?" wing":" wings"))+"  ·  "+t.wings.Tallest+(t.wings.Tallest==1?" floor":" floors"),Gold);
                else if((int)t.kind>=2&&!IsLandmark(selected))Row("Design",Catalog.Choice(t.kind,t.design)+(Grid.Zoned(t.kind)?"  ·  "+Catalog.AllowedTiers(t):""),Gold);
                if(t.build>0){
                    Row(Catalog.Phase(t),NeedsStreet(t)?"Paused":DaysLeft(t.build),Gold);
                    Fill(R(x,y,306,6),Soft,3);Fill(R(x,y,Max(2,3.06f*Catalog.Progress(t)),6),Gold,3);y+=17;
                }
                if(Grid.Zoned(t.kind)){
                    if(t.rules.Planned)Row("Allowed floors",t.rules.minFloors==t.rules.maxFloors?t.rules.minFloors+" fixed":t.rules.minFloors+"–"+t.rules.maxFloors,Mint);
                    else Row("Level / potential",t.level+" / "+t.potential,Mint);
                    Row(t.kind==Kind.Homes?"Residents":"Filled jobs",t.people+" / "+Catalog.Capacity(t));
                }else if(t.kind==Kind.Power||t.kind==Kind.Water)Row("Output",t.connected&&t.build==0?Catalog.Supply(t).ToString("N0"):"Offline");
                else if(Catalog.Civic(t))Row("Service radius",Catalog.Funding(t)==0?"Closed":Catalog.Reach(t,wallet.Outreach)+" tiles",Mint);
                else if(t.kind!=Kind.Empty)Row("Monthly upkeep","$"+Catalog.Upkeep(t));
                if(Catalog.Mixed(t)&&t.build==0&&t.level>0)Row("Retail jobs",t.jobs+" / "+Catalog.JobCapacity(t),Gold);
                else if(t.kind==Kind.Homes&&t.level>0&&t.build==0)Row("Value per home",Money(sim.Property(selected).Price),Gold);
                else if(Catalog.Civic(t))Row("Monthly upkeep","$"+Catalog.Upkeep(t));
                else if(t.kind==Kind.Road&&!t.mapped){
                    Row("Speed limit",Catalog.RoadSpeed(t.design)+" km/h",Mint);
                    Row("Flow / surface",Catalog.RoadFlow(t.design)+"%  /  "+(100-HarborView.Wear(t))+"%",Mint);
                }
                else Row("Land value",t.value+" / 100");
                if(Catalog.Civic(t)&&t.build==0){
                    Row("Staff hired",t.jobs+" / "+Catalog.JobCapacity(t),Mint);
                    if(t.kind==Kind.Clinic){
                        ReadVisits();
                        int waiting=0,busy=0,now=(int)(localTime*60);
                        foreach(var patient in visits){
                            if(patient.StartMinute>now||patient.EndMinute<=now)continue;
                            if(patient.CareStart>now)waiting++;else if(patient.Visit.Finish>now)busy++;
                        }
                        Row("Patient care",busy+" in care · "+waiting+" waiting",Gold);
                    }
                }
                int clearance=t.kind==Kind.Road?sim.CrashMinutes(selected,localTime*60):0;
                Row(clearance>0?"Accident":"Traffic",clearance>0?$"Clears in {clearance} min":
                    (t.kind==Kind.Road?sim.Congestion(selected,localTime*60):t.traffic)+"%");
                Row("Pollution",t.pollution+"%");
                if(Grid.Zoned(t.kind)&&t.people>0){
                    rosterJobs=t.kind!=Kind.Homes;
                    ReadRoster();
                    Row(rosterJobs?"Worker happiness":"Resident happiness",occupants.Count==0?"—":rosterAverage+"%",MoodColor(rosterAverage));
                }else if(t.kind==Kind.Road&&t.design!=Catalog.Pedestrian){
                    int clean=100-sim.Cleaning.Current(selected,localTime);
                    Row("Cleanliness",clean+"%   ·   "+CleaningTime(selected),clean<40?Gold:Mint);
                }else if(t.kind!=Kind.Empty)Row("Local mood",t.mood+"%");
                Rule();
                if(clicked!=null){
                    switch(clicked){
                        case "Parking":ShowParking(selected);break;
                        case "Footprint":case "Service radius":
                            if(CanEdit(selected))BeginRenovation();else LocalView(6);
                            break;
                        case "Lot":GoToLot(selected,Max(114,view.heights[selected]*3));break;
                        case "Residents":case "Resident happiness":ListOccupants(false);break;
                        case "Patient care":OpenCare();break;
                        case "Staff hired":case "Filled jobs":case "Retail jobs":case "Worker happiness":ListOccupants(true);break;
                        case "Value per home":ShowProperty(selected);break;
                        case "Design":
                            if(t.wings.Custom && CanEdit(selected)){BeginRenovation();StartDesigner();}
                            else LocalView(6);
                            break;
                        case "Mapped height":case "Level / potential":case "Allowed floors":LocalView(6);break;
                        case "Output":LocalView(t.kind==Kind.Power?1:2);break;
                        case "Monthly upkeep":Open(Panel.Budget);break;
                        case "Land value":LocalView(7);break;
                        case "Cleanliness":WatchSweep(selected);break;
                        case "Traffic":LocalView(8);break;
                        case "Pollution":LocalView(9);break;
                        case "Local mood":LocalView(10);break;
                        default:Watch(selected);break;
                    }
                    return;
                }
                ServiceButtons(x,y,t);
                string status=t.build>0&&!NeedsStreet(t)?"Opens once construction is complete.":!t.connected?(t.parcel.Active?"Restore the frontage road.":t.kind==Kind.Homes?"Build a street along the edge of this site.":"Connect a road within two lots."):!t.power?"This road network needs power.":!t.water?"This road network needs water.":t.level==0&&Grid.Zoned(t.kind)?"Waiting for demand and construction.":"Connected to city services.";
                if(service){
                    if(Button(R(x,y+74,306,32),"Back to service budget"))showLotStats=false;
                }else if(approaches==0&&t.kind==Kind.Homes&&t.level>0&&t.build==0&&t.blockCause!=0){
                    Txt(R(x,y+70,310,21),$"{t.BlockStage}   ·   {Signed(t.BlockValue)} value   ·   {Signed(t.BlockMood)} mood",13,t.blockWeeks<0?Gold:Mint,true);
                    int quote=t.blockCause==2&&t.connected&&t.water&&t.power?BlockPickup(selected):0;
                    if(quote>0){
                        if(Button(R(x,y+89,306,23),$"One-time block cleanup   ·   ${quote:N0}")){
                            OrderPickup(selected,quote);return;
                        }
                    }else Txt(R(x,y+90,310,20),t.connected&&t.water&&t.power?t.BlockAdvice:status,12,Pearl);
                }else if(approaches==0)Txt(R(x,y+76,310,28),status,13,Muted);
                if(t.kind==Kind.Homes&&t.build==0&&t.level>0){
                    if(PrimaryButton(R(x,y+114,148,39),"Property"))ShowProperty(selected);
                    residentsKey=R(x+158,y+114,148,39);
                    if(t.people>0&&Button(residentsKey,"Residents"))ListOccupants(false);
                }else if(Grid.Zoned(t.kind)&&t.people>0&&PrimaryButton(R(x,y+114,306,39),"Meet workers"))ListOccupants(true);
                if((t.build>0||Grid.Zoned(t.kind)&&t.level==0)&&PrimaryButton(R(x,y+114,306,39),t.build>0?"Watch construction":"Check development"))Watch(selected);
                bool venue=Catalog.Venue(t)&&t.build==0;
                if(venue&&PrimaryButton(R(x,y+114,306,39),t.design==4?"Match day  /  Watch game":"Events & tickets")){OpenEvent(selected);return;}
                bool clinic=t.kind==Kind.Clinic&&t.build==0;
                if(clinic&&PrimaryButton(R(x,y+114,306,39),"Patient care & wait times")){OpenCare();}
                if(t.kind==Kind.Park&&t.build==0&&!venue&&!t.mapped&&CanEdit(selected)&&!view.fair.Has(selected)&&(t.garden!=0||Footprint.At(selected,t).Address==selected)){
                    if(PrimaryButton(R(x,y+114,306,39),t.garden>0?"Edit park & plaza":"Open park designer"))StartGarden(Footprint.At(selected,t),selected);
                }else if(CanEdit(selected)){
                    float top=y+((venue||clinic||Grid.Zoned(t.kind)||t.build>0)?161:114);
                    bool hasWings=!Architecture.Outdoor(t);
                    bool copy=!t.mapped&&Grid.Zoned(t.kind);
                    if(hasWings)DesignActions(x,top,t,copy);
                    else{
                        if(PrimaryButton(R(x,top,copy?202:306,39),t.mapped?"Redevelop lot":"Improve & expand"))BeginRenovation();
                        if(copy && Button(R(x+210,top,96,39),"Copy lot"))CopyLot(t);
                    }
                }
                if(t.kind==Kind.Road){
                    if(approaches!=0&&Button(R(x,y+66,306,38),"Junction control"))junctionFacts=false;
                    if(Button(R(x,y+114,148,39),"Bus lines"))Open(Panel.Buses);
                    if(Button(R(x+158,y+114,148,39),"Metro lines"))Open(Panel.Metro);
                }
            }
        }
        bool citySettings;
        const float CityMenuHeight=582;
        void SettingsRows(float x,float y,float width){
            bool Setting(int i,string name,string value){
                var r=R(x,y+34*i,width,34);
                if(r.Contains(mouseUI))Fill(r,Soft,6);
                Txt(R(x+6,r.y,160,34),name,14,Muted);
                Txt(R(x+166,r.y,width-172,34),value+"    ›",14,White,true,2);
                return Action(r);
            }
            string State(bool on)=>on?"On":"Off";
            Txt(R(x+6,y,119,34),"Day length at 1×",14,White,true);
            for(int i=0;i<DayLengths.Length;i++){
                int minutes=DayLengths[i];
                if(HudTab(R(x+127+i*63,y,57,34),minutes+" min",dayMinutes==minutes))SetDayLength(minutes);
            }
            if(Setting(1,"Weather",Skies[skyMode]))NextSky();
            if(Setting(2,"Lighting",cycle?"Sun follows clock":"Fixed")){cycle=!cycle;if(cycle)clock=localTime;}
            if(!LiveViewer)SunControl(x+width+48,y+28);
            if(Setting(3,"Detail",quick?"Fast":cinematic?"Cinematic":"High")){
                bool fast=cinematic;cinematic=!quick&&!cinematic;quick=fast;view.quality=!quick;QualitySettings.antiAliasing=quick?2:4;
            }
            if(Setting(4,"Sound",State(!quiet)))ToggleSound();
            Fill(R(x,y+174,width,1),Line);
            y+=10;
            if(Setting(5,"HUD",compactHud?"Compact":"Classic"))SwitchBar();
            if(Setting(6,"Search shortcut",State(showSearch))){
                showSearch=!showSearch;
                if(!showSearch)ResetSearch();
                if(!diagnostic){PlayerPrefs.SetInt(SearchShortcutKey,showSearch?1:0);PlayerPrefs.Save();}
            }
            if(Setting(7,"Motion",State(motion))){
                motion=!motion;
                if(!diagnostic)PlayerPrefs.SetInt("HUD.Motion",motion?1:0);
            }
            if(Setting(8,"High contrast",State(highContrast))){
                highContrast=!highContrast;
                if(!diagnostic)PlayerPrefs.SetInt("HUD.Contrast",highContrast?1:0);
            }
            if(Setting(9,"Larger text",State(largerText))){
                largerText=!largerText;
                if(!diagnostic)PlayerPrefs.SetInt("HUD.LargeText",largerText?1:0);
            }
            if(RealRegion.Active&&Setting(10,"Street names",State(showStreetNames)))ToggleStreetNames();
            if(!LiveViewer){
                if(Button(R(x,y+381,125,38),"Graphics"))OpenGraphics();
                if(PrimaryButton(R(x+130,y+381,width-130,38),"Shortcuts, lessons & audio"))OpenPreferences();
            }
        }
        void Modal(){
            if(panel==Panel.Branches){BranchSheet();return;}
            if(panel==Panel.Generate){MapDesigner();return;}
            if(wallet.Insolvent && panel!=Panel.New && panel!=Panel.Load && panel!=Panel.Restore &&
                panel!=Panel.Quit && panel!=Panel.Sources){InsolvencySheet();return;}
            bool menu=panel==Panel.City,help=panel==Panel.Help;
            if(panel==Panel.Sources){Sources();return;}
            if(panel==Panel.New){CityPicker();return;}
            bool legacy=menu&&!ParisPlaying&&HasLegacy,workshop=menu&&!ParisPlaying&&HasWorkshop;
            bool prior=menu&&!ParisPlaying&&(HasPrevious("Urban")||HasPrevious("Atlas"));
            bool showCard=(panel==Panel.Load||panel==Panel.Restore)&&slot!=null&&slotPath==FileName(panel==Panel.Restore);
            float width=help?555:429,height=help?641:menu?CityMenuHeight:showCard?388:238;
            float x=(W-width)/2,y=(H-height)/2;
            Card(R(x,y,width,height),23);
            string title=menu?"Tidehaven":help?"How to play":panel==Panel.New?"Start a new city?":panel==Panel.Quit?"Leave the city?":"Load saved city?";
            Icon(menu?11:help?25:0,x+43,y+44,30,Mint);
            Txt(R(x+70,y+20,width-155,47),title,23,White,true);
            if(Sym(R(x+width-58,y+24,37,37),24,"Close")){Close();return;}
            Fill(R(x+27,y+83,width-54,1),Line);
            x+=28;y+=104;width-=56;
            if((menu||help)&&DesignButton(R(x+width-174,y-80,142,36),"All tools   ⌘ K","Find a tool or menu")){
                Close();OpenDirectory();return;
            }
            if(menu){
                y-=13;
                if(HudTab(R(x,y,width/2,36),"City",!citySettings))citySettings=false;
                if(HudTab(R(x+width/2,y,width/2,36),"Settings",citySettings))citySettings=true;
                y+=46;
                if(citySettings){SettingsRows(x,y,width);return;}
                if(!ParisPlaying&&!liveControl&&(!diagnostic||QuayActive)){
                    var modes=R(x,(H+height)/2+12,width,40);
                    BlockInput(modes);
                    if(QButton(modes,"Choose a play mode",true,34)){LeaveCity("New city",QuayWelcome);return;}
                }
                if(PrimaryButton(R(x,y,width,44),"Resume "+city))Close();
                float half=width/2-5,right=x+half+10;
                if(Button(R(x,y+58,half,42),branch==""?"Save city":"Save "+branch))RequestCitySave();
                if(ParisPlaying){
                    if(Button(R(right,y+58,half,42),"Return to my city"))ReturnFromParis();
                }else if(Button(R(right,y+58,half,42),"Save branches"))OpenBranches();
                if(ParisPlaying)Txt(R(x,y+104,width,42),"Return before loading a save or changing maps.",14,Muted,false,1);
                else{
                    if(Button(R(x,y+104,half,42),"Load save"))Open(Panel.Load);
                    if(Button(R(right,y+104,half,42),"Restore autosave"))Open(Panel.Restore);
                }
                Fill(R(x,y+151,width,1),Line);
                if(ParisPlaying){
                    if(Button(R(x,y+158,half,42),"Paris feeds")){PickTool(0);liveParis.browse=true;}
                }else if(Button(R(x,y+158,half,42),"New city & maps"))Open(Panel.New);
                if(Button(R(right,y+158,half,42),"City goals"))Open(Panel.Goals);
                if(Button(R(x,y+204,half,42),"How to play"))Open(Panel.Help);
                if(HudLink(R(right,y+204,half,42),"Quit game",Rose)){
                    FinishSave();if(Unsaved)LeaveCity("Quit",QuitGame);else Open(Panel.Quit);
                }
                y+=256;
                {
                    if(Button(R(x,y,half,40),"Walking tour"))StartWalk();
                    if(Button(R(right,y,half,40),"Local styles"))OpenStyles();
                    y+=46;
                }
                if(legacy||workshop||prior)Fill(R(x,y,width,1),Line);
                if(legacy&&Button(R(x,y+5,workshop?half:width,34),"Import 0.1"))Open(Panel.Legacy);
                if(workshop&&Button(R(workshop&&legacy?right:x,y+5,legacy?half:width,34),"Import Workshop"))Open(Panel.Workshop);
                if(legacy||workshop)y+=39;
                if(prior){
                    if(HasPrevious("Urban")&&Button(R(x,y+5,half,34),"Import Streets"))Open(Panel.ImportStreets);
                    if(HasPrevious("Atlas")&&Button(R(right,y+5,half,34),"Import Atlas"))Open(Panel.ImportAtlas);
                }
                Txt(R(x,(H+height)/2-45,width,28),SaveStatus+"   ·   "+(Unsaved?"Unsaved changes":autosaveEnabled?"Autosave every 3 min":"Autosave off"),13,Unsaved?Gold:Muted,false,1);
            }else if(help){
                void Guide(int i,string name,string a,string b){
                    Icon(i,x+17,y+15,24,Palette(i));
                    Txt(R(x+42,y,448,28),name,16,White,true);
                    Txt(R(x+42,y+28,458,21),a,14,Muted);
                    Txt(R(x+42,y+49,458,21),b,14,Muted);y+=85;
                }
                Guide(1,"Lay out streets",$"Drag roads or press {Shortcut("R")} and click start, bend, then end.","Roads carry power and water. Cross the bay to build a bridge.");
                Guide(6,"Add power and water","Choose a power plant and water supply. Wait for construction.","Homes need a street along one edge of the site.");
                Guide(2,"Zone a neighborhood","Drag a rectangle for one building or paint separate lots.",$"Choose style and income. {Shortcut("J")} shows construction projects.");
                Guide(3,"Run public transport",$"{Shortcut("Y")} for rail, {Shortcut("U")} for metro, {Shortcut("V")} for buses. Click streets.",$"{Shortcut("P")} for transfers. I for cabins and rooms. O for floor plans.");
                Guide(0,"Explore and manage","Click a building to upgrade it, expand or change the layout.","Drag to pan, right-drag to orbit and scroll to zoom.");
                Txt(R(x,y,width,24),$"{Shortcut("L")}  Street life    {Shortcut("K")}  Boats    {Shortcut("H")}  Home    {Shortcut("N")}  Light    F2  HUD    F3  Performance",13,Mint,true,1);
                if(PrimaryButton(R(x,y+46,width,43),"Back to the city"))Close();
            }else{
                bool can=panel==Panel.ImportStreets||panel==Panel.ImportAtlas||panel==Panel.Quit||panel==Panel.Legacy&&HasLegacy||panel==Panel.Workshop&&HasWorkshop||File.Exists(FileName(panel==Panel.Restore))||File.Exists(FileName(panel==Panel.Restore)+".bak");
                if(showCard){SlotCard(x,y);y+=150;}
                Txt(R(x,y,width,38),can?(Unsaved?"Unsaved changes will be lost.  "+SaveStatus:SaveStatus+"    ·    No unsaved changes"):"No saved city found in this slot.",15,Muted);
                if(Button(R(x,y+60,width/2-5,44),"Cancel")){Close();return;}
                if(can&&PrimaryButton(R(x+width/2+5,y+60,width/2-5,44),panel==Panel.New?"Start city":panel==Panel.Quit?"Quit":Unsaved?"Discard & load":"Load")){
                    if(panel==Panel.Quit)QuitGame();
                    else LoadCity(panel==Panel.Restore,panel==Panel.Legacy,panel==Panel.Workshop,panel==Panel.ImportStreets?"Urban":panel==Panel.ImportAtlas?"Atlas":null);
                }
            }
        }
    }
}
