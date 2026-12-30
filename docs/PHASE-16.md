# Tidehaven · Phase 16 build order

**Can the empty lots on an occupied street support local jobs and help pay for services?** Start on the second street from Phase 15. Let the player compare smaller homes, shops and offices on the same land, keep the homes already built, and follow a new business from its first offer to its first staffed month.

## Why this street

I reviewed the [reference README](../Citystate%20Metropolis/README.md), all 100 reference images and both sizes of the 33 [Phase 15 player views](../Build/Phase15/Results.md) as contact sheets. I opened the budget, demand, staffing, staged preview and ledger examples individually and checked the current C# sources. This proposal uses existing captures. The reference covers one early build. The experiments and proposed rules below are Tidehaven design choices.

| What the player sees | What remains hard to decide |
|---|---|
| The reference connects [demand](../Citystate%20Metropolis/images/02-hud/demand-tooltip_19m00s.jpg), [vacant jobs](../Citystate%20Metropolis/images/08-problem-icons/missing-workers-tooltip_45m48s.jpg) and [taxes by industry](../Citystate%20Metropolis/images/09-economy/budget-later_47m54s.jpg). | The [Tidehaven HUD](../Build/Phase15/1280/Fifteen96.png) shows demand of 13 for homes, 100 for shops, 82 for offices and 100 for industry. Both office and industry tax bands earn $0. Which business could actually open and hire on this street? |
| The [first stage](../Build/Phase15/1280/Fifteen101All.png) shows $435 and zero likely starts in the heading, $675 due and one eligible after works inside the panel. The road frontage already cost $1,320. | All three costs have a reason. The player has to reconstruct the $1,995 first stage. The [resumed ledger](../Build/Phase15/1280/Fifteen102-3.png) opens on a $435 order at day 270 of a 360-day trial. |
| The [finished street](../Build/Phase15/1600/Fifteen102Street.png) puts empty sites beside occupied homes. The reference shows [small shops with parking](../Citystate%20Metropolis/images/06-buildings/diner-with-parking_13m30s.jpg) and [pedestrian frontage](../Citystate%20Metropolis/images/04-zoning/lots-on-pedestrian-street_35m12s.jpg). | Phase 15 specified zero on-site parking for the homes. A door count alone cannot establish whether a customer, a delivery driver or a worker can reach a proposed shop. |

The old gap table understates Tidehaven. [The HUD](../Assets/Scripts/Hud.cs) already offers nine demand groups, daily changes and a zoning shortcut. [Supply comparison](../Assets/Scripts/SupplyComparison.cs) includes funded capacity. [Street cards](../Assets/Scripts/StreetCards.cs), [staffing](../Assets/Scripts/Simulation/Staffing.cs) and [street tracing](../Assets/Scripts/StreetTrace.cs) already expose applicants, employment, goods and visits. Reuse those tools from the selected lot. Keep quick purchase available.

## 103 · Correct the street inspector and show the whole purchase · M

Fix an identifiable reading error first. [StreetCard](../Assets/Scripts/BlockStreetView.cs) uses `t.jobs` for every non-home. [DailyLife](../Assets/Scripts/Simulation/DailyLife.cs) records standalone business workers in `t.people`. Use [Catalog.FilledJobs](../Assets/Scripts/Catalog.cs) as [BlockSales](../Assets/Scripts/BlockSales.cs) already does. Show both residents and staff on mixed-use sites.

Use the existing parent order links to switch between the whole street and a single stage. Put **due now**, **already paid** and **remaining optional work** together. Name the time window for eligibility and show the current stage alongside the street age. Let the player explicitly attach an earlier frontage purchase with a recorded cost. The Phase 15 trial bought it before opening the row tool. Leave unlinked historical costs unknown.

**Pass** — A staffed shop, office and factory match their rosters. Replay the new street with the frontage explicitly linked. Show $1,320 already paid, $435 for lots and $240 for the connector. Resume for $435, bringing the street to $2,430. Verify undo, reload, a separate unrelated road and the original order receipts. Never add overlapping citywide cash periods.

## 104 · Show the operating gap before recommending growth · M

