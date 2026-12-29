using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        ParisWorld outskirts;
        int followRun=-1,rideService=-1,ridePassenger=-1,rideVehicle=-1,rideHub=-1,walkModel=-1;
        Vector3 walkingAt,walkingDir;
        string ridePhase;
        float lastHeading;
        bool RidingParis=>outskirts!=null&&(rideService>=0||followPerson>=0||followRun>=0);
        float ParisTime=>(float)(cityHours*3600)+(cityHours<3?86400:0);
        Vector2Int? outerStart;
        bool outerDrag;
        Vector3 outerPress;
        int priorTool=-1;

        void LeaveParisRide(){
            residentTab=-1;moveProfile=0;
            if(ParisIndoor)StopTour();
            if(RidingParis){goal.y=Max(0,goal.y);rideService=ridePassenger=rideVehicle=rideHub=walkModel=-1;}
            followRun=followPerson=inspectArea=inspectPlace=-1;driving=atDoor=false;
            outerStart=null;outerDrag=false;
            if(outskirts!=null)outskirts.Previewing=false;
            Shader.SetGlobalVector("_ParisCut",Vector4.zero);
        }
        void TravelTo(int hub){
            PickTool(0);
            var p=sim.Region.hubs[hub].point;
            goal=new Vector3(p.x,2,p.y);
            goalTilt=47;goalDistance=240;
            if((goal-focus).sqrMagnitude>16000*16000){focus=goal;distance=goalDistance;}
            noticeEnd=0;
        }
        void StartParisRide(int id,int passenger=-1,int person=-1){
            PickTool(0);vessel=-1;
            rideService=id;ridePassenger=passenger;
            if(person<0&&passenger>=0)person=sim.Region.Rider(passenger);
            if(person>=0){
                followPerson=person;followKey=sim.Region.people[person].key;followIdentity=sim.Region.people[person].identity;followVersion=sim.Region.version;
            }
            goalDistance=distance=112;goalTilt=tilt=47;
            fastDays=false;
            JourneyCamera();
            var direction=id>=0?outskirts.Direction(id,ParisTime):walkingDir;
            lastHeading=Atan2(direction.x,direction.z)*Rad2Deg;
            angle=goalAngle=lastHeading-64;
            PlaceCamera();
        }
        void TrackRun(int id){
            PickTool(0);vessel=-1;fastDays=false;
            followRun=id;followVersion=sim.Region.version;
            goalDistance=distance=53;goalTilt=tilt=41;
            JourneyCamera();
        }
        void JourneyCamera(){
            if(outskirts==null)return;
            var g=sim.Region;
            float time=ParisTime;
            if(followPerson>=0&&!ResolveFollow())return;
            if(followRun>=0&&followVersion!=g.version){LeaveParisRide();return;}
            outskirts.StepTraffic(focus,time,followPerson,followRun,distance>1200);
            if(!RidingParis)return;
            walkModel=-1;rideVehicle=rideService;
            driving=false;atDoor=false;
            Vector3 target=default;
            if(followPerson>=0){
                target=FollowPerson(time);
                int duty=g.ActiveDuty(followPerson,time);
                if(duty>=0&&outskirts.Pose(-1-duty,out var crew)){
                    var run=g.runs[duty];
                    atDoor=false;walkModel=rideVehicle=-1;
                    target=walkingAt=crew.Position;walkingDir=crew.Forward;
                    ridePhase=run.Label+" "+run.unit+"   ·   "+run.Status(time%86400);
                }
                if(walkModel>=0&&!atDoor&&g.cases.TryGetValue(followPerson,out var v)&&v.Emergency&&time%86400<v.Arrival*60){
                    foreach(int id in g.areas[rideHub].dispatches)if(g.runs[id].person==followPerson){
                        if(outskirts.Pose(-1-id,out var ambulance)){
                            target=walkingAt=ambulance.Position;walkingDir=ambulance.Forward;walkModel=-1;
                            ridePhase="In ambulance "+g.runs[id].unit;
                        }
                        break;
                    }
                }
                if(walkModel>=0&&!atDoor&&outskirts.Pose(followPerson,out var actor)){
                    walkingAt=target=actor.Position;walkingDir=actor.Forward;
                    if(actor.Hold!=TrafficHold.None)ridePhase=actor.TrafficStatus;
                }
            }else if(followRun>=0){
                var run=g.runs[followRun];
                rideHub=g.places[run.target].hub;
                ridePhase=run.Status(time%86400);
                target=g.places[run.source].point;
                if(outskirts.Pose(-1-followRun,out var unit)){
                    target=walkingAt=unit.Position;walkingDir=unit.Forward;
                    if(unit.Hold!=TrafficHold.None)ridePhase=unit.TrafficStatus;
                }
            }
            if(rideVehicle>=0){
                var t=g.trains[rideVehicle];
                int at=t.At((int)time);
                if(at<0){
                    bool future=t.Clock((int)time)<t.calls[0].arr;
                    rideHub=t.calls[future?0:t.calls.Length-1].hub;
                    target=outskirts.Station(t.line,rideHub);
                    ridePhase=future?"Departs "+ClockText(t.calls[0].dep/60):"Arrived";
                    rideVehicle=-1;
                }else{
                    var next=t.calls[Min(at+1,t.calls.Length-1)];
                    rideHub=next.hub;
                    target=outskirts.TrainPoint(rideVehicle,time);
                    ridePhase=t.calls[at].load+" aboard   ·   "+ClockText(next.arr/60);
                }
            }
            goal=focus=target+Vector3.up*(rideVehicle>=0?1.85f:1.15f);
            var tangent=rideVehicle>=0?outskirts.Direction(rideService,time):walkingDir;
            // Retain the player's orbit relative to the heading while turning.
            float heading=Atan2(tangent.x,tangent.z)*Rad2Deg;
            if(rideVehicle>=0){
                float turn=DeltaAngle(lastHeading,heading);
                if(Abs(turn)<100)goalAngle+=turn;
            }
            lastHeading=heading;
            Shader.SetGlobalVector("_ParisAxis",new Vector4(tangent.x,tangent.z,rideVehicle<0?15:g.trains[rideVehicle].line<17?42:60,0));
            Shader.SetGlobalVector("_ParisCut",new Vector4(target.x,target.z,target.y,target.y<.05f?20:10));
            PlaceCamera();
        }
        void ParisBounds(){
            if(outskirts==null){
                goal.x=Clamp(goal.x,0,(Grid.N-1)*16);goal.z=Clamp(goal.z,0,(Grid.N-1)*16);
                return;
            }
            goal.x=Clamp(goal.x,-290000,405000);goal.z=Clamp(goal.z,-335000,247000);
        }
        Tile OuterChoice(){
            if(tool==10)return default;
            if(tool==12)return new Tile{kind=Kind.Parking,level=1,design=parkFloors==1?1:2,decks=(byte)parkFloors};
            Kind k=tool==CurveTool?Kind.Road:(Kind)tool;
            return new Tile{kind=k,level=1,income=tier[(int)k],design=design[(int)k],style=copiedStyle};
        }
        bool ParisPointer(Vector3 mouse,bool ui){
            if(outskirts==null)return false;
            if(RidingParis)return true;
            var p=Ground(mouse);
            if(outerDrag){
                if(Input.GetMouseButtonUp(0)||!Input.GetMouseButton(0)){
                    outerDrag=false;
                    if(!ui&&!dragged)InspectSuburb(cam.ScreenPointToRay(mouse),p);
                }
                return true;
            }
            if(ui||moving||orbit||panel!=Panel.None||!ParisWorld.Outside(p)||anchor>=0){
                outskirts.Previewing=false;outerStart=null;
                return false;
            }
            if(hover>=0){hover=-1;Preview();}
            if(tool==0){
                if(Input.GetMouseButtonDown(0)){outerDrag=true;outerPress=mouse;dragged=false;}
                return true;
            }
            var cell=ParisWorld.Address(p);
            if(Input.GetMouseButtonDown(0))outerStart=cell;
            if(!outskirts.Previewing||cell!=outskirts.Cursor||priorTool!=tool||Input.GetMouseButtonDown(0)||
                Input.GetMouseButtonUp(0)||outskirts.Reason=="Loading streets…"){
                priorTool=tool;
                outskirts.Plan(outerStart??cell,cell,OuterChoice(),tool==10);
            }
            if(Input.GetMouseButtonUp(0)&&outerStart.HasValue){
                if(outskirts.Apply())Notify("Greater Paris   ·   "+Money(-outskirts.Cost));
                else Notify(outskirts.Reason??"Try this lot again");
                outerStart=null;
            }
            return true;
        }
        void ParisBar(){
            if(outskirts==null||InsideView||panel!=Panel.None||dockMenu>=0)return;
            if(RidingParis){
                FollowBar();
            }else if(inspectArea>=0&&tool==0){
                SuburbCard();
            }else if(ParisWorld.Outside(focus)||outskirts.Previewing){
                int id=outskirts.Closest(focus);
                float x=W*.5f-230;
                Card(R(x,85,460,58));
                Txt(R(x+16,93,303,40),ParisShort(sim.Region.hubs[id].name,31),17,White,true);
                if(PrimaryButton(R(x+316,97,130,34),"Station   ›")){
                    int line=0;while(line<31&&(sim.Region.hubs[id].mask&(1u<<line))==0)line++;
                    Open(Panel.Metro);ShowRegion(line,id);
                }
                if(tool==0&&Button(R(x+102,148,256,34),"Residents & services"))InspectSuburb(default,focus,true);
                if(outskirts.Previewing){
                    var rect=R(Clamp(mouseUI.x+15,8,W-332),Max(12,mouseUI.y-49),322,37);
                    Fill(rect,Ink,6);
                    Txt(rect,outskirts.Reason??("Greater Paris    /    "+Money(outskirts.Cost)),14,outskirts.Reason==null?Mint:Gold,true,1);
                }
            }
        }
    }
}
