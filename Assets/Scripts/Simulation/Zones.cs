using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    // Homes and employers inside one 16 by 16 lot cell that share a street
    // network. Hiring and commuting are planned between zones, so their cost
    // follows the size of the city and not the number of residents.
    // Derived from the map every day. Nothing here is saved.
    internal struct Zone
    {
        internal const int Side=16;
        public int Group;   // Street network. Zones on different networks never trade workers.
        public int Anchor;  // The lot whose trips stand for the whole zone.
        public int People, Posts;
        // Four typical homes and workplaces, picked by size. One lot alone could
        // be next to a station that most of the zone cannot walk to.
        public int4 Homes, Jobs;
        public int Next;    // Another network in the same cell, plus one.
    }

    [BurstCompile(CompileSynchronously=true)]
    internal struct ZoneJob:IJob
    {
        [ReadOnly] public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<Site> Sites;
        [ReadOnly] public NativeArray<int> Buildings,Counters;
        public NativeArray<int> ZoneOf; // Zone index plus one for every lot. Zero has no street.
        public NativeList<Zone> Zones;
        public NativeList<ushort> Skim;
        public NativeList<ZoneTrip> Trips;
        public int Size;

        public void Execute(){
            int wide=(Size+Zone.Side-1)/Zone.Side;
            var cells=new NativeArray<int>(wide*wide,Allocator.Temp);
            var keys=new NativeList<float4x2>(256,Allocator.Temp);
            for(int i=0;i<ZoneOf.Length;i++)ZoneOf[i]=0;
            Zones.Clear();
            for(int j=0;j<Counters[4];j++){
                int lot=Buildings[j];
                var t=Map[lot];
                int group=Sites[lot].Group;
                if(group==0)continue;
                int people=t.build==0&&t.kind==Kind.Homes?t.people:0;
                int posts=t.build==0&&(Catalog.Business(t.kind)||Catalog.Mixed(t)||Catalog.Civic(t))?Catalog.JobCapacity(t):0;
                // Plots for sale count too. Builders ask what their block can reach.
                bool plot=people+posts==0;
                if(plot&&!Grid.Zoned(t.kind))continue;
                int cell=lot%Size/Zone.Side+lot/Size/Zone.Side*wide;
                int at=cells[cell];
                while(at!=0&&Zones[at-1].Group!=group)at=Zones[at-1].Next;
                if(at==0){
                    Zones.Add(new Zone{Group=group,Anchor=lot,Next=cells[cell],Homes=-1,Jobs=-1});
                    keys.Add(new float4x2(float.MaxValue));
                    cells[cell]=at=Zones.Length;
                }
                var z=Zones[at-1];
                if(plot){
                    if(z.People+z.Posts==0&&OffCentre(lot)<OffCentre(z.Anchor))z.Anchor=lot;
                    Zones[at-1]=z;ZoneOf[lot]=at;
                    continue;
                }
                if(z.People+z.Posts==0||OffCentre(lot)<OffCentre(z.Anchor))z.Anchor=lot;
                z.People+=people;z.Posts+=posts;
                var key=keys[at-1];
                if(people>0)Sample(ref z.Homes,ref key.c0,lot,Catalog.Capacity(t));
                if(posts>0)Sample(ref z.Jobs,ref key.c1,lot,posts);
                keys[at-1]=key;
                Zones[at-1]=z;
                ZoneOf[lot]=at;
            }
            for(int i=0;i<Zones.Length;i++){
                var z=Zones[i];
                if(z.Homes[0]<0&&z.Jobs[0]<0)z.Homes=z.Jobs=z.Anchor;
                if(z.Homes[0]<0)z.Homes=z.Jobs;
                if(z.Jobs[0]<0)z.Jobs=z.Homes;
                for(int k=1;k<4;k++){
                    if(z.Homes[k]<0)z.Homes[k]=z.Homes[k<2?0:k-2];
                    if(z.Jobs[k]<0)z.Jobs[k]=z.Jobs[k<2?0:k-2];
                }
                Zones[i]=z;
            }
            Skim.Resize(Zones.Length*Zones.Length,NativeArrayOptions.UninitializedMemory);
            Trips.Resize(Skim.Length,NativeArrayOptions.UninitializedMemory);
        }

        // Keep the four smallest keys. The draw is fixed per lot, so the choice
        // follows capacity and hardly moves from one day to the next.
        static void Sample(ref int4 lots,ref float4 keys,int lot,int weight){
            float key=-math.log(((math.hash(new uint2((uint)lot,881u))>>8)+1)/16777217f)/math.max(1,weight);
            int slot=0;
            for(int k=1;k<4;k++)if(keys[k]>keys[slot])slot=k;
            if(key>=keys[slot])return;
            keys[slot]=key;lots[slot]=lot;
        }

        int OffCentre(int lot)=>math.abs(lot%Size%Zone.Side*2-Zone.Side+1)+math.abs(lot/Size%Zone.Side*2-Zone.Side+1);
    }

    // One-way door-to-door minutes from every zone to every other zone on its
    // network. Zero means there is no way to get there. Skim holds what a
    // commuter would take: a short walk, or the faster of driving and transit.
    // Trips keeps each way of travelling. Both average four real home and
    // workplace pairs, and include yesterday's crowding. Rows are independent.
    [BurstCompile(CompileSynchronously=true)]
    internal struct SkimJob:IJobParallelForDefer
    {
        [ReadOnly] public NativeArray<Zone> Zones;
        [NativeDisableParallelForRestriction] public NativeArray<ushort> Skim;
        [NativeDisableParallelForRestriction] public NativeArray<ZoneTrip> Trips;
        public TripTimes Times;

        public void Execute(int from){
            int row=from*Zones.Length;
            var a=Zones[from];
            for(int to=0;to<Zones.Length;to++){
                var b=Zones[to];
                Skim[row+to]=0;Trips[row+to]=default;
                if(a.Group!=b.Group)continue;
                int walk=0,ride=0,bikes=0,drive=0,cars=0,served=0,fares=0;
                float best=0,transit=0;
                for(int k=0;k<4;k++){
                    int home=a.Homes[k],work=b.Jobs[(k+a.Anchor+b.Anchor)&3];
                    int blocks=Times.Blocks(home,work);
                    int foot=Times.Walk(home,blocks),bike=TripTimes.Cycle(blocks),car=Times.Car(home,work,blocks);
                    float service=Times.Transit(home,work,blocks,out int fare);
                    walk+=foot;
                    if(bike>0){ride+=bike;bikes++;}
                    if(car>0){drive+=car;cars++;}
                    if(service>0){transit+=service;fares+=fare;served++;}
                    // Residents always walk this far. Cycling suits only some of them.
                    best+=blocks<=5||car==0&&service==0?foot:
                        math.min(car==0?float.MaxValue:car,service==0?float.MaxValue:service);
                }
                Skim[row+to]=(ushort)math.clamp((int)(best*.25f+.5f),1,ushort.MaxValue);
                Trips[row+to]=new ZoneTrip{
                    Walk=(ushort)math.min((walk+2)/4,ushort.MaxValue),Cycle=(ushort)(bikes==0?0:(ride+bikes/2)/bikes),
                    Car=(ushort)(cars==0?0:(drive+cars/2)/cars),Transit=(ushort)(served==0?0:(int)(transit/served+.5f)),
                    Fare=(ushort)(served==0?0:fares*100/served),Served=(byte)served};
            }
        }
    }

    public sealed partial class CitySim
    {
        NativeArray<int> zoneOf;
        NativeList<Zone> zones;
        NativeList<ushort> skim;
        NativeList<ZoneTrip> zoneTrips;

        internal int ZoneCount=>zones.IsCreated?zones.Length:0;
        internal Zone ZoneAt(int i)=>zones[i];
        internal int ZoneFor(int lot)=>zoneOf[lot]-1;
        internal int ZoneMinutes(int from,int to)=>skim[from*zones.Length+to];

        JobHandle PlanZones(bool advance,JobHandle after=default){
            var times=PlanTrips(advance);
            if(!zoneOf.IsCreated){
                zoneOf=new NativeArray<int>(map.Length,Allocator.Persistent);
                zones=new NativeList<Zone>(1024,Allocator.Persistent);
                skim=new NativeList<ushort>(Allocator.Persistent);
                zoneTrips=new NativeList<ZoneTrip>(Allocator.Persistent);
            }
            var plan=new ZoneJob{Map=map,Sites=sites,Buildings=buildings,Counters=counts,ZoneOf=zoneOf,Zones=zones,
                Skim=skim,Trips=zoneTrips,Size=size}.Schedule(after);
            return new SkimJob{Zones=zones.AsDeferredJobArray(),Skim=skim.AsDeferredJobArray(),
                Trips=zoneTrips.AsDeferredJobArray(),Times=times}.Schedule(zones,1,plan);
        }

        void DisposeZones(){
            if(!zoneOf.IsCreated)return;
            zoneOf.Dispose();zones.Dispose();skim.Dispose();zoneTrips.Dispose();
            if(economies.IsCreated){economies.Dispose();homeEconomy.Dispose();shares.Dispose();}
            if(commissions.IsCreated)commissions.Dispose();
            if(bidWaits.IsCreated)bidWaits.Dispose();
        }
    }
}
