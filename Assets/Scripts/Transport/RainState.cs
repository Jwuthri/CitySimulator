using System;
using UnityEngine;

namespace Haven
{
    // Detached arrays for the autosave worker. No mesh, mutable solver
    // references, cached routes or network requests cross the save boundary.
    [Serializable]
    internal sealed class RainState
    {
        public int version,world,layout;
        public long observed,consumed;
        public double remaining,seconds,rateSeconds;
        public float amount,rate;
        public int[] tiles,basins;
        public float[] depths,pipes,pools;
        internal bool HasWater=>tiles is {Length:>0}||basins is {Length:>0}||rateSeconds>0;
    }

    public sealed partial class Transit
    {
        internal RainGauge gauge;
        internal RainState SaveRain(){
            if(rainStreets==null&&gauge==null)return null;
            var state=new RainState{version=1,world=Bay.World};
            gauge?.Save(state);
            rainStreets?.Capture(state);
            return state;
        }
        internal void LoadRain(RainState state,int routes,Vector3 focus){
            gauge?.Dispose();
            gauge=RainGauge.For(Bay.World);
            rainStreets?.Dispose();rainStreets=null;
            weatherTime=-1;
            if(state==null||state.version!=1||state.world!=Bay.World)return;
            gauge?.Restore(state,DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            if(!state.HasWater)return;
            rainStreets=new RainStreets(sim,Conditions);
            rainStreets.Restore(state,routes,focus);
        }
    }
}
