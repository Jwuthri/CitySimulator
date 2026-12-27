using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;
using Object=UnityEngine.Object;

namespace Haven
{
    public sealed partial class Mayor
    {
        CabinView floorStudio;
        bool UpdateFloor(bool requested,float orbitDelta=0,float zoomDelta=0)
        {
            if(!requested||tourPlan==null){
                floorStudio?.Hide();
                return false;
            }
            Citizen c=default;
            bool occupied=tourHasPerson&&sim.TryCitizen(personId,out c);
            floorStudio??=new CabinView();
            bool linked=wingJourney!=null&&wingJourney.Passage!=null&&wingJourney.Passage.Length>=2;
            if(linked&&wingPose.Concourse)
                floorStudio.ShowPassage(wingJourney,wingPose,c,occupied,localTime,orbitDelta,zoomDelta,quick);
            else
                floorStudio.ShowFloor(tourPlan,tourPose,tourFloor,tourRoom,tourLift,c,occupied,localTime,orbitDelta,zoomDelta,quick,linked);
            return true;
        }
        void DrawFloor(){if(Event.current.type==EventType.Repaint)floorStudio?.Draw();}
        void DisposeFloor(){floorStudio?.Dispose();floorStudio=null;}
    }

    internal sealed partial class CabinView
    {
        FloorPlan plan;
        int level,chosenRoom,walkLook=-1;
        bool usingLift,hasWalker,platform;
        float magnification=1,gait,displayFloor;
        Vector3 previousFeet;
        MeshFilter walker;
        Mesh[] strides;
        Mesh doorLeaves,beacon;
        Transform indicator;
        float entry=-1,open=-1,liftOpen=-1;
        float lastHour;
        Vector3 lastHeading;
        bool walkingLast;

        void NewFloorStudio()
        {
            doorLeaves=new Mesh{name="Sliding partitions"};doorLeaves.MarkDynamic();
            Part("Doors",doorLeaves);
            strides=new Mesh[StreetPeople.Standing+1];
            walker=Part("Walking resident",null).GetComponent<MeshFilter>();
            g.Clear();
            for(int j=0;j<32;j++){
                float a=j*PI/16,b=(j+1)*PI/16;
                var u=new Vector3(Cos(a),0,Sin(a));var v=new Vector3(Cos(b),0,Sin(b));
                g.Quad(u*.369f,v*.369f,v*.445f,u*.445f,C(0x3dffd0,216));
                g.Quad(u*.446f,v*.446f,v*.48f,u*.48f,C(0x195257));
            }
            beacon=g.Bake();
            indicator=Part("Follow marker",beacon).transform;
            indicator.localScale=Vector3.one;
        }

        void Walker(Citizen c,IndoorPose pose,Vector3 feet,bool show,bool reset)
        {
            walker.gameObject.SetActive(show);
            indicator.gameObject.SetActive(show);
            if(!show)return;
            int style=StreetActor.Look(c);
            if(style!=walkLook){
                walkLook=style;
                for(int i=0;i<strides.Length;i++){
                    if(strides[i]!=null)Object.Destroy(strides[i]);
                    strides[i]=null;
                }
            }
            bool walking=pose.Moving&&pose.Phase!=IndoorPhase.LiftRide;
            float distance=reset?0:Vector3.Distance(pose.Position,previousFeet);
            if(walking)gait=Repeat(gait+distance/(style==6?1.01f:1.29f),1);
            int frame=walking?(int)(gait*StreetPeople.WalkFrames)%StreetPeople.WalkFrames:StreetPeople.Standing;
            if(strides[frame]==null){
                g.Clear();
                StreetPeople.Build(g,style,frame);
                strides[frame]=g.Bake();
                strides[frame].UploadMeshData(true);
            }
            walker.sharedMesh=strides[frame];
            var dir=pose.Forward;
            dir.y=0;
            if(dir.sqrMagnitude<.001f)dir=Vector3.back;
            walker.transform.SetLocalPositionAndRotation(feet,Quaternion.LookRotation(dir));
            indicator.localPosition=feet+Vector3.up*.017f;
        }

