#if UNITY_EDITOR
using System;
using System.Linq;
using System.Collections.Generic;
using Unity.Jobs.LowLevel.Unsafe;
using UnityEngine;

namespace Haven
{
    // Neighborhoods on one street, far enough apart to have their own economy.
    public static class ZoneGrowthChecks
    {
        const int n=128,Road=8;
        static void Check(bool ok,string detail){
            if(!ok)throw new InvalidOperationException("Zone growth check failed. "+detail);
        }

        public static void Run(){
            Economy();
            Demand();
            Transit();
            Upgrades();
            PassOn();
            Expansion();
            Closures();
            Reloads();
            Debug.Log("Zone growth checks passed. Neighborhood totals add up, reach follows the streets, demand is split without changing its total, "+
                "builders prefer the busy neighborhood, a transit line raises land value, demand and the return on new floors while it runs, builders take the works that pay best and leave protected buildings alone, full neighborhoods pass their demand on, firms add only posts they can fill and sell from, empty premises wait for staff and customers, shrink when firms keep failing there and reopen after a passing trouble, inspectors and forecasts agree with the daily pass, and reloads and repeated runs agree.");
        }

        static int At(int x,int side=-1)=>(Road+side)*n+x;
        // Homes and work at the left end, homes without work at the right end.
        static Tile[] Town(int gap=-1){
            var map=new Tile[n*n];
            for(int x=2;x<n-2;x++)if(x!=gap)map[Road*n+x].kind=Kind.Road;
            foreach(int x in new[]{4,100}){
                map[At(x,1)].kind=Kind.Power;map[At(x+1,1)].kind=Kind.Water;
            }
            for(int x=16;x<24;x++)map[At(x)]=new Tile{kind=Kind.Homes,level=3,people=40};
            for(int x=24;x<30;x++)map[At(x)]=new Tile{kind=x<27?Kind.Shops:Kind.Industry,level=3};
            for(int x=112;x<120;x++)map[At(x)]=new Tile{kind=Kind.Homes,level=3,people=40};
            return map;
        }
        static ZoneEconomy Around(CitySim sim,int lot)=>sim.EconomyAt(sim.ZoneFor(lot));

        static void Economy(){
            using var sim=new CitySim(Town(),n);
            for(int day=0;day<35;day++)sim.Step();
            sim.Refresh();Totals(sim); // Settle last night, then compare with the census.
            var busy=Around(sim,At(16));var quiet=Around(sim,At(112));
            Check(busy.ReachJobs>quiet.ReachJobs&&quiet.ReachJobs>0,"Homes next to work reach more of it "+busy.ReachJobs+" "+quiet.ReachJobs);
            Check(busy.Profit.x+busy.Profit.y!=0&&quiet.Profit.x==0&&quiet.Crews.x==0,"Profit belongs to the zone that earned it");

            // A reload and a second run see the same neighborhoods, on any number of threads.
            using var loaded=new CitySim((Tile[])sim.Tiles.Clone(),n,JsonUtility.FromJson<CityState>(JsonUtility.ToJson(sim.CaptureState())));
            int workers=JobsUtility.JobWorkerCount;
            JobsUtility.JobWorkerCount=0;
            try{loaded.Step();}finally{JobsUtility.JobWorkerCount=workers;}
            sim.Step();
            Same(sim,loaded,"the day after a reload");

            // Cutting the street leaves the far homes nothing to reach.
            using var cut=new CitySim(Town(64),n);
            int before=quiet.ReachJobs;quiet=Around(cut,At(112));
            Check(quiet.ReachJobs<before&&quiet.ReachJobs<=quiet.Posts+Around(cut,At(100,1)).Posts&&Around(cut,At(16)).ReachJobs>0,"A cut street still reaches work "+quiet.ReachJobs+" "+before);
        }

