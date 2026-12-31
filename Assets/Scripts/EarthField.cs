using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    [Serializable] internal struct Grade
    {
        public int id;
        public float shift;
        public Land original;
    }
    [Serializable] internal struct Pool
    {
        public int id;
        public float depth;
        public int flow,remaining;
        public bool closed;
    }

    // Heights and free-surface depths are in metres. A depth of one on a
    // full 16 m square stores 256 cubic metres. Only changed land is saved.
    internal sealed partial class EarthField
    {
        static readonly ConditionalWeakTable<Tile[],EarthField> fields=new();
        internal static EarthField For(Tile[] map)=>fields.GetValue(map,t=>new EarthField(t));
        internal static void Share(Tile[] map,Tile[] past)=>fields.Add(past,For(map));
        readonly Tile[] tiles;
        internal readonly Dictionary<int,Grade> grades=new();
        internal readonly Dictionary<int,Pool> pools=new();
        readonly Dictionary<int,float> ground=new(),flux=new();
        readonly List<int> dry=new();
        readonly Dictionary<int,bool> flowAccess=new();
        internal Func<int,bool> reserved;
        internal double released,added;
        internal float volume;
        internal bool Active=>grades.Count!=0||pools.Count!=0;
        internal const float MinHeight=-24;
        internal EarthField(Tile[] tiles){this.tiles=tiles;}

        internal bool Open(int id){
            if((uint)id>=Count)return false;
            ref var t=ref tiles[id];
            return t.kind==Kind.Empty&&!t.mapped&&t.land!=Land.Sea&&t.walkEdges==0&&t.metroMask==0&&!t.metroStop&&
                !Bay.Protected(id)&&(!RealRegion.Active||RealRegion.Current.owners[id]<0)&&
                !ParcelBook.For(tiles).Occupied(id)&&!Curves.Reserved(tiles,id)&&reserved?.Invoke(id)!=true;
        }
        internal static float Natural(float x,float z)=>RealRegion.Active?0:Bay.Height(x,z,Bay.Shore(x,z));
        internal float Original(int id){
            if(!ground.TryGetValue(id,out float h))ground[id]=h=Natural(id%N,id/N);
            return h;
        }
        internal Grade GradeAt(int id)=>grades.TryGetValue(id,out var cell)?cell:new Grade{id=id,original=tiles[id].land};
        internal float Bed(int id)=>Original(id)+(grades.TryGetValue(id,out var cell)?cell.shift:0);
        internal float Water(int id)=>pools.TryGetValue(id,out var pool)?pool.depth:0;
        internal Pool PoolAt(int id)=>pools.TryGetValue(id,out var pool)?pool:new Pool{id=id};
        internal void Set(Grade g){
            if(Abs(g.shift)<.001f){grades.Remove(g.id);tiles[g.id].land=g.original;}
            else{grades[g.id]=g;tiles[g.id].land=Land.Ridge;}
        }
        // At a shared edge every touching lot must be part of the earthwork.
        // Unedited lots, building foundations and rail beds stay exactly level.
        internal float Vertex(int hx,int hz){
            if(grades.Count==0||hx<0||hz<0||hx>=2*N-1||hz>=2*N-1)return 0;
            int id=hx/2+hz/2*N;
            float sum=0;
            for(int j=0;j<=(hz&1);j++)for(int i=0;i<=(hx&1);i++){
                if(!grades.TryGetValue(id+i+j*N,out var g))return 0;
                sum+=g.shift;
            }
            return sum/((1+(hx&1))*(1+(hz&1)));
        }
        internal float Offset(float x,float z){
            if(grades.Count==0)return 0;
            int i=FloorToInt(x*2),j=FloorToInt(z*2);
            float u=x*2-i,v=z*2-j;
            return (1-Max(u,v))*Vertex(i,j)+Min(u,v)*Vertex(i+1,j+1)+
                (u>v?(u-v)*Vertex(i+1,j):(v-u)*Vertex(i,j+1));
        }
        internal float Surface(float x,float z)=>Natural(x,z)+Offset(x,z);
        internal Grade[] CaptureGrades(){
            var data=new Grade[grades.Count];grades.Values.CopyTo(data,0);return data;
        }
        internal Pool[] CapturePools(){
            var data=new Pool[pools.Count];pools.Values.CopyTo(data,0);return data;
        }
        internal void LoadWater(Pool[] list){
            pools.Clear();flux.Clear();vectors.Clear();added=released=0;
            if(list!=null)foreach(var cell in list){
                if((uint)cell.id>=Count||!float.IsFinite(cell.depth)||cell.depth<0||cell.depth>10000||cell.flow< -1||cell.flow>1||
                    cell.remaining<0||cell.remaining>600||pools.ContainsKey(cell.id)||tiles[cell.id].land==Land.Sea||tiles[cell.id].kind!=Kind.Empty&&!RoadBed(cell.id)||tiles[cell.id].mapped)
                    throw new InvalidDataException("Invalid water cell");
                pools.Add(cell.id,cell);
            }
            Measure();initial=volume/(Size*Size);
        }
        internal void Load(Grade[] elevations,Pool[] water){
            if(elevations!=null)foreach(var cell in elevations){
                if((uint)cell.id>=Count||!float.IsFinite(cell.shift)||Abs(cell.shift)>512||grades.ContainsKey(cell.id)||
                    cell.original!=Land.Plain&&cell.original!=Land.Ridge||!Open(cell.id))
                    throw new InvalidDataException("Invalid earthwork");
                Set(cell);
            }
            LoadWater(water);
        }
        internal void Measure(){
            double sum=0;
            foreach(var p in pools.Values)sum+=p.depth;
            volume=(float)(sum*Size*Size);
        }
        internal static int Next(int id,int d){
            if(d==1&&id%N==N-1||d==3&&id%N==0)return -1;
            int next=Junction.Neighbour(id,d);
            return (uint)next<Count?next:-1;
        }
        void Change(int id,float amount){
            flux.TryGetValue(id,out float old);flux[id]=old+amount;
        }
        // Read a frozen surface and accumulate all four face fluxes before
        // applying them. The 1/4 depth bound prevents negative volume even
        // when all neighbours are dry. The ocean is an open outflow boundary.
        bool FlowOpen(int id){
            if(!flowAccess.TryGetValue(id,out var free))flowAccess[id]=free=Wettable(id);
            return free;
        }
        internal bool Step(){
            if(pools.Count==0)return false;
            flux.Clear();flowAccess.Clear();vectors.Clear();
            // Reproduce the same summation order after a saved storm resumes.
            ordered.Clear();ordered.AddRange(pools.Keys);ordered.Sort();
            foreach(int key in ordered){
                var p=pools[key];
                int id=p.id;
                if(!FlowOpen(id)){Change(id,-p.depth);released+=p.depth;continue;}
                if(p.flow>0){
                    float rain=Clamp(3-p.depth,0,p.remaining>0?.32f:.08f);Change(id,rain);added+=rain;
                    if(p.remaining>0&&--p.remaining==0)p.flow=0;
                    pools[key]=p;
                }
                if(p.depth<=0)continue;
                float head=Bed(id)+p.depth;
                for(int d=0;d<4;d++){
                    int next=Next(id,d);
                    bool sea=next<0||tiles[next].land==Land.Sea;
                    if(!sea&&!FlowOpen(next))continue;
                    float other=sea?SeaLevel:Bed(next)+Water(next);
                    // Kerbs slow lateral transfer. Flow along the carriageway
                    // and into a drain has no lip. Grass verges pass water.
                    bool crossing=!sea&&(tiles[id].kind==Kind.Road)!=(tiles[next].kind==Kind.Road);
                    float lip=0;
                    if(crossing&&PoolAt(next).flow>=0){
                        var road=tiles[tiles[id].kind==Kind.Road?id:next];
                        lip=LaneLayout.Count(road.lanes,LaneLayout.Green)>0?.025f:.12f;
                    }
                    float diff=head-Max(other,sea?other:Max(Bed(id),Bed(next))+lip);
                    if(diff<=.001f)continue;
                    float move=Min(p.depth*.25f,diff*.19f);
                    if(move<.000001f)continue;
                    Change(id,-move);
                    vectors.TryGetValue(id,out var v);
                    v[d]=move;vectors[id]=v;
                    if(sea)released+=move;else Change(next,move);
                }
            }
            if(flux.Count==0)return false;
            foreach(var pair in flux){
                int id=pair.Key;
                var p=PoolAt(id);
                p.depth=Max(0,p.depth+pair.Value);
                if(!FlowOpen(id)){p.flow=0;p.depth=0;}
                if(p.flow<0){released+=p.depth;p.depth=0;}
                if(p.depth==0&&p.flow==0)pools.Remove(id);
                else pools[id]=p;
            }
            Measure();return true;
        }
        internal bool ClearObstructions(ref List<Pool> displaced){
            dry.Clear();
            foreach(int id in pools.Keys)if(!Wettable(id))dry.Add(id);
            foreach(int id in dry){
                (displaced??=new List<Pool>()).Add(pools[id]);released+=pools[id].depth;pools.Remove(id);
            }
            if(dry.Count>0)Measure();
            return dry.Count>0;
        }
    }
}
