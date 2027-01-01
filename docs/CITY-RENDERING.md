# Measuring city rendering

The regular game and playable Live Paris share a camera test in
`Assets/Scripts/CityRenderFlight.cs`. It runs with the simulation active.
The same player supports both paths so city data, resolution, shaders and
game logic stay fixed for each comparison.

## Running the comparison

Build once with `./Tools/mac.sh build`. Wait for other players and editor
jobs to finish. The following Bash example uses a new results directory
and runs each test in the single installed player. Leave the window at
its initial size and keep other GPU work idle.

```bash
set -e
out="$PWD/Build/CityRendering/$(date +%Y%m%d-%H%M%S)"
for city in dense paris; do
    mode=(-havenDense)
    if [[ $city == paris ]]; then
        mode=(-liveParisQA -parisGameQA)
    fi
    for run in before1 after1 after2 before2; do
        flags=()
        if [[ $run == before* ]]; then
            flags+=(-referenceRender)
        fi
        mkdir -p "$out/$city-$run"
        ./Tools/mac.sh play --no-build --foreground -cityRenderQA \
            "${mode[@]}" "${flags[@]}" -screen-fullscreen 0 \
            -screen-width 1600 -screen-height 960 \
            -logFile "$out/$city-$run/qa.log"
        grep 'City render finished' "$out/$city-$run/qa.log"
    done
done
```

The reference flag selects the previous rendering paths for comparison.
Both paths include shared shader changes. For an accuracy check, repeat
with `-replayRender` in each launch and compare the reservations and
manifest fields in the logs. Keep replay runs out of performance results.
Only the benchmark recognizes these flags.

## Live Paris at maximum zoom-out

For the Paris overview comparison, use the Paris launch flags above and
add `-parisOverviewQA` to every launch. Replace `-referenceRender` with
`-priorOverview` for the baseline only. This retains the earlier GPU
optimizations on both sides. It isolates the new district batching and
the change to off-screen street model preparation.

Each segment measures 360 frames. The camera opens at 14,000 m, orbits
at the same range, shows both utility networks, moves to 105 m, then
returns to the overview. The opening and return views each get 300
warm-up frames. The other views get 120. Compare both the opening and
return captures to check district restoration.

Repeat with `-replayRender` for geometry verification. Before releasing
each combined mesh's CPU copy, the player checks positions, normals,
colors, lot addresses and triangle indices against its source districts.
The overview log reports cumulative verification counts and an estimate
of the currently combined buffer sizes in bytes. This excludes retained
source meshes and driver overhead.

## Measuring the minute-by-minute congestion refresh

Within one refresh, roads with the same morning and evening demand share
one evaluation of `RoadQueues.At`. The table resets on every pass, including
route changes and clock rewinds. Crashes, closures and local event waves
remain road-specific. Keep the original floating-point evaluation for the
shared curve. A separately compiled version changed a rounded pressure at
minute 428 even though the shorter gameplay check passed.

Use the launch loop above with `flags=(-trafficMinuteQA -parisOverviewQA)`
and append `-priorTrafficMinute` for the before runs in place of
`-referenceRender`. Both runs then use identical rendering settings.
Each view records 360 frames. In `frames.csv`, `refresh_ms` measures the
full minute refresh, including clearing recurring flags and publishing
incidents. A negative value means no refresh occurred on that frame.
Compare the median refresh time, the frame times on those same frames
and the fraction exceeding 16.67 ms. Check the number and position of
refreshes as well as the elapsed simulation time.

Run a separate check for each city with `-trafficMinuteQA -parisOverviewQA
-replayRender`. This compares each new forecast with the original scalar
calculation before publishing it, including tile order, integer pressure,
active incidents and double peaks. After gameplay, the check runs all
1,440 minute boundaries and 111 additional timestamps on the final road
ledger. The log must include both `Traffic gameplay verified` and
`Traffic sweep verified`. Exclude these checks from FPS measurements.

## Checking passenger accuracy in Eastbank

The traffic camera enables local vehicle physics. Passengers arrive at
stops on the city clock but board according to their bus's actual progress.
The old scanner waited 0.38 seconds of wall time between searches.
Even with identical reservations and city time, two launches could
therefore have different buses waiting at intersections. The game now
checks for nearby trips after 23 simulation ticks. The interval override
below is in ticks on this path.

Run these checks separately from performance tests. The audit counts
every valid ticket directly, bypassing the dispatch activity index and
precomputed boarding totals. It checks all frames including warmups.
Use the same built player and match the traffic scan interval across
each pair. Changing only the interval exercises different local traffic.

```bash
set -e
out="$PWD/Build/EastbankPassengers/$(date +%Y%m%d-%H%M%S)"
for interval in 23 69; do
    for path in before after; do
        flags=()
        if [[ $path == before ]]; then flags+=(-priorTrafficMinute); fi
        dir="$out/$interval-$path"
        mkdir -p "$dir"
        ./Tools/mac.sh play --no-build --foreground -havenDense \
            -cityRenderQA -trafficMinuteQA -passengerAudit -replayRender \
            -auditScanFrames "$interval" "${flags[@]}" -screen-fullscreen 0 \
            -screen-width 1600 -screen-height 960 -logFile "$dir/qa.log"
        grep 'Passenger audit passed' "$dir/qa.log"
    done
    for file in counts.bin clocks.bin; do
        test -s "$out/$interval-before/$file"
        cmp "$out/$interval-before/$file" "$out/$interval-after/$file"
    done
done
```

