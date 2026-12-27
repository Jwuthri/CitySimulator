using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    internal struct RailStop
    {
        public int Tile, Distance, Headway, Count;
    }

    /// <summary>
    /// Catchment for each line, packed into one byte per lot and line. Zero
    /// means no station within walking distance. Calculate only on timetable edits.
    /// </summary>
    [BurstCompile(CompileSynchronously = true)]
    internal struct StationAccessJob : IJob
    {
        [ReadOnly] public NativeArray<RailStop> Stations;
        public NativeArray<ulong> Access;
        public int Size;
        public bool Imported;
        public void Execute()
        {
            for (int i = 0; i < Access.Length; i++) Access[i] = 0;
            for (int line = 0; line < 8; line++)
            {
                int start = line * 16;
                // A regional map uses 16 metre cells. A ten minute walk
                // reaches 544 m for metro, or 736 m for an express station.
                int radius = Imported ? (line < 4 ? 34 : 46) : (line < 4 ? 9 : 15);
                int shift = line * 8;
                for (int ordinal = 0; ordinal < Stations[start].Count; ordinal++)
                {
                    int station = Stations[start + ordinal].Tile;
                    int cx = station % Size, cz = station / Size;
                    for (int z = math.max(0, cz - radius); z <= math.min(Size - 1, cz + radius); z++)
                    for (int x = math.max(0, cx - radius); x <= math.min(Size - 1, cx + radius); x++)
                    {
                        int distance = (x - cx) * (x - cx) + (z - cz) * (z - cz);
                        if (distance > radius * radius) continue;
                        int i = z * Size + x;
                        ulong access = Access[i];
                        int previous = (int)((access >> shift) & 255) - 1;
                        if (previous >= 0)
                        {
                            int old = Stations[start + previous].Tile;
                            int dx = old % Size - x, dz = old / Size - z;
                            if (dx * dx + dz * dz <= distance) continue;
                        }
                        Access[i] = (access & ~(255UL << shift)) | ((ulong)(ordinal + 1) << shift);
                    }
                }
            }
        }
    }

    public sealed partial class CitySim
    {
        public int[][] MetroTrips { get; } = new int[4][];
        public int[][] TrainTrips { get; } = new int[4][];
        public int[] RailRiders { get; } = new int[8];
        NativeArray<RailStop> stations;
        NativeArray<ulong> railAccess;
        NativeArray<int> railFlows;
        bool railEnabled;

        void InitRail()
        {
            stations = new NativeArray<RailStop>(8 * 16, Allocator.Persistent);
            railAccess = new NativeArray<ulong>(map.Length, Allocator.Persistent);
            railFlows = new NativeArray<int>(8 + 8 * 256, Allocator.Persistent);
            for (int i = 0; i < 4; i++) MetroTrips[i] = TrainTrips[i] = Array.Empty<int>();
        }

        void DisposeRail()
        {
            if (stations.IsCreated) stations.Dispose();
            if (railAccess.IsCreated) railAccess.Dispose();
            if (railFlows.IsCreated) railFlows.Dispose();
        }

        /// <summary>
        /// Supply ordered station tile IDs and headways in minutes. Metro uses
        /// slots 0–3 and train uses 4–7. A zero headway suspends the line.
        /// Call Refresh once after applying all changes to the transport network.
        /// </summary>
        public void SetRailServices(int[][] metro, int[][] train, int cost, int[] minutes)
        {
            bool changed = false;
            railEnabled = false;
            stableParcels = false;
            State.RailCost = math.max(0, cost);
            for (int line = 0; line < 8; line++)
            {
                int slot = line % 4;
                var group = line < 4 ? metro : train;
                var matrix = line < 4 ? MetroTrips : TrainTrips;
                int[] route = group != null && slot < group.Length ? group[slot] : null;
                int count = math.min(16, route?.Length ?? 0);
                int interval = minutes == null || line >= minutes.Length ? 0 : math.clamp(minutes[line], 0, 1440);
                bool activeLine = count >= 2 && interval > 0;
                for (int k = 0; k < count; k++) activeLine &= (uint)route[k] < (uint)map.Length;
                railEnabled |= activeLine;
                if (matrix[slot].Length != count * count) matrix[slot] = new int[count * count];
                int length = 0;
                for (int k = 0; k < 16; k++)
                {
                    int index = line * 16 + k;
                    var before = stations[index];
                    var current = default(RailStop);
                    if (activeLine && k < count)
                    {
                        if (k > 0)
                        {
                            int dx = route[k] % size - route[k - 1] % size;
                            int dz = route[k] / size - route[k - 1] / size;
                            length += math.max(1, (int)math.round(math.sqrt(dx * dx + dz * dz)));
                        }
                        current = new RailStop { Tile = route[k], Distance = length, Headway = interval, Count = count };
                    }
                    changed |= before.Count != current.Count || before.Tile != current.Tile;
                    stations[index] = current;
                }
            }
            if (changed)
                new StationAccessJob { Stations = stations, Access = railAccess, Size = size, Imported = State.ImportedGrid }.Schedule().Complete();
        }

        void PublishRail()
        {
            State.RailIncome = stats[0].RailRevenue;
            NativeArray<int>.Copy(railFlows, 0, RailRiders, 0, 8);
            for (int line = 0; line < 8; line++)
            {
                var matrix = line < 4 ? MetroTrips[line] : TrainTrips[line - 4];
                if (matrix.Length > 0) NativeArray<int>.Copy(railFlows, 8 + line * 256, matrix, 0, matrix.Length);
            }
        }
    }
}
