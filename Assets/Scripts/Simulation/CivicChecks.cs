#if UNITY_EDITOR
using System;
using UnityEngine;
namespace Haven {
    public static class CivicChecks {
        [Serializable] class FrontList {public FireFront[] items;}
        public static void Verify(){
            void Check(bool ok,string label){if(!ok)throw new InvalidOperationException("Gazette failed "+label);}
            var storefront=new Tile{kind=Kind.Shops,level=5,age=90,connected=true,water=true,power=true,mood=60};
            int posts=Catalog.PhysicalCapacity(storefront);
            storefront.people=posts-1;
            for(int i=1;i<=90;i++)Viability.Advance(ref storefront,50);
            Check(storefront.condition.closed==0,"one vacancy is ordinary turnover");
            storefront.people=posts/2;
            for(int i=91;i<120;i++)Viability.Advance(ref storefront,50);
            Check(storefront.condition.closed==0,"no daily capacity ratchet");
            Viability.Advance(ref storefront,50);
            Check(storefront.condition.closed==posts/2,"fourth month vacancy review");
            storefront.value=90;
            for(int i=0;i<30;i++)Viability.Advance(ref storefront,50);
            Check(storefront.condition.closed==0,"capacity recovery");
            Vector2Int[] ring={new(0,0),new(600,800),new(-800,600)};
            Vector2Int[] side={new(300,400),new(600,800),new(850,200)};
            Check(CitySim.SharedBoundary(ring,side),"partial angled party wall");
            side[0]=new(340,370);
            Check(!CitySim.SharedBoundary(ring,side),"corner contact firebreak");
            var v=new CivicLife{approval=49};
            var census=new CityStats{Population=400,Homes=460,Jobs=240,Happiness=60,Employed=200};
            v.Campaign(0,census);
            census.Happiness=65;v.Election(360,census);
            Check(v.lastVote==57&&v.wins==1&&v.due==720,"kept promise");
            v.Campaign(2,census);v.Election(720,census);
            Check(v.lastVote==39&&v.lost&&v.party!=2&&v.pledge==0,"transfer of power");
            var high=new LocalEconomy();var low=high;
            var good=new MarketReport{Households=100,Units=100,Change=3};
            var poor=new MarketReport{Households=65,Units=100,Burdened=45,Change=-4};
            for(int i=1;i<=5;i++){
                high.Close(i*30,census,good,400,0,100,0);
                low.Close(i*30,census,poor,750,25,100,0);
            }
            Check(high.phase==1&&low.phase==2&&high.Orders>low.Orders&&low.premium<0,"divergent economies");
            low.Close(180,census,good,380,0,100,0);
            for(int i=7;i<14&&low.phase==2;i++)low.Close(i*30,census,good,380,0,100,0);
            Check(low.phase==3,"recovery");
            Check(CitySim.FireSeverity(1,4,true,false)<CitySim.FireSeverity(-1,0,false,false),"water and response");
            var response=new CivicLife{fireDay=1,minutes=5,engine=10,hydrant=true,
                order=new FireOrder{id=1,dispatch=600,arrival=605,lines=2}};
            Check(response.order.OnScene&&response.Suppression(605)==0&&response.Suppression(605.1f)==0,"crew deployment");
            Check(response.Suppression(612)>.45f&&response.Suppression(612)<.55f&&
                response.Suppression(response.FireEnd-.1f)==1,"hose application and pickup");
            var loadedCrew=JsonUtility.FromJson<CivicLife>(JsonUtility.ToJson(response));
            Check(loadedCrew.order.Crew==2&&loadedCrew.Suppression(612)==response.Suppression(612),"reload during suppression");
            int twoLines=response.FireEnd;
            response.hydrant=false;
            Check(response.FireEnd>twoLines,"weak pressure slows knockdown");
            response.hydrant=true;response.order.lines=1;
            Check(response.FireEnd>twoLines,"second hose shortens response");
            response.order.lines=0;response.hydrant=false;
            Check(response.order.Crew==1&&response.FireEnd==625,"legacy dispatch clock");
            using(var city=new CitySim(Bay.Generate(true),Grid.N)){
                Check(city.TryScheduled(0,out var person,out _),"resident");
                city.TrackLine(person);
                city.Step();
                var initial=city.State.civic;
                Check(initial.fireDay==1&&initial.Burning(1,605)&&!initial.Burning(1,599),"fire window");
                Check(initial.population.Length==4&&initial.album.Length>0,"poll and family");
                string opening=JsonUtility.ToJson(initial);
                city.Step();
                var burned=city.Tiles[initial.fireLot];
                Check(burned.condition.damage>0&&burned.condition.Active,"physical damage");
                int concern=CivicLife.FireConcern(burned.condition);
                burned.condition.daysLeft=2;burned.condition.work=1;
                Check(concern>CivicLife.FireConcern(burned.condition),"construction reduces ward penalty");
                Viability.Advance(ref burned,55);Check(burned.condition.damage>0,"work in progress");
                Viability.Advance(ref burned,55);Check(burned.condition.damage==0&&burned.condition.unsafeSpace==0,"full repair");
                var saved=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(city.CaptureState()));
                Check(saved.civic.tracked==person.Id&&Array.Exists(saved.civic.paper,a=>a.location==initial.fireLot+1&&a.title.StartsWith("Fire reported")),"save");
                for(int i=2;i<30;i++)city.Step();
                Check(Array.Exists(city.State.civic.firePenalty,p=>p>0),"ward damage poll");
                Check(JsonUtility.ToJson(initial)==opening&&!ReferenceEquals(initial.paper,city.State.civic.paper),"immutable archive");
            }
            {
                const int n=16,home=n*7+5,host=home+5;
                var map=new Tile[n*n];
                for(int x=1;x<=14;x++)map[8*n+x].kind=Kind.Road;
                map[home+2*n].kind=Kind.Power;
                map[home+1+2*n].kind=Kind.Water;
                for(int i=0;i<3;i++)map[home+i]=new Tile{kind=Kind.Homes,level=2,age=250,people=3};
                map[host]=new Tile{kind=Kind.Homes,level=4,design=1};
                map[home].condition.fireCall=1;
                var seed=new CityState{Day=1,civic=new CivicLife{fireDay=1,fireLot=home,engine=-1,hydrant=true}};
                using var city=new CitySim(map,n,seed);
                using var fast=new CitySim((Tile[])map.Clone(),n,seed);
                Check(!city.AdvanceFire(599)&&city.AdvanceFire(600),"ignition");
                city.Refresh();
                var stays=city.State.evacuees;
                Check(city.State.displacedPeople==3&&stays.Length>0&&stays[0].host==host&&map[host].condition.guestBeds>0,"temporary beds");
                Check(city.TryCitizen(stays[0].lead,out var lead)&&lead.Home==home&&lead.Overnight==host,"resident placement");
                Check(!city.AdvanceFire(614)&&city.AdvanceFire(615)&&!city.AdvanceFire(615),"timed spread");
                city.Refresh();
                var saved=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(city.CaptureState()));
                using var restored=new CitySim((Tile[])map.Clone(),n,saved);
                Check(restored.State.displacedPeople==6&&restored.AdvanceFire(630),"mid-fire reload");
                fast.AdvanceFire(1440);fast.Refresh();
                restored.Refresh();
                Check(fast.State.civic.fronts.Length==3&&fast.State.displacedPeople==9&&
                    JsonUtility.ToJson(new FrontList{items=restored.State.civic.fronts})==JsonUtility.ToJson(new FrontList{items=fast.State.civic.fronts}),"same fire across clock speeds");
                restored.Tiles[home].condition.work=1;restored.Tiles[home].condition.daysLeft=1;
                restored.Refresh();restored.Step();
                Check(restored.TryCitizen(lead.Id,out lead)&&lead.Overnight==home&&restored.State.displacedPeople==6,"return after repair");
            }
            {
                const int n=16,home=n*7+5,work=home+1;
                var map=new Tile[n*n];
                for(int x=1;x<=14;x++)map[8*n+x].kind=Kind.Road;
                map[home+2*n].kind=Kind.Power;map[home+1+2*n].kind=Kind.Water;
                map[home]=new Tile{kind=Kind.Homes,level=4,people=36,mapped=true};
                map[work]=new Tile{kind=Kind.Industry,level=1,mapped=true};
                var people=new CitizenRecord[36];
                for(int i=0;i<people.Length;i++)people[i]=new CitizenRecord{Home=home,Work=work,Id=i+1,Health=95,Leisure=90,BirthDay=-28*360};
                using var city=new CitySim(map,n,new CityState{Day=30,Citizens=people,economy=new LocalEconomy{sampled=30,phase=2,orders=70}});
                int filled=map[work].people;
                city.Step();
                int laid=city.State.layoffs;
                Check(laid>0&&map[work].people==filled-laid&&city.Report(work).redundancies==laid,"real redundancies");
                int seen=0;
                for(int i=0;i<people.Length;i++)if(city.TryScheduled(i,out var c,out _)&&c.Career.LayoffDay==31){
                    seen++;Check(c.SeekingWork&&c.Salary==0&&c.Career.SearchDay==38,"job search delay");
                }
                Check(seen==laid,"worker and firm ledgers agree");
                city.Refresh();Check(city.State.layoffs==laid,"refresh preserves payroll review");
                city.State.economy=new LocalEconomy{sampled=31,phase=0,orders=100};
                city.Step();
                Check(city.State.frozenJobs==0&&city.State.restoredJobs==laid&&map[work].people==filled,"hiring resumes");
                Debug.Log($"Response checks passed. Three fire fronts, nine evacuees, {laid} layoffs and {filled} positions refilled.");
            }
            Debug.Log("Gazette checks passed. Elections, trade, fire, family and archive.");
        }
    }
}
#endif
