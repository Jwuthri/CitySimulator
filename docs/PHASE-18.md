# Tidehaven · Phase 18 proposal · 119–126

**Give the player a way to turn a beautiful plan into an occupied street.** Start at the Phase 17 junction. Keep the shop and the walk, draw smaller homes around the bend, buy a group the market can support, then return to the same street to fix what stayed vacant.

## What the comparison shows

I reviewed the [reference notes](../Citystate%20Metropolis/README.md), all 100 reference images, both sizes of the [42 Phase 17 captures](../Build/Phase17/Gallery.html), the [trial results](../Build/Phase17/Results.md) and the current C# sources. These are observations from one early reference build and existing Tidehaven runs. The proposed tools and tests below are Tidehaven design choices.

| Reference evidence | Current Tidehaven evidence | What the player still needs |
|---|---|---|
| [Narrow gardens](../Citystate%20Metropolis/images/04-zoning/narrow-lots-with-backyards_32m12s.jpg) and [diagonal frontage](../Citystate%20Metropolis/images/04-zoning/lots-on-diagonal-road_22m48s.jpg) show individual houses, entrances and different depths in one stroke. | [The wider bend](../Build/Phase17/1280/Seventeen113Curve1.png) turns successfully but leaves an 8 m strip. [The full block](../Build/Phase17/1280/Seventeen117Plan.png) repeats courtyard forms. | Fit narrower frontages and retain usable yards around a turn. Make deliberate open corners easy to distinguish from leftover land. |
| [The zoning view](../Citystate%20Metropolis/images/04-zoning/multiple-lots-preview_06m18s.jpg) keeps the plan visible. [Finished homes beside signs](../Citystate%20Metropolis/images/05-growth/row-houses-built-next-to-signs_27m36s.jpg) make the market visible after purchase. | [Stage](../Build/Phase17/1280/Seventeen117Plan.png) shows nine lots now, capacity for 849 residents and 31 jobs, and one eligible lot. A lot badge covers the access text. [A year later](../Build/Phase17/1280/Seventeen118.png) only two lots are occupied. Visible listings need 81, 93 or 154 residents against room for 45. | Separate what the city is buying, what could start and what the finished block could hold. Offer a legal smaller plan where the player sees the shortfall. |
| [Parking warning](../Citystate%20Metropolis/images/08-problem-icons/parking-shortage-tooltip_28m54s.jpg) and [commute map](../Citystate%20Metropolis/images/14-citizens/commute-on-map_40m24s.jpg) connect a local problem with a journey. | The shop preview reports no open public bay within 160 m. A later [worker booking](../Build/Phase17/1280/Seventeen116.png) shows a $2 stay and 62 m walk. These are different times and the test controlled availability. | Explain the difference between a reachable garage, a free space now and a booked stay. Test the same person and time before diagnosing a routing bug. |

The [normal-debt trial](../Build/Phase17/player1600.csv) ended at **−$254/month** after debt with empty land and **−$204** with the corner. Adding the $210 walk and $180 curb left that last monthly balance unchanged. All three developed cases finished with 10 residents and 22 staff on the block. That $50 citywide improvement includes changes elsewhere. It cannot establish local profit or prove that the walk had no value.

## Build order

### 119 · Show which lots can start on the map · M

Start here. [RowReview](../Assets/Scripts/RowReview.cs) and [OpeningOutlook](../Assets/Scripts/OpeningOutlook.cs) already calculate permits. Replace the ambiguous repeated “now” counts with **buying**, **ready**, **under review**, **blocked** and **deferred**. Keep full resident and job capacity secondary. Select a badge to see the limiting group, required places, remaining places and the next available action. Reserve screen space for the inspector and access card.

**Pass** — On the unchanged nine-lot draft, identify the one eligible shop and the reason each home waits without leaving the map. A review is never a promised start. Toggle the $120 connector, change selection, fold the panel and use the keyboard at both sizes. No badge obscures text or intercepts a button.

### 120 · Find a smaller legal opening for one lot · M–L

[Projects](../Assets/Scripts/ProjectBoard.cs) tries fewer floors against the lot's current openings. [Street view](../Assets/Scripts/BlockStreetView.cs) tests smaller listings against the remaining pool. [Revision](../Assets/Scripts/ProjectRevision.cs) replays a replacement. Give these entry points and the draft a common comparison using [opening allocation](../Assets/Scripts/Simulation/OpeningMarket.cs), [permit checks](../Assets/Scripts/Simulation/ProjectStatus.cs) and measured floor area. Try a lower minimum, then a smaller building share. Preserve the maximum, use, allowed groups and required parking. Show changes and price before applying.

**Pass** — Reproduce 93 required against 45 available. Return a measured alternative that fits or explain the binding rule and offer division. Two lots competing for those 45 places must share one pool. Preserve older reservations and work underway. Respect painted sites, exact floors and district rules. Cancel changes nothing.

### 121 · Draw varied narrow lots through a real corner · L–XL

Extend [small plots](../Assets/Scripts/StreetFrontLots.cs), [curve stations](../Assets/Scripts/StreetParcels.cs) and [TurnRow](../Assets/Scripts/CornerRow.cs). The turn currently picks the nearest source portal, clamps outgoing widths to at least 14 m and only clips a four-point free lot on a straight return. Trace the actual connected curb through the selected junction. Preview a few legal divisions along it using 120. Let the player keep a garden, distribute spare width or leave a protected gap with a reason.

