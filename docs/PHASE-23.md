# Tidehaven · Phase 23 proposal · 159–166

**Get the first street occupied and show the mayor what made it work.** Draw a row around a bend, choose a few plots, watch private builders respond, then decide whether the next stretch can pay for itself. Keep these decisions on the map with the existing compact toolbar.

This follows the [Phase 22 zoning plan](PHASE-22.md). The [regional campaign](PHASES-22-30.md) has separate numbering. This is a proposal only.

## What the comparison showed

I reviewed the [reference notes](../Citystate%20Metropolis/README.md), all 100 images across 17 topics, saved Tidehaven captures and the current working tree. The images show one early city. They establish visible interactions and outcomes, and leave the underlying economic rules unknown.

| What the player can see in the reference | What Tidehaven already does | Remaining gap |
| --- | --- | --- |
| [Diagonal plots](../Citystate%20Metropolis/images/04-zoning/lots-on-diagonal-road_22m48s.jpg) and [narrow gardens](../Citystate%20Metropolis/images/04-zoning/narrow-lots-with-backyards_32m12s.jpg) | [Direct split and merge tools](../Build/ParcelTools/ToolsDiagonal.png), [curved block fill](../Build/Block22/before/1600/144-Face1.png) and [painted side yards](../Build/Block22/smoke/1600/145-Side.png) | The compact tool shows aggregate counts. Selecting an affordable subset, comparing bids and deferring lots still takes a trip through the detailed planner. |
| [Finished homes beside listings](../Citystate%20Metropolis/images/05-growth/row-houses-built-next-to-signs_27m36s.jpg) and [a frame going up](../Citystate%20Metropolis/images/05-growth/steel-frame-under-construction_20m00s.jpg) | [Construction stages](../Build/Construction/Day10.png), [proposal negotiation](../Build/five-features/DeveloperProposal.png) and [street accounts](../Build/Block22/smoke/1600/150-Day30-0.png) | Trace one address from its first estimate through an actual opening. A review, a successful bid and a move-in are different events. |
| [Demand trend](../Citystate%20Metropolis/images/02-hud/demand-tooltip_19m00s.jpg), [missing workers](../Citystate%20Metropolis/images/08-problem-icons/missing-workers-tooltip_45m48s.jpg) and [household scores](../Citystate%20Metropolis/images/06-buildings/panel-2-scores-more_18m12s.jpg) | [Map layers](../Assets/Scripts/MapLayers.cs), [problem markers](../Assets/Scripts/ProblemPins.cs) and [local labour markets](../Assets/Scripts/Simulation/ZoneEconomy.cs) | Show which nearby jobs, applicants or customers could change the decision while the draft stays selected. |
| [Freeform waste site](../Citystate%20Metropolis/images/07-services/landfill-freeform_30m36s.jpg), [painted school](../Citystate%20Metropolis/images/07-services/school-lot-trees-painted_45m00s.jpg) and [finished school](../Citystate%20Metropolis/images/07-services/school-built_45m30s.jpg) | [Linked utilities](../Build/Block22/smoke/1600/156-Services.png) and the separate [site designer](../Assets/Scripts/PlacementPlan.cs) | New sites in a block purchase still use square footprints. Carry an irregular service plot through the same purchase and staffing forecast. |
| [Early](../Citystate%20Metropolis/images/09-economy/budget-early_12m54s.jpg) and [later](../Citystate%20Metropolis/images/09-economy/budget-later_47m54s.jpg) budgets | [Three-close estimates](../Assets/Scripts/TreasuryChoices.cs) and [cash reconciliation](../Assets/Scripts/CashChanges.cs) | Show how much of a cash gain repeats, why the estimate missed and whether the next street is affordable. |

The original gap table is dated. Keep the [map generator](../Assets/Scripts/MapDesigner.cs), [road designer](../Assets/Scripts/StreetDesigner.cs), [styles](../Assets/Scripts/StyleCatalog.cs), [nine demand groups](../Assets/Scripts/Simulation/ZoneShares.cs), [service controls](../Assets/Scripts/ServicePanel.cs) and [transit comparisons](../Assets/Scripts/LineCosts.cs). Defer more scenery, rankings and terrain presets. They would do little to explain a stalled street.

## Evidence and unfinished work

- The [pre-change ledger](../Build/Block22/before/1600/blocks.csv) matches the [Phase 21 ledger](../Build/Block21/final/1600/blocks.csv) byte for byte. All 56 checkpoints reconcile. Across the 12 purchase runs at day 720, 63 of 206 purchased lots were occupied. Of 141 listings still waiting, 132 cited costs and nine cited size. All 14 runs, including the two controls, had operating deficits before debt. These are repeated scenarios on two layouts.
- The [partial Phase 22 run](../Build/Block22/smoke/1600/blocks.csv) has only two day-30 rows. Both show 2 of 18 occupied and 16 waiting on cost. The [roof close-up](../Build/Block22/smoke/1600/146-Front0.png) used forced completion for inspection. Subsequent [geometry checks](../Build/Block22/roof/verify.log) and [fixed-input financial checks](../Build/Block22/roof/accounts.log) passed in Edit Mode. The end-to-end player replay remains open.
- **Carry forward item 158 first.** Items 151–157 have implementation work in the tree. The [trial](../Assets/Scripts/BlockTrial.cs) still borrows and supplies buildings directly for its controlled comparison. Keep those controls and add a fresh city with normal funds and player-built roads and services. Compare selective purchases, service size and repayment separately before tuning anything. Archive the current revision, starting funds, city settings, purchase dates and comparison saves. The [million-resident result](../Build/Phase22/Results.md) answers a different question.

