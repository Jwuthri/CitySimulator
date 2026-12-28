using UnityEngine;

namespace Haven
{
    public enum Kind : byte { Empty, Road, Homes, Shops, Industry, Park, Power, Water, School, Clinic, Parking, Offices }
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
        public int value, traffic, pollution, mood; // 0..100
        public bool connected, power, water, health, education, park;
        public int group;
        public int busMask, riders, metroMask, jobs;
        public bool metroStop;
        // Each operator owns two lane taper bits and one planting exclusion.
        [System.NonSerialized] internal byte metroWorks;
        internal int Median=>(metroWorks|metroWorks>>2)&3;
        public bool mapped; // OSM parcel and infrastructure
        public int design, income, build; // catalog choice, housing tier, remaining construction days
        public int lotParent; // zero for a primary address, otherwise address + 1
        public byte lotWidth, lotDepth, west, south, layout, turns, quality;
        public byte serviceCut; // Percent withheld. Saves without this field remain fully funded.
        public LotRules rules;
        public WingPlan wings;
        public byte decks,parkingFee;
        // Raw zeroes on imported addresses denote the original single tile.
        public int Width=>Unity.Mathematics.math.max(1,(int)lotWidth);
        public int Depth=>Unity.Mathematics.math.max(1,(int)lotDepth);
        public int Area=>Width*Depth;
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
