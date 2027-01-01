# Phase 38 · Five million residents

This follows [phases 34–37](PHASES-34-37.md). The benchmark starts a dense Eastbank city with 5,000,000 residents and 2,861,950 workers. Each day advances the clock, runs transport, renders the city offscreen and records the transition to the next day. The 365 timed days exclude the later save checks.

## Employment

A vacant shop can attract a tenant if nearby retail earnings are positive and local orders reach three quarters of the usual threshold. The connected market must cover normal sales across all shop posts, including the empty premises. Nearby job seekers must cover existing vacancies and the proposed crew. A prospective tenant waits a month unless a profitable parent can support a branch. Service access, staffing forecasts, damage and repeat failure rules still apply.

An initial isolated year with this change ended with 2,960,553 workers, down 26,205 against phase 37. At day 365 shops employed 2,595,689 people. Factories employed 337,777 and had 41,124 posts in closed firms. The city still had 108,579 people actively looking for work. Every one of them had seen openings too far away for the pay.

Two changes address that mismatch. Both apply only to street networks where applicants passed over open posts because of travel time and pay. Firms use the preceding roster. Residents comparing jobs use the current round of hiring.

- Factories with less than half a crew and lost orders at their service limit can bid up pay by five points each weekly review through a 20% premium. They need cash to cover eight more weeks at the projected loss after the raise. The faster review excludes downturns, closed firms and player-controlled hiring or wages. Normal rules govern further raises.
- People already employed who are due to compare jobs get one nearby lead when more than eight employers are recruiting. The search uses connected travel times, then compares the actual journey, pay and shift against the existing alternatives. An offer must still clear the usual improvement threshold. Job seekers get first choice.

## Loading and midnight

The short profiling run spent roughly eleven seconds per load rebuilding the city view. On large eligible saves, the loader now prepares the saved camera view and a buffer first. It queues unseen blocks by distance, reprioritizes them if the camera moves and builds them within the normal frame budget. The stress test checks the visible area on both reloads and separately forces all remaining blocks to finish after resuming play. This measures the outstanding work. Background streaming during normal play can take longer.

Residents and household accounts can be restored together. The loader preallocates the family registry and waits for transit before the first census on complete large saves. Older or incomplete saves and regional cities retain the initial census path.

Street appointments are collected in contiguous ranges of residents. The ranges are joined in roster order before assigning seats and reserving priority visits. The test compares the restored schedule against a serial pass. Timings now separate housing from street appointments within the wait for accounts. A full midnight transition spans many rendered frames.

## Isolated year on the rebuilt Mac player

The economy suite passed, including two repeated five-year town simulations, housing, labor, business competition, transit, saved tables and a day 112 replay with 17 worker threads and with none. A broader version of the recruiting change had failed the shop competition check. With the network restriction the unchanged test recorded 2,856 orders without the rival and 1,438 with it.

The runner completed the checks, built the shared app and ran the signed player in sequence. It recorded one player PID and zero competing Unity editors or players across 280 process samples. The assembly hash and code signature matched before and after. The player rendered at 1600 × 960 with 2× MSAA on an Apple M5 Pro. This tests synthetic Eastbank with a moving camera. Live Paris and interactive input latency are outside this run.

### City outcomes

| Measure | Phase 37 day 365 | Phase 38 day 180 | Phase 38 day 365 |
| --- | ---: | ---: | ---: |
| Residents | 5,107,131 | 5,134,468 | 5,133,883 |
| Employed | 2,986,758 | 3,084,938 | 3,057,586 |
| Jobless | 92,208 | 9,412 | 38,048 |
| Jobless share of workforce | 2.99% | 0.30% | 1.23% |
| Looking for work | 87,245 | 3,882 | 28,021 |
| Open positions | 4,981 | 19,303 | 4,718 |
| Households paying over 30% for housing | 378,572 | 363,262 | 402,398 |
| Temporary lodging | 174 | 21 | 138 |
| Treasury | 343,264,207 | 175,454,089 | 316,252,360 |