        internal void ShowFloor(FloorPlan model,IndoorPose pose,int destination,int room,bool lift,Citizen c,
            bool occupied,float hour,float orbit,float zoom,bool quick,bool linked=false)
        {
            if(doorLeaves==null)NewFloorStudio();
            if(passage!=null)LeavePassage();
            bool stairs=pose.Phase==IndoorPhase.Stairs;
            int floor=Clamp(stairs?pose.BaseFloor:pose.Floor,0,model.Floors-1);
            // Only the entrance and roof have distinct cores. Passing
            // intermediate floors in a lift must not rebuild identical slabs.
            bool reset=!visible||plan!=model||selectedId!=c.Id;
            int selected=occupied&&pose.Floor==floor&&pose.ActiveRoom>=0?pose.ActiveRoom:destination==floor?room:-1;
            bool nextLevel=floor!=level;
            bool sameLayout=nextLevel&&floor>0&&level>0&&level<model.Floors-1&&floor<model.Floors-1;
            bool changing=plan!=model||chosenRoom!=selected||(nextLevel&&!sameLayout)||usingLift!=lift||platform!=linked;
            platform=linked;
            level=floor;
            if(changing){
                plan=model;chosenRoom=selected;usingLift=lift;
                BuildStorey();
                FloorShadows();
                BuildLift();
                open=entry=liftOpen=-1;
            }
            if(reset){turn=-20;magnification=1;gait=0;}
            turn=Repeat(turn+orbit+180,360)-180;
            magnification=Clamp(magnification*Exp(zoom*.145f),.8f,Max(3.25f,Min(9,model.Width*.36f)));
            bool resize=FloorSize(quick,out int w,out int h);
            float rideHeight=pose.LiftY-level*plan.Pitch;
            bool animate=changing||reset||nextLevel||walkingLast!=pose.Moving||occupied!=hasWalker||previousFeet!=pose.Position||
                pose.Forward!=lastHeading||Abs(entry-pose.EntryOpen)>.001f||Abs(open-pose.RoomOpen)>.001f||
                Abs(liftOpen-pose.DoorOpen)>.001f||Abs(displayFloor-rideHeight)>.002f;
            if(!animate&&orbit==0&&zoom==0&&!resize&&Abs(hour-lastHour)<.045f&&film.IsCreated())return;
            selectedId=c.Id;hasWalker=occupied;lastHour=hour;
            Vector3 feet=pose.Position-Vector3.up*(level*plan.Pitch);
            feet.y+=.043f;
            if(platform&&level==0&&Abs(feet.x)<.8f&&Abs(feet.z-plan.Platform.z)<.771f)
                feet.y+=.053f;
            Walker(c,pose,feet,occupied,reset);
            previousFeet=pose.Position;lastHeading=pose.Forward;walkingLast=pose.Moving;
            displayFloor=rideHeight;
            if(plan.Lift){
                lining.enabled=Abs(rideHeight)<plan.Pitch*.91f;
                lining.transform.localPosition=Vector3.up*Clamp(rideHeight,-plan.Pitch,plan.Pitch);
            }
            UpdateDoors(pose);
            Ambient(hour,feet,occupied);
            PrepareFloorLens(resize,w,h,quick);
            float tilt=Lerp(51,39,Clamp01((magnification-1)*.57f));
            // Look into the shaft when the cab passes below the cut plane.
            if(pose.Phase==IndoorPhase.LiftRide)
                tilt=Lerp(tilt,70,SmoothStep(0,1,Clamp01(-rideHeight*.96f)));
            var rotation=Quaternion.Euler(tilt,turn,0);
            float dx=Abs(Sin(turn*Deg2Rad)),dz=Abs(Cos(turn*Deg2Rad));
            float width=(plan.Width+.8f)*dz+(plan.Depth+.8f)*dx;
            float depth=(plan.Depth+.8f)*dz+(plan.Width+.8f)*dx;
            float height=depth*Sin(tilt*Deg2Rad)+3.32f*Cos(tilt*Deg2Rad);
            float full=Max(width/(lens.aspect*1.34f),height/1.48f);
            // A large floor can be 94 m across. Start close enough to see
            // the person, with the entire storey still one scroll away.
            float initial=occupied?Min(9.75f,full):full;
            float half=Max(2.05f,initial/magnification);
            if(occupied&&magnification<1)half=Lerp(initial,full*1.03f,(1-magnification)*5);
            Vector3 point=occupied?feet:room>=0&&room<plan.Rooms.Length?plan.Rooms[room].Target:Vector3.zero;
            float track=SmoothStep(0,1,Clamp01((full-half)/Max(1,full*.255f)));
            Vector3 target=Vector3.Lerp(Vector3.up*.91f,point+Vector3.up*.74f,track);
            RenderSection(target,rotation,half);
        }

        bool FloorSize(bool quick,out int w,out int h)
        {
            w=Max(8,Min(Screen.width,quick?1160:1840));
            h=Max(8,RoundToInt((float)w*Screen.height/Max(1,Screen.width)));
            return film==null||film.width!=w||film.height!=h;
        }
        void PrepareFloorLens(bool resize,int w,int h,bool quick)
        {
            if(resize){
                ReleaseFilm();
                film=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32){
                    name="Building cutaway",antiAliasing=quick?1:2,filterMode=FilterMode.Bilinear};
            }
            if(!film.IsCreated())film.Create();
            lens.aspect=(float)w/h;
            lens.orthographic=true;
        }

        void RenderSection(Vector3 target,Quaternion rotation,float half)
        {
            lens.orthographicSize=half;
            Vector3 eye=target+rotation*new Vector3(.222f*half*lens.aspect,.021f*half,-150);
            lens.transform.SetLocalPositionAndRotation(eye,rotation);
            lens.nearClipPlane=.1f;lens.farClipPlane=368;
            lens.cullingMask=1<<StudioLayer;
            lens.clearFlags=CameraClearFlags.SolidColor;lens.backgroundColor=C(0x132736);
            var prior=RenderTexture.active;
            try{
                root.SetActive(true);lens.targetTexture=film;
                lens.Render();visible=true;
            }finally{
                root.SetActive(false);lens.targetTexture=null;RenderTexture.active=prior;
            }
        }
        void DisposeStorey()
        {
            if(doorLeaves==null)return;
            Object.Destroy(doorLeaves);Object.Destroy(beacon);Object.Destroy(heights);
            foreach(var m in strides)if(m!=null)Object.Destroy(m);
        }
    }
}
