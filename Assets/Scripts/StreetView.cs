using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
namespace Haven
{
    public sealed partial class Mayor
    {
        StreetActor subject,pressed,pointed;
        SurfaceHit pressedSurface;
        bool following,subjectVisible;
        Vector3 streetGoal;
        int pressedLot=-1,streetCycle;
        bool CanInspect=>tool==0&&!Editing&&panel!=Panel.Rail&&panel!=Panel.Buses&&panel!=Panel.Metro&&panel!=Panel.Housing&&panel!=Panel.Layers&&!hideUI&&!frozen;

        void PickStreet(Vector3 screen)
        {
            var ray=cam.ScreenPointToRay(screen);
            traffic.Street.Pick(ray,out pressed,out float depth);
            // A press can become a pan. Keep the selected part pinned until
            // a click actually completes, even when several share one lot.
            var selection=view.lastSurfaceHit;
            pressedLot=view.PickSurface(ray,Under(screen,false),ref pressed,depth,roads:true);
            pressedSurface=view.lastSurfaceHit;
            view.lastSurfaceHit=selection;
            if(pressed.Kind!=StreetKind.None&&pressedLot<0)pressedLot=pressed.Tile;
        }

        void ReleaseStreet()
        {
            view.lastSurfaceHit=pressedSurface;
            if(ComparingJobs){if(pressedLot>=0)SelectJobEnd(pressedLot);}
            else if(pressed.Kind!=StreetKind.None)Meet(pressed);
            else if(pressedLot>=0)StreetCard(pressedLot);
            pressed=default;pressedLot=-1;
        }

        void InspectLot(int id)
        {
            LeaveResponse();
            ExitDetail();EndHousingLayer();following=false;vessel=-1;
            id=Footprint.Owner(tiles,id);StartDesk(id);
            if(Catalog.ForSale(tiles[id])){Watch(id,focusSite:false);return;}
            panel=Panel.Inspect;selected=id;previewSlip=-1;signalEditor=junctionFacts=editTurns=editingLinks=false;
            if(tiles[id].kind==Kind.Parking){parkDeck=tiles[id].decks-1;panel=Panel.Parking;}
            rosterPage=0;rosterJobs=tiles[id].kind!=Kind.Homes;
            hover=anchor=-1;Preview();
        }

        void Meet(StreetActor a)
        {
            if(a.Kind==StreetKind.Boat){vessel=a.Key-1;FollowVessel();return;}
            if(panel!=Panel.Street)Open(Panel.Street);
            explainMood=false;vessel=-1;subject=a;following=false;subjectVisible=true;noticeEnd=0;
            personId=a.Id;personLot=a.Home;personSlot=a.Slot;workerProfile=false;
        }

        static float Approach(StreetActor a)=>Atan2(-a.Forward.x,-a.Forward.z)*Rad2Deg+(a.Person?-14:-22);

        bool LiveRide(Citizen c,out Ticket ticket)
        {
            ticket=default;
            return c.Trip(localTime,out _,out var dest,out _)&&passengers.FindAt(c,dest==c.Home,localTime*60,out ticket);
        }

        string ActivityAt(Citizen c)
        {
            if(c.RegionalJob>0&&sim.Region is ParisRegion g&&g.bookings[c.RegionalJob-1].count>0){
                var r=g.people[g.Rider(c.RegionalJob-1)];
                float when=ParisRegion.Today(r,ParisTime);
                return when<r.leave||when>=r.finish?"At home":when<r.arrive?"Going to work":when<r.back?"At work":"Heading home";
            }
            var scheduled=c;c=c.ForTrip(localTime);
            if(c.Travel==TravelMode.Car && c.Trip(localTime,out _,out var to,out _)){
                bool returning=to==c.Home;
                var origin=traffic.Parking.Stay(c.Id,!returning);
                var dest=traffic.Parking.Stay(c.Id,returning);
                float now=localTime*60;
                if(origin!=null && !origin.Missed && now<origin.Clear)return ParkingActivity(origin.Phase(now,false));
                if(dest!=null && now>=dest.Enter)return ParkingActivity(dest.Phase(now,true));
            }
            if(CityPlaces.Dining(c,localTime,tiles))return "Eating at McDonald’s";
            if(!LiveRide(c,out var ticket))return scheduled.Activity(localTime);
            if(StreetTime && subject.Id==c.Id && subject.AtEntrance)return "At the entrance";
            return ticket.Phase(localTime*60) switch {
                RidePhase.ToStop=>"Walking to stop",
                RidePhase.Transfer=>"Walk to "+LineCode(ticket.network),
                RidePhase.Waiting=>"Waiting for "+LineCode(ticket.network),
                RidePhase.Boarding=>"Boarding",
                RidePhase.Riding=>"Riding "+LineCode(ticket.network),
                RidePhase.Alighting=>"Getting off",
                RidePhase.LastWalk=>"Walking from stop",
                _=>scheduled.Activity(localTime)
            };
        }

        float FollowSeconds()
        {
            if(subject.Kind==StreetKind.Bus)return 3.2f;
            if(subject.Kind==StreetKind.Driver && subject.Parking==ParkingPhase.None && !subject.AtEntrance)
                return StreetClock;
            if(subject.SeatNumber>0&&sim.TravelerAt(subject.Home,subject.Slot,out var c)&&LiveRide(c,out var t)){
                float minute=localTime*60;
                if(minute>=t.enter-.11f&&minute<t.aboard+.04f||minute>=t.arrive-.13f&&minute<t.clear+.04f)
                    return 1.7f;
                if(minute>=t.aboard&&minute<t.exit)return 3.5f;
                if(subject.Phase==RidePhase.Waiting)return 3f;
            }
            if(subject.AtEntrance)return 4f;
            return subject.Speed>.004f ? Clamp(TargetSpeed(subject)/subject.Speed,.35f,3.2f) : 2.3f;
        }

        void MeetBusRider(int network)
        {
            for(int i=0;i<passengers.Count;i++){
                var t=passengers.Get(i);
                if(t.network==network&&t.seat>=0){ShowPerson(t.home,t.member);return;}
            }
            Notify("No regular riders on this line");
        }

