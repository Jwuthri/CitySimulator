# Tidehaven · Phase 10 build order

**Build one compact, walkable block from survey to occupancy.** Start with a street that bends past an existing property. Fit narrow homes with gardens, turn the corner with shops, and keep the pedestrian side free of through traffic. After purchase, show which lots found developers and what the city earned.

I reviewed the [reference README](../Citystate%20Metropolis/README.md), all 100 supplied images, the current C# working tree, the [Phase 9 results](../Build/Phase9Tests.M6XUTnf7/Results.md) and its 12 standard-size captures. This was a source and visual review. I did not run a new playtest. The images document one early build. Dimensions below are proposed test cases unless the README specifies them.

## What changed since the gap table

- The original table understates Tidehaven. Four zones, measured and free parcels, site painting, variable road widths, junction controls, problem pins, staffed services, group taxes, milestones and map generation already exist. [CityInsights.cs](../Assets/Scripts/CityInsights.cs) even distinguishes changes in assets from rising wage bands.
- Phase 9 verified seven lots across a width change, eight through a bend, a stop at a fork, and retention of a painted shell on reload. The [junction capture](../Build/Phase9Tests.M6XUTnf7/1600-Nine48Fork.png) and [bend capture](../Build/Phase9Tests.M6XUTnf7/1600-Nine48Bend.png) still leave the player to interpret gaps and switch tools to repair the row.
- The strongest visual difference is the scale of individual homes and gardens along the street. Compare the [reference terrace](../Citystate%20Metropolis/images/05-growth/row-houses-built-next-to-signs_27m36s.jpg) with the [four-property study](../Build/Phase9Tests.M6XUTnf7/1600-Nine51.png). A continuous wall alone cannot give each home a door, a small yard and a distinct address.

## 55 · Review any proposed row and show the unused land · M

[Multiple lots](../Citystate%20Metropolis/images/04-zoning/multiple-lots-preview_06m18s.jpg) · [Current review](../Build/Phase9Tests.M6XUTnf7/1600-Nine49.png)

[Neighborhood.cs](../Assets/Scripts/Neighborhood.cs) and [Mayor.cs](../Assets/Scripts/Mayor.cs) gate Review on Follow. [RowReview.cs](../Assets/Scripts/RowReview.cs) expects surveyed parcels. Give Row, Follow and Fill the same review actions while retaining their native footprints and quick purchase. Outline each unused strip on the map. Label its length, area and first blocking condition. Replace ambiguous “free” with units for demand and distinguish usable parking from occupied spaces. Keep the selected lot visible beside the panel.

**Pass** — Compare direct and reviewed orders on the same land. Match title boundaries, address-order reservations and total price. Skip one lot, restore it and cancel without spending. At 720p verify that a click on a numbered lot cannot also buy the row.

## 56 · Move a boundary on a bend or taper · L

[Corner](../Citystate%20Metropolis/images/04-zoning/corner-lot-snaps-to-angle_06m48s.jpg) · [Infill](../Citystate%20Metropolis/images/04-zoning/infill-back-to-back_14m18s.jpg)

MoveSeam currently needs adjoining unpainted rectangles with matching endpoints. Use [ParcelDivision.cs](../Assets/Scripts/ParcelDivision.cs) and [StreetParcels.cs](../Assets/Scripts/StreetParcels.cs) to move the division along a common curb, then across a simple tapered pair. Show both resulting properties and any lost planting before confirmation. Keep fixed orders locked until explicitly unlocked. Offer one-step undo within review.

**Pass** — Repair one parking deficit without moving the outer boundary. Check both drag directions, a rear obstruction, a planted bend and a concave split. Account for every tree once, verify entrances and overlapping edges, then buy, reload and undo in separate runs.

## 57 · Fit narrow terraces with individual front doors · L

[Narrow gardens](../Citystate%20Metropolis/images/04-zoning/narrow-lots-with-backyards_32m12s.jpg) · [Lots before construction](../Citystate%20Metropolis/images/05-growth/row-house-lots_27m30s.jpg)

[FreeLots.cs](../Assets/Scripts/FreeLots.cs) requires at least 12 m for a street rectangle. Allocation also needs a distinct empty address cell. Prototype 8 and 10 m fronts on a 16 m grid before changing the minimum. Test distinct title ownership first. Where independent addresses cannot fit, offer a clearly labelled multi-home terrace on a shared title. Use [BlockEnvelope.cs](../Assets/Scripts/Architecture/BlockEnvelope.cs) for party walls, individual thresholds and back gardens. Preserve existing row-house designs.

**Pass** — Fit six entrances along 60 m on a straight and repeat on a shallow bend. Select every home, follow a resident from door to street and confirm capacity, ownership, signs and roof coverage after reload. Reject any design that would overwrite a neighbor.

## 58 · Add a genuinely narrow pedestrian street · L

[Road controls](../Citystate%20Metropolis/images/03-roads/road-panel-two-way_04m06s.jpg) · [Pedestrian shops](../Citystate%20Metropolis/images/04-zoning/lots-on-pedestrian-street_35m12s.jpg)

