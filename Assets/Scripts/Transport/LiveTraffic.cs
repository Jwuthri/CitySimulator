using UnityEngine;
using static UnityEngine.Mathf;
using System.Collections.Generic;
using Unity.Jobs;

namespace Haven
{
    public sealed partial class Transit
    {
        struct Body
        {
            internal RoadMotion driver;
            internal List<Vector3> path;
            internal List<float> meters;
            internal float goal,cruise;
            internal bool selected,controlled,tunnelRoute;
        }
        struct Other
        {
            internal StreetActor actor,goal;
            internal Journey journey;
            internal float gait;
            internal bool selected;
        }

        struct TripSample
        {
            internal StreetActor actor;
            internal float gait;
            internal bool found;
        }
        readonly TripSample[] samples=new TripSample[Capacity];
        readonly int[] walkers=new int[Capacity+1];

        // Each worker owns one journey's sampling cache. Always stage in
        // pool order after the join, including on the first tick after a zoom.
        struct SampleJob:IJobParallelFor
        {
            public int selected;
            public void Execute(int i){
                var city=AdvanceJob.city;
                var j=city.pool[i];
                if(j.id==0||j.id==selected||!j.IndependentTrip(city.hour*60))return;
                ref var result=ref city.samples[i];
                result.found=j.SampleCrowd(city.sim,city.hour,out result.actor,out result.gait);
            }
        }

        void StageTrips(int selected,bool parallel){
            if(parallel){
                AdvanceJob.city=this;
                new SampleJob{selected=selected}.Schedule(pool.Length,16).Complete();
            }
            for(int i=0;i<pool.Length;i++){
                var j=pool[i];
                if(j.id==0||j.id==selected)continue;
                if(parallel&&j.IndependentTrip(hour*60)){
                    ref var result=ref samples[i];
                    if(result.found)Stage(j,result.actor,result.gait,false);
                }else if(j.SampleCrowd(sim,hour,out var a,out float gait))Stage(j,a,gait,false);
            }
        }

        void WalkStep(int i,float now,float dt,bool continued){
            ref var b=ref others[i];var j=b.journey;
            j.walk.Advance(b.goal,j.path,j.meters,nearby,now,dt,continued,rainStreets);
            b.actor=j.walk.pose;b.gait=j.walk.Gait;
        }

        // A driver writes only its own motion and reads this tick's snapshot,
        // so the result is the same on any thread and in any order.
        struct AdvanceJob:IJobParallelFor
        {
            internal static Transit city;
            internal float dt,now,rain;
            internal int walkCount;
            internal bool continued;
            public void Execute(int i){
                if(i>=city.bodyCount){
                    // Pack lightweight walk updates into the same job as the
                    // drivers. Both read the same immutable proximity snapshot.
                    int start=(i-city.bodyCount)*4;
                    for(int k=start;k<Min(start+4,walkCount);k++)
                        city.WalkStep(city.walkers[k],now,dt,continued);
                    return;
                }
                ref var b=ref city.moving[i];
                b.driver.Advance(city.junctions,city.nearby,b.path,b.meters,dt,now,b.cruise,b.goal,city.sim.Tiles,rain:rain);
            }
        }

        readonly Body[] moving=new Body[Capacity+ThroughTraffic.Limit+1];
        readonly Other[] others=new Other[Capacity+1];
        readonly TrafficProximity nearby=new TrafficProximity();
        internal JunctionNetwork junctions;
        internal readonly TrafficMonitor Conditions=new();
        internal RailNetwork Routing;
        void UpdateConditions(int routes){
            Conditions.Works(workWindows,sim.Tiles,sim.State.Day*24+hour);
            int second=(int)CitySecond;
            if(!Conditions.Begin(sim,routes,second))return;
            if(LocalTraffic&&junctions!=null&&signalRevision==routes&&CitySecond-lastSecond>=0&&CitySecond-lastSecond<=2)
                for(int i=0;i<bodyCount;i++)Conditions.Observe(moving[i].driver,junctions,second);
            Conditions.Publish(second);
        }
        ThroughTraffic through;
        SignalArt lights;
        int frame,bodyCount,otherCount;
        double lastSecond=-1;
        internal bool LocalTraffic;
        internal double CitySecond;
        int signalRevision=-1;

