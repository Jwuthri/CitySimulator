#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Haven
{
    public static class TrafficChecks
    {
        static void Check(bool ok,string why){
            if(!ok)throw new InvalidOperationException("Traffic check failed: "+why);
        }

        static void ParkingTurns(){
            var map=new Tile[Grid.Count];
            int junction=Grid.Index(20,20),start=junction-2,bay=junction+2;
            var road=new Tile{kind=Kind.Road,design=Catalog.Avenue};
            for(int p=start;p<=bay;p++)map[p]=road;
            using var city=new CitySim(map,Grid.N);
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

        public static void Run(){
            SampleChecks();
            ParkingTurns();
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
            for(int i=0;i<2;i++){
                index.Clear();
                if(i==0)index.Request(turning,bend,curve,network,green);
                index.Request(straight,road,length,network,green);
                if(i==1)index.Request(turning,bend,curve,network,green);
                Check(index.Denied(turning,out _)&&!index.Denied(straight,out _),"turn gives way regardless of iteration order");
            }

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
            Debug.Log("Street checks passed. Bus tail, grade separation, fire engine, turning order, pedestrian signal and crossing.");
        }
    }
}
#endif
