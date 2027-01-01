using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Transit
    {
        // Run the same heavy-vehicle controller used by visible traffic
        // against a stationary lead car, then open the lane and finish.
        internal static bool RemovalTrial(){
            var a=new LoadingPlace{road=1,pos=new Vector3(0,.075f,-4.8f),heading=Vector3.right};
            var b=new LoadingPlace{road=6,pos=new Vector3(96,.075f,-4.8f),heading=Vector3.right};
            var road=new List<Vector3>{new(0,.075f,-1.74f),new(48,.075f,-1.74f),new(96,.075f,-1.74f)};
            var trip=new ThroughTraffic.Trip();
            if(!JoinStreet(trip,road,a,b)||trip.length<=96||trip.points[0]!=a.pos||trip.points[^1]!=b.pos)return false;
            var index=new TrafficProximity();
            var junctions=new JunctionNetwork();
            var driver=trip.motion;
            var move=new MovingDay{resident=73,day=7,origin=a.pos,destination=b.pos};
            driver.Start(junctions,trip.points,trip.meters,Van(move),0);
            driver.Position(trip.points,trip.meters);
            if(!driver.Enter(index,trip.points,trip.meters))return false;
            var lead=new StreetActor{Kind=StreetKind.Driver,Model=2,Position=new Vector3(39,.075f,-1.74f),Forward=Vector3.right,Id=223};
            for(int i=0;i<620;i++){
                float prior=driver.progress;
                index.Clear();
                if(i<200)index.Add(lead,0);
                driver.Advance(junctions,index,trip.points,trip.meters,.1f,i*.1f,5,trip.length);
                if(driver.progress<prior||driver.progress>prior+.55f||driver.pose.Id!=move.Key)return false;
                if(i==199&&(driver.progress<24||driver.progress>34.5f||driver.speed>.2f))return false;
            }
            if((driver.pose.Position-b.pos).sqrMagnitude>.02f)return false;
            b.road=a.road;b.pos=new Vector3(0,.075f,2.2f);b.heading=Vector3.left;
            if(!JoinStreet(trip,road,a,b)||trip.length<=7||trip.points[^1]!=b.pos)return false;
            b.road=99;
            return !JoinStreet(trip,new List<Vector3>(),a,b);
        }

        internal bool LocateMovingVan(int key,out StreetActor van){
            van=new StreetActor{Id=key};
            return FindRemoval(ref van)&&van.Activity==StreetActivity.MovingVan;
        }
    }

    public sealed partial class Mayor
    {
        // A disposable starter. Exercise the normal lease transaction before
        // advancing the presentation clock to tomorrow's two service windows.
        IEnumerator TurnoverFlight(){
            Close();SetSpeed(0);cycle=false;noticeEnd=0;
            yield return null;
            int failures=0;
            void Check(bool ok,string what){
                if(!ok){failures++;Debug.LogError("Turnover failed "+what);}
            }
            Check(Transit.TerraceOpening(0,0,0)==1&&Transit.TerraceOpening(1,0,0)==0&&
                Transit.TerraceOpening(0,.9f,0)==0&&Transit.TerraceOpening(0,0,.3f)==0,"terrace opening");
            Check(Transit.ShelterStep(Vector3.right,Vector3.right,.8f)>0&&
                Transit.ShelterStep(Vector3.right,Vector3.right,0)==0,"rain shelter");
            Check(Transit.MarketWindow(4,700)<0&&Transit.MarketWindow(5,690)==690&&
                Transit.MarketWindow(6,840)<0&&Transit.MarketWindow(6,1120)==1050&&
                Transit.MarketWindow(6,1200)<0,"weekend service intervals");
            Check(Transit.StationFile(1,0,true)==0&&Transit.StationFile(2,15,true)==0&&
                Transit.StationFile(2,3,true)>Transit.StationFile(2,3,false),"station passenger spread");
            var pavement=new Tile{kind=Kind.Road,age=119};
            int wear=HarborView.SurfaceWear(pavement);
            pavement.busMask=1;pavement.traffic=70;pavement.junction=4;
            Check(HarborView.SurfaceWear(pavement)>wear,"bus and braking wear");
            pavement.age=0;Check(HarborView.SurfaceWear(pavement)==0,"new asphalt");
            var repaired=new Tile{kind=Kind.Homes,age=2600,level=2};
            repaired.condition.work=1;repaired.condition.daysLeft=1;
            Viability.Advance(ref repaired,65);
            Check(repaired.condition.repaired&&repaired.condition.Exposure(repaired.age)==0,"repair reset");
            for(int j=0;j<720;j++){repaired.age++;Viability.Advance(ref repaired,65);}
            Check(repaired.condition.Exposure(repaired.age)==24,"finish ages again");
            Check(Transit.RemovalTrial(),"lane queue, release, same street and disconnected route");
            var job=new Tile{kind=Kind.Homes,level=1};
            job.condition.work=1;job.condition.daysLeft=Viability.RepairDays(0);
            Check(Transit.RenewalProgress(job)==0,"repair begins");
            job.condition.daysLeft=3;
            Check(Transit.RenewalProgress(job)>.6f,"finishing work");
            var report=new Operations{Home=1,Opened=18};
            Check(Transit.ShopChange(report,17)==0&&Transit.ShopChange(report,18)==1&&
                Transit.ShopChange(report,24)==1&&Transit.ShopChange(report,25)==0,"opening week");
            report.Move=FirmMove.Reopened;report.MoveDay=32;
            Check(Transit.ShopChange(report,33)==1,"reopening");
            report.ClosedUntil=42;
            Check(Transit.ShopChange(report,33)==-1,"vacancy");
            var snapshot=new CityState();
            var batch=new List<MovingDay>();
            for(int i=0;i<CityState.RemovalLimit;i++)batch.Add(new MovingDay{resident=i,day=2});
            snapshot.PublishMoves(batch,1);
            var old=snapshot.Removals;
            snapshot.PublishMoves(new List<MovingDay>{new MovingDay{resident=777,day=3}},2);
            Check(snapshot.Removals.Length==CityState.RemovalLimit&&old[0].resident==0&&
                snapshot.Removals[0].resident==777,"bounded immutable schedule");
            var revised=new CityState();
            revised.PublishMoves(new List<MovingDay>{new MovingDay{resident=8,day=3,from=1,to=2}},2);
            var first=revised.Removals;
            revised.PublishMoves(new List<MovingDay>{new MovingDay{resident=8,day=3,from=2,to=3}},2);
            Check(revised.Removals.Length==1&&revised.Removals[0].from==1&&revised.Removals[0].to==3&&
                first[0].to==2,"one truck after changing lease");
            revised.PublishMoves(new List<MovingDay>{new MovingDay{resident=8,day=3,from=3,to=1}},2);
            Check(revised.Removals.Length==0,"return to origin before pickup");
            float there=Transit.CarryProgress(.08f,8,out bool outbound);
            float back=Transit.CarryProgress(.24f,8,out bool returning);
            Check(there>0&&there<1&&back>0&&back<1&&outbound&&!returning,"load cycle");
            bool Serviceable(int lot){
                if(lot<0||tiles[lot].kind!=Kind.Homes||tiles[lot].level==0||tiles[lot].build>0)return false;
                int road=sim.Frontage(lot);
                return road>=0&&traffic.Parking.CanStopAlongside(road);
            }
            bool longMove=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-longMoveQA")>=0;
            var offers=new MoveOffer[96];
            int people=sim.Stats.Population;
            bool moved=false;
            for(int i=0;i<people&&!moved;i++){
                if(!sim.TryScheduled(i,out var c,out _)||!Serviceable(c.Home))continue;
                int n=sim.FindVacancies(c.Id,offers,true);
                for(int j=0;j<n;j++){
                    if(!Serviceable(offers[j].Destination))continue;
                    if(longMove){
                        int source=sim.Frontage(c.Home),target=sim.Frontage(offers[j].Destination);
                        if((Curves.Center(tiles,source)-Curves.Center(tiles,target)).sqrMagnitude<64*64)continue;
                        if(!BuildRemovalRoute(source,target,new List<Vector3>()))continue;
                    }
                    if(!sim.Relocate(c.Id,offers[j]))continue;
                    moved=true;break;
                }
            }
            Check(moved&&sim.State.Removals?.Length>0,"starter relocation");
            if(moved&&sim.State.Removals?.Length>0){
                var move=sim.State.Removals[0];
                Check(move.day==sim.State.Day+1&&people==sim.Stats.Population,"lease and day");
                Check(move.Stop(move.day-1,move.Start)==0&&move.Stop(move.day,move.Start)==-1&&
                    move.Stop(move.day,move.Start+MovingDay.Duration)==0&&move.Stop(move.day,move.Arrival)==1&&
                    move.Stop(move.day,move.Arrival+MovingDay.Duration)==0,"stop intervals");
                float firstMetres=move.Progress(move.Departure+1f/60,out float firstRate);
                float lastMetres=move.Progress(move.Arrival-1f/60,out float lastRate);
                float middle=move.Progress((move.Departure+move.Arrival)*.5f,out float cruise);
                Check(Abs(middle-.5f)<.0001f&&firstMetres>0&&Abs(firstMetres+lastMetres-1)<.0001f&&
                    firstRate<cruise&&lastRate<cruise&&move.Fraction(move.Departure)==0&&
                    move.Fraction(move.Arrival)==1,"smooth curb departure and arrival");
                sim.State.Day=move.day;
                var end=new WaitForEndOfFrame();
                foreach(int sign in new[]{-1,2,1,0}){
                    if(sign==2){
                        float travelled=-1;
                        foreach(float fraction in new[]{.04f,.17f,.5f,.85f,.96f}){
                            localTime=clock=Lerp(move.Departure,move.Arrival,fraction)/60;
                            for(int k=0;k<8;k++)yield return end;
                            if(!traffic.LocateMovingVan(move.Key,out var van)){
                                Check(false,"missing moving van at "+fraction);continue;
                            }
                            Check(van.RouteMeter>travelled&&van.DoorFraction==0&&van.Id==move.Key&&
                                van.FreightFrom==move.from&&van.FreightTo==move.to,"forward progress, same lease and closed doors");
                            travelled=van.RouteMeter;
                            focus=goal=van.Position+Vector3.up*1.3f;
                            angle=goalAngle=Atan2(van.Forward.x,van.Forward.z)*Rad2Deg-32;
                            tilt=goalTilt=19;distance=goalDistance=15;
                            PlaceCamera();
                            for(int k=0;k<15;k++)yield return end;
                            int visible=0;
                            for(int k=0;k<traffic.Street.Count;k++)
                                if(traffic.Street.Items[k].Id==move.Key)visible++;
                            Check(visible==1,"one moving truck");
                            Debug.Log($"Turnover journey {fraction:F2} metres {travelled:F1} tile {van.Tile} id {van.Id}");
                            if(fraction==.5f){
                                var shot=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                                CaptureFrame(shot);
                                File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Application.consoleLogPath),"MoveJourney.png"),shot.EncodeToPNG());
                                Destroy(shot);
                            }
                        }
                        continue;
                    }
                    int lot=sign<0?move.from:move.to;
                    int road=sim.Frontage(lot);
                    Vector3 lane=Curves.Center(tiles,road);
                    var door=sim.Geometry.Doorstep(lot,road);
                    var v=door-lane;
                    focus=goal=Vector3.Lerp(lane,door,.52f)+Vector3.up*1.32f;
                    angle=goalAngle=Atan2(v.x,v.z)*Rad2Deg+39;
                    tilt=goalTilt=17;distance=goalDistance=13;
                    localTime=clock=((sign<0?move.Start:move.Arrival)+(sign==0?19f:.086f))/60;
                    PlaceCamera();
                    for(int frame=0;frame<55;frame++)yield return end;
                    Debug.Log($"Turnover stop {move.Stop(sim.State.Day,traffic.CurbMinute)} time {traffic.CurbMinute:F4} prepared {traffic.PreparedStops} draft {traffic.Draft} level {tiles[lot].level} door {door} road {lane} camera {cam.transform.position}");
                    int carriers=0,vans=0;
                    for(int k=0;k<traffic.Street.Count;k++){
                        var actor=traffic.Street.Items[k];
                        if(actor.Activity!=StreetActivity.Removal)continue;
                        if(actor.Person)carriers++;else vans++;
                        Check(actor.Tile==lot&&actor.Returning==(sign<0),"correct address and direction");
                    }
                    Debug.Log($"Turnover {city} {sign} lot {lot} road {road} day {sim.State.Day} hour {localTime:F3} vans {vans} crew {carriers} lane stops {traffic.LaneStops}");
                    Check(sign==0?vans==0&&carriers==0:vans==1&&carriers==1,"visible crew "+sign);
                    var pic=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                    CaptureFrame(pic);
                    File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Application.consoleLogPath),
                        sign<0?"MoveOut.png":sign>0?"MoveIn.png":"Cleared.png"),pic.EncodeToPNG());
                    Destroy(pic);
                }
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-weekendQA")>=0){
                // Inspect real shops on a Saturday timetable. Never inject a
                // worker or a bay if the player would not have had one.
                Begin(true);Close();SetSpeed(0);cycle=false;hideUI=true;
                for(int i=0;i<7&&sim.State.Day%7!=5;i++)AdvanceCityDay();
                var frameEnd=new WaitForEndOfFrame();
                yield return frameEnd;
                Check(sim.State.Day%7==5,"settled Saturday roster");
                bool captured=false;
                int probes=0,shops=0,open=0,trade=0,direct=0;
                int served=-1;
                foreach(float time in new[]{12.4f,18.2f,11.7f,13.6f,17.7f,19.25f}){
                    if(captured)break;
                    localTime=clock=time;
                    for(int j=0;j<sim.BuildingCount&&!captured;j++){
                        int lot=sim.BuildingId(j);
                        var t=tiles[lot];
                        if(t.kind!=Kind.Shops||t.level<=0||t.build!=0||t.mapped||t.lotParent!=0)continue;
                        shops++;
                        var firm=sim.Report(lot);
                        if(firm.Home==0||Transit.Shutter(t,firm,time)>.12f)continue;
                        open++;
                        if(!Transit.MarketTrade(lot,t,firm))continue;
                        trade++;
                        if(!traffic.MarketBay(lot,time<15?690:1050,out int road,out var p,out var f,out _))continue;
                        if(road==sim.Frontage(lot))direct++;
                        probes++;
                        focus=goal=p+Vector3.up*1.14f;
                        angle=goalAngle=Atan2(f.x,f.z)*Rad2Deg-126;
                        tilt=goalTilt=15;distance=goalDistance=7.1f;noticeEnd=0;
                        PlaceCamera();
                        for(int n=0;n<7;n++)yield return frameEnd;
                        for(int n=0;n<traffic.Street.Count;n++){
                            var truck=traffic.Street.Items[n];
                            if(truck.Activity!=StreetActivity.FoodTruck||truck.VisitLot!=lot)continue;
                            int staff=0;
                            for(int u=0;u<traffic.Street.Count;u++){
                                var a=traffic.Street.Items[u];
                                if(a.Activity!=StreetActivity.Serving||a.VisitLot!=lot||a.Id<=0||
                                   (a.Position-truck.Position).sqrMagnitude>9)continue;
                                if(sim.TryCitizen(a.Id,out var worker)&&worker.Work==lot&&worker.Working((int)(time*60))){
                                    int copies=0;
                                    for(int v=0;v<traffic.Street.Count;v++)if(traffic.Street.Items[v].Id==a.Id)copies++;
                                    Check(copies==1,"one instance of the scheduled vendor");
                                    staff++;
                                }
                            }
                            Debug.Log($"Weekend service lot {lot}, workers {staff} at {time}");
                            if(staff==0)continue;
                            var shot=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                            CaptureFrame(shot);
                            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Application.consoleLogPath),"Weekend.png"),shot.EncodeToPNG());
                            Destroy(shot);captured=true;served=truck.Id;break;
                        }
                    }
                }
                Debug.Log($"Weekend staffed truck {captured} from {probes} open shop bays, direct {direct}, trade {trade}, open {open}, shops {shops}, rain {traffic.Rain}, snow {traffic.Snow}");
                Check(captured,"staffed weekend service");
                if(captured){
                    localTime=clock=20.05f;
                    for(int n=0;n<8;n++)yield return frameEnd;
                    bool gone=true;
                    for(int n=0;n<traffic.Street.Count;n++)if(traffic.Street.Items[n].Id==served)gone=false;
                    Check(gone,"food truck leaves at the end of service");
                    Debug.Log("Weekend curb cleared "+gone);
                }
            }
            Debug.Log($"Turnover finished {failures} failures");
            Application.Quit(failures==0?0:1);
        }
    }
}
