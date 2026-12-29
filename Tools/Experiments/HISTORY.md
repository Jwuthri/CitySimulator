# Historical travel demand and automatic calibration

[Control center](http://127.0.0.1:8765/history) · [Calibration](http://127.0.0.1:8765/history#fit) · [Offline comparison](../../Build/Research/idfm/history/study/report.html) · [Station CSV](../../Build/Research/idfm/history/study/report.csv)

## Result

The previous [household travel model](HOUSEHOLDS.md) had the lowest error on this pair. Keep the calibrated version experimental. The comparison does not change any simulator default.

| Test | Land use | Previous households | Historical inputs | Historical + calibrated | Change from households |
| --- | ---: | ---: | ---: | ---: | ---: |
| 2015 primary | 33.25% | 30.26% | 31.66% | 34.89% | +4.63 pp |
| 2016 repeat | 36.41% | 33.56% | 34.89% | 37.96% | +4.41 pp |

The metric is weighted absolute percentage error (WAPE). Lower is better. The last column uses unrounded errors. Each value below is the station's traffic per 100,000 entries at older Métro stations with matching coverage.

| Year | Extension | Previous | Historical | Calibrated | Observed |
| --- | --- | ---: | ---: | ---: | ---: |
| 2015 | Line 12 · Front Populaire | 143.5 | 142.3 | 156.4 | 210.7 |
| 2015 | Line 4 · Mairie de Montrouge | 327.4 | 319.1 | 283.3 | 464.6 |
| 2016 | Line 12 · Front Populaire | 143.7 | 142.4 | 156.5 | 214.0 |
| 2016 | Line 4 · Mairie de Montrouge | 327.7 | 319.4 | 283.6 | 495.4 |

Both models underestimated both stations. In 2015 calibration and reconstruction together reduced the miss at Front Populaire by 12.8 entries per 100,000 and increased the miss at Mairie de Montrouge by 44.0. The larger error at the busier terminal outweighed the gain. The data alone cannot identify a cause. A useful next test would separate demand arriving by feeder bus from local walk-up demand.

## Historical inputs

- [INSEE 2010 population grid](https://www.insee.fr/fr/statistiques/2520034?sommaire=6215765). Read the population field in the national 200 m DBF. The 2010 cells have no commune code. The closest 2019 Île-de-France cell within 600 m supplies the commune, with 3,963 non-exact assignments among 73,489 cells. This approximates the region boundary. Age fractions come from the 2019 commune. Scale the four age groups to survey totals for Paris, inner suburbs and outer suburbs.
- [INSEE 2011 home–work flows](https://www.insee.fr/fr/statistiques/2022113). Restrict both endpoints to the eight departments and sample job communes from 128,842 weighted pairs. The table has no travel mode. Scale the survey's regional transit propensities to the overall home–work transit share. As in the previous model, employment density inside a commune uses both area and population.
- [OMNIL EGT 2010](https://www.omnil.fr/medias/omnil/4aea1404-a1f1-444c-9a65-2215e725e506_-4.pdf) pages 2, 3 and 14. The numerical controls live in `history/demand.py`. They cover 10.474 million residents aged 6+, household car ownership (0, 1, 2+) and weekday trips by residence and mode. The motor group includes two-wheelers and other motorized travel. Published totals are rounded. Match vehicle proportions by household before trip scheduling, preserving the prior ordering and breaking ties with the seed.
- [RATP 2011 station entries](https://www.data.gouv.fr/datasets/ratp-trafic-annuel-entrant-par-station-2011-idf) via [Data Publica's pinned map](https://github.com/datapublica/ratp-trafic-map/tree/1fb25932d561d9a8363d62f2225ea3aada64ab33). Assign rows to station areas one to one using line compatibility and minimum total geographic distance. The 300 Métro stations all match within 250 m. Exclude the funicular.

The 523,706 representative residents use later survey diaries, amenities, road geometry and service patterns as proxies. The [household model](HOUSEHOLDS.md) describes these ingredients. The modern timetable is cut back to remove the later Métro 4, 12 and 14 extensions. The two new terminals exist only in the extended branch. Feeder services and other lines are approximate. Neither network is a full archived timetable. This retrospective test withholds the two outcome years, but some later inputs can reflect changes caused by the extensions.

## Calibration

The historical sample has 290,789 synthetic households. Schedule the same household plans with and without the extensions. The model fits on the pre-extension weekday only.

1. Within each region, use bounded exponential reweighting of household trips per member. A numerical least-squares solver finds four coefficients to match the weekday mode totals, preserving each region's resident mass. Every member of a household receives the same multiplier. The survey targets are inputs, so matching them cannot establish prediction quality. This adjustment changes aggregation after scheduling. Traffic feedback uses the original simulation weights.
2. For each rail leg, form three possible boarding gates and three arrival gates. Exclude infeasible connections. Compare the fastest feasible route with 27 combinations of access and waiting penalties and choice dispersion. Assign one weighted boarding per rail trip. The procedure selects the lowest root mean square log error over five geographic sectors of older stations, each withheld in turn from the demand regressions.
3. The deterministic fastest route won. The fitted mode weights still changed the boarding exposures. Regional predictors plus boarding exposures feed the same three log-demand regressions in each household variant. Refit on all 300 older gates, average the three forecasts, and reuse the same fitted behavior and weights after opening. The land-use comparator omits journey exposure.
4. Estimate 80% bands from the 80th percentile of absolute log residuals across geographic folds. Choosing the gate rule on these folds can make the bands optimistic. Both targets fell inside the calibrated ranges in 2015 and one did in 2016. Two stations cannot verify nominal coverage.

## Holdout protocol

[Line 12](https://www.ratp.fr/decouvrir/patrimoine/histoire-metro-ligne-12) reached Front Populaire in December 2012 and [Line 4](https://www.ratp.fr/decouvrir/patrimoine/histoire-metro-ligne-4) reached Mairie de Montrouge in March 2013. These earlier extensions differ from the stations used in the 2022 study. The first test year is 2015, the earliest available in the [IDFM rail validation archive](https://data.iledefrance-mobilites.fr/explore/dataset/histo-validations-reseau-ferre/information/). The 2016 repeat uses the same stations and frozen mature demand. Both years are outside the pandemic. The exercise estimates traffic at new stations. It cannot isolate net new ridership or travel time saved.

The training process has an explicit input list and never loads outcome archives. Before retrieval of 2015 or 2016 ticket records, the model, seed, protocols, source hashes, 2011 controls and annual-equivalent predictions were sealed as `b6ad46894364a197a63ad2c1ba8fe9ccc82c64fb2b66327d0d6a71c3ed57ca48`. The [reference](citysim/history/reference/) includes the forecast, digest and separate scored observations. Checksums detect changes. Future use of these results to tune the model makes these years development data.

RATP entries and IDFM validations have different ticket coverage. For each year, retain only Métro records (100/110), use 2.5 for suppressed counts below five, and average each station over its reporting days. Require 90% of the year's reporting dates at each station and at least 240 comparable controls. Each forecast is divided by those older stations' 2011 entries and each observation by those same stations' current daily validations. Multiply by 100,000 and divide the sum of absolute station errors by the sum of observed shares. This reduces network-wide coverage differences but leaves local ticket mix and differential growth as possible biases.

During scoring the area-only join assigned Buzenval to Avron. Fourteen control identities were resolved by operator stop code and label across both years. The final panels contain 294 and 295 controls. As a sensitivity check, dropping all fourteen leaves 280 and 281 controls and raises error versus households by 4.64 and 4.42 percentage points respectively. No training, parameter, target or prediction changed during reconciliation.

## Reproduce

Use the regional Python environment with the [experiment dependencies](requirements-passengers.txt) and `bsdtar`. The inputs are cached under `Build/Research/idfm`. The forecast command requires a new directory. Scoring checks the digest before reading any outcomes.

```sh
export PYTHONPATH="$PWD/Tools/Experiments"
base=Build/Research/idfm
source "$base/venv/bin/activate"
run="$base/history/replica"
python3 -m citysim.history forecast --folder "$run" --seed 4512022 --weight 20
python3 -m citysim.history score --folder "$run"
python3 -m citysim.history report --folder "$run" --blind
python3 -m citysim.gtfs serve --port 8765
```

`predictions.html` and `predictions.csv` contain only frozen predictions. The scored reports add observations and errors. The control center uses `history/study` when present, otherwise the bundled reference.

## Run an agent scenario

```python
from citysim.history.experiment import Experiment

experiment = Experiment.build(weight=100)
before = experiment.branch("train")
extended = experiment.branch("after")
delayed = experiment.branch("after", delays=[("M70586", 7, 10, 10)])
print(before.compare(extended))
print(extended.compare(delayed))
print(extended.boardings["M70586"], delayed.boardings["M70586"])
```

This API reconstructs the population, fits the regional weights once, and reuses the locked gate parameters without reading outcomes. Delay arguments are gate, first hour, exclusive last hour and minutes. `traffic` scales road load. Branch boardings are weighted simulated weekday rail legs. The annual demand regression and the matched-control share are separate benchmark outputs. Scenario changes never rewrite the locked study.
