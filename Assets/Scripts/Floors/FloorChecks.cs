using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class FloorPlan
    {
        // Called only by diagnostics. Include every plate boundary and shaft,
        // then exercise opposite sides, both directions and both conveyances.
        public string Check()
        {
            if(Surveyed!=null){
                if(Rooms.Length==0||!Surveyed.shell.Inside(Lobby.center))return "No connected lobby";
                foreach(var r in Rooms){
                    if(!Surveyed.shell.Inside(r.Bounds.center))return "Room outside property";
                    var issue=Route(true,false,Floors-1,r.Index).Check()??Route(false,true,Floors-1,r.Index).Check();
                    if(issue!=null)return issue;
                    if(r.Index<RoomCount(0)){
                        issue=Route(true,false,0,r.Index).Check();
                        if(issue!=null)return issue;
                    }
                }
                return WingJourney.Between(this,0,0,this,0,RoomCount(0)-1,false).Check();
            }
            if(Floors<1||Width<=0||Depth<=0||Pitch<2.7f||Rooms.Length<2||
               (uint)TargetFloor>=Floors||(uint)TargetRoom>=Rooms.Length)return "Invalid floor assignment";
            if(Mixed&&(Home?TargetFloor<Clamp(retailLevels,1,Max(1,Floors-1)):TargetFloor>=Clamp(retailLevels,1,Max(1,Floors-1))))return "Wrong mixed-use storey";
            if(Abs(Lobby.yMax-Hall.yMin)>.002f||Abs(Hall.yMax-Landing.yMin)>.002f||
                Hall.width<1.7f||Abs(Entrance.z-Bounds.yMin)>.002f)return "Disconnected lobby or hallway";
            if(Lift&&(Abs(Stairs.yMin-Landing.yMax)>.002f||Abs(Elevator.yMin-Landing.yMax)>.002f||
                Stairs.Overlaps(Elevator)||Stairs.xMin<Bounds.xMin||Elevator.xMax>Bounds.xMax||
                Elevator.yMax>Bounds.yMax||Stairs.yMax-FlightEnd<1||Tread<.25f||Riser>.181f))
                return "Vertical circulation clearance";
            for(int side=0;side<2;side++){
                float boundary=Hall.yMin;
                for(int i=side;i<Rooms.Length;i+=2){
                    var r=Rooms[i];var b=r.Bounds;
                    float inner=side==0?b.xMax:b.xMin;
                    if(Abs(boundary-b.yMin)>.002f||Abs(inner-r.Door.x)>.002f||
                       Abs((side==0?Hall.xMin:Hall.xMax)-inner)>.002f||
                       b.width<2.6f||b.height<2.79f||Abs(r.Door.z-b.center.y)>.002f||
                       !b.Contains(new Vector2(r.Target.x,r.Target.z))||Abs(r.Target.z-r.Door.z)>.002f)
                        return "Broken room or doorway "+i;
                    boundary=b.yMax;
                }
                if(Abs(boundary-Hall.yMax)>.002f)return "Unassigned room strip";
            }
            if(WingIndex==0&&WingCount>1){
                var preview=this;
                for(int i=1;i<WingCount;i++){
                    preview=preview.NextWing();
                    Rect wing=Wings[order[i]];
                    if(preview.WingIndex!=i||preview.WingCount!=WingCount||
                       preview.Floors!=WingFloors[order[i]]||
                       Abs(preview.SourceWidth-wing.width)>.001f||
                       Abs(preview.SourceDepth-wing.height)>.001f||
                       (preview.Origin-World(new Vector3(wing.center.x,0,wing.center.y))).sqrMagnitude>.0001f)
                        return "Wrong preview wing "+i;
                    string issue=preview.Check();
                    if(issue!=null)return "Wing "+i+" "+issue;
                }
                if(preview.NextWing().WingIndex!=0)return "Lost main wing assignment";
                string link=WingJourney.Street(preview,false,true).Check()??
                            WingJourney.Between(this,0,0,preview,preview.Floors-1,0,true).Check();
                if(link!=null)return link;
            }
            string error=Route(true,false,0,0).Check()??
                         WingJourney.Between(this,0,0,this,0,1,false).Check();
            if(error!=null||!Lift)return error;
            int high=Floors-1,far=Rooms.Length-1;
            error=Route(true,false,high,far).Check()??Route(false,true,high,0).Check();
            if(error==null&&Mixed)error=Route(false,false,1,0,far).Check();
            return error;
        }
    }

    internal sealed partial class IndoorRoute
    {
        public string Check()
        {
            if(Count==0||!(Duration>0))return "Empty walking route";
            Vector3 a=GroundRoom>=0?Plan.Rooms[GroundRoom].Target+Vector3.up*(lowerFloor*Plan.Pitch):
                fromPlatform?Plan.Platform:Plan.Entrance-Vector3.forward*1.22f;
            Vector3 b=Room<0?Plan.Platform:Plan.Rooms[Room].Target+Vector3.up*(Floor*Plan.Pitch);
            if((Sample(Entering?0:1).Position-a).sqrMagnitude>.0001f||
               (Sample(Entering?1:0).Position-b).sqrMagnitude>.0001f)return "Wrong route endpoint";
            int flights=0,rides=0;
            for(int i=0;i<Count;i++){
                var leg=Segment(i);
                if(leg.start>=leg.end||(leg.a-a).sqrMagnitude>.0001f||leg.b.y<leg.a.y-.001f)
                    return "Discontinuous route at segment "+i;
                a=leg.b;
                if(leg.phase==IndoorPhase.Stairs&&leg.b.y>leg.a.y){
                    flights++;
                    if(Abs(leg.b.y-leg.a.y-Plan.Pitch*.5f)>.002f||
                       Abs(Abs(leg.b.z-leg.a.z)-Plan.Tread*Plan.Steps)>.002f||
                       Abs(leg.a.x-(leg.b.z>leg.a.z?Plan.LeftFlight:Plan.RightFlight))>.002f)
                        return "Flight missed landing";
                }
                if(leg.phase==IndoorPhase.LiftRide)rides++;
                int probes=leg.phase==IndoorPhase.Stairs?Plan.Steps:5;
                for(int j=0;j<probes;j++){
                    float t=Lerp(leg.start,leg.end,(j+.5f)/probes)/Duration;
                    var pose=Sample(Entering?t:1-t);
                    var p=pose.Position;
                    if(!(p.sqrMagnitude<1e7f&&pose.Forward.sqrMagnitude>.98f&&
                         pose.Floor>=0&&pose.Floor<=Floor))return "Invalid pose";
                    if(leg.phase==IndoorPhase.Stairs&&leg.b.y>leg.a.y&&
                       Abs(p.y-(leg.a.y+(j+1)*Plan.Riser))>.008f)return "Missed stair tread";
                    if((pose.Phase==IndoorPhase.LiftBoard||pose.Phase==IndoorPhase.LiftExit)&&
                        (pose.DoorOpen<.999f||Abs(p.x-Plan.Elevator.center.x)>.002f))return "Closed lift threshold";
                    if(pose.Phase==IndoorPhase.LiftRide&&(pose.DoorOpen>.001f||
                       Abs(pose.LiftY-p.y)>.002f||!Plan.Elevator.Contains(new Vector2(p.x,p.z))))return "Unsecured lift";
                    if(pose.Phase==IndoorPhase.Entrance&&Abs(p.z-Plan.Entrance.z)<.39f&&pose.EntryOpen<.99f)
                        return "Closed entrance";
                    if(Plan.Surveyed!=null&&pose.Phase!=IndoorPhase.Entrance){
                        var shell=Plan.Surveyed.shell;
                        if(!shell.Inside(new Vector2(p.x,p.z))&&pose.Phase!=IndoorPhase.Lobby)return "Left surveyed floor";
                        if(p.y<.1f&&p.x>shell.garageLeft&&p.x<shell.garageRight)return "Entered driveway";
                    }else if(pose.Phase==IndoorPhase.Corridor&&Abs(p.x)>.001f)return "Left hallway";
                    if(pose.Phase==IndoorPhase.Door||pose.Phase==IndoorPhase.Room){
                        if(pose.ActiveRoom<0)return "No room at landing";
                        var door=Plan.Rooms[pose.ActiveRoom].Door;
                        if(Abs(p.z-door.z)>.002f||(Abs(p.x-door.x)<.39f&&pose.RoomOpen<.99f))
                            return "Crossed a partition";
                    }
                }
            }
            if(rides!=(UseLift?1:0)||flights!=(UseLift?0:(Floor-lowerFloor)*2))return "Incomplete vertical route";
            return null;
        }
    }
}
