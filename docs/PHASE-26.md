# Tidehaven · Phase 26 proposal · 183–190

**Can a player find a sustainable second street while looking at the map?** Keep the street in view as the player draws lots, discovers the first constraint, tests a fix and checks the first three bills. A house, a utility and a collection yard should all answer the same questions about cost, opening day and people served.

This follows [Phase 25](PHASE-25.md). The [regional campaign](PHASES-22-30.md) has separate numbering. Planning only.

## What the comparison uncovered

I reviewed the [reference notes](../Citystate%20Metropolis/README.md) and all 100 screenshots across 17 topics. They show one early-access city. I also inspected 26 archived Tidehaven captures from [street reviews](../Build/Block22/smoke/1600/156-Services.png), [parcel tools](../Build/ParcelTools/ToolsDiagonal.png) and [planning](../Build/PlanningFinal/Outlook.png). These predate the latest controls. The checks below use current source and saved results. No fresh player or visual test was run.

| Reference evidence | What Tidehaven already does | What still gets in the player's way |
|---|---|---|
| [A diagonal row](../Citystate%20Metropolis/images/04-zoning/lots-on-diagonal-road_22m48s.jpg), [freeform yard](../Citystate%20Metropolis/images/07-services/landfill-freeform_30m36s.jpg) and [painted school](../Citystate%20Metropolis/images/07-services/school-lot-trees-painted_45m00s.jpg) all keep the site visible. | [ZoneDock](../Assets/Scripts/ZoneDock.cs) supports multiple lots, single lots, fill and free drawing. [BlockDesigner](../Assets/Scripts/BlockDesigner.cs) can hold a service beside the row. | The compact review shows permit counts. The tax range appears in the stage brush, utility timing in Works and financing in Balance. The same decision requires switching views. |
| [Demand](../Citystate%20Metropolis/images/02-hud/demand-tooltip_19m00s.jpg) and [resource gauges](../Citystate%20Metropolis/images/02-hud/resource-gauges_18m42s.jpg) explain a change and how much more fits. | [CityBar](../Assets/Scripts/CityBar.cs) shows live net and four demand readings. [ServiceDesk](../Assets/Scripts/ServiceDesk.cs) already reports local spare supply and committed users. | During a drag, the player needs to see which front loses service first and whether the street still fits if an existing plant is funded for less. |
| [Service staffing](../Citystate%20Metropolis/images/07-services/service-panel-capacity-expand_46m36s.jpg), [missing workers](../Citystate%20Metropolis/images/08-problem-icons/missing-workers-tooltip_45m48s.jpg) and [collection failures](../Citystate%20Metropolis/images/08-problem-icons/garbage-everywhere_29m30s.jpg) connect capacity to consequences. | [CollectionReview](../Assets/Scripts/CollectionReview.cs) distinguishes access, reach and crew. [ResponsePlanning](../Assets/Scripts/ResponsePlanning.cs) can compare a hire or transfer. | A proposed yard gets current, one-hire and fully staffed estimates. An existing yard needing two real workers can still leave the player guessing which doors will be served and who loses staff. |
| [Early](../Citystate%20Metropolis/images/09-economy/budget-early_12m54s.jpg) and [later](../Citystate%20Metropolis/images/09-economy/budget-later_47m54s.jpg) budgets put receipts, funding and debt together. | [Budget](../Assets/Scripts/Budget.cs), [CityBill](../Assets/Scripts/CityBill.cs) and [MunicipalAccounts](../Assets/Scripts/MunicipalAccounts.cs) cover all nine bands, cost categories, loans and land receipts. | City net includes the current land levy. The street estimate omits the added assessment. Repayment is a separate alternative to building. The decisive combination in the study cannot be priced as one plan. |
| [Headlines](../Citystate%20Metropolis/images/12-milestones/headlines-advice_43m00s.jpg) and [goal progress](../Citystate%20Metropolis/images/12-milestones/goals-progress_48m06s.jpg) make the next action legible. | [Goals](../Assets/Scripts/Goals.cs) already links advice to buildings. [StreetAccounts](../Assets/Scripts/StreetAccounts.cs) compares three closes. [StreetCollections](../Assets/Scripts/StreetCollections.cs) follows the first 30 days. | A positive live rate cannot tell the player whether the street stayed solvent and served through three closes. The current first-close comparison can miss a change in land receipts. |

The reference supplies interaction ideas. The land levy, crew choices and tests below come from Tidehaven.

## Why this comes next

[Item 182](../Build/Block182/Results.md) ran 120 paths with a common day-90 decision per layout and yard location. It used [direct catalogue orders](../Assets/Scripts/StreetChecks23.cs) on a 64 × 64 map. None of the isolated changes passed. The strongest common plan placed the yard nearer both streets, aimed for at least two workers, funded both utilities at 20%, repaid $9,702, kept school funding and used a 0.5% annual city land levy.