        internal bool verifyStops;
        internal int checkedRoutes;
        readonly List<StopMark> referenceStops=new();
        void CheckStops(Journey j){
            junctions.Collect(j.path,j.meters,referenceStops);
            var actual=j.drive.stops;
            if(actual.Count!=referenceStops.Count)throw new System.InvalidOperationException("Stop count changed");
            for(int k=0;k<actual.Count;k++){
                var a=actual[k];var b=referenceStops[k];
                if(a.arm!=b.arm||a.distance!=b.distance||a.left!=b.left)
                    throw new System.InvalidOperationException("Stop geometry changed");
            }
            checkedRoutes++;
        }

        void Stage(Journey j,StreetActor a,float gait,bool priority)
        {
            var m=j.drive;
            if(a.Kind==StreetKind.Walker&&a.Parking==ParkingPhase.None&&
                !(a.AtEntrance&&a.RouteMeter<.01f)&&
                (a.Phase==RidePhase.None||a.Phase==RidePhase.ToStop||a.Phase==RidePhase.LastWalk||a.Phase==RidePhase.Transfer)){
                j.walk.Stage(a,frame);
                if(Conditions.HasFlood&&rainStreets!=null&&a.Phase==RidePhase.None)ReviewWalk(j);
                others[otherCount++]=new Other{journey=j,goal=a,actor=j.walk.pose,
                    gait=j.walk.Gait,selected=priority};
                return;
            }
            // Timetable sampling remains authoritative for transit, parking
            // and indoor handoffs. Unused time at the arrival end of a drive
            // can absorb queues before the reserved parking maneuver begins.
            // A driver still looking for a space is ordinary traffic.
            bool behind=m.live&&m.stamp==frame-1&&j.Behind(a,hour*60);
            if(behind){a.Parking=ParkingPhase.Searching;a.RouteMeter=j.meters[^1];a.Bay=0;a.Steering=0;j.scheduledSpeed=0;}
            bool looking=a.Parking==ParkingPhase.Searching;
            if(a.Kind!=StreetKind.Driver || a.Parking!=ParkingPhase.None&&!looking ||
               j.length<2 || a.AtEntrance && (a.RouteMeter<.01f || !m.live ||
               m.stamp!=frame-1 || m.progress>=j.meters[^1]-.02f)){
                m.live=false;
                others[otherCount++]=new Other{actor=a,gait=gait,selected=priority};
                return;
            }
            if(!m.live||m.stamp!=frame-1){
                if(j.stopNetwork==junctions){
                    if(verifyStops)CheckStops(j);
                    m.StartWithStops(a,a.RouteMeter);
                }else m.Start(junctions,j.path,j.meters,a,a.RouteMeter);
            }
            if(!behind)j.OnTime();
            if(Conditions.Restricted&&m.stamp==frame-1&&!a.Ambulance)j.ReviewRoad(this,a.TaxiEmpty);
            m.stamp=frame;
            float lag=Max(0,a.RouteMeter-m.progress);
            if(m.progress<=a.RouteMeter||m.pose.Hold!=TrafficHold.None){
                a.ResumeMinute=0;
                // Avoid changing a selected driver's identity or position
                // when switching between the trip card and the normal view.
                a.Position=m.pose.Position;a.Forward=m.pose.Forward;
                a.Speed=m.speed;a.Tile=m.pose.Tile;a.Hold=m.pose.Hold;
                a.Braking=m.pose.Braking;a.Indicator=m.pose.Indicator;
            }
            if(a.Taxi&&(lag>.53f||a.Speed>.2f))a.DoorFraction=0;
            a.Roll=m.pose.Roll;a.Pitch=m.pose.Pitch;a.Heave=m.pose.Heave;
            a.Diverted=m.pose.Diverted;
            m.pose=a;
            float cruise=4.1f;
            if(a.Ambulance)cruise*=1.45f;
            float target=Min(cruise*1.25f,Max(.2f,j.scheduledSpeed)+Min(cruise,.52f*lag));
            moving[bodyCount++]=new Body{driver=m,path=j.path,meters=j.meters,
                cruise=target,goal=a.RouteMeter,selected=priority};
        }

        internal JunctionNetwork Signals(int routes){
            if(signalRevision!=routes||junctions==null){
                junctions=passengers.RoadSignals;signalRevision=routes;lastSecond=-1;
                through??=new ThroughTraffic(sim.Tiles);
                lights??=new SignalArt(material);
            }
            return junctions;
        }

        internal void CountApproaches(ApproachLoad load){
            for(int i=0;i<bodyCount;i++)load.Add(moving[i].driver);
        }

