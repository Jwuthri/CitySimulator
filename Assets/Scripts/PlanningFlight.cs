using System;
using System.Collections;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        static void PromiseTrials(Action<bool,string> verify){
            const int size=16,home=7*size+8;
            for(int trial=0;trial<4;trial++){
                var cells=new Tile[size*size];
                for(int j=3;j<13;j++)cells[8*size+j].kind=Kind.Road;
                for(int j=-1;j<=1;j++)cells[home+j]=new Tile{kind=Kind.Homes,mapped=true,level=4,people=12};
                using var town=new CitySim(cells,size);
                for(int i=0;i<3;i++)town.Step();
                var ledger=town.State;
                int initial=ledger.Money;
                bool street=trial!=1;
                verify(ledger.letter.issue==LetterTopic.Park&&town.MakePromise(street)&&
                    ledger.Money==initial-(street?300:100)&&!town.MakePromise(false),"stake charged once "+trial);
                var saved=JsonUtility.FromJson<ResidentLetter>(JsonUtility.ToJson(ledger.letter));
                verify(saved.Pledged&&saved.due==ledger.Day+(street?45:30)&&saved.otherB==ledger.letter.otherB,"saved deadline "+trial);
                if(trial==2){
                    for(int j=0;j<45;j++)town.Step();
                    verify(ledger.promisesLost==1&&ledger.promiseChange==-300&&!town.MakePromise(true),"missed deadline");
                    continue;
                }
                if(trial==3){
                    verify(!town.PassLetter(),"committed request cannot be dismissed");
                    ledger.letter.author=int.MaxValue;town.Step();
                    verify(ledger.promisesLost==1&&ledger.letter.author==0,"writer gone");continue;
                }
                cells[home-2]=new Tile{kind=Kind.Park,level=1};town.Refresh();
                for(int i=0;i<4;i++)town.Step();
                verify(ledger.letter.clearDays==4,"four days covered "+trial);
                cells[home-2]=default;town.Refresh();town.Step();
                verify(ledger.letter.clearDays==0,"outage resets progress "+trial);
                cells[home-2]=new Tile{kind=Kind.Park,level=1};town.Refresh();
                for(int i=0;i<8;i++)town.Step();
                verify(ledger.promisesKept==1&&ledger.promiseChange==(street?650:220)&&ledger.lettersResolved==1,"one payout "+trial);
                if(trial==0){
                    for(int i=-1;i<=1;i++){
                        ref var t=ref cells[home+i];
                        t.mapped=false;t.distress=12;t.coverage.y=0;t.income=3;
                    }
                    int chance=town.TheftChance(home,out _,out var neglected);
                    verify(chance>0&&neglected==3,"cluster of neglected homes");
                    cells[home].coverage.y=Catalog.ServiceDemand(cells[home],Kind.Police);
                    verify(town.TheftChance(home,out _,out _)==0,"police coverage protects street");
                }
            }
        }

        // Runs in the isolated diagnostic city. Use the actual placement,
        // inspection and undo paths, including synthetic IMGUI clicks.
        IEnumerator PlanningFlight(Func<string,IEnumerator> photo){
            void Check(bool ok,string name){
                if(!ok)Debug.LogError("Planning failed "+name);
                else Debug.Log("Planning passed "+name);
            }
            void Pose(int address,float pitch,float range){
                focus=goal=Pos(address%N,address/N)+Vector3.up*4;
                tilt=goalTilt=pitch;angle=goalAngle=-21;distance=goalDistance=range;
                PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            Close();SetSpeed(0);cycle=false;clock=10.5f;localTime=7.92f;
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-compactHomesQA")>=0){
                PickTool(0);
                for(int resident=0;sim.TryScheduled(resident,out var worker,out var member);resident++){
                    if(worker.Work<0||worker.Salary<=0)continue;
                    ShowPerson(worker.Home,member);break;
                }
                Check(panel==Panel.Person,"resident record");
                yield return photo("StreetResident");
                Begin(false);Close();SetSpeed(0);PickTool(1);design[1]=0;
                anchor=Index(43,58);hover=Index(61,58);Commit();anchor=-1;
                PickTool(2);preferredSize[2]=default;design[2]=1;lotSettings[2]=LotRules.Preset(1);
                rowLots=followRoad=true;paintLots=false;
                anchor=Index(46,59);hover=Index(53,59);
                clock=localTime=10.5f;view.zoneBuildings=true;
                foreach(bool large in new[]{true,false}){
                    largePlots[2]=large;Preview();Pose(Index(50,59),50,126);
                    var ids=new System.Collections.Generic.HashSet<int>();
                    int frontageMetres=0;
                    foreach(var lot in frontParcels){ids.Add(lot.address);frontageMetres+=lot.FrontMetres;}
                    Debug.Log($"Home survey {large} {ids.Count} lots, {frontageMetres} m, {problem} {frontageStop}");
                    Check(problem==null&&ids.Count==frontParcels.Count&&frontageMetres==128,"continuous row with unique addresses");
                    if(!large)Check(ids.Count>=11&&frontParcels.Exists(p=>p.FrontMetres<12),"narrow houses");
                    yield return photo(large?"FullSizeStreet":"CompactStreet");
                }
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"-livedStreetQA")>=0){
                    var homes=frontParcels.ToArray();
                    Commit();anchor=-1;PickTool(0);Close();
                    Check(homes.Length==13&&ParcelBook.For(tiles).sites.Count==homes.Length,"same street purchased");
                    // Connect a small service and employment centre off the end of the street.
                    tiles[Index(42,58)]=new Tile{kind=Kind.Power,level=1};
                    tiles[Index(43,57)]=new Tile{kind=Kind.Water,level=1};
                    // A small initial labor pool must staff the depot as well as the utilities.
                    int depot=Index(49,57);
                    tiles[depot]=new Tile{kind=Kind.Waste,level=1};
                    tiles[Index(57,57)]=new Tile{kind=Kind.Shops,level=1,design=1};
                    sim.Refresh();
                    int occupied=0,people=0;
                    for(int d=0;d<120;d++){
                        sim.Step();occupied=people=0;
                        foreach(var h in homes){
                            var t=tiles[h.address];
                            if(t.level>0&&t.build==0&&t.people>0){occupied++;people+=t.people;}
                        }
                        if(d>=35&&occupied==homes.Length)break;
                        if(d%10==0)yield return null;
                    }
                    Debug.Log($"Lived street day {wallet.Day}, {occupied}/{homes.Length} occupied, {people} residents");
                    foreach(var h in homes){
                        var t=tiles[h.address];
                        Debug.Log($"Home {h.address} at {h.fit.Center}, {h.FrontMetres}m, level {t.level}, build {t.build}, people {t.people}, water {t.water}, power {t.power}, shell {h.Envelope(t)!=null}");
                    }
                    Check(occupied>=10&&people>0,"occupied homes");
                    passengers.Plan(FastRouteRevision);traffic.Refresh();view.Changed();
                    hideUI=true;skyMode=0;cycle=false;clock=localTime=15.75f;
                    void Look(float x,float z,float y,float yaw,float pitch,float range){
                        focus=goal=Pos(50,58)+new Vector3(x,y,z);
                        tilt=goalTilt=pitch;angle=goalAngle=yaw;distance=goalDistance=range;
                        PlaceCamera();view.Rebuild(true);noticeEnd=0;
                    }
                    Look(-8,16,4,-21,50,126);yield return photo("LivedRow");
                    Look(6,12,3,-29,16,34);yield return photo("LivedFront");
                    Look(6,23,1,153,41,35);yield return photo("LivedGardens");
                    Look(-34,14,3,25,22,38);yield return photo("LivedWest");
                    Look(-32,22,1,204,45,33);yield return photo("LivedWestGarden");
                    hideUI=false;
                    Debug.Log($"Promise offer {wallet.letter.signature} {wallet.letter.issue} {wallet.letter.author}");
                    OpenCharter(1);yield return photo("StreetPledge");
                    Close();
                    if(sim.MakePromise(true)){
                        Look(-8,16,4,-21,50,126);
                        yield return photo("StreetTargets");
                        OpenCharter(1);yield return photo("StreetAccepted");Close();
                    }
                    int garages=0;
                    foreach(var h in homes)if(tiles[h.address].garageArea>0)garages++;
                    Debug.Log($"Street garages {garages}/{homes.Length}");
                    Check(garages<=2,"narrow frontage kept for living space");
                    int watched=homes[8].address;
                    void Weeks(int days){
                        for(int j=0;j<days;j++){
                            sim.Step();
                            var b=tiles[watched];
                            if(wallet.Day%7==0){
                                int residents=0;
                                foreach(var h in homes)residents+=tiles[h.address].people;
                                Debug.Log($"Block day {wallet.Day}, score {b.blockWeeks}, cause {b.blockCause}, value {b.value}, mood {b.mood}, park {b.park}, waste {b.refuse}, power {b.power}, street residents {residents}, crew {tiles[depot].jobs}, coverage {b.coverage.x}");
                            }
                        }
                        passengers.Plan(FastRouteRevision);traffic.Refresh();view.Changed();
                        Look(6,12,3,-29,16,34);
                    }
                    hideUI=true;
                    Debug.Log($"Initial score {tiles[watched].blockWeeks}, crew {tiles[depot].jobs}, backlog {tiles[watched].refuse}");
                    Check(tiles[watched].blockWeeks==0,"healthy baseline");
                    tiles[Index(42,58)]=default;sim.Refresh();
                    Weeks(21);
                    Check(tiles[watched].blockWeeks==-3,"sustained decline");
                    yield return photo("BlockDecline");
                    tiles[Index(42,58)]=new Tile{kind=Kind.Power,level=1};
                    sim.Refresh();
                    Weeks(14);
                    Check(tiles[watched].blockWeeks<0&&tiles[watched].blockWeeks>-3,"gradual recovery");
                    yield return photo("BlockRepair");
                    Weeks(14);
                    Check(tiles[watched].blockWeeks==0&&!tiles[watched].park,"utility repair alone stabilizes the block");
                    tiles[Index(50,57)]=new Tile{kind=Kind.Park,level=1};
                    sim.Refresh();
                    Weeks(21);
                    Check(tiles[watched].blockWeeks==3,"thriving after investment");
                    var restored=JsonUtility.FromJson<Tile>(JsonUtility.ToJson(tiles[watched]));
                    Check(restored.blockWeeks==3&&restored.blockCause==5,"block score survives tile serialization");
                    sim.Refresh();Check(tiles[watched].blockWeeks==3,"inspection does not advance the block");
                    yield return photo("BlockRenewed");
                    hideUI=false;InspectLot(watched);addressTab=0;
                    yield return photo("BlockReport");Close();
                    tiles[depot]=default;sim.Refresh();Weeks(14);
                    int fee=BlockPickup(watched),budget=wallet.Money;
                    Check(fee>0&&tiles[watched].blockCause==2,"missed pickups spread to neighboring homes");
                    InspectLot(watched);yield return photo("BlockCleanup");Close();
                    Check(OrderPickup(watched,fee)&&wallet.Money==budget-fee&&tiles[watched].refuse==0&&
                          !OrderPickup(watched,fee),"one cleanup fee and no duplicate payment");
                    sim.Step();
                    Check(tiles[watched].refuse>0,"cleanup does not replace regular service");
                    PromiseTrials(Check);
                    Debug.Log("Planning finished");yield break;
                }
                PickTool(1);design[1]=0;
                anchor=Index(50,54);hover=Index(50,57);Commit();anchor=-1;
                int junction=Index(50,58);
                Check(Junction.Rule(tiles[junction].junction,2)==RoadSign.Stop&&
                      Junction.Rule(tiles[junction].junction,1)==RoadSign.Priority,"side street stops");
                UndoEdit();
                Check(tiles[junction].junction==0&&tiles[Index(50,57)].kind!=Kind.Road,"undo restores through street");
                Debug.Log("Planning finished");yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-parcelToolsQA")>=0){
                yield return ParcelToolsFlight(photo,Check);yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-surveyDotsQA")>=0){
                yield return SurveyDotFlight(photo,Check);yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-zoneDockQA")>=0){
                yield return ZoneDockFlight(photo,Check);yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-parcelDragQA")>=0){
                yield return ParcelDragFlight(photo,Check);yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-lowRiseQA")>=0){
                yield return LowRiseFlight(photo,Check);yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-zoningQA")>=0){
                PickTool(2);rowLots=followRoad=true;paintLots=false;
                lotSettings[2]=LotRules.Preset(1);design[2]=1;preferredSize[2]=default;
                anchor=Index(44,47);hover=Index(37,48);Preview();
                Pose(Index(43,48),49,188);
                Check(quote.sites>1&&quote.area==frontArea&&problem==null,"bend survey");
                yield return photo("SurveyBend");
                Begin(false);Close();SetSpeed(0);PickTool(1);design[1]=0;
                anchor=Index(43,58);hover=Index(61,58);Commit();anchor=-1;
                PickTool(3);design[3]=1;lotSettings[3]=LotRules.Preset(1);
                rowLots=followRoad=paintLots=false;FixMetres(new Vector2Int(28,36));
                hover=Index(50,59);Preview();Pose(Index(51,59),44,104);
                clock=localTime=21.5f;
                yield return photo("ZoningNight");
                Check(guideMode==3&&guideRibbon.vertexCount>0&&frontArea==28*36,"night markers and dimensions");
                PickTool(2);preferredSize[2]=default;design[2]=2;lotSettings[2]=LotRules.Preset(2);
                rowLots=followRoad=true;anchor=Index(46,59);hover=Index(53,59);
                clock=localTime=10.5f;Preview();Pose(Index(52,59),38,205);
                int sites=quote.sites,area=quote.area,total=price,funds=wallet.Money;
                Check(problem==null&&sites>1&&area>0&&total>0,"row quote");
                yield return photo("SurveyPlan");
                Check(SmallPlots&&sites>=6&&frontParcels.TrueForAll(p=>p.FrontMetres<=24),"compact apartment plots");
                yield return Press(DockX+488,DockY-33);
                yield return Press(ShelfX+356,ShelfY+134);
                Debug.Log($"Small plots {sites} vs {quote.sites} large on the same 128 m frontage");
                Check(!SmallPlots&&quote.sites<sites&&problem==null,"large size toggle");
                yield return photo("LargePlots");
                yield return Press(ShelfX+298,ShelfY+134);
                Check(SmallPlots&&quote.sites==sites&&quote.area==area&&price==total,"restore smaller lots");
                yield return Press(170,126);
                Check(view.zoneBuildings&&quote.sites==sites&&quote.area==area&&price==total&&wallet.Money==funds,"opening preview preserves quote");
                yield return photo("SurveyBuildings");
                yield return Press(290,126);
                Check(zoneMap&&price==total,"optional map preserves price");
                yield return Press(290,126);
                yield return Press(70,126);
                Check(!view.zoneBuildings&&quote.area==area&&price==total,"return to plan");
                yield return Press(170,126);
                Commit();
                Check(!zoneMap&&wallet.Money==funds-total&&ParcelBook.For(tiles).sites.Count==sites,"buy from buildings view");
                UndoEdit();
                Check(wallet.Money==funds&&ParcelBook.For(tiles).sites.Count==0,"undo building preview purchase");
                PickTool(2);view.zoneBuildings=false;design[2]=1;lotSettings[2]=LotRules.Preset(1);
                rowLots=followRoad=true;anchor=Index(46,59);hover=Index(53,59);
                Preview();Pose(Index(51,59),45,157);
                int houses=quote.sites;
                Debug.Log($"Small plots {houses} houses, {frontArea} m², {unusedStreet} m unused, {frontageStop}");
                Check(problem==null&&houses>=8&&unusedStreet==0,"small home frontages");
                Debug.Log($"Small plots parking {quote.usable}/{quote.parking}");
                Check(quote.usable>=houses,"small home driveways");
                bool restores=true;
                foreach(var p in frontParcels){
                    var saved=JsonUtility.FromJson<CurveParcel>(JsonUtility.ToJson(p));
                    var restored=Curves.Restore(saved,tiles);
                    restores&=restored!=null&&restored.SameQuote(p)&&restored.Plan(Choice()).wings.Same(p.Plan(Choice()).wings);
                }
                Check(restores,"compact titles and driveways survive serialization");
                yield return photo("SmallHomes");
                Commit();
                Check(Footprint.ValidMap(tiles)&&ParcelBook.For(tiles).sites.Count==houses,"small parcels have distinct addresses");
                UndoEdit();
                PickTool(2);rowLots=followRoad=paintLots=false;hover=Index(50,59);Preview();Pose(hover,51,86);
                Check(problem==null&&frontParcels.Count==1&&frontArea<=16*24,"small single lot");
                yield return photo("SmallSingle");
                anchor=Index(50,59);hover=Index(51,60);
                frontPress=Pos(50,59);frontCursor=frontPress.Value+new Vector3(8,0,12);Preview();
                Check(problem==null&&frontArea==8*20,"exact narrow home drag");
                frontPress=frontCursor=null;anchor=Index(46,59);hover=Index(53,59);
                rowLots=followRoad=false;paintLots=true;Preview();
                Check(problem==null&&quote.sites==8&&frontArea==128*16,"one cell deep fill");
                paintLots=false;rowLots=true;Preview();
                Check(problem==null&&quote.sites==houses,"row and follow match");
                Debug.Log("Planning finished");yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-residentDetailQA")>=0){
                yield return null;
                ResidentDetailFlight();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-streetCharacterQA")>=0){
                // Exercise generated cities and imported districts in the same
                // player, without writing saves or changing the benchmark route.
                for(int world=0;world<=11;world++){
                    if(world==0)Begin(true,Eastbank());
                    else if(world<5)Begin(true,null,false,world);
                    else yield return LaunchRegion(world);
                    if(Bay.World!=world)throw new InvalidOperationException("Unexpected map "+Bay.World);
                    Close();SetSpeed(0);
                    yield return null;
                    var at=focus;
                    Debug.Log($"Street character {world} {city}");
                    yield return DaylightShot("map"+world,at,-27,38,world==11?620:world>=5?305:222,14.75f);
                }
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-daylightQA")>=0){
                yield return DaylightShot("lunch",Pos(54,56)+Vector3.up*4,-21,36,137,12.25f);
                yield return DaylightShot("avenue",Pos(55,55)+Vector3.up*4,32,29,106,15.5f);
                yield return DaylightShot("park",Pos(51,54)+Vector3.up*4,-32,33,204,9);
                yield return DaylightShot("street",Pos(54,56)+Vector3.up*4,-21,20,54,14);
                yield break;
            }
            Check(DutyChecks(),"school and family walks, worksite round trip and conflicting bookings");
            Debug.Log($"Daily duties: {sim.Stats.FamilyOutings} family park visits, {sim.Stats.SchoolEscorts} school escorts ({sim.Stats.BikeEscorts} by bike, {sim.Stats.CarEscorts} by car), {sim.Stats.SiteCommutes} site shifts, {sim.Stats.ExtraWalkingLegs} extra walking legs.");
            // Exercise complete resident records and the street route cache.
            hideUI=true;skyMode=1;
            if(sim.Stats.FamilyOutings>0){
                bool seenPair=false;
                int attempts=0;
                for(int i=0;i<sim.Stats.Population&&attempts<12&&!seenPair;i++){
                    if(!sim.TryScheduled(i,out var parent,out _)||parent.ParkPartner<=0)continue;
                    var outing=parent.LeisureTrip;
                    if(!outing.Valid||!sim.TryCitizen(parent.ParkPartner,out var junior))continue;
                    attempts++;
                    localTime=clock=(outing.Start+outing.End)/120f;
                    Pose(outing.Lot,37,39);
                    for(int k=0;k<5;k++)yield return null;
                    bool foundParent=false,foundChild=false;Vector3 adultPoint=default,kidPoint=default;
                    for(int k=0;k<traffic.Street.Count;k++){
                        var actor=traffic.Street.Items[k];
                        if(actor.Id==parent.Id)adultPoint=actor.Position;
                        if(actor.Id==junior.Id)kidPoint=actor.Position;
                        foundParent|=actor.Id==parent.Id&&actor.Partner==junior.Id&&actor.Activity==StreetActivity.Supervising;
                        foundChild|=actor.Id==junior.Id&&actor.Partner==parent.Id&&
                            (actor.Activity==StreetActivity.Play||actor.Activity==StreetActivity.Hopscotch);
                    }
                    seenPair=foundParent&&foundChild;
                    if(seenPair){
                        bool together=true;
                        for(int leg=0;leg<2;leg++){
                            float hour=(leg==0?outing.Start-.5f*outing.Walk:outing.End+.5f*outing.Walk)/60f;
                            together&=traffic.AtTime(parent,hour,FastRouteRevision,out var guardianPose)&&
                                traffic.AtTime(junior,hour,FastRouteRevision,out var juniorPose)&&
                                guardianPose.Partner==junior.Id&&juniorPose.Partner==parent.Id&&
                                guardianPose.Stroller==(junior.Age<=4)&&guardianPose.Stroller==juniorPose.Stroller&&
                                Mathf.Abs(guardianPose.RouteMeter-juniorPose.RouteMeter)<.01f&&
                                Mathf.Abs(Vector3.Distance(guardianPose.Position,juniorPose.Position)-.818f)<.01f;
                        }
                        Check(together,"family stays together walking to the park and home");
                        focus=goal=(adultPoint+kidPoint)*.5f+Vector3.up*.81f;
                        // Look in from the open street instead of through the tree canopy.
                        var axis=kidPoint-adultPoint;
                        clock=14;
                        Debug.Log($"Park play lot {outing.Lot}, design {tiles[outing.Lot].design}, adult {adultPoint}, child {kidPoint}");
                        for(int shot=0;shot<3;shot++){
                            tilt=goalTilt=shot==2?56:23;
                            distance=goalDistance=shot==2?5.8f:4.1f;
                            angle=goalAngle=Mathf.Atan2(axis.x,axis.z)*Mathf.Rad2Deg+(shot==0?14:shot==1?-18:81);
                            PlaceCamera();view.Rebuild(true);
                            for(int j=0;j<5;j++)yield return null;
                            yield return photo(shot==0?"FamilyPark":shot==1?"FamilyPath":"FamilyOverhead");
                        }
                    }
                }
                Check(seenPair,"family plays together at the booked park");
            }
            if(sim.Stats.SchoolEscorts>0&&sim.TryScheduled(sim.Stats.sampleEscort,out var guardian,out _)&&
               sim.TryResident(guardian.Home,guardian.Companion-1,out var child)){
                var o=guardian.Duty;
                localTime=clock=(o.Start-.34f)/60f;
                bool paired=traffic.AtTime(guardian,localTime,FastRouteRevision,out var a)&&a.Partner==child.Id&&
                    traffic.AtTime(child,localTime,FastRouteRevision,out var b)&&(guardian.CarEscort?b.Id==guardian.Id:b.Partner==guardian.Id)&&
                    a.Bicycle==guardian.BikeEscort&&b.Bicycle==guardian.BikeEscort&&
                    (a.Position-b.Position).sqrMagnitude<(guardian.BikeEscort?6:2);
                Check(paired,"school partners share a route");
                localTime=clock=(o.Start+1.5f)/60f;
                Pose(o.Lot,33,53);
                for(int k=0;k<10;k++)yield return null;
                bool seenAdult=false,seenPupil=false;
                for(int j=0;j<traffic.Street.Count;j++){
                    var person=traffic.Street.Items[j];
                    if(person.VisitLot!=o.Lot||!person.GardenStop)continue;
                    seenAdult|=person.Id==guardian.Id&&person.Partner==child.Id;
                    seenPupil|=person.Id==child.Id&&person.Partner==guardian.Id;
                }
                Check(seenAdult&&seenPupil,"both residents at school gate");
                yield return photo("SchoolGate");
            }
            if(sim.Stats.BikeEscorts>0){
                bool rideVerified=false;
                for(int i=0;i<sim.Stats.Population&&!rideVerified;i++){
                    if(!sim.TryScheduled(i,out var cyclist,out _)||!cyclist.BikeEscort||
                       !sim.TryResident(cyclist.Home,cyclist.Companion-1,out var teen))continue;
                    var ride=cyclist.Duty;
                    float minute=(ride.Start-.33f)/60;
                    rideVerified=traffic.AtTime(cyclist,minute,FastRouteRevision,out var adultBike)&&adultBike.Bicycle&&
                        traffic.AtTime(teen,minute,FastRouteRevision,out var pupilBike)&&pupilBike.Bicycle&&
                        adultBike.Partner==teen.Id&&pupilBike.Partner==cyclist.Id&&
                        (adultBike.Position-pupilBike.Position).sqrMagnitude<6&&
                        traffic.AtTime(cyclist,(ride.End+ride.Walk*.5f)/60,FastRouteRevision,out var backBike)&&
                        backBike.Returning&&backBike.Bicycle;
                }
                Check(rideVerified,"paired bicycles outbound and solo return");
            }
            if(sim.Stats.CarEscorts>0){
                int checkedCars=0;
                for(int i=0;i<sim.Stats.Population&&checkedCars<4;i++){
                    if(!sim.TryScheduled(i,out var driver,out _)||!driver.CarEscort||
                       !sim.TryResident(driver.Home,driver.Companion-1,out var passenger))continue;
                    bool DriverAt(float when,bool aboard,bool back){
                        if(!traffic.AtTime(driver,when/60,FastRouteRevision,out var vehicle)||vehicle.Kind!=StreetKind.Driver||
                           vehicle.Returning!=back||vehicle.Load!=(aboard?2:1))return false;
                        return !aboard||vehicle.Partner==passenger.Id&&traffic.AtTime(passenger,when/60,FastRouteRevision,out var shared)&&
                            shared.Id==driver.Id&&shared.Model==vehicle.Model;
                    }
                    if(DriverAt(driver.Duty.Start-.2f,true,false)&&DriverAt(driver.Duty.End+.2f,false,true)&&
                        DriverAt(driver.Pickup.Start-.2f,false,false)&&DriverAt(driver.Pickup.End+.2f,true,true))checkedCars++;
                }
                Check(checkedCars>0,"school family shares a car on drop-off and pickup");
            }
            int restaurants=0;
            for(int i=0;i<sim.Stats.Population&&restaurants<3;i++){
                if(!sim.TryScheduled(i,out var diner,out _)||!diner.Shopping.Valid)continue;
                var booking=diner.Shopping;
                var shop=tiles[booking.Lot];
                if(!CityPlaces.DiningLot(booking.Lot,shop)&&!(shop.parcel.Active&&
                   ParcelBook.For(tiles).sites.TryGetValue(booking.Lot,out var parcel)&&parcel.Envelope(shop)?.hasCafe==true))continue;
                restaurants++;
                localTime=clock=(booking.Start+1.5f)/60;
                Pose(booking.Lot,34,47);
                for(int k=0;k<9;k++)yield return null;
                int pairs=0;
                for(int j=0;j<traffic.Street.Count;j++){
                    var staff=traffic.Street.Items[j];
                    if(staff.Activity!=StreetActivity.TakingOrder)continue;
                    if(sim.TryCitizen(staff.Id,out var employee)&&employee.Working((int)(localTime*60))&&
                       sim.TryCitizen(staff.Partner,out var customer)&&customer.Destination(localTime)==employee.Work)pairs++;
                }
                Debug.Log($"Meal service {booking.Lot} at {localTime:F2}: {pairs} matched orders");
                if(pairs>0){yield return photo("LunchService");break;}
            }
            // Sample real addresses at several times without advancing a city day.
            int peakActivity=0,peakPeople=0,observed=0;
            bool tied=true;
            hideUI=true;skyMode=1;
            foreach(float visitHour in new[]{10.95f,12.25f,18.7f}){
                localTime=clock=visitHour;
                Pose(Index(54,56),36,137);
                for(int tick=0;tick<9;tick++)yield return null;
                var index=traffic.Street;
                int people=0,count=0;
                var ids=new System.Collections.Generic.HashSet<int>();
                for(int j=0;j<index.Count;j++){
                    var person=index.Items[j];
                    if(person.Person)people++;
                    if(person.Activity==StreetActivity.None||person.Activity==StreetActivity.WalkingDog)continue;
                    count++;
                    if(!ids.Add(person.Id)||!sim.TravelerAt(person.Home,person.Slot,out var c)||c.Id!=person.Id)tied=false;
                    else if(person.Activity==StreetActivity.Construction||person.Activity==StreetActivity.Sanitation){
                        if(!c.Working((int)(localTime*60)))tied=false;
                    }else if(c.Destination(localTime)!=person.VisitLot)tied=false;
                    for(int k=0;k<index.Count;k++)if(k!=j&&index.Items[k].Person&&index.Items[k].Id==person.Id)tied=false;
                }
                Debug.Log($"Public life {visitHour:F2}  {people} people, {count} at destinations");
                peakActivity=Mathf.Max(peakActivity,count);peakPeople=Mathf.Max(peakPeople,people);observed+=count;
                if(visitHour==12.25f){
                    yield return photo("AzureLunch");
                    for(int j=0;j<index.Count;j++){
                        var guest=index.Items[j];
                        if(guest.Activity!=StreetActivity.Cafe&&guest.Activity!=StreetActivity.Conversation)continue;
                        var street=AccessStreet(guest.Tile);
                        if(street<0)continue;
                        var direction=guest.Position-Curves.Center(tiles,street);
                        if(direction.sqrMagnitude<1)continue;
                        focus=goal=guest.Position+Vector3.up*1.35f;
                        angle=goalAngle=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
                        tilt=goalTilt=13;distance=goalDistance=12;
                        PlaceCamera();view.Rebuild(true);
                        for(int tick=0;tick<10;tick++)yield return null;
                        yield return photo("AzureLunchStreet");
                        break;
                    }
                }
                if(visitHour>18)yield return photo("AzureEveningCrowd");
            }
            Check(tied&&observed>0&&peakActivity<=peakPeople,"unique activity roster and destinations");
            int calendarDay=wallet.Day;
            seasonPreview=1;UpdateSky();
            Check(Shader.GetGlobalVector("_Season").x>.94f,"spring growth");
            seasonPreview=2;UpdateSky();
            Check(Shader.GetGlobalVector("_Season").y>.94f,"summer growth");
            clock=13;Pose(Index(54,56),32,108);
            seasonPreview=3;skyMode=1;
            for(int j=0;j<6;j++)yield return null;
            yield return photo("AzureAutumn");
            bool wasCinema=cinematic;cinematic=true;
            for(int j=0;j<4;j++)yield return null;
            Check(Shader.GetGlobalFloat("_Cinema")>.5f,"stationary cinematic lighting");
            yield return photo("AzureCinema");
            cinematic=wasCinema;
            Check(Shader.GetGlobalVector("_Foliage").x>.94f,"autumn foliage");
            seasonPreview=4;skyMode=5;
            for(int j=0;j<6;j++)yield return null;
            yield return photo("AzureSnow");
            Check(Shader.GetGlobalVector("_Season").w>.99f&&wallet.Day==calendarDay,"snow preview preserves calendar");
            seasonPreview=0;
            hideUI=false;skyMode=0;clock=10.5f;localTime=7.92f;
            int merged=0;
            foreach(var building in tiles)if(building.lotParent==0&&(building.Area>1||building.parcel.Active&&building.parcel.area>256)&&Zoned(building.kind))merged++;
            Check(merged>20&&Footprint.ValidMap(tiles),"starter block ownership");
            Debug.Log("Port Azure multi-cell addresses "+merged);
            int starterTitles=ParcelBook.For(tiles).sites.Count;
            Check(starterTitles>0,"measured starter properties");
            int envelopes=0,courts=0,corners=0,example=-1;
            bool open=true;
            foreach(var plot in ParcelBook.For(tiles).sites.Values){
                var form=plot.Envelope(tiles[plot.address]);
                if(form==null)continue;
                envelopes++;
                if(plot.free&&plot.ring.Length>4)corners++;
                if(!form.court)continue;
                courts++;
                open&=!form.Inside(form.garden);
                if(example<0||plot.ring.Length>4)example=plot.address;
            }
            Debug.Log($"Street buildings {envelopes}, corners {corners}, courts {courts}");
            Check(open&&courts>0&&corners>0,"open courtyards and clipped corners");
            if(example>=0){hideUI=true;Pose(example,52,102);yield return photo("Courtyard");
                Pose(example,22,84);skyMode=3;clock=15.8f;
                yield return photo("AzureRain");
                skyMode=4;clock=18.55f;
                yield return photo("AzureBlueHour");
                skyMode=1;clock=10.5f;Pose(example,52,102);hideUI=false;
                InspectLot(example);OpenPlan();
                Check(tourPlan?.Surveyed!=null&&tourPlan.Check()==null,"courtyard cutaway");
                if(tourPlan!=null){
                    yield return photo("CourtInterior");
                    VisitRoom(tourPlan,tourPlan.Floors-1,tourPlan.Rooms.Length-1,true);
                    yield return photo("CourtUpper");
                    EndPreview();
                }
                Close();}
            Debug.Log("Port Azure measured addresses "+starterTitles);
            for(int line=0;line<buses.Lines.Length;line++){
                var service=buses.Lines[line];
                if(!service.Active||service.platforms==null||service.platforms.Length==0)continue;
                var stop=service.platforms[0];
                var heading=stop.heading;
                var across=new Vector3(heading.z,0,-heading.x);
                focus=goal=stop.center+Vector3.up*1.91f;
                tilt=goalTilt=13;distance=goalDistance=7;
                angle=goalAngle=Mathf.Atan2(across.x,across.z)*Mathf.Rad2Deg+16;
                hideUI=true;PlaceCamera();view.Rebuild(true);
                for(int j=0;j<6;j++)yield return null;
                Check(buses.ArrivalBoards>0&&Mathf.Abs(buses.DisplayMinute-localTime*60)<.1f,"scheduled arrival signs use city time");
                Debug.Log($"Bus at line {line} stop zero due in {buses.NextBusMinutes(line,0,buses.DisplayMinute):F2} min");
                yield return photo("AzureStop");hideUI=false;break;
            }
            Pose(Index(54,56),42,251);
            yield return photo("Harbor");
            int cash=wallet.Money;
            yield return Press(BarKey(TransitMenu));
            var busiest=PeakQueue();
            Check(busiest.count>0,"live queue");
            yield return photo("Queue");
            if(busiest.count>0){
                VisitQueue(busiest.line,busiest.stop);
                Check(panel==Panel.Buses||panel==Panel.Metro||panel==Panel.Rail,"visit busiest stop");
            }
            Close();noticeEnd=0;Open(Panel.Budget);
            Check(CashOutlook(wallet,sim.Stats.Net,1,0)==(long)cash+sim.Stats.Net,"first month ledger");
            Check(CashOutlook(wallet,sim.Stats.Net,3,100)==CashOutlook(wallet,sim.Stats.Net,3,0)-300,"staffing scenario");
            yield return photo("Outlook");
            Close();
            ReadAlerts();
            int alert=problems.FindIndex(e=>e.issue==BuildingIssue.Fire);
            Check(alert>=0,"fire alert");
            if(alert>=0){
                int id=problems[alert].lot;
                var pin=new ProblemPin();pin.members.Add(problems[alert]);VisitIssue(pin,0);
                yield return Press(109,287);
                Check(panel==Panel.Layers&&layer==Layer.Fire,"coverage shortcut");
                DismissLayers();
                Check(selected==id&&openIssues!=null&&layer==Layer.Natural,"map returns to issue");
                yield return Press(300,287);
                Check(remedyLot==id&&layer==Layer.Fire,"issue opens response options");
                Pose(id,48,280);
                yield return photo("Compare");
                yield return Press(180,428);
                Check(tool==(int)Kind.Fire&&design[tool]==2,"station selection");
                int place=-1;
                for(int r=1;r<=10&&place<0;r++)
                for(int z=-r;z<=r&&place<0;z++)
                for(int x=-r;x<=r;x++){
                    if(Math.Max(Math.Abs(x),Math.Abs(z))!=r)continue;
                    var box=new Footprint(id%N+x,id/N+z,1,1);
                    if(CheckSite(box)!=null||sim.SiteGroup(box)!=tiles[id].group)continue;
                    place=box.Address;break;
                }
                Check(place>=0,"connected station site");
                if(place>=0){
                    int before=tiles[id].coverage[2];hover=place;Preview();
                    Check(hasCoverage&&coverageGains>0&&coverageAtLot>=before&&price==4400,"station forecast");
                    int projected=coverageAtLot;
                    yield return photo("Protection");
                    Check(cash==wallet.Money&&tiles[place].kind==Kind.Empty&&tiles[id].coverage[2]==before,"forecast read only");
                    ReturnToIssue();
                    Check(tool==0&&layer==Layer.Natural&&selected==id&&cash==wallet.Money,"cancel and restore");
                    CompareResponse(id,Kind.Fire);
                    yield return Press(180,428);
                    hover=place;Preview();Commit();
                    Check(wallet.Money==cash-4400&&tiles[place].kind==Kind.Fire&&watchResponse==id,"station purchase");
                    UndoEdit();CheckResponse();
                    Check(wallet.Money==cash&&tiles[place].kind==Kind.Empty&&watchResponse<0,"station refund");
                    Debug.Log("Planning target coverage "+before+" to "+projected);
                }
            }
            // Replaying the current provider in its original slot must reproduce
            // the actual district totals, including oversubscribed households.
            const int n=16,home=7*n+4,first=home+1;
            var lots=new Tile[n*n];var scratch=new int[n*n];
            for(int x=2;x<13;x++)lots[8*n+x].kind=Kind.Road;
            lots[home]=new Tile{kind=Kind.Homes,level=4,people=80};
            lots[home+2*n].kind=Kind.Power;lots[first+2*n].kind=Kind.Water;
            for(int j=0;j<3;j++)lots[first+j]=new Tile{kind=(Kind)((int)Kind.Waste+j),level=1,design=1};
            using(var test=new CitySim(lots,n)){
                for(int j=0;j<3;j++){
                    int id=first+j;
                    test.ProjectCoverage(id,lots[id],scratch,false);
                    Check(scratch[home]==80&&scratch[home]==lots[home].coverage[j],lots[id].kind+" replay matches allocation");
                    var outage=lots[id];outage.power=false;
                    test.ProjectCoverage(id,outage,scratch,false);
                    Check(scratch[home]==0&&lots[home].coverage[j]==80,"unpowered draft and live data");
                }
                lots[first+3]=lots[first];test.Refresh();
                test.ProjectCoverage(first+3,lots[first+3],scratch,false);
                Check(scratch[home]==80&&lots[first].coverage.x+lots[first+3].coverage.x==80,"no double coverage");
                lots[8*n+5]=lots[8*n+6]=default;test.Refresh();
                test.ProjectCoverage(first+2,lots[first+2],scratch,false);
                Check(scratch[home]==0&&lots[home].coverage.z==0,"unconnected fire station");
            }
            int model=-1;
            for(int j=0;j<sim.BuildingCount;j++){
                int id=sim.BuildingId(j);var t=tiles[id];
                if(t.kind!=Kind.Homes||Architecture.CustomModel(t)||!Architecture.CanFinish(t)||t.level<3)continue;
                int level=Architecture.InteriorModelLevel(t);
                var lot=new Lot(null,StyleSeed(id%N,id/N),level,t.design,t.income);
                string name=lot.KitName(t,level);
                if(name==null)continue;
                t.style=new BuildingStyle{wall=2,trim=1};
                Check(lot.KitName(t,level)==name,"wall and trim retain "+name);model=id;break;
            }
            Check(model>=0,"loaded modular housing");
            if(model>=0){
                PickTool(0);InspectLot(model);profile=ProfilePage.Architecture;finishLot=model;
                draftStyle=new BuildingStyle{wall=2,trim=1};RefreshFinish();
                Pose(model,21,56);yield return photo("Finishes");
                Check(cards.StudyKit!=null,"selected preview uses actual modules");
                string original=cards.StudyKit;
                draftStyle=new BuildingStyle{wall=3,trim=2,roof=RoofStyle.Garden,ground=Facade.Piers,middle=Facade.Ribbon,top=Facade.Frames};
                RefreshFinish();Pose(model,31,64);yield return photo("WindowBands");
                Check(original!=null&&cards.StudyKit==original,"roof and glazing retain the same kit");
                int key=draftStyle.Key;ApplyFinish();
                Check(tiles[model].style.Key==key,"apply combined finish");UndoEdit();Close();
                var testHome=new Tile{kind=Kind.Homes,level=1,design=1,income=2};
                var geometry=new Geo();int cottages=0;
                for(int seed=0;seed<40&&cottages==0;seed++){
                    var lot=new Lot(geometry,seed,1,1,2);string kit=lot.KitName(testHome,1);
                    if(kit==null)continue;
                    foreach(bool low in new[]{true,false})foreach(RoofStyle kind in new[]{RoofStyle.Hip,RoofStyle.Garden,RoofStyle.Solar,RoofStyle.Gravel}){
                        geometry.Clear();geometry.low=low;
                        testHome.style=new BuildingStyle{roof=kind,ground=Facade.Frames};
                        if(lot.Modules(testHome,0,0,12,10,1,3.15f,true)&&geometry.buildingKit==kit&&geometry.Count>80)cottages++;
                    }
                }
                Check(cottages==8,"house roof and windows at both detail levels");
            }
            Open(Panel.City);highContrast=largerText=true;yield return photo("Accessibility");Close();
            PickTool((int)Kind.Water);preferredSize[tool]=Vector2Int.one;design[tool]=1;
            for(int i=0;i<Count;i++){
                if(tiles[i].kind!=Kind.Empty)continue;
                var box=new Footprint(i%N,i/N,1,1);
                if(sim.SiteGroup(box)==0||CheckSite(box)!=null)continue;
                hover=i;Preview();Pose(i,48,271);yield return photo("WaterSupply");break;
            }
            highContrast=largerText=false;
            PickTool(2);rowLots=followRoad=true;paintLots=false;
            lotSettings[2]=LotRules.Preset(1);lotSettings[2].parking=10;design[2]=1;preferredSize[2]=new Vector2Int(1,2);
            StoreLayout();design[2]=3;lotSettings[2]=default;RestoreLayout();
            Check(design[2]==1&&lotSettings[2].parking==10&&FollowRoad,"layout restore");
            anchor=Index(44,47);hover=Index(37,48);Preview();
            Check(quote.sites>1&&quote.sites==frontParcels.Count&&quote.area==frontArea&&quote.initial>0&&quote.limit>=quote.initial,"measured parcel quote");
            Pose(Index(43,48),59,232);yield return photo("ParcelReview");
            int current=price,amount=quote.sites;
            yield return Press(DockX+488,DockY-33);
            var details=R(ShelfX+16,ShelfBounds.yMax-201,156,32);
            yield return Press(details);
            Check(lotDetails&&quote.sites==amount&&price==current,"expanded controls preserve estimate");
            yield return photo("LotDetails");
            yield return Press(details);
            Check(!lotDetails&&price==current,"collapse lot controls");
            zoneMap=true;Preview();
            Check(quote.sites==amount&&price==current,"zoning layer preserves quote");
            zoneMap=false;Preview();
            Commit();PickTool(0);
            Check(current>0&&wallet.Money==cash-current&&ParcelBook.For(tiles).sites.Count>=amount+starterTitles,"measured purchase");
            UndoEdit();Check(wallet.Money==cash,"row refund");

            PickTool(2);rowLots=followRoad=true;preferredSize[2]=default;
            anchor=Index(44,47);hover=Index(37,48);Preview();
            Check(problem==null&&frontParcels.Count>=2&&frontParcels.Exists(p=>p.fit.area!=frontParcels[0].fit.area),"variable measured frontage");
            Pose(Index(43,48),59,232);yield return photo("MixedBend");
            if(busiest.line>=0)yield return CheckLineHistory(photo,busiest.line,Check);
            // Only the disposable QA city gets a new construction project.
            int projectLot=-1;
            for(int i=0;i<sim.Stats.Population&&projectLot<0;i++){
                if(!sim.TryScheduled(i,out var candidate,out _)||!candidate.SiteProfessional||
                   candidate.Work<0||candidate.Absent||candidate.ShiftStart>940||candidate.ShiftStart<60)continue;
                int bestDistance=20;
                for(int j=0;j<sim.BuildingCount;j++){
                    int siteId=sim.BuildingId(j);
                    var building=tiles[siteId];
                    if((building.kind!=Kind.Shops&&building.kind!=Kind.Homes)||building.build!=0||siteId==candidate.Home||siteId==candidate.Work)continue;
                    int projectDistance=Math.Abs(siteId%N-candidate.Work%N)+Math.Abs(siteId/N-candidate.Work/N);
                    if(projectDistance>=bestDistance)continue;
                    projectLot=siteId;bestDistance=projectDistance;
                }
            }
            Check(projectLot>=0,"Port Azure project near a contractor or architect");
            if(projectLot>=0){
                tiles[projectLot].build=3;view.Changed(true);
                sim.Refresh();
                bool roundTrip=false;
                if(sim.Stats.SiteCommutes>0&&sim.TryScheduled(sim.Stats.sampleCrew,out var builder,out _)){
                    var shift=builder.Duty;
                    roundTrip=builder.SiteDuty&&tiles[shift.Lot].build>0&&
                        traffic.AtTime(builder,(shift.Depart+shift.Walk*.5f)/60,FastRouteRevision,out var outbound)&&
                        traffic.AtTime(builder,(shift.End+shift.Walk*.5f)/60,FastRouteRevision,out var inbound)&&
                        outbound.Id==builder.Id&&inbound.Id==builder.Id&&!outbound.Returning&&inbound.Returning;
                    localTime=clock=(shift.Start+10)/60f;hideUI=true;skyMode=1;
                    Pose(shift.Lot,33,45);
                    for(int k=0;k<10;k++)yield return null;
                    yield return photo("SiteShift");
                    if(tiles[shift.Lot].parcel.Active){
                        int activeLot=shift.Lot;
                        var works=tiles[activeLot];
                        var early=works;early.build=(byte)Catalog.Duration(works);
                        tiles[activeLot]=early;sim.Refresh();view.Changed(true);
                        localTime=clock=10.5f;Pose(activeLot,32,32);
                        for(int k=0;k<9;k++)yield return null;
                        yield return photo("Earthworks");
                        tiles[activeLot]=works;sim.Refresh();
                    }
                }
                Check(roundTrip,"Port Azure employer and construction route");
            }
            hideUI=false;skyMode=0;
            Begin(false);Close();SetSpeed(0);PickTool(1);design[1]=0;
            CheckRoadDrag(Check);
            anchor=Index(43,58);hover=Index(61,58);Commit();anchor=-1;
            PickTool(2);rowLots=followRoad=paintLots=false;preferredSize[2]=default;
            design[2]=1;lotSettings[2]=LotRules.Preset(1);hover=Index(50,59);Preview();
            int balance=wallet.Money;
            Check(problem==null&&frontParcels.Count==1&&frontArea>0,"fit measured house to curb");
            if(frontParcels.Count!=1)yield break;
            var housePlot=frontParcels[0];int one=housePlot.address,onePrice=price;
            Commit();
            Check(tiles[one].parcel.Active&&wallet.Money==balance-onePrice&&AutoSize,"auto size survives purchase");
            hover=one;Preview();Check(problem!=null&&brush.Count==0,"protect occupied house");
            UndoEdit();
            anchor=Index(48,59);hover=Index(49,60);
            frontPress=Pos(48,59);frontCursor=frontPress.Value+new Vector3(19,0,19);Preview();
            Check(frontParcels.Count==1&&frontArea==19*27&&problem==null,"exact 19 by 27 metre drag");
            PickTool(2);FixMetres(new Vector2Int(21,29));hover=Index(50,59);Preview();
            Check(frontParcels.Count==1&&frontArea==609&&frontParcels[0].fit.span==1900,"fixed 21 by 29 metre site");
            Pose(Index(51,59),60,114);yield return photo("FixedMetres");
            brushNext=true;Preview();Commit();
            Check(Placing&&DesignSize==new Vector2(19,27)&&wallet.Money==balance,"metric brush size");
            if(Placing){
                FinishPlan(true);
                Check(!Placing&&ParcelBook.For(tiles).sites.Count==1&&wallet.Money<balance,"metric brush purchase");
                if(!Placing)UndoEdit();else FinishPlan(false);
            }
            preferredSize[2]=default;fixedMetres[2]=default;
            PickTool(2);rowLots=followRoad=true;
            anchor=Index(45,59);hover=Index(58,59);Preview();
            Check(frontParcels.Count>=4&&frontParcels.Exists(p=>p.FrontMetres%16!=0)&&quote.area==frontArea,"measured straight frontage");
            Pose(Index(54,59),61,302);yield return photo("MixedFrontage");
            Commit();Check(wallet.Money<balance&&Footprint.ValidMap(tiles),"purchase frontage");UndoEdit();
            PickTool(2);rowLots=true;followRoad=false;
            anchor=Index(57,59);hover=Index(46,59);Preview();
            Check(problem==null&&frontParcels.Count>2&&frontParcels[0].ring[1]==frontParcels[1].ring[0],"reverse row shared seam");
            PickTool(2);paintLots=true;rowLots=false;
            anchor=Index(45,57);hover=Index(57,60);Preview();
            int invoice=0;
            var blocks=frontParcels.ToArray();
            foreach(var block in blocks)invoice+=Catalog.Price(block.Plan(Choice()));
            Check(price==invoice&&invoice>0&&quote.sites==blocks.Length&&quote.area==frontArea&&blocks.Length>5,"fill invoice and area");
            Debug.Log($"Measured block {blocks.Length} addresses {frontArea} m2 ${price}");
            Pose(Index(53,58),66,329);yield return photo("MixedBlock");
            Commit();
            bool same=wallet.Money==balance-invoice&&Footprint.ValidMap(tiles);
            foreach(var block in blocks){
                same&=tiles[block.address].parcel.area==block.fit.area&&tiles[block.street].kind==Kind.Road;
                foreach(var other in blocks)if(other!=block)same&=!block.Overlaps(other);
            }
            Check(same&&tiles[Index(48,58)].kind==Kind.Road,"individual titles and preserved road");
            UndoEdit();Check(wallet.Money==balance&&ParcelBook.For(tiles).sites.Count==0,"block refund");
            paintLots=false;
            PickTool(4);design[4]=3;hover=Index(53,59);Preview();
            Check(frontArea>=1000&&problem==null,"factory site");
            PickTool(2);preferredSize[2]=Vector2Int.one;hover=Index(53,59);Preview();
            Check(previewLot.Area==1&&problem==null,"legacy compact lot");preferredSize[2]=default;
            PickTool(1);resurface=true;design[1]=5;anchor=Index(45,58);hover=Index(59,58);Preview();
            Check(streetQuote.count==15&&streetQuote.metres==240&&streetQuote.upkeep==15&&streetQuote.lost==15&&price==720,"cycle track quote");
            Pose(Index(51,58),49,262);yield return photo("StreetDesigner");
            Commit();anchor=-1;
            Check(tiles[Index(50,58)].design==5,"cycle tracks applied");UndoEdit();
            Check(tiles[Index(50,58)].design==0,"street undo");
            PickTool(1);resurface=true;design[1]=0;edgeChoice=Streets.Benches;
            anchor=Index(47,58);hover=Index(54,58);Preview();
            streetPalette=true;Pose(Index(51,58),36,117);yield return photo("Furniture");
            Commit();anchor=-1;streetPalette=false;
            Check(tiles[Index(50,58)].layout==Streets.Benches&&Footprint.ValidMap(tiles),"benches on upgraded street");
            PickTool(2);rowLots=followRoad=true;paintLots=false;
            preferredSize[2]=default;lotSettings[2]=default;design[2]=0;
            StoreLayout();preferredSize[2]=Vector2Int.one;RestoreLayout();
            Check(AutoSize&&FollowRoad,"restore adaptive mode");
            anchor=Index(45,59);hover=Index(56,59);Preview();
            var savedBlocks=frontParcels.ToArray();
            Pose(Index(53,59),54,284);yield return photo("AutoHomes");
            Commit();PickTool(0);Save();FinishSave();Open(Panel.Load);
            Check(slot!=null&&slot.money==wallet.Money&&saveThumbnail!=null,"thumbnail and save balance");
            yield return photo("SavedCity");
            Close();LoadCity(false);SetSpeed(0);
            Check(tiles[Index(50,58)].layout==Streets.Benches,"furniture save and reload");
            bool titles=savedBlocks.Length>1&&Footprint.ValidMap(tiles);
            foreach(var block in savedBlocks){
                var actual=tiles[block.address];
                titles&=actual.kind==Kind.Homes&&actual.parcel.span==block.fit.span&&actual.parcel.run==block.fit.run&&
                    ParcelBook.For(tiles).sites.TryGetValue(block.address,out var restored)&&restored.SameQuote(block);
            }
            Check(titles,"mixed metric titles after reload");
            if(titles){
                bool inside=true;
                foreach(var p in savedBlocks){
                    var t=tiles[p.address];t.level=1;t.power=t.water=true;
                    tiles[p.address]=t;
                    foreach(bool far in new[]{false,true}){
                        var geo=new Geo{low=far};
                        new Lot(geo,StyleSeed(p.address%N,p.address/N),1,t.design,t.income).ParcelBuilding(t,p.fit.Width,p.fit.Depth,p);
                        var mesh=geo.Bake();var bounds=mesh.bounds;Destroy(mesh);
                        inside&=geo.Count>0&&bounds.max.y>2&&
                            Mathf.Max(Mathf.Abs(bounds.min.x),Mathf.Abs(bounds.max.x))<=p.FrontMetres*.5f+.05f&&
                            Mathf.Max(Mathf.Abs(bounds.min.z),Mathf.Abs(bounds.max.z))<=p.RearMetres*.5f+.05f;
                        Debug.Log($"Measured shell {p.FrontMetres}x{p.RearMetres}m {bounds} {geo.buildingKit}");
                    }
                }
                Check(inside,"near and distant buildings inside measured lots");
                view.Changed(true);hideUI=true;Pose(Index(51,59),35,158);yield return photo("MetricHomes");hideUI=false;
                LoadCity(false);SetSpeed(0);
            }
            yield return CheckStreetTools(photo,Check);
            Begin(false);Close();SetSpeed(0);PickTool(CurveTool);design[1]=0;edgeChoice=Streets.Trees;
            foreach(int tile in new[]{Index(43,58),Index(51,62),Index(60,58)}){hover=tile;ClickCurve();}
            int bendId=Index(51,60);
            Check(Curves.Curved(tiles[bendId])&&tiles[bendId].layout==Streets.Trees,"curved edges applied");
            PickTool(0);Save();FinishSave();LoadCity(false);SetSpeed(0);
            Check(tiles[bendId].layout==Streets.Trees,"curved edge reload");
            PickTool(1);resurface=editLanes=true;draftLanes=0x4326;hover=bendId;Preview();
            Check(problem==null&&upgrades.Count>4,"editable lane curve quote");
            Pose(bendId,50,161);yield return photo("LanePreview");
            Commit();anchor=-1;
            Check(tiles[bendId].lanes==draftLanes&&Footprint.ValidMap(tiles),"section upgrade on a bend");
            PickTool(0);Pose(bendId,54,148);yield return photo("LaneBend");
            PickTool(1);singleItem=streetPalette=true;pickedItem=Streets.Racks;hover=bendId;itemSlot=0;
            Commit();Check(tiles[bendId].furniture!=0,"cycle rack on a bend");
            PickTool(0);Save();FinishSave();LoadCity(false);SetSpeed(0);
            Check(tiles[bendId].furniture!=0&&tiles[bendId].lanes==0x4326,"custom curve reload");
            Begin(false);Close();SetSpeed(0);PickTool(1);design[1]=0;
            anchor=Index(43,58);hover=Index(61,58);Commit();anchor=-1;
            PickTool(2);rowLots=followRoad=paintLots=false;lotSettings[2]=LotRules.Preset(2);
            policy=new DistrictPlan{style=1,min=5,max=7,shops=40,bays=1,setback=3,basement=true,continuous=true};
            districtBrush=true;eraseDistrict=false;anchor=Index(46,59);hover=Index(56,62);Preview();
            Pose(Index(51,59),51,184);yield return photo("DistrictBrush");
            PaintDistrict();anchor=-1;
            Check(tiles[Index(50,59)].district.Equals(policy),"paint district");
            UndoEdit();Check(!tiles[Index(50,59)].district.Active,"district undo");
            anchor=Index(46,59);hover=Index(56,62);PaintDistrict();anchor=-1;
            PickTool(0);Save();FinishSave();LoadCity(false);SetSpeed(0);
            Check(tiles[Index(50,59)].district.Equals(policy),"district reload");
            PickTool(2);design[2]=2;FixMetres(new Vector2Int(36,40));hover=Index(50,59);Preview();
            Debug.Log($"District permit {problem} {frontParcels.Count} lots, {frontBays} spaces");
            Check(problem==null&&frontParcels.Count==1,"district permit");
            if(problem==null&&frontParcels.Count==1){
                var p=frontParcels[0];int id=p.address;Commit();
                var test=tiles[id];test.level=1;test.power=test.water=true;tiles[id]=test;
                var park=new ParkingLot(id,test,p.street,p.fit.yaw,p);
                Check(Catalog.Mixed(test)&&test.wings.Tallest==5&&DistrictPlan.BusinessFloors(test)==2,"district mixed floors");
                Check(park.belowStreet&&park.usable>=1&&park.bays.Exists(b=>b.Accessible&&b.position.y< -3),"district basement");
                Check(p.Envelope(test)?.hasCafe==true,"district cafe");
                PickTool(0);view.Changed(true);hideUI=true;Pose(id,27,76);yield return photo("DistrictFront");hideUI=false;
                var buildingPlan=PlanAt(default,id,true);
                Check(buildingPlan.TargetFloor==2&&buildingPlan.Use(1,0)==IndoorUse.Retail&&buildingPlan.Check()==null,"district interior");
                PickTool(2);districtBrush=true;policy.historic=true;hover=id;PaintDistrict();
                Check(tiles[id].district.historic,"preserve block");
                PickTool(10);hover=id;Preview();Check(problem!=null&&brush.Count==0,"preserved demolition rejected");
                PickTool(0);Save();FinishSave();LoadCity(false);SetSpeed(0);
                Check(tiles[id].district.historic&&tiles[id].parcel.Active,"preserved title reload");
            }
            skyMode=3;clock=17.55f;hideUI=true;
            Pose(Index(50,59),18,54);yield return photo("StreetShower");
            Check(Shader.GetGlobalVector("_CityWeather").x>.99f,"rain reaches shader");
            skyMode=4;clock=19.12f;yield return photo("WetDusk");
            var clearing=Shader.GetGlobalVector("_CityWeather");
            Check(clearing.x==0&&clearing.z==1,"wet pavement after rain");
            hideUI=false;skyMode=0;
            int worn=Index(50,58);
            Check(tiles[worn].kind==Kind.Road,"street wear test road");
            int wearStart=tiles[worn].age;
            sim.Step();
            Check(tiles[worn].age>wearStart,"daily road wear");
            tiles[worn].age=243;
            PickTool(1);design[1]=tiles[worn].design;resurface=true;roadStroke.Clear();roadStroke.Add(worn);
            brush.Clear();price=0;problem=null;UpgradePreview(design[1]);
            Check(upgrades.TryGetValue(worn,out var patched)&&patched.age==0&&price>0,"funded road repair");
            var loading=new ParkingBay();
            loading.calendar.Add(new ParkingVisit{bay=loading,arrival=726,driveIn=3,departure=735,driveOut=1});
            Check(!ParkingBook.Available(loading,720,724)&&ParkingBook.Available(loading,736,740),
                "loading respects reserved curb manoeuvres");
            Debug.Log("Planning finished");
        }
    }
}
