using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        EventView eventView;
        int eventLot=-1;
        readonly int[] watchedFans=new int[8];
        int watchedDay=-1,watchedLot=-1;
        void DrawEvents(){
            float minute=localTime*60;
            foreach(var e in sim.Events){
                if(!e.Football||!e.Active(minute)||Editing&&selected==e.lot)continue;
                var t=tiles[e.lot];
                var center=Footprint.At(e.lot,t).Center;
                if((cam.transform.position-center).sqrMagnitude>470*470)continue;
                var screen=cam.WorldToViewportPoint(center);
                if(screen.z>110&&(screen.x<-.45f||screen.x>1.45f||screen.y<-.6f||screen.y>1.6f))continue;
                eventView??=new EventView();
                eventView.Render(e,t,view.LotFacing(e.lot,t),cam,view.material,traffic.IndoorModels,minute);
            }
        }

        void OpenEvent(int lot){
            if(venueActive)LeaveVenue();
            if(panel!=Panel.Events)Open(Panel.Events);
            eventLot=lot;
            following=false;vessel=-1;
            var e=sim.EventAt(lot);
            if(e==null){Close();return;}
            EventCamera(e,e.Football&&e.Today&&localTime*60>=e.start&&localTime*60<e.End);
        }
        void EventCamera(VenueEvent e,bool pitch){
            var t=tiles[e.lot];
            int yaw=view.LotFacing(e.lot,t);
            bool sideways=yaw%180!=0;
            if(e.Football&&(sideways?t.Depth:t.Width)<(sideways?t.Width:t.Depth))yaw+=90;
            goalAngle=yaw+(pitch?-5:-22);
            goalTilt=pitch?59:27;
            int width=Max(t.Width,t.Depth);
            goalDistance=pitch?Max(45,16.8f*width):Max(62,width*24);
            var center=Footprint.At(e.lot,t).Center;
            goal=center+Vector3.up*(pitch?1:5)+Quaternion.Euler(0,goalAngle,0)*Vector3.right*goalDistance*.105f;
            if(!pitch)goal-=Quaternion.Euler(0,yaw,0)*Vector3.forward*width*3;
            fastDays=false;
        }
        void EventNotice(){
            if(panel!=Panel.None||tool!=0||InsideView||Time.unscaledTime<noticeEnd)return;
            float m=localTime*60;
            foreach(var e in sim.Events){
                if(!e.Active(m))continue;
                var r=R(W/2-161,99,322,40);
                Card(r,12);
                string stage=m<e.start?"Doors open":m>=e.End?"Leaving":"Live";
                if(e.Football&&m>=e.start){
                    var f=new Football(e,m);
                    stage=(f.half?"HT ":m>=e.End?"FT ":"Live ")+f.home+" – "+f.away;
                }
                Txt(R(r.x+14,r.y,149,40),e.Title,14,White,true);
                Txt(R(r.x+158,r.y,123,40),stage,14,Mint,true,2);
                Icon(14,r.xMax-20,r.center.y,15,Mint);
                if(Action(r,"Watch event"))OpenEvent(e.lot);
                return;
            }
        }

        // Jumps advance the actual city calendar and settle both types of
        // receipts before midnight. Only an explicit player action skips time.
        void SkipEvent(int days,float minute){
            fastDays=false;
            for(int j=0;j<days;j++){cityHours=0;AdvanceCityDay();traffic.EnsureDay(FastRouteRevision);}
            traffic.EnsureDay(FastRouteRevision);
            cityHours=minute/60.0;
            CollectParking(minute);sim.CollectTickets(minute);
            if(layer==Layer.Traffic)RefreshMap();
            streetSeconds=0;SetSpeed(1);noticeEnd=0;
        }

        void EventSheet(){
            var e=sim.EventAt(eventLot);
            if(e==null){Close();return;}
            float x=W-374,y=100,m=localTime*60;
            bool today=e.Today,game=e.Football,ended=today&&m>=e.End;
            var match=game?new Football(e,m):default;
            Card(R(x,y,352,game?577:538));
            x+=18;
            Txt(R(x,y+10,272,30),Catalog.Choice(Kind.Park,e.design)+"   /   "+e.Title,17,White,true);
            if(Sym(R(x+280,y+9,34,32),24,"Close")){Close();return;}
            string when=e.DaysUntil==0?"Today":e.DaysUntil==1?"Tomorrow":"In "+e.DaysUntil+" days";
            Txt(R(x,y+40,316,20),e.Connected?when+"   ·   "+ClockText(e.start)+" – "+ClockText(e.End)+"    /    Gates "+ClockText(e.Gates):"Connect this venue to a road",13,e.Connected?Muted:Rose);
            Fill(R(x,y+70,316,80),Selected,11);
            string phase=!e.Connected?"No road":!today||m<e.Gates?"Scheduled":m<e.start?"Admitting guests":ended?(m<e.End+30?"Departures":"Finished"):game&&match.half?"Half-time":game&&match.goal?"GOAL":game?"Live   "+FloorToInt(match.elapsed)+"′":"Live";
            Txt(R(x,y+77,316,20),phase,13,Mint,true,1);
            if(game){
                Txt(R(x+3,y+97,99,44),e.fixture?.home??"Harbor",15,White,true,1);
                Txt(R(x+102,y+97,112,44),today&&m>=e.start?match.home+"  –  "+match.away:"vs",25,White,true,1);
                Txt(R(x+214,y+97,99,44),e.fixture?.away??"Vale",15,White,true,1);
            }else Txt(R(x,y+97,316,44),e.Title,20,White,true,1);
            void Metric(int row,string title,string value,Color c){
                float top=y+160+row*28;
                Txt(R(x+2,top,153,25),title,14,Muted);
                Txt(R(x+150,top,164,25),value,14,c,true,2);
            }
            Metric(0,"In attendance",e.Inside(m).ToString("N0")+" / "+e.capacity.ToString("N0"),White);
            Metric(1,"Tickets sold",e.Entered(m).ToString("N0")+" × $"+e.price,White);
            Metric(2,"Gate receipts","$"+(e.Entered(m)*e.price).ToString("N0"),Mint);
            int pressure=sim.Congestion(e.front,m);
            Metric(3,"Approach traffic",e.Connected?pressure+"%":"—",pressure>=60?Rose:White);
            Fill(R(x,y+279,316,5),Soft,2);
            if(pressure>0)Fill(R(x,y+279,pressure*3.16f,5),pressure>=60?Rose:Mint,2);
            if(Button(R(x,y+298,155,35),"Entrance"))EventCamera(e,false);
            if(Button(R(x+161,y+298,155,35),game?"Pitch camera":"Go inside")){
                if(game)EventCamera(e,true);else ToggleVenue();
            }
            int days=e.DaysUntil;
            float jump=e.Gates+15;
            string caption="Advance to arrivals";
            if(ended&&m>=e.End+30){days=e.fixture==null?e.interval:e.interval-e.day%e.interval;if(e.fixture!=null)jump=1050;caption="Advance to next event";}
            else if(ended){jump=e.End+31;caption="Advance past departures";}
            else if(today&&m>=e.start){
                jump=e.End+8;caption="Advance to departures";
                if(game&&match.half){jump=e.start+60;caption="Start second half";}
                else if(game&&match.elapsed<89){
                    int next=FloorToInt(match.elapsed)+(match.elapsed%1>=.83f?1:0);
                    jump=e.start+next+(next>=45?15:0)+.84f;
                    caption="Next attack";
                }
            }else if(today&&m>=jump){jump=e.start;caption=game?"Advance to kickoff":"Advance to start";}
            if(e.Connected){
                var skip=R(x,y+341,316,36);
                if(days>0)caption+="   ·   +"+days+(days==1?" day":" days");
                if(skip.Contains(mouseUI))tip="Advance the entire city to "+ClockText((int)jump);
                if(PrimaryButton(skip,caption)){
                    SkipEvent(days,jump);
                    var now=sim.EventAt(eventLot);
                    if(now!=null)EventCamera(now,game&&jump>=now.start&&jump<now.End);
                    return;
                }
            }
            if(Button(R(x,y+389,155,35),"Traffic map",layer==Layer.Traffic)){
                layer=layer==Layer.Traffic?Layer.Natural:Layer.Traffic;
                RefreshMap();if(layer==Layer.Traffic)goalDistance=365;
            }
            if(game&&today&&m>=e.start&&m<e.End){
                if(Button(R(x+161,y+389,155,35),"Skip to full-time")){SkipEvent(0,e.End+6);EventCamera(e,false);}
            }else if(Button(R(x+161,y+389,155,35),"Overview"))ShowOverview();
            Txt(R(x,y+431,316,21),today?$"{e.fans.Count:N0} locals   ·   {e.Visitors:N0} visitors":"Trips are booked on the day of the event",14,Mint,true);
            for(int i=0;i<3;i++){
                var mode=i==0?TravelMode.Walk:i==1?TravelMode.Car:TravelMode.Metro;
                int count=i==0?e.walkers:i==1?e.drivers:e.riders;
                var r=R(x+i*107,y+457,102,32);
                if(r.Contains(mouseUI)){
                    tip="Follow a resident · advances city time to the next trip if needed";
                    if(watchedDay==e.day&&watchedLot==e.lot&&watchedFans[(int)mode]>0&&
                        sim.TryCitizen(watchedFans[(int)mode],out var fan)&&fan.match.mode==mode&&
                        fan.match.lot==e.lot&&m<fan.match.Return)
                        tip="Follow "+fan.Name+(m>=fan.match.arrive?" home":" to the "+fan.match.Venue);
                }
                if(Button(r,mode+"  "+count)&&!FollowFan(e,mode,m))Notify("No more "+mode+" trips today");
            }
            for(int i=0;i<2;i++){
                var mode=i==0?TravelMode.Car:TravelMode.Train;
                var r=R(x+i*161,y+495,155,32);
                int n=i==0?e.carGuests:e.trainGuests;
                if(r.Contains(mouseUI))tip=n==0?(i==0?"Connect a public car park near the venue":"Add an R line stop within ten blocks"):
                    "Follow a visitor · advances city time to their next trip";
                if(Button(r,(i==0?"Visiting cars   ":"Rail visitors   ")+n)&&!FollowFan(e,mode,m,true))
                    Notify("No more visiting "+mode+" trips today");
            }
            if(game)FixtureControl(e,x,y+535);
        }

        bool FollowFan(VenueEvent e,TravelMode mode,float now,bool regional=false){
            if(watchedDay!=e.day||watchedLot!=e.lot){
                System.Array.Clear(watchedFans,0,watchedFans.Length);
                watchedDay=e.day;watchedLot=e.lot;
            }
            int key=regional?(mode==TravelMode.Car?6:7):(int)mode;
            int preferred=watchedFans[key];
            float best=1440;
            Citizen fan=default;
            bool back=false;
            foreach(int i in regional?e.visitors:e.fans){
                if(!sim.TravelPlan(i,out var c,out _)||c.match.mode!=mode)continue;
                var t=c.match;
                if(now>=t.Return)continue;
                bool returning=now>=t.arrive;
                float time=Max(now,(returning?t.leave:t.Depart)+.1f);
                if((time>=best&&c.Id!=preferred)||!traffic.AtTime(c,time/60,FastRouteRevision,out _))continue;
                best=time;fan=c;back=returning;
                if(c.Id==preferred)break;
            }
            if(best>=1440)return false;
            if(best>now)SkipEvent(0,best);
            if(!StartFollowing(fan,back))return false;
            watchedFans[key]=fan.Id;
            return true;
        }
    }
}
