using UnityEngine;
using static UnityEngine.Mathf;
using BikeTrip=Haven.ParisVelib.Ride;

namespace Haven
{
    public sealed partial class Mayor
    {
        static string BikeCredit(ParisVelib bikes){
            if(bikes.replay)return "Vélib   ·   Replay   "+ParisVelib.Stamp(bikes.archive.time)+"   ·   Estimated trips";
            if(bikes.UsingBackup)return "Vélib   ·   Paris Data backup   ·   Latest report   "+ParisVelib.Stamp(bikes.backup.reported);
            if(bikes.Delayed)return "Vélib   ·   Delayed   ·   "+(bikes.reported>0?"Last station report "+ParisVelib.Stamp(bikes.reported):"No station timestamps");
            if(bikes.live==null)return "Vélib   ·   "+bikes.Status+"   ·   Waiting for inventory";
            var data=bikes.live;
            return "Vélib   ·   "+bikes.Status+"   "+ParisVelib.Clock(data.time)+
                (data.reported>0?"   ·   Latest station time   "+ParisVelib.Clock(data.reported):"");
        }
        void BikeMap(LiveParisSession s,bool show){
            var bikes=s.velib;var ride=bikes.selected;
            var at=ride?.position??(bikes.station>=0?bikes.stations[bikes.station].position:ParisGeo.Centre);
            if(show||!LiveSurveyed(at)){
                s.map=true;
                atlasScale=ride==null&&bikes.station<0?.057f:.15f;
                atlasCenter=new Vector2(at.x,at.z);
            }else if(ride!=null)BikeFocus(s,ride);
            else LiveLook(at,bikes.station<0?2160:78,18,55);
        }
        void BikeFocus(LiveParisSession s,BikeTrip trip){
            var bikes=s.velib;
            bikes.selected=trip;bikes.station=-1;bikes.follow=true;
            s.pan=false;s.tracking=false;s.map=!LiveSurveyed(trip.position);
            if(s.map){BikeMap(s,true);return;}
            s.course=Atan2(trip.forward.x,trip.forward.z)*Rad2Deg;
            LiveLook(trip.position+Vector3.up*.93f,5.9f,s.course-42,18);
        }
        void FollowBike(LiveParisSession s,float dt){
            var bike=s.velib.selected;
            if(s.pan&&(Input.mousePosition-s.mouseStart).sqrMagnitude>20||Input.GetMouseButton(2)||
                Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.D)){
                s.velib.follow=false;return;
            }
            if(!s.map&&!LiveSurveyed(bike.position))LiveMap(true);
            if(s.map){atlasCenter=new Vector2(bike.position.x,bike.position.z);return;}
            var d=bike.Point(bike.distance+5)-bike.Point(bike.distance-3);
            float turn=DeltaAngle(s.course,Atan2(d.x,d.z)*Rad2Deg)*(1-Exp(-dt*3.6f));
            angle+=turn;goalAngle+=turn;s.course+=turn;
            var target=bike.position+Vector3.up*.96f;
            if(!hideUI){
                float height=2*distance*Tan(cam.fieldOfView*Deg2Rad*.5f);
                target+=Quaternion.Euler(0,angle,0)*new Vector3(s.collapsed?0:LiveWidth/(2*H),0,-.10f)*height;
            }
            goal=focus=target;PlaceCamera();
        }

