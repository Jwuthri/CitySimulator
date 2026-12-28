# Tidehaven · The city at street level

**Integration plan for Fusion 0.20.4** · Design and engineering review · 28 December 2026

[Open the visual study](metropolis-field-guide.html)  ·  [44 HUD examples](metropolis-field-guide.html#hud)  ·  [121 model entries](metropolis-field-guide.html#models)  ·  [Try different lot sizes](metropolis-field-guide.html#lot)

## The decision

**Start with one street in Port Azure and one protected view in Paris.** In Port Azure, replace the scattered controls with one slim bottom bar. Give the street a believable apartment corner, a shop with a deep entrance, a small planted setback and a delivery vehicle. In Paris, show the same interface and light while preserving the street wall, landmarks and Métro. Review both at walking height, from above the roofs and from across the district.

The first playable test should take less than a minute of player effort. Read housing demand, choose an apartment, hover a lot, see its entrance and cost, place it and discover why it is waiting. Jump to the affected service from the explanation. Once occupied, open a resident’s floor and follow them to a train. The look, construction tools and simulation all have to work in that one sequence.

**Default art policy.** Give ordinary development a shared modular catalog. Put the supplied kits first in the mapping for every compatible generic category, subject to reuse permission. City-specific architecture and transit take priority at every zoom level. Existing procedural and CC0 models cover gaps. Use the package’s HUD behavior, module dimensions, material channels and frontage logic to guide original Tidehaven code.

**One important distinction about the exports.** All five ZIPs are here. Their internal `citystate-models/README-FIRST.md` describes the exports as references for study and Citystate mods and says to keep them out of another game. I found no separate permission for Tidehaven in the package. Keep the originals outside Unity and version control. For direct use, record permission covering the relevant meshes, maps, derivatives and intended distribution, including separately credited props. Then process those approved sets through the same catalog. Until then, build compatible pieces from our own or cleared art. The same implementation sequence works with either source.

### Where to start reading

- [What makes the reference look different](#1-what-changes-the-picture)
- [HUD layout, actions and simulation data](#2-one-bar-and-contextual-panels)
- [Which model goes where](#3-the-generic-catalog-and-city-exceptions)
- [Building assembly, materials and lighting](#4-how-a-building-is-assembled)
- [Road-following lots and saved cities](#6-lots-that-follow-the-street)
- [Delivery order, effort and release checks](#8-delivery-order)
- [Evidence and limits](#10-evidence-and-limits)

## 1. What changes the picture

| What I see | What I would change first | How to judge it |
|---|---|---|
| [Eastbank](images/eastbank.jpg) has repeated bright roof rims, blue glazing, very saturated water and several permanent HUD surfaces. [Helix City](../citystate-metropolis-full-package/citystate-hud/01-clean-hud.jpg) has quieter roofs, long shadows and a clear center. | Consolidate the HUD. Lower the strongest white and cyan accents on generic buildings. Build depth with roof lips, window reveals, shaded courtyards and a warm low sun. | At district scale the eye should follow the street and skyline. Hide the HUD with F2 to judge the city separately. |
| On the [Port Azure block](images/household.jpg), upper floors repeat a flat horizontal rhythm. The reference [kit sheet](../citystate-metropolis-full-package/model-pictures/building.png) shows projecting balconies, alternate corners, distinct bases and upper terminations. | Design a ground band, a repeating middle and an identifiable roofline. Give the corner its own bay. Vary materials and recesses by building, with related neighbors. | A grayscale street view should still distinguish an apartment, shop and office. A roof view should distinguish a school from a factory. |
| In [the reference street view](../citystate-metropolis-full-package/citystate-hud/10-zoning-in-city.jpg) the paving, boundaries, worn asphalt and access points explain the property line. | Spend detail first at the curb and the bottom two floors. Align a real door, unblocked walk, shopfront, curb cut, drain, low hedge and street furniture. | Follow a resident from the sidewalk into the correct door. Their route must clear props and parked cars. |
| [Mapped Paris](images/paris.jpg) already has a strong silhouette. Flattening it onto a square building kit would lose the feature we most want to keep. | Preserve surveyed walls, courtyard voids, limestone, zinc roofs and street-level rhythm. Apply the improved light response and restrained weathering. | The same silhouette and door positions survive zoom, time of day, save and reload. |

The most useful reference trick is that the **lot, the building and the HUD describe the same place**. A curb determines frontage. Frontage determines the door. The door is visible in the preview, the street scene and the trip. A design that looks convincing only in the catalog fails that test.

The older [repository comparison](../Citystate%20Metropolis/README.md) is useful for its images. Several gaps have since closed. The 0.20.4 baseline already has five road surfaces, a live lot shelf, density presets, allowed tiers, a site brush, rows, for-sale signs, issue pins, six tax groups and borrowing. Use those systems. Focus new work on how they fit together, architectural variation and curved frontages.

**Moving baseline.** The released [0.20.4 report](../FUSION-0204.md) identifies `be77e64`. During this review, newer local changes added Offices, nine demand groups, bike lanes and further transit work. Target the newer controls where available. The earlier public player images and the working source describe different stages. Keep a three-gauge fallback for the older build and bind tool IDs by meaning. In particular, the newer source gives Offices the old Curve number and routes curves through `CurveTool`.

## 2. One bar and contextual panels

[Study screens 01–05](metropolis-field-guide.html#hud/1) · [Roads and transit](metropolis-field-guide.html#hud/6) · [Buildings](metropolis-field-guide.html#hud/20) · [Alerts](metropolis-field-guide.html#hud/39)

The reference’s 124 units on a 2,160-unit canvas occupy about 5.7% of its height. Aim for **60–68 logical pixels at 1080p** in Tidehaven’s standard desktop layout. Keep the middle of the screen free when idle. At larger text settings or small windows, prioritize usable controls over that percentage.

| Position | At rest | On demand |
|---|---|---|
| Lower left | Map, pause, speed, four labeled arcs for Homes, Shops, Offices and Industry | Map opens the minimap, legend and layers. A dial opens exact demand and power/water use. Click an applicable use to start zoning. |
| Center | Population, city name, clock and date, treasury and signed monthly balance | Population opens people and statistics. City opens goals, projects and the city menu. Clock opens day length, street pace and Fast days. Money opens budget. A subtle line tracks the 30-day billing cycle. |
| Lower right | Inspect, Roads, Zone, Services, Transit, Parks, Demolish and More | Open one drawer above its category. Restore the last compatible tool. Keep public parking under Roads. More contains search, housing, camera controls, settings, help and saves. |
| Over the world | A selected outline or a clustered warning when applicable | One contextual card beside the selection. Flip sides or dock at an edge when space runs out. Drag to pin, then click another address to compare the same tab. |
| Exceptional states | A small Paused indicator, an occasional actionable headline, map attribution where applicable | Keep text steady while reading. Open a short event list with location, measured cause and a fix. No permanent second ticker or ornamental banner. |

### The interaction specification

1. **Rest → detail.** Hover or keyboard focus gives the exact figure and its scope after about 250 ms. A click opens a persistent drawer. Animate the open in about 220 ms and close in 140 ms using unscaled time. Respect reduced motion. A click works immediately, including while paused. Keep the current Inter fonts, deep ink, restrained brass focus and mint positive feedback. Use a sign, symbol or words with every status color.
2. **Build.** Keep the existing [lot shelf](../Assets/Scripts/Neighborhood.cs) and [model preview studio](../Assets/Scripts/ModelCards.cs). Put model thumbnails first, then Single / Row / Fill / Follow road, lot size and density. Expose floor range, building share, parking share and allowed tiers under Details. Show footprint, price, capacity range, actual parking spaces and days after sale as the ghost changes. The site brush and custom wing editor remain available. A cursor label gives either total cost or the first failed check.
3. **Inspect.** Summary answers “Who uses this building?” and “What is stopping the next change?” Facts groups land, utilities, costs, staff and travel. Architecture previews compatible material, trim, roof and bay variants. Keep household, roster, business, floor, design, upgrade and copy-settings actions reachable. Make cosmetic previews reversible. Floor, land, quality or parking changes go through the priced renovation path.
4. **People and transport.** A small resident card gives activity, destination, mode, next leg and arrival when known. Keep Follow, Home, Work and Household, then open the existing detailed views. Transit starts with a line table for buses, M, S and R. Preserve departure boards, express stops, broken routes, queues, seats, boarding, transfers and cabins. Show through-fares at network level until allocation across lines reconciles with the ledger.
5. **Map.** Carry over Natural plus the nine current overlays. Use ground tint for land and service coverage, lines for traffic with accident detail, and optional height bars only for a quantity with a unit. Selecting a layer temporarily suppresses clutter. Closing it restores the previous view, including a service investigation or housing overlay. Preserve map credits independently of the minimap.
6. **Recover.** Esc backs out of a draft, drawer, then selection before opening the city menu. A menu action never buys land. No world input through an opening, moving or closing panel. Preserve Space, Tab, 0–9, Shift+3 for Offices when available, R, B, V/U/Y, L, O, P/F/J, T/C/G, Ctrl+F, F1–F3, save and undo. U continues to open Metro. Test typing, right-click, trackpad zoom, tool switching and overlays together.

### Tie the explanations to real numbers

| Question | Data and action |
|---|---|
| Why is city demand high while my site waits? | Use the citywide 0–100 fields from [Development](../Assets/Scripts/Simulation/Development.cs). The newer [ZoneDemand](../Assets/Scripts/Simulation/ZoneDemand.cs) has three housing tiers and two markets each for shops, offices and industry. Preserve the nine groups and show yesterday’s change in points. Use [WaitingOn](../Assets/Scripts/Simulation/ProjectStatus.cs) for the local, tax-adjusted result. Label the two scopes and distinguish recent change from a forecast. |
| Why can’t this lot start? | Reuse `CheckPermit` in its current order. Road, power and water headroom, local demand of at least 8, then the two-day review. “Eligible” is distinct from “Starts today” because the daily development roll still applies. A full grid can serve residents yet lack room for a new site. |
| Why hasn’t it grown? | Expose the same checks used by `DensityLimit` and `Develop`. Show the cap, days at level, occupancy, demand, mood, connections and spare capacity. At level 2 the current age threshold is 90 days. Show the first unmet condition and the next useful action. Return a reason from shared logic so UI thresholds cannot drift. |
| Which building needs help? | Extend [ProblemPins](../Assets/Scripts/ProblemPins.cs) and [ProjectBoard](../Assets/Scripts/ProjectBoard.cs). The existing system prioritizes one issue per finished address and clusters on screen. Add a clickable target list, severity, location and suggested action. A power alert may preselect Power after a click, never place it or interrupt a drag. |
| Can I afford the fix? | Use the six actual [tax groups and debt controls](../Assets/Scripts/Budget.cs), plus operating cost and service funding. Separate built capacity from staffed supply. Keep office and shop taxes distinct on both branches. |

### Implement in the existing UI first

[Hud.cs](../Assets/Scripts/Hud.cs) uses IMGUI with fixed rectangles inside `Mayor.OnGUI`. The reference uses a different UI stack. A new layout can ship without a framework migration.

- Introduce one layout calculation shared by drawing, hit testing, tooltips and [diagnostic clicks](../Assets/Scripts/Diagnostics.cs). Replace assumptions about a permanent header, left shelf and bottom corners in pin placement, the map, search, the journey strip and mouse cost labels. The current 32-rectangle hit buffer must grow or register whole panel regions safely.
- Split drawer state, selection and overlay state from the active simulation tool. Route actions to existing `PickTool`, `Open`, `SetSpeed` and command paths. Keep the old layout available for comparison until the new one passes. Avoid per-frame texture creation and repeated layout allocations.
- Keep passive repaint on the last published snapshot. Preserve the midnight job barrier before an interactive read or edit. Cache headlines, problems and occupancy by simulation revision. Clickable pins need hit regions and an input pass because the current pin renderer only runs on repaint.
- Test at 1280 × 720, 1440 × 900, 1600 × 960, 1920 × 1080 and ultrawide, including increased text. Aim for 14–16 px body text at 1080p. Hide low-priority labels only behind named controls. Give the rail a compact overflow state before it collides.

## 3. The generic catalog and city exceptions

### What is actually in the package

I checked all five archives, all 121 contracts, every listed OBJ and the mesh and anchor names in all 39 GLBs. The archives total **1,573,873,547 bytes**. Integrity checks passed. The [model browser](metropolis-field-guide.html#models) shows per-item maps, geometry counts, missing distance versions and recommended uses.

| Archive | Contents | First use in the plan |
|---|---|---|
| 1 | 56 props, 13 fence/path segments, 13 vehicles, 1 landfill kit and shared maps | Bench, planter, lamp, short boundary, ordinary car and freight study. Reserve specialty vehicles until their jobs exist. |
| 2 | 11 residential kits across lower and upper price tiers | Contrasting lower-cost apartments, then premium mid-rises and towers. Match market context without altering who can live there. |
| 3 | 6 middle-tier residential kits | Pilot with `MC MidRise SetA`. It has 34 unique pieces, all 34 distance counterparts and 46 attachment points. |
| 4 | 4 retail, 3 office and 3 industrial kits | Start with `BR Any SetB`, `AO Any SetA` and `BI Any SetB`. Add heavier plant detail after profiling. |
| 5 | 11 service kits | School, university, hospital and gas plant first where their use matches. Keep custom clinics, utilities, parks and venues where no suitable counterpart exists. |

Across the building kits, **1,106 declared slots resolve to 1,058 distinct near pieces and 48 aliases**. There are 840 lower-detail pieces and 1,313 attachment points. All 26 kits with a distance version cover their unique slots. The other 13 need proxies. They comprise the three middle/upper house sets and ten service sets including the landfill. The bus lacks a distance body. Props and segments each have one OBJ. No pedestrian rig, rail system, ready-to-place road kit, complete game shader set or Tidehaven floor layouts are in these model archives.

The saved art is less complete than a screenshot suggests. The mid-rise GLB displays the pieces in a grid. Its `s0_I` node sits 42 m along the display axis. Its material references albedo and normal images, leaving the other channels to the renderer. None of the 39 GLBs has a separately named Door or Glass node. Preserve or create functional portals and window behavior explicitly.

### Selection order

Use one resolver for each requested part of a site. Give the shell, exterior details, street props and transport separate choices. A Paris building can keep its entire shell and receive a new bench.

1. **Reserve operational space.** Draw protected landmarks and authored venues through their dedicated builders. Protect station openings, tracks, portals, bridges, boarding markers and pedestrian access before allocating decoration. Respect mapped feature boundaries and holes.
2. **Honor an authored identity.** Map-specific architecture, overrides for a feature or district, and player-designed wing geometry take precedence. Apply compatible material or bay choices without replacing the underlying structure.
3. **Use generic kits where eligible.** Match use, design, floor count, footprint, region and tier. Prefer an approved matching pack. On mapped sites, generic infill may decorate actual edges or supply a compatible shell for a new player lot. Never replace a surveyed polygon with its bounding box. A passing profile cannot alter the simulation’s population, capacity or budget.
4. **Resolve gaps locally.** Close a short edge procedurally. If the entry or silhouette cannot be preserved, fall back to the existing whole building. Missing optional kit data must never make an address disappear or invalidate a save. Log the reason in the developer inspector.

| Place or use | Preserve | What can change |
|---|---|---|
| Original Paris, world 1 | Eiffel model, sight lines and `ParisBlock` housing | Generic non-signature buildings, appropriate street details and lighting |
| Mapped Paris, world 5 | OpenStreetMap rings, courts, stone bays, balconies, zinc mansards, monuments, mapped station access and S1 elevation profile | Modern infill where tagged compatible, storefront detail, roof wear, lanterns and planting |
| London, New York, San Francisco | London terraces and Westminster, New York brownstones and skyline, painted houses and Golden Gate | Generic offices, light industry and infill consistent with district scale |
| Tokyo, Barcelona, Dubai | Marunouchi station area and rail geometry, Eixample corners and courtyards, basilica, signature spire and regional silhouettes | Generic supporting buildings and props chosen with local material and climate profiles |
| Port Azure, New Haven, Delta Reach, Crossbay and Eastbank | Hand-authored special assets, transit, playable interiors and edited site geometry | Broadest catalog coverage. Use these maps to validate generic assets and stress-test density. |
| Occupied homes and businesses | Actual units, employee rosters, entrance, walkable footprint and floor heights | Houses for low rise, mid-rise and tower families where they fit. Shops designs 1/4 use retail. Use `Catalog.Office` before the art path remaps Offices to Shops. Preserve old Shops designs 2/5 as offices. Hotel and mixed use require their own base and entry rules. |
| Services and vehicles | Operational identity, stop and door positions, traffic envelope, decks, shifts and cabin | Use a compatible exterior. Hold police, recycling, landfill and school-bus visuals until matching services exist. A pump should not visually replace a tower. |

**Specific risk in the current code.** [LotPlans](../Assets/Scripts/Architecture/LotPlans.cs) can invoke `StreetExterior` for an ordinary finished home or shop when a street library is present, before [Housing](../Assets/Scripts/Architecture/Housing.cs) gets to choose `ParisBlock`. The coarse view and [floor survey](../Assets/Scripts/Floors/FloorSurvey.cs) can make different choices. Move regional selection ahead of the detail branch. Verify the same Paris address at both levels, including an approach from far away. `CustomModel` is also true for many ordinary multi-lot buildings. Let it determine the layout and resolve the outer finish separately.

**Métro.** Preserve [our entrance and platform geometry](../Assets/Scripts/Metro/MetroArt.cs), [mapped entrances](../Assets/Scripts/Walking/WalkRoutes.cs), [M-line view](../Assets/Scripts/Metro/MetroView.cs) and [S/R-line view](../Assets/Scripts/Rail/RailView.cs). The paths I traced share entrance art. I found a Paris-specific elevated alignment and tests, but no separate Paris-only train or entrance library in those paths. Give both systems a local style hook for any dedicated artwork. If a Paris ironwork entrance, enamel sign or local rolling stock needs authoring, fit it over those same geometry and movement constraints. Never infer routes or real schedules from appearance.

## 4. How a building is assembled

### Protect the three scales

[Try the scale example](metropolis-field-guide.html#lot) with a wider frontage. The distinctions below are why a wholesale mesh swap would fail.

| Space | What it controls | Proposed rule |
|---|---|---|
| 512 × 512 simulation cells of 16 m | Addresses, occupancy, utilities, roads, taxes and saves. Rectangular sites span up to 6 × 6 cells. | Keep the [address contract](../Assets/Scripts/Footprint.cs) and 8,192 m world. |
| A 16 × 16 editing grid **per site** | Up to six wings, painted additions, paving and parking. In [WingPlan](../Assets/Scripts/WingPlan.cs) the cell span is the lot dimension minus 2 m, divided by 16. | Fit to the existing metric outline. Cell width and depth vary independently with lot size and rotation. |
| 6 m reference modules | Exterior rhythm, corners, floor bands and roofs | Use as art dimensions. Never reinterpret simulation cells or painted cells as modules. |

**Worked test.** Choose Homes → Apartment, middle tier, Medium, 2 × 2, unrotated, without a custom edit. [LotRules](../Assets/Scripts/LotRules.cs) targets 50% building share and 20% parking, with 3–8 floors. Its two wings cover 8 × 13 and 3 × 8 editing cells. On a 32 m square each cell spans 1.875 m. The wings measure **15 × 24.375 m** and **5.625 × 15 m** before finish offsets. Eight full squares fit independently in the main wing and zero in the return. Give the return its own narrow treatment. A 6 m block there would protrude by 375 mm. Parking’s 51 painted cells are a layout allocation. Use `ParkingRows.Count` for actual spaces.

With the reviewed [catalog](../Assets/Scripts/Catalog.cs), the same example costs **$143** to zone and takes **12 construction days after sale**. At level 1 the 384 floor cells yield a capacity of **96 residents** after the planned-area cap. These are calculated test expectations. Actual occupancy and the date of sale depend on the simulation. Validate them against the current build before using them as fixed test values.

### One geometry decision, many consumers

Create a read-only **building description** per changed address, outside the simulation jobs. Give it the site polygon or wings, true floor elevations, frontage, local-to-world transform, working entrances and paths, parking exclusions, material choices, roof sections, attachment points and pick bounds. Use it for placement, preview, construction, completed buildings, lower-detail meshes, hit tests, selection, floor plans and path endpoints.

- **Source.** From [Architecture.Draw](../Assets/Scripts/Architecture/LotPlans.cs), [custom wings](../Assets/Scripts/Architecture/CustomWings.cs) or [mapped art](../Assets/Scripts/Mapped/MappedArt.cs), retain the existing plate and street orientation. Account for construction stage, painted cells and adjacent wings at different heights.
- **Top-down shape.** At each height change evaluate the four exposed sides of each full bay. One side uses a straight wall I. Two adjacent sides use corner L, two opposite sides use H, three use end U, none use interior O. Rotate to exposed sides. Skip internal walls and cap an exposed inner roof. A four-sided isolated piece needs a small complete model or bespoke closure. Do not erase an occupied wing because the reference would leave an isolated cell empty.
- **Residual edges.** Fit full bays only where projected balconies and setbacks also fit. For leftover lengths use thinner end panels, party walls, a purpose-made corner or the existing edge generator. Keep glass, doors and railings at human scale. On skewed or concave outlines, parameterize each actual façade segment and preserve the true roof polygon.
- **Height.** The supplied mid-rise rows commonly model two floors in 6 m. High residential rows can include four in 12 m, retail uses 5 m and schools use 3.5 m. Our designed nonindustrial wing uses 3.22 m per floor and industry 4.5 m. The existing [mixed-use](../Assets/Scripts/Architecture/MixedUse.cs) base is 4.45 m with 3.03 m upper spacing. Fit compatible bands to true floor lines. Use an intentional single-floor top for odd counts. When incompatible, use our wall treatment. Never add a phantom floor or compress an entry to match a texture.
- **Detail.** Select a coherent ground, middle and roof family once per address. Reserve the door and canopy first, then signs only on a public front, planters, a few balconies, vents and roof equipment. Re-evaluate roof exposure at a setback. Suppress through-wall fixtures and objects on circulation paths. Preserve the separate residential and retail doors on mixed sites.
- **Identity.** Start from `Grid.StyleSeed` plus a stable city/profile identifier and versioned style table. Independently seed wall, trim, roof and prop choices. Do not include camera distance, build phase, current job count or a live income change in the identity. Use curated neighboring palette groups and deterministic repetition limits. Cache by geometry, stage and style revision. Changing one site should not reshuffle a street.
- **Consumers.** Extend [ModelCards](../Assets/Scripts/ModelCards.cs), [PlacementPlan](../Assets/Scripts/PlacementPlan.cs), [LiveBuilding](../Assets/Scripts/LiveBuilding.cs), [HarborView](../Assets/Scripts/HarborView.cs) and [BuildingSelection](../Assets/Scripts/BuildingSelection.cs). Share bounds, silhouette and entrances. Test picking at a balcony, courtyard, corner, roof and through a gap. Keep the floor and walking systems authoritative when the picture disagrees.

## 5. Asset processing, lighting and performance

### Offline preparation for eligible art

1. **Inventory first.** Track source, creator, permitted contexts, family, units, orientation, local pivot, slot role, height, footprint, bounds, aliases, attachment types, texture dimensions and near/far geometry. Reject unknown permissions in the game pack. Keep the evidence catalog separate from runtime assets.
2. **Normalize once.** Read the GLB’s local block geometry and parent-relative attachments, or an individual OBJ plus contract. Discard display-grid translations. Contract bounds for blocks are in Blender coordinates. GLB and OBJ data may already have different axis conversions. Check a marked front face, upward normal, two joining edges, mirrored UV tangent, door and sample attachment against the contract before batch conversion. Do not import GLB and OBJ as two sets of models.
3. **Validate actual coverage.** Resolve aliases, flag missing shapes, rescale neither pivots nor physics to disguise errors, and validate seams across every rotation. Validate each attachment kind individually. A `LotCell` attachment even appears in `MC HighRise SetA`. Skip unsupported sockets with a visible report. Author missing lower-detail silhouettes for the 13 near-only kits. Rebuild functional door and glazing masks where needed.
4. **Repack materials.** Albedo carries color. Treat mask and tint as data, decode normals, and check tangent handedness. Building masks use R metallic, G ambient occlusion and A smoothness. Tints separate R accent, G roof and B wall. Vehicle B is clear coat, and prop B is detail. Preserve cutout alpha for fencing and plants. Props and paths depend on a shared 8192² albedo, 8192² normal and 4096² mask. The landfill’s material points to the shared albedo too. Handle missing vehicle paint or normal maps explicitly.
5. **Budget by visible area.** A single 8192² RGBA8 image takes 256 MiB before mipmaps or compression. Start with compressed, mipmapped 2K near pages and smaller district pages. Test higher detail only where a street comparison proves a gain. Preserve UV islands with padding and coverage-aware mipmaps. A 64² tint and a 2048² tint both occur in the archive. Read the actual header. Avoid loading every kit into every city.
6. **Keep runtime types separate.** [StreetModels](../Assets/Scripts/StreetModels.cs) has 37 numbered entries with hard-coded car, person and building ranges. [TransitModels](../Assets/Scripts/Transport/TransitModels.cs) also packs actor slots. Add a keyed kit catalog alongside these before considering unification. Transfer body, wheel pivots, paint and emissive channels to our animation system. Keep braking, steering, pickup, parking, signals and selection unchanged. A bus remains on the existing cabin/door path until alignment is proven.

### Visual direction by distance

| View | Give priority to | Simplify first under load |
|---|---|---|
| Sidewalk | Recessed windows, visible thickness at the door, shop sill, dark base course, individual railings, contact darkening, painted curb wear and addressable signs | Loose decorative clutter and distant reflections |
| Neighborhood | Legible corners, window cadence, podium steps, plant rooms, roof wear, patches of tree canopy and distinct civic buildings | Replace projecting trim with normal or masked details. Merge runs. Keep the entry and correct height. |
| Skyline | Roof silhouette, neighborhood material families, real landmarks, soft aerial perspective and long shadow direction | Collapse interior walls, props, small balconies and local lights into the existing coarse district path. Keep a shared pick envelope. |

**Daylight experiment.** Use one switchable look preset across [HarborView](../Assets/Scripts/HarborView.cs), [District](../Assets/Resources/District.shader), [mapped geometry](../Assets/Scripts/Mapped/Resources/AtlasGeometry.shader), [StreetModel](../Assets/Resources/StreetModel.shader) and [Finish](../Assets/Resources/Finish.shader). Start with sun elevation roughly 25–32° for the comparison, neutral stone, reduced cyan reflections, warmer sunlight, cooler open shade and small contact shadows. Use a fixed camera and exposure. Compare lighting only, geometry only, then both. Keep the live clock and current look selectable.

**Weathering.** Use the supplied tuning as relative guidance. Keep the base slightly darker, concentrate runoff below parapets and sills, collect dirt on flat roofs, and place isolated stains where cars park. Rotate and scale variation consistently per site. Keep city-specific roof finishes. Apply only subtle wear to occupied homes. Never equate household income with abandonment.

**At night.** The reference tuning peaks around 28% lit home windows at 20:30 and 60% lit shop windows early in the evening. Try separate smoothed curves for residential, work, retail and civic uses. Hash a stable threshold per window. Use building occupancy, opening hours and power to modulate the result. Keep individual interiors authoritative when open. Retain existing street-light and headlight batches. Use localized emissive spill at doors and stations, with no light object per window.

**Technical boundary.** Fusion uses Unity 6000.3.24f1 with the built-in pipeline and custom shaders. The reference notes describe modified HDRP, shared-buffer drawing, custom sky occlusion and reflections. The actual game shaders are absent. Begin with our own lighting and batching. A pipeline or color-space change would require a separate compatibility study. Preserve the packed vertex tags described in [street surfaces](../EASTBANK-SURFACES.md). New UV/tangent/material data belongs in explicit kit streams.

### Keep camera movement smooth

- Bake placements once per dirty chunk. Use shared meshes and material pages, grouping instances by piece, material and detail. Maintain a CPU fallback and the same bounds for both paths. A full GameObject per balcony or module would defeat the existing renderer.
- Start with the existing [street placement](../Assets/Scripts/StreetExteriors.cs) and [GPU drawing](../Assets/Scripts/GpuStreetModels.cs) approach. Measure distinct batches, shadow passes and upload cost. If many infrequent pieces make instancing slower, combine their static district representation. Keep detailed geometry near the camera. Only investigate a new batch renderer after profiling.
- Use projected size, hysteresis and a short transition for near and district representations. The reference uses 50 m hysteresis and a one-second fade. Treat those as comparison points. Test overhead and low-angle views separately, including the temporary double cost of a fade.
- Preserve [staged streaming](../Assets/Scripts/RegionStreaming.cs) and the roughly 4 MiB moving upload target documented in [0.19.5](../FUSION-0195.md). Keep the previous geometry and pick data until a complete matched replacement is ready. Include shadow and attachment extents in bounds. Prioritize the selected building and approaching districts.
- Profile the expensive cases separately. One gas-plant piece has **8,614 triangles** with no supplied far version. `BI Any SetC` totals 54,697 triangles across its unique near pieces. That total is not the cost of one placed factory. Count the actual placements and passes.

## 6. Lots that follow the street

**Implementation update** · [Curved Streets](CURVED-STREETS.md) records the playable version, save format 9, current limitations and verified captures. The following sections describe the original design and its milestones.

[Reference diagram](../citystate-metropolis-full-package/auto-zoning-diagram.svg) · [Corner example](../Citystate%20Metropolis/images/04-zoning/corner-lot-snaps-to-angle_06m48s.jpg) · [Diagonal row](../Citystate%20Metropolis/images/04-zoning/lots-on-diagonal-road_22m48s.jpg)

Keep Single, Row and Fill. Add **Follow road** deliberately. Today [PreviewRow](../Assets/Scripts/LotTools.cs) repeats equal rectangles along whichever grid axis dominates the drag, and `BuildRow` reconstructs each rectangle from its address. [LotFacing](../Assets/Scripts/HarborView.cs) chooses cardinal angles. No amount of mesh detail can make that pipeline follow a diagonal boundary by itself.

### A. Preview and safe grid placement

1. Generate two ordered frontage traces per eligible street segment. Follow the outside of the sidewalk. Use [our quadratic curve intervals](../Assets/Scripts/Transport/Curves.cs) and the same tangent and walk edge as [CurveMesh](../Assets/Scripts/Transport/CurveMesh.cs). Do not measure from lane markings. Skip water crossings, protected sections, inaccessible stubs and stations without usable clearance. Start with player-built streets.
2. Accumulate length separately along each offset edge and interpolate candidate points about every 6 m. Include junction endpoints and short residuals. Index nearby segments, updating affected neighbors after construction, replacement, demolition and undo. Keep sampling independent of the camera and of traffic routes.
3. Snap the pointer to a nearby free point on the chosen side. Grow along the ordered edge to the requested frontage. Share the endpoints of an occupied interval while excluding its interior. Use the reference’s 6 m grab, 3 m neighbor snap, 135° corner rule and eight-lot row limit as **initial preview parameters**. Tune against our road width and camera. Reject cross-street snaps.
4. Extend away from the road into the lot. Clip against occupied parcels, water, ridges, rights of way, actual curved-road reserves, protected landmarks, mapped ownership, portals and elevated rail. Try a shallower candidate when constrained. At a usable corner let the side street bound the return. Detect crossings, tight inside bends, slivers and inaccessible doors explicitly.
5. Fit complete legal current-grid sites inside the free area. Show **solid purchased rectangles** and any uncommitted suggestions as dashed lines. The first version can place valid stepped rows along a gentle bend. It cannot sell true wedges or silently rotate a building beyond its reserved site. Keep exact polygon ghosts in a clearly labeled preview until their full implementation.
6. Use one ordered candidate list for outline, entrances, accessible parking, per-site quote and commit. Resolve collisions between candidates before displaying totals. When the player accepts a shorter row, show its exact count and total first. Revalidate against the map revision and wallet on release. Apply one atomic edit and one undo, with no charge on failure. A remainder may become landscaping or be absorbed only if the actual valid footprint and quoted price change together.

### B. True curved frontage and irregular ownership

This is a second project with a saved-data boundary. The intake milestone is an L-shaped corner, a narrow inside curve and a diagonal row that keep failing the grid-fit test even though the road and access are valid.

- Introduce a sparse parcel record with stable address, road side and distance interval, ordered outer ring, optional holes, local frontage frame, portal, setbacks and design. Use fixed, documented precision. Keep a spatial lookup for broad tests and polygon intersection for the final check.
- **Do not give two lots the same primary tile.** Initially require one unique valid address per parcel and exclusive occupied cells for a conservative commit. A narrow row that genuinely shares 16 m cells needs a many-to-many spatial index, parcel-based queries and a safe address scheme before enabling it. Retain the rectangular path for every old city.
- Update the complete dependency chain together. Ownership, road reach, utilities, parking and walk barriers, frontage orientation, taxes, capacity based on usable area, placement, expansion, demolition, clicking, maps, floors, save/import and undo must agree. Define what happens when the parent street disappears. Preserve the site and mark lost access until reconnection or explicit demolition.
- Derive a straight architectural frame from the dominant front. Fit modular bays inside the buildable area after setbacks. Use angled closures, hedges and paving for residual wedges. Recompute open sides at setbacks. Do not bend each window around the road.
- Permit mapped-road infill only after the above passes with imported rings, several mapped buildings per cell and existing clear-first rules. Defer shared-cell compact plots until their economics and pathfinding survive round trips.

## 7. Save and compatibility policy

Keep layout, lighting, kit defaults and preview-only frontage out of saves. Use a pinned mapping revision so switching between a close and distant representation never changes identity. HUD preferences belong in local settings.

For explicit cosmetic edits, add a sparse versioned override keyed to the city and stable address or mapped feature identity. Store style ID, palette, roof and variation seed. Keep the selected ID when a pack is missing and show a compatible fallback. Invalidate stale overrides on demolition and restore them on undo. Do not store transient mesh indices, memory addresses or absolute paths.

[SnapshotNow](../Assets/Scripts/Persistence.cs) stores changes against the original region and omits unchanged mapped tiles. A separate override collection is necessary for a cosmetic change to such a building. The inspected `Snapshot` defaults to version 7. Reserve the next free version at implementation time, use explicit defaults and validate imports without overwriting the source. Give polygon parcels a separate migration and feature gate. Reject malformed ownership or geometry before touching a live city.

**Release invariant.** Load the same save with the generic pack enabled, disabled and missing. Addresses, households, routes, shift counts, budget, capacity and parking must match. A visual change to an existing building cannot create usable floor area.

## 8. Delivery order

These are planning estimates in **person-days**, assuming one experienced Unity engineer with technical-art support and an existing supply of usable art. They exclude permission lead time, producing replacements for all 39 styles and a renderer migration. Re-estimate after the pilot. The work can land beside the active simulation roadmap without renumbering releases.

| Order | Deliverable | Estimate | Decision to proceed |
|---|---|---:|---|
| 0 | Baseline captures, fixed saves, permission register, feature switches, two Paris protection tests | 1–2 | Same replay and camera can be repeated with each switch off. |
| 1 | Low bar, demand and utility drawer, remembered tools, inspector shell, map and alert navigation | 4–7 | A player can find a constraint, open the fix and return without losing selection. Shortcuts, panels and passive midnight still work. |
| 2 | Port Azure street and Paris comparison. One mid-rise, one shop, corner, return, three props, one vehicle, light preset and shared building description | 6–10 | Compare the same scene under four combinations of geometry and lighting. Accept the appearance only if entrances, previews and performance hold. |
| 3 | Full inspector and architecture controls, reusable kit processing, companion offices and industrial buildings, common city rules and LOD checks | 8–14 | Generic placement and protected exceptions pass in all map families. Missing packs fall back correctly. |
| 4 | Follow road preview with straight streets, gentle bends, junction tests, valid rectangular commitments and undo | 5–9 | The player can see what is purchased, which sites failed, the final cost and what remains unowned. |
| 5 | Wider catalog coverage, services, more props, vehicle variants, night polish and city-by-city review | 8–15 | Coverage and fallback reports are complete. Each region has a reviewed exception list. |
| 6 | Irregular parcel prototype, then a separate decision on production migration | 5–10 for the prototype | Prove stable identity, true area, access, editing, save round trip and affected-city performance before estimating the full migration. |

**First decision point after roughly 11–19 person-days.** Stop expanding the catalog long enough to compare the pilot. If the light-only version supplies most of the gain at district scale, prioritize material work and reserve new geometry for close views. If the skyline still repeats, improve massing and roofs before adding more decorative pieces. If the grid visibly breaks the street, bring step 4 ahead of catalog expansion.

### What I would put in the first change list

1. Record one Port Azure mixed street, one medium 2 × 2 test site in New Haven, original and mapped Paris, and dense Eastbank and Tokyo camera paths. Freeze the input save, view, weather/light hour, quality and random seeds. Keep all test writes in diagnostic saves.
2. Add independent switches for new HUD, light preset, generic architecture and frontage preview. Record the resolved model, source, style, fallback reason and geometry key for the selected lot. No new save fields.
3. Introduce shared HUD layout and action identifiers. Move demand and clock first, then navigation and construction. Test the quick path from a water constraint to the correct network and back.
4. Implement the regional guard and the metric fit test before adding detailed façades. Use original or cleared art to prove placement while evaluating the supplied references. Verify the same choice from the catalog through sidewalk, roof, interior and selection.
5. Review paired images with the controls off and on. Report measured frame changes, peak memory, resident path results, unsupported surfaces and still-visible seams. Decide which catalog families to expand.

## 9. How to know it works

| Test scene | Required result |
|---|---|
| New Haven, straight and curved street | Single, Row, Fill and brush retain behavior. The medium apartment matches its quote. Cancel costs nothing. Releasing a stale preview revalidates. Undo restores money and every occupied tile. |
| Port Azure, mixed-use corner | Two uses remain inspectable. A real pedestrian reaches the visible entrance. Floors align. A delivery path, an accessible sidewalk and the parking aisle remain clear. |
| Paris, both variants | Same landmark and façade identity near and far. Compare original `ParisBlock` and mapped mansard with adjacent generic infill. Check S1 elevated, ramp, portal, underground, sidewalk entrance, level change, rejected crossing, undo and reload. Check Metro boarding and a station over the evening light change. |
| London, San Francisco, New York, Barcelona, Tokyo, Dubai | Review one local silhouette and one generic intervention per map, along with the mapped selection outline, a courtyard or irregular lot, a reachable door and no overlap with a landmark. |
| Crossbay and dense cities | Follow a multi-leg rider. Preserve transfers, through-fare, wait, cycling, taxis, open interiors and boarding. Sweep rapidly into and out of a district and compare visible models with what is clickable. |
| Old and new saves | Load legacy, ordinary, mixed, painted and mapped sites with optional art present and absent. Compare integer counts and accounts before and after a simulated month. No visual choice changes the ledger. |

**Proposed performance gates.** Use three interleaved baseline and candidate runs at the same settings, warm-up, focus and resolution. Compare the median run’s 95th-percentile frame time per city. Start with a maximum 10% increase, zero new reproducible 100 ms stalls, no recurring idle HUD allocation attributable to the new controls and at most 256 MiB extra resident memory for the pilot. Track the worst run too. If a gate fails, inspect the scene by feature switch before cutting detail everywhere.

The [0.20.4 Mac report](../FUSION-0204.md) records 10.1 ms Eastbank and 18.6 ms Tokyo P95 over 600 windowed frames per city on an M5 Pro at 1600 × 960. A 10% allowance would mean about 11.1 and 20.5 ms **if those baselines repeat**. Rebaseline the actual candidate commit. The [earlier pacing report](../FUSION-0195.md) shows enough variation that one clean run is insufficient. Capture wall intervals, CPU and GPU timing where available, allocation, memory, draw and shadow counts, upload bytes and picking failures. Keep simulation, offscreen and windowed measurements separate.

**Existing verification routes for future implementation.** Run `bash Tools/mac.sh test`, build once with `bash Tools/mac.sh build`, then run the `smoke`, `maps`, `lots`, `wings`, `flow`, `crowd`, `camera`, `skyline` and `calendar` targets separately. Use the diagnostic player with `-havenQA` and one of `-metroQA`, `-streetModels` or `-phase2QA` per run. Check those tours’ own completion markers. Update the coordinate-driven tests when moving a control. Add a fixed-pose lighting replay because the existing skyline tour changes angle and distance between daylight and sunset.

### Longer-term systems

Once the presentation and parcel tests pass, use the new HUD to reveal more of our existing simulation. A useful next view would explain why a shop lost sales, link to its supplier and show the relevant bottleneck if the trip data exists. Another would distinguish nominal school places from classrooms actually staffed. Preserve the new office demand and bike-lane work. Add lane editing, waste, safety or response-time maps only with their own data, saved state, measured feedback and tests. Defer global ranks, music UI, terrain simulation and graphics-pipeline replacement from this work.

## 10. Evidence and limits

This is a plan based on file inspection, visual comparison and offline geometry calculations. It does not include a runtime import, a modified player, a new Unity test run or measured speedups. The existing captures span several HUD revisions. Current source takes precedence for available tools. The working copy changed during review, including transit and performance work. Recheck integration points against the implementation branch before editing.

| Question | Evidence in this workspace |
|---|---|
| How does the interface behave? | [HUD study](../citystate-metropolis-full-package/how-citystate-hud-works.html) and all 44 screenshots. [ToolManager](../citystate-metropolis-full-package/decompiled-source/game/ToolManager.cs) lines 383–448 handles last selections and utility choice. [MainInterface](../citystate-metropolis-full-package/decompiled-source/game/MainInterface.cs) lines 578–586 and 781–856 cover overload and demand. The stills alone cannot establish motion. |
| Where do frontage and corners come from? | [Zoning walkthrough](../citystate-metropolis-full-package/how-citystate-auto-zoning-works.md) and [collected code](../citystate-metropolis-full-package/auto-zoning-code.cs) lines 56, 453, 697, 1045 and 1432. [LotManager tuning](../citystate-metropolis-full-package/tuned-values/LotManager.txt) lines 2–6 gives cell, visibility and hierarchy dimensions. |
| Why are the buildings modular? | [Blender guide](../citystate-metropolis-full-package/modding-docs/Docs/Blender.md) lines 38–89, [content formats](../citystate-metropolis-full-package/modding-docs/Docs/Content.md) and [LotBuilding](../citystate-metropolis-full-package/decompiled-source/game/LotBuilding.cs) lines 1758–1808. [Record builder](../citystate-metropolis-full-package/decompiled-source/game/VPIGBuildingRecordBuilder.cs) lines 7–72 shows separate transforms, detail pairs, bounds and optional extras. |
| What is measured art coverage? | [Five local ZIPs](../citystate-metropolis-full-package/citystate-models-zips/) and [catalog measurements](metropolis-field-guide.html#models). Integrity, file names, masks, dimensions, attachment counts and OBJ triangle counts were checked offline. GLB inspection covered metadata and node structure. No game binaries were run. |
| Why focus on light and surface response? | [Technical reference](../citystate-metropolis-full-package/how-citystate-metropolis-works.md) §§12, 16 and 18, [building settings](../citystate-metropolis-full-package/tuned-values/VPIGBuildingManager.txt) lines 3–35, [shadow settings](../citystate-metropolis-full-package/tuned-values/SunShadows.txt) and [window curve driver](../citystate-metropolis-full-package/decompiled-source/game/VPIGBuildingManager.cs) lines 731–742. Exact shader output remains unknown. |
| Why keep the resident simulation? | [The supplied design notes](../citystate-metropolis-full-package/my-city-builder-plan.md) §4.9 emphasize explaining causes and trips. [On the Way](../citystate-metropolis-full-package/OnTheWay/START-HERE.md) is a separate prototype. Fusion already owns household, service and journey data. The [comparison study](../citystate-metropolis-full-package/simcity-vs-citystate-metropolis.md) informs the explanation style. |
| What protects current art and gameplay? | [Street catalog](../STREET-MODELS.md), [map import](../Tools/Maps/README.md), [architecture](../Assets/Scripts/Architecture/Architecture.cs), [regional art](../Assets/Scripts/Architecture/Regional.cs), [metro regression](../Assets/Scripts/Metro/MetroFlight.cs) and [existing player tests](../Tools/mac.sh). |

The package links above are local study references. Its folder is ignored by Git. The plan remains readable without it, while the field guide expects the supplied folder beside `docs` for the reference imagery.
