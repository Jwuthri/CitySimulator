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

        internal static UpgradeCase Of(int lot,Tile t,in PropertyQuote q,in Operations firm,in ZoneEconomy zone,int demand,int rate){
            var next=t;next.level++;
            if(next.rules.Planned)next.rules.SetHeight(ref next.wings,next.level);
            long metres,income=0;
            if(t.kind==Kind.Homes){
                // ponytail: a shophouse is judged on its homes alone.
                int Units(Tile b)=>(Catalog.PhysicalCapacity(b)+HousingJob.UnitSize(lot,b)-1)/HousingJob.UnitSize(lot,b);
                long units=math.max(0,Units(next)-Units(t));
                metres=units*HousingJob.HomeArea(lot,next);
                // A quarter of the rent goes on running the building. Below par
                // demand the new homes stand partly empty.
                income=units*q.Rent*9*math.min(100,50+demand)/100;
            }else{
                long posts=math.max(0,Catalog.JobCapacity(next)-Catalog.JobCapacity(t));
                int days=firm.LastMonth.Days+firm.Month.Days;
                metres=posts*PostArea;
                // Without a month's books nobody lends.
                if(days>=30&&!firm.Bankrupt){
                    double profit=(firm.LastMonth.Profit+firm.Month.Profit)/(double)days/math.max(1,Catalog.JobCapacity(t));
                    // Only posts that find a worker and orders bring anything in.
                    // The firm's own empty posts are filled first, and take the
                    // first of the orders it turns away now.
                    int vacant=firm.Crew.Vacancies+t.condition.suspended;
                    double missed=(firm.LastMonth.Missed+firm.Month.Missed)/(double)days;
                    double sold=firm.ServiceLimit==0?0:missed*firm.Crew.Hired/firm.ServiceLimit-vacant;
                    double useful=math.min(zone.Staffed((int)posts,vacant),math.max(0,sold));
                    // Firms pay their usual overhead for the space. The best earners
                    // outbid the rest with a twentieth of their profit, and a firm
                    // that loses money cannot pay in full.
                    income=(long)(useful*360*math.max(0,Operations.Overhead+(profit<0?profit:profit/20)));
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
        [ReadOnly] public NativeArray<ZoneEconomy> Economies;
        [ReadOnly] public NativeArray<PropertyQuote> Quotes;
        public NativeHashMap<int,Operations> Reports;
        public NativeArray<Tile> Map;
        // Percent of the usual work that lenders will back.
        public int Rate,Appetite,Day;

        internal static int Crews(int residents,int appetite)=>(int)((2L+residents/4000)*(appetite>0?appetite:100)+99)/100;

        public void Execute(){
            var bids=new NativeList<ulong>(256,Allocator.Temp);
            int residents=0,busy=0;
            for(int j=0;j<Counters[4];j++){
                int lot=Buildings[j];
                var t=Map[lot];
                if(!Grid.Zoned(t.kind)||t.level==0)continue;
                Operations firm=default;
                if(Catalog.Business(t.kind)||Catalog.Mixed(t)){
                    Reports.TryGetValue(lot,out firm);
                    if(firm.Bankrupt&&firm.ClosedUntil<=Day)Relet(lot,ref t,ref firm);
                }
                if(t.mapped)continue;
                if(t.kind==Kind.Homes)residents+=t.people;
                // A crew stays until its last job is finished.
                if(t.build>0||t.level>1&&t.age<Catalog.Duration(t)){busy++;continue;}
                if(t.level>=t.potential)continue;
                var net=Networks[t.group];
                int demand=Demand(lot,t);
                bool supplied=t.connected&&t.power&&t.water,room=net.Generation>net.PowerLoad&&net.Supply>net.WaterLoad;
                // Today's shifts are not filled yet. Go by yesterday's team.
                if(t.kind!=Kind.Homes)t.people=firm.Crew.Hired;
                var plan=UpgradeCase.Of(lot,t,Quotes[lot],firm,ZoneOf[lot]==0?default:Economies[ZoneOf[lot]-1],demand,Rate);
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

        int Demand(int lot,in Tile t)=>Networks[t.group].DemandFor(t,ZoneOf[lot]==0?ZoneDemand.Even:Shares[ZoneOf[lot]-1]);

        // Two weeks after a failure the premises are offered to a new firm. It
        // wants the demand an expansion needs, and staff and customers within
        // reach. Where two firms in a year have failed, nobody takes as many
        // floors again. Meanwhile the building stands empty and declines.
        void Relet(int lot,ref Tile t,ref Operations firm){
            bool taken=(!firm.FailedAgain||firm.FailedLevel!=t.level||Viability.Protected(t))&&
                t.connected&&t.power&&t.water&&ZoneOf[lot]!=0&&Demand(lot,t)>=30&&
                Economies[ZoneOf[lot]-1].Supports(firm.Kind,Catalog.JobCapacity(t));
            if(taken){
                if(t.declineCause!=Viability.NoTenant)return;
                t.declineCause=0;
            }else{
                t.declineCause=Viability.NoTenant;
                firm.ClosedUntil=Day+7;Reports[lot]=firm;
            }
            Map[lot]=t;
        }
    }

    public sealed partial class CitySim
    {
        JobHandle Upgrade(int day,JobHandle after)=>MidnightProbe.Lap(new UpgradeJob{Buildings=buildings,Counters=counts,ZoneOf=zoneOf,
            Networks=networks,Shares=shares.AsDeferredJobArray(),Economies=economies.AsDeferredJobArray(),Quotes=propertyQuotes,Reports=reports,Map=map,
            Day=day,Rate=Book.FixedRate,Appetite=State.HousingAppetite}.Schedule(after),"upgrades");

        internal UpgradeCase UpgradeFor(int id,int demand){
            reports.TryGetValue(id,out var firm);
            return UpgradeCase.Of(id,Tiles[id],propertyQuotes.IsCreated?propertyQuotes[id]:default,firm,zoneOf[id]==0?default:economies[zoneOf[id]-1],demand,Book.FixedRate);
        }
    }
}
