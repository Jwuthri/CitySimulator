# Tidehaven phases 34–37

These changes follow the [first five-million-resident year](PHASES-31-33.md). Eastbank is a dense synthetic city. The smaller towns exercise construction, local hiring, empty lots and situations where orders or workers are scarce.

## 34 · Keep a lease before a missed bill

For a tenant who cannot meet this month's bill even after using savings, the landlord checks whether a twelve-month lease can cover living expenses and repay existing arrears. The new rent must be lower than the existing contract, at least 40% of the asking rent and at most 45% of net income. The calculation allows a buffer of up to 100 for changing expenses. The city recalculates rent aid before collecting the revised amount. Deposits and outstanding debts stay on the books.

The standard lodging allowance has a cap of 900 and an income cutoff of 5,000 for one or two people. Each of up to six additional members raises the cap by 150 and the cutoff by 300. A household can receive up to 450 above the standard cap when the minimum rent would exceed the cash available after essentials and travel, or exceed 45% of net income. The supplement follows the same income taper. Temporary and permanent tenants use the same calculation. An existing notice continues on its original repayment and eviction schedule.

## 35 · Hiring near home

- Weekly reviews compare seekers with vacancies in each zone. A profitable firm can reopen affordable posts faster if nearby workers are available. A financed branch can recruit a week sooner at a failed business with utilities and local applicants.
- A network with at least three recruiters can pause excess vacancies after allowing for two openings per seeker and a vacancy reserve. The firm keeps every employee, at least one opening and at least half its full positions. Manual terms and hiring remain under player control. The business history and street card explain a pause.
- Larger markets distribute voluntary competitive exits across eight weekly groups of addresses. A fixed firm count yields the same total exit budget per eight weeks. Small markets retain their eight-week review. Firms still close immediately on insolvency.

## 36 · Transport decisions

Bus waits follow the line headway. Route choices account for the previous crowding estimate on each direct or connecting service and excess road delay near both ends of a trip. Changes in the forecast invalidate cached choices. Seat bookings still use physical journey times. A parking manoeuvre spanning midnight occupies the bay on both sides of midnight. Another driver can enter exactly when it clears.

## 37 · Frame time and persistence

The street visit index uses an array of destination heads and reads residents by reference. Waste warnings use the existing daily ledger pass. The stress test independently compares the warning inputs with the construction survey. Monthly settlement reuses ownership and renovation data for each building.

Pedestrian signal geometry is prepared at load. During passive midnight replay, the simulation publishes accounts, workforce changes, services and lodging in separate steps. A click, save or shutdown that needs current data finishes the same pending steps in order.

Large cities write version THB2. The save worker compresses metadata alongside independent ranges of residents, households, families, social bonds, tiles, firms and property records. Each group of at most 24 parts uses up to twelve workers and writes in deterministic order. The current reader accepts THB1 and the original gzip JSON saves. Older players cannot read THB2. The editor checks the save formats, a truncated file and a roster crossing the 65,536-record boundary.

## Editor checks

Two small towns each produced the same results across two five-year simulations. The optimized weekly search matched the reference for 202 moves, 19 couples and 149 purchases. In the pay test, a firm offering 25% more attracted 44 people against 18 on base pay. The economy matched through day 112 after reload with 17 worker threads and with none.

The suite also checked lease affordability and arrears, firm closures and replacement, slow and crowded buses, transfers, recovery after overload, traffic, parking and save compatibility.

## Five-million-resident year

The signed Mac player completed 365 days in Eastbank, then loaded the day 365 and 366 saves and advanced to day 367. All 382 process samples recorded one player and no competing editor or player. The signature and game assembly hash matched before and after. The camera moved offscreen at 1600×960 with 2× MSAA on Apple M5 Pro. This covers accelerated play in a synthetic city. It does not measure interactive controls or Live Paris.

