using System;
using UnityEngine;

namespace Haven
{
    public static class BusinessChecks
    {
        static void Check(bool ok,string reason){
            if(!ok)throw new InvalidOperationException("Business check failed. "+reason);
        }
        static (int total,int closed,int outside) Shopping(CitySim sim){
            int total=0,closed=0,outside=0;
            for(int i=0;sim.TryScheduled(i,out var c,out _);i++){
                var visit=c.Shopping;
                if(!visit.Valid)continue;
                total++;
                var store=sim.Report(visit.Lot);
                if(store.Bankrupt||store.Crew.Hired<=store.Crew.Absent)closed++;
                else if(visit.Start<store.OpeningMinute||visit.End>store.ClosingMinute)outside++;
            }
            return (total,closed,outside);
        }

        public static void Storefronts(){
            using(var port=new CitySim(Bay.Generate(true),Grid.N)){
                var a=Shopping(port);
                Debug.Log($"Retail Port Azure  {a.total} visits, {a.closed} to closed shops, {a.outside} outside shifts");
                Check(a.total>0&&a.closed==0&&a.outside==0,"Port Azure customers outside a shift");
            }
            const int n=16,home=7*n+5,shop=home+1,other=home+2,third=home+3;
            var map=new Tile[n*n];
            for(int i=2;i<=13;i++)map[8*n+i].kind=Kind.Road;
            var people=new CitizenRecord[36];
            for(int i=0;i<people.Length;i++)people[i]=new CitizenRecord{
                Id=i+1,Home=home,Work=i<3?shop+i:-1,BirthDay=-(i<3?28:67)*360,Health=90,Leisure=65,
                Career=new Career{Field=Kind.Shops,Practice=200,Schedule=i<2?1:3}};
            map[home]=new Tile{kind=Kind.Homes,people=people.Length,level=4,mapped=true};
            map[shop]=map[other]=map[third]=new Tile{kind=Kind.Shops,level=1,mapped=true};
            map[home+2*n].kind=Kind.Power;
            map[shop+2*n].kind=Kind.Water;
            using var sim=new CitySim(map,n,new CityState{Citizens=people});
            Check(sim.SetBusinessTerms(third,SupplyPolicy.Imports,0),"late shift imports");
            var late=sim.Report(third);
            int beforeOpen=sim.ShopStock(third,719),atOpen=sim.ShopStock(third,720);
            Debug.Log($"Retail noon shift  {beforeOpen} before opening, {atOpen} at opening, {late.Imported} imports");
            var open=Shopping(sim);
            Debug.Log($"Retail morning shifts  {open.total} visits, {open.outside} outside shifts");
            var state=sim.CaptureState();
            for(int j=0;j<state.Businesses.Length;j++)
                if(state.Businesses[j].Lot==shop||state.Businesses[j].Lot==other)state.Businesses[j].Capital=-100000;
            using var affected=new CitySim((Tile[])map.Clone(),n,state);
            affected.Step();
            var redirected=Shopping(affected);
            Check(affected.Report(third).Demand>late.Demand,
                "Closed shops still claimed a share of local demand");
            Debug.Log($"Retail bankrupt pair  {redirected.total} visits, {redirected.closed} to closed shops");
            Check(sim.SetBusinessTerms(shop,SupplyPolicy.Imports,20)&&sim.SetHiring(shop,true),"shop policy setup");
            var old=map[shop];
            map[shop]=default;
            sim.Refresh();
            bool gone=sim.Report(shop).Kind==Kind.Empty;
            map[shop]=old;
            sim.Refresh();
            var tenant=sim.Report(shop);
            Debug.Log($"Retail replacement  report cleared {gone}, premium {tenant.WagePremium}%, manual hiring {tenant.ManualHiring}");
            Check(gone&&tenant.WagePremium==0&&!tenant.ManualHiring&&tenant.Sourcing==SupplyPolicy.Automatic,
                "demolished shop's contract survived redevelopment");
            Check(late.OpeningMinute==720&&late.ClosingMinute==1200&&late.Imported>0&&beforeOpen==late.OpeningStock&&
                atOpen==late.OpeningStock+late.Imported,"imports or sales outside staffed hours");
            Check(open.total>0&&open.outside==0&&open.closed==0,"customers outside staffed hours");
            Check(affected.Report(shop).Bankrupt&&affected.Report(other).Bankrupt&&redirected.total>0&&
                redirected.closed==0&&redirected.outside==0,"lost the third shop during bankruptcy");
        }

