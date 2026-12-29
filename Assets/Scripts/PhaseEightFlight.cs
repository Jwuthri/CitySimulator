using System.Collections;
using UnityEngine;
using static Haven.Grid;
namespace Haven {
    public sealed partial class Mayor {
        IEnumerator PhaseEightFlight(System.Func<string,IEnumerator> photo){
            void Check(bool ok,string label)=>Debug.Log("Eight "+(ok?"PASS ":"FAIL ")+label);
            void Pose(float range,float x=828,float z=944){
                goal=focus=new Vector3(x,0,z);tilt=goalTilt=55;angle=goalAngle=-16;distance=goalDistance=range;
                PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            void Road(){
                Begin(false);Close();SetSpeed(0);SetSun(10.5f);sim.Borrow();
                PickTool(1);anchor=Index(43,58);hover=Index(65,58);Preview();Commit();anchor=-1;PickTool(0);
            }
            string legacy=System.Environment.GetEnvironmentVariable("PHASE8_LEGACY");
            if(!string.IsNullOrEmpty(legacy)){
                try{Begin(false,ReadSave(legacy));Check(wallet.educationCut==0,"legacy funding");}
                catch(System.Exception e){Check(false,"legacy "+e.Message);}
            }
            string path=Application.temporaryCachePath+"/phase8-test.tide";
            void Reload(){WriteSave(path,SnapshotNow());Begin(false,ReadSave(path));Close();SetSpeed(0);}
            if(Screen.width<=1280)largerText=true;
            Road();int balance=wallet.Money;
            foreach(int k in new[]{2,8,14,12}){
                PickTool(k);placeDepot=k==12;hover=Index(51,59);Preview();
                Check(UsesShelf&&wallet.Money==balance,"39 shelf "+k);
                Pose(194);yield return photo("Eight39-"+k);
            }
            PickTool(12);placeDepot=true;ToggleServiceShape();
            var yard=CurveParcel.Rectangle(new Vector2Int(792,936),Vector2Int.right,Vector2Int.up,64,56,Index(51,58));
            yard.streetLot=false;yard.painted=true;yard.SurveyShape();yard.PrepareBrush();Curves.AttachShape(tiles,yard);
            yard.Assign(Index(51,60));BeginPlan(yard);FinishPlan(false);
            Check(corners.Count==4&&wallet.Money==balance,"39 cancel restores corners");
            Road();PickTool(2);freeShape=true;
            var neighbor=CurveParcel.Rectangle(new Vector2Int(856,936),Vector2Int.right,Vector2Int.up,40,40,Index(54,58));
            neighbor.streetLot=false;neighbor.ring[3].x-=1300;
            string issue=neighbor.SurveyShape();
            Check(issue==null&&Curves.AttachShape(tiles,neighbor),"40 neighbor "+issue);
            neighbor.Assign(Index(55,59));
            var model=new Tile{kind=Kind.Homes,level=1,design=1,rules=LotRules.Preset(1)};
            tiles[neighbor.address]=neighbor.Plan(model);ParcelBook.For(tiles).Add(tiles,neighbor);sim.Refresh();
            hover=Index(53,59);frontCursor=new Vector3(856.2f,0,936.2f);
            Check(Corner()==neighbor.ring[0],"40 shared endpoint");
            corners.Add(new Vector2Int(81600,93600));corners.Add(neighbor.ring[0]);
            hover=Index(53,60);frontCursor=new Vector3(849.6f,0,956);Preview();Pose(159,856,957);
            Check(snapName=="Property","40 edge "+snapName);yield return photo("Eight40");
            PickTool(2);rowLots=followRoad=true;design[2]=2;preferredSize[2]=default;
            anchor=Index(48,59);hover=Index(53,59);Preview();
            for(int x=49;x<=52&&!frontParcels.Exists(p=>!p.RectangleShape);x++){
                anchor=Index(x,59);Preview();
            }
            var fittedPlot=frontParcels.Find(p=>!p.RectangleShape);
            Check(fittedPlot!=null,"41 row "+frontParcels.Count+" "+problem);
            Pose(214,849,948);yield return photo("Eight41");
            if(fittedPlot!=null&&problem==null){
                balance=wallet.Money;int due=price;Commit();
                Check(wallet.Money==balance-due&&!fittedPlot.Overlaps(neighbor),"41 bill and title");
                Reload();Check(tiles[fittedPlot.address].parcel.Active,"41 reload");
            }
            rowLots=followRoad=false;
            Road();var box=new Footprint(50,59,3,3);int lot=box.Address;
            tiles[Index(46,59)]=new Tile{kind=Kind.Power,level=1};tiles[Index(47,59)]=new Tile{kind=Kind.Water,level=1};
            var shop=new Tile{kind=Kind.Clinic,level=1,design=3};
            var wings=WingPlan.From(shop);wings.site=new SiteGrid{floors=1,parkingAngle=1};
            for(int x=0;x<16;x++)for(int z=0;z<4;z++)wings.site[x,z]=SiteUse.Parking;
            shop.wings=wings;box.Place(tiles,lot,shop);
            for(int x=48;x<=61;x++)tiles[Index(x,57)]=new Tile{kind=Kind.Homes,level=2,design=2,people=18};
            sim.Refresh();for(int step=0;step<24;step++)sim.Step();
            view.Changed(true);yield return null;yield return null;
            InspectLot(lot);BeginRenovation();StartDesigner();paintSite=true;siteTool=SiteUse.Parking;Pose(145,820,957);
            var access=DraftAccess();
            Check(access.usable>0&&access.fromStreet!=null,"42 usable "+access.usable);
            yield return photo("Eight42");
            var savedPlan=draftWings;
            for(int x=0;x<16;x++)for(int z=0;z<4;z++)draftWings.site[x,z]=z<2?SiteUse.Grass:SiteUse.Parking;
            var blocked=DraftAccess();
            Check(blocked.usable<access.usable,"42 restricted access "+blocked.usable);
            draftWings=savedPlan;
            Check(DraftAccess().usable==access.usable,"42 restore access");
            var underground=tiles[lot];underground.district.basement=true;
            var lower=new ParkingLot(lot,underground,sim.Frontage(lot),DesignYaw);
            Check(lower.usable>0&&lower.bays.Exists(bay=>bay.Accessible&&bay.drive.Last.y<0),"42 basement route");
            var built=traffic.Parking.Lot(lot);
            Check(built!=null&&built.usable==access.usable,"42 preview matches built");
            Debug.Log("Eight scheduled stays "+built?.stays.Count);
            bool traced=false;
            if(built!=null)foreach(var visit in built.stays){
                if(!sim.TryResident(visit.home,visit.member,out var person))continue;
                bool Phase(float minute,ParkingPhase phase)=>traffic.AtTime(person,minute/60,FastRouteRevision,out var actor)&&actor.Parking==phase;
                if(!Phase(visit.arrival-.001f,ParkingPhase.Entering))continue;
                if(!Phase(visit.arrival+.001f,ParkingPhase.ToDoor)||!Phase(visit.departure+.001f,ParkingPhase.Leaving))continue;
                traced=true;break;
            }
            Check(traced,"42 driver arrival walk departure");
            Road();tiles[Index(46,59)]=new Tile{kind=Kind.Power,level=1};tiles[Index(47,59)]=new Tile{kind=Kind.Water,level=1};
            for(int x=48;x<=61;x++)tiles[Index(x,57)]=new Tile{kind=Kind.Homes,level=2,design=2,people=18};
            int school=Index(53,59),clinic=Index(56,59);
            tiles[school]=new Tile{kind=Kind.School,level=1,design=1,serviceCut=90};tiles[clinic]=new Tile{kind=Kind.Clinic,level=1,design=1};sim.Refresh();
            for(int day=0;day<96;day++){sim.Step();if(day%16==0)yield return null;}
            view.Changed(true);Pose(249,852,927);balance=wallet.Money;
            foreach(int source in new[]{school,clinic}){
                CompareAt(source);hover=Index(51,59);Preview();yield return photo(source==school?"Eight43":"Eight43Clinic");
                Check(wallet.Money==balance&&problem==null&&pinnedFacility==source&&queueKey.source==source,"43 compare "+source+" "+catchment+" "+problem);
                Check(sim.QueueReach(source,Choice(),hover,0,480).reachable==0,"43 disconnected");
            }
            PickTool(0);int a=Index(50,59),b=Index(51,59);
            tiles[a]=tiles[b]=tiles[school];tiles[a].serviceCut=100;tiles[b].serviceCut=40;tiles[school].serviceCut=0;
            wallet.educationCut=20;sim.Refresh();
            Check(Catalog.Funding(tiles[a])==0&&Catalog.Funding(tiles[b])==60&&Catalog.Funding(tiles[school])==80,"44 0 60 80");
            Open(Panel.Budget);showDepartments=true;yield return photo("Eight44");
            Reload();Check(wallet.educationCut==20&&Catalog.Funding(tiles[school])==80,"44 reload");
            wallet.educationCut=0;sim.Refresh();
            Check(Catalog.Funding(tiles[a])==0&&Catalog.Funding(tiles[b])==60&&Catalog.Funding(tiles[school])==100,"44 restore");
            Check(sim.TryScheduled(0,out var citizen,out _),"45 occupied home");
            if(citizen.Id>0){
                var parts=sim.MoodAt(citizen.Home,out int score);
                Check(Mathf.Clamp(parts.Total,0,100)==score&&citizen.LocalMood<=score,"45 score "+parts.Total+" "+score+" "+citizen.LocalMood);
                Open(Panel.Person);personId=citizen.Id;explainMood=true;Pose(207,850,931);yield return photo("Eight45");
            }
            Begin(true);Close();SetSpeed(0);Open(Panel.City);citySettings=true;
            float time=localTime;int day0=wallet.Day;balance=wallet.Money;
            foreach(int hour in new[]{6,12,18}){SetSun(hour);yield return photo("Eight46-"+hour);}
            Check(localTime==time&&wallet.Money==balance&&wallet.Day==day0,"46 time and balance");
            Close();Reload();Check(!cycle&&clock==18,"46 fixed sunlight reload");
            AdvanceCityDay();Check(wallet.Day>day0&&clock==18,"46 calendar advances with fixed sun");
            cycle=true;yield return null;yield return null;Check(Mathf.Abs(clock-localTime)<.01f,"46 follow");
            Debug.Log("Eight finished");
        }
    }
}
