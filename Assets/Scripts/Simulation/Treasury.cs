using System;
using Unity.Mathematics;

namespace Haven
{
    // Blittable so the same six rates can travel through the census, household and ledger jobs.
    [Serializable]
    public struct TaxBands
    {
        public int Low, Middle, High, Shops, Offices, Industry;
        public int this[int group] {
            get => group switch {0=>Low,1=>Middle,2=>High,3=>Shops,4=>Offices,_=>Industry};
            set {
                switch(group){
                    case 0: Low=value; break;
                    case 1: Middle=value; break;
                    case 2: High=value; break;
                    case 3: Shops=value; break;
                    case 4: Offices=value; break;
                    default: Industry=value; break;
                }
            }
        }
        public int Total => Low+Middle+High+Shops+Offices+Industry;
        public int Homes => (Low+Middle+High+1)/3;
        public int Commerce => (Shops+Offices+1)/2;
        public int For(Tile t){
            if(t.kind!=Kind.Homes)return t.kind==Kind.Shops ? (t.design==2||t.design==5?Offices:Shops) : t.kind==Kind.Industry ? Industry : Homes;
            if(t.income!=0)return this[t.income-1];
            int mask=t.rules.bands;
            if(mask==0)return Homes;
            int sum=0,count=0;
            for(int i=0;i<3;i++)if((mask&(1<<i))!=0){sum+=this[i];count++;}
            return count>0?(sum+count/2)/count:Homes;
        }

        // Carry fractions between groups so six equal rates match an old single-tax save exactly.
        internal TaxBands Collect(TaxBands rates){
            TaxBands result=default;
            long carry=0;
            for(int i=0;i<6;i++){
                carry+=(long)this[i]*rates[i];
                result[i]=(int)(carry/200);
                carry%=200;
            }
            return result;
        }
    }

    public sealed partial class CityState
    {
        // Half percentage points relative to the original Tax field. Missing offsets are zero.
        public TaxBands TaxOffsets;
        public int Debt, RepayPercent;
        public bool Insolvent;

        public TaxBands Rates {
            get {
                var rates=TaxOffsets;
                for(int i=0;i<6;i++)rates[i]=math.clamp(2*Tax+rates[i],0,40);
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
        public int CreditAvailable => Math.Max(0,CreditLimit-State.Debt);
        public int EmergencyLoan { get; private set; }

        public void SetTax(int group,int halfPoints){
            if((uint)group>=6 || State.Insolvent)return;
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
            int balance=State.BalanceRemainder+result.Net;
            State.Money+=balance/30;
            State.BalanceRemainder=balance%30;
            if(day%30==0){
                State.Money-=State.DebtService;
                State.Debt-=State.Principal;
            }
            if(State.Money>0)return;
            long required=(1L-State.Money+EmergencySize-1)/EmergencySize*EmergencySize;
            EmergencyLoan=(int)Math.Min(required,CreditAvailable);
            State.Money+=EmergencyLoan;
            State.Debt+=EmergencyLoan;
            State.Insolvent=State.Money<=0;
        }
    }
}