        bool WatchLine(int network,bool transfer=false)
        {
            passengers.Plan(FastRouteRevision);
            // Find the next actual boarding on this line, including riders
            // going home. Do not wind the city clock back for a replay.
            int best=-1;
            float wait=float.MaxValue;
            for(int i=0;i<passengers.Count;i++){
                var t=passengers.Get(i);
                if(t.seat<0||(transfer?(!t.more||t.leg!=0):t.network!=network))continue;
                float delay=t.enter-localTime*60;
                if(delay<0&&t.id>=CitySim.GuestBase)continue;
                if(delay<0)delay+=1440;
                if(transfer){
                    // Prefer a complete three-service ride where available.
                    var next=passengers.Get(i+1);
                    if(!next.more)delay+=4320;
                    if(ServiceId.Mode(t.network)==ServiceId.Mode(next.network))delay+=1440;
                }
                if(delay>=wait)continue;
                if(!sim.TravelerAt(t.home,t.member,out var current)||current.Id!=t.id||
                    !traffic.AtTime(current,t.enter/60,FastRouteRevision,out _))continue;
                best=i;wait=delay;
            }
            if(best>=0){
                var t=passengers.Get(best);
                if(sim.TravelerAt(t.home,t.member,out var c)&&c.Id==t.id){
                    if(t.id>=CitySim.GuestBase){
                        SkipEvent(0,Max(localTime*60,t.enter-.1f));
                        return StartFollowing(c,t.back);
                    }
                    return FollowRoutine(c,t.back,true,t.leg);
                }
            }
            Notify(transfer?"No booked transfers yet. Connect two lines near a busy stop.":"No scheduled riders on this line yet");return false;
        }

        void WatchBoarding(Citizen c)
        {
            Ticket next=default;
            float wait=float.MaxValue;
            for(int dir=0;dir<2;dir++)
            for(int i=0;i<c.LegCount;i++){
                if(!passengers.Find(c,dir==1,out var t,i))continue;
                float delay=t.enter-localTime*60;
                if(delay<0)delay+=1440;
                if(delay<wait){wait=delay;next=t;}
            }
            if(wait==float.MaxValue)Notify("No seats booked today");
            else FollowRoutine(c,next.back,true,next.leg);
        }

        bool FollowRoutine(Citizen c,bool back,bool boarding=false,int leg=0)
        {
            passengers.Plan(FastRouteRevision);
            if(!sim.TryCitizen(c.Id,out c)||c.Commute<=0)return false;
            bool underway=c.Trip(localTime,out _,out var to,out _)&&(to==c.Home)==back;
            int departure=back?c.RoadDeparture:c.RoadArrival-c.Outbound;
            if(boarding?passengers.Find(c,back,out var run,leg)&&localTime*60>run.enter:
                !underway&&localTime*60>=departure+(back?c.ReturnTime:c.Outbound)){
                AdvanceCityDay();localTime=0;underway=false;
                if(!sim.TryCitizen(c.Id,out c)||c.Commute<=0){
                    Notify("This schedule changed overnight");return false;
                }
                departure=back?c.RoadDeparture:c.RoadArrival-c.Outbound;
            }
            fastDays=false;
            if(boarding){
                if(!passengers.Find(c,back,out var t,leg)){Notify("No departure for this trip");return false;}
                localTime=Max(localTime,Max(t.queue,t.enter-.18f)/60);
            }
            else if((!underway||c.Daytime==c.Home)&&LeaveBuilding(c,back,true))return true;
            else if(!underway)localTime=(departure+Min(.6f,(back?c.ReturnTime:c.Outbound)*.035f))/60f;
            return StartFollowing(c,back);
        }

        bool StartFollowing(Citizen c,bool back)
        {
            StopTour();roomRequested=false;
            passengers.Dispatch(localTime*60,FastRouteRevision);
            if(!traffic.AtTime(c,localTime,FastRouteRevision,out var start)){
                SetSpeed(0);GoToLot(back?c.Home:c.Destination(localTime),190);
                Notify("No continuous street route to this address");return false;
            }
            Meet(start);FollowStreet();SetSpeed(1);
            if(start.Parking!=ParkingPhase.None || start.Phase>=RidePhase.Waiting&&start.Phase<=RidePhase.Alighting){
                focus=goal;angle=goalAngle;tilt=goalTilt;distance=goalDistance;PlaceCamera();
            }
            return true;
        }

        bool TransitCamera()
        {
            if(subject.Phase<RidePhase.Waiting||subject.Phase>RidePhase.Alighting||
                !sim.TravelerAt(subject.Home,subject.Slot,out var person)||!LiveRide(person,out var t))return false;
            bool seated=subject.Phase==RidePhase.Riding;
            var pose=passengers.Pose(t,subject.Phase==RidePhase.Waiting?t.aboard:localTime*60);
            var side=pose.door-pose.center;
            side-=pose.forward*Vector3.Dot(side,pose.forward);
            side.y=0;side.Normalize();
            if(!seated&&passengers.Landing(t,subject.Phase==RidePhase.Alighting,out var landing)){
                // Sight along the open aisle, below the canopy. A broadside
                // camera sits behind the lift, the signs and the roof ribs.
                var aim=subject.Center-landing.PlatformEye(subject.Center);
                goalAngle=angle+DeltaAngle(angle,Atan2(aim.x,aim.z)*Rad2Deg);
                goalDistance=aim.magnitude;
                goalTilt=Asin(-aim.y/goalDistance)*Rad2Deg;
                return true;
            }
            bool bus=subject.Network<Passengers.M;
            // Look along the sidewalk from just ahead of the bus. A broadside
            // view through the shelter puts its roof directly over the rider.
            float offset=seated?38:bus?-65*(buses.measured?.side??1):subject.Network>=Passengers.R?-39:20;
            goalAngle=angle+DeltaAngle(angle,Atan2(-side.x,-side.z)*Rad2Deg+offset);
            goalTilt=seated?31:bus?16:subject.Network>=Passengers.R?17:26;
            goalDistance=seated?(bus?21:35):bus?7.75f:10.5f;
            return true;
        }

