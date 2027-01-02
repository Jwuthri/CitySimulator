#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Haven {
    public static partial class StreetChecks23 {
        public static void Phase31(){
            Guard26();
            var r=new Operations{Month=new OperatingTotals{Days=3,Profit=-45},Capital=200};
            Check(r.CashRisk&&r.Troubled&&!r.Losing,"223 early warning");
            r.ClosedUntil=70;r.LastRefusal=TenantWait.Staff;
            Check(!r.Troubled&&r.ViewingNote.Contains("workers"),"228 closed premises");
            var old=JsonUtility.FromJson<ClosedFirm>("{\"Jobs\":4}");
            Check(!old.Tracked&&old.Workers==null,"227 missing legacy roster");
            var map=Bay.Generated;
            var host=new GameObject("Inactive trade study");
            host.SetActive(false);
            try{
                var mayor=host.AddComponent<Mayor>();
                string folder=Environment.GetEnvironmentVariable("TIDE31");
                var baseline=File.ReadAllLines(Path.Combine(folder,"..","Block30","decade.csv"));
                string path=Path.Combine(folder,"decade.csv");
                using(var log=File.CreateText(path))
                using(var branch=File.CreateText(Path.Combine(folder,"choices.csv")))
                using(var exits=File.CreateText(Path.Combine(folder,"closures.csv"))){
                    log.AutoFlush=branch.AutoFlush=exits.AutoFlush=true;
                    log.WriteLine(baseline[0]);
                    branch.WriteLine("layout,choice,lot,decisionDay,age,sameTenant,staff,posts,employed,burdened,displaced,cash,firmStaff,firmCapital,firmPayroll,closedDay,formerTeamEmployed,formerTeamUnknown,reoccupied");
                    exits.WriteLine("layout,lot,day,jobs,tracked,employed,seeking,inactive,unknown,returned,reoccupied,reason");
                    foreach(bool homes in new[]{false,true})mayor.Study31(homes,log,branch,exits);
                }
                Check(baseline.Length==23&&baseline.SequenceEqual(File.ReadAllLines(path)),"230 unchanged annual history");
            }finally{Bay.Generated=map;UnityEngine.Object.DestroyImmediate(host);}
        }
    }

    public sealed partial class Mayor {
        internal void Study31(bool homes,StreamWriter annual,StreamWriter branches,StreamWriter exits){
            string layout=homes?"homes":"mixed";
            string save=null;
            int chosen=-1,step=0,area=0,rank=0,refusals=0;
            void Monthly(CitySim town,int zone){
                area=zone;
                int day=town.State.Day;
                foreach(var lot in town.State.WorkHistory.firms.Keys.OrderBy(id=>id)){
                    if(town.NeighborhoodOf(lot)!=zone)continue;
                    var r=town.Report(lot);
                    if(r.Bankrupt){
                        if(r.LastRefusal!=TenantWait.None)refusals++;
                        continue;
                    }
                    if(r.Crew.Hired==0)continue;
                    Verify26(r.Today.Revenue-r.GoodsBill-r.DailyCosts==r.Today.Profit,"224 daily accounts "+lot);
                    Verify26(town.TradeDemand(lot) is >=-1 and <=100,"225 demand range");
                    int score=r.CashRisk?4:r.Losing?3:r.Weekly<0?2:1;
                    if(score<=rank||!town.ReviewPay(lot,-5,out _)&&!town.ReviewPay(lot,5,out _))continue;
                    rank=score;chosen=lot;step=r.WagePremium>CitySim.LowestPay?-5:5;
                    var snap=new FoundSave26{state=town.CaptureState(),land=new Landscape{version=1,seed=182,layout=3}};
                    for(int i=0;i<tiles.Length;i++)if(tiles[i].kind!=Kind.Empty){
                        snap.ids.Add(i);snap.changed.Add(tiles[i]);
                    }
                    save=JsonUtility.ToJson(snap);
                }
                if(day!=3630)return;
                var closed=town.State.ClosedFirms;
                Verify26(closed!=null&&closed.Length>0,"227 missing closure");
                var copy=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(town.CaptureState()));
                foreach(var f in closed.Where(f=>town.NeighborhoodOf(f.Lot)==zone)){
                    var c=town.TraceCrew(f);
                    var read=copy.ClosedFirms.First(x=>x.Lot==f.Lot&&x.Day==f.Day);
                    Verify26(f.Tracked&&f.Workers.Distinct().Count()==f.Workers.Length&&read.Workers.SequenceEqual(f.Workers)&&
                        read.Reoccupied==f.Reoccupied&&c.Count>=f.Jobs,"227 crew record");
                    exits.WriteLine($"{layout},{f.Lot},{f.Day},{f.Jobs},{f.Workers.Length},{c.employed},{c.seeking},{c.inactive},{c.unknown},{c.back},{f.Reoccupied},{f.Reason}");
                }
                if(homes){
                    var former=closed.First(f=>f.Lot==122617&&f.Jobs>0);
                    Verify26(former.Workers.Length==former.Jobs&&town.TraceCrew(former).employed==3,"227 staffed closure");
                    int before=(former.Day-1)/30*30;
                    Verify26(town.RecoveryAt(zone,before,out var a)&&a.staff==22&&town.RecoveryAt(zone,before+30,out var b)&&
                        b.staff==19&&!town.RecoveryAt(zone,before+90,out _),"229 recovery endpoints");
                    using var restored=new CitySim((Tile[])town.Tiles.Clone(),Grid.N,copy);
                    Verify26(restored.TraceCrew(restored.State.ClosedFirms.First(f=>f.Lot==former.Lot)).employed==3,"227 crew after reload");
                }else Verify26(refusals>0&&closed.Any(f=>f.Reoccupied>f.Day),"228 refusal and new tenant");
                Debug.Log($"Phase31 {layout} observed {refusals} monthly records with a refused viewing");
            }
            Observe29(homes,annual,Monthly);
            Verify26(save!=null,"230 no eligible payroll");
            foreach(bool change in new[]{false,true}){
                var snap=JsonUtility.FromJson<FoundSave26>(save);
                Bay.Generated=new GeneratedMap(snap.land);
                var map=Bay.Generated.tiles;
                for(int i=0;i<snap.ids.Count;i++)map[snap.ids[i]]=snap.changed[i];
                using var town=new CitySim(map,Grid.N,snap.state);
                sim=town;earth=EarthField.For(tiles);
                using var tube=new MetroNetwork(town,null,false);metro=tube;
                using var trains=new RailNetwork(town,null,false);rail=trains;
                int cash=wallet.Money;
                layer=Layer.Productivity;
                for(tradeMode=1;tradeMode<=2;tradeMode++){
                    insightRevision=-1;MeasureInsight();
                    int expected=tradeMode==1?town.Report(chosen).TradingScore:town.TradeDemand(chosen);
                    Verify26(insights.TryGetValue(chosen,out var sample)&&sample.Mean==expected,"225 mapped sample");
                }
                tradeMode=0;layer=Layer.Natural;
                firmList=3;ReadFirms();
                Verify26(firmLines.Any(f=>f.lot==chosen),"223 selected warning");
                ReadBusiness(chosen);
                Verify26(town.ReviewPay(chosen,step,out var q)&&cash==wallet.Money,"226 payroll preview");
                if(change){
                    Debug.Log($"Phase31 {layout} day {q.day} lot {chosen} {town.Report(chosen).TradingState} pay {q.from} to {q.to}, payroll {q.payroll} to {q.proposed}");
                    var wrong=q;wrong.employer.opened++;
                    Verify26(!town.ApplyPayReview(wrong),"226 reject wrong tenant");
                    Verify26(town.ApplyPayReview(q)&&town.Report(chosen).WagePremium==q.to&&wallet.Money==cash&&!town.ApplyPayReview(q),"226 apply and reject stale");
                }
                for(int age=1;age<=360;age++){
                    town.Step();
                    if(age!=30&&age!=90&&age!=360)continue;
                    Verify26(town.Neighborhood(area,out var p)&&p.day==q.day+age,"229 recovery close");
                    var f=town.Report(chosen);
                    bool same=Catalog.Business(f.Kind)&&!f.Bankrupt&&q.employer.Same(EmployerClose.At(chosen,tiles[chosen],f));
                    string result=same?$"{f.Crew.Hired},{f.Capital},{f.Payroll}":",,";
                    var exit=(wallet.ClosedFirms??Array.Empty<ClosedFirm>()).FirstOrDefault(c=>c.Lot==chosen&&c.Opened==q.employer.opened&&c.Day>q.day);
                    var crew=town.TraceCrew(exit);
                    string follow=exit.Tracked?$"{exit.Day},{crew.employed},{crew.unknown},{exit.Reoccupied}":",,,";
                    branches.WriteLine($"{layout},{(change?"pay":"wait")},{chosen},{q.day},{age},{same},{p.staff},{p.posts},{p.work.Employed},{p.burdened},{town.DisplacedFrom(area,age).Total},{wallet.Money},{result},{follow}");
                }
            }
        }
    }
}
#endif
