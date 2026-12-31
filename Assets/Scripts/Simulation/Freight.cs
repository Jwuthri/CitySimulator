using Unity.Collections;
using Unity.Mathematics;

namespace Haven
{
    // The job writes one deterministic manifest shared by shop stock,
    // factory accounts and the bounded pool of visible street vehicles.
    public struct Delivery
    {
        public int Factory,Shop,Cases,Departure,Arrival;
        public int Bay,Wait,Serial; // Bay is one-based. Arrival is the shelf handoff.
        public int Unload=>Bay>0?Arrival-4:Arrival;
        public int TruckId=>-100000001-Serial;
        internal int NextFactory,NextShop; // one-based links
        public int Items=>Cases*5;
        public bool OnRoad(float minute)=>minute>=Departure && minute<Unload;
    }

    // A measured approach is scoped to one supplier and one receiving pair.
    // Store the observed travel time, never camera-dependent traffic objects.
    [System.Serializable] public struct FreightSample
    {
        public int factory,shop,bay,mate,minutes,day;
        internal bool Matches(int source,int destination,int at,int date)=>
            minutes>0&&minutes<=180&&day==date&&source==factory&&destination==shop&&at>=0&&at==bay;
    }
    public sealed partial class CityState { public FreightSample receivingSample; }

    public sealed partial class CitySim
    {
        NativeList<Delivery> deliveries;
        public int DeliveryCount=>deliveries.Length;
        public Delivery DeliveryAt(int index)=>deliveries[index];

        // Local stock is released at unloading, imports at opening. Sales lost
        // while shelves were empty are not recaptured by a later delivery.
        public int ShopStock(int lot,int minute){
            var r=Report(lot);
            if(r.Kind!=Kind.Shops||r.Bankrupt)return 0;
            return FreightLedger.Stock(r,deliveries,minute,out _);
        }
    }

    internal static class FreightLedger
    {
        internal static int Stock(Operations shop,NativeList<Delivery> shipments,int minute,out int sold){
            int demand=math.min(shop.ServiceLimit,shop.Demand);
            int stock=shop.OpeningStock+shop.Imported;
            int open=shop.OpeningMinute,close=shop.ClosingMinute;
            int available=minute<open?shop.OpeningStock:stock;
            sold=0;
            // Incoming links run from latest to earliest. At each arrival,
            // compute the largest deficit encountered before that load.
            int after=0,missed=0;
            for(int k=shop.FreightHead;k>0;){
                var d=shipments[k-1];k=d.NextShop;
                after+=d.Items;
                if(minute<d.Arrival)continue;
                available+=d.Items;
                int prior=stock+shop.LocalCases*5-after;
                missed=math.max(missed,DemandAt(demand,d.Arrival,open,close)-prior);
            }
            sold=math.clamp(DemandAt(demand,minute,open,close)-missed,0,available);
            return available-sold;
        }
        // Customers can only buy while the counter is staffed. A truck
        // arriving after closing leaves its entire load for tomorrow.
        internal static int DemandAt(int demand,int minute,int open,int close)=>
            close<=open?0:(int)((long)demand*math.clamp(minute-open,0,close-open)/(close-open));

        internal static int Appointment(int requested,int free,int opens,int closes,out bool booked){
            int dock=math.max(requested,math.max(free,opens));
            booked=requested<closes&&dock+4<=closes;
            return booked?dock+4:math.max(requested,closes);
        }