        // Start on the clear side of the pavement when traffic occupies
        // the usual camera position. Do this once so passing cars don't
        // keep swinging the camera back and forth during a walk.
        float InitialApproach(StreetActor target){
            float first=Approach(target);
            if(!target.Person)return first;
            var index=traffic.Street;
            bool ClearSight(float yaw){
                var ray=new Ray(target.Center,Quaternion.Euler(goalTilt,yaw,0)*Vector3.back);
                for(int i=0;i<index.Count;i++){
                    ref var actor=ref index.Items[i];
                    if(!actor.Vehicle && actor.Kind!=StreetKind.Bus)continue;
                    if((actor.Position-target.Position).sqrMagnitude>169)continue;
                    if(actor.Hit(ray,.69f,out float depth)&&depth<goalDistance+.3f)return false;
                }
                return true;
            }
            if(ClearSight(first))return first;
            if(ClearSight(first+28))return first+28;
            if(ClearSight(first-20))return first-20;
            if(ClearSight(first+48))return first+48;
            if(ClearSight(first+180))return first+180;
            if(ClearSight(first+208))return first+208;
            return first;
        }

        void FollowAmbulance(Citizen patient){
            if(traffic.AtTime(patient,localTime,FastRouteRevision,out var a)&&a.Ambulance){
                Close();Meet(a);FollowStreet();
            }else if(patient.ClinicLot>=0){
                Close();GoToLot(patient.ClinicLot,60);InspectLot(patient.ClinicLot);OpenCare(1,patient.Id);
            }
        }

        bool framedCrew,framedLadder;
        int framedAmbulance;
        bool FollowMedics(){
            if(!subject.Ambulance||subject.Id<=0||!sim.TryCitizen(subject.Id,out var c)||
                !traffic.MedicalStop(c,localTime*60,out var unit)){
                if(framedAmbulance!=0){framedAmbulance=0;goalDistance=13;goalTilt=18;}
                return false;
            }
            if(framedAmbulance==unit.VisitLot+1)return true;
            framedAmbulance=unit.VisitLot+1;
            goal=streetGoal=unit.Position-unit.Forward*2+Vector3.Cross(Vector3.up,unit.Forward)*2.3f+Vector3.up*1.14f;
            goalDistance=16;goalTilt=localTime*60<c.Visit.AtBay?30:22;
            goalAngle=angle+DeltaAngle(angle,Heading(unit.Forward)+(localTime*60<c.Visit.AtBay?74:54));
            return true;
        }

        bool FollowFireCrew(){
            var call=wallet.civic;
            if(!subject.FireRun||call.order.id!=subject.orderId||!traffic.EngineOnSite(out var engine)){
                if(framedCrew){goalDistance=12;goalTilt=18;framedCrew=false;}
                return false;
            }
            var rescue=call.rescue;
            float seconds=rescue.Seconds(localTime*60);
            if(rescue.Today(wallet.Day)&&rescue.arrival>0&&seconds>=17&&seconds<81){
                if(!framedLadder){
                    RescuePoints(rescue.home,out var foot,out var sill,out var along,out _);
                    goal=streetGoal=Vector3.Lerp(foot,sill,.61f)+Vector3.up*1.14f;
                    goalAngle=angle+DeltaAngle(angle,Heading(along)+51);
                    goalTilt=11;goalDistance=Max(12,1.62f*sill.y);
                    framedLadder=true;framedCrew=false;
                }
                return true;
            }
            framedLadder=false;
            if(framedCrew)return true;
            // Start on the open side of the cab. Pull back as the hose pays out,
            // then leave the player free to orbit and zoom during suppression.
            float reveal=SmoothStep(0,1,(call.CrewSeconds(localTime*60)-2.9f)/4.8f);
            var roof=FirePoint(engine.callDestination,out _);
            var cab=engine.Position+Vector3.Cross(Vector3.up,engine.Forward)*1.8f+engine.Forward+Vector3.up*1.15f;
            goal=streetGoal=Vector3.Lerp(cab,Vector3.Lerp(engine.Position,roof,.51f)+Vector3.up,reveal);
            goalDistance=Lerp(9,Clamp(23+roof.y*.75f,26,100),reveal);
            goalTilt=Lerp(13,19,reveal);
            float heading=Atan2(engine.Forward.x,engine.Forward.z)*Rad2Deg;
            goalAngle=angle+DeltaAngle(angle,heading+Lerp(-38,36,reveal));
            framedCrew=reveal>=1;
            return true;
        }

        void FollowStreet()
        {
            following=true;
            if(subject.Id>0||subject.Through)fastDays=false;
            framedCrew=framedLadder=false;framedAmbulance=0;
            if(FollowFireCrew()||FollowMedics())return;
            goal=streetGoal=subject.Center;
            if(subject.Parking!=ParkingPhase.None){ParkingCamera();return;}
            if(TransitCamera())return;
            goalTilt=subject.Person?13:18;
            goalDistance=subject.Person?5.65f:subject.Kind==StreetKind.Bus?23:12;
            goalAngle=angle+DeltaAngle(angle,InitialApproach(subject));
        }

        void UpdateStreetCamera(float dt)
        {
            if(panel!=Panel.Street){following=false;return;}
            if(subject.Kind==StreetKind.Parked){
                subjectVisible=subject.Bay>0?ParkedVisit(subject)!=null:tiles[subject.Tile].kind==Kind.Homes||tiles[subject.Tile].kind==Kind.Road;
                return;
            }
            // The street index belongs to the previously drawn frame. After a
            // departure jump that frame can be hours old. Use the latched
            // subject until the current frame's Tick refreshes the index.
            if(!subjectVisible||goal!=streetGoal)following=false;
            if(!following||FollowFireCrew()||FollowMedics())return;
            goal=streetGoal=subject.Center;
            if(subject.Parking!=ParkingPhase.None || subject.Phase>=RidePhase.Waiting&&subject.Phase<=RidePhase.Alighting)return;
            if(!orbit&&!Input.GetKey(KeyCode.Q)&&!Input.GetKey(KeyCode.E)){
                float wanted=Approach(subject);
                if(Abs(DeltaAngle(goalAngle,wanted))>38)
                    goalAngle=MoveTowardsAngle(goalAngle,wanted,dt*135);
            }
        }

