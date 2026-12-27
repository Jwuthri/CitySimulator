# Adaptive commuter experiments

For regional road queues, bus delays and paired commuter decisions, see [Paris street traffic](TRAFFIC.md).

Open [Commuter trends](http://127.0.0.1:8765/learning) while [ParisTransit.command](ParisTransit.command) is running. The **Network** tab compares learned choices with fixed routines. Choose a metric and move the slider to inspect earlier periods. **Week** averages five mornings and **Month** averages twenty. **Passenger diary** accepts any ID from the experiment. Rider 30 is a useful example of a departure change.

## What the experiment measures

Both included runs use the [same frozen regional demand and capacities](PASSENGERS.md) and repeat the Tuesday 5 January 2027 GTFS service for sixty simulated workdays. There are 365,656 synthetic representatives, each standing for five people. The fixed control retains the original plan every day. The adaptive run starts with exactly those plans. Supply and time of day are held constant across the two branches at the start. Subsequent demand moves between departures, lines and modes and competes for the same places.

The experiment isolates day-to-day behavior. It does not extrapolate actual service calendars, strikes, holidays, weather, changing household locations or evening return trips. These are sensitivity experiments in the regional research layer. The Unity game is separate.

- **Denied boardings** count all failed attempts. **Riders left behind** and **missed a connection** each count a person at most once per day. They overlap. Wait includes all platform waits for completed transit trips. A crowded segment is a dated vehicle movement between two consecutive stops at least 90% full.
- **Changed transit lines** compares ordered route IDs with the original itinerary. **Changed main mode** compares the mode of the longest scheduled in-vehicle leg, or the direct mode. A person can also change departure time. These totals overlap.
- **Earlier or later arrivals** compare arrival times of people completing both trips. **Saved passenger hours** compare durations, accounting for changes in departure time. Newly completed and newly unfinished trips are reported separately.
- Road pressure is the largest increase in the modeled driving time penalty, expressed as a percentage of free-flow driving time across work areas and half hours. This is a proxy for added competition near workplaces. It cannot locate street-level traffic jams.

## How riders learn

1. Each morning runs the chronological, capacity-constrained boarding model. A faster compiled queue follows the same platform priority, transfer, alighting, retry and service-day rules as the single-day experiment.
2. Each representative has their own target arrival, access to modes, willingness to change plans and memory of each option. A denial, a boarding at 90% or greater occupancy, a failed journey, or a total wait of 20 minutes activates reconsideration. Affected riders independently review their plans with 25% probability per workday by default.
3. On the first evening, and every fifth evening for newly affected people, route search considers leaving 15 minutes earlier or 10 minutes later and avoiding one troublesome line at the original time. It avoids the first denied line, otherwise the most crowded boarding, or the first line for a long wait. Long waits alone enter the five-day review. Each rider receives one such transit search. The alternatives use real scheduled departures. The choices are bounded by the frozen timetable interval.
4. Walk, bike and car are direct alternatives when eligible. Their departure times aim to arrive five minutes before the target, within twenty minutes of the original departure. Road demand from all drivers making that choice is recomputed together each morning. Each choice made tonight takes effect **tomorrow**.
5. Scores are generalized costs in equivalent minutes. They combine journey duration, arrival penalties, walking, waiting, transfers, crowding, rejections and mode preferences. The latest experience receives 35% weight. Unchosen scores move 4% per day back toward prior estimates. Staying with the current routine receives a 2.5–8 minute preference. This lets individuals reconsider past experiences without giving them advance knowledge of future queues. The diary shows each day's chosen score immediately before and after the update.

### Modeling assumptions

These behavioral parameters are illustrative and require calibration. Work deadlines start at the scheduled arrival plus zero to fifteen minutes, or one hour after the original departure plus the same buffer for unavailable journeys. Eighty percent can consider the earlier and later transit options. Walking is available up to 2.2 km, cycling up to 12 km with 55% modeled access, and car access is assigned to 45%. Direct distances use 1.25 times straight-line separation with a minimum 400 m. Speeds are 1.25, 4 and 8 m/s respectively before mode-specific overhead and congestion.

The [INSEE 2022 census](https://www.insee.fr/fr/statistiques/8589904) car, van and small-truck category (TRANS 5) supplies the background worker count by workplace for internal commuters. It is a person count. The model assumes one vehicle per participating worker and applies the same half-hour departure profile and participation fraction as the frozen transit sample. The reference capacity per destination and half hour is its modeled peak divided by 0.85 with a 150-vehicle minimum. Driving time increases by 0.3 times the squared load-to-capacity ratio, capped at a ratio of two. Additional drivers experience that delay and update their beliefs. This approximation has no street routing, bus speed feedback or observed road capacity. The original GTFS frequencies and journey times are preserved.

## Reproducing and branching

Use the [passenger setup](PASSENGERS.md) first, including the regional timetable and morning plans. If upgrading from the first boarding model, run the following once with the existing source archives to include the background car counts.

```sh
export PYTHONPATH="$PWD/Tools/Experiments"
base=Build/Research/idfm
source "$base/venv/bin/activate"
python3 -m citysim.gtfs.commute prepare --offline
```

The workspace already contains the two runs. These commands reproduce them in a fresh workspace. Each run requires a new output folder. Optional alternatives cached for the same plan and timetable are reused only when the rider IDs and avoided lines agree.

```sh
python3 -m citysim.gtfs.adapt "$base/learning-fixed" --fixed --days 60
python3 -m citysim.gtfs.adapt "$base/learning" --days 60 --workers 8
python3 -m citysim.gtfs serve --open
```

For an intervention after day 60, extend the same saved state twice. This example changes the passenger capacity of bus 175 from day 61. Both new directories preserve the parent history and independent subsequent memories.

```sh
python3 -m citysim.gtfs.adapt "$base/continue" --resume "$base/learning" --days 20
python3 -m citysim.gtfs.adapt "$base/bus175" --resume "$base/learning" --days 20 --capacity IDFM:C01196=105
```

For fresh experiments use `--seed`, `--alpha`, `--decay`, `--review`, `--bike-share` and `--car-share`. The last five accept fractions, with alpha strictly positive. Use `--network`, `--plans` and `--data` for another compiled dataset. Resume preserves behavioral parameters, the seed, route menu and beliefs. Supply overrides are recorded with the first affected day.

```python
from citysim.gtfs import HOME, TransitNetwork
from citysim.gtfs.assignment import Plans
from citysim.gtfs.learning_view import Diary
from citysim.gtfs.learning import Workdays
import json

with TransitNetwork() as net:
    plans = Plans.load(net, HOME / "morning.npz")
    cars = json.loads((HOME / "demand/motorists.json").read_text())
    history = Diary(net, plans, HOME / "learning").person(30)
    experiment = Workdays.restore(net, plans, cars, HOME / "learning")
    experiment.change_capacity({"IDFM:C01196": 105})
    day61 = experiment.step()
    print(day61["affected"], day61["added_car_trips"])
```

The CLI saves all daily observations and is the simplest way to create a viewable continuation. The Python example steps in memory. To save daily observations directly, pass a directory to every step and call `save` after the final step. A complete diary also needs the parent day files. The CLI copies them on resume.

- `report.json` contains daily weighted metrics, mode totals and per-line series. `history.json` retains counts for every route in feed order.
- `state.npz` stores the learning state, options, departure and target times, experiment settings and source identities. Each `day-NNNN.npy` contains a compact observation per representative, indexed by ID. Wait and arrival are seconds. Negative arrivals indicate no itinerary, no access or a failed boarding chain.
- The explorer reads the default `learning` directory beside the timetable and checks `learning-fixed` when present. Other branches remain available through their reports and Python API.
