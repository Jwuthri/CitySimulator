using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class WalkField
    {
        // The route planner knows whole links. A player also needs clearance
        // between nodes. Only waive the park's lot box on public paving, and
        // require an open gate even for the shoulder crossing the boundary.
        bool ParkFloor(int id,Vector3 point){
            int owner=Footprint.Owner(map,id);
            ref var lot=ref map[owner];
            if(lot.kind!=Kind.Park||lot.build!=0||Catalog.Funding(lot)==0)return false;
            var plan=Gardens.For(map).Get(lot.garden);
            if(plan==null||plan.privateGate)return false;
            var q=Promenade.Snap(point);
            if(Promenade.At(map,q,out int cell)==plan&&plan.Item(cell)!=GardenPlan.Outside)
                return GardenPlan.Paved(plan.Item(cell))&&!plan.Closed(cell);
            for(int d=0;d<4;d++){
                var p=GardenPlan.Dir(d);
                var near=q-new Vector2Int((int)p.x,(int)p.z);
                if(Promenade.At(map,near,out int edge)!=plan||plan.Item(edge)!=GardenPlan.Gate||
                   plan.Edge(edge)!=d||plan.Closed(edge))continue;
                var diff=point-plan.Door(edge);
                if(Abs(diff.x*p.z-diff.z*p.x)<1.15f&&Vector3.Dot(diff,p)<.3f)return true;
            }
            return false;
        }
        internal bool Visit(Vector3 a,Vector3 b)=>Dry(a)&&Dry(b)&&!publicPaths.Crosses(a,b)&&
            !Monument(a,b)&&FreePiece(a,b,parkWalk:true);
    }

    public sealed partial class Mayor
    {
        struct CityCamera
        {
            public Vector3 focus,goal;
            public float angle,tilt,distance,targetAngle,targetTilt,targetDistance,fov;
        }
        bool onFoot,walkLive;
        readonly Vector3[] safeWalk=new Vector3[96];
        int safeCount;
        float returnUntil;

        // The visitor never joins the traffic simulation or claims a passenger seat.
        bool TrafficClear(Vector3 p){
            var street=traffic.Street;
            for(int i=0;i<street.Count;i++){
                ref var a=ref street.Items[i];
                if(!a.Vehicle&&!a.Bicycle&&a.Kind!=StreetKind.Bus)continue;
                var delta=p-a.Position;
                if(Abs(delta.y)>1.7f||delta.sqrMagnitude>900)continue;
                float along=Vector3.Dot(delta,a.Forward);
                float side=Abs(delta.x*a.Forward.z-delta.z*a.Forward.x);
                bool large=a.Kind==StreetKind.Bus||a.Heavy||a.Freight;
                float length=large?5.9f:a.Bicycle?1.25f:2.8f;
                float reach=Pace>0?Clamp(a.Speed*1.35f,0,22):0;
                if(along>=-length&&along<length+reach&&side<(large?1.64f:a.Bicycle?.76f:1.28f)+
                   (a.Indicator!=0&&along>0?Min(3,along*.42f):0))return false;
            }
            return true;
        }
        void RememberPavement(){
            int id=MappedStreets.TileAt(foot);
            if(tiles[id].kind!=Kind.Road||tiles[id].land==Land.Sea||
               safeCount>0&&(foot-safeWalk[(safeCount-1)%safeWalk.Length]).sqrMagnitude<2.25f)return;
            int mask=Streets.Links(tiles,id%N,id/N);
            var d=foot-Curves.Center(tiles,id);
            if((mask==5?Abs(d.x):mask==10?Abs(d.z):Min(Abs(d.x),Abs(d.z)))<4.65f)return;
            safeWalk[safeCount++%safeWalk.Length]=foot;
        }
        void CheckPavement(){
            var p=foot;
            if(Footing(ref p)&&sim.Geometry.Visit(p,p)&&TrafficClear(p)){
                RememberPavement();return;
            }
            int oldest=Max(0,safeCount-safeWalk.Length);
            while(safeCount>oldest){
                p=safeWalk[--safeCount%safeWalk.Length];
                if(!Footing(ref p)||!sim.Geometry.Visit(p,p)||!TrafficClear(p))continue;
                foot=p;safeCount=0;RememberPavement();returnUntil=Time.unscaledTime+3;SetWalkEye();return;
            }
            EndWalk();Notify("No safe pavement left on this walk. Returned to the map.");
        }
        CityCamera mapCamera;
        Vector3 foot;
        float walkYaw,walkPitch,walkMetres,blockedUntil;
        bool Footing(ref Vector3 point){
            if(!sim.Geometry.Dry(point))return false;
            float u=point.x/Size,v=point.z/Size;
            int x=RoundToInt(u),z=RoundToInt(v),id=Index(x,z);
            ref var t=ref tiles[id];
            if(t.build>0||t.slip!=0||earth.Water(id)>.12f)return false;
            if(t.land==Land.Sea){
                // Keep the camera on the deck inside both bridge railings.
                int mask=Streets.Links(tiles,x,z);
                float dx=point.x-x*Size,dz=point.z-z*Size;
                if(Curves.Curved(t)||mask==5&&Abs(dx)>5.5f||mask==10&&Abs(dz)>5.5f||
                    dx>7.2f&&(mask&2)==0||dx< -7.2f&&(mask&8)==0||
                    dz>7.2f&&(mask&1)==0||dz< -7.2f&&(mask&4)==0)return false;
            }
            point.y=t.kind==Kind.Road?.13f:t.kind==Kind.Park?.18f:earth.Surface(u,v);
            return point.y>SeaLevel+.12f;
        }
        bool WalkLanding(Vector3 center,out Vector3 at,out float yaw){
            at=default;yaw=angle;
            if(!sim.Geometry.Dry(center))return false;
            float best=56*56;
            int cx=RoundToInt(center.x/Size),cz=RoundToInt(center.z/Size);
            center.y=0;
            for(int z=cz-4;z<=cz+4;z++)for(int x=cx-4;x<=cx+4;x++){
                if(!Inside(x,z))continue;
                int id=Index(x,z);
                ref var road=ref tiles[id];
                if(road.kind!=Kind.Road||road.land==Land.Sea||road.build!=0)continue;
                int mask=Streets.Links(tiles,x,z);
                if(mask==0)continue;
                var mid=Curves.Center(tiles,id);
                bool eastWest=(mask&10)==10||(mask&5)==0;
                var forward=eastWest?Vector3.right:Vector3.forward;
                if(Curves.Curved(road))forward=(Curves.Position(road.curveA,road.curveC,road.curveB,road.curveTo)-
                    Curves.Position(road.curveA,road.curveC,road.curveB,road.curveFrom)).normalized;
                for(int side=-1;side<=1;side+=2){
                    var p=mid+new Vector3(forward.z,0,-forward.x)*(side*5.24f);
                    float score=(center-p).sqrMagnitude+(mask==5||mask==10?0:160);
                    if(score>=best||!Footing(ref p)||!sim.Geometry.Visit(p,p))continue;
                    // Limit the initial landing to the same bank as the focus.
                    bool dry=true;
                    for(int k=0;k<64;k++){
                        var sample=Vector3.Lerp(center,p,k/64f);
                        if(!Footing(ref sample)){dry=false;break;}
                    }
                    if(!dry)continue;
                    var look=forward;
                    if(Vector3.Dot(look,Quaternion.Euler(0,angle,0)*Vector3.forward)<0)look=-look;
                    if(!sim.Geometry.Visit(p,p+look*2))look=-look;
                    if(!sim.Geometry.Visit(p,p+look*2))continue;
                    best=score;at=p;yaw=Atan2(look.x,look.z)*Rad2Deg-side*8*Sign(Vector3.Dot(look,forward));
                }
            }
            return best<56*56;
        }
        void StartWalk(){
            if(onFoot)return;
            if(!WalkLanding(focus,out var start,out float heading)){
                Close();Notify("Center the map near a dry street to start walking.");return;
            }
            mapCamera=new CityCamera{focus=focus,goal=goal,angle=angle,tilt=tilt,distance=distance,
                targetAngle=goalAngle,targetTilt=goalTilt,targetDistance=goalDistance,fov=cam.fieldOfView};
            PickTool(0);
            if(layer!=Layer.Natural){layer=Layer.Natural;RefreshMap();}
            onFoot=true;walkLive=false;returnUntil=0;foot=start;safeCount=0;RememberPavement();walkYaw=heading;walkPitch=-2;walkMetres=blockedUntil=0;
            previousMouse=Input.mousePosition;
            SetWalkEye();
        }
        void SetWalkEye(){
            cam.fieldOfView=64;cam.nearClipPlane=.075f;
            angle=goalAngle=walkYaw;tilt=goalTilt=walkPitch;distance=goalDistance=4;
            var rotation=Quaternion.Euler(walkPitch,walkYaw,0);
            var eye=foot+Vector3.up*1.64f;
            focus=goal=eye+rotation*Vector3.forward*distance;
            CityGrade.Bind(foot);
            if(RealRegion.Active)RealRegion.Current.ApproachRelief(foot,distance);
            cam.transform.SetPositionAndRotation(eye,rotation);
        }
        void EndWalk(){
            if(!onFoot)return;
            onFoot=walkLive=false;
            focus=mapCamera.focus;goal=mapCamera.goal;angle=mapCamera.angle;tilt=mapCamera.tilt;
            distance=mapCamera.distance;goalDistance=mapCamera.targetDistance;
            goalAngle=mapCamera.targetAngle;goalTilt=mapCamera.targetTilt;
            cam.fieldOfView=mapCamera.fov;previousMouse=Input.mousePosition;
            PlaceCamera();
        }
        bool WalkStep(Vector3 delta){
            var next=foot+delta;
            if(!Footing(ref next)||walkLive&&!TrafficClear(next)||Abs(next.y-foot.y)>.26f||!sim.Geometry.Visit(foot,next))return false;
            walkMetres+=Vector3.Distance(foot,next);foot=next;
            return true;
        }
        void MoveFeet(Vector3 delta){
            if(delta.sqrMagnitude<.000001f)return;
            int count=Max(1,CeilToInt(delta.magnitude/.15f));
            var step=delta/count;
            for(int i=0;i<count;i++){
                if(WalkStep(step))continue;
                if(Abs(step.x)>.001f&&WalkStep(Vector3.right*step.x))continue;
                if(Abs(step.z)>.001f&&WalkStep(Vector3.forward*step.z))continue;
                blockedUntil=Time.unscaledTime+.6f;break;
            }
        }
        void WalkInput(float dt){
            if(Input.GetKeyDown(KeyCode.Escape)){EndWalk();return;}
            if(Input.GetKeyDown(KeyCode.Space))walkLive=!walkLive;
            var mouse=Input.mousePosition;var d=mouse-previousMouse;previousMouse=mouse;
            int Axis(KeyCode plus,KeyCode minus)=>(Input.GetKey(plus)?1:0)-(Input.GetKey(minus)?1:0);
            if(Input.GetMouseButton(1)){walkYaw+=d.x*.22f;walkPitch=Clamp(walkPitch-d.y*.19f,-78,78);}
            walkYaw+=dt*85*Clamp(Axis(KeyCode.E,KeyCode.Q)+Axis(KeyCode.RightArrow,KeyCode.LeftArrow),-1,1);
            var input=new Vector3(Axis(KeyCode.D,KeyCode.A),0,Axis(KeyCode.W,KeyCode.S)+Axis(KeyCode.UpArrow,KeyCode.DownArrow));
            float speed=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift)?3.9f:1.72f;
            MoveFeet(Quaternion.Euler(0,walkYaw,0)*input.normalized*(speed*Min(dt,.1f)));
            SetWalkEye();
        }
        int VisitNearby(){
            var look=Quaternion.Euler(0,walkYaw,0)*Vector3.forward;
            for(int i=1;i<=8;i++){
                int id=MappedStreets.TileAt(foot+look*(i*2.4f));
                if((uint)id>=Count)continue;
                id=Footprint.Owner(tiles,id);
                if(ValidBuilding(id))return id;
            }
            return -1;
        }
        void WalkHud(){
            int address=VisitNearby();
            if(address>=0&&Button(R((W-320)/2,H-147,320,37),"Enter   ·   "+LotTitle(address))){
                EndWalk();InspectLot(address);OpenPlan();StartEyeTour();return;
            }
            float x=(W-832)/2,y=H-99;
            Card(R(x,y,832,77),16);
            Txt(R(x+19,y+8,295,30),$"Walk   /   {walkMetres:N0} m",17,White,true);
            Txt(R(x+19,y+39,279,24),returnUntil>Time.unscaledTime?"Returned to safe pavement":blockedUntil>Time.unscaledTime?"Path blocked   ·   Wait or turn":(Pace>0?"Live 1×":"City paused")+"   ·   "+ClockText((int)(localTime*60)),14,blockedUntil>Time.unscaledTime?Gold:Mint,true);
            if(Button(R(x+184,y+6,108,32),walkLive?"Pause":"Live 1×"))walkLive=!walkLive;
            Fill(R(x+302,y+15,1,46),Line);
            Txt(R(x+322,y+11,304,26),"WASD   Move     ·     Shift   Walk faster",14,Pearl,true);
            Txt(R(x+322,y+38,306,26),"Right-drag to look    ·    Q / E to turn",14,Muted);
            if(PrimaryButton(R(x+640,y+16,173,45),"Back to map   Esc"))EndWalk();
        }
    }
}