The city finished with 195,636 more workers than at startup and 70,828 more than phase 37. Employment peaked at 3,087,268 on day 207 and then fell by 29,682. From the nearest sector audit on day 210 to year-end, retail employment fell by 31,728 as shops lost 25,691 posts and closed premises accounted for 8,330 more posts. Factory employment grew by 3,253 over that interval. Only 1,160 factory posts were in closed firms by the final audit, down from 41,124 in the initial phase 38 year.

Joblessness ended below the 2–4% design range. Of 38,048 without work, 10,027 could not start and 28,021 were looking. All active seekers saw offers too far away for the pay. Even if all 4,718 openings could be filled immediately, the remaining shortfall would be 23,303 posts. These comparisons include other changes in the shared project, including commercial rents, pay and hiring rules. They cannot measure the effect of an individual change.

Housing burden fell from 22.10% at startup to 19.52% of 2,061,511 households, higher than phase 37's 18.46%. Of 138 in temporary lodging, 12 had arrears and the audit could not classify the other 126. The treasury had no debt. The year recorded 20,577,884 transport tickets, zero missed legs and zero overdue cases at all 13 audits. Peak Unity memory at those audits was 18,254 MiB.

### Performance and save checks

| Measure | Phase 37 | Phase 38 |
| --- | ---: | ---: |
| Mean full midnight transition | 1.668 s | 1.154 s |
| Longest full transition | 3.448 s | 2.912 s |
| Days over two seconds | 41 | 17 |
| Midnight frame p95 / p99 | 8.0 / 11.8 ms | 8.2 / 16.0 ms |
| Longest midnight frame | 61.4 ms | 46.9 ms |
| Longest daytime frame | 69.1 ms | 110.3 ms |
| Autosave / manual save | 5.291 / 4.720 s | 5.579 / 4.490 s |
| Reload days 365 / 366 | 14.562 / 15.751 s | 4.181 / 5.257 s |

The mean rollover fell by 31%. Median rollover was 1.033 s. The one-second mean and two-second maximum goals remain open. All 12 monthly settlements and the first five weekly moving days exceeded two seconds. Day 210 spent 1.466 s settling housing and 99 ms preparing visits within a 2.912 s transition. Moving took 1.776 s on day 14.

Of 59,563 midnight intervals, none reached 100 ms. Only day 358 exceeded 33 ms. Frame 3 coincided with a garbage collection, 0.0 ms of polling and 0.3 ms of replay. The trace cannot attribute all 46.9 ms to collection. The p99 worsened even as the maximum fell. Of 4,727 daylight intervals, one reached 100 ms. On the first morning, 92.8 ms elapsed before response processing and traffic took 15.3 ms. These are separate from the rollover measurements.

Main-thread capture took 29 ms for autosave and 22 ms for manual save. Autosave missed the five-second target. Both reloads met ten seconds to the checked camera view. The prior build constructed the entire view during loading. The new build deferred 15,604 blocks each time. After play resumed, forcing the remaining 15,602 blocks to finish took another 9.574 s. The test verified the resumed state through day 367 and matched 9,087,770 appointments across 5,132,971 residents in serial order. Unity logged 18 thread finalization warnings after the completion marker.

## Reproduction

Run from the project root with no other Unity jobs. The runner reserves both shared slots, waits for a quiet interval, checks the economy, builds the app and monitors the player.

```sh
python3 -u Tools/isolated-decade.py --offscreen --five-million --reserve-first
```

Local evidence is in `Build/Isolated5M/20261231-170832/Results.md`. The initial phase 38 year is `20261231-164053`, the short loading profile is `20261231-161927` and the phase 37 baseline is `20261231-151338`. Logs and checksums identify the tested build even if a later build replaces the shared app.

## Follow-up on retail, frame timing and saves

This follow-up uses short runs only. The 365-day figures above describe the earlier build. The new tests cannot establish the late-year employment trajectory or rule out rare pauses.

### Changes

