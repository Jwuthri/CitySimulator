using System;
using System.IO;
using System.Collections;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator AzureNeighbourhoodFlight(Func<string,IEnumerator> shot,string dir){
            int errors=0;
            void Check(bool ok,string label){
                if(!ok){Debug.LogError("Azure15 failed "+label);errors++;}
                else Debug.Log("Azure15 passed "+label);
            }
            SetSpeed(0);Close();clock=11;localTime=12;compactHud=true;largerText=Screen.width<=1280;cycle=hideUI=false;
            int home=-1,shop=-1,clinic=-1;
            for(int j=0;j<sim.BuildingCount;j++){
                int id=sim.BuildingId(j);var t=tiles[id];
                if(!CardLot(id)||t.build>0||!t.connected||!t.power||!t.water)continue;
                if(t.kind==Kind.Homes&&t.people>0&&Catalog.Capacity(t)-t.people>=2&&!Viability.Protected(t)&&home<0)home=id;
                if(t.kind==Kind.Shops&&sim.Report(id).Kind==Kind.Shops&&
                    (shop<0||sim.Report(id).Demand>sim.Report(shop).Demand))shop=id;
                if(t.kind==Kind.Clinic&&(clinic<0||t.jobs>tiles[clinic].jobs))clinic=id;
            }
            Check(home>=0&&shop>=0,"occupied home and retail site");
            if(home<0||shop<0)yield break;
            void Aim(int at){
                focus=goal=Pos(at%N,at/N)+Vector3.up*4;distance=goalDistance=115;angle=goalAngle=-23;tilt=goalTilt=38;
                PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            var r=new Operations{Kind=Kind.Shops,Demand=8,Crew=new Workforce{Output=100,Hired=1},
                firstShift=24,lastShift=72,Today=new OperatingTotals{Missed=8}};
            var line=RegisterLine.Read(r,1440,0,0);
            Check(line.stock==8&&line.staff==0,"staffed shop with empty shelves");
            r.Crew=default;line=RegisterLine.Read(r,1440,0,50);
            Check(line.staff==8&&line.stock==0,"stocked shop with no staff");
            r.Crew=new Workforce{Output=100,Hired=1};r.Demand=1;r.Today=new OperatingTotals{Customers=1};
            line=RegisterLine.Read(r,1440,1,50);
            Check(line.paid==1&&line.staff+line.stock+line.closed+line.unknown==0,"low demand without a supply failure");
            Aim(shop);Neighbourhood(shop,0);UpdateDesk();yield return shot("Shop");
            Check(panel==Panel.Neighbourhood&&!frozen&&deskAddress==shop,"live neighbourhood HUD");
            var model=view.streetLibrary[8];
            Check(model.ForDetail(false).IsKeywordEnabled("HAVEN_RIG")&&
                model.ForDetail(true).IsKeywordEnabled("HAVEN_FACE"),"facial stream confined to close meshes");
            Check(trading.local[0]+trading.local[1]+trading.local[2]>0,"opening household spending groups");
            line=trading.till[3];
            Check(line.paid==trading.report.Today.Customers&&line.staff+line.stock+line.closed+line.unknown==trading.report.Today.Missed,"daily register reconciled");
            LogNeighbourhood(shop,"Track the register");
            if(clinic>=0)Aim(clinic);
            Neighbourhood(clinic,1);UpdateDesk();yield return shot("Care");
            Check(zones.Exists(z=>z.lot<0),"unserved areas visible");
            if(clinic>=0){
                string reason=sim.BeginCare(clinic,-1,1,false,720);
                Check(reason==null,"schedule clinic "+reason);
                if(reason==null)LogNeighbourhood(clinic,"Extra day shift",null,CareOrder.Cost);
            }
            Close();Aim(home);
            tiles[home].condition.closed=Math.Min(Catalog.Capacity(tiles[home])/2,Catalog.Capacity(tiles[home])-tiles[home].people);
            tiles[home].condition.valueDays=120;sim.Refresh();view.Changed();
            int cash=wallet.Money,prior=decisions.Count;
            Neighbourhood(home,2);UpdateDesk();yield return shot("Homes");
            Check(cash==wallet.Money&&prior==decisions.Count,"renewal comparison is read-only");
            var quote=PriceWork(home,Intervention.Repair);
            Check(OrderWork(home,Intervention.Repair)&&wallet.Money==cash-quote.cost,"one repair posting "+quote.error);
            var order=decisions.Find(d=>d.lot==home&&d.doors?.Length>0);
            Check(order!=null,"before repair household readings");
            string path=Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".tide");
            try{WriteSave(path,SnapshotNow());Begin(false,ReadSave(path));}
            finally{if(File.Exists(path))File.Delete(path);}
            SetSpeed(0);Close();
            var copy=decisions.Find(d=>d.lot==home&&d.doors?.Length>0);
            Check(copy!=null&&order!=null&&copy.doors.Length==order.doors.Length&&
                JsonUtility.ToJson(copy.doors[0])==JsonUtility.ToJson(order.doors[0]),"household baseline survives reload");
            do AdvanceCityDay();while(wallet.Day%30!=0);
            int paid=wallet.Money,entries=decisions.Count;
            UpdateDecisions();UpdateDecisions();
            Check(entries==decisions.Count&&wallet.Money==paid&&copy?.results?.Length>0&&copy.closedDay==wallet.Day,"month closes once with tracked households");
            Aim(home);Neighbourhood(home,2);yield return shot("Residents");
            Neighbourhood(home,3);yield return shot("Close");
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-careYear")>=0)CareYear(dir,Check);
            Debug.Log("Azure15 finished "+errors+" errors");
        }

        static void CareYear(string dir,Action<bool,string> check){
            const int n=16,home=7*n+5,clinic=home+1,other=clinic+2;
            var map=new Tile[n*n];
            for(int x=2;x<12;x++)map[8*n+x].kind=Kind.Road;
            map[home]=new Tile{kind=Kind.Homes,people=192,level=5};
            map[other]=map[clinic]=new Tile{kind=Kind.Clinic,design=1};
            map[home+n*2].kind=Kind.Power;map[clinic+n*2].kind=Kind.Water;
            map[n*13+6]=new Tile{kind=Kind.Homes,people=6,level=2};
            for(int x=4;x<9;x++)map[n*14+x].kind=Kind.Road;
            var people=new CitizenRecord[198];
            for(int i=0;i<people.Length;i++)people[i]=new CitizenRecord{Id=i+1,Home=i<192?home:n*13+6,
                Work=i==0?clinic:i==1?other:-1,BirthDay=(i<2?-30:-70)*360};
            var queue=new Handover[44];
            for(int i=0;i<queue.Length;i++)queue[i]=new Handover{Slot=i+2,Id=i+3,Address=clinic+1,
                Visit=new Visit{Priority=i<20?Acuity.Urgent:Acuity.Routine,Service=Department.General,
                    Call=-46+i,Dispatch=-46+i,Travel=5,Arrival=-41+i,
                    Start=Visit.Pending,Finish=Visit.Pending,Leave=Visit.Pending}};
            string json=JsonUtility.ToJson(new CityState{Citizens=people,HospitalCases=queue,Money=3000000});
            using var csv=new StreamWriter(Path.Combine(dir,"CareYear.csv"));
            csv.WriteLine("branch,day,clinic,residents,patients,booked,waiting,urgent,urgentMinutes,oldest,median,p90,treated,legs,trialPaid,operatingExpenseToDate");
            foreach(string name in new[]{"control","shift","referral"}){
                using var city=new CitySim((Tile[])map.Clone(),n,JsonUtility.FromJson<CityState>(json));
                var state=city.State;
                if(name!="control"){
                    string issue=city.BeginCare(clinic,name=="shift"?-1:other,1,true,480);
                    check(issue==null,name+" scheduled "+issue);
                    check(city.BeginCare(clinic,-1,1,false,480)!=null,"duplicate contract rejected");
                }
                long annual=0,cost=0;
                int carry=state.BalanceRemainder;
                bool reconciled=true,capacity=true;
                for(int day=0;day<=365;day++){
                    if(day>0)city.Step();
                    if(day>0&&day%30==0){
                        var row=ReviewRules.Month(state.MonthlyAccounts,day);
                        reconciled&=row.flowsKnown&&row.earnedRates-row.spentRates+carry==30L*row.paid+state.BalanceRemainder;
                        carry=state.BalanceRemainder;annual+=row.paid;cost+=row.spentRates;
                    }
                    if(day==30&&name!="control"){
                        var trial=state.clinicOrder;int medal=state.careMedalYear,funds=state.Money;
                        city.Refresh();
                        check(trial.complete&&trial.Equals(state.clinicOrder)&&medal==state.careMedalYear&&funds==state.Money,
                            name+" result cannot settle twice");
                        var fork=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(city.CaptureState()));
                        using var replay=new CitySim((Tile[])city.Tiles.Clone(),n,fork);
                        check(replay.State.careMedalYear==medal&&replay.State.clinicOrder.Equals(trial)&&
                            replay.State.Money==funds,name+" closed trial survives fork");
                    }
                    if(day==30)check(state.clinicOrder.paid==(name=="shift"?900:0),name+" trial expense "+state.clinicOrder.paid);
                    if(day!=0&&day!=1&&day!=7&&day!=30&&day!=90&&day!=360&&day!=365)continue;
                    foreach(var z in city.Catchments(720)){
                        if(day==0&&z.lot==-1)check(z.residents>=6,name+" disconnected neighbourhood");
                        capacity&=z.waiting+z.active+z.treated==z.patients&&z.active<=2;
                        csv.WriteLine($"{name},{day},{z.lot},{z.residents},{z.patients},{z.booked},{z.waiting},{z.urgent},{z.urgentWait},{z.oldest},{z.Percentile(50)},{z.Percentile(90)},{z.treated},{z.legs},{state.clinicOrder.paid},{(cost+state.spentRates)/30}");
                    }
                }
                check(capacity,name+" patients and treatment slots");
                check(reconciled&&new AnnualReview(state.MonthlyAccounts,360).paid==annual&&state.flowDays==5,name+" twelve monthly postings, annual ledger and five stress days");
            }
        }
    }
}