        void AdvanceTraffic(Vector3 target,int selected,int routes)
        {
            Signals(routes);
            double elapsed=CitySecond-lastSecond;
            if(lastSecond<0||elapsed<0||elapsed>2){
                frame++;through.Reset();elapsed=0;
            }
            lastSecond=CitySecond;
            frame++;bodyCount=otherCount=0;
            walkBudget=1;
            inspectBudget=CityRendering.PriorClock&&streetQuality<.7f?5:12;routeBudget=1;
            if(selected>0 && sim.Traveler(selected,out var person)){
                if(active.TryGetValue(selected,out var cached)&&cached.Sample(sim,hour,out var current,out float walk))
                    Stage(cached,current,walk,true);
                else if(SampleAt(person,hour,routes,out var pinned,out float gait))
                    Stage(pin,pinned,gait,true);
            }
            bool parallel=!RealRegion.Active&&!CityRendering.PriorEastFrame&&!Mayor.PerfReference&&
                !RoadMotion.VerifySampling&&SystemInfo.processorCount>2;
            StageTrips(selected,parallel&&active.Count>=128);
            StageCalls(routes,selected);StageRemovals(selected);StageFreight(selected,target);StageCollection(selected,target);StageSweepers(selected,target);
            through.Populate(junctions,target,hour,sim,selected,elapsed>0,Street,this);
            foreach(var t in through.trips){
                if(!t.motion.live)continue;
                if(t.cells.Count==0&&Divert(t.motion,t.points,t.meters,t.points.Count-1))t.length=t.meters[^1];
                if(bodyCount>=moving.Length)break;
                moving[bodyCount++]=new Body{driver=t.motion,path=t.points,meters=t.meters,cruise=t.cruise,
                    goal=t.length,selected=t.motion.pose.Id==selected,tunnelRoute=t.tunnels.Count>0};
            }
            // Cap cruising speed once per frame, including through traffic.
            // Keep the trip goal unchanged so a short queue can clear.
            for(int i=0;i<bodyCount;i++){
                ref var b=ref moving[i];
                var a=b.driver.pose;
                int tile=MappedStreets.TileAt(a.Position);
                // Cruise is in compressed city time. A normal street is 30 km/h.
                if((uint)tile<sim.Tiles.Length && !a.Urgent){
                    ref var road=ref sim.Tiles[tile];
                    if(road.kind==Kind.Road&&!road.mapped)b.cruise*=Catalog.RoadSpeed(road.design)/30f;
                }
                if(rainStreets!=null)RainDriving(ref b);
                if(sim.mobility?.closed.Count>0&&!a.Urgent&&!sim.mobility.closed.Contains(tile)){
                    float nose=RoadMotion.Nose(a)+.6f;
                    float limit=Min(b.meters[^1],b.driver.progress+Max(14,nose+b.driver.speed*b.driver.speed/3+3));
                    for(float at=b.driver.progress+1;at<limit;at+=1.75f){
                        var pt=Along(b.path,b.meters,at,out _);
                        if(!sim.mobility.closed.Contains(MappedStreets.TileAt(pt)))continue;
                        float room=Max(0,at-b.driver.progress-nose);
                        b.cruise=Min(b.cruise,Sqrt(3*room));b.goal=Min(b.goal,b.driver.progress+room);
                        b.controlled=true;break;
                    }
                }
                if(workWindows.Count!=0)WorkTraffic(tile,ref b,a);
                if(calls.Count!=0)ControlIncidents(ref b,a);
                float lost=sim.QueueSeconds(tile,hour*60);
                if(!a.Urgent){
                    float load=Pack;
                    if(load>.15f&&sim.Cleaning.Due!=null&&(uint)tile<Grid.Count&&sim.Cleaning.Due[tile]>0){
                        float since=Repeat(hour*3600-sim.Cleaning.Due[tile],1800);
                        load*=Lerp(.18f,1,InverseLerp(180,1800,since));
                    }
                    if(a.Special!=3)b.cruise*=1-.16f*(Rain-Snow)-.26f*load;
                }
                // A forecast describes the approach queue. Once at the bar,
                // actual spacing and right of way control how fast it clears.
                // A crash still slows vehicles even inside the intersection.
                if(lost>0 && !a.Urgent && (!b.driver.AtJunction(junctions)||sim.CrashMinutes(tile,hour*60)>0))
                    b.cruise=Min(b.cruise,16/(3.9f+lost*1.8f));
            }
            // Subdivide compressed time. Decisions always use a snapshot of
            // ALL approaches, including actors just beyond the view frustum.
            int steps=Min(12,CeilToInt((float)elapsed/.13f));
            float dt=steps==0?0:(float)elapsed/steps;
            // Publish the final positions for the next coach dispatch,
            // including on the first frame after a camera jump or pause.
            nearby.Clear();
            passengers.IndexBuses(nearby);
            bool reuse=!Mayor.PerfReference;
            if(steps>0&&reuse)nearby.SaveCoaches();
            for(int tick=0;tick<=steps;tick++){
                if(tick>0){
                    if(reuse)nearby.RestoreCoaches();
                    else{nearby.Clear();passengers.IndexBuses(nearby);}
                }
                if(curbEngine.FireRun)nearby.Add(curbEngine,0);
                foreach(var unit in medicalStops)nearby.Add(unit,0,LoadingClearance);
                for(int index=0;index<curbCount;index++)
                    if(!curbStops[index].bay)nearby.Add(curbStops[index].van,0,1.05f);
                for(int i=0;i<otherCount;i++)nearby.Add(others[i].actor,others[i].actor.Speed);
                for(int i=0;i<bodyCount;i++){
                    var m=moving[i].driver;
                    if(!m.entering)nearby.Add(m.pose,m.speed);
                }
                if(tick==0){
                    int accepted=0;
                    for(int i=0;i<bodyCount;i++){
                        var b=moving[i];var m=b.driver;
                        if(m.entering){
                            if(!m.Enter(nearby,b.path,b.meters))continue;
                            nearby.Add(m.pose,m.speed);
                        }
                        moving[accepted++]=b;
                    }
                    bodyCount=accepted;
                }
                if(tick==steps)break;
                float now=(float)(CitySecond-(steps-1-tick)*dt);
                junctions.SampleQueues(now);
                for(int i=0;i<bodyCount;i++)junctions.Waiting(moving[i].driver,now);
                int walkCount=0;
                bool share=parallel&&otherCount>=64&&rainStreets==null;
                for(int i=0;i<otherCount;i++){
                    ref var b=ref others[i];var j=b.journey;
                    if(j==null)continue;
                    if(share&&j.walk.IndependentStep(b.goal))walkers[walkCount++]=i;
                    else WalkStep(i,now,dt,tick>0);
                }
                for(int i=0;i<bodyCount;i++){
                    ref var b=ref moving[i];
                    nearby.Request(b.driver,b.path,b.meters,junctions,now,Rain);
                }
                AdvanceJob.city=this;
                var advance=new AdvanceJob{dt=dt,now=now,rain=Rain,walkCount=walkCount,continued=tick>0};
                // The reference sampling counters are not thread safe.
                if(reuse&&!RoadMotion.VerifySampling)advance.Schedule(bodyCount+(walkCount+3)/4,8).Complete();
                else advance.Run(bodyCount+(walkCount+3)/4);
            }
            Street.Traffic=nearby;
        }

