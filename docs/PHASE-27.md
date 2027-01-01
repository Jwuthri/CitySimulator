# Tidehaven · Phase 27 · 191–198

**Improve a street after people move in.** Start from a change on the map, find the affected door, compare a small repair with waiting, then see who stayed and what the repair cost. Keep the street visible through the whole decision.

This follows [Phase 26](PHASE-26.md) in the normal city builder. The [regional campaign](PHASES-22-30.md) has separate numbering.

## Implementation and checks

Items 191–198 are implemented. The [Edit Mode results](../Build/Block27/Results.md) cover ten 720-day branches, the 41 m frontage loss and the limits of the repair. A vacant shop accounted for 19 m and an industrial site returning to market accounted for 22 m. Both repairs left the same occupied frontage as their respective controls. Live input, presentation and player save loading remain unverified.

- Open **Projects → Stages → Occupied frontage** to move between monthly changes. A city close also has a **Doors** shortcut. Each street keeps up to 24 monthly readings. Earlier saves start with a fresh baseline.
- From a parking warning, choose **Edit this lot**. Use **Show saved** and **Show draft** to compare. After applying, the **Why** card compares the last parking edit with a later daily schedule during the same session.
- On a vacant surveyed shop or office, use **Why → Rescue → Convert**. The quote explains restrictions before payment.
- In **Style**, select a finish, choose **Brush**, then choose the part to copy. Drag across buildings and tap again to remove a target. **Current** and **Preview** switch views. One undo restores the group.

The original comparison and acceptance criteria follow.

## Why this street

In the [Phase 26 study](../Build/Block26/Results.md), both four and sixteen lots required the same $783 road purchase and $26 extra monthly road bill. Both sixteen-lot layouts qualified by day 90. The mixed four-lot layout qualified too, then lost ground. Here are the [recorded monthly closes](../Build/Block26/months.csv) for that branch, measured from purchase.

| Day | Occupied frontage across tracked rows | Extra frontage vs waiting | City recurring balance after debt |
|---:|---:|---:|---:|
| 90 | 287 m | +63 m | +$36 |
| 210 | 309 m | +85 m | +$26 |
| 240 | 268 m | +44 m | +$20 |
| 270 | 268 m | +44 m | −$18 |
| 720 | 268 m | +44 m | −$7 |

**Which doors account for the 41 m lost between days 210 and 240?** The totals cover the founding street too. The CSV cannot identify the addresses, establish a reason for a vacancy or explain the later $38 fall in monthly balance. The residential-heavy four-lot branch kept its +66 m across those same closes and still ran a deficit. That makes it a good check against recommending construction for every shortfall.

## What the reference still shows us

Reviewed the [README](../Citystate%20Metropolis/README.md), its 100 screenshots across 17 topics, 20 archived Tidehaven images and current source. The reference covers one early build. Our archived views predate Phase 26. The Phase 26 checks used an inactive scene object and skipped rendering and input. The comparisons below identify specific workflows to improve. Visual quality on the current build still needs fresh captures.

| Reference evidence | Tidehaven today | Remaining opportunity |
|---|---|---|
| [Narrow plots](../Citystate%20Metropolis/images/04-zoning/narrow-lots-with-backyards_32m12s.jpg), [angled lots](../Citystate%20Metropolis/images/04-zoning/lots-on-diagonal-road_22m48s.jpg) and [houses beside sale signs](../Citystate%20Metropolis/images/05-growth/row-houses-built-next-to-signs_27m36s.jpg) | [Diagonal edits](../Build/ParcelTools/ToolsDiagonal.png), [batch tools](../Build/ParcelTools/ToolsBatch.png) and [built previews](../Build/Block22/smoke/1600/143-Buildings.png) already support shaping a row. | Keep that same precision when a finished site changes hands, use or occupancy. |
| [Occupant income](../Citystate%20Metropolis/images/06-buildings/panel-1-wealth-tooltip_17m30s.jpg) and [household inputs](../Citystate%20Metropolis/images/06-buildings/panel-2-scores-more_18m12s.jpg) | Separate views already explain prosperity, growth limits, individual wellbeing and site design. | Carry the selected address and household through diagnosis, proposed edit and follow-up. |
| [Parking warning](../Citystate%20Metropolis/images/08-problem-icons/parking-shortage-tooltip_28m54s.jpg) and [factory redraw](../Citystate%20Metropolis/images/04-zoning/redraw-lot-to-add-parking_29m24s.jpg) | The warning recommends two fixes. Its only parking button selects public parking. The site painter already counts usable bays. | Make the on-site action reachable from the warning and check what happened to missed trips. |
| [Office before](../Citystate%20Metropolis/images/06-buildings/style-editor-before_20m24s.jpg) and [after](../Citystate%20Metropolis/images/06-buildings/style-editor-after_20m42s.jpg), [flats before](../Citystate%20Metropolis/images/06-buildings/flats-with-style-editor_47m06s.jpg) and [after](../Citystate%20Metropolis/images/06-buildings/flats-after-restyle_47m18s.jpg) | [Single-building finishes](../Build/Styles.uygklf/Style.png) and [roof variation](../Build/Block22/smoke/1600/146-Roofs0.png) already exist. | Make partial edits predictable on built rows, including an automatic roof next to a taller neighbour. |

