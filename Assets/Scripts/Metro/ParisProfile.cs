using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        int residentTab=-1,memberPage;
        readonly SocialTie[] parisFriends=new SocialTie[4];

        // Retain the city clock, metrics and speed keys. Building tools
        // have no targets inside the separate floor and cabin cameras.
        void VisitBar(float y){
            UpdateMetrics();
            Icon(39,31,y+28,25,Mint);
            void Datum(float x,float width,string value,string label,Color ink){
                Fill(R(x,y+10,1,36),Line);
                Txt(R(x+15,y+5,width-20,24),value,16,White,true);
                Txt(R(x+15,y+29,width-20,20),label,12,ink);
            }
            Datum(201,170,city==UnionCityName?"SF - Google Earth":city,timeText,Pearl);
            Datum(371,166,popText,moodText,Pearl);
            Datum(537,173,fundText,netText,sim.Stats.Net<0?Rose:Mint);
            string heading=venueActive?"Venue":cabinActive?"On board":roomActive?"Room view":"Floor plan";
            string detail="Q / E   Orbit     ·     F2   Hide";
            if(parisCoach is Ticket coach){
                var train=passengers.lines[coach.network];
                int stand=train.standing?[coach.vehicle]??0;
                heading=$"{MetroNetwork.Name(coach.network-Passengers.M)}   ·   {train.load[coach.vehicle]} aboard   ·   {stand} standing";
                detail=$"{train.load[coach.vehicle]-stand} / {train.seats} seated   ·   Q / E orbit";
            }
            if(tourPlan!=null){
                heading=ParisIndoor?sim.Region.people[followPerson].Name:tourPlan.Kind.ToString();
                detail=tourPlan.Label(tourFloor,tourRoom)+"   ·   Floor "+(tourFloor+1);
            }
            Datum(710,W-1140,ParisShort(heading,29),ParisShort(detail,36),Mint);
            if(ParisIndoor){
                if(Button(R(W-411,y+10,131,36),"Household",residentTab==0))residentTab=residentTab==0?-1:0;
                if(Button(R(W-272,y+10,135,36),"Connections",residentTab==1))residentTab=residentTab==1?-1:1;
            }
            if(Button(R(W-129,y+10,111,36),"Map view")){
                residentTab=-1;
                if(tourPlan!=null)EndPreview();
                else if(venueActive)LeaveVenue();
                else if(parisCoach.HasValue)parisCoach=null;
                else if(cabinActive)preferCabin=false;
                else roomRequested=false;
            }
        }

        void ParisProfile(){
            if(outskirts==null||followPerson<0||!ResolveFollow()){residentTab=-1;return;}
            var g=sim.Region;
            int n=followPerson;
            var p=g.people[n];
            var c=g.Occupant(n);
            bool has=g.HouseholdAt(n,out var h);
            bool central=g.places[p.home].Central;
            float x=18,y=22;
            if(TalkOpen){TalkSheet(x,y);return;}
            Card(R(x,y,350,residentTab==0?657:residentTab==1?466:residentTab==3?610:558));
            x+=17;y+=13;
            Portrait(x,y,44,StreetActor.Look(c),c.Id);
            Txt(R(x+56,y,220,25),ParisShort(p.Name,22),17,White,true);
            Txt(R(x+56,y+24,225,22),$"Age {p.age}   ·   {c.Happiness}% happy",14,Mint);
            if(Button(R(x+282,y,34,32),"×")){residentTab=-1;return;}
            if(HudLink(R(x+238,y+27,78,28),"Talk  ›",Mint)){OpenTalk(p.identity);return;}
            y+=57;
            if(Button(R(x,y,76,34),"Budget",residentTab==0))residentTab=0;
            if(Button(R(x+81,y,79,34),"Friends",residentTab==1))residentTab=1;
            if(Button(R(x+245,y,71,34),"Home",residentTab==2)){residentTab=2;memberPage=0;}
            if(Button(R(x+165,y,75,34),"Family",residentTab==3))residentTab=3;
            y+=48;
            void Row(string name,string value,Color tint,bool strong=false){
                Txt(R(x,y,181,24),name,14,strong?White:Pearl,strong);
                Txt(R(x+145,y,171,24),value,14,tint,true,2);y+=25;
            }
            void Rule(){y+=6;Fill(R(x,y,316,1),Line);y+=7;}
            void Follow(int other){
                int trip=g.people[other].trip;
                if(trip<0&&g.people[other].key<0){
                    int lot=(int)(-1-g.places[g.people[other].home].key);
                    for(int slot=0;slot<tiles[lot].people;slot++)
                        if(sim.TryResident(lot,slot,out var local)&&local.Id==g.people[other].name){
                            LeaveParisRide();ShowPerson(lot,slot);return;
                        }
                    Notify("This person has moved");return;
                }
                if(ParisIndoor&&g.Inside(other,ParisTime)==parisRoom)SwitchParisGuest(other,true);
                else StartParisRide(-1,trip,other);
                residentTab=-1;
            }
            if(residentTab==3){
                if(moveProfile==p.identity){ParisMoveOptions(x,y,p.identity);return;}
                var f=sim.Family(p.identity);
                if(p.age>=18&&Button(R(x,576,316,35),"Move home"))ParisMoveMenu(p.identity);
                int birthday=360-(wallet.Day-p.birthday)%360;
                Row("Next birthday",birthday+(birthday==1?" day":" days"),Mint,true);
                Row("Life stage",p.age<6?"Early childhood":p.age<18?"School age":p.age<65?"Working age":"Retired",White);
                if(f.Spouse!=0)Row("Married",g.ShareHome(p.identity,f.Spouse)?"Living together":"Day "+(f.WeddingDay+1),Gold);
                Rule();
                int selected=0;
                void Kin(string label,int id){
                    if(id==0)return;
                    bool here=SocialPerson(id,out var person);
                    var box=R(x,y,316,35);
                    ListRow(box,false,here);
                    Txt(R(x+10,y+6,61,22),label,13,Muted);
                    Txt(R(x+72,y+6,180,22),ParisShort(FamilyName(id),21),14,here?White:Muted,true);
                    Txt(R(x+252,y+6,54,22),here?person.Age+"  ›":"Away",13,here?Mint:Muted,true,2);
                    if(here&&Action(box,"Open "+person.Name+"’s family"))selected=id;
                    y+=40;
                }
                Kin("Spouse",f.Spouse);Kin("Parent",f.Parent);Kin("Parent",f.OtherParent);
                Kin("Child",f.FirstChild);Kin("Child",f.SecondChild);
                if(selected!=0){OpenConnection(selected,true);return;}
                if(f.Spouse==0&&f.Parent==0&&f.OtherParent==0&&f.FirstChild==0)Row("Family records","None yet",Muted);
                if(f.Inherited>0){
                    Row("Inherited",Money(f.Inherited),Mint,true);
                    if(y<485)Row("Latest estate",ParisShort(FamilyName(f.Benefactor),20),Pearl);
                }
                Rule();
                var totals=wallet.Milestones;
                if(Button(R(x,y,155,33),totals.Births.ToString("N0")+(totals.Births==1?" birth":" births"))&&totals.LatestBirth!=0)OpenConnection(totals.LatestBirth,true);
                if(Button(R(x+161,y,155,33),totals.Weddings.ToString("N0")+(totals.Weddings==1?" wedding":" weddings"))&&totals.LatestWedding!=0)OpenConnection(totals.LatestWedding,true);
                y+=40;if(y<550)Row("Greater Paris estates",totals.Estates.ToString("N0"),Muted);
                return;
            }
            if(residentTab==1){
                int count=g.Relations(n,parisFriends);
                Row("Social mood","+"+c.SocialMood,Mint,true);
                if(count==0)Txt(R(x,y+12,315,65),"No contacts yet. Shared activities and conversations build relationships.",14,Pearl);
                for(int k=0;k<count;k++){
                    var t=parisFriends[k];int other=g.PersonById(t.Other);
                    if(!SocialPerson(t.Other,out var contact))continue;
                    var ink=t.Partner?Gold:Mint;
                    Rule();
                    Txt(R(x,y,234,24),ParisShort(contact.Name,23),15,White,true);
                    if(Button(R(x+240,y,76,29),"Follow")){if(other>=0)Follow(other);else OpenConnection(t.Other,false);return;}
                    y+=24;
                    Txt(R(x,y,316,22),$"{t.Label}  ·  {t.Score}/100  ·  {t.Days}d  ·  {t.Where}",13,ink);
                    y+=26;Fill(R(x,y,316,3),Line);Fill(R(x,y,3.16f*t.Score,3),ink);y+=5;
                }
                return;
            }
            if(!has){Txt(R(x,y,316,26),"Household unavailable",14,Pearl);return;}
            var home=g.places[p.home];
            var q=central?sim.Property(h.Home):g.Quote(p.home);
            if(residentTab==2){
                Txt(R(x,y,316,25),ParisShort(g.hubs[home.hub].name,31),17,White,true);y+=30;
                Row("Individual salary",Money(c.Salary),Mint);
                Row("Home value",Money(q.Price),White);
                Row("Market rent",Money(q.Rent),White);
                if(!central){
                    var tile=g.Building(p.home);var site=g.LocalValue(p.home,ref tile);
                    Row("Land value",tile.value+" / 100"+(site.Coast>0?"  ·  Waterfront":""),Mint);
                    Row("Traffic / pollution",tile.traffic+" / "+tile.pollution,Pearl);
                }
                Row("Since first appraisal",q.RentGrowth+"% rent",q.RentGrowth>0?Gold:Mint);
                Rule();
                Row("Household",h.Members+" members",Mint,true);
                if(central){Txt(R(x,y,316,52),"View other members in the central city census.",14,Pearl);return;}
                int pages=(h.Members+2)/3;memberPage=Clamp(memberPage,0,pages-1);
                for(int j=memberPage*3;j<Min(h.Members,memberPage*3+3);j++){
                    int other=home.first+h.FirstSlot+j;
                    var member=g.people[other];
                    Txt(R(x,y,229,34),ParisShort(member.Name,20)+"  ·  "+member.age,14,other==n?Mint:White,true);
                    if(other!=n&&Button(R(x+241,y,75,31),"Follow")){Follow(other);return;}
                    y+=38;
                }
                if(pages>1&&Button(R(x,y+4,316,30),$"Next   ·   {memberPage+1} / {pages}"))memberPage=(memberPage+1)%pages;
                return;
            }
            string tenure=h.Owner?"Owner":h.Homeless?"Temporary lodging":"Tenant";
            string earners=h.Workers==1?"1 earner":h.Workers+" earners";
            Row(tenure,earners+"  ·  "+(h.Members==1?"1 person":h.Members+" people"),Mint,true);
            Rule();
            Row("Monthly income",Money(h.Income),White);
            Row("Income tax",Money(-h.Tax),Pearl);
            Row("Housing aid",Money(h.Aid),Mint);
            Row(h.Owner?"Loan and fees":h.Homeless?"Lodging":"Rent",Money(-h.Housing),Pearl);
            Row("Essentials",Money(-h.Essentials),Pearl);
            Row("Travel",Money(-h.Transport),Pearl);
            Row("Monthly balance",Money(h.Balance),h.Balance<0?Rose:Mint,true);
            Rule();
            Row("Savings",Money(h.Savings),White);
            Row("Arrears",Money(h.Arrears),h.Arrears>0?Rose:White);
            Row("Mortgage debt",Money(h.Debt),White);
            Row("Principal / interest",Money(h.Principal)+" / "+Money(h.Interest),Pearl);
            Row("Equity",Money(h.Equity),White);
            Row("Net assets",Money(h.NetAssets),Mint,true);
            Rule();
            Row("Housing burden",h.Burden+"%",h.Burden>30?Gold:White);
            Row("Financial stress",h.Stress+"%",h.Stress>50?Rose:White);
            y+=5;
            bool Option(float offset,float width,string label,HousingChoice choice){
                if(!Button(R(x+offset,y,width,31),label))return false;
                bool inside=ParisIndoor;
                Notify(g.Terms(n,choice));
                if(inside&&!StillInRoom()&&ResolveFollow()){
                    EnterParisRoom();
                    if(ParisIndoor){SampleTour(1);tourRunning=false;}
                }
                return true;
            }
            if(h.Owner){
                if(h.Debt>0)Option(0,316,"Pay extra   ·   "+Money(h.ExtraPayment),HousingChoice.Prepay);
                else Txt(R(x,y,316,30),"Mortgage paid off",14,Mint,true);
            }else if(h.Homeless)Option(0,316,"Apply for shared lease",HousingChoice.SharedLease);
            else{
                if(h.MonthsLeft==0){
                    if(Option(0,153,"Ask for 5% off",HousingChoice.AskFive))return;
                    if(Option(161,155,"Ask for 12% off",HousingChoice.AskTwelve))return;
                }else Txt(R(x,y,316,28),"Lease review in "+h.MonthsLeft+" months",14,Pearl);
                var deal=g.DirectDeal(central?p.name:p.identity,h);
                y+=37;Option(0,316,deal.accepted.final>0?"Offer   ·   up to "+Money(deal.accepted.final):
                    "Offer declined   ·   Ask "+Money(deal.ask),HousingChoice.Purchase);
            }
        }
    }
}
