# Tidehaven · Phase 15 build order

**Can the city afford the next block, and which lots should open first?** Let the player choose real infrastructure, see which homes could sell once it opens, buy a viable first stage and return to the same street for infill. Keep quick purchase available throughout.

## What the evidence changes

I reviewed the [reference README](../Citystate%20Metropolis/README.md), all 100 reference images and both sizes of the 18 Phase 14 views as contact sheets. I checked the [later reference budget](../Citystate%20Metropolis/images/09-economy/budget-later_47m54s.jpg) and [revised block](../Build/Phase14/1280-Fourteen94-3.png) at full size, then traced the numbers through the current sources and [Phase 14 results](../Build/Phase14/Results.md). This is a planning review using existing captures. The reference covers one early build. The proposed rules and tests below are Tidehaven design decisions.

The old gap table understates what works. [Neighborhood](../Assets/Scripts/Neighborhood.cs) already offers free shapes and floor rules. [BuildingStyle](../Assets/Scripts/Architecture/BuildingStyle.cs) supports separate façade bands and roofs. [Catalog](../Assets/Scripts/Catalog.cs) includes a university, landfill and recycling. [LineCosts](../Assets/Scripts/LineCosts.cs) distinguishes boardings from riders. [Treasury](../Assets/Scripts/Simulation/Treasury.cs) already has nine tax bands, debt and emergency borrowing. Keep these systems.

| Phase 14 evidence | What the player still needs |
| --- | --- |
| The [revised block](../Build/Phase14/1280-Fourteen94-3.png) shows $205,092 cash, −$859/month, $137 in block sale receipts and zero unclassified cash. | Explain why cash rose, then show how much recurring expenditure the city can support. |
| [Four connected lots](../Build/Phase14/1600-Fourteen90Linked.png) have utilities for 340 places and just one likely start. All four paid trials originally forecast zero immediate starts. | Separate utility capacity, market eligibility and the date construction might begin. |
| The [bend](../Build/Phase14/1600-Fourteen87.png) reports zero free area alongside an 8 m end gap. The [walk](../Build/Phase14/1600-Fourteen88.png) is 2.4 m wide and reserves 1,024 m². | Show the whole selected area and the land a path actually consumes. |
| On [day 360](../Build/Phase14/1280-Fourteen94-3.png), three listings need 89, 114 and 122 residents. The market shows 75 available for each. | Let the player compare smaller proposals against the same pool. Three separate readings of 75 do not establish demand for 225 residents. |

## 95 · Explain the change in city cash · M

[Early budget](../Citystate%20Metropolis/images/09-economy/budget-early_12m54s.jpg) · [Block ledger](../Build/Phase14/1600-Fourteen92.png)

[BlockSales](../Assets/Scripts/BlockSales.cs) subtracts housing payments when computing unexplained cash. [BlockAccount](../Assets/Scripts/BlockAccount.cs) displays them on a different tab. The revised trial implies **+$177,645** in net citywide housing payments. The visible amounts reconcile as follows.

| Opening | Row | Later edits | City land sales | Taxes | Other operations | Financing | Housing, inferred | Closing |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| $43,583 | −$1,129 | −$3,458 | +$228 | +$3,015 | −$4,554 | −$10,238 | +$177,645 | $205,092 |

Give the HUD, budget and block report one expandable cash breakdown. Distinguish the current monthly rate from actual payments. [HousingBank](../Assets/Scripts/Housing/HousingBank.cs) nets taxes and grants before posting. Capture permit fees, transaction taxes, recurring taxes and aid at source, preserving the city's actual share. Keep private sale prices and city land proceeds separate.

**Pass** — Reproduce the table from recorded transactions. Cross-check [developer fees](../Assets/Scripts/Housing/HousingMonth.cs), resales and same-day grants. Reconcile both a new town and a regional save to the dollar across a mid-month reload. Mark unavailable history on older saves. Check units and duplicate charges before tuning fees.

## 96 · Make saving, repaying and building comparable · M–L

The [reference budget](../Citystate%20Metropolis/images/09-economy/budget-later_47m54s.jpg) shows fund dividends and inflation loss. It establishes neither formula. [MunicipalAccounts](../Assets/Scripts/MunicipalAccounts.cs) tracks transfers and balances. [Budget](../Assets/Scripts/Budget.cs) projects steady operations and debt payments.

