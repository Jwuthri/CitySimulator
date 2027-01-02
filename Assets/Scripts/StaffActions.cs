using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool hiring,choosing,transfers,confirmDismiss,course;
        int payDraft,shiftDraft,candidatePage,candidateId,candidateRevision=-1;
        readonly List<Citizen> applicants=new List<Citizen>();

        bool followCandidate;
        int? candidateFrom;
        bool HireCandidate(Citizen person){
            if(!sim.Recruit(selected,person.Id,person.Work))return false;
            if(followCandidate)WatchHire(selected,person);
            choosing=hiring=false;employeeId=person.Id;workTab=staffFilter=0;
            StaffChanged();return true;
        }
        void StaffChanged(){
            view.Changed();
            RefreshMap();
            ReadRoster();
        }

        void EditEmployee(float x,float y,Citizen c,Operations report){
            void Note(int dy,string caption)=>Txt(R(x,y+dy,306,24),caption,13,Muted);
            void Row(int dy,string label,string value,Color color){
                Txt(R(x,y+dy,154,26),label,14,Muted);
                Txt(R(x+144,y+dy,162,26),value,14,color,true,2);
            }
            if(confirmDismiss){
                Txt(R(x,y+88,306,35),"Dismiss "+c.Name+"?",18,White,true);
                Note(142,"This ends the contract and any training.");
                Note(169,"Hiring switches to manual so the position");
                Note(194,"stays open until you choose a replacement.");
                Note(233,"They can seek work again in three days.");
                Row(289,"Payroll reduction","$"+c.Salary.ToString("N0")+" / mo",Mint);
                Row(321,"Output lost",c.ShiftMinutes+" min / day",Gold);
                if(Button(R(x,y+444,147,38),"Cancel"))confirmDismiss=false;
                if(Button(R(x+155,y+444,151,38),"Confirm firing")){
                    if(sim.Dismiss(selected,c.Id)){
                        employeeId=0;hiring=true;showEfficiency=false;choosing=false;
                        StaffChanged();
                    }
                    confirmDismiss=false;
                }
                return;
            }
            var draft=sim.PreviewContract(c,payDraft,shiftDraft,course);
            Row(71,"Salary / month","$"+draft.Salary.ToString("N0")+"  ("+(payDraft>0?"+":"")+payDraft+"%)",Mint);
            if(Button(R(x,y+102,88,32),"−5%"))payDraft=Max(-30,payDraft-5);
            if(Button(R(x+95,y+102,116,32),"Standard"))payDraft=0;
            if(Button(R(x+218,y+102,88,32),"+5%"))payDraft=Min(50,payDraft+5);
            bool clinic=c.Employer==Kind.Clinic;
            Note(147,"Shift start   ·   8 hours");
            for(int i=0;i<4;i++){
                string label=i==0?"Auto":i==2?"08:00":i==1?(clinic?"00:00":"06:00"):(clinic?"16:00":"12:00");
                if(Button(R(x+i*78,y+174,72,33),label,shiftDraft==i))shiftDraft=i;
            }
            if(c.Career.Lessons>0)Note(222,"In training   ·   "+c.Career.Lessons+" shifts left");
            else if(c.Grade==2)Note(222,"Senior grade   ·   Training complete");
            else if(Button(R(x,y+221,306,33),course?"Training selected   ·   Undo":"Train for 5 shifts",course))course=!course;
            if(c.Grade!=2)Note(258,"+5 practice per shift   ·   −20 output pts");
            Fill(R(x,y+292,306,1),Line);
            string Change(int a,int b)=>a==b?a+"%":a+"%  →  "+b+"%";
            Row(301,"Satisfaction",Change(c.Satisfaction,draft.Satisfaction),Mint);
            Row(328,"Quit risk / day",c.QuitRisk==draft.QuitRisk?$"{c.QuitRisk:F1}%":$"{c.QuitRisk:F1}%  →  {draft.QuitRisk:F1}%",draft.QuitRisk>0?Gold:White);
            Row(355,"Shift efficiency",Change(c.Productivity,draft.Productivity),White);
            var crew=report.Crew;
            int before=crew.Efficiency;
            crew.Output+=draft.Productivity-c.Productivity;
            Row(382,"Building estimate",Change(before,crew.Efficiency),Mint);
            if(Button(R(x,y+444,86,38),"Cancel"))workTab=0;
            if(HudLink(R(x+93,y+444,86,38),"Fire…",Rose))confirmDismiss=true;
            if(PrimaryButton(R(x+186,y+444,120,38),"Apply")){
                if(sim.SetContract(selected,c.Id,payDraft,shiftDraft,course))StaffChanged();
                workTab=0;
            }
        }

        void OfferDetails(float x,float y,int lot,Citizen person){
            var offer=sim.Offer(lot,person);
            void Note(int i,string label,Color color)=>Txt(R(x,y+i*25,306,25),label,Fit(label,306,13),color,true);
            Note(0,$"{offer.GradeName}  ·  {offer.Career.Practice} shifts  ·  "+
                (offer.Employer==Kind.Clinic?ClockText(offer.Shift*480):"Auto shift"),Pearl);
            Note(1,"Monthly pay   "+Money(person.Salary)+" → "+Money(offer.Salary),White);
            void Door(int id,int delta,int row){
                var t=tiles[id];var r=sim.Report(id);int n=r.Crew.Hired;
                var after=t;after.jobs=Max(0,t.jobs+delta);
                string detail="";
                if(t.kind==Kind.School){
                    int seats=after.jobs*Catalog.PupilsPerTeacher;
                    var d=new SchoolDay(t,r);
                    int change=d.LessonChange(r.Crew,delta>0?offer.Productivity:-person.Productivity);
                    detail=delta>0?$"Up to +{Min(r.TurnedAway,Catalog.PupilsPerTeacher)} in · {Signed(change)} lessons":
                        $"−{Catalog.PupilsPerTeacher} seats · {Max(0,r.Enrollment-seats)} at risk · {Signed(change)} lessons";
                }else if(Catalog.Response(t.kind))detail=Signed(Catalog.ReadyCapacity(after)-Catalog.ReadyCapacity(t))+" units";
                else if(t.kind==Kind.Clinic){
                    int shift=delta>0?offer.Shift:person.Shift;
                    int nShift=shift==0?r.Crew.Night:shift==1?r.Crew.Day:r.Crew.Evening;
                    detail=$"{ClockText(shift*480)}  {nShift} → {Max(0,nShift+delta)}";
                }
                if(Catalog.StaffLimited(t.kind)&&!t.mapped)detail+="  City "+Signed(Catalog.Upkeep(after)-Catalog.Upkeep(t))+" $/mo";
                bool last=delta<0&&n==1;
                Note(row,$"{r.Kind}  {Location(id)}   {n} → {n+delta}"+(last?"  ·  Empty":""),delta>0?Mint:Gold);
                Note(row+1,detail.Length>0?detail:last?"Last worker leaves":"Before reassignment or rehiring",Pearl);
            }
            Door(lot,1,2);
            if(person.Work>=0)Door(person.Work,-1,4);
            Note(6,offer.Employer==Kind.School?"$0 once · lessons before roster changes":
                person.Work>=0?"Transfer · no net employment gain":"One new employed resident",White);
        }

        void CandidatesPanel(float x,float y,Operations report){
            if(candidateId==0)candidateFrom=null;
            if(candidateRevision!=sim.Revision){
                sim.Candidates(selected,transfers,applicants);
                candidateRevision=sim.Revision;
            }
            if(candidateId!=0){
                int index=applicants.FindIndex(a=>a.Id==candidateId);
                if(index<0||candidateFrom.HasValue&&applicants[index].Work!=candidateFrom){candidateId=0;Notify("Staffing changed · review again");return;}
                var person=applicants[index];
                Portrait(x,y,50,StreetActor.Look(person),person.Id);
                Txt(R(x+62,y,242,27),person.Name,18,White,true);
                Txt(R(x+62,y+27,242,23),transfers?"Transfer from "+Location(person.Work):"Available to hire",14,Mint);
                OfferDetails(x,y+88,selected,person);
                var trip=sim.JobAccess(selected,person);
                string estimate=trip.minutes==0?"Travel time unknown":$"~{trip.minutes} min one way";
                Txt(R(x,y+282,306,25),estimate+(transfers?"":$"  ·  Auto limit {trip.limit} min"),14,Pearl);
                FollowOption(x,y+330,selected,ref followCandidate);
                if(Button(R(x,y+444,146,38),"‹  Candidates"))candidateId=0;
                if(PrimaryButton(R(x+154,y+444,152,38),transfers?"Transfer":"Hire")){
                    if(!HireCandidate(person)){candidateRevision=-1;candidateId=0;Notify("Staffing changed · check available workers");}
                    candidateId=0;candidateRevision=-1;
                }
                return;
            }
            void Filter(int dx,bool employed,string label){
                if(Button(R(x+dx,y,149,33),label,transfers==employed) && transfers!=employed){
                    transfers=employed;candidatePage=0;candidateRevision=-1;
                }
            }
            Filter(0,false,"Job seekers");Filter(157,true,"Transfers");
            Txt(R(x,y+48,306,24),applicants.Count+" eligible   ·   "+sim.LocalVacancies(selected,report)+" open positions",14,Muted);
            if(applicants.Count==0){
                Txt(R(x,y+184,306,27),"No eligible candidates here.",15,White,true,1);
                Txt(R(x,y+216,306,27),sim.VacancyBlock(selected)??(transfers?"No available local transfers.":"Try transfers from other workplaces."),13,Muted,false,1);
            }
            const int size=5;
            int pages=Max(1,(applicants.Count+size-1)/size);
            candidatePage=Clamp(candidatePage,0,pages-1);
            for(int k=0;k<size && candidatePage*size+k<applicants.Count;k++){
                var c=applicants[candidatePage*size+k];
                Rect r=R(x,y+84+60*k,306,54);
                ListRow(r);
                Portrait(x+7,r.y+7,40,StreetActor.Look(c),c.Id);
                Txt(R(x+58,r.y+4,224,23),c.Name,15,White,true);
                Txt(R(x+58,r.y+26,240,22),sim.Offer(selected,c).GradeName+"   ·   "+(transfers?c.Occupation:"Available"),13,Muted);
                if(Action(r,"Review offer")){candidateId=c.Id;candidateFrom=c.Work;followCandidate=NewWatch(selected);}
            }
            if(pages>1){
                if(Button(R(x,y+393,47,31),"‹"))candidatePage=(candidatePage+pages-1)%pages;
                Txt(R(x+54,y+393,198,31),(candidatePage+1)+" / "+pages,14,Muted,true,1);
                if(Button(R(x+259,y+393,47,31),"›"))candidatePage=(candidatePage+1)%pages;
            }
            if(Button(R(x,y+444,306,38),"‹  Hiring"))choosing=false;
        }
    }
}
