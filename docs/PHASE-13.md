# Tidehaven · Phase 13 build order

**Build one mixed neighborhood around an angled school site.** Let the player fix an unusable driveway, connect two oblique streets, fill the land between them and follow the same properties to day 120. Keep the existing quick tools and use one continuous save as the acceptance test.

## What the evidence says

I reviewed the [reference README](../Citystate%20Metropolis/README.md), all 100 supplied reference images and all 26 [Phase 12 captures](../Build/Phase12/Results.md) as contact sheets, the two player logs and the current working tree. This is a planning review. There was no new player run.

The README's original gap table predates four zones, road upgrades, free parcels, service budgets, the site brush and group taxes. Phase 12 recorded 44 passes at each resolution, including legacy loading, an occupied taper, a 24-title review, shared doors and a blocked ambulance dispatch after closure. Those are regression checks. The reference pictures establish visible behavior. The pricing rule, repair proposals and response history below are Tidehaven design decisions.

## 79 · Repair parking while the plan is still open · M–L

[Painted school](../Citystate%20Metropolis/images/07-services/school-lot-trees-painted_45m00s.jpg) · [Finished school](../Citystate%20Metropolis/images/07-services/school-built_45m30s.jpg) · [Tidehaven school](../Build/Phase12/1600-Twelve76.png)

The school retained nine planted trees and a connected entrance, yet **0 of 20 parking bays worked**. [SitePainter](../Assets/Scripts/SitePainter.cs) identifies blocked drives and walks. [The test](../Assets/Scripts/PhaseTwelveFlight.cs) compares the usable count before and after stamping, so zero passes.

Add **Try a driveway** to the existing brush. Try rotating rows, opening an aisle and removing the minimum conflicting spaces in the draft. Rank by usable bays and retained planting. Show lost trees, seats, staff, money and usable bays before acceptance. Keep hand edits protected and offer a clear explanation when no repair fits. Keep car-free sites legal.

**Pass** — Start with the captured school. Deliver a connected door and at least one usable bay on a feasible layout. Trace one vehicle and the walk from its bay. Compare with the finished school after reload. A landlocked drive must report failure without spending. Repeat on a private lot.

## 80 · Snap to a buildable junction · L

[Road guides](../Citystate%20Metropolis/images/03-roads/drawing-with-guides_11m30s.jpg) · [Current join](../Build/Phase12/1600-Twelve71.png)

[CheckObliqueJoin](../Assets/Scripts/Planning.cs) rejects a square of linked road cells. It protects routing but leaves the player to find a better approach. Use [Curves](../Assets/Scripts/Transport/Curves.cs) and [RoadSpace](../Assets/Scripts/Transport/RoadSpace.cs) to preview the nearest legal intersection, endpoint or aligned extension. Show the displacement, bearing and affected frontage. Allow a deliberate override of snapping. Preserve Shift and the original clearance checks.

**Pass** — Retry the rejected angle in both directions, join a 6 m path, cross a conventional street and upgrade a diagonal. Verify turns and walking in the player. No duplicate junctions, silent demolition or charge for rejected geometry.

## 81 · Price streets by built length · M–L

[Road controls](../Citystate%20Metropolis/images/03-roads/road-panel-two-way_04m06s.jpg) · [Street estimate](../Assets/Scripts/StreetDesigner.cs) · [Construction](../Assets/Scripts/Mayor.cs) · [Network upkeep](../Assets/Scripts/Simulation/StreetNetworks.cs)

The estimate displays metres, while construction and upkeep count road cells. A code-derived example on empty dry land is a 25-cell straight displacement versus 7 across and 24 along. Both span 400 m between endpoints. With endpoints included, the tracer visits 26 versus 32 cells. At $30 each that implies $780 versus $960. Confirm this in the player first.

Use a shared length calculation for quote, debit, upgrade, upkeep and undo. Define how intersections, end caps and bridge sections count. Round once per order and avoid charging twice for a shared junction. Keep existing paid construction costs intact and document the effect on older cities' operating budgets.

**Pass** — Compare the two 400 m cases and their reversals with identical profiles. Reconcile the next monthly statement and reload. Repeat with a bridge, partial upgrade and shared endpoint.

## 82 · Fill a block from both street fronts · L–XL

[Back-to-back parcels](../Citystate%20Metropolis/images/04-zoning/infill-back-to-back_14m18s.jpg) · [Diagonal block](../Citystate%20Metropolis/images/04-zoning/lots-on-diagonal-road_22m48s.jpg) · [Our wedge](../Build/Phase12/1600-Twelve72Wedge.png) · [Our bend](../Build/Phase12/1600-Twelve72.png)

[StreetEdits](../Assets/Scripts/StreetEdits.cs) can redistribute a straight gap across up to six rectangles. FitBend tries one remaining slice. Neither operation plans two opposing rows together. Let the player select a second frontage, preview a shared rear boundary, pin an occupied corner and choose between more lots, deeper yards or a public passage. Reuse [BoundaryGuide](../Assets/Scripts/BoundaryGuide.cs), [StreetParcels](../Assets/Scripts/StreetParcels.cs) and the existing title registry.

