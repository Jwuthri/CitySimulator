using Unity.Collections;
using Unity.Mathematics;

namespace Haven
{
    public sealed partial class CitySim
    {
        public MarketReport Market { get; private set; }
        readonly MarketReport[] history = new MarketReport[12];
        NativeArray<PropertyQuote> propertyQuotes;
        NativeArray<Household> households, priorHouseholds;
        NativeArray<MarketReport> marketTotals;
        int ledgerCount;

        // Month zero is live. Completed monthly snapshots have immutable indices
        // relative to the current month, with zero households before settlement.
        public MarketReport HousingTrend(int monthsAgo) =>
            monthsAgo == 0 ? Market : (uint)monthsAgo < 12 ? history[monthsAgo] : default;

        public PropertyQuote Property(int lot) =>
            propertyQuotes.IsCreated && (uint)lot < (uint)map.Length && map[lot].kind == Kind.Homes
                ? propertyQuotes[lot] : default;

        public bool TryHousehold(Citizen person, out Household household)
        {
            household = default;
            if (person.Id <= 0 || (uint)person.Home >= (uint)map.Length) return false;
            var q = Property(person.Home);
            int at = sites[person.Home].Start;
            for (int k = 0; k < q.Households; k++)
            {
                var group = households[q.Start + k];
                for (int j = 0; j < group.Members; j++)
                    if (residents[at + group.FirstSlot + j].Id == person.Id)
                    {
                        household = group;
                        return true;
                    }
            }
            return false;
        }

        void EnsureBudgets(int wanted)
        {
            if (households.IsCreated && households.Length >= wanted) return;
            int n = math.ceilpow2(math.max(256, wanted));
            var next = new NativeArray<Household>(n, Allocator.Persistent);
            if (households.IsCreated)
            {
                NativeArray<Household>.Copy(households, next, ledgerCount);
                households.Dispose();
                priorHouseholds.Dispose();
            }
            households = next;
            priorHouseholds = new NativeArray<Household>(n, Allocator.Persistent);
        }

        void InitFinances(int capacity)
        {
            propertyQuotes = new NativeArray<PropertyQuote>(map.Length, Allocator.Persistent);
            marketTotals = new NativeArray<MarketReport>(1, Allocator.Persistent);
            int n = State.Accounts?.Length ?? 0;
            EnsureBudgets(math.max(n, capacity));
            if (State.Properties != null)
            {
                foreach (var p in State.Properties)
                {
                    if ((uint)p.Home >= (uint)map.Length) continue;
                    propertyQuotes[p.Home] = new PropertyQuote {
                        Anchor=p.Anchor, Baseline=p.Baseline, Prior=p.Prior, Form=p.Form, Price=p.Price, Rent=p.Rent
                    };
                }
            }
            for (int i = 0; i < n; i++) households[i] = State.Accounts[i].Restore();
            ledgerCount = n;
            if (State.HousingHistory != null)
                System.Array.Copy(State.HousingHistory, history, math.min(12,State.HousingHistory.Length));
            State.Accounts = null;
            State.Properties = null;
            State.HousingHistory = null;
        }

        HousingJob PrepareFinances(int day, bool advance, int population, out bool initializeHistory)
        {
            // Groups have at least two slots, except for a partially filled last
            // unit per address. This bound also covers one resident per house.
            int capacity = math.min(population, (population + counts[4]) / 2);
            bool first = !propertyQuotes.IsCreated;
            bool restored = first && State.Properties != null;
            initializeHistory = first && !restored;
            if (first) InitFinances(capacity);
            else EnsureBudgets(capacity);
            var old = households;
            households = priorHouseholds;
            priorHouseholds = old;
            bool settle = advance && day % 30 == 0;
            var result = stats[0];
            return new HousingJob {
                Map=map, Sites=sites, People=residents, Active=buildings, RailAccess=railAccess, Stops=stops, Previous=old,
                Next=households, Properties=propertyQuotes, Totals=marketTotals,
                Count=counts[4], PreviousCount=ledgerCount, Rates=State.Rates, HousingAid=State.HousingAid,
                Pass=State.TransitPass, Settle=settle, Edit=!advance, Restored=restored,
                Demand=result.ResidentialDemand,
                Vacancy=100 * math.max(0,result.Homes - result.Population) / math.max(1,result.Homes)
            };
        }

        void PublishFinances(int day, bool settle, bool initializeHistory)
        {
            var result = stats[0];
            Market = marketTotals[0];
            ledgerCount = Market.Households;
            if (settle)
            {
                for (int i=11; i>0; i--) history[i]=history[i-1];
                history[0]=Market;
            }
            else if (initializeHistory || day==0) history[0]=Market;
            result.Policies += Market.AidPaid;
            result.Expenses += Market.AidPaid;
            result.Net -= Market.AidPaid;
            stats[0]=result;
        }

        void CaptureFinances(CityState snapshot)
        {
            snapshot.HousingHistory=(MarketReport[])history.Clone();
            snapshot.Accounts=new HouseholdRecord[ledgerCount];
            for (int j=0;j<ledgerCount;j++) snapshot.Accounts[j]=new HouseholdRecord(households[j]);
            int n=0;
            for (int j=0;j<counts[4];j++) if(map[buildings[j]].kind==Kind.Homes)n++;
            snapshot.Properties=new PropertyRecord[n];
            int index=0;
            for (int j=0;j<counts[4];j++)
            {
                int i=buildings[j];
                if(map[i].kind!=Kind.Homes)continue;
                var p=propertyQuotes[i];
                snapshot.Properties[index++]=new PropertyRecord {
                    Home=i, Anchor=p.Anchor, Baseline=p.Baseline, Prior=p.Prior, Form=p.Form, Price=p.Price, Rent=p.Rent
                };
            }
        }

        void DisposeFinances()
        {
            if (propertyQuotes.IsCreated) propertyQuotes.Dispose();
            if (marketTotals.IsCreated) marketTotals.Dispose();
            if (priorHouseholds.IsCreated) priorHouseholds.Dispose();
            if (households.IsCreated) households.Dispose();
        }
    }
}
