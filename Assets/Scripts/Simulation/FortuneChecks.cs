#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Haven
{
    // Measures what the housing and pay rules do to families over two years.
    // Only what the rules really do is enforced. The log shows the rest.
    public static class FortuneChecks
    {
        const int n=96,days=720;
        static int Lot(int x,int y)=>x+n*y;
        static bool West(int lot)=>lot%n<47;
        static void Check(bool ok,string what){if(!ok)throw new Exception("Fortune check failed: "+what);}
        static CityState Copy(CitySim sim)=>JsonUtility.FromJson<CityState>(JsonUtility.ToJson(sim.CaptureState()));
        static List<Household> Homes(CitySim sim)=>Enumerable.Range(0,sim.Homes.Households).Select(i=>sim.Homes.At(i)).ToList();
        static double Mean(IEnumerable<int> values)=>values.DefaultIfEmpty().Average();

        internal static void Instruction(){
            var r=new Operations{Kind=Kind.School,Enrollment=24,TurnedAway=13,
                Crew=new Workforce{Hired=1,Output=88},Today=new OperatingTotals{Attendance=24}};
            var tile=new Tile{kind=Kind.School,level=1};
            var d=new SchoolDay(tile,r);
            Check(d.Delivered==21&&d.Short==3&&d.waiting==13,"231 lesson deficit");
            tile.connected=tile.water=tile.power=true;
            var outSick=r;outSick.Crew.Output=0;outSick.Crew.Absent=1;
            var absent=new SchoolDay(tile,outSick);
            Check(absent.staffed==d.staffed&&absent.Delivered==0&&absent.Advice(tile,outSick.Crew).Contains("Absent"),"232 measured teacher loss");
            var c=new Citizen{Age=17,School=1,Work=-1};
            for(int i=0;i<8;i++)c.Career.Complete(c,SchoolDay.Share(r));
            Check(c.Career.SchoolDays==8&&c.Career.InstructionUnits==7*Career.Unit,"236 fractional lessons");
            r.Today.Attendance=18;d=new SchoolDay(tile,r);
            Check(d.Delivered==18&&d.Care==6&&d.Short==0,"232 medical absence");
            c.Career.Complete(c,SchoolDay.Share(r));c.ClinicAddress=4;c.Career.Complete(c,SchoolDay.Share(r));
            Check(c.Career.SchoolDays==9&&c.Career.FullLessons==8,"236 absent");
            r.Today.Attendance=0;
            Check(new SchoolDay(tile,r).Rate=="—"&&SchoolDay.Share(r)==0,"231 no pupils");
            var legacy=JsonUtility.FromJson<Career>("{\"SchoolDays\":300}");
            Check(legacy.EntryCredit==10&&legacy.RatedDays==0,"236 legacy");
            c.Career=new Career{SchoolDays=30,RatedDays=30,LostLessonUnits=1};
            c.Career.Assign(Kind.Shops,18,1);
            Check(c.Career.SchoolCredit==0,"236 no premature credit");
            c.Work=1;c.Age=18;c.Career.Level=1;c.Career.Practice=352;
            Check(!c.Promotable,"237 below merit");
            c.Career.SchoolDays=33;
            Check(c.Promotable,"237 reached merit");
            c.Career.PlayerContract=true;
            Check(!c.Promotable,"237 manual contract");
        }
        public static void Verify(){
            Instruction();
            Rents(28);Rents(18);
            Upgrade();
            Newcomers();
            Mobility();
            Debug.Log("Fortune checks passed");
        }

        static IEnumerable<int> Plots(){
            for(int y=9;y<=27;y+=2)for(int x=40;x<=54;x+=2)if(x!=46&&x!=48)yield return Lot(x,y);
        }
        // Firms with deep pockets keep the job market steady.
        static Operations Open(Tile[] map,int lot){
            map[lot]=new Tile{kind=lot%4==0?Kind.Shops:Kind.Offices,level=5,design=lot%n/2%2,mapped=true};
            return new Operations{Lot=lot,Kind=map[lot].kind,Capital=500000000};
        }
        // Two neighborhoods of flats on either side of a business street.
        internal static CitySim Town(int firms,out List<int> homes){
            var map=new Tile[n*n];var people=new List<CitizenRecord>();homes=new List<int>();
            for(int x=2;x<94;x++)for(int y=8;y<=28;y+=4)map[Lot(x,y)].kind=Kind.Road;
            for(int y=8;y<=28;y++)map[Lot(47,y)].kind=Kind.Road;
            for(int x=4;x<92;x+=2)map[Lot(x,29)]=new Tile{kind=x%4==0?Kind.Power:Kind.Water,mapped=true};
            foreach(int y in new[]{11,15,19,23,27})for(int x=5;x<90;x+=2)if(x<34||x>61)
                map[Lot(x,y)]=new Tile{kind=x%20==5&&y%8==3?Kind.School:x%20==15&&y%8==3?Kind.Clinic:Kind.Park,level=3,mapped=true};
            var business=Plots().Take(firms).Select(l=>Open(map,l)).ToArray();
            foreach(int y in new[]{9,13,17,21,25})for(int x=4;x<92;x+=2){
                if(x>=34&&x<=60)continue;
                var t=new Tile{kind=Kind.Homes,design=2,level=2,mapped=true};
                t.people=homes.Count%20==19?0:Catalog.Capacity(t)*9/10;
                map[Lot(x,y)]=t;homes.Add(Lot(x,y));
                for(int i=0;i<t.people;i++)people.Add(new CitizenRecord{Id=people.Count+1,Home=Lot(x,y),Work=-1,Health=92,Leisure=85,
                    BirthDay=-(people.Count%5<2?7+people.Count%11:24+people.Count*7%30)*360});
            }
            return new CitySim(map,n,new CityState{Day=3,Citizens=people.ToArray(),Money=900000000,Businesses=business});
        }

        // Each resident belongs to one account, and every account to its members.
        static Dictionary<string,(Household home,List<Citizen> people)> Families(CitySim sim){
            var members=new Dictionary<int,List<Citizen>>();
            for(int i=0;sim.TryScheduled(i,out var c,out _);i++){
                int at=sim.Homes.Locate(c.Id);
                Check(at>=0,"resident without a household");
                if(!members.TryGetValue(at,out var list))members[at]=list=new List<Citizen>();
                list.Add(c);
            }
            Check(members.Count==sim.Homes.Households&&members.All(m=>sim.Homes.At(m.Key).Members==m.Value.Count),"household members differ from residents");
            return members.ToDictionary(m=>string.Join(",",m.Value.Select(c=>c.Id).OrderBy(i=>i)),m=>(sim.Homes.At(m.Key),m.Value));
        }
        static HashSet<int> Residents(CitySim sim)=>Families(sim).Values.SelectMany(f=>f.people).Select(c=>c.Id).ToHashSet();
        // Someone who dies leaves the place to one newcomer. Nobody else comes or goes.
        static void Audit(CitySim was,CitySim now){
            var start=Residents(was);var end=Residents(now);
            int gone=start.Except(end).Count(),deaths=now.State.Milestones.Deaths-was.State.Milestones.Deaths;
            Check(start.Count==end.Count&&end.Count==now.Stats.Population,"population changed");
            Check(gone<=deaths,$"{gone} residents left but {deaths} died");
        }
        static string Digest(CitySim sim)=>sim.State.Money+"/"+string.Join(",",Homes(sim).Select(h=>$"{h.Id}:{h.Home}:{h.Income}:{h.Rent}:{h.Savings}:{h.Arrears}"));

        // Both copies start with rents in the west at half the market. In one
        // they catch up; in the other the city's own rent limit holds them.
        static void Rents(int firms){
            using var draft=Town(firms,out var homes);
            for(int d=0;d<60;d++)draft.Step();
            var share=new double[2,3];var rents=new double[2,2];var low=new int[2,3];string town="";var strained=new int[2];var relieved=new int[2];
            for(int run=0;run<2;run++){
                var save=Copy(draft);
                for(int i=0;i<save.Properties.Length;i++)if(West(save.Properties[i].Home)){
                    ref var p=ref save.Properties[i];p.Anchor/=2;p.Prior=p.Price=p.Anchor;p.Rent/=2;p.OpeningRent=0;
                }
                for(int i=0;i<save.Accounts.Length;i++)if(West(save.Accounts[i].Home)&&save.Accounts[i].Tenure==0){
                    ref var a=ref save.Accounts[i];a.Terms=(a.Terms>>8)/2<<8|a.Terms&255;
                }
                save.HousingRules.rentCap=run;
                using var sim=new CitySim((Tile[])draft.Tiles.Clone(),n,save);
                town=$"Affordability {draft.Stats.Jobs} jobs";string name=$"{town}, rents {(run==0?"rise":"held")}";
                var tenants=Homes(sim).Where(h=>West(h.Home)&&!h.Owner&&!h.Homeless).OrderBy(h=>h.NetIncome).ThenBy(h=>h.Id).ToList();
                int third=tenants.Count/3;
                var inside=Homes(sim).Where(h=>West(h.Home)).Select(h=>h.Id).ToHashSet();
                var arrived=new List<int>();var left=new List<int>();
                var behind=new HashSet<int>();var homeless=new HashSet<int>();
                // Tenants in the west whose rent passed 30% of income or who missed a bill, and where they stood then.
                var watch=tenants.Select(h=>h.Id).ToHashSet();
                var pressed=new Dictionary<int,(int home,int rent,int size)>();var eased=new Dictionary<int,int>();
                double Asking(bool west)=>homes.Where(l=>West(l)==west).Average(l=>sim.Homes.QuoteAt(-1L-l).Rent);
                rents[run,0]=Asking(true);
                for(int d=0;d<days;d++){
                    sim.Step();
                    foreach(var h in Homes(sim)){
                        if(h.Arrears>0)behind.Add(h.Id);
                        if(h.Homeless)homeless.Add(h.Id);
                        if(!h.Owner&&!h.Homeless&&watch.Contains(h.Id)){
                            if(pressed.TryGetValue(h.Id,out var then)){
                                if(h.Home!=then.home&&h.Rent<=then.rent*9/10&&!homeless.Contains(h.Id))eased[h.Id]=h.Members;
                            }
                            // Follow the rent they pay now while they stay put.
                            if(West(h.Home)&&(h.Burden>30||h.Arrears>0||h.Missed>0)||pressed.TryGetValue(h.Id,out then)&&then.home==h.Home)
                                pressed[h.Id]=(h.Home,h.Rent,h.Members);
                        }
                        if(West(h.Home)?inside.Add(h.Id):inside.Remove(h.Id))(West(h.Home)?arrived:left).Add(h.NetIncome);
                    }
                }
                rents[run,1]=Asking(true);strained[run]=pressed.Count;relieved[run]=eased.Count;
                Debug.Log($"{name}: {pressed.Count} tenants came under strain, {eased.Count} of them left for a rent at least a tenth lower, {eased.Values.Count(m=>m==1)} living alone");
                Audit(draft,sim);
                var end=Homes(sim).ToDictionary(h=>h.Id);
                Debug.Log($"{name}: west asking {rents[run,0]:F0} to {rents[run,1]:F0}, east {Asking(false):F0}; {arrived.Count} moved in on {Mean(arrived):F0} net, {left.Count} moved out on {Mean(left):F0}; {sim.State.HousingEvictions} evictions");
                for(int t=0;t<3;t++){
                    var group=tenants.Skip(t*third).Take(third).Where(h=>end.ContainsKey(h.Id)).Select(h=>(was:h,now:end[h.Id])).ToList();
                    var stayed=group.Where(g=>g.was.Home==g.now.Home&&!g.now.Owner&&!g.now.Homeless).ToList();
                    var moved=group.Where(g=>g.was.Home!=g.now.Home&&!g.now.Homeless).ToList();
                    // Cheaper than the old address would be today.
                    int cheaper=moved.Count(g=>!g.now.Owner&&g.now.Housing<sim.Homes.QuoteAt(-1L-g.was.Home).Rent);
                    int late=group.Count(g=>behind.Contains(g.was.Id)),lost=group.Count(g=>homeless.Contains(g.was.Id));
                    double was=Mean(stayed.Select(g=>g.was.Burden)),now=Mean(stayed.Select(g=>g.now.Burden));
                    share[run,t]=now-was;
                    if(t==0){low[run,0]=late;low[run,1]=lost;low[run,2]=cheaper;}
                    Debug.Log($"{name}: {(t==0?"low":t==1?"middle":"high")} third, {group.Count} households on {Mean(group.Select(g=>g.was.NetIncome)):F0}: share of income {was:F1}% to {now:F1}% for {stayed.Count} who stayed, "+
                        $"{late} fell behind, {lost} lost their home, {moved.Count} moved, {cheaper} to a cheaper rent, {group.Count(g=>g.now.Owner)} bought");
                }
            }
            Debug.Log($"{town}: among the low third the rent rise added {low[0,0]-low[1,0]} behind on bills, {low[0,1]-low[1,1]} without a home, {low[0,2]-low[1,2]} moves to a cheaper rent");
            Check(rents[0,1]>rents[0,0]*1.3,"rents below the market did not catch up");
            Check(strained[0]>strained[1],"rising rents did not put more tenants under strain");
            Check(relieved[0]>0,"no strained tenant found a cheaper home");
            // What the rise itself added, next to the same town with rents held.
            double poorer=share[0,0]-share[1,0],richer=share[0,2]-share[1,2];
            Debug.Log($"{town}: the rent rise took {poorer:F2} more points of income from the low third, {richer:F2} from the high third");
            Check(poorer>3&&poorer>richer*2,"rising rents did not weigh most on low incomes");
        }

        // Two equal neighborhoods without parks, schools or clinics. The west gets them.
        static void Upgrade(){
            using var plain=Town(28,out var homes);
            var map=(Tile[])plain.Tiles.Clone();
            for(int i=0;i<map.Length;i++)if(map[i].kind==Kind.Park||map[i].kind==Kind.School||map[i].kind==Kind.Clinic)map[i]=new Tile{};
            using var draft=new CitySim(map,n,Copy(plain));
            for(int d=0;d<60;d++)draft.Step();
            var better=(Tile[])draft.Tiles.Clone();
            for(int i=0;i<better.Length;i++)if(West(i)&&better[i].kind==0&&plain.Tiles[i].kind!=0)better[i]=plain.Tiles[i];
            using var sim=new CitySim(better,n,Copy(draft));
            double Asking(bool west)=>homes.Where(l=>West(l)==west).Average(l=>sim.Homes.QuoteAt(-1L-l).Rent);
            var first=new[]{Asking(false),Asking(true)};
            var home=Homes(sim).ToDictionary(h=>h.Id,h=>h.Home);
            var poor=new HashSet<int>(Homes(sim).Where(h=>!h.Owner&&!h.Homeless).OrderBy(h=>h.NetIncome).ThenBy(h=>h.Id).Take(home.Count/3).Select(h=>h.Id));
            var start=home.Where(h=>poor.Contains(h.Key)).ToDictionary(h=>h.Key,h=>h.Value);
            var net=new[]{new List<int>(),new List<int>()};var gone=new[]{new HashSet<int>(),new HashSet<int>()};
            int leases=0,raised=0;double most=0;
            for(int d=0;d<days;d++){
                sim.Step();
                foreach(var h in Homes(sim)){
                    bool moved=!home.TryGetValue(h.Id,out int was)||was!=h.Home;
                    if(moved&&(was==0||West(was)!=West(h.Home)))net[West(h.Home)?1:0].Add(h.NetIncome);
                    if(moved&&h.Tenure==0&&h.MonthsLeft==12&&sim.State.Day%30!=0){
                        int asking=Flat.Worth(sim.Homes.QuoteAt(-1L-h.Home).Rent*(1+h.ExtraUnits),Flat.Quality(Flat.Key(-1L-h.Home,h.Unit-1),h.Renewed,sim.State.Day));
                        leases++;most=Math.Max(most,h.Rent/(double)asking);
                        if(h.Rent>asking){raised++;Check(h.Rent*100L<=h.NetIncome*45L,"an offer above what the tenant can pay");}
                    }
                    home[h.Id]=h.Home;
                    if(start.TryGetValue(h.Id,out int s)&&(h.Homeless||h.Home!=s))gone[West(s)?1:0].Add(h.Id);
                }
            }
            var last=new[]{Asking(false),Asking(true)};
            int Poor(bool west)=>start.Count(h=>West(h.Value)==west);
            Debug.Log($"Upgrade: west rent {first[1]:F0} to {last[1]:F0}, east {first[0]:F0} to {last[0]:F0}; {net[1].Count} moved west on {Mean(net[1]):F0} net, {net[0].Count} east on {Mean(net[0]):F0}; "+
                $"of {Poor(true)} low incomes in the west {gone[1].Count} left, of {Poor(false)} in the east {gone[0].Count}; pressure {sim.State.ParisPressure.Max()} at most");
            Debug.Log($"Upgrade: {raised} of {leases} new leases went above the asking rent, at most {most:F2} of it");
            Check(raised>0&&most<=1.11,"contested homes did not go to a higher offer");
            Check(last[1]/first[1]>last[0]/first[0],"the better neighborhood did not get dearer than the other");
            // Rents rise, but the rent allowance follows income and covers working
            // tenants too. Low incomes can stay, and more of them leave the plain side.
            Check(gone[1].Count*Poor(false)<gone[0].Count*Poor(true),"the rent allowance did not keep low incomes in the better neighborhood");
        }

        // The west asks three times the rent. Every tenth resident dies of old
        // age overnight, and a newcomer takes the place.
        static void Newcomers(){
            using var draft=Town(28,out var homes);
            draft.Step();
            var save=Copy(draft);var map=(Tile[])draft.Tiles.Clone();
            foreach(int l in homes)if(l%n%4==0)map[l].rules.bands=1;
            for(int i=0;i<save.Properties.Length;i++)if(West(save.Properties[i].Home)){
                ref var p=ref save.Properties[i];p.Anchor*=3;p.Prior=p.Price=p.Anchor;p.Rent*=3;
            }
            for(int i=0;i<save.Citizens.Length;i+=10)save.Citizens[i].BirthDay=save.Day-100*360;
            var known=save.Citizens.Select(c=>c.Id).ToHashSet();
            using var sim=new CitySim(map,n,save);
            var rent=homes.ToDictionary(l=>l,l=>sim.Property(l).Rent);
            sim.Step();
            var low=new int[2];var all=new int[2];int set=0;
            for(int i=0;sim.TryScheduled(i,out var c,out _);i++){
                if(c.Age<18||known.Contains(c.Id))continue;
                if(map[c.Home].rules.bands==1){set++;Check(c.IncomeTier==1,"a newcomer ignored the pay level set for the home");continue;}
                int side=West(c.Home)?1:0;all[side]++;if(c.IncomeTier==1)low[side]++;
                Check(c.IncomeTier==3||EmploymentJob.Carries(c.IncomeTier,HousingJob.UnitSize(c.Home,map[c.Home]),rent[c.Home]),"a newcomer cannot carry the rent");
            }
            Debug.Log($"Newcomers: {low[1]} of {all[1]} on low pay at three times the rent, {low[0]} of {all[0]} at the usual rent, {set} where the player set low pay");
            Check(set>0&&all[1]>0&&low[1]==0&&low[0]>0,"dear homes did not draw better-paid newcomers");
        }

        static readonly string[] causes={"jobs","promotions","experience","company raises","age and trade"};
        // What moved one resident's pay, one change at a time.
        static int[] Causes(Citizen a,Citizen b){
            var by=new int[5];
            if(!a.HasJob||!b.HasJob){by[0]=b.Salary-a.Salary;return by;}
            int last=a.Salary;var c=a;
            void Note(int k){by[k]=c.Salary-last;last=c.Salary;}
            c.IncomeTier=b.IncomeTier;Note(1);
            c.Career.Practice=b.Career.Practice;Note(2);
            c.Career.PayChange=b.Career.PayChange;c.Career.CompanyRaise=b.Career.CompanyRaise;Note(3);
            by[4]=b.Salary-last;
            return by;
        }

        // The same town, and the same town after more firms open.
        static void Mobility(){
            using var draft=Town(14,out _);
            for(int d=0;d<30;d++)draft.Step();
            var before=Families(draft);
            var past=before.Values.SelectMany(f=>f.people).ToDictionary(c=>c.Id);
            bool Graduate(Citizen c)=>c.Age>=18&&c.Age<30;
            (int up,int down,int raised,int schooled,int unschooled,string digest) Run(bool open){
                var map=(Tile[])draft.Tiles.Clone();var save=Copy(draft);
                // Half of the young adults, by number, went to school for twelve years.
                for(int i=0;i<save.Citizens.Length;i++)if(save.Citizens[i].Id%2==1&&Graduate(past[save.Citizens[i].Id]))save.Citizens[i].Career.SchoolDays=4320;
                if(open)save.Businesses=save.Businesses.Concat(Plots().Skip(14).Take(14).Select(l=>Open(map,l))).ToArray();
                using var sim=new CitySim(map,n,save);
                for(int d=0;d<days;d++)sim.Step();
                var after=Families(sim);
                Audit(draft,sim);
                int up=0,down=0,same=0;var why=new int[2,5];
                foreach(var f in before)if(after.TryGetValue(f.Key,out var now)){
                    same++;
                    int change=now.home.Income-f.Value.home.Income;
                    if(Math.Abs(change)*10L<f.Value.home.Income)continue;
                    var by=new int[5];var people=now.people.ToDictionary(c=>c.Id);
                    foreach(var a in f.Value.people){var part=Causes(a,people[a.Id]);for(int k=0;k<5;k++)by[k]+=part[k];}
                    if(change>0)up++;else down++;
                    why[change>0?0:1,Array.IndexOf(by,change>0?by.Max():by.Min())]++;
                }
                var workers=after.Values.SelectMany(f=>f.people).Where(c=>c.HasJob).ToList();
                int raised=0,lost=0;var graduates=new int[2];
                foreach(var c in workers)if(past.TryGetValue(c.Id,out var was)&&was.HasJob){
                    if(c.IncomeTier<was.IncomeTier)lost++;
                    if(c.IncomeTier<=was.IncomeTier)continue;
                    raised++;if(Graduate(was))graduates[was.Id%2]++;
                }
                Check(lost==0,lost+" workers lost pay level by moving home");
                // Every raise is on some firm's payroll.
                long wages=workers.Where(c=>c.Work>=0).Sum(c=>(long)c.Salary);
                long payroll=workers.Where(c=>c.Work>=0).Select(c=>c.Work).Distinct().Sum(l=>(long)sim.Report(l).Payroll);
                Check(wages==payroll,$"workers earn {wages} but firms pay {payroll}");
                string Reasons(int k)=>string.Join(", ",causes.Select((c,i)=>why[k,i]+" "+c));
                Debug.Log($"Mobility {sim.Stats.Jobs} jobs, {sim.Stats.seekingToday} jobless (from {draft.Stats.seekingToday}): of {same} households with the same members, {up} up ({Reasons(0)}), {down} down ({Reasons(1)}); "+
$"{raised} of {workers.Count} workers promoted, {graduates[1]} young adults with full schooling and {graduates[0]} without");
                return(up,down,raised,graduates[1],graduates[0],Digest(sim));
            }
            var few=Run(false);var many=Run(true);var again=Run(true);
            Check(many.digest==again.digest,"the same start gave another result");
            Check(few.up>0&&few.down>0,"nobody moved up or down");
            Check(few.raised>0&&many.raised>0,"nobody was promoted");
            Check(many.schooled>many.unschooled,"schooling did not help young adults up");
            Check(many.up>few.up,"more jobs in reach did not lift more households");
        }
    }
}
#endif
