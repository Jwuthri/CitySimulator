# Tidehaven after Azure 8

[Compare 44 HUD captures and explore 121 model sets](azure-after-8.html) · [Previous Azure roadmap](PORT-AZURE-NEXT.md) · [Player guide](GUIDE.md)

**Start with the same curved street at three scales.** At district height a player sees a warning, opens the reason and picks the affected block. At street height they can tell the apartments and shops apart. After a month they can answer whether a particular intervention helped, even if citywide figures barely moved.

This is a proposal for Tidehaven. Items 35–50 continue the Port Azure sequence. The separately numbered [planning track](PHASE-15.md) covers the cash breakdown, reserve and debt choices, infrastructure quotes, infill and staged purchases. Share its selection and payment records. Treat its proposals as dependencies only when implemented.

## What changed since the last review

| Area | Evidence | Consequence |
| --- | --- | --- |
| Daily HUD | Compare [reference 04](../citystate-metropolis-full-package/citystate-hud/04-demand-drawer.jpg), [20](../citystate-metropolis-full-package/citystate-hud/20-building-summary.jpg) and [43](../citystate-metropolis-full-package/citystate-hud/43-land-value-warning.jpg) with [demand](../Build/Fusion-Master/Demand.png), [street cards](../Build/PortAzurePhase5/StreetWhy.png) and [branch comparisons](../Build/Azure8/annualRank/ReviewCompare.png). | The reference keeps context close to the action. Tidehaven has more detailed records, split between different screens. Keep one selection and explain the units when moving between them. |
| What counts as a gap | [StreetWatch](../Assets/Scripts/StreetWatch.cs) counts missing services at one address. [Development](../Assets/Scripts/Simulation/Development.cs) counts zoned sites missing power **or** water once each. [Monthly accounts](../Assets/Scripts/MunicipalAccounts.cs) store that second number. | A house missing water, power and fire cover contributes **3** to the street measure and **1** to the city measure. Restoring fire changes only the first. Both answers are useful. Rename and link them. |
| Gameplay | [Renewal](BUILDING-RENEWAL.md), [the Gazette](GAZETTE.md), [charters](CITY-CHARTER.md), [deeds and mortgages](REAL-ESTATE-SIMULATION.md) and [paid block trials](../Build/Phase14/Results.md) exist. The four trials reported **0, 5, 6 and 7 occupied homes out of 10** at day 360. | Reuse them. Add a street-scale comparison beside the annual score. Avoid promising that all projects pay for themselves. |
| Art | [The installed bank](model-coverage.csv) covers all five archives. [The recorded street survey](../Build/PortAzurePhase5/SurveyModels.csv) gives a separate view of which families appeared. | Focus on repetitive frontages, shop corners, civic activity and close-up detail. Preserve the original vehicles and architecture that already work. |
| Infrastructure | [Single-site terraces, flat merges and stop observations](WATERFRONT.md) work. [The road settings](../citystate-metropolis-full-package/tuned-values/RoadTool.txt) cover grade and height. | A bridge with a road underneath requires separate routes, levels and access rules. Test one crossing before designing interchanges. |

## Delivery order

| Azure phase | Player outcome | First test | Risk |
| --- | --- | --- | --- |
| **9 · Read the street** | Follow one problem across the HUD and recognize each address on a bend | Port Azure shop and eight apartments | Medium, mostly UI and rendering |
| **10 · Run services** | Trace an outage, compare repairs and see the response at the site | Two networks, a clinic and a waste round | High, persistent history and dispatch |
| **11 · Manage a busy curb** | Trade parking for loading, improve a delivery and check the effect on bus riders | One shop, stop, crossing and bicycle lane | High, shared reservations and daily accounts |
| **12 · Build above the street** | Carry a road across an active corridor and see its impact in a dense district | One two-level crossing and a raised terrace | Prototype first, road topology affects every trip |

The first two workstreams in Azure 9 can proceed independently. Azure 10 needs stable site identity from 35. Azure 11 reuses the journey and event records from 40. Start the feasibility test in 47 early. If it fails, the dense-city art pass and the first three phases can still ship.

## Azure 9 · Read the street

### 35 · Keep one address selected through the HUD

