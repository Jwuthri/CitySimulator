using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using ClockTicks=System.Diagnostics.Stopwatch;

namespace Haven
{
    // Opt in with -havenDense -havenTokyoProfile. Only the diagnostic player
    // changes these settings. Each trial traverses the same 300 camera poses.
    public sealed partial class Mayor
    {
        bool tokyoProfiling,skipLocalTraffic,fixedTrafficProbe;
        double trafficMs,hudMs,namesMs,pinsMs;
        bool profileNoNames,profileNoPins;
        long profileUpdate;
        bool referencePins,verifyTestPins;
        int pinChecks,pinKept,pinMisses,checkedFrames;
        static double ProfileElapsed(long start)=>(ClockTicks.GetTimestamp()-start)*1000.0/ClockTicks.Frequency;
        struct TokyoSample {
            internal float distance;
            internal double wall,hud,names,pins,update,traffic,stream,gpu,main,render,present;
            internal long calls,triangles;
            internal int mirrors,uploads,focused;
        }

        // Capture the actual player output after streaming and shadow refinement.
        IEnumerator DaylightShot(string label,Vector3 at,float yaw,float pitch,float range,float hour){
            var args=Environment.GetCommandLineArgs();
            string path=args[Array.IndexOf(args,"-logFile")+1]+"-"+label+".png";
            rate=0;cycle=false;hideUI=true;skyMode=1;localTime=clock=hour;
            focus=goal=at;angle=goalAngle=yaw;tilt=goalTilt=pitch;distance=goalDistance=range;
            PlaceCamera();view.Rebuild(true);
            for(int i=0;i<65;i++)yield return null;
            yield return new WaitForEndOfFrame();
            var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);image.Apply();
            File.WriteAllBytes(path,image.EncodeToPNG());Destroy(image);
            Debug.Log($"Daylight {label} {focus} {angle} {tilt} {distance} {clock}");
            hideUI=false;
        }

