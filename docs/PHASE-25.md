# Tidehaven · Phase 25 proposal · 175–182

**Can the next street pay for the services it needs?** Give the player two complete plans for the same land. Show the cost of opening each one, how many homes and jobs need to fill, and the first service likely to run short. Check that advice against the first bills.

This continues [Phase 24](PHASE-24.md). The [regional campaign](PHASES-22-30.md) has separate numbering. Planning only.

## The decision worth improving

In the [Phase 24 ledger](../Build/Block24/streets.csv), the residential-heavy town with the closer founding yard paid **$47/month for roads whether it bought four titles or sixteen**. Both purchases ended with no missed collections or backlog. The smaller purchase made the monthly deficit worse. The larger one improved it.

| Day 720 after decision | Wait | Buy 4 | Buy 16 |
|---|---:|---:|---:|
| Purchase cost | $0 | $975 | $1,460 |
| Additional occupied frontage across both streets | — | 64 m | 224 m |
| Income rate | $61 | $79 | $127 |
| Road upkeep | $20 | $47 | $47 |
| Other service upkeep | $312 | $312 | $301 |
| Debt payment at close | $116 | $116 | $116 |
| Recurring result after debt | −$387 | −$396 | −$337 |
| Change against waiting | — | **−$9** | **+$50** |

The larger purchase gained $66 in income against waiting. Roads added $27 and school upkeep fell $11. Show all three changes so the player can check attendance before crediting a cheaper school to better planning. These are observed differences between branches. They do not isolate the effect of each building.

Across 14 matched comparisons, **10 full purchases and 3 small purchases** improved on waiting. These are scenarios, some with identical outcomes, not independent trials. All 28 purchases added occupied frontage. None met the three-month sustainability target. All 168 samples had negative operations before debt, zero property receipts, zero emergency borrowing and zero unexplained cash.

The [closest result](../Build/Block24/Results.md) still lost $229/month and missed 160 waste units on day 720. Even removing the entire $138 power and water bill on paper would leave a $91 deficit at that occupancy. The best purchase with no missed pickups or pile that day lost $314/month. That is why this phase tests both **the cost of serving land and the income it can support**. Keep prices and tax yields fixed through the first comparisons.

## What the reference still does better

I reviewed the [README](../Citystate%20Metropolis/README.md), all 100 reference images across 17 topics and 25 archived Tidehaven images from [parcel tools](../Build/ParcelTools/ToolsDiagonal.png), [block reviews](../Build/Block22/smoke/1600/156-Services.png) and [planning](../Build/PlanningHUD/Outlook.png). The reference shows one early city. The Tidehaven captures predate the latest street controls. I checked those in source without launching the game.

| What the screenshots show | What exists in Tidehaven | Remaining gap |
|---|---|---|
| [Early budget](../Citystate%20Metropolis/images/09-economy/budget-early_12m54s.jpg) at −63 and [later budget](../Citystate%20Metropolis/images/09-economy/budget-later_47m54s.jpg) at +2,334. Each has group revenue and separate service bills. | [Budget](../Assets/Scripts/Budget.cs) already has nine rates, debt and staffing scenarios. [Departments](../Assets/Scripts/DepartmentLimits.cs) covers education, health, police and fire. | The main budget combines networks and services. It takes several views to see which cost changed, where it arose and whether operations improved. |
| [Water site](../Citystate%20Metropolis/images/07-services/water-station-lot_16m06s.jpg), [resource gauge](../Citystate%20Metropolis/images/02-hud/resource-gauges_18m42s.jpg) and [staffed school](../Citystate%20Metropolis/images/07-services/service-panel-capacity-expand_46m36s.jpg) make size, usable output and funding visible. | [Site economics](../Assets/Scripts/Catalog.cs), [local supply](../Assets/Scripts/NetworkLimits.cs), [funding controls](../Assets/Scripts/ServicePanel.cs) and [linked works](../Assets/Scripts/BlockWorks.cs) exist. | Show the least expensive feasible opening size or funding step for the selected street. Keep planned construction, opening dates, access and capacity visible together. |
| [Diagonal lots](../Citystate%20Metropolis/images/04-zoning/lots-on-diagonal-road_22m48s.jpg), [infill](../Citystate%20Metropolis/images/04-zoning/infill-back-to-back_14m18s.jpg) and [worker shortages](../Citystate%20Metropolis/images/08-problem-icons/missing-workers-tooltip_45m48s.jpg) show land use and its consequences on the map. | [Stage painting](../Assets/Scripts/StreetPurchase.cs), [service drawing](../Assets/Scripts/BlockDesigner.cs) and [two plans](../Assets/Scripts/StagedBlock.cs) are present. | The two-plan snapshot saves titles and paths. It omits the utility order and held service designs. Opening a different review tab can clear both alternatives. |
| [Demand by group](../Citystate%20Metropolis/images/02-hud/demand-tooltip_19m00s.jpg), [scores](../Citystate%20Metropolis/images/10-stats/stats-screen_44m00s.jpg) and [goal advice](../Citystate%20Metropolis/images/12-milestones/second-star-goals_42m36s.jpg) help explain progress. | [Street accounts](../Assets/Scripts/StreetAccounts.cs) estimates business tax. [Plan balance](../Assets/Scripts/TreasuryChoices.cs) holds current income steady. [Collection history](../Assets/Scripts/StreetCollections.cs) follows delivery. | Distinguish existing income, plausible new taxpayers, relocations and one-off receipts. Explain the first shortfall at the affected address. |

