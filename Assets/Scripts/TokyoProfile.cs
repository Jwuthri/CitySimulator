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
        bool tokyoProfiling,skipLocalTraffic;
        double trafficMs,hudMs,namesMs,pinsMs;
        bool profileNoNames,profileNoPins;
        long profileUpdate;
        // Diagnostic prototype only. The replay does not edit lots or cross
        // midnight. Check every rejection against the live roof in verifyPins.
        bool filterTestPins,verifyTestPins;
        Vector3[] testRoofs;
        List<(int lot,BuildingIssue issue,int amount)> testCandidates;
        int pinChecks,pinKept,pinMisses,checkedFrames;
        List<(int lot,BuildingIssue issue,int amount)> ProfileAlerts(){
            if(testRoofs==null||testRoofs.Length!=problems.Count){
                testRoofs=new Vector3[problems.Count];
                for(int i=0;i<problems.Count;i++)testRoofs[i]=SearchPosition(problems[i].lot);
            }
            testCandidates??=new List<(int,BuildingIssue,int)>();
            testCandidates.Clear();
            var m=cam.projectionMatrix*cam.worldToCameraMatrix;
            for(int i=0;i<testRoofs.Length;i++){
                var p=testRoofs[i];
                float w=m.m30*p.x+m.m31*p.y+m.m32*p.z+m.m33;
                // Reject only beyond the side planes with a world-space margin.
                // Keep the original ordering, projection and grouping for survivors.
                if(w>=-1&&Mathf.Abs(m.m00*p.x+m.m01*p.y+m.m02*p.z+m.m03)<=w+1&&
                   Mathf.Abs(m.m10*p.x+m.m11*p.y+m.m12*p.z+m.m13)<=w+1)
                    testCandidates.Add(problems[i]);
                else if(verifyTestPins){
                    var v=cam.WorldToScreenPoint(SearchPosition(problems[i].lot));
                    float x=v.x/scale,y=H-v.y/scale-22;
                    if(v.z>0&&x>=24&&x<=W-49&&y>=112&&y<=H-145)pinMisses++;
                }
            }
            checkedFrames++;pinChecks+=testRoofs.Length;pinKept+=testCandidates.Count;
            return testCandidates;
        }
        static double ProfileElapsed(long start)=>(ClockTicks.GetTimestamp()-start)*1000.0/ClockTicks.Frequency;
        struct TokyoSample {
            internal float distance;
            internal double wall,hud,names,pins,update,traffic,stream,gpu,main,render,present;
            internal long calls,triangles;
            internal int mirrors,uploads,focused;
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
            if(Array.IndexOf(args,"-reverseProbe")>=0)Array.Reverse(trials);
            const int n=300;
            var samples=new TokyoSample[n];
            int cap=Application.targetFrameRate,aa=QualitySettings.antiAliasing;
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
                Application.targetFrameRate=mode.StartsWith("uncapped",StringComparison.Ordinal)?-1:
                    mode=="cap180"?180:mode=="cap240"?240:cap;
                hideUI=mode=="noHUD"||mode=="uncappedNoHUD";
                profileNoNames=mode=="noNames";profileNoPins=mode=="noPins";
                QualitySettings.antiAliasing=mode=="noMSAA"?0:aa;
                quick=mode=="noFinish";
                skipLocalTraffic=mode=="noTraffic"||mode=="uncappedNoTraffic";
                filterTestPins=mode=="filteredPins"||mode=="verifyPins";
                verifyTestPins=mode=="verifyPins";testRoofs=null;
                pinChecks=pinKept=pinMisses=checkedFrames=0;
                view.ProfilePass(mode);
                localTime=8.25f;
                ulong last=0;
                for(int i=-36;i<n;i++){
                    float u=(i+1)*Mathf.PI*2/n;
                    focus=center+new Vector3(Mathf.Sin(u)*365,0,Mathf.Sin(2*u)*108);
                    distance=395-315*Mathf.Sin(2*u);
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
                double wall=0,gpu=0,traffic=0,stream=0;int valid=0;
                for(int i=0;i<n;i++){
                    var s=samples[i];
                    wall+=s.wall;traffic+=s.traffic;stream+=s.stream;
                    if(s.gpu>0){gpu+=s.gpu;valid++;}
                    csv.WriteLine(FormattableString.Invariant($"{trial},{mode},{i},{s.distance:F2},{s.wall:F4},{s.traffic:F4},{s.stream:F4},{s.gpu:F4},{s.main:F4},{s.render:F4},{s.present:F4},{s.calls},{s.triangles},{s.mirrors},{s.uploads},{s.focused},{s.hud:F4},{s.names:F4},{s.pins:F4},{s.update:F4}"));
                }
                csv.Flush();
                if(filterTestPins){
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
