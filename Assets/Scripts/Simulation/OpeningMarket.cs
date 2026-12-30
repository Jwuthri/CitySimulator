using Unity.Mathematics;

namespace Haven
{
    // Forecast one opening wave per connected street district. The outside
    // market supports a new town before it has residents or employers.
    internal partial struct Network
    {
        internal ZoneDemand openings;
        internal bool CanReserve(int demand)=>Generation>PowerLoad && Supply>WaterLoad && demand>=CitySim.DemandFloor;
        internal void ResetOpenings(){
            int homes=64+Jobs/12, jobs=56+Population/16;
            openings=new ZoneDemand{
                Homes=Demand.Homes*homes/100,
                Shops=Demand.Shops*jobs/100,
                Offices=Demand.Offices*jobs/100,
                Industry=Demand.Industry*jobs/100
            };
        }
    }

    public partial struct ZoneDemand
    {
        // Split flexible projects proportionally across eligible segments.
        // A project that cannot fit leaves all places for smaller proposals.
        internal int Reserve(Tile t,int address,bool committed){
            int need=CitySim.OpeningSize(t);
            bool homes=t.kind==Kind.Homes;
            if(!homes && t.rules.bands!=0 && t.income==0)t.income=t.rules.Tier((uint)address);
            int market=Market(t);
            int mask=homes?Bands(t):market==0?3:market;
            int3 pool=homes?Homes:new int3(Catalog.Office(t)?Offices:t.kind==Kind.Industry?Industry:Shops,0);
            int3 eligible=math.select(int3.zero,pool,(new int3(1,2,4)&mask)!=0);
            int available=math.csum(eligible);
            if(available==0 || !committed && available<need)return available;
            need=math.min(need,available);
            int a=(int)((long)need*eligible.x/available);
            int b=(int)((long)need*(eligible.x+eligible.y)/available);
            pool-=new int3(a,b-a,need-b);
            if(homes)Homes=pool;
            else if(Catalog.Office(t))Offices=pool.xy;
            else if(t.kind==Kind.Industry)Industry=pool.xy;
            else Shops=pool.xy;
            return available;
        }
    }

    public sealed partial class CitySim
    {
        internal static int OpeningSize(Tile t){
            t.level=1;
            return Catalog.Capacity(t);
        }
        internal int Openings(int id)=>sites[id].Openings;
    }
}
