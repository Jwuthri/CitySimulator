#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Unity.Jobs.LowLevel.Unsafe;
using UnityEngine;

namespace Haven
{
    public sealed partial class CitySim
    {
        internal int RoadTrips(int road)=>sites[road].Trips;

        // Exercise the large city's review queue on this smaller fixture.
        // Both inspection during a scan and normal frame polling must settle
        // exactly the same payroll as a synchronous day.
        internal void CheckQueuedReview(bool inspect){
            EndEventDay();
            QueueStreamedDay();
            if(!inspect){
                while(weeklyReview!=null){
                    PollDay();
                    System.Threading.Thread.Yield();
                }
            }
            FinishDay();
        }
    }
    // Job seekers, shoppers and firms that weigh their choices.
    public static class EconomyChecks
    {
        const int n=64,home=7*n+5;
        static void Check(bool ok,string reason){
            if(!ok)throw new InvalidOperationException("Economy check failed. "+reason);
        }
        // One street with a home at its west end. Each worker array entry is
        // an employer's address, or -1 for someone who starts looking on day 1.
        static CitySim Town(int[] work,params (int lot,Kind kind,int level)[] firms){
            var map=new Tile[n*n];
            for(int x=2;x<n-2;x++)map[8*n+x].kind=Kind.Road;
            map[home]=new Tile{kind=Kind.Homes,level=5,people=work.Length,mapped=true};
            foreach(var f in firms)map[f.lot]=new Tile{kind=f.kind,level=f.level,mapped=true};
            map[home+2*n].kind=Kind.Power;map[home+2*n+1].kind=Kind.Water;
            var people=new CitizenRecord[work.Length];
            for(int i=0;i<people.Length;i++)people[i]=new CitizenRecord{
                Id=i+1,Home=home,Work=work[i],BirthDay=-28*360,Health=92,Leisure=80,
                Career=new Career{Field=Kind.Shops,Practice=200,SearchDay=1}};
            return new CitySim(map,n,new CityState{Citizens=people,Filters=true,Money=5000000});
        }
        static int[] Staff(params (int lot,int count)[] teams)=>
            teams.SelectMany(t=>Enumerable.Repeat(t.lot,t.count)).ToArray();
        static CityState Copy(CitySim sim)=>JsonUtility.FromJson<CityState>(JsonUtility.ToJson(sim.CaptureState()));
        static Tile[] Map(CitySim sim)=>(Tile[])sim.Tiles.Clone();

        static void Jobs(){
            for(int id=1;id<=2000;id++){
                var c=new Citizen{Id=id,Career=new Career{Field=Kind.Shops}};
                Check(JobChoice.Cost(c,900,Kind.Shops,15,6)<JobChoice.Cost(c,901,Kind.Shops,0,5),"15% more pay lost to one block");
                Check(JobChoice.Cost(c,900,Kind.Shops,30,45)>JobChoice.Cost(c,901,Kind.Shops,0,5),"40 more blocks won for 30% more pay");
            }
            int Hired(int near,int paid,int raise){
                using var sim=Town(Staff((-1,40)),(near,Kind.Shops,4),(paid,Kind.Shops,4));
                Check(sim.Report(near).Crew.Hired==0&&sim.SetBusinessTerms(paid,SupplyPolicy.Automatic,raise),"job fair setup");
                sim.Step();
                Check(sim.Report(near).Crew.Hired+sim.Report(paid).Crew.Hired==40,"job seekers left out");
                return sim.Report(paid).Crew.Hired;
            }
            int close=Hired(home+3,home+4,15),far=Hired(home+3,home+48,0);
            Debug.Log($"Economy jobs   {close} of 40 took 15% more pay a block further, {far} took the same pay 45 blocks further");
            Check(close>=32,"better pay lost to a slightly shorter walk");
            Check(far<=8,"equal pay won over a much longer commute");
        }