        // The same plots for sale beside the shops and at the far end of the
        // street. Work is at the high addresses, so map order favors the far end.
        static void Demand(){
            var map=Town();
            for(int k=0;k<14;k++)foreach(int x in new[]{33+k,97+k})
                if(map[At(x)].kind==Kind.Empty)map[At(x)]=new Tile{kind=Kind.Homes};
            for(int row=0;row<n;row++)Array.Reverse(map,row*n,n);
            using var sim=new CitySim(map,n);
            for(int day=0;day<20;day++)sim.Step();
            sim.Refresh();
            int near=sim.ShareAt(At(94),sim.Tiles[At(94)].group).Homes.y,far=sim.ShareAt(At(30),sim.Tiles[At(30)].group).Homes.y;
            Check(near>far,"Homes near work are wanted more "+near+" "+far);
            Adds(sim);Agrees(sim);
            using var loaded=new CitySim((Tile[])sim.Tiles.Clone(),n,JsonUtility.FromJson<CityState>(JsonUtility.ToJson(sim.CaptureState())));
            for(int day=0;day<40;day++){sim.Step();loaded.Step();}
            Same(sim,loaded,"forty days after a reload");
            for(int lot=0;lot<n*n;lot++){
                var a=sim.Tiles[lot];var b=loaded.Tiles[lot];
                Check(a.level==b.level&&a.build==b.build&&a.people==b.people&&sim.Openings(lot)==loaded.Openings(lot),"Building differs at "+lot+" after a reload");
            }
            int busy=0,quiet=0;
            for(int x=81;x<95;x++)if(sim.Tiles[At(x)].level>0)busy++;
            for(int x=17;x<31;x++)if(sim.Tiles[At(x)].level>0)quiet++;
            Debug.Log($"Zone growth near work {busy}, far {quiet}, shares {near} {far}");
            Check(busy>quiet,"Builders start near work first "+busy+" "+quiet);
        }

        // The same crowded town twice, with plots for sale beside the homes far
        // from work. One gets a metro line, then loses it again.
        static void Transit(){
            const int side=ZoneTripChecks.N,row=(ZoneTripChecks.Street-1)*side,home=row+12;
            void Plots(Tile[] t){for(int x=26;x<34;x++)if(t[row+x].kind==Kind.Empty)t[row+x]=new Tile{kind=Kind.Homes};t[home].level=2;t[home].people=20;}
            using var plain=ZoneTripChecks.Corridor(false,Plots);
            using var served=ZoneTripChecks.Corridor(false,Plots);
            (int value,int reach,int wanted,int gain) Look(CitySim sim){
                sim.Refresh();
                return (sim.Tiles[home].value,sim.EconomyAt(sim.ZoneFor(home)).ReachJobs,sim.ShareAt(home,sim.Tiles[home].group).Homes.y,sim.UpgradeFor(home,60).Return);
            }
            var before=Look(plain);
            using var metro=ZoneTripChecks.Line(served);
            var after=Look(served);
            Check(after.reach>before.reach&&after.value>before.value&&after.wanted>before.wanted&&after.gain>before.gain,"A new line leaves the homes it serves unchanged "+before+" "+after);
            foreach(int stop in (int[])metro.Lines[0].stops.Clone())Check(metro.Remove(0,stop)==null,"The line cannot be closed");
            var closed=Look(served);
            Check(closed==before,"Closing the line does not undo its effect "+before+" "+closed);
            // Without the street they lose the far jobs. It is also quieter, so compare the part work adds.
            using var cut=ZoneTripChecks.Corridor(false,t=>{Plots(t);t[ZoneTripChecks.Street*side+50]=default;});
            int whole=Around(plain,home).WorkValue,left=Around(cut,home).WorkValue;
            Check(left<whole,"A cut street keeps the value of the jobs beyond it "+left+" "+whole);
        }

        // Save every evening and live the next day twice. Then let one of two
        // equal cities look through the housing market every day.
        static void Reloads(){
            using var sim=new CitySim(Bay.Generate(true),Grid.N);
            CitySim Load()=>new CitySim((Tile[])sim.Tiles.Clone(),Grid.N,JsonUtility.FromJson<CityState>(JsonUtility.ToJson(sim.CaptureState())));
            string Books(CitySim c){var s=c.CaptureState();return s.Money+s.HousingTitles+string.Join("",s.Accounts.Select(r=>JsonUtility.ToJson(r)))+
                string.Join("",s.Businesses.Select(r=>JsonUtility.ToJson(r)))+string.Join("",s.Citizens.Select(r=>JsonUtility.ToJson(r)));}
            while(sim.State.Day<50)sim.Step();
            using var watched=Load();
            int held=0;
            for(int k=0;k<40;k++){
                using var loaded=k<12?Load():null;
                watched.Homes.BusyFlat(0);held=Math.Max(held,watched.Book.promised.Count);
                sim.Step();loaded?.Step();watched.Step();
                Check(loaded==null||Books(sim)==Books(loaded),$"Day {sim.State.Day} differs after a reload");
                if(k%8==7)Check(Books(sim)==Books(watched),$"Looking at the market changed day {sim.State.Day}");
            }
            Check(held>0,"No flat was under contract");
        }
        static int Levels(CitySim sim,int from,int to){int sum=0;for(int x=from;x<to;x++)sum+=sim.Tiles[At(x)].level;return sum;}