        internal static void Send(ref Operations shop,ref DailyStaff plant,int factory,int cases,
            NativeList<Delivery> shipments,int day,int blocks,int delay,int bay=-1,int opens=0,int closes=0,int free=0)
        {
            // Each plant loads a box truck in batches. Conservative clearance
            // time includes the destination approach and morning queue delay.
            int start=330+(int)(math.hash(new uint3((uint)factory,(uint)shop.Lot,(uint)day))%450);
            int duration=math.clamp((blocks+11)/12+delay,1,180);
            int prior=shop.FreightHead>0?shipments[shop.FreightHead-1].Arrival:0;
            while(cases>0){
                int load=math.min(cases,80);
                int requested=math.max(prior,start+duration);
                // Hold at the factory. A slot occupies both marked spaces until
                // the handoff. Outside the window use ordinary receiving access.
                bool booked=false;
                int end=bay>=0?Appointment(requested,free,opens,closes,out booked):requested;
                if(booked)free=end;
                var d=new Delivery{Factory=factory,Shop=shop.Lot,Cases=load,Departure=end-duration-(booked?4:0),
                    Serial=shipments.Length,Bay=booked?bay+1:0,Wait=end-requested-(booked?4:0),
                    Arrival=end,NextShop=shop.FreightHead,NextFactory=plant.FreightHead};
                shipments.Add(d);
                shop.FreightHead=plant.FreightHead=shipments.Length;
                cases-=load;prior=end;start=math.min(1150,d.Departure+4);
            }
        }
    }
}

#if UNITY_EDITOR
namespace Haven
{
    public static class FreightChecks
    {
        public static void Verify(){
            void Check(bool ok,string reason){
                if(!ok)throw new System.InvalidOperationException("Freight check failed. "+reason);
            }
            using var shipments=new NativeList<Delivery>(4,Allocator.Temp);
            var shop=new Operations{Kind=Kind.Shops,Lot=90,LocalCases=20,Demand=100,firstShift=32,lastShift=80};
            // A noon delivery leaves morning demand unmet. Even with ample
            // incoming stock those missed sales do not count towards profit.
            shop.Crew.Output=1000;
            shipments.Add(new Delivery{Shop=90,Factory=30,Cases=20,Departure=700,Arrival=720});
            shop.FreightHead=1;
            Check(FreightLedger.Stock(shop,shipments,719,out int sold)==0&&sold==0,"sale before truck");
            Check(FreightLedger.Stock(shop,shipments,720,out sold)==100&&sold==0,"unload once");
            Check(FreightLedger.Stock(shop,shipments,1440,out sold)==33&&sold==67,"late deliveries limit sales");
            shop.firstShift=48;
            Check(FreightLedger.Stock(shop,shipments,960,out sold)==50&&sold==50,"midday opening lost morning sales");
            shop.firstShift=24;shop.lastShift=48;
            Check(FreightLedger.Stock(shop,shipments,1440,out sold)==100&&sold==0,"truck sold stock after closing");
            shipments.Clear();shop.FreightHead=0;
            var plant=new DailyStaff();
            FreightLedger.Send(ref shop,ref plant,30,181,shipments,1,70,2);
            Check(shipments.Length==3 && shipments[0].Cases==80&&shipments[2].Cases==21,"box truck capacity");
            Check(plant.FreightHead==3&&shop.FreightHead==3&&shipments[2].NextFactory==2&&
                shipments[2].NextShop==2&&shipments[2].Arrival>shipments[1].Arrival,"order links");
            var map=Bay.Generate(true);
            using var city=new CitySim(map,Grid.N);
            int total=0;
            for(int i=0;i<city.DeliveryCount;i++){
                var d=city.DeliveryAt(i);total+=d.Cases;
                Check(d.Departure<d.Arrival&&d.Arrival<1440&&d.Cases>0&&d.Cases<=80,"trip window");
                Check(city.Report(d.Factory).Kind==Kind.Industry&&city.Report(d.Shop).Kind==Kind.Shops,"wrong terminals");
            }
            int supplied=0,received=0;
            for(int j=0;j<city.BuildingCount;j++){
                var r=city.Report(city.BuildingId(j));
                if(r.Kind==Kind.Industry)supplied+=r.LocalCases;
                if(r.Kind!=Kind.Shops)continue;
                received+=r.LocalCases;
                Check(city.ShopStock(r.Lot,1440)==r.ClosingStock,"stock reconciliation");
            }
            Check(total>0&&total==supplied&&total==received,"case conservation");
            UnityEngine.Debug.Log($"Freight checks passed. {city.DeliveryCount} trips, {total} cases. Arrival times, stock and shortage.");
        }
    }
}
#endif
