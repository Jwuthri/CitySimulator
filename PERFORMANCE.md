# Tidehaven Fusion 0.18.0 playtest

This release ran on Apple M5 Pro with Metal at 1600 × 960 in a window. Unity 6000.3.24f1 targeted 90 FPS. Other work on the machine can affect these measurements. These short samples describe these specific views. Results vary with hardware, view, time speed and population.

## Following a person

| Camera | Mean FPS | Sample |
| --- | ---: | ---: |
| Crossbay with 32 visible occupants | 89.0 | 180 frames |
| Crossbay wing crossing | 87.6 | 180 frames |
| Port Azure stairs | 90.1 | 150 frames |
| Eastbank street follow | 71.0 | 135 frames |
| Port Azure flyover at 8× | 85.5 | 450 frames |

The Port Azure flyover recorded 22.2 ms at the 99th percentile. The indoor camera tests sampled an entire animated route including transitions. The indoor crowd test found 39 people on the selected floor, placed 32 on clear paths and drew 32 at once. During the sample, 21 people changed position. Nearby occupants share street character meshes. The renderer pools their models, omits people outside the view and reuses unchanged frames.

## People, parking and junctions

The opening sample showed 13 conversations. The player test clicked a speaker and switched to the listener, checked mutual IDs, gesture state while paused, room boundaries, sightlines and separation. It also switched to following a resident and verified that visitors disappear in the connecting passage.

The three-level garage had 9 spaces and 23 recorded visits, with 12 upper-floor bookings. A test followed one driver through both ramp heights and the stair flights in both directions.

The bus test checked 10,221 stop calls, with 4,742 signal holds and 1,681 queue holds.

A controlled stop and restart measured 6.31 m minimum car spacing and 3.86 m pedestrian clearance. The live run also checked red lights, queuing, pause and 9,346 mapped approaches in Paris.

## Port Azure vegetation

These camera samples ran with textured planting at 1600 × 960, VSync off and the frame cap disabled. Each view measured 360 frames. The last view accelerates days. The faster benchmark settings differ from normal play.

| Camera | Mean FPS | City seconds elapsed | Days crossed |
| --- | ---: | ---: | ---: |
| Street | 228.93 | 1.96 | 0 |
| Garden | 307.71 | 1.78 | 0 |
| Block | 233.32 | 2.07 | 0 |
| District | 244.50 | 5.92 | 0 |
| City | 463.42 | 46.60 | 0 |
| FastDays | 347.41 | 89554.32 | 1 |

## Friends and outings

In Port Azure on day 12, the simulation recorded 3213 friendships and 109 partnerships. There were 1450 shopping plans and 884 leisure plans, with 368 residents scheduled for both. The player opened a partner profile, saved and restored the relationship, then followed another resident out and back for each activity.

| City | Shopping legs | Leisure legs | Segments | Blocked legs | Violations |
| --- | ---: | ---: | ---: | ---: | ---: |
| Port Azure | 48 | 48 | 1392 | 0 | 0 |
| Crossbay | 48 | 48 | 3695 | 0 | 0 |
| Tokyo | 48 | 48 | 4976 | 0 | 0 |

## Street pace

| City | Mode | Samples | Median (m/s) | p90 (m/s) | Peak (m/s) |
| --- | --- | ---: | ---: | ---: | ---: |
| Port Azure | walk | 268 | 1.07 | 2.10 | 2.17 |
| Port Azure | drive | 53 | 1.41 | 1.56 | 2.44 |
| Paris | walk | 29 | 1.40 | 1.41 | 1.41 |
| Paris | drive | 91 | 4.49 | 7.74 | 8.25 |

These measurements use repeated observations of on-screen travellers at a fixed 30 Hz simulation step. The test records displacement over six frames. Walking speeds include turns. Driving speeds include cruising, slowing down and parking where present. Pause, close-up playback, wait skipping and zooming out are checked separately.

## Eastbank with 100,000 starting residents

| Graphics | Speed | Residents | Days advanced | Mean FPS | Frame p95 (ms) | Frame p99 (ms) | Longest (ms) |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| High | 1x | 100,000 | 0 | 62.7 | 33.4 | 44.7 | 55.6 |
| High | 8x | 100,000 | 0 | 73.9 | 32.8 | 43.8 | 44.5 |
| Fast | 8x | 104,028 | 131 | 13.8 | 266.1 | 343.7 | 400.2 |

Each run sampled 360 frames after warm-up. Fast graphics here also used accelerated days. Day changes update households, schedules and transport bookings, and can produce visible stalls. Leave fast days off for smoother tracking.

## Real-map flights

| City | Speed | Mean FPS | Frame p95 (ms) | Longest (ms) |
| --- | --- | ---: | ---: | ---: |
| Tokyo | 8x | 87.3 | 11.3 | 22.2 |
| Barcelona | 1x | 84.3 | 18.6 | 33.4 |
| Dubai | 1x | 90.2 | 11.1 | 11.1 |
| Paris | 1x | 88.6 | 11.1 | 22.3 |
| San Francisco | 1x | 86.3 | 11.5 | 33.1 |
| New York | 1x | 77.4 | 22.4 | 23.1 |
| London | 1x | 83.3 | 22.2 | 22.6 |

## Daily simulation in the Unity editor

The 512 × 512 simulation used synchronous Burst compilation, safety checks, ten days of warm-up and twenty measured days. Times below are in milliseconds. Road refresh and state copy are separate operations.

| Initial residents | Final | Median daily step | Daily p95 | Median road refresh | Median state copy |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 10000 | 9511 | 5.79 | 6.14 | 16.76 | 1.84 |
| 50000 | 47261 | 30.22 | 30.90 | 48.98 | 53.07 |
| 100000 | 94181 | 57.80 | 59.91 | 79.14 | 17.23 |

## Route checks

The editor exercised 1,152 six-wing trips on two lot sizes in four rotations, 1,024 paired home and workplace assignments and 162 additional Crossbay routes. Indoor clearance tests covered 76 floor samples, including doorway sweeps, walking paths, furniture and other occupants. The player followed a resident around three wings to the original room, then tested an overflow parking trip to a secondary wing and back to the car. The lot test checked both shared and curb spaces. Street tests covered rail supports, shelter glass, benches, boarding paths and the removal of transit structures.

| City | Routes sampled | Segments | At interchanges | Violations |
| --- | ---: | ---: | ---: | ---: |
| Port Azure | 164 | 5933 | 136 | 0 |
| Crossbay | 240 | 12833 | 1671 | 0 |
| Tokyo | 224 | 55118 | 4234 | 0 |

The walking tests sampled 73,884 path segments against the simulated obstacles. The tests reported 0 blocked routes. They cover selected routes and cannot guarantee collision-free movement on every custom site or mapped street.

## Reproduce

Run `./Tools/mac.sh` with each of `test`, `build`, `wings`, `flow`, `junction`, `plants`, `street`, `lots`, `smoke`, `maps`, `dense` and `scale` from the Unity project directory. Player checks run in their own save directory. The release folder contains the logs and screenshots.
