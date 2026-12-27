# Tidehaven Fusion 0.19.4

Launch **Build → Fusion-0.19.4 → Tidehaven.app**. Open **Cities → Real maps → Tokyo** and try moving across the station district at street height and from above. Press **F3** for the frame chart and the current traffic renderer. On Mac keyboards you may need **Fn + F3**. Green bars are frames up to 16.68 ms. Red bars exceed 33.34 ms.

## Camera and Tokyo

- The Mac player keeps vertical sync and uses Unity’s alternative presentation path. The previous Metal display link sometimes stopped delivering frames during the windowed tests.
- Completed district meshes enter the scene in order of visibility and proximity. A moving frame can upload about 4 MiB of queued meshes. The first district may exceed the budget so even the largest blocks eventually appear. Edits still take priority.
- Turning the zoom wheel back cancels an obsolete block replacement. The visible mesh and its picking heights stay together. Large generated blocks measure bounds in slices alongside the surface work.
- Mapped roofs and parks share vertices across triangles. Smaller districts use 16-bit indices and retain their lot addresses. Medium-distance tower trim uses fewer faces. Tokyo Station draws up to 21 carriages in three groups on hardware with instancing.
- Water reflections check the ground under the viewport in smaller patches. When panning above the streets, the mirror skips its separate shadow pass and reuses nearby views for up to 62.5 ms. Main-camera shadows remain enabled. Full reflections return after the camera settles.

## Moving vehicles and pedestrians

The moving crowd shares distant meshes while keeping its colours and gait. One compute dispatch groups visible actors by model and distance. Three sets of buffers let the next frame prepare traffic while the GPU finishes the last one. When the simulation is waiting for midnight calculations, a fixed camera can reuse the previous result.

On Metal, automatic mode switches to indirect GPU drawing at 176 candidates and back to CPU batches below 144. Other supported backends use 96 and 72. This gap prevents repeated switching at the threshold. CPU batches still draw on the GPU. The distinction is where the game prepares the draw list. The F3 traffic row reports moving street actors separately from the static street models.

To compare on the same Mac, quit Tidehaven and open **CPU traffic.command** or **GPU traffic.command** in the release folder. Both launch the same game. Unsupported devices keep the CPU path. **Eastbank 1M.command** starts the million-resident stress scenario.

## Changes from other sessions

This build includes street details across mapped and original cities, animated pedestrians with foot placement, moving wheels, vehicle lights, the city budget and loans, six tax bands, local service funding, school staffing, and the optional search shortcut **Ctrl + Shift + F**. The research tools also support searching snapshots and comparing each tax band. The ordinary search works locally.

## Repeating the tests

Run `./Tools/mac.sh test` and `./Tools/mac.sh build` with Unity 6000.3.24f1. Run `./Tools/mac.sh camera` for a 300-frame trip through each city twice. The route pans, turns and zooms between distances of 80 and 710. The camera test checks inactive mesh limits and ends with a street-level occlusion probe. Use `./Tools/mac.sh crowd` for the 240-frame rush-hour test. The test picks a walker and driver and reports indirect draw calls. Run `./Tools/mac.sh maps` to check all seven maps.

To force either traffic path, run the built executable with the following flags. Start each run after the last one has exited.

```sh
game=Build/Fusion-Master/Tidehaven.app/Contents/MacOS/Tidehaven
"$game" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -havenDense -havenStreetLoad -gpuActors -logFile "$PWD/Build/gpu.log"
"$game" -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -havenDense -havenStreetLoad -cpuActors -logFile "$PWD/Build/cpu.log"
```

## Packaged build checks

The release uses Unity player inputs from `7519efc`. All 930 files under Assets, Packages and ProjectSettings matched the build workspace. The Mac player and Burst library contain arm64 and x86_64 code. The tests ran on an Apple M5 Pro with Metal. Intel execution was not tested. Other games and builds ran on the same machine, so results can vary with system load.

The editor checks passed, including index formats, lot tags, mesh bounds, all eight pedestrian rigs and eight vehicle models. The research suite passed 69 tests, including a local mock provider and a regression check for tax-band comparisons. No live AI provider was needed.

### Development comparisons before the display timing change

The first two 1600 × 960 windowed comparison attempts stopped receiving display frames during startup, once on each version. The 0.19.4 candidate used here was `9add0ca`, before the display change, the last animation update and the service integration. The following table comes from the separate 1600 × 960 Metal replay with 4× MSAA, rendered to a texture. Each cell lists 0.19.3 followed by 0.19.4. P95 is the time that 95% of frames met or beat. The long-frame count uses 33.34 ms as the cutoff.

| City and pass | P95 ms | Maximum ms | Long frames out of 300 |
| --- | ---: | ---: | ---: |
| Eastbank 1 | 6.4 → 6.1 | 45.8 → 14.0 | 1 → 0 |
| Eastbank 2 | 15.3 → 16.2 | 24.2 → 23.9 | 0 → 0 |
| Tokyo 1 | 8.4 → 10.1 | 79.9 → 15.8 | 1 → 0 |
| Tokyo 2 | 13.9 → 13.6 | 34.2 → 16.7 | 1 → 0 |

