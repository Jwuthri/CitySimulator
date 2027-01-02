using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Read the loaded session only. Opening this view never starts a request,
        // changes providers or resets the activity whose freshness is being checked.
        sealed class DataHealth
        {
            internal sealed class Item
            {
                internal string label,state,age,next,detail,stamp;
                internal bool alert;
            }
            internal readonly List<Item> rows=new();
            internal bool open;
            internal int group,selected;
            long sampled;
            double now;
            LiveLocation city;
            internal void Toggle(){open=!open;sampled=0;}
            internal void Select(int tab){group=tab;selected=0;sampled=0;}
            static string Duration(double t){
                t=Math.Max(0,t);
                if(t<60)return (int)t+" s";
                if(t<3600)return (int)(t/60)+" min";
                if(t<86400)return (int)(t/3600)+" h "+(int)(t%3600/60)+" min";
                return (int)(t/86400)+" d";
            }
            string Next(double time)=>time<=now?"Due":Duration(Math.Ceiling(time-now));
            string Clock(double t)=>t>0&&t<4102444800?city.Local(DateTimeOffset.FromUnixTimeSeconds((long)t)).ToString("d MMM HH:mm:ss",CultureInfo.InvariantCulture):"—";
            internal static bool Expired(double stamp,double now,double maxAge)=>stamp>0&&(stamp>now+60||now-stamp>maxAge);
            void Add(string label,string state,string age,string next,string detail,string stamp,bool alert=false){
                rows.Add(new Item{label=label,state=state,age=age,next=next,detail=detail,stamp=stamp,alert=alert});
            }
            void Direct(string label,ParisFeed feed,double at,int limit,string detail,string inactive=null,
                        bool receiptOnly=false,bool delayed=false,string state="Current"){
                bool stale=Expired(at,now,limit);
                string status=delayed?"Delayed":stale?"Expired":feed.issue!=null?"Error":at>0?state:
                    feed.Busy?"Checking":inactive!=null?"Idle":"Waiting";
                string next=feed.Busy?"Checking":inactive??Next(feed.next);
                string stamp=receiptOnly?"Observation time unknown":"Observed   "+Clock(at);
                stamp+="     ·     Downloaded   "+Clock(feed.received);
                if(feed.issue!=null)detail=feed.issue+"   ·   "+detail;
                Add(label,status,at>0?Duration(now-at)+(receiptOnly?" fetched":""):"—",next,detail,stamp,stale||delayed||feed.issue!=null);
            }
            void Helper(CityPulse pulse,string key,string label,int interval,int expiry,string detail,
                        bool model=false,bool timed=false,string optional=null){
                var sheet=pulse.Source(key);
                bool inactive=optional!=null&&string.IsNullOrEmpty(Environment.GetEnvironmentVariable(optional));
                long fetched=sheet?.received??0;
                // A forecast is dated by its eligible hour, never its last future row.
                long at=timed||model?sheet?.Sample(now,int.MaxValue)?.at??0:sheet?.observed??0;
                if(sheet!=null&&key=="roadstate")
                    foreach(var r in sheet.rows)if(r.at<=now&&r.at>at)at=r.at;
                bool stale=Expired(model||timed?at:fetched,now,expiry)||key=="service"&&Expired(at,now,600);
                string state=inactive?"Optional":sheet==null?pulse.Loading?"Checking":"No data":stale?"Expired":
                    sheet.partial?"Partial":(model||timed)&&at<=0?"No sample":model?"Model":
                    key!="service"&&sheet.rows.Length==0?"Empty":at>0?"Current":"Received";
                double cadence=city.id==11&&string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TIDEHAVEN_GTFS_RT_11"))?3600:75;
                double wake=pulse.NextCheck;
                if(fetched+interval>wake)wake+=cadence*Math.Ceiling((fetched+interval-wake)/cadence);
                string next=inactive?"Off":Next(wake);
                if(key=="vigilance"&&at>0&&!stale)state="Bulletin";
                string source=key=="vigilance"?"Published":model?"Valid at":at>0?"Observed":"Observation time unknown";
                string stamp=source+(at>0?"   "+Clock(at):"")+"     ·     Retrieved   "+Clock(fetched);
                if(inactive)detail="Set "+optional+" to enable this optional source.";
                else if(sheet!=null&&sheet.partial)detail="Partial response   ·   "+detail;
                else if(sheet==null)detail="Waiting for a usable snapshot. "+detail;
                Add(label,state,at>0?Duration(now-at):fetched>0?Duration(now-fetched)+" fetched":"—",
                    next,detail,stamp,!inactive&&(stale||sheet?.partial==true||state=="No sample"||state=="No data"));
            }
            internal void Read(LiveParisSession s,RainGauge rain,bool force=false){
                now=s.data.now;
                if(!force&&sampled==(long)now)return;
                sampled=(long)now;city=s.place;
                rows.Clear();
                if(group==0)Observations(s,rain);
                else if(group==1)Conditions(s);
                else if(group==3&&city.Paris)Emergency(s);
                else if(group==4&&city.Paris)Districts(s);
                else Editions(s);
                selected=Math.Min(selected,Math.Max(0,rows.Count-1));
            }
            void Observations(LiveParisSession s,RainGauge rain){
                var d=s.data;
                int id=city.id;
                var weather=s.weather;
                var met=weather.current;
                Direct("Airport weather",weather.feed,met?.at??(weather.readings.Count==0?0:weather.readings[^1].at),5400,
                    "NOAA METAR   ·   "+(met?.station??city.stations)+"   ·   Reports expire after 90 minutes.");
                Direct("Aircraft",d.air,d.airStamp,100,$"adsb.lol   ·   {d.planes.Count} visible aircraft. Fixes expire after 100 seconds.");
                if(s.velib is ParisVelib bikes){
                    long reported=city.Paris?bikes.reported:bikes.live?.reported??0;
                    string coverage=city.Paris&&bikes.live!=null&&!bikes.Delayed?
                        $"{bikes.live.count:N0} reporting / {bikes.stations.Length:N0} stations":$"{bikes.stations.Length:N0} stations";
                    Direct(city.Paris?"Vélib’":"CityBikes",bikes.feed,reported,195,
                        "Latest report   ·   "+coverage+"   ·   "+(bikes.UsingBackup?"Mirror counts only.":bikes.Delayed?"Trip estimates paused.":"Journeys are inferred."),
                        delayed:city.Paris&&bikes.Delayed);
                }
                if(id!=12)Helper(s.pulse,"service","Transit reports",55,180,
                    (s.pulse.Source("service")?.source??city.operatorName)+"   ·   The timetable covers missing reports.",
                    optional:id==11?"TIDEHAVEN_GTFS_RT_11":null);
                if(city.Paris||id is >=6 and <=9)
                    Direct(city.Provider+" roads",d.city,d.city.last,city.Expiry,
                        id==9?"MLIT / JARTIC   ·   Counts normally lag by about 20 minutes.":"Published road notices. Age refers to the last accepted download.",
                        receiptOnly:true,state:"Received");
                if(city.Paris){
                    Direct("Bison Futé",d.national,d.bulletin.ToUnixTimeSeconds(),1800,
                        "National road bulletins older than 30 minutes are rejected.");
                    Direct("Cycle works",d.cycleWorks,d.cycleWorks.last,7200,
                        "Paris works   ·   Only dated, active cycling restrictions are used.",receiptOnly:true,state:"Received");
                    if(s.seine!=null)
                        Direct("Seine at Austerlitz",s.seine.gauge,s.seine.observedAt.ToUnixTimeSeconds(),7200,
                            "Hub’Eau   ·   Paired height and flow. Open Boats or return to the game.",
                            s.Boats&&!s.riverPreview?null:"In Boats");
                    if(s.power!=null)
                        Direct("Regional power",s.power.feed,s.power.at.ToUnixTimeSeconds(),10800,
                            "RTE   ·   Refreshed during play. The city uses profiles after three hours.","In game");
                }
                if(rain!=null)Direct("Rain gauge",rain.feed,rain.latest.end,id==5?14400:rain.minutes==60?7200:rain.minutes==30?5400:1800,
                    rain.station+"   ·   Last completed rain interval. Open Drains to refresh.",s.Drainage?null:"In Drains");
            }
            void Conditions(LiveParisSession s){
                var p=s.pulse;
                int id=city.id;
                if(id==12){
                    Add("Amsterdam","Limited","—","—","Schiphol and Rotterdam supply airport weather. No additional city models.","Weather, flights and the rain gauge appear under Observations.");
                    return;
                }
                Helper(p,"sunlight","Sunlight & clouds",3600,5400,"Open-Meteo   ·   Hourly cloud cover, radiation and wind.",model:true);
                var air=p.Source("atmosphere")?.Sample(now,5400);
                Helper(p,"atmosphere","Air quality",10800,5400,air==null?"CAMS / Open-Meteo   ·   Hourly particulate and dust model.":
                    $"CAMS model   ·   PM2.5 {air.value:0.#}   ·   PM10 {air.coarse:0.#} µg/m³   ·   City sample",model:true);
                Helper(p,"level","Water level",id>=9?3600:600,id>=9?5400:7200,
                    p.Datum??"Water height series at the local reference point.",model:id>=9,timed:true);
                if(id is 6 or 7 or 9 or 10 or 11)
                    Helper(p,"swell","Waves & currents",3600,5400,"Open-Meteo Marine   ·   Model at one offshore point.",model:true);
                if(id==10){
                    Helper(p,"roadstate","Road states",260,1200,"Barcelona traffic sections   ·   Reports expire after 20 minutes.",timed:true);
                    Helper(p,"beaches","Beach reports",1800,10800,"Generalitat de Catalunya   ·   Dated local beach conditions.",timed:true);
                }
                Helper(p,"agenda","Local calendar",10800,city.Paris?172800:int.MaxValue,"Upcoming listings and typical visitor hours. Attendance is estimated.");
                if(!city.Paris)return;
                var local=p.Source("localweather")?.Sample(now,900);
                Helper(p,"localweather","Central Paris weather",900,900,local==null?"Open-Meteo   ·   15-minute model for the city centre.":
                    $"Open-Meteo model   ·   {local.temperature:0.#} °C   ·   {local.value:0.##} mm / 15 min",model:true);
                var reach=p.Source("vigilance")?.Sample(now,86400);
                Helper(p,"vigilance","Seine bulletin",900,86400,reach==null?"Vigicrues   ·   Seine à Paris (IF5)   ·   No recent issue.":
                    $"Vigicrues   ·   Seine à Paris (IF5)   ·   {reach.text} at publication. For game use only.",timed:true);
                Helper(p,"stadiums","Stadiums",21600,259200,"PSG and Stade de France   ·   Times may be estimated.");
                Helper(p,"civic","Demonstrations",900,21600,"RadarManif   ·   An empty calendar means no matching public listings.");
                Helper(p,"idfm","IDFM disruptions",300,3600,"PRIM   ·   Dated Métro and RER line disruptions.",optional:"TIDEHAVEN_PRIM");
                if(s.seine!=null){
                    var b=s.seine;
                    var time=s.DisplayTime.TimeOfDay.TotalHours;
                    string off=!s.Boats||s.riverPreview?"In Boats":time<9.9||time>21.75?"Off hours":null;
                    Direct("Batobus",b.board,b.board.last,180,"Departure estimates only. Operating window 09:54–21:45 Paris time.",
                        off,receiptOnly:true,state:b.CanUseBoard?"Received":"Schedule");
                }
            }
            void Emergency(LiveParisSession s){
                var e=s.emergency;
                if(e==null){
                    Add("Rescue","Unavailable","—","With app","Could not load the emergency directories.","See player log.",true);
                    return;
                }
                var h=e.health;
                var flu=s.pulse.Source("flu");
                bool fresh=h.HasProfile&&ParisHealth.Eligible(flu,now,out _);
                long week=flu?.observed??0;
                Add("Flu · Paris",fresh?"Weekly":flu==null?"No data":"Expired",week>0?Duration(now-week):"—","Daily",
                    "Santé publique France · Share of emergency visits for flu, completed week.",
                    "Week of   "+Clock(week)+"     ·     Retrieved   "+Clock(flu?.received??0),!fresh);
                Add("ED attendance",h.HasProfile?"Historical":"Fallback","2017–2023","With app",
                    "DREES · Paris seasonality and 2023 daily mean. Simulated care demand.",
                    h.HasProfile?"2,556 days and 156 weekly flu reference values.":"Using the 2023 mean.",!h.HasProfile);
                Add("Pompiers","Historical",e.fire.edition,"With app","BSPP activity across the brigade area. Crews and calls simulated.",
                    "2016 directory · "+e.stations.Count+" stations on playable roads.");
                Add("Emergency care","Historical","2025","With app","DREES SAE / FINESS · Annual visits guide simulated treatment capacity.",
                    e.hospitals.Count+" emergency sites on playable roads. No live occupancy.");
                Add("Transport AEDs","Installed","2026–27","With app","RATP / SNCF Gares & Connexions · Station defibrillator locations.",
                    e.aeds.Count+" on map. Availability unknown.");
            }
            static readonly string[] districtSources={
                "Injury crashes","Sales and rents","Street reports","Parks and fountains","Charging sites"
            };
            static readonly string[] districtUses={
                "Historical injury collisions guide simulated calls by hour and area.",
                "Sale prices and reference rents adjust home appraisals.",
                "Historical complaints guide cleaning, collection and repairs.",
                "Published access and capacity estimates shape heat relief.",
                "The installed directory connects reported states to simulated queues."
            };
            void Districts(LiveParisSession s){
                for(int i=0;i<districtSources.Length;i++){
                    var l=s.districts?.layers[i];
                    if(l==null){
                        Add(districtSources[i],"Missing","—","With app","Using ordinary game rules.","See the player log.",true);
                        continue;
                    }
                    bool fallback=l is ParisRoadRisk&&l.points.Count==1;
                    Add(districtSources[i],fallback?"Fallback":"Installed",l.edition,"With app",districtUses[i],
                        $"{l.source}   ·   {l.points.Count:N0} mapped locations   ·   {districtTabs[i]}",fallback);
                }
                var ev=s.districts?.Charging;
                if(ev==null)return;
                var c=ev.Coverage(now);
                string state=c.issue!=null?"Error":c.recent==0?"Modeled":c.recent<c.total?"Partial":"Recent";
                Add("Bélib’ reports",state,c.newest>0?Duration(now-c.newest):"—","5 min in play",
                    $"{c.recent:N0} of {c.total:N0} ports updated in 20 min. Other bays use modeled availability.",
                    $"Newest   {Clock(c.newest)}     ·     Downloaded   {Clock(c.received)}   {c.issue}",
                    c.recent<c.total||c.issue!=null);
            }
            void Editions(LiveParisSession s){
                var u=s.updates;
                if(!city.Paris){
                    Add("Base map","Installed","—","With app","OpenStreetMap via OpenFreeMap. The city centre is stored in the app.",
                        "This screen shows the edition loaded by the current session.");
                    if(city.id==12){
                        Add("Places & drains","Installed","—","With app","Amsterdam loads mapped places and Waternet drainage locally.",
                            "No scheduled transit, bike-share or district refresh on this map.");
                        return;
                    }
                    var schedule=s.transit?.localNetwork;
                    bool archive=schedule!=null&&(s.DisplayTime.Date<schedule.first||s.DisplayTime.Date>schedule.last);
                    var source=s.worldFolder==u.seed?"Installed":"Cached";
                    Add("Transit timetable",schedule==null?"Missing":archive?"Archive":"Schedule",schedule?.last.ToString("d MMM yyyy")??"—","Daily",
                        city.operatorName+"   ·   "+(archive?"An archived weekday is in use.":"Positions are estimated between stops."),
                        schedule==null?"No usable timetable.":source+"   ·   "+TransitDates(schedule),archive||schedule==null);
                    Add("Stations & places",s.velib==null?"Missing":source,"—","Weekly",
                        s.velib==null?"Bike network unavailable.":$"CityBikes   ·   {s.velib.stations.Length:N0} stations. Activity points use map tiles.",
                        u.problem??(u.WorldRunning?"Checking local data…":"Maintenance runs on entry."),u.problem!=null||s.velib==null);
                    if(city.id is 7 or 8)Add("Traffic volumes","Historical","—","Weekly",
                        city.id==8?"DfT annual average daily flows.":"NYC DOT historical counts aggregated by hour.",
                        $"{s.data.volumes?.sites?.Length??0:N0} reference locations. Vehicle motion is simulated.");
                }else{
                    var d=s.data;
                    var end=d.measured>0?d.end:d.comparable>0?d.comparableEnd:default;
                    Add("Road counts",d.measured>0?"Last week":d.comparable>0?"Earlier week":"Archive",
                        end==default?d.monday.ToString("d MMM"):ParisGeo.Local(end.AddHours(-1)).ToString("d MMM HH:mm"),
                        d.counts.Busy?"Checking":d.measured+d.comparable>0?"Next hour":Next(d.counts.next),
                        $"{d.measured:N0} last week   ·   {d.comparable:N0} earlier   ·   {Math.Max(0,d.available-d.measured-d.comparable):N0} archive",
                        (d.counts.issue??"Paris Data")+"   ·   Archive week of "+d.monday.ToString("d MMM yyyy"),d.measured==0);
                    for(int i=0;i<ParisUpdates.Groups.Length;i++){
                        string job=ParisUpdates.Groups[i];
                        var row=u.Edition(job);
                        var schedule=i==0?s.transit?.localNetwork:i==1?s.transit?.mainline:null;
                        string cadence=i<2?"Daily":i>=6?"30 days":"Weekly";
                        string detail=u.Info(i);
                        bool pending=u.loaded.TryGetValue(job,out var folder)&&folder!=u.Folder(job);
                        bool archive=schedule!=null&&(s.DisplayTime.Date<schedule.first||s.DisplayTime.Date>schedule.last);
                        bool failed=!string.IsNullOrEmpty(row?.issue)||u.problem!=null;
                        bool partial=job=="boats"&&row?.note!=null&&row.note.Contains("/3")&&!row.note.StartsWith("3/3");
                        partial|=job=="trains"&&row?.note?.Contains("omitted")==true;
                        string state=u.active==job&&u.Running?"Updating":failed?"Failed":pending?"Ready":
                            i<2&&schedule==null?"Missing":archive?"Archive":partial?"Partial":folder==u.seed?"Installed":"Cached";
                        if(job=="layers"&&s.layers!=null){
                            var catalogue=s.layers.catalog;
                            int maps=0,central=0;
                            foreach(var layer in catalogue)if(layer.Mapped){maps++;if(layer.nearby)central++;}
                            detail=$"{catalogue.Length:N0} entries   ·   {maps:N0} mapped   ·   {central:N0} with nearby results at import";
                        }
                        string span=schedule!=null?("Loaded   ·   "+TransitDates(schedule)):job=="footfall"?
                            "Station profiles   ·   "+(s.walks.profiles?.edition??"unavailable"):
                            job=="boats"?"Seasonal estimates cover missing operator calendars.":"Checked on entry when due.";
                        if(failed)span+="   ·   "+(row?.issue??u.problem);
                        Add(ParisUpdates.Names[i],state,row?.stamp??"—",row?.retry>now?Next(row.retry):cadence,
                            detail,span,failed||archive||partial||state=="Missing");
                    }
                }
                Add("District surveys",s.pulse.atlas?.life!=null?"Loaded":"Missing","—","7–365 days",
                    "Terrain, vegetation, local records and street surveys have separate schedules.",
                    "Reopen this city to load completed survey updates.",s.pulse.atlas?.life==null);
            }
        }

        const float HealthWidth=676;
        Rect HealthTab(float x,int i){
            int width=liveParis?.Paris==true?128:164;
            return R(x+18+i*width,150,width-4,36);
        }
        void DataHealthBoard(LiveParisSession s){
            var view=s.health;
            float x=W-HealthWidth-16;
            view.Read(s,traffic?.gauge);
            float step=Mathf.Min(48,(H-415)/10);
            float height=255+step*view.rows.Count;
            var card=R(x,90,HealthWidth,height);
            BlockInput(card);Fill(card,Solid(0x141a22,250),12);Outline(card,Line,12);
            Txt(R(x+22,101,167,38),"Data health",23,White,true);
            Txt(R(x+194,105,309,30),s.place.name+"   /   "+s.data.local.ToString("HH:mm:ss")+" local",14,LiveMuted);
            if(Button(R(card.xMax-98,103,79,32),"Close   ×"))view.open=false;
            string[] labels={"Observations","Models & events","Stored data","Emergency","Districts"};
            for(int i=0;i<(s.Paris?5:3);i++)if(HudTab(HealthTab(x,i),labels[i],view.group==i,null,s.Paris?13:14))view.Select(i);
            bool stored=view.group>=2;
            Txt(R(x+24,191,226,28),stored?"Dataset":"Source",13,LiveMuted,true);
            Txt(R(x+270,191,118,28),"Status",13,LiveMuted,true);
            Txt(R(x+397,191,124,28),stored?"Date":"Age",13,LiveMuted,true);
            Txt(R(x+522,191,127,28),stored?"Refresh":"Next check",13,LiveMuted,true,2);
            float y=220;
            for(int i=0;i<view.rows.Count;i++,y+=step){
                var row=view.rows[i];
                var rect=R(x+14,y,HealthWidth-28,step);
                if(Action(rect))view.selected=i;
                ListRow(rect,i==view.selected);
                var tint=row.alert?Gold:row.state=="Current"||row.state=="Received"?Mint:AirBlue;
                Fill(R(x+26,y+step/2-4,8,8),tint,4);
                Txt(R(x+46,y,215,step),row.label,15,White,true);
                Txt(R(x+270,y,116,step),row.state,14,tint,true);
                Txt(R(x+397,y,132,step),row.age,14,White);
                Txt(R(x+529,y,120,step),row.next,14,LiveMuted,false,2);
            }
            if(view.rows.Count==0)return;
            var focusRow=view.rows[view.selected];
            Txt(R(x+25,y+10,627,25),focusRow.detail,14,White,true);
            Txt(R(x+25,y+37,627,23),focusRow.stamp,13,AirBlue);
            Txt(R(x+25,y+72,627,22),stored?"Update dates and service dates differ. Select a row for coverage.":
                "Times are local. “Fetched” measures download age. Checks can pause without focus.",12,LiveMuted);
        }
    }
}
