# Tidehaven · Phase 17 build order

**Build one continuous mixed-use block around a corner.** Start with occupied homes beside a diagonal road. Turn the next row onto a side street, put a shop on the corner, keep a public walk through the block and give deliveries a legal approach. Follow the same properties from the first sketch through a year of operation.

## Why this block

I reviewed the [reference README](../Citystate%20Metropolis/README.md), all 100 reference images and the 20 [Phase 16 captures](../Build/Phase16/Results.md) at both resolutions as contact sheets. I also inspected the corner, diagonal, downtown, passage and mixed-stage views individually and checked the current C# sources. This is a proposal based on existing captures and source inspection. The reference shows one early build.

| What the pictures show | What still gets in the player's way |
|---|---|
| The [reference corner](../Citystate%20Metropolis/images/04-zoning/corner-lot-snaps-to-angle_06m48s.jpg) and [diagonal row](../Citystate%20Metropolis/images/04-zoning/lots-on-diagonal-road_22m48s.jpg) make the wedge at a junction usable. | Tidehaven can snap free shapes and follow bends. A joined row stops at a fork. The [tapered example](../Build/Phase16/1280/Sixteen108Taper.png) still has two parallel roads, a perpendicular walk and an 8 m strip left over. |
| The [reference preview](../Citystate%20Metropolis/images/04-zoning/multiple-lots-preview_06m18s.jpg) shows the plan on the ground. | Our [mixed stage](../Build/Phase16/1280/Sixteen106.png) says “Capacity 141” above 81 residents and 60 jobs. An edit can also restore the row's original use. Keep the two counts separate and make every edit preserve the lot's rules. |
| The reference shows [shops on pedestrian streets](../Citystate%20Metropolis/images/04-zoning/lots-on-pedestrian-street_35m12s.jpg), [parking complaints](../Citystate%20Metropolis/images/08-problem-icons/parking-shortage-tooltip_28m54s.jpg) and a [commute](../Citystate%20Metropolis/images/14-citizens/commute-on-map_40m24s.jpg). | Our [shop](../Build/Phase16/1600/Sixteen109.png) hired 17 people with zero on-site bays. The [trip card](../Build/Phase16/1600/Sixteen109Trip.png) shows an eight-minute car trip. Where did that person park and how did they get to the door? The previous tests used separate fixtures for the passage, garage and workplace. |

The original gap table predates [free parcels](../Assets/Scripts/FreeLots.cs), [lot rules](../Assets/Scripts/LotRules.cs), [service controls](../Assets/Scripts/ServiceDesk.cs), [employment and travel layers](../Assets/Scripts/MapLayers.cs), [milestones](../Assets/Scripts/Goals.cs) and [nine tax groups](../Assets/Scripts/Simulation/Treasury.cs). Keep those systems. Choosing a turn, assigning a service curb and comparing financial outcomes below are Tidehaven design decisions. The screenshots do not establish how the reference simulates them.

## 111 · Preserve each lot when moving boundaries · M

[MoveSeam](../Assets/Scripts/RowReview.cs) rebuilds both neighbors from `rowBase` and restores their styles. [SpreadGap](../Assets/Scripts/StreetEdits.cs) does likewise. A [resumed stage](../Assets/Scripts/StagedBlock.cs) gets its default from the first remaining plan. These paths risk resetting a different use or floor minimum. Refit from each lot's own plan. Reject incompatible terrace merges and show which rule, door, bay or planted area prevents the edit.

**Pass** — Mix a shop, office and homes. Move a seam, spread a gap, split, undo, defer and reload. Compare uses, floors, market bands, finishes, planting and prices after each operation. A rejected edit leaves the draft and treasury untouched. Previously purchased land keeps its receipt.

## 112 · Make the quote match what the player will buy · M–L

[OpeningOutlook](../Assets/Scripts/OpeningOutlook.cs) forecasts proposed works when the quote is valid, even if excluded. Stage shows that forecast while its price follows `works.active`. [Compare uses](../Assets/Scripts/StreetChoices.cs) counts today's applicants and permits. Give the header, stage, alternatives and receipt the same selected scenario. Label current, already funded and optional works separately. Split residents from jobs and show the selected lot's first obstacle beside the action that fixes it.

**Pass** — Quote an isolated row, add a connector, exclude it and include it again. Only included works change the purchase. Combine eligible applicant pools once across newly linked areas, preserve prior reservations and identify manual hiring. Compare the frozen permit forecast with actual openings separately. Preserve the $120 straight connection and the $1,320 + $435 + $240 first stage.

## 113 · Turn a row onto the next street · L

[JoinedRow](../Assets/Scripts/JoinedRow.cs) follows changing widths and curves but deliberately stops at a fork. Keep that safe stop and offer a choice of outgoing curbs directly on the map. Carry the same draft around one chosen turn using [boundary snapping](../Assets/Scripts/BoundaryGuide.cs) and [curved frontage](../Assets/Scripts/StreetParcels.cs). Give the corner one owner. Preview a clipped plot, a shared open corner or a labeled unusable gap.

**Pass** — Test an acute junction, right angle and bend meeting a wider street in both drag directions. Keep crossings, bus stops, existing homes and driveways clear. Cancel the turn without losing the first arm. Show the address, area and price once. Retain the quick single-street gesture.

## 114 · Fit the inside of the block and a usable walk · L–XL

