# Paris rail agents

Open [Rail agents](http://127.0.0.1:8765/rail) with [ParisTransit.command](ParisTransit.command) running. For offline exploration, open the [interactive report](../../Build/Research/idfm/rail/report.html) generated after a search. It contains the map, aggregate comparisons and agent history. Individual passenger records stay out of the HTML. This is a regional Python experiment. It reads the [commute](PASSENGERS.md) and [day lab](DAY.md) plans without changing the source feed, the Unity city or any saved commute choices.

## Question and objective

Where could one additional RER or Transilien stop inside Paris save the most passenger time on a weekday? The benchmark is the published service with no new stop. Preserve departure times at the beginning of runs, the trip count and physical capacities. Optimize total arrival time across the original fixed commute requests in both directions. Include passengers traveling beyond the stop, new transfers and passengers who lose an itinerary. A recommendation requires positive net hours across the two windows.

## First Paris run

Using the 5 January 2027 timetable and seed 204, the agents screened 36 proposals over six parallel batches. Ten proposals moved earlier sites along the tracks. The three finalists each received a paired replay of 714,168 requests representing 3,570,840 journeys. The figures below are net passenger-hours saved over the two commute windows, including the default four-hour cost of an unserved journey.

| Proposed stop and line | Morning | Return | Total | Newly served | Newly unserved |
|---|---:|---:|---:|---:|---:|
| [Diane Arbus](https://www.openstreetmap.org/?mlat=48.897405&mlon=2.355040#map=17/48.897405/2.355040) · H | 130.3 | 141.6 | 271.9 | 40 | 75 |
| [Porte de Vanves](https://www.openstreetmap.org/?mlat=48.826968&mlon=2.303206#map=17/48.826968/2.303206) · N | 155.5 | 104.4 | 259.9 | 40 | 40 |
| [Chapelle – Caillié](https://www.openstreetmap.org/?mlat=48.885030&mlon=2.363205#map=17/48.885030/2.363205) · P | 72.0 | 90.2 | 162.3 | 60 | 40 |

The Interchange agent selected **Diane Arbus** in round six on H trains running directly between Gare du Nord and Épinay – Villetaneuse. The proposed stop has links within 350 m of Diane Arbus – Porte des Poissonniers and Porte de la Chapelle. The 9,145 journeys planning to use it saved a net 538.6 hours. All other journeys lost 266.7 hours. By home department, the largest gains were in Seine-Saint-Denis and Paris. Val-d’Oise lost 35.3 hours.

**Keep both leading sites under consideration.** At five hours per unserved journey, Porte de Vanves leads by 23.1 hours. Its service change applies to N trains running directly between Gare Montparnasse and Versailles Chantiers. The Refiner agent generated it by moving a previous proposal. Chapelle – Caillié led the limited screening sample but ranked third in the full replay. The gap between those two stages cautions against assuming that the other 33 sites would all perform worse.

## Reading the dashboard

- Select a finalist for the full comparison. Choose **Local** to inspect nearby stations, the 600 m access radius and the proposed point. The coordinate link opens OpenStreetMap. Names identify nearby transit stops. A proposed rail platform may sit across the tracks from that label.
- **Rider impact** compares the full replays. Positive hours are saved. Morning and evening journeys count separately. The user split follows planned boarding or alighting at the new station, even if capacity disrupts that plan. The other group includes through-riders and people who change routes. Geography uses the home end of each commute.
- **Agent learning** shows the best screening estimate reached by each round. Select a batch to see its proposals and the map through that point. A blank forecast indicates the initial round. Select a proposal to follow its parent, if any, and compare its forecast with the resulting estimate. Expand **What the agents would try next** to see the next batch after full results have replaced screening estimates. Previews have no simulated outcomes yet.
- **Methods** explains the cost of each stop and how failed journeys enter the score.

## Run a search

The local workspace has the dated timetable, morning demand, return plans and the initial study. A new machine needs the [regional dependencies](requirements-passengers.txt), morning plans and the day lab preparation step. Start from the repository root.

```sh
export PYTHONPATH="$PWD/Tools/Experiments"
base=Build/Research/idfm
source "$base/venv/bin/activate"
python3 -m citysim.rail --rounds 6 --batch 6 --workers 6 --sample 1800 --finalists 3
python3 -m citysim.gtfs serve --open
```

The completed checkpoints are reusable. Increase `--rounds` to let the agents learn from earlier full replays. The number is the total target, so going from six to eight adds two rounds. Resume uses the same timetable, plans, seed, site grid, batch size, screening sample and stop penalty. Parallelism can change. One worker gives a serial run. At most three full interventions run side by side, sharing the worker budget across route scans. Full replay can take several minutes on the regional feed.

```sh
# Continue exploration only. The viewer retains the last completed comparison.
python3 -m citysim.rail --rounds 8 --workers 4 --screen-only

# Complete the extended comparison with two new finalists.
python3 -m citysim.rail --rounds 8 --workers 8 --finalists 2

# Study a longer stop penalty independently.
python3 -m citysim.rail --output "$base/rail-90s" --seconds 90 --seed 205
```

Each round is saved atomically. On extension, validated scores replace their sampling estimates for learning. Previously validated locations remain in the comparison. New finalist slots are allocated to locations without earlier full feedback. Repeating an unchanged run reads its paired results again. Use one writer per output directory. The local viewer serves the default directory.

## Python interface

```python
from citysim.gtfs import TransitNetwork
from citysim.rail import DATA
from citysim.rail.engine import RailLab
from citysim.rail.search import search, suggest
from citysim.rail.validate import validate
from citysim.rail.report import context, publish

with TransitNetwork() as network:
    lab = RailLab(network, seconds=60)
    study = search(lab, DATA, rounds=6, batch=6, workers=6)
    results = validate(lab, study, DATA, workers=8, finalists=3)
    upcoming = suggest(lab.atlas, DATA, study)
    report = publish(DATA, study, results, context(lab.atlas), upcoming)
    print(report["selected"])  # None keeps the existing timetable
    print(upcoming["proposals"])  # Forecasts only, without modifying the study
```

A custom policy can inspect `lab.atlas.seeds()` and generate a new coordinate using `lab.atlas.propose(track, at)`. The track is a local pattern index. The offset is metres along a directed shape. The method returns a proposal or None if it fails the filters. Pass the returned object to `lab.screen(site, sample=1800, seed=204)` for a low-cost estimate or `lab.validate(site, workers=6)` for full peak summaries and aligned before/after arrays. Keep the returned proposal intact so the coordinate and pattern agree.

## How the agents learn

The initial pool comes from [Île-de-France Mobilités GTFS](https://transport.data.gouv.fr/datasets/reseau-urbain-et-interurbain-dile-de-france-mobilites) shapes, the municipal boundaries in the [regional demand build](PASSENGERS.md) and local [INSEE home-to-work flows](https://www.insee.fr/fr/statistiques/8589904). The initial search used 254 candidate combinations across 12 lines, a 180 m spacing grid and the Paris municipal polygon. The demand includes suburban journeys. The map uses [OpenStreetMap](https://www.openstreetmap.org/copyright) waterways from the street extract. No external language model or service receives commuter data.

A proposal combines a location and the line's scheduled pair of adjacent calls. The agent can add a stop for one service pattern while other branches and express services continue past it. The point must be at least 550 m from the active RER and Transilien platforms. Each routing window must have at least three matching calls in each direction. Train counts include the routing and retry horizon after the final request. The windows overlap, so adding their train counts would double-count some departures. A candidate must align within 100 m of each qualifying train's route shape. Engineering clearance requires a separate review.

Four acquisition strategies share an online regression model. Access prioritizes local trip ends, Interchange looks for connections, Explorer prioritizes uncertainty and Refiner favors variations around successful experiments. Each batch can move earlier proposals 55–170 m either way along their actual alignment. Sites too near a previously tested point on the same pattern are excluded. A shared kernel model uses demand, nearby platforms, métro and tram connections, service intensity, geography and stopping pattern. It learns a mean and uncertainty from completed batches. Sampling error downweights noisy observations. The weights that express policy preferences are fixed. This is model-based search with feedback. There is no trained neural policy.

Screening replans a random sample in each window, half from trip ends in walking range and half from other baseline itineraries using affected services or nearby boarding and alighting platforms. It scales observed changes by the size of each group. Standard errors describe sampling within these two groups only. Other possible transfers and capacity interactions are excluded until full replay. The shortlist ranks estimated hours minus 0.75 standard errors, prefers different lines, and separates finalists by at least 650 m.

## What a replay changes

The simulator splits a GTFS connection at the projected distance along the train's shape. The default 60-second increment models 15 seconds of braking, 30 seconds at the platform and 15 seconds of acceleration. All later calls on that run move by 60 seconds. Original pickup and drop-off permissions are preserved at the original stops. The new stop accepts both directions. Walking assumes 1.25 m/s with a 90-second entrance allowance inside 600 m and a 120-second transfer allowance within 350 m. These are straight-line estimates.

Every finalist gets a fresh timetable scan for each of 365,656 morning and 348,512 return requests. Baseline plans use the same published timetable and original requests. Both cases replay the same queue, capacities, boarding priority, denials, transfer retries and two-hour grace period. Each request represents five journeys. The morning uses the original transit sample. Return trips use the fixed successful transit cohort from day preparation. These are paired within each window, not a newly learned round trip for every person. There is no mode switching, induced demand, bus retiming or crowding at station entrances in this experiment.

The score subtracts each changed journey duration from the original duration, multiplies by representation weight and sums in hours. A failed request costs four hours in either branch. The dashboard also evaluates three and five hours from the observed changes in service availability. These sensitivity values do not cover uncertainty about track layout, demand, construction, timetable conflicts or operating costs. Validate a promising site against those constraints before using it for planning.

## Artifacts

Under `Build/Research/idfm/rail`, `search.json` contains source identities, candidate geometry, the trial history, predictions and timing. Each `trial-N.json` has the validated metrics. `trial-N.npz` keeps paired arrival times, signed time savings, station-use flags and origin/destination areas for each window. `report.json` supplies the complete local `/rail-data` response. The files live in ignored build storage. Run the offline tests with `python3 -m unittest discover -s Tools/Experiments -v`. The regional audit checks saved totals against per-journey arrays when available.
