# Tidehaven after Azure 12

[Visual review](azure-after-12.html) · [121-set model audit](azure-12-model-audit.csv) · [Previous Azure roadmap](AZURE-AFTER-8.md)

**Start with one market street in Port Azure.** A player sees strong demand for shops. Three empty plots sit beside a bend. Why can only one open? Let the player see the limiting condition on the ground, try a change, and return a month later to see whether that shop hired anyone. Then follow its customers, freight and bus service. This gives the next five Azure releases a shared test.

This roadmap continues **Azure 13–17, items 51–70**. Numbers belong to the Azure series. The [planning trials](../Build/Phase16/Results.md) and [million-resident run](../Build/Phase21/Results.md) are separate work. Reuse their results.

## What changed since the last review

- **HUD.** [Reference 04](../citystate-metropolis-full-package/citystate-hud/04-demand-drawer.jpg) keeps the map visible, [20](../citystate-metropolis-full-package/citystate-hud/20-building-summary.jpg) pairs two constraints, and [23](../citystate-metropolis-full-package/citystate-hud/23-shop-card.jpg) gives a business a reason for its performance. Tidehaven already has a [demand drawer](../Assets/Scripts/Hud.cs), [supply comparison](../Assets/Scripts/SupplyComparison.cs), [address cards](../Assets/Scripts/StreetCards.cs), alerts and detailed tabs. The gap is the transition between them. In the [delivery view](../Build/Azure11-12/1280/Deliveries.png) the player reads a left report, right inspector, service tabs and bottom status at once.
- **Growth.** The package follows anchors around a corner and fills short rows. We already have measured frontage, irregular lots, occupancy, saved codes, mixed uses, passages, staged purchases and [individual edits](../Build/Phase16/1600/Sixteen106.png). The [package's own limits](../citystate-metropolis-full-package/how-citystate-auto-zoning-works.md) include constant depth and unfilled rear land. Keep our parcel ownership. Borrow the visible anchors and show why the remaining piece fails.
- **Simulation.** [Seven-day stop histories](../Build/Azure11-12/1280/SevenDays.png), [delivery windows](AZURE-11-12.md), [service effects](AZURE-10.md), [monthly branches](AZURE-9.md), patient schedules, tenancies and firms already give us useful evidence. A major test is whether a change helps the intended people. In one [365-day large-city run](../Build/Phase21/Results.md), 8,321 patients were still waiting and 3,982 travel legs were unassigned at the last checkpoint. These are two different measures from a stress scenario. Their relationship is unproven.
- **Verification.** The [small](../Build/Azure11-12/reserved/player.log) and [wide](../Build/Azure11-12/wide/player.log) Phase 12 runs each passed 35 checks. The earlier [bank resale failure](../Build/Azure11-12/editor-regression.log) is historical. The later [editor log](../Build/checks.log) records a passing housing month, a 722-day housing run, 12 reloads and a successful exit. Keep resale as a regression. The unproven cases are a reversed sloping bend, a continuous market trip, an isolated frame-time comparison and independent road levels.

## What to extend from Azure 9–12

| Already working | New work | Scope and risk |
| --- | --- | --- |
| [Azure 9](AZURE-9.md) already restores the selected address, layer, pins and speed. It can compare eight tracked sites over 24 monthly closes. Vacant or replaced sites drop out. | **13** adds a two-reading default card, finds vacant candidates before construction and follows the permit through to opening. | Medium. A plot can outlive its building. Keep their histories distinct. |
| [Azure 9](AZURE-9.md) varies façades along curves. [Azure 12](AZURE-11-12.md) stages purchases on a stepped row. | **14** combines both on a reversed slope, tests the last wedge of land and corrects fitting eligibility. | Medium to large. Confirm geometry before changing the placement rules. |
| [Azure 10](AZURE-10.md) traces outages and response. Branch reports record site edits and exclude road works. | **15** traces individual outcomes and allocates shared work once to a project so the report can include road costs. | Large. Preserve accounting and avoid counting the same patient or purchase twice. |
| [Azure 11](AZURE-11-12.md) already follows reserved loads and stores stop events. | **16** measures alternatives for the same shift and carries an overnight trip across the date change. | Large. A day boundary affects tickets, staff and capacity together. |
| [Azure 12](../Build/Azure11-12/Results.md) tested a truck above a coach held at a sampled position for the image. | **17** proves two independently moving routes with no detour. Parks and lighting can ship even if the routing test fails. | Highest risk. Route data and existing saves must remain compatible. |

## Evidence from the model bank

I reran the existing [verifier](../Tools/check-city-models.py) against five local archives, compiled banks and the recorded Garden run. Its rows matched [the existing inventory](model-coverage.csv). **121 sets** comprise 39 building families, 13 vehicles, 56 props and 13 fences or paths. The bank has 2,069 mesh slots including aliases and distance variants, 1,346 fittings and 52 texture layers. These counts describe different things.

The [building survey](../Build/Fusion-Master/SurveyModels.csv) rebuilt candidate geometry. I counted each address once at near detail, then checked its far partner. The [audit code](../Assets/Scripts/FrontageAudit.cs) reports the visibility of the parent district. It cannot prove that a window or prop reached the screen. The CSVs predate some later street and low-rise changes. Repeat them before setting targets.

| Recorded sample | What it establishes | Consequence |
| --- | --- | --- |
| 175 Port Azure addresses | 66 assemblies, 53 fitted walls, 19 perimeter shells, 8 site plans, 29 local designs. All near/far primary names matched. No missing or substituted module reported. | Preserve the family at distance. Check seams and silhouettes separately. |
| 102 homes | 37 assemblies and 53 fitted walls, including four mixed sites. The other 12 were plans or local designs. The 53 fitted sites used 46 panel sequences. | 90/102 used an assembly or fitted wall in this sample. Focus on the transitions, entrances and corners. Keep the original homes. |
| 50 shops | 23 assemblies, 19 perimeter shells and 8 local designs. Perimeter displays placed 35 of 46 attempts. All 11 skips protected an entrance. | Retain the clearance rule. Find space beside the door. |
| Different façade paths | Fitted walls placed 149/188 façade pieces and 82/103 balconies. Full assemblies placed 0/66 façade pieces across 16 houses. All 66 ran into the roof filter. Flora placed 0/52, with 44 roof and 8 inside/corner rejections. | Check the combined house-and-roof classification in [ModuleLots](../Assets/Scripts/Architecture/ModuleLots.cs) and [ModuleFittings](../Assets/Scripts/Architecture/ModuleFittings.cs). Some markers may genuinely be unsuitable. |
| Further fittings | Full assemblies placed 26/275 roof features, 20/145 balconies and 49/494 signs. Sign clearance alone rejected 248 attempts. | Audit suitable surfaces per address. Maximising the placement percentage would reward clutter. |
| Buildings across cities | 19 primary family names in this Azure sample. LC MidRise SetB also contributed parts. No high-rise slots appeared. [Standard Paris at 376 m](../Build/Fusion-Master/SurveyParis376.csv) included six upper-tier high-rises and 51 regional rows. [Mapped Paris](../Build/Fusion-Master/SurveyMapped376.csv) and the [Live sample](../Build/Fusion-Master/SurveyLive376.csv) each recorded 143 protected candidates. | Absence at a starter camera is weak evidence of missing integration. Test growth and each role separately. Regional rows have their own detail label. |
| [90 fleet records](../Build/Fusion-Master/SurveyFleet.csv) | 43 supplied records across five names, 47 original records. Both cycle rows carry car labels, SUV and Sport coupe. Records are keyed by actor, state and model. | Correct the audit before changing traffic proportions. The labels alone say nothing about the rendered bike. |
| 69 street and landscape sets | The Garden catalogue check covers them. The two street CSVs cannot tell us the count placed, rejected or visible for each one. | Add placement evidence. Keep the mix of existing and supplied assets. |

[Filter the model ledger](azure-after-12.html#models) for each set's archive, primary lot count, any-slot count, fleet states and next check. Blank means inapplicable. Zero means unseen in the specified sample. The same address can use more than one family's parts.

Of 39 building families, 19 were Azure primaries, one supplied additional parts and four more appeared as Paris primaries. Prioritise targeted tests for the other 15, particularly police, private schools, university, depot, waste and industrial sites. Eight of the 13 vehicle sets had no supplied record in the fleet sample. Check their assigned roles before changing how often they appear.

## Azure 13 · Explain this street

**Player outcome.** From a demand signal, find a buildable site, see two different constraints and preview a remedy without losing the bend. Keep the existing compact bar, familiar shortcuts, readable type and Tidehaven colours.

### 51 · Put the two most useful readings on one card

[01](../citystate-metropolis-full-package/citystate-hud/01-clean-hud.jpg) · [20](../citystate-metropolis-full-package/citystate-hud/20-building-summary.jpg) · [23](../citystate-metropolis-full-package/citystate-hud/23-shop-card.jpg) · [Current alert](../Build/Azure9/visual/StreetSources.png) · [StreetContext](../Assets/Scripts/StreetContext.cs)

Put two short readings on a single default card. A vacant lot gets **Can it open?** and **Who would move in?** A trading shop gets **Stock** and **Staff**. Each reading gives a unit, period and strongest recorded constraint. Expand one report at a time. A deliberate pin keeps a second card. Preserve the full inspector, architecture studio, comparison and keyboard paths.

**Pass.** Select a home, shop and station at both HUD sizes. Follow a warning to a provider and back. Restore camera, layer, pinned lot and simulation speed. A change of day updates readings. Demolishing an address retires the card.

### 52 · Show where demand can be met

[03–04](../citystate-metropolis-full-package/citystate-hud/03-demand-tooltip.jpg) · [Existing demand](../Build/Fusion-Master/Demand.png) · [Local permit preview](../Build/Phase16/1600/Sixteen105.png) · [ZoneSurvey](../Assets/Scripts/ZoneSurvey.cs)

Keep the existing click-to-zone action. Add **Find sites** beside a selected household or business group. Score up to eight nearby vacant frontages using the actual permit and utility survey. Show city demand, local demand, available jobs or customers, and projected capacity in separate columns. Explain why each blocked frontage fails. Let a player jump straight to the existing staged quote.

**Pass.** With identical city demand, a cut road and a water constraint produce different explanations. Reconnecting one site changes only the relevant result. Panning and cancelling cannot spend funds or change demand.

### 53 · Compare the street with its surroundings

[16](../citystate-metropolis-full-package/citystate-hud/16-map-building-types.jpg) · [17](../citystate-metropolis-full-package/citystate-hud/17-map-land-value.jpg) · [19](../citystate-metropolis-full-package/citystate-hud/19-map-education.jpg) · [SurveyLayers](../Assets/Scripts/SurveyLayers.cs) · [PlanningLayers](../Assets/Scripts/PlanningLayers.cs)

Use existing flow arrows, field maps and columns. Add **Actual / Relative / Change** to land value first, with a press-and-hold second layer for noise or education. Relative means a decile among comparable occupied sites, with the population, boundary, date and raw score visible. Change uses an explicitly recorded baseline. Hatch missing observations and distinguish protected land. Keep current thresholds for development.

**Pass.** A 70-point property can move between deciles without changing its permit. Ties share a rank. Return to the same legend after opening a tool. Colour-independent labels work at large text size.

### 54 · Close the loop after a decision

[39–43](../citystate-metropolis-full-package/citystate-hud/43-land-value-warning.jpg) · [Existing outcomes](../Assets/Scripts/AlertJournal.cs) · [Tracked streets](../Assets/Scripts/StreetComparison.cs) · [Gazette](GAZETTE.md)

Give the vacant parcel a project record keyed to its permit and title. On opening, link the new building to that record and start its own occupancy baseline. Close the link explicitly on demolition or title replacement. Turn a paid remedy into a dated follow-up using the existing cohort and baseline. Record the question, affected lots, cash paid, recurring cost, expected direction, actual service and occupancy at day 7 and month close. Link the Gazette item back to the same site. Let the player open a saved control branch alongside it. Use “changed after” unless a controlled comparison supports more.

**Pass.** Test a fix, an ineffective fix and undo. Repeated visits cannot post two payments or headlines. A partial month, missing control, replaced lot or different rules must be obvious.

## Azure 14 · Make the bend look built

**Player outcome.** Design a sloping block with a preserved corner, buy half, reload, finish the rest and walk past recognisably different addresses. Begin with item 55 alongside Azure 13.

### 55 · Measure what actually renders

[Asset contracts](../citystate-metropolis-full-package/modding-docs/Docs/Content.md) · [Survey code](../Assets/Scripts/FrontageAudit.cs) · [Street flight](../Assets/Scripts/StreetSurveyFlight.cs) · [Current vehicle chooser](../Assets/Scripts/Transport/ImportedFleet.cs)

Record role, chosen family, fallback reason, requested and resolved slot, attachment kind and surface, detail level and parent visibility. Add an optional isolated object-ID capture to verify pixels for a small reference scene. Give cycle, scooter, coach, special-duty and parked states independent model keys. Count prop and fence placement separately from preview thumbnails.

**Pass.** The ledger accounts for all 121 contracts with a test scene, protected exception or explicit reason. The two bicycle cases never receive car labels. Verify actor identity across two distances and reload. Keep this instrumentation out of normal frame costs.

### 56 · Separate roof, wall and ground attachments

[Building sheet](../citystate-metropolis-full-package/model-pictures/building.png) · [Low-rise capture](../Build/LowRise/LowRiseStreet.png) · [Fitting logic](../Assets/Scripts/Architecture/ModuleFittings.cs)

Replay the 16 affected homes. Trace each socket's actual normal, height, roof overlap, local wall, available span and entrance clearance. Split mixed roof-and-wall geometry into eligible regions. Try wall-aligned details on proven surfaces. Move planting to usable ground where appropriate. Keep separate density, door, glass and clearance exclusions.

**Pass.** Every previously filtered marker gets a geometric explanation. A known clear wall accepts a fitting. A roof face, door, garage and tight corner reject it. Compare pitched and flat roofs at dusk and at distance. No attachments hover or disappear into the wall.

### 57 · Resolve the awkward end of a row

[09–10](../citystate-metropolis-full-package/citystate-hud/10-zoning-in-city.jpg) · [Anchor diagram](../citystate-metropolis-full-package/auto-zoning-diagram.svg) · [Parcel code](../Assets/Scripts/StreetParcels.cs) · [Terrace survey](../Assets/Scripts/TerraceRow.cs)

Expose free, occupied and blocked frontage points while dragging. Preview the residual wedge and offer a return around the corner, a tapered final plot, a passage or a planted bank. Draw the actual entrance, step, side wall, turning path and utility connection. Clip new work to title boundaries. Keep Tidehaven's metric parcel solver and 16 m street grid.

**Pass.** Reverse the same inner and outer sloping bends. Preserve the occupied corner and identical shared edges. Buy four, reload, finish four and run a storm. Check power, water, earthwork cost, dry entrances, access and no driveway over a retaining edge. The earlier [straight-row test](../Build/Azure11-12/Results.md) stays green.

### 58 · Give apartments, shops and civic sites distinct silhouettes

[22](../citystate-metropolis-full-package/citystate-hud/22-building-architecture.jpg) · [Current bend](../Build/Azure9/visual/StreetCurveClose.png) · [Module selector](../Assets/Scripts/Architecture/ModuleLots.cs) · [Tower crowns](../Assets/Scripts/Architecture/TowerCrowns.cs)

Vary bay rhythm, corner returns, shop fascia width, setbacks and roof heights within the district code. Resolve adjoining party walls once. Test the four tower families through ordinary occupancy and growth. Stage a depot, industry, schools, police, clinic, recycling, landfill, gas and pump sites separately. Preserve distinct treatment plants, other generators and purpose-built emergency buildings. Show the chosen family and fallback reason in the studio's diagnostic view.

**Pass.** Compare the same eight addresses at 33, 125 and 376 m. Avoid repeated complete façades on unconstrained neighbours where alternatives fit. Keep family, entrances and occupancy stable after reload. Test original, mixed and missing-pack paths. Paris roofs, entrances and station geometry remain protected.

## Azure 15 · Run the neighbourhood

**Player outcome.** Find out whether this street needs more people, goods, workers or care. Choose one affordable intervention and see who gained, who waited longer and what the city paid.

### 59 · Explain a weak business shift

[21](../citystate-metropolis-full-package/citystate-hud/21-building-stats.jpg) · [23](../citystate-metropolis-full-package/citystate-hud/23-shop-card.jpg) · [Economy §§6–9](../citystate-metropolis-full-package/how-citystate-metropolis-works.md) · [MarketGroups](../Assets/Scripts/Simulation/MarketGroups.cs) · [StreetAccounts](../Assets/Scripts/StreetAccounts.cs)

Extend the existing trading report with a single shift timeline. Follow attempted visits through travel, opening hours, qualified staff, stock and purchases. Use the first observed reason for each missed transaction. Show what households in each spending group could reach. Offer a relevant action such as moving a delivery or checking access to jobs. Show unobserved reasons as unknown.

**Pass.** Reproduce an empty shelf with staff present, a full shelf with missing staff, and a healthy store with few visitors. Reconcile counts to the daily register. Forecasts and actual sales stay visibly separate.

### 60 · Find the clinic bottleneck

[11](../citystate-metropolis-full-package/citystate-hud/11-services.jpg) · [Care simulation](../Assets/Scripts/Simulation/Healthcare.cs) · [Service desk](../Assets/Scripts/ServiceDesk.cs) · [Large-city run](../Build/Phase21/Results.md)

Extend the current patient and staff timelines into a catchment view. Show booked, waiting and treated residents per 1,000, urgency, oldest wait, shift coverage, failed journeys and free capacity within reach. Trace a sample from home to appointment. Compare a funded shift against referral to a reachable clinic using matched saves. Keep separate counts for people, appointments and travel legs.

**Pass.** On the same city at days 30, 90 and 365, report urgent waits, median and 90th percentile by neighbourhood, completions and operating cost. Include residents still waiting. One patient cannot fill two slots. Flag a transfer that simply moves the queue. A disconnected district must remain visible.

### 61 · Show the cost of renewal to residents

[17](../citystate-metropolis-full-package/citystate-hud/17-map-land-value.jpg) · [24](../citystate-metropolis-full-package/citystate-hud/24-citizen-card.jpg) · [Viability](../Assets/Scripts/Simulation/Viability.cs) · [Renewal](BUILDING-RENEWAL.md) · [Property records](REAL-ESTATE-SIMULATION.md)

Show the existing upgrade, repair, vacancy and decline clocks together. For the selected block, compare maintenance, a permitted replacement and leaving it alone. Record household income after rent, owner equity after debt, reachable vacancies and tenure before the decision. At month close, show who stayed, moved nearby or could no longer afford the area. Open one affected household from that list.

**Pass.** Trace a tenant, an owner with a mortgage and a vacant unit through a repair and a forced move. Preserve title, lender, debt, cash and occupancy through resale and reload. A change in the comparison map alone cannot trigger renewal.

### 62 · Make the end of the month playable

[26](../citystate-metropolis-full-package/citystate-hud/26-budget.jpg) · [28](../citystate-metropolis-full-package/citystate-hud/28-world-rank.jpg) · [42](../citystate-metropolis-full-package/citystate-hud/42-new-year.jpg) · [City reviews](CITY-REVIEWS.md) · [BranchReview](../Assets/Scripts/BranchReview.cs)

Put three saved street decisions beside the city budget. Compare paid capital, ongoing expense, actual revenue and affected residents with the previous period or a matching branch. Use the existing charter and annual review for an optional challenge such as reducing urgent waits within a fixed budget. Rank only compatible local saves, with sample size, rules and period visible. Let a headline reopen the affected street.

**Pass.** Totals agree with the ledger on a 30-day month and 360-day year. Label partial periods and the separate 365-day stress checkpoint. A lone city gets its own trend. Forking or reloading cannot duplicate a reward.

## Azure 16 · Keep the market moving

**Player outcome.** Follow a nurse home after midnight, fix a missed connection and watch a delivery reach the same block during the morning rush. Check the impact on riders, shoppers and the bus budget.

### 63 · Compare changes to a bus line

[08](../citystate-metropolis-full-package/citystate-hud/08-transit-lines.jpg) · [Transit metrics](../citystate-metropolis-full-package/tuned-values/TransitStats.txt) · [Line history](../Assets/Scripts/TransitHistory.cs) · [Stop archive](../Assets/Scripts/Buses/StopArchive.cs)

Combine the 30-day line record and seven completed stop days. Compare an extra coach, a short turn and a change to nearby receiving hours over the same period. Show vehicle availability, service minutes, costs, fares, crowding, missed boardings and transfer waits. The current count of early deliveries is context. Record the actual effect of each trial before suggesting an improvement.

**Pass.** A full depot blocks an extra coach. A short turn exposes riders losing service beyond it. Keep old and new route orders distinct. Separate repeated waiting events from identified individuals. Empty intervals with no observation display a gap.

### 64 · Carry a shift across midnight

[Citizen view](../citystate-metropolis-full-package/citystate-hud/24-citizen-card.jpg) · [DailyLife](../Assets/Scripts/Simulation/DailyLife.cs) · [Current travel rules](GUIDE.md) · [Transit](../Assets/Scripts/Transport/Transit.cs)

Start with overnight clinic staff, whose work trips currently skip transit across the day boundary. Give outbound, connection and return legs a service date, route revision and capacity reservation. Check the last feasible departure, walking options and missed transfers. Show the reason when no return is possible. Keep each rail operator and service distinct.

**Pass.** Board before midnight, change after midnight, reload and arrive once. Repeat with a missed last departure, cancellation and a route edit. Reconcile staff presence, passenger totals and fares on both dates. Preserve the original daytime schedule.

### 65 · Show the full cost of reserving a curb

[18](../citystate-metropolis-full-package/citystate-hud/18-map-traffic.jpg) · [Curb windows](../Assets/Scripts/Transport/CurbWindow.cs) · [Freight](../Assets/Scripts/Simulation/Freight.cs) · [MarketShift](../Assets/Scripts/MarketShift.cs) · [Current rules](AZURE-11-12.md)

Extend the existing two-space calendar. For a displaced stay, compare the old walk with the next legal bay and a no-space case. Use the chosen truck route and observed delays to test whether it reaches the four-minute appointment. Show the knock-on effect on the next load and the time shelves refill. Preserve the source hold and ordinary receiving fallback. Trial this on one corridor before expanding the route calculation.

**Pass.** Two trucks compete for one window beside a cycle lane and bus stop. Close a link mid-trip. No double booking, teleport, duplicate stock or retroactive sale. Five items per case reconcile across factory, truck, shop and sales. Cancelling the preview is free.

### 66 · Watch a busy minute from the pavement

[Vehicle sheet](../citystate-metropolis-full-package/model-pictures/vehicle.png) · [Cycle study](../Build/StreetLife/TwoWheels.png) · [Street models](../Assets/Scripts/StreetModels.cs) · [Fleet selector](../Assets/Scripts/Transport/ImportedFleet.cs) · [Tracked actors](../Build/StreetLife/street-player.log)

Record one continuous street-level sequence. Track the same cyclist, pedestrian, customer, bus and van through a turn, crossing, unloading and entry. Use the corrected identities from 55. Check wheel contact, crank and knee motion, hand position, turning lean, feet, body spacing and doors. The five archives have no dedicated rider or pedestrian set. Improve the existing rigs where the footage fails. Keep the detailed taxis, EVs and sports cars alongside local vans and working emergency vehicles.

**Pass.** Follow one minute at normal speed in daylight and rain. Repeat the route after reload and from above. No swapped rider, sliding feet, wheel sink, sudden model change or van through a passenger. Compare named actors with the manifest and the stop log. Report tracking gaps separately from visible defects.

## Azure 17 · Build across levels and finish public space

**Player outcome.** Connect a divided neighbourhood, shape each side of the approach and create a park people can actually reach. This phase has a technical decision before the new road tool ships.

### 67 · Prove independent crossings

[Road settings](../citystate-metropolis-full-package/tuned-values/RoadTool.txt) · [Raised span](../Assets/Scripts/Transport/RaisedSpan.cs) · [Street networks](../Assets/Scripts/Simulation/StreetNetworks.cs) · [Prototype](../Build/Azure11-12/1280/Crossing.png)

The current span shortens an existing surface route for cars and freight. Introduce explicit deck and ground nodes with separate turn permissions, height, access and closures. Test routing, dispatch and scheduled buses on an isolated link. Power, water and walking need explicit connections. Retain the existing shortcut for old saves until migration passes.

**Pass.** Remove the detour in a test city. Route a car, truck, ambulance and through bus across the only bridge while a lower vehicle passes beneath. Block impossible turns, overlapping utilities and stops on slopes. Flood the lower road, undo, reload and remove the bridge. If any test fails, keep the current purchase restrictions and hold the ramp work.

### 68 · Edit each side of the approach

[06](../citystate-metropolis-full-package/citystate-hud/06-road-designer.jpg) · [07](../citystate-metropolis-full-package/citystate-hud/07-road-tool-in-city.jpg) · [Designer settings](../citystate-metropolis-full-package/tuned-values/RoadDesigner.txt) · [Street designer](../Assets/Scripts/StreetDesigner.cs) · [Lane layout](../Assets/Scripts/Transport/LaneLayout.cs)

Use the existing lane editor, connectors, merges, width transitions and roundabouts. Add direct handles for left and right sidewalks, planted strips, loading space and cycle protection along an approach. Preview snapping, minimum radius, swept path, grade, retaining walls, affected parcels and total cost together. Enable a one-way ramp only after 67 passes. Leave tunnels for a separate engineering decision.

**Pass.** Reverse the drawing direction while keeping the same physical curb uses. A coach clears the corner. A driveway conflict points to its exact address. No stranded pedestrian path, silent demolition or surprise change to a protected entrance. Quote, purchase and undo agree.

### 69 · Account for the walk into a park

[13](../citystate-metropolis-full-package/citystate-hud/13-parks-and-props.jpg) · [15](../citystate-metropolis-full-package/citystate-hud/15-vegetation.jpg) · [Park settings](../citystate-metropolis-full-package/tuned-values/Parks.txt) · [Park benefit](../Assets/Scripts/ParkBenefit.cs) · [Existing garden](images/works-TracedGarden.jpg)

Build on freehand boundaries, gates and the weekly benefit report. Draw actual walks to gates, bottlenecks and the area reachable beyond each gate. Distinguish decorative props, usable seats, shade and accessible paths. Preview a second gate, a short path and tree placement against the same visitor sample. Check the route again after a storm. Measure the contribution of variety before introducing any new score.

**Pass.** Compare two identical parks across a barrier. Add a gate and a path, then flood the low path. Observed visits and access reflect the usable entrances. Repeated benches behind a fence earn no access benefit. Retain individually placed furniture through save and undo.

### 70 · Finish the district in different light

[22](../citystate-metropolis-full-package/citystate-hud/22-building-architecture.jpg) · [32](../citystate-metropolis-full-package/citystate-hud/32-settings-graphics.jpg) · [Window settings](../citystate-metropolis-full-package/tuned-values/WindowRooms.txt) · [Reflections](../citystate-metropolis-full-package/tuned-values/CityReflections.txt) · [Local styles](../Assets/Scripts/LocalStyles.cs) · [District shader](../Assets/Resources/District.shader)

Build on the existing room shader, distant grouped lights and local finishes. Tie shop lighting to opening hours and vary occupied homes by floor. Separate wet-road reflection, room depth and shadow quality so a slower Mac can keep readable lanes. Give local style authors a versioned preview of the block, approach, plants and bridge together. List dependency failures and show the original fallback before applying.

**Pass.** Compare noon, dusk, rain and night on the same street, including a dark vacant shop and working clinic. No glowing party walls, flashing windows, submerged markings or swapped landmark roofs. Missing styles restore the base look without changing capacity, geometry, route, cash or occupancy.

## Delivery order and release checks

1. **First playable change.** Start with 51, 52 and the measurement part of 55. On a copy of a test save in memory, seed three empty plots at a bend with one clear permit, one cut access and one unserved water connection. Keep one occupied shop across the road. Select demand, inspect all three, quote a connection, cancel and return. Then commit, reload and reach month close. Capture the exact same camera and selections before and after. Check if the eligible shop actually opened and report the remaining reason if it did not.
2. **Finish the proof.** Add 53–54 and record the baseline before changing a rule. Use 55 to recheck the roof filter before altering assets. Apply 56–58 to that block. These are the highest visual priorities. A new car pack, replacement main menu and larger set of permanent HUD bars can wait.
3. **Extend the simulation.** Use 54 for the outcomes in 59–62. Begin 63–66 with one line, one clinic and one receiving street. Profile on a large save before enabling citywide recalculation. Keep 67 behind a test switch until it proves the only-link case. The park and lighting work can proceed independently of ramps.

| Release check | Evidence to collect for each applicable change |
| --- | --- |
| Shared cities | Follow the [16-city run](../Build/Azure11-12/citiesFinal/player.log). Start with Port Azure. Repeat in New Haven, Delta Reach, Crossbay, Eastbank and a generated city. Seed an empty map through ordinary play. Then check standard Paris, San Francisco, New York and London. Finally check mapped versions of those four plus Tokyo, Barcelona and Dubai. Record an explicit protected or unavailable result where editing is intentionally restricted. |
| Paris | Preserve mapped footprints, regional fronts, roofs, monuments, station entrances and liveries. Keep Métro, RER, Transilien and TER distinct in labels, transfers, schedules and fares. Compare boarding and reload against the [metro run](../Build/Azure11-12/metroFinal/player.log). The [recorded transport run](../Build/StreetLife/metropolis-player.log) lists 24 sections, 302 calls, 29,015 riders and 308 TER departures. Sections do not count lines. Compare like data editions. [Live Paris](LIVE-PARIS.md) stays read-only with its own dates, missing feeds and arrivals. |
| Saves and money | Test a pre-change save, a new city, a protected site, a missing optional pack and a split purchase. Preview, cancel, commit, undo, reload and branch. Confirm identities, balances, bookings, tenure, demand and utilities. Rerun the housing resale test. |
| Readability | Capture 1280 × 720 and wide layouts, normal and large text, keyboard traversal and high contrast. Check exact focus return, pointer blocking, contrast over bright water, readable labels and visible pause state. |
| Performance | The [1280 × 720 timing run](../Build/Azure11-12/timing/player.log) has three 300-frame passes per distance. Median p95 frame time was 8.8 ms at 33, 125 and 376 m. Treat that as provisional. Rebaseline on an idle Mac with identical camera, save, weather, speed and quality. Proposed guardrail is at most 10% regression in median p95 per distance. Report GPU time, draw calls, memory and simulated days per second separately. Retest a crowded market and mapped Paris. |

## Review scope

The local [HUD walkthrough](../citystate-metropolis-full-package/how-citystate-hud-works.html), 44 screen references, four model sheets, five archives, [technical guide](../citystate-metropolis-full-package/how-citystate-metropolis-works.md), [frontage guide](../citystate-metropolis-full-package/how-citystate-auto-zoning-works.md), diagram and sample, tuning inventory, modding notes, comparison essays and earlier starter project informed this review. I used the source index and selected relevant routines and settings to check behaviour. I sampled the scripts most relevant to the proposed changes. The [visual companion](azure-after-12.html#screens) groups illustrative Tidehaven captures from multiple builds alongside the supplied references. It needs the local project folders for images and evidence.

All counts here come from existing local runs and the model inventory check. No fresh Unity playthrough was performed for this plan. The proposed controls, targets and five milestones are design decisions for review. They do not describe shipped features.