The December gap table also predates [nine tax groups and loans](../Assets/Scripts/Budget.cs), [map generation](../Assets/Scripts/MapDesigner.cs), [service controls](../Assets/Scripts/ServicePanel.cs) and [lane connections](../Assets/Scripts/Transport/LaneConnections.cs). Keep those systems. Street history, safe conversion and editing several façades together are Tidehaven proposals. The reference images establish the visible design goals only.

## Build order

### 191 · Show which addresses gained or lost occupants · M

[BlockSales](../Assets/Scripts/BlockSales.cs) deliberately ends each listing timeline at first occupancy. [StreetWatch](../Assets/Scripts/StreetWatch.cs) follows up to eight manually selected sites. Add a bounded monthly record of changes for purchased rows, independent of those pins. Preserve the original sale timeline. Share the frontage calculation between [StreetAccounts](../Assets/Scripts/StreetAccounts.cs) and [FoundingChecks26](../Assets/Scripts/FoundingChecks26.cs). The study includes grid widths where the account currently sums registered parcels only.

**Pass** — Reconcile day 210 to 240 by address, with gains and losses on both streets shown separately. Count a mixed site once while either residents or jobs remain. Distinguish vacancy, works, replacement and removal. Handle a later reopening and a reused address without inventing another first sale. Reload mid-month. Show unknown history on old saves.

### 192 · Follow a change from the bill to the door · M

Select a monthly change to highlight the affected frontage. Open one [street card](../Assets/Scripts/StreetCards.cs) with the event date, the observed change and the current obstacle. Link to the relevant [growth check](../Assets/Scripts/Simulation/ProjectStatus.cs), [household trend](../Assets/Scripts/Prosperity.cs), [wellbeing breakdown](../Assets/Scripts/Wellbeing.cs) or [employer and trip details](../Assets/Scripts/StreetTrace.cs). Return to the same close and camera. Show the city bill separately.

**Pass** — Follow a family move, a shop losing its last worker and a building at its floor limit. Changing the household changes personal figures while the site score stays fixed. A current hiring problem cannot be given as the reason for a past departure without evidence. A recovered site still shows its earlier loss.

### 193 · Open the parking brush from the warning · S–M

Give [ProblemPins](../Assets/Scripts/ProblemPins.cs) an **Edit this lot** action next to public parking. Enter [Renovation](../Assets/Scripts/Renovation.cs) with parking selected, retain the shell where supported and focus the entrance and aisle. Reuse the [existing parking preview](../Assets/Scripts/WingHud.cs). Explain any locked site and keep the public option available.

**Pass** — From a grouped warning, edit the exact selected factory on an angled lot. Show usable bays, blocked access and cost. Cancel returns to the same warning without a charge. Applying charges once. Compare missed visits over equivalent periods with actual visit counts. Zero visits cannot prove the fix worked.

### 194 · Compare the occupied site before paying · L

Extend the same flow to planting, paving and wings. Toggle current and proposed geometry in place. Show changed bays, clear walking route, tree losses, [site score](../Assets/Scripts/SiteScore.cs), capacity and price in a compact strip. Use the existing [simulation contributions](../Assets/Scripts/Simulation/Development.cs) for direct effects. Keep future rents, wages and occupancy uncertain. Check [unit and household identities](../Assets/Scripts/StreetHouseholds.cs) alongside headcounts.

