using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // The four approaches share one clock. Only change the split at a
    // cycle boundary, so the losing axis can never turn red mid-crossing.
    internal sealed class SignalProgram
    {
        internal readonly int turns;
        internal readonly bool adaptive;
        internal readonly float period;
        internal readonly float offset;
        int cycle=int.MinValue,queuedNS,queuedEW,peakNS,peakEW;
        internal bool tracked;
        internal bool Active=>peakNS+peakEW+ns+ew>0||split!=0;
        float responseNS=-100,responseEW=-100,walkUntil=-100;
        float sample=float.MinValue;
        internal int split,ns,ew;
        internal SignalProgram(int turns,bool adaptive,float offset){
            this.turns=turns;this.adaptive=adaptive;this.offset=offset;
            period=32+Extra(0)+Extra(1);
        }
        int Extra(int axis)=>(turns&(5<<axis))==0?0:9;
        internal void Observe(float seconds,int axis,bool waiting,bool urgent=false){
            if(!adaptive)return;
            if(sample!=seconds){
                int next=FloorToInt((seconds+offset)/period);
                if(next!=cycle){
                    bool continuous=next==cycle+1;
                    ns=continuous?peakNS:0;ew=continuous?peakEW:0;
                    peakNS=peakEW=0;
                    // Compare both queues over the whole cycle, not just the
                    // instant before the N/S green when E/W has just cleared.
                    split=Clamp(ns-ew,-3,3);
                    if(continuous&&Abs(seconds-Max(responseNS,responseEW))<2&&responseNS!=responseEW)
                        split=responseNS>responseEW?3:-3;
                    if(!continuous){
                        responseNS=responseEW=-100;
                        if(walkUntil>seconds+30)walkUntil=-100;
                    }
                    cycle=next;
                }
                sample=seconds;queuedNS=queuedEW=0;
            }
            if(urgent){
                if(axis==0)responseNS=seconds;else responseEW=seconds;
                // Extending the current green is safe before amber starts.
                float phase=Repeat(seconds+offset,period);
                if(axis==0&&phase>=Extra(0)&&phase<Extra(0)+12+split)split=3;
                // Bring E/W forward only while N/S still has its minimum
                // green and a full clearance interval for anyone crossing.
                if(axis==1&&phase<Extra(0)+9&&responseNS!=seconds&&
                   walkUntil<seconds-phase+Extra(0)+12.6f)split=-3;
            }
            if(waiting){
                if(axis==0)peakNS=Max(peakNS,++queuedNS);
                else peakEW=Max(peakEW,++queuedEW);
            }
        }
        internal void Window(int direction,bool left,out float start,out float green){
            int axis=direction&1;
            start=axis==0?0:16+split+Extra(0);
            if(left&&(turns&(1<<direction))!=0){green=5;return;}
            start+=Extra(axis);
            green=axis==0?12+split:12-split;
        }
        internal void Crossing(float seconds,float duration)=>walkUntil=Max(walkUntil,seconds+duration);
        internal bool Walk(float seconds,int q,float duration){
            Window((q+1)&3,false,out var start,out var green);
            float phase=Repeat(seconds+offset-start,period);
            return phase>=.15f&&phase<green-.5f&&phase+duration<green+3.6f;
        }
    }

    internal partial struct SignalArm
    {
        internal SignalProgram program;
        internal Lamp Movement(float seconds,bool left){
            if(program==null)return Light(seconds);
            program.Window(direction,left,out var start,out var green);
            float t=Repeat(seconds+Offset-start,program.period);
            return t<green?Lamp.Green:t<green+2.2f?Lamp.Amber:Lamp.Red;
        }
    }

    internal sealed partial class JunctionNetwork
    {
        readonly System.Collections.Generic.Dictionary<int,SignalProgram> controlled=new();
        internal SignalProgram Timing(int id)=>controlled.TryGetValue(Group(id)==0?id:Group(id),out var p)?p:null;

        // Phase progression in city seconds. Use a common origin for every
        // straight section, including junctions with different side streets.
        internal static float CorridorOffset(Tile[] map,int id,int mask,float fallback){
            int speed=0,axis=-1;
            for(int q=0;q<2;q++){
                if((mask&(5<<q))!=(5<<q))continue;
                int a=Catalog.RoadSpeed(map[Junction.Neighbour(id,q)].design);
                int b=Catalog.RoadSpeed(map[Junction.Neighbour(id,q+2)].design);
                if(Min(a,b)>=50&&Min(a,b)>speed){speed=Min(a,b);axis=q;}
            }
            if(axis<0)return fallback;
            int along=axis==0?id/Grid.N:id%Grid.N;
            int across=axis==0?id%Grid.N:id/Grid.N;
            return Repeat(across*7-along*Grid.Size/(4.1f*speed/30f)-axis*16,32);
        }
        // A large imported city can have thousands of signals. Only tick
        // controllers with observed traffic until their split returns to normal.
        readonly System.Collections.Generic.List<SignalProgram> activeSignals=new();
        internal void SampleQueues(float now){
            for(int i=activeSignals.Count-1;i>=0;i--){
                var plan=activeSignals[i];
                plan.Observe(now,0,false);
                if(plan.Active)continue;
                plan.tracked=false;
                activeSignals[i]=activeSignals[^1];activeSignals.RemoveAt(activeSignals.Count-1);
            }
        }
        internal void Waiting(RoadMotion driver,float now){
            if(controlled.Count==0||driver.next>=driver.stops.Count||driver.speed>1.5f&&!driver.pose.Urgent)return;
            var mark=driver.stops[driver.next];
            if(mark.distance-driver.progress>40)return;
            var arm=Arms[mark.arm];
            var plan=arm.program;
            if(plan==null||!plan.adaptive)return;
            if(!plan.tracked){activeSignals.Add(plan);plan.tracked=true;}
            plan.Observe(now,arm.axis,driver.speed<=1.5f,driver.pose.Urgent);
        }
    }
}
