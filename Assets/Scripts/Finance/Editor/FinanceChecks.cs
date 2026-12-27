using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Haven
{
    public static class FinanceChecks
    {
        static void Check(bool condition,string label)
        {
            if(!condition)throw new InvalidOperationException("Haven finance check failed. "+label);
        }

        [MenuItem("Tidehaven/Verify housing market")]
        public static void Run()
        {
            const int n=32;
            int At(int x,int y)=>x+n*y;
            var map=new Tile[n*n];
            void Put(int x,int y,Kind kind,int design=2,int tier=0,int people=0,int level=1)
            {
                map[At(x,y)]=new Tile {kind=kind,design=design,income=tier,people=people,level=level};
            }
            // The first district has only civic employers. The second has a
            // large commercial center and a workforce with room for mortgages.
            for(int r=10;r<=20;r+=10)
            {
                for(int x=1;x<=27;x++) Put(x,r,Kind.Road,0);
                Put(2,r+1,Kind.Power);
                Put(3,r+1,Kind.Water);
                Put(5,r+1,Kind.School);
                Put(6,r+1,Kind.Clinic);
            }
            int apartment=At(8,11),condo=At(8,21);
            Put(7,11,Kind.Homes,2,2,40,3); // Fill civic posts before the aid test household.
            Put(8,11,Kind.Homes,2,2,18);
            Put(8,21,Kind.Homes,3,3,42,3);
            Put(9,21,Kind.Homes,3,3,42,3);
            Put(10,21,Kind.Homes,1,3,4);
            Put(17,21,Kind.Shops,0,0,0,5);
            var people=new List<CitizenRecord>();
            for(int i=0;i<map.Length;i++)
            for(int k=0;k<map[i].people;k++)
                people.Add(new CitizenRecord{Home=i,Id=people.Count+1,BirthDay=-32*360,Work=-1,Health=90,Leisure=82});
            var state=new CityState{Citizens=people.ToArray(),Day=29};
            using var city=new CitySim(map,n,state);
            var report=city.Market;
            Check(report.Households>4 && report.Owners>0 && report.Renters>0,"Incomplete housing mix");
            Check(report.Assisted>0 && report.AidCost>0 && report.AidPaid==0,"Aid estimate");
            Check(city.Property(apartment).Households>1 && city.Property(condo).Units>1,"Multi-unit occupancy");
            Check(city.Property(condo).Price>city.Property(apartment).Price,"Unit value by area and grade");
            var price=city.Property(apartment).Price;
            Put(8,12,Kind.Park);
            city.Refresh();
            Check(city.Property(apartment).Price>price,"Park capitalization");
            int eligible=-1,owner=-1;
            for(int i=1;i<=people.Count;i++)
            {
                Check(city.TryCitizen(i,out var c),"Resident lookup");
                Check(city.TryHousehold(c,out var h),"Household lookup");
                Check(h.Members>=1&&h.NetIncome+h.Aid-h.Housing-h.Transport-h.Essentials==h.Balance,"Budget identity");
                if(c.Home==apartment && h.FirstSlot==0)eligible=h.Id;
                if(c.Home==condo && h.Owner && h.FirstSlot<30 && h.Balance>0)owner=h.Id;
            }
            Check(eligible>0 && owner>0,"Representative household");
            Household Get(CitySim sim,int id)
            {
                if(!sim.TryCitizen(id,out var person)||!sim.TryHousehold(person,out var h))
                    throw new InvalidOperationException("Missing household "+id);
                return h;
            }
            var before=Get(city,eligible);
            var oldOwner=Get(city,owner);
            int priorNet=city.Stats.Net;
            city.State.HousingAid=true;
            city.Refresh();
            var aided=Get(city,eligible);
            Check(aided.Aid>0 && aided.Aid<=450 && aided.Balance-before.Balance==aided.Aid &&
                  aided.Stress<=before.Stress,"Targeting and affordability");
            Check(city.Market.AidPaid==city.Market.AidCost && city.Stats.Net==priorNet-city.Market.AidPaid,"Municipal ledger");
            city.Step();
            var month=Get(city,eligible);
            var buyer=Get(city,owner);
            Check(month.Savings-month.Arrears==aided.Savings+month.Balance,"Cash settlement");
            Check(oldOwner.Debt-buyer.Debt==buyer.Principal && buyer.Debt<oldOwner.Debt &&
                  buyer.Principal+buyer.Interest==buyer.Mortgage && buyer.Equity==buyer.Price-buyer.Debt,"Mortgage amortization");
            Check(city.HousingTrend(1).Households>0,"History rollover");
            city.Refresh();
            Check(Get(city,eligible).Savings==month.Savings && Get(city,owner).Debt==buyer.Debt,"No double billing");

            var checkpoint=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(city.CaptureState()));
            using var replay=new CitySim((Tile[])map.Clone(),n,checkpoint);
            Check(replay.Market.Equals(city.Market) && Get(replay,owner).Debt==buyer.Debt &&
                  Get(replay,eligible).Savings==month.Savings,"Save and load");
            for(int i=0;i<60;i++){city.Step();replay.Step();}
            Check(city.Market.Equals(replay.Market) && city.State.Money==replay.State.Money &&
                  city.HousingTrend(2).Equals(replay.HousingTrend(2)),"Two-month replay");
            map[apartment]=default;
            city.Refresh();
            Check(city.Property(apartment).Price==0 && !city.TryCitizen(eligible,out _),"Demolition");
            Debug.Log("Haven finance checks passed. Household budgets, property response, targeted aid, loan balances and replay verified.");
        }
    }
}