| Day 720, dollars per month after debt | Mixed | Residential-heavy |
|---|---:|---:|
| Original 16-title purchase | −235 | −372 |
| Working plan, wait | −19 | −68 |
| Working plan, buy 4 | +19 | −52 |
| Working plan, buy 16 | **+92** | **+42** |
| Buy 16, keep the loan instead | −24 | −74 |
| Buy 16, no city land levy | −62 | −136 |
| First three qualifying closes with 16 | Day 90 | Day 120 |

Three details from the [monthly records](../Build/Block182/months.csv) should drive the design.

- **The land levy changes the answer.** It supplied $152 of $269 and $177 of $304 in closing monthly income. The matching waits already collected $77 and $91. The differences were **+$75 and +$86** across the cities. Changes on existing sites can contribute to those differences too.
- **Cheap can mean unstaffed.** In the mixed layout, funding the school at 10% in the no-levy comparison reduced the deficit from $62 to $39 while the student count fell from two to zero. Show the lost service beside the saving.
- **A large cash balance can hide weak operations.** At the first mixed close, cash rose from $12,099 after purchase to $40,234. Operations accounted for $68. The remaining $28,067 needs a source breakdown. The zero reconciliation residual confirms the money was recorded, but does not establish that every receipt used the right units.

## Build order

### 183 · Trace the first street from founding cash to the first bill · S–M

Extend [StreetViability](../Assets/Scripts/StreetViability.cs) and [CashBasis](../Assets/Scripts/CashChanges.cs). Record founding costs, the day-90 balance before repayment, every payment in the order and the sources of the first cash jump. Separate local and regional permits, transfers, sales, aid, reserve movements, recurring receipts and debt. Follow the largest item through [HousingBank](../Assets/Scripts/Housing/HousingBank.cs) to the payer. Compare the fixture's prices, dimensions and fees with [TrackBlock](../Assets/Scripts/BlockSales.cs) and the normal placement rules.

**Pass** — Explain the $28,067 mixed and $29,447 residential-heavy differences to the dollar. Identify when repayment first becomes affordable while leaving enough cash for the proposed construction. Preserve the original [checkpoints](../Build/Block182/checkpoints.csv). Report any mismatch before changing a rule.

### 184 · Keep the next decision beside the cursor · M

Use the existing [compact dock](../Assets/Scripts/ZoneDock.cs) and [stage brush](../Assets/Scripts/StreetPurchase.cs). Keep only the purchase price, extra monthly cost and first constraint in one short strip. Mark the affected lot or service on the map. Selecting the reason should lead directly to the relevant action. Put the comparisons behind one deliberate click. Keep the same feedback when switching from lots to a painted service.

**Pass** — Drag across a bend from four titles to sixteen, remove one and restore it. Price and the affected door update during the stroke. Pinned lots, camera, brush and A/B drafts survive a service edit or cancel. Keep doorways, planting and parking legible at 1280 × 720 with large text.

### 185 · Show what the land contributes · M–L

Use the completed local area and value rule in [CivicLedger](../Assets/Scripts/Simulation/CivicLedger.cs). Extend [StreetRevenue](../Assets/Scripts/StreetRevenue.cs), [StreetYield](../Assets/Scripts/StreetYield.cs) and the bill comparison. Separate existing city receipts, the change from the rate on existing land, and newly completed sites. Keep the nine household and employer bands separate. Label the city levy and [housing land-value charge](../Assets/Scripts/Housing/HousingMonth.cs) clearly. Trace their different bases and payment paths before drawing conclusions about household costs.

**Pass** — Street plus rest reconciles to city land tax after citywide rounding. Test an irregular parcel, a completed vacancy, a pending title, a mapped building and a rate change mid-month. Show original and projected rates separately from settled cash. Do not count a housing payment twice or book a speculative receipt.

### 186 · Right-size existing utilities without expanding them · M

[BlockWorks](../Assets/Scripts/BlockWorks.cs) currently treats picking an existing same-kind site as expansion. Add a funding-only choice using [UtilityFit](../Assets/Scripts/UtilityFit.cs), [ServicePanel](../Assets/Scripts/ServicePanel.cs) and the local supply forecast. Show the lowest safe funding, next lower step, savings and first affected address or day. A disconnected source cannot cover a shortfall.

**Pass** — Reproduce 156 units per plant and $17 power plus $12 water in the study without buying an upgrade. Check committed openings, a delayed source and a separate network. Show any service loss alongside the saving, including the school attendance trade-off when comparing staff budgets. Preview and cancel preserve the original site, crew and treasury.

