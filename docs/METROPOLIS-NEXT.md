# Tidehaven · What to bring over next

**After Phase 4** · [Open the new Port Azure review](port-azure-next.html) · [Read the Phase 5–8 plan](PORT-AZURE-NEXT.md)

28 December 2026 · Review after the parks, roads, terrain and water update

[Interactive roadmap](metropolis-next.html) · [44 HUD comparisons](metropolis-next.html#hud) · [Model explorer](metropolis-next.html#models) · [Detailed model CSV](metropolis-detail-audit.csv)

[Play the Port Azure update](STREET-SURVEY.md) · [Review the captured streets](../Tools/street-review.html#Survey)

[Phase 2 controls and checks](PORT-AZURE-DECISIONS.md) · [Budget, zoning, roads and bus captures](../Tools/street-review.html#Decisions)

[Phase 3 controls and checks](PORT-AZURE-CONNECTIONS.md) · [Neighborhood and street captures](../Tools/street-review.html#Connections)

[Phase 4 controls and checks](PORT-AZURE-EXPLORATION.md) · [Player tools, walking and styles](../Tools/street-review.html#Explore)

Phase 1 includes the signed supply comparison in item 06. Phase 2 covers items 07 through 11 in Port Azure. Phase 3 covers items 12 through 16. Phase 4 adds player tools, styles and walking from items 17 and 18 in Port Azure. The review below records the earlier baseline and the longer roadmap.

## Start with two shops on one street

Pick a curved retail block in Port Azure. Give the player a way to see why one business is thriving while the other struggles. Build on the existing **Pin to compare** command. Keep both addresses visible while they switch between staffing, customers, deliveries and access. Let a click on a problem bring up the right map. After a change, show whether those same shops recovered.

Use this street to check the 3D work too. At pavement height the player should recognize each shop from its sign, windows and entrance. At dusk a late-opening shop should look different from a closed one. The curved frontage must keep its shape.

**First playable test, proposed**. Pin a healthy shop and an understaffed one. Compare filled shifts, deliveries and the nearest route. If the data shows staffing is limiting output, change pay or access. Calculate the immediate cost, keep the affected addresses and compare the next 30 days against a control save. If staffing recovers while sales stay flat, say so. The player should be able to tell a staffing fix from a change in demand.

## What this review changes

| Area | What already works | Where I would spend the next effort |
| --- | --- | --- |
| HUD | Compact bar, warnings, pinned summary, map legends, scores and forecasts | Two aligned inspection cards, map explanations and tracked outcomes |
| Models | All 121 supplied sets are present. Most eligible standard homes in the recorded samples select one. | Count what appears in a frame. Share wall details between module buildings and generated curved walls. |
| Economy | Four dials, nine segments, funded construction forecast and cash outlook | Show surplus in homes or jobs alongside the growth score. Separate current supply, the funded pipeline and expected demand. |
| Streets | Curves, irregular parcels, four editable strips, turn pairs, mini roundabouts | Prototype true street widths in a separate branch, then larger junctions and elevation tools. |
| Transit | Network table, service patterns, timetables, 30-day history and queues | Add line economics, intermediate stop insertion and fare exceptions. Leave the surveyed rail routes intact. |
| Parks and services | Traced parks, individual decorations, real visitors and reachability | Independent public paths, park usage, unmet places and capacity bottlenecks |
| Water | Slopes, flow, springs, drains and saved water on available land | Start with a depth and flow map. Test closure, diversion and recovery on one low road before adding damage. |

## Where the 3D gap actually is

The bank check matched all **39 building families, 13 vehicles, 56 props and 13 fence or path sets**. The five archives contribute 83, 11, 6, 10 and 11 sets respectively. There are 2,069 compiled mesh slots across 52 material layers. That figure includes distance variants and aliases. A mesh slot can be one small piece of a façade.

* **Selection.** The [recorded run](../Build/Fusion-Master/metropolis.log) reports 24 of 28 eligible standard homes in Port Azure and 93 of 114 in compact Paris. [The check](../Assets/Scripts/MetropolisFlight.cs) only asks which kit the selector would choose for a specific subset of completed homes. It omits mapped, regional and custom models, among others. [The selector](../Assets/Scripts/Architecture/ModuleLots.cs) deliberately keeps original models in the generic mix through a repeatable one-in-four choice.
* **Actual appearance.** For certain generated parcels, [ParcelBuilding](../Assets/Scripts/Architecture/ParcelGround.cs) uses [BlockBuilding](../Assets/Scripts/Architecture/FrontageBuildings.cs) to follow the exact boundary. It generates its own windows, trim, awnings and balconies. Measuring the selector alone misses this distinction. Share details along each wall segment, leave the corners and opening positions intact, and avoid stretching whole rectangular modules around a curve.
* **Fittings.** The [loader](../Assets/Scripts/Architecture/CityKits.cs) reads each rotation. [Placement](../Assets/Scripts/Architecture/ModuleFittings.cs) currently uses position and module angle to infer the face. The records include 321 nonzero angles across 1,346 points. These are candidates for a placement check. Some inferred orientations may already be right. Validate axes and wall normals on a straight corner, a concave bend and a mirrored bay before applying an angle.
* **Signs.** The four retail kits account for 195 sign points. Across all families, 137 of 349 pass three preliminary tests in module coordinates. Each needs a size of at least 3, a height of at least 2.6 and a distance of less than 0.75 from the wall centerline. The count precedes door clearance, roof, visibility and style checks. The fitting branch currently chooses CAFE or MARKET. Use tenant-specific names, stable colors and legible signs sized to the opening.
* **Lighting.** The current [district shader](../Assets/Resources/District.shader) already changes windows with occupancy. [Urban surfaces](../Assets/Resources/UrbanSurfaces.cginc) have treatments such as blinds. Extend close-range depth and glazing consistently to the supplied kits. Give schools, clinics, shops and factories different working hours. Profile near and distant views before changing reflections.

| Attachment | Records | With nonzero rotation |
| --- | ---: | ---: |
| BrandSign | 349 | 123 |
| Balcony | 318 | 119 |
| Facade | 179 | 68 |
| Flora | 159 | 7 |
| Roof | 331 | 4 |
| Flowers | 5 | 0 |
| Smoke | 4 | 0 |
| LotCell | 1 | 0 |
| **Total** | **1,346** | **321** |

**Civic and vehicle coverage.** The archives have police, a hospital, school variants, a university, a depot, recycling, landfill, a pump and a gas plant. No dedicated named wastewater plant, fire station, fire engine, taxi, bike, pedestrian or rail set appears in the 121. Keep the existing specialist art, the detailed cars, taxis and cyclists. Test wheel contact, rider posture, entrances and service equipment from street height. Prioritize new wastewater or fire-service art only where the existing scene falls short. A pump is the wrong visual explanation for a treatment process.

**Rendering check.** Record final building family, renderer, visible frontage length, selected part, distance, alias and reason for fallback. Count attempted and placed details by type. Check the same street at noon, dusk and night, then after reload. Profile frame times, including the 95th percentile, memory and draw calls. This will distinguish a variety problem from a visibility or geometry problem.

## Implementation order

The 18 proposals below separate evidence from design ideas. The order favors improvements players can see on one street before changes that affect old saves. M is a focused change, L spans systems and XL changes world geometry or simulation. These are relative estimates.


### 1. Start on one street

Pin two shops, explain the difference on the map, then follow the result of a change. Review the same street from the pavement.

#### 01 · Compare two addresses without losing the street · M

**Package.** The reference inspector follows a selection, can be dragged aside and remembers the active tab. It explains household suitability separately from potential building height.

**Current game.** Pin to compare already shows a second address and its constraints or height and value. It can switch focus. The comparison occupies the Summary sidebar.

**Proposed work.** Extend the existing pin into two movable compact cards. Keep the selected tab when switching addresses and show matching rows for staff, deliveries and access. Show the limiting rule, current value, threshold and an action the player can take. Keep the detailed sidebar available.

**Playable test.** Pin a shop, compare a second, open the employment layer and return. Both addresses, tabs and camera position survive. A mapped Paris address has no new style controls.

Related views [20](metropolis-next.html#view-20), [21](metropolis-next.html#view-21), [22](metropolis-next.html#view-22), [23](metropolis-next.html#view-23), [24](metropolis-next.html#view-24), [25](metropolis-next.html#view-25)

Project files · [BuildingProfile.cs](../Assets/Scripts/BuildingProfile.cs) · [MapLayers.cs](../Assets/Scripts/MapLayers.cs) · [ProblemPins.cs](../Assets/Scripts/ProblemPins.cs) · [StreetView.cs](../Assets/Scripts/StreetView.cs)

Reference files · [MainInterface.cs](../citystate-metropolis-full-package/decompiled-source/game/MainInterface.cs) · [CensusAgent.cs](../citystate-metropolis-full-package/decompiled-source/game/CensusAgent.cs)

#### 02 · Give maps three ways to show a problem · M

**Package.** The package draws colored columns over lots, moving lane strokes for traffic and continuous fields for effects such as pollution. Layer selectors also summarize the city.

**Current game.** Tidehaven already has colored lots, service links, traffic pressure, queues, legends, exact readouts and six additional insight layers.

**Proposed work.** Offer optional columns for education and employment. Draw moving strokes only where direction and speed are measured. Use a continuous field for noise and pollution with a visible scale and sample count. Keep neighborhood values readable when zoomed out.

**Playable test.** Hover a school column and a lane. Each agrees with its source record. The height legend stays fixed as the camera moves. Reduced motion replaces moving strokes with arrows.

Related views [16](metropolis-next.html#view-16), [17](metropolis-next.html#view-17), [18](metropolis-next.html#view-18), [19](metropolis-next.html#view-19)

Project files · [MapLayers.cs](../Assets/Scripts/MapLayers.cs) · [CityInsights.cs](../Assets/Scripts/CityInsights.cs) · [Mayor.cs](../Assets/Scripts/Mayor.cs) · [LiveTraffic.cs](../Assets/Scripts/Transport/LiveTraffic.cs)

Reference files · [Overlays.cs](../citystate-metropolis-full-package/decompiled-source/game/Overlays.cs)

#### 03 · Make repeated shopfronts and apartments look distinct · M

**Package.** The supplied contracts describe oriented details. The visual settings distinguish weathering, room lighting and window variety. The package also has brand data.

**Current game.** All 121 sets are in the bank. Module fittings estimate facing from wall position. Their sign branch chooses CAFE or MARKET. Distress already tints walls. Some generated curved blocks draw their own bays and balconies through BlockBuilding, bypassing module assembly.

**Proposed work.** Convert stored rotations to the local wall axes before placing fittings. Resolve doors, corners and neighboring windows first. Share tenant signs, glazing and condition-based wear with the curved wall renderer. Keep the exact footprint and stable building seed.

**Playable test.** Check a curved retail block at noon and dusk, then reload. No sign covers a door, points inward or moves to a new tenant. Protected shells remain unchanged.

Related views [20](metropolis-next.html#view-20), [22](metropolis-next.html#view-22), [23](metropolis-next.html#view-23)

Project files · [CityKits.cs](../Assets/Scripts/Architecture/CityKits.cs) · [ModuleFittings.cs](../Assets/Scripts/Architecture/ModuleFittings.cs) · [ModuleLots.cs](../Assets/Scripts/Architecture/ModuleLots.cs) · [FrontageBuildings.cs](../Assets/Scripts/Architecture/FrontageBuildings.cs) · [BlockEnvelope.cs](../Assets/Scripts/Architecture/BlockEnvelope.cs) · [ParcelGround.cs](../Assets/Scripts/Architecture/ParcelGround.cs) · [District.shader](../Assets/Resources/District.shader)

Reference files · [BrandSet.cs](../citystate-metropolis-full-package/decompiled-source/game/BrandSet.cs) · [WindowRooms.cs](../citystate-metropolis-full-package/decompiled-source/game/WindowRooms.cs)

#### 04 · Carry an alert through to recovery · M

**Package.** The reference links high-priority building warnings, news, dates and milestones through the same compact interface.

**Current game.** Clustered warning pins, headlines, permanent stars, a month progress strip and Compare fixes are already useful. The citywide effect after an intervention is harder to see.

**Proposed work.** Offer one dismissible story by the city name. Link to the affected group, show the forecast, then measure the same addresses after staffing or construction takes effect. Keep a short resolved list and mute duplicate notices.

**Playable test.** A fire coverage warning opens the affected blocks. Adding capacity only clears the case after coverage returns. Results distinguish staff still needed from buildings still outside reach.

Related views [29](metropolis-next.html#view-29), [30](metropolis-next.html#view-30), [39](metropolis-next.html#view-39), [40](metropolis-next.html#view-40), [41](metropolis-next.html#view-41), [42](metropolis-next.html#view-42), [43](metropolis-next.html#view-43), [44](metropolis-next.html#view-44)

Project files · [CityBar.cs](../Assets/Scripts/CityBar.cs) · [Goals.cs](../Assets/Scripts/Goals.cs) · [ProblemPins.cs](../Assets/Scripts/ProblemPins.cs) · [ResponsePlanning.cs](../Assets/Scripts/ResponsePlanning.cs)

Reference files · [News.cs](../citystate-metropolis-full-package/decompiled-source/game/News.cs) · [CityTitle.cs](../citystate-metropolis-full-package/decompiled-source/game/CityTitle.cs)

#### 05 · Give different streets a different evening rhythm · M

**Package.** The tuning notes separate lighting schedules for homes, shops, offices, industry, schools and services. They also describe sky occlusion, headlamps and reflections.

**Current game.** The game already blends day and dusk, varies windows with occupancy, lights pavement and renders water reflections. The kit shader reads three window-use channels.

**Proposed work.** Split schedules by use, actual open hours, shifts and power availability. Test soft pools under active storefronts, subtle contact shading in courtyards and stable district reflections on glass. Start on existing shaders and measure GPU cost before wider use.

**Playable test.** At dusk compare a school, late shop and 24-hour clinic. After closing, the shop loses its spill light. The powered clinic stays legible. Repeat at street level and overhead on the same camera route.

Related views [20](metropolis-next.html#view-20), [22](metropolis-next.html#view-22), [23](metropolis-next.html#view-23), [32](metropolis-next.html#view-32)

Project files · [HarborView.cs](../Assets/Scripts/HarborView.cs) · [District.shader](../Assets/Resources/District.shader) · [UrbanSurfaces.cginc](../Assets/Resources/UrbanSurfaces.cginc) · [Headlight.shader](../Assets/Resources/Headlight.shader)

Reference files · [StreetLamps.cs](../citystate-metropolis-full-package/decompiled-source/game/StreetLamps.cs) · [SunShadows.cs](../citystate-metropolis-full-package/decompiled-source/game/SunShadows.cs) · [CityReflections.cs](../citystate-metropolis-full-package/decompiled-source/game/CityReflections.cs)

### 2. Make decisions measurable

Expose the actual surplus and line costs. Test road widths in a separate branch before resizing existing junctions.

#### 06 · Show oversupply and the effect of projects · M

**Package.** Demand can be negative. Forecasts and utility stress are visible beside the current value.

**Current game.** Four dials, nine segment values, the funded-project estimate and utility warnings exist. ZoneDemand clamps each output to 0–100. A zero can hide the size of a surplus.

**Proposed work.** Compute a signed supply gap in homes or jobs alongside the growth score. A raw tax-adjusted score alone cannot measure vacancies. Split current vacancies, funded capacity and expected demand. Add a zero line and an overload warning that opens the relevant map. Tune growth rules only after observing the new data.

**Playable test.** An overbuilt office district shows a surplus, a balanced one sits at zero and pausing a funded project changes only the projection. Existing saves keep the same growth behavior in the first release.

Related views [02](metropolis-next.html#view-02), [03](metropolis-next.html#view-03), [04](metropolis-next.html#view-04), [09](metropolis-next.html#view-09)

Project files · [ZoneDemand.cs](../Assets/Scripts/Simulation/ZoneDemand.cs) · [ConstructionDemand.cs](../Assets/Scripts/Simulation/ConstructionDemand.cs) · [CityBar.cs](../Assets/Scripts/CityBar.cs)

Reference files · [DemandDials.cs](../citystate-metropolis-full-package/decompiled-source/game/DemandDials.cs) · [Economy.cs](../citystate-metropolis-full-package/decompiled-source/game/Economy.cs)

#### 07 · Compare trends and explain the city budget · L

**Package.** The package includes factor history, wealth flows, GDP and human development ranking, land tax, reserves and inflation. Static country data appears in the rank component.

**Current game.** Scores have a historical chart. The budget has taxes, policies, debt, emergency credit and cash projections. Housing and transit keep separate histories.

**Proposed work.** First store comparable monthly factors and let the player plot two on one timeline. Benchmark against past years or save branches. Then prototype a reserve fund and land tax with a ledger. Calibrate inflation separately.

**Playable test.** Each chart point reproduces a saved observation. A reserve transfer changes available cash without creating revenue. Any real-world comparison needs a dated and compatible dataset.

Related views [26](metropolis-next.html#view-26), [27](metropolis-next.html#view-27), [28](metropolis-next.html#view-28), [29](metropolis-next.html#view-29)

Project files · [Goals.cs](../Assets/Scripts/Goals.cs) · [Budget.cs](../Assets/Scripts/Budget.cs) · [Treasury.cs](../Assets/Scripts/Simulation/Treasury.cs) · [TransitHistory.cs](../Assets/Scripts/TransitHistory.cs)

Reference files · [StatsUI.cs](../citystate-metropolis-full-package/decompiled-source/game/StatsUI.cs) · [GameRank.cs](../citystate-metropolis-full-package/decompiled-source/game/GameRank.cs) · [Budget.cs](../citystate-metropolis-full-package/decompiled-source/game/Budget.cs)

#### 08 · Save a neighborhood design and preview the whole block · M

**Package.** Lot presets include use, density, floor range, parcel dimensions, building share and parking share. The zoning guide shows how lot boundaries follow roads.

**Current game.** Density presets, income bands, custom forms, irregular lots, height and surface shares are in place. The geometry of a planned lot can differ from the requested proportions.

**Proposed work.** Let the player name and copy a local code for new development. Show actual floor area, homes, jobs, parking and unused strips for the whole stroke. Highlight each conflicting rule. Leverage existing custom styles and keep occupied plots unchanged by default.

**Playable test.** Save a mid-rise courtyard rule. Apply it to straight and curved streets and compare the preview with commissioned lots. Flag infeasible parking. Undo and reload without changing protected neighbors.

Related views [09](metropolis-next.html#view-09), [10](metropolis-next.html#view-10), [15](metropolis-next.html#view-15)

Project files · [LotRules.cs](../Assets/Scripts/LotRules.cs) · [StreetParcels.cs](../Assets/Scripts/StreetParcels.cs) · [BlockEnvelope.cs](../Assets/Scripts/Architecture/BlockEnvelope.cs)

Reference files · [LotDesigner.cs](../citystate-metropolis-full-package/decompiled-source/game/LotDesigner.cs) · [LotDesignerPreset.cs](../citystate-metropolis-full-package/decompiled-source/game/LotDesignerPreset.cs) · [LotTool.cs](../citystate-metropolis-full-package/decompiled-source/game/LotTool.cs)

#### 09 · Let road width change what fits on the block · XL

**Package.** Section 13 describes 6, 12, 18 and 24 m profiles. The road tool checks grades, ramp tangents, deck heights, tunnels and turn geometry.

**Current game.** The current designer uses four 3 m strips in a 16 m corridor. Curves, upgrades, sidewalks, bikes, parking, furniture, bridges and irregular frontages work.

**Proposed work.** Prototype a narrow local street and a wider transit boulevard on new Port Azure roads. Store real left and right edges. Use those edges for footprints, crossings, driveways, platforms, curbs and frontage anchors. Add road elevation and ramp validation in a later pass.

**Playable test.** Widen a street next to a curved parcel. Preview all land conflicts, keep the old street when refused and restore exact frontage and access on undo. Load legacy roads as 16 m.

Related views [06](metropolis-next.html#view-06), [07](metropolis-next.html#view-07), [10](metropolis-next.html#view-10)

Project files · [StreetDesigner.cs](../Assets/Scripts/StreetDesigner.cs) · [StreetParcels.cs](../Assets/Scripts/StreetParcels.cs) · [StreetFrontLots.cs](../Assets/Scripts/StreetFrontLots.cs) · [LaneLayout.cs](../Assets/Scripts/Transport/LaneLayout.cs) · [LaneSurface.cs](../Assets/Scripts/Transport/LaneSurface.cs)

Reference files · [RoadDesigner.cs](../citystate-metropolis-full-package/decompiled-source/game/RoadDesigner.cs) · [RoadTool.cs](../citystate-metropolis-full-package/decompiled-source/game/RoadTool.cs) · [RoadMesh.cs](../citystate-metropolis-full-package/decompiled-source/game/RoadMesh.cs)

#### 10 · Extend the junction editor to real geometry · L

**Package.** The reference plans a ring size and lanes against available space. Signals react to waiting traffic and support turn phases.

**Current game.** Clicking lane pairs, turn rules, stop and priority signs, a timed signal cycle and single-tile mini roundabouts already work on eligible junctions.

**Proposed work.** Add on-road lane handles, explicit protected turns, queue-sensitive green times and a swept-path preview for long buses. Prototype adjustable rings after variable-width road edges work. Show demolitions and cost before any expansion.

**Playable test.** A left-turn queue receives a phase. A school bus clears the island. A larger ring refuses a protected corner. Shrinking restores the prior junction and legal movements.

Related views [06](metropolis-next.html#view-06), [07](metropolis-next.html#view-07), [18](metropolis-next.html#view-18)

Project files · [JunctionDesigner.cs](../Assets/Scripts/Transport/JunctionDesigner.cs) · [LaneConnections.cs](../Assets/Scripts/Transport/LaneConnections.cs) · [JunctionNetwork.cs](../Assets/Scripts/Transport/JunctionNetwork.cs) · [RightOfWay.cs](../Assets/Scripts/Transport/RightOfWay.cs)

Reference files · [RoadEditor.cs](../citystate-metropolis-full-package/decompiled-source/game/RoadEditor.cs) · [RoundaboutPlan.cs](../citystate-metropolis-full-package/decompiled-source/game/RoundaboutPlan.cs) · [RoundaboutTool.cs](../citystate-metropolis-full-package/decompiled-source/game/RoundaboutTool.cs)

#### 11 · Give each bus line its own operating plan · L

**Package.** The reference lists passengers, vehicles, income, cost and balance together. It offers free tickets per line and stop insertion on an existing route.

**Current game.** The transit table lists service, stops, waiting and regular riders. The individual line includes cost. Timetables, 30-day histories, depots and citywide passes exist.

**Proposed work.** Add vehicles, cost, receipts and net balance to the current table. Provide editable stop order. Add drag-to-insert, temporary route preview and a per-line fare override. Preview affected transfers, fleet demand and revenue before committing. Keep surveyed routes read-only.

**Playable test.** Modify an intermediate bus stop without deleting the line. Existing riders get new valid transfers. One free line changes only its own receipts, with the citywide pass still taking precedence.

Related views [08](metropolis-next.html#view-08), [18](metropolis-next.html#view-18)

Project files · [CityBar.cs](../Assets/Scripts/CityBar.cs) · [LiveLinePanel.cs](../Assets/Scripts/Buses/LiveLinePanel.cs) · [BusNetwork.cs](../Assets/Scripts/Buses/BusNetwork.cs) · [TransitHistory.cs](../Assets/Scripts/TransitHistory.cs) · [Budget.cs](../Assets/Scripts/Budget.cs)

Reference files · [TransitTool.cs](../citystate-metropolis-full-package/decompiled-source/game/TransitTool.cs) · [TransitLineUI.cs](../citystate-metropolis-full-package/decompiled-source/game/TransitLineUI.cs) · [TransitStats.cs](../citystate-metropolis-full-package/decompiled-source/game/TransitStats.cs)

### 3. Connect the neighborhood

Let a path, a queue or a flooded road change who can reach a destination. Tie the new visuals to a measured event.

#### 12 · Draw a promenade across several properties · L

**Package.** Separate plaza, fence and prop tools can shape paths, follow a curb, round corners and snap objects to paths. Parks support style variations and reseeding.

**Current game.** Freehand parks resolve to 4 m cells in a six-by-six-lot box. The current garden has paths, gates, furniture and presets. Street furniture and planting also have their own tools.

**Proposed work.** Make an independent path and fence tool with a width control, snapped openings and spacing for repeated benches or lights. Connect public gates to the pedestrian network. Keep private gardens closed. Add a seeded layout reroll that preserves locked items.

**Playable test.** Trace a promenade from a bus stop through a plaza to a school. Route a walker through both gates. Closing either gate changes the legal route without changing ownership.

Related views [13](metropolis-next.html#view-13), [14](metropolis-next.html#view-14), [15](metropolis-next.html#view-15)

Project files · [ParkOutline.cs](../Assets/Scripts/ParkOutline.cs) · [GardenPlan.cs](../Assets/Scripts/GardenPlan.cs) · [GardenDesigner.cs](../Assets/Scripts/GardenDesigner.cs) · [Pavement.cs](../Assets/Scripts/Pavement.cs) · [WalkField.cs](../Assets/Scripts/Walking/WalkField.cs)

Reference files · [FenceTool.cs](../citystate-metropolis-full-package/decompiled-source/game/FenceTool.cs) · [PlazaTool.cs](../citystate-metropolis-full-package/decompiled-source/game/PlazaTool.cs) · [ParkTool.cs](../citystate-metropolis-full-package/decompiled-source/game/ParkTool.cs) · [PropTool.cs](../citystate-metropolis-full-package/decompiled-source/game/PropTool.cs)

#### 13 · Make park quality respond to use · M

**Package.** The reference distinguishes park potential from realized quality using visitor counts, path design, water, planting and amenities.

**Current game.** Tidehaven scores a layout and schedules individual visits and seating. Its design score is calculated from the layout.

**Proposed work.** Show design quality and recent use separately. Base realized benefit on reachable households, repeat visits, seating and season. Add noise and shade information. Introduce building effects gradually to avoid penalizing a new park on opening day.

**Playable test.** Two matching parks keep the same design score. The one cut off from local homes shows lower use and identifies the blocked entrance. Reopening it restores visits over time.

Related views [13](metropolis-next.html#view-13), [19](metropolis-next.html#view-19), [20](metropolis-next.html#view-20)

Project files · [GardenPlan.cs](../Assets/Scripts/GardenPlan.cs) · [GardenVisits.cs](../Assets/Scripts/Transport/GardenVisits.cs) · [ServicePanel.cs](../Assets/Scripts/ServicePanel.cs)

Reference files · [Parks.cs](../citystate-metropolis-full-package/decompiled-source/game/Parks.cs) · [ParkTool.cs](../citystate-metropolis-full-package/decompiled-source/game/ParkTool.cs)

#### 14 · Let water reach roads and affect access · XL

**Package.** The supplied water reference models surface flow and wet banks. The world simulation checks repeated inundation before abandonment.

**Current game.** The new 16 m surface simulation conserves water in a closed test, supports springs and drains, and saves levels. Built lots and roads block flow. Construction can displace water.

**Proposed work.** First add a depth overlay, flow direction and sources with measured outflow. Next represent curbs, embankments and permeable edges. Test a low road closing and reopening. Add building consequences only after recovery and drainage work.

**Playable test.** A timed inflow closes the low road, a bus diverts and a drain reopens it. The volume ledger balances and a save in mid-event reproduces the same result. No automatic demolition in the first test.

Related views [14](metropolis-next.html#view-14), [17](metropolis-next.html#view-17), [39](metropolis-next.html#view-39)

Project files · [EarthField.cs](../Assets/Scripts/EarthField.cs) · [EarthTools.cs](../Assets/Scripts/EarthTools.cs) · [EarthView.cs](../Assets/Scripts/EarthView.cs) · [Development.cs](../Assets/Scripts/Simulation/Development.cs)

Reference files · [World.cs](../citystate-metropolis-full-package/decompiled-source/game/World.cs) · [TerrainTool.cs](../citystate-metropolis-full-package/decompiled-source/game/TerrainTool.cs) · [TerrainMaskMap.cs](../citystate-metropolis-full-package/decompiled-source/game/TerrainMaskMap.cs)

#### 15 · Show which provider actually served a building · L

**Package.** The reference visualizes utility connections and considers distance and available capacity. Private schools can develop as a separate economic use.

**Current game.** School and park destinations are recorded. Power and water share network capacity. Their inspector identifies a nearby contributor. Public and private school shells share a selector. Collection trucks visit sampled addresses.

**Proposed work.** Draw the link for assigned services. For utilities show the shared network, contributing plants, spare capacity and bottlenecks. Only show a specific supply path if allocation is recorded. Give private schools explicit admission and funding rules before labeling a shell private. Later use multi-stop collection rounds with real truck loads.

**Playable test.** Select an unserved schoolchild and see the rejected providers. Fund a seat and observe reassignment. The waste total must equal pickup loads plus the backlog with no double counting.

Related views [11](metropolis-next.html#view-11), [12](metropolis-next.html#view-12), [19](metropolis-next.html#view-19), [21](metropolis-next.html#view-21)

Project files · [ServicePanel.cs](../Assets/Scripts/ServicePanel.cs) · [ServiceLookup.cs](../Assets/Scripts/Simulation/ServiceLookup.cs) · [DailyLife.cs](../Assets/Scripts/Simulation/DailyLife.cs) · [CollectionRoutes.cs](../Assets/Scripts/Transport/CollectionRoutes.cs) · [ModuleLots.cs](../Assets/Scripts/Architecture/ModuleLots.cs)

Reference files · [UtilityNetwork.cs](../citystate-metropolis-full-package/decompiled-source/game/UtilityNetwork.cs) · [LotManager.cs](../citystate-metropolis-full-package/decompiled-source/game/LotManager.cs) · [Economy.cs](../citystate-metropolis-full-package/decompiled-source/game/Economy.cs)

#### 16 · Improve street-level realism where the kit ends · M

**Package.** The export contains 13 vehicles. Its visual settings describe interior window treatments, lighting by use, distance transitions and demolition behavior.

**Current game.** The fleet intentionally mixes sources. Bikes, taxis and fire response take separate paths. Textures, glass, building occupancy lighting and custom detailed rooms already exist. Imported windows use a separate shading branch.

**Proposed work.** Preserve the strong original cars. Test steering, wheel contact, rider hands and consistent scale in one scene. Add room depth behind close kit windows, gradual distance transitions and equipment effects at active sites. Prioritize new fire and treatment-plant art only after testing the existing models.

**Playable test.** Follow one vehicle from parking to road. Check the same building in daylight, at night and across the distance threshold. A closed shop goes dark and a deactivated gas plant stops emitting.

Related views [07](metropolis-next.html#view-07), [20](metropolis-next.html#view-20), [22](metropolis-next.html#view-22), [25](metropolis-next.html#view-25)

Project files · [ImportedFleet.cs](../Assets/Scripts/Transport/ImportedFleet.cs) · [RoadBicycle.cs](../Assets/Scripts/Transport/RoadBicycle.cs) · [CityKits.cs](../Assets/Scripts/Architecture/CityKits.cs) · [District.shader](../Assets/Resources/District.shader) · [UrbanSurfaces.cginc](../Assets/Resources/UrbanSurfaces.cginc)

Reference files · [WindowRooms.cs](../citystate-metropolis-full-package/decompiled-source/game/WindowRooms.cs) · [WheelTurner.cs](../citystate-metropolis-full-package/decompiled-source/game/WheelTurner.cs) · [AFX.cs](../citystate-metropolis-full-package/decompiled-source/game/AFX.cs)

### 4. Make the tools easier to use

Prioritize help and accessibility. Keep the content catalogue and walking tour optional.

#### 17 · Teach the tools and expose useful settings · M

**Package.** The package shows first-use prompts, remapping, graphics and mixer controls, a player, save management and loading transitions.

**Current game.** Compact and classic HUDs, larger text, motion and contrast options, sound toggle, help, save branches, map thumbnails and recovery exist.

**Proposed work.** Add dismissible tool lessons that retire after successful use, shortcut rebinding, separate sound levels and a clear last-save time. Add optional local playback controls only when tracks are available. Keep destructive actions explicit.

**Playable test.** A new player can draw a curved street and a park without leaving the map. After reloading, completed hints remain dismissed, bindings persist and a risky exit identifies unsaved changes.

Related views [31](metropolis-next.html#view-31), [32](metropolis-next.html#view-32), [33](metropolis-next.html#view-33), [34](metropolis-next.html#view-34), [36](metropolis-next.html#view-36), [37](metropolis-next.html#view-37), [38](metropolis-next.html#view-38), [44](metropolis-next.html#view-44)

Project files · [Hud.cs](../Assets/Scripts/Hud.cs) · [CityBar.cs](../Assets/Scripts/CityBar.cs) · [Ambience.cs](../Assets/Scripts/Ambience.cs) · [SaveBranches.cs](../Assets/Scripts/SaveBranches.cs)

Reference files · [Tutorial.cs](../citystate-metropolis-full-package/decompiled-source/game/Tutorial.cs) · [PlayerSettings.cs](../citystate-metropolis-full-package/decompiled-source/game/PlayerSettings.cs) · [CdPlayer.cs](../citystate-metropolis-full-package/decompiled-source/game/CdPlayer.cs) · [DataUI.cs](../citystate-metropolis-full-package/decompiled-source/game/DataUI.cs)

#### 18 · Package local styles and enable a walking tour · L

**Package.** The modding documentation describes buildings, vehicles, props, road and terrain textures. GrandStateAuto includes controlled walking and landing tests.

**Current game.** Tidehaven has photo facades, building styling, city imports, generated maps, following residents and riding inside vehicles. It lacks one unified local content catalogue and a general on-foot controller.

**Proposed work.** Stage these as separate optional projects. Start with data-only local style packs, previews and reversible per-city selection. For walking, reuse the path network and street cameras with collision and return-to-map controls.

**Playable test.** Deactivate a style pack and reopen the city with safe fallbacks. A walking tour cannot pass through buildings, teleport across a river or change the simulation clock unexpectedly.

Related views [15](metropolis-next.html#view-15), [22](metropolis-next.html#view-22), [35](metropolis-next.html#view-35), [38](metropolis-next.html#view-38)

Project files · [PhotoLibrary.cs](../Assets/Scripts/Mapped/PhotoLibrary.cs) · [BuildingProfile.cs](../Assets/Scripts/BuildingProfile.cs) · [MapDesigner.cs](../Assets/Scripts/MapDesigner.cs) · [StreetView.cs](../Assets/Scripts/StreetView.cs)

Reference files · [SGModManager.cs](../citystate-metropolis-full-package/decompiled-source/game/SGModManager.cs) · [GrandStateAuto.cs](../citystate-metropolis-full-package/decompiled-source/game/GrandStateAuto.cs)

## What to protect

* **Paris.** Use the new HUD for both modes. Preserve surveyed footprints, regional architecture, landmarks, photo façades, native entrances and station geometry. Compare existing local service sections and calls, then test a regional RER trip, Transilien and a TER departure. See the [rail guide](PARIS-RAIL.md).
* **Player edits.** Keep custom wings, finishes, named properties, hand-placed furniture, gates, lane choices and route permissions. Never widen or redraw an old street automatically. Keep legacy geometry at 16 m when loading older saves. Run conflict previews, undo and save round trips on a disposable branch.
* **Current tools.** Keep the [freehand park boundary, lane connectors, mini roundabouts, terrain sculpting and surface water](CIVIL-WORKS.md). The deeper changes build on those mechanics. Preserve the existing mixed vehicle fleet and inspect each specialist model in context.

## HUD index

The 44 views are grouped by recommendation. **Keep** retains the core interaction, **Extend** builds on an existing system and **New** adds a distinct experience. A reference screenshot is evidence of an interface. The proposed Tidehaven behavior is a design choice. Open a numbered comparison for the screenshots and the related project code.

| View | Recommendation | Tidehaven today | Next interaction |
| --- | --- | --- | --- |
| [01 · City at rest](metropolis-next.html#view-01) | Keep | Compact HUD and classic option | Keep the map dominant. Spend space only on a current decision. |
| [02 · Time and demand](metropolis-next.html#view-02) | Extend | Four demand dials, clock and fast days | Add a zero line and a surplus direction to the existing dials. |
| [03 · Demand on hover](metropolis-next.html#view-03) | Extend | Percentages and pipeline estimate | Show actual open homes or jobs, funded additions and one reason for the change. |
| [04 · Demand drawer](metropolis-next.html#view-04) | Extend | Nine segments and utility gauges | Let each segment open its relevant map. Separate the current balance from full project occupancy. |
| [05 · Construction shortcuts](metropolis-next.html#view-05) | Keep | Grouped bottom bar and shortcuts | Keep the current keyboard shortcuts and tool groups. Skip empty reference buttons. |
| [06 · Road designer](metropolis-next.html#view-06) | Extend | Live cross-section and four editable strips | Add physically narrower and wider corridors, dedicated bus lanes and elevation preview. |
| [07 · Building a road](metropolis-next.html#view-07) | Extend | Curves, upgrades, costs and frontage previews | Show grade, radius, height clearance and a collision explanation before a ramp is paid for. |
| [08 · Transit line table](metropolis-next.html#view-08) | Extend | Network table, timetables, fleets and 30-day history | Add cost, fare receipts and balance to each row. Edit intermediate stops and try a per-line free fare. |
| [09 · Zoning controls](metropolis-next.html#view-09) | Extend | Tier masks, rules and block forms | Save a named design code with height, edge, parking and planting preferences. |
| [10 · Zoning along a curve](metropolis-next.html#view-10) | Keep | Irregular frontage, rows, fixed dimensions and previews | Test leftover slivers at junctions when adding new road widths. Preserve existing parcels. |
| [11 · Services](metropolis-next.html#view-11) | Extend | Coverage estimates, staffing and multiple service types | Expose a provider comparison with staff, reachable pupils and actual free seats. |
| [12 · Utilities](metropolis-next.html#view-12) | Extend | Capacity warnings, network layers and provider readouts | Highlight the shared network and its contributors. Explain when supply, connectivity or staffing causes the shortage. |
| [13 · Parks and decorations](metropolis-next.html#view-13) | Extend | Freehand parks, plazas, prop catalogue and individual curb items | Draw standalone paths and hedges along a bend and snap objects at measured spacing. |
| [14 · Terrain and water](metropolis-next.html#view-14) | Extend | Land brushes, springs, drains and moving surface water | Add material painting, a water budget and safe road flood-and-recovery rules. |
| [15 · Vegetation](metropolis-next.html#view-15) | Extend | Brush planting and species choices in the park editor | Offer citywide species, density, age mix and a preview of mature canopy coverage. |
| [16 · Building types map](metropolis-next.html#view-16) | Extend | Land-use colors and lot inspection | Offer a distinct building-use view with optional extruded heights and filters for mixed-use floors. |
| [17 · Land value map](metropolis-next.html#view-17) | Extend | Lot colors, legend and readout | Add a continuous field and list the strongest local contributors at the cursor. |
| [18 · Traffic map](metropolis-next.html#view-18) | Extend | Congestion, crash markers and actual street traffic | Add optional directional animation from sampled lane motion. Label modeled bottlenecks separately. |
| [19 · Education map](metropolis-next.html#view-19) | Extend | School catchment, coverage and service details | Show unmet places with comparable height bars and link each to the limiting provider. |
| [20 · Building summary](metropolis-next.html#view-20) | Extend | Summary, site score, constraints and Pin to compare | Turn the small pinned summary into a second movable card. Match rows and keep the active tab. |
| [21 · Building statistics](metropolis-next.html#view-21) | Extend | Facts, staff, services and occupancy | Drill from a score to its contributors, their change since last month and the relevant provider. |
| [22 · Architectural finishes](metropolis-next.html#view-22) | Keep | Rotatable preview, materials, roofs and window bands | Keep the actual chosen shell. Add saved combinations that respect each building family. |
| [23 · Shop summary](metropolis-next.html#view-23) | Extend | Business facts, crew productivity and deliveries | Distinguish a lack of customers from unfilled jobs, poor access and a delayed shipment. |
| [24 · Resident card](metropolis-next.html#view-24) | Extend | Resident profile, work, home, tracking and trips | Lead with the largest measured concern. Allow an optional compact card while following. |
| [25 · Resident identity](metropolis-next.html#view-25) | Keep | Names, portraits and current activities | Carry the same identity into the journey and service history views. |
| [26 · City finances](metropolis-next.html#view-26) | Extend | Taxes, debt, policies and cash outlook | Add an explicit reserve balance, transfer history and a preview of land-tax incidence. |
| [27 · City indicators](metropolis-next.html#view-27) | Extend | Scores, current factors and a history graph | Allow two or three factor series on a shared timeline. Mark dates when policies changed. |
| [28 · World rank](metropolis-next.html#view-28) | New | GDP and resident counts are available | Compare against local save branches first. Add external comparisons only with compatible units and dated inputs. |
| [29 · City stars](metropolis-next.html#view-29) | Keep | Star targets, permanent awards and month progress | Expose the next binding target on hover and link directly to its evidence. |
| [30 · Milestones](metropolis-next.html#view-30) | Keep | Milestones, headlines, score and census tabs | Add a dated timeline with a useful first action for an empty city. |
| [31 · Music controls](metropolis-next.html#view-31) | New | Ambient sound and effects | Optional compact player for an authorized library with pause, skip and independent level controls. |
| [32 · Graphics settings](metropolis-next.html#view-32) | Extend | Detail, lighting, HUD and accessibility options | Expose shadows, vegetation, distance and reflections with a live frame-time preview. |
| [33 · Sound settings](metropolis-next.html#view-33) | Extend | Sound on or off | Give ambience, vehicles, alerts and UI distinct levels. Retain a master mute. |
| [34 · Save manager](metropolis-next.html#view-34) | Keep | Branches, preview, version, autosave, restore and pause on load | Add a timestamp and a compatibility summary for any future asset packs. |
| [35 · Mod manager](metropolis-next.html#view-35) | New | Project asset imports and local photo facades | Start with data-only packs and an enabled list per city. Provide dependency checks and reversible fallbacks. |
| [36 · Exit confirmation](metropolis-next.html#view-36) | Extend | Quit and save actions | Show the exact branch, last completed save and options to save, discard or cancel. |
| [37 · Loading](metropolis-next.html#view-37) | Extend | City preparation screen | Name the current stage, show measured progress and offer a relevant shortcut hint. |
| [38 · Main menu](metropolis-next.html#view-38) | Extend | City list, generated maps, existing and imported cities | Expose a recent-city shelf and a short preview tour. Keep a fast route back to play. |
| [39 · Warnings over buildings](metropolis-next.html#view-39) | Keep | Grouped pins, severity, advice and response comparisons | Add a tracked issue state and report when the same addresses actually recover. |
| [40 · News ticker](metropolis-next.html#view-40) | New | Headlines exist inside the report | Add one dismissible story above the bar with jump-to-location and a cooldown. |
| [41 · Headline list](metropolis-next.html#view-41) | Extend | Categorized headlines and milestone pages | Show a case timeline, affected buildings, measured change and resolution. |
| [42 · New year](metropolis-next.html#view-42) | New | Working calendar and city scores | Give an optional annual report with the three biggest changes and a motion-free version. |
| [43 · Land-value alert](metropolis-next.html#view-43) | Extend | Lot value, distress and growth reasons | Explain the relationship between current value, allowed height and actual decline risk. |
| [44 · Paused city](metropolis-next.html#view-44) | Keep | Visible pause badge and speed controls | Keep tools usable during pause, and explain which changes await the next tick. |

## Evidence and limits

Reviewed the supplied local snapshot. Inventoried 643 files, viewed all 44 HUD screenshots and four model sheets, and compared every model contract with the runtime bank. The source review used targeted searches and reading of relevant paths in the 349 game scripts, 120 tuning files, technical notes, zoning guide and game project. Planning material, the separate prototype, comparison documents and modding notes supply context. They do not establish released behavior.

Reran the project model checker and separately compared per-set attachment counts by type and counts of nonzero angles in the two sets of files. Checked existing flight logs and saved views. No fresh Unity playthrough was run for this review. Stored captures can be from different builds. 36 of the 44 comparisons include a related Tidehaven view. The other eight rely on the project source. The [model CSV](metropolis-detail-audit.csv) describes library contents. A fresh rendering test is still needed to measure what players see in each city.


[Technical notes](../citystate-metropolis-full-package/how-citystate-metropolis-works.md) · [HUD notes](../citystate-metropolis-full-package/how-citystate-hud-works.html) · [Zoning](../citystate-metropolis-full-package/how-citystate-auto-zoning-works.md) · [Zoning diagram](../citystate-metropolis-full-package/auto-zoning-diagram.svg) · [Tuning](../citystate-metropolis-full-package/tuned-values) · [Game source](../citystate-metropolis-full-package/decompiled-source/game) · [Modding](../citystate-metropolis-full-package/modding-docs) · [Prototype](../citystate-metropolis-full-package/OnTheWay) · [Parks, roads & water](CIVIL-WORKS.md) · [Planning](PLANNING-HUD.md) · [Paris rail](PARIS-RAIL.md) · [Selection test](../Assets/Scripts/MetropolisFlight.cs) · [Selection log](../Build/Fusion-Master/metropolis.log) · [Bank checker](../Tools/check-city-models.py)
