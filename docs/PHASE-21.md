# Tidehaven · Phase 21 proposal · 143–150

**Click inside a block, see what fits and decide how much to buy today.** The first milestone is a triangle that fills only on the inside, with an occupied corner shop left alone. The second is a choice between two plans for that same land, with the likely openings, school bill and cash needed for each.

## What the comparison changes

I checked the [README](../Citystate%20Metropolis/README.md), all 100 reference screenshots, both sets of [Phase 20 player captures](../Build/Phase20/Gallery.html), the [player results](../Build/Phase20/Results.md) and the current C# paths. The reference documents one early city. Its images show the finished geometry and tools in use. Selecting a closed block in one click, comparing entire drafts and prompting a later purchase are Tidehaven proposals. The images don't establish how the other game implements those decisions.

| Reference evidence | What remains in Tidehaven |
|---|---|
| [Multi-lot preview](../Citystate%20Metropolis/images/04-zoning/multiple-lots-preview_06m18s.jpg) and [diagonal lots](../Citystate%20Metropolis/images/04-zoning/lots-on-diagonal-road_22m48s.jpg) | The [four-lot plan](../Build/Phase20/1280/135-Access.png) shows useful entrance and bay detail. On the [triangle](../Build/Phase20/1280/136-Triangle.png), labels compete with the controls and the selection includes both sides of the diagonal. All 25 doors linked. The issue is which land the player meant. |
| [Back-to-back plots](../Citystate%20Metropolis/images/04-zoning/infill-back-to-back_14m18s.jpg), [yards](../Citystate%20Metropolis/images/04-zoning/narrow-lots-with-backyards_32m12s.jpg) and [narrow apartments](../Citystate%20Metropolis/images/06-buildings/narrow-apartments_35m48s.jpg) | [Deep rows](../Build/Phase20/1280/136-Land1.png) can leave open strips. [Painted gardens](../Build/Phase20/1280/137-Paint.png) work on supported shapes. Curved side wedges are harder. The [finished bend](../Build/Phase20/1600/138-Top4.png) still repeats building shapes. Roof checks were visual. |
| [Demand by group](../Citystate%20Metropolis/images/02-hud/demand-tooltip_19m00s.jpg) and [occupied homes beside listings](../Citystate%20Metropolis/images/05-growth/row-houses-built-next-to-signs_27m36s.jpg) | A [cost explanation](../Build/Phase20/1280/139-Cost.png) and [group revision](../Build/Phase20/1280/140-Mix.png) exist. Whole-block alternatives are hard to compare before spending. At day 720 the two Fill runs still had **12 of 16** and **21 of 25** titles waiting on cost. |
| [School capacity](../Citystate%20Metropolis/images/07-services/service-panel-capacity-expand_46m36s.jpg), [commute](../Citystate%20Metropolis/images/14-citizens/commute-on-map_40m24s.jpg) and [budget](../Citystate%20Metropolis/images/09-economy/budget-later_47m54s.jpg) | The [block school](../Build/Phase20/1280/141-School.png) served 46 pupils in a separate run. The two-year purchase comparisons excluded that school. All 12 day-720 city readings had negative monthly operations after debt, including both no-build controls. Cash on hand alone gives a different impression. |

The README's original gap table is historical. Keep the four uses and floor controls in `ZoneDock`, junction controls in `Hud`, lane editing in `StreetDesigner`, `ProblemPins`, group taxes and credit in `Budget`, and staffing and expansion in `ServicePanel`. Transit already has `DepotYard` and `LineCosts`. Prioritise the gaps above before expanding those catalogues.

## Build order

### 143 · Keep the whole block readable · M

Give [RowReview](../Assets/Scripts/RowReview.cs), [BendWorks](../Assets/Scripts/BendWorks.cs) and [ZoneBatch](../Assets/Scripts/ZoneBatch.cs) one set of screen exclusions for the dock, review panel and gaps. At street scale show the outline, frontage, blocked groups and price. Reveal handles, the entrance route, usable bays and the reason for a refusal on hover or selection. Keep a way to inspect every address.

**Pass** — On four lots and the 25-door triangle, select a gap and both neighbours separately. No label covers a control. Switching plan, building view and zoom preserves selection, edits and the quote.

### 144 · Fill just the block under the pointer · L–XL

[FillStreet](../Assets/Scripts/StreetFrontLots.cs) already follows curved frontage on both sides within a drag box. Trace the connected ground-level street edges around the pointed land, highlight the enclosed side before purchase and feed just those inward-facing stretches to the existing fitter. Preserve drag Fill for open roads. If the trace leaks or is ambiguous, show the break and offer drag selection. Respect protected land, existing titles and grade separation.

**Pass** — Test a triangle, two adjoining blocks, a curve, a bridge and a broken loop. No exterior titles or charges. Picking different points in the same face yields the same boundaries, doors and price. Keep the corner shop, verify purchase and reload, then undo in a separate run.

### 145 · Let opposite rows meet and assign leftover ground · L

Use [BlockFronts](../Assets/Scripts/BlockFronts.cs) and [CurveParcel](../Assets/Scripts/CurveParcel.cs) to fit a shared rear boundary where depth allows. On the remaining wedges offer only valid choices among extending a garden, splitting between neighbours, preserving a public walk and leaving land open. Preview who owns each piece and how much usable yard it adds. Preserve the surveyed building fit, planting and access. Explain any rejected edit.

