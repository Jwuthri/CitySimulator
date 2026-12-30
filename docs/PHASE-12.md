# Tidehaven · Phase 12 build order

**Build a triangular neighborhood and follow it through its first 120 days.** Draw a diagonal street across a bend, keep one occupied property, fit terraces and shops around it, then place a school. Use the same neighborhood to compare the proposal, occupied buildings and city accounts.

## Evidence and scope

I reviewed the [README](../Citystate%20Metropolis/README.md), all 100 supplied reference images and 14 standard-size Phase 11 captures as contact sheets, both [Phase 11 player logs and results](../Build/Phase11Tests.zEOexEnP/Results.md), and the current C# working tree. This was a source and visual review. No new player run was made. The reference is one early build. The proposed dimensions and tests below are Tidehaven design choices.

- **Already working.** The README's original gap table predates four-zone planning, nine tax groups, street-following parcels, free shapes, staged construction and staffed services. Phase 11 recorded 24 titles on clear frontage, 15 on a bend, a paid garage visit and four occupied properties at day 120. Keep these as regression checks.
- **Visible differences.** Compare the [diagonal block](../Citystate%20Metropolis/images/04-zoning/lots-on-diagonal-road_22m48s.jpg) with [our bend](../Build/Phase11Tests.zEOexEnP/1600-Eleven63Bend.png). The reference combines different street directions and back-to-back lots in a single block. Our test demonstrates one successful frontage. The [reference terraces](../Citystate%20Metropolis/images/05-growth/row-houses-built-next-to-signs_27m36s.jpg) also have more distinct entrances, yards and rooflines than [our shared terrace](../Build/Phase11Tests.zEOexEnP/1600-Eleven65.png).
- **Evidence limits.** The supplied images establish appearance and visible controls. They cannot establish how sales are priced, who uses a particular door or how dispatch is routed. The proposals for those systems extend Tidehaven's own mechanics.

## 71 · Draw a straight diagonal road in one drag · L

[Road guides](../Citystate%20Metropolis/images/03-roads/drawing-with-guides_11m30s.jpg) · [Diagonal frontage](../Citystate%20Metropolis/images/04-zoning/lots-on-diagonal-road_22m48s.jpg)

[Mayor.cs](../Assets/Scripts/Mayor.cs) walks one axis and then the other for ordinary road strokes. Shift swaps their order. [Planning.cs](../Assets/Scripts/Planning.cs) and [Curves.cs](../Assets/Scripts/Transport/Curves.cs) already support a continuous centerline with three distinct points. Reuse that tracing and clearance logic for a two-endpoint straight segment. Handle midpoints between grid cells without bending the road. Keep the existing right-angle gesture available. Show bearing, length, cost, upkeep and snap target.

**Pass** — Draw shallow, 45° and steep streets in both directions, including an odd cell span. Cross a conventional road and join a 6 m path. Check the rendered edges, legal turns, walking, lots on both sides, upgrade, undo and reload. If an intersection cannot be built, mark the obstruction before charging.

## 72 · Fit the land between two street fronts · L–XL

[Back-to-back infill](../Citystate%20Metropolis/images/04-zoning/infill-back-to-back_14m18s.jpg) · [Angled corner](../Citystate%20Metropolis/images/04-zoning/corner-lot-snaps-to-angle_06m48s.jpg)

[RowReview.cs](../Assets/Scripts/RowReview.cs) draws bend gaps but only the straight labels invoke FitGap. [StreetEdits.cs](../Assets/Scripts/StreetEdits.cs) spreads space over two adjoining rectangles. Use the actual rear boundaries, right of way and neighboring titles to compute the available polygon. Let the player click a wedge to try a tapered lot, move several unlocked boundaries or retain open space. Show the first failed fit. Reuse [BoundaryGuide.cs](../Assets/Scripts/BoundaryGuide.cs) and [ParcelDivision.cs](../Assets/Scripts/ParcelDivision.cs).

**Pass** — Fill both sides of a triangular block beside an occupied corner. Repeat from the opposite end, around a bend and across a width change. Confirm usable area, door and bay routes, tree counts, no overlap, no change to locked sites, exact undo and reload. Exercise Continue beyond 24 titles.

## 73 · Make the whole proposal readable at street scale · M

[Reference plan](../Citystate%20Metropolis/images/04-zoning/multiple-lots-preview_06m18s.jpg) · [Our review](../Build/Phase11Tests.zEOexEnP/1600-Eleven69.png)

The current review suppresses nearby number badges and cycles past incompatible forms. Demand, capacity and utilities compete for two small text lines. Keep the selected footprint clear of the panel. Give the row a compact summary of price, titles and likely starts. Add a keyed legend with symbols, clickable groups for crowded plots and a labeled reason for each unavailable shape. Show the change in cost and capacity before accepting a repair. Keep immediate purchase and manual camera control.

**Pass** — At 1280 × 720 with larger text, locate every blocked title in a 24-lot row using the map. Repair one, restore a skipped lot, cancel without spending and repeat via quick purchase. No click passes through to construction.

## 74 · Make floor area, capacity and permits agree · L

[Building controls](../Citystate%20Metropolis/images/04-zoning/zoning-panel_05m36s.jpg) · [Our four forms](../Build/Phase11Tests.zEOexEnP/1600-Eleven66.png)

