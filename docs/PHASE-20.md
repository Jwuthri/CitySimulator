# Tidehaven · Phase 20 proposal · 135–142

**Build a whole block around a bend, then help the last empty lots find a use.** Start by making the ground plan readable. Extend Fill to irregular streets, give the leftover land to the right addresses and vary the buildings. Then explain which proposals can pay for themselves and follow the families who move in.

## What the comparison changes

I reviewed the [reference notes](../Citystate%20Metropolis/README.md), all 100 reference screenshots, both sets of 40 [Phase 19 player captures](../Build/Phase19/Gallery.html), the [playtest results](../Build/Phase19/Results.md) and current C# sources. The reference captures show one early city. The design and tests below are proposals for Tidehaven. The Build links point to local playtest evidence.

| What the player sees in the reference | What still gets in the way in Tidehaven |
|---|---|
| [Ground uses during placement](../Citystate%20Metropolis/images/04-zoning/multiple-lots-preview_06m18s.jpg) and [floor ranges](../Citystate%20Metropolis/images/04-zoning/office-panel-floor-range_25m06s.jpg) | The [dock](../Build/Phase19/1280/128-Dock.png) shows one floor number and “Stage · 1/4”. The [same review](../Build/Phase19/1280/127-Market.png) has zero eligible, one in review and three blocked. On the [bend](../Build/Phase19/1280/130-Diagonal.png), a group badge covers the gap area. |
| [Triangular frontage](../Citystate%20Metropolis/images/04-zoning/lots-on-diagonal-road_22m48s.jpg), [back-to-back plots](../Citystate%20Metropolis/images/04-zoning/infill-back-to-back_14m18s.jpg) and [gardens](../Citystate%20Metropolis/images/04-zoning/narrow-lots-with-backyards_32m12s.jpg) | A row can turn onto the diagonal. Area Fill still looks for straight frontage, and [Attach garden](../Build/Phase19/1600/130-Garden.png) accepts one particular side strip. Curved remainders already support taper, planting and passage tools. |
| [Narrow apartments](../Citystate%20Metropolis/images/06-buildings/narrow-apartments_35m48s.jpg) and [a mixed skyline](../Citystate%20Metropolis/images/17-final-city/downtown-and-rows_58m36s.jpg) | Tidehaven has styles, palettes and [detailed curved buildings](../Build/Azure14/Results.md). The [controlled build-out](../Build/Phase19/1600/131-Survey4.png) still repeats roof silhouettes. The ordinary [shop orbit](../Build/Phase19/1600/131-Roof0.png) covers one building type. |
| [Demand by group](../Citystate%20Metropolis/images/02-hud/demand-tooltip_19m00s.jpg), [mixed progress on one street](../Citystate%20Metropolis/images/05-growth/row-houses-built-next-to-signs_27m36s.jpg) and [household factors](../Citystate%20Metropolis/images/06-buildings/panel-2-scores-more_18m12s.jpg) | A [smaller offer](../Build/Phase19/1600/129-Fit.png) worked separately. Neither day-90 review changed a title. The [staged street](../Build/Phase19/1280/134-0-2.png) still has six waiting at day 720. The school experiment used different homes and the financial runs recorded zero pupils. |

The original gap table predates much of this work. Keep the existing roads, junction tools, map generator, service budgets, problem signs, group taxes, loans and transit. The [depot](../Assets/Scripts/DepotYard.cs) and [line cost table](../Assets/Scripts/LineCosts.cs) also exist. Defer more map presets, rankings and citywide overlays while the basic block still takes several tools to finish.

## Build order

### 135 · Make the compact plan readable before purchase · M

Use [ZoneDock](../Assets/Scripts/ZoneDock.cs), [RowReview](../Assets/Scripts/RowReview.cs) and [StagedBlock](../Assets/Scripts/StagedBlock.cs). Show the actual minimum–maximum or exact floor rule, purchase total, and separate eligible, review, blocked and deferred counts. [QuoteStarts](../Assets/Scripts/OpeningOutlook.cs) includes review. Keep it out of any count labelled ready to start. In plan view distinguish footprint, paved access, usable bays and planting. Reserve space for gap labels before placing grouped badges. Reveal more detail on selection.

**Pass** — Reproduce the four-lot and sixteen-lot captures at both sizes. The player can select the eight-metre gap and the neighbouring group separately, read the price, find the door and switch between ground plan and future buildings without losing the draft. Check Enter, undo and cancel.

### 136 · Fill a block bounded by straight and curved streets · L–XL

[FillStreet](../Assets/Scripts/StreetFrontLots.cs) scans four directions and its road filter excludes curves. [Subdivide](../Assets/Scripts/AdaptiveLots.cs) falls back to grid footprints. Reuse [JoinedRow](../Assets/Scripts/JoinedRow.cs), [CornerRow](../Assets/Scripts/CornerRow.cs) and existing boundary fitting to trace connected frontage inside the selection. Divide from both sides toward a shared rear boundary. Keep occupied and pinned sites fixed. Show the reason for every unusable wedge.

**Pass** — Drag Fill in opposite directions over a triangle, a curved block with a shop already built and a block with two opposing streets. Compare boundary sets, addresses and bills. Each square metre inside the surveyed area belongs to a title, public land, protected land or an explicit gap exactly once. Reject overlaps, inaccessible doors and disconnected arms. Buy, reload and repeat.

### 137 · Give irregular homes usable rear and side gardens · L

