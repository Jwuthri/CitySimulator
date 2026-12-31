using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    // A sparse, per-map book holds immutable revisions. Edits and undo keep a
    // small handle in Tile so the jobs never have to traverse a managed graph.
    [Serializable]
    internal sealed partial class GardenPlan
    {
        public int address,width,depth,border;
        public byte[] cells,reversed,flags;
        public bool privateGate;
        public int seed;
        internal bool Closed(int i)=>Item(i)==Gate&&(privateGate||(flags!=null&&(flags[i]&2)!=0));
        internal bool Locked(int i)=>flags!=null&&(flags[i]&1)!=0;
        [NonSerialized] internal int gates,dead,paths,price,score,trees,seats,active,unreachable,perimeter;
        [NonSerialized] internal int[] previous;
        [NonSerialized] internal List<int> rest=new List<int>();
        internal const byte Lawn=0,Walk=1,Broad=2,Wood=3,Square=4,Tree=5,Pond=6,Gate=7,Outside=8,First=9;
        // Fixed IDs are saved. Append new objects after the last existing ID.
        internal static readonly string[] Keys={
            "prop/Bench","prop/ConcreteBench","prop/PicnicTable","prop/Playground","prop/SmallSlide","prop/PergolaC","prop/GazeboA","prop/EuroLight_Prop0","prop/Light_Normal",
            "prop/Fountain_Chalice","prop/Fountain_RoseVase","prop/Fountain_Square","prop/Fountain_Tiered","prop/Fountain_Tropical","prop/Fountain_Venus","prop/Fountain_Wall",
            "prop/FlowerBed_Marigold","prop/FlowerBed_Meadow","prop/FlowerBed_Mixed","prop/FlowerBed_Round","prop/FlowerBed_Stone","prop/Rosier_A","prop/Tropical","prop/BambooSquare",
            "prop/AtlasVaseSmallBall","prop/Bac_Short","prop/Back_Shrub","prop/CementBushCorner","prop/CementBushDouble","prop/CementBushRect","prop/CementBushRound","prop/LongConcretePotUltra","prop/Pot_Orange","prop/PurpleVase","prop/RoseVase",
            "prop/Garden Folly Oneironauticus","prop/Mausoleum Oneironauticus","prop/Obelisk Oneironauticus","prop/Portal Oneironauticus","prop/Sophocles Silas Merlin","prop/Stone Circle Oneironauticus","prop/VenusBlendered",
            "prop/Filler_MidA","prop/Filler_MidB","prop/Filler_MidC","prop/Filler_MidD","prop/Filler_PlantsA","prop/Filler_PlantsB","prop/Filler_PlantsC","prop/Filler_PlantsD","prop/Filler_PlantsE","prop/Filler_PlantsF","prop/Filler_PlantsG","prop/Filler_PlantsH","prop/Filler_PlantsI","prop/Filler_PlantsJ"
        };
        internal static readonly string[] Routes={"fence/Path_150cm","fence/Path_300cm","fence/Path_Wooden"};
        internal static readonly string[] Edges={"","fence/RoundHedge","fence/TallHedge","fence/SimplePicket","fence/NewWood","fence/NewWoodOnBricks","fence/Stone","fence/BeigeOldWall","fence/CleanGrillWall","fence/GrillNewWall","fence/Wallard"};
        internal static readonly string[] EdgeLabels={"Open edge","Round hedge","Tall hedge","Picket fence","Timber","Timber & brick","Stone","Sandstone","Metal rail","Grille","Garden wall"};
        internal const int Fir=65,Column=66,Copper=67,Berm=68,Hill=69,Knoll=70;
        internal int Rotation(int i)=>((cells[i]&128)!=0?90:0)+(reversed!=null&&reversed[i]!=0?180:0);
        internal float Height(int i)=>Item(i) switch{Berm=>.32f,Hill or Knoll=>.64f,_=>0f};
        // A raised corner has four landscaped neighbours. Every shared
        // edge by a path, gate or wall stays at pavement level.
        internal float Corner(int i,int dx,int dz){
            int h=Next(i,dx<0?3:1),v=Next(i,dz<0?0:2);
            if(h<0||v<0)return 0;
            int diag=Next(h,dz<0?0:2);
            return Min(Min(Height(i),Height(h)),Min(Height(v),Height(diag)));
        }
        internal static bool IsTree(int k)=>k==Tree||k>=Fir&&k<=Copper;
        internal static readonly string[] Names={
            "Lawn / erase","Path · 1.5 m","Path · 3 m","Boardwalk","Paved plaza","Shade tree","Pond","Entrance","Cut border",
            "Timber bench","Stone bench","Picnic table","Playground","Slide","Pergola","Gazebo","Paris lamp","Street light",
            "Chalice","Rose fountain","Square pool","Tiered basin","Tropical pool","Venus basin","Wall fountain",
            "Marigolds","Meadow","Mixed bed","Round bed","Rock garden","Roses","Tropical","Bamboo",
            "Topiary","Short planter","Shrub","L planter","Twin pots","Long bed","Round pot","Trough","Orange pot","Violet vase","Rose vase",
            "Garden folly","Mausoleum","Obelisk","Archway","Sophocles","Stone circle","Venus",
            "Shrubs A","Shrubs B","Shrubs C","Shrubs D","Foliage A","Foliage B","Foliage C","Foliage D","Foliage E","Foliage F","Foliage G","Foliage H","Foliage I","Foliage J","Fir","Columnar","Copper leaf","Berm 32 cm","Hill 64 cm","Wooded hill"
        };
        internal static readonly int[] DX={0,1,0,-1},DZ={-1,0,1,0};
        internal static bool Paved(int k)=>k>=Walk&&k<=Square||k==Gate;
        internal static bool Seating(int k)=>k>=First&&k<First+3;
        internal int Item(int i)=>i<0?Outside:cells[i]&127;
        internal int Next(int i,int d){
            int x=i%width+DX[d],z=i/width+DZ[d];
            return (uint)x<width&&(uint)z<depth?x+width*z:-1;
        }
        internal Vector3 Local(int i)=>new Vector3((i%width+.5f-width*.5f)*4,.11f,(i/width+.5f-depth*.5f)*4);
        internal Vector3 Center=>traced?Bounds.Center:Pos(address%N,address/N)+new Vector3(width%8==0?8:0,0,depth%8==0?8:0);
        internal int Edge(int i){
            for(int d=0;d<4;d++)if(Next(i,d)<0)return d;
            if(traced)for(int d=0;d<4;d++)if(Item(Next(i,d))==Outside)return d;
            return -1;
        }
        internal static Vector3 Dir(int d)=>new Vector3(DX[d],0,DZ[d]);
        internal int Road(int i){
            int d=Edge(i);
            if(d<0)return -1;
            var p=Center+Local(i)+Dir(d)*4;
            int x=RoundToInt(p.x/16),z=RoundToInt(p.z/16);
            return Inside(x,z)?Index(x,z):-1;
        }
        internal int Entry(Tile[] map,int access){
            int best=-1;float score=float.MaxValue;
            Vector3 point=(uint)access<map.Length?Pos(access%N,access/N):Center;
            for(int i=0;i<cells.Length;i++)if(Item(i)==Gate&&!Closed(i)){
                int road=Road(i);
                float rank=(Center+Local(i)-point).sqrMagnitude;
                if(road<0||map[road].kind!=Kind.Road||map[road].submergedRoad)rank+=100000;
                if(rank<score){best=i;score=rank;}
            }
            return best;
        }
        internal Vector3 Door(int gate)=>Center+Local(gate)+Dir(Edge(gate))*2.48f;
        internal int Upkeep=>Max(1,(price+149)/150);
        internal static GardenPlan Make(Footprint box,int preset,Tile[] map){
            var p=new GardenPlan{address=box.Address,width=box.Width*4,depth=box.Depth*4,border=preset==1?6:1,cells=new byte[box.Area*16]};
            int u=p.width/2,v=p.depth/2;
            for(int i=0;i<p.cells.Length;i++){
                int x=i%p.width,z=i/p.width;
                int k=Lawn;
                if(x==u||z==v)k=preset==1?Square:Broad;
                else if(preset==1 && Max(Abs(x-u),Abs(z-v))<=Min(u,v)-2)k=Square;
                else if(preset!=2){
                    uint r=Geo.Hash((uint)(p.address+31*i));
                    if(x==u-1&&z==v-1)k=13;
                    else if((Abs(z-v)==1||Abs(x-u)==1)&&r%3==0)k=First+(int)((r/3)%3);
                    else if(x%2==0&&z%2==0)k=Tree;
                    else if(r%4==1)k=25+(int)(r%8);
                }
                if(preset==1&&Min(u,v)>=4){
                    int dx=Abs(x-u),dz=Abs(z-v);
                    if(dx+dz==0)k=21;
                    else if(dx==2&&dz==2)k=16;
                    else if(dx==2&&dz==1)k=First+1;
                    else if(dx==1&&dz==2)k=29;
                    else if(dx+dz<=3)k=Square;
                    else if((x==1||x==p.width-2)&&(z==1||z==p.depth-2))k=Tree;
                }
                if(Paved(k)&&p.Edge(i)>=0&&(x==u||z==v))k=Gate;
                p.cells[i]=(byte)(k+(Seating(k)&&Abs(x-u)>Abs(z-v)?128:0));
            }
            // On a street-facing lot, start with a real pavement connection.
            int gate=-1;
            for(int i=0;i<p.cells.Length;i++){
                int road=p.Road(i);
                if(road>=0&&map[road].kind==Kind.Road){gate=i;if(p.Item(i)==Gate)break;}
            }
            if(gate>=0&&p.Item(gate)!=Gate){
                int dx=gate%p.width,dz=gate/p.width;
                for(int i=gate;i%p.width!=u&&i/p.width!=v;i+=dx==0?1:dx==p.width-1?-1:dz==0?p.width:-p.width)
                    p.cells[i]=i==gate?Gate:Broad;
            }
            // A garden always has somewhere to sit, even with a sparse seed.
            if(preset==0){
                int seat=u+1+(v-1)*p.width;
                if(!Paved(p.Item(seat)))p.cells[seat]=First;
            }
            p.Analyse();
            return p;
        }
        internal void Analyse(){
            reversed??=new byte[cells.Length];flags??=new byte[cells.Length];
            gates=dead=paths=price=score=trees=seats=active=unreachable=perimeter=0;
            int total=cells.Length;
            previous=new int[total];Array.Fill(previous,-2);
            rest??=new List<int>();rest.Clear();
            var queue=new int[total];int end=0;
            var kinds=new HashSet<int>();
            for(int i=0;i<total;i++){
                int k=Item(i);
                if(k==Outside)continue;
                active++;
                if(k==Gate&&Edge(i)>=0)gates++;
                if(IsTree(k))trees+=cells[i]>=128?3:1;
                if(k==Knoll)trees++;
                if(Paved(k))paths++;
                if(k>=First)kinds.Add(k);
                if(border>0)for(int d=0;d<4;d++)if(Item(Next(i,d))==Outside&&(k!=Gate||d!=Edge(i)))perimeter++;
                price+=Cost(k)*(IsTree(k)&&cells[i]>=128?3:1);
            }
            price+=perimeter*3;
            int first=Array.IndexOf(cells,Gate);
            if(first>=0){queue[end++]=first;previous[first]=-1;}
            for(int head=0;head<end;head++){
                int i=queue[head],links=0;
                for(int d=0;d<4;d++){
                    int j=Next(i,d);
                    if(j<0||!Paved(Item(j)))continue;
                    links++;if(previous[j]!=-2)continue;
                    previous[j]=i;queue[end++]=j;
                }
                if(links<2&&Item(i)!=Gate)dead++;
            }
            unreachable=paths-end;
            for(int i=0;i<total;i++)if(Seating(Item(i))){
                for(int d=0;d<4;d++){
                    int j=Next(i,d);
                    if(j>=0&&previous[j]!=-2){rest.Add(i);break;}
                }
            }
            seats=rest.Count;
            score=Clamp(Min(30,trees*180/Max(1,active))+Min(25,kinds.Count*5)+Min(15,seats*5)+
                Min(30,gates*9+12)-dead*4-unreachable*6,0,100);
        }
        internal static int Cost(int k)=>k==Outside||k==Lawn?0:IsTree(k)?6:k>=Berm?k==Berm?5:k==Hill?8:14:k>=First?(k>=18&&k<25||k>=44&&k<51?42:12):k==Pond?10:4;
        internal string Error=>gates==0?"Add an entrance on the outer edge":paths<2?"Join an entrance to a path":unreachable>0?"Connect the isolated paths and entrances":ShapeIssue();
        internal void Assign(ref Tile t,int id){
            t.garden=id;t.gardenScore=(byte)score;t.gardenCost=(ushort)Upkeep;
        }
    }

    internal sealed class Gardens
    {
        static readonly ConditionalWeakTable<Tile[],Gardens> books=new();
        internal static Gardens For(Tile[] map)=>books.GetValue(map,_=>new Gardens());
        internal static void Share(Tile[] map,Tile[] past)=>books.Add(past,For(map));
        readonly Dictionary<int,GardenPlan> plans=new();
        int version;
        internal bool ActiveOn(Tile[] map){
            foreach(var pair in plans)if(map[pair.Value.address].garden==pair.Key)return true;
            return false;
        }
        internal int Add(GardenPlan p){plans.Add(++version,p);return version;}
        internal GardenPlan Get(int id)=>plans.TryGetValue(id,out var p)?p:null;
        internal GardenPlan[] Capture(Tile[] map){
            var result=new List<GardenPlan>();
            foreach(var entry in plans)if(map[entry.Value.address].garden==entry.Key)result.Add(entry.Value);
            return result.Count==0?null:result.ToArray();
        }
        internal static void Restore(Tile[] map,GardenPlan[] list){
            if(list==null)return;
            var book=For(map);
            foreach(var p in list){
                if(p==null||(uint)p.address>=Count)throw new System.IO.InvalidDataException("Invalid garden address");
                ref var t=ref map[p.address];
                if(t.kind!=Kind.Park||t.design!=9||t.mapped||t.lotParent!=0||t.garden!=0||p.width!=4*t.Width||p.depth!=4*t.Depth||
                    !Footprint.At(p.address,t).Fits||(p.traced?p.origin!=Footprint.At(p.address,t).Cell(0):Footprint.At(p.address,t).Address!=p.address)||p.cells==null||p.cells.Length!=p.width*p.depth||
                    p.flags!=null&&p.flags.Length!=p.cells.Length||p.reversed!=null&&p.reversed.Length!=p.cells.Length||(uint)p.border>=GardenPlan.Edges.Length)throw new System.IO.InvalidDataException("Invalid garden dimensions");
                for(int i=0;i<p.cells.Length;i++)if(p.Item(i)>=GardenPlan.Names.Length||p.Item(i)==GardenPlan.Gate&&(p.Edge(i)<0||p.cells[i]!=GardenPlan.Gate))
                    throw new System.IO.InvalidDataException("Invalid garden item");
                p.Analyse();
                if(p.Error!=null)throw new System.IO.InvalidDataException(p.Error);
                p.Assign(ref t,book.Add(p));
            }
        }
    }
}
