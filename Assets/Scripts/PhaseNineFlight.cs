using System.Collections;
using UnityEngine;
using static Haven.Grid;
namespace Haven {
    public sealed partial class Mayor {
        IEnumerator PhaseNineFlight(System.Func<string,IEnumerator> photo){
            void Check(bool ok,string label)=>Debug.Log("Nine "+(ok?"PASS ":"FAIL ")+label);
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
            string path=Application.temporaryCachePath+"/phase9-test.tide";
            void Reload(){WriteSave(path,SnapshotNow());Begin(false,ReadSave(path));Close();SetSpeed(0);}
            if(Screen.width<=1280)largerText=true;
            Road();int balance=wallet.Money;
            void Follow(int start,int end){
                PickTool(2);design[2]=2;rowLots=followRoad=true;FixMetres(new Vector2Int(21,29));
                anchor=Index(start,59);hover=Index(end,59);Preview();
            }
            foreach(byte width in new byte[]{12,16,20}){
                for(int i=43;i<=65;i++)tiles[Index(i,58)].corridor=width;
                sim.Refresh();view.Changed(true);Follow(48,53);
                Check(frontParcels.Count>=3&&frontParcels.TrueForAll(p=>(p.ring[1]-p.ring[0]).magnitude==2100&&(p.ring[2]-p.ring[1]).magnitude==2900),"47 width "+width+" titles "+frontParcels.Count+" "+problem);
            }
            Pose(195,832,948);yield return photo("Nine47");
            for(int i=43;i<=53;i++)tiles[Index(i,58)].corridor=12;
            sim.Refresh();view.Changed(true);Follow(48,58);
            Check(frontParcels.Exists(p=>tiles[p.street].RoadWidth==12)&&frontParcels.Exists(p=>tiles[p.street].RoadWidth==20),"48 mixed "+frontParcels.Count+" "+problem);
            Pose(245,864,945);yield return photo("Nine48");
            if(frontParcels.Count>0&&problem==null){
                int bill=price;Commit();Check(balance-wallet.Money==bill,"48 purchase");UndoEdit();Check(balance==wallet.Money,"48 undo");
            }
            Road();Follow(49,54);holdNextRow=true;balance=wallet.Money;
            if(frontParcels.Count>=2){
                Commit();Check(reviewingRow&&MoveSeam(1),"49 seam "+rowError);
                Pose(170,830,947);yield return photo("Nine49");
                Check(wallet.Money==balance,"49 no charge");
                PaintAddress();FinishPlan(false);Check(reviewingRow&&wallet.Money==balance,"50 cancel");
                PaintAddress();plantTool=PlantChoice.Tree;
                int trees=0;
                for(int i=0;i<16;i+=2)for(int j=0;j<16;j+=2){
                    PaintCell(ref draftWings.site,i,j);
                    if(draftWings.site.At(i,j)==PlantChoice.Tree)trees++;
                }
                DisplayDesign();yield return photo("Nine50");
                Proposal(draft,out _,out string why);FinishPlan(true);
                Check(reviewingRow&&trees>0,"50 trees "+trees+" "+why);
                if(!reviewingRow)FinishPlan(false);
                int old=rowBill;StyleRow(true);StyleRow(false);Pose(141,822,947);
                yield return photo("Nine51");
                int title=reviewSites[0].address;var style=reviewTiles[0].style;
                Check(old==rowBill&&style.Valid,"51 fixed price "+rowError);
                ApplyRow();Check(wallet.Money==balance-rowBill,"49 final bill");
                if(!reviewingRow){Reload();Check(tiles[title].style.Key==style.Key,"51 saved style");}
            }else Check(false,"49 short row");
            rowLots=followRoad=false;
            Road();var box=new Footprint(50,59,3,3);int lot=box.Address;
            tiles[Index(46,59)]=new Tile{kind=Kind.Power,level=1};tiles[Index(47,59)]=new Tile{kind=Kind.Water,level=1};
            var shop=new Tile{kind=Kind.Clinic,level=1,design=3};
            var wings=WingPlan.From(shop);wings.site=new SiteGrid{floors=1,parkingAngle=1};
            for(int x=0;x<16;x++)for(int z=0;z<4;z++)wings.site[x,z]=SiteUse.Parking;
            shop.district.basement=true;shop.wings=wings;box.Place(tiles,lot,shop);
            for(int x=48;x<=61;x++)tiles[Index(x,57)]=new Tile{kind=Kind.Homes,level=2,design=2,people=18};
            sim.Refresh();for(int step=0;step<24;step++)sim.Step();
            view.Changed(true);yield return null;yield return null;
            InspectLot(lot);BeginRenovation();StartDesigner();paintSite=true;siteTool=SiteUse.Parking;Pose(145,820,957);
            var access=DraftAccess();pinnedBay=access.bays.FindIndex(bay=>bay.Accessible&&bay.drive.Last.y<0);
            Check(access.usable>0&&access.fromStreet!=null,"52 usable "+access.usable);
            yield return photo("Nine52");
            var savedPlan=draftWings;
            for(int x=0;x<16;x++)for(int z=0;z<4;z++)draftWings.site[x,z]=z<2?SiteUse.Grass:SiteUse.Parking;
            var blocked=DraftAccess();
            Check(blocked.usable<access.usable,"52 restricted access "+blocked.usable);
            draftWings=savedPlan;
            Check(DraftAccess().usable==access.usable,"52 restore access");
            var underground=tiles[lot];underground.district.basement=true;
            var lower=new ParkingLot(lot,underground,sim.Frontage(lot),DesignYaw);
            Check(lower.usable>0&&lower.bays.Exists(bay=>bay.Accessible&&bay.drive.Last.y<0),"52 basement route");
            var built=traffic.Parking.Lot(lot);
            Check(built!=null&&built.usable==access.usable,"52 preview matches built");
            Debug.Log("Nine scheduled stays "+built?.stays.Count);
            bool traced=false;
            if(built!=null)foreach(var visit in built.stays){
                if(!sim.TryResident(visit.home,visit.member,out var person))continue;
                bool Phase(float minute,ParkingPhase phase)=>traffic.AtTime(person,minute/60,FastRouteRevision,out var actor)&&actor.Parking==phase;
                if(!Phase(visit.arrival-.001f,ParkingPhase.Entering))continue;
                if(!Phase(visit.arrival+.001f,ParkingPhase.ToDoor)||!Phase(visit.departure+.001f,ParkingPhase.Leaving))continue;
                traced=true;break;
            }
            Check(traced,"52 driver arrival walk departure");
            Road();tiles[Index(46,59)]=new Tile{kind=Kind.Power,level=1};tiles[Index(47,59)]=new Tile{kind=Kind.Water,level=1};
            for(int x=48;x<=61;x++)tiles[Index(x,57)]=new Tile{kind=Kind.Homes,level=2,design=2,people=18};
            int school=Index(53,59),clinic=Index(56,59);
            tiles[school]=new Tile{kind=Kind.School,level=1,design=1,serviceCut=90};tiles[clinic]=new Tile{kind=Kind.Clinic,level=1,design=1};sim.Refresh();
            for(int day=0;day<96;day++){sim.Step();if(day%16==0)yield return null;}
            view.Changed(true);Pose(249,852,927);balance=wallet.Money;
            CompareAt(school);hover=Index(51,59);Preview();Commit();
            for(int day=0;day<85;day++){sim.Step();if(day%15==0)yield return null;}
            var trial=wallet.schoolTrial;
            Check(trial.queue!=null&&trial.days==30&&trial.help+trial.other+trial.waiting+trial.gone==trial.queue.Length,"53 queue "+trial.queue?.Length+" helped "+trial.help+" days "+trial.days);
            Open(Panel.Goals);reportTab=1;showJournal=resultsOpen=true;yield return photo("Nine53");
            PickTool(0);int a=Index(50,59),b=Index(51,59);
            tiles[a]=tiles[b]=tiles[school];tiles[a].serviceCut=100;tiles[b].serviceCut=40;tiles[school].serviceCut=0;sim.Refresh();
            Open(Panel.Budget);showDepartments=true;
            StageCut(Kind.School,20);pendingDepartment=Kind.Empty;Check(wallet.educationCut==0,"54 cancel");
            StageCut(Kind.School,20);yield return photo("Nine54");
            ConfirmCut();
            Check(Catalog.Funding(tiles[a])==0&&Catalog.Funding(tiles[b])==60&&Catalog.Funding(tiles[school])==80,"54 local limits");
            long sum=0;
            for(int day=0;day<30;day++){
                if(day==15){Reload();Check(wallet.spending.days==15&&wallet.schoolTrial.days==trial.days,"53 54 reports reload");}
                sim.Step();
                for(int j=0;j<sim.BuildingCount;j++){
                    var t=tiles[sim.BuildingId(j)];if(!t.mapped&&t.kind==Kind.School)sum+=Catalog.Upkeep(t);
                }
                if(day%10==0)yield return null;
            }
            Check(wallet.spending.days==30&&sum==wallet.spending.accrued,"54 accrued "+sum/30+" projected "+wallet.spending.projected);
            Open(Panel.Budget);showDepartments=true;yield return photo("Nine54Bill");
            StageCut(Kind.School,0);ConfirmCut();Check(Catalog.Funding(tiles[school])==100&&Catalog.Funding(tiles[b])==60,"54 restore");
            Debug.Log("Nine finished");
        }
    }
}
