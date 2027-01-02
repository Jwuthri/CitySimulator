using System;
using Unity.Collections;
using Unity.Mathematics;

namespace Haven
{
    public sealed partial class CityState
    {
        // Sparse stable IDs are part of the save shell. Never mutate an array
        // shared with a snapshot that might still be writing in the background.
        public int[] parisPendingDeaths;
    }

    public sealed partial class CitySim
    {
        NativeArray<int> parisDeathIds;

        internal bool ParisFatalPending(int residentId)=>
            State.parisPendingDeaths is {Length:>0} ids&&Array.IndexOf(ids,residentId)>=0;

        // Fictional balance values per 10,000 simulated outcomes. The draw is
        // independent of modifiers so the same incident can be compared fairly.
        static int ParisDeathChance(int healthBefore,bool critical,bool aed,int delay,bool missed){
            int minutes=math.clamp(delay,0,60);
            if(!critical)return math.max(0,minutes-20)+(missed?30:0);
            int chance=12+2*math.clamp(50-math.clamp(healthBefore,0,100),0,50)
                         +6*math.max(0,minutes-5)+(missed?550:0);
            return aed&&!missed&&minutes<=10?chance/3:chance;
        }
        static int ParisDeathDraw(int id,uint seed)=>(int)(math.hash(new uint3((uint)id,seed,0x51f19075u))%10000);

        internal bool ParisMortality(int residentId,int healthBefore,bool critical,bool aed,int delay,bool missed,uint seed){
            if(dayQueued||mobility==null||residentId<=0||ParisDeathDraw(residentId,seed)>=ParisDeathChance(healthBefore,critical,aed,delay,missed)
                ||ParisFatalPending(residentId)||!TryCitizen(residentId,out var c)||c.Id!=residentId)return false;
            int n=State.parisPendingDeaths?.Length??0;
            var next=new int[n+1];
            if(n!=0)Array.Copy(State.parisPendingDeaths,next,n);
            next[n]=residentId;
            State.parisPendingDeaths=next;
            return true;
        }

        // A refresh can rebuild slots between resolution and midnight. The
        // hiring jobs match IDs from the actual advancing census, after moves.
        NativeArray<int> ParisDeathList(bool advance){
            var ids=advance?State.parisPendingDeaths:null;
            int count=ids?.Length??0;
            Fit(ref parisDeathIds,count);
            if(count>0)NativeArray<int>.Copy(ids,parisDeathIds,count);
            return parisDeathIds.GetSubArray(0,count);
        }

        int mortalityProbe,priorMilestones,priorInCare,probeDay;
        internal void CheckParisMortality(Action<bool,string> check){
            check(ParisDeathChance(80,false,false,4,false)==0&&
                  ParisDeathChance(80,true,true,4,false)<ParisDeathChance(80,true,false,4,false)&&
                  ParisDeathChance(80,true,false,4,false)<ParisDeathChance(80,true,false,50,false)&&
                  ParisDeathChance(80,true,false,50,false)<ParisDeathChance(80,true,false,50,true),
                  "Paris rescue response, AED and missed risk");
            mortalityProbe=0;
            foreach(var c in ScheduledRoster){
                if(c.Age<18||c.Age>=65||c.ClinicAddress>0||ParisFatalPending(c.Id))continue;
                mortalityProbe=c.Id;break;
            }
            check(mortalityProbe>0,"Paris mortality resident");
            if(mortalityProbe<=0)return;
            probeDay=State.Day;
            priorMilestones=State.Milestones.Deaths;priorInCare=State.HospitalDeaths;
            uint seed=0;
            while(seed<10000&&(ParisDeathDraw(mortalityProbe,seed)<100||ParisDeathDraw(mortalityProbe,seed)>=850))seed++;
            var prior=State.Copy();
            check(seed<10000&&!ParisMortality(mortalityProbe,80,true,true,3,false,seed)&&
                  ParisMortality(mortalityProbe,80,true,false,60,true,seed),"Paris fatal outcome depends on response");
            check(ParisFatalPending(mortalityProbe)&&!ParisMortality(mortalityProbe,80,true,false,60,true,seed)
                  &&TryCitizen(mortalityProbe,out _)&&State.HospitalDeaths==priorInCare&&
                  (prior.parisPendingDeaths==null||Array.IndexOf(prior.parisPendingDeaths,mortalityProbe)<0),
                  "Paris pending outcome is unique and preserves save snapshot");
        }

        internal void CheckParisMortalityAfterDay(Action<bool,string> check){
            check(mortalityProbe>0&&State.Day>probeDay&&!TryCitizen(mortalityProbe,out _)
                  &&!ParisFatalPending(mortalityProbe),"Paris mortality retires stable ID once at midnight");
            check(State.HospitalDeaths>priorInCare&&State.Milestones.Deaths>priorMilestones,
                  "Paris mortality reaches care and family ledgers");
        }
    }
}
