using UnityEngine;
using static UnityEngine.Mathf;
using K=Haven.Kind;

namespace Haven
{
    internal enum IndoorUse : byte
    {
        Apartment, Bedroom, Living, Kitchen, Bathroom, Office, Retail, Classroom,
        Library, Clinic, Workshop, Storage
    }

    internal readonly struct FloorRoom
    {
        public readonly Rect Bounds;
        public int Side=>Bounds.center.x<Door.x?-1:1;
        public readonly Vector3 Door,Target;
        public readonly string Label;
        public readonly int Index;
        public readonly IndoorUse Use;
        public FloorRoom(int index,Rect bounds,Vector3 door,Vector3 target,string label,IndoorUse use)
        {
            Index=index;Bounds=bounds;Door=door;Target=target;Label=label;Use=use;
        }
    }

    // Coordinates are local metres. Rect.y is depth (+Z), and all room
    // points are relative to their own slab. The cutaway, floor picker and
    // route sampler share the exact same plate, openings and stair runs.
    internal sealed partial class FloorPlan
    {
        public const float EntranceWidth=1.8f,RoomDoorWidth=1.12f,LiftDoorWidth=1.25f;
        public int Lot,Floors,TargetFloor,TargetRoom,Steps;
        public float Pitch,Width,Depth,Yaw,Tread;
        public float Height=>Floors*Pitch;
        public float Riser=>Pitch/(2*Steps);
        public bool Lift=>Floors>1;
        public bool Home,Mixed,Mapped,Schematic,Dining;
        public K Kind;
        public Rect Bounds,Lobby,Hall,Landing,Stairs,Elevator;
        public Rect[] Wings;
        public int[] WingFloors;
        public Vector3 Origin,Entrance;
        public FloorRoom[] Rooms;
        public string Unit;
        public float SourceWidth,SourceDepth,SourceHeight;
        public float LeftFlight=>Stairs.xMin+Stairs.width*.25f;
        public float RightFlight=>Stairs.xMin+Stairs.width*.75f;
        public float FlightEnd=>Stairs.yMin+Steps*Tread;
        public Vector3 World(Vector3 local)=>Origin+Quaternion.Euler(0,Yaw,0)*local;
        int design,seed,zoneLevel,income,retailLevels;
        float portal;
        bool house;
        // Flat room labels are cached only for visited floors. Tall towers
        // do not require a full mesh or a set of strings on every storey.
        string[][] labels;

        public static FloorPlan Create(Citizen c,int lot,Tile tile,int yaw,float height,bool home,int household=0,Tile[] map=null)
        {
            var p=new FloorPlan{
                Lot=lot,Kind=tile.kind,design=tile.design,Dining=CityPlaces.DiningLot(lot,tile),Mixed=Catalog.Mixed(tile),retailLevels=DistrictPlan.BusinessFloors(tile),
                Mapped=tile.mapped,Home=home,Yaw=yaw,zoneLevel=tile.level,income=tile.income,
                seed=Grid.StyleSeed(lot%Grid.N,lot/Grid.N)
            };
            if(tile.parcel.Active&&map!=null&&ParcelBook.For(map).sites.TryGetValue(lot,out var plot)&&
               p.FitSurvey(plot.Envelope(tile),tile,c,home&&household!=0?household:c.Id))return p;
            p.Measure(tile,height);
            p.Layout(c,home&&household!=0?household:c.Id);
            return p;
        }

        void Layout(Citizen person,int identity)
        {
            SourceWidth=Width;SourceDepth=Depth;SourceHeight=Pitch*Floors;
            if(Mixed&&Floors<2){
                if(WingIndex==0){Floors=2;Schematic=true;}
                else Home=false; // Single-level annexes remain ground-floor retail.
            }
            Floors=Clamp(Floors,1,250);
            Pitch=Clamp(Pitch,2.76f,6.6f);
            Steps=Clamp(CeilToInt(Pitch/.36f),8,19);
            Tread=Clamp((Depth-7.12f)/Steps,.255f,.295f);
            float core=Lift?Steps*Tread+1.22f:0;
            float cross=Lift?1.58f:0;
            // Tiny single wings and small survey fragments cannot fit both
            // accessible circulation cores. Keep actual extents for the HUD.
            Width=Clamp(Width,7.4f,94);
            Depth=Clamp(Depth,core+cross+4.5f,94);
            Schematic|=Abs(Width-SourceWidth)>.02f||Abs(Depth-SourceDepth)>.02f||Abs(Height-SourceHeight)>.02f;
            float front=-Depth/2,back=Depth/2;
            float lobby=Clamp(Depth*.19f,1.68f,3.4f);
            lobby=Min(lobby,Depth-core-cross-2.8f);
            float corridor=Clamp(Width*.185f,1.85f,3.05f);
            Bounds=new Rect(-Width/2,front,Width,Depth);
            Entrance=new Vector3(Clamp(portal,-Width*.5f+1.35f,Width*.5f-1.35f),0,front);
            Lobby=new Rect(-Width/2,front,Width,lobby);
            Landing=new Rect(-Width/2,back-core-cross,Width,cross);
            Hall=new Rect(-corridor/2,Lobby.yMax,corridor,Landing.yMin-Lobby.yMax);
            if(Lift){
                Stairs=new Rect(-2.98f,Landing.yMax,2.84f,core);
                Elevator=new Rect(.14f,Landing.yMax,2.56f,2.4f);
            }
            house=Kind==K.Homes&&!Mixed&&Floors<=2&&(design==1||zoneLevel<=2);
            float bay=Kind==K.School?6.6f:Kind==K.Industry?7.6f:
                Kind==K.Clinic?4.1f:house?3.3f:income==3?5.5f:4.35f;
            int rows=Clamp(RoundToInt(Hall.height/bay),1,Max(1,FloorToInt(Hall.height/2.8f)));
            rows=Max(rows,CeilToInt(Hall.height/9));
            Rooms=new FloorRoom[2*rows];
            labels=new string[Floors][];
            Allocate(person,identity);
            float sideWidth=(Width-corridor)*.5f;
            for(int side=0;side<2;side++){
                float z=Hall.yMin;
                for(int i=0;i<rows;i++){
                    int index=2*i+side;
                    // Modest variation between units, while preserving all
                    // shared boundaries and an unobstructed central aisle.
                    float step=Hall.height/rows;
                    float wiggle=Min(.4f,Max(0,(step-2.8f)*.45f));
                    float next=i==rows-1?Hall.yMax:Hall.yMin+(i+1)*step+
                        (Pick(2000+index,201)*.01f-1)*wiggle;
                    var rect=new Rect(side==0?Bounds.xMin:Hall.xMax,z,sideWidth,next-z);
                    var door=new Vector3(side==0?Hall.xMin:Hall.xMax,0,rect.center.y);
                    var target=door+Vector3.right*((side==0?-1:1)*Clamp(sideWidth*.42f,1.05f,1.4f));
                    Rooms[index]=new FloorRoom(index,rect,door,target,Label(TargetFloor,index),Use(TargetFloor,index));
                    z=next;
                }
            }
            Unit=Rooms[TargetRoom].Label;
        }

