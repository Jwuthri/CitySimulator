#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Haven {
    public static partial class StreetChecks23 {
        public static void Phase28(){
            Guard26();
            var old=Bay.Generated;
            var host=new GameObject("Inactive workforce study");
            host.SetActive(false);
            try{
                var mayor=host.AddComponent<Mayor>();
                LaborChecks.Pairs28(mayor,Folder);
                using var log=File.CreateText(Path.Combine(Folder,"comparison.csv"));
                log.WriteLine("layout,run,age,cost,road,area,firstOccupancy,cash,debt,occupiedMetres,vsWait,pop,employed,students,roadBill,land,operations,debtPaid,recurring,crew,hires,outages,missDays,growingDays,pile,emergency,residual,streak,firstPass");
                using var jobs=File.CreateText(Path.Combine(Folder,"staff.csv"));
                jobs.WriteLine("layout,age,lot,status,hired,open,local,retainedFrom210,joinedSince210,departedSince210,capacity,block,priorWorkersNow");
                foreach(bool homes in new[]{false,true})mayor.FoundBranch26(homes,Folder,log,jobs:jobs);
                Debug.Log("Phase28 completed in Edit Mode");
            }finally{Bay.Generated=old;UnityEngine.Object.DestroyImmediate(host);}
        }
    }

    internal sealed partial class Passengers {
        internal void ShiftTickets28(Ticket first,Ticket last){
            booked.Clear();booked.Add(first);booked.Add(last);tickets=booked.AsArray();
        }
    }
    public static partial class LaborChecks {
        internal static void Pairs28(Mayor mayor,string folder){
            Access();CommuteChecks.Run();
            const int n=256;
            var map=Street(n);
            Utilities(map,n,8);
            int home=Put(map,n,8,Kind.Homes,8),shop=Put(map,n,240,Kind.Shops);
            using var original=Town(map,n,Adults(home,8,i=>new Career{SearchDay=-1}));
            var save=JsonUtility.ToJson(original.CaptureState());
            CitySim Fork()=>new CitySim((Tile[])original.Tiles.Clone(),n,JsonUtility.FromJson<CityState>(save));
            using var wait=Fork();using var preview=Fork();using var hire=Fork();
            var alerts=new List<(int lot,BuildingIssue issue,int amount)>();
            preview.ReadProblems(alerts);
            Check(alerts.Exists(a=>a.lot==home&&a.issue==BuildingIssue.Jobs&&a.amount==8)&&
                alerts.Exists(a=>a.lot==shop&&a.issue==BuildingIssue.Staff),"199 opposing warnings");
            Check(CitySim.OpenLocalPosts(3,3)==0&&CitySim.OpenLocalPosts(3,2)==1,"200 reserved posts");
            mayor.PairCheck28(preview,home,shop);
            for(int i=0;i<90;i++){
                Same(wait,preview,"201 comparison only "+i);wait.Step();preview.Step();
                Check(wait.State.Money==preview.State.Money,"201 changed cash");
            }
            Same(wait,preview,"201 comparison only 90");
            using var output=File.CreateText(Path.Combine(folder,"decision.csv"));
            output.WriteLine("choice,day,resident,status,firstShift,attended,due,pay,hired,open,employed,occupiedMetres,spend,recurring,cash,residual");
            using var control=Fork();
            mayor.HireStudy28(control,shop,home,false,output);
            mayor.HireStudy28(hire,shop,home,true,output);
            var local=Street(64);Utilities(local,64,8);
            int h=Put(local,64,8,Kind.Homes,8),school=Put(local,64,11,Kind.School),store=Put(local,64,16,Kind.Shops);
            local[store].condition.suspended=Catalog.JobCapacity(local[store])-1;
            using var town=Town(local,64,Adults(h,8),new Operations{Lot=school,Kind=Kind.School,ManualHiring=true},
                new Operations{Lot=store,Kind=Kind.Shops,ManualHiring=true});
            var applicants=new List<Citizen>();
            town.Candidates(store,false,applicants);
            Check(applicants.Count==8&&town.LocalVacancies(store,town.Report(store))==1,"200 eight candidates, one post");
            Check(town.Recruit(school,1,-1),"203 teacher");
            int count=town.Stats.Employed;
            Check(town.Recruit(store,1,school)&&!town.Recruit(store,1,school)&&town.Stats.Employed==count&&
                town.Report(school).Crew.Hired==0&&town.Report(store).Crew.Hired==1,"203 transfer or stale source");
            mayor.Replacement28(town,store);
            local=Street(64);Utilities(local,64,8);Utilities(local,64,24);
            local[Road*64+16]=default;
            h=Put(local,64,8,Kind.Homes,8);store=Put(local,64,24,Kind.Shops);
            using var split=Town(local,64,Adults(h,8));
            Check(split.TryResident(h,0,out var c)&&split.JobAccess(store,c).minutes==0&&
                !split.Recruit(store,c.Id,-1),"202 disconnected roads");
            Debug.Log("Phase28 pair, reservation, control, transfer and follow-up checks passed");
        }
    }

    public sealed partial class Mayor {
        internal void PairCheck28(CitySim city,int home,int shop){
            sim=city;
            var a=new JobSearch{homes=true,anchor=home};
            var b=new JobSearch{anchor=shop};
            ReadJobs(a);ReadJobs(b);
            Verify26(a.people.Count==8&&b.people.Count==8&&a.posts.Contains(shop)&&b.markers.SetEquals(new[]{home}),"201 match both ends");
            foreach(var c in b.people){
                var trip=city.JobAccess(shop,c);
                Verify26(trip.minutes>trip.limit&&trip.limit>0,"202 distant worker "+trip);
            }
            var user=b.people[0];user.Career.SearchDay=0;
            Verify26(city.JobAccess(shop,user).limit>=city.JobAccess(shop,b.people[0]).limit,"202 search duration");
        }

        internal void Replacement28(CitySim city,int shop){
            sim=city;
            Verify26(city.TryCitizen(1,out var c),"205 known worker");
            var w=JobWatch.Start(city,shop,c,0);
            Verify26(city.Dismiss(shop,1)&&city.Recruit(shop,2,-1),"205 change staff");
            Verify26(city.Report(shop).Crew.Hired==1&&w.Status(city,true,out _)=="Replaced"&&
                w.Status(city,false,out _)=="Site replaced","205 turnover at constant headcount");
            c.Career.Strain=56;
            Verify26(ShiftEvidence(c,c.ShiftStart,out _,out _,out _)=="Absent · recovery"&&
                ShiftEvidence(c,c.ShiftStart-1,out _,out _,out _).StartsWith("Off duty"),"204 absence vs off duty");
            c.Career.Strain=0;c.ClinicAddress=0;c.Work=shop;
            c.Booking=1;c.Travel=TravelMode.Bus;c.Connection=2;c.Commute=35;
            using(var seats=new Passengers(city,null,null,null)){
                passengers=seats;
                var first=new Ticket{id=c.Id,seat=-1,failure=4,network=0};
                var last=new Ticket{id=c.Id,seat=-1,failure=3,network=1,from=2,leg=1};
                seats.ShiftTickets28(first,last);
                Verify26(ShiftEvidence(c,1439,out int line,out int stop,out _)=="Booking denied"&&line==1&&stop==2,"204 actual denied leg");
                first.failure=last.failure=0;first.seat=last.seat=1;
                seats.ShiftTickets28(first,last);
                Verify26(ShiftEvidence(c,1439,out _,out _,out _).StartsWith("Arrived"),"204 completed fallback");
                passengers=null;
            }
            RestoreStreet(new[]{new StreetReading{id=shop,use=Kind.Shops}});
            Verify26(streetReadings[0].job==null,"205 legacy street");
        }

        internal void HireStudy28(CitySim city,int lot,int home,bool hire,StreamWriter output){
            sim=city;
            var basis=CashBasis.At(wallet);
            Verify26(sim.TryResident(home,0,out var before),"206 missing applicant");
            JobWatch w=null;
            if(hire){
                Verify26(sim.Recruit(lot,before.Id,before.Work),"206 offer rejected");
                w=JobWatch.Start(city,lot,before,0);
            }
            for(int day=0;day<=90;day++){
                if(hire){
                    if(day==0||day==41){
                        var record=new StreetReading{id=lot,use=Kind.Shops,job=w};
                        RestoreStreet(new[]{JsonUtility.FromJson<StreetReading>(JsonUtility.ToJson(record))});
                        w=streetReadings[0].job;
                        Verify26(w!=null&&w.id==before.Id,"205 lost follow-up");
                    }
                    Verify26(w.due<=day,"205 included a future shift");
                }
                Verify26(basis.Unexplained(wallet)==0,"206 unexplained balance");
                if(day==0||day==1||day==30||day==90){
                    bool known=city.TryCitizen(before.Id,out var c);
                    var crew=city.Report(lot).Crew;
                    int metres=0;
                    foreach(int id in new[]{home,lot})if(tiles[id].people>0)metres+=Grid.Size*tiles[id].Width;
                    string status=hire?w.Status(city,true,out _):!known?"Missing":c.HasJob?"Employed":"Seeking";
                    string recurring=day<30?"":wallet.MonthlyAccounts[^1].opening.recurring.ToString();
                    output.WriteLine($"{(hire?"hire":"wait")},{day},{before.Id},{status},{w?.first},{w?.attended},{w?.due},{c.Salary},{crew.Hired},{crew.Vacancies},{city.Stats.Employed},{metres},{wallet.editSpend-basis.edits},{recurring},{wallet.Money},{basis.Unexplained(wallet)}");
                }
                if(hire&&day<90){
                    w.CloseDay(city,true,null);
                    int due=w.due;w.CloseDay(city,true,null);
                    Verify26(w.due==due,"205 counted a shift twice");
                }
                if(day<90)city.Step();
            }
            Verify26(!hire||!string.IsNullOrEmpty(w.first)&&!string.IsNullOrEmpty(w.month)&&!string.IsNullOrEmpty(w.quarter),"205 missing checkpoints");
        }
        readonly Dictionary<int,HashSet<int>> workers210=new();
        void MeasureJobs28(StreamWriter file,string layout,int day){
            if(day!=210&&day!=240&&day!=270&&day!=330&&day!=720)return;
            if(day==210)workers210.Clear();
            foreach(var row in wallet.rows)for(int k=0;k<row.lots.Length;k++){
                int lot=row.lots[k];
                var reading=FrontageReading.At(tiles,row,k);
                Record(lot,reading.state.ToString(),reading.jobs);
            }
            for(int i=0;i<sim.BuildingCount;i++){
                int lot=sim.BuildingId(i);
                if(Catalog.StaffLimited(tiles[lot]))Record(lot,tiles[lot].kind.ToString(),tiles[lot].jobs);
            }
            void Record(int lot,string status,int jobs){
                var ids=new HashSet<int>();
                foreach(var c in sim.ScheduledRoster)if(c.Work==lot)ids.Add(c.Id);
                if(day==210)workers210[lot]=ids;
                if(!workers210.TryGetValue(lot,out var old))old=new();
                int retained=0;
                foreach(int id in ids)if(old.Contains(id))retained++;
                var r=sim.Report(lot);
                int open=sim.VacancyBlock(lot)==null?sim.LocalVacancies(lot,r):0;
                int capacity=Catalog.Response(tiles[lot].kind)?Catalog.ReadyCapacity(tiles[lot]):tiles[lot].kind==Kind.School?tiles[lot].jobs*Catalog.PupilsPerTeacher:0;
                string destinations="";
                foreach(int id in old){
                    string place=!sim.TryCitizen(id,out var c)?"missing":c.Work>=0?c.Work.ToString():c.RegionalJob!=0?"regional":c.SeekingWork?"seeking":"inactive";
                    destinations+=$"{id}→{place} ";
                }
                string block=sim.VacancyBlock(lot);
                if(layout=="mixed"&&day==240&&(lot==126699||lot==127217))
                    Verify26(open==0&&old.Count==1&&ids.Count==0,"206 lost jobs are not hireable");
                file.WriteLine($"{layout},{day},{lot},{status},{jobs},{r.Crew.Vacancies},{open},{retained},{ids.Count-retained},{old.Count-retained},{capacity},{block},{destinations.Trim()}");
            }
        }
    }
}
#endif
