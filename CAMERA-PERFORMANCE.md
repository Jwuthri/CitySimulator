# Camera movement in Tidehaven Fusion 0.18.2

The combined Mac player with the venue and surface updates is in **Build → Fusion-0.18.2 → Combined → Tidehaven.app**. The performance build used for the comparison is one folder up. Both use Fusion saves.

The main measurements compare the 0.18.1 player built from `5b0e7c1` with the 0.18.2 player built from `3fabd05`. Both ran on the same Apple M5 Pro with Metal, High detail, a 90 FPS target and a 1600 × 960 window. Background workloads varied. These are observations from this Mac.

## Pan and zoom

The replay crosses Eastbank and Tokyo twice each, with normal city time running. Each pass samples the same 300 camera positions while panning, turning and zooming between 80 and 710 world units. The second pass revisits the same districts. The old player ran immediately before the new player extracted from the shipping ZIP.

The left value is 0.18.1 and the right value is 0.18.2. Lower frame times are better. Long frames took over 33.34 ms.

| City | Pass | Mean FPS | p95 ms | p99 ms | Longest ms | Long frames |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Eastbank | 1 | 66.1 → 70.5 | 33.4 → 22.8 | 42.2 → 44.4 | 55.8 → 77.6 | 19 → 6 |
| Eastbank | 2 | 74.4 → 74.7 | 22.5 → 22.6 | 23.2 → 22.9 | 34.1 → 32.9 | 1 → 0 |
| Tokyo | 1 | 49.0 → 58.2 | 44.7 → 44.4 | 55.7 → 45.4 | 110.9 → 111.0 | 48 → 32 |
| Tokyo | 2 | 46.2 → 55.2 | 44.9 → 44.6 | 56.0 → 45.3 | 66.1 → 56.2 | 64 → 48 |

Across 1,200 frames the total went from 132 to 86. Eastbank went from 20 to 6 and Tokyo from 112 to 80. The longest frame in the new replay took 111.0 ms.

## Additional runs

The two benchmark builds also ran the route earlier while other tests were active. In this earlier pair, Eastbank ran more slowly on average and the return pass through Tokyo had four more long frames. Across both cities the number of long frames fell from 102 to 91. The table shows how much the measurements varied across runs.

| City | Pass | First pair FPS | First pair long frames | Packaged pair FPS | Packaged pair long frames |
| --- | ---: | ---: | ---: | ---: | ---: |
| Eastbank | 1 | 70.7 → 65.1 | 12 → 7 | 66.1 → 70.5 | 19 → 6 |
| Eastbank | 2 | 81.0 → 73.8 | 1 → 0 | 74.4 → 74.7 | 1 → 0 |
| Tokyo | 1 | 53.4 → 57.7 | 42 → 33 | 49.0 → 58.2 | 48 → 32 |
| Tokyo | 2 | 48.1 → 52.1 | 47 → 51 | 46.2 → 55.2 | 64 → 48 |

## Combined build

The additional replay in `combined-camera.log` tested the player built with the venue, overview and surface changes from `0eb5e86`. Several other game players ran concurrently. This was a separate integration test. It recorded 93 frames over 33.34 ms out of 1,200. Tokyo still showed a visible hitch on the first pass.

| City | Pass | Mean FPS | p95 ms | p99 ms | Longest ms | Long frames |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Eastbank | 1 | 61.5 | 22.9 | 56.2 | 111.1 | 9 |
| Eastbank | 2 | 67.4 | 22.7 | 32.9 | 33.4 | 1 |
| Tokyo | 1 | 53.3 | 44.6 | 45.2 | 167.2 | 35 |
| Tokyo | 2 | 51.3 | 45.2 | 55.9 | 66.4 | 48 |

## Eastbank with 100,000 residents

This separate flight rotates over the city for 360 frames at each setting. High 8× advances the normal clock. Fast 8× also enables accelerated calendar days. The number of completed days depends on elapsed time, so the last row covers different amounts of simulation work. The timings include rendering and passenger bookings.

| Mode | Mean FPS | p95 ms | p99 ms | Longest ms | Days completed |
| --- | ---: | ---: | ---: | ---: | ---: |
| High 1x | 72.0 → 71.8 | 32.5 → 22.5 | 43.9 → 23.0 | 44.5 → 23.1 | 0 → 0 |
| High 8x | 73.0 → 82.7 | 22.7 → 21.9 | 33.6 → 22.7 | 33.9 → 33.3 | 0 → 0 |
| Fast 8x | 10.2 → 16.0 | 288.7 → 188.5 | 322.7 → 211.5 | 377.4 → 222.6 | 134 → 117 |

The accelerated calendar still has visible pauses while the game advances the whole city. Leave **Days fast** off for smoother navigation. One earlier development build also recorded a 1,121.9 ms frame at normal-clock 8× while other builds were compiling. That stall did not recur in the release test. The cause is unconfirmed.

## What changed

- Up to four workers generate real-map district geometry. Visible gaps get priority. The previous mesh remains available for rendering and picking until the main thread uploads its replacement. Initial loading and map edits still run synchronously.
- In generated cities the camera can spread a detailed block across several frames, checking the time budget every four lots. Individual buildings and GPU uploads may still exceed the budget.
- Movement above street level reduces shadow resolution and the number of samples for ambient occlusion and night bloom. Full High settings return after the camera settles. An inactive planning overlay skips a texture copy and shader work.
- Bus doors share draw batches across routes. Trains skip out-of-view carriages and use simpler geometry in the distance. A Burst job filters nearby travelers while preserving the order used for ties.
- The daily schedule overlaps business operations, housing budgets, social matching and road counts. Traffic batches have independent counters that are combined in order. The city still waits for the daily results before publishing them.

## Reproduce

Run `./Tools/mac.sh test`, `./Tools/mac.sh build`, `./Tools/mac.sh camera` and `./Tools/mac.sh dense` from each revision. Read `Build/Fusion-Master/camera.log` and `Build/Fusion-Master/dense.log`. The release folder also includes the back-to-back replay logs as `baseline-camera.log` and `archive-camera.log`.
