# Tidehaven · Phase 24 proposal · 167–174

**Make the next street affordable to serve.** While drawing a block, see which doors will miss collection, move a yard into a better spot, find its first worker and compare the bill. After opening, check whether the same households actually got service.

This follows the [Phase 23 street plan](PHASE-23.md). The [regional campaign](PHASES-22-30.md) uses separate numbering. Proposal only.

## What still feels different

I reviewed the [reference README](../Citystate%20Metropolis/README.md), all 100 images across 17 topics and 20 archived Tidehaven captures. The reference shows one early city. It demonstrates the interactions below, but cannot establish the underlying simulation rules. The Tidehaven captures predate Phase 23. The newer controls were checked in source.

| Reference interaction | Current Tidehaven | Remaining work |
| --- | --- | --- |
| [Draw along a diagonal](../Citystate%20Metropolis/images/04-zoning/lots-on-diagonal-road_22m48s.jpg), [fit a waste site](../Citystate%20Metropolis/images/07-services/landfill-freeform_30m36s.jpg) and [paint a school](../Citystate%20Metropolis/images/07-services/school-lot-trees-painted_45m00s.jpg) with the same tools | [Compact lot tools](../Build/ParcelTools/ToolsDiagonal.png), [stage brush](../Assets/Scripts/StreetPurchase.cs), [service designer](../Assets/Scripts/WingHud.cs) and [linked works](../Assets/Scripts/BlockWorks.cs) exist. | The service designer holds a plot and switches back to residential zoning. Edit a service directly from a live block and return to the exact selection. |
| [Resource headroom](../Citystate%20Metropolis/images/02-hud/resource-gauges_18m42s.jpg) and [a street full of warnings](../Citystate%20Metropolis/images/08-problem-icons/garbage-everywhere_29m30s.jpg) | [HUD](../Assets/Scripts/Hud.cs) shows demand, capacity, covered units and backlog. [Problem pins](../Assets/Scripts/ProblemPins.cs) already open [Compare fixes](../Assets/Scripts/ResponsePlanning.cs) for one address. | A citywide total can look adequate while the end of a road goes unserved. Show the affected doors and the reason as the player draws. |
| [Staffing and service cost](../Citystate%20Metropolis/images/07-services/service-panel-tooltip_46m06s.jpg) change together [as hiring progresses](../Citystate%20Metropolis/images/07-services/service-panel-capacity-expand_46m36s.jpg). | [Service controls](../Assets/Scripts/ServicePanel.cs) support funding and expansion. [Site forecasts](../Assets/Scripts/PlanningLayers.cs) estimate local hires. The [block order](../Build/Block22/smoke/1600/156-Services.png) compares current and fully staffed output. | Explain who can staff the first shift and what a transfer costs the previous employer. Show delivery at that staffing level. |
| [Early](../Citystate%20Metropolis/images/09-economy/budget-early_12m54s.jpg) and [later](../Citystate%20Metropolis/images/09-economy/budget-later_47m54s.jpg) budgets make the change in affordability visible. | [Street accounts](../Assets/Scripts/StreetAccounts.cs) separate actual monthly results from cash receipts. [PlanBalance](../Assets/Scripts/TreasuryChoices.cs) already compares four choices. | Only the smaller “Lot + pins” case adds the cost of filling vacant funded posts citywide. Compare the same hiring assumptions and actual shared works for every footprint. |
| [Finished homes beside signs](../Citystate%20Metropolis/images/05-growth/row-houses-built-next-to-signs_27m36s.jpg) and [household scores](../Citystate%20Metropolis/images/06-buildings/panel-2-scores-more_18m12s.jpg) tie choices to visible outcomes. | [Title history](../Assets/Scripts/BlockSales.cs), [pickup reports](../Assets/Scripts/AssignedServices.cs) and [alert tracking](../Assets/Scripts/AlertJournal.cs) exist. [Facility trials](../Assets/Scripts/ServiceOutcomes.cs) follow school and clinic queues. | Follow the promised waste service on the purchased street. Distinguish a cleared daily gap, a remaining pile and a demolished property. |