The README records a 6 m pedestrian option. [StreetDesigner.cs](../Assets/Scripts/StreetDesigner.cs) offers 12, 16 and 20 m and shows a 16 m promenade. Add a 6 m walking-only section. Use the same measured edges for rendering, snapping, land conflicts and saves. Connect it to conventional streets without admitting through cars. Quote construction and upkeep before replacement.

**Pass** — Place a straight and curved path with doors on both sides. Walk across the join. Reject widening through an occupied title without charge. Undo and load an older city with unchanged promenades.

## 59 · Verify access for shops on pedestrian streets · M–L

[Shops](../Citystate%20Metropolis/images/04-zoning/lots-on-pedestrian-street_35m12s.jpg) · [Bay inspection](../Build/Phase9Tests.M6XUTnf7/1600-Nine52.png)

The screenshot establishes frontage. The delivery rules are a Tidehaven proposal. [Freight.cs](../Assets/Scripts/Simulation/Freight.cs) schedules loads and stock. [ParkingLayout.cs](../Assets/Scripts/Transport/ParkingLayout.cs) checks drives and walks. Trace the same shop’s customer, goods and emergency access before approval. Show the closest reachable loading point and final walk, or explain what is blocked. Keep car-free frontage distinct from a broken driveway.

**Pass** — Follow a delivery from factory to stock update and a visitor from a nearby paid bay. Disconnect the loading street, restore it and verify actual arrivals, fees and emergency service access. No phantom stock or vehicle crossing a pedestrian-only segment.

## 60 · Make the street study match the finished roofs and façades · M–L

[Style controls](../Citystate%20Metropolis/images/06-buildings/panel-3-style-editor_20m12s.jpg) · [Finished block](../Citystate%20Metropolis/images/17-final-city/downtown-and-rows_58m36s.jpg)

[RowReview.cs](../Assets/Scripts/RowReview.cs) restricts shaped roofs to automatic or garden and saves the selected finish through StoreLayout. [FrontageBuildings.cs](../Assets/Scripts/Architecture/FrontageBuildings.cs) already draws clipped roofs and floor bands. Add perimeter-safe roof finishes, material and decoration choices, and save the whole street’s variation with individual overrides. Keep unsupported choices explicit. Investigate roof mismatch with matched camera views before changing geometry.

**Pass** — Compare the same terrace, tapered shop and curved apartment in preview, construction, completion and reload at street and aerial distances. Check for gaps, overhangs, floating equipment and lost doors. A cosmetic edit preserves cost and occupants.

## 61 · Bring the plant library into private yards · M

[Plant picker](../Citystate%20Metropolis/images/16-decor-and-time/plant-brush-panel_35m24s.jpg) · [Painted bend](../Build/Phase9Tests.M6XUTnf7/1600-Nine50Bend.png)

[SiteGrid.cs](../Assets/Scripts/SiteGrid.cs) stores four planting choices in two bits. [GardenPlan.cs](../Assets/Scripts/GardenPlan.cs) has a richer park library. Share a small selection of existing tree and shrub varieties with the lot brush. Preserve the old encoding and store optional species separately. Preview canopy clearance against walls, entrances and drives.

**Pass** — Paint a repeated row, copy it, split one site and reload. Check species, counts, shadows and site score against the plan. Old generic trees retain their appearance. Measure frame time on a full street.

## 62 · Follow the row from sale to occupancy and reconcile cash · L

[For sale](../Citystate%20Metropolis/images/05-growth/lots-for-sale_08m30s.jpg) · [Construction](../Citystate%20Metropolis/images/05-growth/steel-frame-under-construction_20m00s.jpg)

[ProjectBoard.cs](../Assets/Scripts/ProjectBoard.cs) follows individual projects. [Development.cs](../Assets/Scripts/Simulation/Development.cs) already checks permits and demand. Retain a purchased row as a group and compare its forecast with sales, construction starts, occupied homes and jobs after 30 and 90 days. Link stalled titles to the existing cause and repair action.

The README describes private developers buying land. [Catalog.cs](../Assets/Scripts/Catalog.cs) quotes zoning costs and [CivicLedger.cs](../Assets/Scripts/Simulation/CivicLedger.cs) includes recurring land tax. I found no separate municipal sale receipt there. First reconcile all existing cash paths. Model any proposed one-time receipt separately from recurring tax, with a balance test before setting prices.

**Pass** — Use a low-demand row, restore power and watch it develop. Match every sign change to a project event. Reconcile opening cash, fees, sales, taxes and upkeep across a mid-month reload. Prevent duplicate proceeds from rezoning, splitting or undo.

## Deferred and delivery checks

Country rankings need comparable data and units. Inflation and reserve returns need economic assumptions. Buildable grades need a separate road and foundation prototype. Keep Phase 9’s service outcomes and spending reports under regression testing, especially disconnected clinics and repeated cuts within 30 days.

Build one item at a time in the shared Mac app. Test new and old saves, capture 1600 × 960 and 1280 × 720 with larger text, and preserve quick placement. Keep reference art outside the build. Reuse Tidehaven’s own controls and assets.
