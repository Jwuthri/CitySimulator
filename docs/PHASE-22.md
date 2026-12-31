# Tidehaven · Phase 22 proposal · 151–158

**Buy the next few lots that can open, then see whether the neighbourhood can support its services.** Keep the triangle with a corner shop as the playable example. The player should be able to pick the right land, see what will fit, decline a poor offer and come back for the rest.

This continues the [Phase 21 zoning work](PHASE-21.md). The [regional campaign](PHASES-22-30.md) has its own numbering.

## What still differs

I reviewed the [reference README](../Citystate%20Metropolis/README.md), its 100 images, the 52 [Phase 21 player captures](../Build/Block21/final/Gallery.html) and the implementation below. The reference covers one early city. Its screenshots show the player’s choices and their visible results. They cannot establish a permit formula, a street tracing algorithm or a target growth rate for Tidehaven.

| Reference | Remaining gap in Tidehaven |
|---|---|
| [Diagonal frontages](../Citystate%20Metropolis/images/04-zoning/lots-on-diagonal-road_22m48s.jpg) and [back-to-back homes](../Citystate%20Metropolis/images/04-zoning/infill-back-to-back_14m18s.jpg) | The [triangle](../Build/Block21/verified/1600/144-Face1.png) linked 16 entrances. The initial enclosure still follows neighbouring road tiles. A narrow opening can disappear at that scale. Open and oversized selections get the same drag hint. |
| [Multi-lot preview](../Citystate%20Metropolis/images/04-zoning/multiple-lots-preview_06m18s.jpg), [painted school](../Citystate%20Metropolis/images/07-services/school-lot-trees-painted_45m00s.jpg) and [finished school](../Citystate%20Metropolis/images/07-services/school-built_45m30s.jpg) | The [compact plan](../Build/Block21/verified/1280/147-Mix1.png) makes the outlines easy to follow. Parking, usable gardens, entrances and the single changed shop are harder to distinguish. The [finished street](../Build/Block21/verified/1600/146-Front1.png) used forced completion for inspection. |
| [Demand by group](../Citystate%20Metropolis/images/02-hud/demand-tooltip_19m00s.jpg) and [occupied homes beside signs](../Citystate%20Metropolis/images/05-growth/row-houses-built-next-to-signs_27m36s.jpg) | Tidehaven has signs, demand and cost explanations. The [notice](../Build/Block21/verified/1280/148-Changed1.png) can quote a price beside land that is no longer available. Reviewing a change reopens every valid draft in the block. |
| [Smaller utility](../Citystate%20Metropolis/images/07-services/water-station-lot_16m06s.jpg), [school staffing](../Citystate%20Metropolis/images/07-services/service-panel-capacity-expand_46m36s.jpg), [early](../Citystate%20Metropolis/images/09-economy/budget-early_12m54s.jpg) and [later budget](../Citystate%20Metropolis/images/09-economy/budget-later_47m54s.jpg) | Individual sizing and [school estimates](../Build/Block21/verified/1280/149-School1.png) exist. The player still has to combine multiple forecasts to see what the first occupied streets can sustain. The last three rows of the [small ledger](../Build/Block21/final/1280/150-Day720-1.png) overlap. |

The original gap table predates [map generation](../Assets/Scripts/MapDesigner.cs), [four-use planning](../Assets/Scripts/StreetChoices.cs), [street editing](../Assets/Scripts/StreetDesigner.cs), [problem markers](../Assets/Scripts/ProblemPins.cs), [service controls](../Assets/Scripts/ServicePanel.cs), [nine tax groups](../Assets/Scripts/Simulation/Treasury.cs) and [line costs](../Assets/Scripts/LineCosts.cs). Keep those systems. Defer deeper terrain sculpting, more facade sets and additional city rankings.

## What the last trials tell us

From the [day-720 results](../Build/Block21/final/Results.md) and [ledger](../Build/Block21/final/1600/blocks.csv) across 12 purchase runs and two controls

- Of 206 purchased lots, 63 were occupied, two under construction and 141 still listed. **132 listings failed the developer cost test and nine exceeded available demand.** These are repeated scenarios on two layouts. Lowering floors can address size. A smaller home at unchanged demand and policy can still fail the same cost calculation.
- All 14 cities ran monthly deficits. Each paid **$708** in debt service at the final close. Even before debt, operations ranged from **−$305 to −$158**. The triangle’s drag selection with a shop ended at −$158 before debt versus −$270 with no purchase, a $112 improvement. Its $309,517 cash balance includes other flows. The experiment started with a loan, roads, utilities, homes, industry and a school.
- With the same inward mixed layout, immediate purchase, a second purchase on day 61 and approval on the first notice produced **26 / 123 / 88** triangle residents and **88 / 92 / 20** on the straight block. The test approved the entire available remainder. The player still controls purchases. These runs do not establish a best day to buy.

## Build order

### 151 · Make the block accounts legible and establish the baseline · M

Fix the overlapping columns in [StreetAccounts](../Assets/Scripts/StreetAccounts.cs). Give month, operations, debt payment and net their own headings. Distinguish street age from city day, the current HUD estimate from the last close, and city totals from street spending. Link to the existing [cash breakdown](../Assets/Scripts/CashChanges.cs). Record the unchanged simulation before altering any rules.

**Pass** — At 1280 × 720 with large text and 1600 × 960, read every value with both panels open. Reconcile the triangle’s age 720 with city day 750 and −$226 less $708 giving −$934. Preserve all 56 baseline rows or document any drift in the shared build.

### 152 · Follow the actual curb around a block · L–XL

