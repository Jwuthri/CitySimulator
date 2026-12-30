using System;
using UnityEngine;
using UnityEngine.Profiling;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Only allocate the history and ask the driver for timestamps while requested.
        const int HistorySize=120;
        bool performanceVisible;
        readonly FrameTiming[] frameTiming=new FrameTiming[1];
        float[] frameHistory,ordered;
        Color32[] bars;
        Texture2D chart;
        int historyCount,historyHead,framesInWindow,sampleWarmup;
        float nextReadout,windowSeconds,peakFrameMs;
        int longFrames;
        string peakText;
        double simulationStart,simulationBusy;
        string fpsText,frameText,cpuText,gpuText,memoryText,simulationText,trafficText;
        static string Millis(double ms)=>ms>0?ms.ToString("F1")+" ms":"—";

        void StartCounting(){
            performanceVisible=true;
            frameHistory??=new float[HistorySize];
            ordered??=new float[HistorySize];
            bars??=new Color32[HistorySize*32];
            if(!chart)chart=new Texture2D(HistorySize,32,TextureFormat.RGBA32,false){
                name="Frame time history",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp
            };
            historyCount=historyHead=framesInWindow=0;
            sampleWarmup=panel==Panel.GraphicsOptions?6:1;
            simulationStart=simulationBusy=windowSeconds=nextReadout=0;
            simulationText="Waiting for midnight";
            peakFrameMs=0;longFrames=0;
        }

        void SamplePerformance(){
            if(!diagnostic&&panel!=Panel.GraphicsOptions&&Input.GetKeyDown(KeyCode.F3)){
                if(performanceVisible){performanceVisible=false;return;}
                StartCounting();
            }
            if(!performanceVisible)return;
            // Exclude the frame that preceded the panel or a settings change.
            if(sampleWarmup>0){sampleWarmup--;return;}
            bool timed=FrameTimingManager.IsFeatureEnabled();
            if(timed)FrameTimingManager.CaptureFrameTimings();
            float seconds=Time.unscaledDeltaTime;
            frameHistory[historyHead]=seconds*1000;
            peakFrameMs=Max(peakFrameMs,seconds*1000);
            if(seconds>=.1f)longFrames++;
            historyHead=(historyHead+1)%HistorySize;
            historyCount=Min(HistorySize,historyCount+1);
            windowSeconds+=seconds;framesInWindow++;
            if(Time.unscaledTime<nextReadout||panel==Panel.GraphicsOptions&&historyCount<12)return;
            nextReadout=Time.unscaledTime+.4f;
            Array.Copy(frameHistory,ordered,historyCount);Array.Sort(ordered,0,historyCount);
            float p95=ordered[CeilToInt(historyCount*.95f)-1];
            fpsText=RoundToInt(framesInWindow/Max(.0001f,windowSeconds))+" FPS";
            peakText=Millis(peakFrameMs)+"  ·  "+longFrames+" ≥100 ms";
            float total=0;
            for(int i=0;i<historyCount;i++)total+=ordered[i];
            frameText=Millis(total/historyCount)+"   ·   P95  "+Millis(p95);
            framesInWindow=0;windowSeconds=0;
            bool ok=timed&&FrameTimingManager.GetLatestTimings(1,frameTiming)>0;
            cpuText=ok?Millis(frameTiming[0].cpuMainThreadFrameTime):"—";
            gpuText=ok?Millis(frameTiming[0].gpuFrameTime):"—";
            trafficText=InsideView||traffic==null?"—":traffic.ActorGpuActive?"GPU · "+traffic.ActorGpuInputs+" inputs":"CPU batches";
            memoryText=(Profiler.GetTotalAllocatedMemoryLong()/1048576L).ToString("N0")+" MB";
            Array.Clear(bars,0,bars.Length);
            for(int x=HistorySize-historyCount;x<HistorySize;x++){
                float ms=frameHistory[(historyHead+x)%HistorySize];
                var tint=ms>33.34f?Rose:ms>16.68f?Gold:Mint;
                int top=Clamp(CeilToInt(ms*.75f),1,32);
                for(int y=0;y<top;y++)bars[y*HistorySize+x]=tint;
            }
            chart.SetPixels32(bars);chart.Apply(false);
        }

        // Sum only the time on the main thread. Work on jobs while the GPU
        // renders is deliberately excluded from the main-thread stall.
        void StartDaySample(bool first){
            if(!performanceVisible)return;
            if(first)simulationBusy=0;
            simulationStart=Time.realtimeSinceStartupAsDouble;
        }
        void EndDaySample(bool final){
            if(!performanceVisible)return;
            simulationBusy+=Time.realtimeSinceStartupAsDouble-simulationStart;
            if(final)simulationText=Millis(simulationBusy*1000);
        }

        void DrawPerformance(){
            const float x=22,y=201,w=302;
            Card(R(x,y,w,272),14);
            Txt(R(x+16,y+10,164,22),"Performance    F3",15,White,true);
            Txt(R(x+166,y+8,120,26),fpsText,18,Mint,true,2);
            Fill(R(x+16,y+42,270,40),Solid(0x081b28),4);
            if(chart)GUI.DrawTexture(R(x+17,y+43,268,38),chart);
            Txt(R(x+16,y+85,270,20),frameText,13,Muted,true,2);
            void Row(int n,string title,string value){
                Txt(R(x+16,y+110+n*25,120,22),title,14,Muted);
                Txt(R(x+131,y+110+n*25,155,22),value,14,White,true,2);
            }
            Row(0,"CPU main",cpuText);Row(1,"GPU",gpuText);
            Row(2,"Unity memory",memoryText);Row(3,"Day on main",simulationText);
            Row(4,"Street traffic",trafficText);
            Row(5,"Worst frame",peakText);
        }
    }
}
