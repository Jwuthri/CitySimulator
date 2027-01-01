using System;
using System.Collections;
using System.IO;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Only available to the dense QA player. Compare the two paths on the
        // same executable even when other features are changing in the project.
        internal static readonly bool PerfReference=
            Array.IndexOf(Environment.GetCommandLineArgs(),"-havenDense")>=0&&
            Array.IndexOf(Environment.GetCommandLineArgs(),"-havenPerfReference")>=0;

        const string DenseName="Eastbank";
        Snapshot Eastbank(int population=100000)
        {
            int oldWorld=Bay.World;
            bool oldDelta=Bay.Delta;
            try{
                Bay.World=0;Bay.Delta=true;
                Tile[] map=DenseScenario.Create(out BusLine[] routes,out int at,population);
                var state=new CityState{Money=325000,Tax=10,Filters=true,Awards=7};
                foreach(var t in map)if(t.kind==Kind.Homes)state.MonthStartPopulation+=t.people;
                return new Snapshot{city=DenseName,tiles=map,lines=routes,delta=true,state=state,
                    focus=Pos(at%N,at/N)+Vector3.up*14,angle=-25,tilt=39,distance=475,clock=10.5f,localTime=7.92f};
            }
            finally{Bay.World=oldWorld;Bay.Delta=oldDelta;}
        }

        // Replay identical camera positions independent of frame rate. Include
        // first visits and backtracking across both geometry detail thresholds.
        IEnumerator CameraFlight()
        {
            const int n=300;
            var frames=new float[n];
            var trace=cam.gameObject.AddComponent<CameraHitchTrace>();
            trace.Prepare(n);
            for(int cityIndex=0;cityIndex<2;cityIndex++){
                if(cityIndex==1){yield return LaunchRegion(9);yield return null;}
                rate=1;fastDays=false;localTime=8.25f;
                var center=focus;
                tilt=43;angle=-27;distance=395;PlaceCamera();
                for(int i=0;i<70;i++)yield return null;
                // Warm the QA sampler before timing, then overwrite this slot.
                trace.Record(0,0,distance,view,traffic.ActorGpuInputs);
                for(int pass=0;pass<2;pass++){
                    trace.Begin(city,view);
                    double start=Time.realtimeSinceStartupAsDouble;
                    int slow=0,gpuFrames=0,maxInputs=0,occluded=0;
                    int mirrors=view.MirrorPasses,dry=view.DryCorners,collections=GC.CollectionCount(0);
                    int actorFrames=0,peakActors=0;
                    for(int i=0;i<n;i++){
                        float u=(i+1)*Mathf.PI*2/n;
                        focus=center+new Vector3(Mathf.Sin(u)*365,0,Mathf.Sin(2*u)*108);
                        distance=395-315*Mathf.Sin(2*u);
                        angle=-27+27*Mathf.Sin(u);
                        PlaceCamera();yield return null;
                        frames[i]=Time.unscaledDeltaTime*1000;
                        trace.Record(i,frames[i],distance,view,traffic.ActorGpuInputs);
                        if(frames[i]>33.34f)slow++;
                        if(view.StreetGpuActive)gpuFrames++;
                        if(traffic.ActorGpuActive)actorFrames++;
                        peakActors=Math.Max(peakActors,traffic.ActorGpuInputs);
                        maxInputs=Math.Max(maxInputs,view.StreetGpuInputs);
                        occluded=Math.Max(occluded,view.OccludedDistricts);
                    }
                    double fps=n/(Time.realtimeSinceStartupAsDouble-start);
                    Array.Sort(frames);
                    if(view.DistrictCacheMB>view.DistrictCacheLimitMB || view.BlockCacheMB>view.BlockCacheLimitMB)
                        throw new InvalidOperationException("Inactive mesh budget exceeded");
                    Debug.Log($"Stream {city} hits {view.BlockCacheHits} blocks, {view.DistrictCacheHits} districts, uploads {view.DistrictUploads}, predictions used {view.DistrictPrefetchHits}/{view.DistrictPrefetches}, retained blocks {view.BlockCacheMB:F1}/{view.BlockCacheLimitMB:F0} MiB, districts {view.DistrictCacheMB:F1}/{view.DistrictCacheLimitMB:F0} MiB");
                    Debug.Log($"Render {city} pass {pass+1} mirrors {view.MirrorPasses-mirrors}, dry patches {view.DryCorners-dry}, collections {GC.CollectionCount(0)-collections}, moving GPU {actorFrames}/{n}, peak actors {peakActors}");
                    Debug.Log($"GPU {city} supported {view.StreetGpuSupported}, active {gpuFrames}/{n}, peak placements {maxInputs}, peak districts occluded {occluded}");
                    Debug.Log($"Camera {city} pass {pass+1} {cam.pixelWidth}x{cam.pixelHeight} {fps:F1} FPS, p95 {frames[284]:F1} ms, p99 {frames[296]:F1} ms, max {frames[n-1]:F1} ms, over 33ms {slow}/{n}");
                }
                if(cityIndex==1){
                    int best=-1,peak=0,framesHidden=0;
                    float nearest=float.MaxValue;
                    for(int i=0;i<Count;i++)if(tiles[i].kind==Kind.Road){
                        float d=(Pos(i%N,i/N)-center).sqrMagnitude;
                        if(d<nearest){best=i;nearest=d;}
                    }
                    if(best<0)throw new InvalidOperationException("Street probe needs a road");
                    Vector3 eye=Pos(best%N,best/N)+Vector3.up*4;
                    distance=35;cam.nearClipPlane=.17f;
                    for(int i=-45;i<120;i++){
                        cam.transform.SetPositionAndRotation(eye,Quaternion.Euler(2,Mathf.Max(0,i)*3,0));
                        yield return null;
                        if(i<0)continue;
                        peak=Mathf.Max(peak,view.OccludedDistricts);
                        if(view.OccludedDistricts>0)framesHidden++;
                    }
                    Debug.Log($"Camera street probe, peak hidden {peak} districts, active {framesHidden}/120 frames");
                }
            }
            // Let the final district uploads and presentation finish before
            // tearing down the Metal display link. Outside the timed passes.
            rate=0;
            trace.enabled=false;
            trace.Report();
            Destroy(trace);
            Application.targetFrameRate=-1;
            yield return new WaitForSecondsRealtime(.25f);
            Debug.Log("Camera finished");
            Application.Quit();
        }

        // Day counts and calendar boundaries match across revisions even if
        // rendering speed varies. Time each stage before yielding to the GPU.
        IEnumerator DayFlight()
        {
            rate=0;fastDays=true;quick=true;view.quality=false;QualitySettings.antiAliasing=2;
            for(int k=0;k<12;k++)yield return null;
            const int samples=40,warmup=4;
            double simulation=0,bookings=0,street=0,visuals=0;
            var totals=new double[samples];
            int initial=wallet.Day;
            for(int k=-warmup;k<samples;k++){
                CollectParking(1440);wallet.parkingThrough=0;
                double start=Time.realtimeSinceStartupAsDouble;
                sim.Step();
                double census=Time.realtimeSinceStartupAsDouble;
                passengers.Plan(FastRouteRevision);
                double planned=Time.realtimeSinceStartupAsDouble;
                traffic.EnsureDay(FastRouteRevision);
                double indexed=Time.realtimeSinceStartupAsDouble;
                view.Changed(false,sim);RefreshMap(false);CheckAwards();
                double done=Time.realtimeSinceStartupAsDouble;
                if(k>=0){
                    simulation+=census-start;bookings+=planned-census;street+=indexed-planned;
                    visuals+=done-indexed;totals[k]=(done-start)*1000;
                }
                if(wallet.Day!=initial+k+warmup+1)throw new InvalidOperationException("Day counter skipped");
                if(k==0||k==samples-1||wallet.Day%10==0){
                    var stats=sim.Stats;
                    Debug.Log($"Day checkpoint {wallet.Day} residents {stats.Population} workers {stats.Employed} happiness {stats.Happiness} traffic {stats.Traffic} money {wallet.Money} households {sim.Market.Households} bookings {passengers.Count} unassigned {passengers.Unassigned}");
                }
                yield return null;
            }
            Array.Sort(totals);
            double ms=1000.0/samples;
            Debug.Log($"Day stages {samples} days, simulation {simulation*ms:F2} ms, bookings {bookings*ms:F2} ms, street {street*ms:F2} ms, visuals {visuals*ms:F2} ms, median {(totals[19]+totals[20])*.5:F2} ms, p95 {totals[37]:F2} ms");
            if(!CheckRideSeats())throw new InvalidOperationException("Day seat check failed");
            CheckDailyMap();
            Debug.Log("Day finished");Application.Quit();
        }

        // Compare incremental layers with a complete redraw after a real
        // calendar transition. These checks run outside the measured sample.
        void CheckDailyMap(){
            var prior=layer;
            int oldHousing=housingLayer;
            var shade=new Color32[Count];
            var mini=new Color32[Count];
            for(int mode=0;mode<=(int)Layer.Parks+3;mode++){
                housingLayer=Mathf.Max(0,mode-(int)Layer.Parks);
                layer=housingLayer==0?(Layer)mode:Layer.Natural;
                RefreshMap();
                AdvanceCityDay();
                Array.Copy(surface,shade,Count);Array.Copy(overview,mini,Count);
                RefreshMap();
                for(int i=0;i<Count;i++)
                    if(!shade[i].Equals(surface[i])||!mini[i].Equals(overview[i]))
                        throw new InvalidOperationException($"Daily overlay mismatch on layer {mode} lot {i}");
            }
            layer=prior;housingLayer=oldHousing;RefreshMap();
            Debug.Log("Day overlays matched full redraws");
        }

        // Replay both clock paths in a single player, including monthly
        // settlement. Digest the seat, vehicle and timing of every leg.
        ulong CalendarDigest(){
            ulong value=14695981039346656037UL;
            void Add(int part){value=unchecked((value^(uint)part)*1099511628211UL);}
            var stats=sim.Stats;
            Add(wallet.Day);Add(wallet.Money);Add(stats.Population);Add(stats.Employed);
            Add(stats.Traffic);Add(stats.Happiness);Add(sim.Market.Households);
            Add(passengers.Count);Add(passengers.Unassigned);
            for(int i=0;i<passengers.Count;i++){
                var t=passengers.Get(i);
                Add(t.id);Add(t.network);Add(t.run);Add(t.vehicle);Add(t.seat);
                Add(t.from);Add(t.to);Add(t.leg);Add(t.back?1:0);
                Add(BitConverter.SingleToInt32Bits(t.enter));Add(BitConverter.SingleToInt32Bits(t.exit));
            }
            return value;
        }

        IEnumerator CalendarFlight(){
            const int n=44;
            var expected=new ulong[n];
            int start=streamedDays;
            long legs=0;
            for(int pass=0;pass<2;pass++){
                if(pass==1)Begin(false,Eastbank());
                passengers.SerialReservations=pass==0;
                rate=0;fastDays=true;
                yield return null;
                for(int k=0;k<n;k++){
                    localTime=23;rate=3;
                    TickClock(1f/64,pass==1);
                    rate=0;
                    yield return null;
                    while(midnightPending)yield return null;
                    if(wallet.Day!=k+1||cityHours!=2||midnightPending||midnightRequested)
                        throw new InvalidOperationException($"Calendar boundary at day {k+1}, pass {pass}");
                    ulong actual=CalendarDigest();
                    if(pass==0)expected[k]=actual;
                    else{
                        if(actual!=expected[k])throw new InvalidOperationException($"Calendar mismatch on day {k+1}");
                        legs+=passengers.Count;
                    }
                }
                if(!CheckRideSeats())throw new InvalidOperationException("Calendar seats failed");
            }
            if(streamedDays-start!=n)throw new InvalidOperationException("Calendar did not overlap each night");
            if(passengers.OverlappedPlans!=n)throw new InvalidOperationException($"Only {passengers.OverlappedPlans}/{n} reservations overlapped");
            if(sim.StreamedCensuses!=n)throw new InvalidOperationException($"Only {sim.StreamedCensuses}/{n} parcel censuses scheduled");
            Debug.Log($"Calendar overlapped {passengers.OverlappedPlans} reservation plans and {sim.StreamedCensuses} parcel censuses");
            Debug.Log($"Calendar matched {n} days and {legs} passenger legs");
            Debug.Log("Calendar finished");Application.Quit();
        }

        // Use the same dates and camera path at any refresh rate. Capture
        // the two displayed intervals straddling each midnight separately.
        IEnumerator StressFlight(){
            const int days=64, warm=4;
            fastDays=true;quick=true;view.quality=false;QualitySettings.antiAliasing=2;
            rate=0;
            for(int i=0;i<20;i++)yield return null;
            var center=focus;
            var close=new float[days];var open=new float[days];
            int initial=wallet.Day,overlap=streamedDays;
            ulong digest=0;
            var delay=new float[days];var worst=new float[days];
            int firstReplay=replayedFrames;
            for(int i=-warm;i<days;i++){
                for(int j=0;j<8;j++){
                    float theta=(i*8+j)*.043f;
                    focus=center+new Vector3(Mathf.Sin(theta)*335,0,Mathf.Sin(theta*2)*140);
                    angle=-25+28*Mathf.Cos(theta);distance=355+265*Mathf.Sin(theta*2);
                    localTime=2+3*j;
                    PlaceCamera();yield return null;
                    // Do not skip over a fire refresh while scrubbing hours.
                    while(midnightPending)yield return null;
                }
                double tickStart=Time.realtimeSinceStartupAsDouble;
                rate=3;
                TickClock(1f/64,true);
                rate=0;
                yield return null;
                float closing=Time.unscaledDeltaTime*1000;
                while(midnightPending){
                    angle+=.15f;PlaceCamera();
                    yield return null;
                    closing=Mathf.Max(closing,Time.unscaledDeltaTime*1000);
                }
                if(wallet.Day!=initial+i+warm+1||cityHours!=2||midnightPending||midnightRequested)
                    throw new InvalidOperationException("Stress midnight drift "+i);
                double ready=Time.realtimeSinceStartupAsDouble;
                yield return null;
                if(i>=0){
                    close[i]=closing;open[i]=Time.unscaledDeltaTime*1000;
                    worst[i]=Mathf.Max(close[i],open[i]);
                    delay[i]=(float)((ready-tickStart)*1000);
                }
                // Include every day in the comparison, outside measured intervals.
                digest=unchecked(digest*31+CalendarDigest());
            }
            if(streamedDays-overlap!=days+warm)throw new InvalidOperationException("Stress missed an overlap");
            Array.Sort(close);Array.Sort(open);Array.Sort(worst);Array.Sort(delay);
            Debug.Log($"Stress worst frame per transition median {worst[31]:F2} p95 {worst[60]:F2} max {worst[63]:F2} ms, elapsed to publish median {delay[31]:F2} p95 {delay[60]:F2} ms");
            Debug.Log($"Stress displayed {replayedFrames-firstReplay} intermediate frames including warmup");
            Debug.Log($"Stress midnight {days} days, close median {close[31]:F2} p95 {close[60]:F2} max {close[63]:F2} ms, open median {open[31]:F2} p95 {open[60]:F2} max {open[63]:F2} ms");
            // Exercise every 12-minute boundary, jumps and a clock reversal.
            double dispatch=0;
            int routes=FastRouteRevision;
            var reference=new ServicePattern[Passengers.Services];
            for(int i=0;i<1920;i++){
                float m=i<1440?i:600-(i-1440)*.5f;
                double start=Time.realtimeSinceStartupAsDouble;
                passengers.Dispatch(m,routes);
                dispatch+=Time.realtimeSinceStartupAsDouble-start;
                passengers.CheckManifest(m,reference);
                foreach(var l in passengers.lines)if(l!=null){
                    digest=unchecked(digest*31+(uint)l.boarded);
                    for(int k=0;k<l.fleet;k++){
                        digest=unchecked(digest*31+(uint)l.entered[k]);
                        digest=unchecked(digest*31+(uint)l.exited[k]);
                        digest=unchecked(digest*31+(uint)l.load[k]);
                        digest=unchecked(digest*31+l.occupied[k]);
                    }
                    foreach(int waiting in l.waiting)digest=unchecked(digest*31+(uint)waiting);
                }
            }
            Debug.Log($"Stress dispatch 1920 samples {dispatch*1000:F2} ms");
            Debug.Log($"Stress digest {digest:X16}");
            Debug.Log("Stress finished");Application.Quit();
        }

        IEnumerator DenseFlight()
        {
            if(CityRendering.Measure){yield return CityRenderFlight(false);yield break;}
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-havenTokyoProfile")>=0){yield return TokyoProfile();yield break;}
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-havenSkyline")>=0){yield return SkylineFlight();yield break;}
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-havenEvents")>=0){yield return VenueCalendar();yield break;}
            if(ScaleTarget!=0){yield return ScaleFlight();yield break;}
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-havenStreetLoad")>=0){yield return StreetLoadFlight();yield break;}
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-havenStress")>=0){
                var stress=StressFlight();
                while(true){
                    try{if(!stress.MoveNext())break;}
                    catch(Exception e){Debug.LogException(e);Application.Quit(1);break;}
                    yield return stress.Current;
                }
                yield break;
            }
            bool compact=Array.IndexOf(Environment.GetCommandLineArgs(),"-havenCompact")>=0;
            if(compact||Array.IndexOf(Environment.GetCommandLineArgs(),"-havenCalendar")>=0){
                var replay=compact?CompactFlight():CalendarFlight();
                while(true){
                    try{if(!replay.MoveNext())break;}
                    catch(Exception e){Debug.LogException(e);Application.Quit(1);break;}
                    yield return replay.Current;
                }
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-havenDays")>=0){
                yield return DayFlight();yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-havenPan")>=0){
                yield return CameraFlight();yield break;
            }
            int startCount=sim.Stats.Population;
            Debug.Log($"Dense start {startCount:N0} residents, {sim.Stats.Employed:N0} workers, {sim.Stats.BusRiders:N0} bus commuters, {sim.Stats.MetroRiders:N0} metro commuters, {sim.Market.Households:N0} households, {sim.Stats.Unserved:N0} unserved, {sim.Stats.Disconnected:N0} isolated.");
            if(startCount!=100000||sim.Stats.BusRiders==0||sim.Stats.MetroRiders==0||sim.Market.Households==0)Debug.LogError("Dense scenario check failed");
            for(int i=0;i<4;i++)if(!metro.Lines[i].Active)Debug.LogError("Dense metro route failed "+(i+1));
            for(int i=0;i<BusNetwork.LineCount;i++)if(buses.Lines[i].Broken)Debug.LogError("Dense bus route failed "+(i+1));
            string dir=Path.GetDirectoryName(Application.dataPath)+"/../";
            const int n=360;
            for(int pass=0;pass<3;pass++)
            {
                rate=pass==0?1:3;fastDays=pass==2;
                quick=pass==2;
                view.quality=!quick;QualitySettings.antiAliasing=quick?2:4;
                angle=-25;distance=475;PlaceCamera();
                for(int i=0;i<55;i++)yield return null;
                if(pass==0&&!Application.isBatchMode){
                    yield return new WaitForEndOfFrame();
                    var shot=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);shot.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);shot.Apply();
                    File.WriteAllBytes(dir+"Eastbank.png",shot.EncodeToPNG());
                    Destroy(shot);
                    for(int i=0;i<8;i++)yield return null;
                }
                float[] ms=new float[n];
                int day=wallet.Day;
                float start=Time.realtimeSinceStartup;
                for(int i=0;i<n;i++)
                {
                    angle+=1;
                    distance=475+245*Mathf.Sin(i*Mathf.PI/90);
                    PlaceCamera();
                    yield return null;
                    ms[i]=1000*Time.unscaledDeltaTime;
                }
                float fps=n/(Time.realtimeSinceStartup-start);
                Array.Sort(ms);
                Debug.Log($"Dense flight {(quick?"Fast":"High")} {Pace}x {cam.pixelWidth}x{cam.pixelHeight}, {sim.Stats.Population:N0} people, {wallet.Day-day} days, {fps:F1} FPS, p95 {ms[341]:F1} ms, p99 {ms[356]:F1} ms, worst {ms[359]:F1} ms");
            }
            FinishMidnight();
            if(!CheckRideSeats())Debug.LogError("Dense reservation check failed");
            Debug.Log($"Calendar overlap {streamedDays} days");
            if(performanceVisible)Debug.Log($"Dashboard {fpsText}, CPU {cpuText}, GPU {gpuText}, memory {memoryText}, day {simulationText}");
            Debug.Log("Dense flight finished");
            Application.Quit();
        }
    }

    internal sealed partial class Passengers
    {
#if UNITY_EDITOR
        internal void VerifyDelayedCoach(){
            for(int i=0;i<Count;i++){
                var trip=Get(i);
                if(trip.seat<0||trip.network>=M||trip.exit>1390)continue;
                float clock=(trip.aboard+trip.arrive)*.5f,minute=trip.exit+36;
                Dispatch(minute,1);
                busMinutes[trip.network*BusNetwork.MaxFleet+trip.vehicle]=clock;
                PublishDispatch(minute);
                int aboard=0,waitingCount=0,boarded=0;
                for(int j=0;j<Count;j++){
                    var t=Get(j);
                    if(t.seat<0||t.network!=trip.network||t.queue>minute)continue;
                    float at=t.vehicle==trip.vehicle?clock:minute;
                    if(at<t.aboard)waitingCount++;
                    else{
                        boarded++;
                        if(t.vehicle==trip.vehicle&&at<t.exit)aboard++;
                    }
                }
                var line=lines[trip.network];
                var passengers=new System.Collections.Generic.List<Ticket>();
                VisitOnboard(trip.network,trip.vehicle,passengers);
                int queued=0;
                foreach(int n in line.waiting)queued+=n;
                if(line.load[trip.vehicle]!=aboard||line.boarded!=boarded||queued!=waitingCount||
                    passengers.Count!=aboard||!RiderOn(trip.network,trip.vehicle,out _))
                    throw new InvalidOperationException($"Delayed bus load {line.load[trip.vehicle]}/{aboard}, waiting {queued}/{waitingCount}, boarded {line.boarded}/{boarded}, onboard list {passengers.Count}");
                Debug.Log("Delayed coach manifest checks passed.");
                return;
            }
            throw new InvalidOperationException("No bus passengers in delay test");
        }
#endif
        // Independent managed reference for the Burst dispatch pass. Reuse
        // one set of counters for the full sweep, including backward jumps.
        internal void CheckManifest(float minute,ServicePattern[] expected,bool fullScan=false)
        {
            int bucket=Bucket(minute);
            for(int i=0;i<Services;i++){
                var line=lines[i];if(line==null)continue;
                var l=expected[i]??=new ServicePattern(line.stops,line.fleet,line.seats,line.loop,line.period);
                Array.Clear(l.load,0,l.fleet);Array.Clear(l.occupied,0,l.fleet);
                Array.Clear(l.waiting,0,l.waiting.Length);
                Array.Clear(l.entered,0,l.fleet);Array.Clear(l.exited,0,l.fleet);
                l.boarded=fullScan?0:prior[i*Stride+bucket];
            }
            // Full audit bypasses both the activity index and cumulative
            // boarding counts, including tickets from delayed earlier runs.
            int end=fullScan?Count:offsets[bucket+1];
            for(int p=fullScan?0:offsets[bucket];p<end;p++){
                var t=tickets[fullScan?p:activity[p]];
                if(t.seat<0||minute<t.queue)continue;
                var l=expected[t.network];
                float clock=fullScan&&t.network<M?busMinutes[t.network*BusNetwork.MaxFleet+t.vehicle]:minute;
                if(clock<t.aboard)l.waiting[t.from]++;
                else{
                    if(fullScan||Bucket(t.aboard)==bucket)l.boarded++;
                    if(clock<t.exit){
                        l.load[t.vehicle]++;
                        if(t.seat<64)l.occupied[t.vehicle]|=1UL<<t.seat;
                    }
                }
                var dwell=lines[t.network].dwell;
                int a=t.from,b=t.to;
                if(!l.loop&&a>b){a=dwell.Length-a;b=(dwell.Length-b)%dwell.Length;}
                if(clock>=t.doors&&clock<(double)t.doors+dwell[a])l.entered[t.vehicle]++;
                if(clock>=t.arrive&&clock<(double)t.arrive+dwell[b])l.exited[t.vehicle]++;
            }
            for(int i=0;i<Services;i++){
                var actual=lines[i];if(actual==null)continue;
                var l=expected[i];
                // Paris adds transfers, station demand and visitors after ticket
                // dispatch. Compare tickets to the job's original ledger on
                // those services. The replay also records all final counters,
                // including these additional riders, for exact comparisons.
                if(fullScan&&sim.mobility!=null){
                    var info=dispatchLines[i];
                    if(prior[i*Stride+bucket]+info.y!=l.boarded)
                        throw new InvalidOperationException($"Ticket boardings differ on service {i} at {minute}");
                    for(int j=0;j<l.waiting.Length;j++)
                        if(waiting[services[i].first+j]!=l.waiting[j])
                            throw new InvalidOperationException($"Ticket queue differs on service {i} at stop {j} at {minute}");
                    for(int j=0;j<l.fleet;j++){
                        var v=manifest[info.x+j];
                        if(v.load!=l.load[j]||v.entered!=l.entered[j]||v.exited!=l.exited[j]||v.occupied!=l.occupied[j])
                            throw new InvalidOperationException($"Ticket totals differ on service {i} vehicle {j} at {minute}");
                    }
                    continue;
                }
                if(actual.boarded!=l.boarded||!actual.waiting.AsSpan().SequenceEqual(l.waiting)||
                   !actual.entered.AsSpan().SequenceEqual(l.entered)||!actual.exited.AsSpan().SequenceEqual(l.exited)||
                   !actual.load.AsSpan().SequenceEqual(l.load)||!actual.occupied.AsSpan().SequenceEqual(l.occupied))
                    throw new InvalidOperationException($"Transit totals differ on service {i} at minute {minute}");
            }
        }
    }
}
