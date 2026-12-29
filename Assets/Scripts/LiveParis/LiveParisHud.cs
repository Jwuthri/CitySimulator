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
            var start=a.fromLastWeek?ParisGeo.Local(data.end.AddHours(-1)).DateTime:data.monday.AddHours(ParisGeo.Hour(data.local));
            return start.ToString("ddd d MMM yyyy  HH:mm",CultureInfo.InvariantCulture);
        }
        void LiveParisHud(){
            var s=liveParis;
            var data=s.data;
            float right=W-LiveWidth-16;
            if(s.map)RegionTerrain();
            LivePins(s);
            var header=R(16,14,W-32,62);
            BlockInput(header);Fill(header,LiveSurface,11);
            Fill(R(34,33,26,25),Solid(0x245456),6);
            Fill(R(42,41,10,10),Mint,6);
            Txt(R(71,21,143,45),"Live Paris",23,White,true);
            Fill(R(204,29,1,32),Line);
            var displayTime=s.testRailTime??data.local;
            Txt(R(222,23,105,25),displayTime.ToString("HH:mm:ss"),19,White,true);
            Txt(R(222,47,165,18),displayTime.ToString("ddd d MMM · ",CultureInfo.InvariantCulture)+(displayTime.Offset.Hours==2?"CEST":"CET"),12,LiveMuted);
            if(Button(R(376,27,105,36),"City   3D",!s.map)&&s.map){if(s.Transit)LiveMap(false);else LiveHome();}
            if(Button(R(488,27,149,36),"Regional map   M",s.map))LiveMap(!s.map);
            if(s.Transit){
                var transit=s.transit;
                if(Button(R(661,27,120,36),transit.routes?"Routes on":"Routes off",transit.routes))transit.routes=!transit.routes;
                if(Button(R(788,27,110,36),transit.markers?"Labels on":"Labels off",transit.markers))transit.markers=!transit.markers;
            }else{
                if(Button(R(661,27,120,36),s.colors?"Flow on":"Flow off",s.colors))s.colors=!s.colors;
                if(Button(R(788,27,110,36),s.showPins?"Pins on":"Pins off",s.showPins))s.showPins=!s.showPins;
            }
            if(Button(R(905,27,147,36),s.daylight?"Day preview   N":"Local sun   N",s.daylight))s.daylight=!s.daylight;
            if(Button(R(W-337,27,92,36),"Home   H"))LiveHome();
            if(Button(R(W-238,27,201,36),"Return to my city"))s.exit=true;
            if(!s.collapsed)LiveBoard(s,right);
            else{
                var r=R(W-189,90,171,40);BlockInput(r);
                if(PrimaryButton(r,"Show activity"))s.collapsed=false;
            }
            LiveDetail(s);
            var bar=R(16,H-57,W-32,43);BlockInput(bar);Fill(bar,LiveSurface,8);
            float x=33;
            void Health(string tag,ParisFeed feed,float span){
                var c=feed.issue!=null?Gold:feed.last>0?Mint:Muted;
                Fill(R(x,H-40,8,8),c,4);
                Txt(R(x+15,H-50,span-17,28),tag+"   "+feed.Status(data.now),13,c,true);x+=span;
            }
            Health("Paris",data.city,205);Health("Bison Futé",data.national,242);Health("ADS-B",data.air,215);
            Txt(R(x,H-50,505,28),s.Transit?TransitCredit(s.transit.network):data.measured>0?
                $"{data.measured:N0} sections from last week   ·   {data.available-data.measured:N0} from archive":
                "Traffic archive   ·   Week of "+data.monday.ToString("dd MMM yyyy",CultureInfo.InvariantCulture)+
                (data.counts.issue!=null?"   ·   "+data.counts.issue:data.counts.Busy?"   ·   Loading last week":""),
                13,LiveMuted);
            if(Button(R(W-208,H-51,175,31),"Sources & accuracy",s.tab==3)){
                s.transit?.Clear();s.tab=3;s.collapsed=false;s.page=0;
            }
        }
        void LiveBoard(LiveParisSession s,float right){
            var data=s.data;
            float top=90,x=right+16;
            var panelRect=R(right,top,LiveWidth,H-161);BlockInput(panelRect);
            Fill(panelRect,LiveSurface,11);Outline(panelRect,Line,11);
            Txt(R(x,top+11,300,33),s.tab==3?"Data sources":"Paris & Île-de-France",18,White,true);
            if(Sym(R(right+LiveWidth-48,top+10,32,32),24,"Collapse"))s.collapsed=true;
            float y=top+57;
            void Tab(int id,string text,float offset,float width){
                if(Button(R(x+offset,y,width,36),text,s.tab==id)){
                    if(id!=4)s.transit?.Clear();
                    s.tab=id;s.page=0;
                    if(id!=2&&s.tracking)LiveHome();
                    if(id!=0)s.road=null;
                    if(id!=1)s.incident=null;
                }
            }
            Tab(0,"Traffic",0,71);Tab(4,"Transit",76,80);Tab(1,"Incidents",161,98);Tab(2,"Flights",264,78);
            y+=49;
            if(s.tab==4){
                if(s.Transit)TransitBoard(s,x,y);
                else Txt(R(x,y,341,57),"Transit schedule unavailable.",14,LiveMuted);
                return;
            }
            if(s.tab==3){
                void Row(string title,string detail,float h=28){
                    Txt(R(x,y,344,24),title,15,Mint,true);y+=25;
                    Txt(R(x,y,342,h),detail,13,White);y+=h+12;
                }
                Row("Traffic   /   Paris Data · ODbL","Same weekday and hour last week, Paris time.\nMissing counts use the same hour in the archive.\nVehicles and speeds are simulated.",59);
                if(s.transit!=null)Row("Transit   /   Île-de-France Mobilités","GTFS estimates   ·   Licence Mobilité\n"+TransitDates(s.transit.localNetwork)+"   ·   No live delays.",40);
                if(s.transit?.mainline!=null)Row("SNCF   /   Eurostar   /   Train Nomade",
                    TransitDates(s.transit.mainline)+"   ·   Scheduled\n65 km approaches   ·   OSM   ·   ODbL / LO 2.0",40);
                Row("Paris road events   /   ODbL","Updates every 5 minutes. Reports cover works,\nclosures and restrictions. Pins may coincide.",40);
                string edition=data.bulletin==default?"Waiting for bulletin":"Bulletin "+ParisGeo.Local(data.bulletin).ToString("HH:mm");
                Row("Bison Futé   /   Licence Ouverte 2.0","National roads within 60 km, checked every 3 min.\n"+edition+"   ·   No dispatch data.",40);
                Row("Aircraft   /   adsb.lol · ODbL","65 NM around Paris. Motion estimated up to 30 s.\nGeneric models. Local daily cap of 480 requests.\nCoverage varies. For visualization only.",60);
                Row("© OpenStreetMap contributors · ODbL","OpenFreeMap   /   © OpenMapTiles");
                if(Button(R(x,y,162,32),"Paris Data"))Application.OpenURL("https://opendata.paris.fr/explore/assets/circulation_evenement/");
                if(Button(R(x+170,y,172,32),"Aircraft data"))Application.OpenURL("https://www.adsb.lol/docs/open-data/api");
                y+=39;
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
            string title=s.tab switch {0=>"Nearest measured sections",1=>data.reports.Count+" reported road events",_=>data.planes.Count+" airborne within 65 NM"};
            string sub=s.tab switch {0=>"Hourly counts   ·   Simulated vehicles",1=>"Active only   ·   Crashes and hazards first",_=>"Observed tracks   ·   Estimated positions"};
            Txt(R(x,y,342,24),title,16,White,true);Txt(R(x,y+24,342,23),sub,13,LiveMuted);
            y+=58;
            float row=56;
            int take=Max(1,FloorToInt((H-134-y)/row));
            int pages=Max(1,CeilToInt((float)total/take));
            s.page=Clamp(s.page,0,pages-1);
            if(total==0){
                Txt(R(x,y+14,340,53),s.tab==2?data.air.last==0?"Waiting for ADS-B observations.":"No recent airborne positions.\nQuiet skies or limited receiver coverage.":
                    data.city.last+data.national.last==0?"Waiting for road feeds.":"No active reports in the latest sample.",14,LiveMuted);
            }
            for(int j=s.page*take;j<Min(total,(s.page+1)*take);j++){
                var box=R(x-4,y,350,row-3);
                string text,note,value;
                Color32 tint;bool active;
                if(s.tab==0){
                    var a=s.listed[j];
                    text=a.name;note=a.Heading+"  ·  "+a.current.count.ToString("N0")+" veh/h   ·   "+(a.fromLastWeek?"Last week":"Archive");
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
            if(s.Transit){TransitDetail(s);return;}
            var plane=s.Plane;var report=s.Report;var road=s.road;
            string title,source,desc,extra;Color32 color;
            if(plane!=null){
                title=plane.call+"   /   "+plane.type;color=AirBlue;
                var p=s.data.Locate(plane,out _);
                double age=s.data.now-plane.timestamp;
                source="ADS-B   ·   "+ParisFeed.Age(age)+(age>30?"   ·   Frozen":"   ·   Estimated");
                desc=FlightText(plane)+"   ·   "+RoundToInt(plane.climb).ToString("+#;-#;0")+" ft/min";
                extra=ParisGeo.Coordinates(p)+"    ·    "+ParisGeo.Km(p).ToString("F1")+" km from centre";
                if(s.tracking)FlightInset(plane,p);
            }else if(report!=null){
                title=report.kind+"   /   "+report.road;color=ReportColor(report);source=report.provider;
                desc=string.IsNullOrWhiteSpace(report.note)?ParisGeo.Coordinates(report.position):report.note;
                string Date(DateTimeOffset t)=>ParisGeo.Local(t).ToString("dd MMM yyyy HH:mm",CultureInfo.InvariantCulture);
                extra=Date(report.from)+(report.until==DateTimeOffset.MaxValue?"   ·   End unknown":"   –   "+Date(report.until));
            }else if(road!=null&&road.current.Valid){
                title=road.name;color=Solid(ParisFlow.Paint[road.Level]);source=RoadTime(s,road)+"   ·   1 h";
                desc=$"{road.current.count:N0} vehicles/h    ·    {road.current.occupancy:F1}% occupancy    ·    {ParisFlow.Levels[road.current.level]}";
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
            GUI.DrawTextureWithTexCoords(box,sim.Region.Terrain(extent>205000?0:1),R(.5f-z/2,.5f-z/2,z,z));
            Vector2 Point(Vector3 p)=>box.center+new Vector2(p.x-4088,4088-p.z)*(box.width/span);
            void Mark(Vector3 p,string name){
                var at=Point(p);
                Fill(R(at.x-3,at.y-3,6,6),Mint,3);
                Txt(R(at.x+6,at.y-10,54,20),name,12,White,true);
            }
            Mark(ParisGeo.Centre,"Paris");
            if(span<155000){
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
            if(s.Transit){TransitPins(s);return;}
            float maxX=s.collapsed?W-10:W-LiveWidth-31;
            Vector2 Project(Vector3 p){
                if(s.map)return AtlasPoint(new Vector2(p.x,p.z));
                var q=cam.WorldToScreenPoint(p);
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
            if(s.map){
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
