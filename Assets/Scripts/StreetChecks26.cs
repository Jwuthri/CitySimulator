#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace Haven {
    internal sealed partial class HousingBook {
        internal Action<HousingProject,long,long> payerAudit;
        partial void TracePermit(HousingProject p,long prior,long after)=>payerAudit?.Invoke(p,prior,after);
        internal Action<long,int,long,long> receiptAudit;
        partial void TraceReceipt(long address,int source,long gross,long share)=>receiptAudit?.Invoke(address,source,gross,share);
    }
    public static partial class StreetChecks23 {
        static void Guard26(){
            if(UnityEditor.EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode only");
        }
        internal static int Crew26(CitySim city,int yard){
            int hired=0;
            for(int i=city.Tiles[yard].jobs;i<2;i++){
                var pool=new List<Citizen>();
                city.Candidates(yard,false,pool);
                if(pool.Count==0)city.Candidates(yard,true,pool);
                if(pool.Count==0)break;
                var worker=pool[0];
                Require(city.Recruit(yard,worker.Id,worker.Work),"187 stale applicant");
                hired++;
            }
            return hired;
        }
        public static void Phase26(){
            Check26();Found26();
        }
        public static void Check26(){
            Guard26();Check25();
            Mayor.CheckBudget26();
            var lot=new Tile{kind=Kind.Homes,level=1,value=51,parcel=new ParcelFit{span=100,area=293}};
            Require(CityStats.Assessment(lot)==14943,"185 completed vacant irregular site");
            lot.build=3;Require(CityStats.Assessment(lot)==0,"185 building");
            lot.build=0;lot.level=0;Require(CityStats.Assessment(lot)==0,"185 unbuilt");
            lot.level=1;lot.mapped=true;Require(CityStats.Assessment(lot)==0,"185 mapped");
            var old=new CityBill{landKnown=true,land=7};
            var changed=new CityBill{landKnown=true,land=19};
            Require(old.LargestChange(changed,0)==(20,12),"185 driver");
            var past=JsonUtility.FromJson<CityMonth>("{\"day\":30}");
            Require(!past.opening.known,"189 legacy");
            OpeningRecord record=default;
            for(int i=1;i<=30;i++){
                var sample=new ServiceSample{day=i,sites=new[]{123,i==5?2<<20:0}};
                var w=new WasteDay{day=i,opening=40,backlog=37,newWaste=5,loads=new[]{
                    new Pickup{units=i==7?4:5},new Pickup{units=3,arrears=true}}};
                record.Observe(i,i==5,w,0,sample);
                if(i==15)record=JsonUtility.FromJson<OpeningRecord>(JsonUtility.ToJson(record));
            }
            Require(record.days==30&&record.firstDay==5&&record.door==123&&record.outages==1&&record.missed==1&&record.growth==0&&record.oldCleared==90,"189 service recovery");
            Audit26();
            Debug.Log("Street26 PASS control, land, payers, crews, bills and reload");
        }
        static void CheckFour26(string json){
            var branch=JsonUtility.FromJson<Decision>(json);
            using var sim=new CitySim(branch.tiles,Side,branch.state);
            var s=sim.State;
            s.LandRate=5;sim.Refresh();
            sim.Tiles[Lot(12,21)].serviceCut=sim.Tiles[Lot(13,21)].serviceCut=80;
            sim.Refresh();sim.Repay();Purchase(sim,28,4);
            for(int i=1;i<=360;i++){
                if(i%30==1)Crew26(sim,Lot(23,21));
                sim.Step();
            }
            var close=s.MonthlyAccounts[^1];
            Require(close.opening.recurring==-9&&close.opening.streak==0&&close.bill.roads==47,"189 four-title loss");
            long total=0;
            for(int i=1;i<=30;i++){
                if(i==16){int cash=s.Money;s.LandRate=8;sim.Refresh();Require(s.Money==cash,"185 speculative posting");}
                sim.Step();total+=sim.Stats.LandTax;
            }
            var month=s.MonthlyAccounts[^1];
            Require(month.opening.landRates==total&&total<month.bill.land*30L,"185 midmonth rate");
        }
        public static void Audit26(){
            Guard26();
            using var payers=new StreamWriter(Path.Combine(Folder,"payers.csv"));
            payers.WriteLine("layout,period,address,developer,works,feePercent,before,after,fee");
            using var ledger=new StreamWriter(Path.Combine(Folder,"audit.csv"));
            using var receipts=new StreamWriter(Path.Combine(Folder,"receipts.csv"));
            ledger.WriteLine("layout,event,day,cash,debt,construction,landSales,operations,interest,netBorrowed,reserveDraw,fundInterest,permits,transfers,property,aid,netHousing,other,residual");
            receipts.WriteLine("layout,period,address,local,source,gross,cityShare");
            foreach(bool homes in new[]{false,true}){
                string layout=homes?"homes":"mixed";
                using var town=new CitySim(new Tile[Side*Side],Side,CityState.Founded());
                var start=CashBasis.At(town.State);
                void Watch(CitySim sim,string period){
                    sim.Book.payerAudit=(p,before,after)=>{
                        Require(before-after==(long)p.cost*(1+p.levy)/100,"183 developer debit");
                        payers.WriteLine($"{layout},{period},{p.address},{p.developer},{p.cost},{1+p.levy},{before},{after},{before-after}");
                    };
                    sim.Book.receiptAudit=(id,source,gross,share)=>{
                        if(gross!=0)receipts.WriteLine($"{layout},{period},{id},{(id<0?1:0)},{source},{gross},{share}");
                    };
                }
                void Log(CityState s,string label){
                    var e=CashBasis.At(s);var a=start.sources;var b=e.sources;
                    Require(start.Unexplained(s)==0,"183 "+label);
                    ledger.WriteLine($"{layout},{label},{s.Day},{s.Money},{s.Debt},{e.edits-start.edits},{e.sales-start.sales},{e.operations-start.operations},{e.interest-start.interest},{e.debt-start.debt},{start.reserve-e.reserve},{e.yieldPaid-start.yieldPaid},{b.permits-a.permits},{b.transfers-a.transfers},{b.property-a.property},{b.aid-a.aid},{e.housing-start.housing},{e.other-start.other},{start.Unexplained(s)}");
                    start=e;
                }
                Watch(town,"founding");
                int setup=Purchase(town,20,16,homes,23);
                Log(town.State,"foundation");
                int affordable=0;
                for(int i=1;i<=90;i++){
                    town.Step();var s=town.State;
                    if(affordable==0&&s.Money>=s.Debt+1460){affordable=i;Log(s,"affordable");}
                    if(i%30==0)Log(s,"close");
                }
                string save=JsonUtility.ToJson(new Decision{state=town.CaptureState(),tiles=town.Tiles,side=Side});
                if(!homes)CheckFour26(save);
                var branch=JsonUtility.FromJson<Decision>(save);
                using var city=new CitySim(branch.tiles,Side,branch.state);
                Watch(city,"second");var state=city.State;
                state.LandRate=5;city.Refresh();
                city.Tiles[Lot(12,21)].serviceCut=city.Tiles[Lot(13,21)].serviceCut=80;
                city.Refresh();Log(state,"policy");
                int paid=city.Repay();Log(state,"repay");
                int cost=Purchase(city,28,16);
                Require(cost==1460&&state.Money>0&&state.Debt==0,"183 order");
                Log(state,"second");
                int yard=Lot(23,21);
                var station=city.Tiles[yard];int slots=Catalog.JobCapacity(station)-station.jobs;
                var options=city.YardApplicants(yard,station.group,slots);
                Require(homes?station.jobs>=2:options.Count==2&&options[0].Id!=options[1].Id,"187 distinct workers");
                if(!homes){
                    Require(city.YardApplicants(yard,station.group,1).Count==1,"187 only one slot");
                    var remote=new CollectionStudy(city,Side,false);
                    remote.groups.Add(station.group);remote.requests[Lot(40,40)]=(1,-1);remote.Collect(full:true);
                    Require(!remote.reachable.Contains(Lot(40,40))&&remote.Served==0,"187 unreachable");
                    foreach(var c in options)Debug.Log($"Street26 candidate {c.Id} prior {c.Work}");
                }
                int hired=Crew26(city,yard);
                if(!homes)Require(!city.Recruit(yard,options[0].Id,options[0].Work),"187 stale hire");
                int opening=state.Money;
                for(int i=1;i<=720;i++){
                    if(i>1&&i%30==1)Crew26(city,Lot(23,21));
                    city.Step();
                    Require(start.Unexplained(state)==0,"183 daily cash");
                    if(i%30==0){
                        var result=state.MonthlyAccounts[^1].opening;
                        Require(result.known&&result.streak==Math.Max(0,i/30-(homes?1:0)),"189 streak "+i+" "+result.streak);
                        if(result.streak==3){
                            var reload=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(city.CaptureState()));
                            Require(reload.MonthlyAccounts[^1].opening.streak==3,"189 reload");
                            Debug.Log($"Street26 {layout} three serviced closes at {i}");
                        }
                        var ids=new HashSet<int>(state.rows[1].lots);
                        city.StreetShare(ids,out _,out int local,out int rest);
                        Require(local>0&&rest>=0&&local+rest==city.Stats.LandTax,"185 street");
                    }
                    if(i==30){
                        var m=state.MonthlyAccounts[^1];
                        Debug.Log($"Street26 {layout} setup {setup} first affordable {affordable} repaid {paid} hired {hired} opening {opening} close {state.Money} operations {m.paid} other {state.Money-opening-m.paid}");
                        Require(state.Money-opening-m.paid==(homes?29447:28067)&&m.paid==(homes?-18:68),"183 first bill");
                        Require(m.bill.roads==47&&m.bill.power==17&&m.bill.water==12&&city.Stats.PowerCapacity==156&&city.Stats.WaterCapacity==156,"186 supply");
                        Log(state,"firstBill");city.Book.receiptAudit=null;city.Book.payerAudit=null;
                    }
                }
                Log(state,"end");
            }
        }
    }
}
#endif
