using System;
using System.IO;
using UnityEngine;

namespace Haven
{
    // Local, data-only rules. Copy them into the campaign on signature so
    // deleting the file or moving a save cannot change a running challenge.
    [Serializable]
    internal sealed class CompactRules
    {
        public int employmentPercent=65,daysBetweenEvents=90,festivalDays=360,firstHazard=1;
        internal bool Valid=>employmentPercent>=40&&employmentPercent<=95&&daysBetweenEvents>=30&&daysBetweenEvents<=180&&
            festivalDays>=30&&festivalDays<=720&&firstHazard>=1&&firstHazard<=4;
        internal static CompactRules Read(string path,out string message){
            message="Standard rules";
            if(!File.Exists(path))return new CompactRules();
            try{
                if(new FileInfo(path).Length<=4096){
                    var rules=new CompactRules();
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(path),rules);
                    if(rules!=null&&rules.Valid){message="Local scenario";return rules;}
                }
            }catch(Exception e) when(e is IOException||e is UnauthorizedAccessException||e is ArgumentException){}
            message="Invalid compact.json. Standard rules apply";
            return new CompactRules();
        }
    }

    public sealed partial class Mayor
    {
        static readonly string[] HallTabs={"Campaign","Transit","Families","Region","Council","Climate"};
        int hallTab,hallDistrict;
        CompactRules compactRules;
        string compactSource;
        void OpenHall(){
            if(panel!=Panel.Goals)Open(Panel.Goals);
            reportTab=7;hallTab=0;
            hallDistrict=wallet.compact.ward;
            compactRules=CompactRules.Read(Path.Combine(Application.persistentDataPath,"compact.json"),out compactSource);
        }
        void Hall(float x,float y){
            ref var p=ref wallet.compact;
            var s=sim.Stats;
            var v=wallet.civic;
            int day=wallet.Day,n=s.Population;
            for(int i=0;i<HallTabs.Length;i++)
                if(LotTab(R(x+22+112*i,y+64,108,36),HallTabs[i],hallTab==i||hallTab==6&&i==4||hallTab==7&&i==0))hallTab=i;
            x+=26;y+=120;
            void Heading(string title,string sub){
                Txt(R(x,y,664,34),title,23,White,true);
                Txt(R(x,y+38,664,27),sub,15,Muted);
                Fill(R(x,y+78,664,1),Line);
            }
            void Metric(int i,string label,string value,bool highlight=false){
                float top=y+92+44*i;
                Txt(R(x,top,296,34),label,15,Muted);
                Txt(R(x+298,top,366,34),value,16,highlight?Gold:White,true,2);
            }
            void Note(string a,string b){
                Fill(R(x,y+320,664,1),Line);
                Txt(R(x,y+336,664,26),a,15,White,true);
                Txt(R(x,y+365,664,26),b,14,Muted);
            }
            bool Action(int i,string title,bool selected=false)=>Button(R(x+i*223,y+413,216,40),title,selected);
            void Schedule(int action){
                if(wallet.compact.Schedule(wallet,n,action,hallDistrict)){
                    cityEdits++;
                    Notify(action==1?"Referendum scheduled":"Program funded");
                }else Notify("Check funding, district population and active commitments");
            }
            if(!p.Active&&hallTab!=1){
                Heading("The regional compact","A five-chapter campaign for your current city. Your city charter stays in effect.");
                Metric(0,"Employment goal",$"{compactRules.employmentPercent}% of adults for 30 days");
                Metric(1,"Severe weather",$"{RegionalCompact.Hazards[compactRules.firstHazard]} first   /   every {compactRules.daysBetweenEvents} days");
                Metric(2,"Regional partners","Bayport and Highfield");
                Metric(3,"Scenario",compactSource);
                Metric(4,"Treasury",$"${wallet.Money:N0}",true);
                Note("Signing enables weather losses and recovery costs in this city.",
                     "Trade, festivals and public spending are optional. Save first to keep a separate starting point.");
                if(Action(0,"Sign compact")){
                    p=RegionalCompact.Begin(day,compactRules.employmentPercent,compactRules.daysBetweenEvents);
                    p.hazard=compactRules.firstHazard;p.festivalInterval=compactRules.festivalDays;
                    cityEdits++;hallTab=0;
                }
                if(Action(1,"Review transit"))hallTab=1;
                if(Action(2,"City report"))reportTab=0;
                return;
            }
            switch(hallTab){
                case 0:
                    Heading(p.chapter==5?"Regional compact fulfilled":$"Chapter {p.chapter+1} of 5    /    {RegionalCompact.Chapters[p.chapter]}",
                        RegionalCompact.Advice[p.chapter]);
                    Metric(0,"Employment",$"{CityScores.Percent(s.Employed,s.Adults)}% of adults   /   goal {p.goal}%");
                    Metric(1,"Final chapter streak",$"{p.completed} of 30 days");
                    Metric(2,"Trade since signing",$"${p.earnings:N0}");
                    Metric(3,"Programs, repairs and fees",$"${p.expenses:N0}");
                    Metric(4,"Treasury",$"${wallet.Money:N0}",true);
                    Note("Completed chapters stay on your city record.", "Each objective counts from the start of its chapter. Open the Gazette for decisions.");
                    if(Action(0,"Next objective"))hallTab=p.chapter switch{0=>3,1=>2,2=>4,3=>5,_=>1};
                    if(Action(1,"Gazette"))reportTab=5;
                    if(Action(2,"Awards"))hallTab=7;
                    break;
                case 1:
                    int line=-1,missed=0;
                    for(int i=0;i<BusNetwork.LineCount;i++)
                        if(passengers.unassignedLine[i]>missed){missed=passengers.unassignedLine[i];line=i;}
                    Heading("Missed connections","Each leg needs a seat. A failed transfer releases the whole one-way journey.");
                    Metric(0,"Bus and metro riders",$"{s.BusRiders:N0}   /   {s.MetroRiders:N0}");
                    Metric(1,"Riders changing services",$"{s.TransferRiders:N0}");
                    Metric(2,"Regional commuters",$"{s.RegionalCommuters:N0}");
                    Metric(3,"Unassigned legs today",$"{passengers.Unassigned:N0} of {passengers.Count:N0}",passengers.Unassigned>0);
                    Metric(4,"Bus line with most misses",line<0?"No misses":$"Line {line+1}   /   {missed:N0} legs");
                    Note("Check return service first. A crowded connection can strand several legs.",
                        "Review departures and depot capacity before changing frequency.");
                    if(Action(0,line<0?"Bus routes":$"Inspect line {line+1}")){busIndex=Math.Max(0,line);Open(Panel.Buses);}
                    if(Action(1,"Metro")){Open(Panel.Metro);railExpanded=true;}
                    if(Action(2,"Regional rail")){OpenRail();railExpanded=true;}
                    break;
                case 2:
                    Heading("A day in the neighborhood","Neighbors meet at noon or 6:50 pm when their shifts, appointments and walks allow.");
                    Metric(0,"Family outings today",s.FamilyOutings.ToString("N0"));
                    Metric(1,"School escorts today",s.SchoolEscorts.ToString("N0"));
                    Metric(2,"Park coverage",$"{s.ParkCoverage}%");
                    Metric(3,"Festivals held",$"{p.festivals}   /   {p.lastGuests:N0} guests last time");
                    Metric(4,"Next gathering",p.holiday>day?$"Day {p.holiday}":"No invitations sent",true);
                    Note("Invite neighbors three days in advance. People keep their regular commitments.",
                        "Track a family in the charter to follow their work, housing and inheritance.");
                    if(Action(0,$"Invite   ${p.Price(n,0):N0}"))Schedule(0);
                    if(Action(1,"Family assets"))OpenCharter(2);
                    if(Action(2,$"Repeat every {Math.Max(30,p.festivalInterval)} days",p.recurring)){
                        p.recurring=!p.recurring;cityEdits++;
                        Notify(p.recurring?"Send invitations once to begin the series":"Future repeats canceled");
                    }
                    break;
                case 3:
                    Heading("Regional exchange","Choose one infrastructure agreement. Orders and housing demand adjust every 30 days.");
                    Metric(0,"Bayport",$"{p.coast.people:N0} people   /   {p.coast.jobs:N0} jobs");
                    Metric(1,"Highfield",$"{p.hills.people:N0} people   /   {p.hills.jobs:N0} jobs");
                    Metric(2,"Last settlement",$"${p.trade:N0} trade   /   ${p.fees:N0} fees");
                    Metric(3,"Order and housing adjustments",$"+{p.exports}   /   {p.migration:+0;-0;0} points");
                    Metric(4,"Next agreement",RegionalCompact.Partners[p.partner],true);
                    Note($"Monthly fees at today's population     Bayport ${175*p.Scale(n):N0}     Highfield ${90*p.Scale(n):N0}",
                        $"Rail passengers earned a ${p.railCredit:N0} fee discount at the last settlement.");
                    for(int i=0;i<3;i++)if(Action(i,RegionalCompact.Partners[i],i==p.partner)){p.partner=i;cityEdits++;}
                    break;
                case 4:
                    Heading("Ward referendum",$"{CivicLife.Party(v.party)}   /   {v.approval}% approval   /   contract integrity {p.integrity}%");
                    for(int i=0;i<4;i++){
                        int local=v.support?.Length==4?v.support[i]:0;
                        if(LotTab(R(x+i*167,y+92,161,40),$"{CivicLife.Ward(i)}   {local}%",i==hallDistrict))hallDistrict=i;
                    }
                    Metric(1,"Projected citywide yes vote",$"{p.ForecastVote(v,hallDistrict)/100f:F2}%");
                    Metric(2,"Ballot",p.ballot>0?$"{CivicLife.Ward(p.ward)} on day {p.ballot}":$"Last result   {p.yes/100f:F2}% yes");
                    Metric(3,"Current grant",p.funded>=day&&p.funded>0?$"{CivicLife.Ward(p.ward)} through day {p.funded}":"None");
                    Metric(4,"Cost on passage at today's size",$"${p.Price(n,1):N0}",true);
                    Note("A majority funds 30 days of shared lease assistance and raises ward support by six.",
                        "Other wards resist. Contract integrity below 50 risks a citywide scandal.");
                    if(Action(0,"Call vote in 7 days"))Schedule(1);
                    if(Action(1,$"Audit   ${p.Price(n,2):N0}"))Schedule(2);
                    if(Action(2,"Assembly"))hallTab=6;
                    break;
                case 6:
                    Heading("City assembly",p.Seats==0?"The first ward poll will allocate seats.":
                        p.Bloc(v.party)==p.Seats?$"{CivicLife.Party(v.party)} holds all {p.Seats} seats":
                        $"{CivicLife.Party(v.party)} governs    /    {CivicLife.Party(p.Opposition(v.party))} leads the opposition");
                    for(int i=0;i<3;i++){
                        Metric(i,CivicLife.Party(i),p.Bloc(i)==0?"No seats":$"{p.Bloc(i)} seats   /   "+(i==2||p.integrity>=(i==0?90:70)?"Yes":"No"));
                        for(int j=0;j<p.Bloc(i);j++)
                            Fill(R(x+164+j*12,y+103+i*44,9,12),i==0?Gold:i==1?Mint:White);
                    }
                    Metric(3,"Citywide lease ordinance",$"{p.Ayes} of {p.Seats} in favor   /   ${4*p.Price(n,1):N0}");
                    Metric(4,"All wards",p.ordinanceUntil>=day&&p.ordinanceUntil>0?$"Covered through day {p.ordinanceUntil}":p.rollCall>day?$"Next vote on day {p.rollCall}":"30 days on passage",true);
                    Note($"Contract integrity {p.integrity}%    /    Green Alliance needs 70, Civic Union needs 90.",
                        "A majority extends shared lease access to every ward. Each populated ward elects three seats.");
                    if(Action(0,"Hold roll call")){
                        if(p.VoteLeases(wallet,n)){
                            cityEdits++;Notify(p.ordinanceUntil>day?"Citywide leases funded":"Motion defeated");
                        }else Notify("Check seats, treasury and voting dates");
                    }
                    if(Action(1,"Ward vote"))hallTab=4;
                    if(Action(2,"Gazette"))reportTab=5;
                    break;
                case 7:
                    Heading("Regional awards","Awards stay with this city. Earn them in any chapter.");
                    Metric(0,"Rail partners",(p.medals&1)!=0?"Earned":"Earn trade and a rail discount");
                    Metric(1,"Park tradition",(p.medals&2)!=0?"Earned":"Host three festivals");
                    Metric(2,"A home in every ward",(p.medals&4)!=0?"Earned":"Pass both lease votes");
                    Metric(3,"Storm watch",(p.medals&8)!=0?"Earned":"Prepare for event 4+ at 80 integrity");
                    Metric(4,"Charter partner",p.chapter==5?"Earned":$"{p.chapter} of 5 chapters",true);
                    Note("Open Council and choose Assembly to hold a citywide lease vote.",
                        "Audit contracts to restore integrity before the next event.");
                    if(Action(0,"Campaign"))hallTab=0;
                    if(Action(1,"Council"))hallTab=4;
                    if(Action(2,"Climate"))hallTab=5;
                    break;
                case 5:
                    Heading("Emergency planning",$"Next warning    /    {RegionalCompact.Hazards[p.hazard]} on day {p.eventDay}");
                    Metric(0,"Emergency readiness",p.protectedUntil>day?$"Through day {p.protectedUntil}":"Unprepared",true);
                    Metric(1,"Last event",$"${p.loss:N0} repairs   /   ${p.avoided:N0} saved");
                    Metric(2,"People evacuated last event",p.displaced.ToString("N0"));
                    Metric(3,"Recovery",p.recovery>day?$"{p.impact} point loss through day {p.recovery}":"No disruptions");
                    Metric(4,"Events and drills",$"{p.disasters} events   /   {p.drills} drills");
                    Note($"A drill funds shelter readiness for {p.term} days and shortens recovery to three days.",
                        "Water, parks, infrastructure and environmental quality limit damage from different events.");
                    if(Action(0,$"Prepare   ${p.Price(n,3):N0}"))Schedule(3);
                    if(Action(1,"City scores"))reportTab=2;
                    if(Action(2,"Gazette"))reportTab=5;
                    break;
            }
        }
    }
}

