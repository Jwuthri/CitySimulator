# Île-de-France commute investment lab

Open [Control center](http://127.0.0.1:8765/control) while [ParisTransit.command](ParisTransit.command) is running. This is a local planning experiment on the regional Python simulator. It reads the deployed timetable and synthetic commute requests. The Unity city, GTFS source and saved commuter choices remain unchanged.

## Forecast tests on Line 14 and RER E

Open [Rail forecast tests](http://127.0.0.1:8765/benchmark) to compare the regional model before and after fitting Line 11, inspect prediction ranges and view daily station counts. The [benchmark guide](BENCHMARK.md) explains the held-out results and the reproducible workflow.

## Historical check on Line 11

Open [Line 11](http://127.0.0.1:8765/line11) to compare forecasts from a 2023 baseline with observed November 2024 and 2025 ticket counts. The [study guide](LINE11.md) covers the six new stations, spillovers at nearby stations and on buses, forecast errors, and how to reproduce the experiment.

## Follow-up on the €348M plan

Open [Costs & reinvestment](http://127.0.0.1:8765/investment) to price the nine projects, compare extensions and inspect held-out service days. [Cost model and worked recommendation](INVESTMENT.md) explains the sources, search limits and reproduction steps. The original search below retains its illustrative allowances for comparability.

## Worked €500M search

[Open the saved interactive replay](../../Build/Research/idfm/planning/20261227-223336-e41d47/report.html). The six-round experiment used seed 412, four parallel workers, 49 candidate investments and 3,570,840 represented journeys on the reference weekday. The 138 paired comparisons include 72 search runs, 39 tests for three finalists, 11 individual removal tests and 16 tests for a cheaper alternative.

The Capacity agent’s package #2 led on the default objective. It increases modeled vehicle capacity on buses 77, 112, 144, 175, 244, 263 and 6423 by 50%, adds departures on bus 258, and increases capacity on Transilien R and trams T2 and T3a by 25%. It outperformed both other finalists on each of the twelve matched stress draws.

| Passenger-hours saved | €484M leader | €348M follow-up |
| --- | ---: | ---: |
| Reference weekday | 31,252 | 31,235 |
| Additional suburban demand | 38,990 | 38,950 |
| Rainy Friday | 29,012 | 28,999 |
| Saturday | 4,155 | 4,151 |
| Stress mean | 36,612 | 36,578 |
| 95% interval for the stress mean | 34,952–38,273 | 34,924–38,232 |

The follow-up removes both tram upgrades. It retains 99.94% of the weekday gain at €136M less. Both packages reduce weekday unserved journeys from 42,995 to 37,090. The cheaper design saves 22,445 hours for suburban residents and 8,790 hours for Paris residents. There are 1,165 slower journeys, including 35 newly unserved. Evaluate these losses alongside the total benefit.

This lower-cost comparison is exploratory. After the winner is fixed, the system removes projects whose individual weekday contribution is under 0.1% of the winning benefit and simulates the combined change. It reuses all previous cases, so the comparison needs fresh validation before a real investment decision. It does not change the original winner.

## Use the control center

- **New search** starts an isolated experiment. Select or type a supported priority. Read the matched objective before starting. The text input maps keywords to four explicit scoring rules. It cannot execute arbitrary instructions. Set the budget in millions of euros, rounds, workers, number of independent stress draws and random seed.
- **Live** follows the leading portfolio. Click an agent or a table entry to pin a particular package. The activity log shows completed comparisons. Pause, resume and stop take effect at checkpoints. In-flight computations may finish before a pause. Stopped searches keep completed results and cannot resume after process exit.
- **Regional impact** shows representative scheduled stop sequences for the investments. Pick a line to zoom. Switch to time saved to compare effects by home department. Drag the map to pan.
- **Agent search** shows measured outcomes, forecasts and how a package differs from its parent. **Replay** replays the order of saved comparisons at accelerated speed. The archive preserves separate searches. A package number is local to a search.
- **Scenario tests** compares against doing nothing in each scenario. Inspect regional effects, passenger time, waiting, missed connections, denied boarding, crowding, service loss, sensitivity to unserved trips and a direct comparison of finalists on matching stress draws.
- **Journeys** shows before and after outcomes for any representative on the reference weekday. IDs index requests separately within each window. The examples select a journey near the median change among faster or slower trips served under both policies.
- The selected package also receives an individual removal test per project. The displayed marginal hours equal weekday hours saved with the full package minus those saved without that investment. They are conditional on the other projects. A small or negative number is a reason to investigate a cheaper design. These values do not sum to the total.

## Reproduce

This workspace already contains the regional [AM plans](PASSENGERS.md), [street branch](TRAFFIC.md), [PM plans](DAY.md) and [station replays](RAIL.md). For a new installation, prepare those inputs in that order with the regional dependencies. The station study is optional. Without it, agents can still test line upgrades. The simulator checks timetable identity, the return cohort and the matching station study. Use Python 3.11 or newer on macOS or Linux.

```sh
export PYTHONPATH="$PWD/Tools/Experiments"
source Build/Research/idfm/venv/bin/activate
python3 -m citysim.planning --budget 500 --goal commute --seed 412 --rounds 6 --workers 4 --repeats 12
python3 -m citysim.gtfs serve --port 8765
```

The server can also run throughout an experiment. The dashboard polls local state about every 1.35 s. Run only one writer per output directory. Each search starts with a new regression model. The seed governs the proposal generator and scenario draws. Search results update the model between rounds, independent of the order in which workers finish.

```python
from citysim.planning.runner import run
from citysim.planning.export import export

study = run(budget=500, goal="commute", seed=412, rounds=6, workers=4, repeats=12)
print(study["chosen"])  # zero keeps existing service
print(export(ident=study["id"]))
```

The local API serves `/control-data`, `/control-map` and `/control-person?id=RUN&trial=2&window=am&who=gain`. Pass a saved run ID to `/control-data?id=RUN`. Browser commands to `/control-action` require local same-origin JSON from the loopback viewer. The Python API is the entry point for external planners.

## What the agents can change

The line library ranks actual routes by simulated refused boardings over both windows, using planned boardings and line ID to break ties. It selects up to eight bus lines, four tram lines, four metro lines, three Transilien and three RER lines. Up to three validated station sites are drawn from the rail search. A package can include one service design per line within the budget.

| Intervention | Modeled change | Assumed five-year allowance |
| --- | --- | ---: |
| Capacity | 50% more places per bus, 25% more on other modes | Bus €24M, tram €68M, metro €140M, Transilien €150M, RER €180M |
| Extra frequency | Insert runs midway through alternating 2–30 minute peak gaps on identical patterns | Bus €30M, tram €80M, metro €165M |
| Bus priority | Shorten each running segment by 12%, retain dwells | €36M per line |
| Station | Add a 60-second call on one eligible rail stopping pattern, including the downstream delay | €265M |

Costs include a nominal operating allowance. They are fixed scenario parameters without price verification, fleet diagrams, land, civil engineering, construction phases, track capacity or platform feasibility. The study compares service days. It does not forecast five years of development. Frequency additions target 06:00–10:00 and 16:00–20:00 local time. Counts in the interface use routing windows, including their retry horizons, which overlap.

## Search, measurement and uncertainty

Interchange favors station access. Capacity favors larger vehicles. Frequency favors additional runs. Explorer gives more weight to uncertain combinations and bus priority. In each round the policies generate hundreds of portfolios, including mutations of leading packages and independent alternatives. They fit a shared kernel regression to project membership and overlap between packages. Distinct combinations are evaluated in parallel on isolated arrays. The timetable includes alternative runs with activation flags so suppressed and added trips cannot both operate unintentionally. Existing line choices and hours are never combined additively to predict the final reported outcome.

The timetable is from [Île-de-France Mobilités](https://transport.data.gouv.fr/datasets/reseau-urbain-et-interurbain-dile-de-france-mobilites) and the synthetic population uses [INSEE commute flows](https://www.insee.fr/fr/statistiques/8589904). Each reference request represents five trips. Return requests follow the previously successful transit cohort. Morning and evening count separately. Passengers keep their line and platform sequence and select the first feasible departure under each timetable. For station projects the experiment also rescans affected requests identified by the prior all-passenger analysis. The same timetable booking rules apply to the matched control. Groups queue with finite vehicle capacity, missed connections and a two-hour retry window. A failed request costs four hours in both branches. Time saved includes the change in that penalty. Waiting is included in trip duration. Direct comparisons to a standalone rail study can differ because that study globally replans all routes.

The training cases are a reference weekday, 12% additional suburban demand, and Friday service with 15% longer bus segments plus 30 seconds per transfer. The default ranking score gives 65% weight to mean passenger-hours saved and 35% to the least favorable training case. It subtracts the worst negative Paris effect and worst negative suburban effect, if any. The optional `suburbs` goal adds mean suburban hours saved to this score. The `access` goal adds one hour for each net newly served journey on average. The `connections` goal adds 30 minutes for each net avoided journey with a missed transfer on average. Goals change acquisition and ranking. The reported raw effects use the same units for all goals.

After the training ranking is frozen, three leaders face Saturday service with 45% of weekday commuters and independent stress draws. Each draw resamples commuters with Poisson multiplicities, adds 1–20% suburban demand, selects dry or rainy service, and reduces rail and metro capacity by 5–20%. Matching returns travel with the sampled morning commuter. The unchanged branch receives identical travelers and disruptions. The 95% Student interval describes the simulated mean across stress draws. It is conditional on this specific model, intervention library and distribution. It is not a confidence interval for real Paris. The validation gate requires positive training score, nonnegative net time in both Paris and the suburbs in every case, and a positive lower bound on the stress mean. The highest training score passing the gate wins. Doing nothing remains available.

There is no full mode shift, road reallocation, dynamic land use, fare response or leisure demand in these runs. Rain and crowding shocks are hypothetical. The weekend exercise tests timetable resilience for a reduced commuter sample. The agents use statistical search without a remote model.

## Audit trail

Each directory in `Build/Research/idfm/planning` contains a state file, reference weekday arrays and compact changes per tested portfolio. For each AM or PM row the five fields are duration in seconds (negative for failed journeys), wait seconds, missed transfers, denied boardings and maximum load at boarding in parts per thousand. Add the delta to the corresponding control row before applying the failure penalty. Individual records remain local. The offline HTML contains aggregate results, geography and the experiment replay. Regenerate it with `python3 -m citysim.planning.export`. Run `python3 -m unittest discover -s Tools/Experiments -v` for regression tests, including the regional result checks when a completed study exists.
