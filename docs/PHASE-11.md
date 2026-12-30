# Tidehaven · Phase 11 build order

**Build an entire block in one drag, then see whether it works.** Start with a street long enough for twelve narrow homes. Bend it around an existing property, add a pedestrian shopping street, and leave some lots waiting for demand. Keep that city for the whole phase.

I reviewed the [reference notes](../Citystate%20Metropolis/README.md), all 100 reference images as contact sheets, the 12 standard-size [Phase 10 captures and test report](../Build/Phase10Tests.J8c3TFr4/Results.md) and the current C# source. This is a planning review. I did not run a new player test. The reference documents one early build. The test dimensions, limits and proposed fixes below are Tidehaven design choices.

## Where the comparison changed

- The README's gap table predates free parcels, four zones, the site brush, nine tax groups, debt, road editing and service budgets. Keep those systems. The clearest difference today is how much of a neighborhood can be designed and understood at once.
- Compare the [long fenced row](../Citystate%20Metropolis/images/05-growth/row-house-lots_27m30s.jpg) with [our six titles](../Build/Phase10Tests.J8c3TFr4/1600-Ten57.png). Tidehaven can fit and reload six 10 m titles along 60 m. Follow still stops at eight even when more land is available.
- Compare the [finished reference street](../Citystate%20Metropolis/images/17-final-city/downtown-and-rows_58m36s.jpg) with [our study](../Build/Phase10Tests.J8c3TFr4/1600-Ten60.png) and [finished block](../Build/Phase10Tests.J8c3TFr4/1600-Ten60Built.png). The repeating courtyard shape is already visible in the study. Changing roof colors alone leaves the silhouette unchanged.
- The reference shows shops on a walkway and private development. The screenshots cannot establish delivery range, city sale proceeds or a developer's buying formula. Treat these as simulation decisions and test them separately.

## 63 · Follow the whole street and make review readable · M–L

[Long frontage](../Citystate%20Metropolis/images/04-zoning/narrow-lots-with-backyards_32m12s.jpg) · [Current bend](../Build/Phase10Tests.J8c3TFr4/1600-Ten56.png)

[StreetFrontLots.cs](../Assets/Scripts/StreetFrontLots.cs) passes 8 for Follow and 128 for other strips. [JoinedRow.cs](../Assets/Scripts/JoinedRow.cs) and [StreetParcels.cs](../Assets/Scripts/StreetParcels.cs) have separate eight-lot stops. Give them one limit, initially targeting 24 titles subject to profiling. Distinguish a tool limit, a junction, an obstruction and insufficient space. Offer Continue at an exact endpoint.

Keep a compact total, selected lot, permit risk and Buy visible. Move finishes into an expandable section. Highlight the selected footprint and cluster overlapping numbers at distance. Keep quick purchase.

**Pass** — Drag 120 m for twelve 10 m fronts in both directions. Repeat across a width change and bend. Stop safely at a fork. Compare reviewed and quick purchase boundaries, price and reservations. Check mouse selection at 720p with larger text and measure preview time at 8, 12 and 24 lots.

## 64 · Turn leftover land into an editable proposal · L

[Diagonal block](../Citystate%20Metropolis/images/04-zoning/lots-on-diagonal-road_22m48s.jpg) · [Our unused strip](../Build/Phase10Tests.J8c3TFr4/1600-Ten55.png)

[RowReview.cs](../Assets/Scripts/RowReview.cs) holds the original gap estimates. Skip removes a proposal without rebuilding that gap list. Straight strips assume a depth, and moving a seam needs compatible neighbors. Recompute the usable polygon after each edit, clipping against rear properties and streets. Let the player select a gap to try an end lot, spread the remaining frontage across unlocked neighbors or leave it open. Preview both changed properties and the cost difference. Reuse [ParcelDivision.cs](../Assets/Scripts/ParcelDivision.cs) for ground transfers.

**Pass** — Skip a middle lot and fill it again. Fit a tapered corner beside an occupied rear lot. Recover one usable bay by moving a boundary. Verify no overlap, no silent loss of trees, fixed widths respected, and exact undo. Explain a rejected concave cut on the map.

## 65 · Keep narrow homes usable when addresses run out · L

[Terrace entrances](../Citystate%20Metropolis/images/05-growth/row-houses-built-next-to-signs_27m36s.jpg)

Allocate unique addresses across the whole proposal before deciding a lot cannot fit. The current nearest-cell choice in StreetParcels can exhaust candidates for a neighbor. If independent titles still cannot fit, offer an explicit shared terrace with several dwellings on one title. Show the title count, doors, capacity, sale and rebuilding consequences before purchase. Preserve every existing independent title.

**Pass** — Exercise 8 m and 10 m fronts on straight and bent streets. Include a deliberately constrained site. Follow residents from two doors to the street, select each home, reload, then remove and undo. A shared title gets one sign and one sale. No neighboring title changes hands.

## 66 · Give the player a choice of building shape and roof · L

[Narrow apartments](../Citystate%20Metropolis/images/06-buildings/narrow-apartments_35m48s.jpg) · [Our completed roofs](../Build/Phase10Tests.J8c3TFr4/1600-Ten61Yard.png)

