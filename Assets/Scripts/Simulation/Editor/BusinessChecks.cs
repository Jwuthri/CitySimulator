using System;
using UnityEngine;

namespace Haven
{
    public static class BusinessChecks
    {
        static void Check(bool ok,string reason){
            if(!ok)throw new InvalidOperationException("Business check failed. "+reason);
        }
        public static void Verify(){
            const int n=16,home=7*n+5,shop=home+1,plant=home+2,second=home+3;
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
            Check(!copy.Report(plant).Bankrupt&&copy.Report(plant).Failures==1,"New ownership after bankruptcy");
            Debug.Log("Business checks passed. Wholesale balance, supplier loss, imports, wages, layoffs, reload and reopening.");
        }
    }
}
