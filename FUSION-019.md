# Tidehaven Fusion 0.19.0

Open **Build → Fusion-0.19.0 → Tidehaven.app**. Save your current city before switching maps. Pick **Cities → Original cities → Eastbank**, choose **100k**, **250k** or **500k**, then click **Start Eastbank**. For real streets, try **Cities → Real maps → Tokyo**.

Use **WASD** to pan, the wheel to zoom and **N** for daylight, sunset and night. **F3** opens the performance panel. On some keyboards use **Fn + F3**. The chart shows the last 120 frames. The 95th percentile (P95) is the time within which 95% of frames completed. Lower is better. The memory counter measures Unity allocations. Driver timings show a dash when unavailable.

## What shipped

| Version | Changes |
| --- | --- |
| 0.18.6 and 0.18.7 together | Overnight bus schedules, passenger reservations and boarding indexes run in Unity jobs when the city is eligible. Detailed blocks use compute culling and indirect drawing for building models and parked vehicles on supported GPUs. Mapped streets have conservative façade occlusion. This release also adds F3 and the larger Eastbank scenarios. |
| 0.18.8 | The camera can pan, orbit and zoom while the next day is being calculated. A dense street view can select up to 862 nearby journeys plus 160 through drivers. The view adjusts the budget to frame time and keeps collision and picking checks. The booking jobs reuse a list of riders in citizen order. |
| 0.18.9 | Mapped districts predict up to 320 ms or 360 m of camera movement. Visible requests have priority. Geometry is built on spare workers and applied only when requested. Both city blocks and mapped districts limit inactive mesh memory. |
| 0.19.0 | Daylight, sunset and night skies, varied building finishes and window lighting, backlit foliage, wheel tracks, curb wear and four single-lot gardens. The regional day experiment in Tools is separate from the Unity simulation. |

## Where the optimization applies

- For overnight updates, use Inspect with no open panel, selected person, active search or hover over a person. The threshold is 12,000 residents. The last vehicle and pedestrian positions stay visible until the new day is ready. Clicking to inspect or edit waits for current data. Venue lots keep synchronous transit bookings to preserve attendance, congestion and seat priority.
- Camera lookahead applies to real maps. The two mesh budgets cover retained geometry, excluding currently displayed meshes, worker scratch space, textures and simulation memory. They scale with available memory. Each reached a limit of 128 MiB on the test Mac.
- The GPU street path needs at least 128 detailed placements. Smaller sets and unsupported hardware use CPU batches. Moving actors and the simulated city continue to use the CPU. The mapped occlusion test requires an opaque wall to cover a whole distant district. The Tokyo orbit did not trigger this optimization, so the timing results cannot establish a benefit from occlusion.
- The day replay compares exact booking times and seats with the full-population reference. The 44 dates matched across 4,184,124 passenger legs. At 250k and 500k, the 20-day tests verified census and seat consistency. Service capacity left 4,288 and 4,174 legs respectively without assignments. No double bookings were detected.

## Measurements on the release player

These are local measurements on an Apple M5 Pro with Metal. The game was extracted from the macOS ZIP and run in a 1600 × 960 window. No Unity build ran during the windowed comparison. Other applications were open. Different displays, hardware and cities can give different results.

For each of 64 Eastbank midnights the test kept the longest frame from the start of the transition through the first morning frame. Both runs used Fast detail and 100,000 initial residents. The camera moved during the test. The control used the same 0.19.0 binary with `-singleFrameDay`.

| Windowed run | Median worst frame | P95 worst frame | Maximum | Median time to publish the new day |
| --- | ---: | ---: | ---: | ---: |
| Publish on next frame | 32.04 ms | 36.18 ms | 42.80 ms | 36.80 ms |
| Keep rendering while jobs run | 6.94 ms | 6.94 ms | 6.94 ms | 29.30 ms |

The new run displayed 239 intermediate frames including warmup. Both produced the same digest, `C39BA5C0F6B3976E`. The repeated 6.94 ms value matches the display cadence. These timings describe the frames Unity reported. They do not measure input latency or imply that all the daily work fits in a single frame.

| Windowed camera replay | Mean FPS | P95 frame | Longest frame |
| --- | ---: | ---: | ---: |
| Eastbank, first visit | 141.7 | 6.9 ms | 15.7 ms |
| Eastbank, return | 142.7 | 6.9 ms | 14.2 ms |
| Tokyo, first visit | 134.2 | 13.9 ms | 20.3 ms |
| Tokyo, return | 136.6 | 7.6 ms | 20.2 ms |

No frame exceeded 33.3 ms on this 1,200-frame route. Tokyo reused 772 cached meshes and used 37 of 97 predictions. These are results from one replay. Separate offscreen camera runs still showed occasional spikes on first visits. The larger cities are stress scenarios. With 500,000 starting residents, a synchronous day took a median of 103.2 ms and Unity reported about 1,333 MiB allocated after the 20 measured days.

All seven mapped cities loaded in the windowed Atlas test. The traffic replay checked 10,232 calls and recorded zero timing errors. The crossing fixture measured minimum queue spacing of 6.31 m and pedestrian clearance of 3.86 m. These checks cover the selected routes and junctions.

For the test records, see `Tests/window-one.log`, `window-stress.log`, `window-camera.log` and `single-render500.log` in the local release folder. Logs prefixed `ship` include batch diagnostics. The batch street test cannot deliver its simulated UI click. The windowed street test exercised the Skip wait button successfully.

## Reproduce the checks

Run `./Tools/mac.sh test` and `./Tools/mac.sh build` from the project root. The release player was built with Unity 6000.3.24f1. The packaged player and source archives are accompanied by SHA-256 checksums, build information and test logs.

| Command after building | What to look for |
| --- | --- |
| `./Tools/mac.sh stats` | F3 values and frame times through a rotating camera replay |
| `./Tools/mac.sh stress` | Four warmups, 64 measured midnight transitions and 1,920 timetable samples |
| `./Tools/mac.sh calendar` | Exact daily results against synchronous execution |
| `./Tools/mac.sh camera` | Two 300-frame camera passes in Eastbank and Tokyo |
| `./Tools/mac.sh 250k` and `./Tools/mac.sh 500k` | Census, camera sweep and synchronous daily throughput |
| `./Tools/mac.sh crowd`, `flow`, `junction` and `street` | Traffic, picking, boarding delays, signal queues, walking speeds and entrance controls |
| `./Tools/mac.sh skyline` | Three 1600 × 960 city captures with a missing-shader check |

To compare overnight behavior, run the same player twice from the project root. The first command forces publication on the next frame. The second draws additional frames while jobs run.

```sh
player=Build/Fusion-Master/Tidehaven.app/Contents/MacOS/Tidehaven
"$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -havenDense -havenStress -singleFrameDay -logFile "$PWD/Build/control.log"
"$player" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -havenDense -havenStress -logFile "$PWD/Build/streamed.log"
```

For offscreen tests add `-batchmode -havenRender` with Metal enabled. This renders the scene to a 1600 × 960 texture. Batch mode alone can skip the window framebuffer and UI events. Use a normal window for the street button test. Other diagnostic switches are `-cpuStreets`, `-noDistrictPrefetch` and `-noDistrictOcclusion`.
