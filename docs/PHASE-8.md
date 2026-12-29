# Tidehaven · Phase 8 build order

**Start with 39–41 on one awkward block.** The player should be able to line up a short row with a diagonal street, fill the corner, and see exactly what the last lot will cost. Today a player can draw the shape manually, but a successful automatic result depends on which tool and direction they use.

This is a planning review of the [local reference notes](../Citystate%20Metropolis/README.md), all 100 reference images, the current C# working tree, the [planning guide](PLANNING-HUD.md) and the [Phase 7 player results](../Build/Phase7Tests.ot1Jy8sr/Results.md) with 11 captures. No new playtest. Screenshots establish visible behavior in one recorded build. The algorithms, scope and acceptance tests below are proposals for Tidehaven.

## 39 · Give every lot tool the same placement controls · M

[Reference zoning](../Citystate%20Metropolis/images/04-zoning/zoning-panel_05m36s.jpg) · [School](../Citystate%20Metropolis/images/07-services/school-lot-generated_44m54s.jpg) · [Tidehaven depot](../Build/Phase7Tests.ot1Jy8sr/YardPlan.png)

[Neighborhood.cs](../Assets/Scripts/Neighborhood.cs) already has a compact shelf for zones, schools and clinics. Utilities and response buildings use another picker. Depots enter through [ParkManager.cs](../Assets/Scripts/ParkManager.cs). The brush opens another layout. Reuse the shelf and [PlanningLayers.cs](../Assets/Scripts/PlanningLayers.cs) for a consistent placement strip. Keep the selected use, shape, dimensions, access warning and price visible when switching to paint. Show the metric that matters for that site, such as reachable bays, staffed seats or coach stands. Hide irrelevant controls. Keep the center of the map clear and retain the existing specialized editors.

**Pass** — Draw a home, school, waste site and depot at 1280 × 720 and 1600 × 960 with larger text. Enter and leave paint without losing the boundary, quote or camera position. Cancel spends nothing. Count map clicks intercepted by open panels.

## 40 · Snap to the actual curb and neighboring property · M–L

[Drawing guides](../Citystate%20Metropolis/images/03-roads/drawing-with-guides_11m30s.jpg) · [Diagonal lots](../Citystate%20Metropolis/images/04-zoning/lots-on-diagonal-road_22m48s.jpg)

[FreeLots.cs](../Assets/Scripts/FreeLots.cs) catches nearby 16 m tile edges and the starting point. [StreetParcels.cs](../Assets/Scripts/StreetParcels.cs) already snaps along a measured bend. Bring both tools onto the same set of targets using surveyed street edges and existing parcel vertices and segments from [CurveParcel.cs](../Assets/Scripts/CurveParcel.cs). Highlight the winning target, preview the shared edge and length, and allow a temporary bypass. Keep exact dimensions locked. Use the same coordinates for the preview, quote and purchase.

**Pass** — Trace back-to-back lots on a diagonal and a bend from both directions. Verify shared endpoints, zero overlap and no unintended slivers after reload. Test close and distant zoom, undo point and bypass. Preserve Shift to measure in Follow.

## 41 · Fill an angled corner with the remaining land · L

[Corner](../Citystate%20Metropolis/images/04-zoning/corner-lot-snaps-to-angle_06m48s.jpg) · [Back-to-back infill](../Citystate%20Metropolis/images/04-zoning/infill-back-to-back_14m18s.jpg) · [Phase 7 taper](../Build/Phase7Tests.ot1Jy8sr/Corner.png)

[StreetFrontLots.EndWedge](../Assets/Scripts/StreetFrontLots.cs) moves one rear corner inward in 4 m steps when an automatic straight row fails near its end. The Phase 7 test called that helper directly. Use item 40's edges to clip a candidate to the side street or neighbor before shrinking the rectangle. Start with simple four- and five-sided sites. Rank legal options by usable frontage and buildable area. Reuse the survey, district rules, envelope and access checks. Show the rejected land and the first reason if nothing fits.

**Pass** — Drag real rows from both ends into acute and obtuse corners, a rear neighbor and a bend. Compare title area, roof containment, door, parking, price and reload. Exact orders either fit or explain why. Also split a painted bend and a concave site, verifying plant ownership and undo. The previous split test used a rectangle.

## 42 · Show a working parking repair from street to door · L

[Parking complaint](../Citystate%20Metropolis/images/08-problem-icons/parking-shortage-tooltip_28m54s.jpg) · [Redraw](../Citystate%20Metropolis/images/04-zoning/redraw-lot-to-add-parking_29m24s.jpg) · [Tidehaven repair](../Build/Phase7Tests.ot1Jy8sr/Parking.png)

[SitePainter.cs](../Assets/Scripts/SitePainter.cs) already marks access failures. Phase 7 removed a bay and preserved shell area. That leaves a more important question open. Can the next driver actually park? On the selected bay, trace the drive and walk legs from [ParkingLayout.cs](../Assets/Scripts/Transport/ParkingLayout.cs). Highlight the first broken connection. Show usable bays before and after, parking demand and nearby alternatives from [ParkingSearch.cs](../Assets/Scripts/Transport/ParkingSearch.cs). Separate a usable space from a currently free one.

**Pass** — Block and repair a courtyard aisle and an underground entrance. Follow a scheduled driver to the bay and door, then out. Compare observed access with the preview at both detail levels and after reload. Check roof edges, floors, door and leases. A legal edit can leave a shortage, which should remain visible.

