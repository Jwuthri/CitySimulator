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
        public int Size;

        public void Execute(){
            int wide=(Size+Zone.Side-1)/Zone.Side;
            var cells=new NativeArray<int>(wide*wide,Allocator.Temp);
            for(int i=0;i<ZoneOf.Length;i++)ZoneOf[i]=0;
            Zones.Clear();
            for(int j=0;j<Counters[4];j++){
                int lot=Buildings[j];
                var t=Map[lot];
                int group=Sites[lot].Group;
                if(group==0||t.build>0)continue;
                int people=t.kind==Kind.Homes?t.people:0;
                int posts=Catalog.Business(t.kind)||Catalog.Mixed(t)||Catalog.Civic(t)?Catalog.JobCapacity(t):0;
                if(people+posts==0)continue;
                int cell=lot%Size/Zone.Side+lot/Size/Zone.Side*wide;
                int at=cells[cell];
                while(at!=0&&Zones[at-1].Group!=group)at=Zones[at-1].Next;
                if(at==0){
                    Zones.Add(new Zone{Group=group,Anchor=lot,Next=cells[cell]});
                    cells[cell]=at=Zones.Length;
                }
                var z=Zones[at-1];
                z.People+=people;z.Posts+=posts;
                if(OffCentre(lot)<OffCentre(z.Anchor))z.Anchor=lot;
                Zones[at-1]=z;
                ZoneOf[lot]=at;
            }
            Skim.Resize(Zones.Length*Zones.Length,NativeArrayOptions.UninitializedMemory);
        }

        int OffCentre(int lot)=>math.abs(lot%Size%Zone.Side*2-Zone.Side+1)+math.abs(lot/Size%Zone.Side*2-Zone.Side+1);
    }

    // One-way door-to-door minutes from every zone to every other zone on its
    // network. Zero means there is no way to get there. Rebuilt every day from
    // the map alone, so a reloaded city sees the same times. Rows are independent.
    [BurstCompile(CompileSynchronously=true)]
    internal struct SkimJob:IJobParallelForDefer
    {
        [ReadOnly] public NativeArray<Zone> Zones;
        [ReadOnly] public NativeArray<Site> Sites;
        [ReadOnly] public NativeArray<ushort> Route;
        [NativeDisableParallelForRestriction] public NativeArray<ushort> Skim;
        public int Size,Regional;

        public void Execute(int from){
            int row=from*Zones.Length;
            var a=Zones[from];
            for(int to=0;to<Zones.Length;to++){
                var b=Zones[to];
                if(a.Group!=b.Group){Skim[row+to]=0;continue;}
                // Trips inside a zone cover about a third of its two sides.
                int blocks=from==to?Zone.Side*2/3:Journey.Distance(a.Anchor,b.Anchor,Size,Sites,Route);
                int walk=a.Group==Regional?(blocks+3)/4:blocks*3;
                int drive=4+blocks*(45+(Sites[a.Anchor].Traffic+Sites[b.Anchor].Traffic)/2)/100;
                Skim[row+to]=(ushort)math.clamp(math.min(walk,drive),1,ushort.MaxValue);
            }
        }
    }

    public sealed partial class CitySim
    {
        NativeArray<int> zoneOf;
        NativeList<Zone> zones;
        NativeList<ushort> skim;

        internal int ZoneCount=>zones.IsCreated?zones.Length:0;
        internal Zone ZoneAt(int i)=>zones[i];
        internal int ZoneFor(int lot)=>zoneOf[lot]-1;
        internal int ZoneMinutes(int from,int to)=>skim[from*zones.Length+to];

        JobHandle PlanZones(){
            if(!zoneOf.IsCreated){
                zoneOf=new NativeArray<int>(map.Length,Allocator.Persistent);
                zones=new NativeList<Zone>(1024,Allocator.Persistent);
                skim=new NativeList<ushort>(Allocator.Persistent);
            }
            var plan=new ZoneJob{Map=map,Sites=sites,Buildings=buildings,Counters=counts,ZoneOf=zoneOf,Zones=zones,
                Skim=skim,Size=size}.Schedule();
            return new SkimJob{Zones=zones.AsDeferredJobArray(),Sites=sites,Route=route,Skim=skim.AsDeferredJobArray(),
                Size=size,Regional=map.Length+1}.Schedule(zones,1,plan);
        }

        void DisposeZones(){
            if(!zoneOf.IsCreated)return;
            zoneOf.Dispose();zones.Dispose();skim.Dispose();
        }
    }
}
