# Tidehaven Atlas 0.3.2 playtest

All seven real maps loaded in the standalone Mac player at 1600 × 960 on an Apple M5 Pro. These short camera orbits include the spring planting, new roof geometry and water traffic. The test uses accelerated time in Tokyo and normal speed elsewhere. Background load and map streaming can affect the results.

| Map | Speed | Mean FPS | Frame p95 | Scenic boat routes |
| --- | ---: | ---: | ---: | ---: |
| Paris | 1× | 86.4 | 11.5 ms | 11 |
| London | 1× | 85.5 | 14.5 ms | 16 |
| Tokyo | 8× | 79.7 | 21.8 ms | 16 |
| Barcelona | 1× | 82.3 | 21.6 ms | 24 |
| Dubai | 1× | 88.9 | 11.2 ms | 24 |
| San Francisco | 1× | 88.8 | 11.4 ms | 24 |
| New York | 1× | 87.6 | 11.7 ms | 24 |

The river check requires a navigable route in both Paris and London. Counts include the entire mapped region. The separate Port Azure flyover at 8× averaged 87.1 FPS with a 22.1 ms p99 frame. The selection, map, smoke and simulation checks passed. The screenshot tour covers 46 player captures.

# Tidehaven Atlas 0.3.1 playtest

Measured in the standalone Mac player with Unity 6000.3.24f1, Metal, an Apple M5 Pro, High graphics, a 90 FPS target and a 1600 × 960 window. Other Unity builds were active during these short, local runs. Load time and frame timing can vary with background load. Performance on other hardware, after extended play and with heavier city edits remains unmeasured.

| Map | Residents at start | Metro commuters | Train commuters | Load | Speed | Mean FPS | Frame p95 | Worst frame |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Tokyo | 108,927 | 306 | 517 | 2.98 s | 8× | 73.2 | 33.0 ms | 44.3 ms |
| Barcelona | 94,095 | 2,070 | 756 | 2.44 s | 1× | 82.7 | 21.7 ms | 33.3 ms |
| Dubai | 41,499 | 373 | 341 | 1.40 s | 1× | 84.7 | 15.3 ms | 28.9 ms |
| Paris | 111,019 | 787 | 1,033 | 2.24 s | 1× | 81.2 | 21.6 ms | 55.3 ms |
| San Francisco | 69,672 | 1,121 | 778 | 1.58 s | 1× | 85.3 | 11.5 ms | 32.8 ms |
| New York | 73,555 | 1,420 | 344 | 1.92 s | 1× | 86.5 | 11.4 ms | 33.2 ms |
| London | 88,489 | 721 | 657 | 2.08 s | 1× | 87.7 | 11.2 ms | 33.1 ms |

Tokyo was the stress case with a 240-frame orbit at accelerated simulation speed. Other cities used 75-frame opening orbits at normal speed. The load column measures the interval to the first frame after starting that region in the running player. Figures exclude application launch and do not fully capture the time to stream all distant geometry. Passenger numbers describe the game simulation, including its generated initial services.

The separate 450-frame Port Azure flight at 8× averaged 83.9 FPS with a 22.3 ms p99 frame. In the 0.3.0 Unity editor, a 10-day simulation-only test following three warm-up steps averaged 13.77 ms per day for Paris and 23.56 ms for Tokyo. The editor tests used the raw map grid without seeded lines, rendering or save I/O.

## Selection and Paris

In the Mac player, nine screen-space picking checks hit their expected buildings. The tests cover two roof sections on one parcel, a foreground obstruction, visible walls, a camera rotation, a demolition preview and a multipart footprint. A separate test selected the Eiffel Tower. Close views of the Trocadéro basin and Seine were checked with the new shoreline mesh. Building picking reuses the active district detail level and limits mesh tests to geometry along the pointer ray. Only the selected structure is rendered into a temporary highlight mask.

The traffic test sampled 171,031 car centers on the seven mapped regions. All remained on the modeled road surface during this run. The test does not guarantee vehicle separation or eliminate snapping on bus routes where the road data is disconnected.

## Verification

- Unity editor tests exercised individual agents, service availability, construction options, the inherited utility grid, street connectivity, bus and rail operating costs, passenger flow, line repairs and save restoration.
- The player selected Tokyo through the city menu, displayed both rail modes and a resident itinerary, removed a station and undid the edit, demolished a mapped parcel, saved and reloaded the city, and checked its population and line state.
- Each mapped region started with an active bus line, metro line and regional rail line. The region test also recorded street-level and full-map screenshots in Tokyo.

Run `./Tools/mac.sh test`, `./Tools/mac.sh build`, `./Tools/mac.sh maps`, `./Tools/mac.sh selection` and `./Tools/mac.sh smoke` from the Atlas project with the editor closed. Logs and screenshots are under Build. In-game captures use temporary save slots.
