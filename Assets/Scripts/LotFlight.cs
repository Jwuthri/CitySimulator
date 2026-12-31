using System.Collections;
using System.IO;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Player regression. Run with -havenLots, never touches player saves.
        IEnumerator LotFlight(){
            Begin(false);Close();rate=0;
            sim.Borrow(); // Finance the hospital and the later renovation tests.
            string dir=Path.GetDirectoryName(Application.dataPath)+"/../";
            IEnumerator Photo(string name){
                view.Rebuild(true);
                for(int j=0;j<6;j++)yield return null;
                AuditStart(name);
                yield return new WaitForEndOfFrame();
                auditPage=null;
                var tex=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                tex.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);tex.Apply();
                File.WriteAllBytes(dir+name+".png",tex.EncodeToPNG());Destroy(tex);
            }
            void Test(bool ok,string label){if(!ok)Debug.LogError("Lot test failed - "+label);}
            void Place(int kind,int x,int z,int endX,int endZ){
                PickTool(kind);anchor=Index(x,z);hover=Index(endX,endZ);
                Preview();Test(problem==null,"place "+kind+" "+problem);Commit();anchor=-1;
            }
            Place(1,43,58,61,58);
            Place(6,46,59,46,59);Place(7,47,59,47,59);
            angle=-27;tilt=51;distance=246;focus=Pos(52,59);PlaceCamera();
            PickTool(1);
            yield return Press(325,211);
            yield return Press(RoadTypeRect(System.Array.IndexOf(RoadOptions,4)));
            Test(resurface&&design[1]==4,"select arterial in street palette");
            int streetTile=Index(51,58),balance=wallet.Money,priorEdits=history.Count;
            anchor=streetTile;hover=streetTile+3;Commit();anchor=-1;
            Test(tiles[streetTile].design==4 && wallet.Money==balance-380,"replace with arterial");
            yield return Photo("RoadPalette");
            // Never undo the water supply if the upgrade did not happen.
            if(history.Count>priorEdits)UndoEdit();
            Test(tiles[streetTile].design==0 && wallet.Money==balance,"undo arterial");
            design[1]=0;
            PickTool(2);yield return Press(DockX+488,DockY-33);yield return Press(ShelfX+425,ShelfY+75);
            Test(design[2]==6,"high-rise selection");
            yield return Photo("HomePalette");
            yield return Press(ShelfX+240,ShelfY+168);
            yield return Press(ShelfX+381,ShelfY+22);
            int sketch=Index(50,59);
            anchor=sketch;hover=Index(51,60);Commit();
            Test(Placing && paintSite && wallet.Money==balance && tiles[sketch].kind==Kind.Empty,"unbilled placement");
            if(Placing){
                var initialPlan=draftWings;
                siteTool=SiteUse.Building;
                StartStroke(Vector2Int.zero,false);Stroke(new Vector2Int(2,0));EndGrip(false);
                var marked=draftWings;
                RecallDesign();Test(!initialPlan.Same(marked) && initialPlan.Same(draftWings),"undo site brush");
                RecallDesign(true);FinishPlan(true);
                Test(tiles[sketch].wings.Same(marked) && wallet.Money==balance-Catalog.Price(tiles[sketch]),"place drawn plan once");
                UndoEdit();Test(tiles[sketch].kind==Kind.Empty && wallet.Money==balance,"restore painted placement");
                Debug.Log("QA placement brush finished");
            }
            lotSettings[2]=default;preferredSize[2]=default;
            design[2]=0;
            PickTool(9);
            hover=Index(50,59);Preview();
            Test(brush.Count==4 && price==10500,"hospital default");
            int edge=Index(51,60);
            tiles[edge].land=Land.Sea;Preview();
            Test(problem==null && brush.Count==4 && brush.Contains(hover) && !brush.Contains(edge),"fit dry 2 by 2");
            anchor=hover;hover=edge;Preview();
            Test(problem=="Move the lot away from water" && brush.Count==0 && preview[edge].a>preview[anchor].a,"drag across bank");
            tiles[edge].land=Land.Ridge;Preview();
            Test(problem=="Move the lot off the slope" && brush.Count==0,"drag across slope");
            tiles[edge].land=Land.Plain;hover=anchor;anchor=-1;Preview();
            yield return Press(ShelfX+324,ShelfY+131);
            Test(Placement().Width==3 && Placement().Depth==2,"width stepper");
            yield return Press(ShelfX+164,ShelfY+131);
            Test(Placement().Width==2 && Placement().Depth==2,"reset footprint");
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-paletteOnly")>=0){
                yield return Photo("ClinicPalette");
                Debug.Log("QA palette finished");Application.Quit();yield break;
            }
            anchor=Index(56,61);hover=Index(50,59);Preview();
            Test(problem!=null && brush.Count==0,"oversized drag");
            anchor=Index(52,60);hover=Index(50,59);Preview();
            int cash=wallet.Money,bill=price;
            Test(brush.Count==6 && bill==14700,"reverse drag");
            yield return Photo("LotSizing");
            Commit();anchor=-1;
            int id=Index(51,59);
            Test(tiles[id].Area==6 && tiles[id].connected && wallet.Money==cash-bill,"one charge");
            PickTool(2);anchor=Index(49,59);hover=Index(50,60);Commit();
            Test(problem!=null && tiles[Index(49,59)].kind==Kind.Empty && wallet.Money==cash-bill,"no partial overlap");
            anchor=-1;noticeEnd=0;
            PickTool(1);anchor=hover=Index(52,60);Commit();
            Test(tiles[hover].kind==Kind.Clinic && problem!=null,"footprint road block");
            design[2]=2;
            Place(2,54,59,55,60);
            int house=Index(54,59);
            PickTool(0);noticeEnd=0;IndexProjects();
            Test(building.Count==3 && waiting.Count==1,"single index");
            view.Rebuild(true);
            var sign=Footprint.At(house,tiles[house]).Center+new Vector3(0,2.35f,-12);
            var towardStreet=new Ray(sign+Vector3.forward*5+Vector3.up,Vector3.back+Vector3.down*.2f);
            StreetActor actor=default;
            Test(view.PickSurface(towardStreet,-1,ref actor,6)==house,"hit sale board above the fence");
            PickStreet(cam.WorldToScreenPoint(sign));ReleaseStreet();
            Test(panel==Panel.Projects && watchLot==house && showWaiting,"for-sale sign");
            Close();
            for(int i=0;i<90;i++)sim.Step();
            view.Changed();view.Rebuild(true);
            Test(tiles[house].people>0 && tiles[house].health,"residents and coverage");
            angle=-24;tilt=40;distance=154;focus=Pos(52,60)+Vector3.up*6;PlaceCamera();
            var ray=new Ray(Pos(52,60)+Vector3.up*80,Vector3.down);
            StreetActor hit=default;
            Test(view.PickSurface(ray,-1,ref hit,100)==id,"roof pick");
            InspectLot(Index(52,60));
            Test(selected==id,"select any tile");
            localTime=9.6f;
            yield return Photo("LotInspector");
            yield return Press(W-203,590);
            Test(panel==Panel.Care,"open patient schedule");
            yield return Photo("PatientCare");
            yield return Press(W-205,177);
            Test(careTab==1,"patient list");
            yield return Photo("HospitalPatients");
            if(visits.Count>0){
                yield return Press(W-194,276);
                Test(chartId==visits[0].Id,"patient timeline");
                yield return Photo("HospitalTimeline");
            }
            yield return Press(W-93,177);
            Test(careTab==2,"clinical shifts");
            yield return Photo("HospitalShifts");
            yield return Press(W-193,598);
            Test(panel==Panel.Operations,"hospital report");
            yield return Press(W-123,637);
            Test(panel==Panel.Care,"report return");
            yield return Press(W-134,657);
            Test(panel==Panel.Occupants && rosterJobs && occupants.Count==tiles[id].jobs,"clinic staff");
            yield return Photo("Workforce");
            yield return Press(W-232,321);
            Test(employeeId==occupants[0].Id,"employee record");
            yield return Photo("EmployeeRecord");
            yield return Press(W-200,248);
            Test(workTab==1,"attendance history");
            yield return Photo("Attendance");
            yield return Press(W-91,248);
            Test(workTab==2,"individual contribution");
            yield return Photo("EmployeeImpact");
            // Keep the later site and parking fixtures independent of staffing edits.
            Save();
            yield return Press(W-103,623);
            Test(workTab==3,"employee management");
            int managed=employeeId;
            yield return Press(W-92,283);
            yield return Press(W-237,357);
            yield return Press(W-204,403);
            yield return Photo("Contract");
            yield return Press(W-106,625);
            Test(sim.TryCitizen(managed,out var staffMember) && staffMember.Career.PayChange==5 && staffMember.ShiftStart==0,"apply terms");
            yield return Press(W-103,623);
            yield return Press(W-221,625);
            Test(confirmDismiss,"dismissal confirmation");
            yield return Press(W-111,625);
            Test(hiring && sim.Report(id).ManualHiring && sim.Report(id).Dismissals==1,"hold vacancy");
            yield return Photo("Hiring");
            yield return Press(W-183,352);
            Test(choosing,"candidate list");
            if(applicants.Count==0)yield return Press(W-112,181);
            yield return Photo("Candidates");
            if(applicants.Count>0){
                yield return Press(W-185,277);
                Test(candidateId>0,"review candidate");
                yield return Photo("Offer");
                yield return Press(W-115,625);
                Test(employeeId>0 && sim.Report(id).Recruits==1,"fill vacancy");
                yield return Press(W-294,623);
                yield return Press(W-215,181);
            }else yield return Press(W-203,623);
            yield return Press(W-271,270);
            Test(!sim.Report(id).ManualHiring,"resume automatic hiring");
            yield return Press(W-111,183);
            Test(showEfficiency && employeeId==0,"efficiency view");
            yield return Photo("Efficiency");
            yield return Press(W-272,618);
            Test(panel==Panel.Inspect,"return to clinic");
            LoadCity(false);rate=0;localTime=9.6f;noticeEnd=0;
            yield return null;yield return null;
            InspectLot(id);yield return null;
            yield return Press(W-302,636);
            Test(Editing&&!Designing,"lot options button");if(!Editing)BeginRenovation();
            anchor=Index(50,60);hover=Index(52,61);draft=Expansion();
            anchor=Index(51,60);hover=Index(53,59);
            Test(Expansion().Area==12,"successive expansion drags");
            anchor=hover=-1;
            yield return Press(W-95,438);
            yield return Press(W-219,484);
            Test(improve && draftLayout==2,"layout and upgrade controls");
            yield return Photo("LotPlan");
            cash=wallet.Money;Proposal(draft,out bill,out _);
            yield return Press(W-161,641);
            Test(panel==Panel.Inspect && tiles[id].quality==1 && tiles[id].layout==2 && tiles[id].Area==9 && wallet.Money==cash-bill,"apply");
            noticeEnd=0;yield return Photo("LotComplete");
            CheckLotWalk(id);
            Save();var saved=ReadSave(FileName());
            Test(saved.tiles[id].layout==2 && saved.tiles[id].quality==1 && Footprint.Owner(saved.tiles,Index(52,61))==id,"save and load");
            InspectLot(Index(55,60));BeginRenovation();
            int level=tiles[house].level,capacity=Catalog.Capacity(tiles[house]);
            sim.TryResident(house,0,out var resident);
            draft=draft.Include(Index(53,59));noticeEnd=0;
            yield return Press(W-140,484);
            yield return Press(W-195,438);
            yield return Press(W-67,324);
            Test(grow && draftLayout==1 && draftTurns==1,"grow, layout and rotate");
            focus=Pos(54,60)+Vector3.up*6;PlaceCamera();
            yield return Photo("LotGrowth");
            ApplyRenovation();
            Test(sim.TryResident(house,0,out var after) && resident.Id==after.Id && tiles[house].level==level+1 &&
                 Catalog.Capacity(tiles[house])>capacity && Footprint.Owner(tiles,Index(53,59))==house,"growth retained household");
            UndoEdit();
            Test(tiles[house].level==level && tiles[Index(53,59)].kind==Kind.Empty,"undo growth");
            PickTool(10);anchor=Index(50,61);hover=Index(52,61);Preview();
            Test(brush.Count==9,"dedupe demolition");Commit();anchor=-1;
            Test(tiles[id].kind==Kind.Empty && tiles[Index(50,59)].kind==Kind.Empty,"whole demolition");
            UndoEdit();Test(tiles[id].Area==9 && Footprint.ValidMap(tiles),"undo demolition");
            PickTool(9);
            anchor=Index(61,59);hover=Index(56,64);Preview();
            Test(price>wallet.Money && problem=="Insufficient funds" && brush.Count==0,"unaffordable site");
            LoadCity(false);
            Test(tiles[id].Area==9 && tiles[id].quality==1 && tiles[id].layout==2 &&
                 sim.TryResident(house,0,out after) && after.Id==resident.Id,"full reload");
            InspectLot(id);noticeEnd=0;
            yield return Press(W-198,636);
            Test(Designing && !paintSite && draftWings.Count==3 && view.ShowingDraft,"open courtyard in designer");
            if(!Designing){Debug.LogError("Lot test failed - unable to enter designer");Application.Quit();yield break;}
            void Settle(){
                focus=goal;angle=goalAngle;tilt=goalTilt;distance=goalDistance;
                PlaceCamera();
            }
            void Grab(int index,Grip part,Grip expect){
                var pixel=cam.WorldToScreenPoint(RoofPoint(index,part));
                Test(GrabBuilding(cam.ScreenPointToRay(pixel),UIPosition(pixel)) && dragPart==expect &&
                    activeWing==index,"grab "+expect);
            }
            cash=wallet.Money;Settle();
            yield return Photo("Wings");
            var original=draftWings;
            Grab(1,Grip.Body,Grip.Body);
            var move=DesignRotation*new Vector3(2*(DesignSize.x-2)/16,0,0);
            var point=cam.WorldToScreenPoint(RoofPoint(1,Grip.Body)+move);
            DragTo(LocalPoint(cam.ScreenPointToRay(point),dragPlane));
            Test(draftWings[1].x==3 && view.ShowingDesign(draftWings) && !tiles[id].wings.Custom &&
                cash==wallet.Money,"live map drag");
            EndGrip(false);
            Grab(1,Grip.Right,Grip.Right);
            DragTo(dragOrigin+new Vector2(2,0));EndGrip(false);
            Test(draftWings[1].w==6 && draftWings.Valid(),"roof edge resize");
            yield return Press(W-58,513);
            Test(draftWings[1].floors==5,"floor button");
            yield return Press(slider.x+slider.width*7/23,slider.center.y);EndGrip(false);
            Test(draftWings[1].floors==8,"floor slider");
            Settle();yield return Photo("WingHeight");
            RecallDesign();Test(draftWings[1].floors==5,"local undo");
            RecallDesign(true);Test(draftWings[1].floors==8,"local redo");
            yield return Press(W-100,417);
            Test(draftWings.Count==4 && activeWing==3 && draftWings.Valid(),"add wing");
            yield return Press(W-90,475);
            Test(draftWings.Count==3 && draftWings[1].w==6,"remove wing");
            yield return Press(W-336,419);
            Test(activeWing==0,"select tab");
            var back=draftWings[0];
            yield return Press(diagram.center.x,diagram.y+diagram.height*.25f);
            Test(dragPart==Grip.Diagram,"drag in diagram");
            DragTo(dragOrigin+new Vector2(-1,0));EndGrip(false);
            Test(draftWings[0].x==back.x-1 && draftWings.Valid(),"diagram position");
            var edited=draftWings;
            BeginGrip(Grip.Body,0,Vector2.zero);DragTo(Vector2.right);EndGrip(true);
            Test(draftWings.Same(edited),"cancel drag");
            Proposal(draft,out bill,out var why);
            Test(why==null && bill>0,"estimate");
            yield return Press(W-136,747);
            Test(!Editing && !view.ShowingDraft && tiles[id].wings.Same(edited) && wallet.Money==cash-bill,"apply design once");
            noticeEnd=0;yield return Photo("WingBuilt");
            Test(view.heights[id]>8*3.22f,"built height");
            Save();LoadCity(false);
            Test(tiles[id].wings.Same(edited),"saved design");
            InspectLot(id);BeginRenovation();StartDesigner();StepWing(0,2);InspectLot(id);
            Test(!view.ShowingDraft && tiles[id].wings.Same(edited),"discard design");
            InspectLot(house);BeginRenovation();StartDesigner();
            int oldCapacity=Catalog.Capacity(tiles[house]);
            StepWing(0,5);ApplyRenovation();
            Test(tiles[house].wings.Custom && Catalog.Capacity(tiles[house])>oldCapacity &&
                sim.TryResident(house,0,out after) && resident.Id==after.Id,"apartment design capacity");
            UndoEdit();Test(!tiles[house].wings.Custom,"undo design after commit");
            Debug.Log("QA wing designer finished");

            // Reopen a 3 by 3 hospital. The site grid changes its interior
            // only, including when starting from a different wing preset.
            InspectLot(id);BeginRenovation();draftLayout=0;draftWings=default;
            StartDesigner();
            // Keep the clinicians hired by the previous courtyard design.
            StepWing(0,4);
            Settle();noticeEnd=0;
            yield return Press(W-134,130);
            Test(paintSite && rectanglePaint,"paint mode button");
            if(!paintSite){Debug.LogError("Lot test failed - paint controls unavailable");Application.Quit();yield break;}
            var initial=draftWings;
            var initialBox=Footprint.At(id,tiles[id]);
            cash=wallet.Money;
            int units=initial.Units;
            Vector2 CellUI(int x,int z)=>new Vector2(paintDiagram.x+(x+.5f)*paintDiagram.width/16,
                paintDiagram.yMax-(z+.5f)*paintDiagram.height/16);
            Vector2Int OnMap(int x,int z){
                var pos=draft.Center+DesignRotation*new Vector3((x-7.5f)*(DesignSize.x-2)/16,.08f,(z-7.5f)*(DesignSize.y-2)/16);
                return MapCell(cam.WorldToScreenPoint(pos));
            }
            void Paint(int x,int z,int toX,int toZ,bool cancel=false){
                StartStroke(OnMap(x,z),false);Stroke(OnMap(toX,toZ));EndGrip(cancel);
            }
            yield return Press(W-275,510);
            yield return Press(W-100,557);
            Test(siteTool==SiteUse.Grass && draftWings.site.Active,"fill in grass");
            yield return Press(W-278,467);
            yield return Press(W-56,604);
            yield return Press(W-56,604);
            Vector2 startPaint=CellUI(0,5);
            yield return Press(startPaint.x,startPaint.y);
            Test(dragPart==Grip.PlanPaint,"press site grid");
            Stroke(DiagramCell(CellUI(4,12)));EndGrip(false);
            Test(draftWings.site.floors==3 && draftWings.Units==units+3*8*3 && draftWings.Valid(),"extra floor area and protected wing");
            Paint(13,9,15,13);
            Settle();yield return Photo("PaintExtensions");
            Test(draftWings.Units==units+39*3,"world paint");
            yield return Press(W-108,510);
            Paint(7,0,8,3);
            Test(draftWings.site[7,1]==SiteUse.Paving,"walkway");
            yield return Press(W-108,467);
            yield return Press(W-182,604);
            Test(draftWings.site.parkingAngle==1,"across stalls");
            Paint(0,0,6,2);var oneRow=draftWings;
            Paint(15,2,9,0);
            var painted=draftWings;
            int spaces=ParkingRows.Count(painted.site,48,48);
            Test(spaces>0 && spaces==2*ParkingRows.Count(oneRow.site,48,48) && painted.Valid(),"marked bays");
            yield return Press(W-95,604);
            Test(draftWings.site.parkingAngle==2 && ParkingRows.Count(draftWings.site,48,48)!=spaces,"rotate parking");
            RecallDesign();
            Test(cash==wallet.Money && !tiles[id].wings.site.Active && view.ShowingDesign(painted),"isolated live site preview");
            RecallDesign();Test(draftWings.Same(oneRow),"undo one whole rectangle");
            RecallDesign(true);Test(draftWings.Same(painted),"redo rectangle");
            Paint(0,0,15,15,true);Test(draftWings.Same(painted),"cancel rectangle");
            yield return Press(W-312,556);
            Paint(1,15,14,15);
            Test(!rectanglePaint && draftWings.site[7,15]==SiteUse.Parking,"paint continuous brush");
            RecallDesign();yield return Press(W-200,557);
            Test(rectanglePaint && draftWings.Same(painted),"restore after brush");
            Settle();yield return Photo("PaintSite");
            yield return Press(W-260,130);
            Test(!paintSite,"back to wings");
            BeginGrip(Grip.Body,0,Vector2.zero);
            DragTo(Vector2.left*2);EndGrip(false);
            Test(draftWings.Valid() && draftWings.site[1,7]==SiteUse.Grass,"moving wing clears new space");
            RecallDesign();Test(draftWings.Same(painted),"undo restores paint");
            yield return Press(W-134,130);
            Proposal(draft,out bill,out why);
            Test(why==null && bill>0,"site price");
            yield return Press(W-136,747);
            Test(tiles[id].wings.Same(painted) && wallet.Money==cash-bill &&
                Footprint.At(id,tiles[id]).Area==initialBox.Area && Footprint.ValidMap(tiles),"apply without expanding");
            Close();noticeEnd=0;
            yield return Photo("PaintBuilt");
            Save();LoadCity(false);
            Test(tiles[id].wings.Same(painted) && ParkingRows.Count(tiles[id].wings.site,48,48)==spaces,"paint reload");
            InspectLot(id);
            yield return Press(W-130,132);
            if(tourPlan!=null){
                var hospitalPlan=tourPlan;
                string problemWithPlan=hospitalPlan.Check();
                Test(problemWithPlan==null,"hospital floor plan "+problemWithPlan);
                yield return Photo("HospitalPlan");
                if(hospitalPlan.WingCount>1){
                    yield return Press(W-164,FloorTop+31);
                    Test(tourPlan!=hospitalPlan&&tourPlan.WingIndex==1,"next wing");
                    yield return Photo("HospitalWing");
                }
                EndPreview();
            }else Test(false,"hospital cutaway");
            InspectLot(id);yield return null;
            yield return Press(W-94,645+(traffic.Parking.Lot(id)!=null?29:0));
            Test(Designing&&paintSite,"paint site directly from hospital");
            Test(draftWings.Same(painted) && paintFloors==3,"reopen saved site");
            yield return Press(W-119,130);
            Test(paintSite,"active paint tab stays selected");
            yield return Press(W-201,130);
            Test(!paintSite,"edit wings beside copy plan");
            yield return Press(W-119,130);
            Test(paintSite&&draftWings.Same(painted),"return to saved site without changes");
            siteTool=SiteUse.Grass;Paint(0,0,6,2);
            Test(ParkingRows.Count(draftWings.site,48,48)*2==spaces,"convert parking to grass");
            InspectLot(id);Test(tiles[id].wings.Same(painted),"discard site changes");
            Debug.Log("QA site painter finished, "+spaces+" parking spaces, 39 added building cells at 3 floors");
            // Add a populated residential block to the test district. Every
            // driver below comes from the normal employment and care schedules.
            for(int x=56;x<=61;x++)
                tiles[Index(x,59)]=new Tile{kind=Kind.Homes,level=3,design=2,people=38};
            var homePlan=WingPlan.From(tiles[house]);
            homePlan.site=new SiteGrid{floors=1,parkingAngle=1};
            for(int x=0;x<16;x++)for(int z=0;z<4;z++)homePlan.site[x,z]=SiteUse.Parking;
            tiles[house].wings=homePlan;
            sim.Refresh();view.Changed();view.Rebuild(true);localTime=7.5f;
            yield return null;yield return null;
            var lot=traffic.Parking.Lot(id);
            Test(lot!=null && lot.bays.Count==spaces && lot.usable==spaces,"parking access");
            Debug.Log("QA parking layout "+lot?.usable+" usable, "+lot?.stays.Count+" stays, "+lot?.overflow+" overflow");
            if(lot==null||lot.stays.Count==0){Debug.LogError("Lot test failed - no parking assignments");Application.Quit();yield break;}
            for(int m=0;m<1440;m++){
                int count=0;var seen=new bool[spaces];
                foreach(var v in lot.stays)if(v.Here(m)){
                    Test(!seen[v.bay.number-1],"two residents in one bay");seen[v.bay.number-1]=true;count++;
                }
                Test(count<=lot.usable && count==lot.Taken(m),"parking capacity");
            }
            // Watch a daytime arrival with several earlier vehicles in view.
            var stay=lot.stays[0];
            foreach(var v in lot.stays)if(!v.Away && lot.Taken(v.arrival)>=lot.Taken(stay.arrival) && v.arrival<900)stay=v;
            localTime=(stay.Enter-.01f)/60;
            InspectLot(id);noticeEnd=0;
            yield return Press(W-161,216);
            Test(panel==Panel.Parking,"open occupancy from inspector");
            if(panel!=Panel.Parking)ShowParking(id);
            Settle();yield return Photo("Parking");
            var watching=lot.Next(localTime*60,true);
            yield return Press(W-268,578);rate=0;
            Test(panel==Panel.Street && subject.Id==watching.id && following,"watch real parking arrival");
            stay=watching;
            Test(sim.TryResident(stay.home,stay.member,out var who) && who.Id==stay.id,"parking driver identity");
            bool At(float time,ParkingPhase phase,out StreetActor actor){
                return traffic.AtTime(who,time/60,FastRouteRevision,out actor) && actor.Parking==phase &&
                    actor.Bay==stay.bay.number && actor.Id==stay.id && actor.Model==stay.model;
            }
            Test(At(stay.arrival-.001f,ParkingPhase.Entering,out var car) && car.Kind==StreetKind.Driver &&
                Vector3.Distance(car.Position,stay.bay.position)<.35f && !stay.Here(stay.arrival-.001f),"pull in");
            Test(At(stay.arrival+.001f,ParkingPhase.ToDoor,out var walker) && walker.Person &&
                Vector3.Distance(car.Position,walker.Position)<1.7f && stay.Here(stay.arrival+.001f),"step out");
            Test(At(stay.Inside-.001f,ParkingPhase.ToDoor,out walker) &&
                Vector3.Distance(walker.Position,lot.entrance)<.45f,"walk to entrance");
            Test(At(stay.Leave+.001f,ParkingPhase.ToCar,out walker) && walker.Person &&
                Vector3.Distance(walker.Position,lot.entrance)<.45f,"walk back");
            Test(At(stay.departure+.001f,ParkingPhase.Leaving,out var leaving) &&
                Vector3.Distance(leaving.Position,stay.bay.position)<.35f && !stay.Here(stay.departure),"release bay");
            localTime=(stay.arrival-stay.driveIn*.23f)/60;
            yield return null;yield return null;FollowStreet();Settle();
            yield return Photo("ParkingArrival");
            localTime=(stay.arrival+stay.walkIn*.53f)/60;
            yield return null;yield return null;FollowStreet();Settle();
            yield return Photo("ParkingWalk");
            Test(subject.Person && subject.Id==stay.id,"camera identity on foot");
            localTime=(stay.Inside+.1f)/60;
            ShowParking(id);Settle();yield return Photo("ParkingUsed");
            int visible=0;
            for(int j=0;j<traffic.Street.Count;j++){
                var a=traffic.Street.Items[j];
                if(a.Kind==StreetKind.Parked && a.Bay>0 && a.ParkingLot==id)visible++;
            }
            int taken=lot.Taken(localTime*60);
            Test(visible==taken && taken>0,"visible parked cars match count");
            Test(traffic.Street.Pick(new Ray(stay.bay.position+Vector3.up*20,Vector3.down),out var picked,out _) &&
                picked.Bay==stay.bay.number && picked.Id==stay.id,"pick parked car");
            Save();LoadCity(false);rate=0;yield return null;yield return null;
            lot=traffic.Parking.Lot(id);
            var restored=traffic.Parking.Stay(stay.id,false);
            Test(lot.Taken(localTime*60)==taken && restored?.bay.number==stay.bay.number &&
                restored.Here(localTime*60),"restore occupied parking");
            if(restored!=null){
                Meet(restored.Parked);
                yield return Press(W-120,322);rate=0;
                Test(subject.Id==stay.id && subject.Parking==ParkingPhase.ToCar,"watch parked car departure");
                localTime=(restored.departure+restored.driveOut*.24f)/60;
                yield return null;yield return null;FollowStreet();Settle();
                yield return Photo("ParkingExit");
                Test(subject.Kind==StreetKind.Driver && subject.Id==stay.id && !restored.Here(localTime*60),"same driver backs out");
            }
            var homes=traffic.Parking.Lot(house);
            Test(homes!=null && homes.stays.Count>0,"residential parking assignments");
            if(homes!=null)foreach(var v in homes.stays){
                if(v.Away)continue;
                Test(sim.TryCitizen(v.id,out var driver) && v.Here(0)==
                    (driver.StartMinute>=driver.Outbound && driver.EndMinute+driver.ReturnTime<1440),
                    "parking follows midnight shift");
                Test(v.Here((v.arrival+.01f)%1440) && !v.Here((v.departure+.01f)%1440),
                    "home bay occupied only between shifts");
            }
            Close();
            // Make the same hospital compete for two spaces, then remove them.
            var small=painted.site;
            for(int z=0;z<16;z++)for(int x=0;x<16;x++)
                if(small[x,z]==SiteUse.Parking && x>=2)small[x,z]=SiteUse.Paving;
            var spare=new Footprint(47,55,3,3);
            spare.Place(tiles,spare.Address,new Tile{kind=Kind.Homes,level=1,design=2,wings=painted});
            tiles[id].wings.site=small;sim.Refresh();view.Changed();view.Rebuild(true);yield return null;yield return null;
            var limited=traffic.Parking.Lot(id);
            Test(limited.bays.Count==2 && limited.overflow>0 && limited.overflow+limited.stays.FindAll(v=>!v.Away).Count==limited.demand.Count,
                "full lot accounts for excess drivers");
            foreach(var stop in limited.stays)Test(limited.Taken(stop.arrival)<=2,"no overflow cars");
            var sealedLot=tiles[id];
            for(int x=0;x<16;x++)sealedLot.wings.site[x,0]=SiteUse.Building;
            var blocked=new ParkingLot(id,sealedLot,sim.Frontage(id),lot.yaw);
            Test(blocked.bays.Count>0 && blocked.usable==0,"no route through wall");
            var streetTrip=limited.NextSearch(0,true);
            var sharedTrip=limited.NextSearch(0,false);
            int curbCount=limited.searches.FindAll(v=>!v.Missed && v.lot.curb).Count;
            int otherCount=limited.searches.FindAll(v=>!v.Missed && !v.lot.curb).Count;
            Debug.Log("QA parking overflow "+limited.overflow+" excess, "+curbCount+" street, "+otherCount+
                " shared, "+limited.searches.FindAll(v=>v.Missed).Count+" missed searches, spare "+traffic.Parking.Lot(spare.Address)?.usable);
            Test(streetTrip!=null && sharedTrip!=null,"both street and other lot parking");
            foreach(var host in traffic.Parking.lots.Values){
                foreach(var v in host.stays){
                    Test(v.lot==host && host.Taken(v.arrival)<=host.usable,"count at physical address");
                    foreach(var other in v.bay.calendar){
                        if(v==other)continue;
                        Test(!other.Here(v.arrival) && !other.Here(v.departure-.001f),"no double booking across lots");
                    }
                }
            }
            // Reserve every alternative for a full day in an isolated
            // copy of the schedule, even if the live district has spare bays.
            if(streetTrip!=null && sim.TryResident(streetTrip.home,streetTrip.member,out var extra)){
                var full=new ParkingBook(sim,view.LotFacing,ParkingRoute,ParkingWalk);
                full.Begin();
                foreach(var site in traffic.Parking.lots.Values)
                    if(site.curb)full.lots[site.id]=new ParkingLot(site.id,site.yaw/90);
                foreach(var site in full.lots.Values)foreach(var bay in site.bays)
                    bay.calendar.Add(new ParkingVisit{arrival=0,departure=1440});
                full.Queue(full.Lot(id),extra);
                full.Finish();
                var result=full.Stay(extra.Id,false);
                Test(result!=null && result.Missed && result.search.Length>30 && !result.Here(result.Inside+1),
                    "no phantom bay when all alternatives are taken");
                if(result?.search!=null){
                    StreetActor probe=new StreetActor{Kind=StreetKind.Driver};
                    result.Sample(result.Enter+result.cruising*.4f,true,result.search.First,ref probe,out _);
                    Test(probe.Parking==ParkingPhase.Searching && probe.Bay==0 && tiles[probe.Tile].kind==Kind.Road,
                        "unsuccessful driver stays on the road");
                    Debug.Log("QA parking circuit with all spaces taken, "+Mathf.RoundToInt(result.search.Length)+" m");
                }
            }
            var missed=limited.searches.Find(v=>v.Missed);
            if(missed!=null){
                Test(sim.TryResident(missed.home,missed.member,out var unlucky) &&
                    traffic.AtTime(unlucky,(missed.Enter+missed.cruising*.5f)/60,FastRouteRevision,out var circling) &&
                    circling.Parking==ParkingPhase.Searching && circling.Bay==0 && !missed.Here(missed.Inside+1),
                    "saturated district has no phantom spaces");
            }
            foreach(var trip in new[]{streetTrip,sharedTrip}){
                if(trip==null)continue;
                bool street=trip.lot.curb;
                Test(sim.TryResident(trip.home,trip.member,out var person) && person.Id==trip.id,"overflow driver");
                bool TripAt(float when,ParkingPhase phase,out StreetActor actor)=>
                    traffic.AtTime(person,when/60,FastRouteRevision,out actor) && actor.Id==trip.id &&
                    actor.Parking==phase && actor.VisitLot==id && actor.ParkingLot==trip.lot.id && actor.Model==trip.model;
                Test(TripAt(trip.Enter+trip.cruising*.4f,ParkingPhase.Searching,out var moving) &&
                    moving.Vehicle && trip.search.Length>6 && tiles[moving.Tile].kind==Kind.Road,"cruise the street");
                Test(TripAt(trip.arrival-.001f,ParkingPhase.Entering,out moving) &&
                    Vector3.Distance(moving.Position,trip.bay.position)<.45f,"arrive at alternative bay");
                Test(TripAt(trip.Inside-.001f,ParkingPhase.ToDoor,out moving) && moving.Person &&
                    Vector3.Distance(moving.Position,limited.entrance)<.6f,"walk to original building");
                Test(TripAt(trip.Leave+.001f,ParkingPhase.ToCar,out moving) && moving.Person &&
                    Vector3.Distance(moving.Position,limited.entrance)<.6f,"return from original door");
                Test(TripAt(trip.departure+.001f,ParkingPhase.Leaving,out moving) &&
                    Vector3.Distance(moving.Position,trip.bay.position)<.45f,"departure from same bay");
                localTime=(trip.Enter-.01f)/60;
                ShowParking(id);Settle();noticeEnd=0;
                if(street)yield return Photo("CurbFull");
                yield return Press(W-(street?268:120),622);rate=0;
                Test(following && subject.Id==trip.id && subject.Parking==ParkingPhase.Searching,"watch search button");
                localTime=(trip.Enter+trip.cruising*.54f)/60;
                yield return null;yield return null;FollowStreet();Settle();
                if(street)yield return Photo("CurbSearch");
                localTime=(trip.arrival-trip.driveIn*.09f)/60;
                yield return null;yield return null;FollowStreet();Settle();
                yield return Photo(street?"CurbPark":"SharedParking");
                localTime=(trip.arrival+trip.walkIn*.62f)/60;
                yield return null;yield return null;FollowStreet();Settle();
                if(street){
                    yield return Photo("CurbWalk");
                    localTime=(trip.arrival+trip.walkIn*.90f)/60;
                    yield return null;yield return null;FollowStreet();Settle();
                    yield return Photo("CurbDoor");
                }
                Test(subject.Id==trip.id && subject.Person && ParkedVisit(trip.Parked)==trip,"owner walks while vehicle stays");
                localTime=(trip.Inside+.01f)/60;
                Meet(trip.Parked);goal=trip.bay.position;goalTilt=60;goalDistance=32;Settle();
                yield return null;yield return null;
                Test(traffic.Street.Pick(new Ray(trip.bay.position+Vector3.up*15,Vector3.down),out var actual,out _) &&
                    actual.Id==trip.id && actual.Kind==StreetKind.Parked,"select overflow car");
                yield return Press(W-120,322);rate=0;
                Test(subject.Id==trip.id && subject.Parking==ParkingPhase.ToCar,"watch return to overflow bay");
                Close();
            }
            if(streetTrip!=null && sharedTrip!=null){
                Save();LoadCity(false);rate=0;yield return null;yield return null;
                foreach(var trip in new[]{streetTrip,sharedTrip}){
                    var afterLoad=traffic.Parking.Stay(trip.id,false);
                    Test(afterLoad?.lot.id==trip.lot.id && afterLoad?.bay?.number==trip.bay.number,"reload same overflow reservation");
                }
            }
            Debug.Log("QA parking search finished");
            tiles[id].wings.site=default;sim.Refresh();yield return null;yield return null;
            Test(traffic.Parking.Lot(id)==null && traffic.Parking.Stay(stay.id,false)==null,"clear reserved bays on repaint");
            Debug.Log("QA parking finished, "+taken+" / "+spaces+" occupied, driver "+who.Id+", bay "+stay.bay.number);
            Close();rate=0;localTime=0;wallet.parkingThrough=0;wallet.Money+=50000;
            PickTool(12);parkFloors=1;parkPrice=2;
            var publicSite=new Footprint(51,57,1,1);
            int garage=publicSite.Address;
            anchor=hover=garage;preferredSize[12]=Vector2Int.one;Preview();
            goal=Pos(51,58);goalTilt=49;goalAngle=-21;goalDistance=120;Settle();yield return Photo("ParkingBuild");anchor=hover=garage;Preview();
            Test(problem==null && price==320,"parking quote "+problem);
            Commit();anchor=-1;PickTool(0);yield return null;yield return null;
            var carPark=traffic.Parking.Lot(garage);
            Test(carPark!=null&&carPark.Public&&carPark.usable==6&&carPark.stays.Count>0,"surface lot bookings");
            if(carPark!=null){
                ShowParking(garage);Settle();yield return Photo("SurfaceParking");
                yield return Press(W-62,528);yield return null;
                yield return Press(W-62,528);yield return null;
                carPark=traffic.Parking.Lot(garage);
                Test(carPark.decks==3 && carPark.usable==9,"two extra decks");
                var visitor=carPark.stays.Find(v=>v.destination.id==id && !v.HomeStay && v.bay.floor>0);
                Test(visitor!=null,"upper floor serves building without parking");
                foreach(var v in carPark.stays){
                    Test(carPark.Taken(v.arrival)<=carPark.usable,"public parking limit");
                    foreach(var other in v.bay.calendar)
                        if(v!=other)Test(!other.Here(v.arrival),"public bay already occupied");
                }
                int visits=carPark.stays.Count;
                Debug.Log("QA public parking "+visits+" visits, "+carPark.usable+" bays, upper level "+carPark.stays.FindAll(v=>v.bay.floor>0).Count);
                if(visitor!=null){
                    bool steered=false,signalled=false,braked=false;
                    for(int sample=0;sample<96;sample++){
                        var testVehicle=visitor.Parked;
                        visitor.Sample(Mathf.Lerp(visitor.Approach,visitor.arrival,(sample+.5f)/96),true,
                            visitor.bay.drive.First,ref testVehicle,out _);
                        steered|=Mathf.Abs(testVehicle.Steering)>.04f;
                        signalled|=testVehicle.Indicator!=0;
                        braked|=testVehicle.Braking;
                    }
                    Test(steered&&signalled&&braked,"garage turns, signalling and bay braking");
                    var exitPose=visitor.Parked;
                    float stepOut=Mathf.Min(visitor.walkIn*.19f,.03f);
                    visitor.Sample(visitor.arrival+stepOut*.48f,true,visitor.bay.drive.First,ref exitPose,out _);
                    Test(exitPose.DoorFraction>.95f&&exitPose.Person&&exitPose.Speed==0&&
                        exitPose.Sill>0&&exitPose.Sill<1&&
                        Mathf.Abs(Mathf.Abs(visitor.DoorAt(visitor.arrival+stepOut*.48f))-exitPose.DoorFraction)<.01f,"driver steps out at the reserved stall");
                    visitor.Sample(visitor.arrival+visitor.walkIn*.5f,true,visitor.bay.drive.First,ref exitPose,out _);
                    Test(exitPose.DoorFraction==0&&exitPose.Speed>0,"door closes before the hospital walk");
                    Test(sim.TryCitizen(visitor.id,out var client) &&
                        traffic.AtTime(client,(visitor.arrival-.001f)/60,FastRouteRevision,out var upstairs) &&
                        Vector3.Distance(upstairs.Position,visitor.bay.position)<.6f && upstairs.Position.y>3 &&
                        traffic.AtTime(client,(visitor.arrival+visitor.walkIn*.5f)/60,FastRouteRevision,out var personOnFoot) &&
                        personOnFoot.Person && personOnFoot.VisitLot==id,"garage visitor walks to hospital");
                    int before=wallet.Money;
                    localTime=(visitor.arrival+.01f)/60;yield return null;yield return null;
                    Test(wallet.Money>=before+2,"fee received");
                    localTime=12;yield return null;yield return null;
                    goalDistance=43;goalTilt=31;Settle();yield return Photo("PublicGarage");
                    yield return Press(W-164,229);
                    Test(parkDeck==1,"select middle level");
                    goalTilt=63;Settle();yield return Photo("GarageLevel");
                    int prior=wallet.Money;
                    Save();LoadCity(false);rate=0;yield return null;yield return null;
                    Test(tiles[garage].decks==3 && tiles[garage].parkingFee==2 && wallet.Money==prior,"garage save and no repeat charges");
                    carPark=traffic.Parking.Lot(garage);
                    var ride=carPark.stays.Find(v=>v.bay.floor==2 && !v.HomeStay && v.Clear<1440 && v.Leave>v.Inside);
                    // Overnight reservations use the same two ramps, in
                    // reverse commute order. They can occupy the top deck
                    // all day and leave no room for a daytime appointment.
                    ride??=carPark.stays.Find(v=>v.bay.floor==2&&v.HomeStay&&v.Approach>=0&&v.Inside<1440&&v.Leave>=0&&v.Clear<1440);
                    if(ride==null)foreach(var v in carPark.stays)
                        Debug.Log($"Garage stay {v.id} deck {v.bay.floor} home {v.HomeStay} approach {v.Approach} inside {v.Inside} leave {v.Leave} clear {v.Clear}");
                    Test(ride!=null,"third floor visit");
                    if(ride!=null && sim.TryCitizen(ride.id,out var motorist)){
                        var phases=new[]{ParkingPhase.Entering,ParkingPhase.ToDoor,ParkingPhase.ToCar,ParkingPhase.Leaving};
                        var shots=new[]{"RampUp","StairsDown","StairsUp","RampDown"};
                        var starts=new[]{ride.Approach,ride.arrival,ride.Leave,ride.departure};
                        var durations=new[]{ride.driveIn,ride.walkIn,ride.walkOut,ride.driveOut};
                        for(int n=0;n<4;n++){
                            float best=1000,at=0;
                            bool lower=false,upper=false;
                            for(int k=1;k<400;k++){
                                float t=(starts[n]+durations[n]*k/400)/60;
                                if(!traffic.AtTime(motorist,t,FastRouteRevision,out var sample) ||
                                    sample.Parking!=phases[n] || sample.Grade*(n%2==0?1:-1)<.12f)continue;
                                float rampHeight=(sample.Position.y-.11f)/Haven.Deck.Pitch;
                                if(rampHeight>.25f && rampHeight<.75f)lower=true;
                                if(rampHeight>1.25f && rampHeight<1.75f)upper=true;
                                float delta=Mathf.Abs(rampHeight-1.62f);
                                if(delta<best){best=delta;at=t;}
                            }
                            Test(lower&&upper,shots[n]+" crosses both levels");
                            localTime=at;
                            Test(StartFollowing(motorist,(n>=2)!=ride.HomeStay),"watch "+shots[n]);
                            rate=0;yield return null;yield return null;FollowStreet();Settle();
                            Test(subject.Id==ride.id && subject.Parking==phases[n],shots[n]+" tracking");
                            yield return Photo(shots[n]);
                        }
                        Close();Debug.Log("QA garage ramps finished");
                    }
                }
                ShowParking(garage);yield return Press(W-62,484);yield return null;
                Test(tiles[garage].parkingFee==3,"parking fee control");
                tiles[garage].parkingFee=30;sim.Refresh();yield return null;yield return null;
                Test(traffic.Parking.Lot(garage).stays.Count<visits,"price affects demand");
                Close();
            }
            // Check the earlier 256-wide save stride and single-tile defaults
            // without reading any real city or another test's backup.
            int address=51+59*256;
            var old=new Snapshot{version=3,world=0,state=new CityState(),
                lines=new[]{new BusLine{stops=new[]{address,address+2,address+3},
                    localStops=new[]{address,address+1,address+2,address+3}}},
                ids=new[]{address,address+1,address+2},tiles=new[]{
                    new Tile{kind=Kind.Clinic,lotWidth=2,lotDepth=1},
                    new Tile{kind=Kind.Clinic,lotParent=address+1},
                    new Tile{kind=Kind.Homes,level=1}}};
            string legacy=Path.Combine(Path.GetDirectoryName(FileName()),"LotStride.tide");
            WriteSave(legacy,old);
            var imported=ReadSave(legacy);
            var migrated=imported.tiles;
            var express=imported.lines[0];
            Test(express.Express&&express.localStops[1]==id+1&&express.localStops[2]==express.stops[1],
                "old express line retains local stops at the same addresses");
            Test(Footprint.Owner(migrated,id+1)==id && migrated[id].Area==2 && migrated[id+2].Area==1,"old city stride");
            Debug.Log("QA lot flight finished");
            Application.Quit();
        }
    }
}