In the [resumed city budget](../Build/Phase15/1280/Fifteen96.png), monthly taxes bring in $343, fares bring in $0 and services and networks cost $455. **The operating shortfall is $112.** Interest of $236 and principal of $472 bring the cash shortfall to $820 per month. Paying off the loan alone leaves that $112 gap at current activity.

Add these subtotals to [Budget](../Assets/Scripts/Budget.cs) and [TreasuryChoices](../Assets/Scripts/TreasuryChoices.cs). Distinguish the current rate, settled monthly cash and housing receipts. [CitySim.Stats](../Assets/Scripts/Simulation/CitySim.cs) already includes debt service. Reuse [CashChanges](../Assets/Scripts/CashChanges.cs) and [MunicipalAccounts](../Assets/Scripts/MunicipalAccounts.cs).

**Pass** — Reconcile the reproduced branch from $191,737 to $305,284 with $126,415 net citywide housing receipts, $2,430 construction and $10,438 net other outflows. Verify a local permit, resale, aid and a regional transaction across a midmonth reload. [CivicLedger](../Assets/Scripts/Simulation/CivicLedger.cs) scales GDP by 100. [HousingBank](../Assets/Scripts/Housing/HousingBank.cs) applies a separate suburban revenue share. Trace the units and recipients before changing any rates. Preserve the old economy as the baseline.

## 105 · Show what could open and hire on this street · M–L

From a demand group or a waiting sign, keep the selected address and compare one smaller home, a shop and an office. Offer an industrial comparison where the district permits it. Show city demand, remaining connected demand, minimum viable size, utility readiness, permitted starts, job capacity and available applicants separately. Explain the first obstacle and take the player to the relevant control.

Reuse [ZoneDemand](../Assets/Scripts/Simulation/ZoneDemand.cs), [OpeningMarket](../Assets/Scripts/Simulation/OpeningMarket.cs), [OpeningOutlook](../Assets/Scripts/OpeningOutlook.cs) and [WorkforcePanel](../Assets/Scripts/WorkforcePanel.cs). A permit can clear with zero applicants. Keep hiring estimates separate from the permit decision.

**Pass** — Reproduce the [one of three smaller homes](../Build/Phase15/1280/Fifteen101.png) result on the first street. Compare two employers competing for the same workers and a disconnected employer. Respect prior reservations, manual hiring and market restrictions. Count each available applicant once across a combined plan. Opening the comparison spends nothing.

## 106 · Change individual lots without losing the street · L

Bring [ProjectRevision](../Assets/Scripts/ProjectRevision.cs) and [ParcelDivision](../Assets/Scripts/ParcelDivision.cs) into [row review](../Assets/Scripts/RowReview.cs) and [deferred purchases](../Assets/Scripts/StagedBlock.cs). Let the player retain a home, lower its minimum, split a suitable parcel or propose a different use on selected vacant land. Show changes in homes, jobs, parking, costs and eligible starts. Keep one visible street and store linked orders by use so existing single-use saves remain readable.

[BlockSales](../Assets/Scripts/BlockSales.cs) currently takes the first lot's kind for the row and retires entries on a use change or split. Preserve the original transaction and follow each replacement explicitly. Recheck the full stage on reopening and identify conflicts per lot.

**Pass** — On a curved street, keep occupied homes untouched, convert one vacant frontage to retail, divide another and defer an office. Reload after another use takes the deferred land. Keep unaffected proposals editable. Verify pins, planting, district limits, original receipts, undo and no second land payment for an already paid title.

## 107 · Connect the block around an obstacle · L

The [reference curve](../Citystate%20Metropolis/images/03-roads/drawing-a-curve_55m06s.jpg) and [diagonal frontage](../Citystate%20Metropolis/images/04-zoning/lots-on-diagonal-road_22m48s.jpg) are ordinary street tools. Tidehaven already draws both in [StreetDesigner](../Assets/Scripts/StreetDesigner.cs). [BlockWorks](../Assets/Scripts/BlockWorks.cs) still requires two aligned straight streets. Reuse the normal road preview for a single diagonal or curved link while retaining the draft. Price surveyed length, junctions, upkeep and lost access before confirmation.