        void DrawTraffic(Camera camera){
            lights.Begin();
            if(curbEngine.FireRun)Submit(curbEngine,0,true,false);
            foreach(var unit in medicalStops)Submit(unit,0,true,false);
            // Selected actor first so foreground occlusion and picking
            // continue to use the exact physical pose, including at rest.
            for(int pass=0;pass<2;pass++){
                for(int i=0;i<otherCount;i++){
                    ref var b=ref others[i];
                    if(b.selected!=(pass==0))continue;
                    var a=b.actor;
                    Draw(a,b.gait,b.selected);
                }
                for(int i=0;i<bodyCount;i++){
                    ref var b=ref moving[i];
                    if(b.selected==(pass==0)){
                        var car=b.driver.pose;
                        if(b.tunnelRoute&&MappedStreets.BehindPortal(car.Position))continue;
                        if(b.controlled&&car.Speed<.14f&&car.Hold==TrafficHold.None)car.Hold=TrafficHold.Marshal;
                        rainStreets?.Wake(car);
                        Draw(car,0,b.selected);
                    }
                }
            }
            AdmitArrivals();
            lights.Draw(camera,junctions,(float)CitySecond);
        }

        bool PhysicalPose(int id,out StreetActor a){
            if(LocalTraffic && lastSecond==CitySecond){
                if(id>0 && active.TryGetValue(id,out var j)&&j.drive.live&&!j.drive.entering&&j.drive.stamp==frame){
                    a=j.drive.pose;return true;
                }
                for(int i=0;i<otherCount;i++)if(others[i].journey!=null&&others[i].actor.Id==id){
                    a=others[i].actor;return true;
                }
                for(int i=0;i<bodyCount;i++)if(moving[i].driver.pose.Id==id){
                    a=moving[i].driver.pose;return true;
                }
            }
            a=default;return false;
        }
    }
}
