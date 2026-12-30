using System;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal sealed partial class ParisVelib
    {
        internal sealed class Ride
        {
            internal readonly Dock from,to;
            internal readonly bool electric;
            internal readonly double start;
            internal readonly int appearance;
            internal readonly Vector3[] points;
            internal readonly byte[] kind;
            internal readonly float[] metres;
            readonly float[] depart,arrival;
            internal readonly float share;
            internal float distance,remaining,speed,lean;
            internal int edge;
            internal bool waiting;
            internal Vector3 position,forward;
            internal float Duration=>arrival[^1];
            internal float Length=>metres[^1];
            internal Ride(ParisVelib owner,int origin,Option path,bool assist,double when,System.Random random){
                from=owner.stations[origin];to=owner.stations[path.to];
                electric=assist;start=when;share=path.share;
                appearance=unchecked((int)Geo.Hash((uint)when.GetHashCode()^(uint)(origin*997+path.to)));
                int n=path.edges.Length;
                points=new Vector3[n+1];kind=new byte[n];
                depart=new float[n];arrival=new float[n+1];metres=new float[n+1];
                float cruise=(assist?4.85f:3.72f)+(float)random.NextDouble()*.94f;
                Segment Edge(int i)=>owner.geometry[path.edges[i]];
                Vector3 Center(int i)=>i<n?Edge(i).position:to.access;
                // Separate the two directions on streets. Segregated tracks
                // already have their own centerlines, hence the smaller offset.
                Vector3 Offset(int i){
                    var v=Center(i+1)-Center(i);v.y=0;
                    return MappedStreets.Right(v.normalized)*(owner.place.id is 8 or 9?-1:1)*Min(Edge(i).offset,Max(.4f,v.magnitude*.67f));
                }
                for(int i=0;i<=n;i++){
                    var off=i==0?Offset(0):i==n?Offset(n-1):(Offset(i-1)+Offset(i))*.5f;
                    points[i]=Center(i)+off;
                    if(i==0)continue;
                    var segment=Edge(i-1);
                    kind[i-1]=segment.kind;
                    float length=Vector3.Distance(points[i-1],points[i]);
                    metres[i]=metres[i-1]+length;
                    float bend=i>1?Vector3.Angle(points[i-1]-points[i-2],points[i]-points[i-1]):0;
                    bool red=i>1&&segment.signal&&random.NextDouble()<.37;
                    depart[i-1]=arrival[i-1]+(red?random.Next(5,23):0);
                    float velocity=cruise*(segment.kind is 0 or 3 or 4?.85f:1);
                    arrival[i]=depart[i-1]+Max(.02f,length/velocity)+Min(.9f,bend/95f)+(red?1.2f:0);
                }
            }
            internal Vector3 Point(float at){
                int i=Array.BinarySearch(metres,at);
                if(i>=0)return points[i];
                i=Clamp(~i,1,points.Length-1);
                return Vector3.Lerp(points[i-1],points[i],InverseLerp(metres[i-1],metres[i],at));
            }
            internal void Move(float age){
                int i=Array.BinarySearch(arrival,age);
                edge=Clamp(i>=0?i:~i-1,0,kind.Length-1);
                waiting=age<depart[edge];
                float duration=arrival[edge+1]-depart[edge];
                float t=Clamp01((age-depart[edge])/duration);
                distance=Lerp(metres[edge],metres[edge+1],t);
                remaining=Duration-age;
                speed=waiting?0:(metres[edge+1]-metres[edge])/duration;
                position=Point(distance);
                var pre=position-Point(distance-1.55f);
                var post=Point(distance+1.55f)-position;
                var d=pre+post;d.y=0;
                forward=d.sqrMagnitude>.0001f?d.normalized:Vector3.forward;
                lean=waiting?0:Clamp(-Vector3.SignedAngle(pre,post,Vector3.up)*.38f,-13,13);
            }
        }

        internal static Color32 ColorOf(bool electric)=>C(electric?0x64caff:0xb2e858,255);
        readonly Mesh[,] frames=new Mesh[2,TransitModels.Pedals];
        readonly Mesh[] distant=new Mesh[8];
        readonly Matrix4x4[] transform=new Matrix4x4[1];
        readonly Vector4[] stride=new Vector4[1];
        Ride traced;
        Mesh trace;
        Material ink;
        static Mesh Bicycle(bool electric,int step){
            var g=new Geo();
            RoadBicycle.Build(g,step);
            var paint=C(electric?0x168bd5:0x91c937);var steel=C(0x303c43);var strip=C(0xe7e9dc);
            // Luggage basket, battery housing and the coloured rear wheel guards.
            g.Beam(new Vector3(0,.346f,-.06f),new Vector3(0,.64f,.367f),.094f,paint);
            g.Box(0,.748f,.626f,.405f,.043f,.329f,steel);
            g.Box(0,.862f,.788f,.402f,.221f,.024f,paint);
            g.Box(0,.876f,.805f,.128f,.04f,.017f,C(0xfff5d6,246));
            for(int side=-1;side<=1;side+=2){
                g.Box(.193f*side,.97f,.625f,.021f,.024f,.34f,steel);
                for(int j=0;j<7;j++)g.Box(.193f*side,.859f,.478f+.046f*j,.015f,.224f,.014f,steel);
                g.Box(.101f*side,.564f,-.543f,.045f,.194f,.468f,paint);
                g.Box(.126f*side,.594f,-.543f,.009f,.028f,.305f,strip);
            }
            g.Box(0,.692f,-.541f,.251f,.072f,.462f,paint);
            var mesh=g.Bake();mesh.UploadMeshData(true);return mesh;
        }
        void Trace(Ride ride){
            if(traced==ride)return;
            traced=ride;
            ink??=new Material(Resources.Load<Shader>("GuideInk"));
            ink.SetFloat("_Through",.16f);
            trace??=new Mesh();
            var g=new Geo();
            for(int i=0;i<ride.kind.Length;i++){
                var a=ride.points[i]+Vector3.up*.042f;
                var b=ride.points[i+1]+Vector3.up*.042f;
                var w=MappedStreets.Right((b-a).normalized)*.32f;
                var color=ColorOf(ride.electric);color.a=ride.kind[i] is 1 or 2 or 5?(byte)154:(byte)69;
                g.Quad(a-w,a+w,b+w,b-w,color);
            }
            g.Write(trace);
        }
        readonly System.Collections.Generic.List<Ride> privateBikes=new();
        int period=-1;
        internal void Neighbourhood(DistrictLife life,DateTimeOffset t,Vector3 center,float range){
            if(place.id!=5||life==null||range>850)return;
            int h=t.Hour+(t.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday?24:0);
            if(h!=period){
                period=h;privateBikes.Clear();
                var random=new System.Random(6109+h);
                foreach(var counter in life.samples){
                    int index=-1;float best=500*500;
                    for(int j=0;j<stations.Length;j++){
                        if(stations[j].routes.Length==0)continue;
                        float sq=(stations[j].access-counter.p).sqrMagnitude;
                        if(sq<best){best=sq;index=j;}
                    }
                    if(index<0)continue;
                    var paths=stations[index].routes;
                    int count=Min(35,RoundToInt(counter.values[h]*.067f));
                    for(int j=0;j<count;j++){
                        var path=paths[random.Next(paths.Length)];
                        if(path.edges.Length>0)privateBikes.Add(new Ride(this,index,path,false,random.NextDouble()*500,random));
                    }
                }
            }
            foreach(var cyclist in privateBikes)cyclist.Move(Repeat((float)(t.TimeOfDay.TotalSeconds+cyclist.start),Max(.1f,cyclist.Duration)));
        }
        internal void Draw(Camera cam,StreetModels models,Material street,Vector3 center,float distance,bool open){
            if(distance>850)return;
            if(open&&lines&&selected!=null){
                Trace(selected);
                Graphics.DrawMesh(trace,Matrix4x4.identity,ink,0,cam);
            }
            var draw=new RenderParams(street){camera=cam,lightProbeUsage=LightProbeUsage.Off,
                motionVectorMode=MotionVectorGenerationMode.ForceNoMotion,shadowCastingMode=ShadowCastingMode.On,receiveShadows=true};
            for(int ix=0;ix<visible.Count+privateBikes.Count;ix++){
                var ride=ix<visible.Count?visible[ix]:privateBikes[ix-visible.Count];
                if((ride.position-center).sqrMagnitude>Max(160000,distance*distance*2.5f))continue;
                int phase=FloorToInt(Repeat(ride.distance/4.42f,1)*TransitModels.Pedals)%TransitModels.Pedals;
                var pose=Matrix4x4.TRS(ride.position,Quaternion.LookRotation(ride.forward)*Quaternion.Euler(0,0,ride.lean),Vector3.one);
                Mesh model;
                if((cam.transform.position-ride.position).sqrMagnitude<65*65){
                    int key=ride.electric?1:0;
                    model=frames[key,phase]??=Bicycle(ride.electric,phase);
                    transform[0]=pose;stride[0]=StreetModels.Resident(48+phase,ride.appearance);
                    int style=(ride.appearance&int.MaxValue)%6;
                    models.Actors(draw,TransitModels.PersonDetail+style*StreetPeople.WalkFrames,transform,1,stride);
                }else{
                    int k=phase/3;
                    if(!distant[k]){
                        var g=new Geo();CycleModel.Build(g,k*3);
                        distant[k]=g.Bake();distant[k].UploadMeshData(true);
                    }
                    model=distant[k];
                }
                Graphics.DrawMesh(model,pose,street,0,cam,0,null,ShadowCastingMode.On,true);
            }
        }
        void ReleaseArt(){
            foreach(var mesh in frames)UnityEngine.Object.Destroy(mesh);
            foreach(var mesh in distant)UnityEngine.Object.Destroy(mesh);
            UnityEngine.Object.Destroy(trace);UnityEngine.Object.Destroy(ink);
        }
    }
}
