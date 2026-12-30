using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    // What one more level on a building would earn and cost its owner each
    // year. Rents, company books, loan rates and wear are the city's own.
    public struct UpgradeCase
    {
        public long Income,Cost;
        // Percent of its yearly cost that the new space earns.
        public int Return=>Cost<=0?0:(int)math.clamp(Income*100/Cost,-9999,9999);
        internal bool Pays=>Income>=Cost;

        // Builders borrow at the fixed rate plus this, as in HousingBook.Fund.
        const int BuilderSpread=150;
        // New space wears out over forty years.
        const int Wear=250;
        // Square metres of work space behind one post.
        const int PostArea=25;
        // Building a square metre costs more with every level it stands on.
        internal static int FloorCost(int level)=>1000+125*level;

        internal static UpgradeCase Of(int lot,Tile t,in PropertyQuote q,in Operations firm,int demand,int rate){
            var next=t;next.level++;
            if(next.rules.Planned)next.rules.SetHeight(ref next.wings,next.level);
            // Below par demand the new space stands partly empty.
            int let=math.min(100,50+demand);
            long metres,income=0;
            if(t.kind==Kind.Homes){
                // ponytail: a shophouse is judged on its homes alone.
                int Units(Tile b)=>(Catalog.PhysicalCapacity(b)+HousingJob.UnitSize(lot,b)-1)/HousingJob.UnitSize(lot,b);
                long units=math.max(0,Units(next)-Units(t));
                metres=units*HousingJob.HomeArea(lot,next);
                // A quarter of the rent goes on running the building.
                income=units*q.Rent*9*let/100;
            }else{
                long posts=math.max(0,Catalog.JobCapacity(next)-Catalog.JobCapacity(t));
                int days=firm.LastMonth.Days+firm.Month.Days;
                metres=posts*PostArea;
                // Without a month's books nobody lends.
                if(days>=30&&!firm.Bankrupt){
                    double profit=(firm.LastMonth.Profit+firm.Month.Profit)/(double)days/math.max(1,Catalog.JobCapacity(t));
                    // Firms pay their usual overhead for the space. The best earners
                    // outbid the rest with a twentieth of their profit, and a firm
                    // that loses money cannot pay in full.
                    income=(long)(posts*360*math.max(0,Operations.Overhead+(profit<0?profit:profit/20))*let/100);
                }
            }
            return new UpgradeCase{Income=income,Cost=metres*FloorCost(next.level)*(rate+BuilderSpread+Wear)/10000};
        }
    }

    // Owners who would gain from another level bid for the city's builders.
    // The best returns go first, until every crew has work.
    [BurstCompile(CompileSynchronously=true)]
    internal struct UpgradeJob:IJob
    {
        [ReadOnly] public NativeArray<int> Buildings,Counters,ZoneOf;
        [ReadOnly] public NativeArray<Network> Networks;
        [ReadOnly] public NativeArray<ZoneDemand> Shares;
        [ReadOnly] public NativeArray<PropertyQuote> Quotes;
        [ReadOnly] public NativeHashMap<int,Operations> Reports;
        public NativeArray<Tile> Map;
        // Percent of the usual work that lenders will back.
        public int Rate,Appetite;

        internal static int Crews(int residents,int appetite)=>(int)((2L+residents/4000)*(appetite>0?appetite:100)+99)/100;

        public void Execute(){
            var bids=new NativeList<ulong>(256,Allocator.Temp);
            int residents=0,busy=0;
            for(int j=0;j<Counters[4];j++){
                int lot=Buildings[j];
                var t=Map[lot];
                if(!Grid.Zoned(t.kind)||t.mapped||t.level==0)continue;
                if(t.kind==Kind.Homes)residents+=t.people;
                // A crew stays until its last job is finished.
                if(t.build>0||t.level>1&&t.age<Catalog.Duration(t)){busy++;continue;}
                if(t.level>=t.potential)continue;
                var net=Networks[t.group];
                int demand=net.DemandFor(t,ZoneOf[lot]==0?ZoneDemand.Even:Shares[ZoneOf[lot]-1]);
                bool supplied=t.connected&&t.power&&t.water,room=net.Generation>net.PowerLoad&&net.Supply>net.WaterLoad;
                Reports.TryGetValue(lot,out var firm);
                // Today's shifts are not filled yet. Go by yesterday's team.
                if(t.kind!=Kind.Homes)t.people=firm.Crew.Hired;
                var plan=UpgradeCase.Of(lot,t,Quotes[lot],firm,demand,Rate);
                if(CitySim.GrowthCheck(t,t.level,supplied,room,demand,plan.Pays)!=Growth.Eligible)continue;
                bids.Add((ulong)(10000-plan.Return)<<32|(uint)lot);
            }
            bids.Sort();
            int free=math.min(bids.Length,Crews(residents,Appetite)-busy);
            for(int j=0;j<free;j++){
                int lot=(int)(uint)bids[j];
                var t=Map[lot];
                t.level++;t.age=0;
                if(t.rules.Planned)t.rules.SetHeight(ref t.wings,t.level);
                Map[lot]=t;
            }
        }
    }

    public sealed partial class CitySim
    {
        JobHandle Upgrade(JobHandle after)=>MidnightProbe.Lap(new UpgradeJob{Buildings=buildings,Counters=counts,ZoneOf=zoneOf,
            Networks=networks,Shares=shares.AsDeferredJobArray(),Quotes=propertyQuotes,Reports=reports,Map=map,
            Rate=Book.FixedRate,Appetite=State.HousingAppetite}.Schedule(after),"upgrades");

        internal UpgradeCase UpgradeFor(int id,int demand){
            reports.TryGetValue(id,out var firm);
            return UpgradeCase.Of(id,Tiles[id],propertyQuotes.IsCreated?propertyQuotes[id]:default,firm,demand,Book.FixedRate);
        }
    }
}
