# Tidehaven · Phase 9 build order

**Start with 47.** Give the player one difficult block to build. A short street widens, turns past an existing property and ends beside a school. A player should be able to fit the row, fix one awkward address, see what will actually be built and check how the school copes after people move in.

I compared the [reference notes](../Citystate%20Metropolis/README.md) and 100 supplied screenshots with the current working tree, [Phase 8 results](../Build/Phase8Tests.xv1wU4rS/Results.md) and its 14 standard-size captures. This is a source and visual review. The reference covers one early build. The implementation choices and pass criteria below are proposals. Suspected defects still need reproduction.

## 47 · Keep dimensions and snaps consistent across street widths · M

[Road cross-section](../Citystate%20Metropolis/images/03-roads/road-panel-24m-one-way_04m24s.jpg) · [Drawing guides](../Citystate%20Metropolis/images/03-roads/drawing-with-guides_11m30s.jpg) · [Tidehaven snap](../Build/Phase8Tests.xv1wU4rS/1600-Eight40.png)

The working tree already supports 12, 16 and 20 m corridors. [StreetFrontLots.cs](../Assets/Scripts/StreetFrontLots.cs) uses half the road width for strips, but the single-lot neighbor check still compares both offsets to 8 m. In [StreetParcels.cs](../Assets/Scripts/StreetParcels.cs), a curved span can be clamped at the end and the depth loop can shrink before the fixed-size check. Reproduce both cases first. Share the surveyed curb calculation with [BoundaryGuide.cs](../Assets/Scripts/BoundaryGuide.cs). For fixed orders show requested and available dimensions and the limiting edge.

**Pass** — Place a fixed 21 × 29 m lot beside a neighbor on each width. Repeat on both sides of a bend and with 19 m remaining. Measure curved frontage along the curb. Reject a short order without charging. Verify the same boundaries after undo and reload.

## 48 · Carry a row through a bend and fit the last property · L

[Diagonal lots](../Citystate%20Metropolis/images/04-zoning/lots-on-diagonal-road_22m48s.jpg) · [Infill](../Citystate%20Metropolis/images/04-zoning/infill-back-to-back_14m18s.jpg) · [Phase 8 corner](../Build/Phase8Tests.xv1wU4rS/1600-Eight41.png)

The straight strip stops at a width change. Its end-lot fitter runs on the last automatic rectangle. The bend uses a separate slice search. Phase 8 bought three titles beside one angled neighbor. Extend Follow across compatible straight and curved sections, keeping one list of proposed titles. Try sharing a narrow leftover strip between the last two adjustable properties. Preserve the first door and all fixed dimensions. Highlight unused land and its rejection reason. Stop at ambiguous forks.

**Pass** — Drag in both directions across a straight-to-bend join, a width transition, an acute corner and a rear obstruction. Compare usable frontage and leftover area. Check doors, setbacks, roofs, parking, cost and title ownership. Buy and undo the entire row once.

## 49 · Let the player correct one lot before buying the row · L

[Multi-lot preview](../Citystate%20Metropolis/images/04-zoning/multiple-lots-preview_06m18s.jpg) · [Narrow yards](../Citystate%20Metropolis/images/04-zoning/narrow-lots-with-backyards_32m12s.jpg)

[ZoneSurvey.cs](../Assets/Scripts/ZoneSurvey.cs) evaluates individual sites. [NeighborhoodCodes.cs](../Assets/Scripts/NeighborhoodCodes.cs) presents block totals. The Phase 8 preview shows six usable bays out of ten, with no obvious way to tell which property needs help. Add an optional hold on the preview before purchase. Click a property to see its permit, entrance, parking, floor area and price. Move a shared boundary, skip one site or reset the proposal. Reuse [ParcelDivision.cs](../Assets/Scripts/ParcelDivision.cs) for boundary checks. Recalculate the whole demand reservation in order before confirmation.

**Pass** — Start with a three-lot row where one address misses its parking minimum. Fix the seam and verify the highlighted address, price, available demand and final bill. Cancel leaves the city untouched. Keep quick placement available.

## 50 · Keep the angled building when painting its surroundings · L

[Generated school](../Citystate%20Metropolis/images/07-services/school-lot-generated_44m54s.jpg) · [Painted plan](../Citystate%20Metropolis/images/07-services/school-lot-trees-painted_45m00s.jpg) · [Finished school](../Citystate%20Metropolis/images/07-services/school-built_45m30s.jpg)

[BlockEnvelope.cs](../Assets/Scripts/Architecture/BlockEnvelope.cs) excludes painted parcels from generated envelopes. [PaintedParcel.cs](../Assets/Scripts/PaintedParcel.cs) masks a 16 × 16 grid to the outline. Phase 7 can retain an existing shell during repair. Extend that protection to **new zoned lots** opened in the brush from item 49. Keep generated walls, entrances and roof edges fixed for planting and surface work. Make changing the footprint an explicit action with a replacement preview. Keep existing hand-designed wings authoritative.

**Pass** — Paint a tapered courtyard and a curved row, cancel, repaint and buy. Compare the preview with finished walls, roof, entrance, trees and drive at both zoom levels. Split a planted bend and a concave unsold site. Verify each surviving plant belongs to one child and undo restores the original.

## 51 · Preview a coordinated street of façades and roofs · M–L

