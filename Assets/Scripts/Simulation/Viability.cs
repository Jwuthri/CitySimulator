using Unity.Mathematics;

namespace Haven
{
    // Days are counted independently. Two different bad fortnights never
    // masquerade as a month of continuous failure. No financial charge here.
    [System.Serializable]
    public struct Viability
    {
        public int fireCall,damage,unsafeSpace,suspended,review,guestBeds;
        public int valueDays, demandDays, goodDays, closed, relief, daysLeft;
        public byte work;
        public byte notice; // A developer holds the building and lets nobody else move in.
        public bool repaired;
        // Months of finish wear since the last repair at this level. Kept
        // independent from the permanent structural repair benefit.
        public byte finishMonths;
        internal int Exposure(int age)=>repaired?math.min(age/30,(int)finishMonths):age/30;
        internal int Weak=>math.max(valueDays,demandDays);
        internal bool Warning=>Weak>=30;
        internal bool Active=>damage>0||Warning||closed>0||daysLeft>0;
        // A cause of decline, after access, power, water and mood.
        public const byte NoTenant=5;
        internal static int RepairDays(int damage)=>14+damage/4;
        internal static int Floor(int level)=>31+12*(level-1);
        internal static bool Protected(in Tile t)=>t.mapped||t.district.historic||t.protectedSite||t.retainShell;
        internal static void Advance(ref Tile t,int demand){
            if(t.build>0||t.level<=0||t.mapped)return;
            var v=t.condition;
            if(v.daysLeft>0){
                if(--v.daysLeft==0){
                    if(v.work==1){v.repaired=true;v.finishMonths=0;v.closed=v.damage=v.unsafeSpace=0;}
                    else if(v.work==2)v.closed/=2;
                    v.work=0;v.relief=90;v.goodDays=v.valueDays=v.demandDays=0;
                }
                t.condition=v;return;
            }
            if(Protected(t)||v.damage>0)return;
            if(v.repaired&&v.finishMonths<255&&t.age>0&&t.age%30==0)v.finishMonths++;
            if(v.relief>0)v.relief--;
            // Outages already feed distress. Freeze the market review and its
            // recovery clock until there is a comparable, serviced day.
            if(!t.connected||!t.water||!t.power||t.mood<22){t.condition=v;return;}
            bool sample=t.age>=30&&v.relief==0;
            v.valueDays=sample&&t.level>1&&t.value<Floor(t.level)?math.min(3650,v.valueDays+1):0;
            int full=Catalog.PhysicalCapacity(t);
            // Low demand by itself is normal in a fully occupied district.
            v.demandDays=sample&&demand<CitySim.DemandFloor&&t.people*10<full*7?math.min(3650,v.demandDays+1):0;
            // Review structural vacancies at the third and fourth month.
            // A job changing hands between reviews must not permanently
            // shrink the employer. Ignore normal turnover below 10%.
            if((v.Weak==90||v.Weak==120)&&t.people*10<=full*9){
                // Withdraw only vacant space from the next letting or hiring
                // round. Existing jobs, families and mortgages keep their slots.
                int limit=v.Weak==120?full/2:full/4;
                v.closed=math.max(0,math.min(full-t.people,limit));
            }
            if(v.closed>0&&v.Weak==0&&sample){
                if(++v.goodDays>=30){v.closed=0;v.goodDays=0;}
            }else v.goodDays=0;
            t.condition=v;
        }
    }
}