        // The same busy town with cheap and with dear credit. Two of its homes
        // are protected.
        static void Upgrades(){
            CitySim Build(int rate){
                var map=Town();
                for(int x=16;x<24;x++){map[At(x)].level=1;map[At(x)].people=8;if(x%2==0)map[At(x,1)]=new Tile{kind=Kind.Shops,level=2};}
                for(int x=27;x<30;x++)map[At(x)].level=1;
                // Everyone lives within walking distance of the work.
                for(int x=112;x<120;x++){map[At(x-72)]=map[At(x)];map[At(x)]=default;}
                for(int x=32;x<40;x+=2)map[At(x,1)]=new Tile{kind=x<36?Kind.School:Kind.Clinic};
                map[At(21)].protectedSite=true;map[At(22)].district.historic=true;
                return new CitySim(map,n,new CityState{Money=1000000,HousingRate=rate});
            }
            using var cheap=Build(300);using var dear=Build(1500);
            CitySim loaded=null;int lent=0,spared=0;
            try{
                for(int day=0;day<60;day++){
                    if(day==25)loaded=new CitySim((Tile[])cheap.Tiles.Clone(),n,JsonUtility.FromJson<CityState>(JsonUtility.ToJson(cheap.CaptureState())));
                    loaded?.Step();
                    // The bank rate is reviewed after a month.
                    if(day==28){lent=Levels(cheap,16,24);spared=Levels(dear,16,24);}
                    foreach(var sim in new[]{cheap,dear}){
                        var old=new (int level,int gain)[n*n];int best=0;
                        for(int lot=0;lot<n*n;lot++){
                            if(!Grid.Zoned(sim.Tiles[lot].kind)||sim.Tiles[lot].level==0)continue;
                            bool ready=sim.NextLevel(lot,out int demand)==Growth.Eligible;
                            old[lot]=(sim.Tiles[lot].level,sim.UpgradeFor(lot,demand).Return);
                            if(ready)best=Math.Max(best,old[lot].gain);
                        }
                        sim.Step();
                        int done=0,first=0,least=9999;
                        for(int lot=0;lot<n*n;lot++)if(old[lot].level>0&&sim.Tiles[lot].level>old[lot].level){
                            done++;first=Math.Max(first,old[lot].gain);least=Math.Min(least,old[lot].gain);
                        }
                        // Demand moves a little overnight.
                        if(done>0)Check(least>=95&&first>=best-10,$"Builders chose works that return {least} to {first}, not {best}");
                        Check(done<=UpgradeJob.Crews(UpgradeJob.Local(sim.Stats.Population),170),"More works than builders "+done);
                    }
                }
                for(int lot=0;lot<n*n;lot++)Check(loaded.Tiles[lot].level==cheap.Tiles[lot].level&&loaded.Tiles[lot].people==cheap.Tiles[lot].people,"Works differ at "+lot+" after a reload");
            }finally{loaded?.Dispose();}
            Debug.Log($"Zone growth upgrades cheap {lent} dear {spared}, firms {Levels(cheap,24,30)} {Levels(dear,24,30)}");
            Check(lent>spared&&spared==8,"Homes grew although the rent cannot repay dear credit "+lent+" "+spared);
            Check(cheap.Tiles[At(21)].level==1&&cheap.Tiles[At(22)].level==1,"A protected building grew");
        }

