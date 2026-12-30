# City reviews and local styles

[Player guide](GUIDE.md) · [Street comparisons](PLANNING-HUD.md) · [Waterfront](WATERFRONT.md)

## Review the year

Open **G → Year**. Each year contains twelve 30-day months. A single reminder appears after December closes when the map is idle. Open it or dismiss it with ×. The report stays available and the dismissal travels with the next save.

- The three changes compare the last two December closes, using the earliest available close in the year when the previous December is missing. Changes are ranked by magnitude relative to the starting value. Small baselines use floors of 100 residents or jobs, 50 riders, 25 percentage points, $10,000 of debt or $100,000 in annual GDP.
- **Operations** totals the daily net amounts posted to cash. **Debt paid** totals payments on existing debt. **Land sales** totals receipts. Other transactions such as construction, grants, borrowing or reserve transfers can also affect cash.
- GDP is an annual rate measured at the close. Changes in traffic and happiness use percentage points. Gold month labels mark partial or older records with unknown coverage. A dash means there is no record.
- Dots mark months with tax or department changes, completed service buildings and road edits. Budget changes include fare and assistance settings. **Saved streets** opens the address comparisons. The next star reflects current conditions.

## Compare two plans

1. Save the city before making a change. Use **Esc → Save branches** to create a second branch. The recent list selects a preview. Loading still uses the normal confirmation when you have unsaved changes.
2. Carry out the intervention in one branch. Advance both branches through the same month and save each. Use **Compare saves** from the Year tab or Save branches.
3. Pick a month with the arrows. The table shows the running city and the newest manual or automatic save for each branch. Sort by a heading. Lower travel time and fewer gaps rank first. Changes under each reading compare that branch to its preceding month.

A comparison requires the same city lineage, calendar, rules and a complete month. A newly founded city has a new origin even when the name or terrain matches. Older saves start tracking lineage when opened with this release. Save once before branching. Older financial history remains readable, but missing observations cannot be reconstructed. The optional preview files contain up to 240 monthly summaries. Browsing the table never opens the full saves.

Annual GDP is divided by residents. The travel sample counts workers and students. Gaps count zoned sites lacking water or electricity. The local quality-of-life score averages happiness and health, where health combines average health and clinic coverage.

## Test graphics on the same street

Choose **Esc → Settings → Graphics**. The city pauses and the camera stays fixed. Use **Street view** near a walkable road or keep the current camera. Pin a frame-time reading and change one setting. The rolling mean and 95th percentile cover up to 120 recent frames. Wait for buildings to finish drawing before comparing readings.

**Revert** or **Esc** cancels. **Reset defaults** previews normal distances and automatic water reflections. **Keep settings** saves these preferences on this Mac. The existing Fast and High presets remain available. The graphics controls affect drawing, never resident counts or account balances.

## Try an installed style

Open **Esc → Local styles**. **Pier district** combines brick frontages, promenade seating, slate streets and a coastal car palette. **Orchard houses** combines cream homes, garden lamps, warmer paving and warm car colours. Select **Nearest block** to see a sample around the closest eligible building. **Apply style** applies the selection across the city. **City originals → Use originals** removes it. Save to retain the choice.

Packs are optional on coastal, delta and generated maps. Regional and surveyed cities keep their own architecture and fleet colours. Live viewers keep their original models. Mapped shells, protected buildings, custom wings, district styles, purchased finishes, designed roads, assigned furniture and service liveries take precedence.

### Version 2 files

Use the [local folder and limits](PORT-AZURE-EXPLORATION.md#add-a-local-style) and start with [Pier district](../Assets/StreamingAssets/LocalStyles/04-pier.json) or [Orchard houses](../Assets/StreamingAssets/LocalStyles/05-orchard.json). Version 1 files still work. Version 2 adds these references to the existing numerical finish fields.

| Field | Installed choices |
| --- | --- |
| cities | Any subset of `coastal`, `delta`, `generated` in a JSON array |
| buildings | `street@1` for homes, shops and offices, `homes@1` or `business@1` |
| frontage | `masonry@1` follows the wall number, `stone@1` selects cream, `brick@1` selects terracotta |
| props | `original@1`, `promenade@1`, `garden@1` |
| roads | `original@1`, `slate@1`, `sand@1` |
| vehicles | `original@1`, `coast@1`, `warm@1` |

Unknown references are shown as unavailable. The city stores only the chosen ID. When its file or a required collection is missing, the original appearance returns. No pack runs scripts or fetches files.