[ZoneSurvey.cs](../Assets/Scripts/ZoneSurvey.cs) and row review estimate shaped floor area from the clipped shell multiplied by the tallest floor count. [Catalog.cs](../Assets/Scripts/Catalog.cs) derives capacity from wing units and the fitted rectangle. [StreetEdits.cs](../Assets/Scripts/StreetEdits.cs) changes the shell without rebuilding those units. Measure the discrepancy first. Derive a shared, cached usable-area value for planning and [opening demand](../Assets/Scripts/Simulation/OpeningMarket.cs), with documented allowances for courtyards, parking and mixed uses. Preserve occupied capacity in old saves.

**Pass** — Hold street, lot and floors constant. Compare bar, L and courtyard proposals, then a taper and unequal wings. Explain differences in usable space, homes, jobs and permit need. Check the inspector after construction and growth. A cosmetic change leaves capacity and residents unchanged.

## 75 · Fit roofs and entrances to individual homes · M–L

[Reference houses](../Citystate%20Metropolis/images/05-growth/sign-and-first-houses_08m36s.jpg) · [Our completed block](../Build/Phase11Tests.zEOexEnP/1600-Eleven66Built.png)

Shaped lots currently skip the hip option. Start with pitched and stepped roofs on simple narrow footprints, then handle L returns and shallow bends. Derive roof edges from [BlockEnvelope.cs](../Assets/Scripts/Architecture/BlockEnvelope.cs). Preserve the existing flat, solar and planted treatments in [FrontageBuildings.cs](../Assets/Scripts/Architecture/FrontageBuildings.cs). Keep gutters, party walls, fences, thresholds and equipment inside the title. Use an explicit fallback for unsupported geometry.

**Pass** — Capture the same 8 m and 10 m terrace, tapered shop and courtyard from street and aerial cameras during preview, construction, completion and reload. Check seams, floating equipment, doors, shadows and frame time.

## 76 · Reuse landscaping on schools and irregular sites · M

[Generated school](../Citystate%20Metropolis/images/07-services/school-lot-generated_44m54s.jpg) · [Painted school](../Citystate%20Metropolis/images/07-services/school-lot-trees-painted_45m00s.jpg) · [Finished school](../Citystate%20Metropolis/images/07-services/school-built_45m30s.jpg)

Private yard stamps require a generated block envelope. Schools already support site painting. Extend the saved stamp through [SitePainter.cs](../Assets/Scripts/SitePainter.cs) and [SiteGrid.cs](../Assets/Scripts/SiteGrid.cs) to civic and hand-drawn sites. Align to the entrance, preview a mirror, mark conflicts and show retained plant counts. Keep existing manual edits intact unless the player explicitly replaces them.

**Pass** — Copy a planted school onto a smaller angled site. Preserve the gate, accessible bays, staff limit and service capacity. Compare species, score, cost and shadows after reload. Reject a blocked drive and verify undo.

## 77 · Connect front doors to households and emergency routes · L

[Resident links](../Citystate%20Metropolis/images/14-citizens/jump-to-home-or-work_40m06s.jpg) · [Our shop access](../Build/Phase11Tests.zEOexEnP/1600-Eleven68.png)

[Guides.cs](../Assets/Scripts/Guides.cs) tries a second threshold for odd resident IDs on eligible nonmotor trips. Give households a stable entrance assignment on a shared title. Let a door select its occupants while retaining one land sale. Use those thresholds for walking and service approaches. [RowReview.cs](../Assets/Scripts/RowReview.cs) estimates fire access from a vehicle network and staffed station range. Distinguish that estimate from an observed response. Reuse [Healthcare.cs](../Assets/Scripts/Simulation/Healthcare.cs) for an actual emergency trip.

**Pass** — Follow two households from different doors and back through a reload. Call for help on the pedestrian side, show the vehicle stop and final walk, close the access street and repeat. Verify no through cars, duplicate fees or duplicate land sales.

## 78 · Compare the original forecast with actual development · M–L

[Waiting lots](../Citystate%20Metropolis/images/05-growth/lots-for-sale_08m30s.jpg) · [Our day 120 report](../Build/Phase11Tests.zEOexEnP/1600-Eleven70.png)

[BlockSales.cs](../Assets/Scripts/BlockSales.cs) retains opening capacity and aggregate snapshots. The original per-title permit reasons and likely starts are lost. Save those predictions at purchase, link every waiting title to [ProjectBoard.cs](../Assets/Scripts/ProjectBoard.cs), and compare before and after a proposed repair. Separate recorded transactions from the residual in the cash breakdown. Keep the existing recovery rule during the comparison.

**Pass** — Run two identical low-demand blocks for 120 days. Leave one untouched. Restore utilities and reduce or split a stalled proposal in the other. Compare predictions, sign changes, sale dates, occupancy and cash at days 30, 90 and 120. Reload mid-month, rezone on the same day and undo a sale without duplicating receipts.

## Delivery and scope

Build in order with the shared Mac player. Use the same camera positions and save at 1600 × 960 and 1280 × 720 with larger text. Include real HUD interactions alongside simulation fixtures. Preserve existing saves, quick placement and Tidehaven's own visuals. Keep reference images outside the player.

Country rankings, inflation, reserve returns and buildable slopes remain separate projects. The first three need comparable data or economic assumptions. Slopes would change the street and foundation geometry being tested here.