## 43 · Compare an actual second school or clinic · L

[Service capacity](../Citystate%20Metropolis/images/07-services/service-panel-capacity-expand_46m36s.jpg) · [Tidehaven school](../Build/Phase7Tests.ot1Jy8sr/School.png) · [Clinic](../Build/Phase7Tests.ot1Jy8sr/Clinic.png)

[CapacityOptions](../Assets/Scripts/ServicePanel.cs) assumes the same footprint and catchment. Let the player pin that facility, then hover a second site. Compare funding, expansion and construction against the same queue. Show newly reachable households, overlap, remaining wait, staff needed, capital cost and monthly change. Use the forecasting pattern in [ResponsePlanning.cs](../Assets/Scripts/ResponsePlanning.cs) with school assignments and clinic shifts from the actual simulation. Show current and fully staffed outcomes separately.

**Pass** — Compare identical sites beside the existing facility and across a disconnected river. Restore the bridge, then staff the new site. Check unique pupils and patients against actual assignments after settlement. Explain differences caused by hiring or changed demand. Hovering must leave queues and cash untouched.

## 44 · Set department budgets while preserving local choices · L

[Early budget](../Citystate%20Metropolis/images/09-economy/budget-early_12m54s.jpg) · [Later budget](../Citystate%20Metropolis/images/09-economy/budget-later_47m54s.jpg)

[Budget.cs](../Assets/Scripts/Budget.cs) and [Treasury.cs](../Assets/Scripts/Simulation/Treasury.cs) already cover debt, repayment and group taxes. [Catalog.Funding](../Assets/Scripts/Catalog.cs) reads one building's local cut. Add citywide limits for schools, clinics, police and fire. Proposed rule — effective funding is the lower of the department limit and local setting. Display both and identify which binds. Preserve the local value when the limit changes. Use one effective calculation for upkeep, recruitment, capacity, and item 43 forecasts.

**Pass** — Start with a closed school, one set to 60% and one at 100%. A city limit of 80% gives 0%, 60% and 80%. Restoring 100% restores the original settings. Verify costs against the ledger and actual staffing over a month. Older saves default to unrestricted departments.

## 45 · Explain a home's score and link to the affected service · M

[Household inputs](../Citystate%20Metropolis/images/06-buildings/panel-2-scores_18m06s.jpg) · [Service quality](../Citystate%20Metropolis/images/07-services/service-panel-quality-scores_46m48s.jpg)

[Development.cs](../Assets/Scripts/Simulation/Development.cs) computes a location score. [DailyLife.cs](../Assets/Scripts/Simulation/DailyLife.cs) adjusts it for residents. [CivicLedger.cs](../Assets/Scripts/Simulation/CivicLedger.cs) writes average occupant happiness back to occupied homes. [Wellbeing.cs](../Assets/Scripts/Wellbeing.cs) shows the neighborhood as one weighted line. Label each number by what it measures. Expand that line into actual contributions, including supply, traffic, amenities and penalties. Link to the assigned provider via [ServiceLookup.cs](../Assets/Scripts/Simulation/ServiceLookup.cs) or explain missing access. Avoid a second scoring formula.

**Pass** — Compare two homes on the same street. Cut water, restore it and reduce school funding. Reconcile each score with the simulation including rounding and caps. Verify the link for an alternate school, an unserved home and a vacant property. Do not attribute a personal commute penalty to the neighborhood twice.

## 46 · Add a continuous sunlight control · S

[Lighting control](../Citystate%20Metropolis/images/16-decor-and-time/time-of-day-slider_57m54s.jpg) · [Evening](../Citystate%20Metropolis/images/16-decor-and-time/evening-light_58m00s.jpg)

[Mayor.LightMode](../Assets/Scripts/Mayor.cs) cycles three fixed hours. [Hud.cs](../Assets/Scripts/Hud.cs) can restore the day cycle. Add a visual-hour slider and a clear return to simulation time. Keep the existing shortcut, weather settings and Live Paris solar behavior. This can move earlier as a small independent task.

**Pass** — Capture the same corner at dawn, noon and dusk. Scrubbing while paused must leave trips, wages, service shifts and the calendar unchanged. Resume and verify that trips run normally while sunlight stays fixed. Restore the clock and reload.

## What stays out of this phase

- **Already implemented.** Keep existing lot rules, planting, styles, fences, staged construction, problem markers, nine demand groups, loans, road upgrades, lane links, response services, city scores, wage mobility and bus cost history. The original gap table predates those systems.
- **Transit follow-up.** The [dispatch result](../Build/Phase7Tests.ot1Jy8sr/Dispatch.png) and [player log](../Build/Phase7Tests.ot1Jy8sr/player.txt) cover a line loop and a validated return path. Actual coach movements into the yard remain open. The reference depot image alone cannot establish how those trips work.
- **Larger systems.** Variable road widths and buildable slopes change foundations, access and existing titles. Prototype them separately after item 41. Country rankings, inflation and investment returns need explicit data and balance assumptions. The screenshots alone cannot supply those rules.

## Delivery

One item at a time. Check the current working tree first. Reproduce the gap, keep the change enabled by default and load an older save. Run the shared Mac app via `./Tools/mac.sh build` and `./Tools/mac.sh play`. Capture matched before and after views and record the relevant counts. Keep reference art outside the game.
