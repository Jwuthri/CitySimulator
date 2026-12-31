using System;
using System.Globalization;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        void LocalConditions(LiveParisSession s){
            if(s.tracking)return;
            var w=s.weather.current;
            var card=R(16,90,337,s.conditions?283:46);
            BlockInput(card);Fill(card,LiveSurface,10);
            string title=w==null?s.history.Replay||s.weather.readings.Count>0?"No recent weather report":"Weather · "+s.weather.feed.Status(s.data.now):
                $"{w.temperature:0} °C   ·   {w.condition}   ·   {w.wind:0} km/h";
            Txt(R(31,96,282,32),title,15,White,true);
            Txt(R(307,96,34,32),s.conditions?"−":"+",20,Mint,true,1);
            if(Action(R(16,90,337,46),"Weather and pedestrians")){s.conditions=!s.conditions;return;}
            if(!s.conditions)return;
            if(s.place.id!=12)PulseCard(s);
            string age=w==null?"Neutral sky until a report is available":
                w.station+"   ·   "+s.place.Local(DateTimeOffset.FromUnixTimeSeconds(w.at)).ToString("d MMM HH:mm",CultureInfo.InvariantCulture)+
                "   ·   "+ParisFeed.Age(s.data.ViewNow-w.at);
            Txt(R(31,136,304,25),age,14,AirBlue,true);
            Txt(R(31,163,311,23),w==null?"NOAA   /   Airport weather observations":
                $"Cloud {w.cloud:P0}   ·   Visibility {w.visibility:0.#} km   ·   Wet {s.weather.wet:P0}",13,LiveMuted);
            if(Button(R(30,195,146,33),s.daylight?"Day preview   N":"Local sun   N",s.daylight))s.daylight=!s.daylight;
            if(Button(R(182,195,157,33),s.weatherHistory?"Street activity":"Past weather",s.weatherHistory))s.weatherHistory=!s.weatherHistory;
            if(s.weatherHistory){WeatherArchive(s);return;}
            Fill(R(31,239,307,1),Line);
            var walk=s.walks;
            bool street=!s.map&&distance<=360&&!ParisWorld.Outside(focus);
            Txt(R(31,248,310,23),!walk.enabled?"Pedestrians off":street?$"{walk.visible:N0} estimated pedestrians nearby":
                "Zoom in to see estimated pedestrians",15,White,true);
            Txt(R(31,274,309,23),street&&walk.profiles!=null&&walk.nearest!=null?
                ParisShort(walk.nearest.name,18)+$" · ~{walk.entries:N0} entries/h":
                walk.profiles!=null?"IDFM   ·   "+walk.profiles.edition+"   ·   Typical station entries":
                "Street activity model   ·   OpenStreetMap",13,LiveMuted);
            if(Button(R(30,311,146,40),walk.enabled?"Walkers on":"Walkers off",walk.enabled))walk.enabled=!walk.enabled;
            if(Button(R(182,311,157,40),s.Paris?"Châtelet":"Street view")){
                LiveHome();s.tab=0;walk.enabled=true;
                var at=s.Paris?ParisGeo.World(48.85864,2.34765):ParisGeo.Centre;
                if(!s.Paris&&walk.places!=null){
                    float best=float.MaxValue;
                    foreach(var p in walk.places){
                        if(p.kind>1)continue;
                        float d=(p.point-at).sqrMagnitude;
                        if(d<best){best=d;goal=p.point;}
                    }
                    if(best<float.MaxValue)at=goal;
                }
                LiveLook(at,85,25,45);
            }
        }

        void WeatherArchive(LiveParisSession s){
            var data=s.data;
            var current=s.weather.current;
            string station=current?.station;
            Txt(R(31,232,224,23),station==null?"No station at this time":station+"    /    past 24 h intervals",13,White,true);
            if(Button(R(250,231,89,25),"NOAA"))Application.OpenURL("https://aviationweather.gov/data/metar/?id="+s.place.stations);
            for(int i=1;i<=6;i++){
                double target=data.ViewNow-86400*i;
                var prior=station==null?null:ParisWeather.Prior(s.weather.readings,station,target);
                float x=30+(i-1)%3*104,y=260+(i-1)/3*37;
                Rect cell=R(x,y,100,33);
                if(prior==null||prior.at<data.now-ParisHistory.Window){
                    Txt(cell,$"−{i} d   —",13,LiveMuted,false,1);continue;
                }
                if(Button(cell,$"−{i} d  {prior.temperature:0}°"))s.history.Seek(prior.at,data.now);
                if(cell.Contains(mouseUI)){
                    string at=s.place.Local(DateTimeOffset.FromUnixTimeSeconds(prior.at)).ToString("d MMM HH:mm zzz",CultureInfo.InvariantCulture);
                    tip=$"{station}   {at}   {prior.condition}   {prior.wind:0} km/h";
                }
            }
            Txt(R(31,335,307,26),"Select a report to replay. A dash means no data.",12,LiveMuted);
        }

        void ReplayBar(LiveParisSession s){
            var h=s.history;
            float y=H-51;
            if(Button(R(24,y,80,31),h.playing?"Pause":"Play",h.playing))h.playing=!h.playing;
            if(Button(R(109,y,66,31),h.speed+"×"))h.speed=h.speed==1?10:h.speed==10?60:h.speed==60?300:h.speed==300?900:h.speed==900?3600:1;
            if(Button(R(181,y,66,31),"−15 m"))h.Seek(h.cursor-900,s.data.now);
            if(Button(R(253,y,66,31),"+15 m"))h.Seek(h.cursor+900,s.data.now);
            var track=R(338,y,W-886,33);
            float start=track.x,width=track.width;
            double now=s.data.now;
            float X(double t)=>start+width*Clamp01((float)((t-now)/ParisHistory.Window+1));
            Fill(R(start,y+13,width,5),Line,2);
            for(int j=0;j<=28;j++){
                float x=start+j*width/28;
                Fill(R(x,y+10,1,10),LiveMuted);
                if(j%4==0)Txt(R(x-25,y+17,50,16),j==28?"Now":$"−{7-j/4} d",11,LiveMuted,false,1);
            }
            void Track(string key,Color32 c,float top,double gap){
                var log=h.Log(key);
                if(log.Count==0)return;
                double a=log[0],b=a;
                for(int i=1;i<=log.Count;i++){
                    if(i<log.Count&&log[i]-b<=gap){b=log[i];continue;}
                    Fill(R(X(a),top,Max(2,X(b+gap)-X(a)),2),c);
                    if(i<log.Count)a=b=log[i];
                }
            }
            Track("service",White,y,180);Track("air",AirBlue,y+3,100);Track("bikes",Mint,y+6,195);
            Track("city",Gold,y+9,s.place.Expiry);Track("road",Gold,y+9,900);
            float pos=X(h.cursor);
            Fill(R(start,y+13,pos-start,5),Mint,2);Fill(R(pos-3,y+1,6,21),White,3);
            if(Action(track,"Drag to rewind the last seven days"))h.drag=true;
            if(h.drag){
                if(Event.current.type!=EventType.Repaint&&Event.current.type!=EventType.Layout)
                    h.Seek(now-ParisHistory.Window*(1-Clamp01((mouseUI.x-start)/width)),now);
                if(!Input.GetMouseButton(0))h.drag=false;
            }
            float left=W-528;
            void Channel(string name,bool has,float dx,Color32 color){
                Txt(R(left+dx,y,120,30),name+(has?"  ✓":"  —"),13,has?color:Muted,true,1);
            }
            Channel("Aircraft",s.data.HasSky,0,AirBlue);
            Channel("Bikes",s.velib?.Counts!=null,119,Mint);
            Channel(s.place.id==9?"Counts":s.place.id==7?"Works":"Incidents",s.data.HasEvents,234,Gold);
            if(Button(R(W-154,y,128,31),"Go live"))h.Seek(0,now);
            if(R(left,y,358,31).Contains(mouseUI))tip="A dash means no local recording for this time.";
        }

        void CitySources(LiveParisSession s,float x,float y){
            var n=s.transit?.localNetwork;
            void Row(string title,string detail){
                Txt(R(x,y,342,22),title,15,Mint,true);
                Txt(R(x,y+24,342,39),detail,13,White);y+=69;
            }
            if(s.place.id!=12)Row(s.place.operatorName,n==null?"Timetable unavailable":TransitDates(n)+"\n"+(n.archive?"Archived weekday":"Scheduled")+" · Estimated positions");
            Row("Streets and people   /   OpenStreetMap","Road width, mapped places and local hour.\nEstimated crowds and vehicle density.");
            if(s.place.bikes!=null)Row("Bike share   /   CityBikes","Station inventory every 90 seconds.\nEstimated rides on mapped connections.");
            Row("Airspace   /   adsb.lol","ADS-B observations within 65 NM.\nMotion estimated up to 30 seconds.");
            Row("Weather   /   NOAA Aviation Weather Center",s.place.stations+"   ·   Every 10 min\nLatest available airport reports");
            Row(s.place.id==9?"MLIT Traffic API   ·   Indicative only":"Road notices",s.place.id>9?"No verified public incident feed connected.":
                s.place.Provider+"   ·   Every "+s.place.Interval/60+" min");
            if(s.place.bikes!=null&&Button(R(x,y,161,33),"CityBikes"))Application.OpenURL("https://citybik.es/");
            if(Button(R(x+167,y,175,33),"Map credits"))Application.OpenURL("https://www.openstreetmap.org/copyright");
        }
        static readonly string[] PlaceKinds={"Rail","Bus","Shops","Dining","Work","Culture","Health","Parks"};
        void PlacesBoard(LiveParisSession s,float x,float y){
            var points=s.walks.places;
            if(points==null){Txt(R(x,y,342,32),"Local places unavailable",14,LiveMuted);return;}
            for(int i=0;i<PlaceKinds.Length;i++)
                if(Button(R(x+86*(i%4),y+36*(i/4),82,32),PlaceKinds[i],s.poiKind==i)){
                    s.poiKind=i;s.nearby.Clear();s.page=0;
                }
            y+=81;
            var center=s.map?new Vector3(atlasCenter.x,0,atlasCenter.y):focus;
            if(s.nearby.Count==0||(center-s.lastLocation).sqrMagnitude>90*90){
                s.nearby.Clear();s.lastLocation=center;
                foreach(var p in points)if(p.kind==s.poiKind)s.nearby.Add(p);
                s.nearby.Sort((a,b)=>(a.point-center).sqrMagnitude.CompareTo((b.point-center).sqrMagnitude));
            }
            Txt(R(x,y,342,25),$"{s.nearby.Count:N0} places   ·   OpenStreetMap",15,Mint,true);y+=32;
            if(s.data.volumes!=null){
                ParisFeeds.Volume nearest=null;float best=float.PositiveInfinity;
                foreach(var site in s.data.volumes.sites){
                    float d=(site.Position-center).sqrMagnitude;
                    if(d>=best||site.Rate(s.data.local.Hour)<=0)continue;
                    best=d;nearest=site;
                }
                if(nearest!=null){
                    var box=R(x,y,342,61);
                    Fill(box,Solid(0x233741),6);
                    Txt(R(x+9,y+3,320,24),s.data.volumes.source+"   ·   "+BikeRange(Sqrt(best)),13,AirBlue,true);
                    string unit=nearest.daily>0?"vehicles/day":"vehicles/h";
                    Txt(R(x+9,y+30,320,24),ParisShort(nearest.name,17)+$"   ·   ~{nearest.Rate(s.data.local.Hour):N0} "+unit,13,White);
                    if(Action(box,"Visit historical traffic count")){s.map=false;LiveLook(nearest.Position,132,18,53);return;}
                    y+=65;
                }
            }
            int take=Max(1,FloorToInt((H-134-y)/49)),pages=Max(1,CeilToInt((float)s.nearby.Count/take));
            s.page=Clamp(s.page,0,pages-1);
            for(int i=s.page*take;i<Min((s.page+1)*take,s.nearby.Count);i++){
                var p=s.nearby[i];var box=R(x,y,342,48);
                ListRow(box,false);Txt(R(x+5,y,260,47),ParisShort(p.name,29),14,White,true);
                Txt(R(x+263,y,74,47),BikeRange((center-p.point).magnitude),13,LiveMuted,true,2);
                if(Action(box)){s.map=false;s.page=0;LiveLook(p.point,93,25,43);return;}
                y+=49;
            }
            if(Button(R(x,H-120,95,33),"Previous"))s.page=(s.page+pages-1)%pages;
            Txt(R(x+97,H-120,148,33),$"{s.page+1}  /  {pages}",14,Muted,true,1);
            if(Button(R(x+247,H-120,95,33),"Next"))s.page=(s.page+1)%pages;
        }
    }
}
