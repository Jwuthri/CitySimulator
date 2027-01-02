using Unity.Collections;
using Unity.Mathematics;

namespace Haven
{
    public enum HousingChoice { AskFive, AskTwelve, Purchase, Prepay, SharedLease }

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
            // A whole block may have hundreds of residents. The housing
            // ledger partitions the same roster into sorted, contiguous units.
            // Prefer the lookup that prompted this query, but validate it
            // because moves can replace the roster before its index refreshes.
            int index=lastLookup;
            if(!HousingMarket.Plain && q.Households>0 && ((uint)index<(uint)living&&residents[index].Id==person.Id ||
                socialIndex.IsCreated&&socialIndex.TryGetValue(person.Id,out index)) &&
                (uint)index<(uint)living&&residents[index].Id==person.Id&&residents[index].Home==person.Home){
                int slot=index-at,lo=q.Start,hi=lo+q.Households;
                var ledger=households.AsReadOnlySpan();
                while(lo<hi){
                    int mid=lo+(hi-lo)/2;
                    ref readonly var h=ref ledger[mid];
                    if(slot<h.FirstSlot)hi=mid;
                    else if(slot>=h.FirstSlot+h.Members)lo=mid+1;
                    else{household=h;return true;}
                }
            }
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

        // Check the current roster again on a click, as the household may
        // have changed between rendering the quote and receiving the offer.
        public string ChangeHousing(int residentId, HousingChoice choice)
        {
            if(dayQueued || !TryCitizen(residentId,out var person) || !TryHousehold(person,out var h))
                return "Household unavailable";
            var q=Property(h.Home);
            int index=q.Start;
            while(index<q.Start+q.Households && households[index].Id!=h.Id)index++;
            if(index>=q.Start+q.Households)return "Household moved";
            if(choice==HousingChoice.Purchase)
            {
                bool adult=false;
                int start=sites[h.Home].Start+h.FirstSlot;
                for(int k=0;k<h.Members;k++)if(residents[start+k].Age>=18){adult=true;break;}
                if(!adult)return "A buyer must be an adult";
            }
            string message;
            if(choice==HousingChoice.Purchase){
                if(!Homes.BuyLease(-1L-h.Home,residentId,ref h,out message))return message;
            }else if(!ApplyTerms(ref h,choice,q,Market,State.HousingAid,out message))return message;
            if(choice==HousingChoice.Prepay&&households[index].Debt>h.Debt)Book.Discharge(h.Loan,households[index].Debt-h.Debt);
            households[index]=h;
            Refresh();
            return message;
        }

        internal static bool ApplyTerms(ref Household h,HousingChoice choice,PropertyQuote q,
            MarketReport market,bool aid,out string message)
        {
            message="These terms are unavailable";
            if(h.Owner)
            {
                if(choice!=HousingChoice.Prepay || h.Debt==0)return false;
                if(h.Arrears>0){message="Clear overdue bills first";return false;}
                int amount=h.ExtraPayment;
                if(h.Savings<amount){message="Not enough savings";return false;}
                h.Debt-=amount;
                h.Savings-=amount;
                h.Mortgage=math.min(h.Mortgage,h.Debt+Loan.Interest(h.Debt,h.Loan));
                message=h.Debt==0?"Mortgage paid off":"Extra principal paid";
                return true;
            }
            if(h.Homeless)
            {
                if(choice!=HousingChoice.SharedLease)return false;
                int rent=q.Rent*2/3;
                if(!HousingJob.CanLease(h,rent,aid)){
                    message="Clear bills and save one month of shared rent";
                    return false;
                }
                h.Savings-=rent;
                h.AgreedRent=rent;
                h.MonthsLeft=12;
                h.Tenure=0;
                message="Shared lease secured for a year";
                return true;
            }
            if(choice==HousingChoice.Purchase)
            {
                if(h.Arrears>0){message="Clear overdue bills first";return false;}
                if(h.Savings<h.DownPayment){message="Save the down payment first";return false;}
                int cost=h.PurchasePayment+h.Price/720;
                if(cost>h.NetIncome*4/10 || cost+h.Essentials+h.Transport>h.NetIncome){
                    message="Mortgage exceeds the household budget";
                    return false;
                }
                h.Savings-=h.DownPayment;
                h.Debt=h.Price-h.DownPayment;
                h.Mortgage=h.PurchasePayment;
                h.Tenure=1;
                h.AgreedRent=h.MonthsLeft=h.Missed=0;
                message="Home purchased with a fixed mortgage";
                return true;
            }
            // A signed lease can be reopened in its last two months.
            bool ending=h.AgreedRent>0&&h.MonthsLeft<=2;
            if(h.MonthsLeft>0&&!ending || (choice!=HousingChoice.AskFive && choice!=HousingChoice.AskTwelve))return false;
            int discount=choice==HousingChoice.AskFive?5:12;
            // More vacant homes increase leverage. The landlord values a
            // reliable payment history and resists discounts in rising areas.
            int vacancy=100*math.max(0,market.Units-market.Households+market.Homeless)/math.max(1,market.Units);
            int limit=math.min(13,vacancy/2)+(h.Arrears==0?5:2)-(q.Gentrifying?3:0);
            if(discount>limit){
                if(!ending)h.MonthsLeft=1;
                message="Offer declined. Try again next month";
            }else{
                int asking=ending?h.AgreedRent:q.Rent;
                h.AgreedRent=math.min(asking,q.Rent)*(100-discount)/100;
                h.MonthsLeft=6;
                message="Lower rent secured for six months";
            }
            return true;
        }

