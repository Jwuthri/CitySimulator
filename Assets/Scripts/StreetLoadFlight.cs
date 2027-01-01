using System;
using System.Collections;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Exercise the actual visible and pickable actors, not the estimates
        // returned by the scheduled-trip scan. Use a repeatable rush hour orbit.
        IEnumerator StreetLoadFlight(float rushHour=7.92f)
        {
            // On windowed Macs the desktop can clamp a requested 4K window.
            // Measure the actual scene camera, including its post-processing.
            var options=Environment.GetCommandLineArgs();
            int height=Array.IndexOf(options,"-street4K")>=0?2160:
                Array.IndexOf(options,"-street1440")>=0?1440:0;
            RenderTexture target=null;
            if(height>0){
                target=new RenderTexture(height*16/9,height,24,RenderTextureFormat.Default){
                    name="Street benchmark",antiAliasing=4
                };
                if(!target.Create())throw new InvalidOperationException("Street benchmark target");
                cam.targetTexture=target;
                cam.aspect=16f/9;
            }
            rate=1;fastDays=false;localTime=rushHour;tilt=49;angle=-25;distance=175;
            var origin=focus;
            const int n=240;
            var trace=cam.gameObject.AddComponent<CameraHitchTrace>();
            trace.Prepare(n);
            PlaceCamera();
            for(int i=0;i<90;i++)yield return null;
            trace.Record(0,0,distance,view,traffic.ActorGpuInputs);
            var frames=new float[n];
            int gpuFrames=0,actorPeak=0;
            int actorDraws=0,proxyDraws=0,peakDraws=0,peakProxies=0;
            int cars=0,walkers=0,through=0,peak=0,highBudget=0,active=0;
            var street=traffic.Street;
            bool pickedCar=false,pickedWalker=false;
            trace.Begin(city,view);
            double start=Time.realtimeSinceStartupAsDouble;
            for(int i=0;i<n;i++){
                float u=(i+1)*Mathf.PI*2/n;
                focus=origin+new Vector3(76*Mathf.Sin(u),0,26*Mathf.Sin(2*u));
                distance=175+55*Mathf.Sin(2*u);
                PlaceCamera();
                yield return null;
                trace.Record(i,1000*Time.unscaledDeltaTime,distance,view,traffic.ActorGpuInputs);
                if(traffic.ActorGpuActive){
                    gpuFrames++;
                    actorDraws+=traffic.ActorGpuDraws;
                    proxyDraws+=traffic.ActorGpuProxyDraws;
                    peakDraws=Mathf.Max(peakDraws,traffic.ActorGpuDraws);
                    peakProxies=Mathf.Max(peakProxies,traffic.ActorGpuProxyDraws);
                }
                actorPeak=Mathf.Max(actorPeak,traffic.ActorGpuInputs);
                frames[i]=1000*Time.unscaledDeltaTime;
                int visible=0;
                for(int k=0;k<street.Count;k++){
                    var actor=street.Items[k];
                    bool walk=actor.Kind==StreetKind.Walker;
                    if(!walk&&actor.Kind!=StreetKind.Driver)continue;
                    visible++;
                    if(walk)walkers++;
                    else if(actor.Through)through++;
                    else cars++;
                    if(walk?pickedWalker:pickedCar)continue;
                    var ray=new Ray(cam.transform.position,actor.Center-cam.transform.position);
                    if(street.Pick(ray,out var hit,out _)&&hit.Id==actor.Id&&hit.Kind==actor.Kind){
                        if(walk)pickedWalker=true;else pickedCar=true;
                    }
                }
                peak=Mathf.Max(peak,visible);
                highBudget=Mathf.Max(highBudget,traffic.JourneyBudget);
                active=Mathf.Max(active,traffic.ActiveJourneys);
            }
            double fps=n/(Time.realtimeSinceStartupAsDouble-start);
            trace.Report();
            Destroy(trace);
            Array.Sort(frames);
            Debug.Log($"Street load GPU supported {traffic.ActorGpuSupported}, active {gpuFrames}/{n} frames, peak inputs {actorPeak}");
            // Count RenderMeshIndirect calls, including conservative LOD
            // overlap, without stalling for GPU visibility readback.
            if(gpuFrames>0)Debug.Log($"Street load indirect draws per active frame {(float)actorDraws/gpuFrames:F1}, peak {peakDraws}, distant {(float)proxyDraws/gpuFrames:F1}, peak {peakProxies}");
            Debug.Log($"Street load {cam.pixelWidth}x{cam.pixelHeight}, {fps:F1} FPS, p95 {frames[227]:F1} ms, max {frames[n-1]:F1} ms, average walkers {(float)walkers/n:F1}, resident drivers {(float)cars/n:F1}, through drivers {(float)through/n:F1}, peak visible {peak}, peak active {active}, peak budget {highBudget}, picked walker {pickedWalker}, driver {pickedCar}");
            if(!pickedWalker||!pickedCar||cars==0||through==0){
                Debug.LogError("Street load failed to show and pick mixed street traffic");
                Application.Quit(1);yield break;
            }
            // Compare the same paused city with an identical stationary camera.
            rate=0;cycle=false;clock=14;
            focus=goal=origin;distance=goalDistance=105;tilt=goalTilt=34;angle=goalAngle=-21;
            quick=false;view.quality=true;QualitySettings.antiAliasing=4;PlaceCamera();
            for(int pass=0;pass<2;pass++){
                cinematic=pass==1;
                for(int i=0;i<45;i++)yield return null;
                if((Shader.GetGlobalFloat("_Cinema")>.5f)!=cinematic){
                    Debug.LogError("Street load failed cinematic switch");Application.Quit(1);yield break;
                }
                start=Time.realtimeSinceStartupAsDouble;
                for(int i=0;i<n;i++){yield return null;frames[i]=Time.unscaledDeltaTime*1000;}
                fps=n/(Time.realtimeSinceStartupAsDouble-start);
                Array.Sort(frames);
                Debug.Log($"Street load stationary {(cinematic?"Cinematic":"High")} {fps:F1} FPS, p95 {frames[227]:F1} ms");
            }
            // Same camera with rush hour running. Exercise scheduling,
            // pedestrians and lights while the Cinematic pass is active.
            rate=1;clock=localTime;
            for(int i=0;i<45;i++)yield return null;
            start=Time.realtimeSinceStartupAsDouble;
            var library=view.streetLibrary;
            long vectors=library.SubmittedVectors,actors=library.SubmittedActors,draws=library.AnimatedDraws;
            int activeCinema=0;
            for(int i=0;i<n;i++){
                yield return null;
                frames[i]=Time.unscaledDeltaTime*1000;
                if(Shader.GetGlobalFloat("_Cinema")>.5f)activeCinema++;
            }
            fps=n/(Time.realtimeSinceStartupAsDouble-start);
            Array.Sort(frames);
            Debug.Log($"Street load live Cinematic {fps:F1} FPS, p95 {frames[227]:F1} ms, enabled {activeCinema}/{n} lens {Shader.GetGlobalVector("_Lens").w:F3}");
            long uploaded=library.SubmittedVectors-vectors,instances=library.SubmittedActors-actors;
            long full=(library.AnimatedDraws-draws)*1023;
            Debug.Log($"Cinematic pose payload {instances} instances, {uploaded} vectors versus {full} at full batch capacity");
            if(uploaded<instances||uploaded>full){
                Debug.LogError("Street load failed pose buffer coverage");Application.Quit(1);yield break;
            }
            if(activeCinema<n*.95f){Debug.LogError("Street load failed live cinematic switch");Application.Quit(1);yield break;}
            if(Array.IndexOf(options,"-stormLoad")>=0){
                // Same close orbit and rush-hour start for clear, rain and snow.
                // Keep the offscreen target attached for the entire measurement.
                var center=Grid.Pos(55,55);
                distance=goalDistance=16;tilt=goalTilt=14;
                foreach(int mode in new[]{1,3,5}){
                    skyMode=mode;localTime=clock=rushHour;
                    focus=goal=center+Vector3.up*1.45f;
                    angle=goalAngle=24;PlaceCamera();
                    for(int k=0;k<60;k++)yield return null;
                    activeCinema=0;
                    int minParticles=int.MaxValue,maxParticles=0;
                    start=Time.realtimeSinceStartupAsDouble;
                    for(int i=0;i<n;i++){
                        angle=goalAngle=24+18*Mathf.Sin(i*Mathf.PI*2/n);
                        PlaceCamera();yield return null;
                        frames[i]=Time.unscaledDeltaTime*1000;
                        minParticles=Math.Min(minParticles,view.WeatherParticles);
                        maxParticles=Math.Max(maxParticles,view.WeatherParticles);
                        if(Shader.GetGlobalFloat("_Cinema")>.5f)activeCinema++;
                    }
                    fps=n/(Time.realtimeSinceStartupAsDouble-start);
                    Array.Sort(frames);
                    Debug.Log($"Street storm {Skies[mode]} {fps:F1} FPS, p95 {frames[227]:F1} ms, Cinematic {activeCinema}/{n}, particles {minParticles}-{maxParticles}");
                    if(activeCinema<n*.95f||(mode==1?maxParticles!=0:minParticles==0)||maxParticles>ShowerMotion.Limit){
                        Debug.LogError("Street load failed live weather "+Skies[mode]);Application.Quit(1);yield break;
                    }
                }
            }
            yield return new WaitForSecondsRealtime(.25f);
            if(target){
                Debug.Log($"Street benchmark target {cam.pixelWidth}x{cam.pixelHeight} MSAA {target.antiAliasing}");
                if(cam.targetTexture!=target||cam.pixelHeight!=height||cam.pixelWidth!=height*16/9){
                    Debug.LogError("Street load failed target size");Application.Quit(1);yield break;
                }
                cam.targetTexture=null;target.Release();Destroy(target);
            }
            Debug.Log("Street load finished");
            Application.Quit();
        }
    }
}
