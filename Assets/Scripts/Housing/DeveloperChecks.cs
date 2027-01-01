#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Haven
{
    // Unity -batchmode -quit -projectPath . -executeMethod Haven.DeveloperChecks.Run
    public static class DeveloperChecks
    {
        static void Check(bool ok,string detail){
            if(!ok)throw new InvalidOperationException("Developer check failed. "+detail);
        }
        public static void Run(){
            int world=Bay.World;bool delta=Bay.Delta;
            // The book throws when a dollar, a loan or an owner goes missing.
            HousingBook.Proof=true;
            try{
                Bay.World=0;Bay.Delta=false;
                // One small town can go 18 months with two companies. Three towns
                // with different residents show whether the others find sites at all.
                var active=new HashSet<int>();
                for(int k=0;k<3;k++)using(var town=new CitySim(Town(),64,new CityState{Money=50000000,NextCitizen=1+k*100000}))
                    Grow("growing town "+(k+1),town,540,2,k==0,active);
                Check(active.Count>=4,$"Only {active.Count} companies propose anything in three growing towns");
                using(var town=new CitySim(Town(),64,new CityState{Money=50000000}))Answers(town,"open land for homes",p=>p.was==Kind.Empty&&p.units>0);
                using(var azure=new CitySim(Bay.Generate(true),Grid.N,null))Answers(azure,"a site with a building",p=>p.was!=Kind.Empty&&p.top>1);
                using(var azure=new CitySim(Bay.Generate(true),Grid.N,null))Unanswered(azure);
                Bay.Delta=true;
                Dense();
            }finally{HousingBook.Proof=false;Bay.World=world;Bay.Delta=delta;}
            Debug.Log("Developer checks passed. Companies buy sites and propose different buildings in different places. Ignored and refused proposals change nothing, "+
                "approved ones move the tenants first, fewer floors are built as agreed, greedy terms end the project, the books balance, and a reload lives the same days.");
        }
        // A quarter of the homes are old low houses. The city starts with some empty
        // homes, so tenants can move, and fills up in about five months.
        static void Dense(){
            var map=DenseScenario.Create(out var lines,out _);
            for(int i=0;i<map.Length;i++)if(map[i].kind==Kind.Homes){
                map[i].people=map[i].people*9/10;
                if(i%4==0){map[i].level=1;map[i].design=0;map[i].age=400;map[i].people=Math.Min(map[i].people,8);}
            }
            using var city=new CitySim(map,Grid.N,new CityState{Money=500000000});
            using var buses=new BusNetwork(city,null,false,lines);
            using var metro=new MetroNetwork(city,null,true);
            city.Refresh();
            // No open land is for sale here, so every site has tenants.
            city.State.DeveloperShun=Enumerable.Range(0,map.Length).Where(i=>city.OpenLand(i)&&city.Frontage(i)>=0).SelectMany(i=>new[]{i,int.MaxValue}).ToArray();
            int emptied=Grow("a dense city",city,180,5,false); // Its bus lines live outside the save.
            string sites=Sites(city,out _);
            Check(emptied>0,"No tenants moved out for a new building. "+sites);
            Debug.Log("Developers see "+sites);
            int days=0;
            for(;days<120&&city.Market.Units-city.Market.Households>=4;days++){city.Step();Rules(city);}
            sites=Sites(city,out int sold);
            Check(days<120,"Developers never saw a full city: "+sites);
            Check(sold==0,"Homes with tenants are for sale in a full city. "+sites);
            Debug.Log($"Developers leave the tenants of a full city alone: {sites}");
        }
        // The town of the building checks, with every fifth lot left open.
        static Tile[] Town(){
            var map=NewBuildingChecks.Plots();
            for(int i=0;i<map.Length;i++)if(Grid.Zoned(map[i].kind)&&i%5==0)map[i]=default;
            return map;
        }
        static CitySim Load(CitySim from){
            var tiles=(Tile[])from.Tiles.Clone();
            if(from.Size==Grid.N)foreach(var site in ParcelBook.For(from.Tiles).sites.Values)ParcelBook.For(tiles).Add(tiles,site);
            return new CitySim(tiles,from.Size,JsonUtility.FromJson<CityState>(JsonUtility.ToJson(from.CaptureState())));
        }
        static int Lot(HousingProject p)=>(int)(-1-p.address);
        static bool Waiting(HousingProject p)=>p.stage==SiteStage.Proposed&&p.plan==PlanState.Waiting;
        static HousingProject? Site(CitySim sim,long address){
            int i=sim.Book.projects.FindIndex(p=>p.address==address&&!p.addition);
            return i<0?null:sim.Book.projects[i];
        }
        static string Line(CitySim sim,HousingProject p)=>$"{HousingBook.Name(p.developer)} proposes {sim.Book.Pitch(p)}, level {p.level}, {p.width} by {p.depth}, "+
            $"on {(p.was==Kind.Empty?"open land":p.was.ToString())} lot {Lot(p)}, day {sim.State.Day}, land {p.land:N0}, works {p.cost:N0}, {p.families} households";
        // Companies never hold what is not for sale, and ask for little at once.
        static void Rules(CitySim sim){
            int waiting=0;
            var held=new HashSet<int>();
            foreach(var p in sim.Book.projects){
                if(p.stage==SiteStage.None)continue;
                var t=sim.Tiles[Lot(p)];
                Check(held.Add(Lot(p)),"Two companies hold lot "+Lot(p));
                Check(!Viability.Protected(t)&&!t.district.Active&&(p.was==Kind.Empty||sim.Replaceable(Lot(p))||t.kind!=p.was),"Lot "+Lot(p)+" is not for sale");
                Check(p.was!=Kind.Empty||t.kind==Kind.Empty||t.kind==Kind.Homes,"Open land changed before an approval");
                if(!Waiting(p))continue;
                waiting++;
                Check(t.kind==p.was&&t.build==0,"An open proposal changed lot "+Lot(p));
            }
            Check(waiting<=HousingBook.MostProposals,waiting+" proposals wait at once");
        }
        // What stands between the companies and the homes that people live in.
        static string Sites(CitySim sim,out int sold){
            int homes=0,old=0,pay=0;sold=0;long closest=0;
            for(int n=0;n<sim.BuildingCount;n++){
                int lot=sim.BuildingId(n);var t=sim.Tiles[lot];
                if(t.kind!=Kind.Homes||t.people==0)continue;
                homes++;
                if(!sim.Replaceable(lot)||t.age<90)continue;
                old++;
                if(!sim.Book.Ask(lot,out long price,out int families,out int flats,out long moving))continue;
                sold++;
                long most=-1;
                for(int k=0;k<HousingBook.DeveloperCount;k++)
                    if(sim.Book.Bid(HousingBook.Developers-k,lot,0,false,new HousingProject{families=families,flats=flats,moving=(int)moving},out _,out long worth))most=Math.Max(most,worth);
                if(most>=price)pay++;
                closest=Math.Max(closest,most*100/Math.Max(1,price));
            }
            return $"{homes} buildings with tenants, {old} old enough, {sold} for sale, {pay} worth the price. The best site is worth {closest}% of its price. {sim.Market.Units} homes, {sim.Market.Households} households";
        }
        // Lives a while, answers most proposals and reloads on the way.
        static int Grow(string name,CitySim sim,int days,int kinds,bool reload,HashSet<int> active=null){
            var seen=new Dictionary<int,HousingProject>();var filed=new HashSet<(long,int)>();
            var tenants=new Dictionary<long,List<int>>();CitySim twin=null;int reloads=0,followed=0,emptied=0,left=0,stay=0;
            var clock=System.Diagnostics.Stopwatch.StartNew();
            try{
                for(int d=0;d<days;d++){
                    if(reload&&twin==null&&reloads<1&&sim.Book.projects.Exists(p=>p.stage is SiteStage.Proposed or SiteStage.Clearing)&&sim.State.Day%5==0){twin=Load(sim);reloads++;}
                    sim.Step();Rules(sim);
                    if(twin!=null){
                        twin.Step();followed++;
                        Same(sim,twin,name);
                        if(followed==30){twin.Dispose();twin=null;}
                    }
                    foreach(var p in sim.Book.projects.ToArray()){
                        if(p.stage==SiteStage.None&&p.start==sim.State.Day&&tenants.Remove(p.address,out var leads)){
                            Check(sim.Tiles[Lot(p)].people==0&&sim.Tiles[Lot(p)].build>0,"Tenants live on the new building site "+Lot(p));emptied++;
                            foreach(int lead in leads){
                                int at=sim.Homes.Locate(lead);left++;
                                Check(at<0||sim.Homes.AddressOf(at)!=p.address,"A tenant still lives in a demolished building");
                                if(at>=0)stay++;
                            }
                            Debug.Log($"Developers in {name}: work began on lot {Lot(p)} on day {sim.State.Day}, after {leads.Count} households moved out");
                        }
                        if(!Waiting(p))continue;
                        if(filed.Add((p.address,p.filed))){
                            Debug.Log("Developers in "+name+": "+Line(sim,p));
                            Check(p.families==0||sim.Market.Units-sim.Market.Households>=p.families,"A company plans on occupied homes in a full city");
                        }
                        seen[p.developer]=p;
                        // One in four gets no answer, one in four a refusal.
                        uint order=p.families>0?2:Geo.Hash((uint)p.address)%4;
                        if(order==0||sim.State.Day-p.filed!=10)continue;
                        Check(sim.Book.Decide(p.address,order!=1,p.offerSocial,p.offerLevy),"No answer accepted");
                        if(p.was==Kind.Homes&&p.families>0)tenants[p.address]=Tenants(sim,p.address);
                        twin?.Book.Decide(p.address,order!=1,p.offerSocial,p.offerLevy);
                    }
                }
            }finally{twin?.Dispose();}
            var past=Enumerable.Range(0,HousingBook.DeveloperCount).Select(k=>sim.Book.RecordOf(HousingBook.Developers-k)).ToArray();
            Debug.Log($"Developers in {name} after {sim.State.Day} days: {sim.Stats.Population} residents, {past.Sum(r=>r.bought)} sites bought, {past.Sum(r=>r.outbid)} lost to a higher offer, "+
                $"{past.Sum(r=>r.sold)} sold on, {past.Sum(r=>r.proposed)} proposals by {seen.Count} companies, {past.Sum(r=>r.finished)} finished, {past.Sum(r=>r.late)} late, {past.Sum(r=>r.failed)} failed, "+
                $"{sim.State.HousingBankruptcies} bankruptcies, {emptied} buildings emptied for a new one ({stay} of {left} households found another home in the city), {clock.Elapsed.TotalSeconds:F0} s");
            active?.UnionWith(seen.Keys);
            Check(seen.Count>=kinds,$"Only {seen.Count} kinds of proposal in {name}");
            Check(seen.Values.Select(p=>(p.kind,p.design)).Distinct().Count()==seen.Count,"Two companies build the same");
            Check(!reload||followed>=30,"No reload in "+name);
            Check(stay*4>=left*3,$"Only {stay} of {left} households that made way found another home in {name}");
            return emptied;
        }
        static void Same(CitySim a,CitySim b,string name){
            string when=$" differs after a reload in {name}, day {a.State.Day}";
            Check(a.State.Money==b.State.Money,"The treasury"+when);
            Check(a.Book.Worth()==b.Book.Worth(),"Money"+when);
            Check(a.Book.projects.Select(p=>JsonUtility.ToJson(p)).SequenceEqual(b.Book.projects.Select(p=>JsonUtility.ToJson(p))),"A project"+when);
            Check(a.State.Developers.SequenceEqual(b.State.Developers),"A record"+when);
            for(int i=0;i<a.Tiles.Length;i++){
                ref var t=ref a.Tiles[i];ref var u=ref b.Tiles[i];
                Check(t.kind==u.kind&&t.level==u.level&&t.build==u.build&&t.people==u.people,"Lot "+i+when);
            }
        }

        // The city players start in. Old buildings must not take all the interest from open land.
        static void Unanswered(CitySim sim){
            int[] open=new int[2],built=new int[2];int top=0; // Every proposal, and those for homes.
            for(int d=0;d<400;d++){
                sim.Step();
                foreach(var p in sim.Book.projects){
                    if(!Waiting(p)||p.filed!=sim.State.Day)continue;
                    var count=p.was==Kind.Empty?open:built;count[0]++;if(p.units>0)count[1]++;
                    if(p.was==Kind.Empty&&p.units>0)top=Math.Max(top,p.top);
                }
            }
            Debug.Log($"Developers in Port Azure, 400 days without an answer: {open[0]} proposals on open land, {open[1]} for homes of at most level {top}. {built[0]} on a site with a building, {built[1]} for homes");
            Check(open[1]>0,"Nobody wants open land for homes in Port Azure");
        }
        // The same proposal gets every possible answer, each in its own copy of the city.
        static void Answers(CitySim sim,string site,Predicate<HousingProject> wanted){
            for(int d=0;d<400;d++){
                sim.Step();Rules(sim);
                int i=sim.Book.projects.FindIndex(p=>Waiting(p)&&p.filed==sim.State.Day&&wanted(p));
                if(i>=0){Every(sim,sim.Book.projects[i]);return;}
            }
            Check(false,"Nobody wanted "+site);
        }
        static void Every(CitySim sim,HousingProject p){
            Debug.Log("Developers answer: "+Line(sim,p));
            Ignored(sim,p);Refused(sim,p);Greedy(sim,p);Approved(sim,p,false);Approved(sim,p,true);
        }
        static List<int> Tenants(CitySim sim,long address){
            var leads=new List<int>();
            for(int i=0;i<sim.Homes.Households;i++)if(sim.Homes.AddressOf(i)==address)leads.Add(sim.Homes.At(i).Lead);
            return leads;
        }
        static void Unchanged(CitySim city,Tile before,HousingProject p,string answer){
            var t=city.Tiles[Lot(p)];
            Check(t.kind==before.kind&&t.design==before.design&&t.level==before.level&&t.build==0,answer+" changed the map");
            Check(before.people==0||t.people>0,answer+" moved the tenants out");
        }
        static void Ignored(CitySim sim,HousingProject p){
            using var city=Load(sim);var before=city.Tiles[Lot(p)];
            for(int d=0;d<=HousingBook.AnswerDays;d++)city.Step();
            var now=Site(city,p.address);
            Check(now?.stage==SiteStage.Land&&now?.plan==PlanState.Settled&&now?.tries==p.tries+1,"The proposal did not expire. "+(now==null?"The site is gone":JsonUtility.ToJson(now.Value)));
            Unchanged(city,before,p,"No answer");
        }
        static void Refused(CitySim sim,HousingProject p){
            using var city=Load(sim);var before=city.Tiles[Lot(p)];
            int refused=city.State.HousingRefused,past=city.Book.RecordOf(p.developer).refused;
            Check(city.Book.Decide(p.address,false),"No refusal accepted");city.Step();
            Check(city.State.HousingRefused>refused&&city.Book.RecordOf(p.developer).refused==past+1&&Site(city,p.address)?.stage==SiteStage.Land,"A refusal was not recorded");
            Unchanged(city,before,p,"A refusal");
            // The site does not stay with this plan. It returns lower, or with someone else.
            for(int d=0;d<400;d++){
                city.Step();Rules(city);
                var now=Site(city,p.address);
                if(now==null||now.Value.developer!=p.developer||Waiting(now.Value)&&(now.Value.level<p.level||p.level==1)){
                    Debug.Log($"Developers after a refusal: {(now==null?"the company gave up the site":now.Value.developer!=p.developer?HousingBook.Name(now.Value.developer)+" took over the site":"the company returned with level "+now.Value.level+", not "+p.level)} after {d+1} days");
                    return;
                }
            }
            Check(false,"A refused site stays with the same plan");
        }
        static void Greedy(CitySim sim,HousingProject p){
            using var city=Load(sim);var before=city.Tiles[Lot(p)];
            Check(!city.Book.Accepts(p,p.units,HousingBook.MostLevy)||p.units==0,"A company gives every home away");
            if(p.units==0)return;
            int gone=city.State.HousingWithdrawn;
            city.Book.Decide(p.address,true,p.units,HousingBook.MostLevy);city.Step();
            Check(city.State.HousingWithdrawn>gone&&Site(city,p.address)?.stage==SiteStage.Land,"The company did not walk away");
            Unchanged(city,before,p,"Walking away");
        }
        static void Approved(CitySim sim,HousingProject p,bool terms){
            using var city=Load(sim);
            int lot=Lot(p),level=p.level,levy=p.offerLevy,social=p.offerSocial;
            if(terms){
                // One level less if that still pays, and otherwise a payment.
                var lower=city.Book.Lower(p,level-1);
                if(level>1&&city.Book.Accepts(lower,lower.offerSocial,levy)){level--;social=lower.offerSocial;}
                else if(city.Book.Accepts(p,social,levy+HousingBook.LevyStep))levy+=HousingBook.LevyStep;
                else{Debug.Log("Developers have no room to negotiate on lot "+lot);return;}
            }
            var tenants=p.was==Kind.Homes?Tenants(city,p.address):new List<int>();
            int approved=city.State.HousingApproved,done=city.Book.RecordOf(p.developer).finished,failed=city.Book.RecordOf(p.developer).failed;
            city.Book.Decide(p.address,true,social,levy,level);
            int start=0,end=0;
            for(int d=1;d<=400&&end==0;d++){
                int people=city.Tiles[lot].people;
                city.Step();Rules(city);
                var t=city.Tiles[lot];
                if(start==0&&tenants.Count>0&&city.Book.RecordOf(p.developer).failed>failed){
                    Check(t.kind==p.was&&t.people>0,"Tenants without another home had to leave");
                    Debug.Log($"Developers drop lot {lot} after {d} days. The tenants found no other home and stay");return;
                }
                if(d==1)Check(city.State.HousingApproved>approved,"An approval was not recorded");
                if(start==0&&t.build>0){
                    start=d;
                    Check(people==0||p.was!=Kind.Homes,"Work began with tenants in the building");
                    var now=Site(city,p.address);
                    Check(t.kind==p.kind&&t.design==p.design&&t.level==level&&now?.level==level&&now?.levy==levy,$"The approved plan was level {level}, the building has level {t.level}");
                    foreach(int lead in tenants)Check(city.Homes.Locate(lead)<0||city.Homes.AddressOf(city.Homes.Locate(lead))!=p.address,"A tenant still lives in a demolished building");
                }
                if(start>0&&d==start+1)foreach(var c in city.Roster(0,city.Stats.Population))Check(c.Work!=lot,"Somebody still works in a demolished building");
                if(start>0&&city.Book.RecordOf(p.developer).finished>done&&t.build==0)end=d;
            }
            Check(end>0,start>0?"The building was never finished":"Work never began on lot "+lot);
            if(p.units>0&&social>0)Check(Enumerable.Range(0,city.Homes.Units(p.address)).Count(u=>city.Book.Landlord(Flat.Key(p.address,u))==HousingBook.Authority)>=social,"The housing office did not get its homes");
            int stay=tenants.Count(lead=>city.Homes.Locate(lead)>=0);
            Debug.Log($"Developers build lot {lot} at level {level}, levy {levy}, {social} public homes. Work began after {start} days and ended after {end}. {stay} of {tenants.Count} households found another home in the city");
        }
    }
}
#endif
