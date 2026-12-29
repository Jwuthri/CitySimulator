using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator LiveParisMenuTest(){
            Open(Panel.New);mappedPicker=true;
            yield return LiveShot("picker");
            hudTestClick=new Vector2((W-784)/2+667,(H-583)/2+423);
            float until=Time.realtimeSinceStartup+45;
            while(liveParis==null&&Time.realtimeSinceStartup<until)yield return null;
            if(liveParis==null){Debug.LogError("Live Paris QA failed · menu entry");Application.Quit(1);}
        }
        IEnumerator LiveShot(string name){
            for(int i=0;i<22;i++)yield return null;
            AuditStart(name);yield return new WaitForEndOfFrame();auditPage=null;
            var frame=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            frame.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
            frame.Apply();
            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Application.consoleLogPath),"live-"+name+".png"),frame.EncodeToPNG());
            Destroy(frame);
        }
        IEnumerator LiveParisFlight(){
            var s=liveParis;var data=s.data;
            void Check(bool ok,string msg){
                if(!ok){Debug.LogError("Live Paris QA failed · "+msg);Application.Quit(1);}
            }
            foreach(Airframe.Family kind in Enum.GetValues(typeof(Airframe.Family))){
                var model=Airframe.Build(kind);
                Check(model.vertexCount>500&&model.bounds.size.z>6,"aircraft geometry "+kind);
                Destroy(model);
            }
            DateTimeOffset Utc(int month,int day,int h)=>new(2026,month,day,h,0,0,TimeSpan.Zero);
            Check(ParisGeo.Local(Utc(3,29,0)).Hour==1&&ParisGeo.Local(Utc(3,29,1)).Hour==3&&
                ParisGeo.Local(Utc(10,25,0)).Hour==2&&ParisGeo.Local(Utc(10,25,1)).Hour==2,"Paris DST");
            // At 08:42 on Monday in Paris we need last Monday's 08:00–09:00
            // reading. The counter labels this interval by its end, in UTC.
            Check(ParisGeo.LastWeekEnd(Utc(12,14,7).AddMinutes(42))==Utc(12,7,8),"Monday morning counters");
            Check(ParisGeo.LastWeekEnd(Utc(12,27,23))==Utc(12,21,0),"Paris Monday midnight");
            Check(ParisGeo.LastWeekEnd(Utc(1,1,10))==Utc(1,1,11).AddDays(-7),"counter year boundary");
            Check(ParisGeo.LastWeekEnd(Utc(3,29,4))==Utc(3,22,6)&&ParisGeo.LastWeekEnd(Utc(10,25,4))==Utc(10,18,4),"counter clock change");
            Check(ParisGeo.LastWeekEnd(Utc(4,5,0))==null&&ParisGeo.LastWeekEnd(Utc(11,1,1))==Utc(10,25,2),"skipped and repeated hours");
            Debug.Log("Live Paris QA · last-week timing, clock changes and four airframes checked");
            var line=new[]{Vector3.zero,Vector3.right*60};
            var arc=new ParisArc{points=line,center=line[1]/2};
            var closure=new ParisIncident{points=line,from=Utc(3,29,0),until=Utc(3,29,1)};
            Check(ParisFeeds.Affects(arc,closure)&&closure.Active(closure.from)&&!closure.Active(closure.until),"incident validity");
            closure.points=new[]{line[1],line[0]};
            Check(!ParisFeeds.Affects(arc,closure),"opposite lane closed");
            closure.points=new[]{arc.center};
            Check(!ParisFeeds.Affects(arc,closure),"point-only closure");
            using(var test=new ParisFeeds(new(),DateTime.Today)){
                ParisFlight Jet(double t,float x)=>new(){key="test",timestamp=t,position=new Vector3(x,900,0),velocity=Vector3.right*100};
                var first=Jet(100,0);var second=Jet(120,1950);
                test.now=100;test.AcceptFlights(new(){first},100);
                test.now=121;test.AcceptFlights(new(){second},120);
                Check(Mathf.Abs(test.Locate(second,out _).x-2100)<.01f&&second.At(126,out _).x==2550&&
                    second.At(200,out _).x==4950,"motion correction and expiry");
            }
            Check(data.measured==0&&data.available>700&&data.planes.Count==0&&data.reports.Count==0,"offline startup");
            Check(s.transit!=null,"transit timetable");
            var network=s.transit.network;
            var testTime=ParisGeo.Local(new DateTimeOffset(network.first.AddDays(1).AddHours(8),TimeSpan.Zero));
            network.Tick(testTime);
            Check(network.counts[0]>40&&network.counts[1]>10&&network.counts[2]>100&&!network.archive,"scheduled morning service");
            Check(network.counts[ParisTransit.Tram]>20&&network.counts[ParisTransit.Transilien]>10,"scheduled tram and train service");
            Check(Array.FindAll(network.lines,l=>l.mode==ParisTransit.Tram).Length>=15&&
                Array.FindAll(network.lines,l=>l.mode==ParisTransit.Transilien).Length==9,"regional lines");
            for(int kind=0;kind<ParisTransit.Tgv;kind++){
                var moving=network.active.Find(v=>v.Line.mode==kind&&!v.stopped&&v.remaining>10&&v.metres>25);
                Check(moving!=null,"scheduled departure "+kind);
                var before=moving.position;
                int next=moving.call;
                moving.Move(moving.start+moving.arrival[next]);
                Check(Vector3.Distance(before,moving.position)>0&&moving.stopped&&
                    Vector3.Distance(moving.position,moving.path.Point(moving.path.at[next]))<.05f,"stop alignment "+kind);
            }
            network.Tick(testTime.AddHours(-8.5));
            Check(network.active.Exists(v=>v.scheduled>=86400),"previous service day after midnight");
            network.Tick(testTime.AddDays(84));
            Check(network.archive&&network.serviceDate.DayOfWeek==testTime.DayOfWeek&&network.active.Count>0,"archived weekday timetable");
            network.Tick(data.local);
            Debug.Log($"Live Paris QA · scheduled Métro {network.counts[0]} · RER {network.counts[1]} · bus {network.counts[2]} · tram {network.counts[3]} · Transilien {network.counts[4]} · {network.lines.Length} routes");
            Debug.Log($"Live Paris QA · menu, time, closures, motion and {data.available} offline sections checked");
            yield return null;
            float until=Time.realtimeSinceStartup+27;
            while((data.city.Busy||data.national.Busy||data.air.Busy||data.counts.Busy)&&Time.realtimeSinceStartup<until)yield return null;
            Debug.Log($"Live Paris QA · {data.available} road sections, {data.measured} from last week · {data.reports.Count} events · {data.planes.Count} airborne · city {data.city.Status(data.now)} · Bison {data.national.Status(data.now)} · aircraft {data.air.Status(data.now)} · counts {data.counts.Status(data.now)}");
            Check(s.traffic.matched>700&&data.available>700,"reference coverage");
            if(data.measured>0){
                var startTime=ParisGeo.Local(data.end.AddHours(-1));
                Check(startTime.Date==data.local.Date.AddDays(-7)&&startTime.Hour==data.local.Hour,"observed last-week hour");
                Debug.Log($"Live Paris QA · Paris {data.local:yyyy-MM-dd HH:mm} · traffic {startTime:yyyy-MM-dd HH:mm} · {data.available-data.measured} archive sections");
            }
            yield return LiveShot("overview");
            var best=data.arcs.Find(a=>a.current.Valid&&a.lane.HasValue&&a.name.Contains("Gesvres"));
            if(best==null)best=data.arcs.Find(a=>a.current.Valid&&!ParisWorld.Outside(a.center));
            Check(best!=null,"no core counter");
            s.daylight=true;LiveStreet(best,true);
            yield return LiveShot("street");
            float start=s.traffic.Traveled;
            yield return new WaitForSecondsRealtime(3);
            Debug.Log($"Live Paris QA · {s.traffic.CarCount} cars, {s.traffic.queued} queued at {best.name}, {s.traffic.Traveled-start:F0} m traveled in 3s");
            Check(s.traffic.CarCount>0&&s.traffic.Traveled>start,"no movement near sensor");
            s.colors=false;
            yield return LiveShot("cars");
            s.colors=true;
            if(data.reports.Count>0){
                var report=data.reports.Find(r=>!ParisWorld.Outside(r.position))??data.reports[0];
                LiveReport(report);
                yield return LiveShot("incident");
            }
            LiveHome();s.tab=2;LiveMap(true);atlasScale=.0035f;
            yield return LiveShot("airspace");
            if(data.planes.Count>0){
                LivePlane(data.planes[0]);
                yield return LiveShot("aircraft");
                var high=data.planes.Find(p=>p.feet>15000);
                if(high!=null){LivePlane(high);yield return LiveShot("cruise");}
                var low=data.planes.Find(p=>p.feet<1750&&p.climb<0);
                if(low!=null){LivePlane(low);yield return LiveShot("approach");}
                var prop=data.planes.Find(p=>Airframe.Kind(p.type)==Airframe.Family.Regional);
                if(prop!=null){LivePlane(prop);yield return LiveShot("propeller");}
                if(high!=null){
                    LivePlane(high);
                    goalAngle=angle-=97;goalTilt=tilt=27;
                    s.daylight=false;yield return LiveShot("chase");s.daylight=true;
                }
                var first=data.airStamp;
                if(data.air.next-data.now<=22){
                    until=Time.realtimeSinceStartup+26;
                    while(data.airStamp==first&&Time.realtimeSinceStartup<until)yield return null;
                    int traces=data.planes.FindAll(p=>p.trail?.Count>0).Count;
                    Debug.Log($"Live Paris QA · next snapshot +{data.airStamp-first:F1}s · {traces} tracks continued");
                    yield return LiveShot("track");
                }
            }
            LiveHome();s.tab=0;
            hudTestClick=new Vector2(W-LiveWidth+115,165);
            yield return null;yield return null;
            Check(s.Transit,"transit tab");
            yield return LiveShot("metro");
            for(int kind=0;kind<3;kind++){
                LiveHome();s.transit.Filter(kind,"");
                yield return null;yield return null;
                if(s.transit.matches.Count==0)continue;
                var ride=s.transit.matches.Find(v=>!v.stopped&&v.remaining>12&&outskirts.Surveyed(v.position))??s.transit.matches[0];
                TransitFocus(s,ride,kind==1);
                yield return LiveShot(kind==0?"metro-train":kind==1?"rer-map":"bus");
                if(kind==2){
                    s.transit.Filter(2,ride.Line.name);
                    yield return null;yield return null;
                    Check(s.transit.matches.Count>0&&s.transit.matches.TrueForAll(v=>v.Line.name==ride.Line.name),"bus line filter");
                    LiveMap(true);
                    yield return LiveShot("bus-map");
                }
            }
            foreach(int kind in new[]{ParisTransit.Tram,ParisTransit.Transilien}){
                LiveHome();
                bool tram=kind==ParisTransit.Tram;
                string label=tram?"tram":"transilien";
                hudTestClick=new Vector2(W-LiveWidth+(tram?70:240),250);
                yield return null;yield return null;
                Check(s.Transit&&s.map&&s.transit.mode==kind,"regional tab "+label);
                yield return LiveShot(label+"-network");
                if(s.transit.matches.Count==0)continue;
                var ride=s.transit.matches.Find(v=>!v.stopped&&v.remaining>15&&!ParisWorld.Outside(v.position))??
                    s.transit.matches.Find(v=>!v.stopped&&v.remaining>15&&outskirts.Surveyed(v.position))??s.transit.matches[0];
                var lines=s.transit.rail.FindAll(l=>l.mode==kind);
                int col=lines.IndexOf(ride.Line),across=tram?8:9;
                hudTestClick=new Vector2(W-LiveWidth+52+(col%across+.5f)*290/across,332+col/across*35);
                yield return null;yield return null;
                Check(s.transit.filter==ride.Line.name&&s.transit.matches.TrueForAll(v=>v.Line==ride.Line),"filter "+label);
                TransitFocus(s,ride,true);
                yield return LiveShot(label+"-map");
                Debug.Log($"Live Paris QA · {ride.Line.Label} to {ride.Destination} · {ride.Stop} at {ParisTransit.Ride.Clock(ride.NextTime)} · Paris {data.local:HH:mm:ss}");
                if(outskirts.Surveyed(ride.position)){
                    LiveMap(false);
                    Check(!s.map&&s.transit.selected==ride&&s.transit.follow,"3D follow "+label);
                    yield return new WaitForSecondsRealtime(1.5f);
                    yield return LiveShot(label+"-3d");
                }
            }
            var rail=s.transit.mainline;
            Check(rail!=null,"SNCF and Eurostar import");
            var morning=ParisGeo.Local(new DateTimeOffset(rail.first.AddDays(1).AddHours(5),TimeSpan.Zero));
            var labels=new[]{"tgv","ter","intercites","eurostar"};
            LiveHome();s.transit.Filter(ParisTransit.Eurostar,"");LiveMap(true);
            s.testRailTime=morning.AddHours(-3);
            yield return null;yield return null;
            Check(s.transit.matches.Count==0&&s.transit.upcoming!=null,"next Eurostar during service gap");
            yield return LiveShot("eurostar-next");
            for(int idx=0;idx<4;idx++){
                int kind=ParisTransit.Tgv+idx;
                string label=labels[idx];
                LiveHome();
                // Find real journeys in both directions even if QA runs at night.
                bool arrived=false,departed=false;
                DateTimeOffset? sample=null;
                bool Candidate(ParisTransit.Ride v)=>v.path.inbound==(idx%2==1)&&
                    (kind!=ParisTransit.Eurostar||v.path.origin=="London St Pancras")&&
                    !v.stopped&&v.remaining>30&&v.metres>430&&v.path.at[^1]-v.metres>430&&
                    !ParisWorld.Outside(v.position)&&outskirts.Surveyed(v.position);
                rail.Tick(morning);
                var arrival=rail.NextTrain(morning.Date,kind,1);
                Check(arrival!=null,"next Paris arrival "+label);
                arrival.Move(arrival.end);
                Check(arrival.stopped&&arrival.Stop==arrival.path.Hall&&arrival.NextTime==arrival.ParisTime&&
                    Vector3.Distance(arrival.position,arrival.path.points[^1])<.3f,"terminal arrival "+label);
                for(int minute=0;minute<960;minute+=2){
                    var instant=morning.AddMinutes(minute);
                    rail.Tick(instant);
                    foreach(var train in rail.active){
                        if(train.Line.mode!=kind)continue;
                        Check(train.number>0&&train.metres>=0&&train.metres<=65001&&train.path.Hall!=null,"approach limits "+label);
                        if(train.path.inbound)arrived=true;else departed=true;
                        if(Candidate(train))sample=instant;
                    }
                    if(sample.HasValue&&arrived&&departed)break;
                }
                Check(arrived&&departed&&sample.HasValue,"mainline service "+label);
                s.testRailTime=sample;
                yield return null;yield return null;
                hudTestClick=new Vector2(W-LiveWidth+new[]{33,101,184,290}[idx],288);
                yield return null;yield return null;
                Check(s.Transit&&s.map&&s.transit.mode==kind,"mainline tab "+label);
                yield return LiveShot(label+"-network");
                var ride=s.transit.matches.Find(Candidate);
                Check(ride!=null,"mainline vehicle "+label);
                bool incoming=ride.path.inbound;
                hudTestClick=new Vector2(W-LiveWidth+(incoming?120:260),332);
                yield return null;yield return null;
                Check(s.transit.direction==(incoming?1:2)&&s.transit.matches.Contains(ride)&&
                    s.transit.matches.TrueForAll(v=>v.path.inbound==incoming),"mainline direction "+label);
                TransitFocus(s,ride,true);
                yield return LiveShot(label+"-map");
                var from=ride.position;
                s.testRailTime=sample.Value.AddSeconds(5);
                yield return null;yield return null;
                Check(Vector3.Distance(from,ride.position)>1&&s.transit.selected==ride,"train movement "+label);
                LiveMap(false);
                Check(!s.map&&s.transit.follow,"3D train "+label);
                yield return new WaitForSecondsRealtime(1.5f);
                yield return LiveShot(label+"-3d");
                Debug.Log($"Live Paris QA · {ride.Line.Label} {ride.number} · {ride.path.origin} to {ride.Destination} · Paris {ParisTransit.Ride.Clock(ride.ParisTime)} · {Vector3.Distance(from,ride.position):F0} m in 5 s");
            }
            s.testRailTime=null;
            LiveHome();s.tab=3;
            yield return LiveShot("sources");
            string prior=s.previous.city;int day=s.previous.state.Day, money=s.previous.state.Money;
            hudTestClick=new Vector2(W-143,45);
            yield return null;
            yield return null;
            Check(liveParis==null&&city==prior&&wallet.Day==day&&wallet.Money==money&&
                history.Count==s.undo.Length&&tiles==s.previous.tiles&&branch==s.branch,"restore");
            Debug.Log("Live Paris QA finished");
            Application.Quit();
        }
    }
}
