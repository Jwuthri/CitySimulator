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
