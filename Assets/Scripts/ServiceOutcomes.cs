using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Haven {
    [System.Serializable] public struct FacilityTrial {
        public Kind kind;
        public SchoolTrial study;
        public int source,target,forecast,opened,openingHelp,help,other,gone,waiting,additional,days;
        public int[] queue,served;
        public int attendance,instruction,wait,late;
    }
    public sealed partial class CityState {
        public FacilityTrial schoolTrial,clinicTrial;
    }
    public sealed partial class CitySim {
        internal void TrackQueue(int source,int target,Tile candidate,int group,int minute,int price=0,int donor=-1){
            bool school=candidate.kind==Kind.School;
            if((uint)source>=Tiles.Length||(uint)target>=Tiles.Length||Tiles[source].kind!=candidate.kind||!school&&candidate.kind!=Kind.Clinic)return;
            var ids=new HashSet<int>();
            for(int i=0;i<living;i++){
                var c=residents[i];
                if(school?c.Age>=6&&c.Age<18&&c.School<0&&sites[c.Home].SchoolId==source:
                   c.ClinicLot==source&&c.Visit.Arrival<=minute&&c.Visit.Start>minute&&c.Visit.Finish>minute)ids.Add(c.Id);
            }
            var reach=QueueReach(source,candidate,target,group,minute);
            candidate.jobs=Catalog.JobCapacity(candidate);
            int seats=school?candidate.jobs*Catalog.PupilsPerTeacher:Catalog.OnDuty(candidate,minute);
            SiteSupply(group,out int power,out int water);
            if(group==0||power<Catalog.PowerLoad(candidate)||water<Catalog.WaterLoad(candidate))seats=0;
            var trial=new FacilityTrial{source=source,target=target,kind=candidate.kind,waiting=ids.Count,
                forecast=Min(reach.reachable,Max(0,seats-(target==source?reach.overlap:0))),queue=new int[ids.Count]};
            ids.CopyTo(trial.queue);
            if(school){
                trial.study=FollowSchool(source,donor,price,candidate);
                State.schoolTrial=trial;
            }else State.clinicTrial=trial;
        }
        void MeasureTrial(ref FacilityTrial t){
            if(t.queue==null||t.kind==Kind.Empty||t.days>=30||(uint)t.target>=Tiles.Length)return;
            var tile=Tiles[t.target];
            if(tile.kind!=t.kind){t=default;return;}
            bool school=t.kind==Kind.School;
            if(tile.build>0&&school)return;
            var ids=new HashSet<int>(t.queue);
            var treated=t.served==null?new HashSet<int>():new HashSet<int>(t.served);
            t.help=t.other=t.waiting=t.additional=0;
            for(int i=0;i<living;i++){
                var c=residents[i];
                int at=school?c.School:c.ClinicLot>=0&&c.Visit.Start<1440?c.ClinicLot:-1;
                if(!ids.Remove(c.Id)){if(at==t.target)t.additional++;continue;}
                if(!school&&at>=0&&!treated.Contains(-c.Id)&&!treated.Contains(c.Id))treated.Add(at==t.target?c.Id:-c.Id);
                if(school?at==t.target:treated.Contains(c.Id))t.help++;
                else if(school?at>=0:treated.Contains(-c.Id))t.other++;
                else t.waiting++;
            }
            if(!school){t.served=new int[treated.Count];treated.CopyTo(t.served);}
            t.gone=ids.Count;
            if(tile.build>0)return;
            if(t.opened==0){t.opened=State.Day;t.openingHelp=t.help;}
            t.days=State.Day-t.opened;
            var report=Report(t.target);
            t.attendance=report.Today.Attendance;t.instruction=report.Instruction;t.wait=report.AverageWait;t.late=report.Today.Late;
        }
    }
    public sealed partial class Mayor {
        bool resultsOpen;
        int planSource=-1,schoolPeriod,schoolDetail;
        void SchoolResults(float x,float y,FacilityTrial t){
            var s=t.study;
            if((schoolPeriod==2&&t.days<30)||(schoolPeriod==3&&t.days<90)||(schoolPeriod==4&&t.days<360)||!s.open)schoolPeriod=0;
            Txt(R(x,y,163,29),s.open?$"School · day {t.days}":"School · building",16,White,true);
            for(int i=0;i<5;i++){
                int d=i==2?30:i==3?90:360;
                if(i>0&&(!s.open||i>1&&t.days<d))continue;
                if(Button(R(x+168+i*89,y,84,28),i==0?"Latest":i==1?"Opening":"+"+d,schoolPeriod==i))schoolPeriod=i;
            }
            var r=schoolPeriod switch{1=>s.opening,2=>s.month,3=>s.quarter,4=>s.year,_=>s.live};
            void Text(int i,string text,Color tint)=>Txt(R(x,y+38+i*28,611,26),text,Fit(text,611,15),tint,true);
            if(schoolDetail==0){
                Text(0,$"Original queue · {r.admitted} here · {r.otherOffer} elsewhere · {r.stillWaiting} waiting · {r.leftQueue} aged out · {r.missingQueue} missing",Gold);
                Text(1,$"All {s.initial} tracked · {r.here} here · {r.elsewhere} elsewhere · {r.waiting} waiting · {r.aged} aged out · {r.gone} missing",Mint);
                Text(2,$"{r.moved} moved home · {r.switched} switched school · {r.absent} in care · {r.newcomers} new to target",Pearl);
            }else{
                Text(0,$"Since decision · {r.lessons/(double)Career.Unit:N1} lessons · {r.travel:N0} outbound pupil min",Gold);
                Text(1,$"City lessons/day {s.initialCity} → {r.city} · {r.cityLessons:N0} total"+(s.donor<0?"":$" · Donor {s.initialDonor} → {r.donor} · {r.displaced} lost seats"),Mint);
                Text(2,$"Sites · {Money(s.price)} once · {Dollars(r.cost30/30)} upkeep to date · {Money(r.bill)}/mo now",Pearl);
            }
            if(Button(R(x,y+133,182,33),"Original pupils",schoolDetail==0))schoolDetail=0;
            if(Button(R(x+189,y+133,216,33),"Lessons and cost",schoolDetail==1))schoolDetail=1;
            if((uint)t.target<tiles.Length&&tiles[t.target].kind==Kind.School&&Button(R(x+412,y+133,202,33),"Inspect school"))InspectLot(t.target);
        }
        void TrialSheet(float x,float y){
            void Result(FacilityTrial r,string title){
                Txt(R(x,y,612,29),title,18,White,true);y+=32;
                if(r.queue==null||r.kind==Kind.Empty){Txt(R(x,y,622,24),"No recorded baseline. Compare a site or expand first.",14,Muted);y+=145;return;}
                string stage=r.opened==0?"Under construction":$"Opening +{r.days} days";
                Txt(R(x,y,610,25),$"{stage}   ·   Original queue {r.queue.Length}   ·   Forecast up to {r.forecast}",15,Gold,true);
                Txt(R(x,y+29,610,25),$"At opening {r.openingHelp}   ·   Here {r.help}   ·   Elsewhere {r.other}   ·   Waiting {r.waiting}   ·   Gone {r.gone}",15,Mint,true);
                string metric=r.kind==Kind.School?$"Attendance {r.attendance}   ·   Instruction {r.instruction}":$"Wait {r.wait} min   ·   Late {r.late}";
                Txt(R(x,y+58,614,25),$"Outside original queue {r.additional}   ·   {metric}",14,Pearl);
                var t=tiles[r.target];
                if(t.kind==r.kind){
                    string supply=!t.connected||!t.power||!t.water?"Check access and utilities":$"{t.jobs} / {Catalog.JobCapacity(t)} posts filled";
                    if(Button(R(x,y+92,345,33),supply+"   ›"))InspectLot(r.target);
                }
                y+=155;
            }
            if(wallet.schoolTrial.study.recorded){SchoolResults(x,y,wallet.schoolTrial);y+=187;}
            else Result(wallet.schoolTrial,"Education");
            Result(wallet.clinicTrial,"Health care");
        }
    }
}
