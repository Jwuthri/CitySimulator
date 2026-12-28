# Tidehaven · The city at street level

**Integration plan for Fusion 0.20.4** · Design and engineering review · 28 December 2026

[Open the visual study](metropolis-field-guide.html)  ·  [44 HUD examples](metropolis-field-guide.html#hud)  ·  [121 model entries](metropolis-field-guide.html#models)  ·  [Try different lot sizes](metropolis-field-guide.html#lot)

## The decision

**Start with one street in Port Azure and one protected view in Paris.** In Port Azure, replace the scattered controls with one slim bottom bar. Give the street a believable apartment corner, a shop with a deep entrance, a small planted setback and a delivery vehicle. In Paris, show the same interface and light while preserving the street wall, landmarks and Métro. Review both at walking height, from above the roofs and from across the district.

The first playable test should take less than a minute of player effort. Read housing demand, choose an apartment, hover a lot, see its entrance and cost, place it and discover why it is waiting. Jump to the affected service from the explanation. Once occupied, open a resident’s floor and follow them to a train. The look, construction tools and simulation all have to work in that one sequence.

**Default art policy.** Give ordinary development a shared modular catalog. Put the supplied kits first in the mapping for every compatible generic category, subject to reuse permission. City-specific architecture and transit take priority at every zoom level. Existing procedural and CC0 models cover gaps. Use the package’s HUD behavior, module dimensions, material channels and frontage logic to guide original Tidehaven code.

**One important distinction about the exports.** All five ZIPs are here. Their internal `citystate-models/README-FIRST.md` describes the exports as references for study and Citystate mods and says to keep them out of another game. I found no separate permission for Tidehaven in the package. Keep the originals outside Unity and version control. For direct use, record permission covering the relevant meshes, maps, derivatives and intended distribution, including separately credited props. Then process those approved sets through the same catalog. Until then, build compatible pieces from our own or cleared art. This affects the asset source, not the order of work.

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

The older [repository comparison](../Citystate%20Metropolis/README.md) is useful for its images. Several gaps have since closed. Fusion already has five road surfaces, a live lot shelf, density presets, allowed tiers, a site brush, rows, for-sale signs, issue pins, six tax groups and borrowing. Use those systems. Focus new work on how they fit together, architectural variation and curved frontages.

## 2. One bar and contextual panels

[Study screens 01–05](metropolis-field-guide.html#hud/1) · [Roads and transit](metropolis-field-guide.html#hud/6) · [Buildings](metropolis-field-guide.html#hud/20) · [Alerts](metropolis-field-guide.html#hud/39)

The reference’s 124 units on a 2,160-unit canvas occupy about 5.7% of its height. Aim for **60–68 logical pixels at 1080p** in Tidehaven’s standard desktop layout. Keep the middle of the screen free when idle. At larger text settings or small windows, prioritize usable controls over that percentage.

| Position | At rest | On demand |
|---|---|---|
| Lower left | Map, pause, speed, three small labeled arcs for Homes, Commerce and Industry | Map opens the minimap, legend and layers. A dial opens exact demand and power/water use. Click an applicable use to start zoning. |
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
6. **Recover.** Esc backs out of a draft, drawer, then selection before opening the city menu. A menu action never buys land. No world input through an opening, moving or closing panel. Preserve Space, Tab, 0–9, R, B, V/U/Y, L, O, P/F/J, T/C/G, Ctrl+F, F1–F3, save and undo. U continues to open Metro. Test typing, right-click, trackpad zoom, tool switching and overlays together.

### Tie the explanations to real numbers

| Question | Data and action |
|---|---|
| Why is city demand high while my site waits? | Use the three 0–100 city demand fields from [Development](../Assets/Scripts/Simulation/Development.cs) for the rail. In the lot card use the local network and applicable tax from [WaitingOn](../Assets/Scripts/Simulation/ProjectStatus.cs). Mark both scopes. Do not draw negative demand or a forecast that the simulation never produced. |
| Why can’t this lot start? | Reuse `CheckPermit` in its current order. Road, power and water headroom, local demand of at least 8, then the two-day review. “Eligible” is distinct from “Starts today” because the daily development roll still applies. A full grid can serve residents yet lack room for a new site. |
| Why hasn’t it grown? | Expose the same checks used by `DensityLimit` and `Develop`. Show the cap, days at level, occupancy, demand, mood, connections and spare capacity. At level 2 the current age threshold is 90 days. Show the first unmet condition and the next useful action. Return a reason from shared logic so UI thresholds cannot drift. |
| Which building needs help? | Extend [ProblemPins](../Assets/Scripts/ProblemPins.cs) and [ProjectBoard](../Assets/Scripts/ProjectBoard.cs). The existing system prioritizes one issue per finished address and clusters on screen. Add a clickable target list, severity, location and suggested action. A power alert may preselect Power after a click, never place it or interrupt a drag. |
| Can I afford the fix? | Use the six actual [tax groups and debt controls](../Assets/Scripts/Budget.cs), plus operating cost and service funding. Separate built capacity from staffed supply. Keep office and shop taxes distinct while their city demand is combined. |

### Implement in the existing UI first

[Hud.cs](../Assets/Scripts/Hud.cs) uses IMGUI with fixed rectangles inside `Mayor.OnGUI`. The reference uses a different UI stack. A new layout can ship without a framework migration.

- Introduce one layout calculation shared by drawing, hit testing, tooltips and [diagnostic clicks](../Assets/Scripts/Diagnostics.cs). Replace assumptions about a permanent header, left shelf and bottom corners in pin placement, the map, search, the journey strip and mouse cost labels. The current 32-rectangle hit buffer must grow or register whole panel regions safely.
- Split drawer state, selection and overlay state from the active simulation tool. Route actions to existing `PickTool`, `Open`, `SetSpeed` and command paths. Keep the old layout available for comparison until the new one passes. Avoid per-frame texture creation and repeated layout allocations.
- Keep passive repaint on the last published snapshot. Preserve the midnight job barrier before an interactive read or edit. Cache headlines, problems and occupancy by simulation revision. Clickable pins need hit regions and an input pass because the current pin renderer only runs on repaint.
- Test at 1280 × 720, 1440 × 900, 1600 × 960, 1920 × 1080 and ultrawide, including increased text. Aim for 14–16 px body text at 1080p. Hide low-priority labels only behind named controls. Give the rail a compact overflow state before it collides.

