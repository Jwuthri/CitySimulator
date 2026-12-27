# Paris regional transit

For regional road queues, bus delays and paired commuter decisions, see [Paris street traffic](TRAFFIC.md).

Open [ParisTransit.command](ParisTransit.command) on macOS or visit [the local transit explorer](http://127.0.0.1:8765/) while it is running. The launcher uses Python 3.11+ and NumPy. If the local timetable is missing, it downloads and compiles it once. The explorer serves only on the loopback address.

1. Choose a date and Paris local time. **Lines** shows the service day, direction, variants and route geometry. The background map uses representative paths to keep the view readable.
2. Select a stop for **Departures**. Expand the platform headways or transfer links. Select a departure to see that specific trip. The board shows up to 80 departures in the next hour. The counts and headways include the whole hour.
3. **Journey** plots the earliest scheduled arrival. Expand **Test a line closure** to reroute without one of the lines and inspect the change. Use the return arrow to restore the original itinerary.

4. **[Crowding](http://127.0.0.1:8765/#crowding)** opens the [regional passenger experiments](PASSENGERS.md). Compare the two bus scenarios, inspect the census distribution of employed residents and jobs, or follow a single simulated traveller through full vehicles and missed connections. The boarding model operates on its own frozen journeys. The original schedule-only Journey tab and the small Unity replay below remain available.

## Data and setup

The source is the [Île-de-France Mobilités regional GTFS](https://transport.data.gouv.fr/resources/80921) published under the [Mobility Licence](https://transport.data.gouv.fr/datasets/reseau-urbain-et-interurbain-dile-de-france-mobilites). The raw archive, SQLite tables and memory-mapped schedules live under `Build/Research/idfm` and stay out of version control. Preserve attribution and the manifest when sharing results. The initial archive and compiled timetable together use about 760 MiB of disk. Allow additional space during import.

Run from the repository root. Installation in a virtual environment is optional if NumPy is already available.

```sh
python3 -m venv Tools/Experiments/.venv
source Tools/Experiments/.venv/bin/activate
python3 -m pip install 'numpy>=1.24'
export PYTHONPATH="$PWD/Tools/Experiments"
# Only for a fresh checkout without a local timetable
python3 -m citysim.gtfs fetch
python3 -m citysim.gtfs import
# Reopen the existing timetable
python3 -m citysim.gtfs info
python3 -m citysim.gtfs serve --open
```

The example feed spans 23 December 2026 through 24 January 2027. Dates at the edges can lack overnight services from adjacent days. Choose an interior date present in your version. The source URL changes contents. Pin the SHA-256 in `network/manifest.json` and keep the corresponding archive for reproduction. The compiler refuses to overwrite a network. To refresh in a separate directory, use a new name each time.

```sh
base=Build/Research/idfm/next
python3 -m citysim.gtfs fetch --output "$base/feed.zip"
python3 -m citysim.gtfs --network "$base/network" import --source "$base/feed.zip"
python3 -m citysim.gtfs --network "$base/network" serve --port 8766 --open
```

## Agent interface

The CLI prints JSON. Use station identifiers for ambiguous names. Platform IDs select a specific boarding point. A station ID includes its child platforms.

```sh
python3 -m citysim.gtfs routes --mode rer
python3 -m citysim.gtfs search 'Châtelet'
python3 -m citysim.gtfs line IDFM:C01743 2027-01-05 --direction 1
python3 -m citysim.gtfs headways IDFM:71264 2027-01-05 08:00 09:00 --route IDFM:C01371
python3 -m citysim.gtfs connections IDFM:71264
python3 -m citysim.gtfs journey IDFM:73721 IDFM:463564 2027-01-05 08:20 --close IDFM:C01727
```

Reuse one instance per worker process. Schedule arrays are mapped read-only. Each process caches two days of sorted connections. The first journey on a date builds its index. The example compares Versailles Château Rive Gauche to Bastille with identical departure requests.

```python
from citysim.gtfs import TransitNetwork
from citysim.gtfs.demand import trip_loads

with TransitNetwork() as net:
    args = ("IDFM:73721", "IDFM:463564", "2027-01-05", "08:20")
    base = net.journey(*args)
    closure = net.journey(*args, closed_routes=["IDFM:C01727"])
    if base and closure:
        print(closure["seconds"] - base["seconds"])
    board = net.departures("IDFM:71264", args[2], "08:00", "09:00",
                           route="IDFM:C01371", direction=0)
    print(net.trip(board[0]["trip"], geometry=True))
    # Illustrative capacity, supplied by the experiment
    print(trip_loads([base] * 200, rider_weight=5, capacities={"IDFM:C01727": 1000}))
```

- Scheduled calls use local seconds from service midnight. A 24:10 call belongs to the preceding service date and appears at 00:10 on the next civil day's board. Windows include the start and exclude the end. Use 25:00 for an end time of 01:00 the next day. The calendar includes weekly rules and date exceptions. Direction IDs 0 and 1 are publisher identifiers.
- Headways come from successive boardable departures on each platform, route and direction. Branches sharing a platform can serve different destinations. Check the trip and headsign before using a headway for a specific destination.
- The importer targets the IDFM format. It retains station areas, platforms, entrances, paths, shapes, operator names, identifiers, service dates, stop order, times and boarding rules. It classifies rail lines A–E as RER and separates airport shuttles from tramways. Booking windows are available via `net.windows(stop, day)`. Only scheduled, unrestricted boardings and alightings enter ordinary journeys. Nonmonotonic trips are flagged and excluded. Feeds with frequency templates or trip-specific transfers trigger errors to avoid silently approximating their behavior.
- The router follows scheduled consecutive calls and directed transfer minima. It allows two minutes for changes at the same platform ID if unspecified. Origin and destination station requests start and finish at platforms. Coordinates as `(latitude, longitude)` use straight-line access and egress within 600 m at 1.25 m/s. Street barriers, entrance paths, accessibility, fare rules, through-running between different trip IDs and live delays are outside the routing model. A missing journey returns `None` when no transit path meets the time limit, which defaults to three hours. There is no walking-only alternative.
- Sampling preserves departure times, journey times, distances and transfer minima. `trip_loads` groups requested boardings by service date, trip and stop sequence. It reports the peak weighted passenger demand, whole representatives per vehicle and any excess when a physical route capacity is supplied. Unknown capacities remain null. It does not enforce boarding limits or move riders to later runs.

## Replaying CitySim demand

```sh
python3 Tools/Experiments/regional.py
python3 Tools/Experiments/test_gtfs.py -v
```

The demo uses the separate `Build/Research/idfm/CityWorker.app` if present. A fresh checkout needs the [Unity worker build](README.md) with commuter export support. The demo uses 5 January 2027 and rewrites `paris.json` and `commutes.json` in the IDFM folder. Change the experiment date for another archive.

`Lab.commuters(snapshot)` replays a Paris snapshot and checks its identity and commuter count. The demo evaluates the same 40 synthetic commuters with and without métro 1 using `citysim.gtfs.demand.evaluate`. Their baseline commute budgets determine when they leave home. The output includes each trip, access, waits, changes, arrival, on-time counts and the mean among served journeys only. Missing journeys are counted separately.

The timetable covers the region independently of the Unity rendering grid. Demand here comes from the central Paris map. The demo does not infer suburban households or calibrate the sample to observed ridership. The current Unity game still uses its existing lines and reservations. Regional journey results do not feed back into the game clock, congestion or daily choices.
