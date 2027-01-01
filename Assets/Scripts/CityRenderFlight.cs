using System;
using System.Collections;
using System.IO;
using UnityEngine;
using Unity.Profiling;
using static UnityEngine.Mathf;

namespace Haven
{
    // Compare both rendering paths in one player. Only the benchmark fixes
    // the clock step. Real frame durations include Update, rendering and UI.
    internal static class CityRendering
    {
        static readonly string[] Args=Environment.GetCommandLineArgs();
        internal static readonly bool Measure=Array.IndexOf(Args,"-cityRenderQA")>=0;
        // Separate correctness runs fix Unity's frame clock and give both
        // paths the same route-work quotas. Never use replay FPS in reports.
        internal static readonly bool Replay=Measure&&Array.IndexOf(Args,"-replayRender")>=0;
        internal static readonly bool Reference=Measure&&Array.IndexOf(Args,"-referenceRender")>=0;
        // Compare with the previous optimized renderer, independently of the
        // original, unbatched reference. Keep ordinary launches on the new path.
        internal static readonly bool Overview=Measure&&Array.IndexOf(Args,"-parisOverviewQA")>=0;
        internal static readonly bool PriorOverview=Reference||Overview&&Array.IndexOf(Args,"-priorOverview")>=0;
        internal static readonly bool TrafficMinute=Measure&&Array.IndexOf(Args,"-trafficMinuteQA")>=0;
        internal static readonly bool PriorTrafficMinute=TrafficMinute&&Array.IndexOf(Args,"-priorTrafficMinute")>=0;
        internal static readonly bool AuditPassengers=TrafficMinute&&Array.IndexOf(Args,"-passengerAudit")>=0;
        internal static readonly bool TrafficClock=Measure&&Array.IndexOf(Args,"-trafficClockQA")>=0;
        internal static readonly bool PriorClock=TrafficClock&&Array.IndexOf(Args,"-priorTrafficClock")>=0;
        internal static readonly bool PriorEastFrame=PriorClock||TrafficClock&&Array.IndexOf(Args,"-priorEastFrame")>=0;
        internal static int ScanInterval(){
            int i=Array.IndexOf(Args,"-auditScanFrames");
            if(i<0)return 0;
            if(!Replay||i+1>=Args.Length||!int.TryParse(Args[i+1],out int frames)||frames<1)
                throw new ArgumentException("Use -replayRender and a positive -auditScanFrames value");
            return frames;
        }

        // Verification launches only. Check before the combined mesh drops
        // its CPU copy, including faces hidden from the screenshot.
        internal static int CheckedVertices,CheckedIndices;
        internal static void CheckDistricts(CombineInstance[] parts,Mesh combined){
            var positions=combined.vertices;var normals=combined.normals;
            var colors=combined.colors32;var indices=combined.triangles;
            var lots=new System.Collections.Generic.List<Vector2>();
            var sourceLots=new System.Collections.Generic.List<Vector2>();
            combined.GetUVs(1,lots);
            int offset=0,index=0;
            foreach(var part in parts){
                var source=part.mesh;
                var p=source.vertices;var n=source.normals;var c=source.colors32;
                source.GetUVs(1,sourceLots);
                for(int i=0;i<p.Length;i++){
                    int j=i+offset;
                    if(!p[i].Equals(positions[j])||!n[i].Equals(normals[j])||
                       !c[i].Equals(colors[j])||sourceLots[i].x!=lots[j].x)
                        throw new InvalidOperationException("District vertex, color, normal or lot mismatch");
                }
                foreach(int vertex in source.triangles)
                    if(vertex+offset!=indices[index++])throw new InvalidOperationException("District face mismatch");
                offset+=p.Length;
            }
            if(index!=indices.Length||offset!=positions.Length)throw new InvalidOperationException("District count mismatch");
            CheckedVertices+=offset;CheckedIndices+=index;
        }
    }