- On renewal, a shop with at least 20 trading days, customers and 80% staffing can seek a lower rent if it earns money before rent. The proposed rent is 85% of average daily earnings before rent, subject to a floor of half the neighborhood asking price. The shop keeps the lower of that offer and the ordinary renewal. The calculation leaves the existing cash balance and losses intact. The retail audit estimates how many workers are at firms with losses before and after rent using the current rent and the last completed month.
- The lease checks include nine successive renewals at 100 daily operating earnings and an asking rent of 144. The shop reaches 85 and keeps a margin. Separate cases cover the floor, weak staffing, losses before rent, normal increases and factories.
- Monthly occupancy scans visit each household once. Posting a bill skips the building stress calculation when the household contribution is unchanged. The moving market reuses its working list and publishes a separate array for snapshots.
- Large cities scan buildings in batches of 512 while replaying the previous scene. The same budget applies after an incident. A synchronous refresh processes the remaining buildings. The history pass compares lots in parallel and records changes in order. Continuity, civic decisions and monthly accounts can finish on separate frames.
- Save capture partitions residents and households, preserving the original order of hospital handovers, shifts and commuters. On macOS the system DEFLATE encoder writes the same THB2 gzip members using reusable buffers. The editor compares the decoded result to the legacy representation and exercises malformed input. Autosave time includes capture, writing and the overlapping calendar transition. The log reports the write separately.

### Focused verification

The final signed build completed 36 days in a five-million-resident Eastbank city and resumed through day 38. The economy suite passed, including the nine-renewal case, the shop competition comparison, housing settlement and the day 112 replay with and without worker threads. The runner recorded one player PID and no other players or Unity editors in 55 samples. The application signature and assembly hash matched at both ends.

| Measure | First 36-day check | Final 36-day check |
| --- | ---: | ---: |
| First day at 8 a.m. | 45.1 ms | 40.2 ms |
| First day at 11 a.m., including fire response | 48.2 ms | 21.0 ms |
| Worst daytime frame | 52.5 ms | 40.2 ms |
| Worst midnight frame | 35.5 ms | 22.9 ms |
| Day 30 midnight peak | 35.5 ms | 22.3 ms |
| Mean full midnight transition | 1.377 s | 1.388 s |
| Worst full transition | 3.110 s | 3.054 s |
| Autosave including concurrent simulation | 4.110 s | 4.149 s |
| Manual save | 3.295 s | 3.432 s |

Both short checks include the new lease and save code. The final check also splits incident updates and service settlement. All 36 employment and population counts matched each other and the corresponding days in the original phase 38 year. The two short runs' day 30 and 36 audits matched except for memory. The city finished day 36 with 5,102,913 residents, 3,013,619 workers and 2,593,910 retail workers. The first month contained no commercial rent charges. Day 35 was the first rent review. This window provides no evidence of a late-year employment gain.

Of 5,902 midnight intervals, none reached 33 ms. The 8 a.m. frame still spent 24.2 ms rendering and 13.6 ms on traffic. Five moving days and the monthly settlement exceeded two seconds across many frames. For context, the original phase 38 build averaged 1.289 s across the same 36 days, with a 21.5 ms peak midnight frame and a 110.3 ms first morning peak. The new midnight timing includes building preparation that previously ran after the transition. Other shared rendering changes also landed between builds.

Autosave captured the city in 417 ms with a 36 ms initial main-thread step. Writing took 3.738 s. Both reloads verified the saved camera in 4.225 and 4.714 s. Forced completion of offscreen blocks took another 9.266 s after resuming. The appointment check matched all 8,936,299 entries in serial order. Transport recorded 1,749,904 tickets and no missed legs. Unity emitted 18 thread finalization warnings after completion.

Use the short command below to include the first monthly settlement and rent review. Local results are in `Build/Isolated5M/20261231-231812/Results.md`. The earlier 36-day check is `20261231-230303` and the eight-day check is `20261231-224624`.

```sh
python3 -u Tools/isolated-decade.py --offscreen --five-million --reserve-first --days 36
```
