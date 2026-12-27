using System;

namespace Haven
{
    // Monetary amounts are whole fictional dollars. Income and costs are
    // monthly flows. Savings, outstanding principal and arrears are balances.
    public struct Household
    {
        public int Id, Home, FirstSlot, Members, Workers;
        public int Income, Tax, Housing, Essentials, Transport, Aid;
        public int Savings, Debt, Arrears, Price, Rent;
        public int Mortgage, Principal, Interest, Fees, Burden, Stress;
        internal int Lead, Second;
        internal byte Tenure;
        public bool Owner => Tenure != 0;
        public int NetIncome => Income - Tax;
        public int Balance => NetIncome + Aid - Housing - Essentials - Transport;
        public int Equity => Owner ? Price - Debt : 0;
    }

    public struct PropertyQuote
    {
        public int Price, Rent, Change, Units, Households, Area, Stress;
        internal int Start, Anchor, Baseline, Prior, Form;
    }

    [Serializable]
    public struct MarketReport
    {
        public int Units, Households, Owners, Renters, Burdened, Assisted;
        public int AveragePrice, AverageRent, AverageIncome, AverageSavings, AverageEquity;
        public int AverageBalance, AverageBurden, AidCost, AidPaid, Change;
    }

    // Snapshots store capital and the pricing anchors, not the transient
    // affordability breakdown. All public report data is recalculated on load.
    [Serializable]
    public struct HouseholdRecord
    {
        public int Id, Home, FirstSlot, Lead, Second, Savings, Debt, Arrears, Mortgage;
        public byte Tenure;
        internal HouseholdRecord(Household h)
        {
            Id=h.Id; Home=h.Home; FirstSlot=h.FirstSlot; Lead=h.Lead; Second=h.Second;
            Savings=h.Savings; Debt=h.Debt; Arrears=h.Arrears; Mortgage=h.Mortgage; Tenure=h.Tenure;
        }

        internal Household Restore() => new Household {
            Id=Id, Home=Home, FirstSlot=FirstSlot, Lead=Lead, Second=Second,
            Savings=Savings, Debt=Debt, Arrears=Arrears, Mortgage=Mortgage, Tenure=Tenure
        };
    }

    [Serializable]
    public struct PropertyRecord
    {
        public int Home, Anchor, Baseline, Prior, Form, Price, Rent;
    }

    public sealed partial class CityState
    {
        public bool HousingAid;
        public HouseholdRecord[] Accounts;
        public PropertyRecord[] Properties;
        public MarketReport[] HousingHistory;
    }
}