        internal bool FindHousingCase(ref int first,int filter,out Household h)
        {
            h=default;
            for(int n=0;n<ledgerCount;n++){
                int i=(first+n)%ledgerCount;
                var candidate=households[i];
                if(filter==0?candidate.Insecure:filter==1?candidate.Homeless:propertyQuotes[candidate.Home].Gentrifying){
                    first=i+1;
                    h=candidate;
                    return true;
                }
            }
            return false;
        }

#if UNITY_EDITOR
        public static void CheckHousingTerms()
        {
            void Check(bool ok,string label){
                if(!ok)throw new System.InvalidOperationException("Housing terms check failed. "+label);
            }
            var market=new MarketReport{Units=100,Households=100};
            var q=new PropertyQuote{Rent=1600,Price=240000,OpeningRent=1600};
            var h=new Household{Members=2,Income=6000,Essentials=1500,Price=q.Price,Rent=q.Rent,Housing=q.Rent};
            bool Choose(HousingChoice choice) => ApplyTerms(ref h,choice,q,market,false,out _);
            Check(Choose(HousingChoice.AskTwelve) && h.MonthsLeft==1 && h.AgreedRent==0,"reject excessive discount");
            Check(!Choose(HousingChoice.AskFive),"offer cooldown");
            HousingJob.SettleAccount(ref h,q.Rent,false);
            Check(Choose(HousingChoice.AskFive) && h.MonthsLeft==6 && h.AgreedRent==1520,"lease accepted");
            var saved=new HouseholdRecord(h).Restore();
            Check(saved.AgreedRent==1520 && saved.MonthsLeft==6,"saved terms");
            h.Housing=h.AgreedRent;
            for(int i=0;i<6;i++)HousingJob.SettleAccount(ref h,q.Rent,false);
            Check(h.AgreedRent==0 && h.MonthsLeft==0 && h.Rent==1600,"lease expiration");
            h.Savings=23999;
            Check(!Choose(HousingChoice.Purchase) && !h.Owner && h.Savings==23999,"reject missing down payment");
            h.Savings=26000;
            Check(Choose(HousingChoice.Purchase) && h.Debt==216000 && h.Mortgage==1134 && h.Savings==2000,"purchase");
            Check(Choose(HousingChoice.Prepay) && h.Debt==215000 && h.Mortgage==1134 && h.Savings==1000,"principal payment");
            // A short sale carries only the outstanding deficiency forward.
            h.Price=200000; h.Savings=h.Income=h.Essentials=0;
            h.Housing=1000;
            for(int i=0;i<3;i++)HousingJob.SettleAccount(ref h,q.Rent,false);
            Check(h.Homeless && h.Debt==0 && h.Arrears==30000,"distressed sale");
            h=new Household{Income=1500,Housing=1600,Members=2};
            for(int i=1;i<=3;i++){
                HousingJob.SettleAccount(ref h,q.Rent,false);
                Check(h.Insecure && h.Homeless==(i==3) && h.Arrears==100*i,"eviction threshold");
            }
            h.Income=1700; h.Housing=200;
            HousingJob.SettleAccount(ref h,q.Rent,false);
            Check(h.Homeless && h.Savings==1200 && h.Arrears==0,"temporary lodging");
            Check(Choose(HousingChoice.SharedLease) && !h.Homeless && h.AgreedRent==1066 &&
                h.MonthsLeft==12 && h.Savings==134,"shared lease");
            h=new Household{Tenure=2,Income=2200,Housing=200,Members=2};
            HousingJob.SettleAccount(ref h,q.Rent,false);
            Check(!h.Homeless && h.Savings==400 && h.MonthsLeft==6,"return to permanent housing");
            // The asking rent is 1600. At 45% of income they save for two months.
            var back=new Household{Tenure=2,Income=1800,Essentials=900,Housing=200,Members=2};
            HousingJob.SettleAccount(ref back,q.Rent,false);
            Check(back.Homeless && back.Savings==700,"no home before the first month is saved");
            HousingJob.SettleAccount(ref back,q.Rent,false);
            Check(!back.Homeless && back.AgreedRent==810 && back.Savings==590,"return at a rent they can carry");
            var sitting=back;sitting.Deposit=810;
            new HousingJob().Renew(ref back,810,q.Rent);new HousingJob().Renew(ref sitting,810,q.Rent);
            Check(back.Rent==810 && sitting.Rent==810 && sitting.Deposit==810,"cash-poor renewal protects the deposit");
            sitting.Savings=5000;
            new HousingJob().Renew(ref sitting,810,q.Rent);
            Check(sitting.Rent==1205,"ordinary renewal with reserves");
            var working=new Household{Tenure=2,Workers=1,Unit=1,Income=2400,Tax=200,Essentials=1800,
                Housing=200,Members=2,Arrears=100};
            HousingJob.SupportRent(ref working,1600);
            Check(working.Benefit==340&&working.Income==2740,"working household allowance");
            HousingJob.SettleAccount(ref working,1600,false);
            Check(working.Homeless&&working.Arrears==0&&working.Savings==440,"arrears settled before deposit");
            HousingJob.SettleAccount(ref working,1600,false);
            Check(!working.Homeless&&working.Rent==740&&working.Savings==240,"working household regained lease");
            var priced=new Household{Workers=1,Unit=1,Income=2400,Tax=200,Essentials=1800,Members=2};
            HousingJob.SupportRent(ref priced,1600,true);
            Check(priced.Benefit==0,"no allowance for workers in a gentrifying area");
            priced.Workers=0;HousingJob.SupportRent(ref priced,1600,true);
            Check(priced.Benefit>0,"allowance without work in a gentrifying area");
            var stable=new Household{Workers=1,Unit=1,Income=5000,Essentials=4800};
            HousingJob.SupportRent(ref stable,1600);
            Check(stable.Benefit==0,"allowance stops at income ceiling");
            back=new Household{Tenure=2,Income=1800,Essentials=1200,Housing=200,Members=2,Savings=5000};
            HousingJob.SettleAccount(ref back,q.Rent,false);
            Check(back.Homeless,"no home below 40% of the asking rent");
            var supported=new Household{Tenure=2,Unit=1,Income=1100,Essentials=1100,Housing=200,Members=2,Arrears=120};
            HousingJob.SupportRent(ref supported,1600);
            Check(supported.Benefit==740&&supported.Income==1840,"housing support charged as benefits");
            HousingJob.SettleAccount(ref supported,1600,false);
            Check(supported.Homeless&&supported.Arrears==0&&supported.Savings==420,"arrears before lease");
            HousingJob.SettleAccount(ref supported,1600,false);
            Check(!supported.Homeless&&supported.AgreedRent==740&&supported.Savings==220,"supported household enters real lease");
            q.RentGrowth=10;
            Check(q.Gentrifying && !Choose(HousingChoice.AskFive),"rising rent and active lease");
            h.MonthsLeft=0; h.AgreedRent=0;
            Check(Choose(HousingChoice.AskFive) && h.MonthsLeft==1 && h.AgreedRent==0,"landlord resists discounts");
            market.Units=125; h.MonthsLeft=0;
            Check(Choose(HousingChoice.AskFive) && h.AgreedRent==1520,"vacancy lever");
            var highCost=new Household{Unit=1,Members=1,Income=1200,Essentials=1200,Transport=150};
            HousingJob.SupportRent(ref highCost,2500);
            Check(highCost.Benefit==1150&&highCost.NetIncome-highCost.Essentials-highCost.Transport==1000,
                "floor supplement covers only the gap after transport");
            var capped=new Household{Unit=1,Members=1,Income=1200,Essentials=1200,Transport=900};
            HousingJob.SupportRent(ref capped,2500);
            Check(capped.Benefit==1350,"floor supplement cannot cover an unlimited fare");
            var large=new Household{Members=4,Unit=1,Income=1800,Essentials=1800};
            HousingJob.SupportRent(ref large,3000);
            Check(large.Benefit==1200&&large.Income==3000,"large household support cap");
            var early=new Household{Members=2,Unit=1,Income=2600,Essentials=1700,Housing=1600,
                Rent=1600,AgreedRent=1600,Deposit=1200,Arrears=600,MonthsLeft=3};
            var notice=early;notice.Missed=2;
            Check(!HousingJob.TryPrevention(ref notice,1600)&&notice.Missed==2&&notice.Rent==1600,
                "prevention cannot reset an existing eviction notice");
            Check(HousingJob.TryPrevention(ref early,1600)&&early.Rent==750&&early.Arrears==600&&
                early.Deposit==1200,"affordable lease before default");
            early.Housing=early.Rent;
            for(int k=0;k<6;k++)HousingJob.SettleAccount(ref early,1600,false);
            Check(early.Arrears==0&&early.Missed==0&&early.Savings==300&&early.Paid==750,"prevented default cash flow");
            early.Essentials=2200;early.Savings=0;
            Check(!HousingJob.TryPrevention(ref early,1600),"no unfunded rent discount");
            var atRisk=new Household{Unit=1,Members=1,Income=2000,Essentials=1000,Housing=1300,
                AgreedRent=1300,Rent=1300,Deposit=1300,MonthsLeft=9};
            HousingJob.SettleAccount(ref atRisk,1300,false);
            Check(HousingJob.TryHardshipLease(ref atRisk,1300)&&atRisk.Arrears==300&&atRisk.Paid==1000&&
                atRisk.Deposit==1300&&atRisk.AgreedRent==900&&atRisk.Missed==1,"first missed bill");
            atRisk.Housing=atRisk.Rent;
            for(int k=0;k<3;k++)HousingJob.SettleAccount(ref atRisk,1300,false);
            Check(!atRisk.Insecure&&atRisk.Arrears==0&&atRisk.Savings==0,"lease repays arrears");
            atRisk.Missed=1;atRisk.Arrears=6000;
            Check(!HousingJob.TryHardshipLease(ref atRisk,1300),"unsustainable lease rejected");
            atRisk.Arrears=4800;
            Check(HousingJob.TryHardshipLease(ref atRisk,1300)&&atRisk.MonthsLeft==12&&atRisk.Rent==600&&
                atRisk.Arrears==4800,"long repayment plan must preserve principal");
            atRisk.Housing=atRisk.Rent;
            for(int k=0;k<12;k++)HousingJob.SettleAccount(ref atRisk,1300,false);
            Check(atRisk.Arrears==0&&!atRisk.Homeless&&atRisk.Savings==0,"twelve payments settle the balance");
            UnityEngine.Debug.Log("Housing terms checks passed. Leases, purchases, missed bills, foreclosure and rehousing.");
        }
#endif

