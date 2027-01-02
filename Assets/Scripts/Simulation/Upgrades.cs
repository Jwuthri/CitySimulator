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
        internal long Works;       // What the builders are paid.
        internal int First,Homes,Posts; // The new flats or posts.
        // Percent of its yearly cost that the new space earns.
        public int Return=>Cost<=0?0:(int)math.clamp(Income*100/Cost,-9999,9999);
        internal bool Pays=>Income>=Cost;

        // Builders borrow at the fixed rate plus this, as in HousingBook.Fund.
        const int BuilderSpread=150;
        // New space wears out over forty years.
        const int Wear=250;
        // Square metres of work space behind one post.
        internal const int PostArea=25;
        // Building a square metre costs more with every level it stands on.
        internal static int FloorCost(int level)=>1000+125*level;
        internal static long Yearly(long works,int rate)=>works*(rate+BuilderSpread+Wear)/10000;

        internal static UpgradeCase Of(int lot,Tile t,in PropertyQuote q,in Operations firm,in ZoneEconomy zone,int demand,int rate,int day){
            var next=t;next.level++;
            if(next.rules.Planned)next.rules.SetHeight(ref next.wings,next.level);
            long metres,income=0;
            var plan=new UpgradeCase();
            if(t.kind==Kind.Homes){
                // ponytail: a shophouse is judged on its homes alone.
                plan.First=(int)Units(lot,t);
                long units=plan.Homes=math.max(0,(int)Units(lot,next)-plan.First);
                metres=units*HousingJob.HomeArea(lot,next);
                // A quarter of the rent goes on running the building.
                income=units*q.Rent*9*zone.Let(demand)/100;
            }else{
                long posts=plan.Posts=math.max(0,Catalog.JobCapacity(next)-Catalog.JobCapacity(t));
                int days=firm.LastMonth.Days+firm.Month.Days;
                metres=posts*PostArea;
                // Without a month's books nobody lends, nor for floors where two
                // firms have failed.
                if(days>=30&&!firm.Bankrupt&&!firm.Barred(next.level,day)){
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
            plan.Works=metres*FloorCost(next.level);
            plan.Income=income;plan.Cost=Yearly(plan.Works,rate);
            return plan;
        }
        internal static long Units(int lot,Tile t){
            int size=HousingJob.UnitSize(lot,t);
            return (Catalog.PhysicalCapacity(t)+size-1)/size;
        }
        // Rebuilding the burnt share of a building costs what a floor does.
        internal static long RepairWorks(int lot,Tile t){
            long metres=t.kind==Kind.Homes?Units(lot,t)*HousingJob.HomeArea(lot,t):(long)Catalog.PhysicalCapacity(t)*PostArea;
            return metres*FloorCost(t.level)*t.condition.damage/100;
        }
        // Nobody may live in a burnt building, so all of its rent depends on the
        // repair. Families who kept their lease come back. The other homes let
        // like new ones.
        internal static UpgradeCase Repair(int lot,Tile t,in PropertyQuote q,int demand,int rate){
            long units=Units(lot,t),let=math.min(units,q.Households+q.ExtraUnits);
            var plan=new UpgradeCase{Works=RepairWorks(lot,t),
                Income=q.Rent*9L*(let*100+(units-let)*math.clamp(50+demand,0,100))/100};
            plan.Cost=Yearly(plan.Works,rate);
            return plan;
        }

        // A burnt firm stays open with fewer posts and weaker shifts. The gain is
        // its average day since the fire with both restored.
        internal static UpgradeCase Repair(int lot,Tile t,in Operations firm,in ZoneEconomy zone,int rate,int day){
            var plan=new UpgradeCase{Works=RepairWorks(lot,t)};
            plan.Cost=Yearly(plan.Works,rate);
            if(!SinceFire(firm,t.condition.fireCall,day,out var books)||firm.Bankrupt||books.Customers==0||books.Staff==0||
               firm.Crew.Hired==0||firm.Kind!=Kind.Offices&&firm.Delivered==0)return plan;
            var whole=t;whole.condition.damage=whole.condition.unsafeSpace=0;
            int held=t.condition.suspended,posts=Catalog.JobCapacity(t),lost=Catalog.JobCapacity(whole)-posts;
            double days=books.Days,sold=books.Customers/days;
            // Orders follow a firm's posts, as in Network.SalesWeight.
            double orders=(books.Customers+books.Missed)/days*(posts+lost+held)/(posts+held);
            int hired=zone.Staffed(lost,firm.Crew.Vacancies+held);
            // Full-strength sales, as in Operations.ServiceLimit.
            double limit=books.ShiftOutput/days*(1+hired*days/books.Staff)*18/100;
            double margin=books.Revenue/(double)books.Customers-(firm.Kind==Kind.Offices?0:firm.GoodsBill/(double)firm.Delivered);
            double gain=(math.min(orders,limit)-sold)*margin-hired*(firm.Payroll/30.0/firm.Crew.Hired)-lost*Operations.Overhead;
            // A firm that would still lose money cannot pay with all of it.
            plan.Income=(long)(360*math.max(0,math.min(gain,gain+books.Profit/days)));
            return plan;
        }
        // A week or more of accounts, all from after the fire. This month's book
        // ends the day before yesterday, and last month's ends before that.
        internal static bool SinceFire(in Operations firm,int fire,int day,out OperatingTotals books){
            int burnt=day-fire-2,open=firm.Month.Days;
            books=open>=UpgradeJob.RepairQuotes?firm.Month:firm.LastMonth;
            return books.Days>=UpgradeJob.RepairQuotes&&(open>=UpgradeJob.RepairQuotes?open:open+books.Days)<=burnt;
        }
    }

    // Bare lots, burnt buildings and owners who would gain from another level bid for
    // the city's builders. The best returns go first, until every crew has work or the
    // banks have lent what they can.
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
        [ReadOnly] public NativeArray<Site> Sites;
        public NativeList<Commission> Started;
        public NativeList<BidWait> Waiting;
        public Builders Builders;
        // Percent of the usual work that lenders will back.
        public int Rate,Appetite,Day;
        public bool Infill;

        // A city has a crew for every four thousand residents. Below that, firms
        // from the region fill in.
        const int Region=48;
        // The owner needs a week for quotes and a loan. Until then only the city
        // can order the repair.
        internal const int RepairQuotes=7;
        internal static int Local(int residents)=>2+residents/4000;
        internal static int Crews(int crews,int appetite)=>(int)(((long)crews*(appetite>0?appetite:100)+99)/100);

        public void Execute(){
            var bids=new NativeList<ulong>(256,Allocator.Temp);
            int residents=0,busy=0,adding=0;
            for(int j=0;j<Counters[4];j++){
                int lot=Buildings[j];
                var t=Map[lot];
                if(!Grid.Zoned(t.kind))continue;
                if(t.level==0){
                    if(Bare(lot,t,out int earns))bids.Add((ulong)(10000-earns)<<32|(uint)lot);
                    continue;
                }
                Operations firm=default;
                if(Catalog.Business(t.kind)||Catalog.Mixed(t)){
                    Reports.TryGetValue(lot,out firm);
                    if(firm.Bankrupt&&firm.ClosedUntil<=Day&&t.condition.notice==0)Relet(lot,ref t,ref firm);
                }
                if(t.mapped)continue;
                if(t.kind==Kind.Homes)residents+=t.people;
                // A company holds this site for another project.
                if(t.condition.notice>0&&t.build==0)continue;
                // A crew stays until its last job is finished.
                // Plans under review keep nobody busy.
                if(t.build>0){if(t.build<=Catalog.Duration(t))busy++;continue;}
                if(t.condition.daysLeft>0||t.level>1&&t.age<Catalog.Duration(t)){busy++;adding++;continue;}
                if(t.condition.damage>0){
                    if(!t.connected||!t.power||!t.water||Day-t.condition.fireCall<RepairQuotes)continue;
                    var fix=t.kind==Kind.Homes?UpgradeCase.Repair(lot,t,Quotes[lot],Demand(lot,t),Rate):
                        UpgradeCase.Repair(lot,t,firm,ZoneOf[lot]==0?default:Economies[ZoneOf[lot]-1],Rate,Day);
                    if(fix.Pays)bids.Add((ulong)(10000-fix.Return)<<32|(uint)lot);
                    continue;
                }
                if(t.level>=t.potential)continue;
                var net=Networks[t.group];
                int demand=Demand(lot,t);
                bool supplied=t.connected&&t.power&&t.water,room=net.Generation>net.PowerLoad&&net.Supply>net.WaterLoad;
                // Today's shifts are not filled yet. Go by yesterday's team.
                if(t.kind!=Kind.Homes)t.people=firm.Crew.Hired;
                var plan=UpgradeCase.Of(lot,t,Quotes[lot],firm,ZoneOf[lot]==0?default:Economies[ZoneOf[lot]-1],demand,Rate,Day);
                if(CitySim.GrowthCheck(t,t.level,supplied,room,demand,plan.Pays)!=Growth.Eligible)continue;
                bids.Add((ulong)(10000-plan.Return)<<32|(uint)lot);
            }
            bids.Sort();
            // Outside firms only come for whole buildings.
            int free=Crews(math.max(Region,Local(residents)),Appetite)-busy,floors=Crews(Local(residents),Appetite)-adding;
            long credit=Builders.Credit;
            Started.Clear();
            Waiting.Clear();
            int lastRepair=-1;
            for(int j=0;j<bids.Length;j++){
                int lot=(int)(uint)bids[j];
                var t=Map[lot];
                if(free<=0){
                    if(t.level==0)Waiting.Add(new BidWait{lot=lot,day=Day,repair=lastRepair});
                    continue;
                }
                var work=Price(lot,t);
                long loan=Builders.Loan(work.Cost);
                if(t.level>0&&floors<=0||credit<(t.kind==Kind.Homes&&t.level==0?1:loan)){
                    if(t.level==0)Waiting.Add(new BidWait{lot=lot,day=Day,credit=true});
                    continue;
                }
                lastRepair=t.condition.damage>0?lot:-1;
                credit-=loan;free--;if(t.level>0)floors--;
                if(t.condition.damage>0){
                    t.condition.work=1;t.condition.daysLeft=Viability.RepairDays(t.condition.damage);
                    Map[lot]=t;Started.Add(work);
                    continue;
                }
                if(t.level==0){
                    if(t.kind!=Kind.Homes&&t.rules.bands!=0)t.income=t.rules.Tier((uint)lot);
                    t.build=Catalog.Duration(t);
                }
                t.level++;t.age=0;
                if(t.rules.Planned&&t.level>1)t.rules.SetHeight(ref t.wings,t.level);
                Map[lot]=t;
                // The book follows new homes from their plans to the last sale.
                if(work.Homes+work.Posts>0)Started.Add(work);
            }
        }

        bool Bare(int lot,in Tile t,out int earns){
            earns=0;
            if(t.build>0)return false;
            int demand=Demand(lot,t);
            Reports.TryGetValue(lot,out var past);
            var offer=Builders.Ask(t,demand,ZoneOf[lot]==0?default:Economies[ZoneOf[lot]-1],Networks[t.group],past,out earns);
            // Nobody starts new homes where the city has frozen rents.
            if(t.kind==Kind.Homes&&Quotes[lot].Frozen)offer=Permit.Costs;
            // The compact fills mature frontage first.
            if(Infill&&t.kind==Kind.Homes)
                earns=earns*DevelopmentJob.FrontagePace(Sites[lot].Retail,t.park,t.traffic,t.pollution)/100;
            return CitySim.CheckPermit(t,t.age,Networks[t.group],demand,Sites[lot].Openings,offer)==Permit.Ready;
        }

        Commission Price(int lot,Tile t){
            // The company that owns the land pays. No new homes or posts come of it.
            if(t.condition.damage>0)return new Commission{Lot=lot,Cost=UpgradeCase.RepairWorks(lot,t)};
            if(t.level>0){
                // Cost, homes and posts do not depend on the books or demand.
                var plan=UpgradeCase.Of(lot,t,Quotes[lot],default,default,0,Rate,Day);
                return new Commission{Lot=lot,First=plan.First,Homes=plan.Homes,Posts=plan.Posts,Cost=plan.Works};
            }
            if(t.kind==Kind.Homes)return new Commission{Lot=lot,
                Cost=(long)math.max(1,Quotes[lot].Units)*math.max(60000,Quotes[lot].Price)*(Builders.WorksShare+Builders.LandShare)/100};
            int posts=CitySim.OpeningSize(t);
            return new Commission{Lot=lot,Posts=posts,Cost=Builders.Works(posts)};
        }

        int Demand(int lot,in Tile t)=>Networks[t.group].DemandFor(t,ZoneOf[lot]==0?ZoneDemand.Even:Shares[ZoneOf[lot]-1]);

        // Two weeks after a failure the premises are offered to a new firm. It
        // wants the demand an expansion needs, and staff and customers within
        // reach. Where two firms in a year have failed, nobody takes as many
        // floors again. Where the last one could not fill half of its posts, the
        // next waits until it would. Meanwhile the building stands empty and declines.
        void Relet(int lot,ref Tile t,ref Operations firm){
            int posts=Catalog.JobCapacity(t);
            bool taken=false;
            var block=firm.Barred(t.level,Day)&&!Viability.Protected(t)?TenantWait.Failures:
                !t.connected?TenantWait.Road:!t.power?TenantWait.Power:!t.water?TenantWait.Water:
                ZoneOf[lot]==0?TenantWait.Access:
                firm.LastLayoffs*2<posts&&Economies[ZoneOf[lot]-1].Staffed(posts,0)*2<posts?TenantWait.Staff:TenantWait.None;
            if(block==TenantWait.None){
                var zone=Economies[ZoneOf[lot]-1];
                taken=zone.CanRelet(firm.Kind,posts,Demand(lot,t));
                block=!zone.Manned(posts)?TenantWait.Staff:firm.Kind==Kind.Shops&&!zone.Visited(posts)?
                    TenantWait.Customers:TenantWait.Demand;
                // Give an independent tenant a month to observe sales.
                // An established branch can rely on its own books sooner.
                if(!taken&&firm.Kind==Kind.Shops&&t.condition.damage==0&&
                   zone.RetailRecovery(posts,Networks[t.group])){
                    block=TenantWait.Sales;
                    taken=Day-firm.FailedDay>=30||
                        firm.Lease>0&&Reports.TryGetValue(firm.Lease-1,out var parent)&&
                        !parent.Bankrupt&&parent.Kind==Kind.Shops&&parent.LastMonth.Profit>0&&
                        parent.Capital>=posts*1700L*CitySim.BranchReserve/100;
                }
            }
            if(taken){
                if(t.declineCause!=Viability.NoTenant)return;
                t.declineCause=0;
            }else{
                t.declineCause=Viability.NoTenant;
                firm.LastRefusal=block;firm.ClosedUntil=Day+7;Reports[lot]=firm;
            }
            Map[lot]=t;
        }
    }

    internal struct BidWait { internal int lot,day,repair;internal bool credit; }

    public sealed partial class CitySim
    {
        NativeList<BidWait> bidWaits;
        internal string LastBid(int id){
            if(bidWaits.IsCreated)for(int i=0;i<bidWaits.Length;i++){
                var w=bidWaits[i];
                if(w.lot!=id)continue;
                string cause=w.credit?"Credit allocated":w.repair>=0?"Last crew took a repair":"All crews assigned";
                return $"Day {w.day} · {cause}";
            }
            return null;
        }
        JobHandle Upgrade(int day,JobHandle after){
            if(!commissions.IsCreated)commissions=new NativeList<Commission>(64,Allocator.Persistent);
            if(!bidWaits.IsCreated)bidWaits=new NativeList<BidWait>(64,Allocator.Persistent);
            return MidnightProbe.Lap(new UpgradeJob{Waiting=bidWaits,Sites=sites,Started=commissions,Builders=Trade,Infill=State.charter.Running,
            Buildings=buildings,Counters=counts,ZoneOf=zoneOf,
            Networks=networks,Shares=shares.AsDeferredJobArray(),Economies=economies.AsDeferredJobArray(),Quotes=propertyQuotes,Reports=reports,Map=map,
            Day=day,Rate=Book.FixedRate,Appetite=State.compact.Housing(State.HousingAppetite,day)}.Schedule(after),"upgrades");
        }

        // The owner's case tomorrow morning for a burnt firm.
        internal UpgradeCase RepairFor(int id,in Operations firm)=>UpgradeCase.Repair(id,Tiles[id],firm,zoneOf[id]==0?default:economies[zoneOf[id]-1],Book.FixedRate,State.Day+1);
        internal UpgradeCase UpgradeFor(int id,int demand){
            reports.TryGetValue(id,out var firm);
            return UpgradeCase.Of(id,Tiles[id],propertyQuotes.IsCreated?propertyQuotes[id]:default,firm,zoneOf[id]==0?default:economies[zoneOf[id]-1],demand,Book.FixedRate,State.Day);
        }
    }
}
