# Paris rail forecast tests

[Live dashboard](http://127.0.0.1:8765/benchmark) · [Offline report](../../Build/Research/idfm/benchmark/study/report.html) · [Forecasts without outcomes](../../Build/Research/idfm/benchmark/study/predictions.html) · [All 126 station forecasts and scores](../../Build/Research/idfm/benchmark/study/report.csv)

**Keep the Line 11 adjustment experimental.** The regional model had 20.7% weighted absolute error before calibration and 28.1% after. Calibration reduced demand estimates too much for Line 14. This experiment does not change the default investment planner, street model, Unity city or original [Line 11 study](LINE11.md).

## What the experiment tested

The simulator estimated daily ticket validations at the station areas served by the [Line 14 extensions](https://www.iledefrance-mobilites.fr/actualites/prolongement-metro-14-saint-denis-pleyel-orly) and the [western RER E extension](https://www.iledefrance-mobilites.fr/actualites/rer-e-offre-complete-est-ouest). The sample uses every Tuesday, Wednesday and Thursday from November 13 through 30. There were nine days in 2023, eight in 2024 and seven in 2025. Every station-year counts once. The observations come from [Île-de-France Mobilités historical rail validations](https://www.data.gouv.fr/datasets/historique-des-donnees-de-validation-sur-le-reseau-ferre-2015-2025), under ODbL.

This is a retrospective test of demand conditional on scheduled supply. The two test projects opened in the same region and period as the training project. The model knows the scheduled network for each test year and the six new Line 11 stations' outcomes. It never uses observed Line 14 or RER E test-period counts for calibration. Existing 2023 gate counts are allowed. These comparisons cannot establish how many unique people rode a line, how many trips the extension caused or how much time it saved.

| Station areas | Calibrated daily taps | 80% prediction range | Observed | Total error | WAPE before | WAPE after |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Line 14, 2024 | 43,049 | 32,528–61,929 | 63,105 | −31.8% | 19.4% | 32.8% |
| Line 14, 2025 | 63,156 | 47,661–91,433 | 91,208 | −30.8% | 18.9% | 32.4% |
| RER E, 2024 | 50,059 | 41,057–61,774 | 43,693 | +14.6% | 17.4% | 14.6% |
| RER E, 2025 | 63,015 | 49,362–85,083 | 84,871 | −25.8% | 25.3% | 27.1% |

Weighted absolute percentage error (WAPE) divides the sum of absolute station misses by the sum of observed station means. Signed total errors allow misses to cancel. The calibrated model beat the 2023 comparison (39.5% WAPE) and lost to the unadjusted average of the three agents. Among the individually calibrated agents, walking access scored 26.6%, feeder access 28.8% and habit persistence 29.0%. These rankings describe this sample. Reusing these test scores to select a model makes the next evaluation on these same projects exploratory.

## Reading the dashboard

- Choose a forecast and an 80% or 95% range. Select a project and year. Select a station to see both ranges, the 2023 comparison where applicable and the source records by day. The blue bar represents the predicted range. The vertical line is the point estimate. The dot marks the observation.
- **Model scores** compares errors, interval coverage and width. **Calibration** shows the parameters, agent weights and the left-out Line 11 forecasts. **Evidence** provides the source URLs, dates, digest and downloadable data.
- The largest 2025 miss was La Défense. The model estimated 41,008 validations against 61,748 reported. The upper 95% limit was 58,626. Chevilly-Larue also exceeded its 95% upper limit. At Orly the model estimated 5,368 against 12,886, inside the wider range but above the 80% range.

## Measurement and corrections

The Line 14 sample includes Saint-Denis Pleyel and the southern extension. Villejuif–Gustave Roussy entered the timetable in the 2025 sample. New gates have no same-family 2023 baseline. Three areas include earlier services. Maison Blanche combines Métro gate records. Neuilly–Porte Maillot and La Défense combine SNCF network codes for the same area. RER A and Métro validations at La Défense are excluded. A change from 2023 at a shared station includes background changes and transfers between services.

The initial frozen protocol specified 100/110 for the Métro and 800 for SNCF. That matched 16 of 21 station-year cases. After locking predictions, the scorer matched the remaining five by exact operator, network, stop code and normalized station label. These are Orly (760/490909), Villejuif (761/490907) and Saint-Denis Pleyel (762/490775). The area code must also agree when provided. All 21 cases have complete sampled dates. A missing date leaves an unscored case and suppresses its project total. Counts reported below five are assigned 2.5.

The November 2024 sample for La Défense includes only SNCF code 854/394. In 2025 there is also 805/1230 for RER E. The absence of a separate code does not establish zero use. Both years use the published SNCF station-area sum.

| Sensitivity check | Cases | Before | Calibrated |
| --- | ---: | ---: | ---: |
| Original operator mapping | 16 | 19.9% | 26.8% |
| All identified stations | 21 | 20.7% | 28.1% |
| Excluding La Défense 2024 | 20 | 22.2% | 31.0% |
| New gates only | 15 | 21.1% | 34.4% |
| Shared station areas only | 6 | 20.4% | 23.2% |

## How training works

1. Compile [IDFM schedule archives](https://transport.data.gouv.fr/resources/80921) for 21 November 2023, 19 November 2024 and 18 November 2025. Use one reference Tuesday for each sample. The system models scheduled rail travel and transfers to five destination hubs, nearby feeder service, and competition between gates. The RER E timetable has 23 departures at Nanterre-la-Folie on the 2024 date and 206 in 2025.
2. Allocate residential and work exposure over 42,945 cells using the [INSEE 2019 population grid](https://www.insee.fr/fr/statistiques/7655475) and [2022 commuter records](https://www.insee.fr/fr/statistiques/8589904). Workplace weights blend population and equal cell shares within each municipality or arrondissement. At Orly an additional proxy scales 2023 CDG gate validations by the Orly/CDG ratio from [Groupe ADP's November 2023 figures](https://live.euronext.com/en/products/equities/company-news/2023-12-18-aeroports-paris-sa-november-2023-traffic-figures). This assumes similar airport ground access.
3. Reuse the original agents' walking, transfer, choice dispersion and adoption parameters. Fit regularized log demand on 523 established 2023 gate groups. At shared areas anchor the forecast to the measured 2023 level and model the increment. The simple comparison uses unchanged usage there and the family median at least 5 km from the center elsewhere.
4. Fit a scale, 2024 adoption adjustment and interchange factor for each agent to the 12 Line 11 observations. Hold out both years of one station at a time. Learn final agent weights using inverse mean squared log errors and refit the coefficients on all six stations. The Line 11 error was 39.2% before fitting, 18.0% in sample and 24.8% for the equally weighted left-out estimates. Feature choices used Line 11, so those figures describe model development. This is a new regional station-demand model. The original corridor-specific queue and traffic study remains separate.
5. Write both test projects, both years, comparators, intervals, protocol and source hashes into one [forecast](citysim/benchmark/reference/forecast.json). Verify its [digest](citysim/benchmark/reference/forecast.sha256) and target coverage before reading the test archives. The [matched observations](citysim/benchmark/reference/outcomes.json) reference the same digest. A second local forecast run reproduced the bytes exactly. The digest verifies file consistency without independently certifying when it was created.

## How much confidence to place in the ranges

For each forecast, the simulator generates 16,384 deterministic draws of multiplicative error. The calibrated agents use log residuals from the held-out Line 11 stations and leave-one-out 2023 errors. For a regular new Métro station, 25% of variance comes from 2023. That share rises to 70% for SNCF, airport and shared stations. The ensemble includes agent disagreement. Shared areas weight uncertainty by the forecast increment with a 0.15 log-scale floor. Orly has an additional 0.35 log-scale component. These are modeling assumptions. Within a project, 35% of log-error variance is shared. Total ranges use sums within each draw, while the displayed point total sums station estimates.

The 80% intervals covered **15/21** station means (71.4%) and the 95% intervals **19/21** (90.5%). Three of four project totals fell in the 80% ranges and all four in the 95% ranges. The interval score charges the width plus 2 divided by the excluded probability times the distance outside the interval. Lower is better. Two projects and two repeated samples cannot establish long-run coverage. These are provisional prediction ranges for November mean daily validations.

## Reproduce

Start [ParisTransit.command](ParisTransit.command) for the dashboard. It uses the bundled reference when no local `benchmark/study` exists. To recompute, use Python 3.11+, `bsdtar` with 7z support and the Paris lab environment. From the repository root, choose an unused output folder.

```sh
export PYTHONPATH="$PWD/Tools/Experiments"
source Build/Research/idfm/venv/bin/activate
python3 -m pip install -r Tools/Experiments/requirements-passengers.txt
study="$PWD/Build/Research/idfm/benchmark/replay"
python3 -m citysim.benchmark.forecast --folder "$study"
python3 -m citysim.benchmark.report --folder "$study" --blind
python3 -m citysim.benchmark.score --folder "$study"
python3 -m citysim.benchmark.report --folder "$study"
python3 -m unittest discover -s Tools/Experiments -p test_benchmark.py
```

The forecast step downloads missing schedules, census data and the 2023 validation archive. Training uses the bundled Line 11 reference. Only the scorer opens the held-out rail counts. The blind HTML and CSV contain predictions and training evidence only. The scored HTML and CSV include the matched results. The Python functions `forecast.run(folder)`, `score.score(folder)` and `report.export(folder, blind=True)` accept `pathlib.Path` arguments.
