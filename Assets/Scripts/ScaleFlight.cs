using System;
using System.Collections;
using UnityEngine;

namespace Haven
{
    // Wall-clock slices of one accelerated live midnight. Enabled only by
    // the dense player test. Keep logging and validation outside the samples.
    static class MidnightProbe
    {
        internal static bool Active;
        static double prior;
        static readonly System.Text.StringBuilder parts=new System.Text.StringBuilder();
        internal static void Begin(){
            parts.Clear();Active=true;prior=Time.realtimeSinceStartupAsDouble;
        }
        internal static void Mark(string part){
            if(!Active)return;
            double now=Time.realtimeSinceStartupAsDouble;
            parts.Append($" {part}={(now-prior)*1000:F1}");prior=now;
        }
        internal static string End(){Active=false;return parts.ToString();}
    }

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

        // Slow, independent resident-by-resident reference. Never include
        // this verification pass in the month-end or frame timings.
        void CheckMonthlyRolls(){
            var v=wallet.civic;
            var stats=sim.Stats;
            var wards=new int[4];var votes=new int[4];
            int jobless=0,workers=0,total=0;
            // Rebuild penalties independently from damage on every title,
            // including workplaces without registered residents.
            var penalty=new int[4];
            for(int id=0;id<tiles.Length;id++){
                ref var site=ref tiles[id];
                if(site.lotParent!=0||site.condition.damage<=0||site.kind==Kind.Empty||site.kind==Kind.Road)continue;
                int district=(id%Grid.N>=v.centerX?1:0)+(id/Grid.N>=v.centerZ?2:0);
                penalty[district]=Math.Min(10,penalty[district]+CivicLife.FireConcern(site.condition));
            }
            TaxBands basis=default;
            for(int id=0;id<tiles.Length;id++){
                ref var t=ref tiles[id];
                if(t.kind!=Kind.Homes||t.lotParent!=0||t.people==0)continue;
                int ward=(id%Grid.N>=v.centerX?1:0)+(id/Grid.N>=v.centerZ?2:0);
                int local=(stats.Happiness+t.mood)/2+(t.park?3:-3)-penalty[ward]-t.condition.damage/4-(t.power&&t.water?0:15);
                for(int i=0;i<t.people;i++){
                    if(!sim.TryResident(id,i,out var c))throw new InvalidOperationException("Missing voter");
                    if(c.SeekingWork)jobless++;
                    if(c.SeekingWork||c.HasJob)workers++;
                    wards[ward]++;
                    int vote=Math.Clamp(local-(c.SeekingWork?18:0)-(c.Commute>45?6:0),0,100);
                    votes[ward]+=vote;total+=vote;
                    basis[c.IncomeTier-1]+=Catalog.TaxYield(t);
                }
            }
            for(int w=0;w<4;w++)
                if(penalty[w]!=v.firePenalty[w]||wards[w]!=v.population[w]||votes[w]/Math.Max(1,wards[w])!=v.support[w])
                    throw new InvalidOperationException("Ward poll mismatch "+w);
            var tax=basis.Collect(wallet.Rates);
            if(total/stats.Population!=v.approval||v.unemployed!=jobless||v.workforce!=workers||
               tax.Low!=stats.Taxes.Low||tax.Middle!=stats.Taxes.Middle||tax.High!=stats.Taxes.High)
                throw new InvalidOperationException("Monthly tax or poll mismatch");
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

            bool monthly=Array.IndexOf(Environment.GetCommandLineArgs(),"-charterScale")>=0;
            if(monthly){
                sim.SignCharter();
                if(!sim.TryScheduled(0,out var person,out _))throw new InvalidOperationException("No family");
                sim.TrackLine(person);
            }
            var center=focus;
            rate=1;localTime=7.92f;
            tilt=43;angle=-27;distance=395;PlaceCamera();
            for(int i=0;i<40;i++)yield return null;
            var args=Environment.GetCommandLineArgs();
            int soak=Array.IndexOf(args,"-midnightDays");
            if(soak>=0){
                int days=int.Parse(args[soak+1]);
                if(days<1||!streamDays||!monthly)throw new InvalidOperationException("Soak needs charter and streaming");
                rate=0;fastDays=true;FinishMidnight();
                int firstDay=wallet.Day,priorDays=streamedDays;
                var samplesMs=new System.Collections.Generic.List<double>();
                bool throughDay=Array.IndexOf(args,"-throughDay")>=0;
                var daylight=new System.Collections.Generic.List<double>();
                double max=0,elapsed=0;int over=0;
                for(int i=0;i<days;i++){
                    // One render between nights excludes logging and periodic
                    // full-census cross-checks from the interval distribution.
                    yield return null;
                    if(throughDay&&i>0){
                        // Let the player update streets, the sun, response
                        // routes and transit at seven times between nights.
                        cycle=true;
                        for(int j=0;j<7;j++){
                            double prior=Time.realtimeSinceStartupAsDouble;
                            rate=3;TickClock(1f/64,true);rate=0;
                            float pan=(i*7+j)*.018f;
                            focus=center+new Vector3(Mathf.Sin(pan)*215,0,Mathf.Cos(pan)*182);
                            angle=-27+33*Mathf.Sin(pan);PlaceCamera();
                            yield return null;
                            daylight.Add((Time.realtimeSinceStartupAsDouble-prior)*1000);
                        }
                        if(cityHours!=23||midnightPending)throw new InvalidOperationException("Daylight clock drift");
                    }
                    int begin=wallet.Day,visible=replayedFrames;
                    double since=Time.realtimeSinceStartupAsDouble,peak=0;
                    int slow=0;
                    MidnightProbe.Begin();
                    localTime=23;rate=3;TickClock(1f/64,true);rate=0;
                    do{
                        double a=Time.realtimeSinceStartupAsDouble;
                        yield return null;
                        double ms=(Time.realtimeSinceStartupAsDouble-a)*1000;
                        peak=Math.Max(ms,peak);samplesMs.Add(ms);
                        if(ms>=100)slow++;
                    }while(midnightPending);
                    MidnightProbe.Mark("draw");
                    string trace=MidnightProbe.End();
                    double duration=(Time.realtimeSinceStartupAsDouble-since)*1000;
                    elapsed+=duration;max=Math.Max(max,peak);over+=slow;
                    Debug.Log($"Night day={wallet.Day} peak={peak:F1} over={slow} frames={replayedFrames-visible} total={duration:F1} pop={sim.Stats.Population} jobs={sim.Stats.Employed} cash={wallet.Money} tickets={passengers.Count}"+trace);
                    if(wallet.Day!=begin+1||cityHours!=2||midnightRequested||streamedDays-priorDays!=i+1||wallet.Insolvent)
                        throw new InvalidOperationException("Midnight clock or solvency failure");
                    if(wallet.Day%30==0){
                        CheckMonthlyRolls();
                        if(wallet.charter.Running&&wallet.charter.stamp!=wallet.Day)throw new InvalidOperationException("Skipped review");
                    }
                    if(wallet.Day%30==0||i==days-1){
                        CheckScaleCensus();
                        if(passengers.Count<=0||!CheckRideSeats())throw new InvalidOperationException("Overnight bookings");
                        Debug.Log($"Night verified day {wallet.Day} approval {wallet.civic.approval} memory {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576} MiB");
                    }
                }
                if(daylight.Count!=0){
                    daylight.Sort();int count=daylight.Count;
                    Debug.Log($"Night daylight samples {count} p95 {daylight[(int)Math.Ceiling(count*.95)-1]:F1} p99 {daylight[(int)Math.Ceiling(count*.99)-1]:F1} max {daylight[^1]:F1} over100 {daylight.FindAll(v=>v>=100).Count}");
                }
                samplesMs.Sort();int length=samplesMs.Count;
                Debug.Log($"Night summary start {firstDay} days {days} mean {elapsed/days:F1} ms intervals {length} p95 {samplesMs[(int)Math.Ceiling(length*.95)-1]:F1} p99 {samplesMs[(int)Math.Ceiling(length*.99)-1]:F1} max {max:F1} over100 {over}");
                Debug.Log("Scale finished");Application.Quit();yield break;
            }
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
            if(monthly){
                while((wallet.Day+1)%30!=0){
                    int today=wallet.Day;
                    AdvanceCityDay();traffic.EnsureDay(FastRouteRevision);
                    if(wallet.Day!=today+1)throw new InvalidOperationException("Stalled before close");
                    yield return null;
                }
                start=Time.realtimeSinceStartupAsDouble;
                AdvanceCityDay();traffic.EnsureDay(FastRouteRevision);
                double close=(Time.realtimeSinceStartupAsDouble-start)*1000;
                if(wallet.charter.stamp!=wallet.Day||wallet.Day%30!=0||wallet.lineage?.Length!=1)
                    throw new InvalidOperationException("Missing charter or family close");
                CheckMonthlyRolls();CheckScaleCensus();
                Debug.Log($"Scale review {target} day {wallet.Day} {close:F2} ms, {sim.Stats.Population} residents, approval {wallet.civic.approval}%, exact ward and income totals, chapter {wallet.charter.chapter}");
            }
            // Also exercise the live clock. The synchronous samples above
            // report throughput, while this measures a rendered transition.
            if(streamDays){
                // Flush the frame with the independent recount before timing
                // render-to-render intervals across three live midnights.
                yield return null;
                int prior=streamedDays,replay=replayedFrames,day=wallet.Day;
                double worst=0;int stalls=0,intervals=0;
                start=Time.realtimeSinceStartupAsDouble;
                for(int i=1;i<=3;i++){
                    localTime=23;rate=3;
                    TickClock(1f/64,true);
                    rate=0;
                    do{
                        double frame=Time.realtimeSinceStartupAsDouble;
                        yield return null;
                        double ms=(Time.realtimeSinceStartupAsDouble-frame)*1000;
                        worst=Math.Max(worst,ms);intervals++;
                        if(ms>=100)stalls++;
                    }while(midnightPending);
                    if(wallet.Day!=day+i||cityHours!=2||midnightRequested)
                        throw new InvalidOperationException("Scale overnight clock drift");
                }
                if(streamedDays-prior!=3||!CheckRideSeats())throw new InvalidOperationException("Scale overnight reservations");
                Debug.Log($"Scale overnight {target} three midnights, {replayedFrames-replay} intermediate frames, {Time.realtimeSinceStartupAsDouble-start:F2} s including seat checks, max interval {worst:F1} ms, {stalls}/{intervals} over 100 ms");
                CheckScaleCensus();
            }
            Application.targetFrameRate=-1;
            yield return new WaitForSecondsRealtime(.25f);
            Debug.Log("Scale finished");
            Application.Quit();
        }
    }
}
