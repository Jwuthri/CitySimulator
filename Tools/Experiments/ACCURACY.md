# Paris traffic accuracy

[Offline report](../../Build/Research/idfm/accuracy/report.html) · [Transit lab](http://127.0.0.1:8765/accuracy) · [Original calibration](CALIBRATION.md)

The regional morning model can add short trips to places missed by the commuter assignment. The dashboard compares this replay with the **previously fitted** traffic model on the same observations. The Unity player and existing calibration are unchanged.

Use **Zero in baseline** to find roads where counters recorded traffic but no modelled vehicle crossed during any measured hour. Click a street to see its readings, matched OpenStreetMap way, distance from the detector, network connectivity and number of original commuter groups using that link. The CSV exports every reading in the current filter. Positive changes in absolute error mean worse predictions.

## Street operations

**Withheld streets → Street operations** is the default report. The baseline is **Turns + trip data**. The replay uses the same reserved road links, dates, hours and observed zeros. The goal of less than 30% weighted absolute error outside the Périphérique remains open.

| Weighted absolute error | Nov 24 and Dec 1 baseline | Replay | Dec 8 and 15 baseline | Replay |
|---|---:|---:|---:|---:|
| Paris excluding the Périphérique | 37.60% | **35.76%** | 37.16% | **35.37%** |
| All Paris | 23.38% | 22.50% | 23.40% | 22.54% |
| Périphérique | 9.22% | 9.29% | 9.37% | 9.45% |
| Suburbs, same observations | 32.52% | 32.48% | 32.52% | 32.48% |

On the first 2,173 non-ring readings, mean absolute error fell from 163.8 to 155.8 vehicles per hour. Of 228 counters, 140 improved, 85 worsened and three tied. Nine still missed by at least 500 vehicles per hour, down from 12. Error at the A13 ramp P5459 fell from 568 to 403. On Boulevard Beaumarchais, P405 went from 629 to 693. Its mean of 26 observed vehicles per hour against 719 simulated warrants a check on the direction and coverage of the detector. P403 and P1378 show the exact same hourly observations. The later 2,158 readings had 144 improvements, 77 regressions and five ties across 226 counters. Paired 95% ranges for non-ring improvement across 13 spatial blocks were 0.88–2.59 and 0.78–2.60 percentage points. Both periods were already examined during development.

**Independence check.** No earlier counts on reserved links enter the spatial fit. Other links on the same road can supply earlier counts. Some IDs may share a measurement feed. After scoring, compare each complete sequence of at least four (date, hour, count) triples with all Paris IDs outside the holdout for that evaluation period. There are 29 exact matches among reserved IDs in the first period and 30 in the second. The explorer identifies the matching IDs. Keeping only unmatched non-ring IDs as a sensitivity check gives **41.10% → 39.19%** and **40.92% → 39.26%**. This check changes neither training nor the headline score. A definitive test needs separate physical detectors with known coverage.

### Where the error starts

The [diagnostic report](../../Build/Research/idfm/accuracy/diagnosis/summary.json) covers withheld Paris links excluding the Périphérique. In the first sample the sum of simulated crossings was 0.28% low. That total counts a journey at every measured link it crosses. Adding observations by counter before taking absolute differences still leaves 33.62% error. Overestimates contribute 16.67 percentage points, underestimates 16.95 and differences that cancel within a counter 2.14. The biggest 20 IDs account for 27.79% of absolute error. Of 224 IDs in both Tuesday samples, 212 have the same direction of mean error.

| Weighted absolute error | Nov 24 + Dec 1 | Dec 8 + 15 | Nov 25 + Dec 9 |
|---|---:|---:|---:|
| Earlier calibrated trip replay | 69.25% | 66.98% | 71.03% |
| Street demand estimate | 35.20% | 34.98% | 37.11% |
| Selected trips at first-pass crossing times | 35.10% | 35.04% | 36.73% |
| Final street operations replay | 35.76% | 35.37% | 37.26% |
| Experiment with route probes | 36.59% | 36.23% | 37.62% |
| Experiment with timing adjustment | 35.42% | 35.40% | 37.01% |

For each reading, take the smaller absolute error of the street estimate and final replay if both miss in the same direction, zero otherwise. The sum is 88.11%, 88.39% and 88.89% of final absolute error respectively. This measures overlap. It cannot isolate the effect of a single model change. The earlier trip model uses an earlier route pool and regional calibration. The final replay recomputes queue discharges after selecting whole trips and shifting duplicate departures.

[Route probes](citysim/streets/calibration/accessibility.py) sample 384 origins on the directed network under three travel costs. In the same training blocks used for street operations, route features improved demand error from 34.41% to 33.99%. The gain reversed on withheld links. The [timing adjustment](citysim/streets/calibration/diagnosis.py) adds the simulated difference between first-pass and final crossings to the assignment target, capped at 25% of that target, then assigns trips again. Gains were small and inconsistent. Neither experiment replaces the default model.

The last column compares the same simulated morning with 2,207 readings from 228 IDs on two additional Wednesdays in 2026 from [Paris Open Data](https://opendata.paris.fr/explore/dataset/comptages-routiers-permanents/). Those dates entered only after the variants were defined. They test new dates at familiar locations. A stronger geographical test would group road sections sharing measurements before withholding them, then verify matches against detector direction and lane coverage. See the [Paris measurement guide](https://opendata.paris.fr/api/v2/catalog/datasets/comptages-routiers-permanents-historique/attachments/notice_donnes_trafic_capteurs_permanents_version_20190607_pdf#page=1).

### What changed

- [Intersection capacity](citysim/streets/calibration/street_data.py) uses [Paris signals](https://opendata.paris.fr/explore/dataset/signalisation-tricolore/) and [IGN BD TOPO](https://geoservices.ign.fr/sites/default/files/2025-08/DC_BDTOPO_3-5.pdf#page=344). On corroborated signal approaches, competing incoming lanes approximate green shares by changing discharge rates. The queue clock retains its half-cycle phase. IGN direction, lanes and width, mapped carriageway cross sections and junction geometry also inform demand. Capacity changes on 45,764 directed links. Signal timing and individual lane access have not been verified.
- [Access](citysim/streets/calibration/operations.py) excludes through trips from the [central limited traffic zone](https://mairiepariscentre.paris.fr/pages/zone-a-trafic-limite-dans-le-centre-de-paris-on-attend-votre-avis-26895). The model trims its boundary by 12 m and allows trips with either endpoint inside. It blocks pedestrian zones with corroborating access restrictions and reduces capacity in shared spaces. Exceptions and permits are approximated. The previous bus-lane assumption remains.
- [Roadworks](https://opendata.paris.fr/explore/dataset/chantiers-perturbants/) must span all four dates for this common morning. Five named sites with barricades or dead ends block 28 directed links. Partial restrictions and construction occupying the carriageway reduce capacity by 14%. This assumption does not cover one-day events or changes between mornings.
- [Mapped loading bays](https://opendata.paris.fr/explore/dataset/stationnement-sur-voie-publique-emprises/) provide 9,299 commercial destinations. Sample synthetic legs from 106 industrial zones or other nearby bays between 06:00 and 10:30. Of 18,255 proposed groups, the fit selected 5,321 groups of five vehicles. These volumes are inferred. All 4,255 affected background groups were rerouted. Across rerouted trips and delivery candidates, 489 groups needed a nearby access point within 135 m on the same side of the zone boundary. Restrictions apply to background assignment. Bus timetables and passenger probe paths remain unchanged.
- [Demand estimation](citysim/streets/calibration/approaches.py) compares eight feature and similarity variants with three correction strengths in five folds of 2 km training blocks. The selected model combines physical attributes, shared paths, distance, heading and street names. Its training-block error was 34.41% versus 35.07% with shared routes alone. Removing all nontraining counts and jam labels from this estimation step preserved predictions within 1e-8. The estimated non-ring counts before routing scored 35.20% and 34.98%. Fit complete journeys against simulated crossing times, then rerun queues for 3,671,775 vehicle trips. The reported counts come from discharges. Effects of the four changes are combined.

The [report data](../../Build/Research/idfm/accuracy/operations/report.json) includes the input hashes, validation scores and paired observations. Keep the [cached sources](../../Build/Research/idfm/accuracy/operations/sources.json) to reproduce this snapshot as the municipal data changes.

## Turns and independent trip data

**Withheld streets → Turns + trip data** opens the previous comparison with **Other Paris streets** selected. The baseline is the expanded route pool without local history. Both runs retain the same directed road matches, dates, hourly windows and zeros. The definition of the Périphérique is unchanged, using the detector label prefixes PI and PE followed by a space. The new profile is opt-in and only supports withheld streets.

| Weighted absolute error | Nov 24 and Dec 1 baseline | New | Dec 8 and 15 baseline | New |
|---|---:|---:|---:|---:|
| Paris excluding the Périphérique | 40.81% | **37.60%** | 40.32% | **37.16%** |
| All Paris | 24.51% | 23.38% | 24.57% | 23.40% |
| Périphérique | 8.27% | 9.22% | 8.52% | 9.37% |
| Suburbs, same 425 readings both times | 32.55% | 32.52% | 32.55% | 32.52% |

On 2,173 non-ring readings at 228 counters, mean absolute error fell from 177.8 to 163.8 vehicles per hour. There were 123 improvements, 102 regressions and three ties. Mean traffic at 79 counters is within 20% of observed, up from 78. The number over a factor of two off fell from 41 to 36, while the number missing by at least 500 per hour rose from 11 to 12. Overall Paris congestion Brier error rose from 0.05734 to 0.05738. At P1870 (Porte de Clichy), hourly error fell from 1,174 to 519. Three Boulevard Exelmans counters worsened by 177–179 each. All four silent counters now have simulated traffic. At Châteaudun that moved the mean from zero to 387 against 145 observed.

The second period contains 2,158 non-ring readings at 226 counters. A 95% paired resampling range for non-ring improvement using 13 spatial blocks was 0.01 to 6.84 percentage points for the first period and −0.04 to 7.04 for the second. Both periods have been inspected during development. These comparisons are retrospective, with substantial uncertainty about gains in other locations. The results combine changes to the demand model, routing and street network.

### Inputs and checks

- **Connectivity.** On 371 directed links around Paris the general lane count was zero after interpreting a busway tag. The [scenario](citysim/streets/calibration/od.py) assumes one extra general lane where removing the busway tag would leave a drivable primary, secondary or tertiary road. Explicit motor access, bus allocation and one-way restrictions are preserved. Three formerly disconnected test links join the main network. Actual lane availability is unverified. The original graph stays unchanged on disk.
- **Turn choices.** The [router](citysim/streets/routing.py) uses the approach and exit bearings at junctions. New trip routes at forks assign 5 seconds of extra cost to right turns, 13 to left turns and 30 to near reversals. The route search retains the existing prohibited-turn rules. Existing trip paths remain candidates. The fit uses counts of modelled turns, through trips and trip ends and both directions of road continuity for roughly 500 m. The penalties are assumptions about route choice. The FIFO queues still operate by approach and do not simulate separate turn phases.
- **Independent trips.** [September 2026 Registre de Preuve de Covoiturage](https://www.data.gouv.fr/datasets/trajets-realises-en-covoiturage-registre-de-preuve-de-covoiturage) provided 55,918 distinct regional weekday morning trips after filtering to 05:00–11:00 and keeping one passenger pair per trip. The 15 qualifying passenger records with both endpoints in Paris yielded only 13 pairs after deduplication. [INSEE 2022 home-to-study flows](https://www.insee.fr/fr/statistiques/8582969) supplied an independent distribution of municipal and arrondissement pairs touching Paris. One proposal per ten students, sampled from the 2019 home grid and 2021 education facilities, gave 66,574 candidates after an 800 m distance filter. Locations, school departure times and car use are inferred. The public sources supply trip ends or aggregate flows, not observed turning counts or total vehicle demand.
- **Estimation.** Of 82,797 distinct street pairs after snapping, 82,792 routed. Keep full journeys touching monitored Paris streets. The new pool adds 4,793 carpool and 57,588 education candidates plus 492 paths through gaps. The selected replay has 3,644,345 vehicle trips, including 243 groups of five from the carpool sample and 7,992 from the education pool. No passenger probes enter the fit.
- **Validation.** The [new model](citysim/streets/calibration/movements.py) predicts all five hours together. It adjusts predictions using shared routes to training links. Five-fold cross-validation by 2 km training blocks chose the strength of this adjustment. Non-ring error on the training folds fell from 37.66% with the basic features to 36.87% with topology and movement features and 35.07% with the shared-route adjustment. The final fit uses 962 complete training links. Only withheld non-ring Paris priors are replaced. Removing all reserved and future counts from the new training step reproduced the demand estimates to floating-point precision. The second queue pass reduced mean absolute distance from urban fitting targets from 52.58 to 47.28 vehicles per hour. Selection uses no observations on reserved streets. The [saved comparison](../../Build/Research/idfm/accuracy/movements/report.json) contains input hashes, results, and the earlier comparisons.

## Expanded routes and reconstructed demand

**Expanded routes** compares the new fit with the same demand mode on the original routes. Select **Original routes** to restore the previous comparison. Select a street to compare demand estimated before routing with actual simulated discharges. The two new filters find Paris counters below half or above twice the observed mean, and counters with mean absolute error of at least 500 vehicles per hour. These are different tests. An accurate morning mean can hide large hourly misses.

| Paris weighted absolute error | Nov 24 and Dec 1 | Dec 8 and 15 |
|---|---:|---:|
| Withheld streets, original routes | 28.08% | 27.79% |
| Expanded routes, first fit | 26.47% | 26.40% |
| Expanded routes, second fit with corridor information | **24.51%** | **24.57%** |
| With local history, original routes | 18.70% | 18.55% |
| With local history, expanded routes, first fit | 12.87% | 12.68% |
| With local history, expanded routes, second fit | **11.63%** | **11.49%** |
| Historical site-hour mean where available | 7.78% | 7.76% |

With local history, 197 of 248 Paris counters have a mean within 20% of observed, up from 107. Only two now miss by 500 vehicles per hour or more, down from seven. Avenue de l’Opéra moved from 93 to 688 vehicles per hour against 756 observed. Four links still have no candidate paths or simulated crossings in either mode. Check the road matches and car access at Joseph Kessel, La Fayette, Avenue Daumesnil and Châteaudun before expanding the pool again.

On the 248 original Paris counters with counts withheld, 98 now have a mean within 20% of observed, up from 78. The number off by more than a factor of two fell from 67 to 41. The number missing by at least 500 vehicles per hour fell from 21 to 16. Four counters still have zero simulated crossings, down from seven. Périphérique error fell from 10.15% to 8.27%. Other Paris streets still have **40.81%** error, down from 46.07%. Suburban error rose from 32.40% to 32.55% on the same 425 records.

Nine of the eleven counters originally flagged in the explorer improved on mean absolute hourly error. Avenue de la Porte de Clichy (P1870) worsened from 1,078 to 1,174 vehicles per hour, and Boulevard Berthier (P1866) from 596 to 611. Another large regression was Quai de Bercy W (P1840), up from 205 to 673. These comparisons use the same observations as development.

Across all Paris counters, 155 improved, 88 worsened and five tied with counts withheld. The 95% block resampling range for improvement was 1.68–6.05 percentage points. With history, 199 improved, 45 worsened and four tied. The corresponding range was 3.15–11.85 points. Both use just 16 spatial blocks. The final morning comprises 3,632,475 modelled trips with counts withheld or 3,645,860 with local history. The direct estimates before queue simulation scored 24.77% and 7.62%, respectively.

### How the expanded pool works

1. Use the modelled origins and destinations of background trips only. Search upstream and downstream from each of 1,209 monitored Paris links. Each directed search respects car access and the imported turn restrictions and stops at 540 seconds or 1,600 settled links. Costs include up to 90 seconds of mean delay per monitored link in the earlier simulated morning. The search uses known counter locations, including withheld locations.
2. The search yielded 18,237 alternatives with unchanged trip ends and departure times. These are limited to 1.35 times the original path cost plus 45 seconds. For 42,026 additional candidates, sample origins and destinations separately in proportion to the frequency of modelled trip ends. Keep pairs at least 700 m apart with road distance at most 1.65 times direct distance plus 150 m. Reject repeated nodes and duplicate generated paths. Propose each recombined path once per hour with varied departure times.
3. Fit complete journeys across all monitored links they traverse. Estimate crossings for new paths using travel costs, then rerun the FIFO queues from scratch. Bound the combined weight of an original group and its alternatives to 0.3–2 for commuters and 0.05–8 for supplemental trips. Each new pairing starts with a weight of 0.12 per hour and can grow to eight. Round to groups of five, with repeats departing within 150 seconds of the proposed time.
4. Refit after estimating how many crossings moved between windows in the first replay. For geographically withheld Paris links, blend the statistical estimate with earlier counts at up to four training links with similar sets of simulated trips. Require cosine similarity above 0.55 and reduce the contribution for small samples. The history option already uses earlier measurements where available. Suburban targets are damped toward the preceding assignment. Recompute the queues for the final scores. See [reconstruct.py](citysim/streets/calibration/reconstruct.py).

The two stages change both route availability and fitting. This is a retrospective comparison on previously examined dates. Route generation is offline, with simulated delay from a prior assignment. Drivers do not reroute mid-trip. New pairings estimate missing demand and can change total trip counts and the distribution of origins and destinations. They do not identify real journeys, validate responses to closures or establish accuracy on roads without known counter locations.

## Whole-route demand calibration

In the dashboard, choose **Withheld streets** to test the simulator without any counts from the geographically reserved links. Choose **With local history** to let it learn from earlier readings on those same Paris links. **Previous replay** restores the first comparison described below. The input network, counter locations and simulation clock are known in both new modes.

| Paris weighted absolute error | Nov 24 and Dec 1 | Dec 8 and 15 |
|---|---:|---:|
| Sensor hours | 2,371 | 2,353 |
| Previous queue simulation | 48.73% | 48.04% |
| Queue simulation with street counts withheld | **28.08%** | **27.79%** |
| Direct estimate from similar roads, before queue simulation | 27.01% | 26.86% |
| Queue simulation with local history | 18.70% | 18.55% |
| Simple mean for the same site and hour from earlier dates | 7.78% | 7.76% |

The original observations were inspected during development. The additional dates were downloaded before fitting and first scored after both replays. They test the same synthetic Tuesday morning against later readings. This is a retrospective check with a static network and no day-specific weather or closures. The older dashboard and new dashboard share the same suburban test set of 425 directional records. The withheld model reduced suburban error from 44.69% to 32.40%.

**Where it still fails.** On the original Paris test, 202 of 248 counters improved, 36 worsened and ten tied. The Périphérique fell from 28.3% to 10.2% error, other Paris streets from 69.2% to 46.1%. Seven sensors still have zero modelled crossings. The version using local history has eight. Reweighting existing journeys cannot supply entirely missing paths. A simple historical average is a better forecast for routine counts where observations exist. It has no response to a road closure or demand change. This experiment does not validate responses to interventions.

### Inputs and method

1. Reuse the existing geographic split and directed road matches. The [Ville de Paris permanent counters](https://opendata.paris.fr/explore/assets/comptages-routiers-permanents/view/) supplied 12 more Tuesday mornings in 2026, ten through Nov 10 for fitting and two in December for evaluation. March 24 and Nov 17 returned empty extracts and are excluded. Use only open, valid measurements from the original inventory. The configured dates and download procedure are in [network_fit.py](citysim/streets/calibration/network_fit.py). Cached archive hashes are in the [full report](../../Build/Research/idfm/accuracy/forecast/report.json).
2. Trace each vehicle group at discharge on all monitored links. For unobserved links, estimate typical counts with separate extra-trees regressions for Paris and the suburbs using geography, direction, road type, lanes, controls, hour and the prior simulation. For observed links use the median by directed link and time window. The history variant admits earlier readings at reserved Paris locations. Neither variant trains on the evaluation dates or reserved suburban records.
3. Adjust representative trip weights for 18 iterations using the geometric mean of damped target-to-flow ratios across each path. Bound census weights to 0.3–2 and extra trips to 0.05–8 before rounding to whole groups of five. This changes the origin–destination mix, including dropping or repeating some commute representatives. Unmonitored journeys retain their original weights. Repeated trips depart within 150 seconds of the original. The spatial replay uses 3,378,855 vehicle trips vs 3,065,460 previously.
4. Rerun the queues. All count scores use actual simulated crossings, including zeros, and the dashboard congestion score uses the refitted queue detector. The JSON also contains a separate statistical risk estimate. The direct estimates in the table show how much error remains before enforcing feasible travel. The spatial bootstrap on the original Paris dates gives a 13.7–25.8 point reduction across 16 blocks. It does not account for model selection or uncertainty on new days.

## First replay

The selected mix kept 1,613,400 commuter vehicles and added 45% copies, 15% diary trips and 30% service trips, with the second assignment enabled. This represents 3,065,460 morning trips. The baseline represents 2,581,440. The 95th percentile of simulated commute time fell from 75.9 to 72.4 minutes.

| Reserved observations | Previous fit | Selected replay |
| --- | ---: | ---: |
| Paris, 2,371 sensor hours, weighted absolute error | 50.46% | 48.73% |
| Suburbs, 425 morning records, weighted absolute error | 46.82% | 44.69% |
| Mean Paris passages per hour, observed 800 | 548 | 676 |
| Paris counters with no modelled crossings | 14 | 7 |
| Congestion probability error, lower is better | 0.06018 | 0.06155 |

Across Paris, 162 of 248 sites improved, 77 worsened and nine tied. Lower citywide bias still leaves large local misses. Rue du Quatre Septembre rose from zero to 97 vehicles per hour against 713 observed. Boulevard des Capucines stayed at zero against 581. Check sensor alignment and driving restrictions before adjusting trip volumes.

The weighted absolute error divides total absolute differences by total observed volume. A paired bootstrap resampled 2 km cells defined by each link's downstream endpoint 10,000 times. The middle 95% of improvements ranged from −1.6 to +7.1 percentage points in Paris (16 cells) and +0.6 to +3.5 in the suburbs (155 cells). Nearby cells can share traffic and only two dates were checked in Paris. These are spatial sensitivity ranges. Keep the profile experimental.

## Run offline

From the repository root, with the prepared [morning street model](TRAFFIC.md), [calibration](CALIBRATION.md) and [full-day](FULL_DAY.md) inputs available, run

```sh
export PYTHONPATH="$PWD/Tools/Experiments"
base=Build/Research/idfm
source "$base/venv/bin/activate"
# Only if the previous accuracy profile and report are missing
python -m citysim.streets accuracy --workers 2
# Run with cached readings. Omit --offline to fetch any missing dates.
python -m citysim.streets forecast --offline
# Reuse that forecast to expand the pool, fit both modes and update the report.
python -m citysim.streets reconstruct
# Download the two pinned travel datasets once. Add --offline to reuse them.
python -m citysim.streets movements
# Requires IGN BD TOPO D075 2026-09-15 at Build/inputs/StreetVisionParis/attributes/B-75.gpkg.
# Omit --offline on the first run to fetch the nine Paris datasets.
python -m citysim.streets operations --offline
# Add the diagnostic breakdown and two experiments. Use --offline after caching the Wednesdays.
python -m citysim.streets diagnose
open "$base/accuracy/report.html"
```

The operations step writes operations-spatial.json. Keep both the operations and movements folders next to it. The movements step writes movements-spatial.json next to the movements folder. Keep both for replay. The forecast uses scikit-learn from requirements-passengers.txt. It writes the combined dashboard and two opt-in profiles, spatial.json and history.json. Rerunning accuracy alone replaces the dashboard with the previous comparison. Run forecast, reconstruct, movements and operations in order to restore all comparisons. The reconstruction adds routes-spatial.json and routes-history.json. Keep the routes subfolder next to these profiles. The [expanded report](../../Build/Research/idfm/accuracy/routes/report.json) retains the previous scores and readings.

The first run needs the cached EMP travel survey, facilities archive, INSEE population grid and commuting flows. It writes journey arrays, an opt-in profile with bus area data, JSON results and a standalone HTML dashboard to `$base/accuracy`. Subsequent runs reuse those routes and replace the accuracy reports. Use `--output` with a fresh directory to rebuild routes after changing any inputs. The viewer uses the default folder. For a separate fixed-choice capacity comparison, use a new output path.

```sh
python -m citysim.streets compare --profile "$base/accuracy/operations-spatial.json" --days 0 --output "$base/accuracy/paired"
(cd Tools/Experiments && python -m unittest test_diagnosis test_operations test_movements test_reconstruct test_network_fit test_accuracy test_streets test_calibration test_full_day)
```

## Assumptions

- The baseline adds 60% more trips by copying existing routes. Of the 14 silent Paris counters, three were outside the largest strongly connected driving component. Ten more had no commuter path through the matched link. The last had traffic outside the measured hours. A road match can be wrong even when its direction is correct.
- The diary pool uses synthetic motor journeys with a non-work destination and scheduled departure from 05:00 to before 11:00. It includes passengers and intermediate stops, so trip weights are fitted. The facility pool approximates service calls between two mapped destinations. Its second stop is nearest to a random offset with 4.5 km standard deviation per axis. Neither pool uses sensor coordinates or counts to select endpoints.
- Discard same-junction trips, endpoint matches over 500 m and failed paths. The first build retained 59,094 diary and 59,118 service trips from 59,606 candidates each, excluding eight failed routes. Diary departure times vary by up to 150 seconds. Reusing paths adds up to five minutes of jitter to both pools. The selection search keeps all original commuters and changes the number of extra trips, so it cannot isolate the causal effect of trip type.
- Route choices initially use the final commuter costs. A follow-up reassigns every second candidate with added congestion from 20% of the local pool plus 30% of commuter flow. This keeps endpoints, weights and departure times fixed. The rerouting check was added after inspecting initial results.
- The original training objective selects the mix and whether to use the second assignment. The baseline must reproduce every saved traffic count. Calibration labels from reserved locations do not enter the objective. These locations have already been reviewed, so the comparison is exploratory. The same simulated morning is compared with two observed dates. New dates and sites are needed to establish generalisation.
