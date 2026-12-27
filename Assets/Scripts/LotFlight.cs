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
            string dir=Path.GetDirectoryName(Application.dataPath)+"/../";
            IEnumerator Photo(string name){
                view.Rebuild(true);
                for(int j=0;j<6;j++)yield return null;
                yield return new WaitForEndOfFrame();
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
            PickTool(9);
            hover=Index(50,59);Preview();
            Test(brush.Count==4 && price==10500,"hospital default");
            yield return Press(194,336);
            Test(Placement().Width==3 && Placement().Depth==2,"width stepper");
            yield return Press(348,296);
            Test(Placement().Width==2 && Placement().Depth==2,"reset footprint");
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
            for(int i=0;i<90;i++)sim.Step();
            view.Changed();view.Rebuild(true);
            Test(tiles[house].people>0 && tiles[house].health,"residents and coverage");
            angle=-24;tilt=40;distance=154;focus=Pos(52,60)+Vector3.up*6;PlaceCamera();
            var ray=new Ray(Pos(52,60)+Vector3.up*80,Vector3.down);
            StreetActor hit=default;
            Test(view.PickSurface(ray,-1,ref hit,100)==id,"roof pick");
            InspectLot(Index(52,60));
            Test(selected==id,"select any tile");
            yield return Photo("LotInspector");
            yield return Press(W-203,531);
            Test(Editing,"edit button");if(!Editing)BeginRenovation();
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
            yield return Press(W-100,531);
            Test(Designing && draftWings.Count==3 && view.ShowingDraft,"open courtyard in designer");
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
            // Check the earlier 256-wide save stride and single-tile defaults
            // without reading any real city or another test's backup.
            int address=51+59*256;
            var old=new Snapshot{version=3,world=0,state=new CityState(),
                ids=new[]{address,address+1,address+2},tiles=new[]{
                    new Tile{kind=Kind.Clinic,lotWidth=2,lotDepth=1},
                    new Tile{kind=Kind.Clinic,lotParent=address+1},
                    new Tile{kind=Kind.Homes,level=1}}};
            string legacy=Path.Combine(Path.GetDirectoryName(FileName()),"LotStride.tide");
            WriteSave(legacy,old);
            var migrated=ReadSave(legacy).tiles;
            Test(Footprint.Owner(migrated,id+1)==id && migrated[id].Area==2 && migrated[id+2].Area==1,"old city stride");
            Debug.Log("QA lot flight finished");
            Application.Quit();
        }
    }
}