**Pass** — Fill the same triangular block in either drawing direction. Reconcile the area of lots, protected parcels and leftover space. Check every entrance, usable bay and legal address. Exercise a width change, more than 24 fronts, cancellation, undo and reload.

## 83 · Keep one proposal visible through every edit · M

[Reference preview](../Citystate%20Metropolis/images/04-zoning/multiple-lots-preview_06m18s.jpg) · [24 titles at 720p](../Build/Phase12/1280-Twelve73.png) · [School at 720p](../Build/Phase12/1280-Twelve76.png)

[ZoneSurvey](../Assets/Scripts/ZoneSurvey.cs), [RowReview](../Assets/Scripts/RowReview.cs) and [WingHud](../Assets/Scripts/WingHud.cs) present overlapping information in different places. Row badges move vertically and can still be skipped outside the viewing band. Keep a compact summary of price, upkeep, capacity, likely starts and access as the player moves between tools. Group crowded markers by issue, open a selectable title list and show each repair's effect before buying. Retain manual camera control.

**Pass** — With larger text at 1280 × 720, use real pointer input to find every blocked title across both fronts, repair one, restore a skip and return from painting without losing selection. Cancel for zero cost. Repeat at 1600 × 960 and confirm quick purchase still works.

## 84 · Make terraces read as individual homes · M–L

[Reference terraces](../Citystate%20Metropolis/images/05-growth/row-houses-built-next-to-signs_27m36s.jpg) · [Back gardens](../Citystate%20Metropolis/images/04-zoning/narrow-lots-with-backyards_32m12s.jpg) · [Our roofline](../Build/Phase12/1600-Twelve75.png)

The new hips fit, but the captured row repeats the same roof pitch, height and setback. [FrontageBuildings](../Assets/Scripts/Architecture/FrontageBuildings.cs) already varies masonry and window rhythm. Keep those improvements. Add coherent runs of attached homes with occasional stepped ridges, distinct thresholds, garden dividers and a corner return. Derive the same geometry from [BlockEnvelope](../Assets/Scripts/Architecture/BlockEnvelope.cs) for preview, construction and completion. Use explicit flat fallbacks where a pitch cannot fit.

**Pass** — Capture an 8 m row, 10 m row, shared pair and tapered shop from matching street and aerial cameras at each stage. Check seams, shadows, equipment and garden fences after reload. Cosmetic changes must leave usable area, residents and permits unchanged. Compare frame times on a full street.

## 85 · Show the route that responders actually took · M–L

[Reference commute](../Citystate%20Metropolis/images/14-citizens/commute-on-map_40m24s.jpg) · [Our patient chart](../Build/Phase12/1600-Twelve77.png) · [Shared doors](../Build/Phase12/1600-Twelve77Doors.png)

This extends Tidehaven's simulation. [Occupants](../Assets/Scripts/Occupants.cs) looks up the stop on today's network and labels the walk as road steps times 16 m. [DailyLife](../Assets/Scripts/Simulation/DailyLife.cs) estimates travel time. A later closure can change the route shown for an earlier visit. Record the chosen stop, assigned door, measured walk and timestamps with the [visit](../Assets/Scripts/Simulation/Healthcare.cs). Label estimates separately. Offer all households at a shared entrance, since [OpenDoor](../Assets/Scripts/HouseholdView.cs) currently opens the first match.

**Pass** — Dispatch to each door, close the approach after arrival and reload. The completed record stays unchanged while a new call reroutes or waits. Verify a pedestrian stretch carries no through cars and the walking distance agrees with the displayed path.

## 86 · Follow the neighborhood through one controlled 120-day trial · M–L

[Reference city](../Citystate%20Metropolis/images/17-final-city/overview_58m42s.jpg) · [Waiting](../Build/Phase12/1600-Twelve78Wait.png) · [Developed](../Build/Phase12/1600-Twelve78.png)

Phase 12 combined utilities, employers and a lower floor minimum. Four titles sold versus zero in the control, with $120 recovered. That establishes a combined outcome. It cannot attribute each sale to one repair. Use [BlockSales](../Assets/Scripts/BlockSales.cs), [ProjectBoard](../Assets/Scripts/ProjectBoard.cs) and [ProjectRevision](../Assets/Scripts/ProjectRevision.cs) to retain the initial forecast and add dated reasons for changes to each listing.

**Pass** — Start from the same saved neighborhood with a school, shops, housing and an occupied corner. Compare unchanged, utilities only, utilities plus jobs, then the same conditions with one smaller proposal. Record day 30, 90 and 120 occupancy, staffing, parking, sales, monthly road cost and cash. Reload mid-month. Rezone one title and undo a purchase without duplicating proceeds. Capture matching views at both resolutions.

## Scope and handoff

Ship each item on by default, keep old saves readable and use the shared Mac player. Keep reference media outside the game. The eight items are proposed work, and the pass criteria are future tests. Start the neighborhood fixture with 79 and reuse it through 86.

The README also points to independent bridge and tunnel height control, terrain grades, country comparisons, inflation and reserve returns. Review those separately before scheduling them. Geometry changes affect routing and foundations, while economic comparisons require explicit data and balancing choices. Preserve Tidehaven's existing transit, household finance and private interiors.