The README’s original gap table predates [freeform lots](../Assets/Scripts/FreeLots.cs), [floor and site rules](../Assets/Scripts/LotRules.cs), [road design](../Assets/Scripts/StreetDesigner.cs), [map generation](../Assets/Scripts/MapDesigner.cs), [tax and debt controls](../Assets/Scripts/Budget.cs) and [line cost comparisons](../Assets/Scripts/LineCosts.cs). Keep those systems. Defer additional styling, rankings and transit work this phase. The strongest visible opportunity is continuity between the map, construction and the first bill.

## What the existing evidence says

I rechecked all 24 rows of the [Phase 23 ledger](../Build/Block23/streets.csv). Six branches ran for 720 days after the decision. Each sampled close had negative operations even before debt, missed waste service and zero unexplained cash. None drew emergency credit. No branch achieved three consecutive positive closes with uninterrupted essential coverage.

| Starting layout | Wait | Buy four | Buy sixteen | Extra occupied frontage over waiting, full purchase |
| --- | ---: | ---: | ---: | ---: |
| Mixed | −$269 | −$281 | −$235 | 256 m |
| More homes | −$347 | −$370 | −$322 | 224 m |

Values are recurring monthly balances after scheduled debt at the last checkpoint. Both purchases paid for the same road and connector. Four lots saved $485 up front but produced a worse recurring balance than waiting on both layouts. In the mixed full purchase, $52,410 cash coexisted with a $235 monthly shortfall. [Net housing flows](../Build/Block23/Results.md) added $36,393 over the whole run.

**A concrete test for the placement tool.** Both [mixed](../Build/Block23/mixed-90.json.gz) and [residential](../Build/Block23/homes-90.json.gz) decision snapshots have a small yard at tile (14, 21), with outreach off. The first has zero staff and the second has one. The latter processed 120 units on day 90. The save retains processed volume and refuse, but daily coverage and the quantity cleared from old piles are [transient](../Assets/Scripts/Contract.cs).

Using the [fixture coordinates](../Assets/Scripts/StreetChecks23.cs) and [12-tile radius](../Assets/Scripts/Catalog.cs), the original site reaches **12 of 16** first-street titles and **9 of 16** proposed titles by distance. The four outside the first radius hold 1,479 units of accumulated refuse in the residential save. The empty tile at (23, 21) fronts the same road and puts **16 + 16** inside the radius. These are geometry counts only. Test the alternate location from founding at the same price. A move in a running city must pay its real cost.

The [archived test](../Assets/Scripts/StreetChecks23.cs) uses two 64 × 64 towns, catalogue prices and direct tile orders. The snapshots are test inputs. They do not demonstrate ordinary player placement. The working tree has also changed since the [recorded source hashes](../Build/Block23/source.sha256), including housing and firm behaviour. Re-establish the baseline before attributing a difference to Phase 24.

## Build order

### 167 · Reconcile each missed pickup · S–M

Extend [StreetChecks23](../Assets/Scripts/StreetChecks23.cs) to replay the two decision saves and record each lot’s new demand, collection, backlog clearance and remaining refuse. Use [daily collection](../Assets/Scripts/Simulation/DailyLife.cs), [vehicle access](../Assets/Scripts/Simulation/PlanningForecast.cs) and the existing pickup log. Compare a fresh start with a reload after the first completed day. Keep the old runs as controls.

**Pass** — Reproduce the radius counts above. Account for opening refuse plus generation as pickups plus closing refuse plus overflow. Explain a zero-crew yard, a distant door, a pedestrian cut and a saturated yard separately. Record any drift from the old ledger.

### 168 · Put the limiting cause on the street · M

Reuse [problem pins](../Assets/Scripts/ProblemPins.cs), [StationLimit](../Assets/Scripts/ResponsePlanning.cs) and the [utility warning](../Assets/Scripts/Simulation/ConstructionDemand.cs). Show a single expandable street warning with separate symbols for access, distance, crew, capacity and old backlog. Select it to highlight affected doors and open the existing remedy for that address. Keep the camera still.

**Pass** — A staffed yard with spare capacity and distant homes still triggers a local warning. A fully funded empty roster points to hiring. If several facilities could serve an address, check them before blaming the nearest. Daily collection can resume while an old pile remains visible.

### 169 · Preview actual coverage while drawing · L

