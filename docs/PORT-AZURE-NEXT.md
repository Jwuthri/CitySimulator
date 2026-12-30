# Port Azure after Phase 4

Continue with [the review after Azure 8](azure-after-8.html) or [the detailed plan for Azure 9–12](AZURE-AFTER-8.md).

[Open the interactive review](port-azure-next.html) · [Compare 44 HUD views](port-azure-next.html#hud-43) · [Check the 121 models](port-azure-next.html#models) · [Previous roadmap](METROPOLIS-NEXT.md)

**Recommendation** · Start Phase 5 with a curved street where one apartment block has stopped growing, a second is losing tenants and the shop downstairs is short of staff. The player should be able to tell those three stories apart from the map, fix one problem, and come back a month later to see what changed at the same addresses. Give the street a recognizable face at walking height.

This is a design review of the local package and Tidehaven after Phase 4. Numbers in the evidence section come from the local files and recorded checks. The future behavior, milestones, examples and acceptance targets are proposals. No new player run was made for this review.

## What changed the priorities

| Finding | What it means for the next build |
| --- | --- |
| [Reference 43](port-azure-next.html#hud-43) warns that low land value can put an existing building at risk. [Tidehaven's growth explanation](../Assets/Scripts/ProjectRevision.cs) already knows the local value threshold. [Its simulation](../Assets/Scripts/Simulation/Development.cs) accumulates distress for access, utility and mood failures. | Show separate answers for permission to grow, ability to fill a building and actual danger of decline. A low value alone must never trigger a false eviction warning in Phase 5. |
| [Reference 20–23](port-azure-next.html#hud-20) keeps a diagnosis close to its contributing factors. Our [floating cards](STREET-SURVEY.md), full inspector, service assignments and household accounts each hold part of the answer. | Keep two pinned addresses and add one expandable explanation each. Link to the relevant person, provider or map and return to the same pair. |
| [Reference 16 and 19](port-azure-next.html#hud-16) preserve a building's volume on thematic maps. Our employment and education columns encode measures such as staffing. | Give the legend an explicit choice of physical building height or measured score. Add a same-address change view and expose the sample size. |
| [Reference 28](port-azure-next.html#hud-28) compares GDP and HDI ranks. [42](port-azure-next.html#hud-42) marks a new year. We have stars, scores, milestones and [two synchronized financial charts](PORT-AZURE-DECISIONS.md). | Build an annual review from closed months and compare compatible local saves. A year-end report is our extension. The reference screenshot establishes a celebration only. |
| All five model archives are represented. The [street survey](../Build/PortAzurePhase4/survey-player.log) measures a camera sample, while the [garden test](../Build/PortAzurePhase4/garden-player.log) exercises catalogue entries. | Measure where each kit appears in ordinary play. Prioritize mixed-use corners, repeat façades, fixed vehicle paint and service yards. |
| [Road layout data](../citystate-metropolis-full-package/tuned-values/RoadTypes.txt) describes tapers, ramp markings and clearance. Tidehaven has lane connections, signals, roundabouts, terrain and floods. The original [terrain tools](CIVIL-WORKS.md) reserved sculpted plots until restored. | Test a buildable riverside terrace and a real merge before attempting a complete interchange editor. |

## Why the apartments still look different

The strongest lead comes from the [Phase 4 survey rows](../Build/Fusion-Master/SurveyModels.csv). I grouped only the near pass, using the [survey implementation](../Assets/Scripts/FrontageAudit.cs) to distinguish emitted modules from original geometry. It rebuilds both detail levels for sites in the camera view **before occlusion**. The same address appears twice in the CSV.

| Sample | Assembled a supplied kit | Used perimeter geometry | Other original paths |
| --- | ---: | ---: | ---: |
| 103 home sites | 38 | 51 | 8 site plans and 6 local |
| 51 shop sites | 23 | 20 | 8 local |
| 7 service sites | 6 | 0 | 1 local power site |
| 16 parks | 0 | 0 | 16 local park meshes. Individual furnishings are outside this measurement. |

Of the **38** kit homes, **35** used house sets and only **3** used mid-rise sets. The 51 perimeter homes are the larger opportunity in this view. Changing the ordinary home selection percentage would miss those façades. Start with [the street-following renderer](../Assets/Scripts/Architecture/FrontageBuildings.cs). Keep its fitted polygon and place modules only along straight, clear wall spans. Keep original corner wedges and entrances. Test apartments on a bend before raising the share of generic houses.

The near pass installed **49 of 494 sign attempts, 26 of 281 roof attempts, 20 of 145 balcony attempts, 0 of 66 façade attempts and 0 of 52 planting attempts**. There were zero missing module slots and zero substitutions in this sample. Attempts include intentional filtering and repeated components. Log each rejection reason, inspect a valid façade and planter up close, then adjust fit rules only where clearance allows. A zero here does not imply that the whole city lacks plants or façade details.

## Delivery order

The numbers continue the 18 items in the previous Port Azure roadmap. **S** is a localized change, **M** spans several existing systems, **L** changes persistent simulation or rendering, and **XL** needs a geometry or routing prototype before estimating delivery. These sizes communicate risk. They are independent of the separate [Phase 12 planning proposal](PHASE-12.md).

| Stage | Player outcome | Dependency and release decision |
| --- | --- | --- |
| **Azure 5** · 19–22 | Identify the problem on one block and recognize it from the pavement. | Start with read-only diagnostics and model measurements. Keep the economy unchanged. |
| **Azure 6** · 23–26 | Rescue a declining building, keep its tenants or choose a different use. | Use Phase 5 measurements and saved comparisons. Only enable new economic rules after running matched scenarios. |
| **Azure 7** · 27–30 | Build along a raised waterfront, drive a merge and watch a bus arrive on foot. | Prove access and clearance on one corridor. Live walking can ship independently once camera safety passes. |
| **Azure 8** · 31–34 | Review the year, compare cities and bring a tested style to another compatible city. | Requires comparable month records and the model audit. Stage rollout by city type. |

## Azure 5 · One block, three different problems

### 19 · Explain the binding constraint · M

Use the existing [street cards](../Assets/Scripts/StreetCards.cs), [property details](../Assets/Scripts/BuildingProfile.cs) and [development logic](../Assets/Scripts/Simulation/Development.cs). Expose a shared read-only result from the game rules. Keep values in their original units. A development level may represent several storeys. Show permitted storeys, current level and next eligibility separately. Never compute a second set of thresholds in the UI.

- **At a glance** show one sentence, one measured comparison and one action. A level-two example reads “Growth paused · land value 49 of 55 · Show value map.” The building can still be healthy.
- **Expand Why** to see the first failed check, the next two constraints and when the numbers were sampled. For a shop, show shifts, deliveries and access. For a home, show tenants, costs and service status. Show a contributing factor as such when the simulation cannot establish the cause.
- **Return** restores both pins, camera, selected layer, clock and inspector tab. At 1280 × 720 with large type, stack cards into a switchable pair. Leave the selected doorway unobscured and preserve the classic HUD.

**Pass** · Test a healthy capped home, an eligible home awaiting a daily roll, a low-value home, a disconnected building and a short-staffed shop. The full inspector, pinned card and simulation must agree. The player can reach the supporting map in one click and return in one more.

### 20 · Compare the same addresses over time · M

Extend [map layers](../Assets/Scripts/MapLayers.cs), [city insights](../Assets/Scripts/CityInsights.cs) and the [alert journal](../Assets/Scripts/AlertJournal.cs). A player may watch a street even when there is no emergency. Capture the selected properties, baseline day, values, residents, filled posts and service gaps. Store the relevant intervention and its date. Reuse the journal's bounded history where possible.

Offer **Now**, **Change since pinned** and **Building form**. Keep the legend fixed across comparisons. In the form view, preserve roof heights and color buildings by use or school access. In the change view, show improvement, deterioration and missing data using symbols as well as color. Click any result to inspect the exact address. Report replaced and demolished addresses separately.

**Pass** · Pin a shop and two apartment buildings, repair a connection and let 30 days elapse. Save halfway through. Compare to an untouched branch. Replacing the second building with another of the same type must not count as a recovery. Panning and zooming must never change the denominator.

### 21 · Find out what actually draws · M

Extend [the existing frontage survey](../Assets/Scripts/FrontageAudit.cs), [the model selector](../Assets/Scripts/Architecture/ModuleLots.cs) and [fleet selector](../Assets/Scripts/Transport/ImportedFleet.cs) with a diagnostic report. Record city, site or actor ID, intended use, eligibility, selected family, final family, requested and emitted parts, distance, rejected detail reasons and visible passes. Separate selected, assembled, submitted for drawing and visually confirmed. Count unique addresses and actors, not frames. Sample in a development build with logging disabled in normal play.

Run the same camera route at curb, roof and district height in Port Azure, a second generated city, original Paris, mapped Paris and Live Paris. Split residential results into houses, apartments, towers and mixed-use buildings. Split vehicle results into moving, parked, scheduled and responding. Record protected originals separately. Capture the busiest duplicate street and a street with no eligible imported models.

**Pass** · Every sampled fallback has an explanation. Review at least one real, suitable placement per family or list the missing fixture. The catalogue remains independently testable. Keep the player's chosen mix of originals and supplied models.

### 22 · Make the first street look inhabited · L

Use [street-following buildings](../Assets/Scripts/Architecture/FrontageBuildings.cs), [mixed-use architecture](../Assets/Scripts/Architecture/MixedUse.cs), [module fittings](../Assets/Scripts/Architecture/ModuleFittings.cs), [street materials](../Assets/Resources/StreetModel.shader) and [the compiler](../Tools/compile-models.py). Start with three adjacent buildings on the same curved street. Preserve their footprints, real entrances, loading access, floor plans and existing shop identity.

1. On a perimeter apartment, tile one clear wall with fitted bays and keep the wedge custom. On compatible mixed-use buildings keep the custom shop base and try a fitted upper residential bay. Reject stretched corners, blocked doors, party-wall windows and shafts. Keep the entire original when there is no clean fit.
2. Vary the actual roof silhouette, balcony depth, blinds, shop signs and planting using stable address seeds. Respect the working hours, glazing, roof equipment and room lighting already in the game. Carry the silhouette through distance changes. Use [the reference room data](../citystate-metropolis-full-package/tuned-values/WindowRooms.txt) for visual comparison.
3. Preserve the nine available vehicle paint masks through compilation. Pick a small paint palette by vehicle identity. Retain emergency markings, taxi colors, bus livery, glass and brake lamps. Keep the existing sports cars, EVs, bicycles and riders. Check body paint while driving, parked, at distance and after reload.

**Pass** · Capture the same corner at noon, rainy dusk and night, both ways down the street and from above. Compare near and far renders. No doubled windows, floating feet, signs across party walls, roofs cutting through plant or a car changing color after parking. If one change exceeds the performance budget, gate that detail separately.

## Azure 6 · Give decline and recovery consequences

### 23 · Make loss of viability gradual and explainable · L

The [reference lot states](../citystate-metropolis-full-package/decompiled-source/game/LotState.cs) distinguish seven causes. [Tidehaven](../Assets/Scripts/Simulation/Development.cs) already has distress, recovery, occupancy changes and a chance of losing a level after sustained failure. Preserve those protections. Add persistent causes in stages. Begin with low value relative to built intensity and prolonged weak demand. Distinguish a lost route from a severed road. Integrate flood exposure only after checking existing disruption and utilities for duplicate penalties.

Start by recording predicted cases with no consequences. Try a warning after one complete weak month and a review after three, then tune against control branches. Require persistent evidence and provide a recovery period. A proposed sequence is warning → reduced occupancy → mothballed floors → reuse or reopening. Keep active projects, protected properties, inherited map buildings and newly opened lots exempt where appropriate.

**Pass** · A brief flood or one weak month cannot erase a home. A disconnected place has an actionable reason. Reconnection clears that reason even if another persists. Check vacancies, households, debt and jobs for 120 days and again after a full year. No double charge or unaccounted resident loss.

### 24 · Let the player save a building · L

Extend [renovation](../Assets/Scripts/Renovation.cs), [project revisions](../Assets/Scripts/ProjectRevision.cs) and [housing accounts](../Assets/Scripts/Finance/HousingMarket.cs). Compare repair, partial reopening, an allowed conversion and waiting. Quote work, lost capacity, affected tenants, likely disruption and upkeep. Block any plan that cannot account for occupants or required access. Keep the original shell visible with closed blinds, vacant units and later scaffolding. Make occupied floors distinguishable at night.

**Pass** · Rescue a half-empty building without buying the street. Cancel costs nothing. A completed intervention reconciles cash, units, residents and jobs. Reopening reverses vacancy visuals without randomizing the address.

### 25 · Connect an employer to its workers and customers · M

[Reference 23–25](port-azure-next.html#hud-23) ties a business problem to a person and their current task. Join the existing [workforce](../Assets/Scripts/Simulation/Workforce.cs), [freight](../Assets/Scripts/Simulation/Freight.cs) and [household view](../Assets/Scripts/HouseholdView.cs). Click an empty shift, delayed consignment or commuting employee. Show the actual last trip, transfer, missing applicant or failed delivery. Distinguish a sampled trip from citywide averages. Link to the relevant line, training provider or loading bay. Respect household and employer changes after reload.

**Pass** · Give two stores identical zoning and different problems. Improving a bus route can change an observed commute while a blocked delivery bay stays blocked. A missing trip must show “No completed trip” instead of a zero-minute journey.

### 26 · Make civic sites legible from the curb · M–L

Use [civic entrances](../Assets/Scripts/Architecture/CivicFrontages.cs), [utility buildings](../Assets/Scripts/Architecture/Utilities.cs), [plant equipment](../Assets/Scripts/PlantEquipment.cs) and [collection routes](../Assets/Scripts/Transport/CollectionRoutes.cs). Keep hospital, police, school, gas, pump, depot and waste kits where the function fits. Build distinct original details for treatment tanks, non-gas electricity, fire appliances and bays. Repeat the entrance test on sloping and irregular frontages. Add visible queues or work cycles only when backed by an assignment or event. Separate a parked display vehicle from an active job.

**Pass** · Follow a pupil, a collection and a responding vehicle from the relevant gate. When capacity or staffing changes, the inspector and site activity agree. Counting an animation must never complete a service. A school forecourt stays clear at bus arrival.

## Azure 7 · Build a waterfront that works at street level

See the [waterfront guide](WATERFRONT.md) for controls, site limits, bus observations and live walking across editable cities.

### 27 · Build on safe sculpted ground · XL

Tidehaven extension. Use [terrain](../Assets/Scripts/EarthField.cs), [placement](../Assets/Scripts/PlacementPlan.cs) and the existing flood model. Permit a level building pad on previously edited land after checking grade, water depth, fill, retaining edges, foundation, utility and entrance access. Show a section through the road, doorstep and bank, plus the earthwork price. First support one flat pad on a terrace. Keep steep, submerged and protected sites unavailable. Avoid a citywide change to the water solver.

**Pass** · Level two neighboring pads, build on one, run a storm, drain the basin and inspect the walking route. The pad must neither create water nor redirect it through an occupied foundation without warning. Cancel, undo and reload restore quoted terrain, water and cost.

### 28 · Make one real merge and one exit · XL

Start with a one-way branch joining a through road at grade. [Reference junction classification](../citystate-metropolis-full-package/decompiled-source/game/RoadIntersectionLayout.cs) distinguishes ramps and tapers. Extend [lane connections](../Assets/Scripts/Transport/LaneConnections.cs), [junction geometry](../Assets/Scripts/Transport/JunctionGeometry.cs) and [right of way](../Assets/Scripts/Transport/RightOfWay.cs) in Tidehaven. Preview speed, yield point, lane continuity, taper, road footprint, refuge and lost frontage. Suppress pedestrian crossings and driveways on restricted sections. Render lane arrows, a marked separation area, edge barriers and the matching curb.

**Pass** · Test both directions with buses, freight, cars and an alternate bike route. Check peak queues, legal exits, missed turns and merge conflicts. Then try one bridge crossing. No invented at-grade connection below the deck. Defer stacked interchanges until this passes.

### 29 · Show where service fails during the peak · M–L

Add a time-of-day strip to [line accounts](../Assets/Scripts/LineCosts.cs) and [the timetable](../Assets/Scripts/Buses/Timetable.cs). Show actual gaps, measured delay, boardings, riders left behind and deployment constraints for a selected stop. Distinguish fleet requested, available, dispatched and observed. Add boarding markers and queue space to the street model. Preview a short-turn or peak-only service on existing stops before offering new infrastructure.

**Pass** · Follow the same passenger and stop through a missed connection. Adding a bus helps only when depot, route and demand allow it. Free passes and transfers reconcile against the existing fare ledger. Missing observations remain visibly unknown.

### 30 · Walk while the street moves · L

Tidehaven extension to the [paused walking tour](PORT-AZURE-EXPLORATION.md). Retain pause as the safe default. Add opt-in 1× in [WalkCamera](../Assets/Scripts/WalkCamera.cs). Recheck moving barriers, gates, approaching turns, active construction and wet crossings. Return to the last safe pavement if it floods. Add a street sound mix using existing local effects and vehicle activity. Riding, walking and looking at the street must never create a synthetic journey or alter passenger totals.

**Pass** · Walk past the shop at closing, watch a cyclist turn and a bus discharge riders, then watch the river path flood. Exit restores the prior map position and speed. Test muted audio, reduced motion, a paused save and a route with no safe return.

## Azure 8 · Make cities comparable and reusable

See [City reviews and local styles](CITY-REVIEWS.md) for the controls, eligibility rules and pack format.

### 31 · Review a completed year · M

Build an optional inline year card in [city reports](../Assets/Scripts/Goals.cs) from [closed accounts](../Assets/Scripts/MunicipalAccounts.cs). Show the three largest meaningful changes with units and event markers for budgets, service openings and road edits. Link to saved street comparisons. Show the next unmet star target. Keep an empty first year useful with the date of the first review. Never stop an active build gesture.

**Pass** · Across a year boundary, issue one dismissible item. Reload before and after. Totals match monthly records. Mark incomplete months and explain rate versus total. No forced animation or automatic camera move.

### 32 · Compare local saves fairly · M

Use [branch metadata](../Assets/Scripts/SaveBranches.cs) and a compact summary saved at month close. For compatible branches compare residents, annual GDP per resident, travel time, service gaps and quality of life at the same completed month. Identify the shared starting city, date, rules version and sample size. Show directional change alongside the ranking. Do not call the local score HDI. A real-world comparison would need a separately validated dataset and equivalent definitions.

**Pass** · Compare a control branch to the rescued block. Empty population, different calendars, incompatible rules and absent history show an explanation. Opening the table does not load or rewrite another city.

### 33 · Give graphics and loading clear feedback · S–M

Extend [settings](../Assets/Scripts/Hud.cs) and [performance reporting](../Assets/Scripts/PerformancePanel.cs) with independent controls for shadow reach, trees, façade distance, reflections and moving crowds. Show rolling frame time on a fixed street view, with revert and reset. Add a compact recent-city row and truthful loading stages for save validation, assets, transport and camera readiness. Keep the existing exit guard, local player, shortcut editor and accessibility options.

**Pass** · Compare two settings on the same route. A lower detail tier changes appearance only. Cancel restores prior quality. Verify large text at 720p and recovery from a missing optional style. Only show percentages where progress can be measured.

### 34 · Extend local styles and roll out by city type · L

Take the [data-only style loader](../Assets/Scripts/LocalStyles.cs) beyond palette choices. Use versioned references to installed building groups, compatible frontage materials, prop collections, road finishes and vehicle palettes. Add thumbnails, supported cities, missing dependencies, a block preview and a reset. Keep city identity and purchased finishes ahead of pack defaults. [The supplied modding notes](../citystate-metropolis-full-package/modding-docs/Docs/Content.md) cover additional categories. Executable plugins and a public marketplace sit outside this release.

**Pass** · Try one pack on Port Azure, then another generated city. Disable it, remove it and reload. The saved building identity, access, original fleet and cash stay intact. Check original, mapped and Live Paris with overrides disabled. Only opt in other compatible cities after inspection.

## 3D coverage and spending priorities

[Interactive model index](port-azure-next.html#models) · [Detailed slot inventory](metropolis-detail-audit.csv) · [Recorded selection](../Build/PortAzurePhase4/metropolis-player.log) · [Compiler](../Tools/compile-models.py)

| Evidence from the package and player | Decision |
| --- | --- |
| **39 building sets** comprise 17 residential, 10 commercial and industrial, and 12 civic or utility sets including the separately packed landfill. | Spend the first art pass on the combinations people see repeatedly. Separate a poor fit from an intentional original. The selector preserves mapped, regional-home and mixed-use paths and reserves about one in four ordinary eligible seeds for originals. |
| **13 vehicle sets** include two coach options. [Coach selection](../Assets/Scripts/Buses/BusView.cs) and [street selection](../Assets/Scripts/Transport/ImportedFleet.cs) take different paths. The archives contain nine vehicle color masks. | Test scheduled buses separately from ordinary traffic. Keep the preferred original taxis, performance cars, fire engines and rider rigs. There is no standalone bicycle or person contract in the five archives. |
| **56 props and 13 fences or paths** have catalogue checks. | Count actual placements by context. Try a school edge, a pocket park and an apartment courtyard before adding more generic decoration. Keep accessible paths and loading bays clear. |
| **2,069 mesh slots, 52 texture layers, 1,346 attachment records**. The detailed inventory includes distance variants, aliases and eight tiny near slots. | Avoid measuring quality by the slot count. Audit the actual parts emitted after shape, camera, door, visibility and clearance checks. |
| **349 sign, 331 roof, 318 balcony, 179 façade, 159 flora, 5 flower, 4 smoke and 1 lot-cell records**. The fittings path filters by geometry and distance. | Prioritize the first four families. Verify plant effects before connecting smoke anchors. Treat the isolated lot-cell entry as metadata until a test establishes its purpose. |
| The recorded home samples are **24/28** in Port Azure and **93/114** in original Paris, restricted to eligible standard homes. A separate view reports **177 camera candidates, 67 near kit assemblies, 71 measured blocks and 121 socket details across both passes**. | There is no measured citywide percentage here. Do not combine the camera and home denominators. A protected Paris block using zero generic shells is a successful result. |

## Release checks and boundaries

- **Planning dependency** · The [Phase 11 results](../Build/Phase11Tests.zEOexEnP/Results.md) already cover long rows, terraces, stamps and access tests. Coordinate diagonal strokes, wedge fitting, title review, per-home roof geometry, door routing and 120-day project forecasts with [Phase 12](PHASE-12.md). Azure 5 can use an existing curved block. Reuse one address history for the later project comparison.
- **Paris** · Preserve hand-built architecture, historic façades, landmarks, mapped footprints, stations, rail portals and regional identities. Keep Métro, RER, Transilien and TER distinct. Use the existing [rail checks](../Build/PortAzurePhase4/results.txt) as regression fixtures. Their recorded Paris sample has 60,283 mapped buildings, 24 sections, 302 calls and 308 TER departures. Sections are not a count of Métro lines. Verify the mapped and live modes separately and leave actual feeds untouched.
- **Rollout** · Start in Port Azure with optional visuals. HUD explanations can move to cities that supply the same facts. New decline rules require a compatible simulation and an explicit save migration. Keep missing data distinct from zero. City-specific buildings and player choices take priority over default kits.
- **Performance** · Compare the same camera, clock, weather, city, traffic seed and hardware before and after. Proposed gate for each of curb, roof and district views is three warm 300-frame runs with at most 10% regression in median run p95 frame time and no increasing memory trend after repeated trips. Record frame time, draw calls, memory and simulation throughput. The [daylight measurements](../Build/Daylight/DaylightResults.md) describe a separate Tokyo run. Establish fresh local baselines before using this gate.
- **Saves and testing** · Verify existing saves, missing history, save halfway through a case, undo, paused time, large text, motion off and city switching. Run the relevant editor, Survey, Decisions, Connections, Explore, Garden, Works, Planning, Metro and Metropolis suites on the single standard Mac build. Keep test saves isolated from player saves.

## Evidence and limits

I inventoried the local package, viewed all 44 HUD captures and four model sheets, searched the 349 game scripts and 120 tuning files by topic, and read the relevant economy, streets, zoning, rendering and content material alongside Tidehaven's current code, documentation and recorded scenes. The separate prototype, planning prompts, comparison guides and third-party libraries are context. I did not run the reference game or treat its proposed features as demonstrated behavior.

I rechecked the five archives against the installed mesh, paint and fitting banks and [recorded garden checks](../Build/PortAzurePhase4/garden-player.log) using the [project verifier](../Tools/check-city-models.py) with the Phase 4 log. The [Phase 4 results](../Build/PortAzurePhase4/results.txt) record 43 editor groups, 489 player checks and two rail suites. They establish a baseline for this plan. They do not validate future changes or every street in every city.

**First implementation milestone** · Open the saved curved block, pin two homes, distinguish a growth cap from actual decline, inspect the shop and find a service failure. Record the same three addresses after repair and reload. Take curb and rooftop captures with the model report. Leave the economic rules untouched until that test is reliable.