        IEnumerator TokyoProfile(){
            yield return LaunchRegion(9);yield return null;
            var center=focus;
            tilt=43;angle=-27;distance=395;PlaceCamera();
            rate=1;fastDays=false;localTime=8.25f;
            var args=Environment.GetCommandLineArgs();
            int log=Array.IndexOf(args,"-logFile");
            if(log<0||log+1>=args.Length){Debug.LogError("Tokyo profile needs -logFile");Application.Quit(1);yield break;}
            string[] trials={"baseline","noShadows","noMirrors","noTraffic","noDistrictSolids","noDistrictPlants",
                "noMSAA","noFinish","noShadowsOrMirrors","uncapped","baseline"};
            if(Array.IndexOf(args,"-paceProbe")>=0)
                trials=new[]{"baseline","noHUD","noNames","noPins","cap180","cap240","uncapped","uncappedNoHUD","uncappedNoTraffic","baseline"};
            if(Array.IndexOf(args,"-pinProbe")>=0)
                trials=new[]{"baseline","filteredPins","verifyPins","filteredPins","baseline"};
            if(Array.IndexOf(args,"-daylightQA")>=0){
                trials=new[]{"daylight","daylight","daylight","checkStops"};
                yield return DaylightShot("district",center,-27,36,245,15.5f);
                yield return DaylightShot("blocks",center+new Vector3(220,0,90),-14,31,170,11);
                tilt=43;angle=-27;distance=395;focus=center;PlaceCamera();
                rate=1;clock=10.5f;localTime=8.25f;skyMode=0;
            }
            bool production=Array.IndexOf(args,"-productionProbe")>=0;
            if(production)trials=new[]{"original","pinsOnly","traffic","optimized","verifyPins","optimized","traffic","pinsOnly","original"};
            // Isolate lookup cost at medium zoom. A faster real-time frame
            // would otherwise advance fewer simulated seconds per sample.
            fixedTrafficProbe=Array.IndexOf(args,"-fixedTrafficProbe")>=0;
            if(fixedTrafficProbe)trials=new[]{"oldTraffic","newTraffic","newTraffic","oldTraffic","verifyPins"};
            if(Array.IndexOf(args,"-reverseProbe")>=0)Array.Reverse(trials);
            const int n=300;
            var samples=new TokyoSample[n];
            bool paced=paceFrames;
            int cap=paced?displayLimit:Application.targetFrameRate,aa=QualitySettings.antiAliasing;
            bool timed=FrameTimingManager.IsFeatureEnabled();
            using var calls=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count");
            using var triangles=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count");
            using var csv=new StreamWriter(args[log+1]+".csv");
            csv.WriteLine("trial,mode,step,distance,wall_ms,traffic_ms,stream_ms,gpu_ms,main_ms,render_ms,present_ms,calls,triangles,mirrors,uploads,focused,hud_ms,names_ms,pins_ms,update_ms");
            Debug.Log($"Tokyo profile {city} {cam.pixelWidth}x{cam.pixelHeight}, cap {cap}, MSAA {aa}, timing {timed}");
            tokyoProfiling=true;
            for(int i=0;i<70;i++)yield return null;
            // Warm caches and create the renderers before isolating each pass.
            for(int trial=-1;trial<trials.Length;trial++){
                string mode=trial<0?"warm":trials[trial];
                this.traffic.verifyStops=mode=="checkStops";
                paceFrames=paced&&(production?(mode=="optimized"||mode=="verifyPins"||trial<0):
                    !mode.StartsWith("uncapped",StringComparison.Ordinal)&&mode!="cap180"&&mode!="cap240");
                Application.targetFrameRate=paceFrames||mode.StartsWith("uncapped",StringComparison.Ordinal)?-1:
                    mode=="cap180"?180:mode=="cap240"?240:cap;
                hideUI=mode=="noHUD"||mode=="uncappedNoHUD";
                profileNoNames=mode=="noNames";profileNoPins=mode=="noPins";
                QualitySettings.antiAliasing=mode=="noMSAA"?0:aa;
                quick=mode=="noFinish";
                skipLocalTraffic=mode=="noTraffic"||mode=="uncappedNoTraffic";
                referencePins=mode=="original"||mode=="baseline"&&Array.IndexOf(args,"-pinProbe")>=0;
                RoadMotion.ReferenceSampling=mode=="original"||mode=="pinsOnly"||mode=="oldTraffic";
                RoadMotion.VerifySampling=verifyTestPins=mode=="verifyPins";
                centersDirty=true;
                pinChecks=pinKept=pinMisses=checkedFrames=0;
                view.ProfilePass(mode);
                localTime=8.25f;
                ulong last=0;
                for(int i=-36;i<n;i++){
                    float u=(i+1)*Mathf.PI*2/n;
                    focus=center+new Vector3(Mathf.Sin(u)*365,0,Mathf.Sin(2*u)*108);
                    distance=395-(fixedTrafficProbe?50:315)*Mathf.Sin(2*u);
                    angle=-27+27*Mathf.Sin(u);
                    int mirrors=view.MirrorPasses,uploads=view.DistrictUploads;
                    hudMs=namesMs=pinsMs=0;
                    long start=ClockTicks.GetTimestamp();
                    PlaceCamera();
                    if(timed)FrameTimingManager.CaptureFrameTimings();
                    yield return null;
                    if(i<0||trial<0)continue;
                    var s=new TokyoSample{distance=distance,wall=(ClockTicks.GetTimestamp()-start)*1000.0/ClockTicks.Frequency,
                        hud=hudMs,names=namesMs,pins=pinsMs,update=ProfileElapsed(profileUpdate),
                        traffic=trafficMs,stream=view.profileStreamMs,mirrors=view.MirrorPasses-mirrors,
                        uploads=view.DistrictUploads-uploads,focused=Application.isFocused?1:0,
                        calls=calls.Valid&&calls.Count>0?calls.LastValue:-1,
                        triangles=triangles.Valid&&triangles.Count>0?triangles.LastValue:-1};
                    // GPU samples arrive asynchronously. Use only fresh values,
                    // compare pass averages rather than matching them to poses.
                    if(timed&&FrameTimingManager.GetLatestTimings(1,frameTiming)>0){
                        var f=frameTiming[0];
                        if(f.frameStartTimestamp==0||f.frameStartTimestamp!=last){
                            last=f.frameStartTimestamp;s.gpu=f.gpuFrameTime;s.main=f.cpuMainThreadFrameTime;
                            s.render=f.cpuRenderThreadFrameTime;s.present=f.cpuMainThreadPresentWaitTime;
                        }
                    }
                    samples[i]=s;
                }
                if(trial<0)continue;
                if(this.traffic.verifyStops)Debug.Log($"Tokyo verified {this.traffic.checkedRoutes} prepared stop lists");
                double wall=0,gpu=0,traffic=0,stream=0;int valid=0;
                for(int i=0;i<n;i++){
                    var s=samples[i];
                    wall+=s.wall;traffic+=s.traffic;stream+=s.stream;
                    if(s.gpu>0){gpu+=s.gpu;valid++;}
                    csv.WriteLine(FormattableString.Invariant($"{trial},{mode},{i},{s.distance:F2},{s.wall:F4},{s.traffic:F4},{s.stream:F4},{s.gpu:F4},{s.main:F4},{s.render:F4},{s.present:F4},{s.calls},{s.triangles},{s.mirrors},{s.uploads},{s.focused},{s.hud:F4},{s.names:F4},{s.pins:F4},{s.update:F4}"));
                }
                csv.Flush();
                if(verifyTestPins)Debug.Log($"Tokyo reference checks {RoadMotion.LookupChecks} lookups, {RoadMotion.WalkChecks} pedestrian poses");
                if(!referencePins&&!hideUI&&!profileNoPins){
                    Debug.Log($"Tokyo pins {mode} {checkedFrames} repaints, {pinChecks} candidates, {pinKept} retained, {pinMisses} missed");
                    if(pinMisses!=0||checkedFrames<n){Debug.LogError("Invalid pin filter");Application.Quit(1);yield break;}
                }
                Debug.Log($"Tokyo trial {trial} {mode} {1000*n/wall:F1} FPS, GPU {gpu/Math.Max(valid,1):F2} ms ({valid}), traffic {traffic/n:F2} ms, streaming {stream/n:F2} ms");
            }
            tokyoProfiling=false;view.profileStream=false;rate=0;
            Debug.Log("Tokyo profile finished");Application.Quit();
        }
    }

    public sealed partial class HarborView
    {
        internal bool profileStream,skipProfileMirror;
        internal double profileStreamMs;
        internal void ProfilePass(string mode){
            profileStream=true;
            sun.shadows=mode=="noShadows"||mode=="noShadowsOrMirrors"?LightShadows.None:LightShadows.Soft;
            skipProfileMirror=mode=="noMirrors"||mode=="noShadowsOrMirrors";
            region.ProfileVisibility(mode);
        }
    }

    sealed partial class RegionView
    {
        internal void ProfileVisibility(string mode){
            for(int i=0;i<districtRenderers.Length;i++){
                if(districtRenderers[i])districtRenderers[i].forceRenderingOff=mode=="noDistrictSolids";
                if(greenery[i])greenery[i].GetComponent<MeshRenderer>().forceRenderingOff=mode=="noDistrictPlants";
            }
        }
    }
}