        static void Shops(){
            int good=home+3,poor=home+4;
            var team=Staff((good,20),(poor,3)).Concat(Staff((-1,40))).ToArray();
            using var sim=Town(team,(good,Kind.Shops,2),(poor,Kind.Shops,2));
            Check(sim.SetHiring(good,true)&&sim.SetHiring(poor,true),"shop setup");
            int a=sim.Report(good).Demand,b=sim.Report(poor).Demand;
            Check(Math.Abs(a-b)<=1,"twin shops started apart");
            // Its large team ruins the good shop after eight weeks.
            for(int i=0;i<49;i++)sim.Step();
            var state=Copy(sim);
            for(int i=0;i<state.Businesses.Length;i++){state.Businesses[i].Appeal=0;state.Businesses[i].Today=default;}
            using var even=new CitySim(Map(sim),n,state);
            // Loading keeps the day's sales. Count them again.
            even.Refresh();
            var best=sim.Report(good);var worst=sim.Report(poor);
            int total=best.Demand+worst.Demand,before=even.Report(good).Demand+even.Report(poor).Demand;
            Debug.Log($"Economy shops  {best.Demand} orders at the good shop, {worst.Demand} at the poor one, {total} together, {before} without preferences");
            Check(best.Demand>even.Report(good).Demand*21/20&&worst.Demand<even.Report(poor).Demand*19/20,"sales ignored the better shop");
            Check(Math.Abs(total-before)<=2,"preferences changed total spending");
        }

        static void Port(){
            using var sim=new CitySim(Bay.Generate(true),Grid.N);
            var jobs=new Dictionary<int,int>();var moves=new Dictionary<int,int>();
            int workers=0;
            for(int d=0;d<=60;d++){
                if(d>0)sim.Step();
                workers=0;
                for(int i=0;sim.TryScheduled(i,out var c,out _);i++){
                    if(c.Work>=0)workers++;
                    if(jobs.TryGetValue(c.Id,out int old)&&old>=0&&c.Work>=0&&c.Work!=old&&c.LastMove.Length>0)
                        moves[c.Id]=moves.GetValueOrDefault(c.Id)+1;
                    jobs[c.Id]=c.Work;
                }
            }
            Debug.Log($"Economy movers {moves.Count} of {workers} workers changed jobs in 60 days, at most {moves.Values.DefaultIfEmpty(0).Max()} times each");
            Check(moves.Count>0&&moves.Count*10<workers&&moves.Values.Max()==1,"job hopping");

            // Same people and shops, without anyone's preferences.
            var state=Copy(sim);
            var totals=new Dictionary<(int,Kind),(int with,int without,int shops)>();
            for(int i=0;i<state.Businesses.Length;i++){state.Businesses[i].Appeal=0;state.Businesses[i].Today=default;}
            using(var even=new CitySim(Map(sim),Grid.N,state)){
                // Loading keeps the day's sales. Count them again.
                even.Refresh();
                int liked=0,shunned=0;
                for(int i=0;i<Grid.Count;i++){
                    var r=sim.Report(i);
                    if(!Catalog.Business(r.Kind)||r.Bankrupt)continue;
                    var key=(sim.Tiles[i].group,r.Kind);
                    var t=totals.GetValueOrDefault(key);
                    totals[key]=(t.with+r.Demand,t.without+even.Report(i).Demand,t.shops+1);
                    if(r.Appeal>=10)liked++;else if(r.Appeal<=-10)shunned++;
                }
                Debug.Log($"Economy area   {liked} preferred shops, {shunned} avoided, retail orders "+
                    $"{totals.Where(t=>t.Key.Item2==Kind.Shops).Sum(t=>t.Value.with)} with and {totals.Where(t=>t.Key.Item2==Kind.Shops).Sum(t=>t.Value.without)} without preferences");
                Check(liked>0&&shunned>0,"every shop looks the same");
                foreach(var t in totals)Check(Math.Abs(t.Value.with-t.Value.without)<=t.Value.shops,$"{t.Key} spending changed");
            }
            Reload(sim);
        }