[OppositeFront](../Assets/Scripts/BlockFronts.cs) skips free parcels with more than four corners. [ReserveWalk](../Assets/Scripts/BlockSurvey.cs) needs two four-corner parcels with matching endpoints and a nearly perpendicular seam. Extend the survey first to a partial shared straight edge between clipped plots. Clip the rear lots against the reserved path and both streets. Keep [PublicPaths](../Assets/Scripts/Walking/PublicPaths.cs) authoritative for what can open. Show the path width separately from the land reserved around it.

**Pass** — Preserve the existing eight-lot case and the separate 348 m² curved passage. On the new corner, account for private land, protected space, walk and remainder without overlap. Reject an obstructed exit. Reload, follow a real pedestrian, close the walk and show their detour or loss of access.

## 115 · Give the corner shop a service curb · L

[StreetKit](../Assets/Scripts/Architecture/StreetKit.cs) can decorate a second frontage. [ParkingLayout](../Assets/Scripts/Transport/ParkingLayout.cs) and [Journey.Loading](../Assets/Scripts/Simulation/DailyLife.cs) start from a primary street. Keep one address and utility connection. Let the player choose a legal side-street unloading point for a shop facing a pedestrian street. Reuse [curb windows](../Assets/Scripts/Transport/CurbWindow.cs), [operations](../Assets/Scripts/Simulation/Operations.cs) and [freight traffic](../Assets/Scripts/Transport/FreightTraffic.cs). Preview lost parking, hours and the walk to the door.

**Pass** — Start on two adjoining straight 16 m road tiles away from stops, crossings and driveways. A van reaches the selected curb, unloads within its window and leaves legally. Reject one-way and pedestrian loading sites. A closed side street, occupied bay or blocked walk produces an explained fallback or failure. Keep customers off the loading bay during its reserved hours. Verify existing stops, undo and old saves with no secondary curb.

## 116 · Follow one worker and one delivery all the way in · M–L

[WorkJourney](../Assets/Scripts/StreetTrace.cs) can fall back to scheduled road arrival when a matching parking record is absent. Distinguish scheduled, observed, missed and unknown legs. From [the workplace](../Assets/Scripts/WorkplaceCard.cs), show the actual bay or stop, charge, walk and door. Keep the address selected across the person, employment map and return trip.

**Pass** — Use the same occupied block for a worker, customer and shipment. Fill the garage, close the passage and block loading separately. Verify the affected trip and unaffected routes, one fee per paid stay, actual delivered quantities and the closed business state. Exercise keyboard navigation and large text with the construction list closed.

## 117 · Make the preview and finished block look like the same place · M–L

[PlacementPlan](../Assets/Scripts/PlacementPlan.cs) uses different material, plant and shadow paths for live placement and reviewed rows with per-lot models. Compare them at a fixed camera. Reuse [the building envelope](../Assets/Scripts/Architecture/BlockEnvelope.cs) for roof edges, corner shopfronts, entrances and setbacks. Keep future buildings distinct. Move labels off doors and keep the first useful action visible when the inspector folds.

**Pass** — Capture plan, construction, opening and dusk at street and district distances. Check roofs against walls, side glazing, signs, trees, occupied bays and people at the doors. Add dense [downtown](../Citystate%20Metropolis/images/17-final-city/downtown-and-rows_58m36s.jpg) and [industrial](../Citystate%20Metropolis/images/17-final-city/industry_58m24s.jpg) comparisons using original Tidehaven assets. Record median and 95th-percentile frame times on the same camera route before and after.

## 118 · Find out what the corner earns · M–L

The [Phase 16 trial](../Build/Phase16/Results.md) ended with ten occupied lots, 209 residents and 42 staff. The established city closed its last month at **+$14 before debt and −$679 after**. The current after-debt rate was −$673. Both fresh towns still ran at −$58 before debt. These are citywide outcomes. They cannot establish what the corner alone earned.

Show the player the last three settled months alongside linked street spending using [MunicipalAccounts](../Assets/Scripts/MunicipalAccounts.cs), [StreetAccounts](../Assets/Scripts/StreetAccounts.cs) and [CashChanges](../Assets/Scripts/CashChanges.cs). Separate estimated local taxes, citywide receipts, housing transactions, debt service and one-time purchases.

**Pass** — Replay [the six alternatives](../Assets/Scripts/PhaseSixteenTrial.cs) and document drift. From the same saved junction compare leaving the wedge empty, building the corner, adding the walk, then assigning the side curb. Hold land use and rights fixed across access changes or report any unavoidable differences. Repeat in a normal-debt town. At days 30, 90, 120 and 360 record occupancy, hires and transfers, failed visits, deliveries, monthly balances, minimum cash and private starts. Require zero unexplained cash and no city purchases in the last 90 days. Report losses without tuning rates to force a surplus.

## Delivery and later work

Build in order. Keep quick purchase, compatible saves and default availability. Test each item in the shared Mac player at 1600 × 960 and 1280 × 720 with large text. Keep reference captures outside the shipped game.

Leave player-controlled road elevation for a dedicated routing, clearance and utility phase. Existing bridge rendering and the [reference height control](../Citystate%20Metropolis/images/03-roads/road-panel-two-way_04m06s.jpg) establish little about multilevel traffic. Defer [international rankings](../Citystate%20Metropolis/images/02-hud/gdp-ranking_48m30s.jpg) until there is a dated dataset and a defensible conversion for city output per resident.
