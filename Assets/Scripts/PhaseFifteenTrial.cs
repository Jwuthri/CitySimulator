using System;
using System.Collections;
using UnityEngine;
using static Haven.Grid;
namespace Haven {
    public sealed partial class Mayor {
        IEnumerator SecondBlockTrial(string source,int school,Func<string,IEnumerator> photo,Action<bool,string> check){
            void Pose(){
                goal=focus=new Vector3(852,0,864);tilt=goalTilt=52;angle=goalAngle=-9;distance=goalDistance=330;
                PlaceCamera();view.Changed();view.Rebuild(true);noticeEnd=0;
            }
            string reload=source+".mid";
            for(int branch=0;branch<4;branch++){
                Begin(false,ReadSave(source));Close();SetSpeed(0);SetSun(10.5f);
                var basis=CashBasis.At(wallet);
                int low=wallet.Money,quoted=0,eligible=0,online=0,key=wallet.rowNumber;
                if(branch>0){
                    PickTool(1);design[1]=0;editLanes=resurface=false;
                    anchor=Index(43,49);hover=Index(65,49);Preview();
                    if(problem!=null){check(false,"102 street "+problem);continue;}
                    quoted=price;Commit();anchor=-1;PickTool(0);
                    PickTool(2);freeShape=paintLots=false;rowLots=followRoad=holdNextRow=true;
                    design[2]=2;lotSettings[2]=LotRules.Preset(2);lotSettings[2].parking=0;
                    FixMetres(new Vector2Int(18,29));anchor=Index(48,50);hover=Index(59,50);Preview();Commit();
                    if(!reviewingRow||reviewSites.Count<4){check(false,"102 proposal "+problem);continue;}
                    works=new WorkPlan{start=Index(44,49),end=Index(44,58),active=true};
                    if(branch>=2){
                        int keep=(reviewSites.Count+1)/2;
                        while(reviewSites.Count>keep){rowIndex=reviewSites.Count-1;SkipLot();}
                    }
                    rowIndex=0;ReviewQuote();
                    if(rowError!=null){check(false,"102 works "+rowError);continue;}
                    eligible=afterCount;quoted+=rowBill+orderQuote.price;
                    if(SixteenQA){
                        frontageEdit=RecentFrontage();
                        check(frontageEdit!=null&&frontageEdit.price==quoted-rowBill-orderQuote.price,"103 frontage "+frontageEdit?.price);
                    }
                    if(branch==2){
                        Pose();streetStudy=true;ReviewQuote();blockTab=6;
                        yield return photo("Fifteen101First");
                        showFuture=true;ReviewQuote();yield return photo("Fifteen101All");
                    }
                    ApplyRow();
                    check(wallet.Money==basis.cash-quoted,"102 purchase "+branch+" quoted "+quoted);
                    low=wallet.Money;
                }
                long quietHousing=0;
                for(int d=1;d<=360;d++){
                    if(d==91&&branch==3){
                        bool ready=ResumeStage(wallet.rows[0]);check(ready,"102 resume");
                        if(ready){
                            for(int j=0;j<reviewSites.Count;j++){rowIndex=j;LowerStage();}
                            eligible+=afterCount;quoted+=rowBill;int cash=wallet.Money;
                            int due=rowBill;ApplyRow();check(wallet.Money==cash-due&&due>0,"102 revised debit "+due);
                            low=Math.Min(low,wallet.Money);
                        }
                    }
                    sim.Step();low=Math.Min(low,wallet.Money);
                    if(SixteenQA&&branch==2&&d==90)WriteSave(source+".decision",SnapshotNow());
                    if(d==45){WriteSave(reload,SnapshotNow());Begin(false,ReadSave(reload));Close();SetSpeed(0);}
                    if(d%16==0)yield return null;
                    if(branch>0&&online==0&&tiles[wallet.rows[0].lots[0]].power&&tiles[wallet.rows[0].lots[0]].water)online=d;
                    if(d==300)quietHousing=wallet.HousingRevenue-wallet.HousingSpending;
                    if(d!=30&&d!=90&&d!=120&&d!=360)continue;
                    int count=0,starts=0,occupied=0,residents=0,continuing=0,doors=0,usable=0;
                    foreach(var r in wallet.rows){
                        if(r.number<=key)continue;
                        count+=r.lots.Length;starts+=r.now.sold;occupied+=r.now.occupied;residents+=r.now.residents;
                        continuing+=r.families.staying;
                        foreach(int id in r.lots){
                            ParcelBook.For(tiles).sites.TryGetValue(id,out var p);
                            var lot=new ParkingLot(id,tiles[id],p?.street??sim.Frontage(id),p?.fit.yaw??view.LotFacing(id,tiles[id]),p);
                            if(lot.fromStreet!=null)doors++;
                            usable+=lot.usable;
                        }
                    }
                    int seats=tiles[school].jobs*Catalog.PupilsPerTeacher;
                    long residual=basis.Unexplained(wallet);
                    long paid=wallet.editSpend-basis.edits,net=wallet.HousingRevenue-wallet.HousingSpending;
                    Debug.Log($"Fifteen trial {branch} day {d} quoted {quoted} paid {paid} online {online} lots {count} eligible {eligible} starts {starts} occupied {occupied} residents {residents} continuing {continuing} seats {seats} doors {doors} bays {usable} balance {sim.Stats.Net} housing {net-basis.housing} earnings {wallet.fundIncome-basis.yieldPaid} debt {wallet.Debt} cash {wallet.Money} low {low} residual {residual} last60 {(d==360?net-quietHousing:0)}");
                    check(residual==0&&paid==quoted,"102 reconciled "+branch+" day "+d+" gap "+residual);
                }
                Pose();OpenProjects();blockPage=0;accountTab=1;
                yield return photo("Fifteen102-"+branch);
                if(branch==3){
                    streetFocus=true;blockTitle=0;goalTilt=tilt=24;goal=focus=Footprint.At(wallet.rows[0].lots[0],tiles[wallet.rows[0].lots[0]]).Center;
                    goalDistance=distance=113;PlaceCamera();view.Rebuild(true);
                    yield return photo("Fifteen102Street");streetFocus=false;
                    if(SixteenQA){
                        var totals=Summarize(wallet.rows[0].number);
                        check(totals.count==2&&totals.paid==quoted,"103 stages "+totals.count+" paid "+totals.paid);
                        Pose();accountTab=3;yield return photo("Sixteen103");accountTab=1;
                    }
                }
                Close();
            }
            Debug.Log("Fifteen trials finished");
        }
    }
}