Start from [alert cases](../Assets/Scripts/AlertJournal.cs), [the street card](../Assets/Scripts/StreetCards.cs), [the tool drawer](../Assets/Scripts/CityBar.cs) and [the map return path](../Assets/Scripts/MapLayers.cs). Add a narrow strip above the existing dock while inspecting. Show the address, the most important measured reason, the last observation and one next action. A separate count opens other reasons. An alert, resident letter and news story can point to one address without becoming three new popups. Preserve their different dates, sources and closure rules.

Show a small cross-section with costs and access changes when a road tool is open. Let the player return to the problem after preview or cancellation. Keep the selected and pinned address, camera, active layer and simulation speed. A demolished site gets an explicit “site replaced” state. A new occupant at the same coordinates must never inherit a success.

**Pass** · Open a fire warning, visit its provider, preview a street edit, cancel and go back. Repeat from a letter, with two pinned addresses, normal and large text. Verify no click passes into the map, no alert steals a drag and Escape backs out one step.

### 36 · Compare a street across save branches

Label the [city table](../Assets/Scripts/BranchReview.cs) **Sites without power or water** and the local measure **Missing services**. Show counts by service and a denominator. Use a short column heading plus plain-language help where space is tight. Distinguish today, a closed month, a projection and a partial sample. Highlight change in the selected metric without suggesting causality.

Add a compact optional month-close summary for tracked addresses only. Match origin, rules, calendar, baseline and surviving site identity, including a replacement marker. Carry works paid, occupancy, filled jobs and the service breakdown. Use versioned preview data with size limits and the current read-only browsing path. Explain why a branch lacks comparable records. Older saves start collecting new fields at the next complete close.

**Pass** · Reuse [shop 25136](../Build/PortAzurePhase5/results.md) and the [repair branch](../Build/Azure8/results.md). Show the shop's fire deficit separately from its remaining problems. Compare two identical city scores and different local results. Test a sold address, replacement, undo, missing preview, mid-month reload and no earlier baseline.

### 37 · Vary apartments and shops along a bend

[AzureBays](../Assets/Scripts/Architecture/AzureBays.cs) chooses one compatible two-storey part before looping over bays and floors. [The perimeter renderer](../Assets/Scripts/Architecture/FrontageBuildings.cs) supplies the backing and corners. Keep both. Select two or three compatible rhythms per frontage where available. Use stable address and span seeds, shared floor lines, coherent trim and a distinct entrance bay. Keep contiguous groups of windows together. Never randomize every window independently.

Separate style origin from geometry eligibility. [Local styles](../Assets/Scripts/LocalStyles.cs) write a finish to the render copy. The automatic frontage path requires an empty style key. A pack can therefore suppress eligible fitted walls. Compare **originals / nearest block / applied / reset** on the very same row. Prefer compatible material changes on the existing geometry. Never override a purchased finish, custom wing or protected site. Make [the survey](../Assets/Scripts/FrontageAudit.cs) use the same address-aware preview path as [the renderer](../Assets/Scripts/HarborView.cs).

For the **20 perimeter shops** in the recorded view, test a separate retail frontage on clear spans. Place display windows, a shop sign and a recessed entrance at the real door. Keep clipped corner wedges, accessible passageways, shuttered vacant shops and original fallbacks. Use the existing [fittings](../Assets/Scripts/Architecture/ModuleFittings.cs) only after transforming attachment points and normals into each fitted bay.

**Pass** · Test inner and outer bends, a mixed-use address, an odd top floor, acute shop corner and a player-styled building. On an eight-address fixture with three compatible families, target at least three distinguishable frontage compositions and no adjacent identical full façades. Confirm doors, parking, footprint, access, ownership and cash stay fixed. Check both detail levels and reload.

### 38 · Check the close-up and the skyline together

Measure candidate parts, pieces actually emitted, and visible results separately. Split “distance or surface” into detail level, surface incompatibility and roof filtering. Record clearance, door, density and missing part separately. On an eligible fixture show one successful façade detail and planter, plus deliberate rejection at a narrow door. Keep valid empty walls.

