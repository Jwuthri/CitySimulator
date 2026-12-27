# Midnight and camera performance in Fusion 0.18.4

Save your current city, then choose **Cities → Original cities → Eastbank → Start Eastbank**. Press **Esc** and select **Fast** detail. Turn on **Fast days** and choose **8×**. Watch the camera as the date changes. Use **WASD** and the scroll wheel to move between the waterfront and the city centre.

## Eastbank with 100,000 residents

Two different measurements answer two different questions. The fixed-day test measures CPU work. The rotating camera test measures the time between rendered frames as the calendar advances. The p95 is the time that 95% of frames or days finished within. All times in the tables are milliseconds.

| Build | Median day | Day p95 | Fast 8× FPS | Frame p95 | Frame p99 | Worst frame | Days/s |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 0.18.3 first | 41.31 | 47.03 | 68.9 | 43.8 | 44.5 | 88.5 | 8.0 |
| 0.18.3 repeat | 29.55 | 33.36 | 70.3 | 43.5 | 44.4 | 44.4 | 8.0 |
| 0.18.4 at 90 FPS cap | 24.39 | 26.43 | 82.1 | 22.0 | 22.2 | 22.3 | 8.0 |
| 0.18.4 final ZIP | 23.67 | 26.68 | 109.1 | 16.7 | 20.3 | 20.9 | 7.9 |

The two day columns use 40 consecutive days after four warmup days. The remaining columns use a 360-frame rotating flight at Fast detail with accelerated days. The flight covers a fixed number of frames, so a faster player can complete the route in fewer game days. Days per second uses elapsed dates multiplied by FPS and divided by 360. The final ZIP crossed 26 midnights during the timed flight, versus 41 in the repeat baseline. Both advanced about eight days per second. Since the number of midnight frames differs, use the fixed-day test to compare daily work.

## Panning and zooming

The camera runs two 300-frame passes through each city at 1× with accelerated days off. Both routes cross detail thresholds in both directions. The last column counts frames longer than 33.34 ms. The baseline and the intermediate 0.18.4 player target 90 FPS. The final Mac player follows the display refresh rate. Its average FPS reflects this change too. Use the intermediate row to compare the simulation and renderer at the original target. A first visit can still stall as a new district is loaded.

| Build | Route | FPS | p95 | p99 | Maximum | Slow frames |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| 0.18.3 repeat | Eastbank 1 | 89.1 | 11.2 | 11.6 | 21.6 | 0 |
| 0.18.3 repeat | Eastbank 2 | 88.8 | 11.1 | 21.4 | 22.3 | 0 |
| 0.18.3 repeat | Tokyo 1 | 87.4 | 11.4 | 22.3 | 43.9 | 1 |
| 0.18.3 repeat | Tokyo 2 | 88.2 | 11.3 | 16.3 | 32.5 | 0 |
| 0.18.4 at 90 FPS cap | Eastbank 1 | 88.3 | 11.6 | 17.5 | 22.2 | 0 |
| 0.18.4 at 90 FPS cap | Eastbank 2 | 88.5 | 11.4 | 18.6 | 22.3 | 0 |
| 0.18.4 at 90 FPS cap | Tokyo 1 | 88.3 | 11.2 | 21.5 | 21.9 | 0 |
| 0.18.4 at 90 FPS cap | Tokyo 2 | 88.5 | 11.4 | 16.2 | 28.1 | 0 |
| 0.18.4 final ZIP | Eastbank 1 | 118.4 | 8.3 | 12.3 | 21.1 | 0 |
| 0.18.4 final ZIP | Eastbank 2 | 119.7 | 8.3 | 8.3 | 16.7 | 0 |
| 0.18.4 final ZIP | Tokyo 1 | 118.0 | 8.3 | 16.7 | 16.7 | 0 |
| 0.18.4 final ZIP | Tokyo 2 | 118.8 | 8.3 | 8.3 | 16.7 | 0 |
| 0.18.4 repeat | Eastbank 1 | 119.1 | 8.3 | 8.3 | 16.7 | 0 |
| 0.18.4 repeat | Eastbank 2 | 119.7 | 8.3 | 8.3 | 16.7 | 0 |
| 0.18.4 repeat | Tokyo 1 | 118.8 | 8.3 | 8.3 | 16.7 | 0 |
| 0.18.4 repeat | Tokyo 2 | 119.2 | 8.3 | 8.3 | 16.7 | 0 |

These local tests used an Apple M5 Pro at 1600 × 960. Background activity varied, especially during the first baseline. The repeat baseline and the player extracted from the release ZIP use the same display settings. These results describe the tested routes and city sizes. The 90 FPS build was cbe4aa1. The final ZIP uses the same simulation and switches to Metal display link and VSync on Mac. The screen and its refresh settings affect these results. One preliminary Tokyo pass had a 76.5 ms frame while loading districts.

Two earlier camera replays and one venue run crashed in CVDisplayLink during shutdown, after recording their results. The final ZIP uses CAMetalDisplayLink. The packaged player completed both camera replays and the venue test with clean exits. The camera tests exclude a quarter-second pause before quitting. The high and confirmHigh logs cover the final player. The ship4 logs cover the older 90 FPS target.

## How the update works

- In large cities, the game schedules the next day's population jobs while rendering the closing view. The next update finishes the jobs and publishes the new date and bookings before processing input. Opening an inspector, following a resident, active searches and manual calendar jumps retain synchronous processing. A click during the transition waits for publication.
- Employment reports use compact counters. The city builds its social index alongside commute planning. Seat allocation skips departures already proven full for the same stop pair and direction during this booking pass.
- While moving, the camera checks detail levels near its path and catches up on deferred blocks after settling. Routine building changes share a frame budget. Direct edits receive priority.
- On real maps, workers prepare bounds for large districts and Unity receives separate vertex channels. The mesh cache tracks eviction order without a grid scan. A margin at the edge of the visible region avoids repeatedly hiding and showing the same district.

## Reproduce the results

After `./Tools/mac.sh build`, run `./Tools/mac.sh days`, `./Tools/mac.sh calendar`, `./Tools/mac.sh dense` and `./Tools/mac.sh camera`. Logs go to `Build/Fusion-Master`.

The calendar test advances two fresh cities through 44 midnights, first synchronously and then with jobs overlapping rendering. It compares a daily digest of city totals and 4,162,298 passenger legs, including vehicle, seat, stops, direction, boarding and exit times. It checks that each date advances once and retains the correct time past midnight. The fixed-day test also compares incremental overlays with a full redraw. All six checkpoints matched 0.18.3, ending with 100,695 residents and 91,040 bookings on day 44.
