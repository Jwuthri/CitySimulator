# Tidehaven Fusion 0.19.3

Open **Build → Fusion-0.19.3 → Tidehaven.app**. Save your current city before switching. Select **Cities → Original cities → Eastbank → 1M → Start Eastbank** for the largest scenario. Let the city settle before unpausing if you want to inspect the opening census. The simulation changes occupancy over time.

Press **F3** for the frame chart, **WASD** to pan, and **Q** or **E** to orbit. Zoom in during the morning commute and click a person or a car. For the heaviest calendar test, turn on **Fast days** and select **8×**. For more street detail, turn Fast days off. Find mapped streets under **Cities → Real maps**.

## Changes

| Release | What changed |
| --- | --- |
| 0.19.1 | The overnight update schedules utility networks, parcel development and the census first. When the population is known, Unity schedules residents, jobs, finances, travel, commuter reservations, venue visitors and boarding lists. Yesterday’s street and event views can stay on screen while the new day is calculated. |
| 0.19.2 | Moving cars and walkers use compute culling and indirect draws on supported GPUs. The renderer picks from three levels of detail. Dense mapped streets can hide medium and distant districts behind opaque walls and keep their shadows. |
| 0.19.3 | Eastbank adds a million-resident starting size. Resident slots are initialized directly in ECS chunks. Real-map files decode on a worker, repeated street names share storage, and up to four workers prepare geometry for the initial view. |

This build also brings together venue interiors, parking and rooftop alerts, Manhattan streetscape details, optional assisted search, updated skies, ground shading and foliage. The [rail planning experiment](Tools/Experiments/RAIL.md) runs separately from the Unity player.

## Where delays can still occur

- In Inspect view, a city with 12,000 residents or a venue can schedule the next day across frames. A panel, editing, or selecting a person can require immediate results. New resident storage, final publication, parking and map updates still need main-thread work. A long-running update can force a wait after 350 ms, or 850 ms in cities with at least 750,000 residents.
- The CPU still runs the simulation, identifies candidates, handles picking and checks spacing. Small groups use CPU batches. The default threshold for indirect actor draws is 36 candidates. Use `-cpuActors` or `-gpuActors` to compare the two paths on supported hardware.
- The real-map loading screen covers decoding, simulation setup and the first mesh uploads. The final Unity scene setup and GPU uploads still use the main thread. The 1M scenario is a stress test. Open it with `-haven1000` for direct play.
- The F3 memory counter measures Unity allocations. System memory usage can be higher. Frame times depend on display settings and other workloads. A 60 FPS frame budget is 16.7 ms.

## Repeat the checks

Use Unity 6000.3.24f1 on macOS. Run `./Tools/mac.sh test` and `./Tools/mac.sh build`, then run the following targets one at a time.

| Target after `./Tools/mac.sh` | What it checks |
| --- | --- |
| `calendar` | Compare 44 days of serial and queued simulation, including the seat, vehicle and timing for each booked leg. |
| `events` | Compare six days with five venues and parking, including a venue under construction. Check visitor travel, ticket sales, attendance and gate revenue. |
| `stress` | Replay 64 midnight transitions and 1,920 dispatch samples. |
| `crowd` | Count visible drivers and pedestrians, select each type and report GPU activity. |
| `camera` | Pan and zoom twice in Eastbank and Tokyo. Check the inactive mesh budgets and run a street-level occlusion probe. |
| `1000k` | Verify the opening census, jobs, utility access and transport. Fly a camera loop, run 20 measured synchronous days and cross three live midnights. |
| `maps` | Open all seven real cities and check mapped buildings, transport and save handling. |

## Packaged player results

These runs used the app extracted from the macOS ZIP with Metal at 1600 × 960. Other builds and applications were active on the Mac, so performance varied. Offscreen runs rendered into a texture. Use the window rows to judge play. P95 is the frame time that 95% of frames met or beat. At 60 FPS each frame has a 16.7 ms budget.