        // Include the next eight-week market review from one save. The
        // first copy loses its tile state like a surveyed shop in a real city.
        static void Reload(CitySim sim){
            var state=Copy(sim);var held=Map(sim);int closed=0;
            for(int i=0;i<held.Length;i++){closed+=held[i].condition.suspended;held[i].condition.suspended=0;}
            Check(closed>0,"no firm closed a post before the save");
            using var loaded=new CitySim(held,Grid.N,state);
            using var queued=new CitySim(Map(sim),Grid.N,Copy(sim));
            int threads=JobsUtility.JobWorkerCount;
            int reviewDay=(sim.State.Day/56+1)*56;
            while(sim.State.Day<reviewDay){
                sim.Step();
                try{JobsUtility.JobWorkerCount=0;loaded.Step();}
                finally{JobsUtility.JobWorkerCount=threads;}
                if(sim.State.Day%CitySim.ReviewEvery==0)
                    queued.CheckQueuedReview(sim.State.Day%14==0&&sim.State.Day!=reviewDay);
                else{queued.QueueDay();queued.FinishDay();}
                string expected=Accounts(sim);
                Check(expected==Accounts(loaded),$"day {sim.State.Day} differs after a reload on one thread");
                Check(expected==Accounts(queued),$"day {sim.State.Day} differs in the background");
            }
            // Traffic can move by one on a refresh, so compare decisions only.
            string settled=Decisions(sim);
            sim.Refresh();sim.Refresh();
            Check(sim.State.Day%CitySim.ReviewEvery==0&&settled==Decisions(sim),"a refresh decided twice");
            Debug.Log($"Economy reload identical to day {sim.State.Day} with {threads} and no worker threads, {closed} closed posts kept");
        }
        static string Decisions(CitySim sim){
            var s=sim.CaptureState();
            return string.Join(";",s.Businesses.Select(r=>$"{r.Lot} {r.Appeal} {r.WagePremium} {r.Held} {r.ShortWeeks} {r.LossWeeks} {r.FullWeeks} {r.MoveDay} {r.Resignations} {r.redundancies}"))+
                string.Join(";",s.Citizens.Select(c=>c.Work));
        }
        [Serializable] class Ledger {public Operations[] firms;public CitizenRecord[] people;}
        static string Accounts(CitySim sim){
            var s=sim.CaptureState();
            return JsonUtility.ToJson(new Ledger{firms=s.Businesses,people=s.Citizens});
        }

        static void Pay(){
            int shop=home+3,rival=home+4;
            (int pay,int hired,int raises,string why) Year(bool manual){
                using var sim=Town(Staff((shop,4),(rival,70)),(shop,Kind.Shops,3),(rival,Kind.Offices,5));
                if(manual)Check(sim.SetBusinessTerms(shop,SupplyPolicy.Automatic,0,true),"manual pay");
                int raises=0,last=0;string why="";
                for(int d=0;d<360;d++){
                    sim.Step();
                    var r=sim.Report(shop);
                    if(r.WagePremium>last){raises++;why=r.Decision;Check(r.WagePremium==last+5,"pay jumped");}
                    last=r.WagePremium;
                }
                var end=sim.Report(shop);
                return (end.WagePremium,end.Crew.Hired,raises,why);
            }
            var free=Year(false);var own=Year(true);
            Debug.Log($"Economy pay    {free.hired} staff at +{free.pay}% on company pay, {own.hired} on the player's base pay. {free.why}");
            Check(free.raises>0&&free.pay<=30&&free.why.StartsWith("Raised pay 5% after"),"short of staff without a raise");
            Check(free.hired>own.hired,"raises filled no posts");
            Check(own.pay==0,"review overwrote the player's pay");
        }

        // A failing office lets people go only while another firm has openings.
        // Without them a layoff just cuts the town's spending.
        static void Losses(){
            int office=home+3,rival=home+4;
            int lowest=0;
            (int broke,int firstCut,int most,int laidOff) Run(bool manual,bool openings){
                var team=Staff((office,60),(rival,4));
                using var sim=openings?Town(team,(office,Kind.Offices,4),(rival,Kind.Shops,5)):
                    Town(Staff((office,60)),(office,Kind.Offices,4));
                Check(sim.SetBusinessTerms(office,SupplyPolicy.Automatic,10,true),"office pay");
                if(manual)Check(sim.SetHiring(office,true),"office hiring");
                else Check(sim.SetAutomaticPay(office),"hand pay back");
                int cut=0,most=0,gone=0,seen=sim.Report(office).cutDay;
                for(int d=1;d<=720;d++){
                    sim.Step();
                    var r=sim.Report(office);
                    if(r.Failures>0)return (d,cut,most,gone);
                    lowest=Math.Min(lowest,r.WagePremium);
                    if(cut==0&&(r.WagePremium<10||r.Move==FirmMove.Trimmed))cut=d;
                    if(r.cutDay!=seen){seen=r.cutDay;gone+=r.redundancies;most=Math.Max(most,r.redundancies);}
                    if(manual)Check(r.WagePremium==10&&sim.Tiles[office].condition.suspended==0,"review overwrote the player");
                }
                return (721,cut,most,gone);
            }
            var own=Run(true,true);var free=Run(false,true);var alone=Run(false,false);
            Debug.Log($"Economy losses first cut on day {free.firstCut}, bankrupt on day {free.broke}, day {own.broke} without cuts, "+
                $"{free.laidOff} laid off and at most {free.most} a day, {alone.laidOff} in a town without other jobs");
            Check(free.firstCut>0&&free.firstCut<own.broke&&free.broke>own.broke,"no cuts before bankruptcy");
            Check(free.laidOff>0&&free.most<=7,"mass layoff or none at all");
            Check(lowest<0&&lowest>=CitySim.LowestPay,"a fully staffed firm kept base pay as it lost money");
            for(int pay=CitySim.LowestPay;pay<=30;pay+=5){
                int offer=JobChoice.Pack(Grid.Count-1,Kind.Shops,pay);
                Check(JobChoice.Lot(offer)==Grid.Count-1&&JobChoice.Trade(offer)==Kind.Shops&&JobChoice.Raise(offer)==pay,"a job offer lost its terms");
            }
            Check(alone.firstCut>0&&alone.laidOff==0,"laid people off with no jobs to go to");
        }

