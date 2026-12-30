using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;

namespace Haven {
    public sealed partial class Mayor {
        IEnumerator PhaseSixteenTrial(string source,int school,Func<string,IEnumerator> photo,Action<bool,string> check){
            string file=source+".decision";
            void Pose(){
                goal=focus=new Vector3(898,0,808);tilt=goalTilt=40;angle=goalAngle=-12;distance=goalDistance=192;
                PlaceCamera();view.Changed();view.Rebuild(true);noticeEnd=0;
            }
            // Each start gets one immutable purchase decision. Only the choice
            // on the remaining five properties varies within the comparison.
            for(int start=0;start<3;start++){
                if(start>0){
                    file=source+".start"+start;
                    if(start==1){
                        var land=new Landscape{version=1,layout=3,seed=91457,forest=33};
                        var map=new GeneratedMap(land);
                        Begin(false,new Snapshot{generated=map,landscape=land,tiles=map.tiles,city="Pinefield",
                            focus=Pos(53,49),distance=220,angle=-12,tilt=50,clock=10,localTime=7.92f});
                    }else Begin(false);
                    Close();SetSpeed(0);
                    PickTool(1);editLanes=resurface=false;design[1]=0;anchor=Index(43,49);hover=Index(65,49);Preview();Commit();PickTool(0);
                    foreach(int kind in new[]{6,7}){
                        PickTool(kind);design[kind]=0;
                        var box=new Footprint(40+kind,48,1,1);
                        var plan=box.SizeTile(Choice(),box.Address);
                        BuildSite(box,plan,Catalog.Price(plan));PickTool(0);
                    }
                    PickTool(2);freeShape=paintLots=false;rowLots=followRoad=holdNextRow=true;
                    design[2]=2;lotSettings[2]=LotRules.Preset(2);lotSettings[2].parking=0;
                    FixMetres(new Vector2Int(18,29));anchor=Index(48,50);hover=Index(59,50);Preview();Commit();
                    if(!reviewingRow||reviewSites.Count!=10){check(false,"110 starter frontage "+start+" "+problem);continue;}
                    while(reviewSites.Count>5){rowIndex=reviewSites.Count-1;SkipLot();}
                    frontageEdit=RecentFrontage();ApplyRow();
                    for(int d=1;d<=90;d++){sim.Step();if(d%20==0)yield return null;}
                    check(wallet.rows!=null&&wallet.Debt<=10000,"110 starter "+start+" debt "+wallet.Debt);
                    WriteSave(file,SnapshotNow());
                }
                if(start==0){
                    // Independent roster check. Restore the untouched decision
                    // below before measuring any of the six fiscal branches.
                    Begin(false,ReadSave(file));Close();SetSpeed(0);
                    if(ResumeStage(wallet.rows[0])){
                        rowIndex=0;LowerStage();ChangeDraftUse(Kind.Industry);
                        int factory=RowId(0);ApplyRow();
                        for(int d=1;d<=180&&Catalog.FilledJobs(tiles[factory])==0;d++){
                            sim.Step();if(d%24==0)yield return null;
                        }
                        int crew=sim.Report(factory).Crew.Hired;
                        check(tiles[factory].kind==Kind.Industry&&crew>0&&StreetOccupancy(tiles[factory])==crew+" jobs filled","103 industry roster "+crew);
                    }
                }
                for(int mode=0;mode<6;mode++){
                    Begin(false,ReadSave(file));Close();SetSpeed(0);SetSun(10.5f);
                    var basis=CashBasis.At(wallet);var original=wallet.rows[0];int fee=0;
                    var before=new Dictionary<int,int>();
                    for(int i=0;sim.TryScheduled(i,out var citizen,out _);i++)before[citizen.Id]=citizen.Work;
                    if(mode!=0){
                        if(!ResumeStage(original)){check(false,"110 restore "+mode);continue;}
                        if(mode>=2)for(int i=0;i<reviewTiles.Count;i++){rowIndex=i;LowerStage();}
                        rowIndex=0;ReviewQuote();
                        if(mode>=3){
                            if(start==0&&mode==3){
                                Pose();blockTab=7;yield return photo("Sixteen105");
                                check(wallet.Money==basis.cash,"105 zero preview debit");
                            }
                            ChangeDraftUse(mode==4?Kind.Offices:Kind.Shops);
                            if(mode==5){rowIndex=1;ChangeDraftUse(Kind.Offices);rowIndex=0;ReviewQuote();}
                            if(!Catalog.Business(reviewTiles[0].kind)||rowError!=null){
                                check(false,"106 proposal "+mode+" "+rowError);continue;
                            }
                            if(mode==3&&start==0){
                                Pose();streetStudy=true;blockTab=6;ReviewQuote();yield return photo("Sixteen109Plan");
                            }
                            if(mode==5&&start==0){
                                Pose();blockTab=6;streetStudy=true;ReviewQuote();
                                int group=PlanGrid(0),pool=AvailableApplicants(group);
                                int first=RowId(0)<RowId(1)?0:1;
                                var firstJob=reviewTiles[first];firstJob.level=1;
                                int held=Eligible(permitList[first])?Catalog.JobCapacity(firstJob):0;
                                int left=ApplicantRoom(group,RowId(1-first));
                                check(left==Math.Max(0,pool-held)&&AvailableApplicants(0)==0,"105 competing employers "+pool+" less "+held+" leaves "+left);
                                yield return photo("Sixteen106");
                            }
                        }
                        fee=rowBill;ApplyRow();
                        check(basis.cash-wallet.Money==fee&&wallet.rows[0].parentBlock==original.number,"106 purchase "+mode+" paid "+fee);
                    }
                    int low=wallet.Money,streak=0,debtStreak=0,late=0,deliveries=0;
                    long monthOps=wallet.paidOperations;
                    bool captured=false,opened=false;
                    for(int d=1;d<=360;d++){
                        int service=wallet.DebtService;sim.Step();low=Math.Min(low,wallet.Money);
                        if(d%24==0)yield return null;
                        if(d==45){
                            WriteSave(source+".verify",SnapshotNow());Begin(false,ReadSave(source+".verify"));Close();SetSpeed(0);
                        }
                        var order=wallet.rows[0];
                        if(mode>=3)foreach(int id in order.lots)if(Catalog.Business(tiles[id].kind))deliveries+=sim.Report(id).Delivered;
                        if(start==0&&mode==3&&!opened&&tiles[order.lots[0]].level>0&&tiles[order.lots[0]].build==0){
                            opened=true;OpenProjects();blockPage=blockTitle=0;streetFocus=true;Pose();
                            yield return photo("Sixteen109Open");streetFocus=false;Close();
                        }
                        if(start==0&&mode==3&&!captured&&Catalog.FilledJobs(tiles[order.lots[0]])>0){
                            captured=true;OpenProjects();blockPage=blockTitle=0;streetFocus=true;Pose();
                            yield return photo("Sixteen109");
                            var shop=order.lots[0];
                            check(StreetOccupancy(tiles[shop])==sim.Report(shop).Crew.Hired+" jobs filled","109 staffed "+Catalog.FilledJobs(tiles[shop]));
                            detailAddress=order.lots[0];traceMode=0;traceSlot=0;traceRevision=-1;
                            float priorTime=localTime;localTime=18.5f;SetSun(18.5f);
                            for(int k=0;k<Catalog.FilledJobs(tiles[shop]);k++){
                                if(!sim.TryWorker(shop,k,out var worker)||WorkJourney(worker,out _,out _)=="No completed trip")continue;
                                traceSlot=k;break;
                            }
                            yield return photo("Sixteen109Trip");localTime=priorTime;SetSun(10.5f);detailAddress=-1;
                            yield return Press(110,584);
                            check(panel==Panel.Layers&&layer==Layer.Employment,"109 employment map");
                            yield return Press(480,118);
                            check(streetFocus&&panel==Panel.Projects&&wallet.rows[blockPage].lots[blockTitle]==shop,"109 back to employer");
                            streetFocus=false;Close();
                        }
                        int sold=order.now.sold+(mode==0?0:Array.Find(wallet.rows,r=>r.number==original.number).now.sold);
                        if(d==270)late=sold;
                        if(d%30!=0)continue;
                        long ops=wallet.paidOperations-monthOps;
                        monthOps=wallet.paidOperations;
                        streak=ops>0?streak+1:0;debtStreak=ops>service?debtStreak+1:0;
                        if(d!=30&&d!=90&&d!=120&&d!=360)continue;
                        var s=sim.Stats;
                        int newJobs=0,transfers=0,unfilled=0,travel=0;
                        if(mode>=3)foreach(int id in order.lots){
                            if(!Catalog.Business(tiles[id].kind))continue;
                            unfilled+=sim.Report(id).Crew.Vacancies;
                            for(int slot=0;slot<Catalog.FilledJobs(tiles[id]);slot++){
                                if(!sim.TryWorker(id,slot,out var worker))continue;
                                if(before.TryGetValue(worker.Id,out int old)&&old>=0)transfers++;else newJobs++;
                                travel+=worker.Commute;
                            }
                        }
                        var totals=Summarize(original.number);
                        string taxes="";for(int i=0;i<9;i++)taxes+=" tax"+i+" "+s.Taxes[i];
                        long net=wallet.HousingRevenue-wallet.HousingSpending-basis.housing;
                        long gap=basis.Unexplained(wallet);
                        Debug.Log($"Sixteen trial {mode} start {start} day {d} paid {wallet.editSpend-basis.edits} starts {(mode==0?0:order.now.sold)} occupied {totals.occupied} residents {totals.residents} hires {newJobs} transfers {transfers} unfilled {unfilled} travel {travel} teachers {(start==0?tiles[school].jobs:0)} attendance {(start==0?sim.Report(school).Today.Attendance:0)} deliveries {deliveries} spending {s.Expenses-wallet.DebtService} debtService {wallet.DebtService} core {s.Net+wallet.DebtService} net {s.Net} ops {ops} after {ops-service} housing {net} low {low} cash {wallet.Money} residual {gap} streak {streak} debtStreak {debtStreak} late {(d==360?sold-late:0)}"+taxes);
                        check(gap==0&&wallet.editSpend-basis.edits==fee,"110 reconciled "+start+" "+mode+" "+d);
                    }
                    if(start==0){
                        if(mode>=3){
                            foreach(int id in wallet.rows[0].lots)if(Catalog.Business(tiles[id].kind)){
                                int hired=sim.Report(id).Crew.Hired;
                                check(StreetOccupancy(tiles[id])==hired+" jobs filled","103 "+tiles[id].kind+" staff "+hired);
                            }
                        }
                        if(mode==3)check(captured,"109 live staffed street");
                        OpenProjects();accountTab=3;blockPage=0;Pose();
                        yield return photo("Sixteen110-"+mode);Close();
                    }
                }
            }
            Debug.Log("Sixteen finished");
        }
    }
}