| Display | Scene | Average FPS | P95 ms | Worst ms |
| --- | --- | ---: | ---: | ---: |
| Window | Eastbank 1M, Fast | 68.3 | 27.8 | 224.9 |
| Window | Eastbank pass 1 | 67.0 | 27.8 | 48.6 |
| Window | Eastbank pass 2 | 62.5 | 34.7 | 69.4 |
| Window | Tokyo pass 1 | 44.6 | 39.5 | 70.1 |
| Window | Tokyo pass 2 | 49.0 | 40.8 | 47.7 |
| Window | Street load | 80.4 | 16.7 | 729.2 |
| Offscreen | Eastbank 1M, Fast | 65.6 | 59.0 | 368.0 |
| Offscreen | Eastbank pass 1 | 57.2 | 27.6 | 261.2 |
| Offscreen | Eastbank pass 2 | 69.6 | 27.3 | 44.9 |
| Offscreen | Tokyo pass 1 | 64.8 | 35.4 | 324.9 |
| Offscreen | Tokyo pass 2 | 57.8 | 44.2 | 54.8 |
| Offscreen | Street load | 85.3 | 17.3 | 48.0 |
| Offscreen | Street load (CPU) | 91.3 | 16.3 | 51.3 |
| Offscreen | Street load (GPU) | 80.2 | 18.6 | 44.4 |

Eastbank 1M opened with 1,000,000 residents, 400,278 households, 602,567 employed residents and complete road and utility coverage. The scale replay recounted residents and crossed three live midnights after the synchronous test. Seat checks found no overlaps. Capacity still constrained travel. The offscreen run had 30 unassigned reservations at the final check.

The actor test picked both a walker and a driver. The offscreen forced GPU run recorded lower average FPS than the CPU run under this load. This comparison does not establish a general speedup. To compare on your Mac, quit the game, then use the **CPU traffic** launcher in the release folder. Both paths still use Metal for rendering.

### Midnight transitions

For each of 64 transitions, the replay recorded the slowest displayed frame between the close of one day and the start of the next. The final column measures the median elapsed time to publish the next day. All values are milliseconds.

| Display | Mode | Median worst frame | P95 worst frame | Maximum | Time to publish |
| --- | --- | ---: | ---: | ---: | ---: |
| Window | Single frame | 72.60 | 89.60 | 95.66 | 73.49 |
| Window | Asynchronous | 13.89 | 34.72 | 41.67 | 65.05 |
| Offscreen | Single frame | 108.32 | 145.06 | 153.66 | 109.07 |
| Offscreen | Asynchronous | 15.76 | 28.44 | 47.33 | 191.53 |

Both modes gave the same digest after 1,920 dispatch samples. Rendering the previous view can lengthen elapsed time until the new day is available. The 44-day comparison also matched 4,184,124 booked legs. The six-night venue replay matched 752,728 legs and 1,332 admissions. The close-up walker capture shows the follow camera cutting through a foreground vehicle. The same effect occurs with CPU and GPU actors.

The release includes the logs under **Tests** and game captures under **Previews**. Provider checks used sample replies. No external AI account was tested.

The first windowed calendar run and some traffic and map reruns stopped receiving display frames. The camera, million-resident, midnight, traffic selection, lot and venue checks each completed in a window on separate runs. The windowed crowd test included one 729 ms interval. The first forced CPU and GPU window runs were interrupted. At 1280 × 768 both finished and picked both types of actor. CPU batches averaged 82.4 FPS and GPU batches averaged 75.7 FPS. Both had a P95 of 25.0 ms. The GPU path stayed active for all 240 frames in the forced GPU run.

The first windowed Atlas run reached London after opening all seven maps. Tokyo passed the picker, transfer, floor-plan and save checks before the interruption. The offscreen rerun completed all seven flights but reported three failed UI actions in Tokyo, where batch mode lacks the window input used by the simulated clicks. See `live-atlas.log` and `batch-review-atlas.log`.

A complete 1280 × 768 windowed retry passed all seven cities, including the three Tokyo UI checks. The run checked exact building selection, two transfers, floor access, demolition, undo, and a save round trip. See `compact-atlas.log`.