| Measure | Opening | Day 180 | Day 365 | Previous phase 33 day 365 |
|---|---:|---:|---:|---:|
| Residents | 5,000,000 | 5,113,734 | 5,107,131 | 5,119,959 |
| Employed | 2,861,950 | 2,976,912 | 2,986,758 | 2,977,320 |
| Jobless, including those resting | 150,869 | 104,768 | 92,208 | 84,375 |
| Households spending over 30% on housing | 443,622 | 387,391 | 378,572 | 394,316 |
| Households in temporary lodging | 0 | 31 | 174 | 723 |
| Treasury | 325,000 | 190,400,629 | 343,264,207 | 722,665,546 |

- **Housing.** Temporary lodging ended 75.9% below the earlier year and met the goal of fewer than 200 households. Of the 174 remaining, 16 had arrears and the audit could not distinguish the reasons for the other 158. All had a unit. Housing burden fell to 18.46% of 2,051,291 households, compared with 19.16% in phase 33. The treasury finished lower, with zero debt. Multiple systems changed between versions, so these differences cannot be attributed to one policy.
- **Employment.** The city gained 124,808 employed residents over the year and ended 8,883 below the day 98 peak. Joblessness fell from 5.01% to 2.99% of employed plus jobless residents, within the 2–4% goal but above the previous 2.76%. There were 4,963 resting and 87,245 seeking work against 4,981 openings. The model flagged every active seeker for travel distance relative to pay. Improving service alone cannot close that gap.
- **Transport and care.** The 365 nightly booking snapshots recorded zero missed legs across 23,087,180 bookings. All 13 audit dates passed with no overdue care. The highest Unity allocation at an audit was 18,240 MiB. Startup reached 18,421 MiB.

| Timing | Phase 33 | Phase 37 |
|---|---:|---:|
| Midnight frame p95 / p99 | 9.9 / 20.9 ms | 8.0 / 11.8 ms |
| Worst midnight frame | 70.7 ms | 61.4 ms |
| Worst daytime frame | 79.2 ms | 69.1 ms |
| Whole rollover mean / p95 / worst | 1.795 / 3.040 / 4.400 s | 1.668 / 2.408 / 3.448 s |
| Median moving day / other days | 2.874 / 1.543 s | 2.030 / 1.538 s |
| Autosave / manual save | 11.527 / 10.552 s | 5.291 / 4.720 s |
| Reload days 365 / 366 | 18.509 / 21.160 s | 14.562 / 15.751 s |

### What remains

- None of 86,519 midnight or 5,912 daytime intervals reached 100 ms. The worst midnight frame stayed below 33 ms on 364 nights. Day 365 reached 61.4 ms on frame 220 with 0.0 ms polling, 0.3 ms replay and no recorded collection. The cause is unresolved. The first morning reached 69.1 ms.
- Compared with the preceding phase 37 run, separating publication steps brought the maximum polling time down from 32.4 to 13.6 ms. Day 77's peak interval fell from 39.3 to 17.6 ms. Daily employment and population matched on all 365 days. All 13 audit rows matched apart from memory usage.
- Mean rollover exceeded the one-second goal. 41 rollovers exceeded two seconds. Day 210 spent 2.067 s waiting for accounts. Day 14 spent 1.810 s on moves. These times span many rendered frames.
- Manual save met the five-second goal. Autosave missed it by 291 ms. The main-thread capture times were 19 and 40 ms respectively. Both loads exceeded ten seconds. Decoding took 0.901 and 1.035 s, rebuilding took 13.661 and 14.716 s. Unity logged 18 thread finalization warnings after the completion marker.

## Reproduction

Run the following command from the repository root. It checks the economy and transportation, builds the shared Mac player, verifies its signature, then runs the rendered year with save and load checks. Adding `--days N` selects a different duration.

```sh
python3 -u Tools/isolated-decade.py --five-million --reserve-first --offscreen
```

The run directory under `Build/Isolated5M` contains editor and build logs, the process trace, the player log, both signature checks, the audit CSV and daily timings. Measurements of complete rollovers include many rendered frames. They should be compared separately from render-to-render intervals.

The local evidence is in `Build/Isolated5M/20261231-151338/Results.md`. The preceding phase 37 run was `20261231-145449` and the phase 33 baseline was `20261231-114854`.
