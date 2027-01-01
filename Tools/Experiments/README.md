# Tidehaven experiment API

[Paris traffic accuracy](ACCURACY.md) compares simulated traffic with recorded counts. [Explore individual streets](http://127.0.0.1:8765/accuracy) or open the [offline report](../../Build/Research/idfm/accuracy/report.html).

See [how well the forecasts hold up](EVIDENCE.md) on unseen route changes ([dashboard](http://127.0.0.1:8765/evidence)).

Explore [24-hour travel demand](http://127.0.0.1:8765/full-day), [verified openings and full-day replay](FULL_DAY.md).

Open [Door to door](http://127.0.0.1:8765/journeys) for simulated home-to-work journeys, [calibration and held-out route results](JOURNEYS.md).

Explore [Route demand](http://127.0.0.1:8765/shifts) for two held-out bus studies, [model assumptions and replay instructions](SHIFTS.md).

Open [City history](http://127.0.0.1:8765/years) for the 2015–2025 reconstruction, extension tests, local rail checks and [methodology](YEARS.md).

Explore [work and travel](http://127.0.0.1:8765/worklife) for the T3b forecast, local household budgets, workplaces, remote work and 2026 income scenarios. See the [results and Python guide](WORKLIFE.md).

Explore [station access and living costs](http://127.0.0.1:8765/access) for the T11 forecast, Line 8 comparison and 2026 price scenarios. See the [data and Python guide](ACCESS.md).

For the pre-pandemic Métro 4 and 12 comparison, open [Historical demand](http://127.0.0.1:8765/history) or read the [reconstruction and behavioral calibration guide](HISTORY.md).

For the €500M multi-project commute search, open the [planning control center](http://127.0.0.1:8765/control) or read the [experiment guide](PLANNING.md).

For parallel train stop experiments, geographic proposals and agent learning, open [Rail agents](http://127.0.0.1:8765/rail) or read [the rail search guide](RAIL.md).

For 24-hour population diaries, traffic spillback, infrastructure failures and budget-constrained planning agents, see the [regional day lab](DAY.md).

For regional road queues, bus delays and paired commuter decisions, see [Paris street traffic](TRAFFIC.md).

For repeated workdays, learned route and mode choices, and congestion trends, see [adaptive commuter experiments](LEARNING.md).

Run from the repository root on macOS with Python 3.10+ and the standard library. The Unity worker is a separate Mac build. Launch it through Python. The visual game, player saves, parking payments, camera and GPU rendering are outside this worker.

For scheduled métro, RER, regional rail, tram and bus journeys across Île-de-France, see the [regional transit importer and explorer](TRANSIT.md). This optional Python module uses a separate timetable outside the Unity map and line limits. The synthetic reservation model and Paris corridor example below still use the Unity network.

For census-based morning demand, capacity limits, passenger queues, missed transfers and repeatable capacity branches, see [passenger simulation](PASSENGERS.md).

## First run

The existing worker is at **Build/Research/CityWorker.app**. From a fresh checkout, run `Tools/Experiments/build.sh` with the editor version in ProjectSettings/ProjectVersion.txt installed and the project closed. Set UNITY_EDITOR to override the editor path. Set CITYSIM_APP to select an existing worker. Rebuilds have their own build IDs.

```sh
export PYTHONPATH="$PWD/Tools/Experiments"
python3 -m citysim snapshot paris Build/Research/root.json --warmup 2
python3 -m citysim --workers 2 run Build/Research/root.json Tools/Experiments/example.json Build/Research/run1 --days 7
python3 -m citysim compare Build/Research/run1/frequent.json Build/Research/run1/control.json
python3 -m citysim replay Build/Research/run1/frequent.json
```

Choose a new output directory for each batch. Commands print JSON. Invalid interventions fail with a nonzero status. Python agents can call the same worker directly.

```python
from citysim import Lab, Snapshot

lab = Lab(workers=2, threads=2, timeout=600)
city = lab.snapshot("paris", warmup=2)
city.save("Build/Research/root.json")
start = Snapshot.load("Build/Research/root.json")
print([(r["id"], r["minutes"], r["stops"]) for r in start.rail if r["active"]])

runs = lab.parallel({
    "control": start.fork(),
    "more_trains": start.fork().headway(0, 4),
    "free_transit": start.fork().policy("transit_pass", True),
}, days=7)
print(runs["more_trains"].compare(runs["control"]))
print(runs["more_trains"].history[-1])
next_week = lab.run(runs["more_trains"].fork().tax(11), days=7)
next_week.save("Build/Research/next_week.json")
```

## Play the running game

See [Live Python and MCP controls](LIVE.md) for the agent launcher, Codex and Claude Code setup, camera, construction, city management and live action log.

## Search the running game

Launch the current game with `./Tools/mac.sh play`. Stay on the city map in Inspect mode. From the repository root, try these commands.

```sh
python3 Tools/Experiments/search_city.py --live "find me all the ingénieurs eating at macdo now"
python3 Tools/Experiments/search_city.py --live --current
python3 Tools/Experiments/search_city.py --live --clear
```

For Python scripts, set `export PYTHONPATH="$PWD/Tools/Experiments"` in your terminal.

```python
from citysim import LiveCity

game = LiveCity()
report = game.search("engineers eating at macdo now")
print(report["city"], report["at"], report["total"])
for person in report["results"]:
    print(person["name"], person["lot"])
```

The game keeps the active filter and updates the map as its clock advances, even after Python exits. A restaurant visit counts during the stay only. Zero matches can be correct. Try `game.search("macdo")` to see the restaurants themselves. Use `game.current()` for a fresh report and `game.clear()` to remove the pins. A new search replaces the old one. Escape, changing cities, and leaving a searchable map view can clear the filter.

`limit` controls how many rows Python receives (default 100, maximum 1000). All matches contribute to the map and total. Travelers' lot numbers indicate their destinations. Multiple nearby dots can merge at a distance. With several players running, use `LiveCity.running()` and `LiveCity(pid=...)` or `--pid` to pick one. Reconnect after restarting the app.

Live queries use the in-game local parser. No API keys, snapshot worker, network server or provider calls are involved. The player checks for requests in its private per-session folder under `~/.citysim/live` about every 100 ms. Other processes running under your Mac account can read or replace the active search. Start the player with `-noLiveSearch` to disable the connection. For a different clock time or AI translation, use the snapshot API below.

## Search a simulated city

From the repository root, run `python3 Tools/Experiments/search_city.py` for a local search or add `--provider ollama` to use the local model. The script uses the search preview worker if present. Set `CITYSIM_APP` to override it. A fresh checkout can build the regular worker with `Tools/Experiments/build.sh`.

With `PYTHONPATH=Tools/Experiments`, use the same filters in Python.

```python
from citysim import Lab

lab = Lab("Build/Fusion-AI-Preview/CityWorker.app")  # Lab() after rebuilding the regular worker
city = lab.snapshot("azure")
report = lab.search(city, "find me all the ingénieurs eating at macdo now",
                    at="18:00", provider="ollama")
print(report["query"], report["total"])
for hit in report["results"]:
    print(hit["name"], hit["lot"], hit["activity"])
```

Each call replays the snapshot with its original worker. Use a new snapshot for a new build. The time is local to the last simulated day. This API never reads the running game's clock, controls the camera or changes a save. Results include the total and up to `limit` rows (100 by default, maximum 10000). For travelers, the lot is the destination. Building searches use simulated lot names and types.

The default `local` parser needs no key. The `ollama` provider uses localhost and accepts `model=`. The `codex` and `claude-code` providers inherit CLI authentication. The `openai`, `claude` and `openrouter` providers read `OPENAI_API_KEY`, `ANTHROPIC_API_KEY` and `OPENROUTER_API_KEY` respectively. Alternatively pass `api_key=getpass.getpass("API key: ")` after importing `getpass`. For `custom`, specify `model`, `base_url` ending in e.g. `/v1`, and an optional `api_key`. The example script reads `CITYSIM_CUSTOM_KEY` for custom servers. Keys entered in the game are separate. The selected model receives the question and fixed instructions. The worker applies its translation locally. Provider charges may apply.

## Model and reproducibility

- Supported city names are azure, paris, san_francisco, new_york, london, tokyo, barcelona and dubai. Each worker process owns an isolated ECS world. The process limit applies per Lab.parallel call. Coordinate the combined budget if multiple clients share a host.
- Snapshots are immutable replay records containing the starting map ID, build ID, complete ordered interventions, elapsed days, checkpoint and daily observations, final line matrices, parent ID and a content checksum. The build contains the map. Restore reconstructs the world from day zero and verifies prior observations. Replay time grows with history. No opaque Unity memory is deserialized. Keep the worker with the run. The checksum detects accidental edits, not malicious changes.
- Each fork starts with no new actions. Methods return a new scenario. Changes apply at the start of a stage. Zero days measures an immediate change. Positive days run whole simulated days with timetable reservations. Use a control that advances equally far. Comparison returns final scenario minus control and rejects different parents or horizons. Compare history for trajectories. Money and deaths accumulate, while Net is a simulated monthly rate.
- These experiments are deterministic. Repeating a control checks consistency. It does not measure uncertainty. The engine uses generated residents, jobs, trip choices, utilities and starter services on a bounded map. Results describe the model only.

## Intervention vocabulary

| Python method | JSON op | Inputs |
| --- | --- | --- |
| policy(name, enabled) | transit_pass, filters, outreach, housing_aid | value 0 or 1 |
| tax(percent) | tax | value 0–20 |
| grid_power(capacity) | grid_power | value 0–100000000 in simulated units of inherited supply, mapped cities only |
| headway(line, minutes) | headway | line and value 3–30 |
| pause(line, paused=True) | pause | line and value 0 or 1 |
| add_station(line, tile, index=-1) | station | line, tile and index. Use −1 to append |
| rail_seats(line, places) | rail_seats | line and value 1–3000 |
| rider_weight(people) | rider_weight | value 1–50 across bus, metro and rail bookings |

Rail slots 0–3 are metro and 4–7 are regional. Stops are zero-based tile indices x + 512 × z. The 16-stop line limit, land, spacing, alignment and construction funds are validated. An empty slot needs at least two stops to run. Stations cost the in-game base price plus added track length. Seat overrides model booking capacity only and carry no rolling-stock purchase cost. Use them for stress tests.

### Understand the metrics

- TransitRiders counts individual transit users. Per-line riders can include transfers. trips is a flattened origin-by-destination matrix in stop order and includes both directions.
- commuters counts scheduled workers and students excluding absence and clinic days. commuteMinutes sums their estimated one-way times before reservations. over60 counts journeys above an hour. AverageCommute is the original whole-number game statistic with its own denominator.
- transitLegs includes outward and return bookings, with separate legs for transfers. boardedLegs counts successfully reserved legs. unassignedLegs counts failed legs, including rejected connections. waitingSeconds sums queue-to-boarding time for successful reservations. Divide by boardedLegs for mean seconds per boarded leg. Check failures alongside waits. Neither boarding nor rider totals are direct observations.
- PowerCapacity, PowerUsed, Unserved and Disconnected describe aggregate simulated utility coverage. Unserved includes water failures. There is no electrical topology for outage diagnosis.
- The daily planner chooses a mode before seat allocation. Capacity changes affect reservations, waiting and failed bookings. They do not yet reroute denied riders, propagate their delay to workplaces, or change the population, road traffic weights, tax base, hospitals or power demand.

## Public data

```sh
export PYTHONPATH="$PWD/Tools/Experiments"
python3 -m citysim discover "gares Paris"
python3 -m citysim fetch stations Build/Research/stations.raw.json
python3 -m citysim convert Build/Research/stations.raw.json Build/Research/stations.json
python3 -m citysim fetch traffic Build/Research/traffic.raw.json --hour 2025-11-04T17:00:00Z
python3 -m citysim convert Build/Research/traffic.raw.json Build/Research/traffic.json
python3 Tools/Experiments/paris.py
```

Discovery queries the French open-data catalogue for metadata. Two explicit adapters handle [Île-de-France Mobilités station locations by line](https://prim.iledefrance-mobilites.fr/jeux-de-donnees/emplacement-des-gares-idf) under Licence Ouverte 2.0 and [Ville de Paris traffic sensors](https://opendata.paris.fr/explore/assets/comptages-routiers-permanents/view/) under ODbL. Retain source attribution and license metadata. Select an available hour with a timezone if the example falls outside the provider's rolling window.

The raw JSON records the selected fields, download time, query, publisher and license. Conversion follows the map compiler's local projection. The layer contains hashes of the raw file and compiled map, original coordinates, the nearest dry road tile within 64 m and distance to that tile's center. Outside, invalid and unmatched records are counted separately. Grid data © OpenStreetMap contributors via OpenFreeMap, ODbL. Review ambiguous matches and large offsets before use. A station can have multiple line records. Traffic observations are directional hourly counts and occupancy percentages. These are retained as a validation layer. The game's Traffic index has different units.

The Paris example builds a hypothetical metro service on an unused slot using observed Line 1 coordinates. It manually specifies station order and initially skips Louvre-Rivoli. The test compares restoring that existing stop, shortening headway, both changes, and free transit. It writes the starting snapshot, all five branches, comparison.json and an offline report.html in Build/Research/corridor. These are simulated scenarios, not a calibrated reconstruction of Line 1. The Paris extract spans about 8.2 km per side. Do not use the metropolitan population to weight this central extract.

## Population and capacity

```sh
python3 -m citysim --threads 4 benchmark > Build/Research/benchmarks.json
```

This measures repeated synthetic blocks starting with 10k, 100k, 250k, 500k and 1M residents, using nine simulated days per run. Initial occupancy changes over time. Median step time excludes two warmup days and covers simulation and reservation planning, excluding report assembly, process startup and map setup. Wall time includes all work. Peak RSS is sampled, so short peaks can be missed. Host contention can affect timings. The largest test uses a simple street grid with limited bus lines. Its performance is not a guarantee for a real metropolitan network.

```python
import json
from citysim.scale import recommend

with open("Build/Research/benchmarks.json") as f:
    profile = json.load(f)
print(recommend(profile, cpu_threads=10, ram_mib=6000, max_step_ms=1000, parallel=2))
```

The helper selects the largest measured fixture that meets the supplied budgets, allowing 50% memory headroom and one extra CPU thread per worker. It never changes a real map or silently adjusts a running experiment. Benchmark the final scenario under the intended parallel load.

For a representative 1-in-5 sample, use `start.fork().rider_weight(5).rail_seats(0, 1000)`. A train with 1,000 passenger places accepts 200 representative riders at the same headway. Fractional places accumulate across departures. Small-capacity services with fewer places than the weight can get zero slots on individual departures. Prefer finer sampling there. Use the same weight in both branches. Weights here are a sensitivity setting for reservations. A representative synthetic population still requires external origin-destination, demographic and employment controls.

## Checks

```sh
python3 Tools/Experiments/test_citysim.py -v
CITYSIM_INTEGRATION=1 python3 Tools/Experiments/test_citysim.py -v
bash Tools/mac.sh test
```
