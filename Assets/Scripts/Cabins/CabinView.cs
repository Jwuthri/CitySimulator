using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace Haven
{
    public sealed partial class Mayor
    {
        CabinView cabin;
        Ticket? parisCoach;
        bool ViewParisCoach(int line,Vector3 point){
            var ride=new Ticket{network=Passengers.M+line,seat=56};
            var service=passengers.lines[ride.network];
            if(service==null||service.fleet==0)return false;
            if(service.seats==54)ride.seat=2;
            float closest=float.MaxValue;
            for(int v=0;v<service.fleet;v++){
                float d=(metro.Seat(line,v,81).center-point).sqrMagnitude;
                if(d<closest){closest=d;ride.vehicle=v;}
            }
            Open(Panel.None);
            parisCoach=ride;
            return true;
        }
        bool UpdateCabin(bool requested,float orbitDelta=0)
        {
            if(parisCoach is Ticket coach&&ParisPlaying&&panel==Panel.None&&!Input.GetKeyDown(KeyCode.Escape)
                &&passengers.lines[coach.network] is { } service&&coach.vehicle<service.fleet){
                cabin??=new CabinView();
                cabin.peopleLibrary=view.streetLibrary;
                cabin.Show(cam,sim,passengers,coach,default,localTime*60,(cabinActive?0:-23)+orbitDelta,quick);
                return true;
            }
            parisCoach=null;
            if(!requested||panel!=Panel.Street||!subjectVisible||subject.Id<=0||
               !sim.TravelerAt(subject.Home,subject.Slot,out var person)||person.Id!=subject.Id||!LiveRide(person,out var ride)||
               ride.seat<0||ride.Phase(localTime*60)!=RidePhase.Riding){
                cabin?.Hide();
                return false;
            }
            cabin??=new CabinView();
            cabin.peopleLibrary=view.streetLibrary;
            cabin.Show(cam,sim,passengers,ride,person,localTime*60,orbitDelta,quick);
            return true;
        }
        void DrawCabin(){if(Event.current.type==EventType.Repaint)cabin?.Draw();}
        void DisposeCabin(){parisCoach=null;cabin?.Dispose();cabin=null;}
    }

    // Dedicated coach layer. Surface services look through the windows onto
    // the actual streets at the live seat pose. Underground stock has a
    // moving tunnel, driven by metres travelled rather than wall-clock time.
    internal sealed partial class CabinView
    {
        const int StudioLayer=29;
        readonly GameObject root;
        readonly Camera lens;
        readonly Material finish;
        readonly Geo g=new Geo();
        readonly Mesh shell=new Mesh{name="Passenger saloon"},tunnel=new Mesh{name="Tunnel lining"};
        readonly MeshRenderer lining;
        readonly List<Ticket> manifest=new List<Ticket>(256);
        readonly List<int> entrySeats=new List<int>(162);
        readonly SeatActor[] actors=new SeatActor[61];
        readonly SeatActor[] aisle=new SeatActor[Passengers.Aisle];
        static float AisleZ(int k)=>(Passengers.Aisle-1-2*k)*.35f;
        static int AisleFace(int k)=>(k&2)==0?1:-1;
        void Stand(Passengers trips,Ticket ride){
            var t=(uint)ride.network<trips.lines.Length?trips.lines[ride.network]:null;
            int count=t?.standing==null?0:t.standing[ride.vehicle],cars=Max(1,(t?.seats??0)/54);
            for(int n=0;n<aisle.Length;n++){
                var a=aisle[n];
                // Alternate cars first, then fill gaps along the aisle.
                int k=(n*7+ride.vehicle)%Passengers.Aisle;
                float z=AisleZ(k);
                if(n*cars+car>=count||Abs(z-places[ride.seat%perCar].z)<1.25f){
                    if(a!=null)a.body.enabled=false;
                    continue;
                }
                if(a==null){
                    a=aisle[n]=new SeatActor{body=Part("Standing passenger",null)};
                    a.filter=a.body.GetComponent<MeshFilter>();
                }
                int id=Passengers.EntryLook(network,ride.vehicle,162+n*cars+car);
                int face=AisleFace(k),hand=face*((k&1)==0?1:-1);
                a.body.enabled=true;
                a.body.transform.localPosition=new Vector3(0,0,z);
                a.body.transform.localRotation=Quaternion.Euler(0,90*face,0);
                ResidentModel(a.body,a.filter,id%8,id,new Vector4(.046f*Sin(clock*1.6f+id%31),hand,
                    (k&1)==0?1.28f:1.45f,-12),Abs(z-places[ride.seat%perCar].z)<3);
            }
        }
        readonly int[] ids=new int[61];
        readonly int[] styles=new int[61];
        readonly Vector3[] places=new Vector3[61];
        readonly Mesh[] heads=new Mesh[8],bodies=new Mesh[8];
        RenderTexture film;
        bool visible,underground,bus,regional;
        int network=-1,car,perCar,world=-1,rows,selectedId,nearRow=-1;
        float turn,travel,lastMinute=-1,roll,clock;
        Vector3 lastPoint,heading;
        Color32 livery;

        internal StreetModels peopleLibrary;
        readonly MaterialPropertyBlock indoorPose=new();
        // Borrow the same two LODs and joint palette as street rendering.
        // The property block belongs to this studio, never to the shared material.
        void ResidentModel(MeshRenderer render,MeshFilter filter,int style,int id,Vector4 motion,bool near){
            var model=peopleLibrary.Citizen(style,id);
            var mesh=near?model.near:model.far;
            if(filter.sharedMesh!=mesh)filter.sharedMesh=mesh;
            var skin=model.ForDetail(near);
            if(render.sharedMaterial!=skin)render.sharedMaterial=skin;
            indoorPose.SetFloat("_Studio",1);
            indoorPose.SetVector("_Stride",StreetModels.Dress(motion,id));
            render.SetPropertyBlock(indoorPose);
        }
        sealed class SeatActor
        {
            public MeshRenderer body,head;
            public MeshFilter filter;
        }
        public CabinView()
        {
            root=new GameObject("Live cabin"){hideFlags=HideFlags.HideAndDontSave,layer=StudioLayer};
            root.transform.position=new Vector3(-80,-30,-80);
            finish=new Material(Resources.Load<Shader>("ModelCard"));
            var camera=new GameObject("Interior lens"){hideFlags=HideFlags.HideAndDontSave,layer=StudioLayer};
            camera.transform.SetParent(root.transform,false);
            lens=camera.AddComponent<Camera>();
            lens.enabled=false;lens.useOcclusionCulling=false;lens.allowHDR=false;
            Part("Saloon",shell);
            lining=Part("Trackside",tunnel);
            root.SetActive(false);
        }

        MeshRenderer Part(string name,Mesh mesh)
        {
            var go=new GameObject(name){layer=StudioLayer,hideFlags=HideFlags.HideAndDontSave};
            go.transform.SetParent(root.transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var model=go.AddComponent<MeshRenderer>();
            model.sharedMaterial=finish;
            model.shadowCastingMode=ShadowCastingMode.Off;
            model.receiveShadows=false;
            model.lightProbeUsage=LightProbeUsage.Off;
            model.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return model;
        }

        void Layout(int line,int seat)
        {
            network=line;world=Bay.World;
            bus=line<Passengers.M;
            regional=line>=Passengers.R;
            perCar=bus?(world==4||world==8?26:52):regional?61:54;
            rows=(perCar+3)/4;
            livery=bus?BusNetwork.Color(line):line<Passengers.S?MetroNetwork.Color(line-Passengers.M):RailNetwork.Color(line-Passengers.S);
            livery.a=0;
            for(int n=0;n<perCar;n++){
                int col=n%4;
                float x=(col<2?-1:1)*((col==0||col==3?1.077f:.50f)+(regional?.07f:0));
                float z=((rows-1)*.5f-n/4)*Pitch;
                places[n]=new Vector3(x,0,z);
            }
            nearRow=(seat%perCar)/4-1;
            BuildCabin();
            if(!bus&&!regional)BuildTunnel();
        }

        void Riders(CitySim sim,Passengers trips,Ticket ride,Citizen hero)
        {
            // A train has several cars. Never duplicate people from a
            // different coach or the other deck into this one.
            manifest.Clear();
            trips.VisitOnboard(network,ride.vehicle,manifest);
            System.Array.Clear(ids,0,ids.Length);
            for(int i=0;i<manifest.Count;i++){
                var t=manifest[i];
                if(t.seat>=0&&t.seat/perCar==car&&sim.TravelerAt(t.home,t.member,out var rider)&&rider.Id==t.id){
                    ids[t.seat%perCar]=t.id;
                    styles[t.seat%perCar]=StreetActor.Look(rider);
                }
            }
            int selected=ride.seat%perCar;
            trips.EntrySeats(network,ride.vehicle,manifest,entrySeats);
            foreach(int seat in entrySeats)if(seat/perCar==car){
                int id=Passengers.EntryLook(network,ride.vehicle,seat);
                ids[seat%perCar]=id;styles[seat%perCar]=id%8;
            }
            if(hero.Id>0){ids[selected]=hero.Id;styles[selected]=StreetActor.Look(hero);}
            for(int n=0;n<actors.Length;n++){
                int id=ids[n];
                var a=actors[n];
                if(id<=0||n/4==nearRow){
                    if(a!=null)a.body.enabled=false;
                    continue;
                }
                int style=styles[n];
                if(a==null){
                    a=actors[n]=new SeatActor{body=Part("Seated passenger",null)};
                    a.filter=a.body.GetComponent<MeshFilter>();
                }
                a.body.enabled=true;
                Vector3 seat=places[n];
                float phase=clock+(id%277)*.521f;
                float breath=.003f*Sin(phase*1.7f);
                a.body.transform.localPosition=seat;
                a.body.transform.localScale=new Vector3(1,1+breath,1);
                float glance=Sin(phase*.63f)*5+Sin(phase*.27f)*11;
                float yaw=n==selected?-Sign(seat.x)*(turn*.42f+5)+glance*.48f:glance;
                ResidentModel(a.body,a.filter,style,id,new Vector4(yaw*Deg2Rad,.04f+breath,.39f,-2),
                    Abs(n/4-selected/4)<=1);
            }
        }

        public void Show(Camera main,CitySim sim,Passengers trips,Ticket ride,Citizen hero,float minute,float delta,bool quick)
        {
            bool reset=!visible||network!=ride.network||world!=Bay.World||hero.Id!=selectedId||minute<lastMinute;
            // Use a camera cutaway for the bench immediately behind the
            // lens. Keep the reservation and all other occupants intact.
            if(network!=ride.network||world!=Bay.World||nearRow!=(ride.seat%perCar)/4-1){
                Layout(ride.network,ride.seat);reset=true;
            }
            float scale=Min(1,(quick?1080f:1680f)/Max(1,Screen.width));
            int w=Max(8,RoundToInt(Screen.width*scale)),h=Max(8,RoundToInt(Screen.height*scale));
            if(!reset&&minute==lastMinute&&delta==0&&film!=null&&film.width==w&&film.height==h&&film.IsCreated())return;
            car=ride.seat/perCar;
            int n=ride.seat%perCar;
            var pose=trips.Pose(ride,minute);
            underground=MetroProfile.Underground(ride.network,pose.center.y);
            lining.enabled=underground;
            Vector3 forward=pose.forward;forward.y=0;
            if(forward.sqrMagnitude<.001f)forward=Vector3.forward;
            forward.Normalize();
            if(reset){
                selectedId=hero.Id;lastPoint=pose.center;heading=forward;turn=34;roll=travel=0;lastMinute=minute;
            }
            float dt=Min(.075f,Time.unscaledDeltaTime);
            if(minute!=lastMinute){
                float moved=Vector3.Distance(lastPoint,pose.center);
                travel=Repeat(travel+moved,12);
                clock+=dt;
                roll=Lerp(roll,Clamp(Vector3.SignedAngle(heading,forward,Vector3.up)*.31f,-2,2),dt*7);
                heading=Vector3.Slerp(heading,forward,Clamp01(dt*14)).normalized;
                lastPoint=pose.center;lastMinute=minute;
            }
            turn=Clamp(turn+delta,7,56);
            lining.transform.localPosition=Vector3.back*travel;
            Riders(sim,trips,ride,hero);
            Stand(trips,ride);
            float sway=.008f*Sin(travel*PI/3);
            const float radius=1.15f;
            var at=places[n]+Vector3.up*(Throat(StreetActor.Look(hero))-.066f+sway);
            var eye=at+new Vector3(-Sign(at.x)*Sin(turn*Deg2Rad)*radius,.44f,Cos(turn*Deg2Rad)*radius);
            if(film==null||film.width!=w||film.height!=h){
                ReleaseFilm();
                film=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32){name="Passenger view",filterMode=FilterMode.Bilinear,
                    antiAliasing=quick?1:2,wrapMode=TextureWrapMode.Clamp};
            }
            if(!film.IsCreated())film.Create();
            // The line viewer surveys the whole aisle. Keep the resident
            // camera trained on the selected rider when following a trip.
            bool survey=hero.Id==0&&network>=Passengers.M+MetroNetwork.Editable&&network<Passengers.S;
            if(survey)at.y+=.23f;
            lens.aspect=(float)w/h;lens.fieldOfView=survey?63:57;
            float pan=Atan(.16f*lens.aspect*Tan(lens.fieldOfView*.5f*Deg2Rad))*Rad2Deg;
            Quaternion rotation=Quaternion.LookRotation(at-eye)*Quaternion.Euler(0,pan,roll+sway*48);
            var prior=RenderTexture.active;
            try{
                root.SetActive(true);
                lens.targetTexture=film;
                lens.clearFlags=CameraClearFlags.SolidColor;
                lens.backgroundColor=main.backgroundColor;
                if(!underground){
                    var axis=Quaternion.LookRotation(heading);
                    lens.transform.SetPositionAndRotation(pose.center+axis*(eye-places[n]),axis*rotation);
                    lens.nearClipPlane=.46f;lens.farClipPlane=quick?160:320;
                    lens.cullingMask=main.cullingMask&~(1<<StudioLayer);
                    lens.Render();
                    lens.clearFlags=CameraClearFlags.Depth;
                }
                lens.transform.localPosition=eye;
                lens.transform.localRotation=rotation;
                lens.nearClipPlane=.47f;lens.farClipPlane=44;
                lens.cullingMask=1<<StudioLayer;
                lens.Render();
                visible=true;
            }finally{
                root.SetActive(false);
                lens.targetTexture=null;
                RenderTexture.active=prior;
            }
        }

        public void Draw(){
            if(!visible||film==null)return;
            var prior=GUI.color;GUI.color=Color.white;
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),film,ScaleMode.StretchToFill,false);
            GUI.color=prior;
        }
        public void Hide()
        {
            if(!visible)return;
            visible=false;
            if(film!=null)film.Release();
        }
        void ReleaseFilm(){if(film!=null){film.Release();Object.Destroy(film);film=null;}}
        public void Dispose()
        {
            ReleaseFilm();
            foreach(var mesh in bets)if(mesh!=null)Object.Destroy(mesh);
            DisposeFurniture();
            DisposeStorey();
            foreach(var mesh in adjacent)if(mesh)Object.Destroy(mesh);
            Object.Destroy(root);Object.Destroy(finish);
            Object.Destroy(shell);Object.Destroy(tunnel);
            foreach(var mesh in heads)if(mesh!=null)Object.Destroy(mesh);
            foreach(var mesh in bodies)if(mesh!=null)Object.Destroy(mesh);
        }
    }
}
