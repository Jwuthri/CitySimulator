using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    // Coordinates are inclusive. The simulation address stays fixed even if a
    // building expands to the west or south, preserving residents and accounts.
    public readonly struct Footprint
    {
        public const int MaxSide=6;
        public readonly int X,Z,Width,Depth;
        public int Right=>X+Width-1;
        public int North=>Z+Depth-1;
        public int Area=>Width*Depth;
        public bool Fits=>X>=0 && Z>=0 && Right<N && North<N && Width>0 && Depth>0 && Width<=MaxSide && Depth<=MaxSide;
        readonly Vector3 offset;
        public Vector3 Center=>offset+new Vector3((X+Right)*(Size*.5f),0,(Z+North)*(Size*.5f));
        public int Address=>Index(X+(Width-1)/2,Z+(Depth-1)/2);
        public string Dimensions=>Width+" × "+Depth;
        public Footprint(int x,int z,int width,int depth,Vector3 offset=default){this.offset=offset;X=x;Z=z;Width=width;Depth=depth;}

        public static Footprint At(int id,Tile t)=>new Footprint(id%N-t.west,id/N-t.south,t.Width,t.Depth,t.parcel.Offset);
        public static int Owner(Tile[] map,int id)=>id>=0 && map[id].lotParent!=0?map[id].lotParent-1:id;
        public Footprint Include(int id){
            int x=Mathf.Min(X,id%N),z=Mathf.Min(Z,id/N);
            return new Footprint(x,z,Mathf.Max(Right,id%N)-x+1,Mathf.Max(North,id/N)-z+1);
        }
        public bool Contains(int id)=>id%N>=X && id%N<=Right && id/N>=Z && id/N<=North;
        public int Cell(int n)=>Index(X+n%Width,Z+n/Width);
        public Tile SizeTile(Tile t,int id){
            t.lotWidth=(byte)Width;t.lotDepth=(byte)Depth;
            t.west=(byte)(id%N-X);t.south=(byte)(id/N-Z);
            return t;
        }

        // Secondary cells reserve terrain. Only the address enters the active
        // simulation list, starts construction and pays upkeep.
        public void Place(Tile[] map,int id,Tile plan){
            plan=SizeTile(plan,id);
            for(int n=0;n<Area;n++){
                int i=Cell(n);
                var t=i==id?plan:new Tile{kind=plan.kind,lotParent=id+1};
                t.land=map[i].land;t.metroMask=map[i].metroMask;
                map[i]=t;
            }
        }
        public static bool ValidMap(Tile[] map){
            for(int i=0;i<map.Length;i++){
                ref var t=ref map[i];
                if(Zoned(t.kind)&&t.curveA!=t.curveB&&!t.parcel.Active)return false;
                if(t.parcel.Active&&(i!=t.parcel.address||t.Area!=1||t.turns!=0||!Zoned(t.kind)&&!Catalog.ServiceSite(t.kind)&&!Catalog.Depot(t)||!t.rules.Planned))return false;
                if(t.rules.bands>7 || !t.rules.Allows(t.wings))return false;
                if(t.wings.HandDrawn&&!Zoned(t.kind))return false;
                if(!t.wings.Custom && (t.wings.Count!=0||!t.wings.site.Same(default)))return false;
                if(t.wings.Custom && (t.kind<Kind.Homes || Architecture.Outdoor(t) || t.lotParent!=0 ||
                    t.mapped || !t.wings.Valid()))return false;
                if(t.ringSize>2||t.ringSize!=0&&!t.roundabout||t.protectedLeft>15||((t.adaptiveSignal||t.protectedLeft!=0)&&(t.kind!=Kind.Road||t.mapped)))return false;
                if(t.corridor!=0&&(t.lanes==0||t.corridor!=t.RoadWidth||LaneLayout.WidthError(t.lanes,t.corridor)!=null))return false;
                if(t.lanes!=0&&(t.kind!=Kind.Road||t.mapped||t.layout!=0||LaneLayout.Error(t.lanes)!=null||
                    LaneLayout.Backwards(t.lanes)||t.design!=LaneLayout.Design(t.lanes)))return false;
                if(t.furniture!=0&&(t.kind!=Kind.Road||t.mapped||!Pavement.Valid(t.furniture)))return false;
                bool oneWay=t.kind==Kind.Road && (t.design==Catalog.OneWay||t.lanes!=0);
                if(t.layout>(t.kind==Kind.Road?Streets.Bins:2) || t.turns>(oneWay?15:3) || t.quality>3)return false;
                if(t.lotParent!=0){
                    int id=t.lotParent-1;
                    if((uint)id>=map.Length || map[id].lotParent!=0 || map[id].kind!=t.kind ||
                       t.kind<Kind.Homes || !At(id,map[id]).Contains(i))return false;
                    continue;
                }
                if(t.west>=t.Width || t.south>=t.Depth || t.Width>MaxSide || t.Depth>MaxSide)return false;
                if(t.Area==1)continue;
                var box=At(i,t);
                if(!box.Fits || t.kind<Kind.Homes)return false;
                var park=t.garden>0?Gardens.For(map).Get(t.garden):null;
                for(int n=0;n<box.Area;n++){
                    int j=box.Cell(n);
                    if(park?.traced==true&&!park.Includes(j)){
                        if(map[j].lotParent==i+1)return false;
                    }else if(i!=j && map[j].lotParent!=i+1)return false;
                }
            }
            return true;
        }

        public static Vector2Int DefaultSize(Kind k,int design){
            if(k==Kind.Park && design>=9)return design==9?Vector2Int.one:new Vector2Int(2,2);
            if(k==Kind.Park && design>=4)
                return design==4?new Vector2Int(5,4):design==6?new Vector2Int(2,2):new Vector2Int(3,2);
            if(k==Kind.Homes && design==5)return new Vector2Int(2,1);
            if(k!=Kind.Homes && design>=4)return design==4?new Vector2Int(2,1):new Vector2Int(3,2);
            if(k==Kind.Clinic || k==Kind.School || Catalog.Response(k))
                return design==3?new Vector2Int(3,2):design==2?new Vector2Int(2,2):Vector2Int.one;
            if(k==Kind.Homes)return design>=3?new Vector2Int(2,2):design==2?new Vector2Int(2,1):Vector2Int.one;
            if(k==Kind.Industry)return design==3?new Vector2Int(3,2):design==2?new Vector2Int(2,2):Vector2Int.one;
            if(k==Kind.Shops||k==Kind.Offices)return design==3?new Vector2Int(2,2):design==2?new Vector2Int(2,1):Vector2Int.one;
            if(k==Kind.Power && design==1)return new Vector2Int(2,1);
            return design==3?new Vector2Int(2,2):Vector2Int.one;
        }
    }
}