**Pass** — Test an asymmetric bend, a painted freehand parcel and two fixed neighbours. Check polygon containment and overlap, including thin slivers. Account for the selected land once across titles, protected ground, paths and open space. Keep the existing metre samples labelled as estimates. Save, reload and undo without losing plants or changing a neighbour's door.

### 146 · Fit visible buildings and roofs to irregular plots · M–L

Extend the seeded choices in [FrontageBuildings](../Assets/Scripts/Architecture/FrontageBuildings.cs). Use the actual buildable outline and frontage to vary bays, setbacks and roof breaks on adjoining narrow homes and corner shops. Keep the player's style overrides. Add geometric checks for roof support, exposed wall tops, courtyards and rooftop equipment. Reuse the same footprint through preview, construction and occupation.

**Pass** — Inspect a tapered row, a courtyard, a stepped roof and a corner shop from above and from the pavement. Check intersections and clearances in addition to screenshots. Compare a normal build-out with the controlled orbit, including reload and frame time.

### 147 · Compare two mixes on the same land before buying · L

Keep the original draft beside one editable alternative. Reuse [StreetChoices](../Assets/Scripts/StreetChoices.cs), [OpeningOutlook](../Assets/Scripts/OpeningOutlook.cs) and [FirstWave](../Assets/Scripts/FirstWave.cs). Hold streets, title outlines, pinned lots and paths fixed. Let the player test a shop or office, fewer floors or a smaller first purchase. Re-evaluate the whole queue for competing applicants, credit, staff, utilities and parking. Show eligible, under review, blocked and deferred separately, plus homes, jobs, price and the binding reason. Allow either draft to win.

**Pass** — Compare homes only with one shop on the bend. Include a high-demand case where cost coverage still falls short and a case where two titles compete for one applicant. Switching plans spends nothing. Recheck the selected quote on approval and reject stale changes.

### 148 · Tell the player when a deferred lot is worth revisiting · M

[StagedBlock](../Assets/Scripts/StagedBlock.cs) can already restore deferred lots and report conflicts. Link it to the project board when the first previously blocked proposal becomes viable or its land changes. Show the old obstacle, what changed and the cost to proceed. Group notices by block, allow dismissal and keep manual review available. Separate unbought drafts from purchased listings handled by [ListingReview](../Assets/Scripts/ListingReview.cs).

**Pass** — Recover credit, lose a frontage and leave one cost gap unchanged. Verify one useful notice per change, no repeated daily alerts, no automatic reservation or spending, and a fresh check after reload. Older cities without a saved comparison start quietly.

### 149 · Price a staffed school alongside each plan · L

Connect [BlockOutlook](../Assets/Scripts/BlockOutlook.cs), [FacilityCompare](../Assets/Scripts/FacilityCompare.cs), [ServiceOutcomes](../Assets/Scripts/ServiceOutcomes.cs) and [CashChanges](../Assets/Scripts/CashChanges.cs). Compare current provision, hiring, transferring and expanding for the selected block. Show reachable staffed seats, pupils displaced elsewhere, upfront cost and monthly city balance after debt. At month end compare the estimate with actual attendance, payroll and cash movements. Distinguish citywide flows from costs directly attributable to the block.

**Pass** — Reproduce the two-school case. Hiring added 24 attendees, transfer moved seats and expansion alone added no attendance. Follow the same households and actual routes in the financial run. Report unchanged walks honestly. Reconcile opening and closing cash, including financing and housing flows, without counting receipts twice.

### 150 · Isolate the effects of layout, use and timing · M–L

Extend [StreetTrial](../Assets/Scripts/StreetTrial.cs) and [StreetAccounts](../Assets/Scripts/StreetAccounts.cs). Record the untouched baseline during item 143, before changing Fill. Phase 20 compared a larger homes-only Fill with rows that included a tracked shop and sometimes a passage. A missing shop gives no shop-trip comparison. The paired wide runs also differed by junction. At day 720 the bend housed **216 residents with review versus 134 without**. The straight street housed **91 versus 99**.

1. On each junction, start from the same city, date, selected land and access. Cross two layouts (current box clipped to the test boundary and new inward Fill) with two uses (homes only and the same pinned shop plus homes). Keep the passage and school policy constant. Retain the unmodified box run separately for compatibility.
2. On identical titles compare immediate, fixed-date and player-approved market-triggered purchases. Record delays and every approval. Include no-build and unchanged controls. Pair school choices separately on the same purchased block.
3. At days 30, 90, 360 and 720 report occupied curb, titles, households, people, jobs, refusal causes, distinct pupils attending, measured trips, spend per occupied address, operations, debt service, cash and residual. Mark missing destinations or zero denominators as unavailable.

**Pass** — Match the two resolutions, reconcile the cash ledger and explain differences against the [Phase 20 baseline](../Build/Phase20/1600/years.csv). Report regressions and trade-offs. A higher title count alone does not establish a better neighbourhood.

## Delivery

Implement one item at a time, enabled by default. Keep old saves readable, use original Tidehaven visuals and leave reference material outside the game. Use the shared Mac player and temporary cities at 1600 × 960 and 1280 × 720 with large text at the smaller size. Capture the visible control and result for each item. Label controlled setups separately from ordinary simulation. This is a proposal only.
