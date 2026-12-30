# Paris region reconstruction and extension tests

[City history](http://127.0.0.1:8765/years) · [Annual snapshots](http://127.0.0.1:8765/years#city) · [Confidence](http://127.0.0.1:8765/years#bands) · [All cases and gate checks](../../Build/Research/idfm/years/study/report.csv)

## Conclusions

22 independently identifiable ticket groups had sufficient data. The forecast beat a zero-impact assumption in 12. Mean absolute error fell from 37.55 to 30.11 percentage points. Dropping renumberings reduced the advantage to 1.20 points. In the 13 separate nearby rail checks, mean error rose from 8.29 to 11.15 points. Do not use these numbers as proof of readiness for investment decisions.

| Extension | November comparison | Predicted impact | Raw growth | Estimated impact relative to peers |
|---|---|---:|---:|---:|
| [T6 to Viroflay](https://www.iledefrance-mobilites.fr/actualites/inauguration-de-la-section-souterraine-du-tram-6-le-11062016) | 2015 → 2016 | +5.1% | +47.4% | +22.5% |
| [T3b to Porte d’Asnières](https://www.iledefrance-mobilites.fr/actualites/t3b-prolongement-porte-chapelle-porte-asnieres) | 2017 → 2019 | +33.6% | +151.5% | +62.6% |
| [T1 to Asnières – Quatre Routes](https://www.ratp.fr/prolongement-tramway-t1) | 2018 → 2019 | +3.4% | +2.6% | −4.8% |

The T3b study here covers the 2018 extension. [Work and travel](WORKLIFE.md) studied the 2024 extension of the same line. The 2018 evaluation uses 2017 as its baseline to avoid an opening partway through November 2018. The T1 window was just after opening. The differences include changes in validation rates, construction, transfers and other services. A negative relative estimate can coincide with rising counts.

## Annual data

- [INSEE municipal population](https://www.insee.fr/fr/statistiques/2522602) and [housing history](https://www.insee.fr/fr/statistiques/9003931) cover the eight departments, with Paris by arrondissement. The 2024 population is interpolated between 2023 and 2025. Housing is interpolated between the 2012, 2017 and 2023 anchors, then held flat. Merged areas can leave empty codes. Use department totals when local boundaries change.
- [Urssaf](https://open.urssaf.fr/explore/dataset/etablissements-et-effectifs-salaries-au-niveau-commune-x-ape-last/information/) supplies annual private employees and establishments. Public employment and individual business histories are outside this dataset.
- [IDFM surface validations](https://data.iledefrance-mobilites.fr/explore/dataset/histo-validations-reseau-surface/information/) provide a November proxy for annual activity. Count only reporting groups. For growth use groups present in both periods with at least 50 baseline validations per weekday. Coverage and ticketing practices change.
- [National timetable archive](https://transport.data.gouv.fr/datasets/reseau-urbain-et-interurbain-dile-de-france-mobilites) supplies representative Tuesdays in November 2023–25. Older trams use the 2023 alignment with the extension removed, holding frequency fixed. The [line registry](https://data.iledefrance-mobilites.fr/explore/dataset/referentiel-des-lignes/information/) links timetable identifiers to ticket groups. Later geography, releases and revisions make this a retrospective evaluation.

## Forecast and evaluation

This is an aggregate extension model in the Python experiment suite. It uses the simulator’s population grid and timetable engine. It does not replay every household or all historical street traffic. The 2019 grid allocates local totals to 200 m cells, including for earlier years. The forecast uses baseline population, jobs and establishments. For 2024 it keeps 2023 population to avoid using the 2025 anchor. Housing is available as context. Historical alignments and employment within each municipality are approximations.

1. Find bus services with the same line ID across timetables. Compare patterns near the 80th percentile of scheduled trip length by stop count. Require at least 16 runs, at least 78% retained stops within 210 m, a longer pattern, and a terminal at least 450 m away. Exclude earlier Line 11 comparisons. The 27 candidates may include temporary routes, branch changes or substituted services. Three share a ticket group and five lack adequate coverage. Keep their rows visible.
2. Compute the added fraction of weighted demand inside linearly decaying catchments at 650 m for buses and 950 m for trams. Existing coverage is counted once. Demand weights include one unit per person or private job and three per establishment. Predicted proportional change equals `(1 + added fraction)^0.55 × (new runs / old runs)^0.30 − 1`. These elasticities are assumptions. The model holds background demand flat for its absolute forecast.
3. Before scoring, save predictions, controls and source hashes. The comparison uses the mean of five weekday means over 13–30 November, at least two observations per weekday and 80% of dates overall. Suppressed values contribute 2.5. The scorer verifies the lock before collecting target outcomes.
4. For buses select up to 12 peers with similar demand, location and prior growth where available, screening for timetable stability. Trams use five legacy tram groups. Multiply baseline counts by median peer growth to estimate the counterfactual. Divide observed counts by that estimate and subtract one. At least four peers must report. This assumes similar underlying trends and limited spillovers, neither of which can be guaranteed. The primary error is the mean absolute difference from this relative estimate. The CSV uses fractions. WAPE on absolute forecast counts is a separate metric.
5. Test nearby [rail gates](https://data.iledefrance-mobilites.fr/explore/dataset/histo-validations-reseau-ferre/information/) separately. Assume 20% of changed demand reaches the nearest gate with a linear reduction to zero at 650 m. Match gates outside 1.8 km. The gate tests measure local validation changes. They cannot identify individual transfers.
6. Estimate nominal 80% bands from the 80th percentile of absolute deviations of earlier placebo growth ratios from their median, with at least 20 peers. These covered 13 of 21 eligible forecasts. A separate chronological diagnostic uses the 13 earlier project errors to set a common ±35.46 point margin and covers only five of nine 2025 cases. This diagnostic was devised after scoring. It leaves the original predictions untouched. These samples share dates and networks, so errors are correlated.

## Python use

From `Tools/Experiments`, use the existing project environment. The reference is readable offline. A fresh run requires downloads, including the underlying household grid, and can change when providers revise a source. Preserve the existing reference for comparison.

```sh
python3 -m citysim.years forecast --folder /tmp/years-trial
python3 -m citysim.years score --folder /tmp/years-trial
python3 -m citysim.years report --folder /tmp/years-trial --blind
python3 -m unittest -q test_years
```

```python
import json
from citysim.years import REFERENCE
from citysim.years.score import study

data = study(REFERENCE)
print(data["results"]["groups"]["primary"])
print(data["run"]["years"]["2023"]["93"])
cities = json.loads((REFERENCE / "municipalities.json").read_bytes())
# Residents, dwellings, private jobs, establishments
print(cities["stocks"]["2023"]["75117"])
```

Previously unused evaluation periods are now development data. Keep any future validation separate.

