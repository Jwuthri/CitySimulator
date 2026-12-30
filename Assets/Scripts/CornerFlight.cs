using System;
using System.Collections;
using UnityEngine;
using static Haven.Grid;
namespace Haven {
    public sealed partial class Mayor {
        IEnumerator CornerFlight(Func<string,IEnumerator> photo,bool wave=false){
            void Check(bool ok,string label)=>Debug.Log("Corner "+(ok?"PASS ":"FAIL ")+label);
            void Pose(float x=852,float z=968,float range=245,float hour=10.5f){
                goal=focus=new Vector3(x,0,z);tilt=goalTilt=51;angle=goalAngle=-16;distance=goalDistance=range;
                SetSun(hour);PlaceCamera();view.Changed();view.Rebuild(true);noticeEnd=0;
            }
            string save=Application.temporaryCachePath+(wave?"/wave-":"/turn-")+Screen.width+".tide";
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
                if(wave)zoneAdvanced=true;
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
                bool turn=reviewingRow&&firstCount>0&&TurnRow(target,wave);
                Check(turn&&reviewSites.Count>firstCount,"113 curved "+bendCase+" drag "+drag+" lots "+reviewSites.Count+" "+problem+" "+rowError);
                if(turn&&drag==0){Pose(860,990,300);yield return photo(wave?"Eighteen121Curve"+bendCase:"Seventeen113Curve"+bendCase);}
                PickTool(0);
            }
            if(wave){
                StartTown();Road(65,58,65,68);Road(56,68,65,68);Road(56,60,56,68);
                Row();Check(reviewingRow&&!TurnRow(Index(56,65),true),"121 reject detached arm");
                PickTool(0);
            }
            Debug.Log("Corner geometry finished");
            bool driverSeen=false,customerSeen=false,truckSeen=false;
            for(int start=0;start<(wave?3:2);start++){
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
                if(start==2){
                    PickTool(CurveTool);editLanes=resurface=false;design[1]=0;
                    firstPoint=Index(57,48);bend=firstPoint;hover=Index(64,55);Preview();
                    Check(problem==null,"126 diagonal "+problem);
                    if(problem==null){
                        var arm=brush.ToArray();ClickCurve();PickTool(0);
                        int houses=0;
                        foreach(int cell in arm)if(tiles[cell+1].kind==Kind.Empty){
                            tiles[cell+1]=new Tile{kind=Kind.Homes,level=2,people=9,design=1};houses++;
                        }
                        Check(houses>0,"126 occupied diagonal neighbours "+houses);
                    }
                }
                sim.Refresh();traffic.Refresh();
                for(int d=0;d<30;d++){sim.Step();if(d%15==0)yield return null;}
                WriteSave(save,SnapshotNow());
                for(int mode=0;mode<=(wave?4:3);mode++){
                    Begin(false,ReadSave(save));Close();SetSpeed(0);SetSun(10.5f);
                    var basis=CashBasis.At(wallet);var before=new System.Collections.Generic.Dictionary<int,int>();
                    for(int i=0;sim.TryScheduled(i,out var c,out _);i++)before[c.Id]=c.Work;
                    int corner=-1,slot=-1,parkingBase=wallet.parkingIncome;
                    bool capture=start==0&&mode==(wave?1:3);
                    int tripCount=0,bookings=0,waitingDays=0,walkers=0;
                    int Sales(){
                        int sales=0;if(mode>0)foreach(var b in wallet.rows)sales+=b.now.sold;
                        return sales;
                    }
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
                        if(!wave&&mode==1){crossing=null;passageArea=0;}
                        slot=reviewSites.FindIndex(p=>p.address==corner);
                        if(slot<0)slot=n-1;
                        rowIndex=slot;corner=RowId(slot);ReviewQuote();
                        if(reviewTiles[slot].kind!=Kind.Shops||rowError!=null){
                            Check(false,"118 proposal "+reviewTiles[slot].kind+" "+rowError+" "+notice);break;
                        }
                        if(wave){
                            blockTab=6;ReviewQuote();Pose();
                            if(capture){
                                Check(reviewSites.Count==9&&QuoteStarts==1&&Eligible(QuotePermit(slot)),"119 nine lots one application");
                                yield return photo("Eighteen119");
                                int home=reviewTiles.FindIndex(t=>CitySim.OpeningSize(t)==93);
                                if(home<0)home=reviewTiles.FindIndex(t=>t.kind==Kind.Homes);
                                rowIndex=home;ReviewQuote();int oldBill=rowBill;
                                var original=reviewTiles[home];
                                bool smaller=DraftFit(out var offer,out var why);
                                Check(SmallerPlan(RowId(home),original,reviewSites[home],45,out var fixedRoom,out _)&&CitySim.OpeningSize(fixedRoom)<=45,"120 controlled 93 / 45 -> "+CitySim.OpeningSize(fixedRoom));
                                Check(smaller&&CitySim.OpeningSize(offer)<=selectedRoom&&offer.rules.maxFloors==original.rules.maxFloors,
                                    $"120 {CitySim.OpeningSize(original)} / {selectedRoom} -> {CitySim.OpeningSize(offer)} {why}");
                                blockTab=8;yield return photo("Eighteen120");
                                Check(rowBill==oldBill&&reviewTiles[home].Equals(original),"120 cancel unchanged");
                                rowIndex=slot;blockTab=6;ReviewQuote();
                            }
                            if(mode==2||mode==3){
                                pinnedLots.Add(corner);int titles=reviewSites.Count;
                                NarrowHomes();Check(reviewSites.Count>titles&&crossing!=null&&rowError==null,"121 narrow "+reviewSites.Count+" "+notice);
                                slot=reviewSites.FindIndex(p=>p.address==corner);rowIndex=slot;ReviewQuote();
                                if(start==0&&mode==2){streetStudy=showFuture=true;ReviewQuote();Pose();yield return photo("Eighteen121");}
                                if(mode==3){
                                    FirstStage();slot=reviewSites.FindIndex(p=>p.address==corner);
                                    Check(skipped.Count>0&&slot>=0&&crossing!=null,"122 stage "+reviewSites.Count+" deferred "+skipped.Count);
                                    rowIndex=slot;ReviewQuote();
                                    if(start==0){streetStudy=true;showFuture=false;ReviewQuote();Pose();yield return photo("Eighteen122");}
                                }
                            }
                        }
                        if(capture){
                            streetStudy=true;showFuture=!wave;blockTab=6;ReviewQuote();Pose(866,961,156);yield return photo("Seventeen117Plan");
                            Pose();yield return photo("Seventeen117DistrictPlan");
                            if(wave){
                                yield return photo("Eighteen124");showFuture=true;ReviewQuote();yield return photo("Eighteen124Full");
                            }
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
                        int expectedBill=rowBill,startingFunds=wallet.Money;
                        ApplyRow();if(reviewingRow){Check(false,"118 buy "+notice);break;}
                        if(wave)Check(startingFunds-wallet.Money==expectedBill&&Ways.lines.Length==1,"122 paid "+expectedBill);
                        if(mode==3||wave){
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
                        if(wave){
                            if(mode==3&&d==61){
                                if(start==0){
                                    var row=wallet.rows[0];
                                    if(row.deferred?.Length>1){
                                        int id=row.deferred[0].id;var blank=tiles[id];
                                        tiles[id]=new Tile{kind=Kind.Homes,level=1,people=3};sim.Refresh();
                                        bool rest=ResumeStage(row);
                                        Check(rest&&stageConflicts.Count>0&&reviewSites.TrueForAll(p=>p.address!=id),"122 skip independently occupied site");
                                        if(rest){Pose();yield return photo("Eighteen122Conflict");PickTool(0);}
                                        tiles[id]=blank;sim.Refresh();
                                    }
                                }
                                bool carry=ResumeStage(wallet.rows[0]);
                                Check(carry&&crossing==null,"122 resume "+rowError);
                                if(carry){
                                    int billNow=rowBill,funds=wallet.Money;ApplyRow();
                                    Check(wallet.Money==funds-billNow&&Ways.lines.Length==1,"122 second debit "+billNow);
                                }
                            }
                            if(mode==4&&d==91){
                                OpenProjects();blockTitle=0;ReviewStreet(0);Pose();
                                Check(changesToReview.Count>0,"123 shared plans "+changesToReview.Count);
                                if(changesToReview.Count>0){
                                    int site=changesToReview[0].id;
                                    blockTitle=Array.IndexOf(wallet.rows[0].lots,site);
                                    if(start==0)yield return photo("Eighteen123");
                                    Check(ApplyListings(wallet.rows[0]),"123 confirm at day 90");
                                }
                                listingOrder=0;streetFocus=false;Close();
                            }
                            traffic.EnsureDay(FastRouteRevision);
                            CollectParking(1440);wallet.parkingThrough=0;
                        }
                        sim.Step();low=Math.Min(low,wallet.Money);if(d%24==0)yield return null;
                        if(d==270)spend=wallet.editSpend;
                        if(corner>=0){
                            var report=sim.Report(corner);
                            deliveries+=report.Delivered;visits+=report.Today.Customers;failed+=Math.Max(0,report.Demand-report.Today.Customers);
                            if(d==270)late=Sales();
                            if(wave){
                                traffic.EnsureDay(FastRouteRevision);
                                for(int i=0;sim.TryWorker(corner,i,out var c);i++){
                                    var v=traffic.Parking.Stay(c.Id,false);
                                    if(c.Travel==TravelMode.Walk&&!c.Absent&&c.Daytime==corner&&
                                        traffic.AtTime(c,(c.RoadArrival-.01f)/60,FastRouteRevision,out var pedestrian)&&pedestrian.Person)walkers++;
                                    if(v==null||v.Missed||v.destination.id!=corner)continue;
                                    bookings++;
                                    if(v.Inside>v.Approach&&v.Inside<1440&&v.Walk!=null&&
                                       traffic.AtTime(c,(v.Inside-.001f)/60,FastRouteRevision,out var arrival)&&arrival.Person&&
                                       Vector3.Distance(arrival.Position,v.Walk.Last)<1)tripCount++;
                                }
                                foreach(var b in wallet.rows)for(int i=0;i<b.lots.Length;i++)
                                    if(b.fees[i]!=-1&&Catalog.ForSale(tiles[b.lots[i]]))waitingDays++;
                            }
                            int k=report.FreightHead-1;
                            bool shipment=k>=0&&sim.DeliveryAt(k).Bay>0;
                            if(shipment)booked++;
                            if(capture){
                                void Inspect(int tab){
                                    OpenProjects();streetFocus=true;blockPage=0;blockTitle=slot;detailAddress=corner;
                                    traceMode=tab;traceSlot=0;traceRevision=-1;Pose(870,934,184);
                                }
                                void Leave(){receivingShop=detailAddress=-1;streetFocus=false;Close();}
                                if(wave&&d==1){Pose(866,961,156);yield return photo("Eighteen124Sale");Pose();yield return photo("Eighteen124SaleDistrict");}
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
                                    if(wave){
                                        bool Seen(int id){
                                            for(int j=0;j<traffic.Street.Count;j++)if(traffic.Street.Items[j].Id==id)return true;
                                            return false;
                                        }
                                        var gate=Curves.Center(tiles,load.Bay-1);
                                        Pose(gate.x,gate.z,86);localTime=(load.Unload+.24f)/60;
                                        yield return photo("Eighteen125Curb");
                                        bool atBay=Seen(load.TruckId),carrier=Seen(load.TruckId-20000000);
                                        localTime=(load.Arrival+.08f)/60;yield return null;yield return null;
                                        Debug.Log($"Corner observed truck {load.TruckId} bay {atBay} courier {carrier} cleared {!Seen(load.TruckId)} cases {load.Cases} stock {report.Delivered}");
                                    }
                                    Leave();
                                }
                                if(!customerSeen&&sim.StreetVisitor(corner,0,false,out _,out _)){
                                    customerSeen=true;Inspect(2);yield return photo("Seventeen116Visit");Leave();
                                }
                                if(!driverSeen&&report.Crew.Hired>0){
                                    var book=traffic.Parking;
                                    for(int i=0;i<report.Crew.Hired;i++){
                                        if(!sim.TryWorker(corner,i,out var worker)||!worker.MotorTrip||worker.Absent)continue;
                                        if(!wave){book.Begin();book.Request(worker,i,true);book.Finish();}
                                        var parked=book.Stay(worker.Id,false);if(parked==null||parked.Missed)continue;
                                        driverSeen=true;Inspect(0);traceSlot=i;localTime=parked.Inside/60+.1f;
                                        yield return photo(wave?"Eighteen125":"Seventeen116");Leave();
                                        if(wave){
                                            var gate=book.Lot(corner)??parked.destination;
                                            SurveyParking(corner,gate,localTime*60);
                                            Debug.Log($"Corner booking {worker.Id} at {localTime} {customerAccess} paid {parked.lot.fee} actual {parked.Walk.Length}");
                                        }
                                        Check(parked.Walk.Length>0&&parked.lot.id==garage,"116 booked walk "+parked.Walk.Length+" fee "+parked.lot.fee);
                                        if(wave){
                                            int money=wallet.parkingIncome,owed=0;
                                            foreach(var park in book.facilities)foreach(var v in park.stays)
                                                if(v.arrival>=wallet.parkingThrough&&v.arrival<1440)owed+=park.fee;
                                            CollectParking(1440);int once=wallet.parkingIncome;
                                            CollectParking(1440);Check(once==money+owed&&once==wallet.parkingIncome,"125 parking collected once "+(once-money));
                                        }
                                        book.Begin();foreach(var bay in book.Lot(garage).bays)bay.calendar.Add(new ParkingVisit{arrival=0,departure=1440});
                                        book.Request(worker,i,true);book.Finish();
                                        Check(book.missedDrivers.Contains(worker.Id)&&WorkJourney(worker,out _,out _)=="No completed trip","116 full garage");
                                        traffic.Refresh();traffic.EnsureDay(FastRouteRevision);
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
                        int empty=0,used=0,area=0,capacity=0,starts=0;
                        if(wave&&mode>0)foreach(var order in wallet.rows)for(int i=0;i<order.lots.Length;i++){
                            int id=order.lots[i];var t=tiles[id];
                            if(order.fees[i]==-1||t.kind!=order.Use(i))continue;
                            var site=ParcelBook.For(tiles).sites[id];
                            int length=Mathf.RoundToInt(site.FrontMetres);
                            if(t.build==0&&t.people+t.jobs>0)used+=length;else empty+=length;
                            if(t.level>0||t.build>0)starts++;
                            area+=WingPlan.From(t).Area(t);capacity+=CitySim.OpeningSize(t);
                        }
                        Debug.Log($"Corner trial {start} mode {mode} day {d} paid {wallet.editSpend-basis.edits} lots {sum.lots} occupied {sum.occupied} people {sum.residents} hires {hires} transfers {transfers} visits {visits} unmet {failed} goods {deliveries} slots {booked} ops {month.paid} net {month.paid-month.service} housing {wallet.HousingRevenue-wallet.HousingSpending-basis.housing} low {low} cash {wallet.Money} sold {Sales()} residual {gap} late {(d==360?Sales()-late:0)} started {starts} staff {sum.jobs} empty {empty} used {used} area {area} capacity {capacity} waiting {waitingDays} parking {wallet.parkingIncome-parkingBase} recovery {wallet.landProceeds-basis.sales} stays {bookings} arrivals {tripCount} walkers {walkers}");
                        Check(gap==0&&(d!=360||wallet.editSpend==spend),"118 cash "+start+" "+mode+" "+d);
                    }
                    if(wave&&mode==3&&Ways.lines.Length==1){
                        var path=new System.Collections.Generic.List<Vector3>();
                        var walk=Ways.lines[0];int changed=0,same=0;
                        float Distance(int home,bool open){
                            walk.open=open;path.Clear();
                            if(!AppendWalk(path,home,corner,AccessStreet(home),AccessStreet(corner),default,default))return -1;
                            float total=0;
                            for(int i=1;i<path.Count;i++)total+=Vector3.Distance(path[i-1],path[i]);
                            return total;
                        }
                        bool wasOpen=walk.open;
                        for(int j=0;sim.TryScheduled(j,out var person,out _);j++){
                            if(!(person.Shopping.Valid&&person.Shopping.Lot==corner||person.Daytime==corner&&person.Travel==TravelMode.Walk))continue;
                            float open=Distance(person.Home,true);if(open<0)continue;
                            float closed=Distance(person.Home,false);
                            if(Math.Abs(open-closed)<.1f){same++;continue;}
                            if(changed++==0)Debug.Log($"Corner resident {person.Id} open {open:F1}m closed {closed:F1}m");
                        }
                        walk.open=wasOpen;Debug.Log($"Corner passage {start} changed {changed} unchanged {same}");
                    }
                    if(wave&&mode==1&&start==1){
                        OpenProjects();blockTitle=0;ReviewStreet(0);
                        int waiting=0;
                        foreach(int id in wallet.rows[0].lots)if(Catalog.ForSale(tiles[id])){
                            waiting++;
                            if(CitySim.OpeningSize(tiles[id])==93)blockTitle=Array.IndexOf(wallet.rows[0].lots,id);
                        }
                        Pose();yield return photo("Eighteen123Year");
                        if(changesToReview.Count>0){
                            int site=changesToReview[0].id;var old=tiles[site];
                            int oldCash=wallet.Money;
                            bool revised=ApplyListings(wallet.rows[0]);
                            if(revised)UndoEdit();
                            Check(revised&&tiles[site].wings.Same(old.wings)&&wallet.Money==oldCash,
                                  $"123 undo applied {revised} delta {wallet.Money-oldCash} restored {tiles[site].wings.Same(old.wings)}");
                            ReviewStreet(0);
                        }
                        sim.Step();
                        Check(!ApplyListings(wallet.rows[0]),"123 require new quote after day change · "+waiting+" waiting");
                        listingOrder=0;streetFocus=false;Close();
                    }
                    if(capture){
                        Pose(866,961,156,18.8f);yield return photo("Seventeen117Dusk");
                        Pose(852,968,245,18.8f);yield return photo("Seventeen117DistrictDusk");
                        OpenProjects();accountTab=3;blockPage=0;streetFocus=false;Pose();yield return photo(wave?"Eighteen126":"Seventeen118");Close();
                    }
                }
            }
            Check(driverSeen&&truckSeen&&customerSeen,"116 driver "+driverSeen+" truck "+truckSeen+" customer "+customerSeen);
            if(wave)Debug.Log("Opening trials with booking receipts");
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