        static string BikeRange(float m)=>m<1000?RoundToInt(m)+" m":(m*.001f).ToString("F1")+" km";
        void BikeBadge(Rect box,bool power){
            var c=ParisVelib.ColorOf(power);
            Fill(box,c,6);Txt(box,!liveParis.Paris?"B":power?"E":"M",14,Ink,true,1);
        }
        void SelectDock(LiveParisSession s,int id){
            s.velib.Clear();s.velib.station=id;
            LiveMap(true);
        }
        void BikeBoard(LiveParisSession s,float x,float y){
            var bikes=s.velib;
            void Mode(bool stations,bool sample){
                bikes.showDocks=stations;bikes.manual=sample;s.page=0;
                bikes.SetReplay(sample);LiveMap(true);
            }
            if(Button(R(x,y,112,31),"Rides",!bikes.showDocks&&!bikes.replay))Mode(false,false);
            if(Button(R(x+116,y,112,31),"Stations",bikes.showDocks))Mode(true,false);
            if(s.Paris&&!s.history.Replay&&Button(R(x+232,y,110,31),"Replay",bikes.replay))Mode(false,true);
            y+=41;
            var counts=bikes.Counts;
            if(counts==null){
                string latest=bikes.Delayed&&bikes.reported>0?"Last report   "+ParisVelib.Stamp(bikes.reported)+"\n":"";
                Txt(R(x,y,342,72),s.history.Replay?"No inventory recorded at this time.":!s.Paris?"CityBikes   /   "+bikes.Status:"Vélib   /   "+bikes.Status+"\n"+latest+"Use Replay to explore recorded changes.",14,LiveMuted);
                return;
            }
            if(!bikes.showDocks){
                void Filter(int value,string label,float at,float width){
                    if(Button(R(x+at,y,width,30),label,bikes.type==value)){
                        bikes.type=value;bikes.Clear();s.page=0;
                    }
                }
                if(s.Paris){Filter(0,"All",0,54);Filter(1,"Mechanical",59,142);Filter(2,"Electric",206,136);y+=38;}
                Txt(R(x,y,342,24),bikes.visible.Count.ToString("N0")+" estimated trips   ·   "+
                    (bikes.replay?"Replay":bikes.Status),15,White,true);
                string note=bikes.Historical?"Estimated from consecutive recordings":bikes.replay?(bikes.manual?"Recorded changes   ·   "+ParisVelib.Stamp(counts.time):
                    "Sample until two station updates arrive"):bikes.Ready?
                    $"{bikes.decreases} bikes out   ·   {bikes.increases} in   ·   Latest change":"Waiting for two fresh inventory reports";
                Txt(R(x,y+23,342,21),note,13,bikes.replay?Gold:LiveMuted);
            }else{
                Txt(R(x,y,342,23),$"{counts.bikes:N0} bikes   ·   {counts.count:N0} renting stations",15,White,true);
                Txt(R(x,y+22,342,22),s.Paris?$"{counts.electric:N0} electric   ·   {counts.free:N0} free docks":$"{counts.free:N0} free docks · CityBikes",13,LiveMuted);
            }
            y+=53;
            var center=s.map?new Vector3(atlasCenter.x,0,atlasCenter.y):focus;
            // Maintain a stable list during playback. Refresh as the inventory,
            // selection or neighbourhood changes, never on every repaint.
            if(bikes.nearby.Count==0||bikes.sortFrame!=counts||bikes.sortDocks!=bikes.showDocks||
                bikes.sortFilter!=bikes.type||bikes.nearby.Count!=(bikes.showDocks?bikes.stations.Length:bikes.visible.Count)||
                (bikes.sortedAt-center).sqrMagnitude>350*350){
                bikes.nearby.Clear();bikes.sortFrame=counts;bikes.sortDocks=bikes.showDocks;
                bikes.sortFilter=bikes.type;bikes.sortedAt=center;
                int n=bikes.showDocks?bikes.stations.Length:bikes.visible.Count;
                for(int i=0;i<n;i++)bikes.nearby.Add(i);
                float Key(int j)=>(center-(bikes.showDocks?bikes.stations[j].position:bikes.visible[j].position)).sqrMagnitude;
                bikes.nearby.Sort((a,b)=>Key(a).CompareTo(Key(b)));
            }
            int take=Max(1,FloorToInt((H-167-y)/58));
            int pages=Max(1,CeilToInt((float)bikes.nearby.Count/take));
            s.page=Clamp(s.page,0,pages-1);
            if(bikes.nearby.Count==0)
                Txt(R(x,y,342,64),!s.Paris||s.history.Replay?"No comparable station changes yet.":"No matching trips yet. Select Stations to see\ncurrent dock counts or Replay for a sample.",14,LiveMuted);
            for(int j=s.page*take;j<Min((s.page+1)*take,bikes.nearby.Count);j++){
                int i=bikes.nearby[j];
                var box=R(x-3,y,348,54);
                bool chosen=bikes.showDocks?bikes.station==i:bikes.visible[i]==bikes.selected;
                if(chosen||box.Contains(mouseUI))Fill(box,Solid(0x304452),6);
                if(bikes.showDocks){
                    var dock=bikes.stations[i];var inventory=counts.rows[i];
                    var color=inventory.Open?inventory.Total>0?Mint:Gold:LiveMuted;
                    Fill(R(x+3,y+12,38,30),color,6);
                    Txt(R(x+3,y+12,38,30),inventory.Open?inventory.Total.ToString():"–",14,Ink,true,1);
                    Txt(R(x+51,y+3,288,22),ParisShort(dock.name,34),14,White,true);
                    Txt(R(x+51,y+26,288,21),inventory.stale?inventory.reported>0?"Delayed   ·   "+ParisVelib.Stamp(inventory.reported):"No recent report":
                        !s.Paris?$"{inventory.Total} bikes   ·   {inventory.free} free docks":inventory.Open?$"{inventory.classic} mech   ·   {inventory.electric} electric   ·   {inventory.free} free":
                        "Rentals unavailable",13,LiveMuted);
                    if(Action(box)){SelectDock(s,i);return;}
                }else{
                    var trip=bikes.visible[i];
                    BikeBadge(R(x+3,y+12,37,30),trip.electric);
                    Txt(R(x+50,y+3,286,22),ParisShort(trip.from.name,33),14,White,true);
                    Txt(R(x+50,y+26,225,22),"→  "+ParisShort(trip.to.name,25),13,LiveMuted);
                    Txt(R(x+267,y+26,70,22),BikeRange(trip.Length),12,ParisVelib.ColorOf(trip.electric),true,2);
                    if(Action(box)){BikeFocus(s,trip);return;}
                }
                Fill(R(x,y+56,342,1),Line);y+=58;
            }
            y=H-159;
            if(Button(R(x,y,95,32),"Previous"))s.page=(s.page+pages-1)%pages;
            Txt(R(x+97,y,148,32),$"{s.page+1}  /  {pages}",14,Muted,true,1);
            if(Button(R(x+247,y,95,32),"Next"))s.page=(s.page+1)%pages;
            if(!s.Paris){if(Button(R(x,H-119,342,32),"Data by CityBikes"))Application.OpenURL("https://citybik.es/");return;}
            if(Button(R(x,H-119,172,32),"Vélib open data"))Application.OpenURL(ParisVelib.Source);
            if(Button(R(x+178,H-119,164,32),"Paris bike lanes"))Application.OpenURL("https://opendata.paris.fr/explore/assets/amenagements-cyclables/");
        }
        void BikeDetail(LiveParisSession s){
            var bikes=s.velib;var v=bikes.selected;
            if(v==null&&bikes.station<0){
                var hint=R(16,H-124,656,52);
                BlockInput(hint);Fill(hint,LiveSurface,9);
                Txt(R(33,H-116,625,35),bikes.showDocks?"Select a station   ·   Numbers show available bikes   ·   Amber means empty":
                    !s.Paris?"Estimated rides   ·   Station counts from CityBikes   ·   No GPS":bikes.replay?"M   Mechanical     E   Electric      /      Trips inferred from station counts, without GPS":
                    "M   Mechanical     E   Electric      /      !   Cycle works      /      Estimated trips, no GPS",14,White,true);
                return;
            }
            float top=H-215;
            var card=R(16,top,698,143);BlockInput(card);Fill(card,LiveSurface,10);
            if(v==null){
                var dock=bikes.stations[bikes.station];
                var data=bikes.Counts.rows[bikes.station];
                Txt(R(34,top+11,635,30),ParisShort(dock.name,57),18,White,true);
                Txt(R(34,top+53,640,24),data.stale?"No recent inventory":!s.Paris?$"{data.Total} bikes   /   {data.free} free docks":$"{data.classic} mechanical     /     {data.electric} electric     /     {data.free} free docks",16,data.stale?Gold:Mint,true);
                string observed=data.reported>0?"Station report   "+ParisVelib.Stamp(data.reported):s.place.Coordinates(dock.position);
                Txt(R(34,top+93,477,28),data.stale?observed:(data.Open?"Rentals open":"Rentals closed")+"   ·   "+
                    (data.Accepts?"Returns open":"No returns")+"   ·   "+observed,13,LiveMuted);
                if(Button(R(535,top+90,157,34),"Close"))bikes.Clear();
                return;
            }
            var c=ParisVelib.ColorOf(v.electric);
            BikeBadge(R(34,top+14,40,30),v.electric);
            Txt(R(86,top+10,383,38),!s.Paris?"Bike share":v.electric?"Vélib   /   Electric":"Vélib   /   Mechanical",18,White,true);
            Txt(R(442,top+11,250,29),bikes.replay?"Replay   ·   Estimated trip":"Station change   ·   Estimated trip",13,bikes.replay?Gold:Mint,true,2);
            float left=37,right=493;
            Fill(R(left,top+60,right-left,4),Solid(0x41525e),2);
            Fill(R(left,top+60,(right-left)*v.distance/v.Length,4),c,2);
            Fill(R(Lerp(left,right,v.distance/v.Length)-6,top+56,12,12),c,6);
            Txt(R(33,top+70,230,23),ParisShort(v.from.name,25),13,LiveMuted);
            Txt(R(266,top+70,231,23),ParisShort(v.to.name,25),13,White,true,2);
            string speed=v.waiting?"Signal wait":(v.speed*3.6f).ToString("F0")+" km/h";
            Txt(R(33,top+101,493,26),speed+"   ·   "+BikeRange(v.Length)+"   ·   "+TransitCountdown(v.remaining)+"   ·   "+
                ParisVelib.Facility[v.kind[v.edge]]+"   ·   "+RoundToInt(v.share*100)+"% cycleways",13,LiveMuted);
            if(Button(R(532,top+51,161,33),bikes.follow?"Pause camera":"Follow bike",bikes.follow))bikes.follow=!bikes.follow;
            if(Button(R(532,top+92,161,33),"All trips")){bikes.Clear();LiveMap(true);}
        }