Compare keeping cash, depositing reserves and repaying debt over 1, 3 and 12 months. Start with a stated reserve yield below borrowing cost, accrued on daily balances and paid monthly. Show inflation as a separate purchasing-power estimate against a fixed basket of city works. Keep nominal cash intact. Show the lowest projected cash balance and first emergency draw, excluding speculative sales and permit windfalls.

**Pass** — Deposit on day 29, withdraw on day 30, reload and compare against daily accrual. Transfers never count as earnings. Borrowing to deposit cannot make a profit. Exercise the reserve draw, credit ceiling and insolvency. Reuse the same calculation in block quotes.

## 97 · Quote a buildable road and utility connection · L

[Road guides](../Citystate%20Metropolis/images/03-roads/drawing-with-guides_11m30s.jpg) · [Sized water site](../Citystate%20Metropolis/images/07-services/water-station-lot_16m06s.jpg) · [Current choices](../Build/Phase14/1600-Fourteen91.png)

[BlockOutlook.EstimateStage](../Assets/Scripts/BlockOutlook.cs) prices one standard facility per shortage or uses the last eligible utility encountered. New roads are excluded. Let the player select a real expansion, draw a connection to spare supply, or place a sized facility while keeping the block draft. Reuse [StreetDesigner](../Assets/Scripts/StreetDesigner.cs), [FacilityCompare](../Assets/Scripts/FacilityCompare.cs) and the normal placement checks. Show the site, network, required work, upfront price, recurring cost and remaining shortage.

**Pass** — Price a shared road endpoint once. Reject a blocked site, disconnected plant and insufficient expansion. Confirm through the existing tools with a clear list of purchases. Link each confirmed edit to the block exactly once. Cancel and undo without losing the draft or charging for unbuilt work.

## 98 · Show what can start after the works open · L

[Demand groups](../Citystate%20Metropolis/images/02-hud/demand-tooltip_19m00s.jpg) · [Resource gauges](../Citystate%20Metropolis/images/02-hud/resource-gauges_18m42s.jpg)

Today [RowReview](../Assets/Scripts/RowReview.cs) checks current permits while the supply tab counts physical capacity separately. For each option in 97, show **now**, **after committed works** and **after the proposed change**. Reuse [OpeningMarket](../Assets/Scripts/Simulation/OpeningMarket.cs), [PlanningForecast](../Assets/Scripts/Simulation/PlanningForecast.cs) and [ProjectStatus](../Assets/Scripts/Simulation/ProjectStatus.cs). Respect existing construction, older listings, address order, eligible income groups and demand shared across connected streets. Label review delays and the first constraint on each lot.

**Pass** — Freeze demand, connect two networks and compare every projected permit with the first matching simulation snapshot. Repeat with an older competing listing and an oversized lot. Preserve the original quote and explain later changes. Report eligibility separately from actual starts and occupancy.

## 99 · Fit the leftover land and walk around the bend · L–XL

[Back-to-back infill](../Citystate%20Metropolis/images/04-zoning/infill-back-to-back_14m18s.jpg) · [Angled corner](../Citystate%20Metropolis/images/04-zoning/corner-lot-snaps-to-angle_06m48s.jpg)

[BlockFronts](../Assets/Scripts/BlockFronts.cs) measures fitted strips. [StreetFrontLots](../Assets/Scripts/StreetFrontLots.cs) records end gaps separately. Show one area total for the selected boundary, broken into private lots, protected land, public access and unused space. Offer an explicit choice to keep the gap, fit a narrow title or redistribute unlocked widths. Preserve the starting edge for fixed widths.

Extend [BlockSurvey](../Assets/Scripts/BlockSurvey.cs) and [PublicPaths](../Assets/Scripts/Walking/PublicPaths.cs) together. Use the actual path corridor for parcel conflicts, including setbacks and curved curb connections. Preserve a full gap as a priced fallback.