Use [the existing room materials](../Assets/Resources/UrbanSurfaces.cginc) and [opening-hour lighting](../Assets/Resources/District.shader). Compare a lit rented home, vacant upper floor, open shop, shuttered bay and night clinic. Verify the glass mask on fitted sections and continuity across distance changes. Add roof equipment clusters, recessed service floors and crown variants only on compatible roofs. Keep silhouettes recognizable from across the district.

**Pass** · Capture 33, 125 and 376 m views by day, rain and night, including an occupied bend and a dense tower district. Repeat from the opposite direction. A staged empty row cannot establish an occupied building's lighting. Record repeated sequences, seams, floating signs, blocked doors and abrupt detail changes.

## Azure 10 · Run services

### 39 · Trace an outage and test a remedy

The supplied [utility visualization settings](../citystate-metropolis-full-package/tuned-values/UtilityNetwork.txt) suggest an effective interaction. Select a plant to reveal the network it can reach. In Tidehaven, start from [street groups](../Assets/Scripts/Simulation/StreetNetworks.cs), [provider cards](../Assets/Scripts/ServicePanel.cs) and [leased metro mains](CITY-CHARTER.md). Show connected capacity, staffed output where applicable, committed demand, imports, exports and the limiting segment. Animate a brief expansion across reachable streets, or use a static outline with motion disabled. Show shared supply without inventing an exclusive provider for each house.

From a household, distinguish a severed connection, a rotating shortage, lost imports and a building still under construction. Reuse the planning track's proposed connection quote when available. Add a preview of temporarily losing the largest contributor.

**Pass** · Two street grids share a tunnel lease. End the lease, restore it and sever one approach. Reconcile the balances at both ends. Do not create extra generation, road travel or a phantom connection between nearby tracks.

### 40 · Measure continuity and follow one response

Keep a bounded 30-day service history by network and issue, with affected address-days, observed days, longest consecutive outage and recovery date. Count service at the simulation's actual resolution. Retain the original affected addresses when a network splits. Show a separate incident sequence for dispatch, arrival, work and return. Label estimated times and observed events distinctly.

[Gazette dispatch](GAZETTE.md) describes fire response estimates independently of rendered vehicle movement. Reuse its existing damage assessment, spread and repairs. Keep dispatch authoritative outside the camera. Give the order and the visible vehicle the same incident ID, route revision and destination where a real route exists. If a road closes, reroute or show the failed response explicitly. Never let a missing visual vehicle cancel a simulated rescue.

**Pass** · Follow the same incident at the curb, across town, at fast speed and after reload. One dispatch consumes one crew assignment. A real blocked road changes the result consistently. A different camera does not.

### 41 · Make civic sites explain their work

| Place | Reuse | New visible state |
| --- | --- | --- |
| Water and power | Pump and Gas kits where selected, custom treatment works and other generators | Intake, pump bank or turbine activity scaled to actual output. Distinguish reduced production from a closed connection. |
| Hospital, fire and police | Hospital and Police kits, original fire engine and station, existing patient and duty records | Separate public door, emergency bay and staff entrance. Show a returning vehicle or unavailable crew only where the records support it. |
| Schools, university and depot | Public and independent school families, depot, scheduled coaches | Tie gates, boarding queues and bus departures to the right shift. Preserve separate student and service access. |
| Landfill and recycling | Existing storage, [collection rounds](../Assets/Scripts/Transport/CollectionRoutes.cs) and building variants | Gate queue, material piles, days until full as a range, and a reroute preview. Explain the estimate when recent deliveries are sparse. |

**Pass** · Capture idle, busy, interrupted and restored states for each family, with and without the generic kit. Reconcile opening backlog plus new waste against collection and ending backlog. Count storage once. Preserve door and vehicle clearance and avoid showing pickup activity at a closed yard.

### 42 · Explain environmental effects at one address

[The package](../citystate-metropolis-full-package/how-citystate-metropolis-works.md) links traffic, industry and waste to environmental conditions. Tidehaven already has industrial influence, [noise estimates](../Assets/Scripts/CityInsights.cs), [map fields](../Assets/Scripts/SurveyLayers.cs) and a separate traffic penalty. Let a player select a home, see ranked local contributors and compare a filter, collection improvement and through-traffic diversion.

