using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Haven.MappedStreets;
using Entry=Haven.DistrictLife.Entry;

namespace Haven
{
    internal sealed partial class StreetScene : IDisposable
    {
        readonly Mesh[] mesh=new Mesh[24];
        readonly Matrix4x4[][] batches=new Matrix4x4[24][];
        readonly int[] counts=new int[24];
        readonly Matrix4x4[] crowd=new Matrix4x4[128];
        readonly Vector4[] pose=new Vector4[128];
        readonly List<Entry> features=new(),exits=new();
        internal readonly List<Entry> signs=new(),shops=new(),doors=new();
        readonly List<(Vector3 p,bool lake)> habitat=new();
        readonly List<(double at,Entry exit,int size)> waves=new();
        sealed class Route {
            internal readonly HeavyRoads.Course path=new();
            internal float length;
            internal int model,key;
        }
        readonly List<Route> services=new();
        MappedStreets map;
        Vector3 origin;
        int revision=-1;
        readonly Matrix4x4[] diners=new Matrix4x4[48];
        readonly Vector4[] dining=new Vector4[48],brushMotion=new Vector4[256];
        long lastCall;
        internal int tables,flock,vehicles,passengers;
        internal string species;
        void Show(int id,Vector3 p,Vector3 dir,float size=1){
            if(counts[id]>=256||dir.sqrMagnitude<.001f)return;
            var rows=batches[id]??=new Matrix4x4[256];
            rows[counts[id]++]=Matrix4x4.TRS(p,Quaternion.LookRotation(dir),Vector3.one*size);
        }
        void RouteFrom(DistrictLife life,Entry s,int model){
            int k=life.Near(s.p,32,out _);
            if(k<0||map.spans[k].half<1.6f)return;
            foreach(var existing in services)if(existing.key==k&&existing.model==model)return;
            int e=k*2;
            if(!map.CanDrive(e)||!life.Permitted(e))e^=1;
            if(!map.CanDrive(e)||!life.Permitted(e))return;
            var route=new Route{model=model,key=k};
            var heavy=life.heavy;
            // Deliveries return to the same curb after a full block.
            // Repeating an open polyline used to teleport the van to its start.
            if(heavy.ServiceAccess(e,route.path)||heavy.ServiceAccess(e^1,route.path)||
               heavy.ServiceLoop(e,route.path)||heavy.ServiceLoop(e^1,route.path)){
                route.length=route.path.Length;
                services.Add(route);
            }
        }
        void Scan(DistrictLife d,Vector3 center,Tile[] tiles,DateTimeOffset time,Camera camera){
            origin=center;revision=d.revision;lastCall=0;
            shops.Clear();doors.Clear();
            foreach(var s in d.DetailNear(center)){
                if((s.p-center).sqrMagnitude>160*160)continue;
                if(s.kind is 41 or 49 or 53 or 55 or 56)shops.Add(s);
                if(s.kind==42&&s.a<6&&s.a!=2&&s.edge>=0)doors.Add(s);
            }
            shops.Sort((a,b)=>(a.p-center).sqrMagnitude.CompareTo((b.p-center).sqrMagnitude));
            features.Clear();exits.Clear();habitat.Clear();signs.Clear();
            // Camera and feed refreshes must not delete a van still in view.
            for(int i=services.Count-1;i>=0;i--){
                var route=services[i];
                if((route.path.points[0]-center).sqrMagnitude<240*240)continue;
                var pose=ServicePose(route,time.ToUnixTimeMilliseconds()*.001);
                var view=camera.WorldToViewportPoint(pose.p);
                if(view.z>0&&view.x>-.1f&&view.x<1.1f&&view.y>-.1f&&view.y<1.1f)continue;
                services.RemoveAt(i);
            }
            foreach(var s in d.Nearby(center)){
                float range=(s.p-center).sqrMagnitude;
                if(range>220*220)continue;
                if(s.kind==32||s.kind is 1 or 31&&!MappedArt.InsideBuilding(s.p))features.Add(s);
                if(s.kind is 4 or 6)exits.Add(s);
                if(s.kind==11&&((s.b&640)!=0||s.name.Length>0))signs.Add(s);
                if(s.kind==8||s.kind==39){
                    if(habitat.Count<3)habitat.Add((s.p,false));
                }
            }
            features.Sort((a,b)=>(a.p-center).sqrMagnitude.CompareTo((b.p-center).sqrMagnitude));
            int parcels=0,trash=0;
            foreach(var route in services){
                if((route.path.points[0]-center).sqrMagnitude>190*190)continue;
                if(route.model==Parcel)parcels++;
                else if(route.model==Refuse)trash++;
            }
            foreach(var s in d.Nearby(center)){
                if((s.p-center).sqrMagnitude>190*190)continue;
                int seed=TileAt(s.p);
                if(s.kind is 1 or 2&&d.Serving(s)&&parcels<3&&((s.a&3)!=0||d.hour<11)){
                    RouteFrom(d,s,Parcel);parcels++;
                }
                if(s.kind is 5 or 2&&trash<2&&d.hour>=5&&d.hour<11&&(seed+time.DayOfYear)%3==0){
                    RouteFrom(d,s,Refuse);trash++;
                }
            }
            int waters=0,parks=0;
            for(int j=-5;j<=5;j++)for(int i=-5;i<=5;i++){
                var p=center+new Vector3(i*28,0,j*28);
                if(ParisWorld.Outside(p))continue;
                if(waters<4&&RealRegion.Current.Shore(p.x/16,p.z/16)<-.9f){habitat.Add((p,true));waters++;}
                else if(tiles[TileAt(p)].kind==Kind.Park&&parks<4){habitat.Add((p,false));parks++;}
            }
            if(habitat.Count==0)habitat.Add((center,false));
        }
        void Calls(ParisTransit network,DistrictLife d,double seconds){
            long bucket=(long)seconds/2;
            if(bucket==lastCall)return;
            lastCall=bucket;waves.Clear();
            if(network==null||exits.Count==0)return;
            foreach(var train in network.active){
                if(train.Line.mode==ParisTransit.Bus)continue;
                for(int i=train.call;i>=Max(0,train.call-1);i--){
                    double at=train.start+train.arrival[i],age=seconds-at;
                    if(age<0||age>87||!train.VisibleStop(i))continue;
                    var stop=train.path.Point(train.path.at[i]);stop.y=0;
                    if((stop-origin).sqrMagnitude>440*440)continue;
                    Entry entry=null;float best=245*245;
                    foreach(var s in exits){
                        float v=(s.p-stop).sqrMagnitude+(s.kind==6?120*120:0);
                        if(v<best){best=v;entry=s;}
                    }
                    if(entry!=null)waves.Add((at,entry,Clamp(4+RoundToInt(d.Foot(stop)*4),4,22)));
                }
            }
        }
        void Passengers(DistrictLife d,StreetModels models,RenderParams draw,double seconds){
            passengers=0;
            foreach(var w in waves){
                float age=(float)(seconds-w.at)-8;
                if(age<0||age>76)continue;
                int k=d.Near(w.exit.p,38,out var p);
                if(k<0)continue;
                var span=map.spans[k];
                float along=Vector3.Dot(p-span.origin,span.dir);
                var right=Right(span.dir)*Sign(Vector3.Dot(w.exit.p-p,Right(span.dir)));
                for(int j=0;j<w.size&&passengers<crowd.Length;j++){
                    float m=(age-j*1.24f)*(1.13f+.06f*(j%5));
                    if(m<0||m>51)continue;
                    float sign=j%2==0?1:-1;
                    var start=p+right*(span.half+.47f+.26f*(j%4));
                    float approach=(start-w.exit.p).magnitude;
                    if(approach>24)continue;
                    float offset=m-approach;
                    if(offset>0&&(along+sign*offset<0||along+sign*offset>span.length))continue;
                    var pos=offset<0?Vector3.MoveTowards(w.exit.p,start,m):start+span.dir*(offset*sign);
                    var dir=offset<0?start-w.exit.p:span.dir*sign;
                    if(dir.sqrMagnitude<.001f)continue;
                    pose[passengers]=StreetModels.Resident((int)(m/1.48f%1*48),j*383);
                    crowd[passengers++]=Matrix4x4.TRS(pos,Quaternion.LookRotation(dir),Vector3.one);
                }
            }
            if(passengers>0)models.Actors(draw,TransitModels.PersonDetail,crowd,passengers,pose);
        }
        static HeavyRoads.Pose ServicePose(Route r,double seconds){
            float speed=r.model==Parcel?5:r.model==Refuse?2.7f:1.92f;
            float elapsed=(float)((seconds+r.key%359)%(r.length/speed+41));
            float m=Min(r.length,Max(0,elapsed-9)*speed);
            if(r.path.bay>0){
                float bay=r.path.bay;
                float enter=r.path.reverseIn?1.2f:speed,leave=r.path.reverseIn?speed:1.2f;
                elapsed=(float)((seconds+r.key%359)%(bay/enter+bay/leave+41));
                m=Min(bay,elapsed*enter)+Clamp((elapsed-bay/enter-32)*leave,0,bay);
            }
            return r.path.At(m);
        }
        void Service(double seconds){
            foreach(var r in services){
                var q=ServicePose(r,seconds);
                Show(r.model,q.p,q.f);
            }
        }
        void Birds(DistrictLife d,float t){
            species=null;
            if(d.seasonBirds.Count==0||d.hour<5||d.hour>=21)return;
            foreach(var patch in habitat){
                int key=TileAt(patch.p);
                var row=d.seasonBirds[key%d.seasonBirds.Count];
                foreach(var s in d.seasonBirds)if(patch.lake?s.b==1||s.b==2:s.b!=1&&row.b==1){row=s;break;}
                species??=row.name;
                bool duck=patch.lake&&row.b==1;
                bool ground=!patch.lake&&row.b==4&&RealRegion.Current.Shore(patch.p.x/16,patch.p.z/16)>.94f;
                int n=Clamp(2+FloorToInt(Log10(1+row.values[0])),2,7);
                for(int j=0;j<n;j++){
                    float a=t*(duck?.15f:ground?.51f:.42f)+key%31+j*.56f;
                    var dir=new Vector3(Cos(a),0,-Sin(a));
                    float radius=duck?2+j*.59f:ground?1+j*.47f:14+1.55f*j;
                    var pos=patch.p+new Vector3(Sin(a)*radius,ground?.06f:duck?.014f:18+j*.83f+Sin(2*a),Cos(a)*radius);
                    if(duck&&RealRegion.Current.Shore(pos.x/16,pos.z/16)>0)continue;
                    int frame=duck||ground?0:Sin(t*15+j)>.1f?1:2;
                    Show(Bird+3*row.b+frame,pos,dir,duck?1.54f:row.b==2?1.32f:row.b==5?.74f:1);
                }
            }
        }
        internal void Draw(Camera cam,StreetModels models,Material material,Vector3 center,float range,DateTimeOffset t,
            Tile[] tiles,CityPulse pulse,ParisTransit transit,bool walkers,CleaningBook cleaning,SnowPrints prints=null,bool plough=false){
            species=null;
            var d=pulse.atlas?.life;
            tables=flock=vehicles=passengers=0;
            if(d==null||range>405||ParisWorld.Outside(center))return;
            map??=MappedStreets.For(RealRegion.Current);
            if(revision!=d.revision||(origin-center).sqrMagnitude>49*49)Scan(d,center,tiles,t,cam);
            double seconds=t.ToUnixTimeMilliseconds()*.001;
            float clock=(float)(seconds%86400);
            Array.Clear(counts,0,counts.Length);
            var draw=new RenderParams(material){camera=cam,lightProbeUsage=LightProbeUsage.Off,
                motionVectorMode=MotionVectorGenerationMode.ForceNoMotion,shadowCastingMode=ShadowCastingMode.On,receiveShadows=true};
            if(walkers){Calls(transit,d,seconds);Passengers(d,models,draw,seconds);}
            Service(seconds);Birds(d,clock);
            foreach(var s in shops)if(s.kind is 41 or 49&&d.Serving(s))Show(23,s.p,s.q);
            if(walkers&&range<145){
                int n=0;
                foreach(var s in doors){
                    float phase=Repeat(clock+(int)(s.p.x*913+s.p.z*373),d.hour<6?260:54);
                    if(phase>2.6f||(s.p-center).sqrMagnitude>80*80)continue;
                    bool entering=((int)s.p.x&1)==1;
                    var p=s.p+s.q*(entering?2.8f-phase:.2f+phase);
                    dining[n]=StreetModels.Resident((int)(phase/1.48f%1*48),(int)s.p.x);
                    diners[n++]=Matrix4x4.TRS(p,Quaternion.LookRotation(entering?-s.q:s.q),Vector3.one*Clamp01(Min(phase,2.6f-phase)*5));
                    if(n>=diners.Length)break;
                }
                if(n>0)models.Actors(draw,TransitModels.PersonDetail,diners,n,dining);
            }
            // Replay uses the displayed local time. Surveyed curb restrictions
            // take precedence where the city supplies a sweeping calendar.
            int seated=0;
            if(d.Count(32)==0){
                float now=(float)t.TimeOfDay.TotalSeconds;
                for(int j=0;j<cleaning.CountRuns;j++){
                    var run=cleaning.Route(j);
                    float at=run.RouteTime(now,plough);
                    if(run.edges.Count==0||at<run.start||at>=run.end)continue;
                    int step=run.Step((int)at),edge=run.edges[step];
                    ref var span=ref map.spans[edge>>1];
                    if((span.origin-center).sqrMagnitude>220*220)continue;
                    int prev=step==0?-1:run.edges[step-1],next=step+1==run.edges.Count?-1:run.edges[step+1];
                    if(!d.Permitted(edge,prev))continue;
                    map.Sample(prev,edge,next,span.length*((at-run.start)/CleaningBook.Seconds-step),false,0,out var point,out var dir);
                    if(d.heavy.FitsTruck(point,dir))Show(Sweeper,point,dir);
                }
            }
            foreach(var s in features){
                if((s.p-center).sqrMagnitude>172*172)continue;
                if(s.kind==32){
                    if(counts[Sweeper]>=2||d.collection==0||!d.ActiveSweep(s))continue;
                    var delta=s.q-s.p;
                    if(delta.sqrMagnitude<100)continue;
                    float travel=Repeat(clock*1.68f+TileAt(s.p)%111,delta.magnitude+109);
                    if(travel>delta.magnitude)continue;
                    var dir=delta.normalized*((s.a&256)==0?-1:1);
                    int k=d.Near(((s.a&256)==0?s.q:s.p)+dir*travel,10,out var curb);
                    if(k>=0){
                        curb+=Right(dir)*(map.spans[k].half-1);
                        if(d.heavy.FitsTruck(curb,dir))Show(Sweeper,curb,dir);
                    }
                }
                if(s.kind!=31&&s.kind!=1||tables>=112||!d.Serving(s))continue;
                int n=s.kind==31?Clamp((int)(s.q.x/1.96f),1,5):2;
                var axis=d.Direction(s);
                bool shade=pulse.exposure<.35f&&(pulse.solar?.direct??230)>110&&t.Hour<20;
                for(int i=0;i<n;i++){
                    uint seed=Geo.Hash((uint)(TileAt(s.p)*53+i));
                    var p=s.p+axis*((i-(n-1)*.5f)*2.23f);
                    bool busy=walkers&&seed%100<72*(1-pulse.exposure);
                    bool near=busy&&seated+2<=diners.Length&&(cam.transform.position-p).sqrMagnitude<48*48;
                    float scale=s.kind==31&&s.q.z is >0 and <1?.8f:1;
                    Show(busy&&!near?Guest:Bistro,p,axis,scale);
                    if(near){
                        // Estimated terrace guests in Live mode have no household records.
                        int first=1+(int)(seed&0x1fffffff);
                        for(int side=-1;side<=1;side+=2){
                            int guest=side<0?first:first+1;
                            var beat=Vector4.zero;
                            Transit.Conversation(guest,side<0?first+1:first,seconds,ref beat);
                            diners[seated]=Matrix4x4.TRS(p+axis*(side*.68f*scale),Quaternion.LookRotation(-axis*side),Vector3.one*scale);
                            dining[seated++]=StreetModels.Dress(new Vector4(beat.x,beat.z,Abs(beat.y),-2),guest);
                        }
                    }
                    if(shade&&i%2==0)Show(Awning,p,axis);
                    tables++;
                }
            }
            if(seated>0)models.Actors(draw,TransitModels.PersonDetail,diners,seated,dining);
            for(int id=0;id<mesh.Length;id++){
                if(counts[id]==0)continue;
                if(id>=Bird&&id<23)flock+=counts[id];else if(id>=Sweeper&&id<Bird)vehicles+=counts[id];
                if(id==Sweeper){
                    float spin=clock*1.68f/.454f;
                    var state=new Vector4(Cos(spin),Sin(spin),0,-1);
                    for(int j=0;j<counts[id];j++)brushMotion[j]=state;
                    float nearest=82*82;
                    Vector4 brush=default;
                    for(int j=0;j<counts[id];j++){
                        var m=batches[id][j];
                        prints?.Trace(-710000000-j,m.GetColumn(3),m.GetColumn(2),false,false,plough);
                        float distance=(cam.transform.position-new Vector3(m.m03,m.m13,m.m23)).sqrMagnitude;
                        if(distance>=nearest)continue;
                        nearest=distance;
                        brush=new Vector4(m.m03+m.m02*2,m.m23+m.m22*2,m.m02,m.m22);
                    }
                    Shader.SetGlobalInteger("_SweepCount",nearest<82*82?1:0);
                    if(nearest<82*82)Shader.SetGlobalVector("_SweepPose",brush);
                    if(plough){
                        if(!mesh[id]){var blade=new Geo();SnowPrints.Blade(blade);mesh[id]=blade.Bake();}
                        if(SystemInfo.supportsInstancing&&material.enableInstancing)Graphics.RenderMeshInstanced(draw,mesh[id],0,batches[id],counts[id]);
                        else for(int j=0;j<counts[id];j++)Graphics.DrawMesh(mesh[id],batches[id][j],material,0,cam);
                    }
                    models.FleetBatch(draw,ImportedFleet.Count+2,batches[id],counts[id],brushMotion);
                    continue;
                }
                if(!mesh[id])mesh[id]=Model(id);
                if(SystemInfo.supportsInstancing&&material.enableInstancing)Graphics.RenderMeshInstanced(draw,mesh[id],0,batches[id],counts[id]);
                else for(int j=0;j<counts[id];j++)Graphics.DrawMesh(mesh[id],batches[id][j],material,0,cam);
            }
        }
        public void Dispose(){foreach(var m in mesh)if(m)UnityEngine.Object.Destroy(m);}
    }
}
