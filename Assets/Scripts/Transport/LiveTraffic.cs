using UnityEngine;
using static UnityEngine.Mathf;
using System.Collections.Generic;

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
            internal bool selected;
        }
        struct Other
        {
            internal StreetActor actor,goal;
            internal Journey journey;
            internal float gait;
            internal bool selected;
        }

        readonly Body[] moving=new Body[Capacity+ThroughTraffic.Limit+1];
        readonly Other[] others=new Other[Capacity+1];
        readonly TrafficProximity nearby=new TrafficProximity();
        internal JunctionNetwork junctions;
        ThroughTraffic through;
        SignalArt lights;
        int frame,bodyCount,otherCount;
        double lastSecond=-1;
        internal bool LocalTraffic;
        internal double CitySecond;
        int signalRevision=-1;

        void Stage(Journey j,StreetActor a,float gait,bool priority)
        {
            var m=j.drive;
            if(a.Kind==StreetKind.Walker&&a.Parking==ParkingPhase.None&&
                !(a.AtEntrance&&a.RouteMeter<.01f)&&
                (a.Phase==RidePhase.None||a.Phase==RidePhase.ToStop||a.Phase==RidePhase.LastWalk||a.Phase==RidePhase.Transfer)){
                j.walk.Stage(a,frame);
                others[otherCount++]=new Other{journey=j,goal=a,actor=j.walk.pose,
                    gait=j.walk.pose.RouteMeter*6.4f,selected=priority};
                return;
            }
            // Timetable sampling remains authoritative for transit, parking
            // and indoor handoffs. Unused time at the arrival end of a drive
            // can absorb queues before the reserved parking maneuver begins.
            if(a.Kind!=StreetKind.Driver || a.Parking!=ParkingPhase.None ||
               j.length<2 || a.AtEntrance && (a.RouteMeter<.01f || !m.live ||
               m.stamp!=frame-1 || m.progress>=j.length-.02f)){
                m.live=false;
                others[otherCount++]=new Other{actor=a,gait=gait,selected=priority};
                return;
            }
            if(!m.live||m.stamp!=frame-1){
                m.Start(junctions,j.path,j.meters,a,a.RouteMeter);
            }
            m.stamp=frame;
            float lag=Max(0,a.RouteMeter-m.progress);
            if(m.progress<=a.RouteMeter||m.pose.Hold!=TrafficHold.None){
                a.ResumeMinute=0;
                // Avoid changing a selected driver's identity or position
                // when switching between the trip card and the normal view.
                a.Position=m.pose.Position;a.Forward=m.pose.Forward;
                a.Speed=m.speed;a.Tile=m.pose.Tile;a.Hold=m.pose.Hold;
                a.Braking=m.pose.Braking;
            }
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

        void TrafficFrame(Camera camera,Vector3 target,int selected,int routes)
        {
            Signals(routes);
            lights.Begin();
            double elapsed=CitySecond-lastSecond;
            if(lastSecond<0||elapsed<0||elapsed>2){
                frame++;through.Reset();elapsed=0;
            }
            lastSecond=CitySecond;
            frame++;bodyCount=otherCount=0;
            if(selected>0 && sim.Traveler(selected,out var person)){
                if(active.TryGetValue(selected,out var cached)&&cached.Sample(sim,hour,out var current,out float walk))
                    Stage(cached,current,walk,true);
                else if(SampleAt(person,hour,routes,out var pinned,out float gait))
                    Stage(pin,pinned,gait,true);
            }
            foreach(var j in pool)
                if(j.id!=0 && j.id!=selected && j.SampleCrowd(sim,hour,out var a,out float gait))
                    Stage(j,a,gait,false);
            StageFreight(selected,target);StageCollection(selected,target);
            through.Populate(junctions,target,hour,sim,selected,elapsed>0,Street);
            foreach(var t in through.trips){
                if(!t.motion.live)continue;
                if(bodyCount>=moving.Length)break;
                moving[bodyCount++]=new Body{driver=t.motion,path=t.points,meters=t.meters,cruise=t.cruise,
                    goal=t.length,selected=t.motion.pose.Id==selected};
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
                float lost=sim.QueueSeconds(tile,hour*60);
                if(lost>0 && !a.Urgent)b.cruise=Min(b.cruise,16/(3.9f+lost*1.8f));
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
                for(int i=0;i<otherCount;i++){
                    ref var b=ref others[i];var j=b.journey;
                    if(j==null)continue;
                    j.walk.Advance(b.goal,j.path,j.meters,nearby,now,dt,tick>0);
                    b.actor=j.walk.pose;b.gait=b.actor.RouteMeter*6.4f;
                }
                for(int i=0;i<bodyCount;i++){
                    ref var b=ref moving[i];
                    junctions.Waiting(b.driver,now);
                    nearby.Request(b.driver,b.path,b.meters,junctions,now);
                }
                for(int i=0;i<bodyCount;i++){
                    ref var b=ref moving[i];
                    b.driver.Advance(junctions,nearby,b.path,b.meters,dt,now,b.cruise,b.goal,sim.Tiles);
                }
            }
            Street.Traffic=nearby;
            // Selected actor first so foreground occlusion and picking
            // continue to use the exact physical pose, including at rest.
            for(int pass=0;pass<2;pass++){
                for(int i=0;i<otherCount;i++){
                    ref var b=ref others[i];
                    if(b.selected==(pass==0))Draw(b.actor,b.gait,b.selected);
                }
                for(int i=0;i<bodyCount;i++){
                    ref var b=ref moving[i];
                    if(b.selected==(pass==0))Draw(b.driver.pose,0,b.selected);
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