[JoinGarden](../Assets/Scripts/BlockFronts.cs) requires an unlocked rectangular home and a 2–32 m strip. [FreeLots](../Assets/Scripts/FreeLots.cs) validates a six-point, axis-aligned outline and [BlockEnvelope](../Assets/Scripts/Architecture/BlockEnvelope.cs) excludes side gardens. Separate the owned garden boundary from the buildable footprint. Let either neighbour take a legal wedge, share it along a boundary, or retain the [public path or planting](../Assets/Scripts/BendWorks.cs). Preview any price and capacity change before approval.

**Pass** — Paint the actual added land. Keep the entrance, usable parking, roof and original planting when only the yard changes. Verify fences, path clearance, [site score](../Assets/Scripts/SiteScore.cs), title count and ownership after undo, staged purchase and reload. Load a Phase 19 garden unchanged.

### 138 · Vary the roofline and frontage on the default street · L

Keep [manual floor bands](../Assets/Scripts/BuildingProfile.cs) and the existing Street palette. The palette in RowReview uses list position. Give automatic choices a stable link to the physical lot and its frontage. Vary compatible roof forms, door recesses, window spacing and shopfronts within one coherent street. Use [FrontageBuildings](../Assets/Scripts/Architecture/FrontageBuildings.cs) and the same envelope for the preview, frame and finished building. Preserve deliberate matching terraces and player overrides.

**Pass** — Compare the same narrow row, tapered apartment and corner shop from street, roof and district heights. Reverse the drag, defer alternate titles and reload. No unrelated façade changes. Check roof and equipment bounds against the supporting outline, including courtyards and shared walls. Capture actual construction alongside the controlled stage views. Measure frame time on the same camera path.

### 139 · Explain when a developer can break even · M

[Builders.Ask](../Assets/Scripts/Simulation/NewBuildings.cs) already calculates the percentage of costs covered. The preview discards it and [ProjectBoard](../Assets/Scripts/ProjectBoard.cs) shows demand beside a cost refusal. Surface the actual calculation where available. For homes show the effect of demand, affordable share, aid and finance. For firms show workers, customers or outside orders as applicable. Distinguish a failed prerequisite, a viable bid without credit, and losing the last crew. Use the same explanation on the draft, sign and project card.

**Pass** — Compare the ordinary low-demand street with the [controlled 72% demand refusal](../Build/Growth/1600/Permit-Costs-Homes.png) where [GrowthFlight](../Assets/Scripts/GrowthFlight.cs) sets a 50% affordable share. Change one input at a time around break-even. Match the simulation, including rounding. If the current rules make break-even impossible through demand alone, say so. Never present an unevaluated cost as zero.

### 140 · Replan a group of waiting lots in one review · L

[SmallerListings](../Assets/Scripts/BlockStreetView.cs) selects size refusals. [StreetChoices](../Assets/Scripts/StreetChoices.cs) compares uses one title at a time. Combine these with [revision](../Assets/Scripts/ProjectRevision.cs) and the ranked market replay. Compare leaving the block alone with a selected mix of smaller homes, changed uses and deferrals of unbought sites. Show the effect on other bidders, doors, bays, fees and review dates. Keep splits separately approved. Do not suggest that a smaller home fixes a cost ratio independent of size.

**Pass** — Keep one profitable listing, switch one eligible site to a different use and leave an unviable site alone. Check every applicant against daily allocation on frozen inputs before and after joining two service areas. Reject stale quotes. Undo restores money, boundaries, rules, paint and prior failure history. Measure actual bids separately.

### 141 · Follow the first households into school and work · M–L

From the purchased street, open one household and show what changed for its members. Connect [StreetWatch](../Assets/Scripts/StreetWatch.cs), [HouseholdView](../Assets/Scripts/HouseholdView.cs), [StreetTrace](../Assets/Scripts/StreetTrace.cs) and [ServiceOutcomes](../Assets/Scripts/ServiceOutcomes.cs). Separate income and housing costs from height limits. Explain reach, enrolment, attendance and effective teaching capacity. Keep hiring, transfer, expansion and a second site comparable without covering the school with simultaneous panels.

**Pass** — Follow families living on the new block. Use the actual hire, transfer and Expand controls. At days 30 and 90 count distinct pupils across both schools, including any losing service. Show one real commute or school journey and a control with the passage closed. Report moves separately from gains for the original households.

### 142 · Measure which changes actually fill a block · M–L

Extend [StreetTrial](../Assets/Scripts/StreetTrial.cs) and the [existing accounts](../Assets/Scripts/StreetAccounts.cs). Repeat the two junctions from matched saves with no build, immediate and staged purchases. Pair each new intervention with an untouched copy of the same layout. Compare irregular Fill with the original row, then test a day-90 revision on identical purchased lots. Run school funding and forced bid conflicts separately. For a genuine refusal with no legal remedy, record no change and test a viable intervention in a second scenario.

**Pass** — At days 30, 90, 360 and 720 reconcile occupied frontage, households, jobs, remaining refusals by cause, school outcomes, walking trips, spend per occupied address, monthly operations, debt and cash. Report when broader lots house more people despite fewer occupied titles. Require one completed, approved revision with a measured outcome before claiming a repair benefit.

The [Phase 19 baseline](../Build/Phase19/1600/years.csv) shows why both measures matter. On the bend, the wide plan housed **134 people in 6 of 13 titles** versus **112 in 10 of 16** for immediate narrow lots. At the right-angle junction staging trailed immediate purchase **42 to 107** residents at day 360 and led **117 to 105** at day 720. Every tested city still had a negative monthly balance after debt.

## Delivery

Build in order, one item at a time. Keep gameplay enabled by default, preserve old saves and use original Tidehaven visuals. Test each change in the shared Mac player with temporary cities at 1600 × 960 and 1280 × 720 with large text. Capture the visible control and its result. Label controlled fixtures separately from ordinary play. Keep reference images outside the game.
