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
        [WriteOnly] public NativeArray<Household> Next;
        [WriteOnly] public NativeArray<MarketReport> Totals;
        public NativeArray<PropertyQuote> Properties;
        public NativeArray<int> Stress;
        public int Count, PreviousCount, Tax, Demand, Vacancy;
        public bool Settle, HousingAid, Edit, Restored, Pass;

        public void Execute()
        {
            MarketReport report = default;
            int cursor = 0;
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
                int slots=tile.design==1 ? math.max(4,3+tile.level) : 2+(home%5<3?1:0);
                int form=tile.design*8+tile.income;
                if(Edit || Settle || q.Anchor<=0 || q.Form!=form)
                    Revalue(home,tile,form,ref q);
                var open=tile.build==0 && tile.level>0;
                var estimate=tile;
                if(!open)estimate.level=1;
                // A surveyed building can house more people than its procedural
                // counterpart. Include those occupied units in the price index.
                int capacity=math.max(Catalog.Capacity(estimate),tile.people);
                q.Units=(capacity+slots-1)/slots;
                q.Start=report.Households;
                q.Stress=q.Households=0;
                if(!open)
                {
                    Properties[home]=q;
                    continue;
                }
                report.Units+=q.Units;
                price+=(long)q.Price*q.Units;
                prior+=(long)q.Prior*q.Units;
                rent+=(long)q.Rent*q.Units;
                int at=Sites[home].Start;
                for(int first=0; first<tile.people; first+=slots)
                {
                    int n=math.min(slots,tile.people-first);
                    var h=new Household {
                        Home=home, FirstSlot=first, Members=n, Price=q.Price, Rent=q.Rent,
                        Lead=People[at+first].Id, Second=n>1?People[at+first+1].Id:0
                    };
                    // A household can outlive its original first member. Require
                    // continuity of a second occupant before passing on the deed.
                    while(cursor<PreviousCount && Previous[cursor].Home<home)cursor++;
                    bool retained=false;
                    if(cursor<PreviousCount && Previous[cursor].Home==home)
                    {
                        var account=Previous[cursor++];
                        if(account.FirstSlot==first && (account.Lead==h.Lead || h.Second>0 && h.Second==account.Second))
                        {
                            h.Id=account.Id;
                            h.Savings=account.Savings;
                            h.Debt=account.Debt;
                            h.Arrears=account.Arrears;
                            h.Tenure=account.Tenure;
                            h.Mortgage=account.Mortgage;
                            retained=true;
                        }
                    }
                    int adults=Budget(at+first,ref h);
                    if(!retained)MoveIn(tile,adults,ref h);
                    int aid=HousingCosts(ref h);
                    possibleAid+=aid;
                    if(aid>0) report.Assisted++;
                    if(Settle && retained) SettleAccount(ref h);
                    h.Stress=math.clamp(math.max(0,h.Burden-30) + (h.Balance<0?18:0) +
                        (h.Savings<h.Housing?12:0) + (h.Arrears>0?24:0),0,100);
                    if(h.Burden>30)report.Burdened++;
                    if(h.Owner)report.Owners++;
                    gross+=h.Income;
                    balance+=h.Balance;
                    savings+=h.Savings;
                    equity+=h.Equity;
                    burden+=h.Burden;
                    q.Stress+=h.Stress;
                    q.Households++;
                    Next[report.Households++]=h;
                }
                // CivicLedger has just reset Stress to the health/work component.
                // Housing stress reduces the next day's move-in target on this lot.
                q.Stress/=math.max(1,q.Households);
                Stress[home]+=q.Stress/8;
                Properties[home]=q;
            }
            int units=math.max(1,report.Units),occupied=math.max(1,report.Households);
            report.Renters=report.Households-report.Owners;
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

        static int PercentChange(long current,long prior)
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
            uint seed=math.hash(new uint2((uint)home,37591));
            int grade=tile.income==0?2:tile.income;
            int area=tile.design==1?117:tile.design==3?90:tile.design==4?68:
                tile.design==0&&tile.level<=1?102:73;
            q.Area=area+(int)(seed%17)-8+(grade-2)*(tile.design==1?25:15);
            if(Restored && q.Anchor>0 && q.Form==form)return;
            var site=Sites[home];
            bool bus=false;
            for(int b=0; b<8; b++)if(Stops[home*8+b]>0){bus=true;break;}
            int jobs=math.max(0,24-site.WorkDistance);
            int unitCost=1360+tile.value*27+jobs*11+site.Coast*28+(bus?115:0)
                +(tile.metroMask!=0 || (RailAccess[home] & 0xffffffffUL)!=0?270:0)
                +((RailAccess[home] >> 32)!=0?120:0)+(tile.park?110:0)+(tile.education?125:0)
                -(tile.connected?0:460)-(tile.power?0:260)-(tile.water?0:265)
                -tile.pollution*6-tile.traffic*3;
            int quality=100+(grade-2)*14+(tile.design==3?8:0);
            int pressure=math.clamp(100+(Demand-50)/3+(9-Vacancy)/2,72,128);
            int target=(int)((long)q.Area*math.clamp(unitCost,700,7900)*quality*pressure/10000);
            target=math.clamp(target/100*100,45000,1800000);
            if(q.Anchor<=0 || q.Form!=form)
            {
                q.Anchor=q.Prior=q.Price=q.Baseline=target;
                q.Form=form;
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
            int yield=math.clamp(53+(2-grade)*4+(Demand-50)/10+(9-Vacancy)/4,36,68);
            q.Rent=math.max(360,((q.Price*yield/12000+2)/5)*5);
        }

        int Budget(int start,ref Household h)
        {
            int adults=0, taxable=0;
            for(int j=0;j<h.Members;j++)
            {
                var person=People[start+j];
                int tier=person.IncomeTier;
                bool child=person.Age<18;
                if(!child) adults++;
                if(person.Work>=0)
                {
                    int wage=tier==1?2650:tier==3?7650:4480;
                    uint seed=math.hash(new uint2((uint)person.Id,76333u));
                    int experience=math.clamp(person.Age-20,0,24);
                    int premium=person.Employer==Kind.Industry?5:0;
                    int salary=wage*(83+(int)(seed%25)+experience+premium)/100;
                    h.Workers++;
                    taxable+=salary;
                    h.Income+=salary;
                }
                else if(person.Age>=65)
                {
                    int pension=880+tier*535;
                    h.Income+=pension;
                    taxable+=pension/2;
                }
                else h.Income+=child?170:720;
                h.Essentials+=child?365:570;
                if(person.Travel==TravelMode.Car)h.Transport+=310+4*person.Commute;
                else if(!Pass && person.Travel==TravelMode.Metro)h.Transport+=child?49:112;
                else if(!Pass && person.Travel==TravelMode.Train)h.Transport+=child?85:185;
                else if(!Pass && person.Travel==TravelMode.Bus)h.Transport+=child?33:81;
            }
            // The citizen system generates ages independently. Unaccompanied
            // minors receive a guardian allowance instead of invented wages.
            if(adults==0)h.Income+=1650;
            h.Tax=taxable*(Tax+5)/100;
            h.Essentials+=390+math.max(0,h.NetIncome-3000)*28/100;
            return adults;
        }

        static void MoveIn(Tile t,int adults,ref Household h)
        {
            h.Id=h.Lead;
            uint seed=math.hash(new uint2((uint)h.Id,173u));
            int ownership=t.design==1?84:t.design==3?74:t.design==2?13:t.design==4?19:44;
            int principal=(int)((long)h.Price*(70+(int)(seed%16))/100);
            // Fixed 4.8% nominal annual rate, 30 years. The payment is fixed
            // at purchase and does not float with the subsequent appraisal.
            int payment=(principal*525+99999)/100000;
            if(adults>0 && (seed>>10)%100<ownership && payment+h.Price/720<h.NetIncome*46/100)
            {
                h.Tenure=1;h.Debt=principal;h.Mortgage=payment;
            }
            h.Savings=h.NetIncome*(9+(int)((seed>>16)%57))/10;
        }

        int HousingCosts(ref Household h)
        {
            if(h.Owner)
            {
                h.Interest=h.Debt/250;
                h.Mortgage=math.min(h.Mortgage,h.Debt+h.Interest);
                h.Principal=h.Mortgage-h.Interest;
                h.Fees=h.Price/720;
                h.Housing=h.Mortgage+h.Fees;
            }
            else h.Housing=h.Rent;
            int aid=!h.Owner && h.NetIncome<5000 ? math.clamp(h.Rent-h.NetIncome*3/10,0,450) : 0;
            if(HousingAid)h.Aid=aid;
            h.Burden=math.min(999,(h.Housing-h.Aid)*100/math.max(1,h.NetIncome));
            return aid;
        }

        static void SettleAccount(ref Household h)
        {
            int cash=h.Savings+h.Balance;
            int unpaid=math.max(0,-cash);
            int principalPaid=math.max(0,h.Principal-unpaid);
            h.Debt-=principalPaid;
            // Unpaid principal stays in the loan; only other missed bills
            // become arrears. Future surplus first clears arrears.
            h.Arrears=math.min(100000000,h.Arrears+unpaid-(h.Principal-principalPaid));
            int repaid=math.min(h.Arrears,math.max(0,cash));
            h.Arrears-=repaid;
            h.Savings=math.clamp(cash-repaid,0,1000000000);
        }
    }
}
