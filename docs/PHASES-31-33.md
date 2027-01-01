# Tidehaven phases 31–33

The [group economy](GROUP-ECONOMY.md) now supports a repeatable, rendered Eastbank year starting at five million residents. The December 31, 2026 run completed all 365 days in one signed Mac player.

## 31 · Housing and displacement

- Getting a job or pension no longer removes the whole lodging allowance. The grant covers a shortfall after essentials and transport, up to 900, tapering to zero at 5,000 net income. In a gentrifying neighborhood it covers only households without work. The city books it as a benefit.
- A deposit alone no longer implies a cash-poor tenant can afford a rent increase. After a first missed payment, a landlord can offer six months, then twelve if necessary. The household must be able to repay the arrears in full while paying at least 40% of asking rent and at most 45% of net income in rent.
- Redevelopment displacements take priority, followed by households in temporary lodging. Bids respect the household budget. Voluntary movers skip districts outside their budget before computing routes.

## 32 · Jobs and business competition

A tie in travel-adjusted pay favors applicants with a single available hiring pool. Experienced workers changing trades can carry up to 15 days of credit toward 30 days of training. Firms can raise pay when staffing limits service even with few vacancies. The labor audit separates active seekers, people resting and openings, and records how many seekers found the commute too costly for the pay.

## 33 · Large-city performance and verification

Branch searches visit the relevant rows within the original 48-tile Manhattan radius. Hiring and moving reuse temporary buffers. Quiet large cities divide daytime emergency route planning across frames with a 4 ms budget checked between routes. Input, incidents, saves and changes of city or day can require the batch to finish sooner.

From the project root on the build Mac, run the following command.

```sh
python3 -u Tools/isolated-decade.py --five-million --reserve-first --offscreen
```

The runner reserves the shared build slots, waits for a quiet period, runs the economy checks, builds and launches the player in sequence. It checks for competing Unity jobs, verifies the signed build before and after play, and writes evidence under `Build/Isolated5M/<timestamp>/`. To regenerate the report for this run, use the command below.

```sh
python3 Tools/decade-report.py Build/Isolated5M/20261231-114854/decade.log --residents 5000000 --days 365 --require-saves
```

### Isolated year

| Measure | Opening | Day 30 | Day 180 | Day 365 |
|---|---:|---:|---:|---:|
| Residents | 5,000,000 | 5,097,466 | 5,116,131 | 5,119,959 |
| Employed | 2,861,950 | 2,873,157 | 2,968,668 | 2,977,320 |
| Jobless including those resting | 150,869 | 196,704 | 102,641 | 84,375 |
| Households above 30% housing burden | 443,666 | 459,179 | 396,010 | 394,316 |
| Households in temporary lodging | 0 | 0 | 185 | 723 |

Employment grew by 115,370 over the year but finished 8,109 below its day 71 high. Joblessness fell from 5.01% to 2.76% of employed plus jobless residents. At year end 4,981 were resting and 79,394 were seeking. The model flagged all active seekers for travel cost relative to pay. There were 12,150 openings in the labor audit. Hiring alone cannot absorb that gap.

Housing burden fell from 22.10% to 19.16% of households. An earlier isolated year with partial fixes ended with 5,500 households in temporary lodging and 393,502 burdened. The revised year had 86.9% fewer in temporary lodging but 814 more burdened than that comparison. Of the 723 remaining, 255 had arrears, 79 had insufficient disposable income for the rent floor, and 389 fell outside those two categories. All had a unit. The comparison includes multiple changes and cannot identify the effect of one policy.

| Timed work | Samples | p95 | Worst |
|---|---:|---:|---:|
| Midnight frame interval | 76,405 | 9.9 ms | 70.7 ms |
| Daytime frame interval | 5,184 | 21.9 ms | 79.2 ms |
| Whole rollover across frames | 365 | 3.040 s | 4.400 s |

The Apple M5 Pro rendered a moving camera offscreen at 1600×960 with 2× MSAA. The 416 process samples recorded one player and zero competing Unity editors or players. All 13 audits passed, with no missed transit legs or overdue care at those dates. Both saves reloaded and the simulation reached day 367. Interactive controls and Live Paris were outside this run.

### Regression coverage and remaining limits

- The optimized move search matched the reference for 206 moves, 17 couples and 153 purchases. The branch search matched an exhaustive map scan. Economy reloads agreed through day 112 with 17 and zero worker threads.
- The rival test now clears the same home in both cases. It requires lower three-week volume and lower final market share, allowing a final-day tie. Orders fell from 2,886 to 2,868 and share from 7.7% to 6.6%. Both final days had 140 orders. The independent ward recount now includes the unrest penalty and still requires exact agreement.
- Moving days took a median 2.874 s versus 1.543 s on other days. Day 210 combined 2.031 s waiting for accounts and 1.255 s for moves. The first morning still peaked at 79.2 ms. The route budget cannot preempt an individual route.
- Autosave took 11.527 s to complete and manual save took 10.552 s. Reloads took 18.509 and 21.160 s. Unity emitted thread finalization warnings after the completion marker. These remain open for profiling.