        // Pick a real member of the visible fleet near the current neighborhood.
        // Favor straight streets and a clear view along the sidewalk.
        bool StreetTour(StreetKind kind)
        {
            var index=traffic.Street;
            float best=float.MaxValue;int at=-1;
            for(int i=0;i<index.Count;i++){
                ref var a=ref index.Items[i];
                if(a.Through||a.Kind!=kind||a.Id==0&&a.Kind!=StreetKind.Bus)continue;
                if(a.Key==subject.Key&&a.Kind==subject.Kind&&panel==Panel.Street)continue;
                int x=a.Tile%N,z=a.Tile/N;
                int mask=Streets.Links(tiles,x,z);
                float penalty=mask==5||mask==10?0:46;
                // Street life should find someone already in motion. A
                // rider waiting on the platform remains manually selectable.
                if(kind==StreetKind.Walker){
                    if(a.Speed<.03f)penalty+=10000;
                    // Prefer a clear stretch of sidewalk to a crossing or
                    // a bus stop. Vehicles may still be streaming in here.
                    float curb=mask==5?Abs(a.Position.x-x*Size):Abs(a.Position.z-z*Size);
                    if(curb<4 || a.Phase==RidePhase.Waiting)penalty+=90;
                }
                if(kind==StreetKind.Driver&&a.Speed<.1f)penalty+=28;
                if(kind==StreetKind.Driver&&a.Style==6)penalty+=145;
                Vector3 look=a.Center+a.Forward*(a.Person?8:14);
                int u=RoundToInt(look.x/Size),v=RoundToInt(look.z/Size);
                if(Inside(u,v)&&view.heights[Index(u,v)]>4)penalty+=180;
                float rank=(a.Position-focus).magnitude+penalty;
                if(rank>=best)continue;
                best=rank;at=i;
            }
            if(at>=0)Meet(index.Items[at]);
            else if(traffic.NearestTrip(kind,focus,panel==Panel.Street?subject.Key:-1,out var other))Meet(other);
            else return false;
            FollowStreet();return true;
        }
        void StreetTour()
        {
            if(!StreetTour((streetCycle++&1)==0?StreetKind.Walker:StreetKind.Driver)
                &&!StreetTour(StreetKind.Walker)&&!StreetTour(StreetKind.Driver)&&!StreetTour(StreetKind.Bus))
                Notify("No trips in view   /   P to follow a resident’s next trip");
        }

        void StreetButton()
        {
            if(ChooseType||panel==Panel.Layers)return;
            var r=R(22,H-245,176,44);
            Card(R(22,r.y,176,88));
            SelectionMark(R(26,r.y+4,168,36),panel==Panel.Street);
            Fill(R(37,r.y+44,146,1),Line);
            Icon(19,46,r.y+22,19,Muted);
            Txt(R(63,r.y,81,45),"Street life",14,White,true);
            Txt(R(158,r.y+10,25,25),"L",12,Muted,true,1);
            if(Action(r,"L   Meet a traveler     ·     Shift + L   Watch traffic")){
                if(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift))WatchJunction();
                else StreetTour();
            }
        }

        void StreetLabel()
        {
            if(!CanInspect||Event.current.type!=EventType.Repaint)return;
            bool pinned=panel==Panel.Street&&subjectVisible;
            StreetActor a=pinned?subject:pointed;
            if(a.Kind==StreetKind.None||moving||orbit||dragged&&anchor>=0)return;
            var top=a.Position+Vector3.up*a.Height;
            if(!a.Person){
                float extra=a.Kind==StreetKind.Bus?5.3f:a.Model>=6?2.7f:2.28f;
                float dot=Vector3.Dot(a.Forward,cam.transform.up);
                top+=a.Forward*(Sign(dot)*extra);
            }
            Vector3 screen=cam.WorldToScreenPoint(top);
            if(screen.z<0)return;
            float x=screen.x/scale,y=(Screen.height-screen.y)/scale-14;
            if(x<42||x>W-42||y<120||y>H-91||panel!=Panel.None&&x>W-422)return;
            string caption=a.Caption;
            var color=Mint;
            if(a.Id>0&&sim.TravelerAt(a.Home,a.Slot,out var c)&&c.Id==a.Id){
                if(a.TaxiEmpty)caption="Taxi "+a.TaxiNumber+"   ·   Pickup";
                else if(a.Id>=CitySim.GuestBase)caption=c.Name+"   ·   Visitor";
                else{caption=c.Name+"   ·   "+c.Happiness+"%";color=MoodColor(c.Happiness);}
            }
            float w=Clamp(caption.Length*7.3f+28,92,248);
            // Keep the nameplate just beside close-up pedestrians so a second
            // person walking directly behind the first one remains visible.
            float stem=x;
            if(a.Person&&screen.z<13)x=Clamp(x-w*.5f-15,w*.5f+8,W-w*.5f-8);
            Fill(R(x-w/2,y-31,w,30),Ink,10);
            Fill(R(x-w/2+10,y-19,7,7),color,4);
            Txt(R(x-w/2+13,y-31,w-15,30),caption,13,White,true,1);
            if(stem>x+w*.5f)Fill(R(x+w*.5f,y-16,stem-x-w*.5f,2),color);
            Fill(R(stem-1,y-(stem==x?1:16),2,stem==x?10:25),color);Fill(R(stem-3,y+6,6,6),color,3);
        }

        static Color32 MoodColor(int mood)=>mood<45?Rose:mood<65?Gold:Mint;
        static string MoodName(int mood)=>mood<35?"Unhappy":mood<55?"Struggling":mood<65?"Okay":mood<80?"Happy":"Thriving";

