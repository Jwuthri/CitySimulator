using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        int staffFilter,employeeId;
        bool showEfficiency;
        int workTab;
        readonly List<int> staffMatches=new List<int>();

        static string WorkStatus(Citizen c,int minute)=>c.ClinicLot>=0?"Medical":c.RecoveryDay?"Rest day":
            c.Working(minute)?"On duty":minute<c.ShiftStart?"Later":"Finished";
        static string Hours(Citizen c)=>ClockText(c.ShiftStart)+" – "+ClockText(c.ShiftStart+480);

        void SupplyPanel(float x,float y,Operations report){
            bool factory=report.Kind==Kind.Industry;
            void Pair(int dy,string label,string value,Color? tint=null){
                Txt(R(x,y+dy,172,26),label,14,Muted);
                Txt(R(x+157,y+dy,149,26),value,14,tint??White,true,2);
            }
            void Terms(SupplyPolicy policy,int raise,bool pay=false){
                if(raise==report.WagePremium&&report.Sourcing==policy&&(!pay||report.ManualTerms))return;
                if(sim.SetBusinessTerms(selected,policy,raise,pay)){
                    view.Changed();RefreshMap();
                }
            }
            if(report.Bankrupt){
                string failed=FirmNames.Name(selected,tiles[selected],report.Brand)+" has closed";
                Txt(R(x,y+10,306,32),failed,Fit(failed,306,19),Rose,true);
                Pair(66,"Jobs lost",report.LastLayoffs.ToString());
                Pair(101,"Failures here",report.Failures.ToString());
                Pair(136,"Closing balance","$"+report.Capital.ToString("N0"),Rose);
                Pair(171,"A new firm can open","Day "+report.ClosedUntil,Mint);
                Txt(R(x,y+225,306,23),"Laid-off workers can apply for new jobs",14,Muted);
                Txt(R(x,y+250,306,23),"after two days. The premises are to let.",14,Muted);
            }else if(report.Kind==Kind.Offices){
                Txt(R(x,y,306,24),"Office   ·   client services",15,Mint,true);
                Pair(35,"Clients today",report.Today.Customers.ToString("N0"));
                Pair(66,"Requests",report.Demand.ToString("N0"));
                Pair(97,"Service capacity",report.ServiceLimit.ToString("N0"));
                Pair(128,"Revenue","$"+report.Today.Revenue.ToString("N0"));
                Pair(199,"Operating cost","$"+report.DailyCosts.ToString("N0"));
            }else{
                Txt(R(x,y,306,24),factory?"Factory   ·   today’s shipments":"Shop   ·   purchasing policy",15,Mint,true);
                if(factory){
                    Pair(32,"Input cases",report.Delivered.ToString("N0"));
                    Pair(64,"Exports",(report.Today.Customers-report.LocalCases).ToString("N0"));
                }else{
                    for(int i=0;i<3;i++){
                        var policy=(SupplyPolicy)i;
                        if(Button(R(x+104*i,y+30,98,32),i==0?"Auto":i==1?"Local":"Imports",report.Sourcing==policy)){
                            Terms(policy,report.WagePremium);return;
                        }
                    }
                    Txt(R(x,y+68,306,22),"Local $10 per item   ·   Imports $14 per item",13,Muted);
                }
                Pair(96,factory?"Local shipments":"Local items",factory?report.LocalCases.ToString("N0")+" cases":(report.LocalCases*5).ToString("N0"),Mint);
                if(factory)Pair(124,"Shops supplied",report.Partners.ToString("N0"));
                else Pair(124,"Imported  /  short",report.Imported.ToString("N0")+"  /  "+report.Shortfall.ToString("N0"),report.Shortfall>0?Gold:White);
                if(report.TradePartner>0){
                    int lot=report.TradePartner-1;
                    int run=NextFreight(report,localTime*60);
                    if(Button(R(x,y+157,146,33),factory?"Visit buyer":"Visit supplier")){
                        InspectLot(lot);GoToLot(lot);return;
                    }
                    if(run>=0){
                        if(Button(R(x+153,y+157,153,33),"Follow truck")){
                            WatchFreight(selected);return;
                        }
                    }else Txt(R(x+153,y+157,153,33),"All delivered",14,Mint,true,1);
                }else Txt(R(x,y+158,306,28),"No local deliveries today",14,Muted,false,1);
                Pair(199,"Goods bill","$"+report.GoodsBill.ToString("N0"));
            }
            if(!report.Bankrupt){
                Pair(228,"Profit today","$"+report.Today.Profit.ToString("N0"),report.Today.Profit<0?Rose:Mint);
                int raise=report.WagePremium;
                Pair(263,report.ManualTerms?"Company pay · yours":"Company pay · auto",(raise<0?"−"+-raise:"+"+raise)+"%");
                if(Button(R(x,y+297,62,33),"−5%")){Terms(report.Sourcing,Max(CitySim.LowestPay,raise-5),true);return;}
                if(Button(R(x+68,y+297,88,33),"Base pay")){Terms(report.Sourcing,0,true);return;}
                if(Button(R(x+162,y+297,62,33),"+5%")){Terms(report.Sourcing,Min(30,raise+5),true);return;}
                if(Button(R(x+230,y+297,76,33),"Auto",!report.ManualTerms)&&report.ManualTerms){sim.SetAutomaticPay(selected);view.Changed();return;}
                Pair(341,"Monthly payroll","$"+report.Payroll.ToString("N0"));
                bool loss=report.Capital+report.Today.Profit<0;
                string info="Raises add to individual contracts.";
                if(factory || report.Kind==Kind.Shops){
                    int next=NextFreight(report,localTime*60);
                    string shipment=next>=0?"Delivery "+ClockText(sim.DeliveryAt(next).Arrival):"Routes clear";
                    info=factory?shipment:sim.ShopStock(selected,(int)(localTime*60))+" in stock   ·   "+shipment;
                }
                // The company's latest decision takes this line for a month.
                if(report.Move!=FirmMove.None&&sim.State.Day-report.MoveDay<30)info=report.Decision;
                Txt(R(x,y+372,306,22),loss?"Bankruptcy expected at midnight":info,13,loss?Rose:Muted);
            }
            if(Button(R(x,y+407,147,38),"Building"))panel=Panel.Inspect;
            if(PrimaryButton(R(x+155,y+407,151,38),"Staff roster"))ListOccupants(true);
        }

        void StaffPanel(float x,float y){
            int minute=(int)(localTime*60);
            var report=sim.Report(selected);
            var crew=report.Crew;
            int duty=0,slot=-1;
            staffMatches.Clear();
            for(int i=0;i<occupants.Count;i++){
                var c=occupants[i];
                bool active=c.Working(minute);
                if(active)duty++;
                if(c.Id==employeeId)slot=i;
                if(staffFilter==0 || staffFilter==1&&active || staffFilter==2&&c.Absent)staffMatches.Add(i);
            }
            if(slot<0)employeeId=0;
            void Row(int dy,string label,string value,Color? color=null){
                Txt(R(x,y+dy,165,26),label,14,Muted);
                Txt(R(x+139,y+dy,167,26),value,14,color??White,true,2);
            }
            void Rule(int dy)=>Fill(R(x,y+dy,306,1),Line);
            void Metric(int dy,string caption,int value,Color color){
                Txt(R(x,y+dy,220,29),caption,15,White,true);
                Txt(R(x+220,y+dy,86,29),value+"%",20,color,true,2);
                Fill(R(x,y+dy+37,306,7),Soft,4);
                if(value>0)Fill(R(x,y+dy+37,306*Clamp01(value/100f),7),color,4);
            }
            if(choosing){CandidatesPanel(x,y,report);return;}
            if(employeeId!=0){
                var c=occupants[slot];
                Portrait(x,y,50,StreetActor.Look(c),c.Id);
                Txt(R(x+62,y,240,26),c.Name,18,White,true);
                Txt(R(x+62,y+26,240,23),c.Occupation+"   ·   "+WorkStatus(c,minute),14,c.Absent?Gold:Mint);
                if(workTab==3){EditEmployee(x,y,c,report);return;}
                if(Button(R(x,y+66,90,33),"Record",workTab==0))workTab=0;
                if(Button(R(x+96,y+66,114,33),"Attendance",workTab==1))workTab=1;
                if(Button(R(x+216,y+66,90,33),"Impact",workTab==2))workTab=2;
                if(workTab==0){
                    Row(119,"Qualification",c.GradeName,Mint);
                    Row(151,"Practice",c.Career.Practice+" incl. "+c.Career.SchoolCredit+" school");
                    Row(183,"Next grade",c.Grade==2?"Top grade":((c.Grade==0?30:180)-c.Career.Practice)+" shifts left");
                    Rule(222);
                    Row(237,"Salary / month","$"+c.Salary.ToString("N0"));
                    Row(269,"Scheduled shift",Hours(c));
                    Row(301,"Fatigue",c.Fatigue+"%",c.Fatigue>=50?Gold:Mint);
                    Row(333,"Satisfaction",c.Satisfaction+"%",c.QuitRisk>0?Gold:Mint);
                    Rule(370);
                    Row(379,"Missed · 30 days",c.MissedDays+" / "+c.ScheduledDays+" shifts");
                    if(c.LastMove!="")Row(409,"Last job",c.LastMove);

                }else if(workTab==1){
                    Row(117,"Last 30 days",c.MissedDays+" missed");
                    int days=(c.Career.Days<<1)|1;
                    int missed=(c.Career.Missed<<1)|(c.Absent?1:0);
                    int medical=(c.Career.Medical<<1)|(c.ClinicLot>=0?1:0);
                    for(int k=0;k<30;k++){
                        int ago=29-k,bit=1<<ago;
                        bool scheduled=(days&bit)!=0;
                        Color color=!scheduled?Soft:(medical&bit)!=0?Rose:(missed&bit)!=0?Gold:Mint;
                        Rect cell=R(x+31*(k%10),y+159+28*(k/10),26,22);
                        Fill(cell,color,5);
                        if(cell.Contains(mouseUI))tip=(ago==0?"Today":ago==1?"Yesterday":ago+" days ago")+"   ·   "+
                            (!scheduled?"No shift recorded":(medical&bit)!=0?"Medical leave":(missed&bit)!=0?"Recovery":"Scheduled");
                    }
                    Txt(R(x,y+244,135,21),"29 days ago",12,Muted);
                    Txt(R(x+220,y+244,85,21),"Today",12,Muted,true,2);
                    Row(281,"Scheduled",c.ScheduledDays+" shifts");
                    Row(311,"Available",(c.ScheduledDays-c.MissedDays).ToString(),Mint);
                    Row(341,"Medical leave",c.MedicalDays.ToString(),Rose);
                    Row(371,"Recovery days",(c.MissedDays-c.MedicalDays).ToString(),Gold);
                    Txt(R(x,y+405,306,21),"Dark cells have no recorded shift.",12,Muted);
                }else{
                    Metric(122,"Shift efficiency",c.Productivity,c.Absent?Gold:Mint);
                    Row(182,"Effective time",c.ShiftMinutes+" / 480 min");
                    Row(214,"Building share",Points(c.Productivity,crew.Positions));
                    Rule(255);
                    if(c.Absent){
                        Row(274,"Missed shift",c.ClinicLot>=0?"Medical leave":"Recovery",Gold);
                        Txt(R(x,y+310,306,27),"This paid shift contributes no work.",14,Muted);
                    }else{
                        Row(269,"Training gap",Loss(c.TrainingLoss));
                        Row(300,"Fatigue",Loss(c.FatigueLoss));
                        Row(331,"Pay gap",Loss(c.PayLoss));
                        Row(362,"Low satisfaction",Loss(c.MoraleLoss));
                        Row(393,"Training time",Loss(c.CourseLoss));
                    }
                }
                if(Button(R(x,y+444,91,38),"‹  Team"))employeeId=0;
                if(Button(R(x+98,y+444,90,38),"Profile"))ShowPerson(selected,slot,true);
                if(PrimaryButton(R(x+195,y+444,111,38),"Manage")){
                    workTab=3;confirmDismiss=course=false;
                    payDraft=c.Career.PayChange;shiftDraft=c.Career.Schedule;
                }
                return;
            }
            if(Button(R(x,y,84,33),"Team",!hiring&&!showEfficiency))hiring=showEfficiency=false;
            if(Button(R(x+91,y,90,33),"Hiring",hiring)){hiring=true;showEfficiency=false;}
            if(Button(R(x+188,y,118,33),"Efficiency",showEfficiency)){showEfficiency=true;hiring=false;}
            if(hiring){
                Row(54,"Open positions",crew.Vacancies+" / "+crew.Positions);
                if(Button(R(x,y+90,149,33),"Automatic",!report.ManualHiring) && report.ManualHiring){
                    if(sim.SetHiring(selected,false))StaffChanged();
                    return;
                }
                if(Button(R(x+157,y+90,149,33),"Manual",report.ManualHiring) && !report.ManualHiring){
                    if(sim.SetHiring(selected,true))StaffChanged();
                    return;
                }
                Txt(R(x,y+126,306,22),report.Kind==Kind.Waste?"Review lost capacity before a transfer.":report.ManualHiring?"Vacancies stay open until you hire.":"The city fills open positions.",13,Muted);
                var labor=sim.Stats.Labor;
                Txt(R(x,y+145,306,22),$"{sim.Stats.seekingToday:N0} looking for work"+(labor.OutOfReach>0?$", {labor.OutOfReach:N0} live too far away":""),13,Muted);
                if(crew.Vacancies>0 && !report.Bankrupt){
                    if(PrimaryButton(R(x,y+170,306,37),"Find candidates")){
                        choosing=true;transfers=false;candidateId=candidatePage=0;candidateRevision=-1;
                    }
                }else Txt(R(x,y+173,306,30),report.Bankrupt?"Workplace closed":"All positions filled",15,Mint,true,1);
                Rule(222);
                Row(237,"Satisfaction",crew.Hired==0?"—":crew.Satisfaction+"%",Mint);
                Row(268,"At risk of quitting",crew.AtRisk+" / "+crew.Hired,crew.AtRisk>0?Gold:White);
                Txt(R(x,y+310,306,22),"Turnover   ·   since opening",13,Muted,true);
                Row(338,"Resignations",report.Resignations.ToString());
                Row(369,"Dismissals",report.Dismissals.ToString());
                Row(400,"Transfers out",report.TransfersOut.ToString());
            }else if(showEfficiency){
                Metric(53,"Daily efficiency",crew.Efficiency,Mint);
                Row(108,"Effective shifts",(crew.Output/100f).ToString("0.##")+" / "+crew.Positions);
                Txt(R(x,y+145,306,21),"Efficiency lost · percentage points",12,Muted,true);
                Row(169,"Vacancies  ·  "+crew.Vacancies,Points(crew.Vacancies*100,crew.Positions));
                Row(196,"Absences  ·  "+crew.Absent,Points(crew.Absent*100,crew.Positions));
                Row(223,"Training gap",Points(crew.TrainingLoss,crew.Positions));
                Row(250,"Fatigue",Points(crew.FatigueLoss,crew.Positions));
                Row(277,"Pay gap",Points(crew.PayLoss,crew.Positions));
                Row(304,"Low satisfaction",Points(crew.MoraleLoss,crew.Positions));
                Row(331,"Training time",Points(crew.CourseLoss,crew.Positions));
                Rule(366);
                Row(374,"Monthly payroll","$"+report.Payroll.ToString("N0"));
                string impact=Catalog.Response(report.Kind)?Catalog.ReadyCapacity(tiles[selected])+" units of staffed capacity":
                    report.Kind==Kind.Clinic?"Clinicians at ≤80% take longer per visit.":
                    report.Kind==Kind.School?new SchoolDay(tiles[selected],report).Advice(tiles[selected],crew):
                    Catalog.Business(report.Kind)?"Service limit   "+report.ServiceLimit.ToString("N0")+(report.Kind==Kind.Offices?" clients / day":" orders / day"):
                    report.PendingWork+" hours of maintenance left.";
                Txt(R(x,y+405,306,25),impact,13,Gold);
            }else{
                Row(47,ClockText(minute)+"   ·   "+crew.Hired+" hired",crew.Efficiency+"% efficient",Mint);
                void Filter(int offset,int width,string caption,int id){
                    if(Button(R(x+offset,y+85,width,31),caption,staffFilter==id)){
                        staffFilter=id;rosterPage=0;
                    }
                }
                Filter(0,66,"All",0);Filter(73,110,"On duty "+duty,1);Filter(190,116,"Absent "+crew.Absent,2);
                const int size=4;
                int pages=Max(1,(staffMatches.Count+size-1)/size);
                rosterPage=Clamp(rosterPage,0,pages-1);
                if(staffMatches.Count==0)Txt(R(x,y+204,306,46),occupants.Count==0?"No employees hired yet.":staffFilter==1?"No one on duty.":"No absences today.",15,Muted,false,1);
                for(int k=0;k<size&&rosterPage*size+k<staffMatches.Count;k++){
                    var c=occupants[staffMatches[rosterPage*size+k]];
                    Rect r=R(x,y+132+k*65,306,58);
                    ListRow(r);
                    Portrait(x+8,r.y+8,42,StreetActor.Look(c),c.Id);
                    Txt(R(x+60,r.y+5,161,24),c.Name,15,White,true);
                    Txt(R(x+202,r.y+5,93,24),WorkStatus(c,minute),12,c.Absent?Gold:c.Working(minute)?Mint:Muted,true,2);
                    Txt(R(x+60,r.y+29,237,23),c.GradeName+"   ·   "+Hours(c),13,Muted);
                    if(Action(r,"View employment record")){employeeId=c.Id;workTab=0;}
                }
                if(pages>1){
                    if(Button(R(x,y+398,47,31),"‹"))rosterPage=(rosterPage+pages-1)%pages;
                    Txt(R(x+52,y+398,202,31),(rosterPage+1)+" / "+pages,14,Muted,true,1);
                    if(Button(R(x+259,y+398,47,31),"›"))rosterPage=(rosterPage+1)%pages;
                }
            }
            if(Button(R(x,y+444,148,38),"Building"))panel=Panel.Inspect;
            if(Button(R(x+156,y+444,150,38),"Operations"))OpenReports();
        }
        static string Loss(int points)=>(points==0?"":"−")+points+" pts";
        static string Points(int units,int capacity)=>capacity==0?"—":(units/(float)capacity).ToString("0.##")+" pts";
    }
}