        // Homes near work are wanted most, but nothing can be built there. The
        // plots at the far end get the demand they cannot use.
        static void PassOn(){
            CitySim Build(bool room){
                var map=Town();
                for(int x=97;x<111;x++)if(map[At(x)].kind==Kind.Empty)map[At(x)]=new Tile{kind=Kind.Homes};
                if(room)for(int x=33;x<47;x++)map[At(x)]=new Tile{kind=Kind.Homes};
                return new CitySim(map,n);
            }
            using var full=Build(false);using var open=Build(true);
            foreach(var sim in new[]{full,open}){sim.Refresh();sim.Refresh();Adds(sim);}
            int far=At(105),near=At(16);
            int Want(CitySim sim)=>sim.DemandAt(far,sim.Tiles[far].group,sim.Tiles[far]);
            int whole=full.NetworkAt(full.Tiles[far].group).Demand.For(full.Tiles[far]);
            Check(full.ShareAt(near,full.Tiles[near].group).Homes.y>full.ShareAt(far,full.Tiles[far].group).Homes.y,"Work no longer attracts homes");
            Check(Want(full)>=whole&&Want(full)>Want(open),"A full neighborhood keeps demand it cannot use "+Want(full)+" "+Want(open)+" of "+whole);
        }

        // One full office that turns orders away, then the same with one thing missing.
        static void Expansion(){
            var lot=new Tile{kind=Kind.Offices,level=2,build=0};
            int posts=Catalog.JobCapacity(lot);
            var firm=new Operations{Kind=Kind.Offices};
            firm.Crew.Positions=firm.Crew.Hired=posts;firm.Crew.Output=100*posts;
            firm.LastMonth=new OperatingTotals{Days=30,Profit=30L*40*posts,Missed=30*18*posts};
            var zone=new ZoneEconomy{ReachJobs=2000,ReachSeekers=400,ReachOpenings=20};
            int Gain(Operations f,ZoneEconomy z)=>UpgradeCase.Of(1,lot,default,f,z,60,300,400).Return;
            int good=Gain(firm,zone);
            var calm=firm;calm.LastMonth.Missed=0;
            var shortStaffed=firm;shortStaffed.Crew.Hired=posts*7/10;shortStaffed.Crew.Output=70*posts;
            var tight=zone;tight.ReachSeekers=20;tight.ReachOpenings=400;
            Check(good>=100,"A full, profitable office with orders to spare does not grow "+good);
            Check(Gain(calm,zone)==0,"An office grows without more orders");
            Check(Gain(firm,tight)<100&&Gain(shortStaffed,tight)==0,"An office grows without anyone to hire "+Gain(firm,tight)+" "+Gain(shortStaffed,tight));
        }

        // A busy shop and a lonely one both run out of money. Then the busy one
        // fails again within the year.
        static void Closures(){
            CitySim Load(CitySim from,params int[] broke){
                var save=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(from.CaptureState()));
                foreach(int lot in broke)save.Businesses[Array.FindIndex(save.Businesses,r=>r.Lot==lot)].Capital=-10000000;
                return new CitySim((Tile[])from.Tiles.Clone(),n,save);
            }
            int busy=At(25),lonely=At(60);
            var map=Town(50);
            for(int x=112;x<120;x++)map[At(x)]=default;
            map[lonely]=new Tile{kind=Kind.Shops,level=2};
            using var start=new CitySim(map,n);
            for(int day=0;day<40;day++)start.Step();
            using var sim=Load(start,busy,lonely);
            sim.Step();
            Check(sim.Report(busy).Bankrupt&&sim.Report(lonely).Bankrupt,"Neither shop failed");
            int back=0,level=sim.Tiles[lonely].level;
            for(int day=0;day<60;day++){
                sim.Step();
                if(back==0&&!sim.Report(busy).Bankrupt)back=day;
                Check(sim.Report(lonely).Bankrupt||sim.Tiles[lonely].level<level,"A shop without staff or customers reopened on day "+day);
            }
            Check(sim.Tiles[busy].condition.damage==0&&sim.Tiles[lonely].condition.damage==0,"A fire interrupted the closures");
            Check(back>0&&back<=21,"A shop near homes and work did not recover "+back);
            using var again=Load(sim,busy);
            CitySim loaded=null;
            try{
                int floors=again.Tiles[busy].level,least=floors,gone=0;
                bool open=false;
                for(int day=0;day<240;day++){
                    if(day==100)loaded=Load(again);
                    again.Step();loaded?.Step();
                    var t=again.Tiles[busy];
                    if(t.level==floors)Check(again.Report(busy).Bankrupt||day==0,"Failing twice in a year changed nothing on day "+day);
                    least=Math.Min(least,t.level);open|=t.level==floors-1&&!again.Report(busy).Bankrupt&&again.Report(busy).Crew.Hired>0;
                    if(again.Tiles[lonely].level<level)gone++;
                }
                Debug.Log($"Zone growth closures reopened after {back} days, second failure left {least} of {floors} levels, lonely shop smaller for {gone} days");
                Check(least<floors&&open,"The smaller shop never opened "+least+" of "+floors);
                Check(gone>0,"The lonely shop never shrank");
                for(int lot=0;lot<n*n;lot++)Check(loaded.Tiles[lot].level==again.Tiles[lot].level&&loaded.Tiles[lot].distress==again.Tiles[lot].distress&&
                    loaded.Report(lot).Capital==again.Report(lot).Capital,"Closures differ at "+lot+" after a reload");
            }finally{loaded?.Dispose();}
        }

