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

        static void CheckMoving()
        {
            const int n=16,from=7*n+3,to=7*n+8,job=7*n+11;
            var map=new Tile[n*n];
            for(int x=2;x<=12;x++)map[8*n+x].kind=Kind.Road;
            map[from]=new Tile{kind=Kind.Homes,mapped=true,level=2,people=4,income=2};
            map[to]=new Tile{kind=Kind.Homes,mapped=true,level=2,people=1,income=2};
            map[job]=new Tile{kind=Kind.Shops,mapped=true,level=3};
            var list=new CitizenRecord[5];
            for(int i=0;i<list.Length;i++)
                list[i]=new CitizenRecord{Id=i+1,Home=i<4?from:to,Work=job,BirthDay=-31*360,Health=90,Leisure=90};
            using var draft=new CitySim(map,n,new CityState{Day=9,Citizens=list});
            var state=draft.CaptureState();
            state.Accounts[0].Tenure=2;
            state.Accounts[0].Savings=state.Accounts[0].Debt=state.Accounts[0].Mortgage=0;
            state.Accounts[0].Arrears=180;
            state.Accounts[1].Savings=10230;
            state.Accounts[2].Savings=24440;
            using var city=new CitySim((Tile[])map.Clone(),n,state);
            Household At(CitySim sim,int id){
                if(!sim.TryCitizen(id,out var c)||!sim.TryHousehold(c,out var h))throw new InvalidOperationException("Missing mover "+id);
                return h;
            }
            var offers=new MoveOffer[4];
            Check(At(city,2).Homeless&&city.FindVacancies(2,offers)==1&&offers[0].Destination==to,"Rehousing offer");
            var outdated=offers[0];outdated.Rent++;
            Check(!city.Relocate(2,outdated)&&At(city,2).Home==from,"Reject stale lease");
            Check((city.State.Removals?.Length??0)==0,"Rejected lease left no moving appointment");
            Check(city.Relocate(2,offers[0])&&!city.Relocate(2,offers[0]),"One lease only");
            Check(city.State.Removals?.Length==1,"Exactly one removal per accepted lease");
            var appointment=city.State.Removals[0];
            Check(appointment.from==from&&appointment.to==to&&appointment.members==3&&
                appointment.day==city.State.Day+1&&appointment.Arrival>=appointment.Start+MovingDay.Duration,
                "Moving appointment keeps the household and both addresses");
            for(int i=1;i<=3;i++)
                Check(city.TryCitizen(i,out var c)&&c.Home==to&&c.Work==job&&At(city,i).Id==1,"Family and job continuity");
            var tenant=At(city,2);
            Check(!tenant.Homeless && tenant.MonthsLeft==12 && tenant.Arrears==180 && tenant.Savings==0 &&
                city.Stats.Population==5&&city.Market.Homeless==0,"Displaced household moved without a fee");
            Check(At(city,4).FirstSlot==0&&At(city,4).Savings==10230&&At(city,5).FirstSlot==3&&At(city,5).Savings==24440,"Neighbors kept accounts");
            var save=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(city.CaptureState()));
            using var replay=new CitySim((Tile[])city.Tiles.Clone(),n,save);
            Check(At(replay,1).Home==to&&At(replay,3).Id==tenant.Id&&At(replay,5).Savings==24440,"Move survives reload");
            Check(replay.State.Removals?.Length==1&&replay.State.Removals[0].resident==appointment.resident&&
                replay.State.Removals[0].Arrival==appointment.Arrival,"Removal schedule survives reload");
            save.Accounts[1].Savings=12000;
            save.Accounts[1].Tenure=1;save.Accounts[1].Debt=5000;
            using var owner=new CitySim((Tile[])city.Tiles.Clone(),n,save);
            Check(owner.FindVacancies(2,offers,true)==1&&offers[0].Proceeds>0&&owner.Relocate(2,offers[0]),"Equity funded move");
            Check(At(owner,1).Home==from&&At(owner,1).Savings==offers[0].Cash&&!At(owner,1).Owner&&At(owner,1).Debt==0,"Sale and loan settlement");
            Debug.Log("Move checks passed. Vacancy, offer validation, displacement, owner sale, jobs, neighbors and save replay.");
        }

        // A town without a single job. Its homes live on benefits and pensions.
        static void Benefits()
        {
            const int n=32;
            var map=new Tile[n*n];var people=new List<CitizenRecord>();
            for(int x=1;x<30;x++)map[x+n*10].kind=Kind.Road;
            for(int x=4;x<28;x++){
                map[x+n*11]=new Tile{kind=Kind.Homes,design=2,level=1,people=4};
                for(int k=0;k<4;k++)people.Add(new CitizenRecord{Home=x+n*11,Id=people.Count+1,Work=-1,Health=90,Leisure=82,
                    BirthDay=-(x%6==0?70:k==3?9:32)*360});
            }
            using var city=new CitySim(map,n,new CityState{Citizens=people.ToArray(),Day=3,Money=1000000});
            for(int day=0;day<2;day++){
                long paid=0;int alone=0,retired=0;var seen=new HashSet<int>();var basics=new Dictionary<int,int>();
                foreach(var p in people)if(city.TryCitizen(p.Id,out var c)&&city.TryHousehold(c,out var h)){
                    basics.TryGetValue(h.Id,out int sum);basics[h.Id]=sum+(c.Age<18?365:570);
                }
                foreach(var p in people){
                    if(!city.TryCitizen(p.Id,out var c)||!city.TryHousehold(c,out var h)||!seen.Add(h.Id))continue;
                    paid+=h.Benefit;
                    if(c.Age>=65){retired++;Check(h.Benefit==0,"Benefits beside a pension");continue;}
                    // The energy bill of a worse flat is not covered.
                    Check(h.NetIncome>=390+basics[h.Id]+h.Transport,"Benefits below basics and travel");
                    if(h.Members==1)alone++;
                }
                Check(alone>0&&retired>0&&city.Market.Benefits==(paid+249)/250&&city.Stats.Policies==city.Market.Benefits&&
                    city.Stats.Net==city.Stats.Income-city.Stats.Expenses,
                    $"City pays {city.Stats.Policies} in benefits, homes receive {paid}, {alone} alone and {retired} retired");
                int money=city.State.Money,left=city.State.BalanceRemainder;
                city.Step();
                Check((city.State.Money-money)*30+city.State.BalanceRemainder-left==city.Stats.Net,"Treasury paid another sum");
            }
        }

        [MenuItem("Tidehaven/Verify housing market")]
        public static void Run()
        {
            var scores=new CityScores{Education=60,Health=50};
            Check(scores.Qualifies(2,10000,499,1000),"Balanced second star");
            Check(!scores.Qualifies(2,9999,499,1000) && !scores.Qualifies(2,10000,500,1000) &&
                !scores.Qualifies(2,10000,0,0),"Population and strict debt ceiling");
            scores.Health--;
            Check(!scores.Qualifies(2,10000,0,1000),"Health gate");
            scores.Health++;scores.Education--;
            Check(!scores.Qualifies(2,10000,0,1000),"Education gate");
            TreasuryChecks();
            CheckMoving();
            CitySim.CheckHousingTerms();
            Benefits();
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
            var taxes=city.Stats.Taxes;
            Check(city.Stats.Gdp>0 && taxes.High>0 && taxes.Middle>0 && taxes.Shops>0,"Output and tax bases");
            city.SetTax(2,0);
            Check(city.Stats.Taxes.High==0 && city.Stats.Taxes.Middle==taxes.Middle &&
                  Get(city,owner).Tax<oldOwner.Tax && Get(city,eligible).Tax==before.Tax,"Income group rate");
            city.SetTax(2,20);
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

            // Negotiating during the month changes the forecast once, without
            // charging a second settlement or losing the cap on a reload.
            var original=Get(city,eligible);
            city.ChangeHousing(eligible,HousingChoice.AskFive);
            var proposal=Get(city,eligible);
            Check(proposal.Savings==original.Savings && proposal.MonthsLeft>0 && proposal.Housing<=original.Housing,
                "Lease decision and savings");
            var checkpoint=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(city.CaptureState()));
            using var replay=new CitySim((Tile[])map.Clone(),n,checkpoint);
            Check(replay.Market.Equals(city.Market) && Get(replay,owner).Debt==buyer.Debt &&
                  Get(replay,eligible).Savings==month.Savings &&
                  Get(replay,eligible).MonthsLeft==proposal.MonthsLeft &&
                  Get(replay,eligible).AgreedRent==proposal.AgreedRent,"Save and load");
            for(int i=0;i<60;i++){city.Step();replay.Step();}
            Check(city.Market.Equals(replay.Market) && city.State.Money==replay.State.Money &&
                  city.HousingTrend(2).Equals(replay.HousingTrend(2)),"Two-month replay");
            map[apartment]=default;
            city.Refresh();
            Check(city.Property(apartment).Price==0 && !city.TryCitizen(eligible,out _),"Demolition");
            Debug.Log("Haven finance checks passed. Household budgets, property response, targeted aid, loan balances and replay verified.");
        }

        static void TreasuryChecks(){
            foreach(int reserve in new[]{0,500}){
                var opening=CityState.Founded();
                opening.Day=29;opening.Money=100;opening.Reserve=reserve;
                using var monthEnd=new CitySim(new Tile[256],16,opening);
                monthEnd.Step();
                var settled=monthEnd.State;
                var closed=settled.MonthlyAccounts[0];
                Check(closed.cash==settled.Money && closed.debt==settled.Debt &&
                    closed.reserve==settled.Reserve && closed.transfer==settled.Reserve-reserve &&
                    closed.service==150 && settled.ReserveMovement==0 &&
                    monthEnd.EmergencyLoan==(reserve>0?0:10000),"Month-end emergency funding recorded in wrong month");
            }
            // A parcel sale posts outside the daily operating settlement.
            // It must still credit the reserve when cash reaches its limit.
            var lots=new Tile[256];
            lots[87]=new Tile{kind=Kind.Homes,mapped=true,level=1};
            var sale=new BlockSale{kind=Kind.Homes,lots=new[]{87},fees=new[]{100}};
            using(var rich=new CitySim(lots,16,new CityState{Money=int.MaxValue-10,rows=new[]{sale}})){
                rich.Step();
                var s=rich.State;
                Check(s.saleCash==100 && s.rows[0].now.receipts==100 && s.Reserve>=90 &&
                    (long)s.Money+s.Reserve==int.MaxValue+90L+s.SettledOperating && !s.Insolvent,
                    "Direct payment lost at cash limit");
            }
            var legacy=JsonUtility.FromJson<CityState>("{\"Money\":12345,\"Tax\":13}");
            Check(legacy.Rates.Total==9*26 && legacy.Debt==0 && legacy.Money==12345,"Pre-loan city");
            using var sim=new CitySim(new Tile[256],16,CityState.Founded());
            var state=sim.State;
            Check(sim.Stats.Gdp==0 && sim.CreditLimit==100000 && sim.Stats.Net==-150,"New city");
            state.Money=int.MaxValue-100;
            Check(sim.Borrow()==100 && sim.Borrow()==0 && state.Money==int.MaxValue &&
                state.Debt==10100,"Borrowing overflowed the treasury");
            state.Money=state.Debt=10000;
            Check(sim.Borrow()==50000 && sim.Borrow()==40000 && sim.Borrow()==0,"Credit limit");
            Check(sim.Repay()==50000 && state.Money==50000 && state.Debt==50000,"Manual repayment");
            state.RepayPercent=4;
            sim.SetTax(4,17);
            for(int i=0;i<30;i++)sim.Step();
            sim.Refresh();
            Check(state.ScoreHistory?.Length==1,"One city score per completed month");
            Check(state.Debt==48000 && state.Money==47750,"One month of principal and interest");
            var saved=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(sim.CaptureState()));
            Check(saved.Rates.Offices==17 && saved.Rates.Shops==20 && saved.RepayPercent==4 &&
                  saved.Debt==48000 && saved.Money==47750,"Treasury round trip");
            sim.Tiles[34]=new Tile{kind=Kind.Shops,design=1};
            sim.Tiles[35]=new Tile{kind=Kind.Shops,design=2};
            sim.SetTax(4,40);
            sim.WaitingOn(34,out int retail);
            sim.WaitingOn(35,out int office);
            Check(retail>office && state.Rates.Shops==20,"Separate office and retail permit demand");
            state.Money=0;sim.Step();
            Check(state.Debt==58000 && state.Money==10000 && sim.EmergencyLoan==10000,"Automatic financing");
            state.Debt=sim.CreditLimit;state.Money=0;sim.Step();
            int last=state.Day;sim.Step();
            Check(state.Insolvent && state.Day==last,"Insolvency stops time");
        }
    }
}