First expose the existing calculation. Run a proposed traffic and backlog contribution in a separate diagnostic calculation before enabling economic effects. Calibrate away double penalties for traffic. Keep units as game indices. Exclude unsupported readings in Live cities.

**Pass** · Compare matched branches with a factory, an idling queue and a missed pickup. The relevant component responds, an unrelated distant block stays stable and graphics settings have no effect. Only enable changes to health or land value after a 360-day comparison against existing saves.

## Azure 11 · Manage a busy curb

### 43 · Follow a delivery from factory to shelf

Use [the freight manifest](../Assets/Scripts/Simulation/Freight.cs), [vehicle journeys](../Assets/Scripts/Transport/FreightTraffic.cs) and the shop's trading hours. The player can already watch freight and inspect shortages. Add a compact timeline of opening stock, imported goods, local loads, unloading, customers served, missed demand and closing stock. Link each load to its origin, route and receiving door. Make “late delivery”, “insufficient supply” and “nobody staffed the shop” lead to different actions.

**Pass** · One delivery arrives before opening, one at lunch and one after closing. Reconcile stock in items and truck quantities in cases. Late goods cannot restore a lost sale. Midnight reload, following a vehicle and revisiting a prior time must not duplicate goods or receipts.

### 44 · Reserve curb space by time of day

Extend [lane layouts](../Assets/Scripts/Transport/LaneLayout.cs), [parking reservations](../Assets/Scripts/Transport/ParkingBook.cs) and the existing loading-point search. On one ordinary block let a player trade two legal parking places for a morning loading zone and restore parking after lunch. Preview lost parking, displaced walks, affected shops, bicycle crossings and a cost. Start with recurring windows on a single side. Keep protected paths, stops, driveways and emergency access clear.

Assign unloading windows in the simulation. A full bay produces a defined wait or alternate legal location. Show a parked van, unloading movement, a courier crossing the pavement and a receiver from the shop shift when available. Keep taxis, luxury cars and sports cars in the mix.

**Pass** · Two simultaneous trucks compete for one bay. No overlapping reservations. Recalculate arrival, stock and availability from one accepted schedule. Test a closed approach, changed hours, undo before purchase and a save during unloading.

### 45 · Find the weak stop on a bus route

[Line history](../Assets/Scripts/TransitHistory.cs) already retains daily summaries. [Stop-hour observations](../Assets/Scripts/Buses/StopWatch.cs) are keyed to today and the route. Keep seven completed days for sampled stops, compacted by hour and route version. Show observed calls, longest gap, waiting events, missed connections where known and the number of days observed. Put a stop strip next to the existing timetable. Selecting a bad hour links to a sampled trip and the service editor.

Compare an extra coach, a short turn and a different loading window using actual fleet constraints. Show scheduled and observed numbers separately. A person left twice is two events and one person only if identity is known.

**Pass** · Skip an hour, change the route on day four and reload on day six. Show missing observations explicitly, retain old records under the old route and avoid mixing directions. Check fares, passenger totals and dispatch costs.

### 46 · Test a complete street shift

Use one trip through the market, bus stop and park to check people and vehicles together. The archives include cars, coaches and service vehicles. They contain no standalone cyclist or person set. Keep [the bicycle](../Assets/Scripts/Transport/RoadBicycle.cs) and [resident models](../Assets/Scripts/Transport/StreetPeople.cs). Inspect feet on pedals, hand contact, stopping posture, rider lean, panniers, rain clothing, passenger boarding and delivery handoffs at walking height. Prioritize corrections demonstrated by close captures. Show service liveries only on a matching duty. Check scheduled coaches separately from cars.

**Pass** · Record the busiest minute from the front, side and overhead. A pedestrian, rider, van and bus can complete the sequence without clipping or occupying a reserved crossing. Use the same actor through moving, parked and resumed states. Preserve actor identity across the camera's detail transition.

## Azure 12 · Build above the street

### 47 · Prove one raised crossing

Use [the road grade settings](../citystate-metropolis-full-package/tuned-values/RoadTool.txt), [bridge deck categories](../citystate-metropolis-full-package/modding-docs/Docs/Content.md) and Tidehaven's [bridge rendering](../Assets/Scripts/Transport/Streets.cs) as references. Prototype a straight two-way road over one live street in Port Azure. Give each edge a level and vertical profile. Keep the existing at-grade route for legacy streets. Make joins explicit, with no turn at the crossing. Carry the level through pathfinding, picking, vehicles, service access and utility continuity.