[Zoning controls](../Citystate%20Metropolis/images/04-zoning/zoning-panel_05m36s.jpg) · [Floor styles](../Citystate%20Metropolis/images/06-buildings/panel-3-style-editor_20m12s.jpg) · [Downtown rows](../Citystate%20Metropolis/images/17-final-city/downtown-and-rows_58m36s.jpg)

[BuildingStyle.cs](../Assets/Scripts/Architecture/BuildingStyle.cs) already has roofs and façades. Zone presets retain copied finishes and floor bands. Expose those choices directly on a proposed row without requiring an existing example building. Show three adjacent proposals in the existing 3D study. Offer one palette with repeatable variation and per-address overrides. Mark any unsupported roof or façade before purchase.

**Pass** — Compare a narrow terrace, a mixed-use corner and an angled apartment. Confirm roof coverage, ground-floor openings, upper bands and colors at street level and from above. A saved code reproduces the choice after reload. Changing a finish alone leaves cost, occupancy and geometry unchanged unless explicitly quoted.

## 52 · Diagnose the selected bay and verify a parking repair · M

[Shortage](../Citystate%20Metropolis/images/08-problem-icons/parking-shortage-tooltip_28m54s.jpg) · [Redraw](../Citystate%20Metropolis/images/04-zoning/redraw-lot-to-add-parking_29m24s.jpg) · [Tidehaven repair](../Build/Phase8Tests.xv1wU4rS/1600-Eight42.png)

[SitePainter.cs](../Assets/Scripts/SitePainter.cs) traces the nearest bay and projects the route onto ground level. The Phase 8 test observed one surface journey and checked a basement path separately. Let the player pin a bay, distinguish a blocked drive from a broken walk and inspect the lift transition in section. Use [ParkingLayout.cs](../Assets/Scripts/Transport/ParkingLayout.cs) and [ParkingPanel.cs](../Assets/Scripts/ParkingPanel.cs) to follow an actual scheduled visit. Show a reachable alternative and fee when the site is full.

**Pass** — Break and repair an underground entrance, then follow the same scheduled driver through arrival, lift, walk and departure. Compare predicted and observed access after reload. A legal but occupied bay must remain distinct from a blocked one.

## 53 · Measure school and clinic results after opening · L

[Capacity](../Citystate%20Metropolis/images/07-services/service-panel-capacity-expand_46m36s.jpg) · [Quality inputs](../Citystate%20Metropolis/images/07-services/service-panel-quality-scores_46m48s.jpg) · [Tidehaven comparison](../Build/Phase8Tests.xv1wU4rS/1600-Eight43.png)

[FacilityCompare.cs](../Assets/Scripts/FacilityCompare.cs) estimated 32 of 40 waiting pupils in reach. That is an upper bound. On approval, retain the forecast and baseline. At opening and after 30 days, match the original queue against actual assignments. Separate people helped, reassigned, moved away and still waiting from new demand. Use [Operations.cs](../Assets/Scripts/Simulation/Operations.cs) for attendance, instruction, wait times and late care. Link the result from [AlertJournal.cs](../Assets/Scripts/AlertJournal.cs).

**Pass** — Compare expansion and a second site on the same save. Disconnect and restore a bridge, vary hiring and check clinic shifts. Count a pupil or patient once per comparison. Explain any shortfall. Older projects without a baseline show that history is unavailable.

## 54 · Preview department cuts and reconcile the monthly bill · M–L

[Budget](../Citystate%20Metropolis/images/09-economy/budget-later_47m54s.jpg) · [Overcapacity](../Citystate%20Metropolis/images/08-problem-icons/over-capacity-tooltip_50m42s.jpg) · [Tidehaven limits](../Build/Phase8Tests.xv1wU4rS/1600-Eight44.png)

[DepartmentLimits.cs](../Assets/Scripts/DepartmentLimits.cs) applies changes immediately. [MunicipalAccounts.cs](../Assets/Scripts/MunicipalAccounts.cs) already records city trends and reserves. Before applying a cut, list affected buildings, filled posts at risk, service capacity and estimated savings. Link to the affected streets. Compare the projection with actual staffed costs over the next 30 days. Preserve each site's local setting.

**Pass** — Repeat the closed, 60% and 100% school scenario under an 80% limit. Cancel once. Apply mid-month, restore the limit, then verify paid expenses, remaining vacancies and waiting pupils against the ledger. Reload midway without double counting.

## Other gaps and delivery

- The original gap table predates the current construction tools, services, tax groups, bus costs, score breakdowns and sunlight control. Current work also includes variable road widths, junction geometry, named codes and municipal reserves. Verify integration before expanding them.
- [Terrain editing](../Citystate%20Metropolis/images/01-map-generation/terrain-and-vegetation-brush_02m24s.jpg) exists. [EarthField.cs](../Assets/Scripts/EarthField.cs) marks shifted cells as ridges and [LotTools.cs](../Assets/Scripts/LotTools.cs) rejects them. Buildable grades deserve a separate foundation and route prototype. The reference image alone establishes terrain editing.
- Physical depot departures remain distinct from route validation. Inflation, investment returns and country rankings still need economic rules or credible comparison data. A reserve balance alone does not establish investment returns.
- Work one item at a time. Use the shared Mac app through `./Tools/mac.sh build` and `./Tools/mac.sh play`. Test a new city and an older save, capture matched views at both Phase 8 resolutions and record measured results. Keep Tidehaven's own visuals and leave reference images outside the game.
