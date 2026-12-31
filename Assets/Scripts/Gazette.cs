using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        int gazetteSection,issueOffset,reliefOffset;
        bool reliefPage;
        bool utilitySection;
        static readonly string[] Sections={"Front page","Election","Economy","Dynasty","Dispatch","Streets"};
        void Gazette(int section){
            if(panel!=Panel.Goals)Open(Panel.Goals);
            reportTab=5;gazetteSection=section;issueOffset=0;reliefPage=false;
        }
        int lastFestivalStop;
        void TourMarket(){
            int count=sim.BuildingCount;
            for(int i=0;i<count;i++){
                int j=(lastFestivalStop+i)%count;
                int id=sim.BuildingId(j);
                ref var t=ref tiles[id];
                if(t.kind!=Kind.Shops||t.mapped||t.build!=0||t.lotParent!=0||t.Area!=1||t.parcel.Active||
                    t.garden!=0||t.level<1||t.condition.closed>0||t.condition.damage>0||t.people==0||(id+wallet.Day/7)%3!=0||sim.Frontage(id)<0)continue;
                lastFestivalStop=j+1;
                Close();GoToLot(id,40);goalTilt=27;goalAngle=view.LotFacing(id,t);
                Notify("Market hours   ·   08:00 to 19:00");return;
            }
            Notify("No market frontage available this week");
        }
        void InspectDamage(int id){
            Close();GoToLot(id,70);StreetCard(id);addressTab=3;streetPageLot=id;chosenWork=Intervention.Repair;
        }
        void StartChronicle(){
            Citizen candidate=default;
            for(int i=0;i<512&&sim.TryScheduled(i,out var resident,out _);i++){
                if(candidate.Id==0||candidate.Age>44&&resident.Age>=21&&resident.Age<=44)candidate=resident;
                if(sim.Family(resident.Id).FirstChild>0){candidate=resident;break;}
            }
            if(candidate.Id>0){sim.TrackLine(candidate);cityEdits++;}
            else Notify("No registered residents yet");
        }
        void GazetteSheet(float x,float y){
            for(int i=0;i<6;i++)if(LotTab(R(x+i*112,y,108,32),Sections[i],gazetteSection==i)){
                gazetteSection=i;issueOffset=0;reliefPage=false;
            }
            y+=46;
            var s=sim.Stats;
            ref var v=ref wallet.civic;
            int day=wallet.Day;
            void Heading(string label,string detail){
                Txt(R(x,y,gazetteSection==0?498:660,35),label,22,White,true);
                Txt(R(x,y+36,660,24),detail,14,Mint);
                Fill(R(x,y+67,664,1),Line);
            }
            void Row(int n,string label,string value){
                float top=y+80+43*n;
                Txt(R(x,top,338,32),label,15,Pearl);
                Txt(R(x+339,top,322,32),value,15,White,true,2);
            }
            bool Link(int i,string label)=>Button(R(x+i*224,y+366,215,39),label);
            void Stories(CityStory[] list,int rows,string blank){
                int count=list?.Length??0;
                issueOffset=Clamp(issueOffset,0,Max(0,count-1));
                if(count==0)Txt(R(x,y+92,655,38),blank,15,Muted);
                for(int i=0;i<rows&&i+issueOffset<count;i++){
                    var entry=list[i+issueOffset];
                    float top=y+78+i*69;
                    Fill(R(x,top,663,63),Soft,8);
                    Txt(R(x+11,top+6,80,23),"Day "+entry.day,12,Gold,true);
                    Txt(R(x+92,top+5,459,25),entry.title,16,White,true);
                    Txt(R(x+92,top+31,470,23),entry.body,13,Pearl);
                    if(entry.reviewKey>0){
                        if(Button(R(x+563,top+13,88,36),"Review")){
                            decisionIndex=Max(0,decisions.FindIndex(d=>d.key==entry.reviewKey&&d.lot==entry.location-1));
                            Gazette(6);return;
                        }
                    }else if((uint)(entry.location-1)<Count&&Button(R(x+563,top+13,88,36),"Visit")){
                        Close();GoToLot(entry.location-1,70);if(CardLot(entry.location-1))StreetCard(entry.location-1);return;
                    }
                }
                if(count>rows){
                    float top=y+79+rows*69;
                    if(Button(R(x,top,104,36),"Newer"))issueOffset=Max(0,issueOffset-rows);
                    Txt(R(x+119,top,423,36),$"{issueOffset+1} – {Min(count,issueOffset+rows)}   /   {count}",14,Pearl,true,1);
                    if(Button(R(x+553,top,110,36),"Older")&&issueOffset+rows<count)issueOffset+=rows;
                }
            }
            switch(gazetteSection){
                case 0:
                    Heading(city+" Gazette",$"Day {day}    /    {s.Population:N0} residents    /    {wallet.economy.Label}");
                    if(Button(R(x+507,y,155,32),"Resident letters")){OpenCharter(1);return;}
                    Stories(DecisionNews(v.paper),4,"First edition follows the next recorded event or monthly census.");
                    break;
                case 1:
                    Heading(CivicLife.Party(v.party)+"   /   "+v.approval+"% approval",
                        v.due==0?"First poll tomorrow":$"Election day {v.due}    /    {v.wins} wins in {v.terms} elections    /    Last vote {v.lastVote}%");
                    for(int i=0;i<4;i++){
                        float top=y+78+35*i;
                        int n=v.population?.Length==4?v.population[i]:0,p=v.support?.Length==4?v.support[i]:0;
                        Txt(R(x,top,151,27),CivicLife.Ward(i),14,White,true);
                        int penalty=v.firePenalty?.Length==4?v.firePenalty[i]:0;
                        int width=penalty>0?208:315;
                        Fill(R(x+151,top+10,width,7),Soft,3);
                        if(p>0)Fill(R(x+151,top+10,width*p/100f,7),p>50?Mint:Gold,3);
                        if(penalty>0&&v.fireAddress?.Length==4&&Button(R(x+365,top,101,27),"Fire  −"+penalty)){
                            int site=v.fireAddress[i]-1;
                            if((uint)site<Count&&tiles[site].condition.damage>0){InspectDamage(site);return;}
                            Notify("Site cleared since the last poll");
                        }
                        Txt(R(x+469,top,193,27),n==0?"No residents":$"{p}%   ·   {n:N0} people",14,Pearl,true,2);
                    }
                    bool locked=v.pledge!=0;
                    Txt(R(x,y+227,665,29),locked?$"Promise   /   {CivicLife.Measure(v.party)}   ·   {CivicLife.Metric(v.party,s)} of {v.target}":"Choose one party and promise for this term",16,Gold,true);
                    Txt(R(x,y+261,664,26),"Keeping it adds 8 vote points. Missing it costs 10. Above 50% wins.",14,Pearl);
                    Txt(R(x,y+291,664,26),"Polls cover local homes. After a loss you manage the incoming council.",14,Muted);
                    if(!locked)for(int i=0;i<3;i++){
                        Txt(R(x+i*224,y+328,215,28),i==2?"+5% jobs (min 5)":"+5 pts "+CivicLife.Measure(i),13,Mint,true,1);
                        if(Link(i,CivicLife.Party(i))){
                            v.Campaign(i,s);cityEdits++;
                            CivicLife.Add(ref v.paper,day,CivicLife.Party(i)+" launches campaign","Target for "+CivicLife.Measure(i)+"   ·   "+v.target);
                            return;
                        }
                    }
                    break;
                case 2:{
                    var e=wallet.economy;
                    Heading(e.Label,e.sampled==0?"First market close on day 30":$"Day {e.sampled} close   ·   Jobs {e.jobGrowth:+0;-0;0}%   ·   Vacancy {e.vacancy}%   ·   Housing stress {e.burden}%");
                    Row(0,"Business demand",e.Orders+"% of baseline");
                    Row(1,"Speculation index",e.premium.ToString("+0;-0;0")+" points");
                    int labor=s.Employed+s.seekingToday;
                    Row(2,"Job seekers today",labor==0?"No workforce":$"{s.seekingToday:N0}   /   {100f*s.seekingToday/labor:0.0}%"+(s.Labor.OutOfReach>0?$"  ·  {s.Labor.OutOfReach:N0} too far away":""));
                    Row(3,"Average home",Money(sim.Market.AveragePrice));
                    Row(4,"Average rent",Money(sim.Market.AverageRent));
                    if(wallet.reviewDay>0&&(wallet.frozenJobs>0||wallet.restoredJobs>0)){
                        Row(5,"Payroll review   ·   Day "+wallet.reviewDay,wallet.layoffs+" laid off   ·   "+wallet.frozenJobs+" posts frozen");
                    }else Row(5,"Monthly city balance",Money(s.Net));
                    Txt(R(x,y+336,660,24),$"Income vs rent growth {e.purchasingPower:+0;-0;0} pts   ·   Credit drag {e.credit}   ·   Demand pressure {e.pressure:+0;-0;0}",13,Muted);
                    if(Link(0,"Property market"))Open(Panel.Housing);
                    if(Link(1,"City budget"))Open(Panel.Budget);
                    if(wallet.layoffs>0&&wallet.layoffLot>0){
                        if(Link(2,"Visit affected firm")){Close();GoToLot(wallet.layoffLot-1,65);StreetCard(wallet.layoffLot-1);}
                    }else if(Link(2,"Year in review"))reportTab=4;
                    break;}
                case 3:
                    Heading(v.name??"Family chronicle",v.tracked>0?"Following this resident, then their first available child.":"Choose a resident in their family sheet or start with a local household.");
                    Stories(v.album,3,"Moves, careers, births and inheritances will appear here.");
                    if(v.tracked>0){
                        if(Link(0,"Open profile"))OpenConnection(v.tracked,true);
                        if(Link(1,"Visit home")){Close();GoToLot(v.home,65);}
                    }else if(Link(0,"Follow a household"))StartChronicle();
                    if(Link(2,"Family assets"))OpenCharter(2);
                    break;
                case 4:
                    if(reliefPage){
                        var stays=wallet.evacuees;
                        int count=stays?.Length??0;
                        Heading("Temporary housing",$"{wallet.displacedPeople} away from home   ·   {wallet.displacedPeople-wallet.sheltered} in vacant homes   ·   {wallet.sheltered} in shelters");
                        reliefOffset=Clamp(reliefOffset,0,Max(0,count-1));
                        if(count==0)Txt(R(x,y+113,654,28),"No households currently displaced.",15,Mint);
                        for(int i=0;i<4&&i+reliefOffset<count;i++){
                            var stay=stays[i+reliefOffset];float top=y+78+i*69;
                            Fill(R(x,top,663,63),Soft,8);
                            string name=sim.TryCitizen(stay.lead,out var lead)?lead.Name:"Household "+stay.household;
                            Txt(R(x+11,top+4,414,25),name+"   ·   "+stay.members+" displaced   ·   Day "+stay.day,15,White,true);
                            Txt(R(x+11,top+30,428,24),Location(stay.home)+"   →   "+(stay.shelter?"Shelter   ":"Temporary home   ")+Location(stay.host),14,Pearl);
                            if(Button(R(x+433,top+12,99,36),"Visit")){Close();GoToLot(stay.host,45);return;}
                            if(stay.until>0){
                                if(Button(R(x+538,top+12,114,36),"Weather")){OpenHall();hallTab=5;return;}
                            }else if(Button(R(x+538,top+12,114,36),"Repairs")){InspectDamage(stay.home);return;}
                        }
                        if(Link(0,"Dispatch"))reliefPage=false;
                        if(reliefOffset>0&&Link(1,"Previous"))reliefOffset=Max(0,reliefOffset-4);
                        if(reliefOffset+4<count&&Link(2,"Next families"))reliefOffset+=4;
                        break;
                    }
                    int fronts=v.fronts?.Length??0;
                    bool burning=v.Burning(day,localTime*60);
                    Heading(burning?"Active fire   ·   "+fronts+" sites":"Emergency desk",
                        burning?$"Containment expected {ClockText(v.FireEnd)}   ·   "+(v.hydrant?"Normal pressure":"Low pressure"):
                        "Uncontrolled fires can spread to adjoining buildings. Repair homes for families to return.");
                    bool known=v.fireDay>0&&(day>v.fireDay||localTime>=10);
                    Row(0,"Last fire",known?"Day "+v.fireDay+"   ·   "+Location(v.fireLot):"Awaiting first call");
                    Row(1,"Engine arrival estimate",!known?"—":v.order.id==v.fireDay&&v.order.blocked>0?v.order.Stage:v.engine<0?"No staffed station":v.minutes+" min");
                    var calls=wallet.responses;
                    var rescue=v.rescue;
                    Citizen patient=default;
                    bool assisting=rescue.Today(day)&&v.engine>=0&&sim.TryCitizen(rescue.resident,out patient);
                    if(assisting){
                        Row(2,patient.Name,rescue.Stage(localTime*60));
                        Row(3,"Emergency care",patient.Visit.Emergency?
                            patient.Visit.Status((int)(localTime*60))+"   ·   "+Location(patient.ClinicLot):
                            rescue.arrival==0?"Waiting for engine":"No reachable staffed hospital");
                    }else if(calls!=null&&calls.Length>0){
                        var e=calls[0];Row(2,"Last ambulance",Location(e.home));
                        Row(3,"Call to scheduled arrival",(e.arrival-e.call)+" min");
                    }
                    Row(4,"Fire damage",v.damagedBuildings+(v.damagedBuildings==1?" building":" buildings")+"   ·   "+v.damagedSpace+" spaces closed");
                    if(wallet.displacedPeople>0){
                        if(Button(R(x,y+294,659,32),$"Temporary housing    ·    {wallet.displacedPeople} displaced    ·    {wallet.sheltered} in shelters    ›")){
                            reliefPage=true;reliefOffset=0;
                        }
                    }else Row(5,"Water supply at last call",!known?"—":v.hydrant?"Adequate":"Low pressure");
                    int repair=v.worst-1;
                    if((uint)repair<Count&&tiles[repair].condition.damage>0&&Button(R(x,y+332,659,30),
                        $"Inspect {Location(repair)}   ·   {tiles[repair].condition.damage}% damage   ·   Review repairs")){
                        InspectDamage(repair);return;
                    }
                    if(burning&&v.order.OnScene){
                        if(Link(0,"Watch crew")){FollowOrder(v.order);return;}
                    }else if(known&&Link(0,burning?"Latest fire front":"Visit fire site"))OpenOrder(burning&&fronts>0?v.fronts[fronts-1].lot:v.fireLot);
                    if(assisting&&patient.Visit.Emergency&&localTime*60>=patient.Visit.Dispatch){
                        if(Link(1,localTime*60<patient.Visit.Arrival?"Follow ambulance":"Hospital chart"))FollowAmbulance(patient);
                    }else if(Link(1,"Fire station"))PickTool((int)Kind.Fire);
                    if(Link(2,"Police station"))PickTool((int)Kind.Police);
                    break;
                case 6:
                    DecisionSheet(x,y);
                    break;
                case 5:
                    if(Button(R(x+468,y+3,193,32),"Follow-ups  ·  "+decisions.Count)){
                        gazetteSection=6;decisionIndex=0;return;
                    }
                    Heading("Street works","Follow a bend with housing, shape a corner by hand or draw a public path.");
                    if(Button(R(x,y+86,211,43),"Curved row")){PickTool(2);rowLots=followRoad=true;paintLots=false;Preview();}
                    if(Button(R(x+224,y+86,211,43),"Free plot")){PickTool(2);paintLots=rowLots=followRoad=false;freeShape=true;Preview();}
                    if(Button(R(x+448,y+86,211,43),"Public passage"))StartPath();
                    Txt(R(x,y+144,664,28),$"Park listeners today   ·   {s.Listeners} planned. Watch advances to the next audience.",14,Pearl);
                    if(Button(R(x,y+194,211,43),"Construction"))OpenProjects();
                    if(Button(R(x+224,y+194,211,43),"Building renewal"))OpenWatch(-1);
                    if(Button(R(x+448,y+194,211,43),"Parks"))PickTool(5);
                    Txt(R(x,y+264,664,28),"Water blue   ·   Low pressure red   ·   Power amber   ·   Metro mains share spare supply.",14,Mint);
                    Txt(R(x,y+295,664,28),"Zoom in near a road in Metro view. Shift + U toggles the utility section.",14,Muted);
                    if(Link(0,"Metro + utilities")){utilitySection=true;Open(Panel.Metro);}
                    if(Link(2,"Visit market"))TourMarket();
                    if(Link(1,"Watch performance"))FindAudience(true);
                    break;
            }
        }
    }
}
