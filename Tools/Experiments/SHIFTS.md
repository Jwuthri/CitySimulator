# Paris region route demand

[Dashboard](http://127.0.0.1:8765/shifts) · [Individual routes](http://127.0.0.1:8765/shifts#routes) · [Historical schedules](http://127.0.0.1:8765/shifts#history)

This Python experiment asks how accurately a change in bus service predicts weekday ticket validations relative to comparable routes. The previous estimator remains the default. The new model is experimental.

## Frozen results

Mean absolute errors in percentage points, weighting each eligible ticket group equally. Each column adds a component to the preceding new model. The previous model is a separate comparator.

| Sample | Scored | Previous | Historical network | With substitution | With induced trips | With local development | Zero effect |
|---|---:|---:|---:|---:|---:|---:|---:|
| Terminal changes | 20 | 26.48 | 39.02 | 36.76 | 37.53 | 37.33 | 26.49 |
| Additional branch changes | 26 | 48.60 | 45.53 | 51.31 | 52.34 | 52.24 | 49.36 |

The new estimator won 9 and 10 cases respectively. Restricting to persistent changes gave 28.73 vs 45.27 on 11 terminal cases and 53.05 vs 52.50 on 16 additional cases. Persistence uses later schedules only as a diagnostic.

After opening the first results we designed a second test and fitted separate multipliers to those first 20 observations by least squares through zero. Multiplying the previous estimates by 0.500 and the new estimates by 0.174 reduced second-sample errors to 48.25 and 48.23. The new calibrated model won 11 of 26. This is too small a difference to prefer it. Calibration can hide large misses. On route 4118 the estimated change was +230%, the new forecast +188% and its calibrated version +33%.

## What enters a forecast

1. Reconstruct scheduled boarding options from 13 representative Tuesdays in the [GTFS archive](https://transport.data.gouv.fr/datasets/reseau-urbain-et-interurbain-dile-de-france-mobilites) between June 2023 and June 2026. Compare the same season one year apart. Use service calendars, branch variants and departures during three time bands. Weight platforms by walking distance and frequency. These snapshots describe planned supply and exclude day-specific reliability.
2. At each population grid point, split potential demand between the target, competing bus routes, rail including trams, and an outside option. Discount routes with little overlap. Estimate net switches from changes in these shares.
3. Estimate additional trips from the change in total accessibility when adding the new target service while holding competitors fixed. The assumed elasticity is 0.24. Substitution, new trips and local growth sum to the forecast. Only aggregate validations are observed, so the split remains a hypothesis.
4. Project local activity from earlier municipal [INSEE population](https://www.insee.fr/fr/statistiques/2522602) and [Urssaf private employment and establishment](https://open.urssaf.fr/explore/dataset/etablissements-et-effectifs-salaries-au-niveau-commune-x-ape-last/information/) trends in the [annual reconstruction](YEARS.md). Bound annual growth to ±14%, cap population vintages at 2023 and remove regional growth. This represents background development. It cannot identify development caused by the project. Revised historical series may differ from data available at the time.

## Validation design

- Exclude the 30 previous study groups. The first forecast (`3630b715206a`) screened 29 terminal changes. Of 21 independently identifiable routes serving new areas, 20 had sufficient data. Eight of the scored areas appeared in older timetables.
- The second forecast (`4452e8616264`) screened all boarding points for additional branches, including at least two regularly served points over 450 m from previous service. It used 29 different groups, of which 26 qualified. The previous rule uses the expanded stop footprint here. The later test measures the following month in both years except for June 2026, where June is the latest available window. Keep the cohorts separate.
- Use the [IDFM surface archive](https://data.iledefrance-mobilites.fr/explore/dataset/histo-validations-reseau-surface/information/) and 2026 [first quarter](https://data.iledefrance-mobilites.fr/explore/dataset/validations-reseau-surface-nombre-validations-par-jour-1er-trimestre/information/) and [second quarter](https://data.iledefrance-mobilites.fr/explore/dataset/validations-reseau-surface-nombre-validations-par-jour-2eme-trimestre/information/) records. Average the five weekday means, requiring at least two of each weekday and 80% coverage. Multiply baseline demand by median growth on at least four peer lines. Estimated effect equals observed validations divided by this counterfactual, minus one.
- A timetable change can reflect restoration, rerouting or a ticket identifier change. These are screening candidates, not a verified inventory of construction. Strikes, fares and transfers may affect the comparison. Validations count taps rather than unique journeys. The tests hold out target outcomes while using actual post-change schedules. They measure retrospective prediction conditional on service. These outcomes are now known and should be excluded from future blind studies.

## Reproduce

From `Tools/Experiments` in the experiment environment, inspect the bundled results offline.

```python
from citysim.shifts import REFERENCE
from citysim.shifts.report import combined

data = combined(REFERENCE, False)
for batch in [data, data["branches"]]:
    print(batch["sha"], batch["results"]["groups"]["primary"])
```

A replay requires the existing Paris household grid, line registry and historical inputs, plus network access for missing feeds. Use an unused directory. The second test is pinned to the bundled first forecast and its outcomes. The combined report rejects a different first forecast if upstream files have changed.

```sh
python3 -m citysim.shifts forecast --folder /tmp/route-study
python3 -m citysim.shifts score --folder /tmp/route-study
python3 -m citysim.shifts branches --folder /tmp/route-study
python3 -m citysim.shifts evaluate --folder /tmp/route-study
python3 -m citysim.shifts report --folder /tmp/route-study --blind
python3 -m unittest -q test_shifts
```

`report.html` and `report.csv` include outcomes. `predictions.html` and `predictions.csv` omit them. CSV changes are fractions and errors are percentage points. Check the missing field alongside eligibility when filtering.