**Go or stop** · A bus underneath and a truck above can pass at the same instant. A disconnected road remains disconnected even when the decks overlap on the map. Validate clearances against vehicles, rail envelopes, paths and water. If supporting independent levels requires changing every legacy route, keep this as a prototype and ship the art work separately.

### 48 · Design an approach and inspect it in section

Add start and end heights, live grade, minimum clearance, a small profile of both approaches and a highlighted conflict point. Price deck, supports, retaining edges, relocation and recurring upkeep using existing accounting. Show the two nearest viable alternatives when available. Use the [flat merge](../Assets/Scripts/Transport/SlipRoad.cs) as a separate tool until grade-aware lane paths pass.

**Pass** · Refuse an excessively steep approach, a pier in a public walk, a stop on an unsupported slope and a rail conflict. Test a valid span, reversible purchase, reload, removal and a flood beneath it. Only then try a one-way ramp. A road tunnel is a separate later milestone.

### 49 · Fit a row to raised land

Extend [the one-site terrace](../Assets/Scripts/Terrace.cs) and [the existing block survey](../Assets/Scripts/BlockSurvey.cs) to a short stepped row beside a raised approach. Preserve shared edges, land ownership and door height. Let the player leave a passage or planted bank where an accessible entrance cannot fit. Keep the storm-water balance, private driveways and curb access independently testable.

**Pass** · Reverse the drag on a sloping bend, keep the occupied corner, buy half the row, reload, finish it and run a storm. No floating foundations, accidental driveway across a drop, duplicate earthwork charge or water created by the edit.

### 50 · Make the district read at a distance

Test a tower cluster, a school campus, a shop row, mature park, industry, bridge and waterfront together. Use shared roof silhouettes and grouped window lighting at distance. Keep nearer plantings, awnings, loading doors and lamps only where they contribute. Check contact shadows, rain reflections and the brightness transition between roads, rooms and vehicles. Stagger detail swaps and measure batching before changing the renderer.

Add optional data-only street and bridge finish choices to [the style catalogue](../Assets/Scripts/StyleCatalog.cs) once the geometry is compatible. Expose dependencies and preview the nearest eligible site. Use original structures when a collection is missing. Keep a visual choice independent of capacity, routing and utility prices.

**Pass** · Compare the same slow camera approach on Fast and High with a saved route, wet and dry, dusk to night. A skyline never changes family with distance. All shadows, paint and window detail can be switched off without altering the city's results.

## What the art numbers mean