**Pass** — Test a narrow home, mixed corner and planted yard. A surface-only edit preserves the parcel, walls, roof, door, leases, workers and untouched planting. Reject any proposal that strands an occupied unit or removes the last usable entrance. Revalidate after time advances. Undo restores the edit without rewinding unrelated moves.

### 195 · Reuse an empty shop or office on a surveyed lot · L

[Renewal](../Assets/Scripts/Renewal.cs) already offers repair, reopening and some conversions. Its general conversion path rejects active parcels, custom wings and styled sites. Start with a qualified vacant shop ↔ office conversion on an intact surveyed footprint. Compare waiting, reopening where available and conversion. Preserve compatible finishes, the street edge and the original purchase record. Check the [district rules](../Assets/Scripts/DistrictPlan.cs), permits, utilities, access and liabilities again on approval.

**Pass** — Convert an eligible corner both ways in separate tests. Link the new use to the old title so the site does not disappear from the street account or earn a second sale receipt. Block a live lease, worker, pending closure, protected site or incompatible plan with a specific reason. Let the new business recruit normally.

### 196 · Keep the roof when repainting a façade · M

In [FrontageBuildings](../Assets/Scripts/Architecture/FrontageBuildings.cs), automatic variation depends on the whole style key being zero. Some automatic pitched roofs depend on that variation. A wall colour alone can therefore change the roof choice. Separate the underlying building form from individual [finish choices](../Assets/Scripts/Architecture/BuildingStyle.cs) before applying an edit to several buildings.

**Pass** — On a low-rise home wider than 11 m with an automatically pitched roof, change only the wall colour. Compare roof vertices, ridge count, door and neighbouring [shared walls](../Assets/Scripts/Architecture/BendDetails.cs) before, after, undo and reload. Exercise explicit roof changes on a bend, a courtyard and a stepped row. Check support and clearance at both detail levels. Preserve previously saved appearances.

### 197 · Carry selected finishes along a built street · M–L

[RowReview](../Assets/Scripts/RowReview.cs) can vary a proposed row. [BuildingProfile](../Assets/Scripts/BuildingProfile.cs) previews one finished building. Let players sample a built façade and brush just its trim, wall, floor band or roof over selected frontages. Preview the affected addresses, preserve unselected features and skip protected or incompatible models with a reason. Keep the existing [window variation](../Assets/Scripts/Architecture/FrontRhythm.cs).

**Pass** — Match the trim on five angled lots while retaining different rooflines, shopfronts, yards and entrances. Skip a protected neighbour. One undo restores only the changed finishes, even after a household moves. Check street and overhead views against the design goals in the [narrow apartment row](../Citystate%20Metropolis/images/06-buildings/narrow-apartments_35m48s.jpg) and [finished downtown](../Citystate%20Metropolis/images/17-final-city/downtown-and-rows_58m36s.jpg).

### 198 · Compare one intervention with leaving the street alone · L

Reproduce the two Phase 26 layouts on Plains, seed 182, 512 × 512. Keep waiting, four lots and sixteen lots as controls. Fork each four-lot street from the same save immediately before an eligible intervention. Keep staffing, taxes, debt policy and roads matched. Choose the action from the observed evidence. If neither layout has a suitable site, report that and exercise the action in a separate controlled case.

**Pass** — Record days 90, 210, 240, 270, 360 and 720 after purchase, plus the first three closes after work. Report frontage by address, households retained or displaced, jobs, visits, service interruptions, one-time spend and recurring balance after debt. Reconcile cash to zero unexplained difference. A cosmetic edit alone must leave simulation results unchanged. Publish neutral or harmful outcomes too. No forced occupancy, free construction or balance tweaks.

## Delivery and verification

Build 191–194 first for a complete path from a changed address to a checked repair. Use 191 and 194 to protect conversions. Finish 196 before extending the brush in 197. Keep changes on by default, preserve old saves and use original Tidehaven visuals and controls. Keep all reference images outside shipped assets.

Run data, geometry and save checks separately from future player testing. Only after launch approval, capture matched before, preview, applied and reloaded views at 1280 × 720 with large text and 1600 × 960. Verify real pointer input, focus return, undo and readable labels. Use the [archived front view](../Build/Block22/smoke/1600/146-Front0.png) to frame the comparison. Defer broad material and lighting changes until fresh views establish the remaining visual gap. A [country GDP comparison](../Citystate%20Metropolis/images/02-hud/gdp-ranking_48m30s.jpg) still needs a dated dataset with comparable units.
