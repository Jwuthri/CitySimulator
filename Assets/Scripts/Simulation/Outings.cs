using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    // Eight bytes, regenerated on load. Travel is from home in both cases.
    public readonly struct Outing
    {
        readonly int address;
        readonly ushort start;
        readonly byte stay,walk;

        internal Outing(int lot,int arrival,int duration,int minutes,bool shopping)
        {
            address=shopping?lot+1:-lot-1;
            start=(ushort)arrival;stay=(byte)duration;walk=(byte)minutes;
        }
        public bool Valid=>address!=0;
        public bool Shopping=>address>0;
        public int Lot=>math.abs(address)-1;
        public int Walk=>walk;
        public int Start=>start;
        public int End=>start+stay;
        public int Depart=>start-walk;
        public int Return=>End+walk;
        public string Label=>!Valid?"":Shopping?"Shopping":"Leisure";
        internal bool Includes(int minute)=>minute>=Depart&&minute<Return;
    }

    public partial struct Citizen
    {
        internal Outing shopVisit,parkVisit;
        // The leisure trip goes to a flat this resident has bid on.
        internal bool Viewing;
        // Transit bookings can replace estimated commutes with longer walks
        // and waits. Drop a conflicting outing rather than double-book anyone.
        bool Fits(Outing visit)
        {
            if(!visit.Valid)return false;
            if(Daytime<0)return true;
            if(visit.Depart<EndMinute+ReturnTime+5&&visit.Return>StartMinute-Outbound-5)return false;
            if(RoadArrival!=StartMinute&&visit.Return>RoadArrival-Outbound-5)return false;
            return RoadDeparture==EndMinute||visit.Depart>=RoadDeparture+ReturnTime+5;
        }
        public Outing Shopping=>Fits(shopVisit)?shopVisit:default;
        public Outing LeisureTrip=>Fits(parkVisit)?parkVisit:default;
        Outing OutingAt(int minute)=>Duty.Includes(minute)?Duty:Pickup.Includes(minute)?Pickup:shopVisit.Includes(minute)?Shopping:parkVisit.Includes(minute)?LeisureTrip:default;
        public Outing CurrentOuting(float hour)=>OutingAt(Minute(hour));
        public bool OutingTrip(float hour,out int from,out int to,out float progress)
        {
            float now=(hour*60f+1440f)%1440f;
            var visit=OutingAt((int)now);
            from=to=Home;progress=0;
            if(!visit.Valid)return false;
            from=to=DepartureLot(visit);
            if(now<visit.Start){
                to=visit.Lot;progress=(now-visit.Depart)/visit.Walk;return true;
            }
            if(now<visit.End)return false;
            from=visit.Lot;progress=(now-visit.End)/visit.Walk;return true;
        }
    }

    public sealed partial class CitySim
    {
        NativeArray<int4> nearbyOutings;
        NativeArray<int> shoppingOrders;
        void DisposeOutings(){
            if(nearbyOutings.IsCreated)nearbyOutings.Dispose();
            if(shoppingOrders.IsCreated)shoppingOrders.Dispose();
            if(viewings.IsCreated)viewings.Dispose();
        }
        // Bidders walk to the flat the day after their first offer, before the
        // final round. Read from saved listings, so a reload keeps the trip.
        // ponytail: walking distance in the core city only. Add rail bookings
        // here if suburban buyers should travel too.
        NativeHashMap<int,int> viewings;
        void PlanViewings(int day){
            if(!viewings.IsCreated)viewings=new NativeHashMap<int,int>(64,Allocator.Persistent);
            viewings.Clear();
            foreach(var a in State.ParisListings??System.Array.Empty<ParisListing>()){
                if(a.start+2!=day||a.lease)continue;
                void Tour(ParisDeal d,long address){
                    if(address>=0||d.offers==null)return;
                    foreach(var b in d.offers)viewings.TryAdd(b.buyer,(int)(-1-address));
                }
                Tour(a.purchase,a.to);Tour(a.sale,a.from);
            }
        }

        JobHandle ScheduleOutings(int day, int population, bool stable, int buildingCount,
            JobHandle operations)
        {
            if(!nearbyOutings.IsCreated)nearbyOutings=new NativeArray<int4>(map.Length,Allocator.Persistent);
            if(!socialSchedules.IsCreated||socialSchedules.Length<population){
                if(socialSchedules.IsCreated)socialSchedules.Dispose();
                socialSchedules=new NativeArray<SocialSchedule>(residents.Length,Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
            }
            PlanViewings(day);
            if(population==0)return operations;
            if(!shoppingOrders.IsCreated || shoppingOrders.Length<population){
                if(shoppingOrders.IsCreated)shoppingOrders.Dispose();
                shoppingOrders=new NativeArray<int>(residents.Length,Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
            }
            // On fixed maps the parks stay put but shops can reopen, lose
            // their last employee or change shifts without any map edit.
            var nearby=new NearbyJob{
                Map=map,Sites=sites,Buildings=buildings,Size=size,Options=nearbyOutings,
                Reports=reports,Stable=stable,Day=day,Groups=markets.AsArray(),People=residents,Orders=shoppingOrders
            }.Schedule(buildingCount,64,operations);
            return new OutingJob{Orders=shoppingOrders,Schedules=socialSchedules,Options=nearbyOutings,People=residents,Day=day,Size=size,Sites=sites,Viewings=viewings,
                Route=route,Reports=reports}.Schedule(population,128,nearby);
        }
    }

    [BurstCompile(CompileSynchronously=true)]
    internal struct NearbyJob:IJobParallelFor
    {
        [ReadOnly] public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<Site> Sites;
        [ReadOnly] public NativeArray<int> Buildings;
        public int Size;
        // Building addresses are unique. Perform one bounded search per
        // residential building, even when hundreds of families live there.
        [NativeDisableParallelForRestriction] public NativeArray<int4> Options;
        [ReadOnly] public NativeHashMap<int,Operations> Reports;
        public bool Stable;
        public int Day;
        [ReadOnly] public NativeArray<MarketGroup> Groups;
        [ReadOnly] public NativeArray<Citizen> People;
        // A building owns a disjoint range in the completed census. Positive
        // orders hold a shop address + 1, zero waits for a group, -1 stays home.
        [NativeDisableParallelForRestriction] public NativeArray<int> Orders;

        public void Execute(int index)
        {
            int home=Buildings[index];
            var tile=Map[home];
            if(tile.kind!=Kind.Homes || tile.people==0)return;
            int group=Sites[home].Group;
            int4 options=new int4(-1);
            if(Stable)options.zw=Options[home].zw;
            if(group>0){
                int x=home%Size,y=home/Size;
                for(int r=1;r<=14;r++){
                    for(int dy=-r;dy<=r;dy++){
                        int dx=r-math.abs(dy);
                        Probe(x-dx,y+dy,group,ref options);
                        if(dx>0)Probe(x+dx,y+dy,group,ref options);
                    }
                    if(options.y>=0 && (Stable||options.w>=0))break;
                }
            }
            Options[home]=options;
            var site=Sites[home];
            for(int i=0;i<tile.people;i++)Orders[site.Start+i]=0;
            for(int i=0;i<site.Groups.Count;i++){
                var g=Groups[site.FirstMarket+i];
                int n=math.min(g.Members,tile.people-g.First);
                if(n<=0)break;
                int first=site.Start+g.First;
                for(int k=0;k<n;k++)Orders[first+k]=-1;
                if(options.x<0)continue;
                // Rotate a single errand among eligible members. The group's
                // purchases are already in store demand, so a visit adds no sale.
                uint draw=math.hash(new uint3(g.Roster,(uint)Day,(uint)home));
                if(draw%10000>=54*n*g.Spending)continue;
                int store=options.x;
                if(options.y>=0){
                    int a=ZoneDemand.Market(Map[store]),b=ZoneDemand.Market(Map[options.y]);
                    int preferred=g.Band==0?1:g.Band==2?2:0;
                    if(a!=b && (a==preferred || b==preferred)){
                        if(b==preferred)store=options.y;
                    }else if((draw&65536)!=0)store=options.y;
                }
                int offset=(int)((draw>>17)%(uint)n);
                for(int k=0;k<n;k++){
                    int at=first+(offset+k)%n;
                    var c=People[at];
                    if(c.RegionalJob!=0 || c.Age<14 || c.ClinicAddress!=0 || c.RecoveryDay || c.Work==store)continue;
                    Orders[at]=store+1;
                    break;
                }
            }
        }

        void Probe(int x,int y,int group,ref int4 result)
        {
            if((uint)x>=Size||(uint)y>=Size)return;
            int lot=x+y*Size;
            var t=Map[lot];
            if(t.kind!=Kind.Park&&t.kind!=Kind.Shops&&!Catalog.Mixed(t))return;
            if(t.build>0||t.lotParent!=0||Sites[lot].Group!=group||Catalog.Venue(t))return;
            if(t.kind==Kind.Park){
                if(Stable||Catalog.Funding(t)==0)return;
                if(result.z<0)result.z=lot;
                else if(result.w<0)result.w=lot;
            }else if(result.y<0&&t.level>0&&t.power&&t.water){
                if(!Reports.TryGetValue(lot,out var shop)||shop.Bankrupt||shop.ClosingMinute<=shop.OpeningMinute)return;
                if(result.x<0)result.x=lot;
                else if(result.y<0)result.y=lot;
            }
        }
    }

    [BurstCompile(CompileSynchronously=true)]
    internal struct OutingJob:IJobParallelFor
    {
        [ReadOnly] public NativeArray<Site> Sites;
        [ReadOnly] public NativeArray<ushort> Route;
        [ReadOnly] public NativeArray<int4> Options;
        [ReadOnly] public NativeArray<int> Orders;
        [ReadOnly] public NativeHashMap<int,Operations> Reports;
        [ReadOnly] public NativeHashMap<int,int> Viewings;
        public NativeArray<Citizen> People;
        [WriteOnly] public NativeArray<SocialSchedule> Schedules;
        public int Day,Size;

        public void Execute(int index)
        {
            var c=People[index];
            c.ShowBonus=0;c.ParkPartner=0;c.match=default;c.shopVisit=c.parkVisit=c.Duty=default;c.Companion=0;c.BikeEscort=c.CarEscort=c.Viewing=false;c.Pickup=default;
            if(c.RegionalJob==0&&c.Age>=14&&c.ClinicAddress==0&&!c.RecoveryDay){
                var places=Options[c.Home];
                uint seed=math.hash(new uint3((uint)c.Id,(uint)Day,1387u));
                int shop=Orders[index]==0?Choose(places.x,places.y,c.Work,seed):Orders[index]-1;
                int park=Choose(places.z,places.w,c.Work,seed>>1);
                bool shopping=shop>=0 && (Orders[index]>0 || (seed>>3)%100<54);
                // A primary daytime park visit already provides recreation.
                bool leisure=park>=0 && (c.Work>=0||c.School>=0||c.Park<0) &&
                    (seed>>12)%100<(c.Leisure<55?75:48);
                if(shopping){
                    uint draw=math.hash(new uint2(seed,7));
                    c.shopVisit=Plan(c,shop,true,draw,default);
                    int other=shop==places.x?places.y:places.x;
                    if(!c.shopVisit.Valid&&other>=0&&other!=c.Work)
                        c.shopVisit=Plan(c,other,true,draw,default);
                }
                if(leisure)c.parkVisit=Plan(c,park,false,math.hash(new uint2(seed,11)),c.shopVisit);
                if(Viewings.TryGetValue(c.Id,out int flat)&&flat!=c.Home&&flat!=c.Work){
                    var tour=Plan(c,flat,false,math.hash(new uint2(seed,13)),c.shopVisit);
                    if(tour.Valid){c.parkVisit=tour;c.Viewing=true;}
                }
            }
            People[index]=c;
            Schedules[index]=new SocialSchedule(c);
        }

        static int Choose(int first,int second,int workplace,uint seed)
        {
            if(first==workplace)return second;
            return second>=0&&second!=workplace&&(seed&1)!=0?second:first;
        }

        Outing Plan(in Citizen c,int lot,bool shop,uint seed,Outing other)
        {
            int blocks=Journey.Distance(c.Home,lot,Size,Sites,Route);
            if(blocks>26)return default;
            int walk=math.max(3,blocks*2);
            int duration=(shop?18:32)+(int)(seed%(shop?21u:38u));
            // Construct free windows around the main trip, including both
            // walks and a rest at home. Reserve an extra transit wait margin.
            int margin=c.UsesTransit?35:12;
            int leave=c.StartMinute-c.Outbound-margin;
            int back=c.EndMinute+c.ReturnTime+margin;
            int open=shop?540:480,close=shop?1270:1230;
            if(shop){
                // Bounds here cover both walks. Only the time spent inside
                // must be between the first arrival and the last departure.
                var store=Reports[lot];
                open=math.max(open,store.OpeningMinute-walk);
                close=math.min(close,store.ClosingMinute+walk);
            }
            if(c.RoadArrival!=c.StartMinute)close=math.min(close,c.RoadArrival-c.Outbound-margin);
            if(c.RoadDeparture!=c.EndMinute)open=math.max(open,c.RoadDeparture+c.ReturnTime+margin);
            if(c.Daytime<0)back=open;
            int total=2*walk+duration;
            int best=-1,score=int.MaxValue;
            // Neighbors tend to meet in the same evening or midday windows.
            int preferred=(c.Work<0&&c.School<0?660:shop?1080:1120)+(int)((seed>>10)%151)-75;
            for(int i=0;i<4;i++){
                int lo=(i&1)==0?math.max(open,back):open;
                int hi=(i&1)==0?close:math.min(close,leave);
                if(other.Valid){
                    if(i<2)lo=math.max(lo,other.Return+12);
                    else hi=math.min(hi,other.Depart-12);
                }else if(i>=2)break;
                if(hi-lo<total)continue;
                int depart=math.clamp(preferred,lo,hi-total);
                int distance=math.abs(preferred-depart);
                if(distance<score){score=distance;best=depart;}
            }
            return best<0?default:new Outing(lot,best+walk,duration,walk,shop);
        }
    }
}