        void Portrait(float x,float y,float size,int style,int id=0)
        {
            if(Event.current.type!=EventType.Repaint)return;
            Fill(R(x,y,size,size),Solid(0x355668),11);
            GUI.DrawTexture(R(x,y,size,size),cards.StreetIcon(style,false,id),ScaleMode.ScaleToFit,true);
        }

        string VisitorCity(int gateway){
            string[] origins={"Port Azure","New Haven","Delta Reach"};
            int start=gateway%origins.Length;
            return origins[start]==city?origins[(start+1)%origins.Length]:origins[start];
        }

        void StreetPanel(float x,float y)
        {
            StreetActor a=subject;
            bool bus=a.Kind==StreetKind.Bus,parked=a.Kind==StreetKind.Parked;
            Card(R(x,y,351,a.Id>=CitySim.GuestBase?457:a.Through?315:bus?394:parked?284:575));
            Icon(bus?33:parked?1:19,x+33,y+31,24,Mint);
            string title=a.Id>=CitySim.GuestBase?"Regional visitor":a.Through?a.Caption:a.Taxi?"Taxi "+a.TaxiNumber+(a.TaxiEmpty?"   /   Pickup":"   /   Rider"):bus?"City bus   /   "+(a.Line+1):parked?"Parked car":a.Person?a.Caption:(a.Style==6?"Passenger":"Driver")+"   /   "+a.Caption;
            Txt(R(x+54,y+13,237,36),title,19,White,true);
            if(Sym(R(x+299,y+13,38,38),24,"Close")){Close();return;}
            Fill(R(x+21,y+61,309,1),Line);x+=22;y+=76;
            void Row(string key,string value,Color? col=null){
                Txt(R(x,y,136,24),key,14,Muted);Txt(R(x+101,y,205,24),value,14,col??White,true,2);y+=29;
            }
            void Meter(string label,int val){
                var color=MoodColor(val);
                Txt(R(x,y,111,24),label,14,Muted);
                Fill(R(x+96,y+9,157,6),Soft,4);
                if(val>0)Fill(R(x+96,y+9,val*1.57f,6),color,4);
                Txt(R(x+255,y,51,24),val+"%",13,color,true,2);y+=26;
            }
            if(a.Id>=CitySim.GuestBase){
                if(!sim.Traveler(a.Id,out var guest)){Row("Status","Left the city");return;}
                var visitPlan=guest.match;
                var now=localTime*60;
                bool train=visitPlan.mode==TravelMode.Train;
                string origin=VisitorCity(guest.Home);
                Portrait(x,y,58,StreetActor.Look(guest),guest.Id);
                Txt(R(x+71,y,232,28),guest.Name,17,White,true);
                Txt(R(x+71,y+29,232,23),"From "+origin,14,Muted);
                y+=70;
                var show=sim.EventAt(visitPlan.lot);
                string venue=Catalog.Choice(Kind.Park,visitPlan.design);
                if(show!=null)Row(venue,(show.design<=6?"Seat ":"Ticket ")+(show.Seat(guest.Id)+1));
                Row("Journey",train?"Regional train   R"+visitPlan.line:"Intercity drive");
                Row("In city",ClockText(visitPlan.Depart)+" – "+ClockText(visitPlan.Return));
                Row("At venue",ClockText(visitPlan.arrive)+" – "+ClockText(visitPlan.leave));
                var stay=traffic.Parking.Stay(guest.Id,false);
                if(train&&passengers.Find(guest.ForMatch(),now>=visitPlan.leave,out var guestTicket))
                    Row("Reservation","Train "+(guestTicket.vehicle+1)+"   ·   Seat "+(guestTicket.seat+1));
                else if(stay!=null)Row("Parking","Bay "+stay.bay.number+"   ·   "+Fee(stay.lot.fee));
                Row("Status",now>=visitPlan.Return?"Left for "+origin:now<visitPlan.Depart?"Outside city":ActivityAt(guest),Mint);
                y+=10;
                if(now>=visitPlan.arrive&&now<visitPlan.leave){
                    if(PrimaryButton(R(x,y,306,34),"Follow departure   "+ClockText(visitPlan.leave))){
                        SkipEvent(0,visitPlan.leave+.1f);StartFollowing(guest,true);
                    }
                }else if(subjectVisible&&a.Movable&&PrimaryButton(R(x,y,306,34),following?"Stop following":"Follow visitor")){
                    if(following)following=false;else FollowStreet();
                }
                if(Button(R(x,y+44,306,34),venue))OpenEvent(visitPlan.lot);
                return;
            }
            if(a.Through){
                bool unloaded=a.Freight && localTime*60>=a.FreightArrival;
                bool removal=a.Activity is StreetActivity.MovingVan or StreetActivity.Removal;
                if(removal)Row("Household",a.Load==1?"1 resident":a.Load+" residents",Mint);
                else if(a.Freight)Row("Cargo",a.FreightCases+" cases  ·  "+(a.FreightCases*5)+" items",Mint);
                else if(a.FireRun)Row("Fire "+a.orderId,wallet.civic.order.OnScene?wallet.civic.CrewStage(localTime*60):(a.Returning?"Returning":"En route")+"   ·   Route "+a.routeVersion,Gold);
                else if(a.Urgent)Row("Journey",a.Incident>0?"Crash response":"Emergency call",Gold);
                else if(a.Special==3)Row(a.Plow?"Ploughing":"Sweeping",RoundToInt(a.PickupProgress*100)+"% of route",Mint);
                else if(a.Collecting)Row("Collected",a.FreightCases+" / "+Transit.Payload+(a.Returning?"   ·   Return":"   ·   Next +"+a.FreightArrival),Mint);
                else if(a.Activity==StreetActivity.FoodTruck)Row("Service",Location(a.VisitLot),Mint);
                else Row("Journey", "Through traffic");
                if(!unloaded)Row("Road",!subjectVisible?"Out of view":sim.CrashMinutes(a.Tile,localTime*60)>0?"Accident ahead":a.TrafficStatus,a.Hold==TrafficHold.None?Mint:Gold);
                if(removal)Row(a.Activity==StreetActivity.MovingVan?"Route progress":"Move",a.Activity==StreetActivity.MovingVan?
                    RoundToInt(100*a.PickupProgress)+"%":a.Returning?"Loading":"Unloading",Mint);
                if(a.Freight)Row(unloaded?"Delivered":"Due at shop",ClockText(a.FreightArrival),Mint);
                Row("Movement",unloaded?"Unloaded":!subjectVisible?"Out of view":Pace==0?"Paused":a.Speed<.09f?"Stopped":a.Braking?"Braking":"Driving");
                if(a.Special==3)Row("Crew",a.CollectionDepot>=0?Location(a.CollectionDepot):"Public works");
                else if(removal)Row("Route",(a.FreightFrom<0?"Mapped home":Location(a.FreightFrom))+" → "+
                    (a.FreightTo<0?"Mapped home":Location(a.FreightTo)));
                else if(a.Freight||a.Collecting)Row("Route",Location(a.FreightFrom)+" → "+Location(a.FreightTo));
                else if(a.FireRun)Row("Destination",Location(a.Returning?a.ResponseBase-1:a.callDestination));
                else Row("Location", (a.Tile%N)+" / "+(a.Tile/N));
                y+=9;
                if(a.FireRun&&!subjectVisible){
                    Row("Dispatch",wallet.civic.order.id==a.orderId?wallet.civic.order.Stage:"Previous call");
                }else if(unloaded){
                    if(PrimaryButton(R(x,y,306,36),"Follow next shipment"))WatchFreight(a.FreightFrom);
                }else if(PrimaryButton(R(x,y,306,36),following?"Stop following":subjectVisible?"Follow vehicle":"Find a driver")){
                    if(following)following=false;else if(subjectVisible)FollowStreet();else StreetTour(StreetKind.Driver);
                }
                if(a.FireRun){
                    var r=wallet.civic.rescue;
                    if(r.Today(wallet.Day)&&sim.TryCitizen(r.resident,out var hurt)&&hurt.Visit.Emergency&&
                        localTime*60>=hurt.Visit.Dispatch&&localTime*60<hurt.Visit.Arrival){
                        if(Button(R(x,y+44,148,36),"Incident log"))OpenOrder(a.callDestination);
                        if(Button(R(x+155,y+44,151,36),"Ambulance"))FollowAmbulance(hurt);
                    }else if(Button(R(x,y+44,306,36),"Incident log"))OpenOrder(a.callDestination);
                }else if(a.Freight){
                    if(Button(R(x,y+44,147,36),"Factory")){InspectLot(a.FreightFrom);GoToLot(a.FreightFrom);}
                    if(Button(R(x+155,y+44,151,36),"Receiving shop")){InspectLot(a.FreightTo);GoToLot(a.FreightTo);}
                }else if(Button(R(x,y+44,306,36),"Meet a local driver"))StreetTour(StreetKind.Driver);
                return;
            }
            if(bus){
                var route=buses.Lines[a.Line];
                int vehicle=a.Key%BusNetwork.MaxFleet;
                bool live=(uint)vehicle<route.Fleet;
                var hold=live ? buses.Hold(a.Line,vehicle) : TrafficHold.None;
                float delay=live ? buses.DelaySeconds(a.Line,vehicle) : -1;
                int stop=live && route.scheduled ? route.poses[vehicle].stop : -1;
                bool dwell=(uint)stop<route.stops.Length;
                bool stopped=live && !dwell && a.Speed<.01f;
                string reason=hold switch {
                    TrafficHold.Signal=>"Waiting at a red light",
                    TrafficHold.Queue=>"Queued in traffic",
                    TrafficHold.Crossing=>"Yielding to pedestrians",
                    TrafficHold.Sign=>"Waiting at a road sign",
                    TrafficHold.Junction=>"Junction blocked",
                    _=>dwell?"At stop "+(stop+1):stopped?"Waiting for traffic":"In service"
                };
                bool waiting=hold!=TrafficHold.None || stopped;
                int load=live ? route.vehicles[vehicle].load : 0;
                Row("Bus "+(vehicle+1),!live?"Out of service":subjectVisible?reason:"Out of view",
                    !live||!subjectVisible?Muted:waiting?Gold:Mint);
                Row("Traffic delay",BusDelay(delay),DelayTint(delay));
                Row("Passengers",live?load+" / "+BusNetwork.Seats:"—");
                Row("Regular riders",(route.Riders/2).ToString("N0"));Row("Waiting",route.Waiting.ToString("N0"));
                Row("Fleet",route.Fleet+(route.Fleet==1?" bus":" buses"));Row("Stops",route.stops.Length.ToString());
                y+=11;
                if(PrimaryButton(R(x,y,306,36),following?"Stop following":subjectVisible?"Follow bus":"Find another bus")){
                    if(following)following=false;else if(subjectVisible)FollowStreet();else StreetTour(StreetKind.Bus);
                }
                if(Button(R(x,y+45,148,36),"View line")){busIndex=a.Line;Open(Panel.Buses);}
                if(Button(R(x+158,y+45,148,36),load>0?"Meet a rider":"Watch boarding")){
                    if(load<=0)WatchLine(a.Line);
                    else if(passengers.RiderOn(a.Line,vehicle,out var rider))ShowPerson(rider.home,rider.member);
                    else Notify("This bus is empty");
                }
                return;
            }
            if(parked && a.Bay>0){
                var stay=ParkedVisit(a);
                var lot=traffic.Parking.Lot(a.ParkingLot);
                Row("Parking",(lot?.curb==true?"Curbside":"Bay "+a.Bay)+"   ·   "+a.VehicleName,Mint);
                Row("Resident",sim.TryCitizen(a.Id,out var driver)?driver.Name:"Moved away");
                Row("Status",stay==null?"Left the lot":"Parked until "+ClockText((int)stay.departure),Gold);
                if(stay?.Away==true)Row("Walk",RoundToInt(stay.Walk.Length)+" m to "+Location(a.VisitLot));
                else if(lot!=null)Row("Occupied",lot.Taken(localTime*60)+" / "+lot.bays.Count);
                bool street=lot?.curb==true;
                if(Button(R(x,y+14,148,38),street?"Destination":"Parking lot")){ShowParking(street?a.VisitLot:a.ParkingLot);return;}
                if(stay!=null && PrimaryButton(R(x+158,y+14,148,38),"Watch departure"))WatchParking(stay,false);
                return;
            }
            if(parked){
                bool driveway=tiles[a.Tile].kind==Kind.Homes;
                Row("Location",Location(a.Tile));Row("Parking",driveway?"Driveway":"Curbside",Mint);
                Row("Status","Unoccupied");Row("Local traffic",tiles[a.Tile].traffic+"%");
                if(PrimaryButton(R(x,y+14,306,38),driveway?"Inspect property":"Inspect street"))InspectLot(a.Tile);
                return;
            }
            if(!sim.TryCitizen(a.Id,out var c)){
                Row("Resident","Moved away");if(Button(R(x,y+16,306,37),"Meet someone else"))StreetTour();return;
            }
            Portrait(x,y,76,a.Style,a.Id);
            Txt(R(x+90,y,216,29),c.Name,c.Name.Length>18?16:19,White,true);
            Txt(R(x+90,y+29,218,22),c.Age+" years   ·   "+c.Occupation,13,Muted);
            Txt(R(x+90,y+53,218,20),MoodName(c.Happiness)+"   ·   "+c.Happiness+"% happy",14,MoodColor(c.Happiness),true);
            y+=91;
            Meter("Happiness",c.Happiness);Meter("Health",c.Health);Meter("Leisure",c.Leisure);
            y+=9;
            if(a.Taxi&&a.TaxiNumber>0){
                var fleet=traffic.TaxiStatus(localTime*60);
                Row("Available",fleet.Available.ToString("N0")+" / "+fleet.Fleet.ToString("N0")+" taxis",Mint);
                Row("Queue / pickup",fleet.Waiting.ToString("N0")+"  /  "+fleet.EnRoute.ToString("N0"),fleet.Waiting>0?Gold:White);
                Row("With riders",fleet.Occupied.ToString("N0"));
            }else{
                Row("Current need",c.Need,c.Need=="Content"?Mint:Gold);
                Row(c.lodging>0?"Temporary home":"Home",Location(c.Overnight));
                Row(ClockText((int)(localTime*60))+"   Local time",ActivityAt(c),Mint);
            }
            Fill(R(x,y+7,306,1),Line);y+=19;
            Fill(R(x,y,306,70),Soft,11);
            if(a.Vehicle&&Event.current.type==EventType.Repaint)
                GUI.DrawTexture(R(x+4,y-6,105,82),cards.StreetIcon(a.Portrait,true),ScaleMode.ScaleToFit,true);
            float left=a.Vehicle?x+114:x+14;
            bool trip=subjectVisible&&a.SeatNumber>0;
            Ticket ticket=default;
            trip=trip&&LiveRide(c,out ticket);
            string status=trip?LineCode(ticket.network)+"   ·   #"+(ticket.vehicle+1)+"   ·   Seat "+a.SeatNumber:a.Bicycle?"Cycling":a.Vehicle?a.Caption:"On foot";
            string motion=trip?"Stop "+(ticket.from+1)+" → "+(ticket.to+1)+
                (a.Phase<=RidePhase.Boarding||a.Phase==RidePhase.Transfer?"   ·   Board "+ClockText((int)ticket.enter):a.Phase==RidePhase.LastWalk?
                "   ·   Arrive "+ClockText((int)ticket.finish):"   ·   Exit "+ClockText((int)ticket.exit)):
                !subjectVisible?c.Activity(localTime):
                "Arrives "+ClockText(c.Trip(localTime,out _,out var boundFor,out _)&&boundFor==c.Home?c.RoadDeparture+c.ReturnTime:c.RoadArrival)+(Pace==0?"   ·   Paused":"");
            if(subjectVisible&&a.Activity!=StreetActivity.None){
                status=a.ActivityName;
                if(a.Partner>0&&sim.TryCitizen(a.Partner,out var otherDiner))motion=otherDiner.Name;
                else if(c.OnDutyTrip(c.CurrentOuting(localTime)))motion=(a.Returning?"Back at ":a.GardenStop?"Leaves ":"Arrives ")+
                    ClockText(a.Returning?c.CurrentOuting(localTime).Return:a.GardenStop?c.CurrentOuting(localTime).End:c.CurrentOuting(localTime).Start);
                else
                motion=c.CurrentOuting(localTime).Valid?"Visit ends "+ClockText(c.CurrentOuting(localTime).End):
                    c.Working((int)(localTime*60))?"Shift ends "+ClockText(c.ShiftStart+480):c.Activity(localTime);
            }else if(subjectVisible&&a.Outing){
                var plan=c.CurrentOuting(localTime);
                status=a.Returning?"Walking home":a.Shopping?"Walk to the shops":c.Viewing?"Walk to a home viewing":"Walk to the park";
                motion="Arrives "+ClockText(a.Returning?plan.Return:plan.Start)+(Pace==0?"   ·   Paused":"");
            }else if(subjectVisible && (a.Hold!=TrafficHold.None||a.Diverted)){
                motion=a.TrafficStatus;
            }else if(subjectVisible && a.AtEntrance){
                status=a.Person?"At the entrance":"At the curb";
                motion="Waiting until "+ClockText((int)a.ResumeMinute);
            }else if(subjectVisible && a.Parking==ParkingPhase.Searching){
                status="Searching nearby";
                motion=traffic.Parking.Lot(a.VisitLot)==null?"Finding public parking":"No space on site";
            }else if(subjectVisible && a.Bay>0 && traffic.Parking.Lot(a.ParkingLot) is ParkingLot lotInfo){
                status="Bay "+a.Bay+"   ·   "+(a.Person?"On foot":a.Caption);
                motion=lotInfo.Taken(localTime*60)+" / "+lotInfo.bays.Count+" occupied";
                if(a.VisitLot!=a.ParkingLot){
                    status=lotInfo.Public?"Level "+(lotInfo.bays[a.Bay-1].floor+1)+"   ·   Bay "+a.Bay:lotInfo.curb?"Street parking":"Nearby lot   ·   Bay "+a.Bay;
                    var visit=traffic.Parking.Stay(a.Id,a.VisitLot==a.Home);
                    if(visit!=null&&!visit.Missed)motion=RoundToInt(visit.Walk.Length)+" m walk   ·   "+(lotInfo.curb?"Curbside":lotInfo.Taken(localTime*60)+" / "+lotInfo.bays.Count+" full");
                }
            }
            if(subjectVisible && a.Bay>0 && traffic.Parking.Lot(a.ParkingLot)?.decks>1 &&
               a.Parking!=ParkingPhase.Searching && Abs(a.Grade)>.025f){
                status=a.Person?(a.Grade<0?"Down the stairs":"Up the stairs"):(a.Grade>0?"Driving up ramp":"Driving down ramp");
                int floor=1+Max(0,FloorToInt((a.Position.y-.11f)/Deck.Pitch));
                motion="Level "+(a.Grade>0?floor:floor+1)+" → "+(a.Grade>0?floor+1:floor);
            }
            if(subjectVisible&&a.Taxi&&a.TaxiNumber>0){
                status=a.TaxiEmpty?(localTime*60<a.TaxiDispatch?"In dispatch queue":"Collecting rider"):"Passenger aboard";
                if(a.TaxiEmpty){
                    int seconds=CeilToInt(Max(0,a.TaxiPickup-localTime*60)*60);
                    motion="Pickup in "+seconds/60+"m "+(seconds%60)+"s";
                }
            }
            if(a.Ambulance&&c.Visit.Emergency&&localTime*60<c.Visit.Arrival){
                status=c.Visit.Status((int)(localTime*60));
                motion="Unit "+c.Visit.Unit+"   ·   Hospital "+ClockText(c.Visit.Arrival);
            }
            Txt(R(left,y+9,trip?282:187,24),status,15,White,true);
            Txt(R(left,y+35,trip?282:188,22),motion,13,Mint,true);
            if(subjectVisible&&(c.Trip(localTime,out _,out _,out float progress)||c.OutingTrip(localTime,out _,out _,out progress))){
                Fill(R(x+12,y+61,282,3),Line,2);
                Fill(R(x+12,y+61,Max(2,282*progress),3),Mint,2);
            }
            y+=84;
            bool canFollow=a.Movable&&subjectVisible;
            bool showCabin=trip&&a.Phase==RidePhase.Riding;
            if(showCabin&&Button(R(x+158,y,148,36),cabinActive?"Outside   I":"Inside   I")){
                if(!following)FollowStreet();
                preferCabin=!cabinActive;
            }
            if(PrimaryButton(R(x,y,showCabin?148:306,36),canFollow?(following?"Stop following":"Follow "+(a.Kind==StreetKind.Passenger?"rider":a.Person?"pedestrian":"vehicle")):"Meet someone else")){
                if(!canFollow)StreetTour();else if(following)following=false;else FollowStreet();
            }
            y+=44;
            if(Button(R(x,y,148,36),"Daily routine")){Open(Panel.Person);GoToLot(c.Home,230);}
            if(Button(R(x+158,y,148,36),"Household"))Open(Panel.Family);
            if(a.Partner>0&&sim.TryCitizen(a.Partner,out var partner)){
                if(Button(R(x,y+43,148,33),"Meet companion")){
                    if(sim.TryHousehold(partner,out var people)){
                        for(int k=0;k<people.Members;k++)
                            if(sim.TryResident(partner.Home,people.FirstSlot+k,out var member)&&member.Id==partner.Id){
                                ShowPerson(partner.Home,people.FirstSlot+k);break;
                            }
                    }
                }
                if(Button(R(x+158,y+43,148,33),"Destination"))GoToLot(a.VisitLot);
            }else if(a.Outing||c.OnDutyTrip(c.CurrentOuting(localTime))){
                if(Button(R(x,y+43,148,33),"Friends & plans")){Open(Panel.Person);lifeProfile=c.Id;}
                if(Button(R(x+158,y+43,148,33),"Destination"))GoToLot(c.Destination(localTime));
            }else if(a.Parking!=ParkingPhase.None){
                if(Button(R(x,y+43,148,33),a.VisitLot==a.ParkingLot?"Parking lot":"Destination")){ShowParking(a.VisitLot);return;}
                if(a.VisitLot!=a.ParkingLot && traffic.Parking.Lot(a.ParkingLot)?.curb==false){
                    if(Button(R(x+158,y+43,148,33),"Nearby lot"))ShowParking(a.ParkingLot);
                }else if(Button(R(x+158,y+43,148,33),"Happiness"))explainMood=true;
            }else if(subjectVisible&&a.AtEntrance){
                if(Button(R(x,y+43,148,33),"Skip wait")){
                    localTime=Max(localTime,Min(1439.999f,a.ResumeMinute+.002f)/60);
                    SetSpeed(1);
                }
                if(Button(R(x+158,y+43,148,33),"Happiness"))explainMood=true;
            }else if(trip&&(localTime*60<ticket.enter-.18f||localTime*60>=ticket.aboard&&localTime*60<ticket.arrive-.12f)){
                bool next=localTime*60<ticket.enter-.18f;
                if(Button(R(x,y+43,148,33),next?"Watch boarding":ticket.more?"Watch transfer":"Watch exit")){
                    localTime=(next?ticket.enter-.18f:ticket.arrive-.12f)/60;
                    StartFollowing(c,ticket.back);
                }
                if(Button(R(x+158,y+43,148,33),"Happiness"))explainMood=true;
            }else if(Button(R(x,y+43,306,33),"What affects happiness?"))explainMood=true;
        }
    }
}
