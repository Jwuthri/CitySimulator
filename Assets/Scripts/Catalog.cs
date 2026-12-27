using System.Runtime.CompilerServices;

namespace Haven
{
    // Stable numeric choices are stored on each lot. The numeric helpers below also run in Burst.
    public static class Catalog
    {
        // Mixed use keeps a separate employee count so filling a storefront never
        // consumes a residential place or shifts the address of another family.
        public const int LastParkDesign=8;
        public static bool Venue(Tile t)=>t.kind==Kind.Park && t.design>=4 && t.design<=LastParkDesign;
        // Base costs scale with the site using the same formula as other civic lots.
        static int VenueCost(int d)=>d==4?1450:d==5?1250:d==6?900:d==7?1800:1350;
        public static bool Civic(Tile t)=>t.kind>=Kind.Park && t.kind<=Kind.Clinic;
        public const int PupilsPerTeacher=24;
        public static bool StaffLimited(Tile t)=>t.kind==Kind.School || t.kind==Kind.Clinic;
        public static int Funding(Tile t)=>t.serviceCut>=100?0:100-t.serviceCut;
        // Even the smallest clinic gains a whole room with each expansion.
        public static int Rooms(Tile t)=>Space(t,t.design==1?2+(t.Area-1)/4+t.quality:ServiceScale(t,t.design==3?10:5));
        public static int Posts(Tile t)=>t.kind==Kind.Clinic?Rooms(t)*3:
            Space(t,ServiceScale(t,t.kind==Kind.Park?2:t.kind==Kind.School?10:6));
        public static int Beds(Tile t)=>Rooms(t)*2;
        public static int Ambulances(Tile t)=>1+Rooms(t)/5;
        // Fill day, evening and night in turn so small teams cover peak demand first.
        public static int OnDuty(Tile t,int minute)=> (t.jobs+(minute<480?0:minute<960?2:1))/3;
        public static bool Mixed(Tile t)=>t.kind==Kind.Homes&&t.design==4;
        public static bool ForSale(Tile t)=>t.level==0 && t.build==0 && Grid.Zoned(t.kind);
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int JobCapacity(Tile t)
        {
            if(Venue(t))return ServiceScale(t,t.design==4?10:t.design==7?14:7);
            if(Civic(t))return (Posts(t)*Funding(t)+99)/100;
            if(t.level<=0)return 0;
            if(Mixed(t))return Space(t,Scale(t,5+t.level));
            return t.kind==Kind.Shops||t.kind==Kind.Industry?Capacity(t):0;
        }
        public static int FilledJobs(Tile t)=>Mixed(t)||Civic(t)?t.jobs:t.kind==Kind.Shops||t.kind==Kind.Industry?t.people:0;
        // Shared halls and open space make each additional tile worth half
        // a floor plate. Keep one construction bill and one operating budget.
        static int Scale(Tile t,int units)=>units+(units*(t.Area-1)+1)/2;
        static int ServiceScale(Tile t,int units)=>units+units*(t.Area-1+2*t.quality)/8;
        public static int Price(Tile t)=>t.kind==Kind.Parking?t.Area*(t.decks==1?320:850*t.decks):Scale(t,BasePrice(t));
        static int BasePrice(Tile t)
        {
            if(Venue(t))return VenueCost(t.design);
            int basePrice=CitySim.Price(t.kind);
            if(Grid.Zoned(t.kind)){
                int premium=t.income==1?-6:t.income==3?32:0;
                return basePrice+(t.design==1?5:t.design==2?32:t.design==3?59:Mixed(t)?76:0)+premium;
            }
            return t.design==1?basePrice*55/100:t.design==3?basePrice*185/100:basePrice;
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int Capacity(Tile t)=>Space(t,Scale(t,BaseCapacity(t)));
        // Extra floor area adds space on top of the normal development level.
        // A modest redesign keeps the base allocation of the existing lot.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static int Space(Tile t,int capacity){
            if(!t.wings.Custom)return capacity;
            int extra=Unity.Mathematics.math.clamp(t.wings.Units-256,0,2048);
            return capacity+capacity*extra/1024;
        }
        static int BaseCapacity(Tile t)
        {
            int l=t.level;
            if(l<=0)return 0;
            if(t.design==0)return CitySim.Capacity(t.kind,l);
            if(t.kind==Kind.Homes){
                if(t.design==1)return 3+l;
                if(Mixed(t))return 6+l*12;
                return t.design==2?16+l*10:10+l*14;
            }
            if(t.kind==Kind.Shops)return t.design==1?5+l*3:t.design==2?14+18*l:13+8*l;
            if(t.kind==Kind.Industry)return t.design==1?6+5*l:t.design==2?12+6*l:20+17*l;
            return 0;
        }
        public static int Duration(Tile t)
        {
            if(t.kind==Kind.Empty||t.kind==Kind.Road||t.kind==Kind.Parking)return 0;
            if(Venue(t))return t.design==4?16:t.design==6?10:13;
            if(t.kind==Kind.Park)return t.design==1?4:6;
            if(Grid.Zoned(t.kind))return (t.design>=3?14:t.design==2?12:7)+(t.income==3?2:0);
            return t.design==1?6:t.design==3?14:9;
        }
        public static int Upkeep(Tile t)
        {
            int full=FullUpkeep(t);
            if(!Civic(t)||Venue(t))return full;
            if(Funding(t)==0)return 0;
            if(!StaffLimited(t))return (full*Funding(t)+99)/100;
            // One fifth keeps the facility open. Vacant posts cost nothing.
            int posts=Posts(t);
            return full*(posts+4*Unity.Mathematics.math.min(t.jobs,JobCapacity(t)))/(5*posts);
        }
        public static int FullUpkeep(Tile t)
        {
            if(t.kind==Kind.Parking)return t.Area*t.decks*6;
            if(Venue(t))return ServiceScale(t,VenueCost(t.design)/20);
            int cost=CitySim.Upkeep(t.kind);
            return ServiceScale(t,t.design==1?cost*6/10:t.design==3?cost*18/10:cost);
        }
        public static int Supply(Tile t)
        {
            if(t.kind!=Kind.Water&&t.kind!=Kind.Power)return 0;
            return ServiceScale(t,t.design==1?780:t.design==3?3600:1800)*Funding(t)/100;
        }
        public static int Radius(Tile t)
        {
            if(Venue(t))return (t.design==4?14:t.design==6?7:10)+2*t.quality;
            int range=t.kind==Kind.Clinic?14:t.kind==Kind.School?13:5;
            int radius=(t.design==1?(range*2+1)/3:t.design==3?(range*3+1)/2:range)+2*t.quality;
            return t.kind==Kind.Park?(radius*Funding(t)+99)/100:radius;
        }
        public static int Reach(Tile t,bool outreach){
            if((!StaffLimited(t) && t.kind!=Kind.Park) || Funding(t)==0)return 0;
            return Radius(t)+(outreach && t.kind!=Kind.Park?5:0);
        }
        // Use doubled coordinates for half-tile centers on even-sized sites.
        public static bool InRange(int dx2,int dz2,int radius){
            return dx2*dx2+dz2*dz2<=4*radius*radius;
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int PowerLoad(Tile t)
        {
            if(Funding(t)==0)return 0;
            if(t.design==0)return Grid.Zoned(t.kind)?Scale(t,CitySim.PowerLoad(t.kind,t.level)):ServiceScale(t,CitySim.PowerLoad(t.kind,t.level));
            int c=Capacity(t);
            if(t.kind==Kind.Homes)return 1+c/8+(Mixed(t)?2+JobCapacity(t)/5:0);
            if(t.kind==Kind.Shops)return 2+c/5;
            if(t.kind==Kind.Industry)return 4+c/(t.design==3?2:4);
            return ServiceScale(t,CitySim.PowerLoad(t.kind,t.level)*(t.design+1)/3);
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int WaterLoad(Tile t)
        {
            if(Funding(t)==0)return 0;
            if(t.design==0)return Grid.Zoned(t.kind)?Scale(t,CitySim.WaterLoad(t.kind,t.level)):ServiceScale(t,CitySim.WaterLoad(t.kind,t.level));
            int c=Capacity(t);
            if(t.kind==Kind.Homes)return 2+c/6+(Mixed(t)?2+JobCapacity(t)/8:0);
            if(t.kind==Kind.Shops)return 2+c/(t.design==3?4:8);
            if(t.kind==Kind.Industry)return 3+c/5;
            return ServiceScale(t,CitySim.WaterLoad(t.kind,t.level)*(t.design+1)/3);
        }
        static int TierRate(int income,int baseRate)=>income==1?baseRate*3/4:income==3?baseRate*3/2:baseRate;
        public static int TaxYield(Tile t)=>TierRate(t.income,t.kind==Kind.Homes?7:14);
        public static int ShopTaxYield(Tile t)=>TierRate(t.income,14);
        public static int Emissions(Tile t)
        {
            int n=6+5*t.level;
            return t.design==1?n/2:t.design==2?n*2/3:t.design==3?n*3/2:n;
        }
        public static string Choice(Kind k,int d)
        {
            if(k==Kind.Parking)return d==1?"Parking lot":"Parking garage";
            if(d==0)return "Auto";
            switch(k){
                case Kind.Homes:return d==1?"House":d==2?"Apartment":d==3?"Condo":"Mixed-use";
                case Kind.Shops:return d==1?"Retail":d==2?"Office":"Hotel";
                case Kind.Industry:return d==1?"Workshop":d==2?"Warehouse":"Factory";
                case Kind.Park:return d==1?"Garden":d==2?"City park":d==3?"Sports court":d==4?"Stadium":d==5?"Theater":d==6?"Cinema":d==7?"Casino":"Museum";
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
                if(Venue(t))return "Framework";
                if(t.kind==Kind.Park)return t.design==3?"Court surface":"Landscaping";
                if(t.kind==Kind.Power||t.kind==Kind.Water)return "Installation";
                return "Framework";
            }
            return stage==3?"Finishing":"Complete";
        }
    }
}
