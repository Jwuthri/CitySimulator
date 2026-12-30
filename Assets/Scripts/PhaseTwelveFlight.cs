using System.Collections;
using UnityEngine;
using static Haven.Grid;
namespace Haven {
    public sealed partial class Mayor {
        IEnumerator PhaseTwelveFlight(System.Func<string,IEnumerator> photo){
            void Check(bool ok,string label)=>Debug.Log("Twelve "+(ok?"PASS ":"FAIL ")+label);
            void Pose(float range,float x=828,float z=944){
                goal=focus=new Vector3(x,0,z);tilt=goalTilt=55;angle=goalAngle=-16;distance=goalDistance=range;
                PlaceCamera();view.Rebuild(true);noticeEnd=0;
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
            string path=Application.temporaryCachePath+"/phase12-test.tide";
            void Reload(){WriteSave(path,SnapshotNow());Begin(false,ReadSave(path));Close();SetSpeed(0);}
            if(Screen.width<=1280)largerText=true;
            void Lots(int start,int end,int width=21,int depth=29,int kind=2,bool follow=true){
                PickTool(kind);freeShape=false;design[kind]=2;paintLots=false;rowLots=true;followRoad=follow;holdNextRow=true;
                lotSettings[kind]=LotRules.Preset(2);lotSettings[kind].parking=0;
                FixMetres(new Vector2Int(width,depth));anchor=Index(start,59);hover=Index(end,59);Preview();
            }
            Begin(false);Close();SetSpeed(0);SetSun(10.5f);sim.Borrow();
            PickTool(1);design[1]=0;int origin=Index(48,56);
            foreach(var end in new[]{Index(59,59),Index(54,62),Index(51,63)})
            for(int j=0;j<2;j++){
                anchor=j==0?origin:end;hover=j==0?end:origin;Preview();
                var mid=Curves.Position(anchor,anchor,hover,.5f);
                Check(problem==null&&diagonal&&(mid-(Pos(48,56)+Pos(end%N,end/N))*.5f).magnitude<.01f,"71 bearing "+end+" "+problem);
            }
            anchor=origin;hover=Index(59,61);Preview();int due=price,balance=wallet.Money;
            Commit();Check(Curves.Curved(tiles[origin])&&balance-wallet.Money==due,"71 charge "+due);
            UndoEdit();Check(tiles[origin].kind==Kind.Empty&&wallet.Money==balance,"71 undo");
            anchor=origin;hover=Index(59,61);Commit();Reload();
            Check(Curves.Curved(tiles[origin])&&tiles[origin].curveC==origin,"71 reload");
            PickTool(1);resurface=true;design[1]=Catalog.Avenue;anchor=hover=origin;Preview();Commit();
            Check(tiles[origin].design==Catalog.Avenue&&Curves.Curved(tiles[origin]),"71 upgrade "+problem);
            UndoEdit();resurface=false;design[1]=0;
            anchor=Index(59,61);hover=Index(48,61);Preview();
            Check(problem!=null,"71 tight turn blocked "+problem);
            anchor=Index(59,61);hover=Index(59,65);Preview();Commit();
            Check(tiles[Index(59,64)].kind==Kind.Road,"71 wider join");
            PickTool(0);Pose(285,855,930);yield return photo("Twelve71");
            Begin(false);Close();SetSpeed(0);SetSun(10.5f);sim.Borrow();
            PickTool(1);anchor=Index(43,56);hover=Index(61,61);Commit();PickTool(0);
            Lots(46,56,16,26);anchor=Index(46,58);hover=Index(56,61);Preview();Commit();
            if(reviewingRow&&!gridReview){
                int mark=reviewSites[0].address;ApplyRow();Reload();
                Check(tiles[mark].parcel.Active,"71 attached title reload");
                Pose(278,832,942);angle=goalAngle=18;PlaceCamera();yield return photo("Twelve71Front");
            }else Check(false,"71 no diagonal row "+problem);
            Road();Lots(48,53,21,29);Commit();
            if(reviewingRow&&heldGaps.Count>0){
                int n=reviewSites.Count;seamUnlocked=true;FitGap(0);
                Check(reviewSites.Count==n+1,"72 fit");undoStreet?.Invoke();
                Check(reviewSites.Count==n,"72 undo");
                Check(SpreadGap(0)&&heldGaps.Count==0,"72 redistribute");
                Pose(186,846,948);yield return photo("Twelve72Spread");
            }
            Road();
            var neighbor=CurveParcel.Rectangle(new Vector2Int(856,936),Vector2Int.right,Vector2Int.up,40,40,Index(54,58));
            neighbor.streetLot=false;neighbor.ring[3].x-=1300;
            Check(neighbor.SurveyShape()==null&&Curves.AttachShape(tiles,neighbor),"72 survey occupied corner");
            neighbor.Assign(Index(55,59));
            tiles[neighbor.address]=neighbor.Plan(new Tile{kind=Kind.Homes,level=1,people=3,design=1,rules=LotRules.Preset(1)});
            ParcelBook.For(tiles).Add(tiles,neighbor);sim.Refresh();view.Changed(true);
            PickTool(2);rowLots=followRoad=true;design[2]=2;preferredSize[2]=default;
            anchor=Index(48,59);hover=Index(53,59);Preview();
            for(int x=49;x<=52&&!frontParcels.Exists(p=>!p.RectangleShape);x++){anchor=Index(x,59);Preview();}
            var wedge=frontParcels.Find(p=>!p.RectangleShape);
            Check(wedge!=null&&!wedge.Overlaps(neighbor),"72 occupied taper");
            if(wedge!=null){
                holdNextRow=true;Commit();Pose(200,862,951);yield return photo("Twelve72Wedge");
                if(reviewingRow)ApplyRow();Reload();
                Check(tiles[wedge.address].parcel.Active&&tiles[neighbor.address].people==3,"72 occupied reload");
            }
            Begin(false);Close();SetSpeed(0);SetSun(10.5f);sim.Borrow();
            PickTool(CurveTool);design[1]=0;
            foreach(int id in new[]{Index(43,58),Index(51,62),Index(60,58)}){hover=id;ClickCurve();}
            bool fit=false;
            for(int w=24;w>=15&&!fit;w--){
                Lots(46,55,w,28);anchor=Index(46,61);hover=Index(55,61);Preview();Commit();
                if(reviewingRow&&heldBends.Count>0){
                    int n=reviewSites.Count;seamUnlocked=true;FitBend(0);fit=reviewSites.Count>n;
                }
                if(!fit)PickTool(0);
            }
            Check(fit,"72 bend "+rowError);Pose(230,865,981);yield return photo("Twelve72");
            Road();Lots(44,59,10,36);frontPress=new Vector3(704,0,944);frontCursor=new Vector3(944,0,944);Preview();Commit();
            Check(reviewingRow&&reviewSites.Count==24,"73 review "+reviewSites.Count);
            if(reviewingRow){
                Pose(321,876,945);yield return photo("Twelve73");
                balance=wallet.Money;var screen=Project(reviewSites[3].fit.Center);yield return Press(screen.x,screen.y);
                Check(rowIndex==3&&balance==wallet.Money,"73 select "+rowIndex);
                SkipLot();ReturnLot(0);Check(reviewSites.Count==24,"73 restore");
            }
            Road();Lots(48,54,25,34);Commit();
            if(reviewingRow){
                rowIndex=1;int previous=0;
                for(byte form=1;form<=3;form++){
                    bool accepted=ChooseForm(form);var t=reviewTiles[rowIndex];
                    int area=t.wings.Area(t);var legacyTile=t;legacyTile.shellPlate=0;
                    Check(accepted&&reviewSites[rowIndex].Envelope(t).ell==(form==2)&&area>0&&t.shellPlate>0,"74 "+Forms[form]+" area "+area+" prior "+t.wings.Area(legacyTile)+" demand "+CitySim.OpeningSize(t));
                    previous=area;
                }
                streetStudy=true;ReviewQuote();Pose(178,850,945);yield return photo("Twelve74");
                int title=reviewSites[rowIndex].address;ApplyRow();Reload();
                Check(tiles[title].wings.Area(tiles[title])==previous,"74 saved area");
            }
            Road();Lots(48,55,10,32);Commit();
            if(reviewingRow){
                seamUnlocked=true;rowIndex=0;bool joined=ShareTerrace();
                int home=reviewSites[0].address;
                for(int i=0;i<reviewTiles.Count;i++){var t=reviewTiles[i];var finish=t.style;finish.roof=RoofStyle.Hip;t.style=finish;reviewTiles[i]=t;}
                ReviewQuote();ApplyRow();Reload();
                foreach(var site in reviewSites){tiles[site.address].level=1;tiles[site.address].build=0;}
                tiles[home].people=12;sim.Refresh();Reload();
                Check(joined&&tiles[home].style.roof==RoofStyle.Hip&&tiles[home].blockForm==4,"75 hip shared");
                Pose(105,817,947);yield return photo("Twelve75");
                int Doors(){
                    int mask=0;
                    for(int i=0;i<tiles[home].people;i++)if(sim.TryResident(home,i,out var person))mask|=SecondDoor(person)?2:1;
                    return mask;
                }
                int doors=Doors();Reload();Check(doors==3&&Doors()==doors,"77 two households "+doors+" "+Doors());
                ShowProperty(home);Pose(110,812,946);yield return photo("Twelve77Doors");
            }
            Road();
            void School(int width,bool taper){
                PickTool(8);design[8]=1;freeShape=true;
                var p=CurveParcel.Rectangle(new Vector2Int(792,936),Vector2Int.right,Vector2Int.up,width,54,Index(51,58));
                p.streetLot=false;p.painted=true;if(taper)p.ring[3].x+=700;
                string error=p.SurveyShape();
                Check(error==null&&p.PrepareBrush()&&Curves.AttachShape(tiles,p),"76 school "+error);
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
                Catalog.JobCapacity(priorSchool)==Catalog.JobCapacity(afterSchool),"76 unchanged bays and school limits");
            Check(added>0,"76 retained "+added+" skipped "+rejected);
            RecallDesign();Check(draftWings.Same(old),"76 undo");RecallDesign(true);
            Pose(143,838,961);yield return photo("Twelve76");
            int address=selected;var planted=draftWings.site;FinishPlan(true);
            if(Placing)FinishPlan(false);Reload();
            Check(tiles[address].kind==Kind.School&&tiles[address].wings.site.species.Equals(planted.species),"76 reload");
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
            Check(patient.Visit.Unit>0,"77 ambulance "+patient.Visit.Unit+" dispatch "+patient.Visit.Dispatch);
            InspectLot(clinic);OpenCare(1,7);Pose(210,783,942);yield return photo("Twelve77");
            tiles[Index(48,58)]=default;sim.Refresh();sim.TryCitizen(7,out patient);
            Check(patient.Visit.Unit==0&&patient.Visit.Dispatch==Visit.Pending,"77 closed "+patient.Visit.Unit);
            for(int mode=0;mode<2;mode++){
                Road();Lots(48,54,25,34);Commit();if(!reviewingRow){Check(false,"78 no review");continue;}
                int expected=likelyStarts;ApplyRow();Reload();
                Check(wallet.rows[0].starts==expected&&wallet.rows[0].expected.Length==4,"78 forecast "+expected);
                for(int day=1;day<=120;day++){
                    if(day==31&&mode==1){
                        tiles[Index(46,59)]=new Tile{kind=Kind.Power,level=1};
                        tiles[Index(47,59)]=new Tile{kind=Kind.Water,level=1};
                        for(int j=48;j<=56;j++)tiles[Index(j,57)]=new Tile{kind=Kind.Shops,level=1,design=1};
                        sim.Refresh();
                        int id=wallet.rows[0].lots[3];
                        Revise(id);revisionRules.minFloors=1;ConfirmRevision();
                        Check(tiles[id].rules.minFloors==1,"78 reduced waiting project");Close();
                    }
                    sim.Step();if(day==45)Reload();if(day%15==0)yield return null;
                }
                var r=wallet.rows[0];
                Check(r.month.sold==0&&(mode==0?r.now.sold==0:r.now.occupied>0&&r.saleDays[0]>30)&&r.now.receipts<=r.cost/4,
                    "78 trial "+mode+" day 30/90/120 sold "+r.month.sold+"/"+r.quarter.sold+"/"+r.now.sold+" occupied "+r.now.occupied+" receipts "+r.now.receipts);
                OpenProjects();Pose(207,838,951);yield return photo(mode==0?"Twelve78Wait":"Twelve78");
            }
            Road();Lots(48,54,25,34);Commit();int beforePurchase=wallet.Money;
            ApplyRow();UndoEdit();
            Check(wallet.Money==beforePurchase&&wallet.rows.Length==0&&wallet.landProceeds==0,"78 undo order");
            Debug.Log("Twelve finished");
        }
    }
}