**Pass** — Reverse the 128 m drag with four fixed 30 m lots. Explain the 8 m remainder at either end and account for the entire selection once. On the curved school block, retain pins, trees, addresses and residents. Walk through the paid path after reload. Test a blocked route and a driveway requiring a turn.

## 100 · Buy a viable first stage and keep the remainder · L

[Narrow lots](../Citystate%20Metropolis/images/04-zoning/narrow-lots-with-backyards_32m12s.jpg) · [Waiting row](../Build/Phase14/1280-Fourteen94-2.png)

The current half-row option removes trailing lots from review. [ProjectBoard](../Assets/Scripts/ProjectBoard.cs) already tries fewer floors on one waiting listing. Combine the forecasts from 98 and geometry from 99. Let the player select a first stage on either frontage, preview lower minimums or a split via [ProjectRevision](../Assets/Scripts/ProjectRevision.cs) and [ParcelDivision](../Assets/Scripts/ParcelDivision.cs), and save unpurchased lots as a draft attached to the block. Show each change in units, bays, cost and eligible starts.

**Pass** — Try the three day-360 listings together. Respect shared demand and never relax income rules, move pins or erase paint silently. Buy only the selection. After reload, flag a newly occupied site before resuming. Preserve prior sale history and charge common works once.

## 101 · Read the plan and the finished street in one view · M–L

[Reference row](../Citystate%20Metropolis/images/05-growth/row-houses-built-next-to-signs_27m36s.jpg) · [Tidehaven street](../Build/Phase14/1600-Fourteen94Street.png) · [24 blocked titles](../Build/Phase14/1280-Fourteen89.png)

The proposal inspector collapses, yet the finished block report and construction list occupy both sides. Use a single selection across preview, sale and occupancy. Group repeated warnings at distance. At street level show the selected entrance, path, usable bays and the next action. Let players switch between the painted plan, first-stage buildings and eventual buildout with [PlacementPlan](../Assets/Scripts/PlacementPlan.cs). Retain manual camera control and keep future buildings visually distinct.

**Pass** — Select the first, middle and last lots across both fronts. Follow a warning into revision and back without losing the street. Compare the same camera before purchase and after construction, including roof edges, planted yards and the school door. Verify large text and keyboard access.

## 102 · Test whether the second block is affordable · M–L

Extend [PhaseFourteenFlight](../Assets/Scripts/PhaseFourteenFlight.cs). Replay the original four paid trials first and explain any drift. Then branch from one occupied save with the same debt, rates and demand. Compare waiting, building the full second block, buying a smaller stage with the same works, and resuming that stage with revised lots. Keep the first three branches unchanged when revising the fourth. Run a separate normal-treasury start without manual borrowing.

**Pass** — At days 30, 90, 120 and 360 report quoted and paid costs, utility opening dates, eligible starts, actual starts, occupied homes, continuing households, staffed school seats, access and lowest cash. Separate recurring balance, housing receipts, reserve returns and debt. Include a quiet stretch with no new development. Record shortfalls and zero take-up honestly. Require zero unexplained cash. Capture matched views at 1600 × 960 and 1280 × 720 with large text, plus a street view.

## Later work

- **Road elevation and terrain.** The [road control](../Citystate%20Metropolis/images/03-roads/road-panel-two-way_04m06s.jpg) shows a height setting. Tunnel behavior is unverified. Tidehaven prices water crossings and [Terrace](../Assets/Scripts/Terrace.cs) handles single-site earthwork. A grade-separated street needs clearance, independent routing, entrances and utility rules. Give it a dedicated phase.
- **Country comparisons.** The [ranking](../Citystate%20Metropolis/images/02-hud/gdp-ranking_48m30s.jpg) is visible. [Goals](../Assets/Scripts/Goals.cs) computes city GDP per resident. Use city history until a dated dataset and compatible units exist.
- **Broader visual work.** The [downtown view](../Citystate%20Metropolis/images/17-final-city/downtown-and-rows_58m36s.jpg) warrants a matched dense-city comparison. A sparse starter block cannot establish the cost or benefit of changes to lighting, materials or distant detail.

Implement in order with small changes to existing systems. Keep saves compatible and features on by default. Test each item in the shared Mac player and capture evidence before proceeding. Keep reference images outside the game and use Tidehaven's own visuals.
