using System;
using System.Globalization;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        static readonly Color32 AirBlue=Solid(0x91ceff),LiveSurface=Solid(0x171c23,244),LiveMuted=Solid(0xbac1c8);
        const float LiveWidth=374;
        static Color32 ReportColor(ParisIncident r)=>r.Rank<2?Rose:r.Rank==2?Solid(0xff8566):r.Rank==3?Solid(0xff6d8b):Gold;
        static string FlightText(ParisFlight p)=>p.feet.ToString("N0")+" ft   ·   "+RoundToInt(p.knots)+" kt   ·   "+RoundToInt(p.bearing)+"°";
        static string RoadTime(LiveParisSession s,ParisArc a){
            var data=s.data;
            if(data.forecast!=null)return data.forecast.Label;
            var start=a.fromLastWeek||a.fromComparable?ParisGeo.Local(data.end.AddHours(-1)).DateTime:data.monday.AddHours(ParisGeo.Hour(data.local));
            return start.ToString("ddd d MMM yyyy  HH:mm",CultureInfo.InvariantCulture);
        }
        void LiveParisHud(){
            var s=liveParis;
            var data=s.data;
            float right=W-LiveWidth-16;
            if(s.map)RegionTerrain();
            LivePins(s);
            PlacePin();
            PlaceControls();
            var header=R(16,14,W-32,62);
            BlockInput(header);Fill(header,LiveSurface,11);
            Fill(R(34,33,26,25),Solid(0x245456),6);
            Fill(R(42,41,10,10),Mint,6);
            Txt(R(71,21,131,45),RealRegion.Current.unionSquare?"Union Square":s.history.Replay?s.place.name:s.Paris?"Live Paris":s.place.name,s.Paris?23:s.place.name.Length>10?16:20,White,true);
            Fill(R(204,29,1,32),Line);
            var displayTime=s.DisplayTime;
            Txt(R(222,23,105,25),displayTime.ToString("HH:mm:ss"),19,s.history.Replay?Gold:White,true);
            Txt(R(222,47,165,18),displayTime.ToString("ddd d MMM · ",CultureInfo.InvariantCulture)+(s.history.Replay?"REPLAY":displayTime.ToString("zzz")),12,LiveMuted);
            if(Button(R(376,27,105,36),"City   3D",!s.map)&&s.map){if(destination!=null||s.Transit||s.Boats||s.Bikes||s.Layers)LiveMap(false);else LiveHome();}
            if(Button(R(488,27,149,36),"Regional map   M",s.map))LiveMap(!s.map);
            if(s.Drainage){
                if(!s.map&&Button(R(661,27,237,36),s.drains.storm.active?(s.drains.overlay?"Hide pipe diagram":"Show pipe diagram"):s.drains.overlay?"Hide drainage overlay":"Show drainage overlay",s.drains.overlay))
                    s.drains.overlay=!s.drains.overlay;
            }else if(s.Bikes){
                var bikes=s.velib;
                if(Button(R(661,27,120,36),bikes.lines?"Routes on":"Routes off",bikes.lines))bikes.lines=!bikes.lines;
                if(Button(R(788,27,110,36),bikes.markers?"Labels on":"Labels off",bikes.markers))bikes.markers=!bikes.markers;
            }else if(s.Boats){
                var boats=s.seine;
                if(Button(R(661,27,120,36),boats.lines?"Routes on":"Routes off",boats.lines))boats.lines=!boats.lines;
                if(Button(R(788,27,110,36),boats.markers?"Labels on":"Labels off",boats.markers))boats.markers=!boats.markers;
            }else if(s.Transit){
                var transit=s.transit;
                if(Button(R(661,27,120,36),transit.routes?"Routes on":"Routes off",transit.routes))transit.routes=!transit.routes;
                if(Button(R(788,27,110,36),transit.markers?"Labels on":"Labels off",transit.markers))transit.markers=!transit.markers;
            }else{
                if(!s.Paris&&s.place.id is >=6 and <=9)
                    Txt(R(655,24,132,40),s.place.Provider+"  ·  "+(data.Replay?data.HasEvents?"Recorded":"Gap":data.city.Status(data.now)),12,LiveMuted,true,1);
                if(s.Paris&&Button(R(661,27,120,36),s.colors?"Flow on":"Flow off",s.colors))s.colors=!s.colors;
                if(Button(R(788,27,110,36),s.showPins?"Pins on":"Pins off",s.showPins))s.showPins=!s.showPins;
            }
            if(Button(R(905,27,147,36),s.history.Replay?"Return to live":"Replay   ·   7 d",s.history.Replay)){
                s.history.Seek(s.history.Replay?0:data.now-3600,data.now);
                s.daylight=false;s.riverPreview=false;
            }
            LocalConditions(s);
            if(Button(R(W-337,27,92,36),"Home   H"))LiveHome();
            if(Button(R(W-238,27,201,36),s.playable?"Back to game":"Return to my city")){
                if(s.playable)s.resumeGame=true;else s.exit=true;
            }
            if(s.history.Replay)s.health.open=false;
            if(s.health.open)DataHealthBoard(s);
            else if(!s.collapsed)LiveBoard(s,right);
            else{
                var r=R(W-189,90,171,40);BlockInput(r);
                if(PrimaryButton(r,"Show activity"))s.collapsed=false;
            }
            if(!s.health.open)LiveDetail(s);
            var bar=R(16,H-57,W-32,43);BlockInput(bar);Fill(bar,LiveSurface,8);
            if(s.history.Replay){ReplayBar(s);return;}
            float x=33;
            void Health(string tag,ParisFeed feed,float span){
                var c=feed.issue!=null?Gold:feed.last>0?Mint:Muted;
                Fill(R(x,H-40,8,8),c,4);
                Txt(R(x+15,H-50,span-17,28),tag+"   "+feed.Status(data.now),13,c,true);x+=span;
            }
            if(s.Paris){Health("Paris",data.city,205);Health("Bison Futé",data.national,242);}
            else{Health("Weather",s.weather.feed,205);if(s.velib!=null)Health("CityBikes",s.velib.feed,220);}
            Health("ADS-B",data.air,215);
            Txt(R(x,H-50,Min(505,W-x-344),28),!s.Paris?s.Transit?s.place.operatorName+"   ·   "+
                (s.transit.network.archive?"Archive":"Schedule")+"   ·   "+s.transit.network.serviceDate.ToString("d MMM yyyy"):
                s.place.id==9?"MLIT Traffic API   ·   Estimates   ·   No MLIT endorsement":s.Bikes?"CityBikes   ·   "+s.place.bikes+"   ·   Estimated trips":"Estimated cars and pedestrians   ·   OpenStreetMap":s.Layers?"Open data   ·   "+(s.layers.active?.host??"Public catalogues"):s.Bikes?BikeCredit(s.velib):s.Boats?(s.riverPreview?"Seine   ·   Afternoon preview   ·   Estimated positions":s.seine.CanUseBoard?"Seine   ·   Batobus departure board + schedules":"Seine   ·   Operator schedules   ·   Estimated positions"):
                s.Transit?TransitCredit(s.transit.network):data.forecast!=null||data.measured+data.comparable>0?data.CounterLabel:
                "Traffic archive   ·   Week of "+data.monday.ToString("dd MMM yyyy",CultureInfo.InvariantCulture)+
                (data.counts.issue!=null?"   ·   "+data.counts.issue:data.counts.Busy?"   ·   Loading counters":""),
                13,LiveMuted);
            if(Button(R(W-338,H-51,126,31),"Data health",s.health.open))s.health.Toggle();
            if(Button(R(W-208,H-51,175,31),"Sources & accuracy",!s.health.open&&s.tab==3)){
                s.health.open=false;
                s.transit?.Clear();s.seine?.Clear();s.velib?.Clear();s.layers?.Clear();s.tab=3;s.collapsed=false;s.page=0;
            }
        }
        void LiveBoard(LiveParisSession s,float right){
            var data=s.data;
            float top=90,x=right+16;
            var panelRect=R(right,top,LiveWidth,H-161);BlockInput(panelRect);
            Fill(panelRect,LiveSurface,11);Outline(panelRect,Line,11);
            bool drains=s.drains!=null;
            if(drains&&Button(R(x+119,top+10,79,32),"Drains",s.Drainage))OpenDrainage(s);
            if(!s.Paris){
                if(Button(R(x,top+10,drains?114:295,32),drains?"Sources":s.updates.problem??(s.updates.WorldRunning?"Refreshing local data…":"Sources and coverage"),s.tab==3)){
                    s.tab=3;s.transit?.Clear();s.velib?.Clear();
                }
            }else if(Button(R(x,top+10,drains?114:173,32),drains?ParisShort(s.updates.Status,14):s.updates.Status,s.tab==8)){
                s.transit?.Clear();s.seine?.Clear();s.velib?.Clear();s.layers?.Clear();
                s.tab=8;s.page=0;
            }
            if(!s.history.Replay&&s.layers!=null&&Button(R(x+(drains?203:178),top+10,drains?92:117,32),"Open data",s.Layers)){
                s.transit?.Clear();s.seine?.Clear();s.velib?.Clear();
                s.tracking=s.pan=false;s.incident=s.flight=null;s.road=null;s.tab=7;s.page=0;
                if(!s.map)LiveMap(true);
            }
            if(Sym(R(right+LiveWidth-48,top+10,32,32),24,"Collapse"))s.collapsed=true;
            float y=top+57;
            void Tab(int id,string text,float offset,float width){
                if(Button(R(x+offset,y,width,36),text,s.tab==id)){
                    if(id!=4)s.transit?.Clear();
                    s.seine?.Clear();s.velib?.Clear();s.layers?.Clear();
                    s.tab=id;s.page=0;
                    if(id!=2&&s.tracking)LiveHome();
                    if(id!=0)s.road=null;
                    if(id!=1)s.incident=null;
                    if(s.Boats)LiveMap(true);
                    if(s.tab==1&&s.place.id==9){LiveMap(true);atlasScale=.018f;}
                    if(s.Bikes){
                        var bikes=s.velib;
                        bikes.manual=false;bikes.showDocks=!s.Paris;bikes.type=0;
                        bikes.SetReplay(!bikes.Ready);LiveMap(true);
                    }
                }
            }
            if(s.place.id==12){
                Tab(0,"Places",0,161);Tab(2,"Flights",167,165);
            }else if(!s.Paris){
                Tab(0,"Places",0,63);Tab(4,"Transit",66,67);Tab(6,"Bikes",136,55);
                if(s.place.id is >=6 and <=9)Tab(1,s.place.id==9?"Counts":s.place.id==7?"Works":"Incidents",194,79);
                Tab(2,"Flights",276,66);
            }else{
            Tab(0,"Traffic",0,53);Tab(4,"Transit",56,59);Tab(5,"Boats",118,48);
            Tab(6,"Vélib",169,45);Tab(1,"Incidents",217,69);Tab(2,"Flights",289,53);
            }
            y+=49;
            if(s.Drainage){DrainageBoard(s,x,y);return;}
            if(!s.Paris&&s.tab==0){PlacesBoard(s,x,y);return;}
            if(!s.Paris&&s.tab==3){CitySources(s,x,y);return;}
            if(s.tab==8){
                var u=s.updates;
                Txt(R(x,y,342,29),"Automatic data updates",18,White,true);
                y+=35;
                Txt(R(x,y,342,24),"Checked when you open Live Paris",14,LiveMuted);
                y+=33;
                float step=Min(63,(H-y-158)/8);
                for(int i=0;i<ParisUpdates.Groups.Length;i++){
                    string job=ParisUpdates.Groups[i];
                    bool running=u.active==job&&u.Running;
                    Txt(R(x,y,215,23),ParisUpdates.Names[i],15,White,true);
                    Txt(R(x+218,y,124,23),i<2?"Daily":i>=6?"Every 30 days":"Weekly",13,LiveMuted,false,2);
                    string info=running?"Downloading and checking…":u.Info(i);
                    Txt(R(x,y+21,342,22),info,13,info.Contains("failed")?Gold:Mint);
                    y+=step;
                }
                Txt(R(x,y,342,59),"Keep exploring while data downloads.\nIf a source fails, the last usable edition stays.\nReopen Live Paris for new map geometry.",13,LiveMuted);
                return;
            }
            if(s.Layers){LayerBoard(s,x,y);return;}
            if(s.tab==6){
                if(s.Bikes)BikeBoard(s,x,y);
                else Txt(R(x,y,341,57),"Bike network unavailable.",14,LiveMuted);
                return;
            }
            if(s.tab==5){
                if(s.Boats)SeineBoard(s,x,y);
                else Txt(R(x,y,341,57),"Seine routes unavailable.",14,LiveMuted);
                return;
            }
            if(s.tab==4){
                if(s.Transit)TransitBoard(s,x,y);
                else Txt(R(x,y,341,57),"Transit schedule unavailable.",14,LiveMuted);
                return;
            }
            if(s.tab==3){
                void Row(string title,string detail,float h=36){
                    Txt(R(x,y,344,21),title,15,Mint,true);y+=21;
                    Txt(R(x,y,342,h),detail,13,White);y+=h+2;
                }
                Row("Traffic   /   Paris Data · ODbL","Same hour 1–4 weeks ago, then archive.\nVehicles and speeds are simulated.");
                if(s.transit!=null)Row("Transit   /   Île-de-France Mobilités","GTFS estimates   ·   Licence Mobilité\n"+TransitDates(s.transit.localNetwork)+"   ·   Scheduled estimates.");
                if(s.transit?.mainline!=null)Row("SNCF   /   Eurostar   /   Train Nomade",
                    TransitDates(s.transit.mainline)+"   ·   Scheduled\n65 km approaches   ·   OSM   ·   ODbL / LO 2.0");
                if(s.seine!=null)Row("Seine   /   Batobus and sightseeing boats","Timetables and Batobus countdowns when fresh.\nEstimated routes and positions. No GPS tracks.");
                if(s.velib!=null)Row("Vélib’ Métropole   /   Paris Data · ODbL","Trips inferred from recent station reports.",20);
                Row("Paris road events   /   ODbL","Updates every 5 minutes. Reports cover works,\nclosures and restrictions. Pins may coincide.");
                string edition=data.bulletin==default?"Waiting for bulletin":
                    (Math.Abs(data.now-data.bulletin.ToUnixTimeSeconds())>1800?"Expired ":"Bulletin ")+ParisGeo.Local(data.bulletin).ToString("HH:mm");
                Row("Bison Futé   /   Licence Ouverte 2.0","National roads within 60 km, checked every 3 min.\n"+edition+"   ·   No dispatch data.");
                Row("Aircraft   /   adsb.lol · ODbL","65 NM radius. Estimated motion up to 30 s.\nGeneric models. Up to 480 requests a day.");
                Row("© OpenStreetMap contributors · ODbL","OpenFreeMap   /   © OpenMapTiles",20);
                if(Button(R(x,y,162,32),"Paris Data"))Application.OpenURL("https://opendata.paris.fr/explore/assets/circulation_evenement/");
                if(Button(R(x+170,y,172,32),"Aircraft data"))Application.OpenURL("https://www.adsb.lol/docs/open-data/api");
                y+=32;
                if(Button(R(x,y,162,32),"Bison Futé"))Application.OpenURL("https://transport.data.gouv.fr/datasets/evenements-routiers-sur-le-reseau-routier-national-non-concede");
                if(Button(R(x+170,y,172,32),"Map credits"))Application.OpenURL("https://www.openstreetmap.org/copyright");
                return;
            }
            var target=s.map?new Vector3(atlasCenter.x,0,atlasCenter.y):focus;
            if(s.tab==0&&(s.listRevision!=data.revision||(s.listCenter-target).sqrMagnitude>70*70)){
                s.listed.Clear();
                foreach(var a in data.arcs)if(a.current.Valid)s.listed.Add(a);
                s.listed.Sort((a,b)=>(a.center-target).sqrMagnitude.CompareTo((b.center-target).sqrMagnitude));
                s.listRevision=data.revision;s.listCenter=target;
            }
            int total=s.tab==0?s.listed.Count:s.tab==1?data.reports.Count:data.planes.Count;
            string title=s.tab switch {0=>"Nearest measured sections",1=>data.reports.Count+(s.place.id==9?" traffic counters":s.place.id==7?" permitted work sites":" reported road events"),_=>data.planes.Count+" airborne within 65 NM"};
            string sub=s.tab switch {0=>s.traffic.SceneCount>0?"Simulated vehicles and roadside scenes":"Hourly counts   ·   Simulated vehicles",1=>s.place.id==9?"MLIT   ·   5 min volumes   ·   ~20 min delay":s.place.id==7?"NYC DOT   ·   Work dates, actual hours vary":"Active only   ·   Crashes and hazards first",_=>"Observed tracks   ·   Estimated positions"};
            Txt(R(x,y,342,24),title,16,White,true);Txt(R(x,y+24,342,23),sub,13,LiveMuted);
            y+=58;
            float row=56;
            int take=Max(1,FloorToInt((H-134-y)/row));
            int pages=Max(1,CeilToInt((float)total/take));
            s.page=Clamp(s.page,0,pages-1);
            if(total==0&&data.Replay){
                string msg=(s.tab==2?data.HasSky:data.HasEvents)?"No active observations at this time.":"No recording for this time. Live mode records\nwhile open and keeps the last seven days.";
                Txt(R(x,y+14,340,53),msg,14,LiveMuted);
            }else if(total==0){
                Txt(R(x,y+14,340,53),s.tab==2?data.air.last==0?"Waiting for ADS-B observations.":"No recent airborne positions.\nQuiet skies or limited receiver coverage.":
                    data.city.last+data.national.last==0?data.city.issue==null?"Waiting for road feeds.":data.place.Provider+"   ·   "+data.city.issue:"No active reports in the latest sample.",14,LiveMuted);
            }
            for(int j=s.page*take;j<Min(total,(s.page+1)*take);j++){
                var box=R(x-4,y,350,row-3);
                string text,note,value;
                Color32 tint;bool active;
                if(s.tab==0){
                    var a=s.listed[j];
                    text=a.name;note=a.Heading+"  ·  "+a.current.count.ToString("N0")+" veh/h   ·   "+(a.current.simulated?"Simulated":a.fromLastWeek?"Last week":a.fromComparable?data.comparableWeeks+" weeks ago":"Archive");
                    value=ParisFlow.Levels[a.Level];tint=Solid(ParisFlow.Paint[a.Level]);active=s.road==a;
                }else if(s.tab==1){
                    var r=data.reports[j];
                    text=r.road;note=r.provider+"   ·   "+ParisGeo.Km(r.position).ToString("F1")+" km";
                    value=r.kind;tint=ReportColor(r);active=r.key==s.incident;
                }else{
                    var f=data.planes[j];
                    text=f.call+"   "+f.type;note=FlightText(f);value=ParisGeo.Km(f.position).ToString("F0")+" km";
                    tint=AirBlue;active=f.key==s.flight;
                }
                ListRow(box,active);
                Fill(R(x+1,y+10,4,32),tint,2);
                Txt(R(x+15,y+4,236,24),ParisShort(text,27),14,White,true);
                Txt(R(x+15,y+26,317,23),note,13,LiveMuted);
                Txt(R(x+236,y+4,99,24),value,13,tint,true,2);

                if(Action(box)){
                    if(s.tab==0)LiveStreet(s.listed[j],true);
                    else if(s.tab==1)LiveReport(data.reports[j]);
                    else LivePlane(data.planes[j]);
                    return;
                }
                y+=row;
            }
            y=H-120;
            if(Button(R(x,y,95,33),"Previous"))s.page=(s.page+pages-1)%pages;
            Txt(R(x+97,y,148,33),$"{s.page+1}  /  {pages}",14,Muted,true,1);
            if(Button(R(x+247,y,95,33),"Next"))s.page=(s.page+1)%pages;
        }

        void LiveDetail(LiveParisSession s){
            if(s.Drainage)return;
            if(s.Layers){LayerDetail(s);return;}
            if(s.Bikes){BikeDetail(s);return;}
            if(s.Boats){SeineDetail(s);return;}
            if(s.Transit){TransitDetail(s);return;}
            var plane=s.Plane;var report=s.Report;var road=s.road;
            string title,source,desc,extra;Color32 color;
            if(plane!=null){
                title=plane.call+"   /   "+plane.type;color=AirBlue;
                var p=s.data.Locate(plane,out _);
                double age=s.data.ViewNow-plane.timestamp;
                source="ADS-B   ·   "+ParisFeed.Age(age)+(age>30?"   ·   Frozen":"   ·   Estimated");
                desc=FlightText(plane)+"   ·   "+RoundToInt(plane.climb).ToString("+#;-#;0")+" ft/min";
                extra=s.place.Coordinates(p)+"    ·    "+ParisGeo.Km(p).ToString("F1")+" km from centre";
                if(plane.runway!=null)extra=(plane.climb>100?"Likely departure · ":"Likely approach · ")+plane.runway;
                if(s.tracking)FlightInset(plane,p);
            }else if(report!=null){
                title=report.kind+"   /   "+report.road;color=ReportColor(report);source=report.provider;
                desc=string.IsNullOrWhiteSpace(report.note)?s.place.Coordinates(report.position):report.note;
                string Date(DateTimeOffset t)=>s.place.Local(t).ToString("dd MMM yyyy HH:mm",CultureInfo.InvariantCulture);
                extra=Date(report.from)+(report.until==DateTimeOffset.MaxValue?"   ·   End unknown":"   –   "+Date(report.until));
            }else if(road!=null&&road.current.Valid){
                title=road.name;color=Solid(ParisFlow.Paint[road.Level]);source=RoadTime(s,road)+"   ·   1 h";
                desc=road.current.simulated?$"{road.current.count:N0} simulated vehicles/h    ·    {road.current.delay:F1} s queue delay":
                    $"{road.current.count:N0} vehicles/h    ·    {road.current.occupancy:F1}% occupancy    ·    {ParisFlow.Levels[road.current.level]}";
                extra=(road.impact!=null?"Reported "+road.impact.kind.ToLowerInvariant()+"   ·   ":"")+"Modeled speed "+RoundToInt(ParisFlow.Speed(road)*3.6f)+" km/h   ·   Counter "+road.id;
            }else{
                var bar=R(16,H-124,638,52);BlockInput(bar);Fill(bar,LiveSurface,9);
                if(s.map){
                    Txt(R(33,H-115,599,34),"Drag or scroll to explore   ·   Select a flight to follow it in 3D",14,White,true);
                }else if(s.colors){
                    for(int i=0;i<4;i++){
                        Fill(R(33+i*113,H-102,15,6),Solid(ParisFlow.Paint[i]),3);
                        Txt(R(55+i*113,H-116,90,35),ParisFlow.Levels[i],13,White,true);
                    }
                    Txt(R(477,H-116,164,35),"Select a road",14,Mint,true,1);
                }else Txt(R(33,H-116,590,35),"WASD   Move      Q / E   Rotate      Scroll   Zoom      F2   Hide controls",14,White,true);
                return;
            }
            float h=report!=null?169:125;
            float top=H-72-h;
            var r=R(16,top,664,h);BlockInput(r);Fill(r,LiveSurface,10);
            Fill(R(32,top+17,4,23),color,2);
            Txt(R(47,top+9,364,36),ParisShort(title,35),18,White,true);
            Txt(R(391,top+9,270,36),source,13,color,true,2);
            bool wrap=label.wordWrap;
            label.wordWrap=true;
            Txt(R(35,top+43,620,h-89),desc,14,White);
            label.wordWrap=wrap;
            Txt(R(35,top+h-43,503,34),extra,13,LiveMuted);
            if(Button(R(524,top+h-44,138,33),plane!=null?"Stop following":"Overview"))LiveHome();
        }

        void PlaneSymbol(Vector2 p,float bearing){
            var matrix=GUI.matrix;
            GUI.matrix=matrix*Matrix4x4.TRS(p,Quaternion.Euler(0,0,bearing),Vector3.one);
            Fill(R(-2,-12,4,23),AirBlue,2);Fill(R(-12,-4,24,4),AirBlue,2);Fill(R(-5,6,10,3),AirBlue,1);
            GUI.matrix=matrix;
        }
        void FlightInset(ParisFlight plane,Vector3 pos){
            var card=R(16,90,260,291);
            BlockInput(card);
            if(Action(card)){LiveMap(true);return;}
            if(Event.current.type!=EventType.Repaint)return;
            Fill(card,LiveSurface,11);
            var box=R(26,100,240,240);
            float span=Clamp(ParisGeo.Km(pos)*2400,56000,320000);
            float extent=span>205000?930000:205000;
            float z=span/extent;
            GUI.DrawTextureWithTexCoords(box,liveParis.sky.Terrain(extent>205000?0:1),R(.5f-z/2,.5f-z/2,z,z));
            Vector2 Point(Vector3 p)=>box.center+new Vector2(p.x-4088,4088-p.z)*(box.width/span);
            void Mark(Vector3 p,string name){
                var at=Point(p);
                Fill(R(at.x-3,at.y-3,6,6),Mint,3);
                Txt(R(at.x+6,at.y-10,54,20),name,12,White,true);
            }
            Mark(ParisGeo.Centre,liveParis.place.name);
            if(liveParis.Paris&&span<155000){
                Mark(ParisGeo.World(49.0097,2.5479),"CDG");
                Mark(ParisGeo.World(48.7262,2.3652),"ORY");
            }
            GUI.BeginGroup(box);
            var track=Point(plane.position)-box.position;
            if(plane.trail!=null)for(int i=plane.trail.Count-1;i>=0;i--){
                var next=Point(plane.trail[i])-box.position;
                AtlasStroke(track,next,2,AirBlue);track=next;
            }
            GUI.EndGroup();
            var at=Point(pos);
            AtlasStroke(Point(plane.position),at,2,Mint);
            PlaneSymbol(at,plane.bearing);
            Txt(R(30,345,224,28),"Ground track     ·     "+RoundToInt(span/1000)+" km     ·     N ↑",13,LiveMuted,true,1);
        }

        void LivePins(LiveParisSession s){
            s.pins.Clear();
            s.pins.Add(R(365,90,destination==null?178:504,46));
            if(!s.tracking)s.pins.Add(R(16,90,337,s.conditions?499:46));
            if(s.Drainage){
                var d=s.drains;
                var storm=d.storm;
                if(!s.map&&d.overlay&&(storm.active?storm.selected>=0:d.selected>=0)){
                    var p=storm.active?storm.Position(storm.selected):d.items[d.selected].Nearest(focus);
                    var v=cam.WorldToScreenPoint(s.pulse.atlas?.life?.Raised(p)??p);
                    if(v.z>0&&v.z<cam.farClipPlane){
                        float x=v.x/scale,y=H-v.y/scale;
                        Outline(R(x-14,y-14,28,28),Ink,14);
                        Outline(R(x-13,y-13,26,26),White,13);
                    }
                }
                return;
            }
            if(s.Layers){LayerPins(s);return;}
            if(s.Bikes){BikePins(s);return;}
            if(s.Boats){SeinePins(s);return;}
            if(s.Transit){TransitPins(s);return;}
            float maxX=s.collapsed?W-10:W-LiveWidth-31;
            Vector2 Project(Vector3 p){
                if(s.map)return AtlasPoint(new Vector2(p.x,p.z));
                var q=cam.WorldToScreenPoint(liveParis?.pulse?.atlas?.life?.Raised(p)??p);
                return q.z<=0||q.z>cam.farClipPlane?new Vector2(-900,-900):new Vector2(q.x/scale,H-q.y/scale);
            }
            bool InView(Vector2 p)=>p.x>=24&&p.x<maxX-22&&p.y>112&&p.y<H-92;
            bool Clear(Rect r){
                if(r.x<14||r.xMax>=maxX||r.y<80)return false;
                foreach(var other in s.pins)if(r.Overlaps(other))return false;
                s.pins.Add(r);return true;
            }
            void Label(Vector2 p,string text,Color32 color){
                float w=text.Length*7.9f+19;
                var r=R(p.x+13,p.y-12,w,25);
                if(!Clear(r))return;
                Fill(r,LiveSurface,5);Txt(r,text,12,color,true,1);
            }
            if(!s.map&&distance<155&&s.showPins&&s.pulse.atlas?.life is DistrictLife life){
                int shown=0;
                foreach(var shop in s.pulse.street.shops){
                    if((shop.p-focus).sqrMagnitude>62*62)continue;
                    var pos=Project(shop.p+Vector3.up*3.05f);
                    if(!InView(pos))continue;
                    Label(pos,shop.name+(shop.kind==56?$" · {shop.a}%":""),shop.kind>=55||life.Serving(shop)?Mint:LiveMuted);
                    if(++shown==5)break;
                }
                shown=0;
                foreach(var sign in s.pulse.street.signs){
                    var p=life.SignBase(sign)+Vector3.up*3.6f;
                    if((p-focus).sqrMagnitude>85*85)continue;
                    var pos=Project(p);
                    if(!InView(pos))continue;
                    Label(pos,sign.name.Length==0?"Tunnel":sign.name,AirBlue);
                    if(++shown==3)break;
                }
            }
            if(s.map&&s.Paris){
                void Airport(double lat,double lon,string text){
                    var p=Project(ParisGeo.World(lat,lon));
                    if(!InView(p))return;
                    Outline(R(p.x-5,p.y-5,10,10),White,2);Label(p,text,White);
                }
                Airport(49.0097,2.5479,"CDG");Airport(48.7262,2.3652,"ORY");Airport(48.9694,2.4414,"LBG");
                if(s.colors)foreach(var road in s.data.arcs){
                    if(!road.current.Valid)continue;
                    for(int j=1;j<road.points.Length;j++)
                        AtlasStroke(Project(road.points[j-1]),Project(road.points[j]),Clamp(atlasScale*17,.85f,3),Solid(ParisFlow.Paint[road.Level]));
                }
            }
            if(s.showPins&&!s.tracking){
                int venues=0;
                foreach(var q in s.pulse.shows){
                    if(q.at-s.data.ViewNow>3600||venues>=10)break;
                    var p=Project(q.point);
                    if(!InView(p))continue;
                    venues++;
                    Outline(R(p.x-8,p.y-8,16,16),Gold,8);
                    Fill(R(p.x-3,p.y-3,6,6),Gold,3);
                    Label(p,ParisShort(q.text,24),Gold);
                }
                foreach(var a in s.data.planes){
                    var p=Project(s.data.Locate(a,out float bearing));
                    if(!InView(p))continue;
                    if(s.map&&a.trail!=null){
                        var track=Project(a.position);
                        AtlasStroke(track,p,1.5f,Mint);
                        for(int i=a.trail.Count-1;i>=0;i--){
                            var next=Project(a.trail[i]);
                            AtlasStroke(track,next,1.5f,Solid(0x89cbf2,(byte)(60+130*(i+1)/a.trail.Count)));
                            track=next;
                        }
                    }
                    var hit=R(p.x-13,p.y-13,26,26);
                    if(!Clear(hit))continue;
                    PlaneSymbol(p,bearing-(s.map?0:angle));
                    Label(p,a.call,AirBlue);
                    BlockInput(hit);
                    if(Action(hit)){LivePlane(a);return;}
                }
                foreach(var report in s.data.reports){
                    var p=Project(report.position);
                    if(!InView(p))continue;
                    bool active=s.incident==report.key;
                    float offset=s.map?0:active?77:44;
                    var hit=R(p.x-13,p.y-offset-13,26,26);
                    if(!active&&!Clear(hit))continue;
                    var color=ReportColor(report);
                    if(offset>0){Fill(R(p.x-1,p.y-offset,2,offset),color);Fill(R(p.x-4,p.y-4,8,8),color,4);}
                    Fill(hit,Ink,14);Outline(hit,color,13);
                    Txt(hit,report.kind=="Closure"?"×":report.kind=="Roadworks"?"W":"!",15,color,true,1);
                    BlockInput(hit);
                    if(active||!s.map&&distance<920||hit.Contains(mouseUI))Label(hit.center,ParisShort(report.road,22),color);
                    if(Action(hit)){LiveReport(report);return;}
                }
            }
            if(!s.map&&s.road!=null){
                var p=Project(s.road.Focus);
                Outline(R(p.x-16,p.y-16,32,32),Mint,16);
            }
        }
    }
}
