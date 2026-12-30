# Door-to-door commute forecasts

[Control center](http://127.0.0.1:8765/journeys) · [Previous experiments](SHIFTS.md)

The headless experiment compares scheduled morning journeys on two historical networks one year apart. Keep the existing forecast as the default. A 0.36 percentage point advantage on 25 groups was sensitive to the sample.

| Mean absolute error in percentage points | Catchment | Local development | Default preferences | Fitted preferences |
|---|---:|---:|---:|---:|
| Raw response | 25.95 | 33.24 | 26.56 | 26.13 |
| Response scaled using earlier cases | 25.95 | 26.75 | 26.00 | 25.59 |

The fitted journey estimator won 11 of 25 comparisons against the scaled catchment rule. A zero-change forecast scored 27.30. On 19 persistent changes, error rose from 28.07 to 29.01. Six routes had no simulated users on either schedule. Removing those cases after scoring changed the comparison to 20.10 vs 21.19. The two subsets have different membership.

## Population and choices

- The existing demand importer aggregates [INSEE MOBPRO 2022](https://www.insee.fr/fr/statistiques/8589904) survey weights across 120,878 municipal and Paris arrondissement pairs. The matched region covers 5.58 million workers including 2.44 million transit commuters. The study draws 700,000 workers with replacement. It samples homes on the INSEE 200 m residential grid and workplaces from an equal mixture of residential and uniform populated cells within each destination. Actual addresses, job sites and day-specific attendance are unknown.
- Departures use the regional average of the existing station profiles between 05:00 and 11:00. Route up to 512 sampled commuters per corridor with either endpoint within 800 m of an old or new boarding point. Keep identical endpoints and departure times across schedules. Use the timetable engine to search 120 minutes for earliest arrival including access and egress at 1.25 m/s, waits, ride time and published transfer links. Walking uses straight-line distance. Transfer buffers count in access time. The test omits capacity, cancellations, return journeys and non-work demand.
- Fit a regularized binary logit to the census transit fraction for each worker's OD pair using June 2023 journeys. Features include log distance, walking and transfer time, wait, ride time and number of changes. An unreachable itinerary receives zero transit probability. The transfer-count coefficient reached its zero bound. This model estimates transit use given an earliest-arrival itinerary. It does not learn which transit path a person prefers. A split by OD pair held out 766 of 4,096 requests. Root mean squared share error fell from 27.20 to 22.38 points. Refit on all requests before route evaluation.
- Sum probabilities for itineraries using the study line. Divide the change by baseline expected users plus ten to stabilize sparse samples. Fit a separate multiplier in [0,1] for each estimator on the previous 46 scored changes, then freeze all estimates before collecting new target counts.

## Evaluation

Use the [IDFM timetable archive](https://transport.data.gouv.fr/datasets/reseau-urbain-et-interurbain-dile-de-france-mobilites) and the same [validation archives and weekday coverage rules](SHIFTS.md) as the previous study. Require a unique group, at least eight runs, growth in boarding points, retention of at least 75% of earlier stops within 220 m and at least four departures at a point 350 m or farther from old stops. Exclude prior targets and matched controls. Of 61 candidates, 24 had already appeared in earlier comparison windows, 11 lacked baseline coverage or peers and one lacked usable after data.

The target is observed weekday validations divided by baseline validations times median peer growth, minus one, with the entire expected count in the denominator. These schedule-detected bus changes include restorations and reroutes. They are retrospective comparisons conditional on published service. No fresh rail openings were evaluated. The outcome is an estimate of relative ridership change. The data cannot establish causality.

## Replay

From Tools/Experiments with the Paris demand, grid and timetable caches available, run the following commands. Choose an unused folder for a replay. The report command alone exports the bundled study when no local trial exists.

~~~sh
python3 -m citysim.journeys report
python3 -m citysim.journeys forecast --folder /tmp/new-journey-study
python3 -m citysim.journeys report --blind --folder /tmp/new-journey-study
python3 -m citysim.journeys score --folder /tmp/new-journey-study
python3 -m unittest -q test_journeys
~~~

The bundled forecast starts with 38e2250547d2. CSV estimates use fractions. The HTML view uses percentages and percentage points. Future blind studies must reserve different observations.
