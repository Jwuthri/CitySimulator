using System.Threading;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    public partial struct Citizen
    {
        // Days of work in the current trade. Four days of school count as one.
        internal int Merit=>Career.Practice+Career.SchoolDays/4;
        // A year of merit for middle pay, three for high pay.
        internal bool Promotable=>Work>=0&&Age>=18&&Age<65&&!Career.PlayerContract&&
            (Career.Level==1&&Merit>=360||Career.Level==2&&Merit>=1080);
    }

    public sealed partial class CitySim
    {
        // Better-paid posts out of a hundred: middle pay or above, then high pay.
        internal static int2 PayLadder(Kind kind)=>
            kind==Kind.Shops||kind==Kind.Industry?new int2(60,30):new int2(80,45);

        NativeArray<int> promotionStaff;
        NativeArray<long> promotionBest;

        [BurstCompile(CompileSynchronously=true)]
        struct ResetPromotions:IJobParallelFor
        {
            [WriteOnly] public NativeArray<int> Staff;
            [WriteOnly] public NativeArray<long> Best;
            public void Execute(int i){Staff[i]=0;Best[i]=0;}
        }

        // Each week a firm may fill one middle and one high post from its own
        // staff. The post must be free and the firm must earn the extra pay.
        System.Collections.Generic.IEnumerator<JobHandle> Promote(bool streamed){
            // The map size is fixed for the lifetime of this city. Reuse the
            // two ranks per lot, clearing both on workers before the scan.
            if(!promotionStaff.IsCreated)
                promotionStaff=new NativeArray<int>(map.Length*2,Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
            if(!promotionBest.IsCreated)
                promotionBest=new NativeArray<long>(map.Length*2,Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
            var staff=promotionStaff;
            var best=promotionBest;
            var reset=new ResetPromotions{Staff=staff,Best=best}.Schedule(staff.Length,4096);
            var scan=new CareerJob{People=residents,Staff=staff,Best=best}.Schedule(living,4096,reset);
            try{
                if(streamed){
                    JobHandle.ScheduleBatchedJobs();
                    yield return scan;
                }
            }finally{scan.Complete();}
            var budget=new ReviewBudget(streamed);
            for(int i=0;i<BuildingCount;i++){
                if(budget.Due()){yield return default;budget.Restart();}
                int id=BuildingId(i);
                if(best[id*2]==0&&best[id*2+1]==0||!reports.TryGetValue(id,out var r)||r.Bankrupt||r.ManualTerms)continue;
                var ladder=PayLadder(r.Kind);
                // Last day's profit, after the raises agreed below.
                long margin=Catalog.Business(r.Kind)?r.Today.Profit:long.MaxValue;
                for(int step=1;step>=0;step--){
                    long pick=best[id*2+step];
                    if(pick==0||(staff[id*2+step]+1)*100L>(long)r.Crew.Hired*ladder[step])continue;
                    int at=(int)~(uint)pick;
                    var c=residents[at];
                    int before=c.Salary;
                    c.IncomeTier=c.Career.Level+1;
                    int cost=(c.Salary-before+29)/30;
                    if(cost>margin)continue;
                    margin-=cost;
                    // The next census plans the day again and pays the new wage.
                    c=residents[at];c.Career.Level++;residents[at]=c;
                }
            }
        }

        // Counts each firm's better-paid staff and finds its best candidate
        // for either step. Sums and maxima do not depend on thread order.
        [BurstCompile(CompileSynchronously=true)]
        struct CareerJob:IJobParallelFor
        {
            [ReadOnly] public NativeArray<Citizen> People;
            [NativeDisableParallelForRestriction] public NativeArray<int> Staff;
            [NativeDisableParallelForRestriction] public NativeArray<long> Best;
            public void Execute(int i){
                ref readonly var c=ref People.AsReadOnlySpan()[i];
                if(c.Work<0)return;
                var staff=Staff.AsSpan();
                if(c.IncomeTier>1)Interlocked.Increment(ref staff[c.Work*2]);
                if(c.IncomeTier>2)Interlocked.Increment(ref staff[c.Work*2+1]);
                if(!c.Promotable)return;
                // Most merit first, then the earlier resident.
                long key=(long)c.Merit<<32|~(uint)i;
                ref long slot=ref Best.AsSpan()[c.Work*2+c.Career.Level-1];
                long seen=Interlocked.Read(ref slot);
                while(key>seen){
                    long was=Interlocked.CompareExchange(ref slot,key,seen);
                    if(was==seen)break;
                    seen=was;
                }
            }
        }
    }
}
