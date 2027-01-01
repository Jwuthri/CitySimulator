#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Unity.Jobs.LowLevel.Unsafe;
using Unity.Collections;
using UnityEngine;

namespace Haven
{
    // Small towns on one straight street, where the right answer is known.
    public static partial class LaborChecks
    {
        const int Road=8;
        static void Check(bool ok,string detail){
            if(!ok)throw new InvalidOperationException("Labor check failed. "+detail);
        }

        public static void Run(){
            Check(LaborRules.Priority(72,1)<LaborRules.Priority(72,2)&&
                LaborRules.Priority(71,3)<LaborRules.Priority(72,1),"access tie break overrode a better match");
            var career=new Career{Field=Kind.Shops,Practice=240,SchoolCredit=10,Level=2};
            career.Assign(Kind.Industry,34,1);
            Check(career.Practice==15&&career.SchoolCredit==0&&career.Level==2,"career change lost experience or pay level");
            career.Assign(Kind.Industry,34,1);
            Check(career.Practice==15,"same trade gained duplicate training");
            using(var ads=new NativeArray<int>(new[]{1,2,0,4},Allocator.Temp))
            using(var times=new NativeArray<ushort>(new ushort[]{0,44,5,18},Allocator.Temp)){
                Check(EmploymentJob.NearbyZone(0,ads,times)==3,"nearby lead ignored access or vacancies");
                var vacancies=ads;
                vacancies[3]=0;
                Check(EmploymentJob.NearbyZone(0,ads,times)==1,"filled offer was still advertised");
                vacancies[1]=0;
                Check(EmploymentJob.NearbyZone(0,ads,times)==-1,"browsed disconnected firms");
            }
            Conservation();
            Choices();
            Access();
            Debug.Log("Labor checks passed. Every adult and post counted, pay adds up, skills, raises and short trips attract workers, "+
                "far and disconnected jobs stay open, and reloads and repeated runs agree.");
        }

        static Tile[] Street(int n,int from=2,int to=int.MaxValue){
            var map=new Tile[n*n];
            for(int x=from;x<Math.Min(to,n-2);x++)map[Road*n+x].kind=Kind.Road;
            return map;
        }
        // Lots sit on the north side of the street, utility plants on the south side.
        static int Put(Tile[] map,int n,int x,Kind kind,int people=0,int level=4){
            int lot=(Road-1)*n+x;
            map[lot]=new Tile{kind=kind,people=people,level=(byte)level};
            return lot;
        }
        static void Utilities(Tile[] map,int n,int x){
            map[(Road+1)*n+x].kind=Kind.Power;
            map[(Road+1)*n+x+1].kind=Kind.Water;
        }
        static CitizenRecord[] Adults(int home,int count,Func<int,Career> career=null){
            var people=new CitizenRecord[count];
            for(int i=0;i<count;i++)people[i]=new CitizenRecord{Id=i+1,Home=home,Work=-1,BirthDay=-30*360,
                Health=95,Leisure=90,Career=career?.Invoke(i)??default};
            return people;
        }
        // The utility plants do not hire, so that the named employers are the only choice.
        static CitySim Town(Tile[] map,int n,CitizenRecord[] people,params Operations[] firms){
            var reports=new List<Operations>(firms);
            for(int lot=0;lot<map.Length;lot++)
                if(map[lot].kind==Kind.Power||map[lot].kind==Kind.Water)reports.Add(new Operations{Lot=lot,Kind=map[lot].kind,ManualHiring=true});
            return new CitySim(map,n,new CityState{Citizens=people,Businesses=reports.ToArray()});
        }
        static List<Citizen> Roster(CitySim city){
            var people=new List<Citizen>();
            for(int i=0;city.TryScheduled(i,out var c,out _);i++)people.Add(c);
            return people;
        }
        static int Hired(CitySim city,int lot)=>Catalog.FilledJobs(city.Tiles[lot]);

