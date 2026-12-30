using System;
using System.Collections;
using UnityEngine;
using static Haven.Grid;
namespace Haven {
    public sealed partial class Mayor {
        IEnumerator CornerFlight(Func<string,IEnumerator> photo){
            void Check(bool ok,string label)=>Debug.Log("Corner "+(ok?"PASS ":"FAIL ")+label);
            void Pose(float x=852,float z=968,float range=245,float hour=10.5f){
                goal=focus=new Vector3(x,0,z);tilt=goalTilt=51;angle=goalAngle=-16;distance=goalDistance=range;
                SetSun(hour);PlaceCamera();view.Changed();view.Rebuild(true);noticeEnd=0;
            }
            string save=Application.temporaryCachePath+"/turn-"+Screen.width+".tide";
            void Reload(){WriteSave(save,SnapshotNow());Begin(false,ReadSave(save));Close();SetSpeed(0);}
            if(Screen.width<=1280)largerText=true;
            void Road(int a,int b,int c,int d){
                PickTool(1);design[1]=0;editLanes=resurface=false;anchor=Index(a,b);hover=Index(c,d);Preview();
                if(problem!=null)Check(false,"street "+a+" "+b+" "+problem);
                else Commit();
                anchor=-1;PickTool(0);
            }
            void StartTown(){
                Begin(false);Close();SetSpeed(0);sim.Borrow();
                Road(43,58,65,58);
            }
            void Row(bool reverse=false){
                PickTool(2);freeShape=paintLots=false;rowLots=followRoad=holdNextRow=true;
                design[2]=2;lotSettings[2]=LotRules.Preset(2);lotSettings[2].parking=0;
                FixMetres(new Vector2Int(30,30));anchor=Index(reverse?55:48,59);hover=Index(reverse?48:55,59);Preview();Commit();
                seamUnlocked=true;
            }
            StartTown();Road(43,53,56,53);
            tiles[Index(46,52)]=new Tile{kind=Kind.Power,level=1};
            tiles[Index(47,52)]=new Tile{kind=Kind.Water,level=1};sim.Refresh();
            Row();if(!reviewingRow||reviewSites.Count<4){Check(false,"111 initial row "+problem);yield break;}
            int cash=wallet.Money;
            rowIndex=0;LowerStage();ChangeDraftUse(Kind.Shops);
            rowIndex=1;ChangeDraftUse(Kind.Offices);
            var office=reviewTiles[1];office.rules.bands=1;var officeStyle=office.style;officeStyle.wall=2;office.style=officeStyle;reviewTiles[1]=office;
            var shop=reviewTiles[0];rowIndex=0;ReviewQuote();int bill=rowBill;
            bool Intact()=>reviewTiles[0].kind==Kind.Shops&&reviewTiles[0].rules.Equals(shop.rules)&&
                reviewTiles[1].kind==Kind.Offices&&reviewTiles[1].rules.Equals(office.rules)&&reviewTiles[1].style.wall==2;
            Check(MoveSeam(2)&&Intact(),"111 mixed seam "+seamReason);
            blockTab=6;streetStudy=true;ReviewQuote();Pose(817,953,201);yield return photo("Seventeen111");
            undoStreet?.Invoke();Check(Intact()&&bill==rowBill,"111 undo price");
            pinnedLots.Add(RowId(0));Check(!MoveSeam(1)&&Intact()&&wallet.Money==cash,"111 pin");pinnedLots.Clear();
            if(heldGaps.Count>0){
                bool spread=SpreadGap(0);Check(spread&&Intact(),"111 spread "+spread);if(spread)undoStreet();
            }
            rowIndex=2;int count=reviewTiles.Count;DivideDraft();
            Check(reviewTiles.Count==count+1&&Intact(),"111 split "+notice);if(reviewTiles.Count>count)undoStreet();
            rowIndex=1;SkipLot();rowIndex=0;SkipLot();ApplyRow();Reload();
            bool resumed=ResumeStage(wallet.rows[0]);
            Check(resumed&&Intact(),"111 restored mixed plans "+resumed);
            PickTool(0);StartTown();Road(43,53,56,53);
            tiles[Index(46,52)]=new Tile{kind=Kind.Power,level=1};
            tiles[Index(47,52)]=new Tile{kind=Kind.Water,level=1};sim.Refresh();
            Row();rowIndex=0;works=new WorkPlan{start=Index(44,58),end=Index(44,53),active=true};
            blockTab=4;ReviewQuote();int expected=QuoteStarts;
            Check(expected>0&&likelyStarts==0&&orderQuote.price==120,"112 linked "+expected+" "+rowError);
            works.active=false;ReviewQuote();Check(QuoteStarts==0&&afterCount==expected,"112 excluded");
            works.active=true;ReviewQuote();int due=rowBill+orderQuote.price;cash=wallet.Money;
            Pose(808,912,250);yield return photo("Seventeen112");ApplyRow();
            Check(wallet.rows[0].starts==expected&&wallet.Money==cash-due,"112 receipt "+due);
            for(int pass=0;pass<2;pass++){
                StartTown();Road(56,58,56,68);Road(44,64,56,64);
                Row(pass==0);
                Check(reviewingRow,"113 ready "+pass);if(!reviewingRow)yield break;
                int last=reviewSites.Count;cash=wallet.Money;bill=rowBill;
                int side=Index(56,63);
                bool turn=TurnRow(side);
                Check(turn&&reviewSites.Count>last&&cash==wallet.Money,"113 turn "+pass+" titles "+reviewSites.Count+" "+rowError);
                if(!turn)continue;
                if(pass==0){
                    undoStreet();Check(reviewSites.Count==last&&rowBill==bill,"113 undo");PickTool(0);continue;
                }
                ChangeDraftUse(Kind.Shops);blockTab=6;streetStudy=true;ReviewQuote();
                Pose();yield return photo("Seventeen113");
                Check(reviewSites.Exists(p=>p.ring.Length==5),"113 chamfer");
                rowIndex=last-2;streetStudy=false;
                // Leave two unequal depths sharing only part of a seam.
                var original=reviewSites[rowIndex];
                var shorter=new CurveParcel{free=true,street=original.street,ring=(Vector2Int[])original.ring.Clone()};
                for(int k=0;k<2;k++)shorter.ring[3-k]+=Vector2Int.RoundToInt(((Vector2)(original.ring[k]-original.ring[3-k])).normalized*200);
                bool partial=shorter.SurveyShape()==null&&Curves.AttachShape(tiles,shorter)&&shorter.cells.Contains(original.address);
                if(partial){
                    shorter.Assign(original.address);reviewTiles[rowIndex]=RefitTitle(shorter,rowIndex);reviewSites[rowIndex]=shorter;
                }
                Check(partial,"114 unequal depths");ReviewQuote();
                bool walk=OppositeFront(Index(51,64),2);
                Check(walk&&rowError==null,"114 rear "+walk+" "+rowError+" strip "+passageArea);
                if(walk){
                    blockTab=5;Pose();yield return photo("Seventeen114");
                    ApplyRow();Reload();Check(Ways.lines.Length==1&&Ways.lines[0].open,"114 reopened");
                    if(Ways.lines.Length==1){
                        var link=Ways.lines[0];var a=link.trace[0];var b=link.trace[^1];
                        var detour=new System.Collections.Generic.List<Vector3>{a,a+Vector3.right*180,b};
                        var path=new System.Collections.Generic.List<Vector3>();
                        Check(sim.Geometry.Shortcut(detour,0,2,a,b,path)&&path.Count>1,"114 through walk");
                        link.open=false;path.Clear();
                        Check(!sim.Geometry.Shortcut(detour,0,2,a,b,path),"114 closed walk");link.open=true;
                    }
                }
            }
            for(int bendCase=0;bendCase<2;bendCase++)for(int drag=0;drag<2;drag++){
                Begin(false);Close();SetSpeed(0);sim.Borrow();
                PickTool(CurveTool);design[1]=0;resurface=false;editLanes=bendCase==1;draftWidth=20;draftLanes=LaneLayout.Default;
                firstPoint=Index(57,58);bend=Index(bendCase==0?55:57,64);hover=Index(bendCase==0?53:61,70);
                Preview();int target=brush.Count>=5?brush[brush.Count-3]:-1;
                if(problem!=null||target<0){Check(false,"113 side alignment "+problem);continue;}
                ClickCurve();PickTool(0);Road(43,58,56,58);Row(drag==1);
                int firstCount=reviewSites.Count;
                bool turn=reviewingRow&&firstCount>0&&TurnRow(target);
                Check(turn&&reviewSites.Count>firstCount,"113 curved "+bendCase+" drag "+drag+" lots "+reviewSites.Count+" "+problem+" "+rowError);
                if(turn&&drag==0){Pose(860,990,300);yield return photo("Seventeen113Curve"+bendCase);}
                PickTool(0);
            }
            Debug.Log("Corner geometry finished");
            bool driverSeen=false,customerSeen=false,truckSeen=false;
            for(int start=0;start<2;start++){
                Begin(false);Close();SetSpeed(0);if(start==0)sim.Borrow();
                Road(56,45,56,68);Road(44,64,56,64);
                PickTool(1);editLanes=true;draftWidth=6;draftLanes=0x1111;design[1]=0;resurface=false;
                anchor=Index(43,58);hover=Index(55,58);Preview();Commit();PickTool(0);
                int garage=Index(57,58);
                tiles[garage]=new Tile{kind=Kind.Parking,level=1,design=1,decks=1,parkingFee=2};
                tiles[Index(57,53)]=new Tile{kind=Kind.Power,level=1};
                tiles[Index(57,54)]=new Tile{kind=Kind.Water,level=1};
                tiles[Index(57,51)]=new Tile{kind=Kind.Industry,level=2,design=1};
                for(int j=46;j<=55;j++)tiles[j<51?Index(55,j):Index(j,57)]=new Tile{kind=Kind.Homes,level=2,people=18,design=2};
                sim.Refresh();traffic.Refresh();
                for(int d=0;d<30;d++){sim.Step();if(d%15==0)yield return null;}
                WriteSave(save,SnapshotNow());
                for(int mode=0;mode<=3;mode++){
                    Begin(false,ReadSave(save));Close();SetSpeed(0);SetSun(10.5f);
                    var basis=CashBasis.At(wallet);var before=new System.Collections.Generic.Dictionary<int,int>();
                    for(int i=0;sim.TryScheduled(i,out var c,out _);i++)before[c.Id]=c.Work;
                    int corner=-1,slot=-1;
                    if(mode>0){
                        Row();int n=reviewSites.Count;
                        if(!reviewingRow||n<3){Check(false,"118 first arm "+problem+" "+notice);break;}
                        bool turned=TurnRow(Index(56,63));
                        Check(turned,"118 turn "+reviewSites.Count+" "+rowError);
                        rowIndex=n-1;LowerStage();ChangeDraftUse(Kind.Shops);
                        corner=RowId(rowIndex);
                        rowIndex=n-2;ReviewQuote();
                        bool alley=OppositeFront(Index(51,64),2);
                        Check(alley,"118 walk "+notice+" "+rowError);
                        if(mode==1){crossing=null;passageArea=0;}
                        slot=reviewSites.FindIndex(p=>p.address==corner);
                        if(slot<0)slot=n-1;
                        rowIndex=slot;corner=RowId(slot);ReviewQuote();
                        if(reviewTiles[slot].kind!=Kind.Shops||rowError!=null){
                            Check(false,"118 proposal "+reviewTiles[slot].kind+" "+rowError+" "+notice);break;
                        }
                        if(start==0&&mode==3){
                            streetStudy=true;blockTab=6;ReviewQuote();Pose(866,961,156);yield return photo("Seventeen117Plan");
                            Pose();yield return photo("Seventeen117DistrictPlan");
                            foreach(bool models in new[]{false,true}){
                                streetStudy=models;ReviewQuote();var times=new double[48];
                                for(int i=-8;i<times.Length;i++){
                                    goalAngle=angle=-16+Mathf.Max(i,0)*.6f;PlaceCamera();
                                    double at=Time.realtimeSinceStartupAsDouble;yield return null;
                                    if(i>=0)times[i]=(Time.realtimeSinceStartupAsDouble-at)*1000;
                                }
                                Array.Sort(times);Debug.Log($"Corner frames buildings {models} median {times[24]:F2} p95 {times[45]:F2}");
                            }
                        }
                        ApplyRow();if(reviewingRow){Check(false,"118 buy "+notice);break;}
                        if(mode==3){
                            BrowseCurb(corner);
                            Check(receivingOptions.Count>0,"115 pairs "+receivingOptions.Count+" front "+sim.Frontage(corner));
                            if(receivingOptions.Count>0){
                                int r=receivingOptions[0];int funds=wallet.Money;
                                var plain=tiles[r];
                                foreach(int use in new[]{Catalog.Pedestrian,Catalog.OneWay}){
                                    tiles[r].design=use;Check(!OfferCurb(corner,r,out _),"115 excluded design "+use);
                                }
                                tiles[r]=plain;
                                ChooseCurb(corner,r);UndoEdit();
                                Check(wallet.Money==funds&&tiles[corner].serviceCurb==0&&tiles[r].loadingMate==0,"115 undo");
                                ChooseCurb(corner,r);
                                string checkFile=save+".curb";WriteSave(checkFile,SnapshotNow());Begin(false,ReadSave(checkFile));Close();SetSpeed(0);
                                Check(sim.ReceivingPoint(corner,out int steps)==r&&steps>0&&wallet.Money==funds-180,"115 reload "+steps);
                                var road=tiles[r];tiles[r].submergedRoad=true;sim.Refresh();
                                Check(sim.ReceivingPoint(corner,out _)!=r,"115 blocked");tiles[r]=road;sim.Refresh();
                            }
                            receivingShop=-1;
                        }
                    }
                    int low=wallet.Money,failed=0,deliveries=0,visits=0,late=0,booked=0;
                    bool construction=false,opening=false;long spend=wallet.editSpend;
                    for(int d=1;d<=360;d++){
                        sim.Step();low=Math.Min(low,wallet.Money);if(d%24==0)yield return null;
                        if(d==270)spend=wallet.editSpend;
                        if(corner>=0){
                            var report=sim.Report(corner);
                            deliveries+=report.Delivered;visits+=report.Today.Customers;failed+=Math.Max(0,report.Demand-report.Today.Customers);
                            if(d==270)late=wallet.rows[0].now.sold;
                            int k=report.FreightHead-1;
                            bool shipment=k>=0&&sim.DeliveryAt(k).Bay>0;
                            if(shipment)booked++;
                            if(start==0&&mode==3){
                                void Inspect(int tab){
                                    OpenProjects();streetFocus=true;blockPage=0;blockTitle=slot;detailAddress=corner;
                                    traceMode=tab;traceSlot=0;traceRevision=-1;Pose(870,934,184);
                                }
                                void Leave(){receivingShop=detailAddress=-1;streetFocus=false;Close();}
                                if(!construction&&tiles[corner].build>0){
                                    construction=true;Pose(866,961,156);yield return photo("Seventeen117Build");
                                    Pose();yield return photo("Seventeen117DistrictBuild");
                                }
                                if(!opening&&report.Crew.Hired>0){
                                    opening=true;Pose(866,961,156);yield return photo("Seventeen117");
                                    Pose();yield return photo("Seventeen117District");
                                    Inspect(1);BrowseCurb(corner);yield return photo("Seventeen115");Leave();
                                }
                                if(!truckSeen&&shipment){
                                    var load=sim.DeliveryAt(k);
                                    Check(load.Bay==tiles[corner].serviceCurb&&load.Unload>=360&&load.Arrival<=780,"115 timed unloading "+load.Arrival);
                                    Inspect(1);localTime=load.Departure/60f;yield return photo("Seventeen116Goods");
                                    truckSeen=traffic.PreviewFreight(k,load.Departure+.02f,FastRouteRevision,out _);
                                    Leave();
                                }
                                if(!customerSeen&&sim.StreetVisitor(corner,0,false,out _,out _)){
                                    customerSeen=true;Inspect(2);yield return photo("Seventeen116Visit");Leave();
                                }
                                if(!driverSeen&&report.Crew.Hired>0){
                                    var book=traffic.Parking;
                                    for(int i=0;i<report.Crew.Hired;i++){
                                        if(!sim.TryWorker(corner,i,out var worker)||!worker.MotorTrip||worker.Absent)continue;
                                        book.Begin();book.Request(worker,i,true);book.Finish();
                                        var parked=book.Stay(worker.Id,false);if(parked==null||parked.Missed)continue;
                                        driverSeen=true;Inspect(0);traceSlot=i;localTime=parked.Inside/60+.1f;
                                        yield return photo("Seventeen116");Leave();
                                        Check(parked.Walk.Length>0&&parked.lot.id==garage,"116 booked walk "+parked.Walk.Length+" fee "+parked.lot.fee);
                                        book.Begin();foreach(var bay in book.Lot(garage).bays)bay.calendar.Add(new ParkingVisit{arrival=0,departure=1440});
                                        book.Request(worker,i,true);book.Finish();
                                        Check(book.missedDrivers.Contains(worker.Id)&&WorkJourney(worker,out _,out _)=="No completed trip","116 full garage");
                                        traffic.Refresh();
                                        break;
                                    }
                                }
                            }
                        }
                        if(d!=30&&d!=90&&d!=120&&d!=360)continue;
                        int hires=0,transfers=0;
                        if(corner>=0)for(int j=0;sim.TryWorker(corner,j,out var worker);j++){
                            if(before.TryGetValue(worker.Id,out int old)&&old>=0)transfers++;else hires++;
                        }
                        var month=wallet.MonthlyAccounts[wallet.MonthlyAccounts.Length-1];
                        var sum=mode==0?default:Summarize(wallet.rows[0].number);
                        long gap=basis.Unexplained(wallet);
                        Debug.Log($"Corner trial {start} mode {mode} day {d} paid {wallet.editSpend-basis.edits} lots {sum.lots} occupied {sum.occupied} people {sum.residents} hires {hires} transfers {transfers} visits {visits} unmet {failed} goods {deliveries} slots {booked} ops {month.paid} net {month.paid-month.service} housing {wallet.HousingRevenue-wallet.HousingSpending-basis.housing} low {low} cash {wallet.Money} sold {(mode==0?0:wallet.rows[0].now.sold)} residual {gap} late {(d==360&&mode!=0?wallet.rows[0].now.sold-late:0)}");
                        Check(gap==0&&(d!=360||wallet.editSpend==spend),"118 cash "+start+" "+mode+" "+d);
                    }
                    if(start==0&&mode==3){
                        Pose(866,961,156,18.8f);yield return photo("Seventeen117Dusk");
                        Pose(852,968,245,18.8f);yield return photo("Seventeen117DistrictDusk");
                        OpenProjects();accountTab=3;blockPage=0;streetFocus=false;Pose();yield return photo("Seventeen118");Close();
                    }
                }
            }
            Check(driverSeen&&truckSeen&&customerSeen,"116 driver "+driverSeen+" truck "+truckSeen+" customer "+customerSeen);
            Begin(true);Close();SetSpeed(0);
            foreach(var kind in new[]{Kind.Homes,Kind.Industry}){
                int best=-1,value=-1;
                for(int i=0;i<tiles.Length;i++)if(tiles[i].kind==kind&&tiles[i].level>0&&tiles[i].people>value){best=i;value=tiles[i].people;}
                if(best>=0){Pose(Pos(best%N,best/N).x,Pos(best%N,best/N).z,191);yield return photo("Seventeen117"+kind);}
            }
            Debug.Log("Corner finished · unequal depths");
        }
    }
}
