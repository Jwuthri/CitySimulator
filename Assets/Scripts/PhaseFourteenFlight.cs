using System.Collections;
using UnityEngine;
using static Haven.Grid;
namespace Haven {

    public sealed partial class Mayor {
        IEnumerator PhaseFourteenFlight(System.Func<string,IEnumerator> photo,bool nextPhase=false){
            void Check(bool ok,string label)=>Debug.Log("Fourteen "+(ok?"PASS ":"FAIL ")+label);
            void Pose(float range,float x=828,float z=944){
                goal=focus=new Vector3(x,0,z);tilt=goalTilt=55;angle=goalAngle=-16;distance=goalDistance=range;
                PlaceCamera();view.Changed();view.Rebuild(true);noticeEnd=0;
            }
            int Maintenance(){
                int total=0;
                foreach(var t in tiles)if(t.kind==Kind.Road&&!t.mapped)total+=Catalog.FullUpkeep(t);
                return total;
            }
            void Road(){
                Begin(false);Close();SetSpeed(0);SetSun(10.5f);sim.Borrow();
                PickTool(1);design[1]=0;editLanes=resurface=false;anchor=Index(43,58);hover=Index(65,58);Preview();Commit();anchor=-1;PickTool(0);
            }
            string legacy=System.Environment.GetEnvironmentVariable("PHASE8_LEGACY");
            if(!string.IsNullOrEmpty(legacy)){
                try{Begin(false,ReadSave(legacy));Check(wallet.educationCut==0,"legacy funding");}
                catch(System.Exception e){Check(false,"legacy "+e.Message);}
            }
            string path=Application.temporaryCachePath+"/phase14-test-"+Screen.width+".tide";
            void Reload(){WriteSave(path,SnapshotNow());Begin(false,ReadSave(path));Close();SetSpeed(0);}
            if(Screen.width<=1280)largerText=true;
            void Lots(int start,int end,int width=21,int depth=29,int kind=2,bool follow=true){
                PickTool(kind);zoneAdvanced=true;freeShape=false;design[kind]=2;paintLots=false;rowLots=true;followRoad=follow;holdNextRow=true;
                lotSettings[kind]=LotRules.Preset(2);lotSettings[kind].parking=0;
                FixMetres(new Vector2Int(width,depth));anchor=Index(start,59);hover=Index(end,59);Preview();
            }
            for(int side=0;side<2;side++){
                Road();PickTool(CurveTool);firstPoint=Index(44,63);bend=Index(52,66);hover=Index(60,63);Preview();
                int curb=brush.Count>0?brush[brush.Count/2]:-1;
                Check(problem==null&&curb>=0,"87 curved road "+problem);ClickCurve();PickTool(0);
                Lots(side==0?48:55,side==0?55:48,30,30);Commit();
                int original=reviewSites.Count;
                if(!reviewingRow){Check(false,"87 no review");continue;}
                pinnedLots.Add(RowId(0));
                bool fit=OppositeFront(curb,1);
                Check(fit&&rowError==null&&reviewDoors==reviewSites.Count,"87 bend "+side+" "+original+" to "+reviewSites.Count+" "+rowError);
                if(fit){
                    bool legal=true;
                    for(int j=0;j<reviewSites.Count;j++)for(int k=0;k<j;k++)
                        legal&=RowId(j)!=RowId(k)&&!reviewSites[j].Overlaps(reviewSites[k]);
                    Check(legal,"87 addresses and overlap");
                    int initialArea=TitleArea(),residual=surveyLand-initialArea;
                    Check(residual>=-reviewSites.Count&&pinnedLots.Contains(RowId(0)),"87 surveyed "+surveyLand+" titles "+initialArea+" remaining "+residual);
                    seamUnlocked=true;rowIndex=0;
                    Check(!MoveSeam(1),"87 pin holds");
                    rowIndex=reviewSites.Count-1;ReviewQuote();
                    Pose(245,851,974);if(side==0)yield return photo("Fourteen87");
                    if(nextPhase)Check(GapLand(out _)==240,"99 reverse drag gap "+GapLand(out _));
                    undoStreet();Check(reviewSites.Count==original,"87 undo");
                    if(nextPhase&&side==0){
                        rowIndex=2;
                        bool pathOk=OppositeFront(curb,2);
                        Check(pathOk&&rowError==null&&passageArea<512,"99 curved walk "+pathOk+" "+passageArea+" "+rowError);
                        if(pathOk){
                            blockTab=5;yield return photo("Fifteen99");
                            ApplyRow();Reload();
                            bool walk=Ways.lines.Length==1&&Ways.lines[0].open;
                            if(walk){
                                var route=Ways.lines[0];var trace=route.trace;
                                for(int k=1;k<trace.Length;k++)walk&=Ways.PublicSegment(trace[k-1],trace[k]);
                            }
                            Check(walk,"99 public segments after reload");
                            if(SixteenQA&&walk){
                                var link=Ways.lines[0];var a=link.trace[0];var b=link.trace[^1];
                                var detour=new System.Collections.Generic.List<Vector3>{a,a+Vector3.right*180,b};
                                var route=new System.Collections.Generic.List<Vector3>();
                                Check(sim.Geometry.Shortcut(detour,0,2,a,b,route)&&route.Count>1,"108 walk across paid strip "+route.Count);
                                link.open=false;route.Clear();
                                Check(!sim.Geometry.Shortcut(detour,0,2,a,b,route),"108 closed strip detour");
                                link.open=true;
                            }
                            continue;
                        }
                    }
                    OppositeFront(curb,1);int n=reviewSites.Count;ApplyRow();Reload();
                    Check(wallet.rows?.Length>0&&wallet.rows[0].lots.Length==n,"87 reload");
                }
            }
            Road();PickTool(1);anchor=Index(44,63);hover=Index(60,63);Preview();Commit();PickTool(0);
            Lots(48,55,30,30);Commit();rowIndex=1;
            if(SixteenQA){
                var untapered=reviewSites[1];
                var taper=new CurveParcel{free=true,street=untapered.street,ring=(Vector2Int[])untapered.ring.Clone()};
                taper.ring[2]+=Vector2Int.RoundToInt(((Vector2)(untapered.ring[0]-untapered.ring[1])).normalized*300);
                bool cut=false;
                if(taper.SurveyShape()==null&&Curves.AttachShape(tiles,taper)){
                    taper.Assign(untapered.address);reviewSites[1]=taper;
                    cut=OppositeFront(Index(52,63),2);
                    if(cut){
                        Check(rowError==null&&!reviewSites[1].RectangleShape,"108 taper retained "+rowError);
                        Pose(227,849,967);blockTab=5;yield return photo("Sixteen108Taper");blockTab=0;
                        undoStreet();
                    }
                    reviewSites[1]=untapered;ReviewQuote();
                }
                Check(cut,"108 passage along tapered lot");
            }
            bool ok=OppositeFront(Index(52,63),2);
            Check(ok&&rowError==null&&crossing!=null,"88 recut "+reviewSites.Count+" "+rowError);
            if(ok){
                Pose(227,849,967);yield return photo("Fourteen88");
                int fee=rowBill,cash=wallet.Money;ApplyRow();Reload();
                Check(Ways.lines.Length>0&&Ways.lines[0].open&&wallet.Money==cash-fee,"88 path reload and debit");
            }
            Road();Lots(44,59,10,36);frontPress=new Vector3(704,0,944);frontCursor=new Vector3(944,0,944);Preview();Commit();
            if(reviewingRow){
                int cash=wallet.Money;
                Pose(348,880,948);
                float x=W-336,y=Mathf.Clamp(H-640,58,98);
                yield return Press(x+86,y+77);
                Check(blockTab==1&&matchingTitles.Count==24,"89 inspector issues "+matchingTitles.Count);
                for(int page=0;page<5;page++){
                    if(page==0||page==2||page==4){
                        int at=page==0?0:page==2?2:3;
                        yield return Press(x+132,y+162+at*38);
                        Check(rowIndex==page*5+at,"89 title "+rowIndex);
                        if(page==2)yield return photo("Fourteen89");
                    }
                    if(page<4)yield return Press(x+274,y+354);
                }
                int id=RowId(rowIndex);PaintAddress();FinishPlan(false);zoneAdvanced=true;
                Check(reviewingRow&&RowId(rowIndex)==id,"89 paint return");
                SkipLot();ReturnLot(0);Check(reviewSites.Count==24,"89 restore");
                yield return Press(x+151,y+77);
                Check(blockTab==2&&servedTitles==0&&blockNetworks[selectedGrid].first>=0,"90 unserved");
                yield return photo("Fourteen90");
                yield return Press(x+212,y+77);
                Check(blockTab==3&&EstimateStage(1).capital<rowBill&&EstimateStage(3).capital>rowBill,"91 smaller and supply");
                yield return Press(x+112,y+225);yield return photo("Fourteen91");
                yield return Press(x+45,y+155);
                yield return Press(x+112,y+435);
                Check(reviewSites.Count==12&&undoStreet!=null,"91 stage first half "+reviewSites.Count);
                undoStreet?.Invoke();
                Check(reviewSites.Count==24,"91 restore full block");
                PickTool(0);Check(wallet.Money==cash,"91 cancel");
            }else Check(false,"89 no review");
            int Buy(Kind kind,int x,int z,int project=0){
                PickTool((int)kind);freeShape=paintLots=rowLots=followRoad=holdNextRow=false;
                var box=new Footprint(x,z,1,1);
                var model=new Tile{kind=kind,level=1,design=1};
                int amount=Catalog.Price(model),balance=wallet.Money;
                if(CheckSite(box)!=null||amount>balance){Check(false,"94 purchase blocked "+kind+" "+CheckSite(box));return 0;}
                linkBlock=project;
                BuildSite(box,model,amount);PickTool(0);
                Check(wallet.Money==balance-amount&&tiles[box.Address].kind==kind,"94 paid "+kind+" "+amount);
                return amount;
            }
            Road();
            PickTool(1);anchor=Index(43,53);hover=Index(56,53);Preview();Commit();PickTool(0);
            Buy(Kind.Power,46,52);Buy(Kind.Water,47,52);
            for(int i=0;i<8;i++)sim.Step();
            Lots(48,54,25,34);Commit();
            Check(servedTitles==0,"90 isolated spare supply");
            if(nextPhase){
                works.power=Index(46,52);ReviewQuote();
                Check(orderQuote.error!=null,"97 reject disconnected expansion");
                works=new WorkPlan{start=Index(44,58),end=Index(44,53),active=true};
                blockTab=4;rowIndex=0;ReviewQuote();Pose(241,809,913);
                Check(orderQuote.error==null&&orderQuote.road.Count==4&&orderQuote.price==120,"97 existing endpoints "+orderQuote.price+" "+orderQuote.error);
                yield return photo("Fifteen97");
                if(SixteenQA){
                    works.end=Index(48,53);ReviewQuote();
                    Check(rowError==null&&orderQuote.length>0,"107 diagonal "+orderQuote.price+" "+rowError);
                    works.handle=Index(43,54);ReviewQuote();
                    Check(orderQuote.error!=null,"107 reject overlapping approach");
                    works.end=Index(46,53);works.handle=Index(44,56);ReviewQuote();
                    Check(rowError==null&&orderQuote.length>0,"107 curve "+orderQuote.price+" "+rowError);
                    yield return photo("Sixteen107");
                    if(rowError==null){
                        int beforeLink=wallet.Money,charge=rowBill+orderQuote.price;
                        int firstId=RowId(0),expectedOpen=afterCount;
                        int middle=orderQuote.road[orderQuote.road.Count/2];
                        ApplyRow();
                        Check(Curves.Curved(tiles[middle])&&beforeLink-wallet.Money==charge,"107 paid bend "+charge);
                        int linked=0;
                        foreach(int site in wallet.rows[0].lots)if(Eligible(sim.WaitingOn(site,out _)))linked++;
                        Check(linked==expectedOpen&&tiles[firstId].power&&tiles[firstId].water,"107 openings "+linked+" vs "+expectedOpen);
                        UndoEdit();UndoEdit();
                        Check(wallet.Money==beforeLink&&tiles[middle].kind==Kind.Empty,"107 undo bend");
                        Lots(48,54,25,34);Commit();
                    }
                    works=new WorkPlan{start=Index(44,58),end=Index(44,53),active=true};
                    blockTab=4;rowIndex=0;ReviewQuote();
                }
                int predicted=afterCount,priceBefore=wallet.Money-rowBill-orderQuote.price;
                var expected=(Permit[])afterPermit.Clone();
                ApplyRow();
                Check(wallet.Money==priceBefore&&wallet.rows[0].budget.shared==120,"97 linked road "+wallet.Money+" vs "+priceBefore);
                int fits=0,mismatch=0;
                for(int i=0;i<wallet.rows[0].lots.Length;i++){
                    var permit=sim.WaitingOn(wallet.rows[0].lots[i],out _);
                    if(Eligible(permit))fits++;
                    if(permit!=expected[i])mismatch++;
                }
                Check(mismatch==0&&fits==predicted&&fits>0,"98 frozen "+predicted+" vs "+fits+" mismatch "+mismatch);
                UndoEdit();Check(wallet.rows[0].budget.shared==0,"97 undo link");UndoEdit();
                Lots(48,54,25,34);Commit();
                works=new WorkPlan{power=Index(48,59),active=true};ReviewQuote();
                Check(rowError!=null,"97 block occupied site");
                works=new WorkPlan{power=Index(46,59),water=Index(47,59),active=true};
                blockTab=4;rowIndex=0;ReviewQuote();Pose(215,812,950);
                Check(rowError==null&&orderQuote.price==3080&&afterCount>0,"98 sized supply "+afterCount+" "+orderQuote.error);
                yield return photo("Fifteen98");
                int billed=rowBill+orderQuote.price;
                int startCash=wallet.Money;
                ApplyRow();
                Check(wallet.Money==startCash-billed&&wallet.rows[0].budget.shared==3080,"97 pay sites once");
                UndoEdit();UndoEdit();UndoEdit();
                Lots(48,54,25,34);Commit();
            }
            PickTool(0);PickTool(1);anchor=Index(44,53);hover=Index(44,58);Preview();Commit();PickTool(0);
            Lots(48,54,25,34);Commit();
            Check(servedTitles==reviewSites.Count&&servedPlaces==reviewCapacity,"90 linked "+servedTitles+" places "+servedPlaces+" capacity "+reviewCapacity);
            blockTab=2;Pose(234,832,924);yield return photo("Fourteen90Linked");PickTool(0);
            if(nextPhase){
                Road();Lots(48,54,25,34);Commit();
                if(SixteenQA){
                    int count=reviewTiles.Count,priorBill=rowBill;
                    rowIndex=1;DivideDraft();
                    Check(reviewTiles.Count==count+1&&rowError==null,"106 draft division "+notice+" "+rowError);
                    if(reviewTiles.Count>count)undoStreet();
                    Check(reviewTiles.Count==count&&rowBill==priorBill,"106 undo division");
                }
                rowIndex=3;int deferredId=RowId(3);SkipLot();
                rowIndex=2;SkipLot();blockTab=6;Pose(209,805,947);
                yield return photo("Fifteen100");
                int stageCash=wallet.Money-rowBill;ApplyRow();Reload();
                var stage=wallet.rows[0];
                Check(stage.deferred?.Length==2&&wallet.Money==stageCash,"100 paid only two");
                bool restored=ResumeStage(stage);
                Check(restored&&reviewSites.Count==2,"100 restore two "+restored);
                if(restored){
                    int cost=rowBill;
                    yield return photo("Fifteen100Resume");ApplyRow();
                    Check(wallet.Money==stageCash-cost&&!HasStage(stage)&&tiles[deferredId].kind==Kind.Homes,"100 resume once");
                    UndoEdit();Check(HasStage(stage),"100 undo restores draft");
                    tiles[deferredId]=new Tile{kind=Kind.Park,level=1};
                    bool partialStage=ResumeStage(stage);
                    Check(partialStage&&reviewSites.Count==1&&RowId(0)!=deferredId&&wallet.Money==stageCash,"100 reject occupied site");
                    if(partialStage)PickTool(0);
                }
            }
            Road();Lots(48,54,25,34);Commit();
            int balance=wallet.Money;ApplyRow();int number=wallet.rows[0].number;
            int lotId=wallet.rows[0].lots[0];
            Buy(Kind.Power,46,59,number);UndoEdit();
            Check(wallet.rows[0].budget.shared==0,"92 undo linked purchase");
            Buy(Kind.Park,45,59);Check(wallet.rows[0].budget.shared==0&&wallet.rows[0].budget.direct==0,"92 unrelated park");
            Revise(lotId);revisionUse=Kind.Shops;ConfirmRevision();Close();sim.Step();Reload();
            Check(System.Array.Find(wallet.rows,r=>r.number==number).fees[0]==-1&&wallet.landProceeds==0&&
                wallet.rows[0].parentBlock==number&&wallet.rows[0].fees[0]==-2,"92 rezone without resale");
            var sample=new BlockFamilies();
            sample.Count(new EarningsHistory{months=3,first=3100,second=5000,last=4600});
            sample.Count(new EarningsHistory{months=3,first=4000,second=6500,last=4350});
            sample.Count(new EarningsHistory{months=3,first=4300,second=6500,last=7000});
            Check(sample.lowUp==1&&sample.midUp==1&&sample.staying==3,"93 two sustained moves and one spike");
            Road();
            PickTool(CurveTool);firstPoint=Index(44,63);bend=Index(54,66);hover=Index(64,63);Preview();
            int rear=brush[brush.Count/2];ClickCurve();PickTool(1);
            anchor=Index(64,58);hover=Index(64,63);Preview();Commit();PickTool(0);
            void School(int width,bool taper){
                PickTool(8);design[8]=1;freeShape=true;
                var p=CurveParcel.Rectangle(new Vector2Int(792,936),Vector2Int.right,Vector2Int.up,width,54,Index(51,58));
                p.streetLot=false;p.painted=true;if(taper)p.ring[3].x+=700;
                string error=p.SurveyShape();
                Check(error==null&&p.PrepareBrush()&&Curves.AttachShape(tiles,p),"88 school "+error);
                p.Assign(Index(51,60));BeginPlan(p);if(!paintSite)ToggleSite();
            }
            School(64,false);plantTool=PlantChoice.Tree;plantVariety=2;
            var trees=SiteBase(draftWings);
            for(int z=0;z<16;z+=2)for(int x=0;x<16;x+=2)PaintCell(ref trees,x,z);
            draftWings.site=trees;SaveGarden();FinishPlan(false);School(54,true);
            var old=draftWings;var priorAccess=DraftAccess();
            var priorSchool=Proposal(draft,out _,out _);
            int added=StampGarden(true,true,out int rejected);
            if(added==0)added=StampGarden(false,true,out rejected);
            var afterSchool=Proposal(draft,out _,out _);
            Check(priorAccess.usable==DraftAccess().usable&&Catalog.Capacity(priorSchool)==Catalog.Capacity(afterSchool)&&
                Catalog.JobCapacity(priorSchool)==Catalog.JobCapacity(afterSchool),"88 unchanged bays and school limits");
            Check(added>0,"88 retained "+added+" skipped "+rejected);
            RecallDesign();Check(draftWings.Same(old),"88 undo");RecallDesign(true);
            Pose(143,838,961);yield return photo("Fourteen88SchoolBefore");
            var beforeDrive=draftWings;
            bool repaired=TryDriveway();
            var access=DraftAccess();
            Check(repaired&&access.usable>0&&access.fromStreet!=null&&access.bays.Exists(b=>b.drive!=null&&b.walk!=null),
                $"88 driveway {priorAccess.usable}/{priorAccess.bays.Count} to {access.usable}/{access.bays.Count}");
            if(repaired){RecallDesign();Check(beforeDrive.Same(draftWings),"88 revert");RecallDesign(true);}
            siteTool=SiteUse.Parking;plantTool=PlantChoice.Auto;
            yield return photo("Fourteen88School");
            int address=selected;var planted=draftWings.site;FinishPlan(true);
            if(Placing)FinishPlan(false);Reload();
            Check(tiles[address].kind==Kind.School&&tiles[address].wings.site.species.Equals(planted.species),"88 reload");
            var savedShape=ParcelBook.For(tiles).sites[address];
            int SchoolBays()=>new ParkingLot(address,tiles[address],savedShape.street,savedShape.fit.yaw,savedShape).usable;
            Check(SchoolBays()==access.usable,"88 finished access "+SchoolBays());
            if(SixteenQA){
                var reopened=new ParkingLot(address,tiles[address],savedShape.street,savedShape.fit.yaw,savedShape);
                var turning=reopened.bays.Find(b=>b.Accessible&&b.drive.points.Count>3&&
                    Vector3.Dot(b.drive.Direction(0,1),b.drive.Direction(b.drive.Length-1,1))<.65f);
                Check(turning!=null&&Vector3.Distance(turning.drive.Last,turning.position)<.1f,"108 turn to school bay "+turning?.number);
            }
            var schoolSave=path+".school";var secondSave=path+".district";
            tiles[Index(43,59)]=new Tile{kind=Kind.Homes,level=2,people=8};
            tiles[Index(44,59)]=new Tile{kind=Kind.Shops,level=1,design=1};
            sim.Refresh();WriteSave(schoolSave,SnapshotNow());

            for(int mode=0;mode<4;mode++){
                Begin(false,ReadSave(schoolSave));Close();SetSpeed(0);
                Lots(55,60,18,29);Commit();
                if(!reviewingRow){Check(false,"94 no review "+problem);continue;}
                bool both=OppositeFront(rear,1);
                Check(both&&rowError==null,"94 curved master plan "+reviewSites.Count+" lots "+rowError);
                int opening=wallet.Money,fee=rowBill;
                stageChoice=mode==0?0:3;
                var estimate=EstimateStage(stageChoice);
                ApplyRow();
                if(wallet.rows==null||wallet.rows.Length==0){Check(false,"94 no row");continue;}
                int project=wallet.rows[0].number;
                BlockSale Row()=>System.Array.Find(wallet.rows,r=>r.number==project);
                Check(Row().budget.known&&wallet.Money==opening-fee&&Row().budget.quoted==estimate.capital,"92 saved forecast "+estimate.capital);
                int shared=0,shops=0,firstShop=0,online=0;
                for(int day=1;day<=360;day++){
                    if(day==31&&mode>0){
                        shared=Buy(Kind.Power,46,59,project)+Buy(Kind.Water,47,59,project);
                        Check(shared>0&&Row().budget.shared==shared&&shared+fee==estimate.capital,"92 linked utilities "+shared);
                        if(mode>=2){
                            Lots(48,55,18,20,3);design[3]=1;lotSettings[3]=LotRules.Preset(1);lotSettings[3].parking=0;anchor=Index(48,57);hover=Index(55,57);Preview();Commit();
                            if(reviewingRow){shops=rowBill;ApplyRow();}
                            Check(shops>0&&wallet.rows[0].kind==Kind.Shops&&!Catalog.Office(tiles[wallet.rows[0].lots[0]]),"94 market shops "+shops+" "+problem);
                        }
                        if(mode==3){
                            int id=Row().lots[^1];Revise(id);revisionRules.minFloors=1;ConfirmRevision();Close();
                            Check(tiles[id].rules.minFloors==1,"94 reduced last listing");
                        }
                    }
                    sim.Step();
                    if(day==45){Reload();Check(Row().budget.shared==shared&&Row().cost==fee,"92 midmonth reload");}
                    if(day%12==0)yield return null;
                    if(online==0&&tiles[Index(46,59)].kind==Kind.Power&&tiles[Index(46,59)].build==0)online=day;
                    if(firstShop==0&&shops>0&&wallet.rows[0].now.occupied>0)firstShop=day;
                    if(day==30||day==90||day==120||day==360){
                        var r=Row();var b=r.budget;var reading=r.now;var f=r.families;
                        long change=wallet.Money-(long)r.opening+r.cost+(wallet.editSpend-r.construction)-
                            (wallet.paidOperations-r.operating)-(wallet.Debt-r.debt)+(wallet.paidInterest-r.interest)+
                            (wallet.Reserve-r.reserve)-(wallet.landProceeds-r.landSales)-b.HousingNet(wallet);
                        Debug.Log($"Fourteen trial {mode} day {day} forecast {r.starts} sold {reading.sold} occupied {reading.occupied} residents {reading.residents} staff {tiles[address].jobs} attendance {sim.Report(address).Today.Attendance} bays {SchoolBays()} direct {r.cost+b.direct} shared {b.shared} shops {shops} roads {Maintenance()} upkeep {b.sharedMonthly} debt {wallet.Debt} cash {wallet.Money} receipts {reading.receipts} continuing {f.staying} new {f.newHere} up {f.lowUp+f.midUp} down {f.down} online {online} shopOpen {firstShop} residual {change}");
                        Check(change==0,"92 reconciled "+change);
                        if(day==120&&mode==2){
                            OpenProjects();blockPage=System.Array.FindIndex(wallet.rows,v=>v.number==project);
                            accountTab=1;Pose(250,857,952);yield return photo("Fourteen92");Close();
                        }
                    }
                }
                Check(mode==0?Row().now.sold==0:online>31&&Row().now.occupied>0&&(mode<2||firstShop>31),"94 branch "+mode);
                OpenProjects();blockPage=System.Array.FindIndex(wallet.rows,v=>v.number==project);accountTab=0;
                Pose(273,859,953);yield return photo("Fourteen94-"+mode);
                if(nextPhase&&mode==3){
                    var basis=Row().basis;
                    long net=wallet.HousingRevenue-wallet.HousingSpending-basis.housing;
                    Check(basis.Unexplained(wallet)==0&&net==wallet.housingFlows.Net-basis.sources.Net,"95 cash "+wallet.Money+" housing "+net+" permits "+wallet.housingFlows.permits);
                    showCash=true;yield return photo("Fifteen95");showCash=false;
                    streetFocus=true;
                    var offers=SmallerListings(Row(),Row().lots[0]);
                    Check(offers.total>0&&offers.fit<=offers.total,"100 shared demand "+offers.fit+" of "+offers.total);
                    int[] choices={0,Row().lots.Length/2,Row().lots.Length-1};
                    foreach(int at in choices){
                        blockTitle=at;yield return null;
                        Check(blockTitle==at,"101 selected "+at);
                    }
                    int pick=System.Array.FindIndex(Row().lots,id=>Catalog.ForSale(tiles[id]));
                    if(pick>=0){
                        blockTitle=pick;int lot=Row().lots[pick];var oldCamera=goal;
                        Revise(lot);yield return null;revisionId=-1;yield return null;yield return null;
                        Check(blockTitle==pick&&watchLot<0&&goal==oldCamera,"101 return to listing");
                    }
                    yield return photo("Fifteen101");streetFocus=false;
                    if(SixteenQA&&pick>=0){
                        int id=Row().lots[pick],beforeOptions=wallet.Money;
                        Watch(id,false);choiceLot=id;
                        yield return photo("Sixteen105Listing");
                        Check(watchLot==id&&wallet.Money==beforeOptions,"105 waiting sign keeps address and cash");
                        choiceLot=watchLot=-1;
                    }
                    WriteSave(secondSave,SnapshotNow());
                }
                if(mode==1){
                    accountTab=2;yield return photo("Fourteen93Wages");
                }
                if(mode==2){
                    accountTab=2;yield return photo("Fourteen93");
                    Check(Row().families.sampled==360&&Row().families.staying>0,"93 continuing households "+Row().families.staying);
                    yield return Press(210,526);Check(layer==Layer.Mobility,"93 mobility map");
                    yield return photo("Fourteen93Map");yield return Press(480,118);
                    Check(panel==Panel.Projects&&wallet.rows[blockPage].number==project,"93 return to same block");
                    Close();
                    var schoolLot=traffic.Parking.Lot(address);
                    bool walked=false;
                    if(schoolLot!=null)foreach(var trip in schoolLot.stays){
                        if(trip.destination.id!=address||trip.Away||trip.bay==null||!sim.TryResident(trip.home,trip.member,out var driver))continue;
                        if(traffic.AtTime(driver,(trip.arrival-.001f)/60,FastRouteRevision,out var car)&&
                            car.Parking==ParkingPhase.Entering&&Vector3.Distance(car.Position,trip.bay.position)<.5f&&
                            traffic.AtTime(driver,(trip.Inside-.001f)/60,FastRouteRevision,out var walker)&&walker.Person&&
                            Vector3.Distance(walker.Position,schoolLot.entrance)<.7f){walked=true;break;}
                    }
                    Check(walked,"88 parking arrival and door after reload · "+schoolLot?.stays.Count+" visits");
                    Pose(105,918,930);goalTilt=tilt=25;PlaceCamera();yield return photo("Fourteen94Street");
                }
                Close();
            }
            Begin(false);Close();SetSpeed(0);
            int openingDebt=wallet.Debt;
            PickTool(1);design[1]=0;anchor=Index(43,58);hover=Index(65,58);Preview();Commit();PickTool(0);
            Buy(Kind.Power,46,59);Buy(Kind.Water,47,59);
            Lots(48,55,18,29);Commit();if(reviewingRow)ApplyRow();
            for(int day=1;day<=360&&!wallet.Insolvent;day++){sim.Step();if(day%20==0)yield return null;}
            Check(wallet.Day>0,"94 unassisted day "+wallet.Day+" initial debt "+openingDebt+" final debt "+wallet.Debt+" cash "+wallet.Money+" insolvent "+wallet.Insolvent);
            Pose(213,833,945);yield return photo("Fourteen94Start");
            if(nextPhase){
                if(System.IO.File.Exists(secondSave))yield return SecondBlockTrial(secondSave,address,photo,Check);
                Open(Panel.Budget);outlookMonths=12;fundCase=1;
                yield return photo("Fifteen96");
                if(SixteenQA){
                    var s=sim.Stats;
                    int core=s.Net+wallet.DebtService;
                    Check(core==s.Income-(s.Expenses-wallet.DebtService),"104 before debt "+core+" after "+s.Net+" debt payments "+wallet.DebtService);
                    yield return photo("Sixteen104");
                }
                Close();
                Begin(false);Close();SetSpeed(0);sim.Borrow();
                for(int d=1;d<29;d++)sim.Step();
                long before=wallet.fundIncome;
                int first=wallet.Money;sim.MoveReserve(30000);sim.Step();Reload();
                sim.MoveReserve(-30000);sim.Step();
                Check(wallet.fundIncome==before+2&&wallet.Reserve==0,"96 daily accrual after reload "+wallet.fundIncome);
                var model=CityState.Founded();model.Money=50001;model.Debt=50000;
                var hold=ProjectCash(model,-model.DebtService,12,0,0,50000);
                var pay=ProjectCash(model,-model.DebtService,12,0,0,0,50000);
                Check(hold.draw>0&&hold.liquid-hold.debt<pay.liquid-pay.debt,"96 no debt arbitrage");
                wallet.Money=0;wallet.Debt=sim.CreditLimit;wallet.Reserve=500;sim.Step();
                Check(!wallet.Insolvent&&wallet.Reserve<500,"96 draw before credit");
                wallet.Reserve=0;wallet.Money=-500;sim.Step();
                Check(wallet.Insolvent&&sim.EmergencyLoan==0,"96 credit ceiling");
            }
            if(SixteenQA){
                // Post both local and suburban entries to a throwaway ledger.
                Begin(false);Close();SetSpeed(0);
                for(int d=0;d<14;d++)sim.Step();
                var cashStart=CashBasis.At(wallet);
                sim.Book.Tax(-1,123,1);sim.Book.Tax(-1,321,2);sim.Book.Grant(-1,42);
                sim.Book.Tax(1,1234,1);sim.Book.Grant(1,245);
                Reload();sim.Step();
                var flows=wallet.housingFlows;
                Check(flows.permits==135&&flows.transfers==321&&flows.aid==45&&cashStart.Unexplained(wallet)==0,
                    $"104 midmonth permit {flows.permits} transfers {flows.transfers} grants {flows.aid} gap {cashStart.Unexplained(wallet)}");
            }
            if(SixteenQA)yield return ShopAccessFlight(photo,Check,Pose,Reload);
            if(SixteenQA)yield return PhaseSixteenTrial(secondSave,address,photo,Check);
            Debug.Log("Fourteen finished");
        }
    }
}