[BlockEnvelope.cs](../Assets/Scripts/Architecture/BlockEnvelope.cs) chooses a courtyard for eligible plots at least 23 m wide and deep with a building share of at least 42%. [RowReview.cs](../Assets/Scripts/RowReview.cs) cycles the same floor bands and alternating roof treatments. Offer small visual choices for a street-facing bar, rear garden, L or courtyard where feasible. Show achieved coverage, units and bays. Separate shape changes from cosmetic finishes. Use material swatches and a repeatable street palette with individual overrides.

**Pass** — Compare the same four plots in plan, street study, construction, completion and reload at matched camera positions. Check tapered roofs, party walls, door clearance and solar equipment. An incompatible roof shows a reason. A finish-only edit preserves residents, capacity and price.

## 67 · Keep the painted site visible and reusable · M–L

[Generated school](../Citystate%20Metropolis/images/07-services/school-lot-generated_44m54s.jpg) · [Painted](../Citystate%20Metropolis/images/07-services/school-lot-trees-painted_45m00s.jpg) · [Built](../Citystate%20Metropolis/images/07-services/school-built_45m30s.jpg)

The flat shaped preview in [FrontageBuildings.cs](../Assets/Scripts/Architecture/FrontageBuildings.cs) returns before the planted garden pass. [SitePainter.cs](../Assets/Scripts/SitePainter.cs) draws temporary brush markers. [ZoneSurvey.cs](../Assets/Scripts/ZoneSurvey.cs) saves a palette and rules. Extend that preset with optional painted ground. Show trees, canopy clearance, paving, entrances and usable bays after leaving the brush. Preview a repeat, mirror or copy onto compatible lots. Flag conflicts before applying.

**Pass** — Paint a terrace and a school. Copy around a bend, split a site and reload. Compare species, counts, access, shadows and landscaping score. Verify old generic trees, preset compatibility and frame time on the long row.

## 68 · Show the actual walk from van or parking bay to shop · L

[Reference shopping street](../Citystate%20Metropolis/images/04-zoning/lots-on-pedestrian-street_35m12s.jpg) · [Our access estimate](../Build/Phase10Tests.J8c3TFr4/1600-Ten59.png)

Phase 10 verified stock delivery and a road cut. [DailyLife.cs](../Assets/Scripts/Simulation/DailyLife.cs) searches up to six walking cells for a loading street. Review estimates customer parking and displays a fixed emergency warning for pedestrian shops. Compare the quote with actual vehicle, walking and service routes. Distinguish an available bay, a paid visit, a completed delivery and emergency reach. Reuse ParkingBook, FreightTraffic and FrontageLife.

**Pass** — Follow a delivery to a stock change and a paying customer to the door. Fill the garage, cut the loading street, then restore it. Verify fees, rerouting, resumed deliveries and an emergency call. No through cars on the 6 m segment.

## 69 · Explain which lots can sell and repair the waiting ones · M–L

[Unsold plots](../Citystate%20Metropolis/images/05-growth/lots-for-sale_08m30s.jpg) · [Current report](../Build/Phase10Tests.J8c3TFr4/1600-Ten62.png)

[BlockSales.cs](../Assets/Scripts/BlockSales.cs) sums [OpeningSize](../Assets/Scripts/Simulation/OpeningMarket.cs), which is level-one capacity, and labels it opening demand. Show required capacity, available demand by group and likely starts separately. Reuse the permit calculation in address order. Color each lot by its first blocker and link to [ProjectBoard.cs](../Assets/Scripts/ProjectBoard.cs). Preview a smaller footprint or split for an oversized unsold lot. Keep power and water repairs distinct.

**Pass** — Buy a row that exceeds demand. Compare the preview to the waiting signs, restore utilities and resize one unsold property. Record actual starts and occupancy at days 30 and 90. Explain any differences from the estimate. Preserve occupied neighbors.

## 70 · Reconcile each sale with the treasury · M–L

[Early budget](../Citystate%20Metropolis/images/09-economy/budget-early_12m54s.jpg) · [Later budget](../Citystate%20Metropolis/images/09-economy/budget-later_47m54s.jpg)

Row purchases currently qualify for up to 25% recovery over 90 days. Compare an equivalent single purchase before setting a common policy. Track each title's sale independently of whether a payment is due. Keep 30 and 90 day snapshots, show live occupancy after day 90 and remove the duplicate Final line. Replace Other cash changes with a breakdown tied to [MunicipalAccounts.cs](../Assets/Scripts/MunicipalAccounts.cs). Keep one-time proceeds separate from recurring land tax.

**Pass** — Run equivalent individual, direct row and reviewed purchases for 120 days. Reconcile opening cash, construction, receipts, tax, upkeep, debt, transfers and closing cash exactly across a mid-month reload. Include a late sale, shared title, demolition, split, same-day rezone and undo. Compare weak and strong demand before tuning the recovery rate.

## Delivery and later work

Use one playable Mac app. Test each item through player input and simulation checks. Capture the same block at 1600 × 960 and 1280 × 720 with larger text. Include an older save, a new city, a reload and a canceled edit. Keep reference art outside the build. Preserve existing defaults for old saves and make new controls available immediately.

Keep country rankings, inflation, reserve returns, additional road widths and buildable slopes for separate work. Rankings need comparable units, financial policy needs a reconciled baseline, and road grades affect foundations and paths. The reference's planned features are outside this comparison.
