# Tidehaven Fusion 0.19.5

Open **Build → Fusion-0.19.5 → Tidehaven.app**. Select **Cities → Real maps → Tokyo** or **Cities → Original cities → Eastbank**. After the map loads, press **F3** (or **Fn + F3**) and pan with **WASD**. Try zooming in, immediately reversing the wheel and dragging near the horizon. The bottom row records the longest Unity frame and counts frames of at least 100 ms while the panel is open. Toggle F3 off and on to reset it.

## Changes

- Held keys now follow the same acceleration curve at different frame rates. The scroll wheel uses the displayed distance to limit jumps when you reverse a zoom. Dragging near the skyline uses a tilted plane to avoid extreme movement. Clicking still uses the real city geometry.
- During movement, large replacement districts upload in slices of about 4 MiB per frame. Buildings, vegetation and picking heights switch together when ready. A newly exposed district with no previous geometry can still exceed this budget.
- Cached blocks now count against the time available for each frame. Slower pans and turns keep the moving shadow settings active. Static street models reuse GPU visibility results while the camera and placements stay unchanged.
- Other sessions contributed elevated metro and train routes, road resurfacing, lot layouts, vehicle and surface details, walking routes and local search. On Mac, the running game accepts local search requests in its private session directory. Launch with `-noLiveSearch` to disable that feature.

## How to reproduce

Run these commands individually from the project root. The first pans, turns and zooms across both cities twice. The second orbits rush-hour traffic for 240 frames and checks that a walker and a driver can be selected.

```sh
game=Build/Fusion-0.19.5/Tidehaven.app/Contents/MacOS/Tidehaven
"$game" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -havenDense -havenPan -havenPanCsv -logFile "$PWD/pan.log"
"$game" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -havenDense -havenStreetLoad -gpuActors -havenPanCsv -logFile "$PWD/traffic.log"
```

Each log has a companion `.log.csv` file. The measured interval spans consecutive poses. The Unity frame delta can fall on an adjacent sample. Time from the end of camera rendering to the next update includes UI, display presentation and scheduling. It cannot identify GPU time on its own. The replay exercises rendering and streaming on a fixed route. Editor checks separately exercise input smoothing at 30, 60, 120 and alternating frame rates.

## What happened to the one-second pause

In the instrumented display-sync build, an Eastbank frame lasted 1,022.23 ms. The main camera took 0.76 ms and the game update took 9.64 ms. The interval between rendering and the next update accounted for 1,011.74 ms. The window was unfocused, with no focus change or recorded collection. An earlier rush-hour test also had a 1,019.1 ms Unity frame. The logs are in **Tests → Before**.

That changed the frame pacing decision. On Mac the app now targets the reported refresh rate, limited to 30–120 FPS with a 60 FPS fallback, and disables Unity's vertical sync wait. Use **Display sync.command** or `-havenSync` for the previous behavior. Timing can vary with the display and other applications. This change may introduce tearing on some displays.

### Windowed results

Three launches of the extracted 0.19.5 app on an Apple M5 Pro, 1600 × 960, reported 120 Hz. Each row covers two 300-frame passes. The columns use measured time between poses and include all frames. The camera windows reported no input focus. Other applications were active. The replays exclude initial map loading.

| Run | City | FPS by pass | P95 by pass in ms | Longest in ms | Frames over 33.34 ms |
| --- | --- | --- | --- | ---: | ---: |
| ship | Eastbank | 101.4 / 92.1 | 16.4 / 19.1 | 86.3 | 1 |
| ship | Tokyo | 62.6 / 66.3 | 18.9 / 20.3 | 35.3 | 1 |
| second | Eastbank | 80.9 / 90.6 | 24.1 / 18.6 | 34.1 | 1 |
| second | Tokyo | 59.5 / 64.1 | 24.5 / 24.7 | 32.7 | 0 |
| third | Eastbank | 96.0 / 107.8 | 19.9 / 14.7 | 25.9 | 0 |
| third | Tokyo | 70.2 / 42.8 | 18.7 / 45.5 | 83.6 | 40 |

Across 3,600 poses, none reached 100 ms. Unity's largest reported delta was 91.0 ms. The 86.3 ms wall peak included 78.2 ms between camera callbacks. The busiest Tokyo pass still stuttered. A fresh 0.19.4 replay also ran without a one-second pause, so a few clean runs cannot establish that the intermittent stall is gone.

The two forced GPU traffic tests rendered all 480 frames through indirect draws. They averaged 97.1 and 87.1 FPS with worst intervals of 24.1 and 25.2 ms. Automatic mode used CPU batches for the smaller crowd on the third run. Both paths retained picking.

## Build records

The player and Unity archive use revision `7440879` with Unity 6000.3.24f1. Subsequent editor tests at `478d6d0` verify rejected metro and rail extensions and service reloads. See **Tests** in the release folder for Unity checks, the frame CSVs and the replay logs. Files named **batch** are offscreen tests. Their FPS does not represent windowed play.
