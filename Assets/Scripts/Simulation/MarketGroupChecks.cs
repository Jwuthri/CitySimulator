#if UNITY_EDITOR
using System;
using Unity.Collections;
using UnityEngine;

namespace Haven
{
    public static class MarketGroupChecks
    {
        static void Check(bool ok,string detail){
            if(!ok)throw new InvalidOperationException("Market group check failed. "+detail);
        }
        public static void Run(){
            using var accounts=new NativeArray<Household>(8,Allocator.Temp);
            using var prior=new NativeList<MarketGroup>(Allocator.Temp);
            using var next=new NativeList<MarketGroup>(Allocator.Temp);
            var job=new MarketGroupJob{Accounts=accounts,Previous=prior,Next=next,Count=accounts.Length};
            void Pay(int income){
                for(int i=0;i<job.Count;i++)
                    job.Accounts[i]=new Household{Home=i<6?9:10,FirstSlot=i%6*3,Members=3,
                        Trend=new EarningsHistory{members=(uint)(i+1)},Income=income,Housing=1500,Essentials=1500};
            }
            Pay(1800);
            job.Execute();
            Check(next.Length==3 && next[0].Members==12 && next[1].Members==6 && next[2].Home==10,
                "Whole households, residual group and property boundary");
            var low=next[0];
            prior.Add(low);
            Pay(12000);job.Execute();
            Check(next[0].Strength==low.Strength && next[0].Spending>low.Spending,"Orders before mobility");
            job.Settlement=true;job.Execute();
            Check(next[0].Strength==low.Strength+12,"Bounded mobility after settlement");
            prior.Clear();job.Execute();
            var high=next[0];
            Check(low.Band==0 && high.Band==2,"Disposable income bands");
            Network Scenario(MarketGroup group){
                var net=new Network();
                net.AddHomes(new Tile{kind=Kind.Homes,people=120});
                net.AddJobs(new Tile{kind=Kind.Shops},34);
                net.AddJobs(new Tile{kind=Kind.Offices},12);
                for(int i=0;i<10;i++)net.Groups.Include(group);
                net.Demand=net.Measure(new CityState().Rates);
                return net;
            }
            var weak=Scenario(low);var strong=Scenario(high);
            var lot=new Tile{kind=Kind.Homes,income=3,level=1,value=90};
            Check(strong.Demand.Homes.z>weak.Demand.Homes.z && strong.Demand.Homes.x<weak.Demand.Homes.x &&
                strong.Demand.Shops.y>weak.Demand.Shops.y && strong.Demand.Offices.y>weak.Demand.Offices.y,
                "Housing affordability and premium services");
            bool changed=false;
            for(int i=0;i<100;i++){
                var site=new Site{Retail=i};
                DevelopmentJob.DensityInputs(lot,DevelopmentJob.GrowthActivity(lot,site,weak),1,out int a,out _);
                DevelopmentJob.DensityInputs(lot,DevelopmentJob.GrowthActivity(lot,site,strong),1,out int b,out _);
                if(a<b){changed=true;break;}
            }
            Check(changed,"Group support changes feasible floors");
            Replay();
        }

        static void Replay(){
            const int n=16,home=7*n+4,shop=home+1,second=home+6;
            var map=new Tile[n*n];
            for(int x=2;x<14;x++)if(x!=8)map[n*8+x].kind=Kind.Road;
            map[home]=map[second]=new Tile{kind=Kind.Homes,people=36,level=4,mapped=true};
            map[shop]=map[second+1]=new Tile{kind=Kind.Shops,income=3,level=2,mapped=true};
            foreach(int address in new[]{home,second}){
                map[address+2*n].kind=Kind.Power;
                map[address+2*n+1].kind=Kind.Water;
            }
            using var city=new CitySim(map,n,new CityState{Day=29,InheritedPower=1000,InheritedWater=1000});
            city.Step();
            var saved=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(city.CaptureState()));
            var groups=city.Stats.Groups;
            Check(groups.People==72 && groups.Count==6 && saved.Markets.Length==groups.Count,"Opening roster totals");
            Check(city.ZoneFor(home)==city.ZoneFor(second) && city.ZoneAt(city.ZoneFor(home)).People==72,"One municipal zone");
            int errands=0;
            for(int i=0;city.TryScheduled(i,out var c,out _);i++)if(c.Shopping.Valid)errands++;
            Check(errands<=groups.Count,"One shopping delegate per group");
            using var replay=new CitySim((Tile[])map.Clone(),n,saved);
            Check(city.Stats.Demand.Equals(replay.Stats.Demand) && groups.Equals(replay.Stats.Groups),"Save and reload");
            city.Step();replay.QueueDay();replay.FinishDay();
            Check(city.Stats.Groups.Equals(replay.Stats.Groups) && city.Stats.Demand.Equals(replay.Stats.Demand),
                "Monthly replay across background and synchronous days");
            // Imported properties share a municipal grid. Switch to ordinary
            // lots to exercise the two disconnected local road networks.
            map=(Tile[])city.Tiles.Clone();
            foreach(int address in new[]{home,second}){
                map[address].mapped=map[address+1].mapped=false;
                map[address].design=2;
            }
            var state=city.CaptureState();
            for(int i=0;i<state.Markets.Length;i++){
                if(state.Markets[i].Home!=home)continue;
                state.Markets[i].Strength=0;state.Markets[i].Spending=70;
            }
            // Loading keeps the results in the save. Clear them to count the
            // orders of these edited groups.
            for(int i=0;i<state.Businesses.Length;i++)state.Businesses[i].Today=default;
            using var poor=new CitySim((Tile[])map.Clone(),n,state);
            for(int i=0;i<state.Markets.Length;i++){
                if(state.Markets[i].Home!=home)continue;
                state.Markets[i].Strength=100;state.Markets[i].Spending=130;
            }
            using var rich=new CitySim((Tile[])map.Clone(),n,state);
            // Loading keeps the day's sales. Count them again.
            poor.Refresh();rich.Refresh();
            Check(rich.Report(shop).Demand>poor.Report(shop).Demand &&
                rich.Report(second+1).Demand==poor.Report(second+1).Demand,"Isolated district orders");
            // The missing street tile splits the local map into two networks.
            int near=rich.ZoneFor(home),far=rich.ZoneFor(second);
            Check(rich.ZoneCount==2 && near!=far && rich.ZoneAt(near).People==36 && rich.ZoneFor(shop)==near &&
                rich.ZoneMinutes(near,near)>0 && rich.ZoneMinutes(near,far)==0,"Zones follow street networks");
            int orders=rich.Report(shop).Demand;
            rich.Tiles[home]=default;rich.Refresh();
            Check(rich.Stats.Groups.People==36,"Removed homes stop ordering");
            Debug.Log($"Market group checks passed. {groups.Count} groups, {groups.People} residents, {errands} errands, orders {poor.Report(shop).Demand} vs {orders}, mobility, growth, isolation and replay.");
        }
    }
}
#endif
