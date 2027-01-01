using System;
using System.Collections.Generic;
using Unity.Mathematics;
using static System.Math;

namespace Haven
{
    internal sealed partial class ParisRegion
    {
        // Keep the previous book until every new home has consumed its
        // old slots. Survey offsets and player cells outlive dense indices.
        internal MarketReport market;
        internal readonly MarketReport[] prices=new MarketReport[12];
        Dictionary<long,PropertyQuote> quotes=new(),priorQuotes=new();
        Household[] accounts=Array.Empty<Household>(),oldAccounts=Array.Empty<Household>();
        int accountCount;
        // Households that ended or arrived in the last pass, by address key.
        internal readonly List<(long key,Household home)> closedAccounts=new();
        internal readonly List<int> arrivedAccounts=new();
        readonly ulong[] takenFlats=new ulong[Flat.Room/64];
        internal PropertyQuote Quote(int home)=>quotes.TryGetValue(places[home].key,out var q)?q:default;
        internal bool HouseholdAt(int n,out Household h){
            h=default;
            if((uint)n>=personCount)return false;
            ref var r=ref people[n];
            if(places[r.home].Central)
                return sim.TryCitizen(r.name,out var c)&&sim.TryHousehold(c,out h);
            if((uint)r.account>=accountCount)return false;
            h=accounts[r.account];return h.Home==r.home;
        }
        internal int FindAccount(ref int cursor,int filter){
            for(int j=0;j<accountCount;j++){
                int i=(cursor+j)%accountCount;
                ref var h=ref accounts[i];
                if(filter==0&&!h.Insecure||filter==1&&!h.Homeless||
                   filter==2&&!Quote(h.Home).Gentrifying||filter==3&&h.Burden<=30)continue;
                cursor=i+1;return places[h.Home].first+h.FirstSlot;
            }
            return -1;
        }
        internal int FamilyKey(int n)=>HouseholdAt(n,out var h)?h.Id:0;
        internal string Terms(int n,HousingChoice choice){
            if(!HouseholdAt(n,out var h))return "Household unavailable";
            if(places[people[n].home].Central)return sim.ChangeHousing(people[n].name,choice);
            if(choice==HousingChoice.Purchase){
                int first=places[h.Home].first+h.FirstSlot;
                bool buyer=false;
                for(int i=first;i<first+h.Members;i++)buyer|=people[i].age>=18;
                if(!buyer)return "A buyer must be an adult";
            }
            string message;
            if(choice==HousingChoice.Purchase?BuyLease(places[h.Home].key,people[n].identity,ref h,out message):
               CitySim.ApplyTerms(ref h,choice,Quote(h.Home),market,sim.State.HousingAid,out message)){
                int debt=accounts[people[n].account].Debt;
                if(choice==HousingChoice.Prepay&&debt>h.Debt)sim.Book.Discharge(h.Loan,debt-h.Debt);
                accounts[people[n].account]=h;
                sim.Refresh();
            }
            return message;
        }
        Citizen EconomicPerson(int n,Tile t){
            ref var r=ref people[n];
            uint seed=math.hash(new uint2((uint)r.name,293u));
            var c=new Citizen{Id=r.name,Home=r.home,Work=r.Employed?r.work:-1,Age=r.age,
                BirthDay=r.birthday,Employer=r.Employed?places[r.work].kind:Kind.Empty,Health=r.health,
                IncomeTier=t.income>0?t.income:t.rules.Tier(seed>>4),
                School=r.age<18&&r.visit==Kind.Empty?r.work:-1,Park=r.visit==Kind.Park?r.work:-1};
            if(tenancies.ContainsKey(places[r.home].key)&&moves.TryGetValue(r.identity,out var moved)&&moved.day>=0){
                c.Career=moved.career;
                c.IncomeTier=moved.tier;
            }
            if(r.Employed)c.Career.Assign(c.Employer,r.age,r.name);
            if(c.Employer==Kind.Clinic)c.Shift=Clamp((r.arrive+14400)/28800,0,2);
            if(r.work>=0){
                c.StartMinute=r.arrive/60;c.EndMinute=r.back/60;
                c.Commute=Max(0,(r.arrive-r.leave+59)/60);
                c.Travel=r.trip>=0?(trains[bookings[r.trip].legs[0].train].line<17?TravelMode.Metro:TravelMode.Train):
                    r.car?TravelMode.Car:TravelMode.Walk;
            }
            return c;
        }
        static int PriceSeed(long key)=>(int)((key^(key>>32))&0x7fffffff);
        void Finances(int day,bool advance,int demand,bool restored){
            bool settle=advance&&day%30==0;
            var job=new HousingJob{Rates=sim.State.Rates,HousingAid=sim.State.HousingAid,
                Pass=sim.State.TransitPass,Settle=settle,Restored=restored,Demand=demand};
            sim.Book.Configure(ref job,day);
            closedAccounts.Clear();arrivedAccounts.Clear();
            int consumed=0,previous=accountCount;
            (accounts,oldAccounts)=(oldAccounts,accounts);
            (quotes,priorQuotes)=(priorQuotes,quotes);quotes.Clear();
            if(accounts.Length<population)accounts=new Household[population+4096];
            accountCount=0;
            long income=0,balance=0,price=0,prior=0,rents=0,aid=0,benefits=0,savings=0,equity=0,burden=0,granted=0;
            market=default;
            PrepareValues();
            foreach(var d in areas){
                int count=d.endPerson-d.firstPerson;
                job.Vacancy=Max(0,d.capacity-count)*100/Max(1,d.capacity);
                for(int j=d.first;j<d.end;j++){
                    ref var a=ref places[j];
                    if(a.kind!=Kind.Homes)continue;
                    var tile=Building(j);
                    int seed=PriceSeed(a.key);
                    int size=HousingJob.UnitSize(seed,tile);
                    priorQuotes.TryGetValue(a.key,out var old);
                    var q=old;
                    q.MarketPressure=Pressure(a.key);
                    int zone=MarketZone(a.key);q.Frozen=sim.Frozen(zone,day);q.Support=sim.Supported(zone,day);q.Rising=sim.Rising(zone,day);
                    int form=tile.design*8+tile.income;
                    if(!advance||settle||q.Anchor<=0||q.Form!=form){
                        var site=LocalValue(j,ref tile);
                        job.Appraise(seed,tile,form,ref q,site.WorkDistance,site.Coast,access[j-surveyCount].bus,LocalRail(j));
                    }
                    q.Start=accountCount;q.ExtraUnits=q.Households=q.Displaced=q.Stress=0;
                    q.Units=(Max(a.homes,a.residents)+size-1)/size;
                    // Homes under construction have a price but are not on the market.
                    if(!a.rising){
                        market.Units+=q.Units;
                        price+=(long)q.Price*q.Units;prior+=(long)q.Prior*q.Units;rents+=(long)q.Rent*q.Units;
                    }
                    if(q.Gentrifying)market.GentrifyingLots++;
                    for(int first=0,members;first<a.residents;first+=members){
                        int width=q.Households<old.Households?oldAccounts[old.Start+q.Households].FixedMembers:0;
                        int at=a.first+first;
                        members=Min(width>0?width:size,a.residents-first);
                        var h=new Household{Home=j,FirstSlot=first,Members=members,
                            Lead=people[at].identity,Second=members>1?people[at+1].identity:0};
                        bool retained=false;
                        if(q.Households<old.Households){
                            var prev=oldAccounts[old.Start+q.Households];
                            consumed++;
                            retained=prev.FirstSlot==first&&(prev.Lead==h.Lead||h.Second>0&&h.Second==prev.Second);
                            if(retained)job.Retain(ref h,prev);
                            else closedAccounts.Add((a.key,prev));
                        }
                        if(!retained){h.Event=HousingEvent.Arrived;arrivedAccounts.Add(accountCount);}
                        accounts[accountCount++]=h;q.Households++;
                    }
                    for(int k=q.Households;k<old.Households;k++){closedAccounts.Add((a.key,oldAccounts[old.Start+k]));consumed++;}
                    Flat.Assign(new Span<Household>(accounts,q.Start,q.Households),q.Units,a.key,takenFlats,job.Promised);
                    for(int k=q.Start;k<accountCount;k++){
                        ref var h=ref accounts[k];
                        int at=a.first+h.FirstSlot,members=h.Members;
                        bool retained=h.Event!=HousingEvent.Arrived;
                        int adults=0,tax=0;
                        uint roster=2166136261u;
                        for(int i=at;i<at+members;i++){
                            roster=unchecked((roster^(uint)people[i].identity)*16777619u);
                            people[i].account=k;
                            var c=EconomicPerson(i,tile);
                            job.AddMember(c,ref h,ref adults,ref tax);
                        }
                        if(h.Trend.members!=roster)h.Trend=new EarningsHistory{members=roster};
                        HousingJob.FinishBudget(ref h,adults,tax);
                        int support=job.PriceAccount(a.key,tile,adults,ref h,q,retained);
                        if(settle)h.Trend.Settle(h.Earnings,h.Savings);
                        if(h.Insecure)market.Insecure++;
                        if(h.Homeless){market.Homeless++;q.Displaced++;}
                        if(h.AgreedRent>0&&h.AgreedRent<q.Rent*(1+h.ExtraUnits))market.Negotiated++;
                        if(support>0)market.Assisted++;
                        if(h.Burden>30)market.Burdened++;
                        if(h.Owner)market.Owners++;
                        aid+=support;granted+=h.Aid;benefits+=h.Benefit;income+=h.Income;balance+=h.Balance;savings+=h.Savings;
                        equity+=h.Equity;burden+=h.Burden;q.Stress+=h.Stress;
                        q.ExtraUnits+=h.ExtraUnits;
                    }
                    q.Stress/=Max(1,q.Households);quotes[a.key]=q;
                }
            }
            if(consumed<previous)foreach(var pair in priorQuotes)
                if(!quotes.ContainsKey(pair.Key))for(int k=0;k<pair.Value.Households;k++)
                    closedAccounts.Add((pair.Key,oldAccounts[pair.Value.Start+k]));
            int units=Max(1,market.Units),occupied=Max(1,accountCount);
            market.Households=accountCount;market.Renters=accountCount-market.Owners-market.Homeless;
            market.AveragePrice=(int)(price/units);market.AverageRent=(int)(rents/units);
            market.Change=HousingJob.PercentChange(price,prior);
            market.AverageIncome=(int)(income/occupied);market.AverageBalance=(int)(balance/occupied);
            market.AverageSavings=(int)(savings/occupied);market.AverageEquity=(int)(equity/Max(1,market.Owners));
            market.AverageBurden=(int)(burden/occupied);
            market.AidCost=(int)((aid+249)/250);market.AidPaid=(int)((granted+249)/250);
            market.Benefits=(int)((benefits+249)/250);
            if(settle)Array.Copy(prices,0,prices,1,prices.Length-1);
            if(settle||prices[0].Households==0||day==0)prices[0]=market;
        }
    }
}
