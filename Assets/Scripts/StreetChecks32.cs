#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Haven {
    public static partial class StreetChecks23 {
        public static void Wealth32(){Guard26();FortuneChecks.Verify();}
        public static void Phase32(){
            Guard26();
            FortuneChecks.Instruction();
            Mayor.CheckSaveTables();
            var root=Environment.GetEnvironmentVariable("TIDE32");
            using var log=File.CreateText(Path.Combine(root,"schools.csv"));
            log.AutoFlush=true;
            log.WriteLine("choice,day,openingDay,pupils,here,elsewhere,waiting,aged,missing,moved,switched,newcomers,queueHere,queueOther,queueWaiting,lessons,minutes,donorLessons,cityLessons,upfront,schoolCost30,jobs,pay,burdened,cash,debt,residual,graduatesHired,entryCredit,eligible,graduatePay");
            var old=Path.Combine(root,"prior","decade.csv");
            if(File.Exists(old)){
                var baseline=File.ReadAllLines(old);
                Check(baseline.Length==23&&baseline.SequenceEqual(File.ReadAllLines(Path.Combine(root,"decade.csv"))),"238 annual replay");
            }
            LaborChecks.SplitClass();
            LaborChecks.Review32();
            LaborChecks.SchoolChoices(log);
            Debug.Log("Phase32 school checks passed");
        }
    }
    public sealed partial class Mayor {
        internal static void MeasureStorage32(CityState s){
            var snapshot=new Snapshot{state=s,tiles=Array.Empty<Tile>()};
            using var packed=new MemoryStream();
            LargeCitySave.Write(packed,snapshot);
            long bytes=packed.Length;int json=JsonUtility.ToJson(s).Length;
            packed.Position=0;
            var back=LargeCitySave.Read(packed).state;
            if(back.schoolTrial.study.pupils.Length!=56)throw new InvalidDataException("235 trial metadata");
            packed.SetLength(0);s.schoolTrial=default;
            LargeCitySave.Write(packed,snapshot);
            long plain=packed.Length;
            packed.SetLength(0);LargeCitySave.WritePartsVersion(packed,snapshot,false);
            Debug.Log($"Phase32 storage 60 residents, no tiles. THB2 {packed.Length} THB3 {plain} with active trial {bytes} bytes, JSON trial adds {json-JsonUtility.ToJson(s).Length} chars");
        }
    }

    public sealed partial class CitySim {
        // Exercise the serial medical handover and the retained path in one census.
        internal void MedicalDay32(){
            var c=residents[2];c.ClinicAddress=1;c.Visit=default;residents[2]=c;
            int expected=SchoolDay.Share(Report(c.School));
            Step();
            StreetChecks23.Check(TryCitizen(c.Id,out var patient)&&patient.Career.SchoolDays==0&&
                TryCitizen(4,out var pupil)&&pupil.Career.InstructionUnits==expected&&expected>0,"236 two settlement paths");
        }
        internal void TestProfit32(int lot,long profit){
            var r=reports[lot];r.Today.Profit=profit;reports[lot]=r;reviewRevision=-1;
        }
    }
    public static partial class LaborChecks {
        internal static void Review32(){
            foreach(int count in new[]{1,2}){
                const int n=64;
                var t=Street(n);Utilities(t,n,8);
                int h=Put(t,n,10,Kind.Homes,count),f=Put(t,n,11,Kind.Shops);
                var staff=Adults(h,count,i=>new Career{Field=Kind.Shops,Level=1,Practice=400-i});
                for(int i=0;i<count;i++)staff[i].Work=f;
                using var town=Town(t,n,staff);
                Check(town.TryCitizen(1,out var c)&&c.Promotable,"237 candidate");
                town.TestProfit32(f,10000);
                if(count==1){Check(town.PromotionNote(c).Contains("full"),"237 pay band");continue;}
                Check(town.PromotionNote(c).Contains("Eligible"),"237 eligible");
                town.TestProfit32(f,-1);
                Check(town.PromotionNote(c).Contains("Profit"),"237 profit");
                Check(town.SetBusinessTerms(f,SupplyPolicy.Automatic,5,true)&&town.PromotionNote(c).Contains("Manual"),"237 company");
                c.Career.PlayerContract=true;
                Check(town.PromotionNote(c).Contains("contract"),"237 contract");
            }
        }
        internal static void SplitClass(){
            const int n=64;
            var t=Street(n);Utilities(t,n,8);
            int h=Put(t,n,10,Kind.Homes,30,5),a=Put(t,n,11,Kind.School),b=Put(t,n,15,Kind.School),
                far=Put(t,n,49,Kind.Homes,1);
            var people=Adults(h,31);
            people[0].Work=a;people[1].Work=b;
            for(int i=2;i<people.Length;i++)people[i].BirthDay=-10*360;
            people[30].Home=far;t[h].income=1;
            using var town=Town(t,n,people);
            var p=town.HomeLessons(h);
            Check(p.children==28&&p.present==28&&town.CityLessons().outside==1,"233 home and no reach");
            Check(town.TryCitizen(3,out var first)&&first.School==a&&town.TryCitizen(30,out var last)&&last.School==b,"233 alternate sibling");
            using(var medical=Town((Tile[])t.Clone(),n,people))medical.MedicalDay32();
            town.TrackQueue(a,a,t[a],t[a].group,0);town.ReadSchool();
            var past=town.CaptureState();
            t[a].privateSchool=t[b].privateSchool=true;town.Refresh();
            Check(town.HomeLessons(h).waiting==28&&town.QueueReach(a,t[a],a,t[a].group,0).reachable==0,"233 tuition");
            t[a]=default;town.Refresh();
            Check(!town.State.schoolTrial.study.recorded&&past.schoolTrial.study.pupils.Length==24,"235 removal and immutable checkpoint");
        }

        internal static void SchoolChoices(StreamWriter file){
            const int n=64;
            var map=Street(n);Utilities(map,n,12);
            int h=Put(map,n,9,Kind.Homes,40,5),school=Put(map,n,10,Kind.School,0,1),
                donor=Put(map,n,35,Kind.School,0,1),other=Put(map,n,36,Kind.Homes,20,5),
                second=school+1,firm=Put(map,n,14,Kind.Industry,0,3);
            map[school].serviceCut=80;
            var people=Adults(h,60);
            for(int i=0;i<people.Length;i++){
                if(i>=40)people[i].Home=other;
                if(i==0||i==40){people[i].Work=i==0?school:donor;continue;}
                if(i<3)continue;
                people[i].BirthDay=i<15?-18*360+60:-12*360;
            }
            Operations Manual(int lot)=>new Operations{Kind=map[lot].kind,Lot=lot,ManualHiring=true};
            string save;
            using(var first=Town(map,n,people,Manual(school),Manual(donor),Manual(firm))){
                var d=first.CityLessons();
                var r=first.Report(school);
                Debug.Log($"School fixture {r.Enrollment} +{r.TurnedAway} posts {r.Crew.Positions}, donor {first.Report(donor).Enrollment}, outside {d.outside}");
                Check(r.Enrollment==24&&r.TurnedAway==13&&first.Report(donor).Enrollment==19,"231 accepting school");
                Check(d.present+d.care+d.waiting+d.outside==56&&d.outside==0,"231 school census");
                save=JsonUtility.ToJson(first.CaptureState());
            }

            string Branch(string choice,bool reload=false){
                var t=(Tile[])map.Clone();
                var town=new CitySim(t,n,JsonUtility.FromJson<CityState>(save));
                var basis=CashBasis.At(town.State);
                string output="";
                try{
                    if(choice=="hire"||choice=="transfer"){
                        Check(town.Recruit(school,choice=="hire"?2:41,choice=="hire"?-1:donor),"234 "+choice);
                        Check(!town.Recruit(school,41,donor),"234 stale purchase");
                    }else{
                        int target=choice=="second"?second:school;
                        var next=t[school];int price=0;
                        if(choice=="fund")next.serviceCut=0;
                        if(choice=="expand"){next.quality++;price=Math.Max(150,Catalog.Price(next)/3)*next.quality;}
                        if(choice=="second"){
                            next=new Tile{kind=Kind.School,level=1};
                            price=Catalog.Price(next);next.build=Catalog.Duration(next);
                        }
                        town.TrackQueue(school,target,next,t[school].group,0,price);
                        town.State.Money-=price;town.State.editSpend+=price;
                        t[target]=next;town.Refresh();
                    }
                    var start=town.State.schoolTrial.study;
                    long steps=0,upkeep=0;
                    Check(start.initial==(choice=="transfer"?56:37),"235 cohort "+choice+" "+start.initial);
                    var seen=new bool[16];int hired=0,credit=0;
                    int divergence=0;
                    if(!reload&&choice=="transfer")Mayor.MeasureStorage32(town.CaptureState());
                    for(int day=1;day<=360;day++){
                        if(day==60)town.SetHiring(firm,false);
                        var before=town.CityLessons();
                        long prior=0;
                        if(day==1)foreach(var c in town.ScheduledRoster)prior+=c.Career.InstructionUnits;
                        long tick=System.Diagnostics.Stopwatch.GetTimestamp();
                        town.Step();
                        steps+=System.Diagnostics.Stopwatch.GetTimestamp()-tick;
                        upkeep+=Catalog.Upkeep(t[school])+(choice=="transfer"?Catalog.Upkeep(t[donor]):choice=="second"?Catalog.Upkeep(t[second]):0);
                        int eligible=0,pay=0,total=0;
                        foreach(var c in town.ScheduledRoster){
                            prior-=c.Career.InstructionUnits;
                            if(c.HasJob)total+=c.Salary;
                            if(c.Id<4||c.Id>15)continue;
                            if(divergence==0&&c.Career.EntryCredit!=Math.Min(10,c.Career.SchoolDays/30)){
                                divergence=day;
                                if(!reload)Debug.Log($"Phase32 {choice} first entry threshold change day {day} pupil {c.Id} attendance {c.Career.SchoolDays} lessons {c.Career.InstructionUnits/(double)Career.Unit:F3} projected {c.Career.EntryCredit}");
                            }
                            if(!c.HasJob)continue;
                            if(!seen[c.Id]){seen[c.Id]=true;hired++;credit+=c.Career.SchoolCredit;}
                            if(c.Promotable)eligible++;
                            pay+=c.Salary;
                        }
                        if(day==1&&choice=="transfer")Check(town.State.schoolTrial.study.live.displaced==19,"234 donor lost pupils");
                        if(day==1)Check(Math.Abs(prior+before.delivered*(long)Career.Unit)<60,"236 same day "+prior+" vs "+before.delivered);
                        if(reload&&day==45){
                            var json=JsonUtility.ToJson(town.CaptureState());
                            t=(Tile[])town.Tiles.Clone();town.Dispose();
                            town=new CitySim(t,n,JsonUtility.FromJson<CityState>(json));
                        }
                        if(day!=30&&day!=90&&day!=360)continue;
                        var trial=town.State.schoolTrial;var study=trial.study;var r=study.live;
                        Check(r.Count==start.initial&&r.admitted+r.otherOffer+r.stillWaiting+r.leftQueue+r.missingQueue==13,"235 balance "+choice+" day "+day);
                        Check(r.cost30==upkeep,"235 current day bill");
                        Check(basis.Unexplained(town.State)==0,"238 cash "+choice+" "+basis.Unexplained(town.State));
                        if(day==360&&choice!="second")Check(study.year.Count==start.initial&&study.pupils==null&&study.month.Count==start.initial&&study.quarter.Count==start.initial,"235 history");
                        var row=$"{choice},{day},{trial.opened},{r.Count},{r.here},{r.elsewhere},{r.waiting},{r.aged},{r.gone},{r.moved},{r.switched},{r.newcomers},{r.admitted},{r.otherOffer},{r.stillWaiting},{r.lessons/(double)Career.Unit:F3},{r.travel},{r.donorLessons},{r.cityLessons},{study.price},{r.cost30},{town.Stats.Employed},{total},{town.Market.Burdened},{town.State.Money},{town.State.Debt},{basis.Unexplained(town.State)},{hired},{credit},{eligible},{pay}";
                        output+=row+"|";if(!reload)file.WriteLine(row);
                    }
                    if(!reload)Debug.Log($"Phase32 {choice} mean Step {steps*1000.0/System.Diagnostics.Stopwatch.Frequency/360:F3} ms");
                    if(choice=="second"){
                        int opening=town.State.schoolTrial.opened;
                        for(int i=0;i<opening;i++)town.Step();
                        Check(town.State.schoolTrial.study.year.Count==37,"235 second site year from opening");
                    }
                }finally{town.Dispose();}
                return output;
            }
            var clock=System.Diagnostics.Stopwatch.StartNew();
            foreach(string c in new[]{"wait","hire","transfer","fund","expand","second"}){
                var run=Branch(c);
                Check(run==Branch(c,true),"238 reload "+c);
            }
            Debug.Log($"Phase32 {clock.ElapsedMilliseconds} ms for 12 one-year trials plus construction follow-up including setup and reload, JSON baseline {save.Length}");
        }
    }
}
#endif
