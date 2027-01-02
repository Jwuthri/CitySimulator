using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator LiveParisMenuTest(){
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-placeQA")>=0){
                yield return PlaceFlight();yield break;
            }
            var args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"-liveMapTest");
            // The street capture needs a fully loaded map. Avoid coupling this
            // rendering test to the menu's 45 second interaction deadline.
            if(Array.IndexOf(args,"-streetQA")>=0||Array.IndexOf(args,"-drainageQA")>=0||Array.IndexOf(args,"-tunnelQA")>=0||Array.IndexOf(args,"-mappedWalkQA")>=0||Array.IndexOf(args,"-parisReliefQA")>=0){
                int world=i>=0&&i+1<args.Length&&int.TryParse(args[i+1],out int requested)&&requested is >=5 and <=12?requested:5;
                yield return LaunchLiveParis(world);
                yield break;
            }
            Open(Panel.New);mappedPicker=true;citySelection=8;
            if(i>=0&&i+1<args.Length&&int.TryParse(args[i+1],out int id)&&id is >=6 and <=12)citySelection=id+3;
            yield return LiveShot("picker");
            hudTestClick=new Vector2((W-784)/2+667,(H-583)/2+423);
            float until=Time.realtimeSinceStartup+45;
            while(liveParis==null&&Time.realtimeSinceStartup<until)yield return null;
            if(liveParis==null){Debug.LogError("Live Paris QA failed · menu entry");Application.Quit(1);}
        }
        IEnumerator PlaceFlight(){
            void Fail(string reason){Debug.LogError("Place QA failed · "+reason);Application.Quit(1);}
            rate=0;
            yield return LiveShot("place-start");
            yield return Press(PlaceButton);
            if(!findingPlace){Fail("opening finder");yield break;}
            yield return null;
            foreach(char c in "sf union square"){
                testDirectoryKey=new Event{type=EventType.KeyDown,character=c};
                for(int i=0;i<5&&testDirectoryKey!=null;i++)yield return null;
            }
            float until=Time.realtimeSinceStartup+15;
            while(!placeIndex.IsCompleted&&Time.realtimeSinceStartup<until)yield return null;
            yield return LiveShot("place-results");
            if(placeText!="sf union square"||suggestions.Count==0||suggestions[0].name!="Union Square"||
               suggestions[0].city.id!=6||suggestions[0].kind!=7){Fail("ranking or typing · "+placeText);yield break;}
            var index=placeIndex.Result;
            foreach(var (input,id) in new[]{("Union Square, S.F.",6),("nyc times square",7),("paris eiffel tower",5),
                ("london big ben",8),("tokyo tower",9),("bcn sagrada familia",10),("Dubai Burj Khalifa",11),("ams rijksmuseum",12),
                ("37.78793, -122.4075",6),("sf market street",6)}){
                var rows=index.Find(input,5);
                if(rows.Count==0||rows[0].city.id!=id){Fail(input);yield break;}
                Debug.Log($"Place QA · {input} → {rows[0].name} · {rows[0].Category}");
            }
            if(index.Find("nonexistentplace",6).Count!=0||index.Find("0, 0",6).Count!=0){Fail("no match");yield break;}
            testDirectoryKey=Event.KeyboardEvent("return");
            until=Time.realtimeSinceStartup+60;
            while(liveParis==null&&Time.realtimeSinceStartup<until)yield return null;
            if(liveParis==null){Fail("entering SF");yield break;}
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
        IEnumerator CheckHistory(LiveParisSession s,Action<bool,string> check){
            LiveHome();s.tab=0;s.collapsed=false;s.conditions=false;
            var data=s.data;var h=s.history;
            var weatherSamples=new System.Collections.Generic.List<ParisWeather.Report>{
                new ParisWeather.Report{station="A",at=100},new ParisWeather.Report{station="B",at=200},
                new ParisWeather.Report{station="A",at=300}};
            check(ParisWeather.Prior(weatherSamples,"A",250)==weatherSamples[0]&&ParisWeather.Prior(weatherSamples,"A",300)==weatherSamples[2]&&
                ParisWeather.Prior(weatherSamples,"A",99)==null&&ParisWeather.Prior(weatherSamples,"B",5601)==null,"weather replay boundaries");
            yield return null;
            float until=Time.realtimeSinceStartup+23;
            while((s.pulse.Loading||s.weather.Fetching||data.city.Busy||data.air.Busy||s.velib?.feed.Busy==true)&&Time.realtimeSinceStartup<until)yield return null;
            yield return null;
            var atlas=s.pulse.atlas;
            check(atlas!=null&&atlas.trees>1000&&atlas.facades.Count>50,"satellite and building data");
            var district=atlas.life;
            check(district!=null&&district.matched>500&&district.Businesses>50&&district.sites>200,"district survey");
            check(!district.legacy&&district.materials>0&&district.localRows>0&&district.Count(23)>0&&district.Count(3)>0,"street activity");
            check(district.Count(1)>0&&district.Count(12)>0&&district.Count(6)>0,"cafes, crossings and stations");
            check(district.limitCount>0&&district.Restrictions>0&&district.Signals>0,"road controls");
            check(s.place.id==9?atlas.models.Count>100:district.samples.Count>0,"local observations");
            Debug.Log($"District QA · {s.place.name} · {district.matched} road matches · {district.limitCount} signed limits · {district.Signals} signals · {district.open}/{district.Businesses} open · {district.sites} features · {district.construction.Count} works · {district.samples.Count} profiles · {atlas.models.Count} PLATEAU");
            h.Seek(data.now-9*86400,data.now);
            check(Math.Abs(h.cursor-data.now+7*86400)<.001,"seven day limit");h.Seek(0,data.now);
            Debug.Log($"City atlas {s.place.name} · {atlas?.trees} crowns · {atlas?.facades.Count} building matches");
            check(s.velib!=null&&s.transit!=null,"city networks");
            check(s.Paris?s.walks.profiles?.stations.Length>200:s.walks.places?.Length>1000,"activity anchors");
            check((s.place.World(s.place.lat,s.place.lon)-ParisGeo.Centre).magnitude<.1f,"local projection");
            if(s.place.id==8){
                var londonXml="<ArrayOfRoadDisruption xmlns='urn:test'><RoadDisruption><Id>mock</Id><Point>[-0.11,51.51]</Point><Category>Works</Category></RoadDisruption></ArrayOfRoadDisruption>";
                check(s.place.Events(londonXml,DateTimeOffset.UtcNow).Count==1,"London XML feed");
                check(s.place.Events(@"[{""id"":""mock"",""point"":""[-0.11,51.51]""}]",DateTimeOffset.UtcNow).Count==1,"London JSON feed");
            }
            if(s.place.id==9){
                string report=@"{""features"":[{""id"":""sample"",""geometry"":{""coordinates"":[[139.73,35.66]]},""properties"":{""常時観測点コード"":1,""時間コード"":202612300840,""上り・小型交通量"":23,""下り・大型交通量"":12,""下り・欠測"":""0""}}]}";
                var test=s.place.Events(report,new DateTimeOffset(2026,12,30,9,0,0,TimeSpan.FromHours(9)));
                check(test.Count==1&&test[0].kind=="35 veh","MLIT field mapping");
            }
            var metar=s.weather.Parse("[{\"icaoId\":\""+s.place.stations[..4]+"\",\"obsTime\":1000,\"temp\":2,\"wxString\":\"-SN\",\"cover\":\"OVC\",\"wdir\":90,\"wspd\":10,\"visib\":0.5}]")[0];
            check(metar.snow==1&&metar.rain>0&&metar.mist>0&&metar.Drift.x<0&&metar.cloud==1,"weather mapping");
            if(!s.Paris){
                if(s.place.id is 7 or 8)check(data.volumes?.sites.Length>10,"road count coverage");
                if(s.place.EventsUrl!=null){
                    s.tab=1;LiveMap(true);atlasScale=.019f;
                    yield return LiveShot("reports"+s.place.id);
                    LiveHome();s.tab=0;
                }
            }
            s.tab=4;LiveMap(true);
            s.conditions=true;
            yield return LiveShot("pulse"+s.place.id);
            s.pulse.district=true;
            yield return LiveShot("district"+s.place.id);
            s.pulse.district=false;
            s.conditions=false;LiveHome();s.tab=0;
            var local=data.local;
            double noon=data.now-(local.TimeOfDay.TotalSeconds+43200)%86400;
            hudTestClick=new Vector2(955,45);yield return null;yield return null;
            check(h.Replay&&!h.playing,"time controls");
            h.Seek(data.now-6*86400,data.now);
            yield return null;yield return null;
            Debug.Log($"Week replay {s.place.name} · {s.weather.readings.Count} weather observations · day 6 {s.weather.current?.station} · air {s.pulse.air?.value} · level {s.pulse.water?.value}");
            check(s.pulse.service==null||s.pulse.service.received<=data.ViewNow,"no future transit service");
            check(s.pulse.water==null||s.pulse.water.at<=data.ViewNow,"no future water observation");
            check(s.pulse.air==null||s.pulse.air.at<=data.ViewNow,"no future pollution report");
            h.Seek(noon,data.now);
            s.tab=4;LiveMap(true);
            yield return null;
            if(!s.Paris){
                var network=s.transit.network;
                for(int mode=0;mode<5;mode++)if(network.counts[mode]>0){s.transit.Filter(mode,"");break;}
            }
            yield return LiveShot("network"+s.place.id);
            check(s.transit.network.active.Count>0,"noon timetable");
            var paused=s.DisplayTime;
            yield return null;
            check(s.DisplayTime==paused&&(s.weather.current==null||s.weather.current.at<=data.ViewNow),"pause and no future weather");
            hudTestClick=new Vector2(62,H-38);yield return null;yield return null;
            check(h.playing,"resume");
            yield return new WaitForSecondsRealtime(.25f);
            check(s.DisplayTime>paused,"replay advances");
            h.Seek(noon,data.now);
            if(!s.Paris){
                yield return null;yield return null;
                foreach(var v in s.transit.network.active){
                    if(ParisWorld.Outside(v.position)||v.stopped)continue;
                    TransitFocus(s,v,false);break;
                }
                yield return LiveShot("vehicle"+s.place.id);
                LiveHome();s.tab=0;
            }
            hudTestClick=new Vector2(167,110);yield return null;yield return null;
            hudTestClick=new Vector2(264,330);yield return null;yield return null;
            yield return LiveShot("walk"+s.place.id);
            check(s.walks.visible>0,"mapped walkers");
            Debug.Log($"City pulse {s.place.name} · air {s.pulse.air?.value} · level {s.pulse.water?.value} · events {s.pulse.shows.Count} · transit logs {s.history.Log("service").Count}");
            string weather=s.weather.current?.station??"gap";
            int visible=s.walks.visible;
            var cafe=district.Visit(s.Paris?31:1,district.Count(s.Paris?31:1)/2);
            check(cafe!=null,"terrace matched");
            if(cafe!=null){
                StreetLook(district,cafe);
                s.conditions=true;s.pulse.district=streetInfo=true;
                yield return LiveShot("cafe"+s.place.id);
                var street=s.pulse.street;
                Debug.Log($"Street QA · {s.place.name} · {district.localRows} local rows · {district.materials} surfaces · {street.tables} tables · {street.flock} birds · {street.vehicles} services · solar {s.pulse.solar?.direct}");
                check(street.tables>0&&street.flock>0,"street rendering");
                check(s.pulse.solar==null||s.pulse.solar.at<=data.ViewNow,"solar replay");
                s.conditions=s.pulse.district=streetInfo=false;
            }
            h.Seek(data.now-.01,data.now);
            s.tab=6;s.velib.showDocks=true;LiveMap(true);
            yield return LiveShot("recorded"+s.place.id);
            check(!s.velib.replay&&s.velib.Historical,"local bike history");
            if(h.Find("bikes",195)>0)check(s.velib.Counts!=null,"recorded inventory");
            check(!h.failed,"recording integrity");
            hudTestClick=new Vector2(W-91,H-36);yield return null;yield return null;
            check(!h.Replay&&!s.velib.Historical,"return to live");
            Debug.Log($"World QA · {s.place.name} · {visible} walkers · noon METAR {weather} · now {s.weather.current?.station} · {s.transit.network.lines.Length} lines · {s.velib.live?.count} stations · {data.planes.Count} aircraft · {data.reports.Count} events");
            s.conditions=false;s.tab=0;LiveHome();
        }
        // Measure continuous wall-clock intervals, including feed refreshes.
        // Exclude menu launch, camera warmup and screenshot encoding.
        IEnumerator ParisPerformance(LiveParisSession s){
            var data=s.data;
            double Now()=>Time.realtimeSinceStartupAsDouble;
            long Memory()=>UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576;
            double started=Now();
            Debug.Log($"Paris perf ready at {started:F2}s {cam.pixelWidth}x{cam.pixelHeight} quick={quick} memory={Memory()} MiB");
            const int n=600;
            DateTimeOffset rush=default;double preview=0;
            void Fail(string reason){Debug.LogError("Live Paris QA failed · "+reason);Application.Quit(1);}
            IEnumerator Sample(string scene,bool pan=false){
                for(int i=0;i<45;i++)yield return null;
                var frames=new double[n];
                int longFrames=0,people=0,cars=0,runs=0;
                var center=focus;
                double first=Now(),prior=first;
                for(int i=0;i<n;i++){
                    if(s.testRailTime.HasValue)s.testRailTime=rush.AddSeconds(Now()-preview);
                    if(pan){
                        MidnightProbe.Begin();
                        float a=(i+1)*Mathf.PI*2/n;
                        LiveLook(center+new Vector3(Mathf.Sin(a)*710,0,Mathf.Sin(2*a)*320),
                            690+350*Mathf.Cos(a),15+32*Mathf.Sin(a),41);
                    }
                    yield return null;
                    double now=Now(),ms=(now-prior)*1000;prior=now;
                    if(pan){
                        MidnightProbe.Mark("present");string parts=MidnightProbe.End();
                        if(ms>30)Debug.Log($"Paris pan frame={i} ms={ms:F1} distance={distance:F0}"+parts);
                    }
                    frames[i]=ms;if(ms>=100)longFrames++;
                    people=Math.Max(people,s.walks.visible);cars=Math.Max(cars,s.traffic.CarCount);
                    if(s.Transit)runs=Math.Max(runs,s.transit.matches.Count);
                }
                Array.Sort(frames);
                Debug.Log($"Paris perf scene={scene} n={n} fps={n/(prior-first):F1} median={frames[299]:F1} p95={frames[569]:F1} p99={frames[593]:F1} max={frames[^1]:F1} over100={longFrames} cars={cars} walkers={people} services={runs} memory={Memory()}");
            }
            LiveHome();s.tab=0;
            yield return Sample("overview");
            yield return Sample("pan",true);
            LiveHome();
            var arc=data.arcs.Find(a=>a.current.Valid&&a.lane.HasValue&&a.name.Contains("Gesvres"))??
                data.arcs.Find(a=>a.current.Valid&&!ParisWorld.Outside(a.center));
            if(arc==null||s.transit==null||data.available<700){Fail("Missing Paris benchmark layers");yield break;}
            LiveStreet(arc,true);
            float before=s.traffic.Traveled;
            yield return Sample("street");
            if(s.traffic.Traveled<=before){Fail("No street motion");yield break;}
            LiveHome();s.tab=4;s.transit.Filter(0,"");LiveMap(true);
            yield return Sample("transit-map");
            // The live local clock can fall in a service gap. Measure a
            // second, explicitly scheduled weekday rush from the loaded GTFS.
            var weekday=s.transit.network.first;
            while(weekday.DayOfWeek==DayOfWeek.Saturday||weekday.DayOfWeek==DayOfWeek.Sunday)weekday=weekday.AddDays(1);
            rush=ParisGeo.Local(new DateTimeOffset(weekday.AddHours(7),TimeSpan.Zero));
            preview=Now();
            s.testRailTime=rush;
            Debug.Log($"Paris perf scheduled preview {rush:yyyy-MM-dd HH:mm}");
            yield return Sample("timetable-rush");
            if(s.transit.matches.Count==0){Fail("Empty weekday timetable");yield break;}
            s.testRailTime=null;
            LiveHome();s.tab=6;LiveMap(true);
            yield return Sample("bike-map");
            LiveHome();s.tab=0;
            yield return Sample("overview-return");
            Debug.Log($"Paris perf data local={data.local:yyyy-MM-dd HH:mm} arcs={data.available} measured={data.measured} planes={data.planes.Count} incidents={data.reports.Count} routes={s.transit.network.lines.Length} stations={s.velib?.live?.count} city={data.city.Status(data.now)} air={data.air.Status(data.now)} counts={data.counts.Status(data.now)}");
            int day=s.previous.state.Day,money=s.previous.state.Money;
            ExitLiveParis();
            if(liveParis!=null||city!=s.previous.city||wallet.Day!=day||wallet.Money!=money||tiles!=s.previous.tiles||
                history.Count!=s.undo.Length||branch!=s.branch){Fail("Paris return failed");yield break;}
            Debug.Log($"Paris perf finished in {Now()-started:F1}s, city restored");
            Application.Quit();
        }

        IEnumerator LiveParisFlight(){
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-hillsQA")>=0){yield return HillFlight();yield break;}
            var s=liveParis;var data=s.data;
            void Check(bool ok,string msg){
                if(!ok){Debug.LogError("Live Paris QA failed · "+msg);Application.Quit(1);}
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-dataHealthQA")>=0){
                yield return DataHealthFlight(liveParis);yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-drainageQA")>=0){
                yield return DrainageFlight(s);yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-streetQA")>=0){
                yield return StreetFlight();yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-tunnelQA")>=0){
                yield return TunnelFlight();yield break;
            }
            if(s.Paris&&Array.IndexOf(Environment.GetCommandLineArgs(),"-parisReliefQA")>=0){
                yield return null;
                LiveHome();s.tab=0;s.collapsed=true;s.walks.enabled=true;hideUI=true;
                // Pause at the most recent 09:15 local time for repeatable street traffic.
                s.history.Seek(Math.Floor(data.now-(data.local.TimeOfDay.TotalSeconds+86400-33300)%86400),data.now);
                yield return null;yield return null;
                IEnumerator Inspect(string label,Vector3 at,float range,float yaw,float pitch){
                    s.pulse.Terrain(range);
                    LiveLook(at,range,yaw,pitch);
                    yield return LiveShot("relief-"+label);
                    var ground=s.pulse.atlas.life;
                    float rise=ground.Height(at)*ground.scale;
                    Debug.Log($"Relief QA {label} · {s.DisplayTime:O} · eye {cam.transform.position:F3} · rise {rise:F3} · wet {s.weather.wet:F2} · walkers {s.walks.visible}");
                    Check(ground.scale==1&&rise>=0&&Mathf.Abs(rise-CityGrade.Datum)<.1f,"terrain height "+label);
                    Check(!quick&&Shader.GetGlobalFloat("_AO")>0,"contact shading "+label);
                }
                var crossing=new Vector3(4151,0,5733);
                yield return Inspect("haussmann",crossing,98,277,14);
                yield return Inspect("crossing",crossing,80,263,23);
                yield return Inspect("boulevard",crossing,103,98,17);
                s.daylight=true;
                var tower=RealRegion.Current.focal;tower.y=0;
                yield return Inspect("eiffel",tower+Vector3.up*18,116,36,12);
                yield return Inspect("pier",tower+Quaternion.Euler(0,36,0)*new Vector3(45,19,-45),78,3,15);
                yield return Inspect("street",crossing+Vector3.up*1.5f,25,277,10);
                Debug.Log("Paris relief checks finished");
                Application.Quit();yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-materialsQA")>=0){
                yield return MaterialsFlight(s);yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-mappedWalkQA")>=0){
                yield return null;
                var district=s.pulse.atlas.life;
                s.history.Seek(data.now-(data.local.TimeOfDay.TotalSeconds+43200)%86400,data.now);
                LiveHome();s.tab=0;s.collapsed=true;s.walks.enabled=true;
                int kind=s.Paris?31:1;
                var cafe=district.Visit(kind,district.Count(kind)/2);
                if(cafe!=null)StreetLook(district,cafe);
                else LiveLook(focus,102,33,50);
                int prefs=SceneDetail.value;
                for(int mode=0;mode<3;mode++){
                    SceneDetail.value=(prefs&~(3<<8))|(mode<<8);
                    yield return LiveShot("crowd-"+mode);
                    int n=s.walks.visible;
                    Debug.Log($"Mapped walkers {s.place.name} level {mode} visible {n}");
                    Check(n>0&&n<=(mode==0?384:mode==1?736:960),"walker count");
                }
                SceneDetail.value=prefs;
                Debug.Log("Mapped walk finished");
                Application.Quit();yield break;
            }
            if(s.place.id==12){
                string amsterdamPrevious=s.previous.city;
                Check(RealRegion.Current.world==12&&RealRegion.Current.buildingCount>=80000,"Amsterdam map");
                float amsterdamDeadline=Time.realtimeSinceStartup+25;
                while(s.weather.readings.Count==0&&Time.realtimeSinceStartup<amsterdamDeadline)yield return null;
                yield return LiveShot("amsterdam");
                Check(s.place.Local(new DateTimeOffset(2026,7,1,0,0,0,TimeSpan.Zero)).Offset.Hours==2,"Amsterdam summer time");
                Debug.Log($"Amsterdam weather observations={s.weather.readings.Count} aircraft={data.planes.Count}");
                Check(s.walks.places?.Length>0,"Amsterdam local places");
                s.tab=0;s.conditions=true;LiveMap(true);
                yield return LiveShot("amsterdam-weather");
                ExitLiveParis();Check(city==amsterdamPrevious,"Amsterdam return");
                Debug.Log("World QA passed · Amsterdam");Application.Quit();yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-placeQA")>=0){
                yield return LiveShot("place-pin");
                Check(destination?.name=="Union Square"&&s.place.id==6&&
                    (focus-new Vector3(4447.2f,0,4425.6f)).magnitude<1,"Union Square camera");
                yield return Press(555,45);
                yield return LiveShot("place-map");
                Check(s.map&&(atlasCenter-new Vector2(4447.2f,4425.6f)).magnitude<1,"map center");
                yield return Press(425,45);
                Check(!s.map&&destination!=null,"return to 3D");
                yield return Press(PlaceButton);
                placeText="sf ferry building";yield return null;yield return null;
                yield return Press(W/2,Mathf.Max(85,(H-490)*.34f)+130);
                Check(destination?.name=="Ferry Building"&&!findingPlace,"click another result");
                yield return Press(PlaceButton.xMax+307,PlaceButton.center.y);
                Check(destination==null,"clear pin");
                ExitLiveParis();
                Check(city==s.previous.city&&tiles==s.previous.tiles&&destination==null,"restore game");
                Debug.Log("Place QA finished");Application.Quit();yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-streetLifeQA")>=0){
                yield return null;
                var d=s.pulse.atlas.life;
                s.history.Seek(data.now-(data.local.TimeOfDay.TotalSeconds+43200)%86400,data.now);
                yield return null;yield return null;
                LiveHome();s.tab=0;s.conditions=true;s.pulse.district=true;
                yield return null;
                hudTestClick=new Vector2(252,552);yield return null;yield return null;
                Check(streetInfo,"street detail button");
                for(int j=0;j<3;j++){
                    hudTestClick=new Vector2(70+105*j,560);
                    yield return null;yield return null;
                    yield return LiveShot("visit"+s.place.id+"-"+j);
                    Check(Mathf.Abs(distance-(j==0?17:j==1?25:92))<.1f&&!s.map,"street visit "+j);
                    if(j==0){
                        Check(s.pulse.street.tables>0,"noon terrace");
                        Check(Mathf.Abs(cam.WorldToViewportPoint(focus).y-.5f)<.035f,"terrace framing");
                    }
                }
                hudTestClick=new Vector2(254,402);yield return null;yield return null;
                Check(detailCard&&d.ShopCount>0&&d.Count(48)>0&&d.Count(45)>0&&d.Count(44)>0&&d.Count(45+s.place.id)>0,"detail surveys");
                Check(d.cover!=null&&d.thermal!=null&&d.sceneDate>20220000,"thermal data");
                var testStrip=d.Example(48);
                var axis=(testStrip.q-testStrip.p).normalized;
                float yaw=Mathf.Atan2(axis.x,axis.z)*Mathf.Rad2Deg;
                var testPlane=new ParisFlight{knots=135,climb=-700};
                var fix=testStrip.p-axis*650+Vector3.up*(Mathf.Max(0,testStrip.a-(s.Paris?40:0))+46);
                var observed=d.Approach(testPlane,fix,ref yaw,Vector2.zero,0);
                Check(testPlane.runway!=null&&observed==fix,"observed runway position preserved");
                var estimated=d.Approach(testPlane,fix,ref yaw,Vector2.zero,15);
                Check(estimated.y<fix.y&&estimated.y>0,"estimated approach");
                testPlane.climb=1200;
                var takeoff=Vector3.Lerp(testStrip.p,testStrip.q,.7f)+Vector3.up*(Mathf.Max(0,testStrip.a-(s.Paris?40:0))+4);
                Check(d.Approach(testPlane,takeoff,ref yaw,Vector2.zero,15).y>takeoff.y,"estimated departure");
                for(int j=0;j<4;j++){
                    hudTestClick=j==3?new Vector2(254,402):new Vector2(70+105*j,560);
                    yield return null;yield return null;
                    yield return LiveShot("detail"+s.place.id+"-"+j);
                    Check(j==3?indoorPlan||s.place.id==9:localSite!=null,"detail visit "+j);
                }
                Debug.Log($"Detail QA · {s.place.name} · {d.ShopCount} destinations · {d.Count(42)} access · {d.roofs.Count} roofs · {d.fixtures.Count} fixtures · {d.Count(45+s.place.id)} local · {d.Count(48)} runways · scene {d.sceneDate}");
                d.Update(new DateTimeOffset(2026,1,1,8,15,0,data.local.Offset),s.pulse.atlas);
                Check(!d.schoolDay&&d.holiday&&d.schoolRush==0,"holiday closure");
                d.Update(new DateTimeOffset(2026,9,15,s.place.id==11?7:8,25,0,data.local.Offset),s.pulse.atlas);
                Check(d.schoolDay&&d.schoolRush>.7f,"school peak");
                if(s.place.id==6)Check(d.collection>0,"SF sweeping schedule");
                ExitLiveParis();
                Debug.Log("Street visits passed · "+s.place.name);
                Application.Quit();yield break;
            }
            if(s.Paris&&Array.IndexOf(Environment.GetCommandLineArgs(),"-parisPerf")>=0){
                yield return ParisPerformance(s);yield break;
            }
            if(!s.Paris){
                yield return CheckHistory(s,Check);
                string priorCity=s.previous.city;
                ExitLiveParis();
                Check(city==priorCity,"world city restored");
                Debug.Log("World QA passed · "+s.place.name);Application.Quit();yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-otherStreets")>=0)
                yield return SurveyMapped("Live");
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
            Check(ParisGeo.LastWeekEnd(Utc(4,5,0),2)==Utc(3,22,2),"earlier week across skipped hour");
            var earlierDates=new[]{Utc(12,19,2),Utc(12,12,2),Utc(12,5,2)};
            string Counter(int day,int id)=>"{\"iu_ac\":\""+id+"\",\"t_1h\":\"2026-12-"+day+"T02:00:00Z\",\"etat_barre\":\"Ouvert\",\"etat_trafic\":\"Fluide\",\"q\":235,\"k\":1.5}";
            var fallback=ParisData.Traffic("["+Counter(12,3)+","+Counter(19,1)+","+Counter(26,5)+","+Counter(12,2)+"]",earlierDates,out var trafficStamp);
            Check(trafficStamp==earlierDates[0]&&fallback.Count==1&&fallback.ContainsKey(1),"latest matching counter hour only");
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
            if(data.comparable>0){
                var priorHour=ParisGeo.Local(data.comparableEnd.AddHours(-1));
                Check(data.measured==0&&data.comparableWeeks>=2&&data.comparableWeeks<=4&&
                    priorHour.Date==data.local.Date.AddDays(-7*data.comparableWeeks)&&priorHour.Hour==data.local.Hour,"earlier Paris counter hour");
                Debug.Log($"Live Paris QA · {data.comparable} comparable sections at {priorHour:yyyy-MM-dd HH:mm}");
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
            hudTestClick=new Vector2(W-LiveWidth+84,165);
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
            s.testRailTime=ParisGeo.Local(Utc(12,29,13)).AddMinutes(20);
            hudTestClick=new Vector2(W-LiveWidth+151,165);
            yield return null;yield return null;
            Check(s.Boats&&s.map,"Seine activity tab");
            var river=s.seine;
            Check(river.matches.Count>=6&&river.routes[0].calls.Length==10,"Seine daytime service");
            Check(ParisSeine.ParseBoard("<li class='info-traffic__station--closed' data-station='concorde'>Escale fermée</li>")==null,"closed pier");
            const string sampleBoard="<li data-station='concorde'>23 min 49 min</li><li data-station='hotel'>2 min 28 min</li>"+
                "<li data-station='louvre'><span>13</span>&nbsp;min 39 min</li>";
            var parsed=ParisSeine.ParseBoard(sampleBoard);
            Check(parsed!=null&&parsed[7][0]==13&&parsed[8][1]==49,"Seine departure board");
            // Replay the public HTML format offline. Suppress live HTTP while
            // checking alignment, disappearing forecasts and unchanged pages.
            var sampleTime=ParisGeo.Local(Utc(12,29,9)).AddMinutes(5);
            const string fixture="<li data-station='invalides'>7 min 33 min</li><li data-station='orsay'>15 min 41 min</li>"+
                "<li data-station='saint-germain'>22 min 48 min</li>";
            river.board.next=double.PositiveInfinity;
            river.ReadBoard(ParisSeine.ParseBoard(fixture),1000);
            river.Tick(sampleTime,1000,true,.05f);
            Check(river.CanUseBoard&&river.active[0].forecast&&river.active[0].adjustment>0,"Batobus countdown alignment");
            river.ReadBoard(ParisSeine.ParseBoard(fixture),1090);
            river.Tick(sampleTime.AddSeconds(166),1166,true,.05f);
            Check(!river.CanUseBoard&&!river.active[0].forecast&&river.active[0].adjustment==0,"Batobus stale estimate");
            river.ReadBoard(null,1166);river.board.next=0;
            river.Tick(s.DisplayTime,data.now,false,.05f);
            var reading=ParisSeine.ReadGauge("{\"data\":[{\"code_station\":\"F700000103\",\"date_obs\":\"2026-12-29T21:20:00Z\",\"grandeur_hydro\":\"H\",\"resultat_obs\":954},{\"code_station\":\"F700000103\",\"date_obs\":\"2026-12-29T21:20:00Z\",\"grandeur_hydro\":\"Q\",\"resultat_obs\":211000}]}");
            Check(Math.Abs(reading.height-.954)<.0001&&reading.flow==211,"Seine gauge units");
            while(river.gauge.Busy)yield return null;
            Debug.Log("Live Paris QA · Hub’Eau · "+river.GaugeText(data.now));
            yield return LiveShot("seine-map");
            for(int boatLine=0;boatLine<3;boatLine++){
                int kind=boatLine;
                if(boatLine==2){
                    s.testRailTime=ParisGeo.Local(Utc(12,29,20)).AddMinutes(18);
                    yield return null;yield return null;
                }
                var boat=river.matches.Find(v=>v.line==kind&&v.speed>1);
                Check(boat!=null,"Seine sailing "+boatLine);
                var boatStart=boat.position;
                if(boatLine==0){
                    hudTestClick=new Vector2(W-LiveWidth+110,358);
                    yield return null;yield return null;
                    Check(river.selected==boat&&!s.map,"Select Batobus from the board");
                }else BoatFocus(s,boat,false);
                s.daylight=boatLine!=2;
                s.testRailTime=s.testRailTime.Value.AddSeconds(5);
                yield return null;yield return null;
                float moved=Vector3.Distance(boatStart,boat.position);
                Check(river.selected==boat&&river.follow&&!s.map&&moved>2&&moved<42,"Seine movement "+boatLine);
                Debug.Log($"Live Paris QA · {ParisSeine.Names[boatLine]} · {ParisSeine.Clock(boat.departure)} · {boat.position} · {moved:F1} m in 5 s");
                yield return new WaitForSecondsRealtime(1.35f);
                yield return LiveShot("seine-"+ParisSeine.Badges[boatLine]);
            }
            river.Filter(0);
            s.testRailTime=ParisGeo.Local(Utc(12,29,9)).AddMinutes(12.5);
            yield return null;yield return null;
            Check(river.matches.Count==1&&river.matches[0].stopped&&river.matches[0].Next=="Invalides"&&
                river.matches[0].speed==0,"Batobus dwell");
            BoatFocus(s,river.matches[0],false);
            yield return new WaitForSecondsRealtime(.86f);
            yield return LiveShot("seine-invalides");
            s.testRailTime=s.testRailTime.Value.AddMinutes(1);
            yield return null;yield return null;
            Check(river.matches[0].Next=="Musée d’Orsay"&&river.matches[0].speed>0,"Batobus departure");
            river.Filter(-1);LiveMap(true);
            s.testRailTime=ParisGeo.Local(Utc(12,29,22)).AddMinutes(45);
            yield return null;yield return null;
            Check(river.matches.Count==0&&river.selected==null,"Seine after service");
            hudTestClick=new Vector2(W-LiveWidth+72,H-103);
            yield return null;yield return null;
            Check(s.riverPreview&&s.DisplayTime.Hour==14&&river.matches.Count>4,"Seine afternoon preview");
            s.riverPreview=false;
            s.testRailTime=null;
            yield return CheckVelib(s,Check);
            yield return CheckLayers(s,Check);
            yield return CheckHistory(s,Check);
            LiveHome();s.tab=3;
            yield return LiveShot("sources");
            hudTestClick=new Vector2(W-LiveWidth+78,113);
            yield return null;yield return null;
            Check(s.tab==8&&s.updates.Ready&&s.updates.loaded.Count==ParisUpdates.Groups.Length&&s.updates.problem==null,"automatic updates panel");
            yield return LiveShot("updates");
            string prior=s.previous.city;int day=s.previous.state.Day, money=s.previous.state.Money;
            hudTestClick=new Vector2(W-143,45);
            yield return null;
            yield return null;
            if(s.playable){
                Check(ParisPlaying,"return to Paris game");
                ReturnFromParis();yield return null;yield return null;
            }
            Check(liveParis==null&&city==prior&&wallet.Day==day&&wallet.Money==money&&
                history.Count==s.undo.Length&&tiles==s.previous.tiles&&branch==s.branch,"restore");
            Debug.Log("Live Paris QA finished");
            Application.Quit();
        }
    }
}