## Build order

### 159 · Make the grant estimate match the local bid · S–M

[HousingBidTest](../Assets/Scripts/Simulation/NewBuildings.cs) passes a default local economy into the bid. The live allocator and bid details use the actual neighbourhood. Share the selected address, network, employment conditions, demand, bank credit and applicable holds across these paths. Vary only the proposed aid. Keep the later [permit terms](../Assets/Scripts/Housing/HousingMonth.cs) separate.

**Pass** — With 50% demand, a 4% base rate, positive credit, no affordable quota and zero aid, the current formula gives 128% coverage at `Idle=0` and 89% at `Idle=6000`. In the latter case even 10% aid yields 97%. This is a constructed arithmetic check. Reproduce it through the planner, test a freeze and exhausted credit, and verify that previewing spends nothing.

### 160 · Show the difference between review and a likely opening · M

[ShowAllStages](../Assets/Scripts/BlockStreetView.cs) uses [Eligible](../Assets/Scripts/OpeningOutlook.cs), which includes lots under review. Give those lots a distinct dotted footprint, keep blocked or deferred land outlined and reserve solid building previews for ready bids. Label the full permitted view clearly. Keep the selected entrance, bays and planted garden visible.

**Pass** — On a mixed street, identify each state without opening a panel or relying on colour alone. Switching views preserves the quote, camera and selection. A street with no ready bids shows no solid first openings.

### 161 · Paint the first purchase directly on the street · M–L

Use [parcel tools](../Assets/Scripts/ParcelToolbar.cs), [batch selection](../Assets/Scripts/ZoneBatch.cs) and [first-stage selection](../Assets/Scripts/FirstWave.cs). Drag across titles to include or exclude them. Offer ready lots as a starting selection, with review lots opt-in. Show the exact price, monthly change and number deferred beside the existing controls. Keep pinned exceptions visible.

**Pass** — Select three nonadjacent homes and the corner shop, undo one stroke, then buy. Recompute competition, common paths and linked works once for the chosen set. Leave the remainder unreserved. Reopen after a change, recover one title and keep an obstruction unpriced through reload.

### 162 · Show which jobs or customers a proposed street can reach · L

[Planning layers](../Assets/Scripts/PlanningLayers.cs) return to the natural view during row review. Let the player hold a map overlay on the selected bid. Highlight the actual labour or shopping catchment, the limiting quantity and its effect on the bid. Compare opening a shop, improving a connection and waiting. Distinguish projected jobs from filled jobs.

**Pass** — Two nearby sites on disconnected streets give different answers. Add a connection and recheck the real allocation. If reachable work improves but costs still fail, say so. Never count the same opening twice.

### 163 · Fit a small service into leftover land · L

[Linked works](../Assets/Scripts/BlockWorks.cs) constructs new sites with equal width and depth. Carry a surveyed parcel and painted plan from the site designer into the order. Start with waste, then power and water. Compare expansion and a new site using [existing forecasts](../Assets/Scripts/BlockOutlook.cs). Keep new construction, funded capacity and staffed output separate.

**Pass** — Fit a tapered yard beside a bend. Reject a pedestrian-only truck entrance. Verify the built shape, planting, collection reach and first staffed payroll. Undo and reload preserve neighbouring titles and never charge twice for the connector.

### 164 · Follow one address from sign to first occupant · M–L

Join the [project board](../Assets/Scripts/ProjectBoard.cs), [developer proposals](../Assets/Scripts/Housing/Developers.cs) and [street records](../Assets/Scripts/BlockSales.cs). Clicking a sign or building should show the last change, its day and the next condition. Continue through construction to the first resident or staffed business, then link to the existing household, commute or firm view.

**Pass** — Track one home and one shop through a refusal, a revised offer, construction and occupation. Keep a still-empty neighbour visible. Verify dates after reload and avoid attributing a demolished building’s history to its replacement.

### 165 · Explain the difference between cash growth and monthly balance · M–L

Extend [street accounts](../Assets/Scripts/StreetAccounts.cs) with the existing cash breakdown. Separate recurring operations and property receipts, one-time sales, transfers, grants, financing and reserve movements. Compare the last three actual closes with the saved plan on the same basis. Show the remaining monthly shortfall and distinguish street spending from citywide changes.

**Pass** — Reconcile the archived triangle’s −$226 operations less $708 debt service to −$934 at city day 750. A sale can raise cash while the recurring balance stays negative. Early repayment changes financing alone. Older saves without a forecast show actuals with the estimate marked unavailable.

### 166 · Test whether the first street can support a second · M–L

Use the ordinary-start saves from 158. At the same decision date, branch each city into waiting, buying the full next block and buying only the selected plots. Keep the original street intact. Track whether new homes fill existing vacancies, the shop gains customers and the school gains pupils, or whether the new block simply draws residents and workers away from the first. Compare each street and the whole city against waiting.

**Pass** — At days 30, 90, 360 and 720 after the decision, report occupied frontage, net new households and filled jobs, pupils served, service coverage, cash low point and borrowing. Distinguish moves within town from arrivals. Require zero unexplained cash. Report whether any strategy adds occupied frontage and sustains three consecutive positive closes after debt without emergency credit or lost essential coverage. If none does, isolate the first persistent constraint before proposing a balance change.

## Delivery

Implement one item at a time, enabled by default, with old-save and undo checks. Keep the current no-launch instruction in force. When player testing is authorized, capture the same street at 1280 × 720 with large text and 1600 × 960, from draft to ordinary occupation. Keep reference media out of the build and use Tidehaven’s own visual design.
