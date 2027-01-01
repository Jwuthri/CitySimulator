# Tidehaven · Phase 29 · Neighborhood life and urban character

Open **City history**, select a neighborhood and choose **Compare**. Each date above the columns takes you to that map if it is in the available map history. **Timeline** returns to the chart and milestones. The comparison uses the most recent recorded close and the oldest available close within ten years. It labels shorter spans and shows a dash when an average is unavailable.

## What changed

| Item | What to look for |
| --- | --- |
| 207 | Automatic street blocks vary room height by construction era. Early masonry and later ribbon windows have different frequencies. Pitched roofs on generated parcels use the same wall outline at both detail levels. |
| 208 | Completed compact neighbors facing the same direction share a ground-floor gate or glazed frontage. Corner piers and cornices turn onto the cross street. These additions leave doors, floor area and capacity alone. |
| 209 | Courtyards and irregular rear gardens can take one or two raised beds. The fit checks wall clearance, planting choices, ground use and the garage aisle. |
| 210 | Fitted cafés have a menu board and seat cushions during service. Umbrellas respond to staff, shifts and weather. Measured layouts use a separate eligibility check because their generated wings otherwise count as custom. |
| 211 | Walks on straight sidewalks respond to staffed shops, scheduled school arrivals and dismissal, and nearby stops. The existing pedestrian budget, availability checks and route exclusions still apply. These are local poses for existing people. |
| 212 | Four palettes follow the housing market's 32-by-32 neighborhoods in the original city builder. **Why** shows the completion era alongside the building level. Founding covers the first three years, Expansion the next four, and Modern begins at year seven. Older buildings with no recorded era keep the day label. |
| 213 | Automatic masonry and trim react to sustained distress, closure or damage, a recent repair, and high land value at level three or above. Fresh repairs last twelve months before the ordinary finish rules resume. Existing weathering and scaffolds still apply. |
| 214 | The history card compares residents, homes, buildings, filled jobs, closed firms, rent and income. Keeping both ends of the monthly history window gives 121 closes for a full decade. |

The era travels with the tile and uses two spare bits in the recorded map appearance. Old records read zero. Rewind reconstructs buildings and their recorded eras. It does not recreate historic passersby, weather or transient wear.

## Ten-year observation

[Annual readings](../Build/Block29/decade.csv) from day 30 to day 3630 in neighborhood 120. Each town started on the same generated map with seed 182, the first road and services from Phase 26 and 16 zoned lots. The housing-heavy layout replaces the second row's commercial and industrial lots with housing. No further purchases or policy changes were made.

| Layout | People | Homes | Buildings | Filled / posted jobs | Closed / total firms | Mean rent | City cash |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Mixed, start | 42 | 10 | 20 | 23 / 40 | 0 / 6 | $1,057 | $25,228 |
| Mixed, end | 42 | 10 | 19 | 22 / 30 | 0 / 5 | $2,099 | $3,099 |
| Housing-heavy, start | 53 | 13 | 20 | 24 / 27 | 0 / 3 | $1,053 | $29,609 |
| Housing-heavy, end | 53 | 13 | 20 | 19 / 19 | 1 / 3 | $2,030 | $10,917 |

The housing-heavy neighborhood finished with every available job filled, yet had five fewer workers on those payrolls. Reading the number of open positions alongside the employment ratio makes that loss visible. Cash reconciled at all 22 sampled closes. These are two layouts on one seed. They do not measure a causal effect of street appearance.

## Verification

[Edit Mode checks](../Assets/Scripts/StreetChecks29.cs) run as Haven.StreetChecks23.Phase29 and Haven.StreetChecks23.Decade29. The latter writes decade.csv in TIDE29. Both use graphics-disabled batch mode. The [decade run](../Build/Block29/Decade29.log) uses an inactive fixture. The [geometry and history checks](../Build/Block29/Phase29.log) include near and far repaint checks, corner continuity, tapered and rectangular plots, a full history reload and the long-term monthly retention limit.

Both the editor and player C# configurations compiled. The twelve survey cases produced ten gardens with beds and six terraces. All three era boundaries passed. Rewind rebuilt 81 sampled days across four years exactly. The 40-year archive retained 241 records per neighborhood in the four-neighborhood test.

The game was kept closed. Appearance, moving pedestrian clearance, screen fit, frame cost and interaction with the comparison buttons still need a player review.