I reran [the bank verifier](../Tools/check-city-models.py) against the five local archives, compiled data and existing Garden log. All **121 sets** passed its checks. The bank holds **2,069 mesh slots** including distance variants and aliases, **1,346 attachment records** and **52 texture layers**. These are three different counts. The [interactive inventory](azure-after-8.html#models) separates this result from observations.

| Scope | Finding | Next experiment |
| --- | --- | --- |
| 39 building families | 20 different primary family names appear in the near rows of the [177-address sample](../Build/PortAzurePhase5/SurveyModels.csv). All four high-rise families are absent from those rows. [A separate tower scene](../Build/Fusion-Master/TowerRow.png) exists. | Follow a normal zoning and occupancy sequence into a tower block. Log selected family and fallback reason at each level. |
| 103 home addresses | 38 full assemblies, 53 fitted walls including four mixed buildings, 8 site plans and 4 original designs. Two fitted families account for 21 and 15 addresses, **36/53 or 68%**. | Check runs of identical neighbours and actual panel combinations. A prominent family can be appropriate in a coherent district. |
| 51 shops | 23 full assemblies, 20 perimeter shells and 8 originals. | Start with a clear straight shop bay on a curved parcel and a second bay against a corner. |
| 7 service sites | Two schools, two clinics and two water sites used assemblies. The power site used its own design. | [The selector](../Assets/Scripts/Architecture/ModuleLots.cs) reserves the gas family for gas and the pump family for specific water designs. Keep treatment plants and other generators distinct. |
| Attachments attempted / installed | Signs 494 / 49, roof details 281 / 26, balconies 145 / 20, façades 66 / 0 and flora 52 / 0. All 66 façade markers hit the combined distance or surface check. Flora hit that check 44 times and the inside or corner check eight times. | Separate the rejection reasons before adjusting density. These counts describe the attachment path, which the fitted-wall loop currently bypasses. Other systems already place plants, windows and signs. |
| 13 vehicle families | [The archived fleet sample](../Build/PortAzurePhase5/SurveyFleet.csv) has 115 original and 33 supplied observations, including seven supplied passenger models, one ambulance and one police car. Actor states can repeat. | Check the four unobserved families in ordinary service. Trigger refuse, freight and both coach variants in controlled runs too. |
| 56 props and 13 fences or paths | The catalogue checks cover all 69. The two street CSVs do not identify individual props or fences. | Add placement counts by park, school, courtyard and public path, separating placement, draw eligibility and actual visibility. |

The survey is a **recorded Phase 5 camera sample**, not a current citywide usage rate. I counted each near row once, using its primary renderer name. The camera search precedes occlusion. Repeat on the current player before tuning. Review all-city rollout independently of model frequency.

## Release checks

- **Pilot and expansion.** Start with Port Azure. Repeat on New Haven, Delta Reach, Crossbay, Eastbank and a generated city. Cover original Paris, San Francisco, New York and London, then the seven mapped cities in [the 16-city run](../Build/Azure8/results.md). Share the HUD where records exist. Use read-only explanations when edits are unavailable. Keep regional and surveyed styles protected. Test Live viewers separately.
- **Paris.** Compare the same street, landmark and station before and after. Preserve original regional homes, mapped footprints, roofs, monuments, custom entrances and station geometry. Keep Métro, RER, Transilien and TER distinct. The [recorded rail run](../Build/Azure8/metropolisFinal/player.log) has 24 service sections, 302 calls and 308 TER departures. Sections are not line counts. Check the data edition before treating changed totals as regressions. For Live Paris, verify daytime service, overnight gaps and missing feeds independently. Never inject simulated dispatches into real feeds.
- **Compatibility.** Version new records. Keep old saves readable and use unknown for unavailable observations. Exercise undo, demolition, branch reload, repeated city changes, paused time and accelerated days. Confirm each payment, shipment and incident only once. Test 1280 × 720 large text and 1600 × 960 with reduced motion on and off.
- **Performance.** Establish a fresh baseline in the one Mac app, using the same save, hardware, camera route, weather and clock. For each of three distances, run three warm 300-frame passes. Proposed threshold is at most 10% regression in the median of the three p95 frame times. Record draw calls, memory after repeated camera trips and days per second during a busy commute. [The earlier benchmark](../Build/PortAzurePhase5/results.md) covers a paused starter city.
- **Evidence.** I inspected the 44 HUD captures, four model sheets, archive manifests, [HUD guide](../citystate-metropolis-full-package/how-citystate-hud-works.html), [zoning guide](../citystate-metropolis-full-package/how-citystate-auto-zoning-works.md), [content definitions](../citystate-metropolis-full-package/modding-docs/Docs/Content.md), technical notes and relevant entries from the [source index](../citystate-metropolis-full-package/decompiled-source/INDEX.md) and tuning files. The package contains 349 game scripts and 120 tuning files. I used targeted checks, not a line-by-line review. The prototype and comparisons to other games are background. No new Unity session or reference game run was needed for this review. The proposed features, priorities and acceptance targets are design recommendations.

## What can wait

Keep the existing local music player, shortcuts, exit guard, report cards, city charter, household market and save comparison. Revisit them if the new tests expose a problem. Country rankings need comparable definitions and dated real data. A public asset marketplace, executable plugins, a rendering rewrite and full stacked interchanges each need a separate decision. The next build can deliver value without them.

**First playable milestone** · Use an occupied Port Azure bend and a tracked shop. Open a warning, see the right definition and time period, inspect a different frontage at each address, preview a local finish, order a remedy and compare the same month in both branches. Save and reload. Return to the street with the same camera and pinned pair. This completes the first end-to-end test of Azure 9.

