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
