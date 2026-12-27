using System;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        void QuickMenu(){
            float x=(W-129-484)*.5f;
            Card(R(x,25,484,56));
            void Tab(int number,int icon,string title,string hint,Panel tab){
                Rect r=R(x+7+94*number,32,93,42);
                bool active=tab!=Panel.None&&panel==tab || tab==Panel.People&&panel==Panel.Person;
                if(active||r.Contains(mouseUI))Fill(r,active?Solid(0x27555c):Soft,10);
                Icon(icon,r.x+20,53,20,active?Mint:Muted);
                Txt(R(r.x+33,32,57,42),title,14,active?Mint:White,true);
                if(Action(r,hint)){if(tab==Panel.None)Region();else if(tab==Panel.Rail)OpenRail();else Open(tab);}
            }
            Tab(0,33,"Buses","Edit bus lines  /  V",Panel.Buses);
            Tab(1,38,"Rail","Metro and trains  /  L",Panel.Rail);
            Tab(2,19,"People","Meet a resident  /  P",Panel.People);
            Tab(3,34,"Region","See the whole map  /  M",Panel.None);
            Tab(4,11,"Cities","Choose a city or a new landscape",Panel.New);
        }
        void Picker(int tool){
            float x=22,y=100;
            Kind k=(Kind)tool;
            bool zoned=Zoned(k);
            Card(R(x,y,392,zoned?310:244));
            Icon(tool,x+32,y+29,23,Palette(tool));
            Txt(R(x+54,y+11,208,36),Names[tool],19,White,true);
            if(panel==Panel.Site)Txt(R(x+180,y+12,147,34),"Site design",14,Mint,true,2);
            else if(Button(R(x+207,y+12,133,34),"Build preview",panel==Panel.Study))ToggleStudy();
            if(Sym(R(x+342,y+10,38,38),24,"Cancel construction")){PickTool(0);return;}
            int n=zoned?4:3;
            float col=360f/n;
            x+=16;y+=58;
            for(int i=0;i<n;i++){
                int d=zoned?i:i+1;
                var r=R(x+i*col+2,y,col-4,111);
                bool active=design[tool]==d;
                Fill(r,active?Mint:r.Contains(mouseUI)?Muted:Line,11);
                Fill(R(r.x+1.5f,y+1.5f,r.width-3,108),active?Solid(0x285358):Soft,10);
                if(Event.current.type==EventType.Repaint && d>0){
                    Texture picture=cards.Preview(k,d,tier[tool]);
                    if(picture)GUI.DrawTexture(R(r.center.x-40,y+6,80,76),picture,ScaleMode.ScaleToFit,true);
                }else if(d==0)Icon(tool,r.center.x,y+45,35,active?Mint:Muted);
                Txt(R(r.x,y+80,r.width,26),Catalog.Choice(k,d),12,active?Mint:White,true,1);
                if(Action(r)){design[tool]=d;Preview();}
            }
            y+=124;
            if(zoned){
                Txt(R(x+3,y,300,20),k==Kind.Homes?"Household income":"Market segment",13,Muted,true);
                for(int i=0;i<4;i++)if(Button(R(x+i*90+2,y+26,86,32),Catalog.Tier(k,i),tier[tool]==i)){tier[tool]=i;Preview();}
                y+=67;
            }
            Tile c=ChoiceFor(tool);
            string feature=zoned?(c.design==0?"Auto density":Catalog.Capacity(c)+(k==Kind.Homes?" residents":" jobs")+" at level 1"):
                Catalog.Supply(c)>0?Catalog.Supply(c).ToString("N0")+" units":(Catalog.Radius(c)+(wallet.Outreach&&k!=Kind.Park?5:0))+" lot radius";
            Txt(R(x+3,y,136,22),"$"+Catalog.Price(c).ToString("N0")+" / lot",15,Gold,true);
            Txt(R(x+132,y,224,22),feature,14,White,true,2);
            Txt(R(x+3,y+23,354,20),Catalog.Duration(c)+" days to build"+(panel==Panel.Site?"":zoned?" once development starts":"    ·    $"+Catalog.Upkeep(c)+" monthly upkeep"),13,Muted);
        }
        static string ClockText(int minute)=>$"{minute/60%24:00}:{minute%60:00}";
        void GoToLot(int i,float zoom=164){
            if((uint)i>=Count)return;
            goal=Address(i)+Vector3.up*7;
            goalTilt=46;goalDistance=zoom;
        }
        void ShowPerson(int lot,int slot){
            Citizen c;
            bool exists=tiles[lot].kind==Kind.Homes?sim.TryResident(lot,slot,out c):sim.TryWorker(lot,slot,out c);
            if(!exists){Notify("This person has moved");return;}
            personLot=lot;personSlot=slot;personId=c.Id;
            if(panel!=Panel.Person)Open(Panel.Person);
            GoToLot(c.Home,268);
        }
        void Browse(bool byBus=false,TravelMode mode=TravelMode.Bus){
            int start=Max(personLot+1,0);
            for(int n=0;n<Count;n++){
                int i=(start+n)%Count;
                if(tiles[i].kind!=Kind.Homes||tiles[i].people<=0)continue;
                for(int p=0;p<tiles[i].people;p++)if(!byBus||sim.TryResident(i,p,out Citizen c)&&c.Travel==mode){ShowPerson(i,p);return;}
            }
            Notify(byBus?"No "+mode.ToString().ToLower()+" commuters yet":"No residents yet");
        }
        void Community(float x,float y){
            var active=panel;
            bool transit=active==Panel.Buses,person=active==Panel.Person;
            var s=sim.Stats;
            Card(R(x,y,351,transit?564:person?554:539));
            Icon(transit?33:19,x+32,y+32,24,Mint);
            Txt(R(x+54,y+14,240,36),transit?"Bus network":person?"Resident profile":"Population",19,White,true);
            if(Sym(R(x+299,y+13,38,38),24,"Close")){Close();return;}
            Fill(R(x+21,y+61,309,1),Line);
            x+=22;y+=76;
            void Row(string label,string value,Color? c=null){
                Txt(R(x,y,152,24),label,14,Muted);
                Txt(R(x+115,y,191,24),value,14,c??White,true,2);y+=28;
            }
            void Rule(){Fill(R(x,y+6,306,1),Line);y+=18;}
            void Bar(string label,int v){
                Txt(R(x,y,113,24),label,14,Muted);
                Fill(R(x+103,y+9,151,6),Soft,3);
                var color=v<45?Rose:v<65?Gold:Mint;
                if(v>0)Fill(R(x+103,y+9,1.51f*v,6),color,3);
                Txt(R(x+257,y,49,24),v+"%",13,color,true,2);y+=27;
            }
            if(transit){
                for(int i=0;i<BusNetwork.LineCount;i++){
                    Rect r=R(x+39*i,y,33,33);
                    Color32 color=BusNetwork.Color(i);color.a=255;
                    if(busIndex==i||r.Contains(mouseUI))Fill(R(r.x-2,y-2,37,37),White,10);
                    Fill(r,Ink,9);
                    Fill(R(r.x+2,y+2,29,29),color,7);
                    Txt(r,(i+1).ToString(),15,Ink,true,1);
                    if(Action(r,"Edit line "+(i+1))){busIndex=i;Preview();}
                }
                y+=46;
                var l=buses.Lines[busIndex];
                Row("Line "+(busIndex+1),l.Broken?"Missing street":l.Active?"In service":l.stops.Length==0?"New line":"Add a second stop",l.Broken?Rose:Mint);
                Row("Stops",l.stops.Length+" / 24");
                Row("Circuit",l.Metres.ToString("N0")+" m");
                Row("Fleet",l.Fleet+" buses");
                Row("Daily boardings",l.Riders.ToString("N0"));
                Row("Waiting / aboard",l.Waiting+" / "+l.Onboard);
                Row("Line cost","$"+l.Cost+" / mo",Gold);
                Rule();
                Row("Network fares","$"+s.BusRevenue+" / mo",Mint);
                Row("Network cost","$"+s.BusExpense+" / mo",Gold);
                y+=5;
                Txt(R(x,y,310,22),"Click streets in order. Each stop costs $250.",13,White);
                Txt(R(x,y+21,310,22),"Click a stop again to remove it. Lines loop.",13,Muted);
                y+=57;
                if(Button(R(x,y,148,36),"View first stop")&&l.stops.Length>0){GoToLot(l.stops[0],145);goalTilt=60;}
                if(Button(R(x+158,y,148,36),"Clear line"))ChangeStop(-1);
                if(Button(R(x,y+44,306,36),"Meet a bus rider",true))Browse(true);
                return;
            }
            if(!person){
                Row("Residents",s.Population.ToString("N0"),Mint);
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
                Row("Average trip",s.AverageCommute+" min");
                y+=16;
                if(Button(R(x,y,306,40),"Meet a resident",true))Browse();
                if(Button(R(x,y+49,98,40),"Bus rider"))Browse(true);
                if(Button(R(x+104,y+49,98,40),"Metro rider"))Browse(true,TravelMode.Metro);
                if(Button(R(x+208,y+49,98,40),"Train rider"))Browse(true,TravelMode.Train);
                return;
            }
            if(!sim.TryCitizen(personId,out var c)){
                Row("Resident","Moved away");
                if(Button(R(x,y+12,306,38),"Meet a neighbor",true))Browse();
                return;
            }
            Txt(R(x,y,305,31),c.Name,21,White,true);
            Txt(R(x,y+33,306,23),c.Age+" years    ·    "+c.Occupation+"    ·    "+c.Income+" income",13,Muted);
            y+=65;
            Row(ClockText((int)(localTime*60))+"   Local time",c.Activity(localTime),Mint);
            Row("Current need",c.Need);
            Rule();
            Bar("Happiness",c.Happiness);Bar("Health",c.Health);Bar("Leisure",c.Leisure);
            Rule();
            int dest=c.Work>=0?c.Work:c.School>=0?c.School:c.Park;
            Row("Daily trip",c.Commute==0?"Stays home":c.Mode+(c.Line>0?" "+c.Line:"")+"   ·   "+c.Commute+" min");
            Row("Schedule",dest<0?"At home":ClockText(c.StartMinute)+" – "+ClockText(c.EndMinute));
            y+=7;
            if(Button(R(x,y,95,35),"Home"))GoToLot(c.Home);
            if(Button(R(x+105,y,96,35),"Locate")){goal=PersonPosition();goalTilt=53;goalDistance=182;}
            if(Button(R(x+211,y,95,35),c.Work>=0?"Work":c.School>=0?"School":"Park")&&dest>=0)GoToLot(dest);
            y+=44;
            if(c.Commute>0&&Button(R(x,y,306,36),"Preview morning trip",true)){
                localTime=(c.StartMinute-.78f*c.Commute)/60f;SetSpeed(0);
                goal=PersonPosition();goalDistance=310;goalTilt=59;
                Notify("Trip paused   /   Space to continue");
            }
            y+=46;
            if(Button(R(x,y,148,35),"Next person")){
                if(personSlot+1<tiles[personLot].people)ShowPerson(personLot,personSlot+1);else Browse();
            }
            if(Button(R(x+158,y,148,35),"Population"))Open(Panel.People);
        }
    }
}
