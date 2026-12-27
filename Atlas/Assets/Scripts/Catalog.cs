namespace Haven
{
    // Stable numeric choices are stored on each lot. The numeric helpers below also run in Burst.
    public static class Catalog
    {
        public static int Price(Tile t)
        {
            int basePrice=CitySim.Price(t.kind);
            if(Grid.Zoned(t.kind)){
                int premium=t.income==1?-6:t.income==3?32:0;
                return basePrice+(t.design==1?5:t.design==2?32:t.design==3?59:0)+premium;
            }
            return t.design==1?basePrice*55/100:t.design==3?basePrice*185/100:basePrice;
        }
        public static int Capacity(Tile t)
        {
            int l=t.level;
            if(l<=0)return 0;
            if(t.design==0)return CitySim.Capacity(t.kind,l);
            if(t.kind==Kind.Homes){
                if(t.design==1)return 3+l;
                return t.design==2?16+l*10:10+l*14;
            }
            if(t.kind==Kind.Shops)return t.design==1?5+l*3:t.design==2?14+18*l:13+8*l;
            if(t.kind==Kind.Industry)return t.design==1?6+5*l:t.design==2?12+6*l:20+17*l;
            return 0;
        }
        public static int Duration(Tile t)
        {
            if(t.kind==Kind.Empty||t.kind==Kind.Road)return 0;
            if(t.kind==Kind.Park)return t.design==1?4:6;
            if(Grid.Zoned(t.kind))return (t.design==3?14:t.design==2?12:7)+(t.income==3?2:0);
            return t.design==1?6:t.design==3?14:9;
        }
        public static int Upkeep(Tile t)
        {
            int cost=CitySim.Upkeep(t.kind);
            return t.design==1?cost*6/10:t.design==3?cost*18/10:cost;
        }
        public static int Supply(Tile t)
        {
            if(t.kind!=Kind.Water&&t.kind!=Kind.Power)return 0;
            return t.design==1?780:t.design==3?3600:1800;
        }
        public static int Radius(Tile t)
        {
            int range=t.kind==Kind.Clinic?14:t.kind==Kind.School?13:5;
            return t.design==1?(range*2+1)/3:t.design==3?(range*3+1)/2:range;
        }
        public static int PowerLoad(Tile t)
        {
            if(t.design==0)return CitySim.PowerLoad(t.kind,t.level);
            int c=Capacity(t);
            if(t.kind==Kind.Homes)return 1+c/8;
            if(t.kind==Kind.Shops)return 2+c/5;
            if(t.kind==Kind.Industry)return 4+c/(t.design==3?2:4);
            return CitySim.PowerLoad(t.kind,t.level)*(t.design+1)/3;
        }
        public static int WaterLoad(Tile t)
        {
            if(t.design==0)return CitySim.WaterLoad(t.kind,t.level);
            int c=Capacity(t);
            if(t.kind==Kind.Homes)return 2+c/6;
            if(t.kind==Kind.Shops)return 2+c/(t.design==3?4:8);
            if(t.kind==Kind.Industry)return 3+c/5;
            return CitySim.WaterLoad(t.kind,t.level)*(t.design+1)/3;
        }
        public static int TaxYield(Tile t)
        {
            int baseRate=t.kind==Kind.Homes?7:14;
            return t.income==1?baseRate*3/4:t.income==3?baseRate*3/2:baseRate;
        }
        public static int Emissions(Tile t)
        {
            int n=6+5*t.level;
            return t.design==1?n/2:t.design==2?n*2/3:t.design==3?n*3/2:n;
        }
        public static string Choice(Kind k,int d)
        {
            if(d==0)return "Auto";
            switch(k){
                case Kind.Homes:return d==1?"House":d==2?"Apartment":"Condo";
                case Kind.Shops:return d==1?"Retail":d==2?"Office":"Hotel";
                case Kind.Industry:return d==1?"Workshop":d==2?"Warehouse":"Factory";
                case Kind.Park:return d==1?"Garden":d==2?"City park":"Sports court";
                case Kind.Power:return d==1?"Solar":d==2?"Wind":"Geothermal";
                case Kind.Water:return d==1?"Well":d==2?"Tower":"Treatment";
                case Kind.School:return d==1?"Primary":d==2?"Academy":"College";
                case Kind.Clinic:return d==1?"Clinic":d==2?"Hospital":"Medical center";
                default:return k.ToString();
            }
        }
        public static string Tier(Kind k,int i)
        {
            if(i==0)return "Mixed";
            if(k==Kind.Homes)return i==1?"Low":i==2?"Middle":"High";
            return i==1?"Budget":i==2?"Standard":"Premium";
        }
        public static int Progress(Tile t)=>t.build==0?100:100-100*t.build/Duration(t);
        // The last construction day always shows finishing, including four-day gardens.
        public static int Stage(Tile t)
        {
            int p=Progress(t);
            return t.build==0?4:t.build==1||p>=77?3:p>=40?2:p>=20?1:0;
        }
        public static string Phase(Tile t)=>Phase(t,Stage(t));
        public static string Phase(Tile t,int stage)
        {
            if(stage==0)return "Site preparation";
            if(stage==1)return t.kind==Kind.Park?"Groundwork":"Foundations";
            if(stage==2){
                if(t.kind==Kind.Park)return t.design==3?"Court surface":"Landscaping";
                if(t.kind==Kind.Power||t.kind==Kind.Water)return "Installation";
                return "Framework";
            }
            return stage==3?"Finishing":"Complete";
        }
    }
}
