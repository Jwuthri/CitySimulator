using System;
using static Haven.Grid;

namespace Haven
{
    public static class ResearchDistrict
    {
        const int Origin = 32;
        // Each block has two rows of streets with development two lots deep
        // on each side. The four residential columns hold 1,000 people in
        // total using the current catalog. Actual occupancy changes over time.
        public static Tile[] District(int width, int height, out BusLine[] lines)
        {
            var map = new Tile[Count];
            int At(int x, int z) => Index(Origin + x, Origin + z);
            for (int z = 0; z <= 10 * height; z++)
            for (int x = 0; x <= 10 * width; x++)
            {
                if (x % 10 == 0 || z % 5 == 0)
                    map[At(x, z)] = new Tile { kind = Kind.Road, level = 1 };
            }

            for (int row = 0; row < height; row++)
            for (int col = 0; col < width; col++)
            {
                void Place(int x, int z, Kind kind, int design, int level = 1)
                {
                    var t = new Tile { kind = kind, level = level, design = design };
                    if (Zoned(kind)) t.income = 1 + (x + z + col) % 3;
                    if (kind == Kind.Homes) t.people = Catalog.Capacity(t);
                    map[At(col * 10 + x, row * 10 + z)] = t;
                }
                for (int z = 1; z <= 9; z++)
                {
                    if (z == 5) continue;
                    Place(1, z, Kind.Homes, 1, 2);
                    Place(2, z, Kind.Homes, 2, 2);
                    Place(3, z, Kind.Homes, 2, 3);
                    Place(4, z, Kind.Homes, 3, 2);
                    Place(5, z, Kind.Shops, 2, 2);
                    Place(6, z, Kind.Shops, z < 5 ? 1 : 3, 2);
                }
                Place(7, 1, Kind.Power, 1);
                Place(8, 1, Kind.Water, 1);
                Place(7, 4, Kind.School, 1);
                Place(7, 6, Kind.Clinic, 1);
                Place(7, 8, Kind.Park, 2);
                Place(8, 8, Kind.Industry, 1, 3);
                Place(8, 9, Kind.Industry, 1, 3);
            }
            lines = new BusLine[Math.Min(BusNetwork.LineCount, height)];
            for (int i = 0; i < lines.Length; i++)
            {
                int[] stops = new int[Math.Min(2 * width, 24)];
                for (int j = 0; j < stops.Length; j++) stops[j] = At(2 + j * 5, 5 + i * 10);
                lines[i] = new BusLine { stops = stops };
            }
            HomeFronts.RetainHomes(map);
            return map;
        }
    }
}
