using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.MappedStreets;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class Transit
    {
        float originalRain;
        bool originalLamps;
        internal void BeginLiveLights(float exposure){
            originalLamps=lampsOn;originalRain=Rain;Rain=exposure;
            poolCount=contactCount=sprayCount=0;
            lampsOn=Rain>.35f||Shader.GetGlobalFloat("_Night")>.01f||Shader.GetGlobalFloat("_Dusk")>.01f;
        }
        internal void LiveLights(in StreetActor a,Matrix4x4 m,float sq){
            if(lampsOn&&sq<145*145)CollectBeam(m,a.Model);
            Contact(a,m,sq);
        }
        internal void EndLiveLights(Camera cam){
            DrawBeams(cam);DrawContacts(cam);Rain=originalRain;lampsOn=originalLamps;
        }
    }

    internal sealed partial class ParisFlow
    {
        internal Transit optics;
        internal ParisWalks walkers;
        readonly Geo detail=new();
        Mesh equipment;
        readonly HashSet<int> obstructed=new();
        readonly List<(StreetActor car,int role)> service=new();
        long period=-1;
        Vector3 surveyCenter;
        internal int passes,staged;
        internal int SceneCount=>obstructed.Count;
        internal JunctionNetwork Lights=>signals;
        internal bool Gap(Vector3 center,Vector3 along,float half){
            foreach(var c in cars){
                var a=c.motor.pose;
                var d=center-a.Position;
                if(Abs(d.y)>1.25f||Abs(Vector3.Dot(d,Right(along)))>half+1)continue;
                if(Abs(Vector3.Dot(d,along))<4.6f+Max(0,Vector3.Dot(d.normalized,a.Forward))*a.Speed*2.8f)return false;
            }
            return true;
        }

        // Move the future samples only, leaving the longitudinal stationing
        // shared by stop bars, flood checks, steering and collision queries.
        void Drive(Car c,ref float speed,float goal){
            var m=c.motor;var a=m.pose;
            float at=m.progress;
            int k=c.edges[c.point]>>1;
            if(map.spans[k].underpass)return;
            RoadMotion.Sample(c.path,c.meters,Min(at+10,goal),out _,out var f);
            float turn=Vector3.Dot(a.Forward,f);
            if(turn<.92f)speed=Min(speed,Lerp(2.9f,8,InverseLerp(.05f,.92f,turn)));
            if(life==null||a.Model>=6||c.scooter||c.passAt+62>at||goal-at<60||
               m.next<m.stops.Count&&m.stops[m.next].distance-at<60||!life.PassingLane(k))return;
            var front=nearby.Ahead(a,m.speed,c.path,c.meters,at,28);
            if(front.pedestrian||front.gap<9||front.gap>23||front.speed>Min(speed-2,3.5f))return;
            // A stationary passenger car can be the tail of a red-light queue.
            if(front.speed<.3f&&front.id> -10000000)return;
            int siteIndex=-10000000-front.id;
            if((uint)siteIndex<service.Count&&service[siteIndex].role is 2 or 4 or 5)return;
            float shift=-2*map.Offset(c.edges[c.point],false,0);
            if(nearby.MergeBusy(a,a.Forward,shift))return;
            var other=a;other.Position+=Right(a.Forward)*shift;
            if(nearby.Ahead(other,m.speed,null,null,0,52).gap<50)return;
            for(int i=c.point;i<c.path.Count&&c.meters[i]<at+58;i++){
                int e=c.edges[i];
                if(!life.PassingLane(e>>1)||life.Obstacle(e)||Vector3.Dot(map.Dir(e),a.Forward)<.993f||
                   Abs(map.Offset(e,false,0)+shift*.5f)>.28f)return;
                if(i>0&&e!=c.edges[i-1]&&life.JunctionArms(e,exitArms)>2)return;
            }
            c.passAt=at;passes++;
            for(int i=c.point;i<c.path.Count&&c.meters[i]<at+54;i++){
                float d=c.meters[i]-at;
                float amount=SmoothStep(0,1,(d-2)/12)*SmoothStep(0,1,(54-d)/15);
                c.path[i]+=Right(map.Dir(c.edges[i]))*(shift*amount);
            }
        }
        readonly List<int> exitArms=new();

        readonly Dictionary<int,Matrix4x4> parkingMoves=new();
        // Replayable arrivals. Reserve the swept envelope before a driver
        // starts reversing. Keep the final curb pose in the survey list.
        void Manoeuvres(Vector3 center,float seconds){
            if(life==null)return;
            foreach(int j in life.parallel){
                var home=life.parked[j];Vector3 p=home.GetColumn(3),f=home.GetColumn(2);
                uint key=Hash((uint)(p.x*93+p.z*241));
                float t=Repeat(seconds+key%127,127);
                if(t>=15||(p-center).sqrMagnitude>140*140){parkingMoves.Remove(j);continue;}
                var away=-Right(f)*map.side;
                if(!parkingMoves.ContainsKey(j)){
                    if(t>.7f||!Gap(p+f*3,f,4))continue;
                    bool clear=true;
                    for(int i=0;i<life.parked.Count;i++){
                        if(i==j)continue;
                        Vector3 d=(Vector3)life.parked[i].GetColumn(3)-p;
                        if(Abs(Vector3.Dot(d,away))<2.1f&&Abs(Vector3.Dot(d,f)-2.2f)<6.75f){clear=false;break;}
                    }
                    if(!clear)continue;
                }
                float u=t<6?SmoothStep(0,1,t/6):SmoothStep(1,0,(t-7)/7);
                var position=p+f*(5.6f*u)+away*(2.24f*SmoothStep(0,1,u));
                var dir=(f+away*(2.4f*u*(1-u))).normalized;
                parkingMoves[j]=Matrix4x4.TRS(position,Quaternion.LookRotation(dir),Vector3.one);
                var a=new StreetActor{Kind=StreetKind.Driver,Position=position,Forward=dir,
                    Id=-8000000-j,Model=j%4,Braking=true};
                nearby.Add(a,0,Max(0,2.2f*u));Lamps(a,t<6?-map.side:map.side,seconds);
            }
        }

        void PrepareStreet(Vector3 center,float seconds,bool reset){
            detail.Clear();
            Manoeuvres(center,seconds);
            if(walkers!=null)foreach(var a in walkers.crossingPeople)nearby.Add(a,a.Speed);
            long tick=(long)feeds.ViewNow/300;
            if(reset||tick!=period||(center-surveyCenter).sqrMagnitude>45*45){
                period=tick;surveyCenter=center;
                service.Clear();obstructed.Clear();staged=0;
                if(life!=null){
                    foreach(var r in feeds.reports){
                        if(r.kind is not ("Crash" or "Hazard" or "Closure" or "Roadworks")||
                           !r.Active(feeds.ViewUtc)||(r.position-center).sqrMagnitude>245*245)continue;
                        int k=life.Near(r.position,11,out var p);
                        if(k<0)continue;
                        int e=2*k+(map.spans[k].oneWay<0?1:0);
                        if(r.points?.Length>1&&map.spans[k].oneWay==0&&
                            Vector3.Dot(r.points[^1]-r.points[0],map.Dir(e))<0)e^=1;
                        if(Stage(e,p,r.kind=="Crash"?2:r.kind=="Hazard"?3:4)){
                            if(r.both&&map.CanDrive(e^1))obstructed.Add(e^1);
                            staged++;
                        }
                        if(staged>=8)break;
                    }
                    int deliveries=0,disabled=0;
                    foreach(var src in sources){
                        int e=src.edge;ref var s=ref map.spans[e>>1];
                        if(s.length<12||s.half<3.35f||s.y>=.14f)continue;
                        var p=map.Origin(e)+map.Dir(e)*(s.length*.55f);
                        if((p-center).sqrMagnitude>165*165)continue;
                        uint h=Hash((uint)(e+tick*173));
                        if(disabled==0&&h%149==0&&Stage(e,p,h%7==0?2:3))disabled++;
                        else if(deliveries<3&&feeds.local.Hour is >=7 and <=19&&life.Orders(p)&&
                            life.PassingLane(e>>1)&&h%5==0&&Stage(e,p,1))deliveries++;
                    }
                }
            }
            foreach(var site in service)nearby.Add(site.car,0);
        }

        // Imported ways are split every 20 metres, including on straight
        // avenues. Count free length across seams, stopping at a real turn.
        float Runout(int e){
            float room=0;
            var axis=map.Dir(e);
            for(int n=0;n<5&&room<22;n++){
                int next=-1;
                for(int j=map.first[e];j>=0;j=map.next[j]){
                    if((j>>1)==(e>>1)||map.spans[j>>1].path)continue;
                    if(next>=0||map.spans[j>>1].underpass||map.spans[j>>1].y>=.14f||
                        Vector3.Dot(map.Dir(j),axis)<.993f||Abs(map.spans[j>>1].half-map.spans[e>>1].half)>.38f)return room;
                    next=j;
                }
                if(next<0)break;
                room+=map.spans[next>>1].length;e=next;
            }
            return room;
        }

        // 1 loading van, 2 crash, 3 disabled car, 4 roadworks, 5 response.
        bool Stage(int e,Vector3 p,int role){
            int k=e>>1;ref var s=ref map.spans[k];
            if(life.Obstacle(e)||!map.CanDrive(e)||s.underpass||s.y>=.14f||s.length<5||s.half<2.65f||
               obstructed.Contains(e)||map.PortalClearance(p))return false;
            var dir=map.Dir(e);
            float along=Vector3.Dot(p-map.Origin(e),dir);
            float back=Runout(e^1),front=Runout(e);
            float first=Max(1,(role==2?14:role==1?4:7)-back),last=Min(s.length-1,s.length+front-4);
            if(last<first)return false;
            along=Clamp(along,first,last);
            p=map.Origin(e)+dir*along+Right(dir)*map.Offset(e,false,0);
            p.y=s.y+.01f;
            if(life.InBuilding(p)||life.Crossing(p)||role==2&&life.InBuilding(p-dir*7))return false;
            if(role is 1 or 4&&!life.heavy.FitsTruck(p,dir))return false;
            if(role==2&&!life.heavy.FitsTruck(p-dir*7,dir))return false;
            foreach(var old in service)if((old.car.Position-p).sqrMagnitude<18*18)return false;
            foreach(var c in cars)if((c.motor.pose.Position-p).sqrMagnitude<10*10)return false;
            void Add(Vector3 at,int model,int type){
                service.Add((new StreetActor{Kind=StreetKind.Driver,Id=-10000000-service.Count,
                    Position=at,Forward=dir,Model=model,Braking=true},type));
            }
            Add(p,role is 1 or 4?6:1,role);
            if(role==2){
                // Queue behind the incident, never steer a moving car into
                // another vehicle to create a crash.
                if(along+8<s.length+front&&s.half>=3.45f&&!MappedArt.InsideBuilding(p+dir*4.58f)){
                    var other=p+dir*4.58f;
                    Add(other,0,2);
                    var vehicle=service[^1].car;
                    vehicle.Forward=dir*Cos(13*Deg2Rad)+Right(dir)*(map.side*Sin(13*Deg2Rad));
                    service[^1]=(vehicle,2);
                }
                Add(p-dir*7,7,5);
            }
            obstructed.Add(e);
            return true;
        }

        void Lamps(in StreetActor a,int signal,float seconds,bool warning=false){
            var right=Right(a.Forward);float length=a.Model>=6?2.68f:a.Model==0?1.95f:2.21f;
            float yaw=Atan2(a.Forward.x,a.Forward.z)*Rad2Deg;
            bool blink=Repeat(seconds+a.Id%5*.1f,.81f)<.39f;
            for(int side=-1;side<=1;side+=2){
                var p=a.Position+right*(side*.73f)+Vector3.up*.69f;
                if(a.Braking)detail.Box(p-a.Forward*length,new Vector3(.24f,.096f,.04f),C(0xff1f0b,238),yaw);
                if(blink&&(warning||signal==side))for(int end=-1;end<=1;end+=2)
                    detail.Box(p+a.Forward*(length*end)+right*(side*.096f),new Vector3(.124f,.118f,.068f),C(0xffad15,238),yaw);
            }
            if(a.Model==4){
                int trim=feeds.place.id switch{7=>0xffbc1b,8=>0x1d2127,9=>0x4cbe82,10=>0xffc823,11=>0xcd3531,_=>0xf4ede3};
                detail.Box(a.Position+Vector3.up*1.55f,new Vector3(.49f,.17f,.24f),C(trim,164),yaw);
            }
        }
        void VehicleDetail(Car c,in StreetActor a,Camera cam,float seconds){
            float sq=(a.Position-cam.transform.position).sqrMagnitude;
            if(sq>155*155)return;
            var basis=Matrix4x4.TRS(a.Position,Quaternion.LookRotation(a.Forward+Vector3.up*a.Grade),Vector3.one);
            optics?.LiveLights(a,basis,sq);
            float d=c.motor.progress-c.passAt;
            int indicator=d<14?-map.side:d>35&&d<54?map.side:a.Indicator;
            if(sq<95*95)Lamps(a,indicator,seconds);
        }
        void DrawService(int slot,ref int count,float seconds){
            foreach(var site in service){
                var a=site.car;if(a.Model!=slot||count>=batch.Length)continue;
                batch[count]=Matrix4x4.TRS(a.Position,Quaternion.LookRotation(a.Forward),Vector3.one);
                state[count++]=CarMotion.State(slot,0,true);
                Lamps(a,0,seconds,true);
                var right=Right(a.Forward);
                if(site.role==5){
                    for(int i=-1;i<=1;i+=2){
                        bool flash=Repeat(seconds*3,1)>.5f==i>0;
                        int color=i<0&&feeds.place.id is 6 or 7 or 9?0xfc1b0c:0x2682ff;
                        detail.Box(a.Position+Vector3.up*2.26f+right*(.34f*i),new Vector3(.48f,.19f,.27f),
                            C(flash?color:0x253446,flash?(byte)233:(byte)0),Atan2(a.Forward.x,a.Forward.z)*Rad2Deg);
                    }
                }
                if(site.role is 1 or 2)continue;
                for(int j=0;j<3;j++){
                    var p=a.Position-a.Forward*(3.3f+j*1.22f)+right*((j-1)*.68f);
                    detail.Box(p+Vector3.up*.036f,new Vector3(.36f,.072f,.36f),C(0x363638));
                    detail.Cylinder(p,.133f,.25f,C(0xe96a21),7);
                    detail.Cylinder(p+Vector3.up*.25f,.105f,.1f,C(0xfff2da),7);
                    detail.Cylinder(p+Vector3.up*.35f,.073f,.16f,C(0xdd5824),7);
                }
            }
        }
        void FinishStreet(Camera cam,Material material){
            if(detail.Count==0)return;
            if(!equipment){equipment=new Mesh{name="Street equipment"};equipment.MarkDynamic();}
            detail.Write(equipment);Graphics.DrawMesh(equipment,Matrix4x4.identity,material,0,cam);
        }
    }
}
