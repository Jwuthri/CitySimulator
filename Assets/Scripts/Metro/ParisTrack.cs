using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;
using Object=UnityEngine.Object;

namespace Haven
{
    internal sealed partial class ParisWorld
    {
        internal sealed class Pathway
        {
            internal int start,end,line;
            internal Vector3[] points;
            internal float[] meters;
            internal Bounds bounds;
            internal float Length=>meters[meters.Length-1];
            internal Vector3 Sample(int from,float d){
                if(start!=from)d=Length-d;
                int a=0,b=points.Length-1;
                while(b>a+1){
                    int j=(a+b)/2;
                    if(meters[j]<d)a=j;else b=j;
                }
                return Vector3.LerpUnclamped(points[a],points[b],(d-meters[a])/Max(.001f,meters[b]-meters[a]));
            }
        }
        readonly Dictionary<(int,int,int),Pathway> paths=new();
        readonly Mesh[,] stock=new Mesh[32,2];
        readonly List<int> running=new();
        int runSecond=-1;
        Mesh guideway,tunnelBase,travellerMark;
        Vector3 lastGuide=new Vector3(999999,0,0);
        int lastLine=-2;
        readonly InstanceStream streetBatches=new();
        readonly HashSet<Vector2Int> laid=new();
        internal Vector3 Station(int line,int id){
            var p=region.hubs[id].point;
            return new Vector3(p.x,Elevation(line,p.x,p.y),p.y);
        }
        static float Elevation(int line,float x,float z){
            // The survey provides plan geometry. Use a smooth tunnel portal
            // through the central RER section and a shallow Métro cutaway.
            if(line<16)return -8;
            if(line>=22||line==16)return .32f;
            float radius=Sqrt((x-4088)*(x-4088)+(z-4088)*(z-4088));
            return SmoothStep(-8,.32f,InverseLerp(3200,5050,radius));
        }
        void LoadTrack(){
            using var file=new BinaryReader(File.OpenRead(Path.Combine(Application.streamingAssetsPath,"Regions","ParisTracks.bin")));
            if(file.ReadInt32()!=0x52544b31)throw new InvalidDataException("Paris tracks");
            int n=file.ReadInt32();
            for(int i=0;i<n;i++){
                int line=file.ReadByte(),a=file.ReadUInt16(),b=file.ReadUInt16(),m=file.ReadUInt16();
                var path=new Pathway{line=line,start=a,end=b,points=new Vector3[m],meters=new float[m]};
                for(int j=0;j<m;j++){
                    float x=file.ReadSingle(),z=file.ReadSingle();
                    var p=new Vector3(x,Elevation(line,x,z),z);
                    path.points[j]=p;
                    if(j==0)path.bounds=new Bounds(p,Vector3.zero);
                    else{
                        path.meters[j]=path.meters[j-1]+Vector3.Distance(p,path.points[j-1]);
                        path.bounds.Encapsulate(p);
                    }
                }
                if(path.Length>.1f)paths[(line,a,b)]=path;
            }
        }
        Pathway Link(ParisRegion.Train t,int j){
            int a=t.calls[j].hub,b=t.calls[j+1].hub;
            paths.TryGetValue((t.line,Min(a,b),Max(a,b)),out var path);
            return path;
        }
        internal bool ProtectedTrack(Vector3 p){
            foreach(var path in paths.Values){
                if(path.bounds.SqrDistance(p)>180)continue;
                var pts=path.points;
                for(int i=1;i<pts.Length;i++){
                    var a=pts[i-1];var d=pts[i]-a;
                    float u=Clamp01(Vector3.Dot(p-a,d)/Max(.01f,d.sqrMagnitude));
                    var s=a+u*d;
                    if(s.y> -2&&(s-p).sqrMagnitude<135)return true;
                }
            }
            return false;
        }
        // Distance is measured along the path, so the rear coaches stay on
        // the previous curve while the head of the train enters the next one.
        Vector3 Along(ParisRegion.Train t,int j,float distance){
            int last=t.calls.Length-2;
            for(int k=0;k<t.calls.Length;k++){
                var path=Link(t,j);
                if(path==null)return Station(t.line,t.calls[j].hub);
                if(distance<0&&j>0){j--;distance+=Link(t,j)?.Length??0;continue;}
                if(distance>path.Length&&j<last){j++;distance-=path.Length;continue;}
                return path.Sample(t.calls[j].hub,distance);
            }
            return Station(t.line,t.calls[j].hub);
        }
        internal Vector3 TrainPoint(int id,float time,float offset=0){
            var t=region.trains[id];var c=t.calls;
            int j=t.At((int)time);
            if(j<0)j=t.Clock((int)time)<c[0].arr?0:c.Length-1;
            if(j==c.Length-1)return Along(t,j-1,(Link(t,j-1)?.Length??0)+offset);
            float length=Link(t,j)?.Length??0;
            float now=t.Clock((int)time)+(time-Floor(time));
            float seconds=Max(1,c[j+1].arr-c[j].dep);
            float u=Clamp01((now-c[j].dep)/seconds);
            float ramp=Min(.24f,10/seconds);
            float f=u<ramp?.5f*u*u/ramp:u>1-ramp?1-ramp-.5f*(1-u)*(1-u)/ramp:u-.5f*ramp;
            return Along(t,j,length*f/(1-ramp)+offset);
        }
        internal Vector3 Direction(int id,float time){
            Vector3 d=TrainPoint(id,time,3)-TrainPoint(id,time,-3);
            return d.sqrMagnitude<.01f?Vector3.forward:d.normalized;
        }
        void Rails(Geo g,Vector3 a,Vector3 b,bool detailed){
            var d=b-a;
            var side=Vector3.Cross(Vector3.up,d).normalized;
            float length=d.magnitude;
            if(length<.05f)return;
            void Strip(float w,float h,Color32 color){
                var l=a+Vector3.up*h;var r=b+Vector3.up*h;
                g.Quad(l-side*w,r-side*w,r+side*w,l+side*w,color);
            }
            Strip(2.26f,.03f,C(0x545152));
            if(!detailed)return;
            for(int i=-1;i<=1;i+=2){
                Vector3 delta=Vector3.up*.186f+side*(.79f*i);
                g.Beam(a+delta,b+delta,.105f,C(0xb6bfc3));
                if(a.y<0){
                    var edge=side*(2.14f*i);
                    g.Beam(a+edge+Vector3.up*.23f,b+edge+Vector3.up*.23f,.45f,C(0xa8afb5));
                    var lip=side*8.7f*i;
                    g.Beam(a+lip,b+lip,1.8f,C(0x505863));
                    for(float s=2;s<length;s+=9){
                        var light=a+d*(s/length)+lip+Vector3.up;
                        g.Beam(light,light+d.normalized*.86f,.19f,C(0xffca7d,212));
                    }
                }
            }
            for(float u=.45f;u<length;u+=.92f){
                var p=a+d*(u/length)+Vector3.up*.085f;
                g.Beam(p-side*1.3f,p+side*1.3f,.13f,C(0x837267));
            }
        }
        void Guideway(Vector3 center,int line){
            if(line==lastLine&&(center-lastGuide).sqrMagnitude<165*165)return;
            lastGuide=center;lastLine=line;
            var g=new Geo();laid.Clear();
            foreach(var path in paths.Values){
                bool active=path.line==line;
                if(!active&&path.line<16||path.bounds.SqrDistance(center)>1500*1500)continue;
                var pts=path.points;
                for(int j=1;j<pts.Length;j++){
                    var a=pts[j-1];var b=pts[j];
                    Vector3 d=b-a;
                    float len=d.magnitude;
                    if(len<.01f)continue;
                    d/=len;
                    float t=Clamp(Vector3.Dot(center-a,d),0,len);
                    if((center-a-t*d).sqrMagnitude>1480*1480)continue;
                    a+=d*Max(0,t-1420);b-=d*Max(0,len-t-1420);
                    if(!active&&(!Outside(a)||a.y<0))continue;
                    var key=new Vector2Int(RoundToInt(a.x+b.x),RoundToInt(a.z+b.z));
                    if(!laid.Add(key))continue;
                    Rails(g,a,b,(center-a-d*Clamp(Vector3.Dot(center-a,d),0,(b-a).magnitude)).sqrMagnitude<420*420);
                }
            }
            var stops=new HashSet<int>();
            foreach(var path in paths.Values){
                if(line>=0&&path.line!=line||path.bounds.SqrDistance(center)>700*700)continue;
                for(int i=0;i<2;i++){
                    int id=i==0?path.start:path.end;
                    Vector3 point=Station(path.line,id);
                    if((point-center).sqrMagnitude>700*700||!Outside(point)&&line<0||point.y<0&&line<0||!stops.Add(id))continue;
                    Vector3 along=path.Sample(id,12)-point;
                    if(along.sqrMagnitude<1)continue;
                    float yaw=Atan2(along.x,along.z)*Rad2Deg;
                    var rot=Quaternion.Euler(0,yaw,0);
                    g.yaw=yaw;
                    foreach(int sign in new[]{-1,1}){
                        g.origin=point+rot*new Vector3(4.3f*sign,0,0);
                        g.Box(0,.06f,0,4.5f,.52f,104,C(0xbab9b3));
                        g.Box(-1.97f*sign,.34f,0,.33f,.04f,104,C(0xffc64d));
                        for(int k=-4;k<=4;k++){
                            g.Box(1.6f*sign,1.89f,11*k,.14f,3.22f,.14f,C(0x345164));
                            g.Box(1.6f*sign,3.52f,11*k,.18f,.16f,1.3f,C(0xfff3c7,181));
                            if(k%2==0)g.Box(1.52f*sign,2.59f,k*11,.18f,.63f,3.1f,C(0x25456b));
                            g.Box(1.45f*sign,.65f,11*k+2,.54f,.48f,3,C(0x886741));
                        }
                    }
                    g.yaw=0;g.origin=Vector3.zero;
                }
            }
            if(guideway)Object.Destroy(guideway);
            guideway=g.Count>0?g.Bake():null;
        }
        Mesh Coach(int line,int cab,Color32 tint){
            if(!stock[line,cab]){
                var g=new Geo();
                if(line>=17)g.scale=new Vector3(1,1.07f,1.4f);
                MetroArt.Car(g,tint,cab==1);
                stock[line,cab]=g.Bake();
            }
            return stock[line,cab];
        }
        void Person(Camera cam,StreetModels people,Vector3 p,Vector3 direction,int seed,int frame){
            var model=people.Citizen(seed&7,seed);
            streetBatches.Add(cam,model.near,model.material,Matrix4x4.TRS(p,Quaternion.LookRotation(direction),Vector3.one),
                StreetModels.Resident(frame,seed));
        }
        internal void Traffic(Camera cam,Material city,StreetModels people,Vector3 center,float time,int track,int walker,Vector3 foot,Vector3 facing,ParisRail rail,bool car,bool indoors,Mesh[] fleet,bool unit){
            Commuters(cam,people,city,fleet,center,time,walker);
            streetBatches.Flush(cam);
            int sec=(int)time;
            if(runSecond!=sec){
                running.Clear();runSecond=sec;
                for(int i=0;i<region.trains.Length;i++)if(region.trains[i].At(sec)>=0)running.Add(i);
            }
            int line=track<0?-1:region.trains[track].line;
            if(walker<0&&line<0&&!Outside(center)&&Min(Min(center.x,center.z),8176-Max(center.x,center.z))>1600)return;
            if((line>=0||walker>=0)&&center.y<2){
                if(!tunnelBase){
                    var bed=new Geo();
                    bed.Box(0,-9.04f,0,220,1.8f,220,C(0x303942));
                    tunnelBase=bed.Bake();
                }
                Graphics.DrawMesh(tunnelBase,new Vector3(center.x,0,center.z),Quaternion.identity,city,0,cam);
            }
            Guideway(center,line);
            if(guideway)Graphics.DrawMesh(guideway,Vector3.zero,Quaternion.identity,city,0,cam);
            foreach(int i in running){
                var t=region.trains[i];
                if(i!=track&&t.line<16)continue;
                int at=t.At(sec);
                if(at<0)continue;
                if(i!=track&&at+1<t.calls.Length&&Link(t,at)?.bounds.SqrDistance(center)>1350*1350)continue;
                var p=TrainPoint(i,time);
                if(i!=track&&(p.y<0||!Outside(p)||(p-center).sqrMagnitude>1200*1200))continue;
                Color32 tint=C(t.line==31?0x237dac:rail.routes[t.line].colour);
                float pitch=t.line<17?11.48f:16.072f;
                for(int k=-3;k<=3;k++){
                    var a=TrainPoint(i,time,pitch*k-pitch*.46f);
                    var b=TrainPoint(i,time,pitch*k+pitch*.46f);
                    if((a-b).sqrMagnitude<.2f)continue;
                    var rot=Quaternion.LookRotation(k==-3?a-b:b-a);
                    streetBatches.Add(cam,Coach(t.line,Abs(k)==3?1:0,tint),city,Matrix4x4.TRS((a+b)*.5f+Vector3.up*.23f,rot,Vector3.one));
                }
                int j=at;
                if(j+1<t.calls.Length&&t.Clock(sec)>t.calls[j].dep)j++;
                var call=t.calls[j];
                int wait=call.dep-t.Clock(sec);
                if(wait<0||wait>55||(p-center).sqrMagnitude>280*280)continue;
                var dir=Direction(i,time);
                var side=Vector3.Cross(Vector3.up,dir).normalized;
                for(int k=0;k<Min(14,call.board);k++){
                    var pos=Station(t.line,call.hub)+side*(2.1f+Clamp01(wait/12f)*(k%4)*.55f)+dir*((k%5-2)*4.5f+k*.18f);
                    Person(cam,people,pos,-side,k+call.hub,wait>12?-1:(k+sec*6)%24);
                }
            }
            if(walker>=0||unit){
                if(walker>=0&&!indoors)RoadActor(cam,people,walker,foot,facing,time,car);
                if(!travellerMark){
                    var g=new Geo();
                    for(int i=0;i<28;i++){
                        Vector3 Point(int n)=>Quaternion.Euler(0,360f*n/28,0)*Vector3.forward*1.18f;
                        g.Beam(Point(i),Point(i+1),.14f,C(0x67f5d0,219));
                    }
                    g.Box(0,2.65f,0,.45f,.45f,.45f,C(0x67f5d0,219),45);
                    travellerMark=g.Bake();
                }
                Graphics.DrawMesh(travellerMark,foot+Vector3.up*.2f,Quaternion.identity,city,0,cam);
            }
            streetBatches.Flush(cam);
        }
        void DisposeTrack(){
            lamps?.Dispose();
            if(tunnelBase)Object.Destroy(tunnelBase);
            if(travellerMark)Object.Destroy(travellerMark);
            foreach(var m in stock)if(m)Object.Destroy(m);
            if(guideway)Object.Destroy(guideway);
        }
    }
}
