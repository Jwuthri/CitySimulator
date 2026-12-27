# Accelerated days in Fusion 0.18.3

On an Apple M5 Pro, the typical daily update for Eastbank took **64–69 ms**, down from **120–121 ms**. The city starts with 100,000 residents. At 8× with Days fast on, the rotating camera averaged **40.9 FPS**, up from **15.9 FPS**. The simulation still has a visible pause at midnight.

To try it, save your current city and choose **Cities → Original cities → Eastbank → Start Eastbank**. Choose Fast detail, enable **Days fast** and select **8×**. Turn Days fast off when you want to follow a trip.

## Same number of days

Each run started fresh and warmed up for four days. The next 40 days included the same monthly settlement. The timer covered the simulation, passenger bookings, street indexing, map updates and awards. Parking collection, rendering and the extra correctness checks ran outside the timed interval.

| Run order | Median day | 95th percentile | Simulation mean | Bookings mean | Street mean | Map and awards mean |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Before 1 | 120.41 ms | 166.09 ms | 76.53 ms | 43.30 ms | 5.27 ms | 0.27 ms |
| After 1 | 63.98 ms | 78.91 ms | 35.42 ms | 28.88 ms | 0.46 ms | 0.12 ms |
| After 2 | 68.84 ms | 84.29 ms | 39.64 ms | 27.60 ms | 0.56 ms | 0.16 ms |
| Before 2 | 121.25 ms | 146.46 ms | 73.77 ms | 43.72 ms | 5.44 ms | 0.28 ms |

All six checkpoints agreed across the four runs. Day 44 ended with 100,695 residents, 46,977 workers, 40,320 households, 81 happiness, 67 traffic, $593,893 and 91,040 bookings. The seat check found no overlaps or unassigned passengers. Incremental overlays and minimap pixels matched full redraws after advancing each layer by a day. These checks cover selected city totals and map output. They do not compare every citizen's state.

## Rotating camera at Fast 8×

| 360 frames at 1600 × 960 | Average FPS | 95th percentile frame | Worst frame | Days elapsed | Approximate days per second |
| --- | ---: | ---: | ---: | ---: | ---: |
| Before | 15.9 | 188.3 ms | 265.9 ms | 117 | 5.2 |
| After | 40.9 | 77.9 ms | 133.0 ms | 70 | 8.0 |

The camera follows the same path over 360 frames. Faster rendering finishes the path sooner, so fewer dates pass. Days per second uses the elapsed days multiplied by FPS and divided by 360. The fixed-day test above controls for this difference. Background build activity varied during testing. These local measurements will vary with hardware, resolution and the city.

### Repeat with other QA players closed

The second comparison ran the extracted release first, followed by the baseline. Both used the same 360-frame route. The variation across runs makes the fixed-day measurements above a better guide to the CPU savings.

| Fast 8× | Average FPS | 95th percentile frame | Worst frame | Days elapsed | Approximate days per second |
| --- | ---: | ---: | ---: | ---: | ---: |
| Before | 27.2 | 111.1 ms | 122.3 ms | 102 | 7.7 |
| Release ZIP | 60.5 | 55.1 ms | 55.6 ms | 48 | 8.1 |

## What changed

- Hospitals serve separate queues by urgency and bed requirement. A full ward can leave an outpatient slot available. Shift staffing and daily hiring reuse calculated data.
- Bus lines plan in parallel. Unchanged timetable inputs and interchange searches can be reused while live travel costs still decide the route.
- Street indexing processes groups of 64 residents in parallel and reuses parking network data.
- Daily map updates touch occupied sites and relevant roads. Edits still trigger full refreshes.

## Reproduce the checks

Run `./Tools/mac.sh build` followed by `./Tools/mac.sh days`, `./Tools/mac.sh dense` and `./Tools/mac.sh camera` from the project root. Logs go to `Build/Fusion-Master`. Compare the lines beginning with `Day checkpoint` across runs.

The comparison used `abe5cf4` with the same timing harness and `cde1240` with the optimizations. The release also includes the arena entrance and diagnostic changes in `b575de3`. Its fixed-day rerun matched all six checkpoints and measured 68.88 ms median and 83.40 ms at the 95th percentile.

## Checks on the extracted release

The player extracted from the final ZIP ran the same fixed-day test in 64.73 ms median and 75.64 ms at the 95th percentile. It matched the original checkpoints and passed the seat and overlay checks. One rotating test during other QA work gave 58.8 FPS, a 55.3 ms 95th percentile and 49 days in 360 frames. The calendar advances at around eight days per second at this setting when the hardware keeps up.

Panning and zooming at 1× with Days fast off gave the following results. Each route crosses geometry detail thresholds in both directions. The last column counts frames over 33.34 ms.

| Map | Pass | Average FPS | 95th percentile | Slow frames |
| --- | ---: | ---: | ---: | ---: |
| Eastbank | 1 | 73.3 | 22.5 ms | 1 of 300 |
| Eastbank | 2 | 75.9 | 22.4 ms | 2 of 300 |
| Tokyo | 1 | 63.2 | 33.8 ms | 18 of 300 |
| Tokyo | 2 | 65.7 | 43.5 ms | 17 of 300 |

One development player crashed on exit after completing the camera route. The native stack included Unity and CoreVideo display code. The cause remains unresolved. Three camera runs from the first archive and one from the final archive completed and shut down cleanly. Two earlier gameplay tests exited before their completion markers. Both passed on the release build, including saving and reopening Eastbank, multi-leg travel in Crossbay and 10,221 bus stop calls.
