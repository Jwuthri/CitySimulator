using System;
using System.IO;
using UnityEngine;
using Stopwatch=System.Diagnostics.Stopwatch;

namespace Haven
{
    // Attached only by the camera replay. A sample spans the coroutine's
    // requested pose, the camera render, and the next game update. The gap
    // after OnPostRender includes UI, presentation and OS scheduling. These
    // are main-thread timestamps, not measurements of GPU execution time.
    [DefaultExecutionOrder(-20000)]
    public sealed class CameraHitchTrace:MonoBehaviour
    {
        struct Sample {
            public int frame,focusEvents,collections,hits,prefetch,mirrors,actors;
            public bool focused;
            public double stamp,wall,before,render,gap,update;
            public float engine,distance;
        }
        Sample[] samples;
        readonly string[] cities=new string[4];
        int length,offset,focusEvents,lastFocus,lastGC,lastHits,lastPrefetch,lastMirrors;
        long previous,cull,rendered,early,origin;
        double startTime;
        static readonly double Ms=1000.0/Stopwatch.Frequency;

        void Update()=>early=Stopwatch.GetTimestamp();
        void OnPreCull()=>cull=Stopwatch.GetTimestamp();
        void OnPostRender()=>rendered=Stopwatch.GetTimestamp();
        void OnApplicationFocus(bool focused)=>focusEvents++;

        internal void Prepare(int count){
            origin=Stopwatch.GetTimestamp();
            startTime=Time.realtimeSinceStartupAsDouble;
            length=count;
            samples=new Sample[count*cities.Length];
        }

        internal void Begin(string city,HarborView view){
            int index=offset/length;
            cities[index]=city;
            lastFocus=focusEvents;
            lastGC=GC.CollectionCount(0);
            lastHits=view.BlockCacheHits+view.DistrictCacheHits;
            lastMirrors=view.MirrorPasses;
            lastPrefetch=view.DistrictPrefetches;
            cull=rendered=early=-1;
            previous=Stopwatch.GetTimestamp();
        }

        internal void Record(int step,float engine,float distance,HarborView view,int actors){
            long now=Stopwatch.GetTimestamp();
            ref Sample s=ref samples[offset+step];
            s.frame=Time.frameCount;
            s.stamp=startTime+(now-origin)*Ms*.001;
            s.wall=(now-previous)*Ms;
            s.engine=engine;
            s.distance=distance;
            // Never associate stale callbacks with a disabled or skipped camera.
            if(previous<=cull&&cull<=rendered&&rendered<=early&&early<=now){
                s.before=(cull-previous)*Ms;
                s.render=(rendered-cull)*Ms;
                s.gap=(early-rendered)*Ms;
                s.update=(now-early)*Ms;
            }else s.before=s.render=s.gap=s.update=-1;
            s.focused=Application.isFocused;
            s.focusEvents=focusEvents-lastFocus;
            int gc=GC.CollectionCount(0),hits=view.BlockCacheHits+view.DistrictCacheHits;
            s.collections=gc-lastGC;
            s.hits=hits-lastHits;
            s.prefetch=view.DistrictPrefetches-lastPrefetch;
            s.mirrors=view.MirrorPasses-lastMirrors;
            s.actors=actors;
            lastGC=gc;lastHits=hits;lastFocus=focusEvents;
            lastMirrors=view.MirrorPasses;lastPrefetch=view.DistrictPrefetches;
            cull=rendered=early=-1;
            previous=now;
            if(step==length-1)offset+=length;
        }

        // Keep all output, formatting and sorting outside both timed passes.
        internal void Report(){
            var times=new double[length];
            for(int pass=0;pass<offset/length;pass++){
                int first=pass*length,worst=first,peakEngine=first;
                int slow=0,stalls=0,focus=0,missing=0,unfocused=0,gc=0;
                for(int i=first;i<first+length;i++){
                    ref Sample s=ref samples[i];
                    times[i-first]=s.wall;
                    if(s.wall>samples[worst].wall)worst=i;
                    if(s.engine>samples[peakEngine].engine)peakEngine=i;
                    if(s.wall>33.34)slow++;
                    if(s.wall>=100)stalls++;
                    if(!s.focused)unfocused++;
                    if(s.gap<0)missing++;
                    focus+=s.focusEvents;
                    gc+=s.collections;
                }
                Array.Sort(times);
                string id=$"{cities[pass]} pass {pass%2+1}";
                Debug.Log($"Cadence {id} wall p95 {times[(95*length-1)/100]:F2} ms, over 33ms {slow}/{length}, 100ms+ {stalls}, unfocused {unfocused}, focus events {focus}, collections {gc}, incomplete splits {missing}");
                Detail(id,worst);
                if(peakEngine!=worst)Detail(id,peakEngine);
            }
            string[] args=Environment.GetCommandLineArgs();
            int log=Array.IndexOf(args,"-logFile");
            if(Array.IndexOf(args,"-havenPanCsv")<0||log<0||log+1>=args.Length||args[log+1]=="-")return;
            string path=args[log+1]+".csv";
            try{
                using var file=new StreamWriter(path);
                file.WriteLine("city,pass,step,frame,uptime_s,wall_ms,engine_ms,before_cull_ms,camera_ms,post_to_update_ms,update_ms,focused,focus_events,collections,cache_hits,prefetches,mirrors,actors,distance");
                for(int i=0;i<offset;i++){
                    int pass=i/length;
                    ref Sample s=ref samples[i];
                    file.WriteLine(FormattableString.Invariant($"{cities[pass]},{pass%2+1},{i%length+1},{s.frame},{s.stamp:F6},{s.wall:F3},{s.engine:F3},{s.before:F3},{s.render:F3},{s.gap:F3},{s.update:F3},{(s.focused?1:0)},{s.focusEvents},{s.collections},{s.hits},{s.prefetch},{s.mirrors},{s.actors},{s.distance:F2}"));
                }
            }catch(IOException e){Debug.LogWarning("Camera CSV unavailable. "+e.Message);}
             catch(UnauthorizedAccessException e){Debug.LogWarning("Camera CSV unavailable. "+e.Message);}
        }

        internal void Detail(string id,int i){
            ref Sample s=ref samples[i];
            Debug.Log($"Peak {id} step {i%length+1} frame {s.frame} at {s.stamp:F3}s, wall {s.wall:F2} engine {s.engine:F2} ms, before cull {s.before:F2}, camera {s.render:F2}, post to update {s.gap:F2}, update {s.update:F2} ms, focused {s.focused}, focus events {s.focusEvents}, collections {s.collections}, cache hits {s.hits}, prefetches {s.prefetch}, mirrors {s.mirrors}, actors {s.actors}, distance {s.distance:F1}");
        }
    }
}
