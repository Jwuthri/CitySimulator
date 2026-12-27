using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    // All residents have a schedule. Only nearby, active journeys need a polyline
    // and an instance. Moving the camera never changes a resident's clock or ID.
    public sealed class Transit : IDisposable
    {
        internal delegate bool Route(Citizen person,bool returning,List<Vector3> path,out int board,out int alight);
        const int Capacity=576;
        readonly CitySim sim;
        readonly Route route;
        readonly Material material,platformMaterial;
        internal int Cutaway=-1;
        readonly int[] platformCounts=new int[TransitModels.Count];
        readonly Matrix4x4[][] platformCrowd=new Matrix4x4[TransitModels.Count][];
        readonly Passengers passengers;
        readonly Mesh[] models;
        readonly int[] counts = new int[TransitModels.Count];
        readonly Matrix4x4[][] instances = new Matrix4x4[TransitModels.Count][];
        readonly Plane[] planes = new Plane[6];
        readonly Watercraft boats;
        public bool[] BusLanes {get;set;}
        public int VesselCount=>boats.Count;
        public bool LocateVessel(int index,out Vector3 position)=>boats.Locate(index,out position);
        internal readonly StreetIndex Street=new StreetIndex();
        internal void BeginFrame()=>Street.Count=0;

        sealed class Journey
        {
            public readonly List<Vector3> path=new List<Vector3>(48);
            public readonly List<float> meters=new List<float>(48);
            public int id,home,member,board,alight,stamp;
            public bool returning;
            public float length;
            readonly Passengers riders;
            bool booked;
            Ticket ticket;
            Vector3 door;
            public Journey(Passengers riders){this.riders=riders;}
            public void Plan(Route route,Citizen c,int slot,bool back)
            {
                id=c.Id;member=slot;home=c.Home;returning=back;
                meters.Clear();length=0;
                if(!route(c,back,path,out board,out alight))return;
                booked=board>=0&&riders.Find(c,back,out ticket);
                if(booked)door=riders.Pose(ticket,ticket.aboard).door;
                meters.Add(0);
                for(int j=1;j<path.Count;j++){
                    length+=Vector3.Distance(path[j-1],path[j]);
                    meters.Add(length);
                }
            }

            public bool Sample(CitySim sim,float hour,out StreetActor actor,out float gait)
            {
                actor=default;gait=0;
                if(length<.05f||!sim.TryResident(home,member,out var c)||c.Id!=id||
                    !c.Trip(hour,out _,out var to,out float progress)||returning!=(to==home))return false;
                float minute=hour*60;
                RidePhase phase=booked?ticket.Phase(minute):RidePhase.None;
                float speed=length/(60*(returning?c.ReturnTime:c.Outbound));
                float d=length*progress;
                if(booked){
                    if(phase==RidePhase.ToStop){
                        d=meters[board]*InverseLerp(ticket.start,ticket.queue,minute);
                        speed=meters[board]/(60*(ticket.queue-ticket.start));
                    }else if(phase==RidePhase.LastWalk){
                        d=Lerp(meters[alight],length,InverseLerp(ticket.clear,ticket.finish,minute));
                        speed=(length-meters[alight])/(60*(ticket.finish-ticket.clear));
                    }else d=meters[board];
                }
                int k=meters.BinarySearch(d);
                k=Clamp(k<0?~k:k,1,path.Count-1);
                Vector3 p=Vector3.Lerp(path[k-1],path[k],InverseLerp(meters[k-1],meters[k],d));
                Vector3 dir=path[k]-path[k-1];
                bool riding=phase==RidePhase.Riding;
                if(phase==RidePhase.Waiting){
                    p=path[board];dir=door-p;speed=0;
                }else if(phase==RidePhase.Boarding){
                    p=Vector3.Lerp(path[board],door,InverseLerp(ticket.enter,ticket.aboard,minute));
                    dir=door-path[board];d+=Vector3.Distance(p,path[board]);
                }else if(riding){
                    var pose=riders.Pose(ticket,minute);
                    p=pose.center;dir=pose.forward;
                }else if(phase==RidePhase.Alighting){
                    var exit=riders.Pose(ticket,minute).door;
                    p=Vector3.Lerp(exit,path[alight],InverseLerp(ticket.exit,ticket.clear,minute));
                    dir=path[alight]-exit;d+=Vector3.Distance(p,exit);
                }
                dir.y=0;
                if(dir.sqrMagnitude<.0001f)dir=Vector3.forward;
                gait=d*6.4f;
                actor=new StreetActor{
                    Kind=riding?StreetKind.Passenger:c.Travel==TravelMode.Car?StreetKind.Driver:StreetKind.Walker,
                    Id=id,Home=home,Slot=member,Key=id,Style=StreetActor.Look(c),Line=c.Line-1,
                    Model=(int)(Geo.Hash((uint)id+839u)%TransitModels.Pedestrian),
                    Tile=Index(Clamp(RoundToInt(p.x/Size),0,N-1),Clamp(RoundToInt(p.z/Size),0,N-1)),
                    Phase=phase,Network=booked?ticket.network:-1,SeatNumber=booked?ticket.seat+1:0,
                    VehicleIndex=booked?ticket.vehicle:-1,Load=riding?riders.lines[ticket.network].load[ticket.vehicle]:0,
                    Position=p,Forward=dir.normalized,Speed=speed
                };
                return true;
            }
        }

        readonly List<int>[] periods=new List<int>[48],bands=new List<int>[48];
        readonly Journey[] pool=new Journey[Capacity];
        readonly Journey pin;
        readonly Dictionary<int,Journey> active=new Dictionary<int,Journey>(Capacity);
        readonly int[] want=new int[Capacity];
        readonly Dictionary<int,Vector3> occupied=new Dictionary<int,Vector3>(Capacity);
        int generation,revision=-1,network=-1,cursor,requested,free;
        float hour,nextScan,scannedHour=-1;
        Vector3 center,eye;
        Ray sight;
        float trackedDepth;

        internal Transit(CitySim sim,Material material,Route route,Passengers passengers)
        {
            this.sim=sim;this.material=material;this.route=route;
            this.passengers=passengers;
            pin=new Journey(passengers);
            platformMaterial=new Material(Resources.Load<Shader>("MetroRail")){renderQueue=3041,enableInstancing=true};
            models=TransitModels.Build();
            for(int i=0;i<instances.Length;i++)instances[i]=new Matrix4x4[Capacity+1];
            for(int i=0;i<pool.Length;i++)pool[i]=new Journey(passengers);
            for(int i=0;i<periods.Length;i++){periods[i]=new List<int>();bands[i]=new List<int>();}
            boats=new Watercraft(sim.Tiles,material){Street=Street};
            Refresh();
        }

        public void Refresh(){revision=-1;boats.Refresh();}
        void IndexDay(int routes)
        {
            revision=sim.Revision;network=routes;
            active.Clear();pin.id=0;scannedHour=-1;
            foreach(var j in pool)j.id=0;
            foreach(var bucket in periods)bucket.Clear();
            for(int i=0;sim.TryScheduled(i,out var c,out _);i++){
                if(c.Commute==0||c.Work==c.Home)continue;
                for(int k=Max(0,(c.StartMinute-c.Outbound)/30);k<=Min(47,(c.StartMinute-1)/30);k++)periods[k].Add(i);
                for(int k=c.EndMinute/30;k<=Min(47,(c.EndMinute+c.ReturnTime-1)/30);k++)periods[k].Add(i);
            }
        }

        // Cheap broad phase, then a bounded number of real route searches.
        // The nearest candidates retain their cached geometry from the last pass.
        void Nearby(Vector3 target)
        {
            center=target;scannedHour=hour;nextScan=Time.unscaledTime+.38f;
            foreach(var group in bands)group.Clear();
            foreach(int index in periods[Clamp((int)(hour*2),0,47)]){
                if(!sim.TryScheduled(index,out var c,out _)||!c.Trip(hour,out var a,out var b,out var t))continue;
                float dx=(a%N+(b%N-a%N)*t)*Size-target.x;
                float dz=(a/N+(b/N-a/N)*t)*Size-target.z;
                if(c.Booking!=0&&passengers.Find(c,b==c.Home,out var ride)){
                    var phase=ride.Phase(hour*60);
                    if(phase==RidePhase.Riding)continue;
                    if(phase==RidePhase.Waiting||phase==RidePhase.Boarding||phase==RidePhase.Alighting){
                        int stop=passengers.lines[ride.network].stops[phase==RidePhase.Alighting?ride.to:ride.from];
                        dx=stop%N*Size-target.x;dz=stop/N*Size-target.z;
                    }
                }
                int band=Min(47,(int)(Sqrt(dx*dx+dz*dz)/28));
                bands[band].Add(index);
            }
            generation++;requested=cursor=free=0;
            foreach(var group in bands){
                foreach(int index in group){
                    if(requested>=Capacity)break;
                    sim.TryScheduled(index,out var c,out _);
                    if(active.TryGetValue(c.Id,out Journey j)&&j.returning==(hour*60>=c.EndMinute)){
                        j.stamp=generation;
                    }else want[cursor++]=index;
                    requested++;
                }
                if(requested>=Capacity)break;
            }
            foreach(var trip in pool)if(trip.id!=0&&trip.stamp!=generation){
                active.Remove(trip.id);trip.id=0;
            }
            requested=cursor;cursor=0;
        }

        void Prepare()
        {
            double due=Time.realtimeSinceStartupAsDouble+.0016;
            for(int k=0;k<18&&cursor<requested;k++){
                if(!sim.TryScheduled(want[cursor++],out var c,out var slot)||!c.Trip(hour,out _,out var to,out _))continue;
                while(free<Capacity&&pool[free].id!=0)free++;
                if(free==Capacity)break;
                Journey j=pool[free++];
                j.Plan(route,c,slot,to==c.Home);j.stamp=generation;
                active[c.Id]=j;
                if(Time.realtimeSinceStartupAsDouble>due)break;
            }
        }

        internal bool AtTime(Citizen c,float time,int routes,out StreetActor actor)
        {
            actor=default;
            if(!c.Trip(time,out _,out int to,out _)||c.Work==c.Home)return false;
            if(network!=routes||revision!=sim.Revision)IndexDay(routes);
            if(pin.id!=c.Id||pin.returning!=(to==c.Home)){
                int slot=0;
                while(sim.TryResident(c.Home,slot,out var candidate)&&candidate.Id!=c.Id)slot++;
                if(slot>=sim.Tiles[c.Home].people)return false;
                pin.Plan(route,c,slot,to==c.Home);
            }
            return pin.Sample(sim,time,out actor,out _);
        }

        internal bool Track(ref StreetActor actor)
        {
            if(actor.Id<=0||!sim.TryResident(actor.Home,actor.Slot,out var c)||c.Id!=actor.Id||
                !AtTime(c,hour,network,out var updated))return false;
            actor=updated;
            return true;
        }

        internal bool NearestTrip(StreetKind kind,Vector3 focus,int skip,out StreetActor chosen)
        {
            chosen=default;float best=float.MaxValue;
            if(kind!=StreetKind.Driver&&kind!=StreetKind.Walker)return false;
            foreach(var j in pool){
                if(j.id==0||j.id==skip||!j.Sample(sim,hour,out var a,out _)||a.Kind!=kind)continue;
                float score=(a.Position-focus).sqrMagnitude;
                if(score<best){best=score;chosen=a;}
            }
            if(chosen.Id>0)return true;
            // At regional zoom the pool may contain just one travel mode.
            // On an explicit tour request, also search today's trips by mode.
            Nearby(focus);
            int tries=0;
            foreach(var group in bands)
                foreach(var index in group){
                    if(!sim.TryScheduled(index,out var c,out _)||c.Id==skip)continue;
                    if(kind==StreetKind.Walker?c.Travel!=TravelMode.Walk:c.Travel!=TravelMode.Car||c.Age<18)continue;
                    if(AtTime(c,hour,network,out var a)&&a.Kind==kind){chosen=a;return true;}
                    if(++tries>=96)return false;
                }
            return false;
        }

        // Avoid drawing overlapping bodies when a crowd shares one entrance.
        bool Blocked(Vector3 p,bool car)
        {
            float spacing=car?5.35f:.64f;
            int cell=FloorToInt(p.x/spacing)+FloorToInt(p.z/spacing)*16384+(car?1<<29:0);
            for(int z=-16384;z<=16384;z+=16384)for(int x=-1;x<=1;x++)
                if(occupied.TryGetValue(cell+z+x,out var other)&&(p-other).sqrMagnitude<spacing*spacing)return true;
            occupied[cell]=p;return false;
        }

        void Draw(StreetActor a,float gait,bool priority)
        {
            if(a.Kind==StreetKind.Passenger)return;
            Vector3 pos=a.Position;
            bool walk=a.Person;
            float sq=(eye-pos).sqrMagnitude;
            float reach=RealRegion.Active ? (walk?780:1900) : (walk?360:1100);
            if(sq>reach*reach||!GeometryUtility.TestPlanesAABB(planes,new Bounds(pos,Vector3.one*(walk?4:10))))return;
            if(!priority&&!walk&&BusLanes!=null){
                int k=a.Tile*4;
                if(BusLanes[k]||BusLanes[k+1]||BusLanes[k+2]||BusLanes[k+3])return;
            }
            if(priority&&walk&&sq<40*40){
                var delta=a.Center-eye;
                trackedDepth=delta.magnitude;
                sight=new Ray(eye,delta);
            }else if(!priority&&walk&&trackedDepth>0&&sq<(trackedDepth+1)*(trackedDepth+1)){
                // Other commuters still keep their journey. Avoid drawing a
                // foreground character directly over the one being followed.
                float depth=Vector3.Dot(sight.direction,a.Center-eye);
                if(depth<trackedDepth&&a.Hit(sight,.17f,out _))return;
            }
            if(Blocked(pos,!walk)&&!priority)return;
            int model=a.Model;
            if(walk)model=a.Phase==RidePhase.Waiting&&sq<110*110?TransitModels.Standing+a.Style:sq<110*110?TransitModels.PersonDetail+a.Style*TransitModels.WalkFrames+((int)(gait*2)%TransitModels.WalkFrames)
                :TransitModels.Pedestrian+2*a.Style+((int)(gait*.25f)&1);
            else if(sq<164*164)model=TransitModels.CarDetail+model;
            var m=Matrix4x4.identity;
            m.m00=m.m22=a.Forward.z;m.m02=a.Forward.x;m.m20=-a.Forward.x;
            // Keep walkers and cars visible when looking across a whole district.
            if(RealRegion.Active){
                float size=1+SmoothStep(0,walk?.49f:.24f,InverseLerp(85,460,eye.y));
                m.m00*=size;m.m02*=size;m.m11=size;m.m20*=size;m.m22*=size;
            }
            m.m03=pos.x;m.m13=pos.y;m.m23=pos.z;
            if(a.Network>=Passengers.M&&a.Network<Passengers.R&&a.Phase>=RidePhase.Waiting&&a.Phase<=RidePhase.Alighting){
                if(a.Network!=Cutaway)return;
                platformCrowd[model]??=new Matrix4x4[Capacity+1];
                platformCrowd[model][platformCounts[model]++]=m;
            }else instances[model][counts[model]++]=m;
            Street.Add(a);
        }

        internal void Tick(float simSeconds,Camera camera,float time,int routes,int selected)
        {
            hour=time;
            if(revision!=sim.Revision||network!=routes)IndexDay(routes);
            float dt=Clamp(simSeconds,0,.25f);
            eye=camera.transform.position;
            Vector3 look=camera.transform.forward;
            Vector3 target=eye+look*(eye.y/Max(.1f,-look.y));
            if(scannedHour<0||Abs(scannedHour-hour)>.12f||Time.unscaledTime>=nextScan&&(Abs(scannedHour-hour)>.003f||(target-center).sqrMagnitude>1600))
                Nearby(target);
            Prepare();
            GeometryUtility.CalculateFrustumPlanes(camera,planes);
            Array.Clear(counts,0,counts.Length);Array.Clear(platformCounts,0,counts.Length);occupied.Clear();trackedDepth=0;
            if(selected>0&&sim.TryCitizen(selected,out var c)&&AtTime(c,hour,routes,out var actor))
            {
                pin.Sample(sim,hour,out _,out float gait);
                Draw(actor,gait,true);
            }
            foreach(var j in pool)
                if(j.id!=0&&j.id!=selected&&j.Sample(sim,hour,out var a,out float step))Draw(a,step,false);
            boats.Tick(dt,camera);
            var draw=new RenderParams(material){
                camera=camera, layer=0, shadowCastingMode=ShadowCastingMode.On,
                receiveShadows=true, lightProbeUsage=LightProbeUsage.Off,
                motionVectorMode=MotionVectorGenerationMode.ForceNoMotion
            };
            if(Cutaway>=0){
                var under=new RenderParams(platformMaterial){camera=camera,shadowCastingMode=ShadowCastingMode.Off,
                    lightProbeUsage=LightProbeUsage.Off,motionVectorMode=MotionVectorGenerationMode.ForceNoMotion};
                for(int i=0;i<models.Length;i++)if(platformCounts[i]!=0)
                    Graphics.RenderMeshInstanced(under,models[i],0,platformCrowd[i],platformCounts[i]);
            }
            for(int i=0;i<models.Length;i++)
            {
                if(counts[i]==0) continue;
                if(SystemInfo.supportsInstancing && material.enableInstancing)
                    Graphics.RenderMeshInstanced(draw,models[i],0,instances[i],counts[i]);
                else
                    for(int j=0;j<counts[i];j++)
                        Graphics.DrawMesh(models[i],instances[i][j],material,0,draw.camera);
            }
        }

        public void Dispose()
        {
            boats.Dispose();
            UnityEngine.Object.Destroy(platformMaterial);
            foreach(Mesh model in models) UnityEngine.Object.Destroy(model);
        }
    }
}
