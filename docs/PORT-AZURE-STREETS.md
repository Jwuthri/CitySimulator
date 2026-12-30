# Port Azure · Why a street changes

[Player guide](GUIDE.md) · [Original Phase 5 proposal](PORT-AZURE-NEXT.md) · [Player checks](../Build/PortAzurePhase5/results.md)

## Inspect a block

1. Open Port Azure with the compact HUD. Click a home, pick **Why** and press **Track**. **Pin** keeps the card for a side-by-side comparison. Tracking saves the baseline in this city.
2. Select a second building. Change tabs to compare the same information on both cards. At 1280 × 720 or with larger text, use **Selected** and **Pinned** above the card to switch between them.
3. Read the reason below the figures. Click it to open its map. Close the map to return to the two addresses and the previous camera. Use **Today** to open a resident or staff roster and **Access** to check a nearby line.
4. Use **Track** on up to eight addresses. Open **Street map** or **Map layers → Street** to revisit them. Choose a row to move the camera. **Inspect** opens the building. **Remove** drops that reading. To take a new baseline, remove the old one and track the address again.

A development level can cover multiple floors. The floor range comes from the zoning rules. A land-value limit can stop the next expansion while the current homes stay occupied. A decline warning requires actual distress. A building that passes the growth checks still has to wait for a developer. Phase 5 keeps the existing simulation rules.

## Read the map

| View | How to read it |
| --- | --- |
| Now | Blue buildings belong to the saved list. The number is the current value for the selected measure. |
| Change | Each row compares the current reading with its own start day. Green and an up arrow indicate improvement, orange and a down arrow indicate worsening. A smaller number of service gaps is better. The sign shows the actual numerical change. |
| Building form | Switch between land use and school access. Heights follow the buildings. For staffing columns use the regular education map. |

Residents count people at home addresses. Jobs count filled positions. Gaps count missing street access, power, water, shortfalls in waste, police and fire services, plus school and clinic access for homes. Each missing service counts once. A change in residents or jobs shows direction, without proving why it happened.

The selected row shows the baseline day, current day and latest recorded construction nearby. Other changes in the city can also affect these readings. A removed or replaced building stays on the list and is excluded from comparisons until you start a new reading. Tracking is optional and old saves open with an empty list.

## What to look for at street level

On a curved residential street, look above the entrances and shops. Two-storey sections follow the street between the custom corners. If the frontage bends too sharply, lacks room, has a protected style or uses a hand-built plan, the original renderer can keep that wall. The building footprint, doors and driveway remain in the same place. Supplied upper floors also appear above compatible mixed-use shopfronts.

Six alternate colors and factory paint vary the seven imported passenger-car models by driver. Model selection still mixes original and supplied cars. Taxis, service vehicles, freight, coaches and bicycles retain their own appearance. Original Paris, mapped Paris and Live Paris keep their architecture and transit systems.

## Reproduce the checks

Use the single Mac player from the project root. Run `./Tools/mac.sh test`, then `./Tools/mac.sh build`. The command `./Tools/mac.sh survey -otherStreets` runs the street checks in Port Azure, on a generated map, in original Paris and in mapped Paris. Add `-otherStreets` to the Live Paris QA launch for the same three camera distances there. The survey saves its results beside the app. Run `./Tools/mac.sh metropolis` and `./Tools/mac.sh metro` to check the Paris networks.

- [SurveyModels.csv](../Build/Fusion-Master/SurveyModels.csv) lists two geometry passes per camera candidate. Filter to **near** before counting addresses. The regional rows identify protected mapped structures separately. The parent renderer column reports visibility for the whole district. It cannot tell whether a particular window is behind a tree.
- [SurveyFleet.csv](../Build/Fusion-Master/SurveyFleet.csv) records draw-queue observations. A car that moves and later parks can have separate rows. IDs are scoped to the scenario, with buses identified by line and vehicle.
- `./Tools/mac.sh survey -streetProfile` measures three passes at each of three camera distances. Adding `-originalBays` disables the Port Azure fit and paint switches for a comparison in the same player.
- The optional vehicle material bank is rebuilt with `python3 Tools/compile-models.py --pigments` from the supplied local archives.