Use [ProjectCoverage](../Assets/Scripts/Simulation/PlanningForecast.cs) for the existing street and share its allocation rules with [QuoteWaste](../Assets/Scripts/BlockWorks.cs). The block quote reserves existing demand first and adds the proposed yard last. The live pass visits facilities in simulation order. Show the protected-demand estimate separately if it differs. Mark current, newly served and newly missed lots directly on the map. Include proposed connectors only in the after-build view.

**Pass** — Moving the draft from (14, 21) to (23, 21) changes the radius result immediately. Crew and vehicle access can still reduce service. At fixed occupancy and staffing the preview matches the next allocation by address, including two overlapping yards, one-way access and a pedestrian break. No double allocation or spending on hover.

### 170 · Show the first hire before expanding · M

Bring [local candidates](../Assets/Scripts/Simulation/Staffing.cs) and [staff actions](../Assets/Scripts/StaffActions.cs) into the selected yard comparison. Offer today’s roster, one feasible hire or transfer, and full staffing as separate cases. Include payroll, existing commitments and the service or jobs lost at the donor. Recheck availability on confirmation.

**Pass** — One available worker cannot staff two sites. One funded waste worker allows up to 120 units under current rules. Zero applicants gives a concrete next action. An expansion with no immediate service gain says so. Compare the first actual payroll with the estimate.

### 171 · Edit the yard without losing the block · L

Add a service action beside [Paint stage](../Assets/Scripts/ZoneDock.cs). Enter the existing site brush from the selected block, move or reshape a held yard, and return to the same lots, pins, camera and price. Carry the painted entrance and planting through [placement](../Assets/Scripts/PlacementPlan.cs). Reuse the same path for power and water once waste passes.

**Pass** — Draw a tapered site beside a bend, cancel once, then buy it with four nonadjacent titles and one connector. Preserve the neighbouring lots, charge the road once, reject a stale or pedestrian-only truck entrance, and verify undo and save/reload. No new permanent panel.

### 172 · Compare purchases on equal terms · M–L

Use [EstimateStage](../Assets/Scripts/BlockOutlook.cs), [ProjectCash](../Assets/Scripts/TreasuryChoices.cs) and [street accounts](../Assets/Scripts/StreetAccounts.cs). Compare waiting, selected titles and the full street under one staffing assumption at a time. Requote shared works for each selection. Show upfront cost, recurring change, remaining shortfall after debt and cash at three closes. Keep early repayment separate. Explain the largest change in the first actual close.

**Pass** — Identical selections produce identical costs. A four-lot stage that retains the full road keeps its upkeep. Citywide hiring applies consistently across options. A housing receipt or new loan can increase cash without turning the recurring result positive. Old saves lacking estimates retain actuals.

### 173 · Follow the first 30 service days · M

Extend [facility outcomes](../Assets/Scripts/ServiceOutcomes.cs) and the [alert journal](../Assets/Scripts/AlertJournal.cs) with a compact street follow-up. At opening, day 7 and day 30 show promised versus actual coverage, payroll, new misses and backlog remaining. Link a missed door to its title history and a worker to their commute.

**Pass** — Clearing today’s demand does not erase yesterday’s pile. A replaced address leaves the original cohort. Show whether a rescue merely moved a shortage to the first street. Reload mid-trial and retain dates and totals.

### 174 · Prove a sustainable second street · M–L

Repeat the two layouts and three purchase choices for 720 days from the common decision date. Isolate one intervention at a time, starting with founding location, then the first hire, outreach, expansion and a shorter connector where legal. Compare each with its matched waiting case. Test combinations only after measuring the individual effects. Keep debt policy, tax rates and unrelated services fixed.

**Pass** — Report days 30, 90, 360 and 720. Require added occupied frontage, three consecutive positive recurring closes after debt, no emergency borrowing or new essential-service losses during those months, and zero unexplained cash. Track existing residents, net jobs, transfers, pupils and customers on both streets. If none passes, report the smallest remaining monthly gap and its largest measured cost drivers before changing balance.

## Delivery and verification

Keep changes on by default, preserve old saves and reuse existing controls. Keep reference material outside the build. When player testing is authorized, carry forward the outstanding ordinary-start check from items 158 and 166. Use a full-size fresh city, player-built roads and services, no forced occupancy, and the same block at 1280 × 720 with large text and 1600 × 960. Capture the placement, first staffed day and first close. Until then, label map interaction, visual fit, linked undo and player-save compatibility as unverified.