        void BikePins(LiveParisSession s){
            var bikes=s.velib;
            float right=s.collapsed?W-18:W-LiveWidth-36;
            Vector2 Project(Vector3 p){
                if(s.map)return AtlasPoint(new Vector2(p.x,p.z));
                var v=cam.WorldToScreenPoint(liveParis?.pulse?.atlas?.life?.Raised(p)??p);
                return v.z<=0||v.z>cam.farClipPlane?new Vector2(-200,-200):new Vector2(v.x/scale,H-v.y/scale);
            }
            bool Show(Vector2 p)=>p.x>=34&&p.x<right-18&&p.y>=103&&p.y<H-85&&
                (p.x>737||p.y<H-(bikes.selected!=null||bikes.station>=0?230:136));
            bool Reserve(Rect r){
                if(s.pins.Count>75||r.x<16||r.xMax>right||r.y<84||r.yMax>H-70)return false;
                foreach(var taken in s.pins)if(taken.Overlaps(r))return false;
                s.pins.Add(r);return true;
            }
            if(bikes.showDocks){
                if(bikes.Counts==null)return;
                if(bikes.station>=0){
                    var point=Project(bikes.stations[bikes.station].position);
                    if(Show(point)){
                        var label=R(point.x-118,point.y-47,236,26);
                        Reserve(R(label.x,label.y,label.width,67));
                        Fill(R(point.x-1,point.y-21,2,20),White);
                        Fill(label,LiveSurface,6);Txt(label,ParisShort(bikes.stations[bikes.station].name,30),13,White,true,1);
                        Fill(R(point.x-17,point.y-14,34,28),White,7);
                        var d=bikes.Counts.rows[bikes.station];
                        Fill(R(point.x-15,point.y-12,30,24),d.stale?LiveMuted:d.Total>0?Mint:Gold,6);
                        Txt(R(point.x-15,point.y-12,30,24),d.Open?d.Total.ToString():"–",13,Ink,true,1);
                    }
                }
                for(int i=0;i<bikes.stations.Length;i++){
                    if(i==bikes.station)continue;
                    var p=Project(bikes.stations[i].position);
                    if(!Show(p))continue;
                    var d=bikes.Counts.rows[i];
                    var c=d.Open?d.Total>0?Mint:Gold:LiveMuted;
                    var r=R(p.x-5,p.y-5,10,10);
                    if(bikes.markers&&(s.map?atlasScale>.085f:distance<1200)&&Reserve(R(p.x-17,p.y-14,34,28))){
                        r=R(p.x-15,p.y-11,30,22);
                        Fill(r,c,6);Txt(r,d.Open?d.Total.ToString():"–",12,Ink,true,1);
                    }else{
                        bool hidden=false;
                        foreach(var taken in s.pins)if(taken.Overlaps(r)){hidden=true;break;}
                        if(hidden)continue;
                        Fill(r,Ink,5);Fill(R(p.x-3,p.y-3,6,6),c,4);
                    }
                    BlockInput(r);
                    if(Action(r)){SelectDock(s,i);return;}
                }
                return;
            }
            var ride=bikes.selected;
            if(!bikes.replay&&bikes.markers)
                foreach(var work in bikes.works){
                    var at=Project(work.position);
                    if(!Show(at))continue;
                    var rect=R(at.x-10,at.y-10,20,20);
                    if(!Reserve(rect))continue;
                    Fill(rect,Gold,5);Txt(rect,"!",14,Ink,true,1);BlockInput(rect);
                    if(Action(rect)){bikes.Clear();LiveReport(work);return;}
                }
            if(s.map&&ride!=null&&bikes.lines){
                if(Event.current.type==EventType.Repaint){
                    var a=Project(ride.points[0]);
                    for(int i=1;i<ride.points.Length;i++){
                        var b=Project(ride.points[i]);
                        if(i<ride.points.Length-1&&(a-b).sqrMagnitude<4)continue;
                        var shade=ride.kind[i-1] is 1 or 2 or 5?ParisVelib.ColorOf(ride.electric):LiveMuted;
                        AtlasStroke(a,b,4,shade);a=b;
                    }
                }
                void Pin(ParisVelib.Dock d,string name){
                    var p=Project(d.position);
                    if(!Show(p))return;
                    Fill(R(p.x-5,p.y-5,10,10),Mint,5);
                    var box=R(p.x-83,p.y-35,166,24);
                    if(!bikes.markers||!Reserve(box))return;
                    Fill(box,LiveSurface,5);Txt(box,name+"  "+ParisShort(d.name,17),12,White,true,1);
                }
                Pin(ride.from,"From");Pin(ride.to,"To");
            }
            foreach(var v in bikes.visible){
                if(ride!=null&&v!=ride||!s.map&&distance<46&&ride==v)continue;
                var p=Project(v.position);
                if(!Show(p))continue;
                var c=ParisVelib.ColorOf(v.electric);
                var box=R(p.x-5,p.y-5,10,10);
                if(bikes.markers&&(ride==v||(s.map?atlasScale>.09f:distance<575))&&Reserve(R(p.x-15,p.y-14,30,28))){
                    box=R(p.x-12,p.y-11,24,22);BikeBadge(box,v.electric);
                }else{
                    Fill(box,Ink,5);Fill(R(p.x-3.3f,p.y-3.3f,6.6f,6.6f),c,4);
                }
                BlockInput(box);
                if(Action(box)){BikeFocus(s,v);return;}
            }
        }
    }
}
