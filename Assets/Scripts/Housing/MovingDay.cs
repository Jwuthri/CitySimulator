using System;
using System.Collections.Generic;
using UnityEngine;

namespace Haven
{
    // Visual appointments only. The housing ledger has already transferred
    // the household, posted the fee and assigned the new lease.
    [Serializable]
    public struct MovingDay
    {
        public int resident,day,members,from,to;
        public Vector3 origin,destination;
        public int Start=>480+(int)(Geo.Hash((uint)resident)%456);
        public int Key=>-41000000-resident;
        public int Departure=>Start+Duration;
        // Nominal arrival for the timetable. Visible drivers can run late.
        public int Arrival=>Departure+Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(origin,destination)/190f));
        // Integrate a trapezoidal speed profile. The published arrival
        // stays fixed even for short trips and seeking the clock is exact.
        internal float Fraction(float minute)=>Progress(minute,out _);
        internal float Progress(float minute,out float perSecond){
            float seconds=(Arrival-Departure)*60;
            float t=Mathf.Clamp((minute-Departure)*60,0,seconds);
            const float ramp=4f;
            float edge=Mathf.Min(t,seconds-t);
            perSecond=Mathf.Min(edge/ramp,1)/(seconds-ramp);
            if(edge>=ramp)return (t-ramp*.5f)/(seconds-ramp);
            float rolled=.5f*edge*perSecond;
            return t<seconds*.5f?rolled:1-rolled;
        }
        public const int Duration=18;
        internal int Stop(int today,float minute){
            if(today!=day)return 0;
            if(minute>=Start&&minute<Start+Duration)return -1;
            return minute>=Arrival&&minute<Arrival+Duration?1:0;
        }
    }

    public sealed partial class CityState
    {
        public MovingDay[] Removals;
        internal const int RemovalLimit=256;
        // Snapshots shallow-copy CityState. Publish a new, bounded array at
        // settlement, never mutate an array already held by a save or undo.
        internal void PublishMoves(List<MovingDay> batch,int day){
            if(batch.Count==0)return;
            var previous=Removals;
            // A second lease before pickup changes the drop-off. Each lead
            // can have just one truck on a given day, even across settlements.
            int fresh=batch.Count;
            if(fresh>RemovalLimit)batch.RemoveRange(RemovalLimit,fresh-RemovalLimit);
            fresh=batch.Count;
            for(int j=0;j<(previous?.Length??0);j++){
                var old=previous[j];
                if(old.day<day||old.day>day+1)continue;
                int match=-1;
                if(old.day==day+1){
                    for(int k=0;k<fresh;k++)
                        if(batch[k].resident==old.resident&&batch[k].day==old.day){match=k;break;}
                }
                if(match<0){
                    if(batch.Count<RemovalLimit)batch.Add(old);
                    continue;
                }
                var next=batch[match];
                next.from=old.from;next.origin=old.origin;
                if(next.from==next.to&&next.origin==next.destination){
                    batch.RemoveAt(match);fresh--;
                }else batch[match]=next;
            }
            Removals=batch.ToArray();
        }
    }

    internal partial class HousingMarket
    {
        internal MovingDay Appointment(int resident,int count,long from,long to,int day){
            return new MovingDay{resident=resident,members=count,day=day+1,
                from=from<0?(int)(-1-from):-1,to=to<0?(int)(-1-to):-1,
                origin=DoorOf(from),destination=DoorOf(to)};
        }
    }
}