        public static void Verify(){
            Storefronts();
            const int n=16,home=7*n+5,shop=home+1,plant=home+4,second=home+6;
            var lots=new Tile[n*n];
            for(int x=2;x<13;x++)lots[8*n+x].kind=Kind.Road;
            lots[home]=new Tile{kind=Kind.Homes,mapped=true,people=6,level=4};
            lots[shop]=lots[second]=new Tile{kind=Kind.Shops,mapped=true,level=1};
            lots[plant]=new Tile{kind=Kind.Industry,mapped=true,level=1};
            lots[home+2*n].kind=Kind.Power;
            lots[shop+2*n].kind=Kind.Water;
            var people=new CitizenRecord[6];
            for(int i=0;i<people.Length;i++)people[i]=new CitizenRecord{
                Id=i+1,Home=home,Work=i<2?shop:i<4?second:plant,
                BirthDay=-28*360,Health=92,Leisure=80,
                Career=new Career{Field=i<4?Kind.Shops:Kind.Industry,Practice=200}};
            using var city=new CitySim(lots,n,new CityState{Citizens=people});
            var buyer=city.Report(shop);var seller=city.Report(plant);
            Check(seller.Partners==2 && buyer.TradePartner==plant+1,"Same-network wholesale links");
            Check(buyer.LocalCases+city.Report(second).LocalCases==seller.LocalCases &&
                seller.LocalCases<=seller.Today.Customers,"A case was sold twice");
            Check(buyer.Delivered==buyer.LocalCases*5+buyer.Imported &&
                buyer.Delivered+buyer.OpeningStock==buyer.ClosingStock+buyer.Today.Customers,"Stock balance");
            Check(city.TryCitizen(1,out var person),"Missing employee");
            int salary=person.Salary;
            Check(city.SetBusinessTerms(shop,SupplyPolicy.Imports,15),"Unable to set contract");
            var changed=city.Report(shop);
            Check(changed.Imported>0&&changed.LocalCases==0&&city.Report(plant).Partners==1,
                "Imports should release the factory allocation");
            Check(changed.Payroll>buyer.Payroll&&city.TryCitizen(1,out var raised)&&raised.Salary>salary,
                "Company premium did not reach payroll");
            Check(changed.Today.Profit==changed.Today.Revenue-changed.Imported*14-changed.DailyCosts,
                "Import charge missing");
            Check(city.SetBusinessTerms(shop,SupplyPolicy.Local,10),"Local purchasing");
            int cut=home+n+3;
            lots[cut].design=Catalog.Pedestrian;
            city.Refresh();
            var isolated=city.Report(shop);
            Debug.Log($"Pedestrian break   {isolated.LocalCases} cases across, {city.Report(second).LocalCases} on factory side");
            Check(isolated.LocalCases==0&&isolated.TradePartner==0&&isolated.Shortfall>0&&isolated.Imported==0,
                "Local contract received freight across a pedestrian-only road");
            Check(city.Report(second).LocalCases>0&&city.Report(plant).Partners==1,
                "Road closure also blocked a reachable shop");
            for(int i=0;i<city.DeliveryCount;i++)
                Check(city.DeliveryAt(i).Shop==second,"Unreachable shop in delivery manifest");
            Check(city.SetBusinessTerms(shop,SupplyPolicy.Automatic,10)&&city.Report(shop).Imported>0&&
                city.Report(shop).LocalCases==0,"Automatic purchasing did not replace unreachable freight");
            lots[cut].design=Catalog.OneWay;lots[cut].turns=5;
            Check(city.SetBusinessTerms(shop,SupplyPolicy.Local,10)&&city.Report(shop).LocalCases==0,
                "Freight travelled against a one-way road");
            for(int k=-1;k<=1;k++)lots[cut+n+k].kind=Kind.Road;
            city.Refresh();
            Check(city.Report(shop).LocalCases>0&&city.Report(plant).Partners==2,"Truck ignored the detour");
            lots[cut].turns=15;
            city.Refresh();
            Check(city.Report(shop).LocalCases>0,"Truck ignored the return loop");
            for(int k=-1;k<=1;k++)lots[cut+n+k]=default;
            city.Refresh();
            Check(city.Report(shop).LocalCases==0,"Truck could not return to the factory");
            lots[cut]=default;
            lots[shop+n].mapped=lots[plant+n].mapped=true;
            city.Refresh();
            var detached=city.Report(shop);
            Debug.Log($"Detached mapped streets   {detached.LocalCases} cases across, {city.Report(second).LocalCases} on factory side");
            Check(detached.LocalCases==0&&detached.Shortfall>0&&city.Report(second).LocalCases>0,
                "Disconnected mapped streets shared freight");
            lots[shop+n].mapped=lots[plant+n].mapped=false;
            lots[cut]=new Tile{kind=Kind.Road};
            city.Refresh();
            int balance=city.Report(shop).Capital;
            city.Refresh();
            Check(city.Report(shop).Capital==balance,"Refresh settled a forecast");
            var save=city.CaptureState();
            int id=Array.FindIndex(save.Businesses,r=>r.Lot==plant);
            Check(id>=0,"Missing saved factory");
            save.Businesses[id].Capital=-1000000;
            using var copy=new CitySim((Tile[])lots.Clone(),n,save);
            Check(copy.Report(shop).Sourcing==SupplyPolicy.Local&&copy.Report(shop).WagePremium==10,
                "Contract did not survive reload");
            copy.Step();
            var lost=copy.Report(plant);var shortShop=copy.Report(shop);
            Check(lost.Bankrupt&&lost.LastLayoffs==2&&lost.Crew.Hired==0,"Bankrupt employer kept staff");
            Check(copy.TryCitizen(5,out var displaced)&&displaced.Work<0&&displaced.Salary==0&&
                displaced.Career.SearchDay==copy.State.Day+2,"Missing layoff and search period");
            Check(shortShop.Delivered==0&&shortShop.Shortfall>0&&copy.Report(second).Imported>0,
                "Factory closure and replacement imports");
            Check(!copy.SetBusinessTerms(plant,SupplyPolicy.Automatic,10),"Closed employer accepted a contract");
            for(int i=0;i<14;i++)copy.Step();
            // The shops took on its two workers. ZoneGrowthChecks reopens one that can hire.
            Check(copy.Report(plant).Bankrupt&&copy.Report(plant).Failures==1&&copy.Tiles[plant].declineCause==Viability.NoTenant,
                "A factory reopened without anyone to hire");
            Debug.Log("Business checks passed. Wholesale balance, supplier loss, imports, wages, layoffs, reload and empty premises.");
        }
    }
}
