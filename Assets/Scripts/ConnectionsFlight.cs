using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator ConnectionsFlight(Func<string,IEnumerator> shot){
            int checks=0,failed=0;
            void Check(bool ok,string title){
                checks++;
                if(ok)Debug.Log("Connections passed "+title);
                else{failed++;Debug.LogError("Connections failed "+title);}
            }
            void Pose(int id,float zoom,float pitch=52,float yaw=-12){
                focus=goal=Pos(id%N,id/N)+Vector3.up*1.4f;
                distance=goalDistance=zoom;angle=goalAngle=yaw;tilt=goalTilt=pitch;
                PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            Snapshot SaveState(){
                string path=Path.Combine(Application.temporaryCachePath,"AzureConnections-"+Guid.NewGuid()+".tide");
                try{WriteSave(path,SnapshotNow());return ReadSave(path);}
                finally{if(File.Exists(path))File.Delete(path);}
            }
            void Reload(Snapshot snapshot){Begin(false,snapshot);SetSpeed(0);Close();noticeEnd=0;}
            void Put(int x,int z,Kind kind,byte designId=0){
                int lot=Index(x,z);
                // Remove a complete original lot before placing the test block.
                int owner=Footprint.Owner(tiles,lot);
                var old=Footprint.At(owner,tiles[owner]);
                if(old.Area>1)for(int j=0;j<old.Area;j++)tiles[old.Cell(j)]=default;
                tiles[lot]=new Tile{kind=kind,level=1,design=designId,land=Land.Plain};
            }
            PickTool(0);SetSpeed(0);cycle=hideUI=false;clock=12;
            yield return null;
            int low=Index(55,54);
            bool UsesLow()=>buses.Lines[0].Active&&Array.Exists(buses.Lines[0].route,leg=>leg.tile==low);
            Check(UsesLow()&&earth.Wettable(low)&&!earth.Open(low),"starter bus uses the low road");
            StartEarth();earthTool=EarthTool.Spring;timedStorm=true;earthHot=low;
            void PaintWater(EarthTool operation){
                earthTool=operation;earthStroke.Clear();
                StampEarth(new Vector2Int(low%N,low/N));ApplyEarth();earthStroke.Clear();
            }
            PaintWater(EarthTool.Spring);
            void Flood(int n){
                for(int j=0;j<n;j++){earth.Step();SyncFlood();}
                view.DrawRunoff();
            }
            Flood(2);
            Debug.Log($"Connections storm {earth.Water(low)} m and {earth.closures.Count} closures");
            Check(earth.closures.Contains(low)&&!UsesLow()&&buses.Lines[0].Active,"timed storm diverts a live bus");
            Pose(low,129,57);yield return shot("ConnectionsFlood");
            var wet=SaveState();
            Flood(4);
            float expected=earth.volume,depth=earth.Water(low);
            int count=earth.closures.Count;
            Reload(wet);
            Check(tiles[low].submergedRoad&&!UsesLow()&&earth.PoolAt(low).remaining==58,"save restores flooded links and timer");
            Flood(4);
            Check(Abs(expected-earth.volume)<.001f&&Abs(depth-earth.Water(low))<.00001f&&count==earth.closures.Count,"replay reproduces volume, depth and closures");
            PaintWater(EarthTool.Drain);Flood(40);
            Check(UsesLow()&&!tiles[low].submergedRoad&&earth.released>0,"drain restores bus route");
            double difference=(earth.initial+earth.added-earth.released)*256-earth.volume;
            Check(Math.Abs(difference)<.01,"balanced water ledger "+difference);
            PaintWater(EarthTool.Spring);
            for(int j=0;j<60;j++)earth.Step();
            double total=earth.added;earth.Step();
            Check(earth.PoolAt(low).flow==0&&total==earth.added,"storm shuts off after 60 steps");
            Begin(true);SetSpeed(0);Close();clock=11;
            for(int z=71;z<=76;z++){Put(51,z,Kind.Road);Put(54,z,Kind.Road);}
            for(int x=52;x<=53;x++){Put(x,76,Kind.Road);Put(x,71,Kind.Road);}
            Put(55,74,Kind.School,1);Put(50,73,Kind.Waste,2);
            Put(50,74,Kind.Fire,1);Put(50,75,Kind.Power,5);Put(50,76,Kind.Water,3);
            for(int z=71;z<=76;z++)Put(55,z,z==74?Kind.School:Kind.Homes,1);
            Check(Footprint.ValidMap(tiles),"intact starter footprints outside test block");
            var box=new Footprint(52,73,2,2);int park=box.Address;
            for(int k=0;k<4;k++)Put(box.Cell(k)%N,box.Cell(k)/N,Kind.Empty);
            ApplyEdit(new Edit{street=true});
            string add=buses.Add(3,Index(51,74))??buses.Add(3,Index(54,74));
            Check(add==null&&buses.Lines[3].Active,"live stop opposite school "+add);
            var p=GardenPlan.Make(box,1,tiles);
            StartGarden(box,-1,p);
            gardenMode=1;FlagGarden(9);byte kept=garden.cells[9];
            RerollGarden();
            Check(garden.Locked(9)&&garden.seed==1&&garden.cells[9]==kept&&garden.Error==null,"locked item survives seeded reroll");
            gardenMode=2;yield return shot("ConnectionsGates");
            FinishGarden(true);
            Check(tiles[park].garden!=0,"publish plaza "+gardenNote);
            if(tiles[park].garden==0)yield break;
            tiles[park].build=0;ApplyEdit(new Edit());
            int west=32,east=39;
            StartPath();pathDraft=new Promenade{width=3,fixture=1,spacing=2,rail=2};
            JoinPath(tiles,waypoints,new Vector2Int(45*4,74*4));
            JoinPath(tiles,waypoints,new Vector2Int(49*4+3,74*4));
            int freeLot=Index(47,74);
            int price=wallet.Money;
            PublishPath(false);
            Check(Ways.lines.Length==1&&tiles[freeLot].publicPath&&wallet.Money<price,"reserve public land and place spaced benches");
            if(Ways.lines.Length==0)yield break;
            PickPath(0);Pose(freeLot,39,35,22);yield return shot("ConnectionsWalk");
            UndoEdit();
            Check(Ways.lines.Length==0&&!tiles[freeLot].publicPath&&wallet.Money==price,"return path land and cost on undo");
            var fence=new Promenade{width=0,rail=1,points=new[]{new Vector2Int(189,297),new Vector2Int(190,297),new Vector2Int(191,297)},opening=1};
            SetPaths(new[]{fence});
            if(fence.trace!=null){
                var mid=(fence.trace[0]+fence.trace[1])*.5f;
                bool unlocked=sim.Geometry.Check(mid-Vector3.forward,mid+Vector3.forward);
                var changed=fence.Copy();changed.shut=true;SetPaths(new[]{changed});
                Check(unlocked&&!sim.Geometry.Check(mid-Vector3.forward,mid+Vector3.forward),"snapped fence opening controls foot access");
            }else Check(false,"valid fence trace");
            SetPaths(Array.Empty<Promenade>());pathDraft=new Promenade{rail=1,fixture=1};
            var a=Promenade.Snap(p.Center+p.Local(west));var b=Promenade.Snap(p.Center+p.Local(east));
            StartPath();JoinPath(tiles,waypoints,a+Vector2Int.left);JoinPath(tiles,waypoints,a);
            JoinPath(tiles,waypoints,b);JoinPath(tiles,waypoints,b+Vector2Int.right);
            string Issue(){var q=pathDraft.Copy();q.points=waypoints.ToArray();return q.Survey(tiles);}
            Check(Issue()==null,"plaza paving through two gates "+Issue());
            PublishPath(false);
            if(Ways.lines.Length==0)yield break;
            bool Crossing(out bool legal){
                var tr=Ways.lines[0].trace;var start=tr[0];var end=tr[^1];
                var path=new List<Vector3>{start,start+Vector3.forward*32,end+Vector3.forward*32,end};
                int on=-1,off=-1;
                legal=sim.Geometry.Route(path,start,end,false,false,ref on,ref off);
                if(!legal)return false;
                for(int j=1;j<path.Count;j++)if(!sim.Geometry.Check(path[j-1],path[j]))legal=false;
                return path.Contains(tr[1])&&path.Contains(tr[^2]);
            }
            Check(Crossing(out bool valid)&&valid,"walk from stop through both gates to school");
            PickPath(0);Pose(park,118,63);yield return shot("ConnectionsPath");
            PickTool(0);
            foreach(int gate in new[]{west,east}){
                StartGarden(box,park);gardenMode=2;FlagGarden(gate);FinishGarden(true);
                Check(!Ways.lines[0].open&&!Crossing(out bool around)&&around&&Footprint.Owner(tiles,box.Cell(3))==park,"closed gate forces legal detour "+gate);
                StartGarden(box,park);gardenMode=2;FlagGarden(gate);FinishGarden(true);
            }
            StartGarden(box,park);garden.privateGate=true;FinishGarden(true);
            Check(tiles[park].gardenShut&&Catalog.Reach(tiles[park],false)==0&&!Ways.lines[0].open,"private garden withdraws access");
            Check(Footprint.ValidMap(tiles),"plaza keeps valid land titles");
            Reload(SaveState());
            p=Gardens.For(tiles).Get(tiles[park].garden);
            Check(p.privateGate&&p.Locked(9)&&!Ways.lines[0].open,"garden rules and easement survive save");
            StartGarden(box,park);garden.privateGate=false;FinishGarden(true);Close();
            Check(Ways.lines[0].open&&Crossing(out _)&&!tiles[park].gardenShut,"reopened plaza restores pedestrian route");
            // Same design and budget, beyond the last curb. The two gardens
            // should diverge only as their access and visit histories diverge.
            var remote=new Footprint(56,73,2,2);
            var twin=RelocateGarden(p,remote);twin.privateGate=false;int twinLot=remote.Address;
            var twinTile=remote.SizeTile(new Tile{kind=Kind.Park,design=9,level=1},twinLot);
            twin.Assign(ref twinTile,Gardens.For(tiles).Add(twin));remote.Place(tiles,twinLot,twinTile);
            ApplyEdit(new Edit());
            Check(tiles[twinLot].gardenShut&&tiles[twinLot].gardenScore==tiles[park].gardenScore,"original design benefit on opening day");
            int school=Index(55,74);
            foreach(int id in new[]{Index(49,55),Index(39,63),Index(74,65),school})tiles[id].serviceCut=100;
            ApplyEdit(new Edit());
            int child=0;
            for(int j=0;sim.TryScheduled(j,out var c,out _);j++){
                if(c.School>=0||c.Age<6||c.Age>=18||c.IncomeTier!=1)continue;
                Admission(Index(49,55),c,out bool fund);
                if(!fund)continue;
                child=c.Id;InspectLot(c.Home);LocalView(4);pupilId=child;serviceRevision=-1;ReadSource();break;
            }
            Check(child>0&&!assigned,"find rejected pupil");
            if(child>0){
                int home=selected,site=Index(49,55);Pose(home,201);
                yield return shot("ConnectionsWaiting");
                EditSchool(site,false);
                if(!assigned&&TeachingCandidate(site,out var teacher)){
                    yield return shot("ConnectionsTeacher");
                    Debug.Log("Connections teaching offer "+teacher.Id+" from "+teacher.Work);
                    FillClassroom(site,teacher);
                }
                Check(assigned&&sourceLot==site&&servicePerson.Id==child,"restoring teacher funding assigns that child");
                Pose(Index(47,53),255);yield return shot("ConnectionsAssigned");
                EditSchool(site,true);
                Check(Catalog.Independent(tiles[site])&&Catalog.Upkeep(tiles[site])==0&&!assigned&&Admission(site,servicePerson,out _)=="Tuition out of reach","independent school funding and admissions");
                EditSchool(site,true);
                if(!assigned&&TeachingCandidate(site,out teacher))FillClassroom(site,teacher);
                Check(assigned,"public access restored");
                LocalView(1);Pose(home,342);yield return shot("ConnectionsGrid");
                Check(providers.Count>0&&!assigned,"utilities use shared contributors");
            }
            Close();
            int gas=Index(50,75),pump=Index(50,76),waste=Index(50,73);
            Pose(gas,66,36,49);view.RunEquipment(5);
            Check(view.Emitting>0&&view.Treating>0,"active stack and water aerators");
            yield return shot("ConnectionsPlant");
            tiles[gas].serviceCut=100;ApplyEdit(new Edit());view.RunEquipment(5);
            Check(view.Emitting==0,"closed gas plant stops emitting");
            Pose(Index(50,74),36,21,-73);hideUI=true;yield return shot("ConnectionsFire");hideUI=false;
            tiles[gas].serviceCut=0;tiles[Index(55,72)].refuse=12;ApplyEdit(new Edit());
            for(int j=0;j<8;j++){
                traffic.EnsureDay(FastRouteRevision);AdvanceCityDay();yield return null;
            }
            var w=sim.LastWaste;
            var runs=new List<Transit.CollectionRun>();Transit.Manifest(w.loads,runs);
            long collected=0;bool bounded=true,multiple=false;
            foreach(var run in runs){collected+=run.units;bounded&=run.units<=Transit.Payload&&run.units>0;multiple|=run.lots.Count>1;}
            Check(collected>0&&bounded&&multiple&&collected==w.Collected&&collected+w.backlog+w.overflow==w.opening+w.newWaste,"multi-stop loads plus remaining waste equal total demand");
            parkHistory[park].Count(wallet.Day,out int visits,out int returns,out int seats);
            Check(visits>0&&returns>0&&seats>0&&parkHistory[park].opened<wallet.Day&&p.score==Gardens.For(tiles).Get(tiles[park].garden).score,"week of park use separately tracked "+visits+" visits "+returns+" returns "+seats+" seated");
            parkHistory[twinLot].Count(wallet.Day,out int isolated,out _,out _);
            Check(isolated==0&&twin.score==p.score&&tiles[twinLot].gardenScore<tiles[park].gardenScore,"same design, lower benefit without reachable homes");
            InspectLot(twinLot);Pose(twinLot,112,56);yield return shot("ConnectionsBlocked");
            InspectLot(park);Pose(park,111,54);yield return shot("ConnectionsPark");
            InspectLot(waste);Pose(waste,105,37);yield return shot("ConnectionsWaste");
            Close();Reload(SaveState());
            parkHistory[park].Count(wallet.Day,out int restored,out _,out _);
            Check(restored==visits&&sim.LastWaste.Collected==collected,"persist visitor history and collection ledger");
            var disconnected=tiles[twinLot].gardenScore;
            for(int z=71;z<=75;z++)Put(58,z,Kind.Road);
            Put(57,71,Kind.Road);Put(56,71,Kind.Road);
            ApplyEdit(new Edit{street=true});
            for(int j=0;j<4;j++){traffic.EnsureDay(FastRouteRevision);AdvanceCityDay();}
            parkHistory[twinLot].Count(wallet.Day,out int reopened,out _,out _);
            Check(!tiles[twinLot].gardenShut&&reopened>0&&tiles[twinLot].gardenScore>disconnected,"street access restores visits and benefit "+reopened);
            int wheels=0;
            for(int f=0;f<ImportedFleet.Count;f++){
                view.streetLibrary.Fleet(f);
                float r=ImportedFleet.tireRadius[f];float gap=ImportedFleet.contactGap[f];
                if(r>=.16f&&r<=.68f&&gap>=0&&gap<.09f)wheels++;
                else Debug.Log($"Connections axle {f} radius {r} gap {gap}");
            }
            Check(wheels==ImportedFleet.Count,"wheel contact "+wheels+" of "+ImportedFleet.Count);
            var turn=new RoadMotion{pose=new StreetActor{Kind=StreetKind.Driver},progress=3};
            turn.Position(new List<Vector3>{Vector3.zero,Vector3.forward*4,new Vector3(4,0,4)},new List<float>{0,4,8});
            Check(turn.pose.Steering>.1f&&ImportedFleet.WheelState(0,3,false,turn.pose.Steering).w>-.9f,"route curvature reaches front wheels");
            var garage=Index(54,55);
            Put(54,55,Kind.Parking);tiles[garage].decks=2;ApplyEdit(new Edit());
            traffic.EnsureDay(FastRouteRevision);
            int car=0;
            foreach(var lot in traffic.Parking.lots.Values){
                foreach(var stay in lot.stays){
                    if(stay.Missed||stay.bay==null||!sim.TryResident(stay.home,stay.member,out var who))continue;
                    var parked=stay.Parked;int fleet=ImportedFleet.Select(parked);
                    if(fleet<0||!traffic.AtTime(who,(stay.departure+.001f)/60,FastRouteRevision,out var leaving)||
                        leaving.Parking!=ParkingPhase.Leaving||leaving.Id!=parked.Id||ImportedFleet.Select(leaving)!=fleet||
                        Vector3.Distance(leaving.Position,parked.Position)>.35f)continue;
                    if(!traffic.AtTime(who,(stay.Clear+.08f)/60,FastRouteRevision,out var moving)||
                        moving.Kind!=StreetKind.Driver||moving.Bay!=0||moving.Id!=parked.Id||ImportedFleet.Select(moving)!=fleet)continue;
                    car=who.Id;break;
                }
                if(car!=0)break;
            }
            Check(car!=0,"same driver and vehicle from parking bay to road "+car);
            var shop=tiles[Index(53,55)];shop.kind=Kind.Shops;shop.level=3;shop.power=true;shop.people=20;
            var lit=HarborView.WindowLight(shop,default);shop.power=false;
            Check(lit.a>HarborView.WindowLight(shop,default).a,"closed shop loses night occupancy");
            hideUI=true;clock=12;Pose(Index(53,55),43,23,145);yield return shot("ConnectionsDay");
            clock=22;yield return shot("ConnectionsNight");
            Pose(Index(53,55),155,23,145);yield return shot("ConnectionsFar");
            Debug.Log($"Connections finished {checks} checks, {failed} failures");
        }
    }
}
