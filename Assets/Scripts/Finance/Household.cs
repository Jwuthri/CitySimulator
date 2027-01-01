using System;

namespace Haven
{
    // Monetary amounts are whole fictional dollars. Income and costs are
    // monthly flows. Savings, outstanding principal and arrears are balances.
    public struct Household
    {
        public int Id, Home, FirstSlot, Members, Workers;
        public int Income, Tax, Housing, Essentials, Transport, Aid;
        public int Benefit; // Already part of Income.
        public int Savings, Debt, Arrears, Price, Rent;
        public int PriorAssets;
        public int Earnings;
        public EarningsHistory Trend;
        public byte AssetHistory;
        public int NetAssets=>Savings+Deposit+Escrow+Equity-Arrears;
        public int Mortgage, Principal, Interest, Fees, Burden, Stress;
        internal int Lead, Second;
        public int FixedMembers,ExtraUnits;
        internal byte Tenure;
        public byte Missed, MonthsLeft;
        public int AgreedRent;
        // Flat number stored plus one, packed loan terms, the lease deposit and
        // the deposit on a purchase. Both deposits already left Savings.
        public int Unit,Loan,Deposit,Escrow,Renewed;
        public byte Credit;
        // Today's settlement, published for the managed housing book.
        internal int Down,Paid,Reduced,Cleared,Sold,Payout,Grant,Lender;
        internal bool FirstHome;
        internal HousingEvent Event;
        internal bool Frozen;  // Rents may not rise in this neighborhood.
        internal bool Support; // The city pays more of the rent in this neighborhood.
        internal bool Secure;  // The city bought this home so that its tenants can stay.
        public int Cash=>Savings+Escrow;
        public bool Owner => Tenure == 1;
        // A displaced family keeps its registration and commute address
        // while in temporary lodging, but no longer holds a permanent lease.
        public bool Homeless => Tenure == 2;
        public bool Insecure => Homeless || Missed > 0;
        public int DownPayment => Down>0?Down:Price/10;
        public int PurchasePayment => Haven.Loan.Payment(Price-DownPayment,Loan);
        public int ExtraPayment => Unity.Mathematics.math.min(1000,Debt);
        internal static int Payment(int principal) => (int)(((long)principal*525+99999)/100000);
        public int NetIncome => Income - Tax;
        public int Balance => NetIncome + Aid - Housing - Essentials - Transport;
        public int Equity => Owner ? Price - Debt : 0;
    }

    internal enum HousingEvent : byte { None, Arrived, Foreclosed, Evicted, Restructured, Renewed }

    public struct PropertyQuote
    {
        public int MarketPressure;
        public int Price, Rent, Change, Units, ExtraUnits, Households, Area, Stress;
        internal int Start, Anchor, Baseline, Prior, Form;
        public int OpeningRent, RentGrowth, Displaced;
        internal bool Frozen, Support; // The city's answer to a rent protest.
        internal bool Rising; // In a gentrifying neighborhood.
        public bool Gentrifying => RentGrowth >= 10 && OpeningRent>0 && Form%8<=2;
    }

    [Serializable]
    public struct MarketReport
    {
        public int Units, Households, Owners, Renters, Burdened, Assisted;
        public int Insecure, Homeless, GentrifyingLots, Negotiated;
        public int AveragePrice, AverageRent, AverageIncome, AverageSavings, AverageEquity;
        public int AverageBalance, AverageBurden, AidCost, AidPaid, Change, Benefits;
    }

    // Snapshots store capital and the pricing anchors, not the transient
    // affordability breakdown. All public report data is recalculated on load.
    [Serializable]
    public struct HouseholdRecord
    {
        public int Id, Home, FirstSlot, Lead, Second, Savings, Debt, Arrears, Mortgage;
        public byte Tenure;
        // Compact optional extension. Legacy accounts have no lease lock or missed bills.
        public int Terms,PriorAssets,FixedMembers,ExtraUnits;
        public int Unit,Loan,Deposit,Escrow,Renewed;
        public byte Credit;
        public EarningsHistory Trend;
        public byte AssetHistory;
        internal HouseholdRecord(in Household h)
        {
            Id=h.Id; Home=h.Home; FixedMembers=h.FixedMembers; ExtraUnits=h.ExtraUnits; FirstSlot=h.FirstSlot; Lead=h.Lead; Second=h.Second;
            Savings=h.Savings; Debt=h.Debt; Arrears=h.Arrears; Mortgage=h.Mortgage; Tenure=h.Tenure;
            Trend=h.Trend;
            Unit=h.Unit;Loan=h.Loan;Deposit=h.Deposit;Escrow=h.Escrow;Renewed=h.Renewed;Credit=h.Credit;
            PriorAssets=h.PriorAssets; AssetHistory=h.AssetHistory;
            Terms=(h.Secure?1<<30:0)|(h.AgreedRent<<8)|(h.MonthsLeft<<4)|h.Missed;
        }

        internal Household Restore() => new Household {
            Id=Id, Home=Home, FixedMembers=FixedMembers, ExtraUnits=ExtraUnits, FirstSlot=FirstSlot, Lead=Lead, Second=Second,
            Savings=Savings, Debt=Debt, Arrears=Arrears, Mortgage=Mortgage, Tenure=Tenure,
            PriorAssets=PriorAssets,AssetHistory=AssetHistory,Trend=Trend,
            Unit=Unit,Loan=Loan,Deposit=Deposit,Escrow=Escrow,Renewed=Renewed,Credit=Credit,
            Secure=(Terms>>30&1)!=0, AgreedRent=Terms>>8&0x3fffff, MonthsLeft=(byte)((Terms>>4)&15), Missed=(byte)(Terms&15)
        };
    }

    [Serializable]
    public struct PropertyRecord
    {
        public int Home, Anchor, Baseline, Prior, Form, Price, Rent, OpeningRent, Area, Pressure;
    }

    public sealed partial class CityState
    {
        public bool HousingAid;
        public HouseholdRecord[] Accounts;
        public PropertyRecord[] Properties;
        public MarketReport[] HousingHistory;
        // Today's traffic on each road in map order. Empty in older saves.
        public string RoadTraffic;
        // Residents with a job outside the map: slot, booking, start and end minute.
        public int[] RegionalCommuters;
        // Shifts still held by people who no longer work at a clinic here:
        // slot, shift and room. Regional clinic pay depends on the shift.
        public int[] FormerShifts;
    }
}
