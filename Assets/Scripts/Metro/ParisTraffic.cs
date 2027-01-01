using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class ParisWorld
    {
        readonly List<(int person,Vector3 position)> streetActors=new();
        int actorVersion;
        internal int VisiblePeople=>streetActors.Count;
        internal int LiveCars=>passing.Count;
        internal int StoppedCars(){
            int count=0;
            foreach(var b in moving)if(b.Car&&b.Pose.Hold!=TrafficHold.None)count++;
            return count;
        }
        internal int PickCommuter(Ray ray){
            if(region.version!=actorVersion)return -1;
            int picked=-1;float best=1.8f;
            foreach(var actor in streetActors){
                var offset=actor.position+Vector3.up-ray.origin;
                float d=Vector3.Dot(offset,ray.direction);
                if(d<=0)continue;
                float miss=(offset-ray.direction*d).sqrMagnitude;
                if(miss>=best)continue;
                best=miss;picked=actor.person;
            }
            return picked;
        }
        void RoadActor(Camera camera,StreetModels models,int index,Vector3 p,Vector3 dir,float time,bool car){
            int seed=region.people[index].name;
            if(dir.sqrMagnitude<.01f)dir=Vector3.forward;
            bool tracked=Pose(index,out var a);
            if(!car){
                int pose=tracked?(a.Hold==TrafficHold.None?(int)(a.RouteMeter*36)%48:-1):(int)(time*6+seed%48)%48;
                Person(camera,models,p,dir,seed,pose);return;
            }
            int style=StreetVehicles.PrivateModel(index+1);
            int imported=ImportedFleet.Select(new StreetActor{Kind=StreetKind.Driver,Id=index+1,Model=style});
            var model=imported>=0?models.Fleet(imported):models[style];
            var wheels=CarMotion.State(style,tracked?a.RouteMeter:time*7,tracked&&a.Braking);
            var mesh=(camera.transform.position-p).sqrMagnitude<125*125?model.near:model.far;
            streetBatches.Add(camera,mesh,model.ForDetail(mesh==model.near),Matrix4x4.TRS(p,Quaternion.LookRotation(dir),Vector3.one),wheels);
        }
        sealed class Body
        {
            internal int key,from,to,stamp;
            internal readonly List<Vector3> path=new();
            internal readonly List<float> meters=new();
            internal readonly RoadMotion motor=new();
            internal readonly WalkSignals walk=new();
            internal float space,previous;
            internal StreetActor goal;
            internal bool Car=>goal.Kind==StreetKind.Driver;
            internal StreetActor Pose=>Car?motor.pose:walk.pose;
        }
        readonly TrafficProximity nearbyTraffic=new();
        readonly Dictionary<int,Body> bodies=new();
        readonly List<Body> moving=new();
        readonly List<int> nodes=new(),retired=new();
        readonly Stack<Body> pool=new();
        SignalArt lamps;
        float priorTime;
        int frame;
        internal bool Pose(int key,out StreetActor actor){
            actor=default;
            if(!bodies.TryGetValue(key,out var b)||b.stamp!=frame)return false;
            actor=b.Pose;return true;
        }
        bool Route(Body b,int from,int to,bool car){
            var g=region;
            ref var a=ref g.places[Max(from,to)];
            int start=from<0?g.StationNode(a.hub):g.places[from].node;
            int end=to<0?g.StationNode(a.hub):g.places[to].node;
            if(!g.RoadPath(start,end,nodes))return false;
            b.from=from;b.to=to;b.space=1.6f;
            var p=b.path;p.Clear();b.meters.Clear();
            void Point(Vector3 v){if(p.Count==0||(p[^1]-v).sqrMagnitude>.01f)p.Add(v);}
            if(from>=0)Point(g.places[from].point);
            for(int i=0;i<nodes.Count;i++){
                ref var edge=ref g.streets[nodes[i]];
                var u=g.streets[nodes[Max(0,i-1)]].point;
                var v=g.streets[nodes[Min(i+1,nodes.Count-1)]].point;
                var dir=((edge.point-u).normalized+(v-edge.point).normalized).normalized;
                float half=Clamp(edge.width*.05f,1.7f,7);
                float lane=car?Min(half*.51f,1.65f):half+.36f;
                b.space=Min(b.space,Max(0,half-lane-1));
                Point(edge.point+MappedStreets.Right(dir)*lane);
            }
            if(to>=0)Point(g.places[to].point);
            if(p.Count<2)return false;
            if(!car)b.walk.Route(g.signals,null,p,null,0);
            b.meters.Add(0);
            for(int i=1;i<p.Count;i++)b.meters.Add(b.meters[^1]+Vector3.Distance(p[i],p[i-1]));
            if(!car)b.walk.Distances(b.meters);
            return true;
        }
        void Stage(int key,int from,int to,bool car,float u,float duration,bool reset,Kind service=Kind.Empty){
            bool fresh=!bodies.TryGetValue(key,out var b);
            if(fresh){b=pool.Count>0?pool.Pop():new Body();b.key=key;bodies.Add(key,b);}
            else if(b.stamp==frame)return;
            bool start=fresh||b.from!=from||b.to!=to||b.Car!=car||reset;
            if(start&&!Route(b,from,to,car))return;
            b.stamp=frame;
            int id=key>=0?key+1:region.personCount-key;
            float length=b.meters[^1],goal=length*u;
            var a=new StreetActor{Id=id,Key=id,Kind=car?StreetKind.Driver:StreetKind.Walker,
                Model=key>=0?StreetVehicles.PrivateModel(id):6,Speed=length/Max(1,duration),RouteMeter=goal,
                Response=service==Kind.Fire?ResponseKind.Fire:service==Kind.Police?ResponseKind.Police:
                    service==Kind.Clinic?ResponseKind.Medical:ResponseKind.None,Ambulance=service==Kind.Clinic};
            RoadMotion.Sample(b.path,b.meters,goal,out a.Position,out a.Forward);
            if(car&&start)b.motor.Start(region.signals,b.path,b.meters,a,goal);
            if(!car)b.walk.Stage(a,frame);
            b.previous=start?goal:b.goal.RouteMeter;
            b.goal=a;moving.Add(b);
        }
        internal void StepTraffic(Vector3 center,float time,int selected,int response,bool distant){
            float elapsed=time-priorTime;priorTime=time;
            bool reset=region.version!=actorVersion||elapsed<0||elapsed>4;
            if(reset)elapsed=0;
            frame++;moving.Clear();streetActors.Clear();actorVersion=region.version;
            if(selected>=0){
                int duty=region.ActiveDuty(selected,time);
                if(duty>=0)Crew(duty,true);
                else {PersonTrip(selected,false,true);PersonTrip(selected,true,true);}
            }
            if(response>=0)Crew(response,true);
            if(!distant&&Outside(center)){
                for(int i=0;i<region.hubs.Length&&moving.Count<240;i++){
                    var hub=region.hubs[i];
                    if((hub.point-new Vector2(center.x,center.z)).sqrMagnitude>4700*4700)continue;
                    var area=region.areas[i];
                    foreach(int id in area.dispatches)Crew(id,false);
                    foreach(int n in area.locals)PersonTrip(n,false,false);
                    foreach(int n in area.incoming)PersonTrip(n,true,false);
                }
            }
            retired.Clear();
            foreach(var pair in bodies)if(pair.Value.stamp!=frame){retired.Add(pair.Key);pool.Push(pair.Value);}
            foreach(int key in retired)bodies.Remove(key);
            if(!distant&&Outside(center))Through(center,time,reset,elapsed>0);
            else {passing.Clear();sequence=0;}
            if(moving.Count==0)return;
            int steps=Min(20,CeilToInt(elapsed/.13f));
            float dt=elapsed/Max(1,steps);
            for(int k=0;k<=steps;k++){
                nearbyTraffic.Clear();
                foreach(var b in moving)if(!b.Car||!b.motor.entering)nearbyTraffic.Add(b.Pose,b.Pose.Speed);
                if(k==0)foreach(var b in moving)
                    if(b.Car&&b.motor.entering&&b.motor.Enter(nearbyTraffic,b.path,b.meters))
                        nearbyTraffic.Add(b.Pose,b.motor.speed);
                if(k==steps)break;
                float now=time-(steps-k-1)*dt;
                region.signals.SampleQueues(now);
                foreach(var b in moving)if(b.Car&&!b.motor.entering)region.signals.Waiting(b.motor,now);
                foreach(var b in moving){
                    if(!b.Car)b.walk.Advance(b.goal,b.path,b.meters,nearbyTraffic,now,dt);
                    else if(!b.motor.entering)nearbyTraffic.Request(b.motor,b.path,b.meters,region.signals,now);
                }
                foreach(var b in moving)if(b.Car&&!b.motor.entering)
                    b.motor.Advance(region.signals,nearbyTraffic,b.path,b.meters,dt,now,b.goal.Speed*1.18f/(1+.016f*(sim.mobility?.Cars(b.Pose.Position)??0)),
                        Lerp(b.previous,b.goal.RouteMeter,(k+1f)/steps),null,b.space);
            }

            void Crew(int id,bool watch){
                var r=region.runs[id];float now=time%86400;
                if(!watch&&(now<r.dispatch||now>=r.finish||moving.Count>=240))return;
                bool back=now>=r.depart;
                float u=back?InverseLerp(r.depart,r.finish,now):InverseLerp(r.dispatch,r.arrival,now);
                if(!watch&&(region.StreetPoint(r.source,r.target,back?1-u:u,out _,true,back)-center).sqrMagnitude>600*600)return;
                Stage(-1-id,back?r.target:r.source,back?r.source:r.target,true,u,
                    back?r.finish-r.depart:r.arrival-r.dispatch,reset,r.kind);
            }
            void PersonTrip(int n,bool work,bool watch){
                if(!watch&&(n==selected||moving.Count>=240))return;
                ref var r=ref region.people[n];
                float now=ParisRegion.Today(r,time);
                bool back=now>=r.back;
                if(now<r.leave||now>=r.finish||!back&&now>=r.arrive)return;
                int from=r.home,to=r.work;
                float start=back?r.back:r.leave,end=back?r.finish:r.arrive;
                bool car=r.car,reverse=back;
                if(r.trip>=0){
                    from=work?r.work:r.home;to=-1;
                    if(region.places[from].Central)return;
                    var legs=region.bookings[r.trip].legs;
                    bool leaving=back==work;
                    int k=back?legs.Length/2:0;
                    if(leaving)end=region.Start(legs[k])-65;
                    else start=region.End(legs[k+legs.Length/2-1])+38;
                    if(now<start||now>=end)return;
                    car=region.Drives(from);reverse=!leaving;
                }else if(work)return;
                else if(!back&&r.visit==Kind.Clinic&&region.cases.TryGetValue(n,out var v)&&v.Emergency){
                    if(watch)foreach(int id in region.areas[region.places[from].hub].dispatches)
                        if(region.runs[id].person==n){Crew(id,true);break;}
                    return;
                }
                float u=InverseLerp(start,end,now);
                if(!watch&&(region.StreetPoint(from,to,reverse?1-u:u,out _,car,reverse)-center).sqrMagnitude>500*500)return;
                Stage(n,reverse?to:from,reverse?from:to,car,u,end-start,reset);
            }
        }
        void Commuters(Camera cam,StreetModels models,Material city,Mesh[] fleet,Vector3 center,float time,int selected){
            lamps??=new SignalArt(city);lamps.Begin();
            foreach(var b in moving){
                if(b.Car&&b.motor.entering&&b.key!=selected)continue;
                var a=b.Pose;
                if((a.Position-center).sqrMagnitude>550*550)continue;
                if(b.Car&&a.Braking)lamps.Brake(a);
                if(a.Through||b.key<0&&a.Response!=ResponseKind.Fire&&CityKits.Active){
                    int imported=b.key<0&&!a.Urgent?10:ImportedFleet.Select(a);
                    var model=imported>=0?models.Fleet(imported):models[a.Model];
                    var wheels=CarMotion.State(a.Model,a.RouteMeter,a.Braking);
                    var body=(cam.transform.position-a.Position).sqrMagnitude<125*125?model.near:model.far;
                    streetBatches.Add(cam,body,model.ForDetail(body==model.near),Matrix4x4.TRS(a.Position,Quaternion.LookRotation(a.Forward),Vector3.one),wheels);
                    if(a.Urgent)lamps.Beacon(a);
                }else if(b.key<0){
                    int mesh=a.Ambulance?TransitModels.Ambulance:a.Response==ResponseKind.Police?
                        TransitModels.Police:a.Response==ResponseKind.Fire?TransitModels.Fire:6;
                    Graphics.DrawMesh(fleet[mesh],a.Position,Quaternion.LookRotation(a.Forward),city,0,cam);
                    if(a.Urgent)lamps.Beacon(a);
                }else if(b.key!=selected){
                    streetActors.Add((b.key,a.Position));
                    RoadActor(cam,models,b.key,a.Position,a.Forward,time,b.Car);
                }
            }
            if(Outside(center)&&cam.transform.position.y<650)lamps.Draw(cam,region.signals,time);
        }
    }
}
