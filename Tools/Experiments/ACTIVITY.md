# Activity lab for Paris and its suburbs

[Explore the weekday](http://127.0.0.1:8765/activity) · [Compare the two extensions](http://127.0.0.1:8765/activity#test) · [Station CSV](../../Build/Research/idfm/activity/study/report.csv) · [Offline report](../../Build/Research/idfm/activity/study/report.html)

**Keep the current regional forecast as the default.** The activity model improved daily station error by 0.19 percentage points. Removing either Bagneux or Aimé Césaire changes which model wins. A small change across four stations gives little evidence about the next project.

## The held-out result

We locked both models together before downloading the 2022 [Île-de-France Mobilités rail validations](https://www.data.gouv.fr/datasets/historique-des-donnees-de-validation-sur-le-reseau-ferre-2015-2025). The [forecast](citysim/activity/reference/forecast.json) records the training inputs, file hashes, dates, predictions and scoring definitions. The [outcomes](citysim/activity/reference/outcomes.json) preserve daily values, source station codes, hourly profiles and the forecast digest. The digest detects changes relative to the saved record. It does not independently certify time of creation.

| New station | Current | Activity | Observed entries per weekday |
| --- | ---: | ---: | ---: |
| 4 · Barbara | 6,257 | 6,411 | 5,807 |
| 4 · Bagneux – Lucie Aubrac | 6,240 | 5,921 | 2,903 |
| 12 · Aimé Césaire | 5,299 | 5,080 | 3,420 |
| 12 · Mairie d’Aubervilliers | 6,454 | 6,107 | 7,662 |
| **Total** | **24,250** | **23,520** | **19,792** |

Daily error sums the absolute errors across station means and divides by the observed total. The comparison uses eight Tuesdays through Thursdays from 15 to 30 November 2022. Exclude incomplete gates, keep Métro operator 100 and network 110 separate from RER records, and assign 2.5 to suppressed counts below five.

| Measure | Current | Activity |
| --- | ---: | ---: |
| Line 4 daily error | 43.47% | 41.59% |
| Line 12 daily error | 27.86% | 29.00% |
| Combined daily error | 34.73% | 34.54% |
| Average absolute error per station | 1,718 | 1,709 |
| Hourly share error | 11.28% | 10.72% |

Hourly error is the mean total variation distance across stations. For each gate, sum the absolute differences between the 24 hourly shares and divide by two. IDFM publishes these profiles for ordinary weekdays outside school holidays (JOHV) for the second half of the year. The original daily model has no hourly forecast, so the timing reference uses the mean profile of established 2021 Métro gates at least 5 km from the center. The activity model learns hourly corrections on 2021 profiles. For both daily models the 80% ranges covered three stations and the 95% ranges covered four. These provisional ranges use leave-one-station-out log residuals at existing Métro stations. They omit cross-project uncertainty and sampling variation.

## How residents travel

1. Use age counts from the [2019 INSEE 200 m population grid](https://www.insee.fr/fr/statistiques/7655475) across eight departments. Stratify by Paris, inner or outer suburbs and by ages 6–17, 18–24, 25–64 and 65+. The simulator represents 11.01 million residents aged six and up with 550,514 synthetic people. Weight controls sampling density. It leaves the timetable and clock unchanged.
2. Estimate weekday immobility from the prior seven days of [SDES 2019 travel survey](https://www.statistiques.developpement-durable.gouv.fr/resultats-detailles-de-lenquete-mobilite-des-personnes-de-2019?dossier=1345&rubrique=60) flags using individual weights. Draw whole traveling days using day weights. Of 1,624 weekday diaries with trips, 1,443 were complete, local, non-overlapping tours that began and ended at home. These produce 1,642,262 synthetic trips representing 32.84 million journeys. Overnight, out-of-region and visitor trips are outside this sample.
3. Draw regular work destinations from [INSEE 2019 home–work flows](https://www.insee.fr/fr/statistiques/6456056). Approximate exact jobs with sites in the chosen commune. Use [2021 geolocated facilities](https://www.data.gouv.fr/datasets/equipements-geolocalises-commerce-services-sante-en-2021) and residential cells for other stops. Maintain the same regular workplace, school and home throughout each day. Survey modes describe the original pattern. The model preserves times even when new endpoints are far apart. The post-run audit flags 7.2% of walks that require over 10 km/h at straight-line distance. In the next study, constrain destination selection by travel time before testing new extensions.
4. Compare four nearby entry gates and four exit gates per trip. Compute fractional rail choice from survey propensity, first and last mile access, scheduled departures, waiting, transfers and rail travel time. The activity model adds these purpose and time exposures to the regional predictors. Passenger queues, crowding feedback and adaptive rescheduling are outside this demand test. The separate [Day lab](DAY.md) retains its existing scenarios.
5. Fit the [regional three-agent average before Line 11 calibration](BENCHMARK.md) and the activity variant on the same 532 established stations, using only 2021 tickets. Both use the same opening-year adoption factors. Post-opening fit coefficients from other studies are excluded. The [November 2023 timetable](https://transport-data-gouv-fr-resource-history-prod.cellar-c2.services.clever-cloud.com/80921/80921.20231117.120938.827618.zip) is a proxy for service in both periods. Remove the four new stations from the two Métro routes for training, then restore them together for prediction. This is a retrospective demand test with later service information. Entries cannot identify a passenger’s purpose or the causal effect of construction on travel times.

## Run and inspect

Run from the project root with Python 3.11 or later, `bsdtar` with 7-Zip support and [the passenger dependencies](requirements-passengers.txt). The first forecast downloads the source archives and compiles the schedule if needed. The scorer alone fetches the 2022 archive. The live server reads `Build/Research/idfm/activity/study` and can display a bundled reference without the large local population. Only a full local day supports arbitrary resident lookup.

```sh
export PYTHONPATH="$PWD/Tools/Experiments"
base=Build/Research/idfm
source "$base/venv/bin/activate"
python3 -m citysim.activity resident 210244
python3 -m citysim.activity snapshot 510
python3 -m citysim.activity report --blind

# Choose a new directory for each experiment.
run="$base/activity/replication"
python3 -m citysim.activity forecast --folder "$run" --weight 20 --seed 4512022
python3 -m citysim.activity score --folder "$run"
python3 -m citysim.gtfs serve --port 8765
```

`forecast` writes the synthetic day, forecast JSON, digest and predictions-only HTML and CSV. `score` verifies the locked pair and writes observations plus scored HTML and CSV. The dates and extensions are now known. Experiments on these outcomes after inspecting this report count as development runs.

```python
from citysim.activity import ROOT
from citysim.activity.timeline import population, resident, occupancy, snapshot

study = ROOT / "study"
p = population(study)
timeline = occupancy(p)
print(snapshot(timeline, 8 * 60 + 15)["Inner suburbs"])
print(resident(study, 210244))
```

Resident IDs are local to one seeded population. Trip times are minutes after local midnight. The compressed `population.npz` stores synthetic home and destination coordinates in the simulator’s local projected meters. For resident `i` the flat trip array spans `offsets[i]:offsets[i+1]`. Apply `mass[person]` when counting journeys. Each traveler occupies one activity or travel state per minute. The UI samples that clock every fifteen minutes.
