using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Haven
{
    public sealed partial class Transit
    {
        internal void TraceTraffic(BinaryWriter stream){
            void Actor(in StreetActor a){
                stream.Write(a.Id);stream.Write((int)a.Kind);
                stream.Write(a.Position.x);stream.Write(a.Position.y);stream.Write(a.Position.z);
                stream.Write(a.Forward.x);stream.Write(a.Forward.y);stream.Write(a.Forward.z);
            }
            stream.Write(CitySecond);
            stream.Write(LocalTraffic?bodyCount:0);
            stream.Write(LocalTraffic?otherCount:0);
            if(!LocalTraffic)return;
            for(int i=0;i<bodyCount;i++){
                var d=moving[i].driver;
                Actor(d.pose);
                stream.Write(d.progress);stream.Write(d.speed);stream.Write(d.wait);
                stream.Write(d.blocker);stream.Write(d.committed);stream.Write(d.next);
            }
            for(int i=0;i<otherCount;i++)Actor(others[i].actor);
        }
    }

    public sealed partial class Mayor
    {
        sealed class ClockPhases:IDisposable
        {
            readonly UnityEngine.LowLevel.PlayerLoopSystem original;
            readonly string path;
            readonly (string name, double time, double ms, int frame, int gc)[] slow=new (string,double,double,int,int)[32768];
            int count;
            double last;
            string phase;
            public ClockPhases(string folder){
                path=Path.Combine(folder,"phases.csv");
                original=UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop();
                var root=Wrap(original);
                UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(root);
            }
            UnityEngine.LowLevel.PlayerLoopSystem Wrap(UnityEngine.LowLevel.PlayerLoopSystem part){
                var children=part.subSystemList;
                if(children==null||children.Length==0)return part;
                var expanded=new System.Collections.Generic.List<UnityEngine.LowLevel.PlayerLoopSystem>();
                foreach(var child in children){
                    var name=child.type?.Name??"unknown";
                    expanded.Add(new UnityEngine.LowLevel.PlayerLoopSystem{type=typeof(ClockPhases),updateDelegate=()=>Tick(name)});
                    expanded.Add(Wrap(child));
                }
                var label="after_"+part.type?.Name;
                expanded.Add(new UnityEngine.LowLevel.PlayerLoopSystem{type=typeof(ClockPhases),updateDelegate=()=>Tick(label)});
                part.subSystemList=expanded.ToArray();
                return part;
            }
            void Tick(string current){
                double now=Time.realtimeSinceStartupAsDouble;
                double ms=(now-last)*1000;
                if(last>0&&ms>.8&&count<slow.Length)slow[count++]=(phase,now,ms,Time.frameCount,GC.CollectionCount(0));
                last=now;phase=current;
            }
            public void Dispose(){
                UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(original);
                using var f=new StreamWriter(path);
                f.WriteLine("phase,uptime_s,ms,frame,collections");
                for(int i=0;i<count;i++){
                    var v=slow[i];
                    f.WriteLine(FormattableString.Invariant($"{v.name},{v.time:F7},{v.ms:F5},{v.frame},{v.gc}"));
                }
            }
        }

        // Input cadence is independent of actual frame throughput. Compare at
        // the same 1/30 s boundaries including all camera transitions.
        IEnumerator TrafficClockFlight(bool paris){
            var args=Environment.GetCommandLineArgs();
            int index=Array.IndexOf(args,"-clockHz");
            int hz=index<0?60:int.Parse(args[index+1]);
            if(hz!=0&&hz!=30&&hz!=60&&hz!=120)throw new ArgumentException("Expected 0, 30, 60 or 120");
            bool realtime=Array.IndexOf(args,"-realTrafficClock")>=0;
            if(realtime&&CityRendering.AuditPassengers)throw new ArgumentException("Audit requires fixed inputs");
            int streetArg=Array.IndexOf(args,"-streetSeconds");
            int streetSeconds=streetArg<0?6:int.Parse(args[streetArg+1]);
            bool streetOnly=Array.IndexOf(args,"-streetOnly")>=0;
            if(streetSeconds<1||streetSeconds>180||!realtime&&(streetOnly||streetArg>=0))
                throw new ArgumentException("Street timing options require -realTrafficClock and 1–180 seconds");
            int group=realtime?1:hz==0?2:hz/30;
            string folder=Path.GetDirectoryName(Application.consoleLogPath);
            paceFrames=false;Application.targetFrameRate=-1;QualitySettings.vSyncCount=0;
            // Start can launch this coroutine before the first Update. Resume
            // after Update so each yield below corresponds to exactly one input.
            fixedTrafficProbe=true;probeStep=0;SetSpeed(0);
            yield return null;
            fixedTrafficProbe=!realtime;fastDays=false;motion=true;SetSpeed(1);
            dayMinutes=24;localTime=8.25f;clock=localTime;cycle=true;trafficRemainder=0;
            var center=paris?ParisGeo.Centre:focus;
            Debug.Log($"Traffic clock prior={CityRendering.PriorClock} priorEastFrame={CityRendering.PriorEastFrame} hz={hz} realtime={realtime} paris={paris} {Screen.width}x{Screen.height} {SystemInfo.graphicsDeviceName} population={sim.Stats.Population} focus={center} MSAA={QualitySettings.antiAliasing}");
            if(realtime)Debug.Log($"Clock anchor {DateTime.UtcNow:O} uptime={Time.realtimeSinceStartupAsDouble:F7}");
            using var audit=CityRendering.AuditPassengers?new Passengers.Audit(folder):null;
            using var shown=audit==null?null:new BinaryWriter(File.Create(Path.Combine(folder,"visible.bin")));
            using var poses=audit==null?null:new BinaryWriter(File.Create(Path.Combine(folder,"poses.bin")));
            traffic.AuditScanFrames=CityRendering.ScanInterval();
            using var csv=new StreamWriter(Path.Combine(folder,"frames.csv"));
            csv.WriteLine("scene,frame,ms,update_ms,traffic_ms,interval_ms,uptime_s");
            tokyoProfiling=true;
            var times=new double[realtime?Math.Max(8192,streetSeconds*1000):180*group];
            var uptime=new double[times.Length];
            var cpu=new double[times.Length];
            var intervals=new double[times.Length];
            var cars=new double[times.Length];
            var trace=realtime&&Array.IndexOf(args,"-clockTrace")>=0
                ?cam.gameObject.AddComponent<CameraHitchTrace>():null;
            if(trace)trace.Prepare(times.Length);
            var hud=trace?new double[times.Length]:null;
            var gc=trace?new int[times.Length]:null;
            using var phases=Array.IndexOf(args,"-clockPhases")<0?null:new ClockPhases(folder);
            foreach(string scene in new[]{"city","traffic","street"}){
                if(streetOnly&&scene!="street")continue;
                int duration=(scene=="street"?streetSeconds:6)*1000;
                if(panel!=Panel.None)Open(Panel.None);
                utilitySection=false;
                if(layer!=Layer.Natural){layer=Layer.Natural;RefreshMap();}
                if(scene=="traffic"){
                    if(paris){liveParis.counters=true;ParisGameLayer(Layer.Traffic);}
                    else{Open(Panel.Layers);layer=Layer.Traffic;RefreshMap();}
                }
                float range=scene=="city"?(paris?14000:4200):scene=="traffic"?405:105;
                LiveLook(center,range,-22,range>1500?80:41);
                double start=0,last=0,sum=0;
                int frames=0,unfocused=0,resized=0;
                int width=Screen.width,height=Screen.height;
                if(realtime){
                    double warm=Time.realtimeSinceStartupAsDouble+(scene=="city"||streetOnly?5:2);
                    while(Time.realtimeSinceStartupAsDouble<warm)yield return null;
                }
                if(trace){
                    trace.Begin(scene,view);
                    trace.Record(0,0,distance,view,traffic.ActorGpuInputs);
                    hudMs=0;
                }
                for(int sample=realtime?0:scene=="city"?-150:-60;sample<(realtime?times.Length:180);sample++){
                    if(sample==0){start=cityHours;last=Time.realtimeSinceStartupAsDouble;}
                    for(int part=0;part<group;part++){
                        probeStep=hz==0?(part==0?1f/120:1f/40):1f/hz;
                        yield return null;
                        if(sample<0)continue;
                        int i=frames++;
                        double now=Time.realtimeSinceStartupAsDouble;
                        uptime[i]=now;times[i]=1000*(now-last);last=now;sum+=times[i];
                        intervals[i]=Time.unscaledDeltaTime*1000;
                        cpu[i]=ProfileElapsed(profileUpdate);cars[i]=trafficMs;
                        if(trace){
                            if(!Application.isFocused)unfocused++;
                            if(width!=Screen.width||height!=Screen.height)resized++;
                            trace.Record(i,(float)intervals[i],distance,view,traffic.ActorGpuInputs);
                            hud[i]=hudMs;hudMs=0;gc[i]=GC.CollectionCount(0);
                        }
                    }
                    if(realtime&&sum>=duration)break;
                    if(!realtime&&scene=="city"&&sample==-150&&Math.Abs((cityHours-8.25)*3600-2)>.001)
                        throw new InvalidOperationException($"Unexpected first traffic sample {cityHours:R}");
                    audit?.Check(passengers,traffic,localTime*60,scene,sample);
                    if(poses!=null){
                        traffic.TraceTraffic(poses);
                        shown.Write(traffic.Street.Count);
                        for(int actor=0;actor<traffic.Street.Count;actor++){
                            var a=traffic.Street.Items[actor];
                            shown.Write(a.Id);shown.Write((int)a.Kind);
                            shown.Write(a.Position.x);shown.Write(a.Position.y);shown.Write(a.Position.z);
                            shown.Write(a.Forward.x);shown.Write(a.Forward.y);shown.Write(a.Forward.z);
                        }
                        shown.Write(observations.Count);
                        foreach(var o in observations){
                            shown.Write(o.id);shown.Write(o.value);
                            shown.Write(o.from.x);shown.Write(o.from.y);shown.Write(o.from.z);
                            shown.Write(o.to.x);shown.Write(o.to.y);shown.Write(o.to.z);
                        }
                    }
                }
                if(realtime&&sum<duration)throw new InvalidOperationException("Clock timing buffer exhausted");
                for(int i=0;i<frames;i++)
                    csv.WriteLine(FormattableString.Invariant($"{scene},{i},{times[i]:F5},{cpu[i]:F5},{cars[i]:F5},{intervals[i]:F5},{uptime[i]:F7}"));
                csv.Flush();poses?.Flush();
                if(trace){
                    int worst=0;
                    for(int i=1;i<frames;i++)if(intervals[i]>intervals[worst])worst=i;
                    trace.Detail(scene,worst);
                    Debug.Log($"Clock window {scene} {width}x{height} unfocused={unfocused} resized={resized} frames={frames}");
                    Debug.Log($"Peak {scene} previous HUD={hud[worst]:F3} ms, collections={gc[frames-1]-gc[0]}");
                }
                Debug.Log($"Traffic camera {scene} depth={cam.depthTextureMode} y={cam.transform.position.y} lens={SceneDetail.Lens}");
                ulong manifest=RenderManifest(out var bookings);
                Debug.Log($"City sample {scene} fps={1000*frames/sum:F2} simSeconds={(cityHours-start)*3600:F4} hour={cityHours:F8} pop={sim.Stats.Population} range={distance} layer={layer} moving={traffic.AuditMoving} scans={traffic.AuditScanCount} reservations={bookings:X16} manifest={manifest:X16}");
                if(cityHours<=start||Pace<=0)throw new InvalidOperationException("Simulation stopped");
                if(audit!=null&&CityRendering.Replay){
                    yield return new WaitForEndOfFrame();
                    var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                    image.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
                    File.WriteAllBytes(Path.Combine(folder,scene+".png"),image.EncodeToPNG());
                    Destroy(image);
                }
            }
            if(audit!=null){
                var report=traffic.Conditions;
                Debug.Log($"Passenger audit passed frames={audit.frames} tickets={audit.tickets} roadsChecked={report.CheckedRoads} refreshes={report.RefreshCount}");
            }
            Debug.Log("City render finished");Application.Quit();
        }
    }
}
