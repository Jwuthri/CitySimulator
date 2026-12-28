# Tidehaven · What to bring over next

The [in-game planning guide](PLANNING-HUD.md) describes the implementation. The interactive example below remains a design study.

[Try the interactive HUD](hud-preview.html) · [See the current Port Azure alert](images/hud-AzureAlerts.jpg) · [Browse the 44 supplied screens](metropolis-field-guide.html#hud/1) · [Paris transport and model coverage](PARIS-RAIL.md)

**Start with a decision players make on a real street.** In the Port Azure capture, a shop at 49 / 50 has eight filled jobs and eight units without fire protection. The current HUD identifies the problem and opens the coverage map. The next useful thing to show is which action would protect the shop, what it costs, and whether it worked.

## Try the idea

1. In **Alerts**, compare a fire post with a station. Preview one. Look at the cash left and the monthly balance.
2. Open **Roads**, select **Avenue**, shorten the road to seven tiles and preview it. The draft now includes both projects. Change one and see its cost replaced.
3. Select **Homes** in the bottom bar, change the development level and switch to **Shops**. The same four sites have a different capacity and demand. The city can have room to build while nobody wants the space.
4. Open **Transit**, choose Bus 1, then **Find the busiest queue**. Use **Draft** to return to the estimate. Esc closes a panel. **Reset preview** clears everything.

This offline design exercise uses a Port Azure street and a separate curved-road test scene. The warning and line counts come from game captures. The marked locations illustrate the controls. Facility and road prices use the game's baseline values. Projected coverage, parcel capacity and placement are examples. The draft subtracts direct costs and holds other income and expenses steady. It has no connection to Unity or saved cities.

## First playable improvement

| Player action | What the HUD should show | Implementation |
|---|---|---|
| Open a grouped alert | How many sites are affected, the selected address, who is affected and the first limiting factor. Keep one building in focus. | Extend [ProblemPins](../Assets/Scripts/ProblemPins.cs) and the existing coverage shortcut. Keep the selected lot and previous overlay on return. |
| Choose **Compare fixes** | An existing station with a fixable limitation first, then an expansion and new facilities. If the current site lacks water, open the water problem directly. | Read [ServicePanel](../Assets/Scripts/ServicePanel.cs) and [Catalog](../Assets/Scripts/Catalog.cs). Distinguish vacancies, a funding cap, lost utilities, disconnected streets, exhausted capacity and distance. |
| Hover a valid site | Highlight the proposed building, newly covered lots and any lots losing service. Show construction cost, monthly change, posts to fill and how much of the gap remains. | Use [BuildPreview](../Assets/Scripts/BuildPreview.cs) for placement and pricing. Reuse the allocation rules in [DailyLife](../Assets/Scripts/Simulation/DailyLife.cs) on a scratch copy. Recalculate only when the candidate or simulation revision changes. |
| Build or back out | The real purchase uses the existing validation and undo path. Esc restores the previous view, selection and budget. | Revalidate the site and funds on confirmation. Keep previews read-only. A proposed station has zero operating capacity until it is open, connected, supplied and staffed. |
| Revisit the alert | Show actual service at the next coverage update. If the shop still lacks protection, show the remaining shortfall and the next useful action. | Track the affected address and pre-build value, refresh after allocation and link the result to Headlines. Discard stale tracking if the lot changes use or disappears. |

**Why the map needs two views.** Base reach shows where a station could help. Actual allocation also depends on the connected street group, staffing and demand at nearer sites. Show the current result and a separately labelled fully staffed estimate. A radius circle alone can promise coverage a station cannot deliver. Use the same design for police and waste. Schools, clinics, water and power need their own measures, such as available seats, treatments or network headroom.

## Rollout by player benefit

The screen numbers link to the supplied examples. The proposed controls use Tidehaven's own art, terminology and simulation.

| Order | Reference | Already in Tidehaven | Next playable change | Work involved |
|---|---|---|---|---|
| 1 | [Services and utilities 11–12](metropolis-field-guide.html#hud/11) · [Maps 16–19](metropolis-field-guide.html#hud/16) · [Warnings 39–44](metropolis-field-guide.html#hud/39) | Grouped pins, advice, facility budgets, upgrades, twelve overlays and a natural view | Ship the fire example first. Add a map legend with units, current and proposed values, and a button to return to the issue. Extend to other services after checking each allocation rule. | HUD, coverage estimates and outcome tracking |
| 2 | [Bar and demand 01–05](metropolis-field-guide.html#hud/4) · [Zoning 09–10](metropolis-field-guide.html#hud/9) | Compact bar, four dials, nine demand groups, selectable tiers, irregular frontage and lot controls | Pick a tier, point at a bend and compare city demand with demand on that exact block. Draw the entrance, buildable outline, parking and proposed floors. Hatch rejected plots and name the constraint. Separate capacity from likely occupancy. | Mostly HUD and parcel previews. District presets need saved settings. |
| 3 | [Street design 06–07](metropolis-field-guide.html#hud/6) | Eight road designs, curves, upgrades and some curb options | Show each cross-section at scale. Compare travel direction, bikes, trees, parking, speed, build price and upkeep. During upgrades highlight displaced parking, demolition and affected entrances. | Presets can ship first. Free lane editing needs lane connections, crossings, traffic routing and save migration. |
| 4 | [Transit 08](metropolis-field-guide.html#hud/8) · [Citizen 24–25](metropolis-field-guide.html#hud/24) | Line table, waiting counts, regular riders, follow mode and Paris rail browser | Select the longest queue, zoom to its stop, inspect the next vehicle's available seats and follow a transfer to work. Offer frequency changes only on editable lines. | Link current data first. Reliable peak queues and missed boardings need history. |
| 5 | [Building and shop cards 20–23](metropolis-field-guide.html#hud/22) | Summary, Facts, Architecture, floor views and building comparisons | Preview the actual shell and materials on the selected lot. Compare frontage fit, rent, jobs, occupancy, land value and service limits. From an understaffed shop jump to the commute of an existing employee. | HUD and material support by model |
| 6 | [Parks, terrain and vegetation 13–15](metropolis-field-guide.html#hud/13) | Parks, road trees, regional buildings and a mixed model library | Make a visual palette with live thumbnails. Paint a row of trees or repeat lamps and benches along a curve. Show spacing, total cost, blocked driveways and how the result looks from the sidewalk. | Placement, collision checks, persistence and undo |
| 7 | [Budget, statistics and milestones 26–30](metropolis-field-guide.html#hud/26) · [News 39–44](metropolis-field-guide.html#hud/41) | Taxes, loans, policies, scores, census, milestones and headlines | Show committed monthly costs separately from forecasts. Compare this year with the last. Link a headline to the street that caused it and update it after a fix. Compare local saves with comparable populations. | Reuse ledger and history. New long-term comparisons need snapshots. |
| 8 | [Menus and presentation 31–38](metropolis-field-guide.html#hud/34) | Existing settings, save/load and HUD preferences | Add thumbnail saves, city details and recent changes when loading, a scale and contrast preview, and a model catalogue showing installed sets and missing variants. | UI polish and save metadata |

## Keep the city visible

Use the existing [CityBar](../Assets/Scripts/CityBar.cs) as the anchor. Keep speed, pause, tools and current finances reachable. The concept shows four tools to make comparisons easy. The production bar keeps the complete tool set and keyboard shortcuts.

- **One decision at a time.** The active tool owns one drawer. A pinned comparison can stay visible without adding a second full inspector. Keep the chosen building clear of the drawer when moving the camera.
- **Use colour for meaning.** Carry the existing deep teal glass across panels. Use brass for tools, mint for proposed gains and amber for shortfalls. Pair every change with a number, icon or pattern. Offer a higher-contrast opaque background.
- **Make the map explain the number.** Temporarily mute unrelated buildings, keep street edges and entrances visible, and label the source of the value under the pointer. Restore the earlier map when the player leaves. Start with [MapLayers](../Assets/Scripts/MapLayers.cs).
- **Keep notices quiet.** Group repeated alerts by cause and street. Bring a pin back when the condition worsens. Reserve persistent notices for issues that need immediate action. Keep pause state obvious.

## Three integration details worth doing early

**Development.** Use [ZoneDemand](../Assets/Scripts/Simulation/ZoneDemand.cs) for the city, [ProjectStatus](../Assets/Scripts/Simulation/ProjectStatus.cs) for eligibility and [StreetParcels](../Assets/Scripts/StreetParcels.cs) for each shape. A permit review and a later building upgrade have different requirements. Show the next condition from the relevant check. Use the parcel's actual area and frontage when calculating capacity and price.

**Model continuity.** In [ModuleLots.KitName](../Assets/Scripts/Architecture/ModuleLots.cs), a custom finish currently makes a lot ineligible for the imported shell. For compatible kits, retain the chosen model and override supported material slots. Preview unsupported changes explicitly. Keep existing authored finishes intact on older saves. Preserve Paris façades, surveyed buildings, landmarks and local rolling stock. Keep the existing sports car, taxi and luxury EV in the mixed fleet. Show the real game model in each build card so a player can see what will appear.

**Transport.** Share the presentation of stops and departures while keeping the underlying services distinct. In mapped Paris show Métro, RER and Transilien passenger sections separately from TER departures and player-built Atlas Rail. Label off-map destinations and scenic movements. Keep the compact Paris starter network separate. Avoid counting transferring riders as unique residents on each line.

## Release checks for the Unity implementation

- In Port Azure reproduce the uncovered shop. Test a reachable but full station, an unpowered station and a station across a disconnected road group. Check the projection against an equivalent staffed simulation snapshot.
- On the bend, verify that the estimate and built parcels agree on area, access, price and capacity. Reject invalid placements without charging. Save, reload and undo.
- On mapped and compact Paris, compare the same streets at pedestrian and district zoom. Check local buildings, trains, labels and service types. Check ordinary cities for the mixed fleet and buildings.
- Test 1280 × 720, 16:10, ultrawide, large text, keyboard navigation and reduced motion. No clicks should reach the world through a drawer. Verify that paused previews leave the city state untouched and profile dragging on a dense map.