`counts.bin` records each line's cumulative boardings, waiting counts
by stop and vehicle loads, door counts and occupied seat masks.
`clocks.bin` records the city and bus clocks. Inspect `passengers.csv`
and `delays.csv` for the corresponding totals and individual coach holds.
Omit both `-replayRender` and `-auditScanFrames` to use normal scheduling.

## Checking traffic across frame rates

Use the same player for all runs. For each city the following Bash test
replays the same start, 24-minute day, camera changes and 1× speed. It
visits the overview, the traffic map at 405 m and street level at 105 m.
The frame inputs are synthetic. Zero alternates 1/120 s and 1/40 s.
Each file includes the warmups and records one checkpoint every 1/30 s.

```bash
set -e
out="$PWD/Build/TrafficClock/$(date +%Y%m%d-%H%M%S)"
for city in east paris; do
    mode=(-havenDense)
    if [[ $city == paris ]]; then mode=(-liveParisQA -parisGameQA); fi
    for hz in 60 30 120 0; do
        dir="$out/$city-$hz"
        mkdir -p "$dir"
        ./Tools/mac.sh play --no-build --foreground -cityRenderQA \
            -trafficClockQA -trafficMinuteQA -passengerAudit -clockHz "$hz" \
            "${mode[@]}" -screen-fullscreen 0 -screen-width 1600 \
            -screen-height 960 -logFile "$dir/qa.log"
        grep 'Passenger audit passed frames=810 ' "$dir/qa.log"
        grep 'City render finished' "$dir/qa.log"
        for file in poses.bin clocks.bin counts.bin passengers.csv delays.csv; do
            test -s "$dir/$file"
            cmp "$out/$city-60/$file" "$dir/$file"
        done
    done
done
```

`poses.bin` stores the city clock and local actor counts, IDs, kinds,
positions and headings. Paris adds station traffic and event visitors
after ticket dispatch. The audit checks ticket totals before those additions
and compares the complete published totals across input rates. Add
`-replayRender` to cross-check every congestion forecast against the
original per-road calculation and see the `roadsChecked` count in the log.

Drivers also include distance, speed, wait time,
blocker, committed junction and next stop. Check that the reservations
hash and simulation time in the three log samples match across launches.

For FPS, remove `-passengerAudit`, add `-realTrafficClock` and alternate
runs with and without `-priorTrafficClock`. The prior flag selects the old
variable frame step, scan timer, route deadlines and crowd budgets. Each
camera records six wall seconds after warmup. Check the simulated time
in each log. Use total frame time for performance comparisons as the
traffic timer only covers the final presentation pass. For equal simulated
steps instead, omit `-realTrafficClock` and use `-clockHz 60`. Keep audit
and replay timings separate from these measurements.

### Eastbank frame pacing

Use the dense city and the traffic clock flight above. Compare the default
against `-priorEastFrame` to hold the 60 Hz simulation clock fixed on **both**
paths. Leave `-priorTrafficClock` off. Alternate the real-time tests in
ABBA order and pool each view separately. `ms` measures the wall interval
between samples after Update. `interval_ms` records Unity's unscaled frame
delta, which excludes the variation in where Update finishes within each
frame. Neither timer measures physical display refresh. `update_ms` helps
isolate the cost of the physics ticks.

For a separate diagnostic launch, add `-clockTrace` to `-realTrafficClock`.
The log splits the longest Unity frame interval in each view into main
thread phases, including the gap between the camera and the next Update.
The previous HUD time overlaps that gap. A collection count shows when
the managed collector finished a cycle, not the cost of each GC slice.

For accuracy, repeat each input cadence with and without `-priorEastFrame`.
Compare the five files above and `visible.bin` within each pair. The latter
records submitted street actors and traffic observations in order, including
positions, headings and arrow endpoints. Pair `-passengerAudit` with
`-replayRender` at 60 Hz to capture the three views at matched checkpoints
and check congestion against the original calculation. Keep these readbacks
out of timed runs.

## Interpreting a run

Each launch tests the overview, street level, a moving camera, traffic,
metro, pollution and either rain or the combined water and power view.
The first view warms up for 300 frames and subsequent views get 120.
Each view records 180 consecutive frames in `frames.csv` and saves a PNG
after measurement. Pool frame times for the same camera and path. Compute
FPS as 1,000 times the number of frames divided by the sum of milliseconds.
Compare P95 frame time and the number of frames over 16.67 ms as well.

The benchmark uses a 1/60-second input step at 1× speed. Elapsed frame
times come from the real clock. The game slows city time near street
level. Check that `simSeconds` is positive and equal across paired runs.
Live feeds, asynchronous mesh uploads and wall-clock traffic refreshes
can still differ between launches.

Replay fixes Unity's frame clock and removes two wall-clock deadlines
from transit work while retaining its item limits. The reservations hash
covers individual passenger bookings. The manifest adds boarding,
alighting, occupancy and waiting counts. These checks sample each view
and do not cover every simulation variable or long-term city growth.
The pollution check compares the GPU field with a CPU calculation
outside the timed interval. It rejects coverage differences or any
channel error greater than one level out of 255.
