using Unity.Burst;
using Unity.Burst.Intrinsics;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    [BurstCompile(CompileSynchronously = true)]
    internal struct DevelopmentJob : IJobChunk
    {
        public ComponentTypeHandle<Parcel> Parcels;
        // Id is a unique, immutable map index. A worker only reads and writes its
        // own parcel's cell. Neighbor effects come from the completed network pass.
        [NativeDisableParallelForRestriction] public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<Site> Sites;
        [ReadOnly] public NativeArray<Network> Networks;
        [ReadOnly] public NativeArray<int> Stress, ZoneOf;
        [ReadOnly] public NativeArray<byte> Unrest;
        [ReadOnly] public NativeArray<ZoneDemand> Shares;
        [ReadOnly] public NativeArray<ZoneEconomy> Economies;
        [ReadOnly] public NativeArray<int> Active, ActivePrefix, Counters;
        // Empty lots that changed today.
        public NativeList<int>.ParallelWriter Land;
        public int Day;
        public TaxBands Rates;
        public bool Advance, Moved;

        public void Execute(in ArchetypeChunk chunk, int unfilteredChunkIndex, bool useEnabledMask, in v128 chunkEnabledMask)
        {
            var parcels = chunk.GetNativeArray(ref Parcels);
            // Parcel entities are created in map order and never migrate archetypes.
            // Skip vacant chunks and jump directly to the occupied cells on daily ticks.
            int first = parcels[0].Id;
            // Empty land only changes with its neighbors.
            bool land = Counters[11] != 0;
            bool sparse = Advance && !land && parcels[chunk.Count - 1].Id == first + chunk.Count - 1;
            int begin = sparse ? ActivePrefix[first] : 0;
            int end = sparse ? ActivePrefix[first + chunk.Count] : chunk.Count;
            for (int ordinal = begin; ordinal < end; ordinal++)
            {
                int i = sparse ? Active[ordinal] - first : ordinal;
                Parcel p = parcels[i];
                Tile t = Map[p.Id];
                if (t.lotParent != 0 || Advance && !land && t.kind == Kind.Empty) continue;
                if (t.kind == Kind.Road) t.riders = 0;
                Site site = Sites[p.Id];
                Network net = Networks[site.Group];
                // The network's demand as this neighborhood sees it.
                var demand=net.Demand;
                var share=ZoneOf[p.Id]==0?ZoneDemand.Even:Shares[ZoneOf[p.Id]-1];
                net.Demand=demand.Scaled(share);
                var before=t;
                Assess(ref t, site, net, p.Id);
                if(Advance&&t.kind==Kind.Empty){
                    if(t.pollution!=before.pollution||t.value!=before.value||t.mood!=before.mood||t.park!=before.park||
                        t.health!=before.health||t.education!=before.education||t.power!=before.power||t.water!=before.water){
                        Map[p.Id]=t;Land.AddNoResize(p.Id);
                    }
                    continue;
                }
                net.Demand=demand.Scaled(share.Within(t));
                if(Advance&&t.kind==Kind.Road&&!t.mapped)t.age=math.min(300,t.age+1+math.clamp(t.traffic,0,100)/32);
                t.jobs = 0; // The employment pass rebooks all retained workers.

                if (Grid.Zoned(t.kind))
                {
                    // The builders started or finished a level after the last review.
                    if(Advance&&t.level>p.Level){p.Level=t.level;p.Age=t.age;}
                    // The housing office can clear a site after its plans fail.
                    if (!Advance || Moved && t.kind==Kind.Homes && p.Residents!=t.people || t.level==0 && p.Level>0)
                    {
                        p.Level = math.clamp(t.level, 0, t.rules.Levels);
                        // Below zero, a refused plot waits for new plans.
                        p.Age = t.level==0 ? t.age : math.max(0, t.age);
                        p.Distress = math.max(0, t.distress);
                        p.Residents = t.kind == Kind.Homes && t.build == 0 ?
                            math.clamp(t.people, 0, t.mapped ? math.max(Catalog.Capacity(t), t.people) : Catalog.Capacity(t)) : 0;
                    }
                    else if (t.mapped && p.Level > 0) p.Age = t.age + 1;
                    else if (t.build == 0) Develop(ref p, ref t, net);

                    t.level = p.Level;
                    t.age = p.Age;
                    t.distress = p.Distress;
                    t.people = p.Residents;
                    parcels[i] = p;
                }
                else
                {
                    if(t.kind!=Kind.Road)t.age=0;
                    t.distress=t.people=0;
                }
                Map[p.Id] = t;
            }
        }

        // Without a neighborhood to measure, the nearest workplace stands in for
        // the jobs within reach.
        internal static int NearWork(Site s)=>math.max(0,10-s.WorkDistance/2);
        internal static int LocationValue(Tile t,Site s,out int park,out int health,out int school,int work,out int utilities){
            park = t.park ? 6 + s.Park / 8 : 0;
            health = t.health ? 4 + s.Clinic / 15 : 0;
            school = t.education ? 4 + s.School / 15 : 0;
            utilities = (t.power ? 5 : 0) + (t.water ? 4 : 0);
            return 22 + math.min(15, s.Retail / 8) + (t.connected ? 6 : 0) + park + health + school + work + s.Coast + utilities
                        - s.Pollution / 2 - s.Traffic / 6;
        }

        internal struct MoodParts {
            internal int greenery,care,school,taxes,traffic,jobs,pollution,utilities,design,protest,block;
            internal int Total=>76+greenery+care+school+taxes+traffic+jobs+pollution+utilities+design+protest+block;
        }
        internal static MoodParts Contributions(Tile t,Site s,Network net,int rate,int park,int health,int school,int unrest){
            return new MoodParts{protest=-unrest,
                greenery=park/2,care=health/2,school=school/2,
                taxes=math.max(0,20-rate)/2-math.max(0,rate-20)*2,traffic=-s.Traffic/7,
                jobs=t.kind==Kind.Industry?0:-math.clamp(18-30*net.Jobs/math.max(1,net.Population),0,18),
                pollution=-s.Pollution/(t.kind==Kind.Industry?10:3),
                utilities=(t.power?0:-24)+(t.water?0:-26)+(t.connected?0:-18),
                block=t.BlockMood,design=4*t.quality-t.condition.damage/3+(t.build==0&&(!Grid.Zoned(t.kind)||t.level>0)?t.siteScore.Mood:0)
            };
        }
        void Assess(ref Tile t, Site s, Network net, int id)
        {
            t.group = s.Group;
            t.connected = s.Group != 0;
            t.park = s.Park > 0;
            t.health = s.Clinic > 0;
            t.education = s.School > 0;
            t.pollution = s.Pollution;
            t.traffic = s.Traffic;

            // Under a shortage each neighborhood experiences deterministic rotating outages.
            net.UtilitiesAt(id,Day,out t.power,out t.water);

            int work=ZoneOf[id]==0?NearWork(s):Economies[ZoneOf[id]-1].WorkValue;
            int value=LocationValue(t,s,out int park,out int health,out int school,work,out int utilities);
            int mood=Contributions(t,s,net,Rates.For(t),park,health,school,Unrest[id]).Total;
            if (t.kind == Kind.Industry)
            {
                // Industry values workforce training and freight access over scenic amenities.
                value = 54 + school + work + utilities + (t.connected ? 6 : 0) - s.Traffic / 7;
            }
            value += t.BlockValue + 5 * t.quality+(t.condition.repaired?5:0);
            if(t.build==0 && (!Grid.Zoned(t.kind)||t.level>0)){
                value+=t.siteScore.Value;
            }
            t.value = math.clamp(value-t.condition.damage/2, 0, 100);
            t.mood = math.clamp(mood, 0, 100);
            t.potential = Grid.Zoned(t.kind) ? (t.mapped ? t.level : DensityLimit(t, GrowthActivity(t,s,net), id)) : 0;
        }

        // Group demand can sustain more floors on an active frontage. A
        // weak market delays expansion without evicting existing occupants.
        internal static int GrowthActivity(Tile t,Site site,Network net){
            if(net.Groups.Count==0 || t.kind==Kind.Industry)return site.Retail;
            int local=t.kind==Kind.Homes && site.Groups.Count>0 ? site.Groups.Spending : net.Groups.Spending;
            int support=(local-100+net.Demand.For(t)-50)/4;
            return math.max(0,site.Retail+math.clamp(support,-16,16));
        }

        static int DensityLimit(Tile t,int retail,int id){
            if(t.level>0&&Viability.Protected(t))return t.level;
            DensityInputs(t,retail,id,out int activity,out int value);
            return math.min(t.rules.Levels,math.max(t.level,math.min(activity,value)));
        }
        internal static void DensityInputs(Tile t,int retail,int id,out int limit,out int valueLimit)
        {
            // Retail clusters seed centers while purely residential neighborhoods
            // retain their houses. Variation in each lot's suitability breaks up
            // rings of identical heights and leaves gaps between towers.
            uint lot = math.hash(new uint2((uint)id, 109u));
            int activity = retail + (int)(lot % 45) - 22;
            limit = activity < 31 ? 1 : activity < 70 ? 2 : activity < 113 ? 3 : 4;
            if (activity >= 136 && (lot >> 16) % 100 < 32) limit = 5;
            if (t.kind == Kind.Industry) limit = t.education ? 5 : 3;
            valueLimit = math.clamp(1 + (t.value - 31) / 12, 1, 5);
        }

        // Mature frontage attracts builders first. Use only completed network
        // fields here, since other workers can be updating neighboring tiles.
        internal static int FrontagePace(int retail,bool park,int traffic,int pollution){
            return math.clamp(85+math.min(30,retail*3)+(park?10:0)-traffic/5-pollution/4,55,125);
        }
        // How many people stay in a building. Above this the latest arrivals leave town.
        internal static int Keeps(Tile t,int calm,int stress)
        {
            int capacity = Catalog.Capacity(t);
            int fulfillment = math.clamp(calm + 25 - stress, 0, 100);
            if (!t.connected || (!t.power && !t.water)) fulfillment = 0;
            else if (!t.power || !t.water) fulfillment /= 2;
            // Underletting slows admissions. The economic review alone never
            // moves an existing tenant out to meet the reduced target.
            return t.condition.closed>0?math.min(capacity,(Catalog.PhysicalCapacity(t)*fulfillment+50)/100):(capacity*fulfillment+50)/100;
        }
        void Develop(ref Parcel p, ref Tile t, Network net)
        {
            p.Age++;
            int demand = net.Demand.For(t);
            bool supplied = t.connected && t.power && t.water;
            // A protest costs mood, but those who march are staying.
            int calm = t.mood + Unrest[p.Id];
            // Independent by tile and date, invariant to worker count and chunk order.
            uint roll = math.hash(new uint2((uint)p.Id, (uint)Day)) % 10000;
            if (p.Level == 0)
            {
                // Builders bid for bare lots after this review.
                p.Distress = 0;
                return;
            }
            else
            {
                Viability.Advance(ref t,demand);
                bool vacant = t.declineCause==Viability.NoTenant;
                bool distressed = !supplied || calm < 22 || vacant;
                if(distressed){
                    if(p.Distress==0)t.declineSince=Day;
                    if(!vacant)t.declineCause=(byte)(!t.connected?1:!t.power?2:!t.water?3:4);
                }
                p.Distress = distressed ? p.Distress + 1 : math.max(0, p.Distress - 2);
                if(p.Distress==0){t.declineCause=0;t.declineSince=0;}
                if(t.condition.damage>0)return;
                if (!Viability.Protected(t)&&p.Distress >= 75 && roll < 320 && t.condition.daysLeft==0)
                {
                    p.Level--;
                    p.Distress = p.Age = 0;
                    t.condition=default;
                    if(p.Level==0)t.declineCause=0;
                    // No crew works here, but the next review still waits a month.
                    else{p.Age=Catalog.Duration(t);t.condition.relief=30;}
                }
            }

            if (t.rules.Planned && t.level!=p.Level)t.rules.SetHeight(ref t.wings,p.Level);
            if (t.kind != Kind.Homes) return;
            t.level = p.Level;
            if (t.condition.notice > 0) return;
            int capacity = Catalog.Capacity(t);
            int target = Keeps(t, calm, Stress[p.Id]);
            // A second weak month slows new lettings before any floors close.
            if(t.condition.Weak>=60&&t.condition.Weak<90&&target>p.Residents)
                target=math.min(target,math.max(p.Residents,capacity*9/10));
            if(target>p.Residents&&ZoneOf[p.Id]!=0&&roll<Economies[ZoneOf[p.Id]-1].Idle)target=p.Residents;
            int pace = math.max(1, capacity / 16);
            p.Residents = math.clamp(p.Residents + math.clamp(target - p.Residents, -pace, pace), 0, capacity);
        }
    }

    [BurstCompile(CompileSynchronously = true)]
    internal struct CensusJob : IJob
    {
        public NativeArray<Tile> Map;
        public NativeArray<Network> Networks;
        [WriteOnly] public NativeArray<CityStats> Results;
        [ReadOnly] public NativeList<MarketGroup> Markets;
        [ReadOnly] public NativeArray<int> Buildings, Districts;
        public NativeArray<int> Counters;
        public int Supply, Generation;
        public NativeArray<Site> Sites;
        public TaxBands Rates;
        public bool TransitPass, Filters, Outreach;

        public void Execute()
        {
            CityStats stats = default;
            Network city = default;
            int lots = 0;
            // Inherited lots do not change occupancy or level. Reuse a census
            // only while every zoned lot is fixed and every project is complete.
            Counters[8] = 1;
            stats.PowerCapacity = Generation;
            stats.WaterCapacity = Supply;
            stats.Expenses = Counters[7];
            for (int j = 0; j < Counters[4]; j++)
            {
                int i = Buildings[j];
                var t = Map[i];
                if (Sites[i].Basis != Site.Fingerprint(t)) Counters[3] = 1;
                if (t.build > 0 || (Grid.Zoned(t.kind) && (!t.mapped || t.level == 0))) Counters[8] = 0;
                // Staff-dependent costs are added to the ledger after hiring.
                if (!t.mapped && !Catalog.StaffLimited(t)){
                    int cost=Catalog.Upkeep(t);
                    stats.Expenses+=cost;stats.bills.Add(t.kind,cost);
                }
                if (t.build > 0) continue;
                if (t.kind == Kind.Industry) stats.FilterCost += 4 * t.level;
                if (Catalog.StaffLimited(t) && Catalog.Funding(t)>0) stats.OutreachCost += 85;
                if (!t.connected) stats.Disconnected++;
                if (t.connected && t.kind == Kind.Power) stats.PowerCapacity += Catalog.Supply(t);
                if (t.connected && t.kind == Kind.Water) stats.WaterCapacity += Catalog.Supply(t);
                if (Grid.Zoned(t.kind) && (!t.power || !t.water)) stats.Unserved++;
                if (Grid.Zoned(t.kind) && t.level == 0) continue;
                stats.PowerUsed += Catalog.PowerLoad(t);
                stats.WaterUsed += Catalog.WaterLoad(t);

                if (Catalog.Civic(t) && t.group != 0 && t.power && t.water)
                {
                    var district = Networks[t.group];
                    district.EmployerCount++;
                    Networks[t.group] = district;
                    stats.CivicJobs += Catalog.JobCapacity(t);
                }
                if (!Grid.Zoned(t.kind)) continue;
                stats.LandValue += t.value;
                stats.Pollution += t.pollution;
                lots++;

                Network net = Networks[t.group];
                int capacity = Catalog.Capacity(t);
                if (t.kind == Kind.Homes)
                {
                    Site site = Sites[i];
                    // A declining property may have lost its last households
                    // during development. Only complete groups still have orders.
                    while(site.Groups.Count>0){
                        var last=Markets[site.FirstMarket+site.Groups.Count-1];
                        if(last.First+last.Members<=t.people)break;
                        site.Groups.Remove(last);
                        if(t.group!=0)net.Groups.Remove(last);
                    }
                    site.Start = stats.Population;
                    site.BaseMood = t.mood;
                    Sites[i] = site;
                    stats.Population += t.people;
                    city.AddHomes(t);
                    city.Groups.Add(site.Groups);
                    stats.Homes += math.max(capacity, t.people);
                    if (t.health) stats.HealthCoverage += t.people;
                    if (t.park) stats.ParkCoverage += t.people;
                    if (t.education) stats.EducationCoverage += t.people;
                }
                if (t.power && t.water && (t.kind != Kind.Homes || Catalog.Mixed(t)))
                {
                    net.EmployerCount++;
                    city.AddJobs(t,Catalog.JobCapacity(t));
                }
                Networks[t.group] = net;
            }

            // Allocate a contiguous pool of vacancies to each connected street district.
            int offset = 0;
            for (int j = 0; j < Counters[5]; j++)
            {
                int id = Districts[j];
                Network net = Networks[id];
                net.EmployerStart = offset;
                offset += net.EmployerCount;
                net.EmployerCount = 0;
                Networks[id] = net;
            }
            stats.CommercialJobs=city.Shops;
            stats.OfficeJobs=city.Offices;
            stats.IndustrialJobs=city.Industry;
            stats.Jobs=stats.CivicJobs+city.Jobs;
            stats.LandValue /= math.max(1, lots);
            stats.Pollution /= math.max(1, lots);
            stats.ParkCoverage = 100 * stats.ParkCoverage / math.max(1, stats.Population);
            stats.EducationCoverage = 100 * stats.EducationCoverage / math.max(1, stats.Population);
            stats.HealthCoverage = 100 * stats.HealthCoverage / math.max(1, stats.Population);
            stats.TransitCost = 135 + stats.Population / 6;
            stats.Policies = (TransitPass ? stats.TransitCost : 0) + (Filters ? stats.FilterCost : 0) + (Outreach ? stats.OutreachCost : 0);
            stats.Expenses += stats.Policies;
            stats.Groups=city.Groups;
            stats.Demand=city.Measure(Rates);
            stats.ResidentialDemand=math.csum(stats.Demand.Homes)/3;
            stats.CommercialDemand=math.csum(stats.Demand.Shops)/2;
            stats.OfficeDemand=math.csum(stats.Demand.Offices)/2;
            stats.IndustrialDemand=math.csum(stats.Demand.Industry)/2;
            Results[0] = stats;
        }
    }
}
