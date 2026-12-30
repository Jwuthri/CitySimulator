#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Haven
{
    // Unity -batchmode -quit -projectPath . -executeMethod Haven.NewBuildingChecks.Run
    public static class NewBuildingChecks
    {
        const int n=64;
        static void Check(bool ok,string detail){
            if(!ok)throw new InvalidOperationException("New building check failed. "+detail);
        }
        public static void Run(){
            // The book throws when a dollar appears or disappears.
            HousingBook.Proof=true;
            CitySim town=null;
            try{
                town=Early();
                Memory(town);
                Credit(town);
                Repairs(town);
                Lonely();
            }finally{HousingBook.Proof=false;town?.Dispose();}
            Debug.Log("New building checks passed. An empty town grows at its old pace, builders start what the inspector calls ready, money and loans add up, "+
                "cleared lots remember their failures, broke banks stop new work until they have new owners, owners repair burnt homes and shops when the rent or the lost sales pay for it, shops need staff, and a reload changes nothing.");
        }

        // Five streets of bare lots with power and water.
        internal static Tile[] Plots(){
            var map=new Tile[n*n];
            for(int row=8;row<=40;row+=8){
                for(int x=2;x<60;x++)map[row*n+x].kind=Kind.Road;
                for(int x=6;x<58;x++)foreach(int side in new[]{-1,1}){
                    int k=(x+side*3+row)%10;
                    map[(row+side)*n+x]=new Tile{kind=k<6?Kind.Homes:k<8?Kind.Shops:k<9?Kind.Industry:Kind.Offices};
                }
            }
            for(int y=8;y<=40;y++)map[y*n+2].kind=Kind.Road;
            for(int i=0;i<4;i++){map[(9+8*i)*n+3].kind=Kind.Power;map[(9+8*i)*n+4].kind=Kind.Water;}
            return map;
        }
        static CitySim Load(CitySim from,Action<Tile[],CityState> change=null){
            var tiles=(Tile[])from.Tiles.Clone();
            var save=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(from.CaptureState()));
            change?.Invoke(tiles,save);
            return new CitySim(tiles,n,save);
        }
        static bool Bare(Tile t)=>Grid.Zoned(t.kind)&&t.level==0;
        static int Open(CitySim sim,Kind kind)=>sim.Tiles.Count(t=>t.kind==kind&&t.level>0&&t.build==0);

        // Before builders compared returns, this town had started 102, 233, 371
        // and 500 of its 520 buildings after 30, 60, 90 and 120 days.
        static CitySim Early(){
            var sim=new CitySim(Plots(),n,new CityState{Money=5000000});
            CitySim kept=null,twin=null;
            try{
                int all=0,floors=0,premises=0;
                var text="";var tally=new int[Enum.GetValues(typeof(Permit)).Length];
                var today=new int[tally.Length];
                for(int day=1;day<=120;day++){
                    if(day==45)twin=Load(sim);
                    var bare=new Dictionary<int,Permit>();
                    for(int lot=0;lot<n*n;lot++)if(Bare(sim.Tiles[lot])){
                        bare[lot]=sim.WaitingOn(lot,out _);
                    }
                    sim.Step();twin?.Step();
                    foreach(var b in bare)if(sim.Tiles[b.Key].level>0){
                        all++;tally[(int)b.Value]++;
                        // Ask again for the bare lot, with the numbers builders had this morning.
                        var t=sim.Tiles[b.Key];
                        var plan=t;plan.level=plan.build=0;plan.age=CitySim.ReviewDays;
                        sim.Tiles[b.Key]=plan;today[(int)sim.WaitingOn(b.Key,out _)]++;sim.Tiles[b.Key]=t;
                    }
                    int people=0;
                    for(int lot=0;lot<n*n;lot++){
                        var t=sim.Tiles[lot];
                        if(t.kind==Kind.Homes)people+=t.people;
                        Check(t.kind!=Kind.Homes||t.people==0||t.build==0,"People live on a building site, day "+day);
                        if(twin==null)continue;
                        var other=twin.Tiles[lot];
                        Check(t.level==other.level&&t.build==other.build&&t.people==other.people,"A reload changed lot "+lot+" on day "+day);
                    }
                    Check(people==sim.Stats.Population,$"Homes hold {people} of {sim.Stats.Population} people on day {day}");
                    if(twin!=null){
                        Check(sim.State.Money==twin.State.Money&&sim.Book.Worth()==twin.Book.Worth()&&sim.Book.Lendable==twin.Book.Lendable,"A reload changed the books on day "+day);
                        if(day==75){twin.Dispose();twin=null;}
                    }
                    floors=Math.Max(floors,sim.Book.projects.Count(p=>p.addition&&p.units>0));
                    premises=Math.Max(premises,sim.Book.projects.Count(p=>p.addition&&p.posts>0));
                    if(day==12)Check(Open(sim,Kind.Shops)>=10&&Open(sim,Kind.Homes)>0,"The first homes and shops are late");
                    if(day==60)kept=Load(sim);
                    int before=day==30?102:day==60?233:day==90?371:day==120?500:0;
                    if(before==0)continue;
                    text+=$" {all} on day {day},";
                    Check(all*10>=before*8&&all*10<=before*14,$"{all} buildings after {day} days, not about {before}");
                }
                Debug.Log($"New buildings started{text} the evening before {string.Join(", ",tally.Select((c,i)=>(Permit)i+" "+c).Where(t=>!t.EndsWith(" 0")))}, {floors} upgraded homes and {premises} premises financed at once, {sim.Stats.Population} residents");
                // Openings are used up by the evening. Nothing else may differ.
                Check(today[(int)Permit.Ready]+today[(int)Permit.Size]==all,"Builders start what the inspector refuses "+string.Join(" ",today));
                // Overnight, lots near the line can still move across it. A firm that
                // waits for workers opens the first morning it pays.
                int fits=tally[(int)Permit.Ready]+tally[(int)Permit.Review]+tally[(int)Permit.Size];
                Check(fits*10>=all*8,"The inspector could not see builders coming "+string.Join(" ",tally));
                Check(floors>0&&premises>0,"Nobody borrowed for floors or premises "+floors+" "+premises);
            }finally{twin?.Dispose();sim.Dispose();}
            return kept;
        }

        static void Memory(CitySim town){
            int lot=Array.FindIndex(town.Tiles,t=>t.kind==Kind.Shops&&t.level==1&&t.build==0);
            CitySim Failed(int ago,bool twice)=>Load(town,(tiles,save)=>{
                int at=Array.FindIndex(save.Businesses,r=>r.Lot==lot);
                var r=save.Businesses[at];
                r.Failures=twice?2:1;r.FailedAgain=twice;r.FailedLevel=1;r.FailedDay=save.Day-ago;
                save.Businesses[at]=r;
                tiles[lot]=new Tile{kind=Kind.Shops};
            });
            // Days until somebody builds there again.
            int Wait(CitySim sim,int days){
                for(int day=1;day<=days;day++){sim.Step();if(sim.Tiles[lot].level>0)return day;}
                return 0;
            }
            using(var once=Failed(5,false)){
                int wait=Wait(once,60);
                Check(wait>0,"Nobody builds where one shop failed");
                for(int day=0;day<30&&once.Tiles[lot].build>0;day++)once.Step();
                once.Step();
                var r=once.Report(lot);
                Check(r.Kind==Kind.Shops&&!r.Bankrupt&&r.Capital>0&&r.Failures==1&&r.FailedLevel==1,"The new shop forgot the failure "+JsonUtility.ToJson(r));
            }
            using(var twice=Failed(5,true)){
                Check(Wait(twice,40)==0,"Somebody built where two shops had failed");
                Check(twice.WaitingOn(lot,out _)==Permit.Failures,"The inspector says "+twice.WaitingOn(lot,out _));
                // Neither the bulldozer nor a save wipes the record.
                twice.Tiles[lot]=default;twice.Refresh();twice.Step();
                using var again=Load(twice);
                again.Tiles[lot]=new Tile{kind=Kind.Shops};again.Refresh();again.Step();
                Check(again.WaitingOn(lot,out _)==Permit.Failures,"The bulldozer cleared the record");
                again.Tiles[lot]=new Tile{kind=Kind.Offices};again.Refresh();again.Step();
                Check(again.WaitingOn(lot,out _)!=Permit.Failures,"Another trade inherits the failures");
            }
            using(var old=Failed(Operations.Memory-20,true)){
                int wait=Wait(old,80);
                Check(wait>=20,"A year of waiting ended after "+wait+" days");
            }
        }

        // Every bank has lost its capital. Work stops until the month ends and
        // the banks get new owners.
        static void Credit(CitySim town){
            using var sim=Load(town,(_,save)=>{for(int b=0;b<save.HousingBanks.Length;b++)save.HousingBanks[b].cash-=200000000;});
            Check(sim.Book.Lendable==0,"The banks can still lend");
            int refused=0,started=0;
            for(int day=0;day<45;day++){
                int bare=sim.Tiles.Count(Bare),month=sim.State.Day%30;
                bool broke=sim.Book.Lendable==0;
                if(broke)for(int lot=0;lot<n*n;lot++)if(Bare(sim.Tiles[lot])&&sim.WaitingOn(lot,out _)==Permit.Credit)refused++;
                sim.Step();
                int built=bare-sim.Tiles.Count(Bare);
                Check(!broke||built<=0,"Work started without credit");
                if(!broke)started+=built;
            }
            Check(refused>0&&started>0,$"Credit stopped {refused} plans, and {started} buildings started later");
        }

        // One home burns in four copies of the town.
        static void Repairs(CitySim town){
            int lot=Array.FindIndex(town.Tiles,t=>t.kind==Kind.Homes&&t.level==1&&t.build==0&&t.people>0&&t.power&&t.water);
            CitySim Burnt(Action<Tile[],CityState> change=null)=>Load(town,(tiles,save)=>{
                tiles[lot].condition.fireCall=save.Day;
                save.civic=new CivicLife{fireDay=save.Day,fireLot=lot,engine=-1,hydrant=true};
                change?.Invoke(tiles,save);
            });
            int Loans(CitySim sim)=>sim.Book.projects.Count(p=>p.address==-1L-lot&&p.addition&&p.units==0&&p.posts==0);
            using(var sim=Burnt())using(var twin=Burnt()){
                int start=0,done=0,first=0,away=0;
                for(int day=1;day<=60&&done==0;day++){
                    sim.Step();twin.Step();
                    var c=sim.Tiles[lot].condition;
                    if(day==1){
                        first=c.damage;away=sim.State.displacedPeople;
                        Check(first>0&&away>0,"The home did not burn");
                    }
                    Check(c.Equals(twin.Tiles[lot].condition)&&sim.Book.Worth()==twin.Book.Worth(),"Two copies repair differently on day "+day);
                    if(start==0&&c.daysLeft>0){start=day;Check(Loans(sim)==1,"The owner has no loan for the repair");}
                    if(start>0&&c.damage==0)done=day;
                }
                Check(start>=UpgradeJob.RepairQuotes&&start<=30,"The owner ordered the repair on day "+start);
                Check(done==start+Viability.RepairDays(first),$"Work from day {start} ended on day {done}");
                Check(sim.Tiles[lot].condition.repaired&&(sim.State.evacuees??Array.Empty<Evacuation>()).All(e=>e.home!=lot),"The families did not return");
                Debug.Log($"Owner repair from day {start} to {done} after {first}% damage, {away} people away");
            }
            // So does the busiest shop, once its books show what the fire costs.
            int shop=Enumerable.Range(0,n*n).Where(i=>town.Tiles[i].kind==Kind.Shops&&town.Tiles[i].build==0&&!town.Report(i).Bankrupt)
                .OrderByDescending(i=>town.Report(i).Demand).First();
            using(var sim=Load(town,(tiles,save)=>{
                tiles[shop].condition.fireCall=save.Day;
                save.civic=new CivicLife{fireDay=save.Day,fireLot=shop,engine=-1,hydrant=true};
            })){
                int fire=sim.State.Day,start=0,done=0,first=0;
                UpgradeCase plan=default;
                for(int day=1;day<=90&&done==0;day++){
                    sim.Step();
                    var t=sim.Tiles[shop];
                    if(day==1){first=t.condition.damage;Check(first>0&&t.condition.unsafeSpace>0,"The shop did not burn");}
                    if(start==0&&t.condition.daysLeft>0){
                        start=day;
                        Check(sim.Book.projects.Count(p=>p.address==-1L-shop&&p.addition&&p.units==0&&p.posts==0)==1,"Nobody borrowed for the shop");
                    }
                    if(start==0){
                        var r=sim.Report(shop);plan=sim.RepairFor(shop,r);
                        // The same shop with a tenth of the orders has staff to spare.
                        foreach(int month in new[]{0,1}){
                            var b=month==0?r.Month:r.LastMonth;
                            b.Profit-=b.Revenue*9/10;b.Revenue/=10;b.Customers/=10;b.Missed/=10;
                            if(month==0)r.Month=b;else r.LastMonth=b;
                        }
                        Check(!sim.RepairFor(shop,r).Pays,"A repair pays for a shop with hardly any orders");
                    }
                    if(start>0&&t.condition.damage==0)done=day;
                }
                Debug.Log($"Owner repair of a shop from day {start} to {done} after {first}% damage, {plan.Income} a year for {plan.Cost}");
                Check(start>=UpgradeJob.RepairQuotes+2&&done==start+Viability.RepairDays(first),$"The shop was repaired from day {start} to {done}");
                sim.Step();
                Check(sim.Report(shop).Damage==0&&sim.Report(shop).ServiceLimit>0,"The shop stayed weak");
            }
            // The city's order comes first, and the owner pays nothing.
            using(var sim=Burnt()){
                sim.Step();
                sim.Tiles[lot].condition.work=1;sim.Tiles[lot].condition.daysLeft=20;sim.Refresh();
                for(int day=0;day<25;day++)sim.Step();
                Check(sim.Tiles[lot].condition.damage==0&&Loans(sim)==0,"The owner paid for the city's repair");
            }
            using(var sim=Burnt((_,save)=>{
                int at=Array.FindIndex(save.Properties,p=>p.Home==lot);
                ref var p=ref save.Properties[at];
                p.Anchor/=50;p.Prior=p.Price=p.Anchor;p.Rent/=50;p.OpeningRent=0;
            })){
                for(int day=0;day<60;day++){
                    sim.Step();
                    var t=sim.Tiles[lot];
                    var plan=UpgradeCase.Repair(lot,t,sim.Property(lot),100,sim.Book.FixedRate);
                    Check(!plan.Pays,$"A repair for {plan.Cost} a year pays with {plan.Income} of rent on day {day}");
                    Check(t.condition.damage>0&&t.condition.daysLeft==0&&Loans(sim)==0,"The owner repaired at a loss on day "+day);
                }
            }
            using(var sim=Burnt((_,save)=>{for(int b=0;b<save.HousingBanks.Length;b++)save.HousingBanks[b].cash-=200000000;})){
                int waited=0,start=0;
                for(int day=1;day<=75&&start==0;day++){
                    bool broke=sim.Book.Lendable==0;
                    sim.Step();
                    if(sim.Tiles[lot].condition.daysLeft==0){if(broke&&day>UpgradeJob.RepairQuotes)waited++;continue;}
                    Check(!broke,"The repair started without credit");
                    start=day;
                }
                Check(waited>0&&start>0,$"The owner waited {waited} days for credit and started on day {start}");
            }
        }

        // Shops and works stand on a street where nobody lives.
        static void Lonely(){
            var map=new Tile[n*n];
            for(int x=2;x<n-2;x++)map[8*n+x].kind=Kind.Road;
            map[9*n+3].kind=Kind.Power;map[9*n+4].kind=Kind.Water;
            for(int x=20;x<26;x++)map[7*n+x]=new Tile{kind=x%2==0?Kind.Shops:Kind.Offices,level=3};
            int lot=7*n+30;map[lot]=new Tile{kind=Kind.Shops};map[lot+1]=new Tile{kind=Kind.Offices};
            // One of the open offices burns on the first day. Nobody works there,
            // so its books never show a loss that a repair would end.
            int burnt=7*n+21,judged=0;
            map[burnt].condition.fireCall=1;
            using var sim=new CitySim(map,n,new CityState{Day=1,Money=1000000,civic=new CivicLife{fireDay=1,fireLot=burnt,engine=-1,hydrant=true}});
            for(int day=0;day<60;day++){
                sim.Step();
                var c=sim.Tiles[burnt].condition;
                Check(c.damage>0&&c.daysLeft==0,"The owner repaired an idle office on day "+day);
                if(UpgradeCase.SinceFire(sim.Report(burnt),1,sim.State.Day+1,out _)){judged++;Check(!sim.RepairFor(burnt,sim.Report(burnt)).Pays,"The repair of an idle office pays");}
                if(day==59)Check(judged>=20,"The office had books for only "+judged+" days");
                foreach(int at in new[]{lot,lot+1}){
                    Check(sim.Tiles[at].level==0,"A firm opened without staff on day "+day);
                    var said=sim.WaitingOn(at,out _);
                    Check(said is Permit.Staff or Permit.Demand,"The inspector says "+said+" where nobody lives");
                }
            }
        }
    }
}
#endif
