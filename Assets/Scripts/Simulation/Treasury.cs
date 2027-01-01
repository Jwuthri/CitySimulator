using System;
using Unity.Mathematics;

namespace Haven
{
    // Blittable so the same nine rates can travel through the census, household and ledger jobs.
    [Serializable]
    public struct TaxBands
    {
        public int Low, Middle, High, Shops, Offices, Industry;
        public int AdvancedShops,AdvancedOffices,AdvancedIndustry;
        public int this[int group] {
            get => group switch {0=>Low,1=>Middle,2=>High,3=>Shops,4=>Offices,5=>Industry,6=>AdvancedShops,7=>AdvancedOffices,_=>AdvancedIndustry};
            set {
                switch(group){
                    case 0: Low=value; break;
                    case 1: Middle=value; break;
                    case 2: High=value; break;
                    case 3: Shops=value; break;
                    case 4: Offices=value; break;
                    case 5: Industry=value; break;
                    case 6: AdvancedShops=value; break;
                    case 7: AdvancedOffices=value; break;
                    case 8: AdvancedIndustry=value; break;
                }
            }
        }
        public int Total => Low+Middle+High+Shops+Offices+Industry+AdvancedShops+AdvancedOffices+AdvancedIndustry;
        // Mixed-use storefronts use the same market mask as Network.AddJobs.
        static int Sector(Tile t)=>t.kind==Kind.Industry?5:Catalog.Office(t)?4:3;
        internal void AddBusiness(Tile t,int amount){
            int i=Sector(t),market=ZoneDemand.Market(t);
            int high=market==0?amount/2:market==2?amount:0;
            this[i]+=amount-high;
            this[i+3]+=high;
        }
        public int Homes => (Low+Middle+High+1)/3;
        public int For(Tile t){
            if(t.kind!=Kind.Homes){
                if(!Grid.Zoned(t.kind))return Homes;
                int i=Sector(t),market=ZoneDemand.Market(t);
                return market==1?this[i]:market==2?this[i+3]:(this[i]+this[i+3]+1)/2;
            }
            if(t.income!=0)return this[t.income-1];
            int mask=t.rules.bands;
            if(mask==0)return Homes;
            int sum=0,count=0;
            for(int i=0;i<3;i++)if((mask&(1<<i))!=0){sum+=this[i];count++;}
            return count>0?(sum+count/2)/count:Homes;
        }

        // Carry fractions between groups so equal rates match an old single-tax save exactly.
        internal TaxBands Collect(TaxBands rates){
            TaxBands result=default;
            long carry=0;
            for(int i=0;i<9;i++){
                carry+=(long)this[i]*rates[i];
                result[i]=(int)(carry/200);
                carry%=200;
            }
            return result;
        }
    }

    public sealed partial class CityState
    {
        // Direct receipts and refunds can arrive between daily settlements.
        // Preserve the save format and return only what both accounts can hold.
        internal int ApplyCash(int amount){
            long balance=(long)Money+amount;
            int saved=(int)Math.Clamp(balance-int.MaxValue,0L,(long)int.MaxValue-Reserve);
            Reserve+=saved;
            ReserveMovement+=saved;
            int before=Money;
            Money=(int)Math.Clamp(balance,int.MinValue,int.MaxValue);
            return Money-before+saved;
        }

        // Half percentage points relative to the original Tax field. Missing offsets are zero.
        public TaxBands TaxOffsets;
        public bool SplitBusinessTaxes;
        public int Debt, RepayPercent;
        public bool Insolvent;

        public TaxBands Rates {
            get {
                var rates=TaxOffsets;
                if(!SplitBusinessTaxes)for(int i=3;i<6;i++)rates[i+3]=rates[i];
                for(int i=0;i<9;i++)rates[i]=math.clamp(2*Tax+rates[i],0,40);
                return rates;
            }
        }

        public static CityState Founded() => new CityState {Money=10000,Debt=10000,RepayPercent=1};
        public int Interest => (int)(((long)Debt+199)/200);
        public int Principal => (int)(((long)Debt*RepayPercent+99)/100);
        public int DebtService => Interest+Principal;
    }

    public sealed partial class CitySim
    {
        public const int LoanSize=50000, EmergencySize=10000;
        // Small towns have a credit floor while they recruit their first workers.
        public int CreditLimit => (int)Math.Clamp(operating.Gdp*2/3,100000L,500000000L);
        public int CreditAvailable => Math.Min(Math.Max(0,CreditLimit-State.Debt),
            int.MaxValue-Math.Max(0,State.Money));
        public int EmergencyLoan { get; private set; }

        public void SetTax(int group,int halfPoints){
            if((uint)group>=9 || State.Insolvent)return;
            if(group>=3&&!State.SplitBusinessTaxes){
                for(int i=3;i<6;i++)State.TaxOffsets[i+3]=State.TaxOffsets[i];
                State.SplitBusinessTaxes=true;
            }
            State.TaxOffsets[group]=Math.Clamp(halfPoints,0,40)-2*State.Tax;
            Refresh();
        }

        public int Borrow(){
            if(State.Insolvent)return 0;
            int amount=Math.Min(LoanSize,CreditAvailable);
            State.Debt+=amount;
            State.Money+=amount;
            return amount;
        }
        public int Repay(){
            if(State.Insolvent)return 0;
            int amount=Math.Min(LoanSize,Math.Min(State.Debt,Math.Max(0,State.Money)));
            State.Debt-=amount;
            State.Money-=amount;
            return amount;
        }

        // Operating income arrives daily. Service the outstanding principal only at month end.
        void SettleTreasury(int day,CityStats result){
            EmergencyLoan=0;
            long balance=(long)State.BalanceRemainder+result.Net;
            State.BalanceRemainder=(int)(balance%30);
            int settled=State.ApplyCash((int)(balance/30));
            State.SettledOperating+=settled;
            State.earnedRates+=result.Income;State.spentRates+=result.Expenses;State.flowDays++;
            State.paidOperations+=settled;
            State.accruedTax+=(long)result.Taxes.Total+result.LandTax;
            bool closing=day%30==0;
            int earnings=CityState.AccrueFund(State.Reserve,ref State.reserveDays,closing);
            if(earnings>0)State.fundIncome+=State.ApplyCash(earnings);
            int service=closing?State.DebtService:0;
            if(closing){
                State.paidInterest+=service-State.Principal;
                State.Money-=service;
                State.Debt-=State.Principal;
            }
            if(State.Money<=0&&State.Reserve>0)MoveReserve(-(int)Math.Min(State.Reserve,1L-State.Money));
            if(State.Money<=0){
                long required=(1L-State.Money+EmergencySize-1)/EmergencySize*EmergencySize;
                EmergencyLoan=(int)Math.Min(required,CreditAvailable);
                State.Money+=EmergencyLoan;
                State.Debt+=EmergencyLoan;
                State.Insolvent=State.Money<=0;
            }
            NoteOpening(day,result);
            if(closing)CloseMonth(day,result,service);
        }
    }
}
