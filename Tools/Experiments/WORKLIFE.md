# Work, household budgets and tram travel

[Forecast accuracy](http://127.0.0.1:8765/worklife) · [Input vintages](http://127.0.0.1:8765/worklife#inputs) · [2026 scenarios](http://127.0.0.1:8765/worklife#today) · [Weekday results](../../Build/Research/idfm/worklife/study/report.csv)

## An unseen extension

The [T3b extension to Porte Dauphine](https://www.ratp.fr/prolongement-tramway-t3b) opened on 5 April 2024. We forecast weekday validations on the **whole line** before reading T3b outcomes for November 2025 and November 2024. Both years use the same forecast. The second year checks sensitivity to the evaluation period on the same project.

| Cumulative version | Validations per weekday | Nov 2025 error | Nov 2024 error |
|---|---:|---:|---:|
| Hold 2023 fixed | 111,765 | 24.19% | 18.38% |
| Previous economic assumptions | 134,793 | 8.57% | 2.27% |
| Add regional spending | 134,781 | 8.58% | 2.28% |
| Update workplaces | 138,022 | 6.38% | 2.76% |
| Add remote work | 137,790 | 6.54% | 2.76% |
| Add local income change | 137,756 | 6.56% | 2.76% |

The primary 2025 comparison improved by **2.01 percentage points**, a 23.45% relative reduction in error. The full model still fell 9,672 validations short of 147,428. It predicted 23.25% growth from 2023 and measured growth was 31.91%. The earlier 2024 check had 136,936 observed validations. The full model had a smaller overall bias that year, but larger weekday errors. Workplace allocation made the biggest difference. The sequence matters, and using these results to select a version makes T3b a development case for future work.

The comparator ports the existing [Access](ACCESS.md) budget and economic choice assumptions to a shared T3b router with the same pre-extension [household plans](HOUSEHOLDS.md). The prior station regression targets rail gates, which have different ticket data. Its T11 score cannot be compared directly with these line-wide results. This study does not change any production default.

## Data available at each stage

| Input | Historical test | Contemporary scenarios |
|---|---|---|
| Spending | [Paris area 2022 basket](https://www.insee.fr/fr/statistiques/7649921) adjusted with 2023 national accounts | Same basket updated with [2025 national spending by purpose](https://www.insee.fr/fr/statistiques/8988813) |
| Workplaces | [2021 INSEE commuter flows](https://www.insee.fr/fr/statistiques/8201899) with local employment changes through 2023 | [2023 flows](https://www.insee.fr/fr/statistiques/8998300) and [2025 Urssaf private jobs by commune](https://open.urssaf.fr/explore/dataset/etablissements-et-effectifs-salaries-au-niveau-commune-x-ape-last/information/) |
| Remote work | 34% regular in 2022, assumed two days, assumed sector differences | [2024 INSEE survey](https://www.insee.fr/fr/statistiques/8739400) published in 2026, 32% regular and 1.98 days on average with three or more capped at three |
| Income | [2021 Filosofi](https://www.insee.fr/fr/statistiques/7756729) with payroll through Q4 2023 | [2023 Filosofi](https://www.insee.fr/fr/statistiques/8984752) with [Urssaf payroll](https://open.urssaf.fr/explore/dataset/effectifs-salaries-et-masse-salariale-du-secteur-prive-par-departement-x-grand-s/information/) through Q3 2026 |

These are observation years. Some publications, census estimates and revisions came later. This is a retrospective test using the observed project timetable. No historical archive of every release as it appeared in 2023 was available. The contemporary inputs are a mix of vintages and the timetable stays fixed. No 2026 validation count is assumed.

* **Spending.** The model moves five regional budget shares with changes in their national spending shares, retains a residual category, then normalizes. Housing, food and transport affect money available after essential costs. Eating out and leisure have separate spending adjustments. The discretionary elasticity of 0.55, the poverty adjustment and the use of national growth for local households are assumptions.
* **Work.** The 2023 matrix covers 120,918 pairs and approximately 5.65 million workers with both endpoints in the region. Commute weights blend 70% of private employment growth with 30% unchanged. Add 100 jobs before forming the ratio, bound it between 0.5 and 2, then sample within each origin and match longer commutes to farther sites. Actual addresses are unknown. Geocoded BPE facilities proxy for job locations. Other travel uses the earlier synthetic household panel of 550,514 residents aged six and up. The population and diary mix are held fixed. The model adjusts travel duration after moving a workplace and preserves the departure schedule.
* **Remote days.** Department sector weights use [Urssaf industry composition](https://open.urssaf.fr/explore/dataset/nombre-etab-effectifs-salaries-et-masse-salariale-secteur-prive-dep-x-na17i/information/). Scale to the regional average among represented workers. The schedule assumes more remote work on Mondays and Fridays. A work outing from home to home is reweighted as a unit, including linked errands. Independent outings remain possible. This approach estimates averages and cannot identify individual remote workers.
* **Income.** Use the local median annual living standard per consumption unit and poverty rate, with a department fallback for suppressed values. Average the workers’ payroll changes at the household level. Use the residential department for households without an observed work trip. Payroll per job over four quarters is a proxy that includes changes in sector mix. Adjust by French [HICP](https://ec.europa.eu/eurostat/databrowser/view/prc_hicp_minr/default/table?lang=en) from October of the income year to October 2023 or October 2026. Avoid direct growth ratios across the change in Filosofi methods. The model has no individual pay records.

## Measurement and limits

1. Use the IDFM schedules for 21 November 2023 and 18 June 2024, with 26 and 33 T3b stops respectively. Compare direct tram journeys and journeys connecting to the fixed 2023 rail network at one end. Wait estimates come from scheduled departures by hour and direction. The model approximates walk and feeder costs. Capacity feedback, changes to other lines, new housing, events and disruptions are outside the paired comparison.
2. For each variant, scale simulated 2023 validations to the observed weekday means. Carry the same factors into the extension forecast. Contemporary scenarios reuse the full model’s historical factors. Estimates for 5, 6 and 7 minute choice scales describe one sensitivity. They are insufficient for a calibrated prediction interval.
3. Seal the raw source hashes, code hashes, forecast, measurement dates and primary metric. The reference digest is `8ec35330397f2cf602c07fa1919e4c3f649121beb0401562c9bbb315bc84f410`. Hashes check consistency. They do not prove independence on their own.
4. Read [IDFM surface archives](https://data.iledefrance-mobilites.fr/explore/dataset/histo-validations-reseau-surface/information/) for T3b, group A01757. Normalize 2024 short dates and 2025 Excel line codes. Use 13–30 November, Monday to Friday. Suppressed counts contribute 2.5. Require two observations per weekday. All scheduled dates were present. For each year compute five weekday averages, then divide the sum of absolute prediction errors by the sum of those averages. This weights the five weekdays equally in the daily mean.
5. Validations include transfers. We cannot attribute growth to the extension alone or infer boardings at the seven new stops. Evidence from one tram extension cannot establish whether this improves predictions for other projects.

## Reproduce or branch

From `Tools/Experiments` with the project Python environment and dependencies active, run the commands below with a fresh folder. The initial forecast reuses the household study or prepares it when absent. This can require large network and survey downloads. Raw files are cached in `Build/Research/idfm`. Upstream agencies revise exports, so compare the manifest when refreshing. The bundled `citysim/worklife/reference` includes the sealed run, outcomes and current scenario summaries for immediate browsing.

```sh
python3 -m citysim.worklife forecast --folder /tmp/weekday-trial
python3 -m citysim.worklife score --folder /tmp/weekday-trial
python3 -m citysim.worklife latest --folder /tmp/weekday-trial
python3 -m citysim.worklife report --folder /tmp/weekday-trial --blind
python3 -m unittest -q test_worklife
```

Agents can inspect the saved run without rebuilding the population. To simulate new assumptions, initialize one lab per worker and reuse it for multiple branches. Changing workplace weights requires rerouting. The two most recent workplace allocations are cached. Changes to spending, incomes or remote work reuse those paths. Each call starts from the same baseline.

```python
from citysim.worklife import REFERENCE
from citysim.worklife.score import study
from citysim.worklife.lab import WorkLifeLab

saved = study(REFERENCE)
print(saved["outcomes"]["metrics"]["2025"]["gain"])

lab = WorkLifeLab()
baseline = lab.run()
branch = lab.run(
    jobs={"75117": 1.10},  # Increase the relative draw of jobs in Paris 17
    shares={"housing": 0.21},  # Other spending absorbs the difference
    regular=0.40, days=2.5, real_income=0.97,
)
print(branch["mean"] - baseline["mean"], branch["origin"])
```

