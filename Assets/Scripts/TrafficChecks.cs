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

        public static void Run(){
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
            Debug.Log("Traffic checks passed");
        }
    }
}
#endif