**Pass** — Retain the existing $120 straight connection test. Route a second link around a protected title. Compare the quote with the ordinary road tool, pay once, then verify the merged utility forecast, actual permits, direction of travel and existing stops. Reject a collision, cancel and undo without losing the draft.

## 108 · Prove the walk, driveway and delivery at one shop · L

[BlockSurvey](../Assets/Scripts/BlockSurvey.cs) can end a walk at a curved curb but starts the cut between aligned rectangles. Allow a suitable shared edge on tapered sites. Use [PublicPaths](../Assets/Scripts/Walking/PublicPaths.cs) and the same site boundaries for preview, reservation and actual routing. At the shop show walking access, customer parking and loading separately.

**Pass** — Preserve the eight-title, 348 m² Phase 15 example. On a second site, follow a pedestrian through the paid passage after reload, a driver through a driveway requiring a turn and a delivery from its legal stopping place to the door. Close each route independently. Show the actual detour or failure. Keep the neighboring school's 20 usable bays and verify a pedestrian-only frontage without inventing vehicle access.

## 109 · Follow an employer from the street to the accounts · M–L

Give business orders a workplace view in [BlockAccount](../Assets/Scripts/BlockAccount.cs), which currently directs them to a residential block for household data. Keep one compact selection across plan, sale, construction and operation. Link staffing, absences, orders, deliveries and tax band to [Operations](../Assets/Scripts/Simulation/Operations.cs), [StreetTrace](../Assets/Scripts/StreetTrace.cs) and the [employment map](../docs/STREET-SURVEY.md). Show the address's tax base and distinguish estimates from city receipts after group rounding. Keep household wage history on the same street.

**Pass** — Follow a vacancy to a worker and their [commute](../Citystate%20Metropolis/images/14-citizens/commute-on-map_40m24s.jpg), then back to the original storefront. Compare an empty, staffed and closed business. Capture the same camera at preview, opening and dusk. Check roof edges, shop signs, entrances, trees and delivery activity against the actual lot. Verify keyboard navigation and large text with the construction list closed.

## 110 · Test whether employers close the gap · M–L

Extend [PhaseFifteenTrial](../Assets/Scripts/PhaseFifteenTrial.cs). First replay all four branches and explain drift. Phase 15 changed both timing and floor minimums in its resumed branch. Add a day-91 resume with unchanged minimums to isolate that effect.

Save the five-lot city at the end of day 90. Restore **that same save** for every alternative. Compare leaving the rest empty, the revised five homes, replacing one of those homes with a small shop, replacing the same one with an office, and a combination of employers. Keep roads, taxes, debt policy, service budgets and all other parcels fixed. Test a connector separately. Record any rejected plan. Repeat on a second seed and a normal-debt start before proposing balance changes.

**Pass** — At 30, 90, 120 and 360 days after the decision, record paid works, actual starts, residents, new hires versus transfers, unfilled jobs, school staff and attendance, deliveries, commute, taxes by band, spending, debt service, housing receipts and lowest cash. Require zero unexplained cash. Include a final 90 days without new city purchases and report any private development. A sustained operating surplus means three consecutive closed months above zero before debt and irregular receipts. Report the after-debt result separately, including failure.

## Delivery and remaining gaps

Build one item at a time. Keep quick placement, old saves and default availability. Use the shared Mac player and capture each item at 1600 × 960 and 1280 × 720 with large text. Keep reference images internal and preserve Tidehaven's own visual language.

- **Road elevation** deserves its own phase covering clearance, grades, crossings, routing and utilities. The [height control](../Citystate%20Metropolis/images/03-roads/road-panel-two-way_04m06s.jpg) alone does not demonstrate tunnels.
- **Country rankings** need a dated comparison dataset and compatible GDP units. Until then use the city's own history.
- **Dense-city visuals** still need a matched [downtown](../Citystate%20Metropolis/images/17-final-city/downtown-and-rows_58m36s.jpg) and [industrial](../Citystate%20Metropolis/images/17-final-city/industry_58m24s.jpg) review at different distances, including frame time. The Phase 15 waterfront establishes little about a full skyline.
