using System;
using System.Collections;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator BranchRecoveryFlight(Func<string,IEnumerator> photo,Action<bool,string> Check){
            OpenBranches();yield return photo("SaveBranches");
            Check(panel==Panel.Branches&&slot!=null&&slot.version>0&&BranchTitle("Park study")&&!BranchTitle("../outside"),"branch previews");
            Check(BranchFile("Park")!=FileName()&&BranchFile("Park",true)!=FileName(true),"separate branch paths");
            string baseSave=FileName();
            branchDraft="Park "+Guid.NewGuid().ToString("N").Substring(0,8);
            string scratchBranch=BranchFile(branchDraft);
            NewBranch();
            Check(branch==branchDraft&&FileName()==scratchBranch&&System.IO.File.Exists(baseSave)&&
                ReadSave(scratchBranch).state.Money==wallet.Money,"create and reload separate save");
            if(diagnostic&&branch==branchDraft){
                string key=branch,auto=BranchFile(key,true);
                branch="";
                try{
                    System.IO.File.Move(scratchBranch,scratchBranch+".bak");
                    OpenBranches();
                    Check(branches.Contains(key),"discover a branch with only its backup");
                    var recovered=ReadSlot(false,null,out bool backup,out _,key);
                    Check(backup&&recovered.state.Money==wallet.Money,"recover missing branch primary");
                    WriteSave(scratchBranch,new Snapshot{version=999,state=new CityState(),tiles=Array.Empty<Tile>()});
                    recovered=ReadSlot(false,null,out backup,out _,key);
                    Check(backup&&recovered.state.Money==wallet.Money,"recover unreadable branch primary");
                    WriteSave(scratchBranch,SnapshotNow());
                    Check(ReadSave(scratchBranch+".bak").state.Money==wallet.Money,
                        "saving after recovery preserves the good backup");
                    System.IO.File.Delete(scratchBranch);
                    System.IO.File.Move(scratchBranch+".bak",auto+".bak");
                    OpenBranches();
                    Check(branches.FindAll(k=>k==key).Count==1,"discover autosave-only branch once");
                    SelectBranch(branches.IndexOf(key));
                    recovered=ReadSlot(branchAuto,null,out backup,out bool automatic,key);
                    Check(automatic&&backup&&recovered.state.Money==wallet.Money&&FileName()==baseSave,
                        "read named autosave backup without switching active save");
                }finally{
                    foreach(string file in new[]{scratchBranch,auto})
                        foreach(string suffix in new[]{"",".preview",".bak",".tmp"})System.IO.File.Delete(file+suffix);
                }
            }
            Close();
        }

        IEnumerator GardenFlight(Func<string,IEnumerator> photo){
            void Check(bool ok,string label){
                if(ok)Debug.Log("Garden passed "+label);
                else Debug.LogError("Garden failed "+label);
            }
            PickTool(0);SetSpeed(0);cycle=false;clock=12;noticeEnd=0;
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-branchQA")>=0){
                Save();FinishSave();
                yield return BranchRecoveryFlight(photo,Check);
                Debug.Log("Branch recovery finished");
                yield break;
            }
            int money=wallet.Money;
            PickTool(5);yield return Press(299,128);
            Check(designGarden,"parks palette");
            Footprint site=default;
            int best=int.MaxValue;
            for(int z=26;z<85;z++)for(int x=26;x<85;x++){
                var box=new Footprint(x,z,2,2);
                int distance=Math.Abs(x-55)+Math.Abs(z-55);
                if(distance>=best||CheckSite(box)!=null||!ParkingRoad(box))continue;
                site=box;best=distance;
            }
            Check(site.Fits,"empty site");
            if(!site.Fits)yield break;
            int id=site.Address;
            hover=site.Address;anchor=-1;Commit();
            Check(garden!=null&&garden.address==site.Address,"place from park tool");
            if(garden==null)yield break;
            Check(garden!=null&&garden.Error==null&&garden.gates>=2&&garden.price>0,"path network");
            int prior=garden.price;
            PaintGarden(0,GardenPlan.Walk,false);
            Check(garden.Error!=null&&wallet.Money==money,"isolated path rejected");
            GardenBack();
            Check(garden.price==prior&&garden.Error==null,"stroke undo");
            var grade=CopyGarden(garden);
            grade.cells[0]=GardenPlan.Hill;grade.cells[1]=GardenPlan.Knoll;
            Check(grade.Corner(0,-1,1)==0&&grade.Corner(0,1,1)==0,"protected edges and level paths");
            grade.cells[grade.width]=grade.cells[grade.width+1]=GardenPlan.Hill;
            Check(grade.Corner(0,1,1)==.64f&&grade.Corner(grade.width+1,-1,-1)==.64f,"shared slope vertices");
            var draft=CopyGarden(garden);
            var geo=new Geo();
            Check(GardenPlan.Keys.Length==56&&GardenPlan.Names.Length==GardenPlan.Keys.Length+GardenPlan.First+6,"catalogue size");
            for(int j=0;j<GardenPlan.Keys.Length;j++){
                Check(CityKits.Find(GardenPlan.Keys[j])!=null,GardenPlan.Keys[j]);
                draft.cells[j]=(byte)(j+GardenPlan.First);
            }
            for(int j=1;j<GardenPlan.Edges.Length;j++){
                draft.border=j;geo.Clear();
                new Lot(geo,id,1).GardenDesign(draft);
                var mesh=geo.Bake();
                Check(CityKits.Find(GardenPlan.Edges[j])!=null&&mesh.vertexCount>1000&&mesh.bounds.size.sqrMagnitude<5000,GardenPlan.Edges[j]);
                Destroy(mesh);
            }
            for(int i=0;i<GardenPlan.Routes.Length;i++)Check(CityKits.Find(GardenPlan.Routes[i])!=null,GardenPlan.Routes[i]);
            view.Rebuild(true);yield return photo("GardenDesigner");
            yield return Press(204,126);
            yield return photo("PlazaDesigner");
            GardenBack();
            int quote=GardenPrice;
            FinishGarden(true);
            Check(tiles[id].garden!=0&&wallet.Money==money-quote,"purchase");
            Save();FinishSave();var data=ReadSave(FileName());
            Check(Gardens.For(data.tiles).Get(data.tiles[id].garden)?.price==prior,"garden reload");
            tiles[id].build=0;sim.Refresh();view.Changed();
            traffic.EnsureDay(FastRouteRevision);
            traffic.GardenCount(id,localTime*60,out int attendance,out int present);
            Debug.Log("Garden visits "+attendance+" / "+present);
            int seated=0,seen=0;Vector3 seat=default,face=default;
            for(int i=0;i<sim.Stats.Population;i++){
                if(!sim.TravelPlan(i,out var c,out _))continue;
                bool primary=c.Daytime==id&&c.Park==id;
                if(!primary&&(!c.LeisureTrip.Valid||c.LeisureTrip.Lot!=id))continue;
                float at=primary?c.StartMinute:c.LeisureTrip.Start;
                if(!traffic.AtTime(c,(at+3)/60,FastRouteRevision,out var person)||person.VisitLot!=id)continue;
                seen++;
                if(person.GardenSeat){seated++;if(seated==1){localTime=(at+3)/60;seat=person.Position;face=person.Forward;}}
            }
            Check(seen==attendance,"visit identities "+seen);
            Check(seated>0&&seen>0,"scheduled seats "+seated);
            Check(seated<=seen&&attendance==seen,"assigned visitors");
            noticeEnd=0;
            focus=goal=site.Center;angle=goalAngle=-22;tilt=goalTilt=35;distance=goalDistance=49;
            PlaceCamera();view.Rebuild(true);yield return photo("GardenBuilt");
            if(seated>0){
                focus=goal=seat+Vector3.up*.84f;angle=goalAngle=Mathf.Atan2(-face.x,-face.z)*Mathf.Rad2Deg-35;
                tilt=goalTilt=17;distance=goalDistance=4.8f;PlaceCamera();view.Rebuild(true);yield return photo("ParkVisitor");
            }
            StartGarden(site,id);gardenStroke=false;PaintGarden(0,GardenPlan.First,true);
            Check(GardenPrice>=0,"redesign quote");FinishGarden(true);
            UndoEdit();Check(Gardens.For(tiles).Get(tiles[id].garden)?.price==prior,"redesign undo");
            UndoEdit();Check(tiles[id].kind==Kind.Empty&&wallet.Money==money,"construction undo");
            foreach(var t in new[]{new Tile{kind=Kind.Waste,design=4,level=1},new Tile{kind=Kind.Parking,design=3,decks=1,level=1}}){
                var plan=site.SizeTile(t,id);geo.Clear();Architecture.Draw(geo,plan,368,tiles);
                Check(geo.buildingKit==(t.kind==Kind.Waste?"Landfill SetA":"Depot SetA"),"utility "+t.kind);
                ChargeSite(site,id,plan,Catalog.Price(plan));
                if(Catalog.Depot(t))Check(buses.DepotCapacity==Catalog.DepotSlots(plan),"depot capacity");
                focus=goal=site.Center;angle=goalAngle=150;tilt=goalTilt=31;distance=goalDistance=60;noticeEnd=0;
                PlaceCamera();view.Rebuild(true);yield return photo(Catalog.Depot(t)?"DepotBuilt":"LandfillBuilt");
                UndoEdit();
            }
            foreach(var size in new[]{new Vector2(5,24),new Vector2(24,5),new Vector2(30,32)}){
                int count=0;
                for(int seed=0;seed<8;seed++){
                    geo.Clear();
                    var t=new Tile{kind=Kind.Homes,level=2,income=3};
                    if(new Lot(geo,seed,2,0,3).Modules(t,0,0,size.x,size.y,19,3.2f,true)&&geo.Count>200)count++;
                }
                Check(count>0,"housing modules "+size);
            }
            // Exercise the production selectors at both distances instead
            // of merely checking a list of strings against the archive.
            var families=new System.Collections.Generic.HashSet<string>();
            void Family(Kind kind,int design,int floors,int tier=0,bool independent=false){
                var t=new Tile{kind=kind,design=(byte)design,level=2,income=(byte)tier,decks=1,privateSchool=independent};
                for(int seed=1;seed<=160;seed++){
                    var lot=new Lot(geo,seed,2,design,tier);
                    string candidate=lot.KitName(t,floors);
                    if(candidate==null||!families.Add(candidate))continue;
                    for(int n=0;n<2;n++){
                        geo.Clear();geo.low=n==1;
                        if(!lot.Modules(t,0,0,23,19,floors,3.3f,true)||geo.buildingKit!=candidate||geo.Count<50)
                            Check(false,"assembly "+candidate+" LOD "+n);
                        else{
                            var m=geo.Bake();
                            if(!float.IsFinite(m.bounds.size.sqrMagnitude)||m.bounds.size.y<1f)Check(false,"bounds "+candidate);
                            Destroy(m);
                        }
                    }
                    Debug.Log("Garden assembly "+candidate);
                }
            }
            for(int i=1;i<=3;i++){
                Family(Kind.Homes,0,2,i);Family(Kind.Homes,0,5,i);Family(Kind.Homes,0,12,i);
            }
            Family(Kind.Shops,1,3);Family(Kind.Offices,2,10);Family(Kind.Industry,1,3);
            foreach(int design in new[]{1,2,5})Family(Kind.School,design,2);
            foreach(int design in new[]{1,2})Family(Kind.School,design,2,independent:true);
            Family(Kind.Clinic,1,3);Family(Kind.Water,1,1);Family(Kind.Power,5,2);
            Family(Kind.Police,1,2);Family(Kind.Waste,2,1);Family(Kind.Waste,4,1);Family(Kind.Parking,3,1);
            Check(families.Count==39,"building families "+families.Count);
            geo.low=false;
            for(int i=0;i<ImportedFleet.Count;i++){
                var model=view.streetLibrary.Fleet(i);
                Check(model.near.vertexCount>0&&model.far.vertexCount>0,"fleet "+ImportedFleet.Names[i]);
            }
            var bus=new BusLine();
            for(int j=1;j<=2;j++){
                bus.coach=j;
                int kit=buses.CoachKit(bus.Snapshot());
                Check(kit==13-j&&view.streetLibrary.Fleet(kit).near.vertexCount>0,"shuttle "+j);
            }
            Open(Panel.Layers);extraLayers=true;tilt=goalTilt=65;distance=goalDistance=490;PlaceCamera();
            for(int i=0;i<6;i++){
                layer=Layer.Employment+i;RefreshMap();
                Check(insights.Count>0||layer==Layer.Mobility,"data "+layer+" "+insights.Count);
                if(i==0)yield return photo("EmploymentMap");
            }
            DismissLayers(true);PickTool(0);noticeEnd=0;demandPinned=true;yield return photo("Pipeline");
            var dummy=new Tile[Grid.Count];
            int cross=Index(20,20);
            for(int x=19;x<=21;x++)for(int z=19;z<=21;z++)dummy[Index(x,z)]=new Tile{kind=Kind.Road};
            dummy[cross].noTurns=(ushort)TurnRules.Bit(2,1);
            var alt=new System.Collections.Generic.List<int>();
            Check(!TurnRules.Allowed(dummy[cross],0,1)&&TurnRules.Allowed(dummy[cross],1,1)&&
                TurnRules.Detour(dummy,cross-N,cross+1,alt)&&!alt.Contains(cross),"restricted turn detour");
            var offsetArm=new SignalArm{id=cross,rules=Junction.Lights|(2<<9)};
            var autoArm=new SignalArm{id=cross};
            Check(offsetArm.Light(123)==autoArm.Light(131),"signal timing");
            var tip=new Tile{kind=Kind.Waste,design=4,level=1,jobs=2,connected=true,power=true,water=true};
            tip.refuse=Catalog.Storage(tip)-47;
            Check(Catalog.ReadyCapacity(tip)==47,"landfill remaining space");
            tip.refuse+=47;Check(Catalog.ReadyCapacity(tip)==0,"full landfill closes");
            demandPinned=false;
            int node=-1;
            for(int i=0;i<tiles.Length;i++)if(tiles[i].kind==Kind.Road&&Junction.Approaches(tiles,i)==15&&!tiles[i].mapped&&!Bay.Protected(i)){node=i;break;}
            Check(node>=0,"editable junction");
            if(node>=0){
                InspectLot(node);editTurns=true;focus=goal=Pos(node%N,node/N);angle=goalAngle=0;
                tilt=goalTilt=65;distance=goalDistance=70;PlaceCamera();view.Rebuild(true);
                yield return Press(W-373+16+91,100+137+15);
                Check(tiles[node].noTurns==TurnRules.Bit(0,1),"change northbound approach through panel");
                var around=DailyRoads(node+N,node+1);
                Check(around!=null&&around.Count>2&&!around.Contains(node),"alternate journey after turn edit");
                noticeEnd=0;
                yield return photo("TurnRules");
                if(tiles[node].noTurns>0)UndoEdit();
                Check(tiles[node].noTurns==0,"restore turns");
                editTurns=false;Close();
            }
            yield return BranchRecoveryFlight(photo,Check);
            long waiting=sim.Pipeline.backlog;
            for(int j=0;j<31;j++){sim.Step();if(j%5==4)yield return null;}
            Check(sim.Pipeline.backlog>waiting,"unserved waste carries forward");
            layer=Layer.Mobility;RefreshMap();
            Check(insights.Count>0,"matched household trend "+insights.Count);
            Debug.Log("Garden finished");
        }
    }
}
