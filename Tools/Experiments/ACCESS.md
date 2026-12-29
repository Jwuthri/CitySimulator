# Station access, induced travel and living costs

[Accuracy](http://127.0.0.1:8765/access) · [Station access](http://127.0.0.1:8765/access#access) · [Economic scenarios](http://127.0.0.1:8765/access#economy) · [Station CSV](../../Build/Research/idfm/access/study/report.csv) · [Economic CSV](../../Build/Research/idfm/access/study/economy.csv)

## What improved

The locked November 2018 T11 test showed **11.12 percentage points less error** with all features. Most of the gain came from changing station access and the associated mode choice. Adding economic conditions increased this test's error by 0.95 points compared with the transport changes alone. The Line 8 check went in the opposite direction from T11. These results are too uncertain to promote any variant to the default.

| Cumulative model | T11 November 2018 | T11 November 2017 | Line 8 November 2018 |
| --- | ---: | ---: | ---: |
| Household benchmark | 81.05% | 375.19% | 24.03% |
| Add street catchments and round-trip choice | 70.58% | 355.81% | 32.57% |
| Add feeder buses | 69.28% | 337.42% | 28.99% |
| Add induced demand | 68.98% | 348.36% | 28.52% |
| Add household economic response | 69.94% | 338.81% | 28.47% |

The metric is weighted absolute percentage error (WAPE). Sum the absolute errors at individual stations and divide by the sum of the observed daily means. It can exceed 100%. Steps include refitting the same station regressions with each new set of exposures. The differences reflect that ordering and cannot establish separate causal effects.

| T11 station | Previous | Full | Recorded daily mean |
| --- | ---: | ---: | ---: |
| Villetaneuse Université | 3,094 | 3,097 | 4,310 |
| Stains La Cerisaie | 4,017 | 3,434 | 1,920 |
| Dugny La Courneuve | 2,402 | 2,255 | 368 |

**The totals hide substantial station errors.** All four 2018 gate series cover nine selected dates. At Dugny the first three dates had 895–966 recorded validations. The other six had 46–108. Counts alone cannot distinguish ticket equipment problems from changes in service or travel. Every day stays in the primary score. The daily counts and the post-score sensitivity check are under the station charts. On all 78 common Tuesdays through Thursdays in the second half of 2018, the baseline and full errors were 102.52% and 87.01%. Those dates include vacation periods.

## Study design

[IDFM's T11 opening](https://www.iledefrance-mobilites.fr/en/actualites/inauguration-de-la-nouvelle-ligne-tram-11-express) expanded rail service across the northern suburbs in 2017. This was the first section of a new tram-train line. The primary holdout covers the three new rail gates. The four established interchange areas are excluded from scoring. November 2018 checks demand in the first full calendar year. November 2017 checks the same mature forecasts a few months after opening. No adoption factor is fitted. The [Métro 8 extension](https://www.ratp.fr/decouvrir/patrimoine/histoire-metro-ligne-8) check masks Pointe du Lac in this fit. It was already present in 2016, and previous studies used it as a control. It is a separate spatial check with its own simulated no-extension branch.

All models use 299 Métro and 200 suburban rail stations from the 2016 panel. The comparison reruns the [household model](HOUSEHOLDS.md) with the same reconstructed population, training gates and networks as the new variants. Previous studies used different targets and years. All use three demand regressions on service, land use and trip exposures. The 80% ranges use the 80th percentile of absolute log errors from five geographic folds by operator family. They omit uncertainty from retrofitting later timetables, market conditions and ticket coverage. Two of the three T11 observations were inside the full model's ranges in 2018. A sample this small cannot establish accuracy of the bands.

The forecast digest was `fc8e08582edc64e3d5a63f66f98a5ec0535a6cbed14dc1a36487907bb5805b73` before opening either [2017 or 2018 validation archive](https://data.iledefrance-mobilites.fr/explore/dataset/histo-validations-reseau-ferre/information/). The forecast uses October 2016 economic levels and November 2016 station labels. Count Tuesdays, Wednesdays and Thursdays from 13–30 November. A gate needs at least 75% coverage. Use 2.5 for suppressed counts under five. The scorer verifies the lock and rejects overlapping controls. The archived [reference](citysim/access/reference/) includes forecasts, scores, the later sensitivity check and separate economic scenarios. Any further tuning against these stations is development work.

## Behavior and supply

- [INSEE Filosofi 2015](https://www.insee.fr/fr/statistiques/4176290?sommaire=4176305) supplies population, age, living standards, poverty and owner occupancy in 73,040 populated 200 m cells. [INSEE 2016 commute flows](https://www.insee.fr/fr/statistiques/4171554) supply 122,805 home–job pairs. The sample contains 532,023 residents aged six or older representing 10.64 million people. The model uses later travel diaries and facilities as proxies. The 2023 timetable omits later extensions on lines 4, 12 and 14. Other feeder service changes after opening can remain. This is a retrospective reconstruction.
- The new assignment covers non-escort, two-leg adult home tours. Existing rules continue for other plans. Seven nearby station candidates and four destination candidates are searched. Walking and cycling follow shortest lengths on the simulator's [OpenStreetMap](https://www.openstreetmap.org/copyright) road graph, excluding motorways, trunks and busways. The graph omits some pedestrian or bicycle links. The model uses maximum access distances of 1.9 km walking, 5 km cycling and 8 km driving. Observed bicycle riders and a deterministic 30% subset are eligible. Driving uses directed streets, a reserved car and a parking limit. [IDFM park-and-ride data](https://data.iledefrance-mobilites.fr/explore/dataset/parking_relais_idf/) provide 11,708 matched spaces across 34 gates in use by October 2016. Each assigned car consumes one weighted space for the day.
- Feeder search uses 32,887 bus stops. Match each alighting stop to the nearest gate within 300 m. Search the three closest home stops within 480 m and a bounded set of upcoming scheduled connections, with a maximum wait of 20 minutes, 18 links and 30 minutes on board. Check the reverse timetable for a ride home via the same station. The rail leg uses hourly supply and scheduled journey times. Bus capacity and disruption effects are outside this study.
- Trips shifting on and off rail are distinct from induced trips. The model tests one potential shopping or leisure outing for each eligible adult with a free 150-minute home interval. It compares probabilities of leaving home with and without the project, including the alternative mode and staying home. Only the positive increase contributes new paired trips. The 18-minute activity budget, seven-minute choice scale, 0.65 response coefficient and one-third cap are assumptions. The result is an expected count, with no individual draws of extra trips. Rerouted and additional trips do not feed back into congestion in this study.

## Economic data and scenarios

October 2026 was the latest common month available when this run was produced. The experiment holds residents, jobs and transport supply fixed so price effects can be inspected separately. It does not reconstruct the entire city in 2026.

- [Eurostat HICP](https://ec.europa.eu/eurostat/databrowser/product/page/PRC_HICP_MINR) supplies French all-items inflation and price levels for rent, food, domestic energy, petrol, diesel and rail. The [unemployment series](https://ec.europa.eu/eurostat/databrowser/view/une_rt_m/default/table?lang=en) is national and seasonally adjusted. [INSEE's gross monthly SMIC](https://www.insee.fr/fr/statistiques/serie/000879877) approximates wage growth. The pass inputs are [€73 in 2016](https://www.senat.fr/rap/l16-140-211/l16-140-2111.html) and [€90.80 in 2026](https://www.iledefrance-mobilites.fr/tarifs-titre-de-transport-en-commun-2026). The [CAC 40 series](https://finance.yahoo.com/quote/%5EFCHI/history/) uses monthly index closes. The two bundled snapshots include source URLs and download hashes. Later revisions of retrospective series are possible.
- Local average living standards per consumption unit are scaled from October 2015 using the wage index. The assumed housing share increases with renter and poverty rates. Food and energy shares also rise with poverty. General inflation deflates remaining income for the response of discretionary travel. The budget metric is nominal money remaining after these three expenses. It is a modeled estimate across simple tours, with no household-level tax or investment records.
- Commute volume varies with the employment share. A regular worker's fare uses half a monthly pass spread across 42 legs. Other rail fares use an indexed €1.90 proxy. A driven kilometre combines fuel and other costs. Price differences translate into generalized travel costs according to the estimated remaining income. The forecast baseline assumes zero direct equity exposure. A separate stress case assumes equity holdings equal to one year of income and a 3% spending response to cumulative gains or losses. The CAC 40 fall is compared with the same exposed population. These are illustrative assumptions.
- A 20% fuel price shock raises estimated daily simple rail tours by about 4,420 versus October 2026 conditions. Two extra points of unemployment reduce them by about 11,795. These figures are model sensitivities. They have no 2026 observed score.

## Run experiments

From the project root, use the existing regional Python environment, [passenger dependencies](requirements-passengers.txt) and `bsdtar`.

```sh
export PYTHONPATH="$PWD/Tools/Experiments"
base=Build/Research/idfm
source "$base/venv/bin/activate"
run="$base/access/replica"
python3 -m citysim.access forecast --folder "$run" --weight 20 --seed 4512022
python3 -m citysim.access score --folder "$run"
python3 -m citysim.access report --folder "$run" --blind
python3 -m citysim.gtfs serve --port 8765
```

Forecasting requires a new directory. It seals the forecast before creating the 2026 scenario results. The score command writes separate outcomes and the sensitivity check. The report command can regenerate the outcome-free HTML and CSV. The dashboard uses `access/study` or the bundled reference.

```python
from citysim.access.experiment import Experiment
from citysim.access.economy import BASE, panel

lab = Experiment.build(weight=100)
before, info = lab.branch("before", prices=2016)
after, current = lab.branch("after", prices=2026)
prices = panel(BASE / "economy2026.json")["values"]
stress = {**prices, "rent": prices["rent"] * 1.10}
changed, costs = lab.branch("after", prices=stress, exposure=0)
print(current["modes"], costs["modes"])
print(current["gates"]["S426083"])
```

The first return value holds expected boardings by station, purpose and hour. The second reports tour totals, new outings and feeder routes. To isolate infrastructure, keep prices fixed between states. To isolate the economy, keep the state fixed. Use `feed=False, induced=False` for street access only, or `induced=False` to retain buses without additional outings. The distinct ticket regression is used only by the forecast benchmark.

The refresh tool takes a completed month, a verified pass price, a source URL and an unused filename. It requires a value for every series in that month and a year earlier. Keep new snapshots separate and pass their values through the Python API.

```sh
python3 -m citysim.access.indicators 2026-10 90.80 \
  https://www.iledefrance-mobilites.fr/tarifs-titre-de-transport-en-commun-2026 \
  "$base/access/october-2026.json"
```