    public sealed partial class Mayor
    {
        // Sample the actual reservations and dispatch counters outside timing.
        ulong RenderManifest(out ulong reservations){
            ulong h=14695981039346656037UL;
            void Add(int value)=>h=unchecked((h^(uint)value)*1099511628211UL);
            Add(passengers.Count);
            for(int i=0;i<passengers.Count;i++){
                var t=passengers.Get(i);
                Add(t.id);Add(t.network);Add(t.vehicle);Add(t.seat);Add(t.from);Add(t.to);Add(t.run);
                Add(BitConverter.SingleToInt32Bits(t.aboard));Add(BitConverter.SingleToInt32Bits(t.exit));
            }
            reservations=h;
            foreach(var l in passengers.lines)if(l!=null){
                Add(l.boarded);
                for(int i=0;i<l.fleet;i++){Add(l.entered[i]);Add(l.exited[i]);Add(l.load[i]);}
                foreach(int waiting in l.waiting)Add(waiting);
            }
            return h;
        }
        IEnumerator CityRenderFlight(bool paris){
            if(CityRendering.TrafficClock){yield return TrafficClockFlight(paris);yield break;}
            string folder=Path.GetDirectoryName(Application.consoleLogPath);
            paceFrames=false;Application.targetFrameRate=-1;QualitySettings.vSyncCount=0;
            if(CityRendering.Replay)Time.captureFramerate=60;
            fixedTrafficProbe=true;fastDays=false;motion=true;SetSpeed(1);
            localTime=8.25f;clock=localTime;cycle=true;
            var center=paris?ParisGeo.Centre:focus;
            Debug.Log($"City render {(paris?"Paris":"Dense")} replay={CityRendering.Replay} reference={CityRendering.Reference} {Screen.width}x{Screen.height} {SystemInfo.graphicsDeviceName} population={sim.Stats.Population} focus={center} MSAA={QualitySettings.antiAliasing}");
            bool overview=paris&&CityRendering.Overview;
            if(overview)Debug.Log($"Paris overview prior={CityRendering.PriorOverview} detail={SceneDetail.value} quick={quick}");
            bool minuteQA=CityRendering.TrafficMinute;
            using var audit=CityRendering.AuditPassengers&&!paris?new Passengers.Audit(folder):null;
            if(audit!=null)traffic.AuditScanFrames=CityRendering.ScanInterval();
            if(minuteQA)Debug.Log($"Traffic minute prior={CityRendering.PriorTrafficMinute} roads={sim.TrafficRoadCount}");
            int count=overview||minuteQA?360:180;
            var refresh=minuteQA?new double[count]:null;
            var times=new double[count];
            var cpu=new double[count];
            var cars=new double[count];
            var draw=new long[count];
            var tris=new long[count];
            using var batches=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count");
            using var triangles=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count");
            using var csv=new StreamWriter(Path.Combine(folder,"frames.csv"));
            csv.WriteLine("scene,frame,ms,update_ms,traffic_ms,draws,triangles"+(minuteQA?",refresh_ms":""));
            tokyoProfiling=true;
            var scenes=minuteQA&&!paris?new[]{"city","traffic","return"}:
                overview?new[]{"city","orbit","utilities","street","return"}:
                new[]{"city","street","zoom","traffic","metro","pollution",paris?"utilities":"rain"};
            foreach(var scene in scenes){
                if(panel!=Panel.None)Open(Panel.None);
                utilitySection=false;
                if(layer!=Layer.Natural){layer=Layer.Natural;RefreshMap();}
                var at=center;
                if(scene=="traffic"||scene=="pollution"){
                    var mode=scene=="traffic"?Layer.Traffic:Layer.Pollution;
                    if(paris){liveParis.counters=true;ParisGameLayer(mode);}
                    else{Open(Panel.Layers);layer=mode;RefreshMap();}
                }else if(scene=="metro"){
                    Open(Panel.Metro);
                    if(paris)ParisChoose(0);else ChooseMetro(0);
                    var route=metro.Lines[railIndex].stops;
                    if(route.Length==0)throw new InvalidOperationException("Metro route missing");
                    int station=route[route.Length/2];
                    at=Grid.Pos(station%Grid.N,station/Grid.N);
                }
                else if(scene=="utilities")ParisConduits();
                else if(scene=="rain")skyMode=3;
                float far=paris?14000:4200;
                float range=scene switch{"city" or "utilities"=>far,"street" or "rain"=>105,"traffic"=>405,"metro"=>630,"pollution"=>1650,_=>far};
                LiveLook(at,range,-22,range>1500?80:41);
                // Allow background district jobs to drain after the first
                // camera jump. The game clock advances for all warmups too.
                int warmup=scene=="city"||scene=="return"?300:120;
                for(int i=-warmup;i<0;i++){
                    yield return null;
                    audit?.Check(passengers,traffic,localTime*60,scene,i);
                }
                var monitor=traffic.Conditions;
                int refreshes=monitor.RefreshCount;
                double start=cityHours,last=Time.realtimeSinceStartupAsDouble,sum=0;
                for(int i=0;i<count;i++){
                    if(scene=="orbit"){
                        float t=2*PI*i/count;
                        LiveLook(center+new Vector3(450*Sin(t),0,300*Sin(t*2)),far,-22+24*Sin(t),80-10*Sin(t)*Sin(t));
                    }
                    if(scene=="zoom"){
                        float t=2*PI*i/count;
                        LiveLook(center+new Vector3(200*Sin(t),0,100*Sin(t*2)),105*Pow(far/105,.5f+.5f*Cos(t)),24*Sin(t),56+20*Cos(t));
                    }
                    yield return null;
                    double now=Time.realtimeSinceStartupAsDouble;
                    times[i]=1000*(now-last);last=now;sum+=times[i];
                    cpu[i]=ProfileElapsed(profileUpdate);cars[i]=trafficMs;
                    draw[i]=batches.LastValue;tris[i]=triangles.LastValue;
                    audit?.Check(passengers,traffic,localTime*60,scene,i);
                    if(minuteQA){
                        refresh[i]=monitor.RefreshCount==refreshes?-1:monitor.RefreshMs;
                        refreshes=monitor.RefreshCount;
                    }
                }
                for(int i=0;i<count;i++){
                    string row=FormattableString.Invariant($"{scene},{i},{times[i]:F5},{cpu[i]:F5},{cars[i]:F5},{draw[i]},{tris[i]}");
                    csv.WriteLine(minuteQA?row+FormattableString.Invariant($",{refresh[i]:F6}"):row);
                }
                csv.Flush();
                Array.Sort(times);
                ulong manifest=RenderManifest(out var bookings);
                Debug.Log($"City sample {scene} fps={1000*count/sum:F2} p95={times[CeilToInt(count*.95f)-1]:F2} simSeconds={(cityHours-start)*3600:F3} hour={cityHours:F6} pop={sim.Stats.Population} employed={sim.Stats.Employed} metro={sim.Stats.MetroRiders} bus={sim.Stats.BusRiders} field={fieldCount} range={distance} layer={layer} panel={panel} rain={view.WeatherParticles} arrows={observations.Count} vectors={view.streetLibrary.SubmittedVectors} groups={view.RenderGroups} reservations={bookings:X16} manifest={manifest:X16}");
                if(overview)Debug.Log($"Overview check {scene} actors={traffic.Street.Count} renderTrips={traffic.ActiveJourneys} groupedBytes={view.ParisGroupBytes} lens={Shader.GetGlobalVector("_Lens").w} uploads={view.DistrictUploads} checkedVertices={CityRendering.CheckedVertices} checkedIndices={CityRendering.CheckedIndices}");
                if(cityHours<=start||Pace<=0){Debug.LogError("Simulation stopped");Application.Quit(1);yield break;}
                yield return new WaitForEndOfFrame();
                var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
                File.WriteAllBytes(Path.Combine(folder,scene+".png"),image.EncodeToPNG());Destroy(image);
            }
            if(minuteQA&&CityRendering.Replay&&!CityRendering.PriorTrafficMinute){
                var monitor=traffic.Conditions;
                Debug.Log($"Traffic gameplay verified roads={monitor.CheckedRoads} refreshes={monitor.RefreshCount} crashes={monitor.CheckedCrashes} peaks={monitor.CheckedPeaks}");
                // Sweep the final ledger without advancing or changing the game.
                // Include fractional timestamps and a rewind after midnight.
                SetSpeed(0);
                var test=new TrafficMonitor();
                for(int minute=0;minute<1440;minute++){
                    test.Begin(sim,1,minute*60);
                    if(minute%60==59)yield return null;
                }
                for(int minute=0;minute<1440;minute+=13)test.Begin(sim,1,minute*60+37);
                Debug.Log($"Traffic sweep verified roads={test.CheckedRoads} refreshes={test.RefreshCount} crashes={test.CheckedCrashes} peaks={test.CheckedPeaks}");
            }
            if(audit!=null)Debug.Log($"Passenger audit passed frames={audit.frames} tickets={audit.tickets} scanFrames={traffic.AuditScanFrames}");
            Debug.Log("City render finished");Application.Quit();
        }
    }
}
