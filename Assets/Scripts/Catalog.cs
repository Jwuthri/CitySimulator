using System.Runtime.CompilerServices;

namespace Haven
{
    // Stable numeric choices are stored on each lot. The numeric helpers below also run in Burst.
    public static class Catalog
    {
        // Mixed use keeps a separate employee count so filling a storefront never
        // consumes a residential place or shifts the address of another family.
        public const int LastParkDesign=8; // Last ticketed venue
        public static int LastDesign(Kind k)=>k==Kind.Road?OneWay:k==Kind.Homes?6:k==Kind.Park?10:k==Kind.Waste?4:
            k==Kind.Offices || k>=Kind.Shops&&k<=Kind.Clinic?5:3;
        public static bool Depot(Tile t)=>t.kind==Kind.Parking&&t.lotParent==0&&t.design==3;
        public static int DepotSlots(Tile t)=>!Depot(t)?0:t.parcel.Active?new DepotYard(t).count:t.Area*4;
        public static bool Business(Kind k)=>k==Kind.Shops||k==Kind.Industry||k==Kind.Offices;
        // Preserve the two office model IDs already present on older commercial lots.
        public static bool Office(Tile t)=>t.kind==Kind.Offices || t.kind==Kind.Shops&&(t.design==2||t.design==5);
        public static bool Offered(Kind k,int d){
            if(d==0 || (k!=Kind.Shops && k!=Kind.Offices))return true;
            return (d==2||d==5)==(k==Kind.Offices);
        }
        public const int Avenue=3, Pedestrian=6, OneWay=7;
        public static int RoadSpeed(int d)=>d==Pedestrian?5:d==OneWay?40:d==Avenue?50:d==4?60:d==1?15:d==2?20:30;
        public static int RoadFlow(int d)=>d==Pedestrian?0:d==OneWay?120:d==1?45:d==2?75:d==3?140:d==4?190:100;
        public static int RoadFlow(in Tile t)=>t.lanes==0?RoadFlow(t.design):LaneLayout.Flow(t.lanes);
        public static int RoadCost(int d)=>d==Pedestrian?18:d==OneWay?32:d==1?12:d==2?22:d==3?55:d==4?95:d==5?48:CitySim.Price(Kind.Road);
        // Road turns store outgoing and incoming headings in two bits each
        // (N, E, S, W). Keep side turns open at junctions, including elbows.
        public static bool CanDrive(in Tile from,in Tile to,int dir)=>
            !from.submergedRoad&&!to.submergedRoad&&DirectionAllows(from,to,dir);
        public static bool DirectionAllows(in Tile from,in Tile to,int dir)=>
            from.design!=Pedestrian && to.design!=Pedestrian &&
            (from.design!=OneWay || (from.turns>>2)!=(dir^2)) &&
            (to.design!=OneWay || (to.turns&3)!=(dir^2));
        public static bool NewBuilding(Tile t)=>t.kind==Kind.Homes?t.design>=5:
            t.design>=4 && (Business(t.kind)||StaffLimited(t));
        public static bool Venue(Tile t)=>t.kind==Kind.Park && t.design>=4 && t.design<=LastParkDesign;
        // Base costs scale with the site using the same formula as other civic lots.
        static int VenueCost(int d)=>d==4?1450:d==5?1250:d==6?900:d==7?1800:1350;
        public static bool Civic(Tile t)=>t.kind>=Kind.Park && t.kind<=Kind.Clinic || Response(t.kind);
        public static bool ServiceSite(Kind k)=>k==Kind.School||k==Kind.Clinic||k==Kind.Power||k==Kind.Water||Response(k);
        public const int PupilsPerTeacher=24;
        public static bool StaffLimited(Tile t)=>StaffLimited(t.kind);
        public static bool StaffLimited(Kind k)=>k==Kind.School || k==Kind.Clinic || Response(k);
        public static bool Response(Kind kind)=>kind>=Kind.Waste && kind<=Kind.Fire;
        public static int UnitsPerWorker(Kind kind)=>kind==Kind.Waste?120:kind==Kind.Police?90:75;
        public static bool Landfill(Tile t)=>t.kind==Kind.Waste&&t.design==4;
        public static int Storage(Tile t)=>Unity.Mathematics.math.max(1,t.Area)*(24000+8000*t.quality);
        public static int ReadyCapacity(Tile t){
            if(t.build!=0||!t.connected||!t.power||!t.water)return 0;
            int staffed=Unity.Mathematics.math.min(t.jobs,JobCapacity(t))*UnitsPerWorker(t.kind);
            return Landfill(t)?Unity.Mathematics.math.clamp(Storage(t)-t.refuse,0,staffed):staffed;
        }
        // One unit per resident or filled job. Workshops need extra collection and fire cover.
        public static int ServiceDemand(Tile t,Kind service){
            if(t.lotParent!=0||t.build!=0||!Grid.Zoned(t.kind))return 0;
            int load=t.people+(Mixed(t)?t.jobs:0);
            return t.kind==Kind.Industry && service!=Kind.Police?2*load:load;
        }
        public static bool Independent(Tile t)=>t.kind==Kind.School&&t.privateSchool&&t.design!=5&&!t.mapped;
        public static int Funding(Tile t)=>Independent(t)?100:Unity.Mathematics.math.max(0,100-Unity.Mathematics.math.max((int)t.serviceCut,t.departmentCut));
        // Even the smallest clinic gains a whole room with each expansion.
        public static int Rooms(Tile t){
            if(t.parcel.Active)return ServiceScale(t,t.design==1?2:t.design==3?10:t.design==4?3:t.design==5?14:5);
            int rooms=t.design==1?2+(t.Area-1)/4+t.quality:ServiceScale(t,t.design==3?10:t.design==4?3:t.design==5?14:5);
            // Reserve one whole room for each paid upgrade even on a small floor plate.
            return t.rules.Planned?Space(t,rooms-t.quality)+t.quality:Space(t,rooms);
        }
        public static int Posts(Tile t)=>Response(t.kind)?ServiceScale(t,t.design==1?4:t.design==3?12:8):
            t.kind==Kind.Clinic?Rooms(t)*3:
            ServiceSpace(t,t.kind==Kind.Park?2:t.kind==Kind.School?(t.design==4?6:t.design==5?18:10):6);
        // Hospitals and health campuses have dedicated three-bed wards.
        public static int Beds(Tile t)=>Rooms(t)*(t.design==2||t.design==5?3:2);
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
            int posts=Mixed(t)?Space(t,Scale(t,5+t.level))*DistrictPlan.BusinessFloors(t):Business(t.kind)?Capacity(t):0;
            return posts>0?Unity.Mathematics.math.max(1,posts-t.condition.suspended):0;
        }
        public static int FilledJobs(Tile t)=>Mixed(t)||Civic(t)?t.jobs:Business(t.kind)?t.people:0;
        // Shared halls and open space make each additional tile worth half
        // a floor plate. Keep one construction bill and one operating budget.
        static int Scale(Tile t,int units)=>t.parcel.Active?ParcelScale(units,t.parcel.Plate):units+(units*(t.Area-1)+1)/2;
        static int ParcelScale(int units,int metres)=>(units*(256+metres)+256)/512;
        static int ServiceSpace(Tile t,int units){
            int scaled=ServiceScale(t,units);
            return t.parcel.Active?scaled:Space(t,scaled);
        }
        static int ServiceScale(Tile t,int units){
            if(!t.parcel.Active||!ServiceSite(t.kind))return units+units*(t.Area-1+2*t.quality)/8;
            // Keep the catalogue's diminishing returns, using occupied floors
            // instead of the address tile or the parcel's bounding rectangle.
            int floor=t.wings.Area(t);
            int baseUnits=floor>=256?units:Unity.Mathematics.math.max(1,units*floor/256);
            int extra=Unity.Mathematics.math.max(0,floor-256);
            return units==0?0:baseUnits+(int)((long)units*extra/2048)+
                Unity.Mathematics.math.max(t.quality,units*t.quality/4);
        }
        public static int Price(Tile t){
            if(Depot(t))return 780+(t.parcel.Active?(t.parcel.area+255)/256:t.Area)*180;
            if(t.kind==Kind.Parking)return t.Area*(t.decks==1?320:850*t.decks);
            int price=t.parcel.Active?ParcelScale(BasePrice(t),t.parcel.area):Scale(t,BasePrice(t));
            if(t.parcel.Active&&ServiceSite(t.kind))
                return price+(int)((long)BasePrice(t)*t.wings.Area(t)/2048);
            return StaffLimited(t)&&t.rules.Planned?Space(t,price):price;
        }
        static int BasePrice(Tile t)
        {
            if(t.kind==Kind.Road)return t.lanes==0?RoadCost(t.design):LaneLayout.Price(t.lanes)*t.RoadWidth/16;
            if(Venue(t))return VenueCost(t.design);
            int basePrice=CitySim.Price(t.kind);
            if(Grid.Zoned(t.kind)){
                int premium=t.income==1?-6:t.income==3?32:0;
                return basePrice+(NewBuilding(t)?(t.design==LastDesign(t.kind)?96:17):t.design==1?5:t.design==2?32:t.design==3?59:Mixed(t)?76:0)+premium;
            }
            if(t.kind==Kind.Waste&&t.design==4)return basePrice*2;
            if(t.design==4||t.design==9)return basePrice*3/4;
            if(t.design==5||t.design==10)return basePrice*5/2;
            return t.design==1?basePrice*55/100:t.design==3?basePrice*185/100:basePrice;
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static int PhysicalCapacity(Tile t)=>Space(t,Scale(t,BaseCapacity(t)));
        public static int Capacity(Tile t){
            int full=PhysicalCapacity(t);
            if(t.kind==Kind.Homes&&t.condition.guestBeds>0)
                full=Unity.Mathematics.math.max(t.people,full-t.condition.guestBeds);
            int closed=Unity.Mathematics.math.max(t.condition.closed,t.condition.unsafeSpace);
            if(closed<=0||Viability.Protected(t))return full;
            return Unity.Mathematics.math.max(1,full-Unity.Mathematics.math.clamp(closed,0,full/2));
        }
        // Extra floor area adds space on top of the normal development level.
        // A modest redesign keeps the base allocation of the existing lot.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static int Space(Tile t,int capacity){
            if(!t.wings.Custom)return capacity;
            if(t.rules.Planned&&capacity>0){
                // One standard floor plate (160 cells) gives catalogue capacity.
                int quarters=t.wings.QuarterUnits;
                if(t.shellPlate>0&&t.parcel.Active)quarters=4*(int)((long)t.wings.Area(t)*256/Unity.Mathematics.math.max(1,t.parcel.Plate));
                int scaled=capacity*Unity.Mathematics.math.min(4096,384+quarters)/1024;
                // A tower design on a short lot must also fit its occupied floors.
                if(Grid.Zoned(t.kind))scaled=Unity.Mathematics.math.min(scaled,(t.parcel.Active?quarters*t.parcel.Plate/1024:quarters*t.Area/4)/(t.kind==Kind.Homes?16:12));
                return Unity.Mathematics.math.max(1,scaled);
            }
            int extra=Unity.Mathematics.math.clamp(t.wings.Units-256,0,2048);
            return capacity+capacity*extra/1024;
        }
        static int BaseCapacity(Tile t)
        {
            int l=t.level;
            if(l<=0)return 0;
            if(t.design==0)return CitySim.Capacity(t.kind,l);
            if(t.kind==Kind.Homes){
                if(t.design==5)return 6+3*l;
                if(t.design==6)return 15+18*l;
                if(t.design==1)return 3+l;
                if(Mixed(t))return 6+l*12;
                return t.design==2?16+l*10:10+l*14;
            }
            if(t.kind==Kind.Shops||t.kind==Kind.Offices)return t.design==4?7+6*l:t.design==5?20+21*l:t.design==1?5+l*3:t.design==2?14+18*l:13+8*l;
            if(t.kind==Kind.Industry)return t.design==4?4+4*l:t.design==5?16+14*l:t.design==1?6+5*l:t.design==2?12+6*l:20+17*l;
            return 0;
        }
        public static int Duration(Tile t)
        {
            if(t.kind==Kind.Empty||t.kind==Kind.Road||t.kind==Kind.Parking)return 0;
            if(Venue(t))return t.design==4?16:t.design==6?10:13;
            if(t.kind==Kind.Park)return t.design==10?11:t.design==1?4:6;
            if(t.design>=4&&!Mixed(t))return t.design==LastDesign(t.kind)?16:8;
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
        // Rounded cumulative differences telescope over a stroke, including
        // fractional endpoint cells. Keep the interval after a profile upgrade.
        internal static int RoadShare(Tile t,int rate){
            if(t.roadCm<=0)return rate;
            long start=(long)t.roadStartCm*rate+800;
            return (int)((start+(long)t.roadCm*rate)/1600-start/1600);
        }
        public static int FullUpkeep(Tile t)
        {
            if(Independent(t))return 0;
            if(t.kind==Kind.Road)return t.raised.Upkeep+RoadShare(t,t.lanes!=0?LaneLayout.Upkeep(t.lanes)+(t.corridor==20?1:0):t.design==4?4:t.design==Avenue||t.design==5||t.design==OneWay?2:1);
            if(Depot(t))return 45+(t.parcel.Active?(t.parcel.area+255)/256:t.Area)*12;
            if(t.kind==Kind.Parking)return t.Area*t.decks*6;
            if(t.garden!=0)return 2+t.gardenCost;
            if(Venue(t))return ServiceScale(t,VenueCost(t.design)/20);
            int cost=CitySim.Upkeep(t.kind);
            int upkeep=ServiceScale(t,t.design==4||t.design==9?cost*3/4:t.design==5||t.design==10?cost*5/2:t.design==1?cost*6/10:t.design==3?cost*18/10:cost);
            return t.rules.Planned&&!(t.parcel.Active&&ServiceSite(t.kind))?Space(t,upkeep):upkeep;
        }
        public static int Supply(Tile t)
        {
            if(t.kind!=Kind.Water&&t.kind!=Kind.Power)return 0;
            return ServiceScale(t,t.design==4?1250:t.design==5?4900:t.design==1?780:t.design==3?3600:1800)*Funding(t)/100;
        }
        public static int Radius(Tile t)
        {
            if(Venue(t))return (t.design==4?14:t.design==6?7:10)+2*t.quality;
            int range=t.kind==Kind.Waste?18:t.kind==Kind.Fire?12:t.kind==Kind.Police||t.kind==Kind.Clinic?14:t.kind==Kind.School?13:5;
            int radius=t.garden!=0?3+t.gardenScore/15:(t.design==9?4:t.design==10?11:t.design==4?range-2:t.design==5?range+10:t.design==1?(range*2+1)/3:t.design==3?(range*3+1)/2:range)+2*t.quality;
            return t.kind==Kind.Park?(radius*Funding(t)+99)/100:radius;
        }
        public static int Reach(Tile t,bool outreach){
            if((!StaffLimited(t) && t.kind!=Kind.Park) || Funding(t)==0||t.gardenShut)return 0;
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
            if(t.kind==Kind.Shops||t.kind==Kind.Offices)return 2+c/5;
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
            if(t.kind==Kind.Shops||t.kind==Kind.Offices)return 2+c/(t.design==3?4:8);
            if(t.kind==Kind.Industry)return 3+c/5;
            return ServiceScale(t,CitySim.WaterLoad(t.kind,t.level)*(t.design+1)/3);
        }
        static int TierRate(int income,int baseRate)=>income==1?baseRate*3/4:income==3?baseRate*3/2:baseRate;
        public static int TaxYield(Tile t)=>TierRate(t.income,t.kind==Kind.Homes?7:14);
        public static int ShopTaxYield(Tile t)=>TierRate(t.income,14);
        public static int Emissions(Tile t)
        {
            int n=6+5*t.level;
            return t.design==4?n/4:t.design==5?n*3/4:t.design==1?n/2:t.design==2?n*2/3:t.design==3?n*3/2:n;
        }
        public static string Choice(Kind k,int d)
        {
            if(k==Kind.Parking)return d==3?"Bus depot":d==1?"Parking lot":"Parking garage";
            if(k==Kind.Road)return d==Pedestrian?"Pedestrian":d==OneWay?"One-way":d==1?"Gravel":d==2?"Local":d==3?"Avenue":d==4?"Arterial":d==5?"Bike lanes":"Street";
            if(d==0)return "Auto";
            switch(k){
                case Kind.Homes:return d==5?"Row houses":d==6?"High-rise":d==1?"House":d==2?"Apartment":d==3?"Condo":"Mixed-use";
                case Kind.Offices:
                case Kind.Shops:return d==4?"Market":d==5?"Office tower":d==1?"Retail":d==2?"Office":"Hotel";
                case Kind.Industry:return d==4?"Printworks":d==5?"Tech plant":d==1?"Workshop":d==2?"Warehouse":"Factory";
                case Kind.Park:return d==9?"Grove":d==10?"Water plaza":d==1?"Garden":d==2?"City park":d==3?"Sports court":d==4?"Stadium":d==5?"Theater":d==6?"Cinema":d==7?"Casino":"Museum";
                case Kind.Power:return d==4?"Biomass":d==5?"Gas plant":d==1?"Solar":d==2?"Wind":"Geothermal";
                case Kind.Water:return d==4?"Cisterns":d==5?"Desalination":d==1?"Well":d==2?"Tower":"Treatment";
                case Kind.School:return d==4?"Preschool":d==5?"University":d==1?"Primary":d==2?"Academy":"College";
                case Kind.Waste:return d==4?"Landfill":d==1?"Collection yard":d==2?"Recycling depot":"Recovery plant";
                case Kind.Police:return d==1?"Police post":d==2?"Police station":"Headquarters";
                case Kind.Fire:return d==1?"Fire post":d==2?"Fire station":"Rescue center";
                case Kind.Clinic:return d==4?"Urgent care":d==5?"Health campus":d==1?"Clinic":d==2?"Hospital":"Medical center";
                default:return k.ToString();
            }
        }
        public static string AllowedTiers(Tile t){
            if(Business(t.kind)){
                int market=ZoneDemand.Market(t);
                return market==1?"Basic":market==2?"Advanced":"Any market";
            }
            int mask=t.rules.bands;
            if(mask==0)return Tier(t.kind,t.income);
            string names="";
            for(int i=0;i<3;i++)if((mask&(1<<i))!=0)names+=(names.Length==0?"":" + ")+Tier(t.kind,i+1);
            return names;
        }
        public static string Tier(Kind k,int i)
        {
            if(i==0)return "Mixed";
            if(k==Kind.Homes)return i==1?"Low":i==2?"Middle":"High";
            return i==1?"Budget":i==2?"Standard":"Premium";
        }
        public static int Progress(Tile t)=>t.build==0?100:System.Math.Max(0,100-100*t.build/Duration(t));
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