        // Count people, posts and pay again from the roster.
        static void Audit(CitySim city,string when){
            var s=city.Stats;var labor=s.Labor;
            var crews=new Dictionary<int,int>();var payroll=new Dictionary<int,long>();
            int adults=0,working=0,jobless=0;long wages=0;
            foreach(var c in Roster(city)){
                if(c.Age>=18&&c.Age<65)adults++;
                if(c.SeekingWork)jobless++;
                if(!c.HasJob)continue;
                working++;wages+=c.Salary;
                if(c.Work<0)continue;
                Check(city.Tiles[c.Work].group==city.Tiles[c.Home].group,"Worker from another street network "+when);
                crews.TryGetValue(c.Work,out int crew);crews[c.Work]=crew+1;
                payroll.TryGetValue(c.Work,out long pay);payroll[c.Work]=pay+c.Salary;
            }
            Check(labor.Adults==adults&&adults==s.Adults&&labor.Employed==working&&working==s.Employed,"Adults and workers "+when);
            Check(labor.Employed+labor.Seekers+labor.Resting==labor.Adults&&labor.Seekers+labor.Resting==jobless&&jobless==s.seekingToday,
                "Every adult counted once "+when);
            Check(labor.Grades.x+labor.Grades.y+labor.Grades.z==adults,"Skills cover every adult "+when);
            Check(labor.Wages==wages,"Wages earned "+when);
            long paid=0;int posts=0;
            for(int lot=0;lot<city.Tiles.Length;lot++){
                var t=city.Tiles[lot];
                if(t.lotParent!=0||!Catalog.Business(t.kind)&&!Catalog.Mixed(t)&&!Catalog.Civic(t))continue;
                crews.TryGetValue(lot,out int crew);
                Check(Catalog.FilledJobs(t)==crew&&crew<=Catalog.JobCapacity(t),"Crew matches its posts "+when);
                posts+=crew;
                payroll.TryGetValue(lot,out long pay);
                if(crew>0)Check(city.Report(lot).Payroll==pay,"Payroll "+when);
                paid+=pay;
            }
            Check(posts==working&&paid==wages,"Payroll equals wages "+when);
            Labor groups=default,zones=default;
            for(int g=0;g<city.GroupCount;g++)groups.Add(city.GroupLabor(g));
            for(int z=0;z<city.ZoneCount;z++)zones.Add(city.ZoneLabor(z));
            Check(groups.Adults<=adults&&zones.Adults==adults&&zones.Employed==working&&zones.Wages==wages&&
                zones.Seekers==labor.Seekers&&zones.Open==labor.Open&&zones.Posts==labor.Posts,"Groups and zones add up "+when);
            // Newcomers join a group when their first accounts close.
            if(city.State.Day>1)Check(groups.Adults>adults/2&&groups.Employed<=working&&groups.Wages<=wages,"Household groups cover the city "+when);
        }
        // A reloaded day forecasts its traffic from tonight's jobs, not last
        // night's, so trip times may be a minute off until the next day.
        static void Same(CitySim a,CitySim b,string when,bool opening=false){
            var left=Roster(a);var right=Roster(b);
            Check(left.Count==right.Count,"Population differs "+when);
            for(int i=0;i<left.Count;i++)
                Check(left[i].Id==right[i].Id&&left[i].Work==right[i].Work&&left[i].School==right[i].School&&left[i].Shift==right[i].Shift&&
                    left[i].ClinicalRoom==right[i].ClinicalRoom&&(opening||left[i].Commute==right[i].Commute)&&left[i].Salary==right[i].Salary&&
                    left[i].Career.Equals(right[i].Career),"Resident differs "+when+"\n"+Describe(left[i])+" traffic "+a.Tiles[left[i].Home].traffic+"\n"+Describe(right[i])+" traffic "+b.Tiles[right[i].Home].traffic);
            var x=a.Stats.Labor;var y=b.Stats.Labor;
            Check(x.Equals(y),"Totals differ "+when+"\n"+JsonUtility.ToJson(a.Stats.Labor)+"\n"+JsonUtility.ToJson(b.Stats.Labor));
        }
        static string Describe(in Citizen c)=>$"{c.Id} home {c.Home} work {c.Work} school {c.School} shift {c.Shift} room {c.ClinicalRoom} "+
            $"commute {c.Commute} {c.Travel} pay {c.Salary} clinic {c.ClinicAddress} "+JsonUtility.ToJson(c.Career);
        static CityState Saved(CitySim city)=>JsonUtility.FromJson<CityState>(JsonUtility.ToJson(city.CaptureState()));

