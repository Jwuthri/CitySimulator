# Tidehaven · Phase 14 build order

**Plan one curved neighborhood, pay for it and see who benefits.** Start with an occupied corner, an angled school and two streets, one of them curved. Let the player keep the corner, run a passage through the block, check access and utilities, then decide how much to build. Keep that proposal identifiable from the first drag through month 12.

## Evidence and limits

I reviewed the [reference README](../Citystate%20Metropolis/README.md), all 100 reference images and all 36 Phase 13 captures as contact sheets, then checked the [player results](../Build/Phase13/Results.md) against the current sources. This is a planning review. No new build or player run. Phase 13 recorded 60 passes at each size in an isolated build that excluded concurrent work. First repeat the baseline on the integrated player and record any differences.

The README’s original gap table predates free parcels, office demand, service staffing, lane editing and grouped taxes. [Goals](../Assets/Scripts/Goals.cs) and [CitySim](../Assets/Scripts/Simulation/CitySim.cs) already provide six scores, productivity and up to 240 monthly readings. [CityInsights](../Assets/Scripts/CityInsights.cs) already measures sustained wage changes. Extend these systems.

The clearest missing decision appears in the [control](../Build/Phase13/1600-Thirteen86-0.png) and [revised block](../Build/Phase13/1600-Thirteen86-3.png). The reference [early](../Citystate%20Metropolis/images/09-economy/budget-early_12m54s.jpg) and [later budgets](../Citystate%20Metropolis/images/09-economy/budget-later_47m54s.jpg) show why recurring costs matter as the tax base grows.

| Day 120 treatment | Occupied titles | Residents on row | Sale receipts | City cash |
|---|---:|---:|---:|---:|
| Unchanged | 0 | 0 | $0 | $40,606 |
| Utilities | 5 | 191 | $105 | $39,905 |
| Utilities and shops | 5 | 235 | $105 | $40,230 |
| Same with lower floor minimum on one lot | 5 | 204 | $105 | $40,186 |

Utilities alone unlocked every title in this fixture. Adding shops coincided with 44 more residents. [PhaseThirteenFlight](../Assets/Scripts/PhaseThirteenFlight.cs) inserted utilities and shops directly on day 31 without paying to build them. Cash cannot tell us which investment paid back. The following forecasts and comparisons are Tidehaven design proposals. The screenshots establish visible behavior only.

## 87 · Fit two rows around a bend · L–XL

[Reference corner](../Citystate%20Metropolis/images/04-zoning/corner-lot-snaps-to-angle_06m48s.jpg) · [Our wedge](../Build/Phase13/1600-Thirteen82Wedge.png)

[BlockFronts.OppositeFront](../Assets/Scripts/BlockFronts.cs) skips nonrectangular starting lots and rejects a genuinely curved second street. Extend [StreetParcels](../Assets/Scripts/StreetParcels.cs) and [BoundaryGuide](../Assets/Scripts/BoundaryGuide.cs) to sample the actual curb, match rear edges and show residual land. Treat occupied lots and hand-painted boundaries as fixed. Let a player pin an additional boundary.

**Pass** — Draw the same taper into a bend from both ends. Account for every square metre within rounding, including protected land and leftovers. No overlapping lots, duplicate addresses or moved residents. Verify undo and reload.

## 88 · Make room for a walk and working driveways · L

[Our passage](../Build/Phase13/1280-Thirteen82Path.png) · [Reference parking repair](../Citystate%20Metropolis/images/04-zoning/redraw-lot-to-add-parking_29m24s.jpg)

The passage currently consumes a whole column. [SitePainter.TryDriveway](../Assets/Scripts/SitePainter.cs) tests row rotations and straight aisles. Try a narrow easement first, recut adjacent lots, then try one turn in the aisle where needed. Check both against the same [public path](../Assets/Scripts/Walking/PublicPaths.cs) and [parking](../Assets/Scripts/Transport/ParkingLayout.cs) rules used after purchase. Offer the whole-column fallback with the lost area shown.

**Pass** — On a feasible narrow site retain both neighboring titles and painted trees. Follow a moving car into a bay and a pedestrian to the correct door after reload. Verify blocked and car-free alternatives with no silent demolition or debit.

## 89 · Keep the selected lot visible during review · M

[Reference row](../Citystate%20Metropolis/images/04-zoning/multiple-lots-preview_06m18s.jpg) · [Our large-text review](../Build/Phase13/1280-Thirteen83.png)

The issue list works, yet the left sheet conceals early lots while the right sheet repeats totals. In [RowReview](../Assets/Scripts/RowReview.cs), [BlockFronts](../Assets/Scripts/BlockFronts.cs) and [WingHud](../Assets/Scripts/WingHud.cs), keep one compact cost and capacity summary. Put the issue list and selected property in the same collapsible inspector. Show a leader to obscured selections and an explicit Find action. Keep manual camera control.

**Pass** — Select the first, middle and final blocked title across both fronts with large text at 1280 × 720. Paint, skip, restore and switch tools without losing the selection, current proposal or access to Buy and Cancel. Repeat at 1600 × 960.

## 90 · Show how many proposed homes the network can serve · M–L

