using System;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        void QuickMenu(){
            float x=(W-129-482)*.5f;
            void Tab(int number,string title,string hint,Panel tab){
                Rect r=R(x+7+67*number,18,66,60);
                bool active=panel==tab || tab==Panel.People&&panel==Panel.Person ||
                    tab==Panel.Housing&&(panel==Panel.Property||panel==Panel.Family);
                bool over=r.Contains(mouseUI);
                if(over)Fill(R(r.x,r.y+12,r.width,36),Soft,5);
                Txt(r,title,14,active?Mint:over?White:Muted,true,1);
                if(active)Fill(R(r.x+9,r.yMax-3,r.width-18,3),Mint,1);
                if(Action(r,hint)){
                    if(tab==Panel.Overview)ShowOverview();
                    else if(tab==Panel.Rail)OpenRail();
                    else Open(tab);
                }
            }
            Tab(0,"Overview","City highlights and destinations",Panel.Overview);
            Tab(1,"Buses","Edit bus lines  /  V",Panel.Buses);
            if(RealRegion.Active)Tab(2,"Rail","Subways and regional trains  /  Y",Panel.Rail);
            else Tab(2,"Metro","Metro lines  /  U",Panel.Metro);
            Tab(3,"People","Meet a resident  /  P",Panel.People);
            Tab(4,"Housing","Prices and household finances  /  F",Panel.Housing);
            Tab(5,"Cities","Choose a city or a new landscape",Panel.New);
            if(!Designing&&!InteriorBar&&HudLink(R(x+409,28,67,40),"All tools",Mint))OpenDirectory();
        }
        bool UsesShelf=>Zoned((Kind)tool)||Catalog.ServiceSite((Kind)tool)||tool==12&&placeDepot;
        void Picker(){
            if(returnBlockSite!=null){BlockSiteToolbar();return;}
            if(reviewingRow){RowSheet();return;}
            if(FollowRoad&&anchor>=0&&frontage.Count>0)DrawBendPoints();
            if(pathMode&&tool==5){PathPalette();return;}
            if(sculpt){EarthPalette();return;}
            if(tracingPark){OutlinePalette();return;}
            if(GroundBrush){GroundPalette();return;}
            if(tool==12&&!placeDepot){ParkPicker();return;}
            float x=22,y=100;
            Kind k=(Kind)tool;
            if(UsesShelf){LotShelf(k);return;}
            bool leisure=k==Kind.Park;
            int width=leisure?500:440;
            Card(R(x,y,width+32,Catalog.Response(k)?381:leisure?550:500));
            if(leisure&&Button(R(x+16,y+498,500,36),"Promenades & fences    ›")){StartPath();return;}
            Icon(ToolIcon(tool),x+32,y+29,23,Palette(tool));
            Txt(R(x+54,y+11,208,36),leisure?"Parks & venues":Names[tool],19,White,true);
            if(leisure&&Button(R(x+206,y+12,133,34),"Design park",designGarden)){
                copiedGarden=null;designGarden=!designGarden;
                if(designGarden){design[tool]=9;preferredSize[tool]=new Vector2Int(2,2);}
                Preview();
            }
            if(Button(R(x+width-153,y+12,133,34),"Build preview",panel==Panel.Study))ToggleStudy();
            if(Sym(R(x+width-18,y+10,38,38),24,"Cancel construction")){PickTool(0);return;}
            int n=leisure?5:k==Kind.Waste?4:3;
            float col=(float)width/n;
            x+=16;y+=58;
            float cell=111;
            for(int i=0;i<Catalog.LastDesign(k);i++){
                if(i==n)y+=cell+8;
                int d=i+1;
                var r=R(x+(i%n)*col+2,y,col-4,cell);
                bool active=design[tool]==d&&!(leisure&&designGarden);
                SelectionMark(r,active);
                if(Event.current.type==EventType.Repaint){
                    Texture picture=cards.Preview(k,d,tier[tool]);
                    if(picture)GUI.DrawTexture(R(r.center.x-40,y+5,80,cell-32),picture,ScaleMode.ScaleToFit,true);
                }
                Txt(R(r.x,y+cell-30,r.width,26),Catalog.Choice(k,d),12,active?Mint:White,true,1);
                if(Action(r)){copiedGarden=null;designGarden=false;design[tool]=d;preferredSize[tool]=default;Preview();}
            }
            y+=cell+13;
            if(Catalog.ServiceSite(k)&&Button(R(x+143,y,174,29),"Free shape",FreeLot))ToggleServiceShape();
            if(FreeLot){
                Txt(R(x,y,142,29),corners.Count+" corners",14,White,true);
                if(Button(R(x+340,y,98,29),"Undo point"))UndoCorner();
                ServiceOutline(x,y+44,true);return;
            }
            FootprintPicker(x,ref y,width);
            if(leisure){
                if(Button(R(x,y,104,31),"Planting")){
                    designGarden=false;groundTool=PlantChoice.Tree;Cancel();return;
                }
                if(Button(R(x+110,y,109,31),"Trace park")){TracePark();return;}
                if(Button(R(x+224,y,81,31),"Terrain")){StartEarth();return;}
            }else Txt(R(x+3,y,110,31),"Site size",14,White,true);
            for(int i=0;i<3;i++)if(Button(R(x+(leisure?310+i*44:112+i*109),y,leisure?39:103,31),leisure?(i+1)+"×":i==0?"Small":i==1?"Medium":"Large")){
                preferredSize[tool]=Vector2Int.one*(i+1);Preview();
            }
            y+=40;
            if(SingleLot && hover>=0 && !Placement().Fits){
                Txt(R(x+3,y,width-6,44),problem??"Choose a site inside the map",15,Rose,true);
                return;
            }
            if(leisure&&designGarden){
                Txt(R(x+3,y,width-6,39),"Click or drag beside a street to design a park or plaza before purchase.",14,Mint,true);
                return;
            }
            Tile c=Choice();
            Txt(R(x+3,y,147,22),"$"+Catalog.Price(c).ToString("N0")+" total",15,Gold,true);
            Txt(R(x+135,y,width-139,22),Output(c),14,White,true,2);
            Txt(R(x+3,y+22,width-6,20),Catalog.Duration(c)+" days to build    ·    $"+Catalog.FullUpkeep(c)+" monthly upkeep",13,Muted);
        }

        // A compact shelf above the demand readout. The construction study
        // uses the right sidebar, so slide the shelf just clear of it.
        float ShelfX=>W-494-(panel==Panel.Study?371:0);
        bool lotDetails;
        float ShelfHeight=>Zoned((Kind)tool)?(districtBrush?478:lotDetails?536:438):364;
        float ShelfY=>H-(CityBarVisible?78:138)-ShelfHeight;
        Rect ShelfBounds=>R(ShelfX,ShelfY,472,ShelfHeight);
        static Color32 TypeInk=>White;
        static Color32 SecondaryInk=>Muted;
        static Color32 AccentInk=>Mint;
        static Color32 ChoiceBg=>Soft;
        static Color32 RuleInk=>Line;
        static Color32 PositiveInk=>Mint;
        static Color32 CautionInk=>Gold;
        static Color32 ErrorInk=>Rose;
        static readonly Color32 Recess=Solid(0x0d1219,178);
        void PlannerSheet(Rect r)=>Card(r);
        bool PlannerButton(Rect r,string title,bool active=false,string hint=null)=>HudTab(r,title,active,hint,13);
        bool PlannerIcon(Rect r,int glyph,string hint){
            if(r.Contains(mouseUI))Fill(r,RuleInk,8);
            Icon(glyph,r.center.x,r.center.y,18,TypeInk);
            return Action(r,hint);
        }
        void LotCard(Rect bounds)=>Card(bounds);
        bool LotTab(Rect r,string title,bool active=false,string hint=null)=>HudTab(r,title,active,hint,13);
        int LotStep(float x,float y,string caption,int value,int limit,int shown){
            int trim=caption.Length==1?22:0;
            Fill(R(x,y,112-trim,30),ChoiceBg,7);
            Txt(R(x+6,y,39,30),caption,12,SecondaryInk,true);
            x-=trim;
            if(PlannerIcon(R(x+40,y+2,22,26),23,"Decrease "+caption.ToLowerInvariant()))value--;
            Txt(R(x+58,y,28,30),shown.ToString(),15,TypeInk,true,1);
            if(PlannerIcon(R(x+86,y+2,24,26),22,"Increase "+caption.ToLowerInvariant()))value++;
            return Clamp(value,1,limit);
        }
        void LotShelf(Kind k){
            if(dockMenu>=0)return;
            bool zone=Zoned(k);
            if(ZoneCompact){ZoneDock();return;}
            if(zone&&zoneAdvanced&&!districtBrush&&!showCodes&&DockReturn(ShelfX,ShelfY-41))return;
            float x=ShelfX,y=ShelfY;
            PlannerSheet(ShelfBounds);
            Icon(ToolIcon(tool),x+28,y+26,23,AccentInk);
            if(zone&&showCodes){CodeShelf(x,y);return;}
            bool basic=!zone&&k!=Kind.Clinic&&k!=Kind.School;
            string name=placeDepot?"Bus depot":k==Kind.Clinic?"Health":Names[tool];
            Txt(R(x+48,y+6,zone?118:205,24),districtBrush&&zone?"Rules":name,19,TypeInk,true);
            if(zone&&PlannerButton(R(x+162,y+9,92,32),"Districts",districtBrush)){
                districtBrush=!districtBrush;anchor=-1;corners.Clear();frontParcels.Clear();
                if(districtBrush){brushNext=freeShape=false;panel=Panel.None;}
                Preview();return;
            }
            if(zone&&districtBrush){
                if(PlannerButton(R(x+271,y+9,147,32),"Saved codes",false))OpenCodes();
                DistrictSheet(x,y);return;
            }
            Txt(R(x+48,y+29,205,17),placeDepot?"Municipal fleet":Catalog.Choice(k,design[tool]),12,SecondaryInk);
            if(RowLots||Painting){
                ReviewToggle(x+256,y+11);
            }else if(PlannerButton(R(x+256,y+11,70,31),"3D view",panel==Panel.Study,"Preview construction stages")){ToggleStudy();return;}
            if(PlannerButton(R(x+330,y+11,92,31),"Paint site",brushNext,"Paint a lot before buying it")){
                if(!zone&&(FreeLot||basic))ToggleServiceShape();
                else{brushNext=!brushNext;paintLots=rowLots=followRoad=false;Preview();}
            }
            if(PlannerIcon(R(x+425,y+9,36,36),24,"Cancel placement")){PickTool(0);return;}
            x+=16;y+=52;
            if(placeDepot){
                Txt(R(x,y,440,27),$"{buses.DepotCapacity} connected stands   ·   {Money(wallet.Money)} available",15,TypeInk,true);
                Txt(R(x,y+28,440,26),"For a custom yard, pave a 14 m turn and 14 m stands.",14,SecondaryInk);
            }else{
            int count=0;
            for(int d=zone?0:1;d<=Catalog.LastDesign(k);d++)if(Catalog.Offered(k,d))count++;
            float step=440f/count;

            int slot=0;
            for(int d=zone?0:1;d<=Catalog.LastDesign(k);d++){
                if(!Catalog.Offered(k,d))continue;
                var r=R(x+slot++*step+2,y+2,step-4,53);
                bool active=design[tool]==d;
                if(active||r.Contains(mouseUI))Fill(r,active?Selected:ChoiceBg,11);
                if(active)Outline(r,AccentInk,11);
                if(d==0){
                    Icon(ToolIcon(tool),r.center.x,y+21,21,active?AccentInk:SecondaryInk);
                    Txt(R(r.x,y+32,r.width,20),"Auto",11,TypeInk,true,1);
                }else if(Event.current.type==EventType.Repaint){
                    var picture=cards.Preview(k,d,tier[tool]);
                    var art=r;
                    if(basic){
                        art.height=34;
                        Txt(R(r.x,r.y+34,r.width,18),Catalog.Choice(k,d),12,active?AccentInk:TypeInk,true,1);
                    }else if(k==Kind.Offices){
                        art.width=54;
                        Txt(R(r.x+54,r.y,r.width-56,r.height),Catalog.Choice(k,d),12,active?AccentInk:TypeInk,true);
                    }
                    if(picture)GUI.DrawTexture(art,picture,ScaleMode.ScaleToFit,true);
                }

                if(Action(r,Catalog.Choice(k,d))){copiedStyle=default;design[tool]=d;preferredSize[tool]=default;Preview();}
            }
            }
            y+=67;
            if(zone){
                Fill(R(x,y+30,249,1),RuleInk);
                void Mode(int mode,float left,float width,string title,bool active,string hint){
                    var tab=R(x+left,y,width,30);
                    Txt(tab,title,13,active||tab.Contains(mouseUI)?AccentInk:SecondaryInk,true,1);
                    if(active)Fill(R(tab.x+5,y+29,width-10,3),AccentInk,2);
                    if(!Action(tab,hint))return;
                    corners.Clear();freeShape=mode==4;followRoad=mode==3;rowLots=mode==1||followRoad;paintLots=mode==2;
                    if(mode!=0&&mode!=4)brushNext=false;
                    Preview();
                }
                Mode(0,2,54,"Single",SingleLot,"Click to place one lot or drag to size");
                Mode(1,57,41,"Row",RowLots&&!followRoad,"Drag a row of varied plots or switch to Fixed for equal sizes");
                Mode(3,99,62,"Follow",FollowRoad,"Drag beside a road   ·   Hold Shift to measure only");
                Mode(2,162,38,"Fill",Painting,"Drag a block to divide it into different properties");
                Mode(4,201,46,"Free",FreeLot,"Draw the street edge first, then click each corner");
            }else{
                if(PlannerButton(R(x+2,y,105,30),"Free shape",FreeLot,"Draw the street edge first, then paint before buying"))ToggleServiceShape();
                if(PlannerButton(R(x+116,y,78,30),"Reset",false,"Restore the default lot size")){if(FreeLot)ToggleServiceShape();preferredSize[tool]=default;Preview();}
            }
            var box=Placement();
            if(FreeLot){
                Txt(R(x+255,y,95,30),corners.Count+" corners",13,AccentInk,true,1);
                if(PlannerButton(R(x+350,y,90,30),"Undo point",false,"Right-click to undo the last corner"))UndoCorner();
            }else if(zone&&(AutoSize||Painting)){
                float tab=Painting?92:57;
                if(PlannerButton(R(x+254,y,tab,30),"Small",SmallPlots,"Compact lots  ·  2 m grid up close")){
                    largePlots[tool]=false;Preview();
                }
                if(PlannerButton(R(x+255+tab,y,tab,30),"Large",!SmallPlots,"Original automatic lot sizes")){
                    largePlots[tool]=true;Preview();
                }
                if(!Painting&&PlannerButton(R(x+371,y,69,30),"Set size",false,"Set a repeating width and depth in metres")){
                    FixMetres(StreetSize(0));Preview();
                }
            }else if(zone&&MetreSize){
                var size=fixedMetres[tool];
                int Axis(float left,string title,int current){
                    Fill(R(left,y,91,30),ChoiceBg,7);
                    Txt(R(left+1,y,15,30),title,11,SecondaryInk,true,1);
                    int change=Event.current.shift?5:1;
                    int value=current;
                    if(PlannerIcon(R(left+14,y+3,20,24),23,"Decrease by 1 m  ·  Shift for 5 m"))value-=change;
                    Txt(R(left+34,y,36,30),current+"m",12,AccentInk,true,1);
                    if(PlannerIcon(R(left+70,y+3,20,24),22,"Increase by 1 m  ·  Shift for 5 m"))value+=change;
                    return Clamp(value,title=="W"&&tool==(int)Kind.Homes?8:12,96);
                }
                var next=new Vector2Int(Axis(x+254,"W",size.x),Axis(x+349,"D",size.y));
                if(next!=size){FixMetres(next);Preview();}
            }else{
                var size=Preferred(tool);
                var next=new Vector2Int(LotStep(x+(zone?255:210),y,zone?"W":"Width",size.x,Footprint.MaxSide,box.Width),
                    LotStep(x+(zone?350:328),y,zone?"D":"Depth",size.y,Footprint.MaxSide,box.Depth));
                if(next!=size){preferredSize[tool]=next;Preview();}
            }
            y+=38;
            if(basic){
                if(FreeLot){
                    ServiceOutline(x,y+12,false);
                    Txt(R(x,y+81,440,24),"Street edge first   ·   Close to paint   ·   Alt skips snapping",13,SecondaryInk);
                }else{
                    var item=Choice();
                    Txt(R(x,y+6,440,27),$"{box.Width*16} × {box.Depth*16} m   ·   {Output(item)}",16,TypeInk,true);
                    Txt(R(x,y+43,440,26),$"{Money(Catalog.Price(item))} to build   ·   {Money(Catalog.FullUpkeep(item))} / month",15,AccentInk,true);
                    Txt(R(x,y+82,440,26),problem??"Click to place or choose Free shape to draw and paint.",14,problem==null?SecondaryInk:ErrorInk);
                }
                return;
            }
            DensityButtons(x,y);
            if(zone){
                y+=38;WealthButtons(x,y,k);
                y+=42;
                if(lotDetails){
                    FloorControls(x,y,k);
                    y+=98;
                }
                var more=R(x,y,156,32);
                if(more.Contains(mouseUI))Fill(more,ChoiceBg,8);
                Icon(lotDetails?23:22,x+13,y+16,17,AccentInk);
                Txt(R(x+28,y,144,32),"Floors & land use",13,AccentInk,true);
                if(!AutoSize&&!Painting&&!FreeLot){
                    if(PlannerButton(R(x+157,y,71,32),"Auto size",false,"Restore automatic parcel sizes")){
                        preferredSize[tool]=fixedMetres[tool]=default;Preview();
                    }
                }
                if(Action(more,"Adjust floors, building size and parking")){
                    lotDetails=!lotDetails;lotSlider=0;return;
                }
                if(PlannerButton(R(x+229,y,102,32),"Codes",false,"Name, copy or save a neighborhood plan"))OpenCodes();
                if(PlannerButton(R(x+337,y,103,32),"Use saved",false,"Restore this zone’s saved settings")){RestoreLayout();return;}
                ZoneSurveyCard(x,y+41,k);
                return;
            }
            y+=40;
            FloorControls(x,y,k);
            y+=92;
            Fill(R(x,y,440,1),RuleInk);
            if(SingleLot && hover>=0 && !box.Fits){
                Txt(R(x,y,440,54),problem??"Choose a site inside the map",14,ErrorInk,true);
                return;
            }
            if(FreeLot){ServiceOutline(x,y+5,false);return;}
            var c=Choice();
            string output=Output(c);
            if(SingleLot&&hover>=0&&box.Fits&&problem==null&&(k==Kind.School||k==Kind.Clinic))
                output=pinnedFacility>=0?"Comparing the pinned queue":FacilityBenefit(c,box);
            Txt(R(x,y+6,131,25),"$"+Catalog.Price(c).ToString("N0"),17,AccentInk,true);
            Txt(R(x+143,y+6,297,25),output,14,TypeInk,true,2);
            string time=Catalog.Duration(c)+" days to build   ·   $"+Catalog.FullUpkeep(c)+" / mo";
            Txt(R(x,y+30,305,23),brushNext?"Click or drag a lot to start painting":time,13,brushNext?AccentInk:SecondaryInk);
            if(c.wings.Custom){
                if(SingleLot&&hover>=0&&box.Fits){
                    var lot=SurveyAccess(c,previewLot,sim.SiteFront(previewLot));
                    var label=lot.fromStreet==null?"Entrance blocked":$"{lot.usable}/{lot.bays.Count} usable bays";
                    Txt(R(x+300,y+30,140,23),label,13,AccessHint(lot)!=null?CautionInk:PositiveInk,true,2);
                }else{
                    int spaces=ParkingRows.Count(c.wings.site,c.Width*16,c.Depth*16);
                    Txt(R(x+310,y+30,130,23),spaces+" planned bays",13,SecondaryInk,true,2);
                }
            }
        }
        void DensityButtons(float x,float y){
            var rule=lotSettings[tool];
            Fill(R(x+97,y,343,30),ChoiceBg,7);
            bool preset=false;
            for(int i=0;i<4;i++){
                var p=LotRules.Preset(i);
                bool active=p.minFloors==rule.minFloors&&p.maxFloors==rule.maxFloors&&p.building==rule.building&&p.parking==rule.parking;
                preset|=active;
                if(PlannerButton(R(x+99+i*85,y+2,84,26),i==0?"Auto":i==1?"Low":i==2?"Medium":"High",active)){
                    p.bands=rule.bands;
                    lotSettings[tool]=p;Preview();
                }
            }
            Txt(R(x+2,y,93,30),preset?"Density":"Custom",13,preset?SecondaryInk:AccentInk,true);
        }

        void WealthButtons(float x,float y,Kind k){
            int mask=lotSettings[tool].bands;
            if(mask==0&&tier[tool]!=0)mask=1<<(tier[tool]-1);
            Txt(R(x+2,y,93,30),k==Kind.Homes?"Income":"Market",13,SecondaryInk,true);
            Fill(R(x+97,y,343,30),ChoiceBg,7);
            if(Catalog.Business(k)){
                int market=ZoneDemand.Market(new Tile{kind=k,income=tier[tool],rules=lotSettings[tool]});
                for(int i=0;i<3;i++){
                    string title=i==0?"Any":i==1?"Basic":"Advanced";
                    if(!PlannerButton(R(x+99+113*i,y+2,112,26),title,i==market))continue;
                    tier[tool]=i==2?3:0;lotSettings[tool].bands=(byte)(i==1?3:0);
                    Preview();
                }
                return;
            }
            for(int i=0;i<=3;i++){
                int bit=i==0?0:1<<(i-1);
                if(!PlannerButton(R(x+99+i*85,y+2,84,26),i==0?"Any":Catalog.Tier(k,i),i==0?mask==0:(mask&bit)!=0))continue;
                mask=i==0?0:mask^bit;
                if(mask==7)mask=0;
                tier[tool]=mask==1?1:mask==2?2:mask==4?3:0;
                lotSettings[tool].bands=(byte)(tier[tool]==0?mask:0);
                Preview();
            }
        }

        int lotSlider;
        void FloorControls(float x,float y,Kind k){
            var rule=lotSettings[tool];
            bool auto=!rule.Planned,changed=false;
            if(auto){
                var sample=new Tile{kind=k,design=design[tool],level=1};
                rule.minFloors=(byte)Architecture.Storeys(sample);
                sample.level=5;
                rule.maxFloors=(byte)Architecture.Storeys(sample);
                rule.building=45;
            }
            bool fixedHeight=rule.minFloors==rule.maxFloors;
            Txt(R(x+2,y,93,30),"Floors",13,SecondaryInk,true);
            int lo=LotStep(x+97,y,fixedHeight?"Set":"Min",rule.minFloors,BuildingWing.MaxFloors,rule.minFloors);
            int hi=fixedHeight?lo:LotStep(x+215,y,"Max",rule.maxFloors,BuildingWing.MaxFloors,rule.maxFloors);
            if(lo!=rule.minFloors)hi=Max(lo,hi);else lo=Min(lo,hi);
            Fill(R(x+333,y,107,30),ChoiceBg,7);
            if(PlannerButton(R(x+335,y+2,103,26),"Exact",fixedHeight)){
                if(fixedHeight){lo=Min(lo,23);hi=Min(24,lo+2);}else hi=lo;
                changed=true;
            }
            changed|=lo!=rule.minFloors||hi!=rule.maxFloors;
            rule.minFloors=(byte)lo;rule.maxFloors=(byte)hi;
            int Share(float left,string title,int id,int value,int min,int max){
                var r=R(left,y+34,208,48);
                if(Action(r,"Share of lot area. At least 10% stays open for paths and greenery."))lotSlider=id;
                if(lotSlider==id){
                    if(!Input.GetMouseButton(0)&&Event.current.type!=EventType.Used)lotSlider=0;
                    else{
                        if(id==2)rule.parkingSpecified=true;
                        value=min+5*RoundToInt(Clamp01((mouseUI.x-left-6)/196)*(max-min)/5f);
                        changed=true;
                    }
                }
                Txt(R(left,y+35,145,23),title,13,SecondaryInk,true);
                Txt(R(left+140,y+35,68,23),auto&&!changed?"Auto":value+"%",14,AccentInk,true,2);
                float w=196f*(value-min)/(max-min);
                Fill(R(left+6,y+66,196,5),ChoiceBg,3);
                if(w>0)Fill(R(left+6,y+66,w,5),AccentInk,3);
                Fill(R(left+w,y+62,13,13),AccentInk,7);
                return value;
            }
            rule.building=(byte)Share(x+3,"Building share",1,rule.building,15,80);
            rule.parking=(byte)Share(x+230,"Parking share",2,Min(rule.parking,90-rule.building),0,90-rule.building);
            if(changed){lotSettings[tool]=rule;Preview();}
        }
        static string ClockText(int minute)=>$"{minute/60%24:00}:{minute%60:00}";
        void GoToLot(int i,float zoom=164){
            if((uint)i>=Count)return;
            i=Footprint.Owner(tiles,i);
            var box=Footprint.At(i,tiles[i]);
            goal=box.Center+Vector3.up*7;
            goalTilt=46;goalDistance=Max(zoom,36*Max(box.Width,box.Depth));
        }
        bool workerProfile;
        void ShowPerson(int lot,int slot,bool asWorker=false){
            Citizen c;
            bool worker=asWorker||tiles[lot].kind!=Kind.Homes;
            bool exists=!worker?sim.TryResident(lot,slot,out c):sim.TryWorker(lot,slot,out c);
            if(!exists){Notify("This person has moved");return;}
            lifeProfile=0;roomRequested=false;explainMood=false;personLot=lot;personSlot=slot;personId=c.Id;workerProfile=worker;
            if(panel!=Panel.Person)Open(Panel.Person);
            GoToLot(c.Home,268);
        }
        void Browse(bool byBus=false,TravelMode mode=TravelMode.Bus){
            int start=Max(personLot+1,0);
            for(int n=0;n<Count;n++){
                int i=(start+n)%Count;
                if(tiles[i].kind!=Kind.Homes||tiles[i].people<=0)continue;
                for(int p=0;p<tiles[i].people;p++)if(!byBus||sim.TryResident(i,p,out Citizen c)&&(c.Travel==mode||UsesMode(c,mode))){ShowPerson(i,p);return;}
            }
            Notify(byBus?"No "+mode.ToString().ToLower()+" commuters yet":"No residents yet");
        }
        void Community(float x,float y){
            var active=panel;
            bool transit=active==Panel.Buses,person=active==Panel.Person;
            var s=sim.Stats;
            if(person&&TalkOpen){TalkSheet(x,y);return;}
            if(person&&lifeProfile==personId&&sim.TryCitizen(personId,out var current)){
                LifeSheet(x,y,current);return;
            }
            Card(R(x,y,351,transit?564:610));
            Icon(transit?33:19,x+32,y+32,24,Mint);
            bool floor=person&&CanOpenFloor();
            Txt(R(x+54,y+14,240,36),transit?"Bus network":person?"Resident profile":"Population",floor?16:19,White,true);
            if(transit&&HudLink(R(x+194,y+14,98,36),compareBuses?"Hide costs":"Compare",Mint))
                compareBuses=!compareBuses;
            if(transit&&compareBuses)CostTable(x-616,y);
            if(!person&&!transit&&Button(R(x+169,y+14,124,36),"Busy floor")){
                VisitBusyFloor();return;
            }
            if(floor&&FloorShortcut(x,y))return;
            if(Sym(R(x+299,y+13,38,38),24,"Close")){Close();return;}
            Fill(R(x+21,y+61,309,1),Line);
            x+=22;y+=76;
            void Row(string label,string value,Color? c=null){
                Txt(R(x,y,152,24),label,14,Muted);
                Txt(R(x+102,y,204,24),value,value.Length>29?10:value.Length>22?12:14,c??White,true,2);y+=28;
            }
            void Rule(){Fill(R(x,y+6,306,1),Line);y+=18;}
            void Bar(string label,int v){
                Txt(R(x,y,113,24),label,14,Muted);
                Fill(R(x+103,y+9,151,6),Soft,3);
                var color=v<45?Rose:v<65?Gold:Mint;
                if(v>0)Fill(R(x+103,y+9,1.51f*v,6),color,3);
                Txt(R(x+257,y,49,24),v+"%",13,color,true,2);y+=21;
            }
            if(transit){BusRoutePanel(x,y);return;}
            if(!person){
                if(HudLink(R(x,y,148,30),"Find an outing  ›",Mint)){FindDayOut();return;}
                Txt(R(x+149,y,157,30),s.Population.ToString("N0")+" residents",15,White,true,2);
                y+=40;
                void Group(int col,string name,int count){
                    var left=x+col*165;
                    Txt(R(left,y,73,26),name,13,Muted);
                    Txt(R(left+72,y,69,26),count.ToString("N0"),14,White,true,2);
                }
                Group(0,"Children",s.Children);Group(1,"Students",s.Students);y+=29;
                Group(0,"Adults",s.Adults);Group(1,"Seniors",s.Seniors);y+=32;
                Rule();
                Txt(R(x,y,156,27),"Commuters",16,White,true);
                Txt(R(x+146,y,160,27),s.AverageCommute+" min average",14,Muted,false,2);
                y+=32;
                bool Commute(string name,int count,TravelMode mode,string hint){
                    var r=R(x,y,306,31);
                    if(r.Contains(mouseUI))Fill(r,Soft,6);
                    Txt(R(x+3,y,158,31),name,14,White);
                    Txt(R(x+160,y,120,31),count.ToString("N0"),14,White,true,2);
                    Txt(R(x+282,y,24,31),"›",17,Mint,true,1);
                    y+=31;
                    if(!Action(r,hint))return false;
                    Browse(true,mode);return true;
                }
                if(Commute("Walk",s.Walkers,TravelMode.Walk,"Meet a walker")||
                   Commute("Cycle",s.Cyclists,TravelMode.Bicycle,"Meet a cyclist")||
                   Commute("Drive",s.Drivers,TravelMode.Car,"Meet a driver")||
                   Commute("Taxi",s.TaxiRiders,TravelMode.Taxi,"Meet a taxi rider")||
                   Commute("Bus",s.BusRiders,TravelMode.Bus,"Meet a bus rider")||
                   Commute("Metro",s.MetroRiders,TravelMode.Metro,"Meet a metro rider")||
                   Commute("Train",s.TrainRiders,TravelMode.Train,"Meet a train rider"))return;
                Fill(R(x,y+3,306,1),Line);
                y+=10;
                Txt(R(x,y,157,19),"1 / 2 changes",12,Muted);
                Txt(R(x,y+18,157,24),$"{s.TransferRiders-s.MultiTransferRiders:N0} / {s.MultiTransferRiders:N0}",14,White,true);
                if(HudLink(R(x+158,y,148,40),"Follow transfer  ›",Mint)){WatchLine(-1,true);return;}
                if(HudLink(R(x,y+40,148,20),$"Drop-offs  {s.SchoolEscorts:N0}",s.SchoolEscorts>0?Mint:Muted)&&s.SchoolEscorts>0){
                    InspectDuty(s.sampleEscort);return;
                }
                if(HudLink(R(x+158,y+40,148,20),$"Site shifts  {s.SiteCommutes:N0}",s.SiteCommutes>0?Mint:Muted)&&s.SiteCommutes>0){
                    InspectDuty(s.sampleCrew);return;
                }
                if(R(x,y+40,306,20).Contains(mouseUI))tip=$"Walk {s.ExtraWalkingLegs:N0} legs · {s.DutyWalkMinutes:N0} min   /   Bike {s.BikeEscorts:N0} · Car {s.CarEscorts:N0} families ({s.DutyDriveMinutes:N0} min)";
                if(PrimaryButton(R(x,y+60,306,30),"Meet a resident")){Browse();return;}
                if(Button(R(x,y+94,148,40),"Visit wings"))VisitOccupant();
                if(Button(R(x+158,y+94,148,40),"Watch parking"))FindParkingArrival();
                return;
            }
            if(!sim.TryCitizen(personId,out var c)){
                if(sim.Region!=null&&sim.Region.LocalPerson(personId)>=0){
                    OpenConnection(personId,true);return;
                }
                Row("Resident","Moved away");
                if(PrimaryButton(R(x,y+12,306,38),"Meet a neighbor"))Browse();
                return;
            }
            Portrait(x,y,55,StreetActor.Look(c),c.Id);
            if(c.Work>=0){
                var employment=R(x+61,y,245,55);
                if(employment.Contains(mouseUI))Fill(employment,Soft,7);
                Txt(R(x+278,y,24,31),"›",17,Mint,true,2);
                if(Action(employment,"Open employment record")){
                    roomRequested=false;selected=c.Work;ListOccupants(true);
                    employeeId=c.Id;workTab=0;GoToLot(selected);return;
                }
            }
            Txt(R(x+67,y,220,31),c.Name,19,White,true);
            string pay=c.HasJob?$"${c.Salary:N0}/mo":c.Income+" income";
            string bio=$"{c.Age}   ·   {c.Occupation}   ·   {pay}";
            Txt(R(x+67,y+30,240,22),bio,Fit(bio,240,13),Muted);
            y+=56;
            string home=(uint)c.Home<tiles.Length?LotTitle(c.Home):"Regional home";
            int place=c.Work>=0?c.Work:c.School;
            string address=(uint)place<tiles.Length?home+"  →  "+LotTitle(place):home;
            string ShortPlace(string name)=>name.Length>21?name.Substring(0,20)+"…":name;
            string route=address.Length>45?ShortPlace(home)+((uint)place<tiles.Length?"  →  "+ShortPlace(LotTitle(place)):""):address;
            Txt(R(x,y,306,20),route,Fit(route,306,13),Pearl,true);
            if(R(x,y,306,20).Contains(mouseUI))tip=address;
            y+=21;
            Row(ClockText((int)(localTime*60)),ActivityAt(c),Mint);
            if(c.Age>=6&&(c.Age<18||c.Career.SchoolDays>0||c.Work>=0)){
                var a=c.Career;
                bool legacy=a.RatedDays<a.SchoolDays;
                string entry=a.Field==Kind.Empty?$"+{a.EntryCredit} at entry":$"+{a.SchoolCredit} in practice";
                string progress=$"Education  ·  {a.InstructionUnits/(double)Career.Unit:0.##} lessons{(legacy?"*":"")} · {entry}";
                Txt(R(x,y,306,22),progress,Fit(progress,306,13),Mint,true);
                bool business=c.Work>=0&&Catalog.Business(c.Employer);
                string next=a.Field==Kind.Empty?(a.EntryCredit>=10?"Entry credit capped":$"{30*(a.EntryCredit+1)-a.FullLessons} full lessons to next entry shift"):
                    (a.Level==1||a.Level==2?$"{c.Merit}/{(a.Level==1?360:1080)} merit · ":"")+sim.PromotionNote(c);
                if(business)next+="  ›";
                var link=R(x,y+21,306,23);
                Txt(link,next,Fit(next,306,13),business?Gold:Pearl);
                if(R(x,y,306,44).Contains(mouseUI))tip=$"{a.SchoolDays} days in school. "+(legacy?"* Earlier instruction unavailable. Prior days retained. ":"")+
                    "30 lessons per entry shift. Four per merit point. Pay bands apply to workers, housing burden to households.";
                if(business&&Action(link,"Review company pay and profit")){
                    ShowBusiness(c.Work);if(firmLot==c.Work)StartReview();return;
                }
                y+=46;
            }else{Row("Education",c.Age<6?"Preschool":"No recorded lessons");Rule();}
            string mood=c.Happiness<45?"Unhappy":c.Happiness<65?"Uneasy":c.Happiness<85?"Content":"Happy";
            Txt(R(x,y,306,21),c.Need=="Content"?mood:$"{mood}   ·   Needs {c.Need.ToLowerInvariant()}",13,c.Happiness<45?Rose:Mint,true);
            y+=22;
            Bar("Happiness",c.Happiness);Bar("Health",c.Health);Bar("Leisure",c.Leisure);
            y+=5;
            if(c.RegionalJob>0&&sim.Region is ParisRegion g&&g.bookings[c.RegionalJob-1].count>0){
                int trip=c.RegionalJob-1;
                int n=g.Rider(trip);
                var worker=g.people[n];var job=g.places[worker.work];
                Row("Work",ParisShort(g.hubs[job.hub].name,20),Mint);
                Row("Out  /  Home",TripTime(worker.leave)+"  /  "+TripTime(worker.finish));
                y+=7;
                if(Button(R(x,y,148,35),"Home"))GoToLot(c.Home);
                if(Button(R(x+158,y,148,35),"Work")){
                    PickTool(0);goal=job.point;goalDistance=145;goalTilt=53;return;
                }
                y+=44;
                if(PrimaryButton(R(x,y,306,36),"Follow in 3D")){
                    StartParisRide(g.bookings[trip].legs[0].train,trip,n);return;
                }
            }else{
            int dest=c.Daytime;
            if(c.MotorTrip&&c.ReturnTime!=c.Outbound)
                Row(CommuteService(c)+"  ·  min",c.Outbound+" out  /  "+c.ReturnTime+" back");
            else Row("Commute",c.Commute==0?"None":(c.UsesTransit&&c.OutMinutes==0?"Walk":CommuteService(c))+"   ·   "+c.Outbound+" min");
            if(c.ClinicLot>=0)Row("Care status",c.Visit.Status((int)(localTime*60)),Gold);
            else Row("Out  /  Return",dest<0?"At home":ClockText(c.RoadArrival-c.Outbound)+"  /  "+ClockText(c.RoadDeparture));
            string change=CommuteNote(c);
            if(change!=null){Txt(R(x,y-3,306,20),change,12,Mint);y+=13;}
            y+=7;
            bool indoors=CanViewRoom(c,localTime);
            float w=indoors?72:98;
            if(Button(R(x,y,w,35),"Home")){roomRequested=false;GoToLot(c.Home);}
            if(Button(R(x+w+6,y,w,35),"Locate")){roomRequested=false;goal=PersonPosition();goalTilt=53;goalDistance=182;}
            if(Button(R(x+2*w+12,y,w,35),c.ClinicAddress>0?"Clinic":c.Work>=0?"Work":c.School>=0?"School":"Park")&&(dest>=0||c.Work>=0)){roomRequested=false;GoToLot(dest>=0?dest:c.Work);}
            if(indoors&&Button(R(x+234,y,72,35),roomActive?"Outside":"Inside"))roomRequested=!roomActive;
            y+=44;
            if(c.Age>=6&&c.Age<18&&c.School<0&&c.ClinicLot<0){
                if(PrimaryButton(R(x,y,306,36),"Find a school seat")){
                    roomRequested=false;InspectLot(c.Home);LocalView(4);pupilId=c.Id;serviceRevision=-1;ReadSource();FrameService();return;
                }
            }else if(c.ClinicLot>=0){
                if(PrimaryButton(R(x,y,306,36),"Patient timeline")){roomRequested=false;selected=c.ClinicLot;OpenCare(1,c.Id);return;}
            }else if(c.Commute>0&&dest>=0){
                if(Button(R(x,y,148,36),dest==c.Home?"Downstairs":"Follow out")){FollowRoutine(c,false);return;}
                if(Button(R(x+158,y,148,36),dest==c.Home?"Upstairs":"Follow home")){FollowRoutine(c,true);return;}
                if(R(x,y,306,36).Contains(mouseUI))tip="Join this trip now or advance to its next departure";
            }else Txt(R(x,y,306,36),dest==c.Home?"Works in this building":"No commute scheduled",14,Muted,false,1);
            }
            y+=46;
            if(traceReturn>=0&&c.Id==traceCitizen&&wallet.rows!=null){
                if(Button(R(x,y,148,35),"Back to street")){
                    if(traceReturn==schoolFocus&&streetPupil==c.Id){BackToFamily();return;}
                    int at=System.Array.FindIndex(wallet.rows,r=>System.Array.IndexOf(r.lots,traceReturn)>=0);
                    if(at<0){traceReturn=-1;Notify("Address changed");return;}
                    OpenProjects();blockPage=at;blockTitle=System.Array.IndexOf(wallet.rows[at].lots,traceReturn);
                    streetFocus=true;detailAddress=traceReturn;GoToLot(traceReturn,112);traceReturn=-1;return;
                }
            }else if(Button(R(x,y,148,35),"Next person")){
                if(personSlot+1<(workerProfile?Catalog.FilledJobs(tiles[personLot]):tiles[personLot].people))ShowPerson(personLot,personSlot+1,workerProfile);else Browse();
            }
            if(Button(R(x+158,y,148,35),"Household"))Open(Panel.Family);
            if(c.UsesTransit&&(c.OutMinutes>0||c.HomeMinutes>0)){
                if(Button(R(x,y+43,148,33),"Watch boarding"))WatchBoarding(c);
                if(Button(R(x+158,y+43,148,33),"Happiness"))explainMood=true;
            }else if(Button(R(x,y+43,306,33),"What affects happiness?"))explainMood=true;
            if(PrimaryButton(R(x,y+84,148,36),"Talk")){OpenTalk(c.Id);return;}
            if(Button(R(x+158,y+84,148,36),"Friends & plans")){
                roomRequested=false;lifeProfile=c.Id;
            }
        }
    }
}
