# Tidehaven Fusion Concourse 0.13.0 playtest

This release ran on an Apple M5 Pro with Metal at 1600 × 960 in a window. Unity 6000.3.24f1 targeted 90 FPS. Other work was running on the same machine. These short samples describe these specific views. Results vary with hardware, view, time speed and population.

## Following a person

| Camera | Mean FPS | Sample |
| --- | ---: | ---: |
| Crossbay wing crossing | 88.0 | 180 frames |
| Port Azure stairs | 90.1 | 150 frames |
| Eastbank street follow | 83.4 | 135 frames |
| Port Azure flyover at 8× | 82.6 | 450 frames |

The Port Azure flyover recorded 43.9 ms at the 99th percentile. The indoor camera tests sampled an entire animated route including transitions. The city renders one selected indoor subject. Unchanged cutaway views reuse the last frame, and the studio retains the walker meshes and render target between wings.

## Eastbank with 100,000 starting residents

| Graphics | Speed | Residents | Days advanced | Mean FPS | Frame p95 (ms) | Frame p99 (ms) | Longest (ms) |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| High | 1x | 100,000 | 0 | 63.8 | 44.1 | 56.0 | 99.2 |
| High | 8x | 100,000 | 0 | 65.2 | 24.9 | 27.6 | 29.5 |
| Fast | 8x | 102,043 | 84 | 33.6 | 99.0 | 122.2 | 144.2 |

Each run sampled 360 frames after warm-up. Fast graphics here also used accelerated days. Day changes update households, schedules and transport bookings, and can produce visible stalls. Leave fast days off for smoother tracking.

## Real-map flights

| City | Speed | Mean FPS | Frame p95 (ms) | Longest (ms) |
| --- | --- | ---: | ---: | ---: |
| Tokyo | 8x | 88.1 | 11.2 | 22.3 |
| Barcelona | 1x | 83.2 | 17.8 | 45.4 |
| Dubai | 1x | 89.7 | 11.1 | 11.7 |
| Paris | 1x | 88.8 | 11.3 | 20.2 |
| San Francisco | 1x | 88.7 | 11.1 | 22.0 |
| New York | 1x | 89.9 | 11.1 | 11.5 |
| London | 1x | 89.9 | 11.1 | 11.3 |

## Daily simulation in the Unity editor

The 512 × 512 simulation used synchronous Burst compilation, safety checks, ten days of warm-up and twenty measured days. Times below are in milliseconds. Road refresh and state copy are separate operations.

| Initial residents | Final | Median daily step | Daily p95 | Median road refresh | Median state copy |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 10000 | 9500 | 3.84 | 4.24 | 18.45 | 19.45 |
| 50000 | 47344 | 22.22 | 31.82 | 45.27 | 8.19 |
| 100000 | 94383 | 38.03 | 48.53 | 83.30 | 23.52 |

## Route checks

The editor exercised 1,152 six-wing trips on two lot sizes in four rotations, 1,024 paired home and workplace assignments and 162 additional Crossbay routes. The player followed a resident around three wings to the original room, then tested an overflow parking trip to a secondary wing and back to the car. The lot test checked both shared and curb spaces.

| City | Routes sampled | Segments | At interchanges | Violations |
| --- | ---: | ---: | ---: | ---: |
| Port Azure | 164 | 5450 | 306 | 0 |
| Crossbay | 240 | 11921 | 1460 | 0 |
| Tokyo | 224 | 51310 | 3820 | 0 |

The walking tests sampled 68,681 path segments against the simulated obstacles. They cover selected routes and cannot guarantee collision-free movement on every custom site or mapped street.

## Reproduce

Run `./Tools/mac.sh` with each of `test`, `build`, `wings`, `lots`, `smoke`, `maps`, `dense` and `scale` from the Unity project directory. Player checks run in their own save directory. The release folder contains the logs and screenshots.
