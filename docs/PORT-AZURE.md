# Port Azure streets and city controls

[Phase 2 controls](PORT-AZURE-DECISIONS.md) · [Browse the new player captures](../Tools/street-review.html#Decisions)

This development build starts in Port Azure. See [Curved Streets](CURVED-STREETS.md) for polygon ownership, save compatibility, tests and the model coverage by city. The [street comparison](../Tools/street-review.html) uses captures from the player. Drag across the corner building to compare the original view with the new daylight, the new buildings or both. Use the other tabs to see the controls, the same street after sunset, a curved street and both Paris maps.

[Street inspections, alert history, lighting and supply](STREET-SURVEY.md) · [New player captures](../Tools/street-review.html#Survey)

## Try it in the player

1. **Check demand.** Click a dial along the lower edge. The four percentages describe citywide demand. Each of the nine rows shows its own percentage and daily change in points. Choose a row to zone for that market. A local permit can still wait for supply, demand or review.
2. **Investigate an address.** Select a warning above a roof. A group opens a list with the affected addresses. Use **Summary** to check residents, jobs, growth and service connections. Click **Power** or **Water** to trace a provider. Opening **Maps** from the inspector, a service investigation or Housing and then closing it restores that context. **Facts** keeps the detailed controls. Pin a summary to compare two buildings.
3. **Change a building.** In **Inspect → Architecture**, try clay walls, slate trim, a garden roof and ribbon windows on the top floor. Compare **Current** and **Preview**. **Apply style** saves the look. **Cancel** discards it. Undo restores the previous appearance while keeping the current occupants. Use the existing renovation tools for changes to the actual building plan.
4. **Follow a street.** Under **Zone**, select the use, size and **Follow**. Drag along one side of a built road for up to eight sites. The solid mint outlines and quoted total describe the purchase. Straight streets use grid sites with an amber curb guide. A curved street uses measured parcels with shared boundaries. Try the road southwest of Port Azure’s center with width 1 and depth 2. If a site is blocked, the quote ends before it. Releasing after the quote has gone stale cancels that purchase. One undo reverses the whole row.
5. **Measure a bend.** Hold Shift during a Follow drag to measure a strip in square metres. Release the mouse while holding Shift to finish without a purchase. The strip is a geometric measurement. It includes any obstructions inside the outline. It has no ownership, tax or capacity effect. Release Shift before the mouse to return to the purchase preview.
6. **Follow a line.** Select **Transit** and click a route to open its stops and controls. Regular riders and people currently waiting are separate counts. The existing network views retain train following, station levels, express stops, transfers and boarding.

Shift-click **Roads**, **Zone** or **Services** to resume the last tool in that group. The city name opens settings, including the classic HUD, search shortcut and drawer motion. **More** includes Save, Undo, Find and city selection. Press N to cycle the lighting presets. The sun can also follow the clock.

## What changes in a saved city

- The new default rendering is independent of save format. The loader accepts versions 1–9. A city without curved lots uses version 7 or, with explicit finishes, version 8. A city with purchased curved parcels uses version 9. The earlier Port Azure build cannot read version 9. Keep a separate copy of a city if you want to reopen it with an older build.
- Model selection prioritizes mapped buildings, landmarks, regional shells and authored plans. A stored color cannot displace a signature block after it grows. The original Paris, London, San Francisco and New York housing styles retain their special models. Surveyed buildings on all seven mapped cities retain their outlines and architecture. Métro vehicles, guideways, station entrances and tunnels keep their dedicated systems.
- Original modular geometry supplies generic garden houses, apartments, shops, offices, planned wings and industrial detail. Shophouses, civic buildings and utilities retain specialized designs. Compatible designs support separate floor treatments. The new system uses the existing district renderer and independent near and distant meshes. At close range, compact buildings use occupancy, power and time-of-day information for window lighting. It is a visual approximation of use. The indoor view still uses the simulated people.
- Purchased curved lots store their own centimetre boundaries. The price uses surveyed area. Buildings, parking, pedestrian access and capacity use a fitted frame inside the boundary. The original grid still supplies a unique address. Existing rectangular sites and imported street networks keep their original behavior.

## Source material

The current [Paris Lines build](PARIS-RAIL.md) reads the supplied models directly from compiled mesh and texture libraries. This earlier Port Azure build used the package as a design reference. The original buildings and vehicles still appear alongside the imported sets.

[The input checker](../Tools/street-catalog.py) reopens the five archives in place and writes a [local inventory](../Build/StreetStudy/catalog.json). It checks ZIP integrity, OBJ triangle counts, building bounds, aliases, GLB mesh names, texture dimensions and related files. The 39 kits declare 1,106 slots with 48 aliases, 1,058 unique near pieces, 840 distance pieces and 1,313 attachment points. Thirteen kits need distance geometry. The garbage truck front wheels and both school bus wheel files are empty. The game retains its rigged fleet and adds delivery paint to the box truck and van.

The [model coverage report](CURVED-STREETS.md#model-coverage) distinguishes the original modular geometry from the references. See the [integration plan](METROPOLIS-PLAN.md) for the source conditions, design targets and ownership requirements.

## Verification

Run the commands from the Unity project root. The player tours use diagnostic saves. The comparison page reads the PNGs produced by the metropolis, metro and maps tours under `Build/Fusion-Master`.

```sh
bash Tools/mac.sh test
bash Tools/mac.sh build
for run in metropolis smoke metro maps lots wings life street flow crowd skyline calendar camera
do
  bash Tools/mac.sh "$run" || break
done
python3 Tools/street-catalog.py
python3 Tools/street-benchmark.py
```

The earlier Port Azure benchmark alternated three runs of the previous Mac player with three runs of this build. Each run sampled two passes of 300 frames per city at 1600 × 960. The table uses the median of each player's three P95 wall intervals. All measured frames had focus. The [local report](../Build/StreetStudy/bench/report.json) includes every run.

| Scene | Previous P95 | New P95 | Change | Longest new frame |
| --- | ---: | ---: | ---: | ---: |
| Eastbank | 10.490 ms | 9.653 ms | −8.0% | 47.651 ms |
| Tokyo | 17.773 ms | 17.538 ms | −1.3% | 26.806 ms |

Peak resident memory across the runs went from 2,357.5 MiB to 2,275.8 MiB. Neither player recorded a 100 ms frame. The single longest Eastbank frame exceeded the previous worst of 18.805 ms. These measurements describe this Mac and camera path. They do not establish zero idle allocations or performance on other devices.

For a same-binary comparison, omit `--before`. It runs the baseline with `-classicHud -classicBuildings -classicLighting -classicFrontage`. Each switch also works separately. The saved appearance remains intact when the new models are disabled.
