using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        static void ServiceTrials(Action<bool,string> check){
            const int n=32,a=8*n+4,b=8*n+26,home=b+n;
            var cells=new Tile[n*n];
            for(int j=0;j<5;j++){
                cells[a+j].kind=Kind.Road;cells[b-j].kind=Kind.Road;
            }
            cells[a+n]=new Tile{kind=Kind.Power,level=1};
            cells[a+n+1]=new Tile{kind=Kind.Water,level=1};
            cells[home]=new Tile{kind=Kind.Homes,level=2,people=5};
            cells[home-4]=new Tile{kind=Kind.Homes,level=2,people=4};
            using(var world=new CitySim(cells,n))
            using(var tubes=new MetroNetwork(world,null,false)){
                check(tubes.Add(0,a)==null&&tubes.Add(0,b)==null,"terminals");
                var route=tubes.Lines[0];route.mains=true;tubes.Refresh();world.Refresh();
                foreach(bool water in new[]{false,true}){
                    var from=world.TraceUtility(a+n,water);var to=world.TraceUtility(home,water);
                    check(from.exports==300&&to.imports==300&&to.peakFlow==300&&from.local+to.local==from.available+to.available,
                        "conserved signed meters "+water);
                    check(from.projected==0&&to.projected==0&&to.streets.Count==5&&world.VehicleGroup(a)!=world.VehicleGroup(b),
                        "loss preview isolated "+water);
                }
                world.Step();
                route.mains=false;tubes.Refresh();world.Refresh();
                var lost=world.TraceUtility(home,false);
                check(lost.priorImport>0&&lost.available==0&&!cells[home].power,"suspended lease");
                world.Step();world.Step();
                route.mains=true;tubes.Refresh();world.Refresh();world.Step();
                var h=world.Continuity(home,1,false);
                check(h.peak==2&&h.addressDays==4&&h.restored==world.State.Day,"daily failures and recovery "+h.addressDays+"/"+h.peak);
                cells[b-2]=default;world.Refresh();world.Step();
                var split=world.Continuity(home,1,false);
                check(split.original.Contains(home-4)&&split.transferred==1&&split.addressDays==4,"old membership retained after split");
                cells[a]=default;tubes.Refresh();world.Refresh();
                check(world.TraceUtility(home,true).imports==0&&!cells[home].water,"severed approach");
                for(int i=0;i<33;i++)world.Step();
                check(world.State.continuity.Length==30,"bounded history");
            }
            cells=new Tile[n*n];
            for(int x=a;x<=b;x++)cells[x].kind=Kind.Road;
            for(int x=a+6;x<=a+10;x++)cells[x-n].kind=Kind.Road;
            int station=a+n;
            cells[station]=new Tile{kind=Kind.Fire,level=1};
            cells[station+1]=new Tile{kind=Kind.Power,level=1};
            cells[station+2]=new Tile{kind=Kind.Water,level=1};
            cells[home]=new Tile{kind=Kind.Homes,level=2,people=4,age=200};
            cells[home].condition.fireCall=1;
            var state=new CityState{Day=1,civic=new CivicLife{fireDay=1,fireLot=home,engine=station,hydrant=true}};
            using(var city=new CitySim(cells,n,state)){
                city.AdvanceFire(600);
                var o=city.State.civic.order;
                check(o.Active&&o.eta>600&&o.arrival==0&&o.outbound.Length>10,"dispatch estimate");
                cells[a+8]=default;city.Refresh();city.AdvanceFire(601);
                var revised=city.State.civic.order;
                check(revised.revision>o.revision&&revised.Active&&revised.eta>o.eta,"road closure reroute");
                var saved=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(city.CaptureState()));
                using var copy=new CitySim((Tile[])cells.Clone(),n,saved);
                cells[a+8-n]=default;city.Refresh();city.AdvanceFire(602);
                check(city.State.civic.order.blocked==602&&city.State.civic.engine<0,"both routes blocked");
                copy.AdvanceFire(revised.eta);
                check(copy.State.civic.order.arrival==revised.eta&&copy.State.civic.order.worked==0,"reload at arrival");
                copy.AdvanceFire(1440);
                var settled=copy.State.civic.order;
                check(settled.returned>settled.worked&&settled.worked>settled.arrival&&settled.revision==revised.revision,"fast clock completes return");
            }
            cells=new Tile[n*n];
            cells[home]=new Tile{kind=Kind.Homes,level=2};
            cells[home+1]=new Tile{kind=Kind.Industry,level=3};
            var baseLine=new ExposureReading(cells,n,home,false);
            var distant=new ExposureReading(cells,n,a,false);
            cells[home].pollution=baseLine.unfiltered;
            cells[home-1]=new Tile{kind=Kind.Road,traffic=85};
            cells[home].refuse=75;
            var exposure=new ExposureReading(cells,n,home,false);
            check(exposure.factory>0&&exposure.roads>0&&exposure.refuse>0&&exposure.contributors.Count==3,"three sources");
            for(int option=1;option<4;option++)check(exposure.Scenario(option)<exposure.Scenario(0),"local improvement "+option);
            check(new ExposureReading(cells,n,a,false).Scenario(0)==distant.Scenario(0)&&cells[home].pollution==baseLine.unfiltered,"distance and no economic write");
        }
        IEnumerator ServiceDeskFlight(Func<string,IEnumerator> photo,bool hoseQA){
            int failures=0;
            void Check(bool ok,string name){
                if(!ok){Debug.LogError("Services FAIL "+name);failures++;}
                else Debug.Log("Services passed "+name);
            }
            Begin(true);SetSpeed(0);Close();clock=12;localTime=10;cycle=hideUI=false;compactHud=true;
            ServiceTrials(Check);
            void Aim(int at,float range){
                focus=goal=Footprint.At(at,tiles[at]).Center+Vector3.up*4;
                tilt=goalTilt=range<70?25:42;angle=goalAngle=view.LotFacing(at,tiles[at])-22;
                distance=goalDistance=range;PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            int Cell(int z)=>Index(50,z);
            void Put(int x,int z,Kind use,byte designId=0){
                int at=Index(x,z),owner=Footprint.Owner(tiles,at);
                var old=Footprint.At(owner,tiles[owner]);
                if(old.Area>1)for(int j=0;j<old.Area;j++)tiles[old.Cell(j)]=default;
                tiles[at]=new Tile{kind=use,level=1,design=designId,decks=1,land=Land.Plain,people=use==Kind.Homes?15:0};
            }
            var kinds=new[]{Kind.Power,Kind.Water,Kind.School,Kind.Clinic,Kind.Fire,Kind.Police,Kind.Waste,Kind.Parking};
            for(int z=70;z<=79;z++){
                Put(51,z,Kind.Road);Put(54,z,Kind.Road);
                if(z==70||z==79){Put(52,z,Kind.Road);Put(53,z,Kind.Road);}
                Put(55,z,Kind.Homes,1);
                if(z>70&&z<79)Put(50,z,kinds[z-71],(byte)(z==78?3:z==77?4:0));
            }
            ApplyEdit(new Edit{street=true});
            for(int i=0;i<6;i++){
                AdvanceCityDay();
                var w=sim.LastWaste;
                Check(w!=null&&w.opening+w.newWaste==w.Collected+w.backlog+w.overflow,"waste balance day "+wallet.Day);
            }
            int home=Index(55,72),fire=Cell(75);
            Check(sim.Continuity(home,1,true).observed>=5,"published continuity");
            var yardReport=sim.ForecastYard(Cell(77));
            var saved=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(new CityState{continuity=wallet.continuity}));
            Check(saved.continuity[^1].At(home)==wallet.continuity[^1].At(home),"daily sample serialization");
            Check(yardReport.remaining+tiles[Cell(77)].refuse==Catalog.Storage(tiles[Cell(77)])&&
                yardReport.diverted+yardReport.left==yardReport.delivered,"storage and diversion");
            localTime=10;SetSpeed(0);
            if(hoseQA){
                Close();hideUI=true;
                wallet.civic=new CivicLife{fireDay=wallet.Day,fireLot=home,engine=fire,hydrant=true};
                tiles[home].condition.fireCall=wallet.Day;
                sim.AdvanceFire(600);sim.Refresh();
                var dispatch=wallet.civic.order;
                Check(dispatch.Active&&dispatch.lines==Math.Clamp(sim.PresentAt(fire,600),1,2),"staffed hose count "+dispatch.lines);
                var single=wallet.civic;single.order.lines=1;
                var pair=single;pair.order.lines=2;
                var weak=pair;weak.hydrant=false;
                Check(pair.FireEnd<single.FireEnd&&weak.FireEnd>pair.FireEnd,"crew and pressure affect suppression");
                wallet.civic=pair;
                if(sim.AdvanceFire(dispatch.eta))sim.Refresh();
                var rescue=wallet.civic.rescue;
                Debug.Log($"Rescue day {wallet.Day} home {home} people {tiles[home].people} patient {rescue.resident} clinic {rescue.clinic} staff {sim.PresentAt(Cell(74),600)} eta {dispatch.eta}");
                Check(rescue.Today(wallet.Day)&&rescue.arrival==dispatch.eta,"resident selected at burning home");
                void At(float seconds){
                    localTime=(dispatch.eta+seconds/60)/60;
                    fireTime=seconds;
                }
                At(1.55f);
                Aim(home,36);FollowOrder(wallet.civic.order);hideUI=true;
                focus=goal;angle=goalAngle;tilt=goalTilt;distance=goalDistance;PlaceCamera();
                yield return photo("Dismount");
                Check(sprayLines==0&&turnout&&turnout.vertexCount>0,"dismount before water");
                void FollowAt(float seconds){
                    At(seconds);UpdateStreetCamera(.016f);
                    focus=goal;angle=goalAngle;tilt=goalTilt;distance=goalDistance;PlaceCamera();
                }
                FollowAt(4);yield return photo("Deploy");
                FollowAt(15);yield return photo("Hoses");
                Check(following&&framedCrew,"follow engine through deployment");
                Check(sprayLines==2&&impacts[1].flow>0&&sprayMaterial.shader.isSupported,"two active water jets");
                int parked=0;
                for(int j=0;j<traffic.Street.Count;j++){
                    var a=traffic.Street.Items[j];
                    if(a.FireRun&&a.orderId==dispatch.id)parked++;
                }
                Check(parked==1,"one parked engine "+parked);
                hideUI=false;yield return photo("WatchCrew");hideUI=true;
                FollowAt(37);yield return photo("Ladder");
                FollowAt(60);yield return photo("Rescue");
                Check(sprayLines==1,"one hose remains while partner rescues");
                RescuePoints(home,out var basePoint,out var sill,out var along,out _);
                goal=focus=Vector3.Lerp(basePoint,sill,.61f)+Vector3.up*1.14f;
                angle=goalAngle=Heading(along)+51;tilt=goalTilt=11;distance=goalDistance=12;PlaceCamera();
                yield return photo("Descent");
                bool motionReview=Array.IndexOf(Environment.GetCommandLineArgs(),"-rescueMotionQA")>=0;
                distance=goalDistance=8.47f;tilt=goalTilt=11;angle=goalAngle=Heading(along)+52;
                void ClimbFrame(float seconds){
                    At(seconds);
                    float progress=1-Mathf.Clamp01((seconds-52)/21);
                    focus=goal=Vector3.Lerp(basePoint,sill,.76f*progress)+Vector3.up*1.05f;
                    PlaceCamera();
                }
                if(motionReview){
                    for(int frame=0;frame<168;frame++){
                        ClimbFrame(52+frame/8f);yield return photo($"Climb{frame:D3}");
                    }
                }
                ClimbFrame(46.6f);yield return photo("Sill");
                ClimbFrame(53.1f);yield return photo("Harness");
                ClimbFrame(60);yield return photo("Rungs");
                Check(sim.TryCitizen(rescue.resident,out var patient)&&patient.Visit.Emergency&&patient.Visit.Unit>0,
                    "injured resident assigned to ambulance");
                Check(patient.Destination(localTime)==home&&patient.Activity(localTime)=="Ladder rescue",
                    "patient remains at home during descent");
                At(410);FollowOrder(wallet.civic.order);hideUI=true;FollowAt(410);yield return photo("Steam");
                Check(wallet.civic.rescue.rescued&&patient.Destination(localTime)==home,"safe at pickup before transport");
                wallet.civic.order.lines=1;wallet.civic.hydrant=false;
                At(420);yield return photo("LowPressure");
                Check(sprayLines==1&&impacts[0].flow>0&&impacts[0].flow<1,"single low pressure line");
                wallet.civic.hydrant=true;wallet.civic.order.lines=2;
                if(traffic.EngineOnSite(out var truck)){
                    focus=goal=truck.Position+truck.Forward*3+Vector3.Cross(Vector3.up,truck.Forward)*3.5f+Vector3.up*1.36f;
                    angle=goalAngle=148;distance=goalDistance=10;tilt=goalTilt=13;PlaceCamera();
                    yield return photo("Nozzle");
                    bool clear=true;
                    for(int j=0;j<traffic.Street.Count;j++){
                        var actor=traffic.Street.Items[j];
                        if(!actor.Person)continue;
                        var offset=actor.Position-truck.Position;
                        if(Math.Abs(offset.y)<1.4f&&Math.Abs(Vector3.Dot(offset,truck.Forward))<2.9f&&
                            Math.Abs(Vector3.Dot(offset,Vector3.Cross(Vector3.up,truck.Forward)))<1.25f)clear=false;
                    }
                    Check(clear,"walkers clear of engine");
                }
                if(patient.Visit.Unit>0){
                    var v=patient.Visit;
                    var snapshot=JsonUtility.FromJson<CivicLife>(JsonUtility.ToJson(wallet.civic));
                    int before=patient.Health;
                    sim.AdvanceFire(dispatch.eta);sim.Refresh();
                    Check(snapshot.rescue.resident==patient.Id&&sim.TryCitizen(patient.Id,out var booked)&&
                        booked.Health==before&&booked.Visit.Arrival==v.Arrival&&booked.Visit.Unit==v.Unit,
                        "refresh preserves casualty and booking without repeat injury");
                    Debug.Log($"Rescue dispatch {v.Dispatch} scene {v.AtScene} transport {v.LeaveScene} hospital {v.Arrival} bed {v.Bed}");
                    void MedicalPhoto(float minute){
                        At((minute-dispatch.eta)*60);
                        if(!traffic.MedicalStop(patient,minute,out var ambulance))return;
                        var side=Vector3.Cross(Vector3.up,ambulance.Forward);
                        focus=goal=ambulance.Position-ambulance.Forward*2+side*2.3f+Vector3.up*1.14f;
                        angle=goalAngle=Heading(ambulance.Forward)+(minute<v.AtBay?74:54);tilt=goalTilt=minute<v.AtBay?30:22;
                        distance=goalDistance=16;PlaceCamera();view.Rebuild(true);
                    }
                    MedicalPhoto(v.AtScene+.03f);yield return photo("Ambulance");
                    MedicalPhoto(v.AtScene+1);yield return photo("FirstAid");
                    FollowAmbulance(patient);
                    Check(subject.Id==patient.Id&&subject.Ambulance&&following,"follow ambulance selects the casualty");
                    hideUI=true;
                    At((wallet.civic.FireEnd-dispatch.eta)*60-3);yield return photo("Reboard");
                    Check(sprayLines==0,"hose shut off before departure");
                    sim.AdvanceFire(wallet.civic.FireEnd);
                    Check(wallet.civic.order.Returning&&!traffic.EngineOnSite(out _),"crew leaves with returning engine");
                    MedicalPhoto(v.LeaveScene-.392f);yield return photo("Stretcher");
                    Check(traffic.medicalStops.Exists(a=>a.Id==patient.Id&&a.VisitLot==home),"stretcher pickup");
                    if(traffic.MedicalStop(patient,v.LeaveScene-.17f,out var loading)){
                        focus=goal=loading.Position-loading.Forward*3.49f+Vector3.up*1.1f;
                        angle=goalAngle=Heading(loading.Forward)-42;tilt=goalTilt=12;
                        distance=goalDistance=6.65f;PlaceCamera();view.Rebuild(true);
                        void LoadFrame(float left)=>At((v.LeaveScene-dispatch.eta)*60-left);
                        if(motionReview){
                            for(int frame=0;frame<=144;frame++){
                                LoadFrame(16.25f-frame/12f);yield return photo($"Dock{frame:D3}");
                            }
                        }
                        LoadFrame(12.4f);yield return photo("Align");
                        LoadFrame(10.2f);yield return photo("Load");
                        LoadFrame(8.49f);yield return photo("Rails");
                        LoadFrame(6.65f);yield return photo("Latch");
                    }
                    At(((v.LeaveScene+v.AtBay)*.5f-dispatch.eta)*60);
                    yield return null;
                    Check(traffic.AtTime(patient,localTime,FastRouteRevision,out var ride)&&ride.Ambulance&&ride.Id==patient.Id,
                        "same resident transported on road");
                    if(ride.Ambulance){
                        goal=focus=ride.Center;goalDistance=distance=16;
                        goalAngle=angle=Heading(ride.Forward)-32;goalTilt=tilt=22;
                        PlaceCamera();view.Rebuild(true);yield return photo("Transfer");
                    }
                    MedicalPhoto(v.AtBay+.52f);yield return photo("Hospital");
                    MedicalPhoto(v.AtBay+.76f);yield return photo("Admissions");
                    if(traffic.MedicalStop(patient,v.AtBay+.76f,out var handoff)){
                        var right=Vector3.Cross(Vector3.up,handoff.Forward);
                        var apron=handoff.Position-handoff.Forward*4.21f;
                        var entrance=LitterDestination(handoff,patient,apron,right,true);
                        focus=goal=Vector3.Lerp(apron,entrance,Phase(.76f*60,12,54))+Vector3.up*1.02f;
                        angle=goalAngle=Heading(handoff.Forward)+72;tilt=goalTilt=12;
                        distance=goalDistance=5.75f;PlaceCamera();yield return photo("Paramedics");
                    }
                    Check(traffic.medicalStops.Exists(a=>a.Id==patient.Id&&a.VisitLot==patient.ClinicLot)&&v.Bed>0&&v.Start>=v.Arrival,
                        "hospital transfer and admission");
                    At((v.Arrival-dispatch.eta)*60+1);yield return null;yield return null;
                    Check(!traffic.medicalStops.Exists(a=>a.Id==patient.Id),"stretcher clears at admissions");
                }
                Debug.Log("Hose QA finished failures="+failures);
                yield break;
            }
            Aim(Cell(71),152);InspectLot(Cell(71));Check(HasServiceDesk&&serviceTab==0,"plant opens network");
            yield return photo("Network");
            motion=false;lossPreview=true;yield return photo("Outage");motion=true;
            Close();Aim(home,91);InspectLot(home);serviceTab=1;yield return photo("Continuity");
            serviceTab=3;scenario=3;yield return photo("Effects");
            Close();Aim(Cell(77),81);InspectLot(Cell(77));yield return photo("Yard");Close();
            var approaches=new Dictionary<int,Tile>();
            for(int z=69;z<=80;z++)for(int x=48;x<=52;x++){
                int road=Index(x,z);
                if(tiles[road].kind==Kind.Road)approaches.Add(road,tiles[road]);
            }
            Check(yardReport.active>=3&&yardReport.daysMin>0&&yardReport.daysMax>=yardReport.daysMin,"measured fill interval");
            Check(traffic.GateQueue(Cell(77),357)>0,"assigned rounds approaching shift");
            var oldCut=tiles[Cell(71)].serviceCut;
            tiles[Cell(71)].serviceCut=50;sim.Refresh();
            Check(Catalog.Supply(tiles[Cell(71)])>0&&Catalog.Funding(tiles[Cell(71)])==50,"reduced generation");
            Aim(Cell(71),32);InspectLot(Cell(71));serviceTab=2;yield return photo("Reduced");Close();
            tiles[Cell(71)].serviceCut=oldCut;sim.Refresh();
            bool kit=Architecture.StreetKit;
            try{
                hideUI=true;
                for(int k=0;k<2;k++){
                    Architecture.StreetKit=k==1;
                    for(int pass=0;pass<4;pass++){
                        localTime=pass==0?2:10;
                        if(pass>0){
                            foreach(var road in approaches)tiles[road.Key]=pass==2?default:road.Value;
                            ApplyEdit(new Edit{street=true});
                        }
                        if(pass==2)Check(traffic.GateQueue(Cell(77),357)==0,"closed yard no queue");
                        view.Changed(true);
                        string label=(k==0?"Local":"Kit")+new[]{"Idle","Busy","Interrupted","Restored"}[pass];
                        for(int j=0;j<kinds.Length;j++){
                            int id=Cell(71+j);
                            Check(tiles[id].connected==(pass!=2),label+" "+kinds[j]);
                            Aim(id,33);yield return photo(label+kinds[j]);
                        }
                    }
                }
            }finally{Architecture.StreetKit=kit;hideUI=false;}
            wallet.civic=new CivicLife{fireDay=wallet.Day,fireLot=home,engine=fire,hydrant=true};
            tiles[home].condition.fireCall=wallet.Day;
            sim.AdvanceFire(600);sim.Refresh();
            var order=wallet.civic.order;
            traffic.Signals(FastRouteRevision);traffic.PlanCalls(FastRouteRevision,600);
            int engines=0;
            for(int i=0;i<traffic.CallCount;i++){
                var call=traffic.CallAt(i);
                if(call.FireRun&&call.orderId==order.id&&call.routeVersion==order.revision&&call.callDestination==home)engines++;
            }
            Check(engines==1&&order.Active,"one matching engine "+engines+" "+order.Stage);
            if(engines==1){
                FollowOrder(order);
                Check(subject.FireRun&&following&&subject.orderId==order.id,"follow incident at street height");
                focus=goal=subject.Center;tilt=goalTilt=23;angle=goalAngle=InitialApproach(subject)+49;
                distance=goalDistance=18;PlaceCamera();view.Rebuild(true);
                yield return photo("Engine");Close();
            }
            Aim(fire,72);InspectLot(fire);serviceTab=4;yield return photo("Dispatch");
            Aim(home,129);yield return photo("Destination");
            Check(wallet.civic.order.arrival==0&&wallet.civic.order.revision==order.revision,"camera independent");
            sim.AdvanceFire(wallet.civic.FireEnd);traffic.PlanCalls(FastRouteRevision,wallet.civic.FireEnd);
            int returning=0;
            for(int i=0;i<traffic.CallCount;i++)if(traffic.CallAt(i).orderId==order.id&&traffic.CallAt(i).Returning)returning++;
            Check(returning==1&&wallet.civic.order.Returning,"same assignment on return");
            sim.AdvanceFire(1440);
            Check(wallet.civic.order.returned>0,"offscreen order returned");
            Debug.Log("Services finished failures="+failures);
        }
    }
}
