#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Haven
{
    public static class TrafficChecks
    {
        static void Check(bool ok,string why){
            if(!ok)throw new InvalidOperationException("Traffic check failed: "+why);
        }

        // Every dropped trip must have enough nearer ones to fill the pool.
        static void NearestTrips(){
            using var found=new NativeStream(4,Allocator.TempJob);
            var writer=found.AsWriter();
            var all=new List<int2>();
            for(int batch=0;batch<4;batch++){
                writer.BeginForEachIndex(batch);
                for(int i=0;i<60;i++){
                    int band=(int)(Geo.Hash((uint)all.Count)%StreetBandsJob.Bands);
                    all.Add(new int2(all.Count,i%7==0?~band:band));
                    writer.Write(all[^1]);
                }
                writer.EndForEachIndex();
            }
            using var kept=new NativeList<int2>(Allocator.TempJob);
            foreach(int limit in new[]{1,60,int.MaxValue}){
                new StreetBandsJob{found=found.AsReader(),candidates=kept,limit=limit}.Run();
                int next=0;
                foreach(var trip in all){
                    if(next<kept.Length&&kept[next].Equals(trip)){next++;continue;}
                    int nearer=0;
                    foreach(var k in kept)if(k.y>=0&&k.y<trip.y)nearer++;
                    Check(trip.y>=0&&nearer>=limit,"dropped a trip the street has room for");
                }
                Check(next==kept.Length,"trip order");
            }
        }

        static void CivicShifts(){
            const int n=16,home=7*n+4;
            var lots=new Tile[n*n];
            for(int x=2;x<13;x++)lots[8*n+x].kind=Kind.Road;
            lots[home]=new Tile{kind=Kind.Homes,level=4,people=80};
            lots[home+2*n].kind=Kind.Power;lots[home+1+2*n].kind=Kind.Water;
            lots[home+1]=new Tile{kind=Kind.School,level=1,design=1};
            lots[home+2]=new Tile{kind=Kind.Fire,level=1,design=1};
            using var city=new CitySim(lots,n);
            int seen=0;
            for(int day=0;day<2;day++,city.Step())
            foreach(int lot in new[]{home+1,home+2}){
                var crew=new List<Citizen>();
                city.Roster(lot,true,crew);
                for(int minute=0;minute<1440;minute+=20){
                    int on=0;
                    foreach(var c in crew)if(!c.Absent&&c.StartMinute<=minute&&minute<c.EndMinute)on++;
                    Check(city.PresentAt(lot,minute)==on,"civic staff on shift");
                    seen+=on;
                }
            }
            Check(seen>0,"civic sites have staff");
        }

        static void ParkingTurns(){
            var overnight=new ParkingBay();
            overnight.calendar.Add(new ParkingVisit{arrival=1435,departure=1439,driveOut=3});
            Check(!ParkingBook.Available(overnight,1,4)&&ParkingBook.Available(overnight,2,7),
                "overnight bay clearance");
            overnight.calendar.Clear();
            overnight.calendar.Add(new ParkingVisit{arrival=0,departure=6,driveIn=2});
            Check(!ParkingBook.Available(overnight,1437,1439)&&ParkingBook.Available(overnight,1410,1438),
                "early manoeuvre overlaps prior evening");
            Check(!ParkingBook.Available(overnight,-3,1)&&!ParkingBook.Available(overnight,9,1442),
                "query crossing midnight");
            var map=new Tile[Grid.Count];
            int junction=Grid.Index(20,20),start=junction-2,bay=junction+2;
            var road=new Tile{kind=Kind.Road,design=Catalog.Avenue};
            for(int p=start;p<=bay;p++)map[p]=road;
            using var city=new CitySim(map,Grid.N);
            // A driver held up on the way parks late, never early, and still
            // reaches the door on time. The route turns into the far lane.
            var held=new ParkingVisit{bay=new ParkingBay(),arrival=100,departure=300,driveIn=.2f,walkIn=1,late=.5f};
            float clock=held.Approach;
            for(float at=held.Approach;at<=held.Inside;at+=.01f){
                float then=held.Delayed(at);
                Check(then>=clock-.0001f&&then<=at+.0001f,"late parking ran backwards or early");clock=then;
            }
            Check(Mathf.Abs(held.Delayed(held.Inside)-held.Inside)<.02f&&held.Expected(100.4f)&&!held.Expected(100.6f),"late parking missed the door");
            held.search=new ParkingPath();held.search.Add(new Vector3(0,0,0));held.search.Add(new Vector3(0,0,-20));
            var lap=new List<Vector3>{new Vector3(3.48f,0,0)};held.SearchRoute(lap[0],lap);
            Check(lap.Count>6&&lap[^1]==held.search.Last&&lap.TrueForAll(p=>p.z<2),"parking search left the street");
            ParkingVisit Search(){
                var walk=new ParkingPath();walk.Add(Grid.Pos(20,20));
                var book=new ParkingBook(city,null,null,(_,_)=>walk);
                var target=new ParkingLot(start,1){fromStreet=walk};
                book.lots.Add(bay,new ParkingLot(bay,1));
                book.Queue(target,new Citizen{Id=1,Home=start-Grid.N,Work=start,Commute=10,StartMinute=540,EndMinute=1020});
                book.Finish();
                return book.Stay(1,false);
            }
            var direct=Search();
            Check(direct!=null&&!direct.Missed&&direct.lot.id==bay,"open overflow bay");
            foreach(int approach in new[]{3,1}){
                map[junction].noTurns=(ushort)TurnRules.Bit(approach,approach^2);
                var cut=Search();
                Debug.Log($"Parking turn {approach}   blocked bay reserved {!cut.Missed}");
                Check(cut.Missed,"overflow parking crossed a prohibited turn");
                // The same junction can still be entered from the north.
                for(int i=start;i<=junction;i++)map[i+Grid.N]=road;
                var around=Search();
                Check(!around.Missed&&around.lot.id==bay&&around.search.Length>direct.search.Length+10,
                    "parking search ignored a legal alternate approach");
                for(int i=start;i<=junction;i++)map[i+Grid.N]=default;
            }
        }

        static void SampleChecks(){
            // Check endpoints, duplicate marks, out-of-range samples and
            // reuse of a pedestrian pose across several identical substeps.
            var route=new List<Vector3>{Vector3.zero,Vector3.right,Vector3.right,new Vector3(1,0,5)};
            var lengths=new List<float>{0,1,1,6};
            RoadMotion.VerifySampling=true;
            try{
                foreach(float d in new[]{-1f,0f,.75f,1f,1.01f,6f,7f})
                    RoadMotion.Sample(route,lengths,d,out _,out _);
                var pedestrian=new WalkSignals();
                var clear=new TrafficProximity();
                var goal=new StreetActor{RouteMeter=5,Speed=1};
                for(int step=0;step<24;step++)
                    pedestrian.Advance(goal,route,lengths,clear,step*.1f,.1f,step>0);
            }finally{RoadMotion.VerifySampling=false;}
        }

        // Play each neighbourhood for 25 cycles. Track stops while drivers
        // are still in the queue, including those who never reach the bar.
        public static void CheckRushHour(){
            Run();
            var map=Bay.Generate(true);
            using var sim=new CitySim(map,Grid.N);
            var net=new JunctionNetwork(map);
            var index=new TrafficProximity();
            var street=new StreetIndex();
            var seen=new HashSet<int>();
            var nodes=new HashSet<int>();
            foreach(var arm in net.Arms)nodes.Add(arm.Controller);
            int crossings=0,late=0;
            float longest=0;
            foreach(var center in new[]{Grid.Pos(56,54),Grid.Pos(37,54),Grid.Pos(48,47),Grid.Pos(44,58),
                Grid.Pos(57,62),Grid.Pos(73,58),Grid.Pos(41,66),Grid.Pos(78,65),Grid.Pos(64,59),
                Grid.Pos(53,66),Grid.Pos(49,58),Grid.Pos(59,50)}){
                net=new JunctionNetwork(map);
                var flow=new ThroughTraffic(map);
                var conditions=new TrafficMonitor();
                using var routing=new RailNetwork(sim,null,false);
                float worst=0;int peak=0,passed=0;
                for(int k=0;k<8000;k++){
                    float now=28800+k*.1f;
                    if(conditions.Begin(sim,1,(int)now)){
                        foreach(var t in flow.trips)conditions.Observe(t.motion,net,(int)now);
                        conditions.Publish((int)now);
                    }
                    flow.Review(net,routing,conditions,now);
                    flow.Populate(net,center,now/3600,sim,0,true,street);
                    index.Clear();int moving=0;
                    foreach(var t in flow.trips){
                        var d=t.motion;
                        if(!d.live||d.entering)continue;
                        index.Add(d.pose,d.speed);moving++;
                    }
                    foreach(var t in flow.trips){
                        var d=t.motion;
                        if(!d.live||!d.entering)continue;
                        if(d.Enter(index,t.points,t.meters))index.Add(d.pose,d.speed);
                    }
                    peak=Mathf.Max(peak,moving);
                    net.SampleQueues(now);
                    foreach(var t in flow.trips)if(t.motion.live&&!t.motion.entering)net.Waiting(t.motion,now);
                    foreach(var t in flow.trips)if(t.motion.live&&!t.motion.entering)
                        index.Request(t.motion,t.points,t.meters,net,now);
                    foreach(var t in flow.trips){
                        var d=t.motion;
                        if(!d.live||d.entering)continue;
                        int before=d.next;
                        float wait=d.wait;
                        d.Advance(net,index,t.points,t.meters,.1f,now,t.cruise,t.length,map);
                        if(d.next>before){
                            seen.Add(net.Arms[d.stops[before].arm].Controller);
                            passed++;
                            if(wait>=32)late++;
                        }
                        worst=Mathf.Max(worst,d.wait);
                    }
                }
                longest=Mathf.Max(longest,worst);
                crossings+=passed;
                Debug.Log($"Traffic rush hour at {center}, peak {peak}, crossings {passed}, longest stop {worst:F1}s");
                Check(peak>10&&passed>400&&worst<64,"traffic stalled near "+center);
            }
            Debug.Log($"Traffic rush hour total {crossings} crossings at {seen.Count}/{nodes.Count} junctions, {late} over a cycle, longest stop {longest:F1}s");
            Check(seen.SetEquals(nodes)&&late*100<crossings,"rush hour junction coverage and wait distribution");
        }

        static void CheckFleet(){
            int previous=0;
            for(int tier=1;tier<=3;tier++){
                int premium=0;
                for(int id=1;id<=10000;id++){
                    int model=StreetVehicles.PrivateModel(id,tier);
                    Check(model>=0&&model<=5&&model!=4,"private car assigned a cab or truck");
                    if(model==1||model==5)premium++;
                }
                Check(premium>previous&&premium<1300,"private car distribution by income");
                previous=premium;
            }
            var passing=new int[8];
            for(int i=1;i<=10000;i++)passing[StreetVehicles.PassingModel(-10000-i)]++;
            Check(passing[1]+passing[5]<350&&passing[4]>0&&passing[6]>0&&passing[7]>0,"passing fleet mix");
            Debug.Log("Traffic passing fleet per 10000 by model: "+string.Join(", ",passing));
        }

        static void CheckNetworkTraffic(){
            var timing=new SignalProgram(0,true,0);
            for(int i=0;i<6;i++)timing.Observe(2,1,true);
            timing.Observe(31,0,false);
            timing.Observe(32,0,false);
            Check(timing.split==-3,"early queue missed by signal controller");
            timing.Observe(38,0,false,true);
            Check(timing.split==3,"responding vehicle lost its green");
            for(int t=0;t<320;t++){
                var a=new SignalArm{program=timing};
                var b=new SignalArm{program=timing,direction=1,axis=1};
                Check(a.Light(t*.1f)==Lamp.Red||b.Light(t*.1f)==Lamp.Red,"overlapping signal windows");
            }
            var protect=new SignalProgram(0,true,0);
            protect.Observe(1,1,false,true);
            Check(protect.split==-3,"eastbound response not prioritised");
            protect.Observe(32,0,false);
            protect.Crossing(35,11);
            protect.Observe(36,1,false,true);
            Check(protect.split==0,"response cut short a pedestrian crossing");
            var map=new Tile[Grid.Count];
            int a0=Grid.Index(21,21),b0=a0+6;
            for(int i=-4;i<=11;i++)map[a0+i]=new Tile{kind=Kind.Road,design=Catalog.Avenue};
            for(int i=0;i<=6;i++)map[a0+2*Grid.N+i]=new Tile{kind=Kind.Road,design=Catalog.Avenue};
            map[a0+Grid.N].kind=map[b0+Grid.N].kind=Kind.Road;
            var net=new JunctionNetwork(map);
            var east=net.Arms.Find(a=>a.id==a0&&a.direction==3);
            var next=net.Arms.Find(a=>a.id==b0&&a.direction==3);
            float travel=6*Grid.Size/(4.1f*50/30);
            Check(east.program!=null&&next.program!=null&&Mathf.Abs(east.Phase(100)-next.Phase(100+travel))<.01f,
                "avenue progression disagrees with speed");
            var conditions=new TrafficMonitor();
            conditions.Record(a0,49);conditions.Record(a0,20);conditions.Publish(50);
            Check(conditions.Alert(a0)?.issue==TrafficMonitor.Issue.Gridlock,"persistent queue not reported");
            using var sim=new CitySim(map,Grid.N);
            using var rail=new RailNetwork(sim,null,false);
            conditions.Begin(sim,1,100);
            conditions.Forecast(a0+3,100,true,false);
            var flow=new ThroughTraffic(map);
            var trip=flow.trips[0];
            trip.heading=trip.exit=1;
            for(int i=-4;i<=11;i++)trip.cells.Add(a0+i);
            flow.SampleGrid(trip);
            var driver=trip.motion;
            driver.Start(net,trip.points,trip.meters,new StreetActor{Id=-15003,Kind=StreetKind.Driver},2);
            driver.entering=false;driver.Position(trip.points,trip.meters);
            var position=driver.pose.Position;
            Check(flow.Reroute(trip,net,rail,conditions)&&!trip.cells.Contains(a0+3)&&
                trip.cells[^1]==a0+11,"crash detour lost destination");
            driver.Position(trip.points,trip.meters);
            Check((position-driver.pose.Position).sqrMagnitude<.0001f,"detour moved car");
            conditions.Record(a0,27);conditions.Publish(100);
            conditions.Begin(sim,1,101);conditions.Publish(101);
            Check(conditions.Alert(a0)==null,"stale queue after cars cleared");
            conditions.Begin(sim,1,160);conditions.Record(a0,28);conditions.Publish(160);
            conditions.Begin(sim,1,161);conditions.Publish(161);
            Check(conditions.Alert(a0)?.issue==TrafficMonitor.Issue.Recurring,"missed repeat queue");

            map[a0-1].lanes=0x3322;map[a0-1].turns=1;
            Check(LaneConnections.SelectStream(map,new[]{a0-1,a0,a0+Grid.N},0,0)==1&&
                LaneConnections.SelectStream(map,new[]{a0-1,a0,a0-Grid.N},0,1)==0,"turn lane choice");
            Debug.Log("Traffic adaptive timing, progression, live detour, lane choice and queue monitoring passed");
        }

        // A vehicle and the person on foot it waits for must both get through.
        // Each used to stop just inside the other's clearance, for good.
        static void CheckStandoff(Tile[] map,JunctionNetwork network,List<Vector3> path,List<float> meters,StreetActor car){
            var index=new TrafficProximity();
            foreach(bool coach in new[]{false,true})
            foreach(var (x,heading) in new[]{(.1f,Vector3.back),(1.43f,Vector3.back),(-3f,new Vector3(.84f,0,-.54f)),
                (3f,new Vector3(-.6f,0,-.8f)),(3f,Vector3.left)}){
                string where=$"{(coach?"coach":"car")} and walker from {x} heading {heading}";
                var start=path[0]+new Vector3(x,0,coach?13:9);
                var route=new List<Vector3>{start,start+heading.normalized*24};
                var lengths=new List<float>{0,24};
                var walk=new WalkSignals();
                var person=new StreetActor{Id=39,Kind=StreetKind.Walker,Position=start,Forward=heading.normalized,Speed=1.2f};
                walk.Stage(person,1);person.RouteMeter=24;
                var driver=new RoadMotion();driver.Start(network,path,meters,car,0);
                var bus=new StreetActor{Kind=StreetKind.Bus,Key=3,Position=path[0],Forward=car.Forward};
                float speed=4;
                for(int k=0;k<700;k++){
                    index.Clear();index.Add(walk.pose,walk.pose.Speed);
                    if(coach)index.Add(bus,speed);else index.Add(driver.pose,driver.speed);
                    walk.Advance(person,route,lengths,index,k*.1f,.1f);
                    if(coach){
                        var next=bus;next.Position+=bus.Forward*.4f;
                        speed=index.Closing(bus,next,0,out _)?0:4;
                        if(speed>0)bus=next;
                    }else driver.Advance(network,index,path,meters,.1f,0,4.6f,200,map);
                    var d=walk.pose.Position-(coach?bus:driver.pose).Position;
                    Check(Mathf.Max(Mathf.Abs(d.z)-(coach?5.25f:2.29f),Mathf.Abs(d.x)-(coach?1.3f:.97f))>.1f,"clearance, "+where);
                }
                Check(walk.pose.RouteMeter>23.9f,"stuck walker, "+where);
                Check((coach?bus.Position.z-path[0].z:driver.progress)>60,"stuck driver, "+where);
            }
        }

        public static void Run(){
            CheckNetworkTraffic();
            CheckFleet();
            SampleChecks();
            ParkingTurns();
            NearestTrips();
            CivicShifts();
            int i=0;
            while(i<Grid.Count && RoadQueues.Accident(i,17,70)==0)i++;
            Check(i<Grid.Count && RoadQueues.Accident(i,17,0)==0,"risk follows road demand");
            var start=RoadQueues.Accident(i,17,70);
            var normal=new RoadQueues{Morning=55,Evening=65};
            var baseline=new BusNetwork.Profile(normal);
            normal.CrashStart=start;
            var incident=new BusNetwork.Profile(normal);
            Check(!incident.Matches(baseline) && incident.Loss(start)>baseline.Loss(start),"bus delay and cache");
            Check(incident.Loss(start-1)==baseline.Loss(start-1) &&
                incident.Loss(start+36)==baseline.Loss(start+36) &&
                RoadQueues.Delay(start,start+35)<RoadQueues.Delay(start,start+20),"queue discharge");
            var map=new Tile[Grid.Count];
            for(int z=5;z<26;z++)map[Grid.Index(10,z)].kind=Kind.Road;
            var network=new JunctionNetwork(map);
            var origin=Grid.Pos(10,10)+Vector3.right*1.74f;
            var path=new List<Vector3>{origin,origin+Vector3.forward*200};
            var meters=new List<float>{0,200};
            var index=new TrafficProximity();
            var driver=new RoadMotion();
            var car=new StreetActor{Kind=StreetKind.Driver,Id=-10001,Model=2,Speed=4.6f,
                Position=origin,Forward=Vector3.forward};
            foreach(int side in new[]{-1,0,1}){
                var bend=new List<Vector3>{origin,origin+Vector3.forward*7,
                    origin+Vector3.forward*7+(side==0?Vector3.forward:Vector3.right*side)*20};
                var spans=new List<float>{0,7,27};
                var probe=new RoadMotion();
                probe.StartWithStops(car,0);
                index.Clear();
                probe.Advance(network,index,bend,spans,.1f,0,4,27,map);
                Check(probe.pose.Indicator==side,"approach indicator "+side);
            }
            var truck=car;
            truck.Id=-10002;truck.Model=6;truck.Position+=Vector3.forward*14;
            var oncoming=car;
            oncoming.Id=-10003;oncoming.Forward=Vector3.back;
            oncoming.Position+=Vector3.forward*62-Vector3.right*3.48f;
            void Tick(bool opposing){
                index.Clear();index.Add(driver.pose,driver.speed);index.Add(truck,2.45f);
                if(opposing)index.Add(oncoming,5);
                driver.Advance(network,index,path,meters,.1f,0,4.6f,200,map);
            }
            driver.Start(network,path,meters,car,0);
            Tick(true);
            Check(!driver.pose.Passing,"oncoming car");
            map[Grid.Index(11,12)].kind=Kind.Road;
            Tick(false);
            Check(!driver.pose.Passing,"side road");
            map[Grid.Index(11,12)].kind=Kind.Empty;
            bool left=false,merged=false;
            for(int step=0;step<140;step++){
                Tick(false);
                truck.Position+=Vector3.forward*.245f;
                left|=driver.pose.Position.x<origin.x-3.4f;
                merged|=driver.pose.ReturningToLane;
                var delta=truck.Position-driver.pose.Position;
                Check(Mathf.Abs(delta.z)>5.2f||Mathf.Abs(delta.x)>2.1f,"passing clearance");
            }
            Check(left&&merged&&!driver.pose.Passing&&driver.pose.Position.x==origin.x&&
                driver.pose.Position.z>truck.Position.z+7,"complete pass and return");

            CheckStandoff(map,network,path,meters,car);

            // Test steering and braking in addition to the gap query.
            var fire=truck;fire.Response=ResponseKind.Fire;fire.Position=origin-Vector3.forward*16;
            car.Tile=Grid.Index(10,10);
            map[car.Tile].busMask=1; // no curb parking on this block
            driver.Start(network,path,meters,car,0);
            index.Clear();index.Add(fire,5);
            for(int k=0;k<12;k++)driver.Advance(network,index,path,meters,.1f,0,4.6f,200,map);
            Check(driver.pose.Hold==TrafficHold.Response&&driver.pose.Position.x>origin.x+.6f&&
                driver.speed<3,"yield and brake for fire engine");
            index.Clear();
            for(int k=0;k<14;k++)driver.Advance(network,index,path,meters,.1f,0,4.6f,200,map);
            Check(driver.pose.Position.x==origin.x&&driver.speed>3,"return after emergency");
            map[car.Tile].busMask=0;
            var arriving=car;arriving.Position=origin+Vector3.forward*18;
            driver.Start(network,path,meters,arriving,18);
            index.Add(new StreetActor{Kind=StreetKind.Bus,Position=arriving.Position,Forward=car.Forward},0);
            Check(driver.Enter(index,path,meters)&&driver.progress<11&&driver.speed==0,"join behind occupied bus");

            // Green light, but the last car beyond the intersection leaves
            // less than one vehicle length past the far crosswalk.
            var arm=new SignalArm{stop=7.64f,id=12};
            int slot=network.Arms.Count;
            network.Arms.Add(arm);
            driver.Start(network,path,meters,car,0);
            driver.stops.Add(new StopMark{arm=slot,distance=8});
            truck.Position=origin+Vector3.forward*31;
            index.Clear();index.Add(truck,0);
            driver.Advance(network,index,path,meters,.1f,32-arm.Offset+1,4.6f,200,map);
            Check(driver.pose.Hold==TrafficHold.Junction,"blocked green beyond braking horizon");
            index.Clear();
            driver.Advance(network,index,path,meters,.1f,32-arm.Offset+2,4.6f,200,map);
            Check(driver.pose.Hold==TrafficHold.None,"exit clears");
            // A stop needs a complete halt, then a release independent of lamp phase.
            arm.sign=RoadSign.Stop;arm.rules=0x55;arm.direction=2;
            arm.center=origin+Vector3.forward*23;
            arm.approach=Vector3.forward;
            network.Arms[slot]=arm;
            driver.Start(network,path,meters,car,0);
            driver.stops.Add(new StopMark{arm=slot,distance=15});
            int stopped=0;
            for(int k=0;k<300;k++){
                driver.Advance(network,index,path,meters,.05f,k*.05f,4,200,map);
                if(driver.pose.Hold==TrafficHold.Sign&&driver.speed<.1f)stopped++;
            }
            Check(stopped>=22&&driver.progress>30,"stop and release");
            arm.sign=RoadSign.Yield;
            truck.Position=arm.center-Vector3.right*14;
            truck.Forward=Vector3.right;index.Add(truck,4);
            Check(index.GiveWay(car,arm,0xee),"yield to crossing traffic");
            index.Clear();
            Check(!index.GiveWay(car,arm,0xee),"clear crossing");
            int junction=Grid.Index(10,12);
            map[junction-1].kind=map[junction+1].kind=Kind.Road;
            int mask=Junction.Approaches(map,junction);
            Check(Junction.Suggested(map,junction,mask)==0x55,"equal roads");
            map[junction+1].design=Catalog.Avenue;
            Check(Junction.Suggested(map,junction,mask)==0xee,"avenue priority");
            var localRoads=new Tile[Grid.Count];
            foreach(int offset in new[]{0,1,-1,Grid.N})localRoads[junction+offset]=new Tile{kind=Kind.Road,level=1};
            int control=Junction.LocalSigns(localRoads,junction);
            Check(Junction.Rule(control,0)==RoadSign.Stop&&Junction.Rule(control,1)==RoadSign.Priority&&
                Junction.Rule(control,3)==RoadSign.Priority,"side street stops at T");
            localRoads[junction-Grid.N]=localRoads[junction];
            Check(Junction.LocalSigns(localRoads,junction)==0,"standard crossroads keep lights");
            localRoads[junction].corridor=12;
            Check(Junction.LocalSigns(localRoads,junction)==Junction.AllStop,"local crossroads stop");
            localRoads[junction].junction=Junction.Lights;
            Check(Junction.LocalSigns(localRoads,junction)==0,"manual lights preserved");
            CheckBend(map);
            CheckStreetRules();
            Debug.Log("Traffic checks passed");
        }

        // Three roads meet around a triangular island on Port Azure's west
        // bend. There are three graph nodes, but only three inbound lanes.
        static void CheckBend(Tile[] map){
            int corner=Grid.Index(37,54),west=corner-1,south=corner-Grid.N;
            map[corner].kind=map[corner+1].kind=map[west+Grid.N].kind=Kind.Road;
            Curves.Seed(map);
            var network=new JunctionNetwork(map);
            int owner=network.Group(corner);
            Check(owner!=0&&network.Group(west)==owner&&network.Group(south)==owner,"shared bend controller");
            int count=0;
            var path=new List<Vector3>();
            var meters=new List<float>();
            var marks=new List<StopMark>();
            for(int i=0;i<network.Arms.Count;i++){
                var arm=network.Arms[i];
                if(arm.Controller!=owner)continue;
                count++;
                int q=arm.id==south?2:arm.id==west?0:1;
                Check(arm.direction==q,"internal stop on bend");
                int entry=Junction.Neighbour(arm.id,q);
                var post=SignalArt.Post(network,i,out _);
                float clearance=float.MaxValue;
                path.Clear();meters.Clear();
                void Lane(int tile,int from,int to){
                    for(int j=path.Count==0?0:1;j<=24;j++){
                        Curves.Sample(map,tile,from,to,j/24f,1.74f,out var p,out var forward);
                        var midpoint=p-MappedStreets.Right(forward)*1.74f;
                        clearance=Mathf.Min(clearance,Vector3.Distance(post,midpoint));
                        int k=path.Count;
                        meters.Add(k==0?0:meters[k-1]+Vector3.Distance(p,path[k-1]));
                        path.Add(p);
                    }
                }
                Lane(entry,q^2,q^2);
                Lane(arm.id,q^2,arm.id==west?1:arm.id==corner?3:0);
                if(arm.id==south)Lane(corner,0,1);
                Check(clearance>arm.halfWidth+.22f,"mast in traffic lane");
                network.Collect(path,meters,marks);
                Check(marks.Count==1&&marks[0].arm==i,"missing or repeated stop on bend");
                RoadMotion.Sample(path,meters,marks[0].distance,out var at,out var heading);
                var stripe=arm.center-arm.approach*arm.stop+MappedStreets.Right(arm.approach)*1.74f;
                Check(Vector3.Distance(at,stripe)<.18f&&Vector3.Dot(heading,arm.approach)>.97f,"bar off incoming lane");
            }
            Check(count==3,"expected three external signals");
            map[corner].junction=Junction.AllStop;
            network=new JunctionNetwork(map);
            Check(network.Arms.FindAll(a=>a.id==corner&&a.sign==RoadSign.Stop).Count==3,"manual stop signs");
            Debug.Log("Bend checks passed. Three external signals, clear curbs, one stop per route and manual signs.");
        }

        // Recreate two movements sharing the same green. A left-turning coach
        // has a much wider swept path than its centreline suggests.
        static void CheckBusTurn(Tile[] map,JunctionNetwork network,SignalArm arm){
            int node=arm.id;
            const float dt=.1f;
            var path=new List<Vector3>();
            var meters=new List<float>{0,48};
            Vector3 lane=arm.center+Vector3.right*1.74f;
            path.Add(lane-Vector3.forward*24);path.Add(lane+Vector3.forward*24);
            StreetActor Coach(float t){
                Curves.Sample(map,node,2,1,t,1.74f,out var p,out var f);
                return new StreetActor{Kind=StreetKind.Bus,Key=40,Position=p,Forward=f};
            }
            var traffic=new TrafficProximity();
            void Run(float start,bool trapped){
                var car=new StreetActor{Id=72,Model=1,Kind=StreetKind.Driver,
                    Position=path[0]+Vector3.forward*start,Forward=Vector3.forward};
                var driver=new RoadMotion();
                driver.Start(network,path,meters,car,start);
                float turn=0;
                bool blocked=false,guarded=false;
                float rearLimit=0;
                var behind=new StreetActor{Kind=StreetKind.Walker,Id=123,Forward=Vector3.right};
                for(int step=0;step<550;step++){
                    var bus=Coach(turn);
                    traffic.Clear();traffic.Add(driver.pose,driver.speed);
                    if(turn<1){
                        var proposed=Coach(Mathf.Min(1,turn+.014f));
                        if(traffic.Closing(bus,proposed,0,out _)){
                            bus.Hold=TrafficHold.Queue;blocked=true;
                        }else{turn=Mathf.Min(1,turn+.014f);bus=proposed;bus.Speed=2;}
                        traffic.Add(bus,bus.Speed);
                        traffic.ReserveCoachTurn(node);
                    }
                    if(trapped&&blocked&&!guarded){
                        rearLimit=driver.progress-.5f;
                        behind.Position=path[0]+Vector3.forward*(rearLimit-2.8f);
                        guarded=true;
                    }
                    if(guarded&&step<80)traffic.Add(behind,0);
                    float now=33-arm.Offset+step*dt;
                    traffic.Request(driver,path,meters,network,now);
                    driver.Advance(network,traffic,path,meters,dt,now,3.5f,48,map);
                    if(guarded&&step<80)Check(driver.progress>=rearLimit-.02f,"reversed into pedestrian");
                    if(!trapped&&turn<1)Check(driver.progress<=24-arm.stop-RoadMotion.Nose(car)+.02f,"driver crossed into a bus turn");
                    if(turn>=1&&driver.progress>32)break;
                }
                Check(!trapped||blocked,"test must exercise a blocked bus");
                Check(turn>=1&&driver.progress>32,$"coach and driver both clear the junction (turn {turn}, car {driver.progress}, hold {driver.pose.Hold}, wait {driver.wait})");
            }
            Run(12,false);
            Run(21,true);
        }

        static void CheckStreetRules(){
            var index=new TrafficProximity();
            var car=new StreetActor{Id=25,Kind=StreetKind.Driver,Model=1,Forward=Vector3.forward,Speed=3};
            var bus=new StreetActor{Kind=StreetKind.Bus,Key=7,Forward=Vector3.right,
                Position=new Vector3(4.9f,0,4)};
            var merging=car;merging.Id=83;merging.Position=new Vector3(3,0,-4);
            index.Add(merging,5);
            Check(index.MergeBusy(car,Vector3.forward,2.8f)&&!index.MergeBusy(car,Vector3.forward,-2.8f),
                "merge ignored a closing car or blocked the empty lane");
            index.Clear();
            var next=car;next.Position=Vector3.forward*.55f;
            index.Add(bus,0);
            Check(index.Closing(car,next,.1f,out _),"outside corner against bus tail");
            index.Clear();bus.Position+=Vector3.up*5;index.Add(bus,0);
            Check(!index.Closing(car,next,.1f,out _),"separate decks");

            var truck=car;truck.Id=-10941;truck.Model=6;truck.Response=ResponseKind.Fire;
            truck.Position=Vector3.back*19;
            index.Clear();index.Add(truck,5);
            Check(index.Corridor(car,0)>.5f,"clear a path for fire engine");
            var pulled=car;pulled.Position=Vector3.right*.65f;index.Add(pulled,.4f);
            Check(index.Corridor(truck,0)<-1.6f,"fire engine can pass");
            var opposing=car;opposing.Id=42;opposing.Forward=Vector3.back;
            opposing.Position=new Vector3(-3.48f,0,16);index.Add(opposing,5);
            Check(index.Corridor(truck,0)==0,"no emergency pass into oncoming lane");

            var map=new Tile[Grid.Count];
            int node=Grid.Index(9,9);
            for(int i=-3;i<=3;i++){
                map[node+i].kind=Kind.Road;
                map[node+i*Grid.N].kind=Kind.Road;
            }
            var network=new JunctionNetwork(map);
            int slot=network.Arms.FindIndex(a=>a.id==node&&a.approach==Vector3.forward);
            Check(slot>=0,"test arm");
            var arm=network.Arms[slot];
            CheckBusTurn(map,network,arm);
            float green=33-arm.Offset;
            RoadMotion Driver(int id,bool turn,out List<Vector3> p,out List<float> d){
                var f=turn?Vector3.forward:Vector3.back;
                var start=arm.center+MappedStreets.Right(f)*1.74f;
                p=new List<Vector3>{start-f*15,start,turn?start-Vector3.right*24:start+f*24};
                d=new List<float>{0,15,39};
                var a=car;a.Id=id;a.Forward=f;a.Position=p[0];
                var m=new RoadMotion();m.Start(network,p,d,a,0);
                return m;
            }
            var turning=Driver(101,true,out var bend,out var curve);
            var straight=Driver(103,false,out var road,out var length);
            var load=new ApproachLoad();
            for(int i=0;i<3;i++)load.Add(Driver(400+i,true,out _,out _));
            Check(load.Full(turning,network)&&!load.Full(straight,network),"busy approach blocked unrelated trips");
            load.Clear();
            Check(!load.Full(turning,network),"drained approach did not reopen");
            for(int i=0;i<2;i++){
                index.Clear();
                if(i==0)index.Request(turning,bend,curve,network,green);
                index.Request(straight,road,length,network,green);
                if(i==1)index.Request(turning,bend,curve,network,green);
                Check(index.Denied(turning,out _)&&!index.Denied(straight,out _),"turn gives way regardless of iteration order");
            }

            var emergency=Driver(503,true,out var response,out var route);
            emergency.pose.Response=ResponseKind.Fire;
            index.Clear();index.Request(emergency,response,route,network,green);
            index.Request(straight,road,length,network,green);
            Check(!index.Denied(emergency,out _)&&index.Denied(straight,out var reason)&&reason==TrafficHold.Response,
                "oncoming traffic must yield to emergency turn");
            index.Clear();
            var walker=new StreetActor{Id=805,Kind=StreetKind.Walker,Position=response[1],Forward=Vector3.right};
            index.Add(walker,0);index.Request(emergency,response,route,network,green);
            Check(index.Denied(emergency,out var stop)&&stop==TrafficHold.Crossing,"emergency priority displaced a pedestrian");
            index.Clear();index.Request(emergency,response,route,network,green+16);
            emergency.Advance(network,index,response,route,.1f,green+16,5,39,map);
            Check(emergency.pose.Hold==TrafficHold.Signal,"emergency ran a red light");

            // When green ends while both drivers are inside their braking
            // distance, the left turn must still yield to the through car.
            float amber=green+11.5f;
            foreach(var m in new[]{turning,straight}){
                m.progress=m.stops[0].distance-RoadMotion.Nose(m.pose)-1;
                m.Position(m==turning?bend:road,m==turning?curve:length);
            }
            index.Clear();index.Add(turning.pose,turning.speed);index.Add(straight.pose,straight.speed);
            index.Request(turning,bend,curve,network,amber);
            index.Request(straight,road,length,network,amber);
            turning.Advance(network,index,bend,curve,.1f,amber,4,39,map);
            straight.Advance(network,index,road,length,.1f,amber,4,39,map);
            Check(turning.committed<0&&straight.committed==0,"amber admitted conflicting movements");

            // A turn that has already missed a cycle must retain priority
            // while reacting and until the rear clears the oncoming path.
            var head=Driver(501,true,out var turnPath,out var turnMeters);
            var other=Driver(502,false,out var throughPath,out var throughMeters);
            foreach(var m in new[]{head,other}){
                m.progress=m.stops[0].distance-RoadMotion.Nose(m.pose)-.08f;
                m.speed=0;m.wait=m==head?35:33;
                m.Position(m==head?turnPath:throughPath,m==head?turnMeters:throughMeters);
            }
            float bar=other.progress+.08f;
            for(int step=0;step<110;step++){
                float now=green+step*.1f;
                index.Clear();index.Add(head.pose,head.speed);index.Add(other.pose,other.speed);
                index.Request(other,throughPath,throughMeters,network,now);
                index.Request(head,turnPath,turnMeters,network,now);
                head.Advance(network,index,turnPath,turnMeters,.1f,now,4,39,map);
                other.Advance(network,index,throughPath,throughMeters,.1f,now,4,39,map);
                if(head.progress<17)Check(other.progress<=bar+.01f,"oncoming traffic entered an occupied turn");
            }
            Check(head.progress>25&&other.progress>bar+4,"waiting turn and oncoming driver both clear green");
            Check(!head.AtJunction(network),"forecast delay should resume beyond the junction");

            // The game advances vehicles on worker threads. Queues, turns and
            // signals must come out exactly as they do in a plain loop.
            (RoadMotion m,List<Vector3> p,List<float> d)[] Fleet(){
                var cars=new (RoadMotion,List<Vector3>,List<float>)[12];
                for(int i=0;i<cars.Length;i++){
                    var m=Driver(200+i,i%2==0,out var p,out var d);
                    m.progress=i/2*6.4f;m.Position(p,d);
                    cars[i]=(m,p,d);
                }
                return cars;
            }
            var fleets=new[]{Fleet(),Fleet()};
            int queued=0;
            for(int step=0;step<600;step++){
                float now=green+step*.1f;
                for(int k=0;k<2;k++){
                    var cars=fleets[k];
                    index.Clear();
                    foreach(var c in cars)index.Add(c.m.pose,c.m.speed);
                    foreach(var c in cars)index.Request(c.m,c.p,c.d,network,now);
                    void Move(int i)=>cars[i].m.Advance(network,index,cars[i].p,cars[i].d,.1f,now,4,39,map);
                    if(k==0)for(int i=0;i<cars.Length;i++)Move(i);
                    else System.Threading.Tasks.Parallel.For(0,cars.Length,Move);
                }
                for(int i=0;i<fleets[0].Length;i++){
                    var one=fleets[0][i].m;var two=fleets[1][i].m;
                    if(one.pose.Hold!=TrafficHold.None)queued++;
                    Check(one.progress==two.progress&&one.speed==two.speed&&one.pose.Hold==two.pose.Hold&&
                        one.pose.Position.Equals(two.pose.Position)&&one.pose.Forward.Equals(two.pose.Forward),
                        $"threaded vehicle {i} diverged at step {step}");
                }
            }
            Check(queued>0,"threaded vehicles never interacted");

            var walk=new WalkSignals();
            var stripe=arm.center-arm.approach*6.26f;
            var path=new List<Vector3>{stripe-Vector3.right*6,stripe+Vector3.right*6};
            walk.Route(network,new WalkField(map,null),path,null,0);
            Check(walk.Count==1,"crosswalk detected");
            var meters=new List<float>{0};
            for(int i=1;i<path.Count;i++)meters.Add(meters[i-1]+Vector3.Distance(path[i],path[i-1]));
            walk.Distances(meters);
            var pedestrian=new StreetActor{Id=39,Kind=StreetKind.Walker,Forward=Vector3.right,Position=path[0],Speed=1};
            index.Clear();walk.Stage(pedestrian,1);pedestrian.RouteMeter=12;
            for(int i=0;i<35;i++)walk.Advance(pedestrian,path,meters,index,green+.1f*i,.1f);
            Check(walk.pose.Hold==TrafficHold.Signal&&walk.pose.Speed==0&&walk.pose.Position.x<stripe.x-3.6f,"wait at curb");
            truck.Position=stripe;index.Add(truck,4);
            walk.Advance(pedestrian,path,meters,index,green+16,.1f);
            Check(walk.pose.Hold==TrafficHold.Crossing,"occupied crosswalk");
            index.Clear();
            for(int i=0;i<95;i++)walk.Advance(pedestrian,path,meters,index,green+16+.1f*i,.1f);
            Check(walk.pose.Position.x>stripe.x+4,"clear crossing on walk phase");
            Debug.Log("Street checks passed. Bus tail, grade separation, fire engine, turning order, threaded vehicles, pedestrian signal and crossing.");
        }
    }
}
#endif
