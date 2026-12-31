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
                RefreshNeighbors(-1);
                floorStudio?.ClearNeighbors();
                floorStudio?.Hide();
                return false;
            }
            Citizen c=default;
            bool occupied=ParisIndoor||tourHasPerson&&sim.TryCitizen(personId,out c);
            if(ParisIndoor)c=sim.Region.Occupant(followPerson);
            floorStudio??=new CabinView();
            bool linked=wingJourney!=null&&wingJourney.Passage!=null&&wingJourney.Passage.Length>=2;
            bool crossing=linked&&wingPose.Concourse;
            RefreshNeighbors(crossing?-1:CabinView.ShownLevel(tourPlan,tourPose));
            floorStudio.peopleLibrary=view.streetLibrary;
            floorStudio.eyeLevel=eyeTour&&!occupied&&!crossing;
            floorStudio.SetNeighbors(traffic.IndoorModels,neighbors,crossing?0:neighborCount,
                neighborHighlight,neighborRevision,!crossing&&neighborMotion);
            if(crossing)
                floorStudio.ShowPassage(wingJourney,wingPose,c,occupied,localTime,orbitDelta,zoomDelta,quick);
            else
                floorStudio.ShowFloor(tourPlan,tourPose,tourFloor,tourRoom,tourLift,c,occupied,localTime,orbitDelta,zoomDelta,quick,linked,NeighborIndex(neighborPick));
            return true;
        }
        void DrawFloor(){if(Event.current.type==EventType.Repaint)floorStudio?.Draw();}
        void DisposeFloor(){ClearStreetRoom();floorStudio?.Dispose();floorStudio=null;}
    }

    internal sealed partial class CabinView
    {
        FloorPlan plan;
        int level,chosenRoom;
        bool usingLift,hasWalker,platform;
        float magnification=1,gait,displayFloor;
        Vector3 previousFeet;
        MeshFilter walker;
        MeshRenderer walkerSkin;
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
            walkerSkin=Part("Walking resident",null);
            walker=walkerSkin.GetComponent<MeshFilter>();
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
            bool walking=pose.Moving&&pose.Phase!=IndoorPhase.LiftRide;
            float distance=reset?0:Vector3.Distance(pose.Position,previousFeet);
            if(walking)gait=Repeat(gait+distance/(StreetPeople.StrideScale(style)*1.29f),1);
            ResidentModel(walkerSkin,walker,style,c.Id,StreetModels.Stride(walking?(int)(gait*48)%48:-1),true);
            var dir=pose.Forward;
            dir.y=0;
            if(dir.sqrMagnitude<.001f)dir=Vector3.back;
            walker.transform.SetLocalPositionAndRotation(feet,Quaternion.LookRotation(dir));
            indicator.localPosition=feet+Vector3.up*.017f;
        }

        internal bool eyeLevel;
        bool lastEye;
        float visitBlend,visitZoom,lookAround;
        Quaternion eyeRotation;
        Vector3 visitAnchor;

        internal void ShowFloor(FloorPlan model,IndoorPose pose,int destination,int room,bool lift,Citizen c,
            bool occupied,float hour,float orbit,float zoom,bool quick,bool linked=false,int visitor=-1)
        {
            if(doorLeaves==null)NewFloorStudio();
            if(passage!=null)LeavePassage();
            int floor=ShownLevel(model,pose);
            // Only the entrance and roof have distinct cores. Passing
            // intermediate floors in a lift must not rebuild identical slabs.
            bool reset=!visible||plan!=model||selectedId!=c.Id;
            int selected=occupied&&pose.Floor==floor&&pose.ActiveRoom>=0?pose.ActiveRoom:destination==floor?room:-1;
            bool nextLevel=floor!=level;
            bool sameLayout=nextLevel&&floor>0&&level>0&&level<model.Floors-1&&floor<model.Floors-1;
            bool changing=eyeLevel!=lastEye||plan!=model||chosenRoom!=selected||(nextLevel&&!sameLayout)||usingLift!=lift||platform!=linked;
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
            // Temporarily frame the selected guest. Hover never moves the
            // camera. Closing the card restores the previous view and zoom.
            if(reset||nextLevel)visitBlend=0;
            bool inspect=visitor>=0&&visitor<rosterSize;
            float before=visitBlend;
            if(inspect){
                if(before==0)visitZoom=1;
                visitZoom=Clamp(visitZoom*Exp(zoom*.145f),.09f,1.55f);
            }else magnification=Clamp(magnification*Exp(zoom*.145f),.8f,Max(3.25f,Min(9,model.Width*.36f)));
            visitBlend=MoveTowards(before,inspect?1:0,Min(.06f,Time.unscaledDeltaTime)*4.6f);
            bool tracking=false;
            if(inspect){
                ref var guest=ref roster[visitor];
                var anchor=guest.Position+Vector3.up*.95f;
                if(guest.Partner>0)for(int i=0;i<rosterSize;i++){
                    if(roster[i].Person.Id!=guest.Partner)continue;
                    anchor+=(roster[i].Position-guest.Position)*.5f;
                    break;
                }
                if(before==0||(visitAnchor-anchor).sqrMagnitude<.00001f)visitAnchor=anchor;
                else visitAnchor=Vector3.Lerp(visitAnchor,anchor,1-Exp(-Time.unscaledDeltaTime*13));
                tracking=visitAnchor!=anchor;
            }
            bool resize=FloorSize(quick,out int w,out int h);
            float rideHeight=pose.LiftY-level*plan.Pitch;
            bool animate=tracking||before!=visitBlend||neighborsChanged||changing||reset||nextLevel||walkingLast!=pose.Moving||occupied!=hasWalker||previousFeet!=pose.Position||
                pose.Forward!=lastHeading||Abs(entry-pose.EntryOpen)>.001f||Abs(open-pose.RoomOpen)>.001f||
                Abs(liftOpen-pose.DoorOpen)>.001f||Abs(displayFloor-rideHeight)>.002f;
            if(!eyeLevel&&!lastEye&&!animate&&orbit==0&&zoom==0&&!resize&&Abs(hour-lastHour)<.045f&&film.IsCreated())return;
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
            if(eyeLevel){
                var dir=Vector3.ProjectOnPlane(pose.Forward,Vector3.up);
                if(dir.sqrMagnitude<.001f)dir=Vector3.forward;
                if(!lastEye)lookAround=0;
                lookAround+=orbit;
                var desired=Quaternion.Euler(pose.Phase==IndoorPhase.Stairs?13:6,lookAround+Atan2(dir.x,dir.z)*Rad2Deg,0);
                eyeRotation=lastEye?Quaternion.Slerp(eyeRotation,desired,1-Exp(-Time.unscaledDeltaTime*8)):desired;
                lens.orthographic=false;lens.fieldOfView=72;
                lastEye=true;
                RenderSection(feet+Vector3.up*Min(plan.Pitch-.3f,1.56f),eyeRotation,4);
                return;
            }
            lastEye=false;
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
            var center=new Vector3(plan.Bounds.center.x,.91f,plan.Bounds.center.y);
            Vector3 target=Vector3.Lerp(center,point+Vector3.up*.74f,track);
            if(visitBlend>0){
                float mix=SmoothStep(0,1,visitBlend);
                float close=Min(full,2.94f/visitZoom);
                float focus=Clamp01((full-close)/Max(1,full*.25f));
                target=Vector3.Lerp(target,Vector3.Lerp(center,visitAnchor,focus),mix);
                half=Lerp(half,close,mix);
            }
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
            Vector3 eye=eyeLevel?target:target+rotation*new Vector3(.222f*half*lens.aspect,.021f*half,-150);
            lens.transform.SetLocalPositionAndRotation(eye,rotation);
            DrawNeighbors(eye,rotation,half);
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
            DisposeNeighbors();
        }
    }
}
