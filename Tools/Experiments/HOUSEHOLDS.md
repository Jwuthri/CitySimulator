# Household travel and Line 14 north

[Compare forecasts](http://127.0.0.1:8765/tours) · [Inspect households](http://127.0.0.1:8765/tours#families) · [Offline results](../../Build/Research/idfm/tours/study/report.html) · [Station CSV](../../Build/Research/idfm/tours/study/report.csv)

**Keep the regional model as the default.** The household model represents more constraints on a resident's day. Its opening-week station forecasts had 11.63 percentage points more weighted absolute error than the [previous activity model](ACTIVITY.md). In March the gap was 10.36 points.

| Held-out period | Observed entries per weekday | Regional error | Previous activity error | Household error |
| --- | ---: | ---: | ---: | ---: |
| 15–18 December 2020 | 12,315 | 54.42% | 56.51% | 68.15% |
| Nine Tuesdays to Thursdays from 2–18 March 2021 | 15,125 | 24.33% | 27.01% | 37.37% |

## Study design

The [first northern extension of Line 14](https://www.iledefrance-mobilites.fr/actualites/ouverture-prolongement-nord-ligne-metro-14) ran from Saint-Lazare to Mairie de Saint-Ouen. It predates the 2024 projects from the [earlier benchmark](BENCHMARK.md). Porte de Clichy opened on 28 January 2021. The three simulated networks omit this extension, skip that stop on the extended line, or serve all four stops. All three exclude the subsequent Métro 4 and 12 extensions.

The primary test covers Pont Cardinet and Saint-Ouen, two newly served Métro station areas, during the first four full weekdays. The second window uses the same stations and project. Mairie de Saint-Ouen and Porte de Clichy already served Line 13. The report evaluates total Métro entries there separately. At shared stations the forecast adds the modeled change to 2019 entries. All scores divide the sum of absolute station errors by the sum of observed station means. The 80% ranges use leave-one-station-out log errors at established Métro gates. They omit the uncertainty from the pandemic and the reconstruction of service.

The same 532 training stations, November 2019 ticket labels, regional predictors, agent assumptions and uptake factors are used in each model. The regional baseline uses land use and supply. The activity baseline adds the earlier diary-based rail exposures. The new model uses exposures from household schedules and realized simulated rail choices. Each variant fits its own regularized regression.

The [forecast file](citysim/tours/reference/forecast.json) records both windows, the primary score, model estimates and hashes of inputs and code. Its [digest](citysim/tours/reference/forecast.sha256) was recorded before accessing the test counts. The [observations](citysim/tours/reference/outcomes.json) contain the station labels, daily values and resulting metrics. A repeat run reproduced the forecast digest, the synthetic population and the results. A checksum checks integrity relative to the recorded run. It cannot independently establish the time the run occurred.

Both [IDFM test archives](https://www.data.gouv.fr/datasets/historique-des-donnees-de-validation-sur-le-reseau-ferre-2015-2025) list Métro code 1229, CLICHY ST-OUEN, under the Porte de Clichy area 71545. The score reader maps that exact label and code to Saint-Ouen, 72126. The second-half 2022 and 2023 profiles confirm the corrected identity. Code 689 stays at Porte de Clichy. Only operator 100 and network 110 count. This correction affected record matching after the lock. It did not change any forecast.

The December and March control groups had 51.6% and 49.0% fewer entries than the 2019 training period at 255 other Métro stations. This context was calculated after the lock and never used to scale predictions. The difference combines pandemic conditions, seasonality and other changes. The data cannot identify which factor caused the forecast miss. Neither period is an independent replication on another project.

## Resident decisions

* The same 550,514 weighted residents as the [activity experiment](ACTIVITY.md) represent roughly 11.01 million people aged six and up. The [2019 EMP survey](https://www.statistiques.developpement-durable.gouv.fr/resultats-detailles-de-lenquete-mobilite-des-personnes-de-2019?dossier=1345&rubrique=60) supplies weekday diaries, the distribution of adults per household and access to cars or light vehicles by residential ring and family composition. The simulator caps vehicle availability at two. Household links are synthetic.
* The model pairs adults within [200 m home cells](https://www.insee.fr/fr/statistiques/7655475), then matches children to local adults. A morning escort requires compatible departure times, destinations and a common home area. On this run 21,867 pairs shared a trip to school. Another 181 children could not be linked to a nearby adult. A car reservation spans a whole excursion, from departure to return home. The simulator checks conflicts again after delays.
* Regular jobs retain their municipality drawn from [2019 home–work flows](https://www.insee.fr/fr/statistiques/6456056). Candidate destinations use [2021 facilities](https://www.data.gouv.fr/datasets/equipements-geolocalises-commerce-services-sante-en-2021), age-appropriate school groups and residential points. Site choice balances time, survey distance, mode preference and the next stop. Regular job and education anchors stay fixed between branches. Shopping, care, errands, leisure, meals and visits can move.
* The [November 2023 timetable](https://transport-data-gouv-fr-resource-history-prod.cellar-c2.services.clever-cloud.com/80921/80921.20231117.120938.827618.zip) supplies rail service. The model considers nearby entry and exit gates, access, scheduled service by hour, transfers, and optional gate delays. It assigns a modeled rail trip to a departure gate. The separate station regression translates these exposures into forecasts. Raw simulation boardings and predicted validations have different meanings.
* Driving uses a later [OpenStreetMap regional extract](https://download.geofabrik.de/europe/france/ile-de-france.html), road lengths, speeds, signals and lane allowances. Simulated vehicle-km generate half-hour delays in 2 km cells. These are approximate corridor costs. Two feedback rounds update site, mode and timing decisions. Each departure can shift by 20 minutes either way, with additional delay propagation and replanning for overnight spill. Detailed vehicle queues and exact walking routes are outside this experiment.
* Recomputed trip durations removed the previous 7.2% rate of walks requiring more than 10 km/h straight-line speed. This is an internal feasibility check. Only station-level validations were tested against observations.

## Run the experiment

Use Python 3.11 or later, the [passenger dependencies](requirements-passengers.txt) and `bsdtar` with 7-Zip support. The local workspace already has the schedule, street network and source archives. A new street download may differ from the recorded map. Check the input hashes when reproducing the study.

```sh
export PYTHONPATH="$PWD/Tools/Experiments"
base=Build/Research/idfm
source "$base/venv/bin/activate"

python3 -m citysim.tours family 151680
python3 -m citysim.tours report --blind

# Use a fresh folder. Scoring is a separate step.
run="$base/tours/replica"
python3 -m citysim.tours forecast --folder "$run" --seed 4512022 --weight 20
python3 -m citysim.tours score --folder "$run"
python3 -m citysim.gtfs serve --port 8765
```

The viewer uses `Build/Research/idfm/tours/study`. The bundled reference supports offline examples. Arbitrary resident lookup requires the local `households.npz`. The file includes member links, car assignments, purposes, destinations and times for the three network states. Use `GET /tours-person?id=151680` for a household. Resident IDs refer to synthetic travelers in the selected run.

## Run counterfactuals in Python

```python
from citysim.tours.experiment import Experiment

experiment = Experiment.build(weight=100)
before = experiment.branch("train")
project = experiment.branch("spring")
congestion = experiment.branch("spring", traffic=2)
delay = experiment.branch("spring", delays=[("M72126", 6, 10, 25)])
print(before.compare(project))
print(project.compare(congestion))
print(project.boardings["M72126"], delay.boardings["M72126"])
```

`train` is the pre-extension state. `opening` skips Porte de Clichy. `spring` serves it. Every branch starts from the same household plans. `traffic` scales vehicle load and keeps population weights and service unchanged. Each delay specifies the boarding gate, first hour, exclusive last hour and penalty in minutes. The comparison counts simulated legs with new destinations, modes or departure times. Counts can overlap. The minutes field is the weighted change in average journey duration. Branches do not overwrite the locked results. Any future tuning on these windows is a development experiment.