        // Closed posts change the road forecast the day they close, as they do
        // after a reload.
        static void Roads(){
            int office=home+3,held=0,moves=0;
            using var sim=Town(Staff((office,60)),(office,Kind.Offices,4),(home+4,Kind.Shops,5));
            for(int d=1;d<=60;d++){
                sim.Step();
                int now=sim.Tiles[office].condition.suspended+sim.Tiles[home+4].condition.suspended;
                if(now==held)continue;
                held=now;moves++;
                using var loaded=new CitySim(Map(sim),n,Copy(sim));
                int live=0,fresh=0;
                for(int x=2;x<n-2;x++){live+=sim.RoadTrips(8*n+x);fresh+=loaded.RoadTrips(8*n+x);}
                Debug.Log($"Economy roads  day {d} {held} closed posts, {live} trips, {fresh} after a reload");
                Check(live==fresh,"closed posts still on the roads");
            }
            Check(moves>0,"no post closed or reopened");
        }

        static void OldSave(){
            using var sim=new CitySim(Bay.Generate(true),Grid.N);
            int shop=Enumerable.Range(0,Grid.Count).First(i=>sim.Report(i).Kind==Kind.Shops&&!sim.Report(i).Bankrupt);
            Check(sim.SetBusinessTerms(shop,SupplyPolicy.Automatic,10),"old raise");
            string json=JsonUtility.ToJson(sim.CaptureState());
            string old=Regex.Replace(json,"\"(ManualTerms|Appeal|ReviewDay|ReviewCapital|ShortWeeks|LossWeeks|FullWeeks|Move|MoveDay|MoveSize|MoveWeeks|MoveHired|Held)\":[^,}]*,?","").Replace(",}","}");
            Check(old.Length<json.Length&&!old.Contains("MoveHired"),"old format");
            using var loaded=new CitySim(Map(sim),Grid.N,JsonUtility.FromJson<CityState>(old));
            Check(loaded.Report(shop).ManualTerms&&loaded.State.Businesses==null,"the player's raise lost its owner");
            for(int d=0;d<30;d++)loaded.Step();
            Check(loaded.Report(shop).WagePremium==10||loaded.Report(shop).Failures>0,"old raise overwritten");
            Check(Enumerable.Range(0,Grid.Count).Any(i=>loaded.Report(i).ReviewDay>0&&!loaded.Report(i).ManualTerms),"old firms never review");
            Debug.Log("Economy old save loaded, the player's raise kept");
        }

