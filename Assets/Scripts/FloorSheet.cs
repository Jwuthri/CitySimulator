using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool CanOpenFloor()
        {
            if(panel==Panel.Inspect)return detail<0&&ValidBuilding(selected);
            return panel==Panel.Person&&!explainMood&&sim.TryCitizen(personId,out var c)&&
                !BetweenStops(c)&&!LeisureVisit(c)&&ValidBuilding(c.Destination(localTime));
        }
        bool FloorShortcut(float x,float y)
        {
            if(!Button(R(x+193,y+14,102,36),"Floor plan   O"))return false;
            OpenPlan();
            return true;
        }

        // A side elevation keeps both lifts, the actual walking distance
        // and the current position visible even under a very wide building.
        void PassageDiagram(Rect frame)
        {
            var j=wingJourney;
            float length=Vector3.Distance(j.Passage[0],j.Passage[1]);
            float x=frame.x,y=frame.y;
            Fill(frame,Solid(0x0b1e2b),12);
            for(int i=0;i<2;i++){
                float center=x+48+i*213;
                var wing=i==0?j.StartPlan:j.EndPlan;
                Txt(R(center-44,y+10,88,28),"Wing "+(wing.WingIndex+1),15,i==0?White:Mint,true,1);
                Fill(R(center-23,y+44,46,104),Soft,5);
                Fill(R(center-28,y+42,56,5),i==0?White:Mint,2);
                for(int jn=1;jn<5;jn++)Fill(R(center-17,y+47+jn*17,34,2),Line);
            }
            Fill(R(x+29,y+132,251,17),Solid(0x417080),6);
            float px=x+48+213*Clamp01(wingPose.Distance/Max(.1f,length));
            float py=y+55+85*Clamp01(tourPose.Position.y/WingJourney.Basement);
            if(px>x+48)Fill(R(x+48,y+138,px-x-48,4),Mint,2);
            Fill(R(px-10,py-10,20,20),Ink,10);Fill(R(px-7,py-7,14,14),Gold,7);
            Txt(R(x+82,y+61,145,32),"B1",22,White,true,1);
            Txt(R(x+76,y+94,157,24),$"{-WingJourney.Basement:0.#} m below ground",13,Muted,false,1);
            Txt(R(x,y+163,309,29),$"{wingPose.Distance:0.#} m   /   {length:0.#} m",16,Mint,true,1);
        }

        void FloorDiagram(Rect frame)
        {
            var p=tourPlan;
            float scale=Min((frame.width-20)/p.Width,(frame.height-20)/p.Depth);
            Vector2 ctr=frame.center-new Vector2(p.Bounds.center.x,-p.Bounds.center.y)*scale;
            Rect Box(Rect r)=>R(ctr.x+r.x*scale,ctr.y-r.yMax*scale,r.width*scale,r.height*scale);
            Vector2 Pixel(Vector3 v)=>new Vector2(ctr.x+scale*v.x,ctr.y-scale*v.z);
            Fill(frame,Solid(0x0b1e2b),12);
            if(p.Surveyed!=null){
                foreach(var strip in tourFloor==0?p.Surveyed.groundRuns:p.Surveyed.upperRuns){
                    var bar=Box(strip);bar.height+=.45f;Fill(bar,Solid(0x355365));
                }
                Fill(Box(p.Lobby),Gold);
            }else{
                Fill(Box(p.Bounds),Solid(0x233d4d));
                Fill(Box(p.Lobby),Soft);Fill(Box(p.Hall),Soft);
            }
            if(p.Lift){
                Fill(Box(p.Landing),Soft);
                Rect stairs=Box(p.Stairs),lift=Box(p.Elevator);
                Fill(stairs,tourLift?Muted:Gold);Fill(lift,tourLift?Gold:Muted);
                for(int i=1;i<7;i++)Fill(R(stairs.x,stairs.y+i*stairs.height/7,stairs.width,1),Ink);
                if(lift.width>=14)Txt(lift,"E",12,Ink,true,1);
            }
            for(int i=0;i<p.RoomCount(tourFloor);i++){
                var room=p.Rooms[i];
                Rect rect=Box(room.Bounds);
                bool chosen=tourRoom==i;
                var tint=chosen?Mint:rect.Contains(mouseUI)?White:Solid(0x608497);
                Fill(R(rect.x+1,rect.y+1,rect.width-2,rect.height-2),tint,2);
                Vector2 door=Pixel(room.Door);
                Fill(R(door.x-2,door.y-scale*.5f,4,scale),White);
                if(rect.width>=25&&rect.height>=15)
                    Txt(rect,(i+1).ToString(),12,Ink,true,1);
                if(Action(rect,p.Label(tourFloor,i))&&!TourJourney)
                    VisitRoom(p,tourFloor,i,tourLift);
            }
            if(neighborFloor==tourFloor)for(int i=0;i<neighborCount;i++){
                Vector2 dot=Pixel(neighbors[i].Position);
                bool selected=neighborHighlight==neighbors[i].Person.Id;
                float r=selected?4.5f:3;
                Fill(R(dot.x-r-1,dot.y-r-1,2*r+2,2*r+2),Ink,r+1);
                Fill(R(dot.x-r,dot.y-r,2*r,2*r),selected?Gold:White,r);
            }
            if(tourHasPerson){
                Vector2 pos=Pixel(tourPose.Position);
                Fill(R(pos.x-7,pos.y-7,14,14),Ink,7);
                Fill(R(pos.x-5,pos.y-5,10,10),Gold,5);
            }
        }

        float FloorTop=>CityBarVisible?22:100;
        void FloorSheet()
        {
            if(residentTab<0&&NeighborSheet())return;
            if(!tourHasPerson&&!ParisIndoor&&Button(R(23,68,206,38),eyeTour?"Return to floor plan":"Walk inside")){
                if(eyeTour)eyeTour=false;else StartEyeTour();
            }
            var plan=tourPlan;
            float x=W-373,y=FloorTop,u=x+21;
            bool browse=!TourJourney;
            var j=wingJourney;
            bool wings=plan.WingCount>1,linked=wingPose.Concourse;
            bool circuit=browse&&wings&&tourHasPerson;
            Card(R(x,y,351,circuit?677:648));
            if(wings){
                var current=queuedWing??j.EndPlan;
                if(browse){
                    if(Button(R(u+139,y+14,128,34),$"Wing {current.WingIndex+1} / {plan.WingCount}  →")){
                        var next=current.NextWing();
                        VisitRoom(next,next.TargetFloor,next.TargetRoom,Max(next.TargetFloor,j.EndFloor)>=2);
                        return;
                    }
                }else Txt(R(u+145,y+14,116,34),"Wing "+(plan.WingIndex+1),15,Gold,true,2);
            }
            Txt(R(u,y+11,268,36),browse?"Floor plan":tourVisit==IndoorVisit.Arrival?"Arriving":tourVisit==IndoorVisit.Departure?"Heading out":"In the building",23,White,true);
            if(Sym(R(x+296,y+14,36,36),24,"Back to map")){EndPreview();return;}
            string summary=linked?"Connecting passage   ·   Platform lifts":
                $"{plan.SourceWidth:0.#} × {plan.SourceDepth:0.#} m   ·   {plan.Floors} floor{(plan.Floors==1?"":"s")}   ·   "+plan.PlanLabel;
            Txt(R(u,y+47,310,25),summary,14,Muted);
            if(linked){
                PassageDiagram(R(u,y+83,309,211));
                Txt(R(u,y+306,309,34),$"Wing {j.StartPlan.WingIndex+1}   →   Wing {j.EndPlan.WingIndex+1}",18,White,true,1);
                Txt(R(u,y+342,309,27),j.EndRoom<0?"Street exit":j.EndPlan.Label(j.EndFloor,j.EndRoom),15,Muted,false,1);
            }else{
                FloorDiagram(R(u,y+83,309,211));
                int floor=tourFloor;
                if(browse&&floor>0&&Button(R(u,y+306,42,34),"−"))floor--;
                if(browse&&floor+1<plan.Floors&&Button(R(u+267,y+306,42,34),"+"))floor++;
                Txt(R(u+43,y+305,223,35),$"Floor {tourFloor+1}   /   {plan.Floors}",17,White,true,1);
                var levels=R(u,y+343,309,21);
                Fill(R(u,y+351,309,4),Soft,2);
                float t=plan.Floors>1?tourFloor/(float)(plan.Floors-1):0;
                Fill(R(u,y+351,309*t,4),Mint,2);
                Fill(R(u+t*297,y+347,12,12),Mint,6);
                if(browse&&plan.Floors>1&&Action(levels,"Select a floor"))
                    floor=RoundToInt((plan.Floors-1)*Clamp01((mouseUI.x-u-6)/297));
                if(floor!=tourFloor)VisitRoom(plan,floor,tourRoom,Max(floor,tourFloor)>=2);
            }
            string target=linked?"Concourse":plan.Label(tourFloor,tourRoom);
            if(queuedWing!=null)target=$"Next   ·   Wing {queuedWing.WingIndex+1}   /   Floor {queuedFloor+1}";
            Txt(R(u,y+372,310,32),target,20,Mint,true);
            string phase=tourPose.Phase switch{
                IndoorPhase.Concourse=>"Crossing",IndoorPhase.LiftWait=>"Elevator doors",IndoorPhase.LiftBoard=>"Boarding elevator",
                IndoorPhase.LiftRide=>"In elevator",IndoorPhase.LiftExit=>"Leaving elevator",
                IndoorPhase.Door=>"Doorway",IndoorPhase.Room=>"Inside",IndoorPhase.Stairs=>"On stairs",
                IndoorPhase.Entrance=>"Entrance",IndoorPhase.Corridor=>"Hallway",IndoorPhase.Lobby=>"Lobby",_=>"Landing"
            };
            string where=linked?"B1":(wings?"Wing "+(plan.WingIndex+1)+"   ·   ":"")+"Floor "+(tourPose.Floor+1);
            Txt(R(u,y+405,310,25),tourHasPerson||eyeTour?phase+"   ·   "+where:"Select a floor or a room to explore",14,Muted);
            bool vertical=j.Passage==null?Max(0,j.StartFloor)!=Max(0,j.EndFloor):Max(j.StartFloor,j.EndFloor)>0;
            if(linked){
                string destination=j.EndRoom<0?"Street exit":"Floor "+(j.EndFloor+1);
                Txt(R(u,y+443,309,37),"Next   ·   Wing "+(j.EndPlan.WingIndex+1)+"   ·   "+destination,15,Gold,true);
            }else if(vertical&&(tourHasPerson||eyeTour)){
                if(plan.Stairs.width>0){
                    if(Button(R(u,y+443,149,37),"Stairs",!tourLift)&&tourLift)ChangeVertical(false);
                }else Txt(R(u,y+443,149,37),"Lift access",15,Muted,true);
                if(Button(R(u+160,y+443,149,37),"Elevator",tourLift)&&!tourLift)ChangeVertical(true);
            }else Txt(R(u,y+443,310,37),eyeTour?"W / S to walk   ·   Right-drag to look":tourHasPerson?"Level access":"Building cutaway",15,White,true);
            if(tourHasPerson||eyeTour){
                Rect seek=R(u,y+490,309,24);
                Fill(R(u,y+500,309,5),Soft,3);
                Fill(R(u,y+500,309*tourProgress,5),Gold,3);
                Fill(R(u+297*tourProgress,y+496,12,12),Gold,6);
                if(Action(seek,"Scrub walkthrough")){
                    tourProgress=Clamp01((mouseUI.x-u-6)/297);tourRunning=false;
                    SampleTour(tourProgress);
                }
                bool running=tourRunning&&(browse||Pace>0);
                if(Button(R(u,y+523,149,41),running?"Pause":tourProgress>=1?"Replay":"Play",!running)){
                    if(tourProgress>=1)tourProgress=0;
                    tourRunning=!running;
                    if(!browse&&tourRunning&&rate==0)SetSpeed(1);
                }
                bool closeup=browse&&!ParisIndoor&&sim.TryCitizen(tourOwner,out var occupant)&&CanViewRoom(occupant,localTime);
                if(Button(R(u+160,y+523,149,41),browse?(closeup?"Room view":"Map view"):"Skip",!browse)){
                    if(browse)EndPreview(true);else CompleteIndoor();
                    return;
                }
            }else{
                if(PrimaryButton(R(u,y+523,309,41),"Find someone inside")){
                    int lot=plan.Lot;
                    VisitOccupant(lot,plan.WingIndex);
                    return;
                }
            }
            if(circuit){
                if(Button(R(u,y+574,309,36),wingsLeft>0?"End wing tour":"Walk all wings",wingsLeft==0)){
                    if(wingsLeft>0)wingsLeft=0;else StartCircuit();
                }
                y+=36;
            }else Fill(R(u,y+574,309,1),Line);
            string who=ParisIndoor?sim.Region.people[followPerson].Name:tourHasPerson&&sim.TryCitizen(tourOwner,out var person)?person.Name:null;
            Txt(R(u,y+580,309,24),who??"Select a room on the plan",14,White,true,1);
            Txt(R(u,y+606,309,22),"Q / E   Orbit      Scroll   Zoom      F2   Hide",13,Muted,false,1);
        }
    }
}