Use [TraceFace](../Assets/Scripts/StreetFrontLots.cs) to find nearby candidates. Follow joined ground-level street edges for the final boundary, including curves and junction mouths. Highlight the exact opening when a loop leaks. For an ambiguous junction or a size limit, explain which applies and keep drag Fill. Reuse [parcel conflict checks](../Assets/Scripts/StreetParcels.cs) and [shared boundaries](../Assets/Scripts/BlockFronts.cs).

**Pass** — Open and close a gap narrower than a tile. Test adjacent triangles, a pedestrian edge, a bridge and a curved cul-de-sac. Different clicks inside one enclosure produce the same inward titles and quote. Preserve the shop, planted gardens and paths through purchase, reload and undo.

### 153 · Show what will actually be built at street scale · M–L

Use the existing [site rendering](../Assets/Scripts/PlacementPlan.cs) and [row review](../Assets/Scripts/RowReview.cs). Give footprints, parking, entry paths and usable yards distinct values at normal zoom. When switching plans, highlight only changed addresses. Keep detailed bay markings and entrance routes on selection. In building view distinguish likely openings from the full permitted envelope.

**Pass** — Find the altered shop, its driveway and a painted garden without opening a second panel. Capture the same camera in plan, construction and ordinary occupation. Extend [roof checks](../Assets/Scripts/Architecture/BlockEnvelope.cs) beyond plate area and triangle centres to stepped walls, courtyard openings and equipment clearance. Verify a tapered home and corner shop after reload.

### 154 · Match the proposed fix to the developer’s refusal · L

Connect [builder bids](../Assets/Scripts/Simulation/NewBuildings.cs), [local demand](../Assets/Scripts/Simulation/ZoneShares.cs), [smaller plans](../Assets/Scripts/MarketFit.cs) and the [applicant queue](../Assets/Scripts/OpeningOutlook.cs). For a size refusal, preview a smaller legal opening. For costs, show the demand or policy change needed and rerun the real bid. Keep bank credit, jobs and customer shortages separate. Show later [housing permit conditions](../Assets/Scripts/Housing/HousingMonth.cs) separately from the initial bid.

**Pass** — A smaller plan clears a size limit. An unchanged cost ratio still fails after shrinking. Two sites competing for one opening cannot both claim it. Verify the next simulated decision with unchanged inputs. Leave an honest wait option when no legal edit helps.

### 155 · Let one useful notice lead to one affordable purchase · L

Open [deferred proposals](../Assets/Scripts/StagedBlock.cs) focused on the addresses that changed. Show newly eligible, under review, unchanged and lost frontage separately. Offer selected lots, eligible lots and all available lots with fresh totals. Reuse [first-stage selection](../Assets/Scripts/FirstWave.cs). Carry unbought titles and unresolved conflicts forward through subsequent purchases. Give unavailable land a reason without a purchase price.

**Pass** — Recover one offer, obstruct a second and leave a third unchanged. Approve only the first. Reload, clear the obstruction and buy the second later. Check multiple linked stages, no duplicate charge or notice, no automatic reservation, stale quote rejection and undo.

### 156 · Size the first services for the actual stage · L

Extend [linked works](../Assets/Scripts/BlockWorks.cs) and [block forecasts](../Assets/Scripts/BlockOutlook.cs). Compare spare supply, a smaller site, local expansion and waiting. Include waste alongside power and water. Use the existing service designer for custom footprints. Count committed demand first. Show capacity now, capacity with funded vacancies filled, setup cost and the monthly increase. Keep school hiring and transfers explicit.

**Pass** — Compare two stages on separate networks. A disconnected plant supplies nothing. Avoid charging for the same road twice. Confirm the quoted waste service reaches the street. Check the next payroll and actual pupils served, including any loss at a donor school.

### 157 · Give the mayor a path back to monthly balance · L

Bring [cash projections](../Assets/Scripts/TreasuryChoices.cs), [budget controls](../Assets/Scripts/Budget.cs) and [housing payments](../Assets/Scripts/Housing/HousingBank.cs) into the two-plan comparison. Start with doing nothing. Compare the selected purchase, a smaller staffed package and a debt repayment using the same available cash. Separate recurring taxes and upkeep, recurring property receipts, transaction income, grants, interest and principal. Identify estimates and show the first month that needs reserves or credit.

**Pass** — Save the forecast and compare it with three actual closes. Repayment changes financing without improving operating income. A land sale cannot turn the recurring indicator green. Show the remaining shortfall if all choices fail. Investigate cost or revenue calibration only after isolating the cause in a normal start.

### 158 · Test a growing neighbourhood from an ordinary start · M–L

Extend [BlockTrial](../Assets/Scripts/BlockTrial.cs). Replay the original 14 cases. Add matched purchases of only changed titles versus the whole remainder at the same notice. Separately vary service sizing and debt repayment, one change at a time. Add a fresh city using normal starting funds and player-built roads and services. Keep forced completion confined to labelled architectural checks.

**Pass** — At days 30, 90, 360 and 720 record purchase dates, waiting causes, occupied frontage, households, filled jobs, pupils, trips, service loads, monthly flows, debt, lowest cash and reconciliation residual. Require zero unexplained cash and matching outcomes across both sizes. Report whether any ordinary start sustains three consecutive positive closes after debt without emergency borrowing or losing essential coverage. Publish failures alongside improvements.

## Delivery

Implement one item at a time, enabled by default, with old-save checks. Test each in the shared Mac player at both sizes and capture the action and result. Keep reference images outside the game and use Tidehaven’s visual language. This document proposes work only.