        static void Conservation(){
            const int n=64;
            CitySim Grown(){
                var map=Street(n);
                for(int x=6;x<58;x+=4)Put(map,n,x,Kind.Homes,36);
                for(int x=8;x<58;x+=8)Put(map,n,x,x%16==0?Kind.Offices:Kind.Shops);
                Put(map,n,12,Kind.Industry);Put(map,n,28,Kind.School);Put(map,n,36,Kind.Clinic);
                for(int x=4;x<58;x+=9)Utilities(map,n,x);
                return new CitySim(map,n,new CityState());
            }
            using var city=Grown();using var twin=Grown();
            Check(city.Stats.Labor.Employed>0,"Nobody was hired");
            Audit(city,"at opening");Same(city,twin,"at opening");
            city.Refresh();Audit(city,"after a refresh");
            Same(city,twin,"after a refresh");
            CitySim replay=null;
            try{
                for(int day=1;day<=34;day++){
                    city.Step();
                    // The second run has no worker threads. The result must not depend on them.
                    int threads=JobsUtility.JobWorkerCount;
                    JobsUtility.JobWorkerCount=0;
                    try{twin.Step();}finally{JobsUtility.JobWorkerCount=threads;}
                    if(replay!=null){replay.QueueDay();replay.FinishDay();}
                    Audit(city,"on day "+day);
                    Same(city,twin,"between two runs on day "+day);
                    if(replay!=null)Same(city,replay,"after reload on day "+day);
                    if(day%9==4){
                        replay?.Dispose();
                        replay=new CitySim((Tile[])city.Tiles.Clone(),n,Saved(city));
                        Same(city,replay,"right after reload on day "+day,true);
                    }
                }
                // Cut a shop to a third of its posts. Its crew must fit the next day.
                int shop=(Road-1)*n+24;
                city.Tiles[shop].level=1;city.Refresh();Audit(city,"after a shop shrank");
                city.Tiles[shop]=default;city.Refresh();Audit(city,"after a shop was demolished");
            }finally{replay?.Dispose();}
        }

        static void Choices(){
            const int n=64;
            // Zones and single offers must agree on what a job pays.
            foreach(Kind field in new[]{Kind.Shops,Kind.Offices,Kind.Industry,Kind.Clinic})
                foreach(Kind trade in new[]{Kind.Shops,Kind.Offices,Kind.Industry,Kind.Clinic})
                    foreach(int practice in new[]{0,60,200}){
                        var c=new Citizen{Career=new Career{Field=field,Practice=practice}};
                        Check(LaborRules.Bonus(field,c.Grade,trade,10)==JobChoice.Pay(c,trade,10)+(field==trade?c.Grade*5:0),"Two pay rules");
                    }
            // A shop on either side of a home, each with room for everybody.
            CitySim Pair(int near,int far,int raiseNear=0,int raiseFar=0){
                var map=Street(n);
                Utilities(map,n,24);
                int home=Put(map,n,24,Kind.Homes,8);
                int a=Put(map,n,near,Kind.Shops),b=Put(map,n,far,Kind.Shops);
                return Town(map,n,Adults(home,8),Firm(a,raiseNear),Firm(b,raiseFar));
            }
            Operations Firm(int lot,int raise)=>new Operations{Lot=lot,Kind=Kind.Shops,WagePremium=raise,Capital=90000};
            int A(int x)=>(Road-1)*n+x;
            using(var level=Pair(20,56)){
                Check(level.Stats.Labor.Employed==8&&Hired(level,A(20))==8,"The short trip wins at equal pay "+Hired(level,A(20)));
            }
            using(var raised=Pair(20,56,0,30)){
                Check(raised.Stats.Labor.Employed==8&&Hired(raised,A(56))==8,"A good raise outweighs a longer trip "+Hired(raised,A(56)));
            }
            // People go where their training counts, and never into a full crew.
            var map=Street(n);
            Utilities(map,n,24);
            int home=Put(map,n,24,Kind.Homes,16);
            int shop=Put(map,n,20,Kind.Shops),office=Put(map,n,22,Kind.Offices);
            Kind Field(int i)=>i%2==0?Kind.Shops:Kind.Offices;
            using(var skills=Town(map,n,Adults(home,16,i=>new Career{Field=Field(i),Practice=200}))){
                Check(Catalog.JobCapacity(map[shop])>=8&&Catalog.JobCapacity(map[office])>=8,"Room for both trades");
                foreach(var c in Roster(skills))Check(c.Work==(Field(c.Id-1)==Kind.Shops?shop:office),"Trained resident "+c.Id+" left their trade");
                var labor=skills.Stats.Labor;
                Check(labor.Grades.z==16&&labor.Trades.x==8&&labor.Trades.z==8,"Skill mix");
            }
            map=Street(n);
            Utilities(map,n,24);
            home=Put(map,n,24,Kind.Homes,36);shop=Put(map,n,22,Kind.Shops,0,1);
            using(var scarce=Town(map,n,Adults(home,36))){
                int posts=Catalog.JobCapacity(map[shop]);
                Check(posts<36&&Hired(scarce,shop)==posts&&scarce.Stats.Labor.Seekers==36-posts&&
                    scarce.Stats.Labor.OutOfReach==0,"Scarce posts");
                Audit(scarce,"with scarce posts");
            }
        }

