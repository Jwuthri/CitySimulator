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
