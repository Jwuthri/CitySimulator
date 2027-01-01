using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static Haven.Grid;

namespace Haven {
    public sealed partial class Mayor {
        IEnumerator BlockTrial(Func<string,IEnumerator> shot,string folder){
            string save=Application.temporaryCachePath+"/Block21-"+Screen.width+".tide";
            bool quick=Array.IndexOf(Environment.GetCommandLineArgs(),"-blocksOnly")>=0;
            largerText=Screen.width<=1280;
            void Check(bool b,string name)=>Debug.Log("Block21 "+(b?"PASS ":"FAIL ")+name);
            void Aim(float x=823,float z=978,float range=290,float yaw=-15,float pitch=54){
                goal=focus=new Vector3(x,1,z);tilt=goalTilt=pitch;angle=goalAngle=yaw;distance=goalDistance=range;
                SetSun(11);PlaceCamera();view.Changed();view.Rebuild(true);noticeEnd=0;
            }
            void StartBlock(bool reload=false){
                if(reload)Begin(false,ReadSave(save));else Begin(false);
                Close();SetSpeed(0);zoneAdvanced=false;PickTool(0);
            }
            void Road(int a,int b,int c,int d){
                PickTool(1);design[1]=0;editLanes=resurface=false;anchor=Index(a,b);hover=Index(c,d);Preview();
                Check(problem==null,"road "+problem);if(problem==null)Commit();anchor=-1;PickTool(0);
            }
            void FillPlan(int from,int to){
                PickTool(2);freeShape=followRoad=rowLots=false;paintLots=holdNextRow=true;
                design[2]=2;lotSettings[2]=LotRules.Preset(2);lotSettings[2].parking=0;
                anchor=from;hover=to;Preview();Commit();
                Check(reviewingRow&&!gridReview,"held "+reviewSites.Count+" sites "+problem+" "+rowError);
                if(reviewingRow)OpenStage();
            }
            string Survey()=>rowBill+"/"+string.Join("|",reviewSites.ConvertAll(p=>p.address+":"+string.Join(";",p.ring)));
            bool InsideAll(StreetFace f){
                for(int i=0;i<reviewSites.Count;i++){
                    if(!f.Allows(reviewSites[i],tiles))return false;
                    for(int j=0;j<i;j++)if(reviewSites[i].Overlaps(reviewSites[j]))return false;
                }
                return reviewDoors==reviewSites.Count;
            }
            string legacy=Environment.GetEnvironmentVariable("TIDE_OLD");
            if(!string.IsNullOrEmpty(legacy)){
                Begin(false,ReadSave(legacy));SetSpeed(0);int first=wallet.Day;sim.Step();
                Check(wallet.Day==first+1,"143 legacy save advances");
            }
            int seed=Index(53,60);
            StartBlock();sim.Borrow();Road(43,58,61,58);
            Check(TraceFace(seed,out _)==null,"144 broken loop");
            Road(46,59,46,64);Road(56,59,56,64);Road(47,64,55,64);
            Road(61,59,61,64);Road(57,64,60,64);
            var left=TraceFace(seed,out _);var right=TraceFace(Index(59,60),out _);
            Check(left!=null&&right!=null&&!left.land.Overlaps(right.land),"144 independent neighbours");
            // A physically open street can still have a continuous chain of road cells.
            int slit=Index(50,64);var originalRoad=tiles[slit];
            tiles[slit].curveA=tiles[slit].curveC=Index(49,64);tiles[slit].curveB=Index(51,64);
            tiles[slit].curveFrom=.48f;tiles[slit].curveTo=.52f;tiles[slit].corridor=6;
            Check(TraceFace(seed,out _)==null&&faceBreak!=default,"152 broken curb");
            tiles[slit]=originalRoad;tiles[slit].corridor=6;tiles[slit].design=Catalog.Pedestrian;
            Check(TraceFace(seed,out _)!=null,"152 pedestrian edge");
            tiles[slit]=originalRoad;
            int deck=Index(50,60);tiles[deck].spanRoot=Index(50,58)+1;
            Check(TraceFace(seed,out _)?.land.Contains(deck)==true,"144 deck does not split land");tiles[deck].spanRoot=0;
            int shop=Index(47,59);tiles[shop]=new Tile{kind=Kind.Shops,level=1,design=1};sim.Refresh();
            FillPlan(seed,seed);Aim();
            if(reviewingRow){
                Check(!reviewSites.Exists(p=>p.cells.Contains(shop))&&InsideAll(left),"144 occupied corner preserved");
                int cash=wallet.Money;string quote=Survey();int charge=rowBill;
                int index=reviewSites.Count-1;rowIndex=index;streetStudy=showFuture=true;ReviewQuote();
                Aim(825,978,225);yield return shot("143-Buildings");
                streetStudy=showFuture=false;ReviewQuote();Aim();
                Check(quote==Survey()&&rowIndex==index,"143 view retains quote and selection");
                yield return shot("143-Block");
                PickTool(0);FillPlan(Index(49,61),Index(49,61));Check(quote==Survey(),"144 same face same bill");
                blockTab=5;Aim();yield return shot("145-Seams");
                ApplyRow();Check(!reviewingRow&&wallet.Money==cash-charge,"144 charged once "+rowError);
                if(!reviewingRow){
                    WriteSave(save,SnapshotNow());UndoEdit();
                    Check(wallet.Money==cash&&tiles[shop].kind==Kind.Shops,"144 undo kept shop");
                    StartBlock(true);Check(wallet.rows[0].cost==charge&&tiles[shop].kind==Kind.Shops,"144 reload");
                    Aim();yield return shot("144-Bought");
                }
            }
            StartBlock();sim.Borrow();Road(43,58,65,58);
            PickTool(2);freeShape=paintLots=false;rowLots=followRoad=holdNextRow=true;
            design[2]=2;lotSettings[2]=LotRules.Preset(2);lotSettings[2].parking=0;
            FixMetres(new Vector2Int(30,30));anchor=Index(48,59);hover=Index(55,59);Preview();Commit();
            if(reviewingRow){
                OpenStage();Aim();yield return shot("143-Four");
                Check(reviewSites.Count==4,"143 four titles");
                // Independently vary lending and cost coverage in an isolated
                // developer quote. Neither observation writes to the parcel book.
                var model=reviewTiles[0];var builder=new Builders{Rate=400};
                var applicant=model;applicant.connected=applicant.power=applicant.water=true;
                applicant.income=0;applicant.rules.bands=0;
                var grid=new Haven.Network{Generation=100,Supply=100};int capacity=CitySim.OpeningSize(applicant);
                var pool=new ZoneDemand{Homes=new Unity.Mathematics.int3(capacity,0,0)};
                int room=pool.Reserve(applicant,10,false),second=pool.Reserve(applicant,11,false);
                Check(room==capacity&&second==0&&CitySim.CheckPermit(applicant,3,grid,54,second,Permit.Ready)==Permit.Size,
                    "154 one opening cannot be promised twice");
                var pending=new BlockSale{deferred=new[]{new DeferredTitle{plan=model},new DeferredTitle{plan=model}}};
                bool Observe(){
                    builder.Social=0;
                    var viable=builder.Ask(model,72,default,default,default,out _);
                    builder.Social=50;
                    var expensive=builder.Ask(model,72,default,default,default,out _);
                    return ObserveOffers(ref pending,new[]{(int)viable,(int)expensive});
                }
                Check(!Observe()&&pending.lastOffers[0]==(int)Permit.Credit,"148 legacy comparison silent");
                builder.Credit=10000000;
                var narrow=model;narrow.rules.minFloors=1;
                Check(builder.Ask(narrow,10,default,default,default,out int low)==Permit.Costs&&
                    builder.Ask(model,10,default,default,default,out int prior)==Permit.Costs&&low==prior,"154 shrinking does not fix costs");
                Check(Observe()&&!Observe()&&pending.lastOffers[1]==(int)Permit.Costs,"148 recovered credit only once");
                pinnedLots.Add(RowId(0));pinnedLots.Add(RowId(1));
                Check(!YardEdit()&&!YardEdit(side:1),"145 pinned neighbours stay fixed");
                pinnedLots.Clear();
                var original=reviewSites[0];
                if(YardEdit(side:-1)){
                    blockTab=5;Aim(804,957,174);yield return shot("145-Side");
                    undoStreet();Check(reviewSites[0]==original,"145 side strip undo");
                }
                bool added=YardEdit();Check(added,"145 rear garden");
                if(added){
                    int id=RowId(rowIndex);var p=reviewSites[rowIndex];int area=p.fit.area;
                    Check(p.gardenPoints.Length>0&&PaintYard(0),"145 paint");
                    blockTab=5;Aim(813,957,195);yield return shot("145-Plant");
                    ApplyRow();if(!reviewingRow){
                        WriteSave(save,SnapshotNow());StartBlock(true);
                        Check(ParcelBook.For(tiles).sites.TryGetValue(id,out var yard)&&yard.fit.area==area&&yard.YardAt(0)==2,"145 reload garden");
                    }
                }
            }
            StartBlock();Road(43,58,65,58);
            var painted=CurveParcel.Rectangle(new Vector2Int(792,936),Vector2Int.right,Vector2Int.up,54,54,Index(51,58));
            painted.streetLot=false;painted.painted=true;painted.ring[3].x+=700;
            if(painted.SurveyShape()==null&&painted.PrepareBrush()&&Curves.AttachShape(tiles,painted)){
                painted.Assign(Index(51,60));
                var garden=painted.WithYard(tiles,6,0,1);
                var planned=painted.Plan(new Tile{kind=Kind.Homes,design=2,rules=LotRules.Preset(2)});
                Check(painted.FitsPlan(planned.wings),"145 valid painted plan");
                var restored=garden==null?null:Curves.Restore(garden,tiles,planned.wings);
                if(garden!=null){
                    Check(Curves.Restore(garden,tiles)==null,"145 reject missing painted plan");
                    tiles[painted.address]=planned;
                    Check(Curves.Restore(garden,tiles)!=null,"145 purchased painted plan");
                    tiles[painted.address]=default;
                }
                bool same=restored!=null&&restored.fit.Center==painted.fit.Center&&restored.Portal==painted.Portal;
                for(int z=0;z<16&&same;z++)for(int x=0;x<16;x++)
                    if(restored.Editable(x,z)!=painted.Editable(x,z))same=false;
                Check(same,"145 tapered brush kept");
            }else Check(false,"145 tapered fixture");
            string ledger=folder+"blocks.csv";
            File.WriteAllText(ledger,"arm,mode,day,lots,occupied,frontage,households,residents,jobs,enrolled,attending,visits,walks,spend,perOccupied,ops,debt,net,cash,residual,waiting,approval\n");
            for(int arm=0;arm<2;arm++){
                StartBlock();sim.Borrow();
                if(arm==1){
                    PickTool(CurveTool);design[1]=0;resurface=editLanes=false;
                    firstPoint=Index(48,59);bend=Index(52,63);hover=Index(55,68);Preview();
                    Check(problem==null&&brush.Count>=5,"144 diagonal "+problem);
                    ClickCurve();PickTool(0);Road(56,45,56,68);Road(43,58,55,58);
                }else{
                    Road(56,45,56,68);Road(43,58,55,58);Road(46,59,46,64);Road(47,64,55,64);
                }
                var face=TraceFace(seed,out string problemFace);
                Check(face!=null,"144 face "+arm+" "+problemFace+" "+faceBreak);
                if(face==null)continue;
                tiles[Index(57,58)]=new Tile{kind=Kind.Parking,level=1,design=1,decks=1,parkingFee=2};
                tiles[Index(57,53)]=new Tile{kind=Kind.Power,level=1};
                tiles[Index(57,54)]=new Tile{kind=Kind.Water,level=1};
                tiles[Index(57,51)]=new Tile{kind=Kind.Industry,level=2,design=1};
                int school=Index(49,57);tiles[school]=new Tile{kind=Kind.School,level=1,design=1};
                for(int j=46;j<=55;j++)tiles[j<51?Index(55,j):Index(j,57)]=new Tile{kind=Kind.Homes,level=2,people=18,design=2};
                sim.Refresh();traffic.Refresh();
                for(int d=0;d<30;d++){sim.Step();if(d%10==0)yield return null;}
                WriteSave(save,SnapshotNow());
                // Choose the same street address in the two layouts, before
                // choosing a use. Neither draft is charged during this pass.
                int anchorShop=-1;
                FillPlan(seed,seed);
                if(!reviewingRow)continue;
                if(arm==1){
                    int tested=0;
                    foreach(var p in reviewSites){
                        if(p.free)continue;
                        foreach(int edge in new[]{-1,1}){
                            var expanded=p.WithYard(tiles,4,edge,1);
                            if(expanded==null)continue;
                            var back=Curves.Restore(expanded,tiles);
                            Check(back!=null&&back.Portal==p.Portal&&back.fit.Center==p.fit.Center,"145 curved yard restore");
                            tested++;break;
                        }
                        if(tested>0)break;
                    }
                    Check(tested>0,"145 curved side garden");
                }
                var inward=reviewSites.ConvertAll(p=>p.address);
                Check(InsideAll(face),"144 interior doors "+reviewDoors);
                Aim(arm==1?854:819,988,arm==1?325:286,-10,70);
                yield return shot("144-Face"+arm);
                if(arm==1){
                    Check(InsideAll(face),"152 linked inner curb");
                    yield return shot("152-Curbs");
                    int refused=permitList.IndexOf(Permit.Costs);
                    Check(refused>=0,"154 cost refusal");
                    if(refused>=0){
                        rowIndex=refused;ReviewQuote();blockTab=11;
                        yield return shot("154-Bid");
                    }
                }
                PickTool(0);
                if(arm==0){
                    // A separate purchase is discarded before the controlled comparisons.
                    FillPlan(seed,seed);blockTab=4;
                    works.waste=Index(39,50);ReviewQuote();
                    Check(orderQuote.error!=null,"156 disconnected service refused");
                    works.waste=Index(57,60);ReviewQuote();
                    Check(orderQuote.error==null&&orderQuote.wasteFull>orderQuote.wasteNow,"156 collection with staff "+orderQuote.error+" "+orderQuote.wasteFull);
                    works.active=true;ReviewQuote();Aim(852,978,315);yield return shot("156-Services");
                    int charged=wallet.Money-rowBill-orderQuote.price,site=works.waste;
                    ApplyRow();Check(!reviewingRow&&tiles[site].kind==Kind.Waste&&wallet.Money==charged,"156 linked yard charged once "+rowError);
                    for(int day=0;day<90;day++){sim.Step();if(day%15==0)yield return null;}
                    Check(tiles[site].build==0&&tiles[site].coverage.x>0&&tiles[site].coverage.x<=Catalog.ReadyCapacity(tiles[site]),"156 service delivered "+tiles[site].coverage.x+" units, "+tiles[site].jobs+" staff");
                    StartBlock(true);
                }
                int start=Index(face.lo.x,face.lo.y),end=Index(face.hi.x,face.hi.y);
                FillPlan(start,end);
                if(!reviewingRow)continue;
                foreach(var p in reviewSites)if(face.Allows(p,tiles)&&inward.Contains(p.address)&&p.free){anchorShop=p.address;break;}
                if(anchorShop<0)foreach(var p in reviewSites)if(face.Allows(p,tiles)&&inward.Contains(p.address)){anchorShop=p.address;break;}
                Check(anchorShop>=0,"150 shared shop address "+anchorShop);
                PickTool(0);
                for(int mode=0;mode<7;mode++){
                    if(quick&&mode!=4&&mode!=6)continue;
                    StartBlock(true);
                    var basis=CashBasis.At(wallet);
                    bool box=mode==1||mode==2,mixed=mode>=4||mode==2;
                    int approval=0,store=-1;
                    if(mode>0){
                        FillPlan(box?start:seed,box?end:seed);
                        if(!reviewingRow)continue;
                        if(box){
                            for(int i=reviewSites.Count-1;i>=0;i--)if(!face.Allows(reviewSites[i],tiles)){
                                reviewSites.RemoveAt(i);reviewTiles.RemoveAt(i);
                            }
                            rowIndex=0;if(reviewSites.Count==0){Check(false,"150 empty clip");continue;}ReviewQuote();
                        }
                        if(mixed){
                            int selectedShop=reviewSites.FindIndex(p=>p.address==anchorShop);
                            if(selectedShop<0){Check(false,"150 shop missing");continue;}
                            rowIndex=selectedShop;ReviewQuote();BeginMix();
                            ChangeDraftUse(Kind.Shops);RefreshMix();
                            int amount=rowBill;store=RowId(rowIndex);
                            Check(reviewTiles[rowIndex].kind==Kind.Shops,"147 shop alternative "+store);
                            SwitchMix();Check(reviewTiles[rowIndex].kind==Kind.Homes,"147 original kept");
                            SwitchMix();Check(reviewTiles[rowIndex].kind==Kind.Shops&&rowBill==amount&&wallet.Money==basis.cash,"147 no charges");
                            if(mode==4){
                                Aim(845,976,280);yield return shot("147-Mix"+arm);
                                if(arm==1){
                                    Check(mixBase[store].use==Kind.Homes&&reviewTiles[rowIndex].kind==Kind.Shops,"153 shop highlighted");
                                    yield return shot("153-Plan");
                                    blockTab=13;yield return shot("157-Outlook");
                                    Check(wallet.Money==basis.cash,"157 alternatives did not spend");
                                }
                                QuoteSchool();blockTab=10;
                                Check(schoolQuote.site==school+1,"149 reachable school "+schoolReach);
                                yield return shot("149-School"+arm);
                            }
                            pinnedLots.Add(store);
                        }
                        if(mode>=5){blockTab=6;FirstStage();Check(skipped.Count>0,"148 deferred "+skipped.Count);}
                        int total=rowBill;ApplyRow();
                        Check(!reviewingRow&&basis.cash-wallet.Money==total,"150 purchase "+arm+" "+mode+" "+rowError);
                        if(reviewingRow)continue;
                        if(mode==4){
                            int roofs=0;bool supported=true;
                            foreach(int id in wallet.rows[0].lots){
                                var parcel=ParcelBook.For(tiles).sites[id];var t=tiles[id];t.level=1;
                                var shape=parcel.Envelope(t);if(shape==null)continue;
                                roofs++;if(!shape.RoofSupported()){supported=false;Debug.Log("Block21 roof "+id);}
                            }
                            Check(roofs>0&&supported,"146 supported roofs "+roofs);
                            string reload=save+".roof";
                            WriteSave(reload,SnapshotNow());
                            foreach(int id in wallet.rows[0].lots){tiles[id].level=1;tiles[id].build=0;}
                            Aim(844,963,174,-22,74);yield return shot("146-Roofs"+arm);
                            Aim(838,956,112,153,32);yield return shot("146-Front"+arm);
                            float stamp=Time.realtimeSinceStartup;
                            for(int frame=0;frame<12;frame++){angle=goalAngle=132+3*frame;PlaceCamera();yield return null;}
                            Debug.Log($"Block21 146 orbit {arm} {(Time.realtimeSinceStartup-stamp)*1000/12:F1} ms");
                            Begin(false,ReadSave(reload));Close();SetSpeed(0);File.Delete(reload);
                            Check(wallet.rows[0].budget.school.site==school+1,"149 saved school estimate");
                        }
                        if(mode==6&&HasStage(wallet.rows[0])){
                            var r=wallet.rows[0];int id=r.deferred[0].id;var original=tiles[id];var cash=wallet.Money;
                            tiles[id]=new Tile{kind=Kind.Park,level=1};
                            Check(ReadOffers(ref r)&&!ReadOffers(ref r)&&wallet.Money==cash,"148 changed once");
                            tiles[id]=original;
                            // Repeat through the live board on a temporary obstruction.
                            tiles[id]=new Tile{kind=Kind.Park,level=1};CheckDeferred();OpenProjects();accountTab=0;Aim();
                            yield return shot("148-Changed"+arm);
                            Check(!wallet.rows[0].stageNotice.Contains("$"),"155 lost frontage has no price");
                            DismissOffers(0);Close();
                            if(arm==1){
                                string temp=save+".notice";
                                tiles[id]=original;WriteSave(temp,SnapshotNow());tiles[id]=new Tile{kind=Kind.Park,level=1};
                                if(ResumeStage(wallet.rows[0])){
                                    Aim();yield return shot("155-Review");
                                    int before=wallet.Money,expected=Catalog.Price(reviewTiles[rowIndex]);
                                    FirstStage(true);ApplyRow();
                                    Check(!reviewingRow&&wallet.Money==before-expected&&wallet.rows[0].lots.Length==1&&wallet.rows[0].deferred?.Length==r.deferred.Length-1,"155 selected only, blocked preserved");
                                    tiles[id]=original;
                                    string next=temp+".later";WriteSave(next,SnapshotNow());Begin(false,ReadSave(next));Close();SetSpeed(0);File.Delete(next);
                                    Check(ResumeStage(wallet.rows[0])&&reviewTiles.Count==r.deferred.Length-1,"155 reload and recover");
                                    if(reviewingRow){FirstStage(true);ApplyRow();Check(wallet.rows[0].parentBlock==wallet.rows[1].number,"155 linked third purchase");}
                                }else Check(false,"155 resume");
                                Begin(false,ReadSave(temp));Close();SetSpeed(0);File.Delete(temp);
                            }
                            tiles[id]=original;
                            CheckDeferred();DismissOffers(0);Check(wallet.Money==cash,"148 unreserved");
                        }
                    }
                    int visits=0,walks=0;
                    for(int day=1;day<=(quick?30:720);day++){
                        if(mode>=5&&approval==0&&HasStage(wallet.rows[0])){
                            if(mode==6)CheckDeferred();
                            var r=wallet.rows[0];
                            if(mode==5?day==61:!string.IsNullOrEmpty(r.stageNotice)&&Array.Exists(r.lastOffers,p=>p>=0&&Eligible((Permit)p))){
                                Debug.Log($"Block21 approval {arm} {mode} day {day} {r.stageNotice}");
                                if(ResumeStage(r)){ApplyRow();if(!reviewingRow)approval=day;}
                            }
                        }
                        traffic.EnsureDay(FastRouteRevision);CollectParking(1440);wallet.parkingThrough=0;sim.Step();
                        if(day%18==0)yield return null;
                        if(store>=0){
                            visits+=sim.Report(store).Today.Customers;
                            for(int j=0;sim.TryWorker(store,j,out var c);j++)if(!c.Absent&&c.Daytime==store&&c.Travel==TravelMode.Walk)walks++;
                        }
                        if(mode==4&&arm==1&&day<=90&&day%30==0){
                            var row=wallet.rows[0];
                            Check(row.budget.cashForecast?.Length==3&&wallet.MonthlyAccounts[^1].day==wallet.Day,"157 close "+day+" actual "+wallet.Money+" vs "+row.budget.cashForecast?[day/30-1]);
                            if(day==90){
                                OpenProjects();streetFocus=false;accountTab=3;blockPage=0;compareCloses=true;
                                Aim(843,965,228);yield return shot("157-Closes");compareCloses=false;Close();
                            }
                        }
                        if(day!=30&&day!=90&&day!=360&&day!=720)continue;
                        int lots=0,occupied=0,front=0,homes=0,jobs=0,families=0,enrolled=0,present=0;
                        var waiting=new SortedDictionary<Permit,int>();
                        if(mode>0)foreach(var r in wallet.rows)foreach(int id in r.lots){
                            var t=tiles[id];lots++;
                            if(Catalog.ForSale(t)){var p=sim.WaitingOn(id,out _);waiting[p]=waiting.GetValueOrDefault(p)+1;}
                            if(t.level==0||t.build>0)continue;
                            if(t.people+t.jobs>0){occupied++;front+=ParcelBook.For(tiles).sites[id].FrontMetres;}
                            if(t.kind==Kind.Homes){
                                homes+=t.people;families+=sim.Property(id).Households;
                                for(int j=0;sim.TryResident(id,j,out var child);j++)if(child.School>=0){enrolled++;if(child.ClinicLot<0)present++;}
                            }
                            jobs+=Catalog.FilledJobs(t);
                        }
                        var m=wallet.MonthlyAccounts[^1];long paid=wallet.editSpend-basis.edits,gap=basis.Unexplained(wallet);
                        string per=occupied>0?(paid/occupied).ToString():"",trips=store<0?",":visits+","+walks;
                        string causes=string.Join(" ",System.Linq.Enumerable.Select(waiting,v=>v.Key+"="+v.Value));
                        File.AppendAllText(ledger,$"{arm},{mode},{day},{lots},{occupied},{front},{families},{homes},{jobs},{enrolled},{present},{trips},{paid},{per},{m.paid},{m.service},{m.paid-m.service},{wallet.Money},{gap},{causes},{approval}\n");
                        Check(gap==0&&wallet.Day==basis.day+day,$"150 {arm}/{mode} day {day} residual {gap}");
                        if(mode==4&&(day==30||day==720)){
                            OpenProjects();streetFocus=false;accountTab=4;blockPage=0;Aim(843,965,228);
                            yield return shot($"149-Day{day}-{arm}");accountTab=3;yield return shot($"150-Day{day}-{arm}");
                            if(arm==1&&day==720){
                                Check(m.day==wallet.Day&&wallet.Day-wallet.rows[0].day==720&&basis.Unexplained(wallet)==0,"151 close "+m.day+" net "+(m.paid-m.service));
                                yield return shot("151-Accounts");
                            }
                            Close();
                            if(arm==1){Aim(845,976,280);yield return shot("153-Day"+day);}
                        }
                    }
                }
            }
            if(File.Exists(save))File.Delete(save);
            Debug.Log("Block21 finished");
        }
    }
}