        static void Access(){
            // The only employer is about 230 blocks down the street.
            const int n=256;
            var map=Street(n);
            Utilities(map,n,8);
            int home=Put(map,n,8,Kind.Homes,8),shop=Put(map,n,240,Kind.Shops);
            CityState state;
            Career LaidOff(int i)=>new Career{SearchDay=-1}; // They started looking yesterday.
            using(var city=Town(map,n,Adults(home,8,LaidOff))){
                var labor=city.Stats.Labor;
                Check(city.Tiles[home].group==city.Tiles[shop].group&&city.ZoneMinutes(city.ZoneFor(home),city.ZoneFor(shop))>80,"One long street");
                Check(labor.Employed==0&&labor.Seekers==8&&labor.OutOfReach==8&&Hired(city,shop)==0&&
                    labor.Open>=Catalog.JobCapacity(city.Tiles[shop]),"Poor access leaves seekers and vacancies "+
                    labor.Employed+" "+labor.Seekers+" "+labor.OutOfReach+" "+labor.Open);
                city.Step();Audit(city,"with poor access");
                labor=city.Stats.Labor;
                Check(labor.Seekers==8&&labor.OutOfReach==8,"Still out of reach the next day "+JsonUtility.ToJson(labor));
                state=Saved(city);
                using var replay=new CitySim((Tile[])city.Tiles.Clone(),n,state);
                Same(city,replay,"with poor access",true);
            }
            // A first job is worth almost two hours at once. Someone laid off holds
            // out for a while, then takes it, also after a reload.
            map=Street(n);
            Utilities(map,n,8);
            home=Put(map,n,8,Kind.Homes,8);shop=Put(map,n,200,Kind.Shops);
            using(var city=Town(map,n,Adults(home,8)))
                Check(city.Stats.Labor.Employed==8,"A long trip beats having no job");
            using(var city=Town(map,n,Adults(home,8,LaidOff))){
                for(int day=0;day<5;day++)city.Step();
                Check(city.Stats.Labor.Seekers==8&&city.Stats.Labor.OutOfReach==8,"They hold out for a week, newcomers do not "+JsonUtility.ToJson(city.Stats.Labor));
                using var replay=new CitySim((Tile[])city.Tiles.Clone(),n,Saved(city));
                string Jobs(CitySim sim)=>string.Join(" ",Roster(sim).FindAll(c=>c.Id<=8).ConvertAll(c=>c.Work));
                int waited=0;
                for(;waited<50&&Roster(city).Exists(c=>c.Id<=8&&c.Work<0);waited++){
                    city.Step();replay.Step();
                    Check(Jobs(city)==Jobs(replay),"A reload changed who settles for less, day "+waited);
                }
                Debug.Log("Laid-off residents settled after "+(waited+5)+" more days");
                Audit(city,"after settling for less");
                Check(waited>0&&waited<50&&Roster(city).Exists(c=>c.Id<=8),"They settle for a long trip "+waited);
            }
            // More than two hours away is too far, for a first job and after
            // two months without one.
            const int wide=512;
            map=Street(wide);
            Utilities(map,wide,8);
            home=Put(map,wide,8,Kind.Homes,8);shop=Put(map,wide,360,Kind.Shops);
            foreach(int since in new[]{0,-60})
                using(var city=Town(map,wide,Adults(home,8,i=>new Career{SearchDay=since}))){
                    int minutes=city.ZoneMinutes(city.ZoneFor(home),city.ZoneFor(shop));
                    Check(minutes>120,"A street longer than two hours "+minutes);
                    for(int day=0;day<2;day++){
                        var labor=city.Stats.Labor;
                        Check(Hired(city,shop)==0&&labor.Seekers>=8&&labor.OutOfReach==labor.Seekers&&labor.Open>0,"Nobody travels more than two hours for base pay "+since+" "+JsonUtility.ToJson(labor));
                        city.Step();
                    }
                }
            // The same shop, a short ride away.
            map=Street(n);
            Utilities(map,n,8);
            home=Put(map,n,8,Kind.Homes,8);Put(map,n,40,Kind.Shops);
            using(var city=Town(map,n,Adults(home,8)))
                Check(city.Stats.Labor.Employed==8,"Better access fills the posts");
            // A missing stretch of street splits the town in two.
            map=Street(n);
            Utilities(map,n,8);Utilities(map,n,24);
            home=Put(map,n,8,Kind.Homes,8);shop=Put(map,n,24,Kind.Shops);
            map[Road*n+16]=default;
            using(var city=Town(map,n,Adults(home,8))){
                var labor=city.Stats.Labor;
                Check(city.Tiles[home].group!=city.Tiles[shop].group&&labor.Employed==0&&labor.Seekers==8&&Hired(city,shop)==0&&
                    labor.OutOfReach==0,"Disconnected districts traded workers");
            }
        }
    }
}
#endif
