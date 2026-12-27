# Tidehaven Fusion Link 0.7.0 playtest

These short local runs used the Apple M5 Pro, Unity 6000.3.24f1 and Metal. The game targets 90 FPS. Other applications were running. The numbers describe this machine and these camera paths. Performance varies with the city, viewing distance and background load.

## Mac player at 1600 × 960

Port Azure averaged **88.6 FPS** over a 450-frame flyover with the clock at 8×. The 99th percentile frame took 15.0 ms. Eastbank followed resident 1295 for 135 frames at **89.3 FPS**. They moved 1.70 m and kept the same identity.

### Real maps

The camera rotated for 240 frames in Tokyo and 75 in each other city. Loading measures initialization through the first frame. Distant meshes stream in later. The last two columns show the 95th percentile and longest frame time.

| Center | Residents | Polygons | Load | Speed | Mean FPS | Frame p95 | Longest |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Tokyo | 108,927 | 129,819 | 1.44 s | 8× | 88.2 | 11.3 ms | 22.3 ms |
| Barcelona | 94,095 | 116,171 | 1.50 s | 1× | 84.3 | 21.7 ms | 33.5 ms |
| Dubai | 41,499 | 28,288 | 0.74 s | 1× | 89.8 | 11.2 ms | 11.3 ms |
| Paris | 111,019 | 84,381 | 1.42 s | 1× | 87.6 | 11.1 ms | 22.4 ms |
| San Francisco | 69,672 | 53,705 | 0.87 s | 1× | 88.8 | 11.7 ms | 15.0 ms |
| New York | 73,555 | 62,811 | 1.16 s | 1× | 88.9 | 11.5 ms | 17.5 ms |
| London | 88,489 | 81,375 | 1.22 s | 1× | 89.9 | 11.1 ms | 11.4 ms |

### Eastbank

The scenario begins with 100,000 residents. Each row covers 360 frames on the same orbit. The first two use the ordinary clock. The Fast run advances eight city days per second, including construction, employment, finances and fresh seat bookings.

| Graphics | Speed | Residents | Days | Mean FPS | Frame p95 | Frame p99 | Longest |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| High | 1× | 100,000 | 0 | 80.6 | 22.0 ms | 33.2 ms | 33.3 ms |
| High | 8× | 100,000 | 0 | 89.2 | 11.4 ms | 12.0 ms | 21.4 ms |
| Fast | 8× | 101,529 | 42 | 69.4 | 33.3 ms | 55.3 ms | 77.3 ms |

Before the Burst booking job, two accelerated runs measured 65.5 and 66.0 FPS with 44.0 ms at p95. An earlier normal-speed run had a single 876.9 ms frame. A repeat peaked at 33.3 ms. The cause of the isolated stall is unknown.

## Editor simulation

The CPU-only editor benchmark uses a 512 × 512 grid, 10 warm-up days and 20 measured days. Burst safety checks are on. Player rendering, live ticket planning and file I/O are excluded.

| Initial population | Final population | Median step | Step p95 | Median road edit | Median state copy |
| --- | ---: | ---: | ---: | ---: | ---: |
| 10,000 | 10,000 | 1.37 ms | 1.47 ms | 9.90 ms | 0.50 ms |
| 50,000 | 49,923 | 10.36 ms | 10.50 ms | 30.19 ms | 10.69 ms |
| 100,000 | 99,361 | 18.70 ms | 19.29 ms | 45.42 ms | 5.12 ms |

## Passenger checks

The test independently sorted the reservations for each vehicle and seat, then checked for overlapping travel intervals. The counts cover both directions for one simulated day in each sample.

| City | Assigned trips | Unassigned trips | Overlapping reservations |
| --- | ---: | ---: | ---: |
| Port Azure | 2,994 | 0 | 0 |
| Tokyo | 1,886 | 0 | 0 |
| Eastbank | 45,430 | 0 | 0 |

The player sampled all six trip stages on a bus, Streets Metro, Atlas subway and regional train. It compared the pinned resident with the vehicle, platform, door and passenger counts. The bus test also used both boarding buttons, saved during the ride and checked the same seat after reloading.

The booking job reuses native buffers. Each departure has one seat mask per leg. Live manifests use a 12-minute time index, and nearby street travel uses a pool of 576 route geometries plus the selected traveler. Dense crowds can overlap and the renderer hides some figures for clarity. The simulation uses direct routes, compressed time and simplified traffic.

## Reproduce

Run these from the project folder on an Apple silicon Mac with the matching editor. Player tests use temporary save slots.

```sh
./Tools/mac.sh test
./Tools/mac.sh scale
./Tools/mac.sh build
./Tools/mac.sh dense
./Tools/mac.sh smoke
./Tools/mac.sh maps
./Tools/mac.sh lots
```