This replay had fewer long frames and mixed P95 results. An offscreen run excludes display timing. Use the window tests to assess play.

The forced GPU rush-hour run used indirect draws on 240 of 240 frames. It averaged 5.8 submissions per frame, including five distant batches. Forced GPU P95 was 4.6 ms in 0.19.3 and 4.0 ms in 0.19.4. Automatic P95 was 4.1 and 4.2 ms. CPU, GPU and automatic runs all selected both a driver and a walker. In automatic mode the new build peaked at 146 candidates and stayed on CPU batches. The traffic mix can change with the simulation clock.

### Tracking the display stalls

The 1280 × 768 windowed tour completed all seven real maps. Tokyo passed exact picking, 3,484 seat checks, 96 mapped interiors, a bus–metro–train trip, a climb using stairs and the elevator, demolition, undo and a save round trip. The walk test found no violations across 55,118 segments. This run had a severe display delay in Tokyo at 8×, with a worst interval of 1,058 ms. A repeat with the game brought forward measured 119.9 FPS on that same short Tokyo route. This flyover is separate from the 300-frame camera replay. The logs do not isolate how much came from display scheduling versus the game. Both runs used the earlier candidate.

### Packaged player

All seven maps passed in the shipping build. The short Tokyo flyover at 8× averaged 105.5 FPS with a 32.6 ms maximum frame. The garage ramps, parking search, multi-lot site editing and wing designer also passed. A separate offscreen replay on the final player recorded zero frames over 33.34 ms across 1,200 camera positions. In that replay the first and second Tokyo passes had P95 frame times of 13.3 and 16.3 ms. Forced GPU rush-hour P95 was 9.4 ms. These results varied from the earlier development run. See `tour-atlas.log`, `tour-lots.log` and `batch-ship-*.log`.

The offscreen million-resident scenario started with 400,278 households and 602,567 workers. It ran 20 synchronous days and crossed three live midnights. The 64-day stress replay returned the same simulation digest with automatic traffic and forced GPU traffic. Day, sunset and night captures reported zero missing-shader pixels. Close-up follow mode can still show a section cut through a foreground vehicle when tracking a walker. See **Previews** in the release folder.

### Windowed camera replay

Both trials used the packaged app in a 1600 × 960 window. The first ran alongside research tests. The second opened the benchmark in front after the other tests in this session finished. Other sessions were still active. Each row covers 300 frames.

| Trial | View | Mean FPS | P95 ms | Maximum ms | Frames over 33.34 ms |
| --- | --- | ---: | ---: | ---: | ---: |
| 1 | Eastbank 1 | 80.7 | 17.5 | 25.1 | 0 |
| 1 | Eastbank 2 | 94.1 | 16.8 | 41.5 | 1 |
| 1 | Tokyo 1 | 61.7 | 24.1 | 30.5 | 0 |
| 1 | Tokyo 2 | 58.2 | 27.9 | 1085.0 | 7 |
| 2 | Eastbank 1 | 60.1 | 25.1 | 867.3 | 6 |
| 2 | Eastbank 2 | 85.1 | 17.2 | 25.1 | 0 |
| 2 | Tokyo 1 | 75.9 | 17.3 | 25.6 | 0 |
| 2 | Tokyo 2 | 71.9 | 16.7 | 25.1 | 0 |

The second Tokyo pass in trial 1 included a 1.085-second stall. The first Eastbank pass in trial 2 included an 867 ms stall. The new presentation path completed the replay but does not guarantee a steady 60 FPS. For comparison the earlier 0.19.3 window run on this Mac averaged 99.7 and 104.1 FPS over Tokyo, with three frames over 33.34 ms across both cities. That run had different background activity. The measurements do not establish a general windowed camera speedup.

### Windowed rush hour

| Trial | Mode | Mean FPS | P95 ms | Maximum ms | GPU frames out of 240 |
| --- | --- | ---: | ---: | ---: | ---: |
| 1 | AUTO | 94.2 | 16.8 | 25.2 | 0 |
| 1 | CPU | 84.2 | 17.0 | 66.9 | 0 |
| 1 | GPU | 87.7 | 20.7 | 25.1 | 240 |
| 2 | AUTO | 74.6 | 25.0 | 25.2 | 0 |
| 2 | CPU | 74.0 | 24.9 | 25.3 | 0 |
| 2 | GPU | 74.4 | 24.9 | 25.3 | 240 |

Use automatic mode for normal play. Every completed traffic run picked both a walker and a driver. In trial 1 the forced GPU path averaged 5.9 draw calls including five for distant traffic. The number of actors changes with the running clock. See the `shipping-*.log` and `v194clean-*.log` files in **Tests**.