### 187 · Show which doors the next two workers can reach · M–L

Extend [CollectionStudy](../Assets/Scripts/CollectionStudy.cs) and the [hiring list](../Assets/Scripts/WorkforcePanel.cs) to compare zero, one and two additional workers at existing and proposed yards. Reuse truck access, actual candidate eligibility and transfer consequences. Mark unreachable lots separately from a full round. Show today's pickups and the old pile separately.

**Pass** — The mixed town can find two distinct candidates, with any previous employer and lost capacity visible. The residential-heavy town can show that no extra hire is needed. Test an unavailable second worker and an unreachable row. No automatic poaching. Recheck each accepted hire against the current roster.

### 188 · Compare complete plans before spending · L

Extend [StagedBlock](../Assets/Scripts/StagedBlock.cs) and [TreasuryChoices](../Assets/Scripts/TreasuryChoices.cs). Price waiting, the selection and all available lots under the same city assumptions. Let each A/B draft hold a proposed levy, repayment, plant budgets and crew assumptions. Show cash left today, the next three conservative closes and a separately labelled income range. Make it clear which changes affect the whole city. Require an explicit action for each treasury or staffing change.

**Pass** — Show that four and sixteen share the $47 road bill. Explain how keeping debt or changing the levy changes the result. Block an unaffordable combined order. Reprice both designs after a change. Switching drafts spends nothing. Construction undo must not reverse an unrelated tax, loan or hiring decision.

### 189 · Follow the first three closes on the map · M–L

Connect [StreetAccounts](../Assets/Scripts/StreetAccounts.cs), [service continuity](../Assets/Scripts/Simulation/ServiceContinuity.cs), [problem pins](../Assets/Scripts/ProblemPins.cs) and [headlines](../Assets/Scripts/Goals.cs). Service continuity retains 30 days. Save a small summary at each close before that history rolls off. Show the last settled balance and one actionable cause when a month fails. Follow the link to a door, employer, plant or budget row and return to the same view. Distinguish a one-off receipt, a recurring loss and a service failure.

**Pass** — A mid-month outage or missed pickup remains visible after recovery. An old shrinking pile is distinct from a new miss. The residential-heavy result starts at −$18 and qualifies on day 120. The four-title mixed case falls back to −$9 on day 360. Preserve the streak on reload and mark missing history as unknown. Use observed changes in ordinary play. Claim a gain over waiting only with a matched [saved branch](../Assets/Scripts/BranchReview.cs).

### 190 · Repeat the proof through normal construction · L

Keep the 64 × 64 study as the control. Use [MapDesigner](../Assets/Scripts/MapDesigner.cs), the normal founded city path and [BlockTrial](../Assets/Scripts/BlockTrial.cs) as a starting point for a reproducible 512 × 512 test. Build roads, an angled row, utilities, a yard and a school through normal placement. Include one awkward corner and one service redraw. Preserve the day-90 save for matched wait, four and sixteen branches in each layout. Record deviations from the small fixture, including land area, price, workforce and time to occupancy.

**Pass** — Report days 30, 90, 360 and 720 separately per layout. Require more occupied frontage than matched waiting, three consecutive positive recurring closes after debt, no emergency credit, uninterrupted power and water, no missed pickups or growing backlog during those months, and zero unexplained cash. Use actual frontage lengths. No seeded tenants, workers, free infrastructure or forced sales. If a layout fails, publish the smallest gap and its cause before considering a balance change.

## Delivery boundaries

Keep the normal city builder separate from the [regional campaign](PHASES-22-30.md), Live Paris and other start modes. Ship approved changes by default, preserve old saves and keep reference art, names and UI out of the game. Reuse existing tools and keep the map visible. Run the editor checks separately from any future player verification. Only when authorized, test pointer input, linked undo and reload in the running game and capture the same street at 1280 × 720 with large text and 1600 × 960.

**Later work.** A country comparison like the [ranking image](../Citystate%20Metropolis/images/02-hud/gdp-ranking_48m30s.jpg) needs comparable units and a dated dataset. A separate visual pass should compare the [narrow street](../Citystate%20Metropolis/images/06-buildings/narrow-apartments_35m48s.jpg) and [finished block](../Citystate%20Metropolis/images/17-final-city/downtown-and-rows_58m36s.jpg) against fresh Tidehaven views for repeated façades, roof fit, planted edges and street clutter. Existing [lane connections](../Assets/Scripts/Transport/LaneConnections.cs), [layer gauges](../Assets/Scripts/MapLayers.cs), [style choices](../Assets/Scripts/StyleCatalog.cs) and [transit cost comparisons](../Assets/Scripts/LineCosts.cs) make those lower priorities for this phase.
