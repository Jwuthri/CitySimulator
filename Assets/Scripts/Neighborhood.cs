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
            Card(R(x,20,482,66));
            void Tab(int number,int icon,string title,string hint,Panel tab){
                Rect r=R(x+7+78*number,25,77,56);
                bool active=panel==tab || tab==Panel.People&&panel==Panel.Person || tab==Panel.Housing&&(panel==Panel.Property||panel==Panel.Family);
                if(active||r.Contains(mouseUI))Fill(r,active?Selected:Soft,11);
                if(active)Outline(r,Mint,11);
                var tint=active||tab==Panel.Overview?Mint:White;
                Icon(icon,r.center.x,42,21,tint);
                Txt(R(r.x,54,r.width,21),title,12,tint,true,1);
                if(Action(r,hint)){
                    if(tab==Panel.Overview)ShowOverview();
                    else if(tab==Panel.Rail)OpenRail();
                    else Open(tab);
                }
            }
            Tab(0,28,"Overview","City highlights and destinations",Panel.Overview);
            Tab(1,33,"Buses","Edit bus lines  /  V",Panel.Buses);
            if(RealRegion.Active)Tab(2,40,"Rail","Subways and regional trains  /  Y",Panel.Rail);
            else Tab(2,38,"Metro","Metro lines  /  U",Panel.Metro);
            Tab(3,19,"People","Meet a resident  /  P",Panel.People);
            Tab(4,39,"Housing","Prices and household finances  /  F",Panel.Housing);
            Tab(5,11,"Cities","Choose a city or a new landscape",Panel.New);
        }
        void Picker(){
            if(tool==12){ParkPicker();return;}
            float x=22,y=100;
            Kind k=(Kind)tool;
            bool zoned=Zoned(k);
            bool leisure=k==Kind.Park;
            int width=k==Kind.Homes?450:leisure?400:360;
            Card(R(x,y,width+32,leisure?460:zoned?403:337));
            Icon(tool,x+32,y+29,23,Palette(tool));
            Txt(R(x+54,y+11,208,36),leisure?"Parks & venues":k==Kind.Clinic?"Health care":Names[tool],19,White,true);
            if(Button(R(x+width-153,y+12,133,34),"Build preview",panel==Panel.Study))ToggleStudy();
            if(Sym(R(x+width-18,y+10,38,38),24,"Cancel construction")){PickTool(0);return;}
            int n=leisure?4:k==Kind.Homes?5:zoned?4:3;
            float col=(float)width/n;
            x+=16;y+=58;
            for(int i=0;i<(leisure?Catalog.LastParkDesign:n);i++){
                if(i==n)y+=119;
                int d=zoned?i:i+1;
                var r=R(x+(i%n)*col+2,y,col-4,111);
                bool active=design[tool]==d;
                Fill(r,active?Mint:r.Contains(mouseUI)?Muted:Line,5);
                Fill(R(r.x+1.5f,y+1.5f,r.width-3,108),active?Selected:Soft,4);
                if(Event.current.type==EventType.Repaint && d>0){
                    Texture picture=cards.Preview(k,d,tier[tool]);
                    if(picture)GUI.DrawTexture(R(r.center.x-40,y+6,80,76),picture,ScaleMode.ScaleToFit,true);
                }else if(d==0)Icon(tool,r.center.x,y+45,35,active?Mint:Muted);
                Txt(R(r.x,y+80,r.width,26),Catalog.Choice(k,d),12,active?Mint:White,true,1);
                if(Action(r)){design[tool]=d;preferredSize[tool]=default;Preview();}
            }
            y+=124;
            if(zoned){
                Txt(R(x+3,y,300,20),k==Kind.Homes?"Household income":"Market segment",13,Muted,true);
                for(int i=0;i<4;i++)if(Button(R(x+i*width/4f+2,y+26,width/4f-4,32),Catalog.Tier(k,i),tier[tool]==i)){tier[tool]=i;Preview();}
                y+=67;
            }
            FootprintPicker(x,ref y,width);
            if(SingleLot && hover>=0 && !Placement().Fits){
                Txt(R(x+3,y,width-6,44),problem??"Choose a site inside the map",15,Rose,true);
                return;
            }
            Tile c=Choice();
            Txt(R(x+3,y,147,22),"$"+Catalog.Price(c).ToString("N0")+(Painting?" / lot":" total"),15,Gold,true);
            Txt(R(x+135,y,width-139,22),Output(c),14,White,true,2);
            Txt(R(x+3,y+23,354,20),Catalog.Duration(c)+" days to build"+(zoned?" once development starts":"    ·    $"+Catalog.FullUpkeep(c)+(Catalog.StaffLimited(c)?" / mo fully staffed":" monthly upkeep")),13,Muted);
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
                for(int p=0;p<tiles[i].people;p++)if(!byBus||sim.TryResident(i,p,out Citizen c)&&UsesMode(c,mode)){ShowPerson(i,p);return;}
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
                Row("Walk",s.Walkers.ToString("N0"));
                Row("Drive",s.Drivers.ToString("N0"));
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
            Row("Commute",c.Commute==0?"None":(c.Travel>=TravelMode.Bus&&c.OutMinutes==0?"Walk":CommuteService(c))+"   ·   "+c.Outbound+" min");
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