[Resource gauges](../Citystate%20Metropolis/images/02-hud/resource-gauges_18m42s.jpg) · [Water site](../Citystate%20Metropolis/images/07-services/water-station-lot_16m06s.jpg)

[CityBar](../Assets/Scripts/CityBar.cs) can find a limiting network. [SupplyComparison](../Assets/Scripts/SupplyComparison.cs) compares citywide demand with funded projects. Bring [PlanningForecast](../Assets/Scripts/Simulation/PlanningForecast.cs) into the proposal. Show current spare power and water, committed load, then how many proposed titles and resident places fit in permit order. Identify the first failure and highlight its network. Keep school seats, waste and jobs in their own units.

**Pass** — A surplus across the river cannot rescue a disconnected row. Shrinking a lot, connecting the networks and adding a utility each update the preview. Compare the count with permits under frozen demand. Report any discrepancy.

## 91 · Compare the cost of opening in stages · L

[School plan](../Citystate%20Metropolis/images/07-services/school-lot-trees-painted_45m00s.jpg) · [Our repaired school](../Build/Phase13/1600-Thirteen79.png)

Use the limiting network from 90 to compare a smaller first row, a nearby expansion and new supply. Reuse [FacilityCompare](../Assets/Scripts/FacilityCompare.cs), [Catalog](../Assets/Scripts/Catalog.cs), [StreetDesigner](../Assets/Scripts/StreetDesigner.cs) and [Budget.CashOutlook](../Assets/Scripts/Budget.cs). Separate upfront cash, road maintenance, current staffing, full staffing and debt service. Show 1, 3 and 12 months of cash under stated assumptions. Exclude uncertain sales from guaranteed funds.

**Pass** — Switch options without changing cash or time. Confirm one through normal tools. Reconcile its debit and first monthly charges. Test a mid-month purchase, a shared road endpoint, a vacant school and a credit limit.

## 92 · Connect the forecast to a paid project ledger · L

[Block report](../Build/Phase13/1600-Thirteen86-1.png) · [Later budget](../Citystate%20Metropolis/images/09-economy/budget-later_47m54s.jpg)

[BlockSales](../Assets/Scripts/BlockSales.cs) retains sale days and initial permits, while later spending and operations come from citywide totals. Save the chosen forecast and associate confirmed edits with a stable project ID. Record direct costs, recoveries and recurring obligations in [MunicipalAccounts](../Assets/Scripts/MunicipalAccounts.cs). Separate shared infrastructure and unrelated city spending. Show the first reason a forecast changed. Only present a net return where attribution is supported.

**Pass** — Build an unrelated park, share a utility, undo a purchase, rezone a title and reload on day 45. No duplicated costs or proceeds. Reconcile the city change down to the dollar and state which costs remain shared. Older blocks display unavailable figures as unknown.

## 93 · Show who gained from the investment · M–L

[Social ladder](../Citystate%20Metropolis/images/10-stats/stats-history-and-social-ladder_44m12s.jpg) · [Mobility map](../Citystate%20Metropolis/images/11-overlays/social-mobility-bars_40m54s.jpg)

Link the project ledger to [CityInsights](../Assets/Scripts/CityInsights.cs), [ServiceOutcomes](../Assets/Scripts/ServiceOutcomes.cs) and [Goals](../Assets/Scripts/Goals.cs). Compare occupied places, filled jobs, school attendance and wage-band transitions with the city. Show low-to-middle and middle-to-high separately, with downward moves, continuing households and new arrivals. Keep the existing small-sample protection. Label observed changes without claiming the project caused each one.

**Pass** — A high-income arrival cannot count as an existing household moving up. Check an actual promotion, a temporary wage spike and a move away. Open the corresponding map and return to the same block after reload.

## 94 · Repeat the four trials with real purchases · M–L

Use a single integrated save from 87–93. Restore it for each branch. Keep the same seed, starting debt, tax rates and occupied corner. Use player construction and normal opening delays for utilities. Zone shops through the market. Record when they actually open. Lower the final listing’s minimum only in the fourth branch. Include a separate unassisted run from the normal starting treasury to expose borrowing constraints.

**Pass** — At days 30, 90, 120 and 360 report forecast versus actual starts, occupied residents, school staffing and attendance, usable bays, direct spending, monthly costs, debt, cash and household outcomes. Reload mid-month. Capture matching views at both sizes and include one street-level view. An investment that never pays back is a valid finding. A missing payment is a test failure.

## Deferred gaps

* **Bridge and tunnel height controls.** The [road reference](../Citystate%20Metropolis/images/03-roads/road-panel-two-way_04m06s.jpg) warrants a separate grade and clearance pass. The current bridge surcharge and single-site terrain work do not solve stacked routing.
* **Reserve earnings and inflation.** [Treasury](../Assets/Scripts/Simulation/Treasury.cs) already draws reserves before emergency credit. Establish a reliable monthly comparison first. Then test returns, debt arbitrage and purchasing power without treating transfers as income.
* **Country comparisons.** The [reference ranking](../Citystate%20Metropolis/images/02-hud/gdp-ranking_48m30s.jpg) is visible. A defensible comparison needs a dated dataset and compatible units for simulated GDP. Start with the city’s own history.

Keep quick purchase available, ship changes enabled by default, preserve old saves and use Tidehaven’s own visuals. Reference images stay outside the game.
