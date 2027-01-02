using UnityEngine;

namespace Haven
{
    public enum Kind : byte { Empty, Road, Homes, Shops, Industry, Park, Power, Water, School, Clinic, Parking, Offices, Waste=14, Police, Fire } // Tool ids 12 and 13 are parking and curves.
    public enum Land : byte { Plain, Sea, Ridge }

    [System.Serializable]
    public struct Tile
    {
        public Kind kind;
        public Land land;
        public int level; // 0 zoned but undeveloped, 1..5 built
        public int potential; // local development limit, given current amenities and nearby businesses
        public int people; // residents or filled jobs
        public int age, distress; // days at this level and accumulated days of serious service failure
        public byte declineCause,studioTrade;
        public int declineSince;
        // Weekly readings survive a save. 0 is neutral, three good or bad
        // reviews in succession give the largest local effects.
        public int blockWeeks;
        public byte blockCause;
        internal readonly int BlockValue=>4*blockWeeks;
        internal readonly int BlockMood=>blockWeeks*2;
        internal readonly string BlockStage=>blockCause>=1&&blockCause<=3&&blockWeeks>=0?"Slipping":blockWeeks<0?(blockCause>=4?"Recovering":blockWeeks<=-3?"Run down":"In decline"):
            blockWeeks==3?"Thriving":blockWeeks>0?(blockCause==4?"Slipping":"Improving"):blockCause>=4?"Stable":"At risk";
        internal readonly string BlockAdvice=>blockCause switch{
            1=>"Restore road access, water and power",
            2=>"Clear the local waste backlog",
            3=>"Repair damaged buildings and fill vacancies",
            4=>"Add a park and sustain local services",
            _=>"Keep homes occupied and services running"};
        public Viability condition;
        [System.NonSerialized] internal bool protectedSite;
        [System.NonSerialized] internal SiteScore siteScore;
        [System.NonSerialized] internal int brand; // Names the firm inside. Zero before the first one opens.
        public int value, traffic, pollution, mood; // 0..100
        public bool connected, power, water, health, education, park;
        public int group;
        // Recomputed after hiring. Each channel counts demand met, or load at the provider.
        [System.NonSerialized] public Unity.Mathematics.int3 coverage;
        // Amount left for pickup on a zoned lot, or stored in a landfill.
        public int refuse;
        public int processed;
        [System.NonSerialized] internal int collectionStop,cleared;
        public int busMask, riders, metroMask, jobs;
        public bool metroStop;
        [System.NonSerialized] internal bool submergedRoad,publicPath,gardenShut;
        public ushort noTurns;
        [System.NonSerialized] internal int connections;
        public bool roundabout,adaptiveSignal;
        public short benchCut; // original grade in centimetres at the rear retaining wall
        public int spanRoot; // deck owner + 1, independent of the surface street
        public RaisedSpan raised;
        public int serviceCurb; // receiving road + 1, zero uses the nearest loading point
        public int loadingMate; // other road address + 1, zero for normal parking
        public byte loadingStart,loadingEnd,loadingSide;
        public byte slip; // one plus branch direction, add four for an exit
        public byte protectedLeft,ringSize;
        public ushort priorControl;
        public ushort junction; // Two bits per approach, plus a switch retaining signs under lights.
        public byte corridor; // Full surveyed width in metres. Zero retains the original 16 m.
        // Zero length retains the historical per-cell tariff on old saves.
        public int roadStartCm,roadCm;
        public readonly int RoadWidth=>corridor==6||corridor==12||corridor==20?corridor:16;
        public ushort lanes; // Four editable strips in construction order, zero for preset roads.
        [System.NonSerialized] internal int garden;
        [System.NonSerialized] internal ushort gardenCost;
        [System.NonSerialized] internal byte gardenScore;
        public uint groundPlants; // 4 × 4 planting brush on open land.
        public uint furniture; // Four independent pavement bays on each side.
        // Each operator owns two lane taper bits and one planting exclusion.
        [System.NonSerialized] internal byte metroWorks;
        internal readonly int Median=>(metroWorks|metroWorks>>2)&3;
        [System.NonSerialized] internal byte homeWalk,walkEdges;
        public bool mapped; // OSM parcel and infrastructure
        public int design, income, build; // catalog choice, housing tier, remaining construction days
        [System.NonSerialized] internal ParcelFit parcel;
        public int lotParent; // zero for a primary address, otherwise address + 1
        public byte lotWidth, lotDepth, west, south, layout, turns, quality;
        [System.NonSerialized] public byte finish; // Wall, trim and roof. Only explicit choices enter the sparse save table.
        [System.NonSerialized] internal byte departmentCut;
        public bool privateSchool;
        public byte serviceCut; // Percent withheld. Saves without this field remain fully funded.
        public LotRules rules;
        public DistrictPlan district;
        public WingPlan wings;
        // Square metres of generated shell and its ground-floor garage. Zero keeps legacy allocations.
        public int shellPlate,garageArea;
        public byte blockForm; // 0 automatic, 1 street bar, 2 L, 3 court, 4 shared terrace
        // An existing automatic frontage keeps its seeded form through later
        // surface and finish edits. Older explicit designs retain their old form.
        public bool keepFront;
        public byte constructionEra; // 0 unknown, 1 founding, 2 expansion, 3 contemporary
        public byte shellSetback; // 0 generated, 1 fixed, 2 address variation
        internal readonly byte ExistingSetback=>shellSetback!=0?shellSetback:
            (byte)(!retainShell&&(kind==Kind.Shops||kind==Kind.Homes&&blockForm==0&&parcel.Width>=9.9f&&!district.continuous&&!Catalog.Mixed(this)&&design!=5&&wings.Tallest<=2)?2:1);
        internal readonly bool NaturalFront=>keepFront||finish==0&&facade==0&&!retainShell;
        internal Tile Finished(BuildingStyle next){
            var t=this;
            t.keepFront=NaturalFront&&(next.Key!=0||retainShell);
            t.style=next;
            return t;
        }
        public bool retainShell; // surface-only changes on a surveyed building
        [System.NonSerialized] public byte facade;
        [System.NonSerialized] internal byte packStyle;
        public BuildingStyle style{
            get=>new BuildingStyle{finish=finish,bands=facade,fromPack=packStyle};
            set{finish=value.finish;facade=value.bands;packStyle=value.fromPack;}
        }
        public byte decks,parkingFee;
        // Raw zeroes on imported addresses denote the original single tile.
        public readonly int Width=>Unity.Mathematics.math.max(1,(int)lotWidth);
        public readonly int Depth=>Unity.Mathematics.math.max(1,(int)lotDepth);
        public readonly int Area=>Width*Depth;
        internal float SiteWidth(int yaw)=>parcel.Active?parcel.Width:(yaw%180==0?Width:Depth)*Grid.Size;
        internal float SiteDepth(int yaw)=>parcel.Active?parcel.Depth:(yaw%180==0?Depth:Width)*Grid.Size;
        internal string LandSize=>parcel.Active?parcel.area.ToString("N0")+" m²":Width+" × "+Depth;
        public int curveA, curveC, curveB;
        public float curveFrom, curveTo;
    }

    public static class Grid
    {
        public const int N = 512, Size = 16, Count = N * N;
        public const float SeaLevel = -1.45f;
        public static bool Inside(int x, int z) => (uint)x < N && (uint)z < N;
        public static int Index(int x, int z) => x + z * N;
        public static int StyleSeed(int x,int z) => x<128 && z<128 ? x+z*128 : x<256 && z<256 ? 16384+x+z*256 : 81920+Index(x,z);
        public static Vector3 Pos(int x, int z) => new Vector3(x * Size, 0, z * Size);
        public static Kind At(Tile[] map, int x, int z) => Inside(x, z) ? map[Index(x,z)].kind : Kind.Empty;
        public static bool Zoned(Kind k) => k == Kind.Homes || k == Kind.Shops || k == Kind.Industry || k == Kind.Offices;
    }
}