        void Allocate(Citizen person,int identity)
        {
            allocationKey=identity;
            AddressFor(person,identity,out TargetFloor,out TargetRoom);
        }

        internal void AddressFor(in Citizen person,int identity,out int floor,out int room)
        {
            uint pick=Geo.Hash(unchecked((uint)identity*0x9e3779b9u+(uint)Lot));
            int retail=Clamp(retailLevels,1,Max(1,Floors-1));
            int first=Mixed&&Home&&Floors>1?retail:0;
            floor=Mixed&&!Home?(int)(pick%(uint)retail):first+(int)(pick%(uint)(Floors-first));
            room=(int)(Geo.Hash(pick+73u)%(uint)RoomCount(floor));
            if(identity==0){floor=first;room=0;}
            if(Kind==K.School&&person.School==Lot&&Use(floor,room)==IndoorUse.Library)
                room=0;
            if(Kind==K.Clinic&&person.ClinicLot==Lot&&person.Work!=Lot)room=0;
            if(Kind==K.Industry&&Use(floor,room)==IndoorUse.Storage)room=0;
        }

        public IndoorUse Use(int floor,int room)
        {
            if(Mixed&&floor<Clamp(retailLevels,1,Max(1,Floors-1)))return IndoorUse.Retail;
            switch(Kind){
                case K.Homes:
                    if(!house)return IndoorUse.Apartment;
                    if(floor>0)return room%3==1?IndoorUse.Bathroom:IndoorUse.Bedroom;
                    if(room==0)return IndoorUse.Living;
                    if(room==1)return Rooms.Length==2&&Floors==1?IndoorUse.Bedroom:IndoorUse.Kitchen;
                    if(room==3)return IndoorUse.Bathroom;
                    return IndoorUse.Bedroom;
                case K.School:return room>0&&room==Rooms.Length-1&&floor==0?IndoorUse.Library:IndoorUse.Classroom;
                case K.Clinic:return room%4==3?IndoorUse.Office:IndoorUse.Clinic;
                case K.Park:return room==0?IndoorUse.Office:IndoorUse.Storage;
                case K.Industry:case K.Water:case K.Power:
                    return room%3==1?IndoorUse.Storage:IndoorUse.Workshop;
                case K.Shops:
                    if(floor==0&&design!=2)return IndoorUse.Retail;
                    if(design==3&&floor>0)return IndoorUse.Bedroom;
                    return IndoorUse.Office;
                default:return IndoorUse.Office;
            }
        }

        public string Label(int floor,int room)
        {
            floor=Clamp(floor,0,Floors-1);room=Clamp(room,0,Rooms.Length-1);
            var names=labels[floor]??=new string[Rooms.Length];
            if(names[room]!=null)return names[room];
            var use=Use(floor,room);
            string name=use switch{
                IndoorUse.Apartment=>"Unit",IndoorUse.Living=>"Living room",IndoorUse.Retail=>"Shop",
                IndoorUse.Clinic=>"Exam room",IndoorUse.Bedroom when Kind==K.Shops=>"Guest room",
                _=>use.ToString()
            };
            return names[room]=house&&Rooms.Length<=4?name:name+" "+((floor+1)*100+room+1);
        }

        public IndoorRoute Route(bool entering,bool lift,int floor=-1,int room=-1,int groundRoom=-1)=>
            new IndoorRoute(this,entering,lift,floor<0?TargetFloor:Clamp(floor,0,Floors-1),
                            Clamp(room<0?TargetRoom:room,0,RoomCount(floor<0?TargetFloor:floor)-1),groundRoom);
    }
}