        void EnsureBudgets(int wanted)
        {
            if (households.IsCreated && households.Length >= wanted) return;
            int n = PopulationCapacity(wanted);
            // Room for one household per person, of which about half is used.
            // Clearing it would make the system hold the unused part too.
            var next = new NativeArray<Household>(n, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            if (households.IsCreated)
            {
                NativeArray<Household>.Copy(households, next, ledgerCount);
                households.Dispose();
                priorHouseholds.Dispose();
            }
            households = next;
            priorHouseholds = new NativeArray<Household>(n, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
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
                        Anchor=p.Anchor, Baseline=p.Baseline, Prior=p.Prior, Form=p.Form, Price=p.Price, Rent=p.Rent, OpeningRent=p.OpeningRent,
                        Area=p.Area, MarketPressure=p.Pressure
                    };
                    // Older saves have neither the area nor the pressure.
                    unpriced |= p.Area == 0;
                }
            }
            int parts=RestorePartitions(n);
            void LoadAccounts(int part){
                var target=households.AsSpan();
                int first=(int)((long)n*part/parts),end=(int)((long)n*(part+1)/parts);
                for(int i=first;i<end;i++)target[i]=State.Accounts[i].Restore();
            }
            if(parts==1)LoadAccounts(0);
            else System.Threading.Tasks.Parallel.For(0,parts,LoadAccounts);
            ledgerCount = n;
            if (State.HousingHistory != null)
                System.Array.Copy(State.HousingHistory, history, math.min(12,State.HousingHistory.Length));
            State.Accounts = null;
            State.Properties = null;
            State.HousingHistory = null;
        }

        // The constructor of each transit network sets this while a city loads.
        internal bool Attaching;
        internal bool opening, resumed;
        bool unpriced;
        // Today's traffic on each road from the save. Planning the day again
        // after its growth would measure a different one, and tomorrow's trips
        // and land values start from it.
        byte[] savedTraffic;
        // The morning and evening queues that drivers expected on each road,
        // then the traffic, land value and mood of each lot, and whether the
        // streets are due for a new measurement. Null in older saves.
        byte[] savedForecast;

        // Keep saved prices, jobs and traffic through any transit attachment
        // during loading. A later edit appraises homes as usual.
        void ReopenDay(bool advance)
        {
            bool restored = !propertyQuotes.IsCreated && State.Properties != null, attaching = Attaching;
            Attaching = false;
            opening = !advance && (restored || opening && attaching);
            if (restored) savedTraffic = LoadTraffic();
            if (!opening) savedTraffic = null;
            KeepTraffic();
        }

        byte[] LoadTraffic()
        {
            var all = new byte[map.Length];
            resumed = !string.IsNullOrEmpty(State.RoadTraffic);
            var saved = !resumed ? null : System.Convert.FromBase64String(State.RoadTraffic);
            State.RoadTraffic = null;
            int next = 0;
            for (int i = 0; i < map.Length; i++)
            {
                // Saves leave out unchanged surveyed buildings. They only aged.
                if (map[i].mapped && map[i].age == 0 && map[i].level > 0 && map[i].lotParent == 0 && Grid.Zoned(map[i].kind))
                {
                    var t = map[i];
                    t.age = (int)(math.hash(new uint2((uint)i, 47u)) % 180) + State.Day;
                    map[i] = t;
                }
                if (map[i].kind == Kind.Road)
                {
                    // Older saves only have the roads that the player built.
                    all[i] = saved != null && next < saved.Length ? saved[next] : (byte)math.clamp(map[i].traffic, 0, 100);
                    next++;
                }
            }
            int lots = 0;
            for (int i = 0; i < map.Length; i++) if (map[i].lotParent == 0) lots++;
            savedForecast = saved != null && saved.Length == 3 * next + 3 * lots + 1 ? saved[next..] : null;
            return all;
        }

        // After the streets are measured and before anyone plans a trip.
        void KeepForecast()
        {
            if (savedTraffic == null || savedForecast == null) return;
            int next = 0;
            for (int i = 0; i < map.Length; i++) if (map[i].kind == Kind.Road)
            {
                var s = sites[i];
                s.Queues.ExpectedAM = savedForecast[next++]; s.Queues.ExpectedPM = savedForecast[next++];
                sites[i] = s;
            }
            for (int i = 0; i < map.Length; i++) if (map[i].lotParent == 0)
            {
                var t = map[i];
                int traffic = savedForecast[next++], value = savedForecast[next++], mood = savedForecast[next++];
                // KeepTraffic has the traffic on the roads themselves.
                if (t.kind == Kind.Road) traffic = t.traffic;
                if (t.traffic == traffic && t.value == value && t.mood == mood) continue;
                t.traffic = traffic; t.value = value; t.mood = mood; map[i] = t;
            }
            // Tonight's changes reach the streets when they would have.
            counts[3] = savedForecast[next] & 1;
            stableParcels = (savedForecast[next] & 2) != 0;
        }

        void KeepTraffic()
        {
            if (savedTraffic == null) return;
            for (int i = 0; i < map.Length; i++)
                if (map[i].kind == Kind.Road) { var t = map[i]; t.traffic = savedTraffic[i]; map[i] = t; }
        }

        string SaveTraffic()
        {
            var roads = new System.Collections.Generic.List<byte>();
            for (int i = 0; i < map.Length; i++) if (map[i].kind == Kind.Road) roads.Add((byte)math.clamp(map[i].traffic, 0, 100));
            for (int i = 0; i < map.Length; i++) if (map[i].kind == Kind.Road) { roads.Add(sites[i].Queues.ExpectedAM); roads.Add(sites[i].Queues.ExpectedPM); }
            for (int i = 0; i < map.Length; i++) if (map[i].lotParent == 0)
            {
                var t = map[i];
                roads.Add((byte)math.clamp(t.traffic, 0, 100)); roads.Add((byte)t.value); roads.Add((byte)t.mood);
            }
            bool due = counts[3] != 0;
            for (int j = 0; j < counts[4] && !due; j++) due = sites[buildings[j]].Basis != Site.Fingerprint(map[buildings[j]]);
            roads.Add((byte)((due ? 1 : 0) | (stableParcels ? 2 : 0)));
            return System.Convert.ToBase64String(roads.ToArray());
        }

        HousingJob PrepareFinances(int day, bool advance, int population, out bool initializeHistory)
        {
            // Moves can leave a household of one in any flat.
            int capacity = population;
            bool first = !propertyQuotes.IsCreated;
            bool restored = first && State.Properties != null;
            initializeHistory = first && !restored;
            restored = opening && !advance;
            if (restored) KeepForecast();
            // A loaded city needs its neighborhood marks before it budgets.
            if (first) { InitFinances(capacity); Mark(day); }
            else EnsureBudgets(capacity);
            // Flats under contract follow from the listings alone, whether or not
            // anyone looked at the market. Read them before the accounts turn over.
            Homes.Promise();
            var old = households;
            households = priorHouseholds;
            priorHouseholds = old;
            bool settle = advance && day % 30 == 0;
            var result = stats[0];
            var job=new HousingJob {
                ParisPrices=PriceBenchmarks(), ParisRentRelief=ParisPricing?.policy==true,
                Map=map, Sites=sites, People=residents, Active=buildings, RailAccess=railAccess, Stops=stops, Previous=old,
                Next=households, Properties=propertyQuotes,
                Count=counts[4], PreviousCount=ledgerCount, Rates=State.Rates, HousingAid=State.HousingAid,
                Pass=State.TransitPass, Tariffs=State.BusTariffs, Settle=settle, Edit=!advance, Restored=restored,
                LeaseWard=State.compact.Grant(day),
                MapSide=size,CenterX=State.civic.centerX,CenterZ=State.civic.centerZ,
                Premium=State.economy.activePremium,Demand=result.ResidentialDemand,
                Vacancy=100 * math.max(0,result.Homes - result.Population) / math.max(1,result.Homes)
            };
            Book.Configure(ref job,day);
            return job;
        }

        void PublishFinances(int day, bool settle, bool initializeHistory)
        {
            KeepTraffic();
            RestoreDay();
            var result = stats[0];
            Market = marketTotals[0];
            ledgerCount = Market.Households;
            if (settle)
            {
                for (int i=11; i>0; i--) history[i]=history[i-1];
                history[0]=Market;
            }
            else if (initializeHistory || day==0) history[0]=Market;
            int support = Market.AidPaid + Market.Benefits;
            result.Policies += support;
            result.Expenses += support;
            result.Net -= support;
            stats[0]=result;
        }

        void CaptureFinances(CityState snapshot)
        {
            snapshot.HousingHistory=(MarketReport[])history.Clone();
            Book.Capture(snapshot);gridMarket.SaveRecent(snapshot);
            snapshot.RoadTraffic=SaveTraffic();
            snapshot.Accounts=new HouseholdRecord[ledgerCount];
            int parts=RestorePartitions(ledgerCount);
            void CopyAccounts(int part){
                var source=Ledger;
                int end=(part+1)*source.Length/parts;
                for(int j=part*source.Length/parts;j<end;j++)snapshot.Accounts[j]=new HouseholdRecord(source[j]);
            }
            if(parts==1)CopyAccounts(0);
            else System.Threading.Tasks.Parallel.For(0,parts,CopyAccounts);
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
                    Home=i, Anchor=p.Anchor, Baseline=p.Baseline, Prior=p.Prior, Form=p.Form, Price=p.Price, Rent=p.Rent, OpeningRent=p.OpeningRent,
                    Area=p.Area, Pressure=p.MarketPressure
                };
            }
        }

        void DisposeFinances()
        {
            Book?.Dispose();
            if (unrest.IsCreated) unrest.Dispose();
            if (propertyQuotes.IsCreated) propertyQuotes.Dispose();
            if (priceBenchmarks.IsCreated) priceBenchmarks.Dispose();
            if (marketTotals.IsCreated) marketTotals.Dispose();
            if (priorHouseholds.IsCreated) priorHouseholds.Dispose();
            if (households.IsCreated) households.Dispose();
        }
    }
}
