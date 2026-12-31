using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Only the selected building has a floor model and an animated route.
        // The city schedule owns travel time. Previewing a different room is
        // deliberately independent of the resident's address and assignment.
        enum IndoorVisit { Browse, Arrival, Departure, Downstairs }
        FloorPlan tourPlan;
        WingJourney wingJourney;
        WingPose wingPose;
        FloorPlan queuedWing;
        int queuedFloor,queuedRoom,wingsLeft,circuitFloor,circuitRoom;
        bool queuedLift;
        IndoorPose tourPose;
        IndoorVisit tourVisit;
        int tourFloor,tourRoom,tourOwner;
        bool tourHasPerson,tourLift,tourBack,tourRunning,floorActive;
        float floorZoom,tourProgress,tourStart,tourFinish;
        bool TourJourney=>tourPlan!=null&&tourVisit!=IndoorVisit.Browse;
        bool ValidBuilding(int lot)
        {
            if((uint)lot>=Count)return false;
            ref var site=ref tiles[lot];
            return site.kind!=Kind.Parking&&site.build<=0&&site.kind>=Kind.Homes&&!IsLandmark(lot)&&!view.fair.Has(lot)&&
                (site.kind!=Kind.Park||Catalog.JobCapacity(site)>0)&&(!Zoned(site.kind)||site.level>0||site.mapped);
        }

        FloorPlan PlanAt(Citizen c,int lot,bool home)
        {
            int family=home&&c.Id>0&&sim.TryHousehold(c,out var h)?h.Id:0;
            var p=FloorPlan.Create(c,lot,tiles[lot],view.LotFacing(lot,tiles[lot]),view.heights[lot],home,family,tiles);
            return c.Id>0?p.Assigned(c,family):p;
        }

        bool eyeTour;
        void StartEyeTour(){
            if(tourPlan==null||tourHasPerson)return;
            eyeTour=true;SampleTour(0);tourRunning=true;
        }
        void StopTour()
        {
            eyeTour=false;tourPlan=queuedWing=null;wingJourney=null;wingPose=default;wingsLeft=0;tourRunning=false;
            if(floorActive)UpdateFloor(false);
            floorActive=false;floorZoom=0;neighborList=false;parisRoom=-1;
        }

        void SampleTour(float progress)
        {
            tourProgress=Clamp01(progress);
            wingPose=wingJourney.Sample(tourProgress);
            tourPlan=wingPose.Plan;tourPose=wingPose.Pose;
            bool end=wingJourney.EndFloor>=0&&tourPlan.WingIndex==wingJourney.EndPlan.WingIndex;
            tourFloor=Max(0,end?wingJourney.EndFloor:wingJourney.StartFloor);
            tourRoom=Max(0,end?wingJourney.EndRoom:wingJourney.StartRoom);
        }

        void PlayRoute(WingJourney journey,bool play=true)
        {
            wingJourney=journey;tourLift=journey.UseLift;tourRunning=play;
            SampleTour(play?0:1);
        }

        void ChangeVertical(bool lift)
        {
            var j=wingJourney;
            PlayRoute(j.StartFloor<0?WingJourney.Street(j.EndPlan,true,lift,j.EndFloor,j.EndRoom):
                j.EndFloor<0?WingJourney.Street(j.StartPlan,false,lift,j.StartFloor,j.StartRoom):
                WingJourney.Between(j.StartPlan,j.StartFloor,j.StartRoom,j.EndPlan,j.EndFloor,j.EndRoom,lift));
        }

        // Finish the current leg before walking to the next requested room.
        // A new request replaces just the queued stop, never the live position.
        void VisitRoom(FloorPlan p,int floor,int room,bool lift)
        {
            queuedWing=null;wingsLeft=0;
            if(!tourHasPerson){
                PlayRoute(eyeTour&&tourProgress>=1?WingJourney.Between(tourPlan,tourFloor,tourRoom,p,floor,room,lift):
                    WingJourney.Street(p,true,lift,floor,room),eyeTour);return;
            }
            if(tourProgress<1){
                queuedWing=p;queuedFloor=floor;queuedRoom=room;queuedLift=lift;tourRunning=true;
                return;
            }
            PlayRoute(WingJourney.Between(tourPlan,tourFloor,tourRoom,p,floor,room,lift));
        }

        void ContinueWings()
        {
            if(queuedWing!=null){
                VisitRoom(queuedWing,queuedFloor,queuedRoom,queuedLift);
            }else if(wingsLeft>0){
                wingsLeft--;
                var next=tourPlan.NextWing();
                int floor=wingsLeft==0?circuitFloor:next.TargetFloor;
                int room=wingsLeft==0?circuitRoom:next.TargetRoom;
                PlayRoute(WingJourney.Between(tourPlan,tourFloor,tourRoom,next,floor,room,Max(tourFloor,floor)>=2));
            }
        }

        void StartCircuit()
        {
            queuedWing=null;wingsLeft=wingJourney.EndPlan.WingCount;
            circuitFloor=wingJourney.EndFloor;circuitRoom=wingJourney.EndRoom;
            if(tourProgress>=1)ContinueWings();
            else tourRunning=true;
        }

        bool BeginTour(Citizen c,int lot,bool home,IndoorVisit visit,bool back=false)
        {
            if((uint)lot>=Count)return false;
            lot=Footprint.Owner(tiles,lot);
            if(!ValidBuilding(lot))return false;
            tourPlan=PlanAt(c,lot,home);
            tourHasPerson=c.Id>0;tourOwner=c.Id;tourVisit=visit;tourBack=back;
            roomRequested=false;explainMood=false;noticeEnd=0;
            if(tourHasPerson){
                personId=roomOwner=c.Id;
                if(panel!=Panel.Person)Open(Panel.Person);
            }
            if(roomActive){UpdateRoom(false);roomActive=false;}
            if(cabinActive){UpdateCabin(false);cabinActive=false;}
            wingsLeft=0;queuedWing=null;
            if(visit==IndoorVisit.Downstairs){
                var shop=PlanAt(c,lot,false);
                var a=back?shop:tourPlan;var b=back?tourPlan:shop;
                PlayRoute(WingJourney.Between(a,a.TargetFloor,a.TargetRoom,b,b.TargetFloor,b.TargetRoom,
                    Max(a.TargetFloor,b.TargetFloor)>=2));
            }else PlayRoute(WingJourney.Street(tourPlan,visit!=IndoorVisit.Departure,tourPlan.TargetFloor>=2),
                visit!=IndoorVisit.Browse||tourHasPerson);
            if(visit!=IndoorVisit.Browse)fastDays=false;
            return true;
        }

        void OpenPlan()
        {
            if(tourPlan!=null){EndPreview();return;}
            if(panel==Panel.Inspect&&ValidBuilding(selected)){
                BeginTour(default,selected,tiles[selected].kind==Kind.Homes,IndoorVisit.Browse);
            }else if(panel==Panel.Person&&sim.TryCitizen(personId,out var c)&&!BetweenStops(c)&&!LeisureVisit(c)){
                int lot=c.Destination(localTime);
                bool home=lot==c.Home&&!(c.Work==c.Home&&c.Working((int)(localTime*60)));
                BeginTour(c,lot,home,IndoorVisit.Browse);
            }
        }

        // Use a scheduled resident or worker. This search runs only when
        // requested, and never constructs plans for an entire population.
        void VisitOccupant(int address=-1,int wing=-1)
        {
            Citizen choice=default;
            int slot=-1,score=-1,checks=0,single=-1;
            for(int i=0;sim.TryScheduled(i,out var c,out int member);i++){
                int lot=c.Destination(localTime);
                if((uint)lot>=Count||lot==single||address>=0&&lot!=address)continue;
                ref var t=ref tiles[lot];
                if(address<0&&!t.mapped&&t.layout==0&&t.wings.Count<2&&t.wings.site.Units==0)continue;
                if(!ValidBuilding(lot)||BetweenStops(c)||LeisureVisit(c))continue;
                bool atHome=lot==c.Home&&!(c.Work==c.Home&&c.Working((int)(localTime*60)));
                var p=PlanAt(c,lot,atHome);
                if(address<0&&p.WingCount<2){
                    single=lot;
                    if(++checks>=128)break;
                    continue;
                }
                int value=address>=0?(p.WingIndex==wing?10:1):
                    (p.WingCount>=3?4:0)+(p.WingIndex>0?2:0)+(p.TargetFloor>=2?1:0);
                if(value>score){score=value;choice=c;slot=member;}
                if(value>=(address>=0?10:7)||++checks>=128)break;
            }
            if(slot<0){Notify(address>=0?"No one is inside right now":"No occupied wings found. Try Crossbay.");return;}
            StopTour();ShowPerson(choice.Home,slot);OpenPlan();
            if(address<0&&tourPlan!=null){
                // Start at the occupant's room. Complete the circuit back
                // to their address unless their next real trip starts first.
                SampleTour(1);StartCircuit();
            }
        }

        void EndPreview(bool closeup=false)
        {
            if(ParisIndoor){StopTour();return;}
            int lot=tourPlan?.Lot??-1;
            StopTour();
            roomRequested=closeup&&panel==Panel.Person&&sim.TryCitizen(personId,out var c)&&CanViewRoom(c,localTime);
            if(!roomRequested&&lot>=0)GoToLot(lot,165);
        }

        // Let an occupant cover the indoor part of their trip before the
        // street departure. Both clocks end at the first scheduled sidewalk
        // instant, including the first trip after a manual departure jump.
        bool LeaveBuilding(Citizen c,bool back,bool shortcut)
        {
            if(c.Commute<=0||c.Daytime<0)return false;
            int depart=back?c.RoadDeparture:c.RoadArrival-c.Outbound;
            if(!shortcut&&back&&c.EndMinute==1440&&localTime>=23)depart=1440;
            bool internalTrip=c.Daytime==c.Home;
            int lot=back?c.Daytime:c.Home;
            if(!BeginTour(c,lot,!back||internalTrip,internalTrip?IndoorVisit.Downstairs:IndoorVisit.Departure,back))return false;
            if(shortcut){localTime=Max(0,depart-(internalTrip?0:1))/60f;SetSpeed(1);}
            tourStart=localTime;
            tourFinish=(internalTrip?(back?c.EndMinute+c.ReturnTime:c.StartMinute):depart)/60f;
            tourFinish=Max(tourStart,tourFinish);
            return true;
        }

        void PrepareDeparture(float beforeClock)
        {
            if((!roomRequested&&!(tourPlan!=null&&tourHasPerson))||TourJourney||Pace==0||panel!=Panel.Person||
               !sim.TryCitizen(personId,out var c)||c.Commute<=0||c.Daytime<0)return;
            float minute=localTime*60;
            float previous=beforeClock<=localTime?beforeClock*60:0;
            bool back=previous>=c.StartMinute&&previous<c.EndMinute||c.RoadDeparture==0&&minute<.35f;
            int departure=back?(previous>=1380?c.EndMinute:c.RoadDeparture):c.RoadArrival-c.Outbound;
            float lead=c.Daytime==c.Home?0:1;
            if(minute>=departure-lead&&previous<departure+.35f&&minute<departure+(back?c.ReturnTime:c.Outbound)){
                if(previous<departure&&minute>departure)localTime=departure/60f;
                LeaveBuilding(c,back,false);
            }
        }

        void CompleteIndoor()
        {
            if(tourPlan==null)return;
            tourRunning=false;SampleTour(1);
            if(tourVisit==IndoorVisit.Browse){ContinueWings();return;}
            bool street=tourVisit==IndoorVisit.Departure;
            bool back=tourBack;
            if(tourVisit==IndoorVisit.Downstairs||street)localTime=tourFinish+.002f/60;
            if(localTime>=24){localTime-=24;AdvanceCityDay();}
            if(!tourHasPerson||!sim.TryCitizen(tourOwner,out var c)){StopTour();return;}
            if(street){
                StopTour();
                int old=rate;
                StartFollowing(c,back);
                SetSpeed(old);
            }else if(CanViewRoom(c,localTime))EndPreview(true);
            else tourVisit=IndoorVisit.Browse;
        }

        bool TickIndoor(float dt)
        {
            if(tourPlan==null)return false;
            if(ParisIndoor?!StillInRoom():tourHasPerson?(panel!=Panel.Person||personId!=tourOwner||!sim.TryCitizen(tourOwner,out _)):
                 (panel!=Panel.Inspect||selected!=tourPlan.Lot)){
                StopTour();return false;
            }
            if(eyeTour&&(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.S))){
                tourRunning=false;
                SampleTour(tourProgress+(Input.GetKey(KeyCode.W)?1:-1)*dt/Max(1.2f,wingJourney.Duration));
            }
            if(tourRunning&&(!TourJourney||Pace>0)){
                float seconds=Clamp(wingJourney.Duration,1.2f,36);
                tourProgress=Min(1,tourProgress+dt*(TourJourney?Pace:1)/seconds);
                if(tourVisit==IndoorVisit.Departure||tourVisit==IndoorVisit.Downstairs)
                    localTime=Lerp(tourStart,tourFinish,tourProgress);
                SampleTour(tourProgress);
                if(tourProgress>=1)CompleteIndoor();
            }
            if(tourPlan==null)return false;
            if(!ParisIndoor&&tourHasPerson&&tourVisit==IndoorVisit.Browse&&sim.TryCitizen(tourOwner,out var c)&&
                (c.OutingTrip(localTime,out _,out int to,out _)||
                 c.Trip(localTime,out _,out to,out _)&&c.Home!=c.Daytime)){
                StopTour();StartFollowing(c,to==c.Home);return false;
            }
            floorActive=UpdateFloor(true,insideOrbit,floorZoom);
            floorZoom=insideOrbit=0;
            if(floorActive){cam.cullingMask=0;UpdateSound();}
            return floorActive;
        }
    }
}
