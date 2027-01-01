# Calibrating the Île-de-France morning model

Open [Calibration](http://127.0.0.1:8765/calibration) with [ParisTransit.command](ParisTransit.command) running. Choose **Held-out data** or **Training data**, then a metric. Selecting a counter opens the original readings, the model estimates and links to the corresponding directed street. The map remains the [original street experiment](TRAFFIC.md). The calibration page compares its assumptions with an independently saved fitted profile.

See [Paris traffic accuracy](ACCURACY.md) for the follow-up with survey trips, service traffic and a second route assignment.

## What the current run found

| Held-out measure | Original | Fitted | Evaluation sample |
| --- | ---: | ---: | --- |
| Paris hourly count error | 61.7% | 50.5% | 2,371 sensor hours from 248 reserved sites |
| Suburban morning count error | 53.3% | 46.8% | 425 directional records across seven departments |
| Paris congestion probability error, Brier score | 0.05994 | 0.06018 | Same reserved Paris readings |
| Bus duration mean absolute error | 6.77 min | 6.65 min | 10 variants of three reserved anonymous lines |

All four errors are better when lower. Count error is the sum of absolute differences divided by total observed volume. Neither an average of individual percentage errors nor a percentage of correctly simulated vehicles would give the same number. Matched directions and individual measurements have equal weight in the absolute-error sum. The Brier score is mean squared probability error. The calibration slightly worsened this measure.

The profile adds 60% extra background trips, spread across the whole morning, and sets discharge capacity to 1.20 times the original value. These parameters can compensate for missing travel purposes, incorrect access points, vehicle occupancy and routing errors. They do not measure a real 60% increase in travel or 20% more lanes. Even after fitting, the model predicts about 548 passages per hour on the held-out Paris sample versus 800 observed.

In the fixed-choice comparison, 49,840 extra cars add 55 seconds per background trip with this profile versus 52 seconds in the original model. The background populations differ. The fitted branch retains every original background trip plus additional trips. It is important to compare the two cases **within** each branch before comparing their marginal effects.

**Transfer warning.** With the fitted bus timing correction, the number of people missing a transfer before adding cars jumps from 2,465 to 86,185. Passengers still plan on the published timetable and some have no transfer margin. Applying an area average to every trip can therefore cause many failures. Treat these transfer totals as a sensitivity test. For operational decisions, use observed trip logs, check transfer margins and validate against actual rider journeys.

## Rebuild or use the saved fit

Start from the [regional street build](TRAFFIC.md), the matching timetable, demand files and morning plans. The default fit uses a cached, reproducible selection of seven Tuesdays. On a fresh machine omit `--offline` to fetch them and the regional survey. The city API has a rolling archive, so retain cached files and their hashes. An unavailable date stops the import. Change `DAYS` and the displayed dates together when setting up a different time window.

```sh
export PYTHONPATH="$PWD/Tools/Experiments"
base=Build/Research/idfm
source "$base/venv/bin/activate"
python3 -m pip install -r Tools/Experiments/requirements-passengers.txt
python3 -m citysim.streets calibrate --offline --workers 3
python3 -m citysim.streets compare --profile "$base/calibration/profile.json" --days 5 --output "$base/my-fitted-run"
python3 -m citysim.gtfs serve --open
```

Calibration evaluates 13 deterministic full traffic replays and writes the selected profile automatically. Use one worker to reduce memory use. The default compare without a profile keeps the original behavior. A comparison with a profile defaults to `streets/calibrated`, currently populated with the fixed-choice comparison and one follow-up day. Use a fresh output path to keep both experiments. The dashboard shows the paired impact section when the default comparison files match the current profile and demand. A new fit replaces the calibration report and profile. Save the calibration folder before changing the observations.

Python callers can pass `profile=HOME / "calibration/profile.json"` to `Streets(w, profile=...)` or `citysim.streets.experiment.compare`. Use the same profile on every subsequent street step. Keep `areas.npy` beside the profile. Its hash, street metadata and timetable identities are checked on load. The profile belongs to the regional research simulator, separate from Unity.

## Measurements and validation

- [Ville de Paris permanent road detectors](https://opendata.paris.fr/explore/dataset/comptages-routiers-permanents/) · ODbL. Local 06:00–11:00 values. Convert the offset-aware end stamp to Paris time and back up one hour. Use opened arcs with valid volume, occupancy and traffic labels. Exclude both-zero readings. The first date fixes the location inventory. Match the midpoint tangent of each directed arc to motor roads within 22 m and about 44 degrees. Reject weak or ambiguous matches. 1,242 of 1,406 candidate locations matched. Count modeled vehicles on discharge, even when they queued in a prior hour.
- [DRIEAT regional survey](https://www.data.gouv.fr/datasets/trafic-routier-moyen-journalier-des-vehicules-legers-et-poids-lourds-en-ile-de-france-2022-2024-1) · Licence Ouverte 2.0. Use the weekday morning total for all vehicles, `ppm_tv_jo`, outside department 75. Interpret the peak as 06:00–10:00 using the [Modus regional convention](https://www.drieat.ile-de-france.developpement-durable.gouv.fr/IMG/pdf/modeliser_des_deplacements_en_ile-de-france_avec_modus_3_2.pdf#page=20). This window is an assumption. Use published coordinates and compass directions, up to 32 m. Of 2,886 potential records, 2,019 matched. Missing directions, including many national-road counters, prevent a match. A nearby parallel way can still be mistaken for the intended road.
- [Airparif instrumented buses, figure 16](https://www.airparif.fr/sites/default/files/pdf/Rapport_diesel_gnv_final.pdf#page=30). The 2021 report supplies distance and operating speed for 31 anonymous variants across 11 lines in Paris, the inner ring and the outer ring. Reference minutes equal 60 times distance divided by speed. This is an aggregate proxy across mixed times, not contemporary named-line arrival logs. Match by area containing the most calls and distance within 15% of published shape length. Compare reference minutes with the median scheduled minutes per kilometre of complete morning [IDFM](https://transport.data.gouv.fr/resources/80921) services scaled to that distance. Hold out Paris 5, PC 3 and GC 3 in full. For each area take the median of the training line medians of observed-to-scheduled duration ratios. Clamp to 1–1.20 to avoid early departures. The fitted factors are 1.000, 1.000 and 1.033. Preserve the first departure, dwell and service frequency. Added road delay is computed relative to this same fitted reference in both branches.
- [DiRIF December 2024 dashboard, page 2](https://www.dir.ile-de-france.developpement-durable.gouv.fr/IMG/pdf/barometre_mensuel_no28_decembre_2024_v2_.pdf#page=2). Twelve approximate monthly chart readings provide a separate 06:00–10:00 travel time check. Their mean is about 1.58 times free flow. The simulator gives 1.32 before and 1.49 after, using network travel seconds divided by unqueued travel seconds for motorway and trunk approaches and links, excluding named Périphérique sections. Coverage and weighting differ from the national network. This check does not influence tuning.

Hold out deterministic 2 km geographic blocks and move every shared mapped edge into the same split. Fit Paris on September 15, 22, 29 and October 6, 13 of 2026, then evaluate reserved sites on November 24 and December 1. The report also includes later dates at known sites under `scores.future`. Suburban data are historical campaign averages with a geographic split. All dates are compared to the same January 5, 2027 service weekday. This does not recreate weather, special events or individual days.

For each candidate, fit a logistic detector model on training labels only. Its inputs include modeled discharge relative to capacity, queue delay, signal presence and time of day. Predict the probability of a saturated or blocked reading. No speed is inferred from detector occupancy. The search objective equally weights Paris and suburban count errors, adds training Brier score and penalizes original drivers' 95th-percentile durations over 75 minutes and capacity changes. The extra paths are sampled with replacement from the background path set. The share with uniformly distributed departure times varies across candidates. Routes, commuter decisions and frequency remain fixed during the search.

## Using measured bus trip logs

Pass `--bus-observations trips.csv` to replace the anonymous study with a local actual vehicle location export. Use UTF-8 columns `trip_id,origin,destination,date,elapsed_seconds,split`. The first three fields are the exact GTFS trip and first and last stop IDs. Use the service date in ISO format and positive elapsed seconds from actual first departure to last arrival. Only complete weekday bus trips departing between 06:00 and 11:00 are supported. Mark every row for the same route either `train` or `test`. Both sets are required. Incompatible IDs, duplicate trip dates, incorrect terminals and route leakage are rejected. Scheduled durations are comparison values only.

## Outputs

Under `Build/Research/idfm/calibration`, `report.json` contains before and after scores, the candidate list, references, matching coverage and counter summaries. `predictions.json.gz` preserves individual counts, occupancy, class labels, queue estimates, probabilities and split assignments. `profile.json` contains model parameters and input fingerprints. The dashboard reads `/calibration-data` on the local server. Raw extracts and results remain in ignored build storage.
