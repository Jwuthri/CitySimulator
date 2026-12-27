# Île-de-France morning passenger simulation

For repeated workdays, learned route and mode choices, and congestion trends, see [adaptive commuter experiments](LEARNING.md).

Open [Crowding](http://127.0.0.1:8765/#crowding) or use [ParisTransit.command](ParisTransit.command) and select **Crowding**. This is a weekday experiment in the regional research simulator. The Unity game and its local trip reservations operate separately.

## What you can inspect

- **Boarding pressure** shows denied attempts by platform. A person turned away three times contributes three attempts and one affected passenger. Select a circle or a row for its worst departure. Change the capacity scenario to compare the same morning with larger buses.
- **Follow a passenger** accepts any representative ID from zero to the run size minus one. Each representative stands for five passengers in the included example. Open **First full vehicle** or **Vehicle load** to see boardings, alightings, people left behind and occupancy after each stop. Change scenarios to follow the same person.
- **Where workers live** and **Where people work** show estimated employed residents and jobs across all commute modes. Select a commune or Paris arrondissement to see its public transport flows as well. The dots represent areas. They are not household or building addresses.

For a concrete example, follow representative 2820 in the baseline. The scheduled P train departs Meaux at 07:44. It arrives with 745 modeled passengers, 85 leave, 440 board and 130 cannot board. This representative catches the 07:50:30 service, misses three connections and arrives at 09:33:48 instead of 09:03:48. The 1,100 places on this train are an assumption.

## Sources and assumptions

The regional sample combines different years. Treat differences between capacity scenarios as simulation results. Historical validation against actual train loads and counts of people denied boarding is still needed.

| Input | Meaning |
|---|---|
| [INSEE RP 2022 professional mobility microdata](https://www.insee.fr/fr/statistiques/8589904) | Weights from IPONDI. Paris home areas use ARM, other homes use COMMUNE and work areas use DCLT. TRANS 6 selects usual public transport commuters. The importer reads 7,388,023 national records and saves aggregates. |
| [2024 administrative boundaries](https://etalab-datasets.geo.data.gouv.fr/contours-administratifs/2024/geojson/) | 50 m simplification, 1,286 areas including 20 Paris arrondissements. Each station area is matched to a polygon. Synthetic endpoints are sampled uniformly among local station areas, falling back to an interior point where none exist. This favors transit-accessible areas. |
| [Île-de-France Mobilités rail validation profiles, ODbL](https://prim.iledefrance-mobilites.fr/jeux-de-donnees/histo-validations-reseau-ferre) | First quarter of 2025, non-holiday weekdays outside school vacations (JOHV). 724 station IDs matched. Take the nearest station's hourly percentages normalized from 05:00 to 11:00, or the mean profile beyond 10 km. Choose seconds uniformly within each hour. This is a proxy for home departure time, including for bus users. |
| [Île-de-France Mobilités GTFS, Mobility Licence](https://transport.data.gouv.fr/resources/80921) | Actual published calls, service dates, restrictions and minimum transfer times. The included run uses Tuesday 5 January 2027. |

The census yields about 5.58 million employed people living and working inside the region, including about 2.44 million usual transit commuters across 60,457 directed pairs. Cross-border trips are counted in the area totals but excluded from routing. The simulation omits leisure, school, tourism and reverse evening trips. Regional households and employers are not identified. Preserve the source attributions, licensing information and file hashes when reusing the outputs.

The example assumes 75% participation in the morning window. This is configurable and does not measure daily attendance. Systematic probability-proportional sampling uses seed 42 and one representative per five participating workers. The 365,656 representatives request 1,828,280 trips. Tiny flows can disappear in an individual draw. Vary seeds and participation when comparing proposals.

### Boarding model

The parallel planner searches up to 180 minutes for a scheduled path. Access and egress use nearby platforms within 600 m at 1.25 m/s, measured in a straight line. The same-platform transfer allowance is 120 seconds unless specified by the feed. Plans store boarding and alighting arcs and the time needed to reach each platform.

Each capacity branch processes departures chronologically. Existing riders keep their places. Alighting releases capacity before boarding. Waiting passengers have priority by platform-ready time with representative ID as the tie-breaker. A representative travels as one group. At weight five, a 1,000-place train takes 200 groups. A remainder smaller than one group is unused. Set weight one to eliminate this rounding. Departure frequency and vehicle travel times stay fixed.

A denied group waits for the next boardable trip on the same route, direction and platform that permits alighting at the intended destination platform. Short turns and incompatible branches are skipped. Arrival plus the original transfer walk determines whether the onward departure can still be caught. When a planned connection is missed, the simulation looks for the next eligible service. The default retry limit is 120 minutes after each planned boarding. Travelers with no such departure are stranded. The wait recorded for a stranded traveler ends at the last observed rejection or connection decision. There is no dynamic change of route, crowd-dependent dwell time, live disruption or platform safety limit.

Capacity is total places including standing. The schedule does not identify every train consist. The adjustable fallbacks are 80 for buses, 200 for trams, 600 for métro, 1,800 for RER, 1,100 for regional trains, 150 for shuttles, 60 for funicular and 10 for cable. Published examples override these values for the following lines.

- [IDFM evaluation of transport supply, pages 35 and 85](https://www.iledefrance-mobilites.fr/medias/portail-idfm/db91e9b6-542e-4a64-bf28-779ef2c3a57f_Comit%C3%A9-d%C3%A9valuation-de-lam%C3%A9lioration-de-loffre-de-transport-en-%C3%8Ele-de-France_2017_Web_VF.pdf) gives 420 for double T2, 300 for T3a/b, 125 for T5 and 2,600 for an MI09 on RER A.
- [IDFM MP14 report](https://www.iledefrance-mobilites.fr/medias/portail-idfm/lGxiSP3U_M773IWn_29102026IDFMxKPMG_RapportdassuranceEuGBSimpact_.pdf#page=15) gives 932 on métro 14.
- [IDFM impact study](https://www.iledefrance-mobilites.fr/medias/portail-idfm-projets/fa2e9b5f-ac37-485b-bd32-a8f702c0c38e_G4-2.pdf#page=42) uses 100 on bus 258. The comparison branch sets all bus routes to 100.

## Reproduce or branch

Run these commands from the repository root with Python 3.11 or newer. For a fresh checkout first [compile the GTFS](TRANSIT.md). Use an interior weekday from the new feed if the example date has expired.

```sh
export PYTHONPATH="$PWD/Tools/Experiments"
base=Build/Research/idfm
python3 -m venv "$base/venv"
source "$base/venv/bin/activate"
python3 -m pip install -r Tools/Experiments/requirements-passengers.txt

# First build only. The existing workspace already includes these outputs.
python3 -m citysim.gtfs.commute prepare
python3 -m citysim.gtfs.commute plan 2027-01-05 --weight 5 --participation .75 --workers 10
python3 -m citysim.gtfs.commute run "$base/baseline"
python3 -m citysim.gtfs.commute run "$base/larger-buses" --capacity bus=100
python3 -m citysim.gtfs serve --open
```

The viewer reads these two result folders beside the network, caching them for the session. Restart it to pick up new results. To compare another branch or inspect existing results, reuse the same plans.

```sh
python3 -m citysim.gtfs.commute rider "$base/baseline" 2820
python3 -m citysim.gtfs.commute compare "$base/baseline" "$base/larger-buses"
python3 -m citysim.gtfs.commute run "$base/line175" --capacity IDFM:C01196=105
python3 -m citysim.gtfs.commute compare "$base/baseline" "$base/line175"
python3 Tools/Experiments/test_passengers.py -v
```

Use a fresh output directory per run. Options before the command include `--network`, `--data` and `--plans`. Use `prepare --offline` to rebuild from the three cached archives. To change seed, participation, weight, radius, retry grace or close a route, generate a fresh `--plans other.npz` and use that file in its own set of branches. The comparator checks schedule and plan identities before comparing. It pairs arrivals by representative and reports riders newly served or stranded separately from paired travel time.

```python
from citysim.gtfs import HOME, TransitNetwork
from citysim.gtfs.assignment import Plans
from citysim.gtfs.capacity import Boarding

with TransitNetwork() as network:
    plans = Plans.load(network, HOME / "morning.npz")
    control = Boarding.load(network, plans, HOME / "baseline")
    change = Boarding(network, plans, {"IDFM:C01196": 105})
    print(control.passenger(2820))
    print(change.summary())
    train = control.passenger(2820)["legs"][1]["denied"][0]
    print(control.vehicle(train["trip"], train["service"]))
```

The demand folder contains `manifest.json` with source URLs and SHA-256 hashes, `flows.csv`, `zones.json` and `hourly.json`. A plan can be shared across independent processes. Each experiment writes `report.json` and `results.npz`. The latter holds each representative's actual arrival, wait, refusals, missed changes and boarded legs, and each timetable segment's occupancy, boardings and denied attempts. Counts in passenger summaries are weighted. Wait percentiles cover completed trips, and delay percentiles cover late arrivals only. A crowded segment in the route report is at least 90% occupied.
