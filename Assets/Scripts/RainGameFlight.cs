using System.Collections;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        static bool CheckRainSamples(){
            long now=new System.DateTimeOffset(2026,12,31,12,0,0,System.TimeSpan.Zero).ToUnixTimeSeconds();
            bool Check(int id,string raw,float expected){
                using var gauge=RainGauge.For(id);
                gauge.latest=gauge.Parse(raw,now);
                gauge.Tick(now,false);
                if(!gauge.Fresh||gauge.latest.end!=now||!Approximately(gauge.Rate,expected))return false;
                var state=new RainState();
                double duration=gauge.minutes*60;
                double first=gauge.Take(duration*.41,false);
                gauge.Save(state);
                using var second=RainGauge.For(id);
                second.Restore(JsonUtility.FromJson<RainState>(JsonUtility.ToJson(state)),now);
                double total=first+second.Take(duration,false);
                second.latest=new RainGauge.Reading(now+60,2);
                second.Tick(now+86400,false);
                return System.Math.Abs(total-duration)<.001&&!second.Fresh&&second.Take(duration,false)==0;
            }
            bool ok=Check(5,"surface observations;description;precipitation_amount_last_hour\n07149;Unit;mm\nDatum;UTC;mm\n31.12.26;13:00;100\n31.12.26;12:00;2,4",2.4f)&&
                Check(6,"station,valid,p01i\nSFO,2026-12-31 12:00,0.10",2.54f)&&
                Check(9,"{\"20261231210000\":{\"precipitation10m\":[1.5,0],\"maxTempTime\":{\"hour\":17,\"minute\":35}}}",9)&&
                Check(10,"[{\"codi_estacio\":\"D5\",\"codi_variable\":\"35\",\"codi_base\":\"SH\",\"codi_estat\":\"V\",\"data_lectura\":\"2026-12-31T11:30:00.000\",\"valor_lectura\":\"2\"}]",4);
            using var missing=RainGauge.For(7);
            try{missing.Parse("station,valid,p01i\nNYC,2026-12-31 12:00,M",now);return false;}
            catch(InvalidDataException){return ok;}
        }
        IEnumerator GaugeFlight(){
            bool ok=false;
            try{ok=CheckRainSamples();}catch(System.Exception ex){Debug.LogException(ex);}
            Debug.Log("Gauge QA · conversion, expiry and partial restore "+ok);
            // Keep the two ASOS requests apart. Distinguish endpoint
            // availability from the offline routing and persistence tests.
            foreach(int id in new[]{6,5,8,9,10,12,7}){
                using var gauge=RainGauge.For(id);
                float deadline=Time.realtimeSinceStartup+26;
                do{
                    gauge.Tick(System.DateTimeOffset.UtcNow.ToUnixTimeSeconds(),true);
                    yield return null;
                }while(!gauge.Fresh&&Time.realtimeSinceStartup<deadline);
                Debug.Log($"Gauge QA · {id} · {gauge.Status} · fresh {gauge.Fresh}");
                ok&=gauge.Fresh;
            }
            Application.Quit(ok?0:1);
        }

        bool RainRoundTrip(bool paris){
            var file=Path.Combine(Application.temporaryCachePath,System.Guid.NewGuid()+".tide");
            try{
                var saved=SnapshotNow();
                var before=saved.rainState;
                int closed=traffic.Conditions.ClosedRoads,wet=traffic.Conditions.WetStreets;
                WriteSave(file,saved);
                var copy=ReadSave(file);
                if(paris)ExitLiveParis();
                Begin(false,copy);SetSpeed(0);Close();
                var after=traffic.SaveRain();
                bool Equal(float[] a,float[] b){
                    if((a?.Length??0)!=(b?.Length??0))return false;
                    for(int i=0;i<(a?.Length??0);i++)if(!Mathf.Approximately(a[i],b[i]))return false;
                    return true;
                }
                bool equal=after!=null&&after.world==before.world&&after.observed==before.observed&&
                    after.consumed==before.consumed&&after.remaining==before.remaining&&
                    System.Math.Abs(after.rateSeconds-before.rateSeconds)<.001&&
                    System.Math.Abs(after.seconds-before.seconds)<.001&&
                    Equal(before.pipes,after.pipes)&&Equal(before.pools,after.pools)&&
                    closed==traffic.Conditions.ClosedRoads&&wet==traffic.Conditions.WetStreets;
                var depths=new Dictionary<int,float>();
                for(int i=0;i<(after?.tiles?.Length??0);i++)depths[after.tiles[i]]=after.depths[i];
                equal&=depths.Count==before.tiles.Length;
                for(int i=0;i<before.tiles.Length;i++)
                    equal&=depths.TryGetValue(before.tiles[i],out float d)&&Approximately(d,before.depths[i]);
                Debug.Log($"Rain save QA · {city} · {before.tiles.Length} tiles · {before.basins?.Length??0} basins · {closed} closed · {before.seconds:F2} s partial minute · restored {equal}");
                return equal;
            }catch(System.Exception e){Debug.LogException(e);return false;}
            finally{File.Delete(file);File.Delete(file+".tmp");}
        }

        // A controlled shower through the playable weather and routing code.
        // Run with -havenQA or -liveParisQA -parisGameQA plus -rainGameQA.
        IEnumerator RainGameFlight(){
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-rainGaugeQA")>=0){
                yield return GaugeFlight();yield break;
            }
            bool paris=ParisPlaying;
            Close();SetSpeed(0);cycle=false;localTime=clock=10;
            yield return null;
            var conditions=traffic.Conditions;
            bool ok=!conditions.HasFlood;
            void ReportRain(bool storm){
                traffic.gauge.latest=new RainGauge.Reading(System.DateTimeOffset.UtcNow.ToUnixTimeSeconds(),storm?54:0);
                var weather=liveParis.weather;
                // Only replace this QA session's in-memory observations.
                weather.current=new ParisWeather.Report{station="QA",at=(long)liveParis.data.ViewNow,
                    rain=storm?1:0,cloud=storm?1:0,condition=storm?"Rain":"Clear"};
                weather.readings=new List<ParisWeather.Report>{weather.current};
            }
            if(paris)ReportRain(true);
            else skyMode=3;
            UpdateSky();
            traffic.WeatherStreets(wallet.Day,FastRouteRevision,focus,true);
            var field=traffic.rainStreets;
            if(field==null){Debug.LogError("Rain QA missing weather");Application.Quit(1);yield break;}
            int checks=0,drivers=0,walkers=0,inMotion=0;
            int walkTests=0,cutOff=0;
            // Independently flood-fill the dry street graph. A route through
            // water is a failure whenever any dry alternative exists.
            void CheckFoot(int a,int b){
                var open=new Queue<int>();
                var seen=new HashSet<int>{a};
                open.Enqueue(a);
                while(open.Count>0&&!seen.Contains(b)){
                    int id=open.Dequeue();
                    for(int d=0;d<4;d++){
                        if(!Curves.Connected(tiles,id,d))continue;
                        int next=Junction.Neighbour(id,d);
                        if(tiles[next].slip==0&&!conditions.Flooded(next,true)&&seen.Add(next))open.Enqueue(next);
                    }
                }
                var route=DailyRoads(a,b,false,true);
                bool dry=route!=null&&route.Count>1&&!route.Exists(k=>conditions.Flooded(k,true));
                ok&=dry==seen.Contains(b);
                if(!seen.Contains(b))cutOff++;
                if(dry)walkers++;
                walkTests++;
            }
            if(!paris){
                // Check the pedestrian threshold while the storm is growing.
                // Many blocks can become disconnected at peak rainfall.
                for(int minute=25;minute<=45;minute+=5){
                    cityHours=10+minute/60d;traffic.CitySecond=cityHours*3600;
                    traffic.WeatherStreets(wallet.Day,FastRouteRevision,focus,true);
                    for(int i=N;i<Count-N;i++){
                        if(!conditions.Flooded(i,true))continue;
                        foreach(int step in new[]{1,N}){
                            int a=i-step,b=i+step;
                            if(tiles[a].kind==Kind.Road&&tiles[b].kind==Kind.Road&&
                                !conditions.Flooded(a,true)&&!conditions.Flooded(b,true))CheckFoot(a,b);
                        }
                    }
                }
                Debug.Log($"Rain QA · growing storm · {walkTests} pedestrian routes · {cutOff} disconnected · {walkers} dry detours");
                walkTests=cutOff=0;
            }
            // Skip the wait but use the exact normal clock delta and rain input.
            localTime=11;traffic.CitySecond=cityHours*3600;
            UpdateSky();traffic.WeatherStreets(wallet.Day,FastRouteRevision,focus,true);
            float timeout=Time.realtimeSinceStartup+45;
            while(!field.Ready&&Time.realtimeSinceStartup<timeout)yield return null;
            ok&=field.Ready&&conditions.HasFlood&&conditions.ClosedRoads>0&&(!paris||field.Links>0);
            bool found=field.FindPool(out var at,out var dir);
            int closed=conditions.ClosedRoads;
            if(found){
                PickTool(0);layer=Layer.Traffic;RefreshMap();
                LiveLook(at,560,18,62);
                yield return LiveShot(paris?"game-paris-traffic":"game-azure-traffic");
                yield return Press(W/2+181,(CityBarVisible?BarTop-9:H-82)-164);
                bool visited=layer==Layer.Natural&&distance<30;
                Debug.Log("Rain QA · View flood "+visited);
                ok&=visited;
                if(!visited){
                    layer=Layer.Natural;RefreshMap();
                    LiveLook(at+Vector3.up*.25f,13,Atan2(dir.x,dir.z)*Rad2Deg+5,15);
                }
                yield return LiveShot(paris?"game-paris-rain":"game-azure-rain");
                ok&=field.Painted>0&&conditions.ClosedRoads==closed;
            }else ok=false;
            var path=new List<Vector3>();var meters=new List<float>();
            traffic.Signals(FastRouteRevision);
            int home=-1,goalCell=-1,wet=-1;
            // Compare the same measured journey with and without rain costs.
            // A different journey only counts if it avoids all the wet cells.
            if(paris&&buses.measured!=null){
                bool WetPath(int a,int b,bool walk,TrafficMonitor costs,bool wantWet){
                    path.Clear();
                    if(!buses.MeasuredJourney(a,b,walk,path,costs))return false;
                    foreach(var p in path)
                        if(conditions.Flooded(MappedStreets.TileAt(p),walk))return wantWet;
                    return !wantWet;
                }
                int[] offsets={1,N,N-1,N+1};
                for(int i=0;i<Count&&checks<700&&(drivers<3||walkers<3);i++){
                    if(!conditions.Flooded(i,false))continue;
                    foreach(int offset in offsets){
                        int a=i-6*offset,b=i+6*offset;
                        if(a<0||b>=Count||Abs(a%N-b%N)>12||!tiles[a].mapped||!tiles[b].mapped||
                           tiles[a].kind!=Kind.Road||tiles[b].kind!=Kind.Road||
                           conditions.Flooded(a,true)||conditions.Flooded(b,true))continue;
                        checks++;
                        if(WetPath(a,b,false,null,true)&&WetPath(a,b,false,conditions,false))drivers++;
                        if(WetPath(a,b,true,null,true)&&WetPath(a,b,true,conditions,false))walkers++;
                    }
                }
            }
            if(!paris)for(int i=0;i<Count&&checks<240;i++){
                if(!conditions.Flooded(i,false)||tiles[i].kind!=Kind.Road)continue;
                foreach(int step in new[]{1,N}){
                    int a=i-6*step,b=i+3*step;
                    if(a<0||b>=Count||step==1&&a/N!=b/N)continue;
                    bool straight=true;
                    var cells=new List<int>();
                    for(int k=a;k<=b;k+=step){
                        if(tiles[k].kind!=Kind.Road||k<b&&!Catalog.CanDrive(tiles[k],tiles[k+step],step==1?1:0))straight=false;
                        cells.Add(k);
                    }
                    if(!straight||conditions.Flooded(a,true)||conditions.Flooded(b,true))continue;
                    checks++;
                    bool Dry(List<int> route,bool walk)=>route!=null&&route.Count>1&&!route.Exists(k=>conditions.Flooded(k,walk));
                    CheckFoot(a,b);
                    if(traffic.WalkDetours==0&&!conditions.Flooded(i-2*step,true)&&!conditions.Flooded(i+2*step,true)){
                        path.Clear();
                        if(RoadLeg(path,i-2*step,i+2*step,false,false,cells.GetRange(4,5)))traffic.TryWetWalk(path);
                    }
                    if(!Dry(DailyRoads(a,b),false))continue;
                    drivers++;home=a;goalCell=b;wet=i;
                    path.Clear();meters.Clear();
                    if(!RoadLeg(path,a,b,true,false,cells))continue;
                    meters.Add(0);
                    for(int j=1;j<path.Count;j++)meters.Add(meters[^1]+Vector3.Distance(path[j-1],path[j]));
                    var start=path[0];var end=path[^1];
                    var car=new RoadMotion{live=true,progress=2,pose=new StreetActor{Id=291,Kind=StreetKind.Driver,Position=start}};
                    if(traffic.Divert(car,path,meters,path.Count-1,null,true)&&car.progress==2&&start==path[0]&&end==path[^1])inMotion++;
                }
            }
            if(!paris)Debug.Log($"Rain QA · peak · {walkTests} pedestrian routes · {cutOff} disconnected");
            Debug.Log($"Rain QA · {city} · {field.Rate:F1} mm/h · links {field.Links} · pools {field.Pools} · closed {closed} · painted {field.Painted} · checks {checks} · car detours {drivers} · foot detours {walkers} · moving {inMotion} · moving walkers {traffic.WalkDetours}");
            ok&=drivers>0&&walkers>0&&(paris||inMotion>0&&traffic.WalkDetours>0);
            // Save between solver minutes. The measured hour is spent,
            // so the very same fresh reading must not water the city again.
            cityHours+=17.25/3600;traffic.CitySecond=cityHours*3600;
            traffic.WeatherStreets(wallet.Day,FastRouteRevision,focus,true);
            if(!RainRoundTrip(paris)){Application.Quit(1);yield break;}
            conditions=traffic.Conditions;
            skyMode=paris?0:1;
            yield return LiveShot(paris?"game-paris-reloaded":"game-azure-reloaded");
            ok&=traffic.rainStreets?.Painted>0&&conditions.ClosedRoads==closed;
            if(paris)ok&=traffic.gauge.Take(3600,false)==0;
            UpdateSky();
            for(int i=0;i<3&&traffic.rainStreets!=null;i++){
                localTime+=2;traffic.CitySecond=cityHours*3600;
                traffic.WeatherStreets(wallet.Day,FastRouteRevision,focus,true);
            }
            ok&=!conditions.HasFlood;
            if(home>=0)ok&=DailyRoads(home,goalCell).Contains(wet);
            yield return LiveShot(paris?"game-paris-drained":"game-azure-drained");
            Debug.Log($"Rain QA · reopened {closed-conditions.ClosedRoads} · {(ok?"passed":"failed")}");
            Application.Quit(ok?0:1);
        }
    }

    public sealed partial class Transit
    {
        internal void TryWetWalk(List<Vector3> path){
            if(path.Count<2)return;
            var j=new Journey(passengers,Parking){id=16-(frame&15)};
            j.path.AddRange(path);j.meters.Add(0);
            for(int k=1;k<path.Count;k++){
                j.length+=Vector3.Distance(path[k-1],path[k]);
                j.meters.Add(j.length);
            }
            j.walk.Stage(new StreetActor{Id=j.id,Kind=StreetKind.Walker,Position=path[0]},frame);
            int prior=WalkDetours;
            walkBudget=1;ReviewWalk(j);
            if(prior==WalkDetours)return;
            if(j.path[0]!=path[0]||j.path[^1]!=path[^1]||j.walk.pose.Position!=path[0]||j.path.Count!=j.meters.Count)
                throw new System.InvalidOperationException("Walk diversion changed endpoints");
            for(int k=1;k<j.path.Count;k++)if(rainStreets.Blocks(j.path[k-1],j.path[k]))
                throw new System.InvalidOperationException("Walk diversion crossed water");
        }
    }
}
