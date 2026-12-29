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
        int cycle=int.MinValue,queuedNS,queuedEW;
        float sample=float.MinValue;
        internal int split,ns,ew;
        internal SignalProgram(int turns,bool adaptive,float offset){
            this.turns=turns;this.adaptive=adaptive;this.offset=offset;
            period=32+Extra(0)+Extra(1);
        }
        int Extra(int axis)=>(turns&(5<<axis))==0?0:9;
        internal void Observe(float seconds,int axis,bool waiting){
            if(!adaptive)return;
            if(sample!=seconds){
                int next=FloorToInt((seconds+offset)/period);
                if(next!=cycle){
                    ns=queuedNS;ew=queuedEW;
                    split=next==cycle+1?Clamp(ns-ew,-3,3):0;
                    cycle=next;
                }
                sample=seconds;queuedNS=queuedEW=0;
            }
            if(waiting){if(axis==0)queuedNS++;else queuedEW++;}
        }
        internal void Window(int direction,bool left,out float start,out float green){
            int axis=direction&1;
            start=axis==0?0:16+split+Extra(0);
            if(left&&(turns&(1<<direction))!=0){green=5;return;}
            start+=Extra(axis);
            green=axis==0?12+split:12-split;
        }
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
        internal SignalProgram Timing(int id)=>controlled.TryGetValue(id,out var p)?p:null;
        internal void SampleQueues(float now){
            foreach(var item in controlled)item.Value.Observe(now,0,false);
        }
        internal void Waiting(RoadMotion driver,float now){
            if(controlled.Count==0||driver.next>=driver.stops.Count||driver.speed>1.5f)return;
            var mark=driver.stops[driver.next];
            if(mark.distance-driver.progress>40)return;
            var arm=Arms[mark.arm];
            arm.program?.Observe(now,arm.axis,true);
        }
    }
}
