using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    // One neighborhood's economy as builders find it in the morning, after last
    // night's moves and accounts. "Reach" figures count everything on the same
    // street network, less the longer the trip takes, so a new line or a cut
    // road changes them. The rest is inside the zone. Rebuilt before growth
    // from saved state. Nothing here is saved.
    [Serializable]
    public struct ZoneEconomy
    {
        public int ReachJobs, ReachOpenings;   // Posts, and the unfilled ones, for people living here.
        public int ReachSeekers, ReachOrders;  // Job seekers, and spending in residents at par, for firms here.
        public int ReachShops;                 // Shop posts that compete for those orders.
        public int Residents, Homes;           // Homes counts the residents there is room for.
        public int Posts, Openings, Coming, ReachComing;
        public int Strength, Spending;         // As in MarketGroup, averaged over grouped residents.
        public int Wages;                      // Monthly pay per resident.
        public int3 Crews, Profit;             // Private posts and daily profit in shops, industry and offices.
        public int WorkValue;                  // Reachable jobs per resident, 0 to 10, as land value counts them.
        public int Idle;                       // See NoWork.
        public int VacantHomes=>math.max(0,Homes-Residents);

        // What a post, person or purchase is worth this many minutes away, in
        // 256ths. Nothing past two hours, where hiring stops at base pay.
        internal static int Reach(int minutes)=>minutes<=0||minutes>=120?0:(120-minutes)*(120-minutes)*256/14400;
        // Ten points once each resident here has PerResident percent of a post in
        // reach. Nobody can use all of a very large city, so past Metropolis
        // residents the same number of jobs earns the same points.
        internal const int PerResident=20,Metropolis=200000;
        internal static int Work(int jobs,int residents){
            long needed=(long)PerResident*math.clamp(residents,1,Metropolis);
            return (int)math.min(10,(1000L*jobs+needed/2)/needed);
        }
        // Workers for half of these posts, if every workplace in reach filled the
        // same part of its own, and for a shop also the customers.
        internal bool Supports(Kind trade,int posts)=>Manned(posts)&&(trade!=Kind.Shops||Visited(posts));
        // Reusing existing floors need not justify adding new ones. Require
        // evidence of a viable local trade and enough job seekers to staff it.
        internal bool CanRelet(Kind trade,int posts,int demand){
            int k=Sector(trade);
            return Supports(trade,posts)&&(demand>=30||
                (ReachSeekers>=posts&&Crews[k]>0&&Profit[k]>0));
        }
        // Shop receipts draw on the connected market. A replacement tenant
        // can use that demand only where nearby shops earn a margin, local
        // spending covers three quarters of the usual sales test and spare
        // applicants remain after filling every other reachable opening.
        internal bool RetailRecovery(int posts,in Network market){
            if(posts<=0||Crews.x<=0||Profit.x<=0||ReachSeekers-(long)ReachOpenings<posts||!Manned(posts))return false;
            // Network.Shops already includes the empty premises.
            return market.Shops>=posts && OrdersEach*(long)math.floor(market.OrderBase)>=SalesPerPost*(long)market.Shops &&
                4L*OrdersEach*ReachOrders>=3L*SalesPerPost*(ReachShops+posts/2L);
        }
        internal bool Manned(int posts)=>2L*(ReachJobs-ReachOpenings+ReachSeekers)>=(long)ReachJobs+posts;
        internal bool Visited(int posts)=>(long)OrdersEach*ReachOrders>=SalesPerPost*(ReachShops+posts/2L);
        // The part of these posts, in percent, that would find a worker and, in
        // a shop, enough orders, if every firm in reach had the same chance.
        internal int Useful(Kind trade,int posts){
            long part=100L*(ReachJobs-ReachOpenings+ReachSeekers)/math.max(1,ReachJobs+posts);
            if(trade==Kind.Shops)part=math.min(part,100L*OrdersEach*ReachOrders/math.max(1,SalesPerPost*(ReachShops+(long)posts)));
            return (int)math.clamp(part,0,100);
        }
        // Daily orders of a resident, and the sales that pay for one post.
        const int OrdersEach=3,SalesPerPost=6;
        // Of this many more posts, those that would find a worker once every
        // opening in reach, and the firm's own, had the same chance.
        internal int Staffed(int posts,int vacant)=>
            (int)math.clamp((long)ReachSeekers*(vacant+posts)/math.max(1,ReachOpenings+posts)-vacant,0,posts);
        // The chance, in 10,000, that a home here stays empty for want of work. It
        // rises once every post in reach is taken. Nobody new comes when 5% of the
        // workers have none, beyond the few that the outside market employs.
        internal static int NoWork(in ZoneEconomy e,int residents)=>(int)math.clamp(
            200000L*(e.ReachSeekers-e.ReachOpenings)/math.max(1,e.ReachJobs-e.ReachOpenings+e.ReachSeekers)
            -200000L*Network.OutsideJobs/math.max(1,Network.Workers(residents)),0,10000);
        // Percent of new homes that find residents. Below par demand, or where
        // few people move in, the others stand empty.
        internal int Let(int demand)=>50+math.min(demand,50-Idle/200);
        internal static int Sector(Kind kind)=>kind==Kind.Industry?1:kind==Kind.Offices?2:0;
    }

    [BurstCompile(CompileSynchronously=true)]
    internal struct ZoneEconomyJob:IJob
    {
        [ReadOnly] public NativeArray<int> Buildings,Counters,ZoneOf;
        [ReadOnly] public NativeArray<int2> Residences;
        [ReadOnly] public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<Zone> Zones;
        [ReadOnly] public NativeArray<ushort> Skim;
        [ReadOnly] public NativeArray<MarketGroup> Markets;
        [ReadOnly] public NativeHashMap<int,Operations> Reports;
        public NativeList<ZoneEconomy> Economies;

        public void Execute(){
            int n=Zones.Length;
            Economies.Clear();
            Economies.Resize(n,NativeArrayOptions.ClearMemory);
            var strength=new NativeArray<long>(n,Allocator.Temp);
            var orders=new NativeArray<long>(n,Allocator.Temp);
            var wages=new NativeArray<long>(n,Allocator.Temp);
            var grouped=new NativeArray<int>(n,Allocator.Temp);
            var seeking=new NativeArray<int>(n,Allocator.Temp);
            var residents=new NativeHashMap<int,int>(16,Allocator.Temp);
            for(int j=0;j<Counters[4];j++){
                int lot=Buildings[j],zone=ZoneOf[lot]-1;
                if(zone<0)continue;
                var t=Map[lot];
                if(Grid.Zoned(t.kind)&&t.level==0)continue;
                var e=Economies[zone];
                if(t.build>0){
                    // Builders count the posts that others are building already.
                    if(Catalog.Business(t.kind)){
                        int coming=Catalog.JobCapacity(t);
                        e.Posts+=coming;e.Openings+=coming;e.Coming+=coming;e.Crews[ZoneEconomy.Sector(t.kind)]+=coming;
                        Economies[zone]=e;
                    }
                    continue;
                }
                if(t.kind==Kind.Homes){
                    e.Residents+=t.people;e.Homes+=math.max(t.people,Catalog.Capacity(t));
                    seeking[zone]+=math.min(Residences[lot].x,t.people);
                    wages[zone]+=Residences[lot].y;
                }
                bool known=Reports.TryGetValue(lot,out var firm)&&!firm.Cleared;
                if((Catalog.Business(t.kind)||Catalog.Mixed(t)||Catalog.Civic(t))&&!(known&&firm.Bankrupt)){
                    int posts=Catalog.JobCapacity(t);
                    e.Posts+=posts;e.Openings+=math.max(0,posts-Catalog.FilledJobs(t));
                }
                if(known&&!firm.Bankrupt&&(Catalog.Business(t.kind)||Catalog.Mixed(t))){
                    int k=ZoneEconomy.Sector(firm.Kind);
                    // A month of books, so one slow day does not move builders.
                    long days=firm.LastMonth.Days+firm.Month.Days;
                    e.Crews[k]+=Catalog.JobCapacity(t);
                    e.Profit[k]+=(int)(days==0?firm.Today.Profit:((long)firm.LastMonth.Profit+firm.Month.Profit)/days);
                }
                Economies[zone]=e;
            }
            for(int g=0;g<Markets.Length;g++){
                var m=Markets[g];
                int zone=ZoneOf[m.Home]-1;
                if(zone<0||m.First+m.Members>Map[m.Home].people)continue;
                grouped[zone]+=m.Members;
                strength[zone]+=m.Members*m.Strength;
                orders[zone]+=m.Members*m.Spending;
            }
            for(int z=0;z<n;z++){
                var e=Economies[z];
                e.Wages=e.Residents==0?0:(int)(wages[z]/e.Residents);
                e.Strength=grouped[z]==0?50:(int)(strength[z]/grouped[z]);
                e.Spending=grouped[z]==0?100:(int)(orders[z]/grouped[z]);
                Economies[z]=e;
                residents.TryGetValue(Zones[z].Group,out int others);
                residents[Zones[z].Group]=others+e.Residents;
            }
            for(int z=0;z<n;z++){
                long jobs=0,open=0,coming=0,seekers=0,buyers=0,shops=0;
                for(int k=0;k<n;k++){
                    var other=Economies[k];
                    int go=ZoneEconomy.Reach(Skim[z*n+k]),come=ZoneEconomy.Reach(Skim[k*n+z]);
                    jobs+=(long)go*other.Posts;open+=(long)go*other.Openings;coming+=(long)go*other.Coming;
                    seekers+=(long)come*seeking[k];
                    buyers+=(long)come*other.Residents*other.Spending;
                    shops+=(long)come*other.Crews.x;
                }
                var e=Economies[z];
                e.ReachJobs=(int)(jobs>>8);e.ReachOpenings=(int)(open>>8);e.ReachComing=(int)(coming>>8);
                e.ReachSeekers=(int)(seekers>>8);e.ReachOrders=(int)(buyers/25600);e.ReachShops=(int)(shops>>8);
                e.WorkValue=ZoneEconomy.Work(e.ReachJobs,residents[Zones[z].Group]);
                e.Idle=ZoneEconomy.NoWork(e,residents[Zones[z].Group]);
                Economies[z]=e;
            }
        }
    }

    public sealed partial class CitySim
    {
        NativeList<ZoneEconomy> economies;
        NativeArray<int2> homeEconomy;
        bool zonesPlanned;
        internal ZoneEconomy EconomyAt(int zone)=>economies[zone];

        // Zones, trips and their economies, between the street networks and
        // the builders. Hiring uses the same zones and trips later in the day.
        JobHandle PlanGrowth(JobHandle network,bool advance,bool background){
            if(!economies.IsCreated){
                economies=new NativeList<ZoneEconomy>(1024,Allocator.Persistent);
                homeEconomy=new NativeArray<int2>(map.Length,Allocator.Persistent);
            }
            if(!advance&&!background){network.Complete();if(opening)HoldDay();BuildInterchanges();}
            network=MidnightProbe.Lap(network,"network");
            var zoning=MidnightProbe.Lap(PlanZones(advance,network),"zones");
            zonesPlanned=true;
            return SplitDemand(MidnightProbe.Lap(ScheduleEconomy(zoning),"zoneEconomy"));
        }
        JobHandle ScheduleEconomy(JobHandle after)=>
            new ZoneEconomyJob{Buildings=buildings,Counters=counts,ZoneOf=zoneOf,Map=map,
                Zones=zones.AsDeferredJobArray(),Skim=skim.AsDeferredJobArray(),Residences=homeEconomy,
                Markets=markets.AsDeferredJobArray(),Reports=reports,Economies=economies}.Schedule(after);
    }
}
