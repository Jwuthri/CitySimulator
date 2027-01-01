using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class Mayor
    {
        // The focus building has priority. Two adjacent addresses reuse
        // smaller films with staggered updates as frame time allows.
        readonly CabinView[] streetViews=new CabinView[3];
        readonly FloorPlan[] streetPlans=new FloorPlan[3];
        readonly int[] addresses={-1,-1,-1},streetRoomCandidates=new int[3];
        readonly float[] streetScores=new float[3];
        CabinView streetRoom=>streetViews[0];
        FloorPlan streetPlan=>streetPlans[0];
        int streetAddress=>addresses[0];
        int streetStamp=-1,streetSearch,streetPinned=-1;
        Vector3 lastWindowEye;
        void ClearStreetRoom(){
            for(int i=0;i<streetViews.Length;i++){
                streetViews[i]?.Dispose();streetViews[i]=null;streetPlans[i]=null;addresses[i]=-1;
            }
            streetStamp=-1;streetSearch=0;CabinView.HideWindows();
        }
        void StreetRooms(bool hidden){
            CabinView.HideWindows();
            var eye=cam.transform.position;
            if(hidden||traffic==null||eye.y>65||InsideView||Editing||distance>89&&!onFoot||cam.cullingMask==0)return;
            bool inspected=panel==Panel.Inspect&&ValidBuilding(selected);
            if(streetSearch--<=0||(eye-lastWindowEye).sqrMagnitude>25||streetPinned!=(inspected?selected:-1)||
               streetStamp!=sim.Revision){
                streetSearch=9;lastWindowEye=eye;streetPinned=inspected?selected:-1;
                for(int j=0;j<3;j++){streetRoomCandidates[j]=-1;streetScores[j]=1e8f;}
                int cx=RoundToInt(eye.x/Size),cz=RoundToInt(eye.z/Size);
                void Try(int id,bool pinned){
                    ref var t=ref tiles[id];
                    if(t.kind<Kind.Homes||t.kind==Kind.Parking||t.kind==Kind.Park||t.lotParent!=0||t.build>0||
                       !ValidBuilding(id))return;
                    Vector3 p=t.parcel.Active?t.parcel.Center:Footprint.At(id,t).Center;
                    p.y=Clamp(eye.y*.6f,1.65f,Max(2,view.heights[id]-.55f));
                    float d=(p-eye).sqrMagnitude;
                    if(d>58*58||d<2)return;
                    var uv=cam.WorldToViewportPoint(p);
                    if(uv.z<.5f||Abs(uv.x-.5f)>.85f||Abs(uv.y-.5f)>1.25f)return;
                    float cost=pinned?-1:d*.12f+850*((uv.x-.5f)*(uv.x-.5f)+(uv.y-.5f)*(uv.y-.5f));
                    if(id==streetAddress)cost*=.79f;
                    if(cost>=streetScores[2])return;
                    int rank=2;
                    while(rank>0&&cost<streetScores[rank-1]){
                        streetScores[rank]=streetScores[rank-1];streetRoomCandidates[rank]=streetRoomCandidates[rank-1];rank--;
                    }
                    streetScores[rank]=cost;streetRoomCandidates[rank]=id;
                }
                if(inspected)Try(selected,true);
                for(int z=Max(0,cz-4);z<=Min(N-1,cz+4);z++)
                    for(int x=Max(0,cx-4);x<=Min(N-1,cx+4);x++){
                        int lot=Index(x,z);
                        if((!inspected||lot!=selected)&&tiles[lot].lotParent==0)Try(lot,false);
                    }
                for(int j=0;j<3;j++){
                    int best=streetRoomCandidates[j];
                    // Retain the mesh, occupants and lens with the address
                    // when a pan changes the nearest building.
                    if(best>=0&&streetStamp==sim.Revision&&best!=addresses[j]){
                        for(int k=j+1;k<3;k++)if(addresses[k]==best){
                            (addresses[k],addresses[j])=(addresses[j],addresses[k]);
                            (streetViews[k],streetViews[j])=(streetViews[j],streetViews[k]);
                            (streetPlans[k],streetPlans[j])=(streetPlans[j],streetPlans[k]);
                            break;
                        }
                    }
                    if(addresses[j]==best&&streetStamp==sim.Revision)continue;
                    addresses[j]=best;streetPlans[j]=null;
                }
                streetStamp=sim.Revision;
            }
            float budget=traffic.StreetQuality;
            int count=budget<.63f||distance>59&&!onFoot?1:budget<.86f?2:3;
            for(int i=0;i<count;i++){
                int id=addresses[i];
                if(id<0||i>0&&streetScores[i]>245)continue;
                var p=streetPlans[i]??=PlanAt(default,id,tiles[id].kind==Kind.Homes);
                if(p==null||p.Rooms.Length==0||p.Rooms.Length>(i==0?90:18))continue;
                DrawAddress(i,eye,p,budget);
            }
        }
        void DrawAddress(int i,Vector3 eye,FloorPlan p,float budget){
            var axis=cam.transform.forward;
            float target=Vector3.Dot(p.Origin-eye,axis);
            if(target<=0)return;
            float height=eye.y+axis.y*Max(0,target-Min(p.Width,p.Depth)*.36f)-p.Origin.y;
            int level=Clamp(FloorToInt(height/p.Pitch),0,p.Floors-1);
            var room=streetViews[i]??=new CabinView();
            room.peopleLibrary=view.streetLibrary;
            room.DrawStreetPlate(cam,p,level,sim,localTime,budget,i,traffic);
        }
    }

    public sealed partial class Transit
    {
        // The terrace and indoor tables draw from the same booking list.
        // Never fabricate guests or duplicate a person already outside.
        internal bool InsideDiner(int lot,int seat,float hour,out Citizen guest){
            guest=default;
            if(!firstVisit.TryGetValue(lot,out int node))return false;
            float minute=hour*60;
            for(int k=0;node>0&&k<96;k++){
                var appointment=visits[node-1];node=appointment.previous;
                if(appointment.activity!=StreetActivity.Shopping||appointment.seat!=seat||
                   minute<appointment.start||minute>=appointment.end)continue;
                if(!sim.TryScheduled(appointment.person,out var c,out _)||onScreen.Contains(c.Id))continue;
                var outing=c.CurrentOuting(hour);
                if(!outing.Shopping||outing.Lot!=lot)continue;
                guest=c;return true;
            }
            return false;
        }
    }

    internal sealed partial class CabinView
    {
        const int WindowPeople=6;
        readonly SeatActor[] windowFigures=new SeatActor[WindowPeople];
        readonly Citizen[] occupants=new Citizen[WindowPeople];
        readonly int[] diningSeats=new int[WindowPeople];
        readonly int[] household=new int[WindowPeople],companions=new int[WindowPeople];
        bool windowStudio;
        readonly int[] units=new int[WindowPeople],guestFloors=new int[WindowPeople];
        // Staff keep their place in the roster all day. Find them once, then
        // read their current schedules every minute.
        const int StaffSample=32;
        readonly int[] staff=new int[StaffSample];
        int staffCount,staffLot=-1,staffRevision=-1,staffPosts=-1;
        void FindStaff(CitySim city,int lot,int posts){
            if(staffLot==lot&&staffRevision==city.Revision&&staffPosts==posts)return;
            staffLot=lot;staffRevision=city.Revision;staffPosts=posts;
            int limit=Min(posts,StaffSample);
            System.Span<int> slots=stackalloc int[limit];
            for(int j=0;j<limit;j++)slots[j]=j*posts/limit;
            staffCount=city.FindWorkers(lot,slots,staff);
        }
        readonly Mesh[] adjacent=new Mesh[2];
        readonly MeshRenderer[] neighbours=new MeshRenderer[2];
        int lowest,highest;
        void AdjacentStorey(int slot,int floor,int offset){
            if(floor<lowest||floor>highest){
                if(neighbours[slot])neighbours[slot].gameObject.SetActive(false);
                return;
            }
            if(!adjacent[slot]){
                adjacent[slot]=new Mesh{name="Adjacent floor"};
                neighbours[slot]=Part("Adjacent floor",adjacent[slot]);
            }
            var part=neighbours[slot];
            part.gameObject.SetActive(true);
            part.transform.localPosition=Vector3.up*(offset*plan.Pitch);
            level=floor;
            BuildWindowPlate(adjacent[slot]);
        }
        int seenAt=-1,persons,windowFrame;
        int plateSlot=-1;
        float lastWindowHour=-1;
        Vector3 captureEye;
        Quaternion captureDir;
        float captureAngle;
        static int[] Uniforms(string key)=>new[]{Shader.PropertyToID(key),Shader.PropertyToID(key+"B"),Shader.PropertyToID(key+"C")};
        static readonly int[] filmWindow=Uniforms("_InsideFilm"),filmVP=Uniforms("_InsideVP"),
            inside=Uniforms("_InsideBuilding"),imageSize=Uniforms("_InsidePixels");
        internal static void HideWindows(){
            for(int i=0;i<3;i++)Shader.SetGlobalVector(inside[i],Vector4.zero);
        }
        internal RenderTexture WindowFrame=>film;
        internal int WindowGuests=>persons;
        internal int WindowLevel=>level;
        // Keep the same floor plate, corridors, stair cores, room functions,
        // furniture bands and courtyard holes used by the indoor tour.
        void BuildWindowPlate(Mesh destination){
            g.Clear();chosenRoom=-1;
            var bounds=plan.Bounds;
            if(plan.Surveyed!=null){
                var layout=plan.Surveyed;
                var tris=level==0?layout.lower:layout.upper;
                Vector3 V(Vector2 v,float y)=>new Vector3(v.x,y,v.y);
                for(int i=0;i<tris.Count;i+=3){
                    var a=tris[i];var b=tris[i+1];var c=tris[i+2];
                    g.Tri(V(a,0),V(b,0),V(c,0),Stone);
                    g.Tri(V(a,plan.Pitch),V(c,plan.Pitch),V(b,plan.Pitch),Plaster);
                }
            }else{
                // Only draw the inward faces. A solid slab obscures the room
                // when looking up or down from the street.
                var a=new Vector3(bounds.xMin,0,bounds.yMin);
                var b=new Vector3(bounds.xMin,0,bounds.yMax);
                var c=new Vector3(bounds.xMax,0,bounds.yMax);
                var d=new Vector3(bounds.xMax,0,bounds.yMin);
                var rise=Vector3.up*plan.Pitch;
                g.Quad(a,b,c,d,Stone);
                g.Quad(a+rise,d+rise,c+rise,b+rise,Plaster);
            }
            if(plan.Lift){
                var core=plan.Elevator;
                if(core.width>0)g.Box(core.center.x,plan.Pitch*.5f,core.center.y,core.width,plan.Pitch,core.height,Steel);
                if(plan.Stairs.width>0)Staircase(plan.Stairs);
            }
            float h=plan.Pitch-.08f;
            for(int i=0;i<plan.RoomCount(level);i++){
                var room=plan.Rooms[i];var r=room.Bounds;
                Furnish(room,plan.Use(level,i),false);
                // No exterior walls in the lens. The original windows supply
                // the aperture and the street shader retains glass reflections.
                if(r.yMax<bounds.yMax-.14f)WallX(r.center.x,r.yMax,r.width,h);
                float side=(r.height-FloorPlan.RoomDoorWidth)*.5f;
                for(int s=-1;s<=1;s+=2)
                    g.Box(room.Door.x,h*.5f,r.center.y+s*(side+.56f)*.5f,h*.039f,h,side,Plaster);
                g.Box(room.Door.x,(h+2.11f)*.5f,r.center.y,.13f,h-2.11f,1.17f,Plaster);
                g.Cylinder(new Vector3(r.center.x,h-.13f,r.center.y),.28f,.105f,Glow,10);
                g.Box(r.center.x,h-.038f,r.center.y,.052f,.14f,.052f,Walnut);
            }
            g.Write(destination);
        }
        void SampleWindows(CitySim city,float hour,Transit traffic){
            persons=0;
            System.Array.Clear(diningSeats,0,diningSeats.Length);
            System.Array.Clear(companions,0,companions.Length);
            int lot=plan.Lot;
            ref var tile=ref city.Tiles[lot];
            if(plan.Dining&&lowest==0){
                for(int i=0;i<plan.RoomCount(0);i++){
                    if(!CafeBay(plan.Rooms[i],plan.Use(0,i)))continue;
                    for(int seat=1;seat<=2;seat++){
                        if(!traffic.InsideDiner(lot,seat,hour,out var guest))continue;
                        diningSeats[persons]=seat;guestFloors[persons]=0;units[persons]=i;occupants[persons++]=guest;
                    }
                    break;
                }
            }
            for(int mode=0;mode<2;mode++){
                bool home=mode==0;
                if(home&&tile.kind!=Kind.Homes||!home&&tile.kind==Kind.Homes&&!plan.Mixed)continue;
                int count=home?tile.people:Catalog.FilledJobs(tile);
                int limit=Min(count,StaffSample);
                if(!home)FindStaff(city,lot,count);
                for(int j=0;j<limit&&persons<WindowPeople;j++){
                    int slot=j*count/limit;
                    Citizen c;
                    if(!(home?city.TryResident(lot,slot,out c):j<staffCount&&city.TryScheduled(staff[j],out c,out _)&&c.Work==lot)||
                       c.Id<=0||c.Destination(hour)!=lot||Transit.StreetTrip(ref c,hour,out _,out _,out _,out _))continue;
                    int identity=home&&city.TryHousehold(c,out var family)?family.Id:c.Id;
                    var allocation=plan;
                    if(!home&&plan.Mixed)allocation=businessPlan;
                    allocation.AddressFor(c,identity,out int floor,out int room);
                    if(floor<lowest||floor>highest||room<0||room>=plan.RoomCount(floor))continue;
                    bool full=false;
                    int companion=-1;
                    for(int k=0;k<persons;k++){
                        if(occupants[k].Id==c.Id){full=true;break;}
                        if(diningSeats[k]!=0||guestFloors[k]!=floor||units[k]!=room)continue;
                        // Only share furniture inside the same household. A
                        // collision between hashed addresses isn't a family.
                        var bounds=plan.Rooms[room].Bounds;
                        var use=plan.Use(floor,room);
                        if(home&&identity>0&&household[k]==identity&&companions[k]==0&&
                           (use==IndoorUse.Living||use==IndoorUse.Apartment&&bounds.height>=3.55f))
                            companion=k;
                        else full=true;
                    }
                    if(full)continue;
                    household[persons]=home?identity:0;
                    if(companion>=0){companions[companion]=-1;companions[persons]=1;}
                    guestFloors[persons]=floor;units[persons]=room;occupants[persons++]=c;
                }
            }
        }
        // Keep these anchors identical to the furniture bands in FloorFurniture.
        void RoomRoutine(SeatActor actor,FloorRoom room,int floor,int baseFloor,Citizen c,int diner,int companion,float hour,float phase,ref Vector4 motion){
            var b=room.Bounds;
            var use=plan.Use(floor,room.Index);
            int bays=Clamp(FloorToInt(b.width/2.79f),1,plan.Rooms.Length>14?4:8);
            float bay=b.width/bays;
            float x=room.Door.x+room.Side*(b.width-bay*.5f);
            float y=(floor-baseFloor)*plan.Pitch;
            float rear=b.yMax-.145f,front=b.yMin+.149f;
            var pos=new Vector3(x,y+.04f,b.center.y);
            var rotate=Quaternion.identity;
            float beat=Sin(phase*2.1f+c.Id);
            bool home=use==IndoorUse.Apartment||use==IndoorUse.Bedroom;
            if(diner!=0){
                int side=diner==1?-1:1;
                pos=new Vector3(x+.645f*side,y-.024f,rear-.512f);
                rotate=Quaternion.Euler(0,-90*side,0);
                float bite=Pow(Max(0,Sin(phase*1.33f)),4);
                motion=new Vector4(.078f*beat,.035f+.13f*bite,.87f+.95f*bite,-2);
            }else if(home&&(hour>=22.2f+c.Id%6*.23f||hour<5.7f+c.Id%8*.19f)){
                float depth=Min(1.37f,b.height*.5f-.721f);
                if(depth<.55f)return;
                pos=new Vector3(x-room.Side*.82f,y+.63f,rear-depth*(.5f-.24f*companion));
                rotate=Quaternion.Euler(0,-room.Side*90,0)*Quaternion.Euler(-90,0,0);
                motion=Vector4.zero;
            }else if(use==IndoorUse.Kitchen||use==IndoorUse.Apartment&&bays>1&&companion<=0&&
                      (hour>6&&hour<8||hour>11.5f&&hour<13||hour>17.5f&&hour<20)){
                if(use==IndoorUse.Apartment)pos.x-=room.Side*bay;
                pos.z=rear-.96f;
                motion=new Vector4(.18f+.07f*beat,.99f,.34f,-6);
            }else if(use==IndoorUse.Living||use==IndoorUse.Apartment&&(hour>18||companion!=0)){
                bool flat=use==IndoorUse.Apartment;
                pos.z=flat?front+.42f:rear-.45f;
                pos.y=y-.045f;
                pos.x+=companion*.36f;
                rotate=Quaternion.Euler(0,flat?0:180,0);
                float speaking=SmoothStep(0,1,Clamp01(.5f+companion*Sin(hour*3600*.91f+room.Index)));
                motion=new Vector4(.09f*beat+companion*(flat?-.55f:.55f),
                    .07f+.042f*beat,.21f+(companion==0?0:.59f*speaking),-2);
            }else if(use==IndoorUse.Office||use==IndoorUse.Classroom){
                pos.z=rear-.998f;
                motion=new Vector4(.05f*beat,.14f,.78f+.09f*beat,-2);
            }else if(use==IndoorUse.Retail||use==IndoorUse.Library){
                pos.z=front+1;
                rotate=Quaternion.Euler(0,180,0);
                motion=new Vector4(.24f*beat,-.45f-.3f*beat,.04f,-3);
            }else if(use==IndoorUse.Clinic||use==IndoorUse.Workshop){
                pos.z=rear-.99f;
                motion=new Vector4(.19f+.048f*beat,use==IndoorUse.Clinic?.79f:1.24f,.35f,-6);
            }else return;
            actor.body.transform.SetLocalPositionAndRotation(pos,rotate);
        }
        FloorPlan businessPlan;
        internal void DrawStreetPlate(Camera camera,FloorPlan model,int floor,CitySim city,float hour,float budget,int slot,Transit traffic){
            bool rebuild=plan!=model||floor!=level||(slot==0)!=(plateSlot==0);
            plateSlot=slot;
            if(rebuild){
                plan=model;level=floor;seenAt=-1;windowStudio=true;
                if(model.Mixed)businessPlan=FloorPlan.Create(default,model.Lot,city.Tiles[model.Lot],
                    RoundToInt(model.Yaw),model.SourceHeight,false,0,city.Tiles);
                // Decide only when changing address or storey, so a single
                // slow frame never causes repeated re-meshing.
                int span=slot==0&&budget>.54f&&model.Rooms.Length<=24&&model.Width*model.Depth<800&&
                    (camera.transform.position-model.Origin).sqrMagnitude<40*40?1:0;
                lowest=Max(0,floor-span);highest=Min(model.Floors-1,floor+span);
                AdjacentStorey(0,floor-1,-1);AdjacentStorey(1,floor+1,1);
                level=floor;BuildWindowPlate(shell);
            }
            int stamp=FloorToInt(hour*60);
            bool changed=seenAt!=stamp;
            var rot=Quaternion.Euler(0,model.Yaw,0);
            var origin=model.Origin+Vector3.up*(floor*model.Pitch+.04f);
            var at=Quaternion.Inverse(rot)*(camera.transform.position-origin);
            var look=Quaternion.Inverse(rot)*camera.transform.rotation;
            float delta=(at-captureEye).sqrMagnitude,turn=Quaternion.Angle(look,captureDir);
            bool moved=delta>.36f||turn>1||(delta>.0009f||turn>.18f)&&(budget>.75f||Time.frameCount%2==0)||
                Abs(camera.fieldOfView-captureAngle)>.1f;
            int width=slot==0?Clamp(camera.pixelWidth/2,320,768):Clamp(camera.pixelWidth/4,160,384);
            int height=RoundToInt(width/Max(.2f,camera.aspect));
            bool resize=!film||film.width!=width||film.height!=height;
            if(resize){
                ReleaseFilm();
                film=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32){name="Furnished storey",useMipMap=false};
                film.Create();
            }
            bool due=slot==0||(Time.frameCount+slot)%3==0||delta>1||turn>2;
            if(rebuild||resize||due&&(changed||moved||persons>0&&hour!=lastWindowHour&&Time.frameCount>=windowFrame)){
                lastWindowHour=hour;
                if(changed){SampleWindows(city,hour,traffic);seenAt=stamp;}
                windowFrame=Time.frameCount+(slot==0?budget>.75f?4:8:12);
                captureEye=at;captureDir=look;captureAngle=camera.fieldOfView;
                for(int i=0;i<WindowPeople;i++){
                    var a=windowFigures[i];
                    if(i>=persons){if(a!=null)a.body.gameObject.SetActive(false);continue;}
                    if(a==null){
                        var body=Part("At address",null);
                        a=windowFigures[i]=new SeatActor{body=body,filter=body.GetComponent<MeshFilter>()};
                    }
                    a.body.gameObject.SetActive(true);
                    var c=occupants[i];var room=plan.Rooms[units[i]];
                    float phase=Repeat(hour*3600+c.Id%29,20);
                    float u=Clamp01((Min(phase,20-phase)-2)*.22f);
                    float reach=Max(.15f,Min(1.8f,room.Bounds.width-1.85f));
                    float travel=reach*SmoothStep(0,1,u);
                    var pos=room.Door+Vector3.right*(room.Side*(.8f+travel))+Vector3.up*(.056f+(guestFloors[i]-floor)*model.Pitch);
                    var facing=Vector3.right*(room.Side*(phase<10?1:-1));
                    bool walking=u>0&&u<1;
                    a.body.transform.SetLocalPositionAndRotation(pos,Quaternion.LookRotation(facing));
                    var motion=walking?StreetModels.Stride(FloorToInt((phase<10?travel:reach*2-travel)*32)%48):
                        new Vector4(Sin(phase)*.33f,-.29f,.08f,-3);
                    RoomRoutine(a,room,guestFloors[i],floor,c,diningSeats[i],companions[i],hour,phase,ref motion);
                    ResidentModel(a.body,a.filter,StreetActor.Look(c),c.Id,motion,slot==0&&budget>.64f);
                }
                var prior=RenderTexture.active;
                try{
                    root.SetActive(true);
                    lens.cullingMask=1<<StudioLayer;lens.targetTexture=film;
                    lens.clearFlags=CameraClearFlags.SolidColor;lens.backgroundColor=Color.clear;
                    lens.transform.SetLocalPositionAndRotation(at,look);
                    lens.nearClipPlane=.1f;lens.farClipPlane=170;
                    lens.fieldOfView=camera.fieldOfView;lens.aspect=camera.aspect;
                    lens.Render();
                }finally{root.SetActive(false);lens.targetTexture=null;RenderTexture.active=prior;}
            }
            var modelToWorld=Matrix4x4.TRS(origin,rot,Vector3.one);
            var vp=GL.GetGPUProjectionMatrix(lens.projectionMatrix,true)*lens.worldToCameraMatrix*
                root.transform.localToWorldMatrix*modelToWorld.inverse;
            Shader.SetGlobalTexture(filmWindow[slot],film);
            Shader.SetGlobalMatrix(filmVP[slot],vp);
            Shader.SetGlobalVector(imageSize[slot],new Vector4(width,height,persons>0?1:0,N));
            Shader.SetGlobalVector(inside[slot],new Vector4(model.Lot+1,origin.y+(lowest-floor)*model.Pitch,(highest-lowest+1)*model.Pitch,city.Tiles[model.Lot].power?1:0));
        }
    }
}