        // Every lot's own figure, summed, is the network's figure times its lots.
        static void Adds(CitySim sim){
            var split=new int[4];var whole=new int[4];var lots=new int[4];var able=new int[4];
            for(int j=0;j<sim.BuildingCount;j++){
                int id=sim.BuildingId(j);var t=sim.Tiles[id];
                if(!Grid.Zoned(t.kind)||t.group==0)continue;
                int k=t.kind==Kind.Homes?0:t.kind==Kind.Shops?1:t.kind==Kind.Industry?2:3;
                split[k]+=sim.DemandAt(id,t.group,t);whole[k]+=sim.NetworkAt(t.group).Demand.For(t);lots[k]++;
                if(!ZoneDemand.Full(t))able[k]++;
            }
            // Where nobody can build, what the full buildings cannot use stays unused.
            for(int k=0;k<4;k++)if(able[k]>0)Check(Math.Abs(split[k]-whole[k])<=lots[k],"Demand changed in the split, kind "+k+" "+split[k]+" of "+whole[k]+" over "+lots[k]);
        }
        static void Agrees(CitySim sim){
            int waiting=0;
            for(int j=0;j<sim.BuildingCount;j++){
                int id=sim.BuildingId(j);var t=sim.Tiles[id];
                if(!Grid.Zoned(t.kind)||t.level>0||t.group==0)continue;
                waiting++;
                var said=sim.WaitingOn(id,out int demand);
                Check(demand==sim.DemandAt(id,t.group,t),"The inspector quotes another demand at "+id);
                Check(sim.Replacement(id,id,t.group,t,out int room)==said&&room==sim.Openings(id),"The forecast admits lots in another order at "+id+" "+room+" "+sim.Openings(id));
            }
            Check(waiting>0,"No plot left to compare");
        }

        static void Totals(CitySim sim){
            long residents=0,posts=0,open=0,homes=0;
            for(int z=0;z<sim.ZoneCount;z++){
                var e=sim.EconomyAt(z);
                residents+=e.Residents;posts+=e.Posts;open+=e.Openings;homes+=e.Homes;
            }
            // Neighborhoods also count the posts still under construction.
            for(int j=0;j<sim.BuildingCount;j++){
                var t=sim.Tiles[sim.BuildingId(j)];
                if(t.build>0&&t.level>0&&t.group!=0&&Catalog.Business(t.kind)){posts-=Catalog.JobCapacity(t);open-=Catalog.JobCapacity(t);}
            }
            var s=sim.Stats;
            Check(residents==s.Population&&homes==s.Homes,"Residents and homes "+residents+" "+s.Population+" "+homes+" "+s.Homes);
            Check(posts==s.Labor.Posts&&open==s.Labor.Open,"Posts and openings "+posts+" "+s.Labor.Posts+" "+open+" "+s.Labor.Open);
        }

        static void Same(CitySim a,CitySim b,string when){
            Check(a.ZoneCount==b.ZoneCount,"Zones differ "+when);
            for(int z=0;z<a.ZoneCount;z++)
                Check(a.EconomyAt(z).Equals(b.EconomyAt(z)),"Neighborhood "+z+" differs "+when+"\n"+JsonUtility.ToJson(a.EconomyAt(z))+"\n"+JsonUtility.ToJson(b.EconomyAt(z)));
        }
    }
}
#endif
