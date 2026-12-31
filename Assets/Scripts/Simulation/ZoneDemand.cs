using Unity.Mathematics;

namespace Haven
{
    // Values are percentages. The same lookup drives permits, growth and the HUD.
    [System.Serializable]
    public partial struct ZoneDemand
    {
        public int3 Homes;
        public int2 Shops, Offices, Industry;

        internal static int Bands(Tile t)=>t.income!=0?1<<(t.income-1):t.rules.bands==0?7:t.rules.bands;
        internal static int Market(Tile t){
            int mask=Bands(t);
            // Earlier business lots used three price tiers. Budget and standard
            // serve the basic market, premium serves the advanced market.
            return (mask&3)==0?2:(mask&4)==0?1:0;
        }
        public int For(Tile t){
            if(t.kind==Kind.Homes){
                int mask=Bands(t);
                return (((mask&1)!=0?Homes.x:0)+((mask&2)!=0?Homes.y:0)+((mask&4)!=0?Homes.z:0))/math.countbits((uint)mask);
            }
            var values=Catalog.Office(t)?Offices:t.kind==Kind.Industry?Industry:Shops;
            int market=Market(t);
            return market==1?values.x:market==2?values.y:(values.x+values.y)/2;
        }
    }

    internal partial struct Network
    {
        // Allocate unrestricted homes and businesses across their allowed groups.
        // Hold fractions until the final calculation so small lots don't skew a tier.
        float3 residents;
        float advancedShops,advancedOffices,advancedIndustry;

        public void AddHomes(Tile t){
            Population+=t.people;
            int mask=ZoneDemand.Bands(t);
            float share=(float)t.people/math.countbits((uint)mask);
            if((mask&1)!=0)residents.x+=share;
            if((mask&2)!=0)residents.y+=share;
            if((mask&4)!=0)residents.z+=share;
        }
        public void AddJobs(Tile t,int jobs){
            int market=ZoneDemand.Market(t);
            float advanced=market==0?jobs*.5f:market==2?jobs:0;
            if(t.kind==Kind.Industry){Industry+=jobs;advancedIndustry+=advanced;}
            else if(Catalog.Office(t)){Offices+=jobs;advancedOffices+=advanced;}
            else {Shops+=jobs;advancedShops+=advanced;}
        }

        static int AfterTax(float pressure,int rate){
            int change=math.max(0,20-rate)-math.max(0,rate-20)*5/2;
            return math.clamp((int)math.min(100f,pressure)+change,0,100);
        }
        const float WorkforceShare=.6f;
        internal const int OutsideJobs=48;
        internal static int Workers(int residents)=>(int)(residents*WorkforceShare);
        const float RetailRatio=.26f,OfficeRatio=.14f,IndustryRatio=.38f;
        const float OutsideRetail=20,OutsideOffices=16,OutsideIndustry=38;
        // Aggregate the model's demand before taxes, response curves or
        // percentage clamps. The halves of each commercial market sum to one.
        internal static int4 SupplyTarget(int residents,int jobs)=>new int4(
            (int)math.round((jobs+OutsideJobs)/WorkforceShare),
            (int)math.round(residents*RetailRatio+OutsideRetail),
            (int)math.round(residents*OfficeRatio+OutsideOffices),
            (int)math.round(residents*IndustryRatio+OutsideIndustry));
        int Housing(float people,int rate,int band){
            float workers=people*3*WorkforceShare;
            // The permitted mix describes existing supply. The group budget
            // describes the kind of home residents can afford to look for.
            float pressure=25f*(3f*Groups.Residents[band]-Groups.People)/(Population+48f);
            return AfterTax(50+90*(Jobs+OutsideJobs-workers)/(115+workers)+pressure,rate);
        }
        // The outside market and new arrivals spend at par. Existing
        // residents contribute once, weighted by their group's order index.
        internal float OrderBase=>Population+(Groups.purchases-100f*Groups.People)*.01f;
        internal float MarketTilt=>Groups.People==0?(residents.z-residents.x)*.5f:
            (Groups.Residents.z-Groups.Residents.x)*.35f;
        // Use the same weights in the numerator and the sum of open
        // positions. Preferences redistribute a fixed budget between sellers.
        internal int OrderWeight(Tile t){
            if(Groups.Count==0)return 100;
            int market=ZoneDemand.Market(t);
            int tilt=35*(Groups.Residents.z-Groups.Residents.x)/Groups.People;
            return market==1?100-tilt:market==2?100+tilt:100;
        }

        // Each segment competes only with its own supply. Normalize each half
        // to the former city scale and retain a small outside market for new towns.
        int2 BusinessDemand(int jobs,float advanced,int rate,int highRate,float target,float external,float baseSize,float local,float response){
            float2 people=new float2(OrderBase-MarketTilt,OrderBase+MarketTilt);
            float2 supply=2*new float2(jobs-advanced,advanced);
            float2 demand=44+response*(people*target+external-supply)/(baseSize+supply+people*local);
            return new int2(AfterTax(demand.x,rate),AfterTax(demand.y,highRate));
        }
        public ZoneDemand Measure(TaxBands rates)=>new ZoneDemand{
            Homes=new int3(Housing(residents.x,rates.Low,0),Housing(residents.y,rates.Middle,1),Housing(residents.z,rates.High,2)),
            Shops=BusinessDemand(Shops,advancedShops,rates.Shops,rates.AdvancedShops,RetailRatio,OutsideRetail,35,.11f,100),
            Offices=BusinessDemand(Offices,advancedOffices,rates.Offices,rates.AdvancedOffices,OfficeRatio,OutsideOffices,40,.16f,55),
            Industry=BusinessDemand(Industry,advancedIndustry,rates.Industry,rates.AdvancedIndustry,IndustryRatio,OutsideIndustry,60,.16f,100)
        };
    }
}
