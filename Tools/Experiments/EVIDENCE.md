# Forecast evidence

[Dashboard](http://127.0.0.1:8765/evidence) · [Full-day model](FULL_DAY.md) · [Validation archives](SHIFTS.md)

This test asks whether the models predict what happens to ridership when a bus route changes. Every forecast was locked before the ticket counts of the test routes were read.

**Answer: the new integrated model has the lowest error of eight models on 37 unseen changes, 13.0 points against 16.1 for assuming no change. The 95% interval for that gain runs from −0.2 to 6.4, so this sample does not settle whether it is real.** Its error is close to the noise in the ticket data (12.5 points), so this kind of test leaves little room to show further improvement.

Points are 100 × the change in the logarithm of weekday taps, relative to similar routes whose service did not change. For small changes they are close to percentage points. They are not a percentage accuracy.

## Results on unseen routes

| Model | All (37) | Frequency only (33) | Stops moved (4) | Gain of integrated, all [95%] |
|---|---|---|---|---|
| **Integrated: service elasticity, plus agents where stops moved** | **13.0** | 11.3 | 26.8 | |
| Fitted service and coverage | 13.5 | 11.3 | 32.2 | 0.5 [−0.9, 1.9] |
| Fitted service elasticity | 13.6 | 11.4 | 31.5 | 0.6 [−1.0, 2.1] |
| Catchment rule used before | 13.9 | 11.5 | 34.0 | 0.9 [0.0, 1.9] |
| Full-day agents, rescaled | 14.2 | 12.5 | 28.4 | 1.2 [−1.6, 3.8] |
| Frozen morning commute model | 14.2 | 12.8 | 25.7 | 1.2 [−1.7, 4.0] |
| Frozen full-day agent model | 14.3 | 12.6 | 28.2 | 1.3 [−1.6, 3.9] |
| No change | 16.1 | 13.9 | 34.5 | 3.1 [−0.2, 6.4] |

- The gain over the catchment rule rests on one route. Without the 6142 extension it is 0.7 [−0.1, 1.6]. This check was added after the results were seen.
- The two frozen models are the previous generation, run unchanged. The new model has not been shown to beat them.
- 81% of outcomes fell inside the 80% ranges and 95% inside the 95% ranges.
- On routes above 1,000 taps a day (24, chosen after the results) the integrated error is 8.4 points, against a noise level of 9.6.
- Before opening, the record stated an expected gain of 2.8 points with a standard error of 2.5. The sample was known to be small.

Development routes give the larger sample, cross-validated by ticket group: 274 changes, 18.3 points against 21.1 for no change, a gain of 2.8 [0.9, 4.7]. These routes were used to choose the model, so they are weaker evidence.

## What was wrong with the earlier tests

1. **Noise was never measured.** The peer comparison used by earlier studies reports an average "effect" of 14 to 26 points on routes where nothing changed. The best full-day error, about 28, was being compared with a floor of about 25. Differences of one or two points between models could not be seen.
2. **Some service changes were not real.** Archived timetables sometimes publish the same trip twice, for whole networks in June 2024 and September 2023. Of 290 detected frequency changes, 114 were caused or distorted by this or by partial calendars. Few earlier published cases were affected (2 of 89 in the shifts, journeys and full-day samples).
3. **Test routes were reused.** The same groups appear across studies as targets and controls. The registry now records each use.

## Audit

Works: reproducible locks with hashes, timetable routing across 13 archived months, survey-based full-day population, ticket archives with fixed windows.

Approximate: jobs are private-sector only, by municipality, placed with facility points. Route-choice weights are assumed. Only weekdays are simulated. Two itineraries per trip. A route has a median of about seven expected riders in the full-day sample.

Duplicated: eight study packages repeat the same select, forecast, score and report steps.

Disconnected: capacity, learning, congestion and disruption modules run in demos and are not part of any historical test.

Leakage risks: the years study read November counts for all groups. The line list holds only lines still active today, so withdrawn routes are missing.

Highest-impact next steps: outcomes with less noise (stop-level rail validations, whole-corridor totals), detection of split and replaced lines, and agents that overestimate suburban trams. An earlier version asked for a stronger response to frequency. That was wrong, see Refitted agents.

## Method

- **Data.** Île-de-France Mobilités timetables, 13 snapshots from June 2023 to June 2026 plus September and November 2026. Surface ticket validations for the same windows, published up to June 2026. INSEE population and commuting, the national travel survey and facility data through the frozen models.
- **Change.** A service level that holds within 10% for two snapshots before and two after, with either moved stops or at least 15% more or fewer distinct weekday trips.
- **Observed effect.** Growth of the route over one year, spanning the change, minus growth of unchanged routes. Peers are the same operator's routes, shrunk toward the region. The effect averages all available year pairs. Unlike a full synthetic control, this uses the same weights for all routes of an operator.
- **Checks.** On 6,486 route-years with no change the method misses by 14.4 points on average, median 8.3. In the years before their change, development routes moved −2.6 points a year against peers (standard error 1.9), and test routes +4.0 (3.5).
- **Calibration.** Robust ridge regression on development routes only, with no intercept. Integrated: 0.35 × log service change, plus 0.48 × log change in simulated riders where stops moved. Ranges come from cross-validated errors, scaled by route size.
- **Leakage prevention.** 80 groups never used as a target were set aside by a hash of their identifier before any count was read. Counts for them were readable only up to the base period. Scoring requires the sealed forecast. One change was dropped because an earlier study had opened its window as a control.
- **Uncertainty.** 20,000 resamples of whole ticket groups. Seven comparisons are shown without correction. Two were named in advance: no change and the catchment rule.

## Where it failed

- **6142 Vélizy Vallées, Spring 2026 extension.** Predicted +29%, observed +185%. The line gained four stops and 37 runs. Taps went from 524 in January to 1,693 in June. Every model missed it. The cause has not been established.
- **2253 Marne-la-Vallée, June 2024.** Predicted −21%, observed −54%. The timetable shows a split: line 2254 appeared with 15 runs on 97% of the same stops.
- **19 Poissy - Les Mureaux, January 2025.** Runs fell from 77 to 42 and taps did not move.
- Five of 42 changes were not scored: two had fewer than 50 taps and three had no usable counts.

## What did not help

| Tried on development routes | Error | Kept model |
|---|---|---|
| Sampling 90 expected riders per route instead of 7, two itineraries (moved stops) | 19.6 | 19.7 |
| The same with three itineraries | 19.6 | 19.7 |
| The same with one itinerary | 20.0 | 19.7 |
| Correction for split lines (all changes, exploratory, no packaged command) | 18.7 | 18.3 |
| Agents on pure frequency changes | 13.9 | 12.8 |

More sampling and more alternatives did not reduce the error, so the simulator's sample size is not what limits it. Peak service, very infrequent routes and competing lines had effects that could not be told apart from zero.

## Next test, already locked

The same record holds forecasts for 77 changes between June and September 2026, 57 of them with moved stops. Their counts are not published. `citysim.evidence.register.prospective` scores them once September 2026 is available. The only proof of the lock date is this folder. Commit it to give it an independent timestamp.

## New rail lines

**The main forecast failed this test. On four new trams it was off by a typical factor of 1.66, against 1.26 on existing trams. A simple fit on runs and catchment did better, at 1.29.** The forecast was locked (`79a9d4ae7de8`) before the counts of these lines were read for this test. Four lines are too few to rank models reliably.

| Weekday taps | T9, June 2023 | T10, June 2024 | T12, June 2024 | T13, June 2023 | Typical factor |
|---|---|---|---|---|---|
| **Counted** | **60,249** | **16,779** | **8,499** | **5,878** | |
| Fitted runs and catchment | 56,385 | 22,666 | 13,605 | 7,043 | 1.29 |
| Main: mean of that fit and the agents | 55,635 | 24,386 | 20,644 | 11,804 | 1.66 |
| Official projection, converted to taps | 38,038 | 12,679 | 20,287 | 10,651 | 1.74 |
| Typical taps per tram run | 47,705 | 33,106 | 20,461 | 14,024 | 1.95 |
| Full-day agents, one scale | 54,895 | 26,238 | 31,326 | 19,784 | 2.15 |

The typical factor is the exponential of the mean absolute log error. The 80% range held for two lines of four, the 95% range for three. T12 fell outside both.

- **Where it failed.** The agents overestimate lines with few runs: 3.7 times on T12 (178 runs a day) and 3.4 on T13 (122), but under 1 on most lines above 400. The rank correlation between their error and runs is −0.84 over 13 lines. It was already −0.69 on the nine existing trams, so the choice of main model missed a visible warning. Adding a frequency term after the fact cuts the agents' error from 2.15 to 1.51, still behind the simple fit. That check used opened results and is not a validation. Low frequency turned out to go with the error rather than cause it, see Refitted agents.
- **Growth after opening.** T12 reached 11,203 taps in June 2025 and T10 19,422 in June 2026. Part of the overestimate is that new lines take time to fill.
- **C1 could not be scored.** No published ticket file names the cable car. The agents forecast 8,374 taps a day and the converted official projection is 5,579. Models based on tram runs do not apply to its ten-seat cabins.
- **Buses near T10 and T12.** Nine routes lost 28 points on average and the forecast said 8. Its error was 24 points against 28 for no change. This part is not blind: the earlier study had loaded those counts. The bus response was fitted on few routes close to a new line.

How it was done: models were fitted on nine existing trams and about 1,000 bus routes in June 2023 and June 2024. Each tram was predicted without itself, and the model with the lowest error there became the main one. Forecasts use the timetable that actually ran, so they test demand, not planning.

Limits:

- T12 and T13 are counted at stations. At Massy only the increase since June 2023 is counted, because the gates are shared with the RER C. One small T13 stop, Bailly, had no usable count. T13 taps at its Saint-Germain, Saint-Cyr and Saint-Nom stations fell sharply by June 2024, which looks like a change in counting, so its later years are not used.
- T9 counts were in a local cache before the lock, though no model or report used them. T10, T12 and T13 had not been loaded.
- The model's author may know public ridership figures for these lines from training. All forecasts come from fitted code with no manual adjustment.
- Official projections are passengers a day. They were converted with 0.51 taps per passenger, the median of existing trams, from Wikipedia figures citing OMNIL. The four lines had different projection dates and horizons.
- After the lock, `openings.py score` stored the counts and then failed to print them. The file is unchanged because its hash is in the lock. Use the command under Replay to see the results.

These four lines are now opened and must never be called unseen again.

## Refitted agents

**The refitted agents are better on routes held out from fitting, but they still overestimate T12 and T13 about three times. For a new line, use runs, catchment and agents together, not the agents alone.**

| Typical factor | 300 bus routes held out | Nine existing trams, each left out | T9, T10, T12, T13 (already opened) |
|---|---|---|---|
| Runs and catchment | 1.54 | 1.41 | 1.26 |
| Frozen agents | 1.97 | 1.33 | 2.32 |
| Refitted agents | 1.71 | 1.29 | 2.07 |
| **Main: runs, catchment and refitted agents** | **1.49** | **1.29** | **1.44** |

Adding the agents to runs and catchment cuts the log error on held-out buses by 0.031 [0.015, 0.047]. On the four new trams it made the forecast worse. Those lines were open before this work and motivated it, so that column is not a test.

- **The first diagnosis was wrong.** Agents do not ignore frequency. On 57 past frequency changes, riders rose about 3.7% for 10% more runs [1.8, 5.8]. The frozen agents gave 7.1%. The refitted agents give 7.4%, so this part is not fixed. For frequency changes keep the fitted service elasticity.
- **What was missing.** Agents did not know whether a traveller lives in Paris, the inner ring or the outer ring, which decides much of car use. They also left at one exact minute and took whichever vehicle came next, so riders followed departures whatever the waiting penalty was.
- **What changed.** Transit use now depends on home region, fitted on the travel survey. Travellers may leave 15 minutes earlier or later. A line is compared with the best option without it. Five weights were fitted on half the bus groups and half the past changes: a service slope of 0.63, 0.81 minutes per minute of headway, 17 minutes per change, 29 minutes of spread between options, and almost nothing for leaving early or late.
- **Route changes.** With the new agents the error on 217 development changes with moved stops is 19.6 points instead of 20.4, a gain of 0.8 [0.0, 1.5]. On the 37 changes already opened it stays at 12.3.
- **Cost.** The transit choices of the travel survey are matched slightly worse by the weights fitted on tickets (Brier score 0.157 against 0.142 with the old weights and home region).

The weights came from training routes only, but the shape of the model was chosen after looking at some held-out scores. The trams set the scale of the agents, so they are a weaker check than the buses. New lines also need time to fill, which no model here represents.

**Locked and unseen** (`b0e77387ee60`): 9,218 taps a day on the C1 cable car in June 2026 from the agents alone, and the 77 changes between June and September 2026. On 29 December 2026 the counts for July to September 2026 were not published. `citysim.evidence.response.later` scores them.

## Not done

Employer-level jobs, weekends, crowding and capacity in the historical test, disruptions, gradual adaptation, road congestion and joint calibration on several outcomes. The study packages were not merged. There is no test of metro or RER forecasts.

## Replay

From `Tools/Experiments`, with the research environment active:

```sh
python3 -m unittest test_evidence
```

Rebuild the forecast from raw data into a new folder (about 4 minutes):

```sh
python3 -m citysim.evidence.study forecast /tmp/evidence-replay
```

Score it:

```sh
python3 -m citysim.evidence.study score /tmp/evidence-replay
```

Show the new-line results:

```sh
python3 -m citysim.evidence.register openings
```

Rebuild the refitted agents (about 6 minutes) into a new folder:

```sh
python3 -m citysim.evidence.response forecast /tmp/response-replay
```

The reference forecast starts with 46f8b2c70ac4. The test routes are now opened, so they must never be called unseen again.