The proposed plan comparison and break-even estimate are Tidehaven design choices. The screenshots establish the player-facing questions, not the reference game's tax formulas. The README's older gap table predates [free shapes](../Assets/Scripts/FreeLots.cs), [lot rules](../Assets/Scripts/LotRules.cs), [office demand](../Assets/Scripts/Simulation/ZoneDemand.cs), [custom streets](../Assets/Scripts/StreetDesigner.cs), [styles](../Assets/Scripts/StyleCatalog.cs), [map generation](../Assets/Scripts/MapDesigner.cs) and [line costs](../Assets/Scripts/LineCosts.cs). Leave rankings, new transit modes and material work for a later review. Visual parity and ordinary player placement remain open questions.

## Build order

### 175 · Reproduce the bill and check money units · S–M

Before changing rules, rerun the six unchanged cases from [StreetChecks23](../Assets/Scripts/StreetChecks23.cs) and the three closer-yard residential choices from [StreetChecks24](../Assets/Scripts/StreetChecks24.cs). At review, 16 of 816 [recorded scripts](../Build/Block24/source.sha256) differed, including daily life, firms, hiring and population. Keep the old ledger intact.

Trace one local permit, sale, recurring property payment and grant through [housing](../Assets/Scripts/Housing/HousingBank.cs), [cash movements](../Assets/Scripts/CashChanges.cs) and the [city ledger](../Assets/Scripts/Simulation/CivicLedger.cs). GDP converts private amounts to municipal units. Housing transfers use a separate local and regional sharing rule. Establish the intended units before judging whether either path needs a correction.

**Pass** — Explain every difference against the archived checkpoints. Reconcile daily accruals, rounding, closing debt payments and cash to the dollar. Test an old save with missing history and a reload halfway through a month.

### 176 · Open the monthly bill from the map · M

From the [cash figure](../Assets/Scripts/Hud.cs), expand the existing budget into roads, power, water, waste, schools, health, safety, transit, other costs and policy spending. For the largest change, show the facilities or stretches of road behind it. Keep current rates, settled operations, property receipts, interest, principal and one-off movements distinct. Reuse [monthly accounts](../Assets/Scripts/MunicipalAccounts.cs) and [accrued rates](../Assets/Scripts/Simulation/NeighbourhoodLedger.cs).

**Pass** — A city with $57,626 cash can still show a $229 recurring deficit in the archived example. A permit, loan or reserve withdrawal cannot turn the recurring line green. Show unavailable history explicitly. Do not reconstruct old staff costs from today's roster.

### 177 · Keep two complete street designs · M

Extend [StreetSnapshot](../Assets/Scripts/RowReview.cs) and [SaveMix](../Assets/Scripts/StagedBlock.cs) to preserve independent connector alignments, utility sizes, held shapes, entrance, planting, pins and funding choices. Keep A and B available while visiting the service brush and cost comparison. Requote both against the same current city before purchase.

