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
                Rect r=R(x+7+78*number,18,77,60);
                bool active=panel==tab || tab==Panel.People&&panel==Panel.Person ||
                    tab==Panel.Housing&&(panel==Panel.Property||panel==Panel.Family);
                bool over=r.Contains(mouseUI);
                if(over)Fill(R(r.x,r.y+12,r.width,36),Soft,5);
                Txt(r,title,14,active?Gold:over?White:Muted,true,1);
                if(active)Fill(R(r.x+9,r.yMax-3,r.width-18,3),Gold,1);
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
        }
        bool UsesShelf=>Zoned((Kind)tool) || (Kind)tool==Kind.School || (Kind)tool==Kind.Clinic;
        void Picker(){
            if(tool==12){ParkPicker();return;}
            float x=22,y=100;
            Kind k=(Kind)tool;
            if(UsesShelf){LotShelf(k);return;}
            bool leisure=k==Kind.Park;
            int width=leisure?500:440;
            Card(R(x,y,width+32,Catalog.Response(k)?381:500));
            Icon(ToolIcon(tool),x+32,y+29,23,Palette(tool));
            Txt(R(x+54,y+11,208,36),leisure?"Parks & venues":Names[tool],19,White,true);
            if(Button(R(x+width-153,y+12,133,34),"Build preview",panel==Panel.Study))ToggleStudy();
            if(Sym(R(x+width-18,y+10,38,38),24,"Cancel construction")){PickTool(0);return;}
            int n=leisure?5:3;
            float col=(float)width/n;
            x+=16;y+=58;
            float cell=111;
            for(int i=0;i<Catalog.LastDesign(k);i++){
                if(i==n)y+=cell+8;
                int d=i+1;
                var r=R(x+(i%n)*col+2,y,col-4,cell);
                bool active=design[tool]==d;
                Fill(r,active?Mint:r.Contains(mouseUI)?Muted:Line,5);
                Fill(R(r.x+1.5f,y+1.5f,r.width-3,cell-3),active?Selected:Soft,4);
                if(Event.current.type==EventType.Repaint){
                    Texture picture=cards.Preview(k,d,tier[tool]);
                    if(picture)GUI.DrawTexture(R(r.center.x-40,y+5,80,cell-32),picture,ScaleMode.ScaleToFit,true);
                }
                Txt(R(r.x,y+cell-30,r.width,26),Catalog.Choice(k,d),12,active?Mint:White,true,1);
                if(Action(r)){design[tool]=d;preferredSize[tool]=default;Preview();}
            }
            y+=cell+13;
            FootprintPicker(x,ref y,width);
            Txt(R(x+3,y,110,31),"Site size",14,White,true);
            for(int i=0;i<3;i++)if(Button(R(x+112+i*109,y,103,31),i==0?"Small":i==1?"Medium":"Large")){
                preferredSize[tool]=Vector2Int.one*(i+1);Preview();
            }
            y+=40;
            if(SingleLot && hover>=0 && !Placement().Fits){
                Txt(R(x+3,y,width-6,44),problem??"Choose a site inside the map",15,Rose,true);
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
        float ShelfY=>H-(Zoned((Kind)tool)?516:480);
        static readonly Color32 Harbor=Solid(0x142f32,247),Recess=Solid(0x081c21,178);
        void LotCard(Rect bounds){
            Card(bounds,19);Fill(bounds,highContrast?Solid(0x071d20):Harbor,11);
            Outline(bounds,Solid(0x95ccb2,highContrast?(byte)201:(byte)117),11);
        }
        bool LotTab(Rect r,string title,bool active=false,string hint=null){
            bool hot=r.Contains(mouseUI);
            if(active||hot)Fill(r,active?Solid(0x31635a):Solid(0x244a4c),6);
            Txt(r,title,13,active?Solid(0xbef6d7):hot?White:Solid(0xb7ceca),true,1);
            return Action(r,hint);
        }
        int LotStep(float x,float y,string caption,int value,int limit,int shown){
            int trim=caption.Length==1?22:0;
            Fill(R(x,y,112-trim,30),Recess,7);
            Txt(R(x+6,y,39,30),caption,12,Muted,true);
            x-=trim;
            if(Sym(R(x+40,y+2,22,26),23,"Decrease "+caption.ToLowerInvariant()))value--;
            Txt(R(x+58,y,28,30),shown.ToString(),15,White,true,1);
            if(Sym(R(x+86,y+2,24,26),22,"Increase "+caption.ToLowerInvariant()))value++;
            return Clamp(value,1,limit);
        }
        void LotShelf(Kind k){
            if(dockMenu>=0)return;
            bool zone=Zoned(k);
            float x=ShelfX,y=ShelfY;
            LotCard(R(x,y,472,zone?378:342));
            Fill(R(x+14,y+10,29,29),Solid(0xffffff,19),15);
            Icon(ToolIcon(tool),x+28.5f,y+24.5f,18,Palette(tool));
            string name=k==Kind.Clinic?"Health":Names[tool];
            Txt(R(x+51,y+6,215,36),name+"  /  "+Catalog.Choice(k,design[tool]),16,White,true);
            if(LotTab(R(x+262,y+9,66,30),"3D view",panel==Panel.Study,"Preview construction stages")){ToggleStudy();return;}
            var paint=R(x+335,y+9,92,30);
            Fill(paint,brushNext?Gold:Solid(0x634f32),7);
            Txt(paint,"Site brush",13,brushNext?Ink:Gold,true,1);
            if(Action(paint,"Click or drag a single lot, then paint before you buy")){
                brushNext=!brushNext;freeShape=paintLots=rowLots=followRoad=false;corners.Clear();Preview();
            }
            if(Sym(R(x+430,y+8,34,32),24,"Cancel placement")){PickTool(0);return;}
            x+=16;y+=49;
            int count=0;
            for(int d=zone?0:1;d<=Catalog.LastDesign(k);d++)if(Catalog.Offered(k,d))count++;
            float step=440f/count;
            Fill(R(x,y,440,57),Recess,8);
            int slot=0;
            for(int d=zone?0:1;d<=Catalog.LastDesign(k);d++){
                if(!Catalog.Offered(k,d))continue;
                var r=R(x+slot++*step+2,y+2,step-4,53);
                bool active=design[tool]==d;
                if(active||r.Contains(mouseUI))Fill(r,active?Solid(0x31635a):Solid(0x26484a),7);
                if(d==0){
                    Icon(ToolIcon(tool),r.center.x,y+21,21,active?Mint:Muted);
                    Txt(R(r.x,y+32,r.width,20),"Auto",11,White,true,1);
                }else if(Event.current.type==EventType.Repaint){
                    var picture=cards.Preview(k,d,tier[tool]);
                    var art=r;
                    if(k==Kind.Offices){
                        art.width=54;
                        Txt(R(r.x+54,r.y,r.width-56,r.height),Catalog.Choice(k,d),12,active?Mint:White,true);
                    }
                    if(picture)GUI.DrawTexture(art,picture,ScaleMode.ScaleToFit,true);
                }
                if(active)Fill(R(r.center.x-14,y+53,28,3),Gold,2);
                if(Action(r,Catalog.Choice(k,d))){copiedStyle=default;design[tool]=d;preferredSize[tool]=default;Preview();}
            }
            y+=67;
            if(zone){
                Fill(R(x,y,249,30),Recess,7);
                void Mode(int mode,float left,float width,string title,bool active,string hint){
                    if(!LotTab(R(x+left,y+2,width,26),title,active,hint))return;
                    corners.Clear();freeShape=mode==4;followRoad=mode==3;rowLots=mode==1||followRoad;paintLots=mode==2;
                    if(mode!=0)brushNext=false;
                    Preview();
                }
                Mode(0,2,54,"Single",SingleLot,"Click to place one lot or drag to size");
                Mode(1,57,41,"Row",RowLots&&!followRoad,"Drag to repeat lots of the same size");
                Mode(3,99,62,"Follow",FollowRoad,"Drag beside a road   ·   Hold Shift to measure only");
                Mode(2,162,38,"Fill",Painting,"Drag to zone separate 1 × 1 lots");
                Mode(4,201,46,"Free",FreeLot,"Draw the street edge first, then click each corner");
            }else{
                Txt(R(x+2,y,98,30),"Lot size",13,Muted,true);
                if(LotTab(R(x+116,y,78,30),"Reset",false,"Restore the default lot size")){preferredSize[tool]=default;Preview();}
            }
            var box=Placement();
            if(FreeLot){
                Txt(R(x+255,y,95,30),corners.Count+" corners",13,Mint,true,1);
                if(LotTab(R(x+350,y,90,30),"Undo point",false,"Right-click to undo the last corner"))UndoCorner();
            }else if(Painting)Txt(R(x+252,y,188,30),"Drag to fill with 1 × 1 lots",13,Mint,true,1);
            else{
                var size=Preferred(tool);
                var next=new Vector2Int(LotStep(x+(zone?255:210),y,zone?"W":"Width",size.x,Footprint.MaxSide,box.Width),
                    LotStep(x+(zone?350:328),y,zone?"D":"Depth",size.y,Footprint.MaxSide,box.Depth));
                if(next!=size){preferredSize[tool]=next;Preview();}
            }
            y+=36;
            DensityButtons(x,y);
            if(zone){y+=36;WealthButtons(x,y,k);}
            y+=40;
            FloorControls(x,y,k);
            y+=85;
            Fill(R(x,y,440,1),Solid(0xb4ebd4,61));
            if(SingleLot && hover>=0 && !box.Fits){
                Txt(R(x,y,440,54),problem??"Choose a site inside the map",14,Rose,true);
                return;
            }
            var c=Choice();
            if(FreeLot){
                Txt(R(x,y+6,436,24),problem??(frontParcels.Count==0?"Mark the street edge, then add corners":$"{frontArea:N0} m²    ·    {frontBays} marked bays    ·    ${price:N0}"),15,problem==null?Mint:Rose,true);
                Txt(R(x,y+31,436,22),"4–24 corners   ·   Click the first to buy   ·   Esc clears the outline",13,Muted);
                return;
            }
            if((FollowRoad||singleBend)&&hover>=0&&frontParcels.Count>0&&!studyingFront){
                int spaces=frontBays;
                Txt(R(x,y+6,165,25),"$"+price.ToString("N0")+" total",17,problem==null?Gold:Rose,true);
                Txt(R(x+154,y+6,286,25),$"{frontParcels.Count} curved "+(frontParcels.Count==1?"lot":"lots")+$"   ·   {frontArea:N0} m²",14,White,true,2);
                Txt(R(x,y+30,300,23),"Width along curb   ·   Depth up to "+(c.Depth*16)+" m",13,Muted);
                Txt(R(x+300,y+30,140,23),spaces+" marked "+(spaces==1?"bay":"bays"),13,Mint,true,2);
                return;
            }
            string output=Output(c);
            if(zone && c.rules.Planned && c.rules.Levels>1 && !Catalog.Mixed(c)){
                var grown=c;grown.level=c.rules.Levels;grown.rules.SetHeight(ref grown.wings,grown.level);
                output=Catalog.Capacity(c).ToString("N0")+"–"+Output(grown);
            }
            Txt(R(x,y+6,131,25),"$"+Catalog.Price(c).ToString("N0")+(Painting||RowLots?" / lot":""),17,Gold,true);
            Txt(R(x+143,y+6,297,25),output,14,White,true,2);
            string time=Catalog.Duration(c)+" days to build"+(zone?" after sale":"   ·   $"+Catalog.FullUpkeep(c)+" / mo");
            Txt(R(x,y+30,305,23),brushNext?"Click or drag a lot to start painting":time,13,brushNext?Gold:Muted);
            if(c.wings.Custom){
                bool side=SingleLot && hover>=0 && box.Fits && view.LotFacing(previewLot.Address,previewLot.SizeTile(c,previewLot.Address))%180!=0;
                int spaces=ParkingRows.Count(c.wings.site,(side?c.Depth:c.Width)*16,(side?c.Width:c.Depth)*16);
                Txt(R(x+310,y+30,130,23),spaces+" parking spaces",13,spaces==0&&c.rules.parking>0?Gold:Mint,true,2);
            }
        }
        void DensityButtons(float x,float y){
            var rule=lotSettings[tool];
            Fill(R(x+97,y,343,30),Recess,7);
            bool preset=false;
            for(int i=0;i<4;i++){
                var p=LotRules.Preset(i);
                bool active=p.minFloors==rule.minFloors&&p.maxFloors==rule.maxFloors&&p.building==rule.building&&p.parking==rule.parking;
                preset|=active;
                if(LotTab(R(x+99+i*85,y+2,84,26),i==0?"Auto":i==1?"Low":i==2?"Medium":"High",active)){
                    p.bands=rule.bands;
                    lotSettings[tool]=p;Preview();
                }
            }
            Txt(R(x+2,y,93,30),preset?"Density":"Custom",13,preset?Muted:Mint,true);
        }

        void WealthButtons(float x,float y,Kind k){
            int mask=lotSettings[tool].bands;
            if(mask==0&&tier[tool]!=0)mask=1<<(tier[tool]-1);
            Txt(R(x+2,y,93,30),k==Kind.Homes?"Income":"Market",13,Muted,true);
            Fill(R(x+97,y,343,30),Recess,7);
            if(Catalog.Business(k)){
                int market=ZoneDemand.Market(new Tile{kind=k,income=tier[tool],rules=lotSettings[tool]});
                for(int i=0;i<3;i++){
                    string title=i==0?"Any":i==1?"Basic":"Advanced";
                    if(!LotTab(R(x+99+113*i,y+2,112,26),title,i==market))continue;
                    tier[tool]=i==2?3:0;lotSettings[tool].bands=(byte)(i==1?3:0);
                    Preview();
                }
                return;
            }
            for(int i=0;i<=3;i++){
                int bit=i==0?0:1<<(i-1);
                if(!LotTab(R(x+99+i*85,y+2,84,26),i==0?"Any":Catalog.Tier(k,i),i==0?mask==0:(mask&bit)!=0))continue;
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
            Txt(R(x+2,y,93,30),"Floors",13,Muted,true);
            int lo=LotStep(x+97,y,fixedHeight?"Set":"Min",rule.minFloors,BuildingWing.MaxFloors,rule.minFloors);
            int hi=fixedHeight?lo:LotStep(x+215,y,"Max",rule.maxFloors,BuildingWing.MaxFloors,rule.maxFloors);
            if(lo!=rule.minFloors)hi=Max(lo,hi);else lo=Min(lo,hi);
            Fill(R(x+333,y,107,30),Recess,7);
            if(LotTab(R(x+335,y+2,103,26),"Exact",fixedHeight)){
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
                        value=min+5*RoundToInt(Clamp01((mouseUI.x-left-6)/196)*(max-min)/5f);
                        changed=true;
                    }
                }
                Txt(R(left,y+35,145,23),title,13,Muted,true);
                Txt(R(left+140,y+35,68,23),auto&&!changed?"Auto":value+"%",14,Mint,true,2);
                float w=196f*(value-min)/(max-min);
                Fill(R(left+6,y+66,196,5),Recess,3);
                if(w>0)Fill(R(left+6,y+66,w,5),Mint,3);
                Fill(R(left+w,y+62,13,13),Gold,7);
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
            if(person&&lifeProfile==personId&&sim.TryCitizen(personId,out var current)){
                LifeSheet(x,y,current);return;
            }
            Card(R(x,y,351,transit?564:610));
            Icon(transit?33:19,x+32,y+32,24,Mint);
            bool floor=person&&CanOpenFloor();
            Txt(R(x+54,y+14,240,36),transit?"Bus network":person?"Resident profile":"Population",floor?16:19,White,true);
            if(!person&&!transit&&Button(R(x+169,y+14,124,36),"Busy floor",true)){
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
                Txt(R(x+257,y,49,24),v+"%",13,color,true,2);y+=27;
            }
            if(transit){BusRoutePanel(x,y);return;}
            if(!person){
                if(Button(R(x,y,148,27),"Find an outing",true)){FindDayOut();return;}
                Txt(R(x+152,y,154,26),s.Population.ToString("N0")+" residents",14,White,true,2);y+=28;
                Row("Children",s.Children.ToString("N0"));
                Row("Students",s.Students.ToString("N0"));
                Row("Adults",s.Adults.ToString("N0"));
                Row("Seniors",s.Seniors.ToString("N0"));
                Rule();
                if(Action(R(x,y,306,27),"Meet a cyclist")){Browse(true,TravelMode.Bicycle);return;}
                Row("Walk / cycle  ›",$"{s.Walkers:N0}  /  {s.Cyclists:N0}",Mint);
                if(Action(R(x,y,306,27),"Meet a taxi rider")){Browse(true,TravelMode.Taxi);return;}
                Row("Drive / taxi  ›",$"{s.Drivers:N0}  /  {s.TaxiRiders:N0}",Mint);
                Row("Take the bus",s.BusRiders.ToString("N0"));
                Row("Take the metro",s.MetroRiders.ToString("N0"));
                Row("Take a train",s.TrainRiders.ToString("N0"));
                Row("1 / 2 changes",(s.TransferRiders-s.MultiTransferRiders).ToString("N0")+"  /  "+s.MultiTransferRiders.ToString("N0"),Gold);
                Row("Average trip",s.AverageCommute+" min");
                y+=16;
                if(Button(R(x,y,148,40),"Meet a resident"))Browse();
                if(Button(R(x+158,y,148,40),"Follow transfer",true))WatchLine(-1,true);
                if(Button(R(x,y+49,98,40),"Bus rider"))Browse(true);
                if(Button(R(x+104,y+49,98,40),"Metro rider"))Browse(true,TravelMode.Metro);
                if(Button(R(x+208,y+49,98,40),"Train rider"))Browse(true,TravelMode.Train);
                if(Button(R(x,y+98,148,40),"Visit wings"))VisitOccupant();
                if(Button(R(x+158,y+98,148,40),"Watch parking"))FindParkingArrival();
                return;
            }
            if(!sim.TryCitizen(personId,out var c)){
                Row("Resident","Moved away");
                if(Button(R(x,y+12,306,38),"Meet a neighbor",true))Browse();
                return;
            }
            Portrait(x,y,55,StreetActor.Look(c));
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
            Txt(R(x+67,y+31,240,23),c.Age+"   ·   "+c.Occupation+"   ·   "+c.Income+" income",12,Muted);
            y+=65;
            Row(ClockText((int)(localTime*60))+"   Local time",ActivityAt(c),Mint);
            Row("Current need",c.Need);
            Rule();
            Bar("Happiness",c.Happiness);Bar("Health",c.Health);Bar("Leisure",c.Leisure);
            Rule();
            int dest=c.Daytime;
            Row("Commute",c.Commute==0?"None":(c.UsesTransit&&c.OutMinutes==0?"Walk":CommuteService(c))+"   ·   "+c.Outbound+" min");
            if(c.ClinicLot>=0)Row("Care status",c.Visit.Status((int)(localTime*60)),Gold);
            else Row("Out  /  Return",dest<0?"At home":ClockText(c.RoadArrival-c.Outbound)+"  /  "+ClockText(c.RoadDeparture));
            y+=7;
            bool indoors=CanViewRoom(c,localTime);
            float w=indoors?72:98;
            if(Button(R(x,y,w,35),"Home")){roomRequested=false;GoToLot(c.Home);}
            if(Button(R(x+w+6,y,w,35),"Locate")){roomRequested=false;goal=PersonPosition();goalTilt=53;goalDistance=182;}
            if(Button(R(x+2*w+12,y,w,35),c.ClinicAddress>0?"Clinic":c.Work>=0?"Work":c.School>=0?"School":"Park")&&(dest>=0||c.Work>=0)){roomRequested=false;GoToLot(dest>=0?dest:c.Work);}
            if(indoors&&Button(R(x+234,y,72,35),roomActive?"Outside":"Inside",true))roomRequested=!roomActive;
            y+=44;
            if(c.ClinicLot>=0){
                if(Button(R(x,y,306,36),"Patient timeline",true)){roomRequested=false;selected=c.ClinicLot;OpenCare(1,c.Id);return;}
            }else if(c.Commute>0&&dest>=0){
                if(Button(R(x,y,148,36),dest==c.Home?"Downstairs":"Follow out",true)){FollowRoutine(c,false);return;}
                if(Button(R(x+158,y,148,36),dest==c.Home?"Upstairs":"Follow home",true)){FollowRoutine(c,true);return;}
                if(R(x,y,306,36).Contains(mouseUI))tip="Join this trip now or advance to its next departure";
            }else Txt(R(x,y,306,36),dest==c.Home?"Works in this building":"No commute scheduled",14,Muted,false,1);
            y+=46;
            if(Button(R(x,y,148,35),"Next person")){
                if(personSlot+1<(workerProfile?Catalog.FilledJobs(tiles[personLot]):tiles[personLot].people))ShowPerson(personLot,personSlot+1,workerProfile);else Browse();
            }
            if(Button(R(x+158,y,148,35),"Household",true))Open(Panel.Family);
            if(c.OutMinutes>0||c.HomeMinutes>0){
                if(Button(R(x,y+43,148,33),"Watch boarding"))WatchBoarding(c);
                if(Button(R(x+158,y+43,148,33),"Happiness"))explainMood=true;
            }else if(Button(R(x,y+43,306,33),"What affects happiness?"))explainMood=true;
            if(Button(R(x,y+84,306,36),"Friends & plans",true)){
                roomRequested=false;lifeProfile=c.Id;
            }
        }
    }
}
