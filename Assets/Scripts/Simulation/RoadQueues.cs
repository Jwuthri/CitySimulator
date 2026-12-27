using Unity.Mathematics;

namespace Haven
{
    // Eight bytes per site. The network job estimates pressure before mode
    // choice. The ledger publishes a second pair using actual driver counts.
    // Keeping the two separate avoids feeding yesterday's cache into a reload.
    internal struct RoadQueues
    {
        public byte Capacity, Wave, TowardJobs, TowardHomes;
        public byte ExpectedAM, ExpectedPM, Morning, Evening;

        public int Pressure(int trips) => math.min(100, 138 * trips / (math.max(1,(int)Capacity) + trips));

        // Propagate only excess demand. Each intervening cell can store some
        // of the queue. A saturated approach spills farther than a light one.
        public static int Upstream(int pressure) => math.max(0, pressure - (pressure >= 60 ? 9 : 14));

        public void Forecast(int trips)
        {
            int local = Pressure(trips);
            ExpectedAM = (byte)math.max(local, (int)TowardJobs);
            ExpectedPM = (byte)math.max(local, (int)TowardHomes);
            // The propagation scratch byte now holds the free approach load.
            Wave = (byte)local;
        }

        public int Publish(int trips)
        {
            int actual = Pressure(trips);
            // A better transit service takes motorists out of queues even
            // when the underlying origins and workplaces have not changed.
            int baseline = actual + math.max(0, Wave - actual) / 2;
            Morning = (byte)math.min(100, baseline + (ExpectedAM - Wave) * 2 / 3);
            Evening = (byte)math.min(100, baseline + (ExpectedPM - Wave) * 2 / 3);
            return (Morning + Evening) / 2;
        }

        // A daily profile fits the same clock as resident schedules. Morning
        // arrivals concentrate around 08:30 and departures around 17:30.
        public static int At(float minute, int am, int pm)
        {
            if ((am | pm) == 0) return 0;
            if (minute < 0 || minute >= 1440) minute -= math.floor(minute / 1440f) * 1440f;
            float daylight = math.smoothstep(285f, 455f, minute) * (1 - math.smoothstep(1140f, 1335f, minute));
            float baseLoad = (.06f + .19f * daylight) * (am + pm);
            float morning = 1 - math.smoothstep(18f, 164f, math.abs(minute - 510));
            float evening = 1 - math.smoothstep(23f, 169f, math.abs(minute - 1050));
            return (int)(.5f + baseLoad + (am - baseLoad) * morning + (pm - baseLoad) * evening);
        }

        public static float Seconds(int pressure)
        {
            float excess = math.max(0, pressure - 15) * (1f / 85);
            return excess * (.6f + 5.4f * excess);
        }
    }

    public sealed partial class CitySim
    {
        internal int Congestion(int tile, float minute)
        {
            if ((uint)tile >= Tiles.Length || Tiles[tile].kind != Kind.Road || !sites.IsCreated) return 0;
            var q = sites[tile].Queues;
            return math.min(100,RoadQueues.At(minute, q.Morning, q.Evening)+EventPressure(tile,minute));
        }

        // Additional city seconds for crossing this tile, excluding signal dwell.
        internal float QueueSeconds(int tile, float minute) => RoadQueues.Seconds(Congestion(tile, minute));
    }
}
