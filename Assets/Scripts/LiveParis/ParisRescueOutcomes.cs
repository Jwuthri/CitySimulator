using System;
using static UnityEngine.Mathf;

namespace Haven
{
    // Value fields travel with compact save metadata. In-flight calls, road
    // routes and the historical primer belong only to the current map.
    [Serializable] public struct ParisRescueLedger
    {
        public bool active,reinforce,extraBeds;
        public int through,resolved,missed,patients,fatalities,claims,damaged;
        public long loss,paid,operations,coverage;
        public int lastLot,lastLoss,lastPaid,patient,before,after;
        public bool fatal;
        public long Spent=>operations+coverage;
    }
    public sealed partial class CityState
    {
        public ParisRescueLedger rescueLedger;
    }

    internal sealed partial class ParisEmergency
    {
        internal sealed partial class Call
        {
            internal bool current,settled;
        }

        CitySim city;
        bool posting;
        internal bool WillAdvance(float clock)=>FloorToInt(clock)!=lastMinute;
        internal void RunCity(CitySim simulation,float clock){
            city=simulation;
            int minute=FloorToInt(clock);
            ref var book=ref city.State.rescueLedger;
            book.reinforce=reinforce;book.extraBeds=extraBeds;
            if(!WillAdvance(clock)){Step(clock);return;}
            // Never bill the 75-minute primer, a rewind, or a discontinuous
            // skip. Each played minute can post once, including across midnight.
            if(lastMinute==int.MinValue||minute<lastMinute||minute-lastMinute>180){
                book.through=book.active?Max(book.through,minute):minute;
                book.active=true;
            }
            int elapsed=Max(0,minute-book.through);
            if(elapsed>0)book.coverage+=city.ParisRescueCoverage(elapsed,reinforce,extraBeds);
            Step(clock);
            book.through=Max(book.through,minute);
            posting=false;
        }

        void Resolve(Call c,bool missedCall){
            if(!posting||!c.current||c.settled)return;
            c.settled=true;
            ref var book=ref city.State.rescueLedger;
            book.resolved++;
            if(missedCall)book.missed++;
            int elapsed=Max(1,CeilToInt(now-c.start));
            int arrival=c.arrival<0?elapsed:Max(1,CeilToInt(c.arrival-c.start));
            int uninsured=0;
            if(c.kind is "Fire" or "Flood"){
                int loss=city.ParisDamage(c.road,c.kind,arrival,missedCall,c.seed,out int lot);
                if(loss>0){
                    int payout=city.ParisInsure(lot,loss);
                    uninsured=loss-payout;
                    book.damaged++;book.loss+=loss;book.paid+=payout;
                    if(payout>0)book.claims++;
                    book.lastLot=lot;book.lastLoss=loss;book.lastPaid=payout;
                }
            }else{
                bool critical=c.cardiac||c.rescue||c.kind=="Crash";
                int id=city.ParisTreat(c.road,c.pediatric,critical,c.aed,elapsed,missedCall,c.seed,out int before,out int after);
                if(id>0){
                    // Count transport delays above the normal scene and travel
                    // allowance as extra minutes of exposure in this game model.
                    int delay=missedCall?elapsed:Max(arrival,elapsed-45);
                    bool fatal=city.ParisMortality(id,before,critical,c.aed,delay,missedCall,c.seed);
                    book.patients++;book.patient=id;book.before=before;book.after=after;book.fatal=fatal;
                    if(fatal)book.fatalities++;
                }
            }
            book.operations+=city.ParisRescueCost(c.kind,missedCall,uninsured);
        }
    }
}
