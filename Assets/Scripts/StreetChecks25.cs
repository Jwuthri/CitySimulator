#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace Haven {
    internal sealed partial class HousingBook {
        internal void CheckCityShare(){
            var start=CashBasis.At(State);
            // Local permit, transfer, recurring property and aid. Repeat outside the city.
            foreach(long address in new long[]{-1,1}){
                Tax(address,501,1);Tax(address,303,2);Tax(address,203);Grant(address,105);
                PayTreasury();
            }
            var f=State.housingFlows;
            if(f.permits-start.sources.permits!=506||f.transfers-start.sources.transfers!=306||
                f.property-start.sources.property!=205||f.aid-start.sources.aid!=107||
                State.Money-start.cash!=910||start.Unexplained(State)!=0)
                throw new InvalidOperationException("175 housing cash posting");
            Debug.Log("Street25 175 local +902, regional +8, net +910, residual 0");
        }
    }
    public sealed partial class Mayor {
        void CheckPlans25(int price,StreetYield income){
            var a=StreetSnapshot();
            var x=heldServices[Kind.Waste].plot.ring[0].x;
            works.start=42;works.handle=51;works.pSize=2;works.powerBudget=30;
            pinnedLots.Clear();heldServices[Kind.Waste].plot.ring[0].x+=5;
            var b=StreetSnapshot();
            for(int i=0;i<2;i++){
                b();
                StreetChecks23.Check(works.start==42&&works.handle==51&&works.pSize==2&&works.powerBudget==30&&
                    heldServices[Kind.Waste].plot.ring[0].x==x+5&&pinnedLots.Count==0,"177 alternative contents");
                a();
                var restored=SurveyWorks();
                Debug.Log($"Street25 A {works.start} {works.handle} {works.pSize} {works.powerBudget} delta {heldServices[Kind.Waste].plot.ring[0].x-x} pins {pinnedLots.Count} cost {restored.price}/{price} {restored.error}");
                StreetChecks23.Check(works.start==-1&&works.handle==-1&&works.pSize==1&&works.powerBudget==0&&
                    heldServices[Kind.Waste].plot.ring[0].x==x&&pinnedLots.Count==4&&restored.price==price,"177 original contents");
            }
            pinnedLots.Remove(RowId(2));stageStroke.Add(RowId(2));includeStroke=false;
            var live=CompareSelection(true);
            StreetChecks23.Check(!live.unavailable&&live.capital==price+3*Catalog.Price(reviewTiles[0])&&
                live.revenue.ceiling<income.ceiling&&stageStroke.Count==1&&reviewTiles.Count==4&&skipped.Count==0,"180 drag preview retains draft");
            stageStroke.Clear();a();
            StreetChecks23.Check(income.ceiling>0&&income.eligible<=income.ceiling&&income.blocked>=0&&wallet.Money==10000,"180 disconnected supply and no forecast receipts");
        }
    }
    public static partial class StreetChecks23 {
        static void Require(bool ok,string why){
            if(!ok)throw new InvalidOperationException("Street25 "+why);
        }
        static void AuditMoney(){
            using(var ledger=new CitySim(new Tile[Side*Side],Side,CityState.Founded()))ledger.Book.CheckCityShare();
            var old=LoadTown("homes");
            old.state.MonthlyAccounts=null;
            using var city=new CitySim(old.tiles,Side,old.state);
            var start=CashBasis.At(city.State);
            long paid=0;
            void Advance(CitySim sim){
                var s=sim.State;
                long carry=s.BalanceRemainder;
                int service=s.DebtService;
                sim.Step();
                long amount=carry+sim.Stats.Net+s.DebtService;
                paid+=amount/30;
                Require(s.BalanceRemainder==amount%30&&s.paidOperations-start.operations==paid&&start.Unexplained(s)==0,"175 accrual day "+s.Day);
                if(s.Day%30==0){
                    var close=s.MonthlyAccounts[^1];
                    Require(close.service==service&&close.paid==paid&&close.flowsKnown,"175 closing debt");
                }
            }
            for(int i=0;i<15;i++)Advance(city);
            var saved=JsonUtility.FromJson<Decision>(JsonUtility.ToJson(new Decision{state=city.CaptureState(),tiles=city.Tiles}));
            using var loaded=new CitySim(saved.tiles,Side,saved.state);
            for(int i=0;i<15;i++){Advance(loaded);city.Step();}
            var end=loaded.State;
            Require(CashBasis.At(end).Equals(CashBasis.At(city.State))&&end.BalanceRemainder==city.State.BalanceRemainder,"175 mid-month reload");
            Debug.Log($"Street25 PASS 175 legacy day 90, reload 105, close 120 operations {paid} service {end.MonthlyAccounts[^1].service}");
        }
        static void CheckBill(CitySim sim){
            var bill=sim.CurrentBill;
            int[] costs=new int[10];
            foreach(var site in sim.BillSites())costs[CityBill.Group(site.kind)]+=site.amount;
            for(int i=0;i<7;i++)Require(costs[i]==bill.Cost(i),"176 bill "+i);
            Require(bill.Total+sim.State.DebtService==sim.Stats.Expenses,"176 expenses");
            var ids=new HashSet<int>(sim.State.rows[0].lots);
            var share=sim.StreetShare(ids,out var rest);
            ids.Clear();
            for(int j=0;j<sim.BuildingCount;j++){
                int id=sim.BuildingId(j);
                if(Array.IndexOf(sim.State.rows[0].lots,id)<0)ids.Add(id);
            }
            var other=sim.StreetShare(ids,out var first);
            for(int k=0;k<9;k++)Require(share[k]==first[k]&&other[k]==rest[k]&&share[k]+other[k]==bill.taxes[k],"179 tax band "+k);
        }
        public static void Recovery25(){
            Check25();
            using(var rows=new StreamWriter(Path.Combine(Folder,"after.csv"))){
                Compare(false,"control",rows);Compare(true,"control",rows);Compare(true,"location",rows);
            }
            using var town=new CitySim(new Tile[Side*Side],Side,CityState.Founded());
            Purchase(town,20,16,true,23);
            for(int i=0;i<90;i++)town.Step();
            var state=town.CaptureState();
            var saved=JsonUtility.ToJson(new Decision{state=state,tiles=town.Tiles});
            var prior=new Dictionary<int,int>();
            foreach(var c in state.Citizens)prior[c.Id]=c.Work;
            using var sheet=new StreamWriter(Path.Combine(Folder,"recovery.csv"));
            sheet.WriteLine("action,buy,age,capital,paidEarly,cashAfterOrder,cash,operations,debtPaid,property,recurring,retained,transfers,employed,attendance,customers1,customers2,arrears,missed1,missed2,pile,roads,power,water,yard,school,residual,occupied1,occupied2,debt,rateCode,rateImpact");
            foreach(string action in new[]{"base","infill","mix","lowTaxUp","repay"}){
                foreach(bool buy in new[]{false,true}){
                    var branch=JsonUtility.FromJson<Decision>(saved);
                    using var sim=new CitySim(branch.tiles,Side,branch.state);
                    var s=sim.State;var start=CashBasis.At(s);
                    int paid=0,price=0;
                    if(action=="lowTaxUp")sim.SetTax(0,s.Rates.Low+1);
                    if(action=="repay"){
                        Require(s.Money>s.Debt+1500,"181 affordable repayment");paid=sim.Repay();
                    }
                    var plan=sim.CurrentBill;int debtQuote=s.DebtService;
                    if(buy){
                        price=Purchase(sim,28,16,action=="mix");
                        plan.roads+=27*Catalog.FullUpkeep(sim.Tiles[Lot(11,28)]);
                        s.rows[1].budget=new BlockBudget{orderRates=plan,orderDebt=debtQuote,serviceQuote=sim.ServiceQuote()};
                    }
                    if(action=="infill")price+=Purchase(sim,20,4,infill:true);
                    int opening=s.Money;
                    for(int day=1;day<=720;day++){
                        sim.Step();
                        Require(s.Day==90+day&&start.Unexplained(s)==0,"181 day "+day);
                        if(day!=30&&day!=90&&day!=360&&day!=720)continue;
                        CheckBill(sim);
                        var close=s.MonthlyAccounts[^1];var bill=close.bill;
                        long property=close.settled.sources.property-s.previousClose.sources.property;
                        if(buy&&day==30){
                            var b=s.rows[1].budget;
                            Require(b.serviceQuote==null,"181 released service baseline");
                            if(action=="mix")Require(b.firstSite.id==Lot(15,21),"181 school driver");
                            if(action=="base")Require(b.firstContributor>0&&s.rows[1].Use(b.firstContributor-1)==Kind.Industry,"181 industry driver");
                        }
                        int retained=0,transfers=0;
                        foreach(var c in sim.CaptureState().Citizens){
                            if(!prior.TryGetValue(c.Id,out int from))continue;
                            retained++;if(from>=0&&c.Work>=0&&from!=c.Work)transfers++;
                        }
                        long arrears=0;
                        for(int i=0;i<sim.Market.Households;i++)arrears+=sim.Account(i).Arrears;
                        int buyers1=0,buyers2=0,miss1=0,miss2=0,occupied1=0,occupied2=0;
                        var (code,impact)=plan.LargestChange(bill,close.service-debtQuote);
                        if(buy&&day==30)Require(s.rows[1].budget.firstOccupied==s.rows[1].now.occupied&&plan.roads==bill.roads,"181 opening and roads");
                        for(int i=0;i<s.rows.Length;i++){
                            int count=0;
                            foreach(int id in s.rows[i].lots)
                                if(sim.Tiles[id].kind==Kind.Shops)count+=sim.Report(id).Today.Customers;
                            if(buy&&i==1){occupied2=s.rows[i].now.occupied;buyers2=count;miss2=sim.StreetMisses(s.rows[i]);}
                            else{occupied1+=s.rows[i].now.occupied;buyers1+=count;miss1+=sim.StreetMisses(s.rows[i]);}
                        }
                        int pupils=sim.Report(Lot(15,21)).Today.Attendance;
                        sheet.WriteLine($"{action},{(buy?16:0)},{day},{price},{paid},{opening},{s.Money},{close.paid},{close.service},{property},{close.Recurring(property)},{retained},{transfers},{sim.Stats.Employed},{pupils},{buyers1},{buyers2},{arrears},{miss1},{miss2},{sim.LastWaste.backlog},{bill.roads},{bill.power},{bill.water},{bill.waste},{bill.schools},{start.Unexplained(s)},{occupied1},{occupied2},{s.Debt},{code},{impact}");
                    }
                    sheet.Flush();Debug.Log($"Street25 PASS 181 {action} buy {buy}");
                }
            }
        }
        public static void Check25(){
            if(UnityEditor.EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode only");
            AuditMoney();
            var steps=new Mayor.UtilitySteps();
            var plant=new Tile{kind=Kind.Power,level=1,design=1};
            steps.Add(0,0);steps.Add(7,-157);
            Require(steps.Minimum(plant,6)==30&&steps.Check(6,156).first==7&&steps.Minimum(plant,8)==0,"178 queued loads");
            var expected=new CityBill{roads=47,power=81};
            var actual=new CityBill{roads=47,power=85,taxes=new TaxBands{Low=13}};
            Require(expected.LargestChange(actual,0)==(10,13)&&expected.LargestChange(actual,14)==(19,-14),"181 first close tax and debt");
            actual.schools=19;
            Require(expected.LargestChange(actual,0)==(4,-19),"181 first close service");
            Mayor.CheckDraft23();
            var mixed=new Tile{kind=Kind.Homes,design=4,level=1,people=6,jobs=2};
            var bands=CitySim.TaxBase(mixed,new HomeRoll{low=4,middle=2});
            Require(bands.Low>0&&bands.Middle>0&&bands.Shops+bands.AdvancedShops>0,"179 mixed");
            mixed.build=1;
            Require(CitySim.TaxBase(mixed,default).Total==0,"179 under construction");
            using var sim=new CitySim(new Tile[Side*Side],Side,CityState.Founded());
            Purchase(sim,20,16,true,23);
            int power=Lot(12,21);sim.Tiles[power].serviceCut=70;sim.Refresh();
            for(int day=0;day<30;day++)sim.Step();
            var closed=sim.State.MonthlyAccounts[^1].bill;
            Require(closed.known&&closed.power==Catalog.Upkeep(sim.Tiles[power])&&Catalog.Supply(sim.Tiles[power])==234,"178 funding at close");
            CheckBill(sim);
            Debug.Log("Street25 PASS 176–180 bill, plans, funding, tax, bound. 30% power "+closed.power);
        }
    }
}
#endif