**Pass** — Draw both ways from an occupied diagonal street into an acute corner and a wider bend. Reject an unrelated nearby street in the same utility network. Show one owner per address, doors, drives, setbacks and reserved walk. Account for the 8 m remainder without forcing an unsafe sale. Keep fixed-width drag, pins, undo and reload.

### 122 · Buy a first stage that keeps the walk · L

[Cost estimates](../Assets/Scripts/BlockOutlook.cs) offer the first half by list position and disable applying it with pins or a crossing. [Deferred titles](../Assets/Scripts/StagedBlock.cs) already preserve plans. Offer an editable first stage containing the chosen anchors and a compatible set of homes. Recalculate the shared market in permit order after every selection. Show the connector, passage, upkeep and unpurchased land separately. Leave buying everything available.

**Pass** — Pin the shop, keep the public passage, select nonconsecutive homes and defer the rest. Fund each shared work once. Check the quote against the actual debit. Reload, occupy one deferred site independently and resume the remaining valid plans with the conflict marked. Deferred land grants no ownership or demand reservation.

### 123 · Rework unsold land from the street · L

Use [parcel division](../Assets/Scripts/ParcelDivision.cs), [use comparisons](../Assets/Scripts/StreetChoices.cs) and [block sales](../Assets/Scripts/BlockSales.cs). From a sign or the waiting list, highlight all stalled listings on that street. Compare leaving them alone, the smaller plan from 120 and a split into independently viable homes. Let the player review several changes together. Recheck every selected site before charging.

**Pass** — Revisit the seven waiting lots. Lock occupied sites and those under construction. If a sale intervenes, require a fresh quote. Retain paint or disclose loss before confirmation. Follow replacement addresses under the original order, preserve the original receipts and 90-day recovery rule, and prove undo restores both land and cash. Never count retired parents as empty homes.

### 124 · Show the street growing into its plan · M–L

[ShowAllStages](../Assets/Scripts/BlockStreetView.cs) combines future and current models. [BlockEnvelope](../Assets/Scripts/Architecture/BlockEnvelope.cs) can repeatedly choose courts on large plots. Offer **first openings** beside **full build-out**. Keep deferred boundaries faint and sold construction distinct from listings. Use measured bars, L plans, courts and narrow homes where they fit. Retain the same roof edges, entrances, garden and planting from preview to completion.

**Pass** — Capture the same street at plan, first sale, frame, opening and dusk, from street and district distances. Identify each state with the construction list closed. Verify roofs meet walls on tapered lots and that growth keeps the agreed frontage. Record median and p95 on the same camera path before and after this change. Phase 17 compared two display modes within one build.

### 125 · Prove the walk, garage and curb with actual trips · M–L

Compare the preview's [parking walk](../Assets/Scripts/Guides.cs), [stay search](../Assets/Scripts/Transport/ParkingSearch.cs), [service curb](../Assets/Scripts/ServiceCurb.cs) and [trip card](../Assets/Scripts/StreetTrace.cs) at the same simulated minute. Separate unavailable, unreachable, full, reserved and unknown. Show the real route and fee when booked. Follow a resident through the [public path](../Assets/Scripts/Walking/PublicPaths.cs) and a van through unloading and departure.

**Pass** — Use ordinary daily bookings as well as the controlled full-garage case. Close the passage, fill the garage and block the curb separately. Measure the affected person's detour or failed trip, unaffected trips, one fee per stay and goods handed over. Keep the address selected on return. A scheduled delivery or aggregate shortfall alone cannot establish an observed trip.

### 126 · Compare buying, staging and repairing over a year · M–L

Extend [CornerFlight](../Assets/Scripts/CornerFlight.cs). Save one junction before purchase. Replay empty land, the original full plan, a narrower full plan, the same narrower plan bought in stages, and the original plan repaired on day 90. Keep the shop, utilities, walk, curb, taxes and loan terms identical across developed cases. Report changed rights, floor area, capacity and spending. Use the two Phase 17 debt starts and repeat on an occupied diagonal block.

**Pass** — At days 30, 90, 120 and 360 report starts, occupied addresses, residents, staff, transfers, empty frontage metres, waiting days, actual trips, goods, minimum cash and settled balances before and after debt. Splitting alone must not improve the score. Compare residents housed and frontage occupied per dollar. Separate housing transactions, parking receipts and land recoveries. Require zero unexplained cash, no city purchases in the last 90 days and matching checkpoints across resolutions on the same build. Report losses and regressions without changing rates to force a win.

## Scope and delivery

The README's original gap table predates [generated maps](../Assets/Scripts/Landscape.cs), [lane connections](../Assets/Scripts/Transport/LaneConnections.cs), [lot rules](../Assets/Scripts/LotRules.cs), [building profiles](../Assets/Scripts/BuildingProfile.cs), [service controls](../Assets/Scripts/ServiceDesk.cs) and [tax groups](../Assets/Scripts/Simulation/Treasury.cs). Keep those systems. [SpanDesigner](../Assets/Scripts/SpanDesigner.cs) already supports raised shortcuts and tunnels. Continuous height control along a drawn road, buildable slopes and a sourced international ranking can wait for separate work.

Build one item at a time, on by default, with old saves and quick purchase intact. Test in the shared Mac player at 1600 × 960 and 1280 × 720 with large text on the smaller window. Capture each item. Retain legacy save, mixed-plan, curved passage, garage and commute checks. The later [editor log](../Build/checks.log) reports the zone trip checks passed after the earlier failure recorded in Phase 17. Use original Tidehaven visuals and keep all reference images outside the player.