**Pass** — Give B a smaller utility and a different connector. Swap twice, cancel a redraw and reset B. A retains its geometry and price. A changed entrance, crew or supply forecast triggers a fresh review. Only the purchased design spends money. One undo restores its linked works.

### 178 · Fit power and water to opening demand · M–L

Use [local loads](../Assets/Scripts/BlockOutlook.cs), [queued openings](../Assets/Scripts/OpeningOutlook.cs) and catalogue rules to compare spare supply, lower funding, expansion and a smaller painted site. Quote the lowest feasible existing funding step with remaining capacity. Show when it would need to rise. Keep the choice with the player.

**Pass** — Protect today's users and funded construction on each network. Reject a distant surplus with no connection. Show any gap before a connector or plant opens. Check the next lower setting, the chosen setting and the first actual bill. Do not count one worker twice or assume a funded post is filled.

### 179 · Show what occupied lots contribute · M–L

Extend [StreetTax](../Assets/Scripts/StreetAccounts.cs) with the actual household bands from [the census](../Assets/Scripts/Simulation/SocialLife.cs) and the business split from [Treasury](../Assets/Scripts/Simulation/Treasury.cs). Compare new arrivals and new jobs with residents moving across town and workers changing employers. Preserve the citywide fractional tax carry. Report shared costs separately.

**Pass** — Reconcile street totals plus the rest of the city to all nine bands. A mixed-use lot can contribute both ways. A move at unchanged tax liability creates no citywide gain. Vacancies, pending permits and unfilled jobs earn no new receipts.

### 180 · Preview the break-even point while painting · L

Add one compact line to the [stage brush](../Assets/Scripts/StreetPurchase.cs) and details to the existing comparison. Show upfront cost, extra monthly cost, likely monthly income range and remaining city deficit. Keep the conservative cash forecast. Compare waiting, the selection and the whole street with the same crew assumption. Use eligible openings, local demand and reachable jobs to bound the estimate. Mark the first blocked lot or limiting service on the map.

**Pass** — Tell the player when even full occupancy cannot cover the extra cost. Distinguish a street that improves the balance from a city that breaks even. Reproduce the shared $47 road bill in the archived four-versus-sixteen case. Keep the camera and selection still. Never book forecast income.

### 181 · Test a recovery plan and explain the first close · M–L

Start with the clean closer-yard layout. Compare filling unused serviced frontage, changing the mix of homes and jobs, adjusting one tax band and making an affordable early repayment, one change at a time. Keep a matched wait for each. Use the existing [first-close comparison](../Assets/Scripts/StreetAccounts.cs) to explain the largest miss by occupancy, tax group, road, facility or debt. Link back to that title, employer or service.

**Pass** — Report the monthly gain and the remaining gap alongside existing residents retained, job transfers, school attendance, customers, arrears and missed collections on both streets. Flag a saving that moved the shortage elsewhere. Show the effect of a repayment on cash and future debt separately.

### 182 · Prove a viable starting neighbourhood · M–L

Repeat the two layouts and three purchase sizes for 720 days after the common decision. Compare each single change before combining the best candidates. If the first two streets are still too small, measure the next occupied frontage needed using existing capacity, then test it with paid construction. Only consider a targeted balance change if normal play cannot reach a viable size. Preserve the unchanged comparison.

**Pass** — Report days 30, 90, 360 and 720. Require additional occupied frontage over waiting, three consecutive positive recurring closes after debt, no emergency credit, continuous power and water, no missed collection or growing backlog during those months and zero unexplained cash. Report each layout separately. If neither passes, publish the smallest gap and the limiting cost or demand before changing defaults.

## Delivery and verification

Keep the map visible and reuse existing controls. No feature flags or reference assets. Preserve existing saves, drafts and historical actuals. Keep the direct-order 64 × 64 tests separate from player evidence. When player testing is authorized, verify a fresh full-size start with player-built roads, services and unforced occupancy. Capture the same bend at 1280 × 720 with large text and 1600 × 960. Check placement, first hire, first close, linked undo and player save/reload.