        static void Competition(){
            var firm=new Operations{ShareBefore=100,Share=70,Weekly=10};
            firm.LastMonth.Days=30;firm.LastMonth.Profit=500;
            Check(!firm.LosingMarket,"profitable shop lost share");
            firm.Weekly=-100;firm.LossWeeks=2;
            Check(!firm.LosingMarket,"investment mistaken for an operating loss");
            firm.LastMonth.Profit=-500;firm.LossWeeks=1;
            Check(!firm.LosingMarket,"single bad week forced an exit");
            firm.LossWeeks=2;
            Check(firm.LosingMarket,"persistent losses never trigger an exit");
            firm.Share=101;
            Check(!firm.LosingMarket,"recovering share ignored");

            var zone=new ZoneEconomy{ReachJobs=300,ReachSeekers=20,ReachOrders=500,ReachShops=100};
            zone.Crews.x=100;zone.Profit.x=200;
            Check(zone.CanRelet(Kind.Shops,20,0),"viable replacement required new floors");
            Check(!zone.CanRelet(Kind.Industry,20,0),"borrowed another trade's profit");
            zone.ReachSeekers=19;
            Check(!zone.CanRelet(Kind.Shops,20,0),"replacement without enough applicants");
            Check(zone.CanRelet(Kind.Shops,20,30),"normal demand path blocked");
            zone.ReachSeekers=20;zone.ReachOrders=0;
            Check(!zone.CanRelet(Kind.Shops,20,0),"shop without customers");
            var district=new Network{Population=240,Shops=120};
            zone.ReachOrders=170;zone.ReachSeekers=25;zone.ReachOpenings=5;
            Check(!zone.Visited(20)&&zone.RetailRecovery(20,district),"connected sales failed to support a viable local shop");
            zone.ReachOpenings++;
            Check(!zone.RetailRecovery(20,district),"claimed another employer's candidates");
            zone.ReachOpenings--;district.Population--;
            Check(!zone.RetailRecovery(20,district),"reopened without network orders");
            district.Population++;zone.ReachOrders=0;
            Check(!zone.RetailRecovery(20,district),"reopened without nearby buyers");
            zone.ReachOrders=170;zone.Profit.x=0;
            Check(!zone.RetailRecovery(20,district),"reopened without local earnings");
            var mill=new Operations{Kind=Kind.Industry,Capital=801,Demand=40};
            mill.Crew.Positions=10;mill.Today.Missed=40;
            Check(CitySim.FactoryBid(mill,-100,false)&&!CitySim.FactoryBid(mill,-100,true),"factory bid in wrong cycle");
            mill.Payroll=3000;
            Check(!CitySim.FactoryBid(mill,-100,false),"raise spent the last eight weeks of reserves");
            mill.Capital=2000;mill.ManualHiring=true;
            Check(!CitySim.FactoryBid(mill,100,false),"manual hiring overridden");
            mill.ManualHiring=false;mill.ManualTerms=true;
            Check(!CitySim.FactoryBid(mill,100,false),"manual pay overridden");
            mill.ManualTerms=false;mill.Crew.Hired=5;
            Check(!CitySim.FactoryBid(mill,100,false),"half-filled mill accelerated pay");
            mill.Crew.Hired=1;mill.WagePremium=20;
            Check(!CitySim.FactoryBid(mill,100,false),"factory bid above early limit");
            mill.WagePremium=5;mill.Today.Missed=0;
            Check(!CitySim.FactoryBid(mill,100,false),"raised without lost orders");
            var store=new Operations{Kind=Kind.Shops,Rent=120};
            store.Crew.Positions=10;store.Crew.Hired=8;
            store.LastMonth.Days=30;store.LastMonth.Customers=1500;
            store.LastMonth.Profit=-600;
            Check(CitySim.RenewShopLease(store,144)==85,"viable shop cannot retain a trading margin");
            Check(CitySim.RenewShopLease(store,200)==100,"landlord accepted less than half the market rate");
            store.Crew.Hired=7;
            Check(CitySim.RenewShopLease(store,144)==120,"vacant shop received turnover rent");
            store.Crew.Hired=10;store.LastMonth.Profit=-3600;
            Check(CitySim.RenewShopLease(store,144)==120,"rent hid an operating loss");
            store.LastMonth.Profit=6000;
            Check(CitySim.RenewShopLease(store,144)==124,"profitable shop kept an unnecessary discount");
            store.LastMonth.Profit=-600;store.Kind=Kind.Industry;
            Check(CitySim.RenewShopLease(store,144)==120,"retail lease changed factory terms");
            // A staffed retailer makes 100 a day before rent in an area
            // asking 144. Follow the same shop across successive renewals.
            store.Kind=Kind.Shops;store.Rent=0;
            for(int month=0;month<9;month++){
                store.LastMonth.Profit=30L*(100-store.Rent);
                store.Rent=CitySim.RenewShopLease(store,144);
                Check(store.Rent<=85,"renewal removed the trading margin");
            }
            Check(store.Rent==85,"turnover rent never reached its sustainable rate");
            Debug.Log("Competition and replacement checks passed");
        }

        public static void Verify(){
            Competition();Jobs();Shops();Pay();Losses();Roads();OldSave();Port();
            Debug.Log("Economy checks passed");
        }
    }
}
#endif
