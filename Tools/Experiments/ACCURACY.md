# Paris traffic accuracy

[Offline report](../../Build/Research/idfm/accuracy/report.html) · [Transit lab](http://127.0.0.1:8765/accuracy) · [Original calibration](CALIBRATION.md)

The regional morning model can add short trips to places missed by the commuter assignment. The dashboard compares this replay with the **previously fitted** traffic model on the same observations. The Unity player and existing calibration are unchanged.

Use **Zero in baseline** to find roads where counters recorded traffic but no modelled vehicle crossed during any measured hour. Click a street to see its readings, matched OpenStreetMap way, distance from the detector, network connectivity and number of original commuter groups using that link. The CSV exports every reading in the current filter. Positive changes in absolute error mean worse predictions.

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
open "$base/accuracy/report.html"
```

The forecast uses scikit-learn from requirements-passengers.txt. It writes the combined dashboard and two opt-in profiles, spatial.json and history.json. Rerunning accuracy alone replaces the dashboard with the previous comparison. Run forecast afterward to restore both demand models.

The first run needs the cached EMP travel survey, facilities archive, INSEE population grid and commuting flows. It writes journey arrays, an opt-in profile with bus area data, JSON results and a standalone HTML dashboard to `$base/accuracy`. Subsequent runs reuse those routes and replace the accuracy reports. Use `--output` with a fresh directory to rebuild routes after changing any inputs. The viewer uses the default folder. For a separate fixed-choice capacity comparison, use a new output path.

```sh
python -m citysim.streets compare --profile "$base/accuracy/spatial.json" --days 0 --output "$base/accuracy/paired"
(cd Tools/Experiments && python -m unittest test_network_fit test_accuracy test_streets test_calibration test_full_day)
```

## Assumptions

- The baseline adds 60% more trips by copying existing routes. Of the 14 silent Paris counters, three were outside the largest strongly connected driving component. Ten more had no commuter path through the matched link. The last had traffic outside the measured hours. A road match can be wrong even when its direction is correct.
- The diary pool uses synthetic motor journeys with a non-work destination and scheduled departure from 05:00 to before 11:00. It includes passengers and intermediate stops, so trip weights are fitted. The facility pool approximates service calls between two mapped destinations. Its second stop is nearest to a random offset with 4.5 km standard deviation per axis. Neither pool uses sensor coordinates or counts to select endpoints.
- Discard same-junction trips, endpoint matches over 500 m and failed paths. The first build retained 59,094 diary and 59,118 service trips from 59,606 candidates each, excluding eight failed routes. Diary departure times vary by up to 150 seconds. Reusing paths adds up to five minutes of jitter to both pools. The selection search keeps all original commuters and changes the number of extra trips, so it cannot isolate the causal effect of trip type.
- Route choices initially use the final commuter costs. A follow-up reassigns every second candidate with added congestion from 20% of the local pool plus 30% of commuter flow. This keeps endpoints, weights and departure times fixed. The rerouting check was added after inspecting initial results.
- The original training objective selects the mix and whether to use the second assignment. The baseline must reproduce every saved traffic count. Calibration labels from reserved locations do not enter the objective. These locations have already been reviewed, so the comparison is exploratory. The same simulated morning is compared with two observed dates. New dates and sites are needed to establish generalisation.
