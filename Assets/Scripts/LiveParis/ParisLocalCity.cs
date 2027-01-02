using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace Haven
{
    public sealed partial class CitySim
    {
        internal ParisLocalCity localParis;
    }
    public sealed partial class CityState
    {
        public int districtPolicies,districtFraction,districtThrough;
        public long districtSpending;
    }

    // One set of inputs per playable branch. Only decisions, the billing clock
    // and actual payments persist. Reopening never restores live observations.
    internal sealed class ParisLocalCity : IDisposable
    {
        readonly CitySim city;
        internal readonly ParisLocalLayer[] layers={
            new ParisRoadRisk(),new ParisPrices(),new ParisUpkeep(),new ParisCooling(),new ParisCharging()
        };
        internal ParisRoadRisk Risk=>layers[0] as ParisRoadRisk;
        internal ParisCooling Cooling=>layers[3] as ParisCooling;
        internal ParisCharging Charging=>layers[4] as ParisCharging;
        int lastMinute=int.MinValue;

        internal ParisLocalCity(CitySim sim){
            city=sim;
            var folder=Path.Combine(Application.streamingAssetsPath,"Regions");
            for(int i=0;i<layers.Length;i++){
                var l=layers[i];
                l.city=city;
                l.policy=(city.State.districtPolicies&(1<<i))!=0;
                try{
                    l.Load(folder);
                    if(l.points.Count==0)throw new InvalidDataException("No mapped locations");
                }catch(Exception ex){Disable(i,ex);}
            }
        }
        void Disable(int i,Exception ex){
            Debug.LogWarning("Paris district data unavailable · "+layers[i].GetType().Name+" · "+ex);
            layers[i].Dispose();
            layers[i]=null;
            if(i==1)city.ParisPricing=null;
        }
        internal int Daily{
            get{
                int daily=0;
                foreach(var l in layers)if(l?.policy==true)daily+=l.daily;
                return daily;
            }
        }
        internal void Toggle(int index){
            var l=layers[index];
            if(l==null)return;
            l.policy=!l.policy;
            city.State.districtPolicies^=1<<index;
        }
        void Charge(int minute){
            var s=city.State;
            // Ignore initial state, skips, paused frames and replays of paid time.
            if(lastMinute!=int.MinValue&&minute>lastMinute&&minute-lastMinute<=180&&minute>s.districtThrough){
                int elapsed=minute-Math.Max(lastMinute,s.districtThrough);
                long accrued=(long)Daily*elapsed+Math.Clamp(s.districtFraction,0,1439);
                s.districtFraction=(int)(accrued%1440);
                int paid=(int)Math.Min(accrued/1440,Math.Max(0,s.Money));
                s.Money-=paid;
                s.districtSpending+=paid;
            }
            s.districtThrough=Math.Max(s.districtThrough,minute);
            lastMinute=minute;
        }
        internal void Tick(int minute,double utc,float temperature,float rain,bool online){
            Charge(minute);
            for(int i=0;i<layers.Length;i++){
                try{layers[i]?.Tick(minute,utc,temperature,rain,online);}
                catch(Exception ex){Disable(i,ex);}
            }
        }
        internal void AddPressure(Dictionary<int,int> target){
            foreach(var l in layers)if(l!=null)
                foreach(var p in l.pressure){
                    target.TryGetValue(p.Key,out int previous);
                    target[p.Key]=Math.Min(100,previous+Math.Clamp(p.Value,0,40));
                }
        }
        public void Dispose(){
            foreach(var l in layers)l?.Dispose();
        }
    }

    public sealed partial class Mayor
    {
        void TickDistricts(){
            var s=liveParis;
            bool live=ParisPlaying&&!s.history.Replay;
            double utc=s?.data.now??0;
            var w=s?.weather.current;
            bool recent=live&&w!=null&&w.at<=utc+60&&utc-w.at<=7200;
            sim.localParis.Tick(Mathf.FloorToInt(wallet.Day*1440f+localTime*60),utc,
                recent?w.temperature:float.NaN,recent?Mathf.Clamp01(w.rain):0,live&&(Application.isFocused||liveParisQA));
        }
    }
}
