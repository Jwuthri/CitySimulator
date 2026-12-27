# Paris street traffic

For finite road storage, evening commutes and infrastructure scenarios, open the [day lab](http://127.0.0.1:8765/day) or read [the guide](DAY.md). The street experiment below remains the original morning comparison.

For measured counts, congestion, bus timing and automatic fitting, open [Calibration](http://127.0.0.1:8765/calibration) or see [the calibration guide](CALIBRATION.md).

Open [Street traffic](http://127.0.0.1:8765/traffic) with [ParisTransit.command](ParisTransit.command) running. The dashboard and Python API use the regional research model. The Unity scene has its own smaller road simulation.

- **Streets** shows the last saved morning with choices held fixed. Drag or zoom, search for a street or select a bottleneck. Select the reverse direction where available. The period control steps through half hours from 04:00 to 16:00 Paris time. The map thins links at regional zoom. Town labels use nearby administrative area centers.
- **Added delay** is the change in time-averaged queue wait on one directed approach. **Queue time** shows that wait with the additional traffic. Both exclude a normal red light on an empty road. **Cars** counts weighted arrivals at the approach during that half hour. Discharge can occur later. Negative changes can occur when an upstream queue meters arrivals downstream.
- **Buses** ranks lines by trips arriving at the last modeled stop at least 60 seconds behind the published arrival. Select a line to trace its most delayed trip, then a stop to locate it. Unmatched stop pairs have no street trace. A bus can still carry lateness through an unmatched segment.
- **Choices** compares subsequent mornings. Select a bar or open **One rider** to follow the same synthetic representative through both branches. The example picks a rider with a different final decision and a newly missed transfer when available. All IDs refer to the [commuter experiment](LEARNING.md).

## Reproduce the experiment

Run from the repository root. First prepare the [regional timetable](TRANSIT.md), [morning demand](PASSENGERS.md) and a [saved adaptive run](LEARNING.md). Keep the INSEE archive and zone files. The local workspace already includes these inputs and the street comparison. On a fresh installation use Python 3.11 or newer.

```sh
export PYTHONPATH="$PWD/Tools/Experiments"
base=Build/Research/idfm
source "$base/venv/bin/activate"
python3 -m pip install -r Tools/Experiments/requirements-passengers.txt
python3 -m citysim.streets build --workers 12
python3 -m citysim.streets compare --days 20
python3 -m citysim.gtfs serve --open
```

The build caches the regional extract in `$base/streets/idf.osm.pbf`. Pass `--source /path/to/extract.osm.pbf` to pin another local file covering the region. The build regenerates paths and metadata. For reproducibility archive the entire streets directory before replacing the input. It includes the OSM timestamp and content hash, the plan and graph identities, and the route seed. Generated arrays and downloads live under ignored Build storage.

Use a fresh output path per experiment. For example, to vary estimated light cycles while preserving the routes, run the following command.

```sh
python3 -m citysim.streets compare --checkpoint "$base/learning" --days 5 --cycle 100 --output "$base/streets/cycle100"
```

The viewer reads `streets/impact`. Custom runs remain available through JSON and NumPy. Each output contains a fixed-choice comparison, then two independent checkpoints if follow-up days were requested. Set `--days 0` for just the paired morning.

## How to interpret a comparison

1. Reconstruct the last observed day using its saved choices. The control drives the new motorists through background queues as probes. They have travel times, consume no capacity and take no seats on public transport. The treatment inserts those same trips into the queues. This isolates the marginal road effect while holding passenger demand fixed. The day number refers to the learning run.
2. Restore both branches from the same evening checkpoint. On each subsequent day the control keeps the probes passive. In the feedback branch, anyone choosing a car consumes road capacity. Drivers learn the routed travel time plus eight minutes of access and parking. Riders learn from actual boardings, waits, missed transfers and delays. A missed change or more than five minutes of delay can also trigger review. Both branches retain the original seeded review schedule and the same candidate generation rules.
3. The first follow-up day starts with identical choices. Subsequent differences reflect the full feedback loop. A different mode is counted once per person per day using their main scheduled mode. Mode changes and departure changes can overlap. A difference in added drivers is a net change. Existing background motorists keep their origin, departure and route in both branches.

### Inputs and assumptions

| Layer | Representation |
| --- | --- |
| Streets | [© OpenStreetMap contributors, ODbL](https://www.openstreetmap.org/copyright), [Geofabrik Île-de-France extract](https://download.geofabrik.de/europe/france/ile-de-france.html). Directed links preserve geometry, way IDs and shared node topology. Crossings without a shared node stay disconnected. The importer handles one-way roads, roundabouts, directional speed and lane tags, common bus access and reservation tags, mapped signals, stop and give-way signs, and simple via-node turn restrictions. Some access exceptions, complex restrictions and time-dependent lanes are outside this model. |
| Background | [INSEE MOBPRO 2022](https://www.insee.fr/fr/statistiques/8589904), internal home/work pairs with TRANS 5. One vehicle per participating car, van or small-truck worker. Sampling uses the passenger participation rate and weight, a separate seed of 72, synthetic endpoints from the same area anchors and bootstrap departure times from the regional commute profile. No individual addresses, observed car counts, commercial deliveries, leisure or inbound cross-border traffic. Same-anchor trips remain in the denominator with zero street distance. |
| Routing | Snap to nearby connected junctions. Weighted A* uses directed landmark distances and incoming edges for turn restrictions. Eight shuffled cohorts progressively penalize busy links, assuming 30% of morning volume during a representative peak hour. Prospective new drivers see final background routing costs. Paths stay fixed during the comparisons. This is an approximate assignment without en-route diversion. |
| Lanes and controls | Tagged lane counts take priority. At a simple same-class carriageway continuation, an adjacent tagged section can inform a missing count. Other defaults by road class are in `citysim/streets/importer.py`. Cars use general lanes and travel at 85% of mapped or assumed speed. A stop adds four seconds and a yield two. Simulated lights use an 80-second, two-phase, equal-green cycle offset by node ID and approach axis. Actual signal plans, turning phases and coordination are unknown. |
| Queues | One first-in, first-out queue per directed link. Groups of five consume five vehicles of headway using estimated saturation flows of 750–2,050 vehicles per lane per hour while green. Queues persist across half-hour boundaries. The engine records the delay a new arrival would face over time. There is no finite storage, upstream spillback, lane changing or collision model. Severe localized delays can be overstated. |
| Buses | [Île-de-France Mobilités scheduled service](https://transport.data.gouv.fr/resources/80921). Match consecutive stops by directed street distance favoring bus lanes. Reject snaps over 300 m, empty paths and paths longer than three times straight-line distance plus 500 m. Coverage measures plausible assignments, not verified bus trajectories. Published times already represent background conditions. Only shared-lane changes affect running time, with 5% lateness recovery per matched segment, at most 25% faster traversal and no early departures. Buses do not add their own road queues. |
| Transfers | Reorder departures after delays, recompute subsequent usable vehicles and replay capacity. The same person can be denied repeatedly. Missed-transfer counts count each affected rider once. A connection with no margin after minimum transfer time can fail after one second of delay. No holding, dispatch intervention or schedule uncertainty is simulated. |

These are scenario sensitivities. Validate directional flows against local traffic counters and running times against observed vehicle data before using the magnitudes as forecasts. Vary demand, lane assumptions, route choice and signal plans. Preserve the source credits and applicable licenses when distributing derived data.

## Python access

```python
import json
import numpy as np
from citysim.gtfs import HOME, TransitNetwork
from citysim.gtfs.assignment import Plans
from citysim.gtfs.learning import Workdays
from citysim.streets import ROOT
from citysim.streets.traffic import Streets

run = ROOT / "impact"
report = json.loads((run / "report.json").read_text())
print(report["seconds"], report["before"]["missed"], report["after"]["missed"])
with np.load(run / "links.npz") as links:
    change = links["test"] - links["base"]
    edge, slot = np.unravel_index(change.argmax(), change.shape)
    print(edge, slot, change[edge, slot])

with TransitNetwork() as net:
    p = Plans.load(net, HOME / "morning.npz")
    motorists = json.loads((HOME / "demand/motorists.json").read_text())
    w = Workdays.restore(net, p, motorists, run / "feedback")
    streets = Streets(w, cycle=report["cycle"])
    tomorrow = w.step(streets=streets)
    print(tomorrow["day"], tomorrow["added_car_trips"], tomorrow["background_hours"])
```

Pass the street model on each step to preserve this traffic mechanism. Set `streets.control = True` for passive probes. Use a separate instance per parallel process. `Streets.run(w, choices, capture=True)` evaluates a fixed choice vector without changing commuter beliefs. Its snapshot holds link arrivals, mean queue times, bus arrival lag and background driver time changes.

- `roads.npz` and `names.json` map link indices to way IDs, geometry offsets and attributes. Load through `citysim.streets.routing.roads()` for inferred lanes and rates.
- `impact/links.npz` stores half-hour arrivals in `old` and `new`, and average queue seconds in `base` and `test`. The first column begins at 04:00.
- `impact/people.npz` contains paired arrival, platform wait, missed transfers, original graph row bus lag and existing driver duration changes. Negative arrival codes have the same meanings as [the passenger layer](PASSENGERS.md).
- The local read-only server exposes `/traffic-data`, `/traffic-road?id=…`, `/traffic-bus?id=…` and `/traffic-person?id=…`. Omitting the person ID returns the selected example.
