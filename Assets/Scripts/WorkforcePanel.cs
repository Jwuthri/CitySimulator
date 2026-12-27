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
            if(employeeId!=0){
                var c=occupants[slot];
                Portrait(x,y,50,StreetActor.Look(c));
                Txt(R(x+62,y,240,26),c.Name,18,White,true);
                Txt(R(x+62,y+26,240,23),c.Occupation+"   ·   "+WorkStatus(c,minute),14,c.Absent?Gold:Mint);
                if(Button(R(x,y+66,90,33),"Record",workTab==0))workTab=0;
                if(Button(R(x+96,y+66,114,33),"Attendance",workTab==1))workTab=1;
                if(Button(R(x+216,y+66,90,33),"Impact",workTab==2))workTab=2;
                if(workTab==0){
                    Row(119,"Qualification",c.GradeName,Mint);
                    Row(151,"Practice",c.Career.Practice+" shifts");
                    Row(183,"Next grade",c.Grade==2?"Top grade":((c.Grade==0?30:180)-c.Career.Practice)+" shifts left");
                    Rule(222);
                    Row(237,"Salary / month","$"+c.Salary.ToString("N0"));
                    Row(269,"Scheduled shift",Hours(c));
                    Row(301,"Fatigue",c.Fatigue+"%",c.Fatigue>=50?Gold:Mint);
                    Rule(341);
                    Row(354,"Missed · 30 days",c.MissedDays+" / "+c.ScheduledDays+" shifts");
                    Txt(R(x,y+385,306,23),c.MedicalDays+" medical   ·   "+(c.MissedDays-c.MedicalDays)+" recovery",13,Muted);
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
                        Txt(R(x,y+372,306,24),"Base pay   $"+c.BasePay.ToString("N0")+" / month",13,Muted);
                    }
                }
                if(Button(R(x,y+444,148,38),"‹  Employees"))employeeId=0;
                if(Button(R(x+156,y+444,150,38),"Profile",true))ShowPerson(selected,slot,true);
                return;
            }
            if(Button(R(x,y,148,33),"Team",!showEfficiency))showEfficiency=false;
            if(Button(R(x+156,y,150,33),"Efficiency",showEfficiency))showEfficiency=true;
            if(showEfficiency){
                Metric(53,"Daily efficiency",crew.Efficiency,Mint);
                Row(108,"Effective shifts",(crew.Output/100f).ToString("0.##")+" / "+crew.Positions);
                Txt(R(x,y+145,306,21),"Efficiency lost · percentage points",12,Muted,true);
                Row(173,"Vacancies  ·  "+crew.Vacancies,Points(crew.Vacancies*100,crew.Positions));
                Row(203,"Absences  ·  "+crew.Absent,Points(crew.Absent*100,crew.Positions));
                Row(233,"Training gap",Points(crew.TrainingLoss,crew.Positions));
                Row(263,"Fatigue",Points(crew.FatigueLoss,crew.Positions));
                Row(293,"Pay gap",Points(crew.PayLoss,crew.Positions));
                Rule(329);
                Row(340,"Monthly payroll","$"+report.Payroll.ToString("N0"));
                string impact=report.Kind==Kind.Clinic?"At 80% or less, treatment takes longer.":
                    report.Kind==Kind.School?report.Instruction+" pupils can receive a full lesson.":
                    report.Kind==Kind.Shops||report.Kind==Kind.Industry?"Service limit   "+report.ServiceLimit.ToString("N0")+" orders / day":
                    report.PendingWork+" hours of maintenance left.";
                Txt(R(x,y+381,306,25),impact,13,Gold);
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
                    Fill(r,r.Contains(mouseUI)?Solid(0x305265):Soft,10);
                    Portrait(x+8,r.y+8,42,StreetActor.Look(c));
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
