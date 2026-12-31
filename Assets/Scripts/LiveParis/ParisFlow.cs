using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Haven
{
    // Counter polylines are directed, sometimes offset substantially from
    // the map. Keep unassigned counters visible, but never animate a car
    // along a survey line cutting through buildings in the central grid.
    internal sealed class ParisFlow : IDisposable
    {
        internal CityPulse pulse;
        DistrictLife life=>pulse?.atlas?.life;
        int localVersion=-1;
        float SpeedFor(int e,float pace)=>life?.Pace(e,sensor[e],pace)??Speed(sensor[e])*pace;
        readonly MappedStreets map;
        readonly JunctionNetwork signals;
        readonly SignalArt lights;
        readonly Tile[] tiles;
        readonly ParisFeeds feeds;
        readonly ParisArc[] sensor;
        readonly Material ink;
        Mesh scooterMesh,courierMesh;
        readonly Mesh overlay=new(){name="Paris • measured sections"};
        readonly Mesh sparks=new(){name="Paris • distant flows"};
        readonly Geo traces=new();
        readonly Geo dots=new();
        readonly TrafficProximity nearby=new();
        readonly ApproachLoad inbound=new();
        System.Random rng=new(10391);
        readonly List<Car> cars=new();
        readonly Stack<Car> pool=new();
        readonly List<(int edge,float weight)> sources=new();
        readonly Matrix4x4[] batch=new Matrix4x4[512];
        readonly Vector4[] state=new Vector4[512];
        readonly List<ParisArc> animated=new();
        ParisArc arriving;
        int revision=-1,serial;
        Vector3 anchor=new(-50000,0,0);
        float mass,width;
        internal int matched,queued;
        internal int CarCount=>cars.Count;
        internal void ResetTime(){
            foreach(var car in cars)pool.Push(car);
            cars.Clear();rng=new System.Random(10391);serial=0;revision=-1;arriving=null;
        }
        internal void Inspect(ParisArc road)=>arriving=road;
        internal float Traveled{get;private set;}
        internal static readonly string[] Levels={"Free flow","Heavy","Saturated","Blocked","Closed"};
        internal static readonly int[] Paint={0x40e3c6,0xffc452,0xff7953,0xf04070,0xeb4564};

        sealed class Car
        {
            internal readonly RoadMotion motor=new();
            internal readonly List<Vector3> path=new(256);
            internal readonly List<float> meters=new(256);
            internal readonly List<ParisArc> roads=new(256);
            internal int point;
            internal readonly List<int> edges=new();
            internal bool scooter;
            internal float pace;
        }
        internal ParisFlow(ParisFeeds data,CitySim sim,Passengers passengers,Material material){
            feeds=data;tiles=sim.Tiles;map=MappedStreets.For(RealRegion.Current);
            signals=passengers.RoadSignals;
            lights=new SignalArt(material);
            ink=new Material(Resources.Load<Shader>("GuideInk"));
            sensor=new ParisArc[map.spans.Length*2];
            var scores=new float[sensor.Length];
            Array.Fill(scores,float.PositiveInfinity);
            foreach(var arc in feeds.arcs)Match(arc,scores);
            for(int e=0;e<sensor.Length;e++){
                var road=sensor[e];if(road==null)continue;
                if(!road.lane.HasValue)matched++;
                var m=Clamp(Vector3.Dot(road.center-map.Origin(e),map.Dir(e)),0,map.spans[e>>1].length);
                map.Sample(-1,e,-1,m,false,0,out var point,out _);
                if(!road.lane.HasValue||(road.center-point).sqrMagnitude<(road.center-road.Focus).sqrMagnitude)
                    road.lane=point;
            }
            sparks.MarkDynamic();
        }

        internal ParisArc LaneAt(Vector3 point,float radius){
            int x=RoundToInt(point.x/16),z=RoundToInt(point.z/16);
            float best=radius*radius;
            ParisArc closest=null;
            for(int b=Max(0,z-2);b<=Min(Grid.N-1,z+2);b++)
            for(int a=Max(0,x-2);a<=Min(Grid.N-1,x+2);a++)
            for(int k=map.streets[Grid.Index(a,b)];k>=0;k=map.spans[k].link)
            for(int e=k*2;e<=k*2+1;e++){
                if(sensor[e]?.current.Valid!=true)continue;
                var m=Clamp(Vector3.Dot(point-map.Origin(e),map.Dir(e)),0,map.spans[k].length);
                map.Sample(-1,e,-1,m,false,0,out var p,out _);
                float sq=(point-p).sqrMagnitude;
                if(sq<best){best=sq;closest=sensor[e];}
            }
            return closest;
        }

        void Match(ParisArc arc,float[] scores){
            var p=arc.points;
            for(int j=1;j<p.Length;j++){
                var v=p[j]-p[j-1];float size=v.magnitude;
                if(size<.2f)continue;
                var dir=v/size;
                int steps=CeilToInt(size/5);
                for(int step=0;step<=steps;step++){
                    var target=p[j-1]+dir*(size*step/steps);
                    int x=RoundToInt(target.x/16),z=RoundToInt(target.z/16),best=-1;
                    float score=float.PositiveInfinity;
                    for(int b=Max(0,z-2);b<=Min(Grid.N-1,z+2);b++)
                    for(int a=Max(0,x-2);a<=Min(Grid.N-1,x+2);a++)
                    for(int k=map.streets[Grid.Index(a,b)];k>=0;k=map.spans[k].link){
                        ref var s=ref map.spans[k];
                        if(s.path)continue;
                        float dot=Vector3.Dot(dir,s.dir);
                        if(Abs(dot)<.8660254f)continue;
                        int e=k*2+(dot<0?1:0);
                        if(!map.CanDrive(e))continue;
                        var d=target-s.origin;
                        float gap=(d-s.dir*Clamp(Vector3.Dot(d,s.dir),0,s.length)).sqrMagnitude;
                        if(gap>225)continue;
                        float cost=gap+90*(1-Abs(dot));
                        if(cost<score){score=cost;best=e;}
                    }
                    if(best>=0&&score<scores[best]){sensor[best]=arc;scores[best]=score;}
                }
            }
        }

        // The counters report volume and occupancy, not the speed of a car.
        // Estimate a travel speed bounded by traffic class and road type.
        internal static float Speed(ParisArc arc){
            if(arc==null||!arc.current.Valid)return 5;
            if(arc.Closed)return 0;
            var r=arc.current;
            float free=arc.FreeKmh/3.6f;
            float cap=arc.Level switch {1=>free*.68f,2=>3.1f,3=>.95f,_=>free};
            // Approximate a 6 m vehicle + detector footprint, allowing
            // multiple counted lanes on high-volume boulevards.
            float lanes=Clamp(Ceil(r.count/1750f),1,4);
            float estimated=r.occupancy>.1f?6*r.count/(36*r.occupancy*lanes):cap;
            return Clamp(estimated,cap*.55f,cap);
        }
        static void Stripe(Geo g,Vector3 a,Vector3 b,float w,Color32 color){
            var right=MappedStreets.Right((b-a).normalized)*w;
            g.Quad(a-right,a+right,b+right,b-right,color);
        }
        void Rebuild(float size){
            traces.Clear();animated.Clear();
            // Survey centerlines are useful at city scale. At street scale
            // draw on the same directed lane samples the traffic drives on.
            bool close=size<=1.65f;
            if(close)for(int e=0;e<sensor.Length;e++){
                var road=sensor[e];if(road?.current.Valid!=true)continue;
                map.Sample(-1,e,-1,0,false,0,out var a,out _);
                map.Sample(-1,e,-1,map.spans[e>>1].length,false,0,out var b,out _);
                Stripe(traces,a+Vector3.up*.09f,b+Vector3.up*.09f,size,Geo.C(Paint[road.Level],165));
            }
            foreach(var road in feeds.arcs){
                if(!road.current.Valid)continue;
                if(close&&!ParisWorld.Outside(road.center))continue;
                var color=Geo.C(Paint[road.Level],road.Level==0?(byte)173:(byte)240);
                for(int i=1;i<road.points.Length;i++){
                    Vector3 a=road.points[i-1]+Vector3.up*.34f,b=road.points[i]+Vector3.up*.34f;
                    var side=MappedStreets.Right((b-a).normalized)*Min(3,size*.8f);
                    Stripe(traces,a+side,b+side,size,color);
                }
                if(road.current.count>0&&!road.Closed)animated.Add(road);
            }
            foreach(var r in feeds.reports){
                if(close&&!ParisWorld.Outside(r.position))continue;
                for(int i=1;i<r.points.Length;i++)
                    Stripe(traces,r.points[i-1]+Vector3.up*.48f,r.points[i]+Vector3.up*.48f,size*1.18f,
                        Geo.C(r.Rank<4?0xff496b:0xffac40,244));
            }
            traces.Write(overlay);
            width=size;
        }

        // Expected vehicles on an edge = vehicles/second × crossing time.
        // A cap keeps impossible single-lane densities out of the close view.
        void LocalSources(Vector3 center){
            life?.parked.Clear();life?.DetailParking(center);sources.Clear();mass=0;anchor=center;
            float intensity=1;
            if(feeds.volumes!=null){
                float weight=0,total=0;
                foreach(var site in feeds.volumes.sites){
                    float d=(site.Position-center).sqrMagnitude;
                    if(d>550*550)continue;
                    int rate=site.Rate(feeds.local.Hour);
                    if(rate<=0)continue;
                    float w=1/(1+d/22500);
                    total+=w*Clamp(rate/(site.daily>0?18000f:650f),.25f,2.3f);
                    weight+=w;
                }
                intensity=(.3f+total)/(.3f+weight);
            }
            int x=RoundToInt(center.x/16),z=RoundToInt(center.z/16);
            for(int b=Max(0,z-25);b<=Min(Grid.N-1,z+25);b++)
            for(int a=Max(0,x-25);a<=Min(Grid.N-1,x+25);a++)
            for(int k=map.streets[Grid.Index(a,b)];k>=0;k=map.spans[k].link){
                ref var span=ref map.spans[k];
                if(span.path||(span.origin-center).sqrMagnitude>370*370)continue;
                if((span.origin-center).sqrMagnitude<192*192)life?.Park(k);
                for(int e=k*2;e<k*2+2;e++){
                    if(!map.CanDrive(e)||life?.Permitted(e)==false)continue;
                    var road=sensor[e];
                    float visitors=1+.38f*(pulse?.Demand(span.origin)??0);
                    if(!feeds.place.Paris){
                        // Only a road-class and local-time estimate on maps without counters.
                        int h=feeds.local.Hour;
                        bool commute=(int)feeds.local.DayOfWeek is >=1 and <=5&&(h is 7 or 8 or 9 or 16 or 17 or 18);
                        mass+=visitors*intensity*span.length*(life?.Capacity(e)??Clamp(span.half/3,.5f,2))*(life?.Volume(e)??1)*(h<6?.003f:commute?.023f:.012f);
                        sources.Add((e,mass));continue;
                    }
                    if(road?.current.Valid!=true||road.Closed||road.current.count==0)continue;
                    mass+=visitors*span.length*Min(.132f,road.current.count/(3600*Max(.5f,SpeedFor(e,1))));
                    sources.Add((e,mass));
                }
            }
        }
        int Choose(){
            float target=(float)rng.NextDouble()*mass;
            int i=0,j=sources.Count-1;
            while(j>i){
                int k=(i+j)/2;
                if(sources[k].weight<target)i=k+1;else j=k;
            }
            return sources[i].edge;
        }
        // Allocate from the same local density budget on a camera jump.
        // A busy section that should contain at least half a car on average
        // gets its first rounded share before sampling the surrounding area.
        void PopulateSelection(Vector3 center){
            var road=arriving;
            if(road==null||!road.lane.HasValue||road.Closed||(center-road.Focus).sqrMagnitude>100)return;
            int edge=-1;
            float best=float.PositiveInfinity,expected=0,weight=0,at=0;
            foreach(var source in sources){
                float share=source.weight-weight;weight=source.weight;
                int e=source.edge;
                if(sensor[e]!=road)continue;
                var diff=center-map.Origin(e);var dir=map.Dir(e);
                float metres=Clamp(Vector3.Dot(diff,dir),0,map.spans[e>>1].length);
                float cost=(diff-dir*metres).sqrMagnitude;
                if(cost>70*70)continue;
                expected+=share;
                if(cost<best){best=cost;edge=e;at=metres;}
            }
            if(edge<0||expected<.5f)return;
            foreach(var car in cars)
                if((car.motor.pose.Position-center).sqrMagnitude<20*20)return;
            Seed(edge,Max(0,at-12));
        }
        void Seed(int e,float start=-1){
            bool selected=start>=0;
            if(start<0)start=map.spans[e>>1].length*(float)rng.NextDouble();
            var car=pool.Count>0?pool.Pop():new Car();
            car.edges.Clear();car.scooter=false;
            int model=life?.Fleet(map.Origin(e),-20000-serial,out car.scooter)??StreetVehicles.PassingModel(-20000-serial);
            car.path.Clear();car.meters.Clear();car.roads.Clear();
            int back=-1;
            float length=0;
            float initial=SpeedFor(e,pulse?.roadFactor??1);
            for(int n=0;n<110&&length<940;n++){
                ref var span=ref map.spans[e>>1];
                int next=-1;
                float best=-10;
                for(int j=map.first[e];j>=0;j=map.next[j]){
                    if((j>>1)==(e>>1)||!map.CanDrive(j)||sensor[j]?.Closed==true||life?.Permitted(j,e)==false)continue;
                    float dot=Vector3.Dot(map.Dir(e),map.Dir(j));
                    if(dot<-.73f||Abs(map.spans[j>>1].y-span.y)>.25f)continue;
                    float score=dot+(life?.Preference(j,model)??0)+(float)rng.NextDouble()*.97f+(sensor[j]?.current.Valid==true?.65f:0);
                    if(score>best){next=j;best=score;}
                }
                int steps=Max(1,CeilToInt(span.length/4));
                for(int j=n==0?0:1;j<=steps;j++){
                    map.Sample(back,e,next,span.length*j/steps,false,0,out var point,out _);
                    if(car.path.Count>0){
                        float step=Vector3.Distance(point,car.path[^1]);
                        if(step<.03f)continue;
                        length+=step;
                    }
                    car.path.Add(point);car.meters.Add(length);car.roads.Add(sensor[e]);car.edges.Add(e);
                }
                if(next<0)break;
                back=e;e=next;
            }
            if(length<50){pool.Push(car);return;}
            var actor=new StreetActor{Kind=StreetKind.Driver,Id=-20000-serial,Key=-20000-serial,Home=-1,Slot=-1,Network=-1,
                Model=model,Speed=initial*.82f};
            serial++;
            start=Min(length-10,start);
            RoadMotion.Sample(car.path,car.meters,start,out actor.Position,out actor.Forward);
            actor.Tile=MappedStreets.TileAt(actor.Position);
            car.motor.Start(signals,car.path,car.meters,actor,start);
            if((!selected&&inbound.Full(car.motor,signals))||!car.motor.Enter(nearby,car.path,car.meters)){pool.Push(car);return;}
            inbound.Add(car.motor);
            nearby.Add(car.motor.pose,car.motor.speed);
            car.point=0;car.pace=.86f+.25f*(float)rng.NextDouble();
            cars.Add(car);
        }
        void Local(Camera cam,StreetModels models,Material material,Vector3 center,float dt,float seconds,bool reset){
            if(reset||(center-anchor).sqrMagnitude>45*45)LocalSources(center);
            nearby.Clear();
            for(int k=cars.Count-1;k>=0;k--){
                var c=cars[k];var m=c.motor;
                if(m.progress>=c.meters[^1]-.05f||m.wait>105||(m.pose.Position-center).sqrMagnitude>416*416){
                    cars.RemoveAt(k);pool.Push(c);
                }else nearby.Add(m.pose,m.speed);
            }
            int wanted=Min(480,RoundToInt(mass)),tries=0;
            if(cars.Count<wanted){
                inbound.Clear();
                foreach(var c in cars)inbound.Add(c.motor);
            }
            if(arriving!=null){
                if(cars.Count<wanted)PopulateSelection(center);
                arriving=null;
            }
            while(cars.Count<wanted&&tries++<(dt==0?480:10))Seed(Choose());
            if(dt>0){
                signals.SampleQueues(seconds);
                foreach(var c in cars)signals.Waiting(c.motor,seconds);
            }
            foreach(var c in cars)nearby.Request(c.motor,c.path,c.meters,signals,seconds);
            queued=0;
            foreach(var c in cars){
                var m=c.motor;
                while(c.point+1<c.path.Count&&c.meters[c.point]<m.progress)c.point++;
                var road=c.roads[c.point];
                float before=m.progress;
                if(dt>0)m.Advance(signals,nearby,c.path,c.meters,dt,seconds,Min(c.scooter?5.5f:55,SpeedFor(c.edges[c.point],c.pace*(pulse?.roadFactor??1))),c.meters[^1],tiles);
                Traveled+=Max(0,m.progress-before);
                if(m.speed<.3f)queued++;
            }
            var draw=new RenderParams(material){camera=cam,lightProbeUsage=LightProbeUsage.Off,
                motionVectorMode=MotionVectorGenerationMode.ForceNoMotion,shadowCastingMode=ShadowCastingMode.On,receiveShadows=true};
            for(int slot=0;slot<8;slot++){
                int count=0;
                foreach(var c in cars){
                    var p=c.motor.pose;
                    if(c.scooter||p.Model!=slot||p.Forward.sqrMagnitude<.01f)continue;
                    state[count]=CarMotion.State(slot,c.motor.progress,p.Braking);
                    batch[count++]=Matrix4x4.TRS(p.Position,Quaternion.LookRotation(p.Forward),Vector3.one);
                }
                if(life!=null)for(int j=slot;j<life.parked.Count&&count<batch.Length;j+=4){
                    if(slot>=4)break;
                    state[count]=CarMotion.State(slot,0,false);
                    batch[count++]=life.parked[j];
                }
                if(count>0)models.Actors(draw,TransitModels.CarDetail+slot,batch,count,state);
            }
            int riders=0;
            foreach(var c in cars)if(c.scooter){
                var p=c.motor.pose;
                if(p.Forward.sqrMagnitude<.01f)continue;
                batch[riders++]=Matrix4x4.TRS(p.Position,Quaternion.LookRotation(p.Forward),Vector3.one);
            }
            if(riders>0){
                if(!scooterMesh){var geo=new Geo();RoadBicycle.Scooter(geo);scooterMesh=geo.Bake();}
                if(!courierMesh){
                    var geo=new Geo();RoadBicycle.Scooter(geo);
                    geo.Box(0,1.09f,-.65f,.52f,.47f,.44f,Geo.C(0xe2932e));
                    geo.Box(0,1.24f,-.65f,.53f,.039f,.45f,Geo.C(0xffeac3));
                    courierMesh=geo.Bake();
                }
                for(int j=0;j<riders;j++)Graphics.DrawMesh(life!=null&&life.Orders(batch[j].GetColumn(3))&&j%3!=2?courierMesh:scooterMesh,batch[j],material,0,cam);
                for(int j=0;j<riders;j++){
                    batch[j].m13+=.166f;
                    state[j]=StreetModels.Dress(new Vector4(0,.86f,.04f,-4),j);
                }
                models.Actors(draw,TransitModels.PersonDetail,batch,riders,state);
            }
            lights.Draw(cam,signals,seconds);
        }

        void Overview(Camera cam,float range,Vector3 center,float seconds){
            dots.Clear();
            var white=Geo.C(0xfff1c4,240);
            int i=0;
            foreach(var road in animated){
                i++;
                if((center-road.center).sqrMagnitude>(range+1200)*(range+1200))continue;
                var points=road.points;
                float speed=Speed(road)*(pulse?.roadFactor??1);
                float gap=Max(9,speed*3600/road.current.count);
                float d=Repeat(seconds*speed+gap*Repeat(i*.618034f,1),gap);
                for(int j=1;j<points.Length;j++){
                    var delta=points[j]-points[j-1];float length=delta.magnitude;
                    var dir=delta.normalized;
                    while(d<length){
                        var p=points[j-1]+dir*d+MappedStreets.Right(dir)*Min(3,width*.8f)+Vector3.up*.65f;
                        Stripe(dots,p-dir*Min(gap*.23f,width*.8f),p+dir*Min(gap*.23f,width*.8f),width*.43f,white);
                        d+=gap;
                    }
                    d-=length;
                }
            }
            dots.Write(sparks);
            Graphics.DrawMesh(sparks,Matrix4x4.identity,ink,0,cam);
        }
        void DrawFlow(Camera cam,float range){
            // In street views let trees and buildings occlude the road markings.
            // Retain the through-building guide when zooming out to the map.
            ink.SetFloat("_Through",.27f*InverseLerp(180,320,range));
            Graphics.DrawMesh(overlay,Matrix4x4.identity,ink,0,cam);
        }
        // Only the measured lines belong over the playable streets. The game
        // already dispatches its own cars, signals and pedestrians.
        internal void DrawCounters(Camera cam,float range){
            float size=CounterWidth(range);
            if(revision!=feeds.revision||size!=width){
                Rebuild(size);
                revision=feeds.revision;
            }
            DrawFlow(cam,range);
        }
        static float CounterWidth(float range)=>range>5500?8:range>2200?4.8f:range>850?2.75f:range>320?1.65f:.65f;
        internal void Draw(Camera cam,StreetModels models,Material material,Vector3 center,float range,float dt,float seconds,bool colors){
            bool reset=revision!=feeds.revision||localVersion!=(life?.revision??0);
            localVersion=life?.revision??0;
            float size=CounterWidth(range);
            if(reset||size!=width)Rebuild(size);
            if(reset){
                // Drop paths through a newly reported closure before rendering.
                for(int i=cars.Count-1;i>=0;i--)if(cars[i].roads.Exists(a=>a?.Closed==true)||life?.congestion.Count>0&&cars[i].edges.Exists(e=>life.State(e)==6)){
                    pool.Push(cars[i]);cars.RemoveAt(i);
                }
                revision=feeds.revision;
            }
            if(colors)DrawFlow(cam,range);
            if(range<=850&&!ParisWorld.Outside(center))Local(cam,models,material,center,dt,seconds,reset);
            else{
                if(reset)anchor=new Vector3(-50000,0,0);
                if(colors)Overview(cam,range,center,seconds);
            }
        }
        public void Dispose(){
            if(courierMesh)UnityEngine.Object.Destroy(courierMesh);
            if(scooterMesh)UnityEngine.Object.Destroy(scooterMesh);
            lights.Dispose();UnityEngine.Object.Destroy(ink);
            UnityEngine.Object.Destroy(overlay);UnityEngine.Object.Destroy(sparks);
        }
    }
}
