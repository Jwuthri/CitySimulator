using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    // A network's demand is a fixed budget. Each zone's share moves it to the
    // neighborhoods whose own economy supports more homes, shops or jobs.
    public partial struct ZoneDemand
    {
        internal const int Par=1024;
        internal static ZoneDemand Even=>new ZoneDemand{Homes=Par,Shops=Par,Offices=Par,Industry=Par};
        static int3 Part(int3 demand,int3 share)=>math.min(100,(demand*share+Par/2)/Par);
        internal ZoneDemand Scaled(ZoneDemand share)=>new ZoneDemand{
            Homes=Part(Homes,share.Homes),
            Shops=Part(new int3(Shops,0),new int3(share.Shops,0)).xy,
            Offices=Part(new int3(Offices,0),new int3(share.Offices,0)).xy,
            Industry=Part(new int3(Industry,0),new int3(share.Industry,0)).xy
        };

        // A building at its permitted height cannot use more than the network's
        // own demand. The rest goes to the zones that can still build.
        internal static bool Full(Tile t)=>t.level>0&&(t.build>0||t.level>=t.potential);
        internal ZoneDemand Within(Tile t)=>!Full(t)?this:new ZoneDemand{Homes=math.min(Homes,Par),
            Shops=math.min(Shops,Par),Offices=math.min(Offices,Par),Industry=math.min(Industry,Par)};

        // Homes by income, then basic and advanced shops, offices and industry.
        internal const int Segments=9;
        internal int this[int k]{
            get=>k<3?Homes[k]:k<5?Shops[k-3]:k<7?Offices[k-5]:Industry[k-7];
            set{
                if(k<3)Homes[k]=value;
                else if(k<5)Shops[k-3]=value;
                else if(k<7)Offices[k-5]=value;
                else Industry[k-7]=value;
            }
        }
        // The segments a lot averages in For, as a mask.
        internal static int Segment(Tile t){
            if(t.kind==Kind.Homes)return Bands(t);
            int market=Market(t);
            return (market==0?3:market)<<(Catalog.Office(t)?5:t.kind==Kind.Industry?7:3);
        }

        // Work underway comes first, then existing lots, then new listings.
        // Within each, the zone with the largest share, then the map order.
        internal static ulong Rank(Tile t,int lot,ZoneDemand share)=>
            (ulong)(t.build>0?0:t.age>0?1:2)<<48|(ulong)(65535-share.For(t))<<32|(uint)lot;
    }

    internal partial struct Network
    {
        // The one demand figure of a lot. Permits, openings, height limits,
        // upgrades, lettings, forecasts and the inspector all ask here.
        internal int DemandFor(Tile t,ZoneDemand share)=>Demand.Scaled(share.Within(t)).For(t);

        // Work underway keeps its place. Others need demand and utilities.
        internal bool Admit(ulong rank,Tile t,ZoneDemand share,Permit offer,out int room){
            bool committed=rank>>48==0;
            room=0;
            if(!committed && (offer!=Permit.Ready || !CanReserve(DemandFor(t,share))))return false;
            room=openings.Reserve(t,(int)(uint)rank,committed);
            return true;
        }
    }

    [BurstCompile(CompileSynchronously=true)]
    internal partial struct ZoneShareJob:IJob
    {
        [ReadOnly] public NativeArray<int> Buildings,Counters,Districts,ZoneOf;
        [ReadOnly] public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<Zone> Zones;
        [ReadOnly] public NativeArray<ZoneEconomy> Economies;
        public NativeArray<Site> Sites;
        public NativeArray<Network> Networks;
        public NativeList<ZoneDemand> Shares;
        [ReadOnly] public NativeHashMap<int,Operations> Reports;
        public Builders Builders;

        public void Execute(){
            Split();
            AllocateOpenings();
        }

        void Split(){
            int n=Zones.Length;
            Shares.Clear();
            Shares.Resize(n,NativeArrayOptions.ClearMemory);
            if(n==0)return;
            // Lots in sixths, so that a lot open to two or three groups counts
            // the same here as in the average that ZoneDemand.For returns.
            var lots=new NativeArray<int>(n*ZoneDemand.Segments,Allocator.Temp);
            var full=new NativeArray<int>(n*ZoneDemand.Segments,Allocator.Temp);
            for(int j=0;j<Counters[4];j++){
                int lot=Buildings[j],zone=ZoneOf[lot]-1;
                if(zone<0||!Grid.Zoned(Map[lot].kind))continue;
                int mask=ZoneDemand.Segment(Map[lot]),part=6/math.countbits(mask);
                for(int k=0;k<ZoneDemand.Segments;k++)if((mask>>k&1)!=0){
                    lots[zone*ZoneDemand.Segments+k]+=part;
                    if(ZoneDemand.Full(Map[lot]))full[zone*ZoneDemand.Segments+k]+=part;
                }
            }
            var order=new NativeArray<ulong>(n,Allocator.Temp);
            for(int z=0;z<n;z++)order[z]=(ulong)Zones[z].Group<<32|(uint)z;
            order.Sort();
            var score=new NativeArray<float>(n,Allocator.Temp);
            for(int from=0,to;from<n;from=to){
                int group=(int)(order[from]>>32);
                for(to=from+1;to<n&&(int)(order[to]>>32)==group;)to++;
                var demand=Networks[group].Demand;
                var profit=MeanProfit(order,from,to);
                for(int k=0;k<ZoneDemand.Segments;k++){
                    double weight=0,sum=0,built=0;
                    for(int i=from;i<to;i++){
                        int z=(int)(uint)order[i];
                        score[z]=Score(Economies[z],k,profit);
                        weight+=lots[z*ZoneDemand.Segments+k];
                        built+=full[z*ZoneDemand.Segments+k];
                        sum+=(double)score[z]*lots[z*ZoneDemand.Segments+k];
                    }
                    // Nobody builds this yet. Compare the zones themselves.
                    bool open=weight==0;
                    if(open)for(int i=from;i<to;i++){weight++;sum+=score[(int)(uint)order[i]];}
                    double mean=sum/weight;
                    for(int i=from;i<to;i++){
                        int z=(int)(uint)order[i];
                        score[z]=mean<=0?1:(float)math.clamp(score[z]/mean,.5,2);
                    }
                    // Whatever a zone cannot take, above full demand or because its
                    // buildings are full, goes to the others in the order of their
                    // score, so that the network keeps its total.
                    bool pass=built<weight;
                    double scale=1;
                    if(demand[k]>0){
                        double low=0,high=2;
                        for(int step=0;step<30;step++){
                            scale=(low+high)*.5;
                            double total=0;
                            for(int i=from;i<to;i++){
                                int z=(int)(uint)order[i];
                                double want=math.min(100,demand[k]*score[z]*scale);
                                int stuck=pass&&!open?full[z*ZoneDemand.Segments+k]:0;
                                total+=want*(open?1:lots[z*ZoneDemand.Segments+k]-stuck)+math.min(demand[k],want)*stuck;
                            }
                            if(total<(demand[k]-1e-6)*weight)low=scale;else high=scale;
                        }
                        scale=high;
                    }
                    for(int i=from;i<to;i++){
                        int z=(int)(uint)order[i];
                        var share=Shares[z];
                        share[k]=(int)math.round(score[z]*scale*ZoneDemand.Par);
                        Shares[z]=share;
                    }
                }
            }
        }

        float3 MeanProfit(NativeArray<ulong> order,int from,int to){
            double3 profit=0,crews=0;
            for(int i=from;i<to;i++){
                var e=Economies[(int)(uint)order[i]];
                profit+=(double3)e.Profit;crews+=(double3)e.Crews;
            }
            return (float3)(profit/math.max(1,crews));
        }

        // How well a zone's own economy supports one more building. Only the
        // ratio between zones on one network matters.
        static float Score(ZoneEconomy e,int k,float3 profit){
            if(k<3){
                // Work within reach, open posts above all, then how well homes
                // here let or would let, then who can afford to live here.
                float jobs=100+e.ReachJobs+8f*e.ReachOpenings;
                float let=1-math.min(.6f,math.max(2f*e.VacantHomes/(e.Homes+50f),e.Idle/10000f));
                return jobs*let*(k==0?150-e.Strength:k==2?50+e.Strength:100);
            }
            int sector=k<5?0:k<7?2:1;
            float mean=profit[sector];
            float books=e.Crews[sector]==0?1:
                1+math.clamp((e.Profit[sector]/(float)e.Crews[sector]-mean)/(100+math.abs(mean)),-.4f,.4f);
            if(sector==0)return books*e.ReachOrders/(e.ReachShops+20f)*(k==3?150-e.Strength:50+e.Strength);
            // Offices and factories follow the people they can still hire.
            float spare=10+e.ReachJobs*.05f;
            return books*(e.ReachSeekers+spare)/(e.ReachOpenings+spare);
        }

        // Resolve competition in a fixed order before parallel permit rolls.
        void AllocateOpenings(){
            for(int j=0;j<Counters[5];j++){
                int g=Districts[j];
                var n=Networks[g];n.ResetOpenings();Networks[g]=n;
            }
            var queue=new NativeList<ulong>(256,Allocator.Temp);
            for(int j=0;j<Counters[4];j++){
                int id=Buildings[j];
                var t=Map[id];
                if(!Grid.Zoned(t.kind) || t.build==0 && t.level>0 || Sites[id].Group==0)continue;
                queue.Add(ZoneDemand.Rank(t,id,ShareOf(id)));
            }
            queue.Sort();
            for(int j=0;j<queue.Length;j++){
                int id=(int)(uint)queue[j];
                var site=Sites[id];var net=Networks[site.Group];
                var offer=Permit.Ready;
                if(Map[id].build==0){
                    Reports.TryGetValue(id,out var past);
                    offer=Builders.Ask(Map[id],net.DemandFor(Map[id],ShareOf(id)),ZoneOf[id]==0?default:Economies[ZoneOf[id]-1],net,past,out _);
                }
                if(!net.Admit(queue[j],Map[id],ShareOf(id),offer,out int room))continue;
                site.Openings=room;
                Sites[id]=site;
                Networks[site.Group]=net;
            }
        }
        ZoneDemand ShareOf(int lot)=>ZoneOf[lot]==0?ZoneDemand.Even:Shares[ZoneOf[lot]-1];
    }

    public sealed partial class CitySim
    {
        NativeList<ZoneDemand> shares;

        // Loading measures the city before anyone's job is known. Take the
        // zones again once they are, so that a loaded city shows real figures.
        void ReviewZones()=>SplitDemand(ScheduleEconomy(default)).Complete();
        Network LocalMarket(int lot){
            var net=networks[sites[lot].Group];
            net.Demand=net.Demand.Scaled(ShareAt(lot,sites[lot].Group));
            return net;
        }

        JobHandle SplitDemand(JobHandle economy){
            if(!shares.IsCreated)shares=new NativeList<ZoneDemand>(1024,Allocator.Persistent);
            return MidnightProbe.Lap(new ZoneShareJob{Buildings=buildings,Counters=counts,Districts=districts,ZoneOf=zoneOf,
                Map=map,Zones=zones.AsDeferredJobArray(),Economies=economies.AsDeferredJobArray(),
                Sites=sites,Networks=networks,Shares=shares,Reports=reports,Builders=Trade}.Schedule(economy),"zoneDemand");
        }

        // A plot that is not on the market yet belongs to the zone in its own
        // cell, or the nearest one on the street network it would join.
        internal ZoneDemand ShareAt(int lot,int group){
            int zone=ZoneNear(lot,group);
            return zone<0?ZoneDemand.Even:shares[zone];
        }
        internal int ZoneNear(int lot,int group){
            if(group==0||!shares.IsCreated)return -1;
            int count=math.min(shares.Length,zones.Length),zone=zoneOf[lot]-1;
            if(zone>=0&&zone<count&&zones[zone].Group==group)return zone;
            int best=int.MaxValue,cell=TripTimes.Cell(lot,size);
            zone=-1;
            for(int z=0;z<count;z++){
                if(zones[z].Group!=group)continue;
                int away=TripTimes.Cell(zones[z].Anchor,size)==cell?-1:Journey.Blocks(lot,zones[z].Anchor,size);
                if(away<best){best=away;zone=z;}
            }
            return zone;
        }
        internal ZoneDemand ShareOfZone(int zone)=>shares[zone];
        internal Network NetworkAt(int group)=>networks[group];
        internal int DemandAt(int lot,int group,Tile t)=>networks[group].DemandFor(t,ShareAt(lot,group));
    }
}
