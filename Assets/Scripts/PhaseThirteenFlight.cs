using System.Collections;
using UnityEngine;
using static Haven.Grid;
namespace Haven {

    public sealed partial class Mayor {
        IEnumerator PhaseThirteenFlight(System.Func<string,IEnumerator> photo){
            void Check(bool ok,string label)=>Debug.Log("Thirteen "+(ok?"PASS ":"FAIL ")+label);
            void Pose(float range,float x=828,float z=944){
                goal=focus=new Vector3(x,0,z);tilt=goalTilt=55;angle=goalAngle=-16;distance=goalDistance=range;
                PlaceCamera();view.Rebuild(true);noticeEnd=0;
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
            string path=Application.temporaryCachePath+"/phase13-test.tide";
            void Reload(){WriteSave(path,SnapshotNow());Begin(false,ReadSave(path));Close();SetSpeed(0);}
            if(Screen.width<=1280)largerText=true;
            void Lots(int start,int end,int width=21,int depth=29,int kind=2,bool follow=true){
                PickTool(kind);freeShape=false;design[kind]=2;paintLots=false;rowLots=true;followRoad=follow;holdNextRow=true;
                lotSettings[kind]=LotRules.Preset(2);lotSettings[kind].parking=0;
                FixMetres(new Vector2Int(width,depth));anchor=Index(start,59);hover=Index(end,59);Preview();
            }
            Road();
            void School(int width,bool taper){
                PickTool(8);design[8]=1;freeShape=true;
                var p=CurveParcel.Rectangle(new Vector2Int(792,936),Vector2Int.right,Vector2Int.up,width,54,Index(51,58));
                p.streetLot=false;p.painted=true;if(taper)p.ring[3].x+=700;
                string error=p.SurveyShape();
                Check(error==null&&p.PrepareBrush()&&Curves.AttachShape(tiles,p),"79 school "+error);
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
                Catalog.JobCapacity(priorSchool)==Catalog.JobCapacity(afterSchool),"79 unchanged bays and school limits");
            Check(added>0,"79 retained "+added+" skipped "+rejected);
            RecallDesign();Check(draftWings.Same(old),"79 undo");RecallDesign(true);
            Pose(143,838,961);yield return photo("Thirteen79Before");
            var beforeDrive=draftWings;
            bool repaired=TryDriveway();
            var access=DraftAccess();
            Check(repaired&&access.usable>0&&access.fromStreet!=null&&access.bays.Exists(b=>b.drive!=null&&b.walk!=null),
                $"79 driveway {priorAccess.usable}/{priorAccess.bays.Count} to {access.usable}/{access.bays.Count}");
            if(repaired){RecallDesign();Check(beforeDrive.Same(draftWings),"79 revert");RecallDesign(true);}
            siteTool=SiteUse.Parking;plantTool=PlantChoice.Auto;
            yield return photo("Thirteen79");
            int address=selected;var planted=draftWings.site;FinishPlan(true);
            if(Placing)FinishPlan(false);Reload();
            Check(tiles[address].kind==Kind.School&&tiles[address].wings.site.species.Equals(planted.species),"79 reload");
            var savedShape=ParcelBook.For(tiles).sites[address];
            int SchoolBays()=>new ParkingLot(address,tiles[address],savedShape.street,savedShape.fit.yaw,savedShape).usable;
            Check(SchoolBays()==access.usable,"79 finished access "+SchoolBays());
            var schoolSave=Application.temporaryCachePath+"/thirteen-school.tide";
            tiles[Index(43,59)]=new Tile{kind=Kind.Homes,level=2,people=8};
            tiles[Index(44,59)]=new Tile{kind=Kind.Shops,level=1,design=1};
            sim.Refresh();WriteSave(schoolSave,SnapshotNow());
            Road();PickTool(2);design[2]=2;freeShape=true;lotSettings[2]=LotRules.Preset(2);
            var privateSite=CurveParcel.Rectangle(new Vector2Int(792,936),Vector2Int.right,Vector2Int.up,54,54,Index(51,58));
            privateSite.streetLot=false;privateSite.painted=true;privateSite.ring[3].x+=700;
            if(privateSite.SurveyShape()==null&&privateSite.PrepareBrush()&&Curves.AttachShape(tiles,privateSite)){
                privateSite.Assign(Index(51,60));BeginPlan(privateSite);if(!paintSite)ToggleSite();
                // Reuse the same blocked layout under a residential permit.
                placement.rules.minFloors=1;placement.rules.maxFloors=4;
                draftWings=beforeDrive;previewParking=null;
                int funds=wallet.Money;
                var start=DraftAccess();
                bool changed=TryDriveway();
                Check(changed&&DraftAccess().usable>start.usable,"79 private "+start.usable+" to "+DraftAccess().usable);
                int front=privateSite.street;privateSite.street=-1;previewParking=null;
                Check(!TryDriveway()&&wallet.Money==funds,"79 no street no charge");
                privateSite.street=front;FinishPlan(false);
            }else Check(false,"79 private site");
            Road();PickTool(1);anchor=Index(48,52);hover=Index(52,57);Preview();SnapStreet(hover);
            Check(snapEnd>=0&&tiles[hover].kind==Kind.Road&&problem==null,"80 snap "+snapEnd+" "+problem);
            int junction=hover;int joinPrice=price,joinCash=wallet.Money;Pose(209,777,875);yield return photo("Thirteen80");Commit();
            Check(tiles[Index(48,52)].kind==Kind.Road&&tiles[junction].kind==Kind.Road&&junction/N==58&&wallet.Money==joinCash-joinPrice,"80 connected");
            UndoEdit();anchor=junction;hover=Index(48,52);Preview();
            Check(problem==null,"80 reverse "+problem);
            for(int trial=0;trial<4;trial++){
                Begin(false);Close();SetSpeed(0);SetSun(10.5f);sim.Borrow();
                for(int z=49;z<=59;z++)for(int x=38;x<=65;x++)tiles[Index(x,z)]=default;
                PickTool(1);design[1]=0;int a=Index(39,50),b=trial<2?Index(64,50):Index(63,57);
                anchor=trial%2==0?a:b;hover=anchor==a?b:a;Preview();
                int baseRoads=Maintenance();int cash=wallet.Money,bill=price,running=streetQuote.upkeep;
                Check(problem==null&&bill==750&&running==25&&streetQuote.metres==400,
                    $"81 alignment {trial} {streetQuote.metres} m cost {bill} monthly {running} {problem}");
                if(trial==2){Pose(475,759,858);yield return photo("Thirteen81");}
                Commit();Check(wallet.Money==cash-bill,"81 debit");UndoEdit();Check(wallet.Money==cash,"81 undo");
                if(trial==0){
                    tiles[Index(50,50)].land=Land.Sea;anchor=a;hover=b;Preview();
                    Check(streetQuote.bridges==1&&price==870,"81 bridge "+price);
                    Commit();int paid=wallet.Money;
                    anchor=Index(40,50);hover=Index(42,50);design[1]=Catalog.Avenue;resurface=true;Preview();
                    int upgrade=price;Commit();
                    Check(wallet.Money==paid-upgrade&&upgrade>0&&tiles[Index(41,50)].design==Catalog.Avenue,"81 partial "+upgrade);
                    resurface=false;
                }
                if(trial==2){
                    anchor=a;hover=b;Preview();Commit();Reload();
                    Check(sim.MonthlyRoadCost==Maintenance()&&Maintenance()==baseRoads+25,"81 reload upkeep "+(Maintenance()-baseRoads));
                    PickTool(1);resurface=true;design[1]=Catalog.Avenue;anchor=hover=a;Preview();
                    int change=streetQuote.upkeep;Commit();
                    Check(tiles[a].design==Catalog.Avenue&&Maintenance()==baseRoads+25+change,"81 upgrade "+change);
                    resurface=false;
                }
            }
            Road();PickTool(1);anchor=Index(44,63);hover=Index(60,63);Preview();Commit();PickTool(0);
            Lots(48,55,30,30);Commit();
            if(reviewingRow){
                int n=reviewSites.Count;
                bool pairedOK=OppositeFront(Index(52,63),0);
                Check(pairedOK&&reviewSites.Count>n,"82 two fronts "+n+" to "+reviewSites.Count+" "+rowError);
                Pose(241,859,968);yield return photo("Thirteen82");
                if(pairedOK){
                    undoStreet();Check(reviewSites.Count==n,"82 undo");
                    rowIndex=1;
                    bool passage=OppositeFront(Index(52,63),2);
                    Check(passage&&crossing!=null,"82 passage "+rowError);
                    if(passage){yield return photo("Thirteen82Path");undoStreet();}
                    OppositeFront(Index(52,63),1);
                    ApplyRow();Reload();Check(wallet.rows!=null&&wallet.rows.Length>0&&wallet.rows[0].lots.Length>n,"82 deep yards reload");
                }
            }else Check(false,"82 review");
            for(int side=0;side<2;side++){
                Road();PickTool(1);anchor=Index(44,62);hover=Index(60,65);Preview();Commit();PickTool(0);
                Lots(side==0?48:55,side==0?55:48,30,30);Commit();
                int countBefore=reviewSites.Count;
                bool infill=reviewingRow&&OppositeFront(Index(50,63),1);
                Check(infill&&reviewDoors==reviewSites.Count&&rowError==null,"82 wedge "+side+" "+countBefore+" to "+reviewSites.Count+" "+rowError);
                if(infill&&side==0){Pose(252,859,968);yield return photo("Thirteen82Wedge");}
                PickTool(0);
            }
            Road();Lots(44,59,10,36);frontPress=new Vector3(704,0,944);frontCursor=new Vector3(944,0,944);Preview();Commit();
            if(reviewingRow){
                int cash=wallet.Money;
                Pose(333,878,947);float sheetX=W-336,sheetY=Mathf.Clamp(H-640,58,98);yield return Press(sheetX+108,sheetY+77);
                Check(issueList&&matchingTitles.Count==24,"83 blocked filter "+matchingTitles.Count);
                yield return Press(sheetX+132,sheetY+200);Check(rowIndex==1,"83 pointer selection "+rowIndex);
                yield return photo("Thirteen83");
                int visited=0;
                for(int page=0;page<5;page++){
                    for(int j=0;j<5&&page*5+j<24;j++){
                        yield return Press(sheetX+132,sheetY+162+34*j);
                        if(rowIndex==page*5+j)visited++;
                    }
                    if(page<4)yield return Press(sheetX+274,sheetY+354);
                }
                Check(visited==24,"83 pointer titles "+visited);
                int chosenTitle=RowId(rowIndex);PaintAddress();FinishPlan(false);
                Check(reviewingRow&&RowId(rowIndex)==chosenTitle,"83 return from paint");
                SkipLot();ReturnLot(0);Check(reviewSites.Count==24,"83 restore skip");PickTool(0);
                Check(wallet.Money==cash,"83 cancel");
            }else Check(false,"83 no review");
            Road();Lots(48,55,8,32);Commit();
            if(reviewingRow){
                streetStudy=true;ReviewQuote();Pose(126,831,949);yield return photo("Thirteen84Narrow");
                Check(reviewDoors==reviewSites.Count,"84 narrow row "+reviewDoors);
                PickTool(0);
            }else Check(false,"84 narrow row");
            Road();Lots(48,55,10,32);Commit();
            if(reviewingRow){
                seamUnlocked=true;rowIndex=0;bool joined=ShareTerrace();
                int home=reviewSites[0].address;
                for(int i=0;i<reviewTiles.Count;i++){var t=reviewTiles[i];var finish=t.style;finish.roof=RoofStyle.Hip;t.style=finish;reviewTiles[i]=t;}
                streetStudy=true;ReviewQuote();Pose(122,824,949);yield return photo("Thirteen84Study");ApplyRow();Reload();
                foreach(var site in reviewSites){tiles[site.address].level=1;tiles[site.address].build=0;}
                tiles[home].people=12;sim.Refresh();Reload();
                Check(joined&&tiles[home].style.roof==RoofStyle.Hip&&tiles[home].blockForm==4,"84 hip shared");
                Pose(105,817,947);yield return photo("Thirteen84");
                int Doors(){
                    int mask=0;
                    for(int i=0;i<tiles[home].people;i++)if(sim.TryResident(home,i,out var person))mask|=SecondDoor(person)?2:1;
                    return mask;
                }
                int doors=Doors();Reload();Check(doors==3&&Doors()==doors,"85 two households "+doors+" "+Doors());
                ShowProperty(home);Pose(110,812,946);yield return photo("Thirteen85Doors");
            }
            Road();int house=Index(51,59),clinic=Index(45,59);
            tiles[house]=new Tile{kind=Kind.Homes,level=4,people=8};
            tiles[clinic]=new Tile{kind=Kind.Clinic,level=1,design=1};
            tiles[Index(46,59)]=new Tile{kind=Kind.Power,level=1};
            tiles[Index(47,59)]=new Tile{kind=Kind.Water,level=1};
            for(int j=49;j<=58;j++)tiles[Index(j,58)].design=Catalog.Pedestrian;
            sim.Refresh();var snap=SnapshotNow();
            var people=new CitizenRecord[8];
            for(int i=0;i<8;i++)people[i]=new CitizenRecord{Id=i+1,Home=house,Work=i<6?clinic:-1,
                BirthDay=-(i<6?30:70)*360,Health=89,Leisure=80,Career=new Career{Field=Kind.Clinic,Practice=200}};
            snap.state.Citizens=people;
            snap.state.HospitalCases=new[]{new Handover{Slot=6,Id=7,Address=clinic+1,Visit=new Visit{Call=-8,Travel=6,
                Priority=Acuity.Critical,Service=Department.Trauma,Dispatch=Visit.Pending,Arrival=Visit.Pending,
                Start=Visit.Pending,Finish=Visit.Pending,Leave=Visit.Pending}}};
            WriteSave(path,snap);Begin(false,ReadSave(path));Close();SetSpeed(0);sim.TryCitizen(7,out var patient);
            Check(patient.Visit.Unit>0,"85 ambulance "+patient.Visit.Unit+" dispatch "+patient.Visit.Dispatch);
            RecordResponses();InspectLot(clinic);OpenCare(1,7);Pose(210,783,942);yield return photo("Thirteen85");
            tiles[Index(48,58)]=default;sim.Refresh();sim.TryCitizen(7,out patient);
            Check(patient.Visit.Unit==0&&patient.Visit.Dispatch==Visit.Pending,"85 closed "+patient.Visit.Unit);
            Reload();
            Check(wallet.responses?.Length>0&&wallet.responses[0].metres>0&&wallet.responses[0].stop==Index(48,58),"85 saved walk "+(wallet.responses is {Length:>0}?wallet.responses[0].metres:0));
            InspectLot(clinic);OpenCare();Pose(210,783,942);yield return photo("Thirteen85Closed");
            for(int mode=0;mode<4;mode++){
                Begin(false,ReadSave(schoolSave));Close();SetSpeed(0);
                Lots(55,60,18,29);Commit();if(!reviewingRow){Check(false,"86 no review "+problem);continue;}
                int expected=likelyStarts;ApplyRow();Reload();
                if(wallet.rows==null||wallet.rows.Length==0){Check(false,"86 no titles");continue;}
                Check(wallet.rows[0].starts==expected,"86 purchase forecast "+expected);
                for(int day=1;day<=120;day++){
                    if(day==31&&mode>0){
                        tiles[Index(46,59)]=new Tile{kind=Kind.Power,level=1};
                        tiles[Index(47,59)]=new Tile{kind=Kind.Water,level=1};
                        if(mode>=2)for(int j=48;j<=56;j++)tiles[Index(j,57)]=new Tile{kind=Kind.Shops,level=1,design=1};
                        sim.Refresh();
                        if(mode==3){
                            int id=wallet.rows[0].lots[^1];
                            Revise(id);revisionRules.minFloors=1;ConfirmRevision();
                            Check(tiles[id].rules.minFloors==1,"86 reduced listing");Close();
                        }
                    }
                    sim.Step();if(day==45)Reload();if(day%15==0)yield return null;
                    if(day==30||day==90||day==120){
                        var reading=wallet.rows[0].now;
                        Debug.Log($"Thirteen trial {mode} day {day} sold {reading.sold} occupied {reading.occupied} cash {wallet.Money} receipts {reading.receipts} school jobs {tiles[address].jobs} residents {reading.residents} roads {Maintenance()} school bays {SchoolBays()}");
                    }
                }
                var r=wallet.rows[0];
                Check(r.changes?.Length>=r.lots.Length&&r.month.sold==0&&(mode==0?r.now.sold==0:mode==1||r.now.occupied>0)&&r.now.receipts<=r.cost/4,
                    $"86 trial {mode} sold {r.now.sold} occupied {r.now.occupied} history {r.changes?.Length}");
                blockTitle=r.lots.Length-1;changePage=mode>0?1:0;OpenProjects();Pose(248,861,953);yield return photo("Thirteen86-"+mode);
            }
            Road();Lots(48,54,25,34);Commit();int beforePurchase=wallet.Money;
            ApplyRow();UndoEdit();
            Check(wallet.Money==beforePurchase&&wallet.rows.Length==0&&wallet.landProceeds==0,"86 undo order");
            Lots(48,54,25,34);Commit();ApplyRow();
            int retired=wallet.rows[0].lots[0];
            Revise(retired);revisionUse=Kind.Shops;ConfirmRevision();Close();sim.Step();Reload();
            Check(tiles[retired].kind==Kind.Shops&&wallet.rows[0].fees[0]==-1&&wallet.landProceeds==0,"86 retired title");
            Debug.Log("Thirteen finished");
        }
    }
}
