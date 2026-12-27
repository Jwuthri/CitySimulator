# Camera movement in Tidehaven Fusion 0.18.1

The camera pans through Eastbank and Tokyo twice while zooming between distances of 80 and 710 world units. Each pass visits the same 300 camera positions with the simulation active. We measured the number of frames longer than 33.34 ms, since a low average frame time can mask visible pauses.

The earlier build had 212 long frames. The updated build had 114 across the same 1,200 positions. Both runs used High detail at 1600 × 960 on an Apple M5 Pro with Metal and a 90 FPS target. The updated build ran first, followed by the earlier build. Other game tests were running on the same Mac during parts of the comparison, so performance will vary.

| City | Pass | Mean FPS | p95 ms | p99 ms | Longest ms | Long frames |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Eastbank | 1 | 49.2 → 62.8 | 55.4 → 33.4 | 66.1 → 55.6 | 89.2 → 77.4 | 52 → 17 |
| Eastbank | 2 | 58.7 → 75.9 | 34.0 → 22.4 | 55.3 → 32.7 | 66.3 → 33.6 | 33 → 2 |
| Tokyo | 1 | 44.1 → 50.6 | 55.7 → 44.4 | 65.8 → 54.5 | 99.3 → 110.8 | 54 → 41 |
| Tokyo | 2 | 37.8 → 49.9 | 66.5 → 44.8 | 77.2 → 55.5 | 89.1 → 56.5 | 73 → 54 |

The left value in each pair is the 0.18.0 result. The right value is the 0.18.1 result. The builds used revisions `ee21883` and `590d564` respectively, with the camera replay added to the earlier revision. Both builds include the camera replay. The newer build also includes the concurrent Eastbank graphics and interface changes from master. This comparison measures their combined effect.

Eastbank saw 85 long frames fall to 19 across both passes. Tokyo went from 127 to 95. One frame during the first Tokyo pass still took 110.8 ms, up from 99.3 ms in the earlier build. Streaming dense districts can still cause visible hitches.

## What changes during movement

- The camera prioritizes visible blocks. Nearby vegetation changes detail without rebuilding the buildings around it.
- Returning to a district can reuse its previous geometry. Map edits invalidate the cached copy. The real-map cache budgets 64 MiB for extra mesh data.
- Above street level, the moving camera uses a smaller shadow atlas and two cascades. Full High shadows return after the camera settles. The city keeps simulating.
- The city indexes walking trips and passenger tickets in Burst and reuses the native booking list for inspection and station activity.

## Repeat the test

Run `./Tools/mac.sh build` and then `./Tools/mac.sh camera`. Read `Build/Fusion-Master/camera.log` for individual passes. Use `./Tools/mac.sh dense` to measure the separate accelerated-day workload. These camera results cover normal time, with one pass on new terrain followed by a return trip.
