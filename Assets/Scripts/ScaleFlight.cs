using System;
using System.Collections;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        static int ScaleTarget
        {
            get
            {
                var args=Environment.GetCommandLineArgs();
                return Array.IndexOf(args,"-haven1000")>=0?1000000:
                       Array.IndexOf(args,"-haven500")>=0?500000:
                       Array.IndexOf(args,"-haven250")>=0?250000:0;
            }
        }

        IEnumerator ScaleFlight()
        {
            var run=RunScale(ScaleTarget);
            while(true){
                try{if(!run.MoveNext())break;}
                catch(Exception e){Debug.LogException(e);Application.Quit(1);break;}
                yield return run.Current;
            }
        }

        // Recount actual individuals at each address independently of the
        // ledger. Keep these scans and ticket checks outside the timed samples.
        void CheckScaleCensus()
        {
            var ids=new bool[wallet.NextCitizen];
            int people=0,workers=0,students=0;
            for(int i=0;i<tiles.Length;i++){
                var t=tiles[i];
                if(t.kind!=Kind.Homes||t.lotParent!=0)continue;
                for(int slot=0;slot<t.people;slot++){
                    if(!sim.TryResident(i,slot,out var c)||c.Home!=i||c.Id<=0||c.Id>=ids.Length||ids[c.Id])
                        throw new InvalidOperationException($"Invalid resident at {i}, slot {slot}");
                    ids[c.Id]=true;
                    people++;
                    if(c.Work>=0)workers++;
                    if(c.School>=0)students++;
                }
            }
            var s=sim.Stats;
            if(people!=s.Population||people!=s.Children+s.Adults+s.Seniors||workers!=s.Employed||students!=s.Students)
                throw new InvalidOperationException($"Census mismatch at day {wallet.Day}, residents {people}, workers {workers}, students {students}");
        }

        IEnumerator RunScale(int target)
        {
            rate=0;fastDays=false;quick=true;view.quality=false;QualitySettings.antiAliasing=2;
            var opening=sim.Stats;
            long openingMiB=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/(1024*1024);
            Debug.Log($"Scale ready {target} at {Time.realtimeSinceStartupAsDouble:F2} s since startup, {openingMiB} MiB Unity allocated");
            Debug.Log($"Scale start {opening.Population} residents, {opening.Employed} workers, {opening.BusRiders} bus commuters, {opening.MetroRiders} metro commuters, {sim.Market.Households} households, {opening.Unserved} unserved, {opening.Disconnected} isolated");
            if(opening.Population!=target||opening.Employed<=0||opening.BusRiders<=0||
               opening.MetroRiders<=0||sim.Market.Households<=0||opening.Unserved!=0||opening.Disconnected!=0)
                throw new InvalidOperationException($"Scale {target} opening city failed");
            CheckScaleCensus();

            var center=focus;
            rate=1;localTime=7.92f;
            tilt=43;angle=-27;distance=395;PlaceCamera();
            for(int i=0;i<40;i++)yield return null;
            const int n=240;
            var frames=new float[n];
            double start=Time.realtimeSinceStartupAsDouble;
            for(int i=0;i<n;i++){
                float u=(i+1)*Mathf.PI*2/n;
                focus=center+new Vector3(Mathf.Sin(u)*365,0,Mathf.Sin(2*u)*108);
                distance=395-315*Mathf.Sin(2*u);
                angle=-27+27*Mathf.Sin(u);
                PlaceCamera();yield return null;
                frames[i]=Time.unscaledDeltaTime*1000;
            }
            double fps=n/(Time.realtimeSinceStartupAsDouble-start);
            Array.Sort(frames);
            Debug.Log($"Scale camera {target} Fast {cam.pixelWidth}x{cam.pixelHeight} {fps:F1} FPS, p95 {frames[227]:F1} ms, p99 {frames[237]:F1} ms, max {frames[n-1]:F1} ms");

            rate=0;fastDays=true;
            FinishMidnight();
            const int samples=20,warmup=3;
            var times=new double[samples];
            int first=wallet.Day;
            for(int k=-warmup;k<samples;k++){
                start=Time.realtimeSinceStartupAsDouble;
                AdvanceCityDay();
                traffic.EnsureDay(FastRouteRevision);
                if(k>=0)times[k]=(Time.realtimeSinceStartupAsDouble-start)*1000;
                if(wallet.Day!=first+k+warmup+1)throw new InvalidOperationException("Scale day counter skipped");
                yield return null;
            }
            Array.Sort(times);
            long mib=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/(1024*1024);
            Debug.Log($"Scale days {target} synchronous {samples} days median {(times[9]+times[10])*.5:F2} ms, p95 {times[18]:F2} ms, max {times[19]:F2} ms, Unity allocated {mib} MiB, {sim.Stats.Population} residents, {sim.Stats.Employed} workers, {passengers.Count} tickets");
            CheckScaleCensus();
            if(sim.Stats.Population<target*8/10||passengers.Count<=0||!CheckRideSeats())
                throw new InvalidOperationException($"Scale {target} final city failed");
            // Also exercise the live clock. The synchronous samples above
            // report throughput, while this measures a rendered transition.
            if(streamDays){
                int prior=streamedDays,replay=replayedFrames,day=wallet.Day;
                start=Time.realtimeSinceStartupAsDouble;
                for(int i=1;i<=3;i++){
                    localTime=23;rate=3;
                    TickClock(1f/64,true);
                    rate=0;
                    yield return null;
                    while(midnightPending)yield return null;
                    if(wallet.Day!=day+i||cityHours!=2||midnightRequested)
                        throw new InvalidOperationException("Scale overnight clock drift");
                }
                if(streamedDays-prior!=3||!CheckRideSeats())throw new InvalidOperationException("Scale overnight reservations");
                Debug.Log($"Scale overnight {target} three midnights, {replayedFrames-replay} intermediate frames, {Time.realtimeSinceStartupAsDouble-start:F2} s including seat checks");
                CheckScaleCensus();
            }
            Application.targetFrameRate=-1;
            yield return new WaitForSecondsRealtime(.25f);
            Debug.Log("Scale finished");
            Application.Quit();
        }
    }
}
