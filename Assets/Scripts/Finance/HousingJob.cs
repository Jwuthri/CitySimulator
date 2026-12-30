using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    // Accounts use the same sorted addresses and stable slots as EmploymentJob.
    // A pair of native buffers lets the merge retain capital across migration
    // without a dictionary lookup or an allocation for every household.
    [BurstCompile(CompileSynchronously = true)]
    internal struct HousingJob : IJob
    {
        [ReadOnly] public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<Site> Sites;
        [ReadOnly] public NativeArray<Citizen> People;
        [ReadOnly] public NativeArray<int> Active, Stops;
        [ReadOnly] public NativeArray<ulong> RailAccess;
        [ReadOnly] public NativeArray<Household> Previous;
        public NativeArray<Household> Next;
        [ReadOnly] public NativeHashSet<long> Promised;
        // Accounts that end today. Their homes, loans and deposits still exist.
        public NativeList<Household> Closed;
        public NativeList<int> Arrived;
        [WriteOnly] public NativeArray<MarketReport> Totals;
        public NativeArray<PropertyQuote> Properties;
        public int Count, PreviousCount, Demand, Vacancy;
        public TaxBands Rates;
        public bool Settle, HousingAid, Edit, Restored, Pass;
        public int Tariffs;
        public int Premium,Day,FixedRate,EvictAfter,RentCap;
        public int LeaseWard,CenterX,CenterZ,MapSide;
        internal bool TryWardLease(ref Household h,int asking){
            if(!h.Homeless||LeaseWard==0||MapSide<=0||h.Unit<=0||asking<2)return false;
            int ward=(h.Home%MapSide>=CenterX?1:0)+(h.Home/MapSide>=CenterZ?2:0);
            int shared=asking*2/3;
            if(ward+1!=LeaseWard||!CanLease(h,shared,HousingAid))return false;
            h.Savings-=shared;h.Paid+=shared;
            h.AgreedRent=h.Rent=shared;h.MonthsLeft=12;h.Tenure=0;
            return true;
        }

        internal static int UnitSize(int home,Tile tile)=>tile.design==1 ? math.max(4,3+tile.level) : 2+(home%5<3?1:0);

        public void Execute()
        {
            MarketReport report = default;
            int cursor = 0;
            var taken=new NativeArray<ulong>(Flat.Room/64,Allocator.Temp);
            long price = 0, prior = 0, rent = 0, gross = 0, balance = 0;
            long savings = 0, equity = 0, burden = 0, possibleAid = 0;
            if(Edit && !Restored)
                for (int i=0; i<Map.Length; i++)
                    if (Map[i].kind != Kind.Homes && Properties[i].Anchor!=0) Properties[i]=default;

            for(int j=0;j<Count;j++)
            {
                int home=Active[j];
                var tile=Map[home];
                if(tile.kind!=Kind.Homes)continue;
                var q=Properties[home];
                // A larger house site can hold multiple households. Enlarging
                // the site must not merge existing accounts into a single family.
                int slots=UnitSize(home,tile);
                int form=tile.design*8+tile.income;
                if(Edit || Settle || q.Anchor<=0 || q.Form!=form)
                    Revalue(home,tile,form,ref q);
                var open=tile.build==0 && tile.level>0;
                var estimate=tile;
                if(tile.level<=0)estimate.level=1;
                // A surveyed building can house more people than its procedural
                // counterpart. Include those occupied units in the price index.
                int capacity=math.max(Catalog.Capacity(estimate),tile.people);
                q.Units=(capacity+slots-1)/slots;
                q.Start=report.Households;
                q.ExtraUnits=q.Stress=q.Households=q.Displaced=0;
                if(!open)
                {
                    Properties[home]=q;
                    continue;
                }
                if(q.Gentrifying)report.GentrifyingLots++;
                report.Units+=q.Units;
                price+=(long)q.Price*q.Units;
                prior+=(long)q.Prior*q.Units;
                rent+=(long)q.Rent*q.Units;
                int at=Sites[home].Start;
                while(cursor<PreviousCount && Previous[cursor].Home<home)Closed.Add(Previous[cursor++]);
                for(int first=0,n; first<tile.people; first+=n)
                {
                    int fixedSize=cursor<PreviousCount&&Previous[cursor].Home==home&&Previous[cursor].FirstSlot==first?
                        Previous[cursor].FixedMembers:0;
                    n=math.min(fixedSize>0?fixedSize:slots,tile.people-first);
                    var h=new Household {
                        Home=home, FirstSlot=first, Members=n, Price=q.Price, Rent=q.Rent,
                        Lead=People[at+first].Id, Second=n>1?People[at+first+1].Id:0
                    };
                    // A household can outlive its original first member. Require
                    // continuity of a second occupant before passing on the deed.
                    bool retained=false;
                    if(cursor<PreviousCount && Previous[cursor].Home==home)
                    {
                        var account=Previous[cursor++];
                        if(account.FirstSlot==first && (account.Lead==h.Lead || h.Second>0 && h.Second==account.Second))
                        {
                            Retain(ref h,account);
                            retained=true;
                        }
                        else Closed.Add(account);
                    }
                    if(!retained){h.Event=HousingEvent.Arrived;Arrived.Add(report.Households);}
                    Next[report.Households++]=h;
                    q.Households++;
                }
                Flat.Assign(Next.AsSpan().Slice(q.Start,q.Households),q.Units,-1L-home,taken.AsSpan(),Promised);
                for(int u=q.Start;u<q.Start+q.Households;u++)
                {
                    var h=Next[u];
                    int first=h.FirstSlot,n=h.Members;
                    bool retained=h.Event!=HousingEvent.Arrived;
                    // A new earner joining the household isn't a raise for prior members.
                    uint members=2166136261u;
                    for(int k=0;k<n;k++)members=unchecked((members^(uint)People[at+first+k].Id)*16777619u);
                    if(h.Trend.members!=members)h.Trend=new EarningsHistory{members=members};
                    int adults=Budget(at+first,ref h);
                    int aid=PriceAccount(-1L-home,tile,adults,ref h,q,retained);
                    if(Settle)h.Trend.Settle(h.Earnings,h.Savings);
                    if(h.Insecure)report.Insecure++;
                    if(h.Homeless){report.Homeless++;q.Displaced++;}
                    if(h.AgreedRent>0&&h.AgreedRent<q.Rent)report.Negotiated++;
                    possibleAid+=aid;
                    if(aid>0) report.Assisted++;
                    if(h.Burden>30)report.Burdened++;
                    if(h.Owner)report.Owners++;
                    gross+=h.Income;
                    balance+=h.Balance;
                    savings+=h.Savings;
                    equity+=h.Equity;
                    burden+=h.Burden;
                    q.Stress+=h.Stress;
                    q.ExtraUnits+=h.ExtraUnits;
                    Next[u]=h;
                }
                // CivicLedger combines this with the health/work component
                // after all readers of the day's routines finish.
                q.Stress/=math.max(1,q.Households);
                Properties[home]=q;
            }
            while(cursor<PreviousCount)Closed.Add(Previous[cursor++]);
            int units=math.max(1,report.Units),occupied=math.max(1,report.Households);
            report.Renters=report.Households-report.Owners-report.Homeless;
            report.AveragePrice=(int)(price/units);
            report.AverageRent=(int)(rent/units);
            report.Change=PercentChange(price,prior);
            report.AverageIncome=(int)(gross/occupied);
            report.AverageSavings=(int)(savings/occupied);
            report.AverageBalance=(int)(balance/occupied);
            report.AverageEquity=(int)(equity/math.max(1,report.Owners));
            report.AverageBurden=(int)(burden/occupied);
            report.AidCost=(int)((possibleAid+249)/250);
            report.AidPaid=HousingAid?report.AidCost:0;
            Totals[0]=report;
        }

        internal void Retain(ref Household h,Household account)
        {
            if(h.Home==account.Home&&h.Lead==account.Lead&&h.Second==account.Second)
                h.Trend=account.Trend;
            h.FixedMembers=account.FixedMembers;h.ExtraUnits=account.ExtraUnits;
            h.Id=account.Id;
            h.Savings=account.Savings;
            h.Debt=account.Debt;
            h.Arrears=account.Arrears;
            h.Tenure=account.Tenure;
            h.Mortgage=account.Mortgage;
            h.Missed=account.Missed;
            h.AgreedRent=account.AgreedRent;
            h.MonthsLeft=account.MonthsLeft;
            h.Unit=account.Unit;h.Loan=account.Loan;h.Renewed=account.Renewed;h.Credit=account.Credit;
            h.Deposit=account.Deposit;h.Escrow=account.Escrow;
            h.PriorAssets=Settle?account.NetAssets:account.PriorAssets;
            h.AssetHistory=Settle?(byte)1:account.AssetHistory;
        }

        internal int PriceAccount(long address,Tile tile,int adults,ref Household h,PropertyQuote q,bool retained)
        {
            // Every flat has its own floor, aspect and wear around the
            // building's average appraisal.
            int width=1+h.ExtraUnits,quality=h.Unit>0?Flat.Quality(Flat.Key(address,h.Unit-1),h.Renewed,Day):0;
            h.Price=q.Price=Flat.Worth(q.Price*width,quality);
            h.Rent=q.Rent=Flat.Worth(q.Rent*width,quality);
            if(h.Unit>0)h.Essentials+=(Flat.Energy(Flat.Key(address,h.Unit-1),h.Renewed,Day)-Flat.TypicalEnergy)*width;
            if(!retained)MoveIn(tile,adults,ref h);
            else if(h.Tenure==0&&h.AgreedRent==0){
                // Tenants in old saves receive contracts ending in different months.
                h.AgreedRent=q.Rent;h.MonthsLeft=(byte)(1+math.hash(new uint2((uint)h.Id,911u))%12);
            }
            if(h.Credit==0)h.Credit=(byte)(58+math.hash(new uint2((uint)h.Id,337u))%28);
            if(h.Tenure==0)h.Rent=h.AgreedRent;
            int aid=HousingCosts(ref h);
            if(Settle && retained)
            {
                int rent=h.Rent;
                bool owner=h.Owner;
                // Bill the expiring contract once. Publish the upcoming
                // month at its new terms so reopening a save agrees.
                bool changed=SettleAccount(ref h,q.Rent,HousingAid,owner?6:math.max(3,EvictAfter));
                // District staff broker the existing shared lease, only
                // after the ordinary lease attempt and arrears settlement.
                if(!changed&&LeaseWard!=0&&address<0)changed=TryWardLease(ref h,q.Rent);
                h.Credit=(byte)(h.Event==HousingEvent.Foreclosed||h.Event==HousingEvent.Evicted?20:
                    h.Missed>0?math.max(20,h.Credit-12):math.min(99,h.Credit+1));
                if(h.Tenure==0&&h.AgreedRent==0){Renew(ref h,owner?q.Rent:rent,q.Rent);changed=true;}
                if(h.Owner&&h.Missed==3&&h.Debt>0&&!Loan.Restructured(h.Loan))changed|=Restructure(ref h);
                if(changed)aid=HousingCosts(ref h);
            }
            h.Stress=Strain(h);
            return aid;
        }
        static int Strain(in Household h)=>h.Homeless?100:math.clamp(math.max(0,h.Burden-30) + (h.Balance<0?18:0) +
            (h.Savings<h.Housing?12:0) + (h.Arrears>0?24:0),0,100);
        internal int Reassess(ref Household h){int aid=HousingCosts(ref h);h.Stress=Strain(h);return aid;}

        // A landlord trades part of an increase for a reliable tenant. The
        // rent cap, when the city sets one, binds sitting tenants only.
        void Renew(ref Household h,int old,int asking){
            int rent=asking;
            if(rent>old&&RentCap>0)rent=math.min(rent,old+(int)((long)old*RentCap/100));
            if(rent>old&&h.Arrears==0&&rent*100L>h.NetIncome*45L)rent=(rent+old)/2;
            h.AgreedRent=h.Rent=rent;h.MonthsLeft=12;
            if(h.Event==HousingEvent.None)h.Event=HousingEvent.Renewed;
        }
        // The lender adds overdue bills to the loan once and spreads it over
        // thirty years, if that lowers the payment.
        static bool Restructure(ref Household h){
            int debt=h.Debt+h.Arrears,loan=(Loan.Restructure(h.Loan)&~(63<<17))|30<<17;
            if(h.Loan==0)loan|=Loan.Legacy;
            int payment=Loan.Payment(debt,loan);
            if(payment>=h.Mortgage||debt>h.Price*11L/10)return false;
            h.Cleared=h.Arrears;
            h.Debt=debt;h.Arrears=0;h.Loan=loan;h.Mortgage=payment;
            h.Event=HousingEvent.Restructured;
            return true;
        }

        internal static int PercentChange(long current,long prior)
        {
            if(prior<=0)return 0;
            long delta=current-prior;
            return (int)((delta*100+(delta<0?-prior/2:prior/2))/prior);
        }

        // Price each dwelling in a fictional market, independent of construction
        // fees. Supply and demand set the market. Location and floor area set
        // the individual appraisal. Local improvements partially capitalize
        // immediately, while the rest settles at a bounded rate each month.
        void Revalue(int home,Tile tile,int form,ref PropertyQuote q)
        {
            var site=Sites[home];
            bool bus=false;
            for(int b=0;b<8;b++)if(Stops[home*8+b]>0){bus=true;break;}
            Appraise(home,tile,form,ref q,site.WorkDistance,site.Coast,bus,RailAccess[home]);
        }

        internal void Appraise(int home,Tile tile,int form,ref PropertyQuote q,int workDistance,int coast,bool bus,ulong rail)
        {
            uint seed=math.hash(new uint2((uint)home,37591));
            int grade=tile.income==0?2:tile.income;
            int area=tile.design==1?117:tile.design==3?90:tile.design==4?68:
                tile.design==0&&tile.level<=1?102:73;
            q.Area=area+(int)(seed%17)-8+(grade-2)*(tile.design==1?25:15);
            if(Restored && q.Anchor>0 && q.Form==form){
                if(q.OpeningRent<=0)q.OpeningRent=q.Rent;
                q.RentGrowth=PercentChange(q.Rent,q.OpeningRent);
                q.Change=PercentChange(q.Price,q.Prior);
                return;
            }
            int jobs=math.max(0,24-workDistance);
            int unitCost=1360+tile.value*27+jobs*11+coast*28+(bus?115:0)
                +(tile.metroMask!=0 || (rail & 0xffffffffUL)!=0?270:0)
                +((rail >> 32)!=0?120:0)+(tile.park?110:0)+(tile.education?125:0)
                -(tile.connected?0:460)-(tile.power?0:260)-(tile.water?0:265)
                -tile.pollution*6-tile.traffic*3;
            int quality=100+(grade-2)*14+(tile.design==3?8:0);
            // Dear credit lowers what buyers can pay. Rents hold up, because
            // more families stay tenants, so the yield rises instead.
            int credit=FixedRate>0?FixedRate-Loan.Legacy:0;
            // The citywide index already includes vacancy and lending costs.
            // Pass a quarter through to individual appraisals so the same
            // downturn cannot pin every credit tier at the monthly limit.
            int pressure=math.clamp(100+(Demand-50)/3+(9-Vacancy)/2+q.MarketPressure-credit/25+Premium/4,55,165);
            int target=(int)((long)q.Area*math.clamp(unitCost,700,7900)*quality*pressure/10000);
            target=math.clamp(target/100*100,45000,1800000);
            if(q.Anchor<=0 || q.Form!=form)
            {
                q.Anchor=q.Prior=q.Price=q.Baseline=target;
                q.Form=form;
                q.OpeningRent=0;
            }
            else if(Settle)
            {
                q.Prior=q.Anchor;
                int cap=math.max(1000,q.Anchor/40);
                q.Anchor+=math.clamp((target-q.Anchor)/5,-cap,cap);
                q.Baseline=target;
                q.Price=q.Anchor;
            }
            else q.Price=q.Anchor+(target-q.Baseline)/4;
            q.Price=math.clamp(q.Price/100*100,45000,1800000);
            q.Change=PercentChange(q.Price,q.Prior);
            // Gross yield compresses for high-end properties. Higher vacancies
            // temper rents independently of the slower adjustment to sale prices.
            int yield=math.clamp(53+(2-grade)*4+(Demand-50)/10+(9-Vacancy)/4+q.MarketPressure/4+credit/50,36,68);
            q.Rent=math.max(360,((q.Price*yield/12000+2)/5)*5);
            if(q.OpeningRent<=0)q.OpeningRent=q.Rent;
            q.RentGrowth=PercentChange(q.Rent,q.OpeningRent);
        }

        int Budget(int start,ref Household h)
        {
            int adults=0, tax=0;
            for(int j=0;j<h.Members;j++)
                AddMember(People[start+j],ref h,ref adults,ref tax);
            return FinishBudget(ref h,adults,tax);
        }

        internal void AddMember(in Citizen person,ref Household h,ref int adults,ref int tax)
        {
            int tier=person.IncomeTier;
            bool child=person.Age<18;
            if(!child) adults++;
            if(person.Work>=0||person.RegionalJob!=0)
            {
                int salary=person.Salary;
                h.Workers++;
                tax+=salary*(Rates[tier-1]+10);
                h.Earnings+=salary;
                h.Income+=salary;
            }
            else if(person.Age>=65)
            {
                int pension=880+tier*535;
                h.Income+=pension;
                tax+=pension/2*(Rates[tier-1]+10);
            }
            else h.Income+=child?170:720;
            h.Essentials+=child?365:570;
            if(person.Travel==TravelMode.Car)h.Transport+=310+4*person.Commute;
            else if(person.Travel==TravelMode.Taxi)h.Transport+=180+12*person.Commute;
            else if(person.Travel==TravelMode.Bicycle)h.Transport+=22;
            else if(!Pass&&person.UsesTransit){
                int service=person.PayingService(Tariffs);
                if(service<Passengers.M)h.Transport+=(child?33:81)*TicketPrice.For(service,Tariffs);
                else if(service<Passengers.S)h.Transport+=child?49:112;
                else h.Transport+=child?85:185;
            }
        }

        internal static int FinishBudget(ref Household h,int adults,int tax)
        {
            // The citizen system generates ages independently. Unaccompanied
            // minors receive a guardian allowance instead of invented wages.
            if(adults==0)h.Income+=1650;
            h.Tax=tax/200; // Includes the existing five-point non-city levy.
            h.Essentials+=390+math.max(0,h.NetIncome-3000)*28/100;
            return adults;
        }

        void MoveIn(Tile t,int adults,ref Household h)
        {
            h.Id=h.Lead;
            uint seed=math.hash(new uint2((uint)h.Id,173u));
            int ownership=t.design==1?84:t.design==3?74:t.design==2?13:t.design==4?19:44;
            int principal=(int)((long)h.Price*(70+(int)(seed%16))/100);
            // Today's fixed rate over 30 years. The payment is fixed
            // at purchase and does not float with the subsequent appraisal.
            h.Loan=Loan.Pack((int)((uint)h.Id*2654435761u>>16)%HousingBook.Banks,FixedRate>0?FixedRate:Loan.Legacy,30,false);
            int payment=Loan.Payment(principal,h.Loan);
            if(adults>0 && (seed>>10)%100<ownership && payment+h.Price/720<h.NetIncome*46/100)
            {
                h.Tenure=1;h.Debt=principal;h.Mortgage=payment;
            }
            else{
                h.Loan=0;h.AgreedRent=h.Deposit=h.Rent;
                h.MonthsLeft=(byte)(1+(seed>>5)%12);
            }
            h.Savings=h.NetIncome*(9+(int)((seed>>16)%57))/10;
        }

        int HousingCosts(ref Household h)
        {
            h.Aid=h.Principal=h.Interest=h.Fees=0;
            if(h.Owner)
            {
                h.Interest=Loan.Interest(h.Debt,h.Loan);
                h.Mortgage=math.min(h.Mortgage,h.Debt+h.Interest);
                h.Principal=h.Mortgage-h.Interest;
                h.Fees=h.Price/720;
                h.Housing=h.Mortgage+h.Fees;
            }
            else h.Housing=h.Homeless?100*h.Members:h.Rent;
            int aid=!h.Owner && h.NetIncome<5000 ? math.clamp(h.Rent-h.NetIncome*3/10,0,450) : 0;
            if(HousingAid&&!h.Homeless)h.Aid=aid;
            h.Burden=math.min(999,(h.Housing-h.Aid)*100/math.max(1,h.NetIncome));
            return h.Homeless?0:aid;
        }

        internal static bool SettleAccount(ref Household h,int asking,bool assistance,int limit=3)
        {
            int cash=h.Savings+h.Balance;
            int unpaid=math.max(0,-cash);
            int principalPaid=math.max(0,h.Principal-unpaid);
            h.Debt-=principalPaid;h.Reduced=principalPaid;
            // Unpaid principal stays in the loan; only other missed bills
            // become arrears. Future surplus first clears arrears.
            h.Arrears=math.min(100000000,h.Arrears+unpaid-(h.Principal-principalPaid));
            int repaid=math.min(h.Arrears,math.max(0,cash));
            h.Arrears-=repaid;
            h.Savings=math.clamp(cash-repaid,0,1000000000);
            // What the landlord or the lender really received this month.
            // Shortfalls on food or travel count against the housing creditor.
            h.Paid=repaid+(h.Owner?principalPaid+math.max(0,h.Interest-unpaid+h.Principal-principalPaid):
                math.max(0,h.Housing-unpaid));
            if(h.Homeless)
            {
                if(!CanLease(h,asking,assistance))return false;
                h.Tenure=0;
                h.Savings-=asking;h.Paid+=asking;
                h.AgreedRent=h.Rent=asking;
                h.MonthsLeft=6;
                return true;
            }
            h.Missed=unpaid>0?(byte)(h.Missed+1):(byte)0;
            if(h.Missed>=limit)
            {
                if(h.Owner)
                {
                    // Forced sale clears the secured balance first. A short
                    // sale leaves unsecured debt, never negative savings.
                    h.Event=HousingEvent.Foreclosed;h.Cleared=h.Debt;
                    h.Sold=(int)((long)h.Price*94/100);
                    int proceeds=h.Sold-h.Debt-h.Arrears;
                    h.Payout=math.max(0,proceeds);
                    h.Savings=math.max(0,proceeds);
                    h.Arrears=math.min(100000000,math.max(0,-proceeds));
                    h.Lender=h.Loan;
                    h.Mortgage=h.Debt=h.Loan=0;
                }
                else{
                    // The deposit first covers what the tenant owes.
                    h.Event=HousingEvent.Evicted;
                    int kept=math.min(h.Deposit,h.Arrears);
                    h.Arrears-=kept;h.Paid+=kept;
                    h.Savings+=h.Deposit-kept;h.Deposit=0;
                }
                h.Missed=h.MonthsLeft=0;
                h.AgreedRent=0;
                h.Rent=asking;
                h.Tenure=CanLease(h,asking,assistance)?(byte)0:(byte)2;
                if(!h.Homeless){h.Savings-=asking;h.Paid+=asking;}
                return true;
            }
            if(h.MonthsLeft>0 && --h.MonthsLeft==0)
            {
                h.Rent=asking;
                h.AgreedRent=0;
                return true;
            }
            return false;
        }

        internal static bool CanLease(Household h,int rent,bool assistance)
        {
            int aid=assistance && h.NetIncome<5000?math.clamp(rent-h.NetIncome*3/10,0,450):0;
            return h.Arrears==0 && h.Savings>=rent && h.NetIncome+aid>=rent+h.Essentials+h.Transport;
        }
    }
}
