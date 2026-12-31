#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Haven
{
    // Two years in a small town. Firms fail and others replace them, good ones
    // grow into chains, and a new rival takes customers.
    // Unity -batchmode -quit -projectPath . -executeMethod Haven.FirmChecks.Run
    public static class FirmChecks
    {
        const int n=64;
        static void Check(bool ok,string detail){
            if(!ok)throw new InvalidOperationException("Firm check failed. "+detail);
        }
        static CitySim Load(CitySim from,Action<CityState> change=null){
            var save=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(from.CaptureState()));
            change?.Invoke(save);
            return new CitySim((Tile[])from.Tiles.Clone(),n,save);
        }
        static IEnumerable<Operations> Reports(CitySim sim){
            for(int i=0;i<sim.BuildingCount;i++){
                var r=sim.Report(sim.BuildingId(i));
                if(Catalog.Business(r.Kind))yield return r;
            }
        }
        static string Books(CitySim sim)=>sim.State.Money+" "+sim.Stats.Population+"\n"+string.Join("\n",Reports(sim).Select(r=>
            $"{r.Lot} {sim.Business(r.Lot).Name} {r.Home} {r.Since} {r.Opened} {r.Former} {r.Lease} {r.Capital} {r.ClosedUntil} {r.Share} {r.ShareBefore} {r.Weekly} {r.Past} {r.Older}"))+
            "\n"+JsonUtility.ToJson(new CityState{ClosedFirms=sim.State.ClosedFirms,FirmStory=sim.State.FirmStory});
        static void Same(CitySim a,CitySim b,string what){
            string[] x=Books(a).Split('\n'),y=Books(b).Split('\n');
            for(int i=0;i<Math.Max(x.Length,y.Length);i++)
                Check(i<x.Length&&i<y.Length&&x[i]==y[i],what+" on day "+a.State.Day+"\n"+(i<x.Length?x[i]:"-")+"\n"+(i<y.Length?y[i]:"-"));
        }

        public static void Run(){
            Names();Rival();
            var clock=System.Diagnostics.Stopwatch.StartNew();
            using var town=new CitySim(NewBuildingChecks.Plots(),n,new CityState{Money=50000000});
            CitySim twin=null;
            try{
                // Drain some firms' cash, as a bad year would. Everything after
                // that is up to the town.
                var failed=new Dictionary<int,(string name,int day)>();
                int replaced=0,trades=0;long wait=0;
                for(int day=1;day<=720;day++){
                    if(day==200){
                        int cut=0;
                        using var weak=Load(town,s=>{
                            for(int i=0;i<s.Businesses.Length&&cut<6;i+=9)if(Catalog.Business(s.Businesses[i].Kind)&&s.Businesses[i].ClosedUntil==0){s.Businesses[i].Capital=-200000;cut++;}
                        });
                        Check(cut==6,cut+" firms to drain");
                        twin=Load(weak);
                        Replay(twin,failed,ref replaced,ref trades,ref wait);
                        break;
                    }
                    town.Step();
                }
                var firms=twin.Firms();
                int chains=firms.Count(f=>f.Sites>1),largest=firms.Max(f=>f.Sites);
                Check(replaced>=3,replaced+" of "+failed.Count+" failed firms replaced");
                Check(trades>0,"Every replacement has the same trade");
                Check(chains>0&&largest<=12,chains+" chains, the largest with "+largest+" addresses");
                Check(twin.State.ClosedFirms?.Length>=failed.Count,"Closures on record");
                foreach(var f in firms.Where(f=>f.Sites>1)){
                    var sites=new List<int>();twin.Branches(f.Lot,sites);
                    Check(sites.Count==f.Sites&&sites.Select(id=>twin.Business(id).Name).Distinct().Count()==1,"A chain shares its name");
                }
                Trouble(twin,firms.First(f=>f.Sites>1).Lot);
                Port();
                Debug.Log($"Firm checks passed. {failed.Count} firms failed, {replaced} replaced after {wait/Math.Max(1,replaced)} days on average, {trades} by another trade. {chains} chains of {firms.Count} firms, the largest has {largest} addresses. {clock.Elapsed.TotalSeconds:F0} s.");
            }finally{twin?.Dispose();}
        }

        // The same town twice, one of them saved and loaded on the way.
        static void Replay(CitySim twin,Dictionary<int,(string name,int day)> failed,ref int replaced,ref int trades,ref long wait){
            var trade=new Dictionary<int,string>();
            var other=Load(twin);
            try{for(int day=200;day<720;day++){
                var cash=Reports(twin).ToDictionary(r=>r.Lot,r=>r);
                twin.Step();other.Step();
                Check(twin.State.Day==day,"The town is on day "+twin.State.Day);
                if(day%60==20)Same(twin,other,"Two runs differ");
                if(day==310||day==517)Reload(twin);
                foreach(var r in Reports(twin)){
                    var firm=twin.Business(r.Lot);
                    if(r.Bankrupt){
                        Check(firm.State==FirmState.ToLet&&(r.Crew.Hired==0||r.FailedDay==day),"A closed firm keeps its team");
                        if(!failed.ContainsKey(r.Lot)){failed[r.Lot]=(firm.Name,day);trade[r.Lot]=firm.Trade;}
                        continue;
                    }
                    if(cash.TryGetValue(r.Lot,out var before)&&before.SameFirm(r)&&!before.Bankrupt)continue;
                    if(failed.TryGetValue(r.Lot,out var old)&&r.Opened==day){
                        Check(firm.Name!=old.name&&r.Former!=0,"The failed firm came back, "+old.name);
                        replaced++;wait+=day-old.day;if(firm.Trade!=trade[r.Lot])trades++;
                        failed.Remove(r.Lot);failed[-1-r.Lot]=old;
                    }
                    if(!r.Branch||r.Opened!=day)continue;
                    // The branch opened with cash that came from the chain.
                    var payer=Reports(twin).FirstOrDefault(p=>p.SameFirm(r)&&p.Recall(0)==(day,FirmEvent.OpenedBranch,0));
                    Check(payer.Lot!=r.Lot&&payer.Home!=0,"The chain paid for its branch");
                    // Owners took their share that morning if it was a review day.
                    var was=cash[payer.Lot];was.Rent=payer.Rent;
                    if(day%CitySim.ReviewEvery==0)was.Capital-=was.Drawings;
                    Check(was.Capital+was.Today.Profit-payer.Capital==r.Capital,"The chain paid "+(was.Capital+was.Today.Profit-payer.Capital)+" for a branch with "+r.Capital);
                }
            }}finally{other.Dispose();}
        }

        // A reloaded town has the same books, and three weeks later the same
        // firms and branches.
        static void Reload(CitySim town){
            using var one=Load(town);
            Same(town,one,"A reload changes a firm");
            for(int day=0;day<9;day++)one.Step();
            using var two=Load(one);
            for(int day=0;day<21;day++){one.Step();two.Step();}
            string List(CitySim sim)=>string.Join("\n",Reports(sim).Select(r=>r.Lot+" "+sim.Business(r.Lot).Name+" "+r.Opened+" "+r.Lease+" "+r.ClosedUntil));
            Check(List(one)==List(two),"The firms differ three weeks after a reload");
        }

        // A chain short of cash gives up the address that loses most per post.
        static void Trouble(CitySim town,int lot){
            var sites=new List<int>();town.Branches(lot,sites);
            int weak=sites[sites.Count-1],poor=sites[0];
            using var sim=Load(town,s=>{
                for(int i=0;i<s.Businesses.Length;i++){
                    ref var r=ref s.Businesses[i];
                    if(!sites.Contains(r.Lot))continue;
                    r.LossWeeks=3;r.Weekly=-(r.Lot==weak?90:10)*Math.Max(1,r.Crew.Positions);r.Capital=r.Lot==poor?1:5000;
                }
            });
            sim.Retreat(sites,sim.State.Day);
            Check(sites.All(id=>sim.Report(id).Bankrupt==(id==weak))&&sim.Report(poor).Capital==5001&&sim.Report(weak).Capital==0,"The chain kept its weakest branch");
        }

        // Port Azure left alone for two years, as a player finds it. Rivals must
        // press each other hard enough to see, and not close whole streets.
        static void Port(){
            using var sim=new CitySim(Bay.Generate(true),Grid.N,null);
            var closed=new Dictionary<int,int>();
            var shut=new HashSet<int>();
            int quarter=0,chains=0,most=0;
            for(int day=1;day<=720;day++){
                sim.Step();
                foreach(var r in Reports(sim)){
                    if(!r.Bankrupt)shut.Remove(r.Lot);
                    else if(shut.Add(r.Lot)){closed[r.Lot]=closed.TryGetValue(r.Lot,out int before)?before+1:1;quarter++;}
                }
                if(day%90!=0)continue;
                Check(quarter*20<=Reports(sim).Count(),quarter+" closures in Port Azure in the quarter to day "+day);
                most=Math.Max(most,quarter);quarter=0;
                chains=Math.Max(chains,sim.Firms().Count(f=>f.Sites>1));
            }
            var open=Reports(sim).Where(r=>!r.Bankrupt).ToList();
            string Shown(int share)=>(share/1000f).ToString(share<10000?"0.0":"0");
            int moved=open.Count(r=>r.ShareBefore>0&&Shown(r.Share)!=Shown(r.ShareBefore)),trouble=open.Count(r=>r.Losing);
            string found=$"Port Azure closed {closed.Values.Sum()} firms at {closed.Count} addresses, at most {most} a quarter. {chains} chains, {trouble} of {open.Count} firms in trouble, {moved} market shares moved";
            Check(closed.Count>=5&&closed.Values.Max()<=2,"Closures sit at a few addresses. "+found);
            Check(chains>0&&trouble>=3&&moved>=10,"Nobody competes. "+found);
            foreach(var r in open.Where(r=>r.Kind==Kind.Shops&&FirmNames.Large(sim.Tiles[r.Lot],r.Crew.Positions)))
                Check(r.Since<0,sim.Business(r.Lot).Trade+" with "+r.Crew.Hired+" staff");
            Debug.Log("Firm "+found);
        }

        static void Names(){
            var seen=new HashSet<string>();
            var shop=new Tile{kind=Kind.Shops,level=1};
            for(int i=0;i<2000;i++){
                int brand=FirmNames.Brand(i*13,1+i%700);
                string name=FirmNames.Shop(brand);seen.Add(name);
                Check(brand>=FirmNames.Fresh&&BuildingNames.Sign(name)?.Length<=20,"Sign for "+name);
                shop.brand=brand;
                Check(BuildingNames.Title(shop,7)==name&&Lot.TradeName(shop,7)==BuildingNames.Sign(name),"Title and sign agree on "+name);
            }
            Check(FirmNames.Counted,"Word lists changed length");
            Check(seen.Count>600,seen.Count+" shop names");
            // The first firm at an address keeps the name its sign always had.
            shop.brand=FirmNames.Brand(20*Grid.N+20,0);
            Check(BuildingNames.Title(shop,Grid.StyleSeed(20,20))==FirmNames.Shop(Grid.StyleSeed(20,20)),"First shop");
        }

        // One street with shops, before and after a rival opens next door.
        static void Rival(){
            var map=NewBuildingChecks.Plots();
            using var sim=new CitySim(map,n,new CityState{Money=50000000});
            for(int day=0;day<140;day++)sim.Step();
            var shop=Reports(sim).Where(r=>r.Kind==Kind.Shops&&!r.Bankrupt).OrderByDescending(r=>r.Share).First();
            int zone=sim.NeighborhoodOf(shop.Lot);
            int bare=Enumerable.Range(0,n*n).First(id=>sim.NeighborhoodOf(id)==zone&&sim.Tiles[id].kind==Kind.Homes&&sim.Tiles[id].connected&&sim.Tiles[id].level>0&&sim.Tiles[id].build==0);
            using var with=Load(sim);
            with.Tiles[bare]=new Tile{kind=Kind.Shops,level=2};with.Refresh();
            for(int day=0;day<21;day++){sim.Step();with.Step();}
            var alone=sim.Report(shop.Lot);var pressed=with.Report(shop.Lot);var rival=with.Report(bare);
            Check(rival.Demand>0&&pressed.Demand<alone.Demand&&pressed.Share<alone.Share,
                $"A rival took nothing. Orders {alone.Demand} to {pressed.Demand}, share {alone.Share} to {pressed.Share}, rival {rival.Demand}");
            Debug.Log($"Firm rival: orders {alone.Demand} to {pressed.Demand}, share {alone.Share/1000f:F1}% to {pressed.Share/1000f:F1}%, rival {rival.Share/1000f:F1}%");
            // A save from before firms had names.
            using var old=Load(sim,s=>{
                for(int i=0;i<s.Businesses.Length;i++){
                    ref var r=ref s.Businesses[i];
                    r.Home=r.Since=r.Opened=r.Former=r.Lease=0;r.Past=r.Older=default;
                }
            });
            var first=old.Business(shop.Lot);
            Check(first.Name==sim.Business(shop.Lot).Name&&first.Age==-1,"An old save names its firms");
            for(int day=0;day<30;day++)old.Step();
        }
    }
}
#endif
