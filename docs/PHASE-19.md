# Tidehaven · Phase 19 proposal · 127–134

**Can I draw a street around a bend, tell who will build there, and see whether the neighbourhood works a year later?** Start with the decisions behind the map. Then return to the same addresses for construction, school places, everyday journeys and the city budget.

## What is still missing

I checked the [reference README](../Citystate%20Metropolis/README.md), all 100 reference screenshots, 66 Tidehaven captures and the current C# sources. The reference shows one early city. It establishes what the player could see, including demand, lots, journeys and staffing. The rules and tests below are proposals for Tidehaven.

The README's original gap list predates offices, loans, service expansion, problem signs, freeform sites, planting and staged purchases. Keep those systems. The [Phase 18 results](../Build/Phase18/Results.md) describe an earlier player build. Recheck its outcomes under the [group economy](GROUP-ECONOMY.md) before using them for balance.

| What the reference makes visible | What remains in Tidehaven |
|---|---|
| [Demand changes](../Citystate%20Metropolis/images/02-hud/demand-tooltip_19m00s.jpg) and [a street with homes and listings](../Citystate%20Metropolis/images/05-growth/row-houses-built-next-to-signs_27m36s.jpg) | The [nine-lot review](../Build/Phase18/1600/Eighteen119.png) already distinguishes one shop in review from eight blocked homes. The [compact tool](../Build/SurveyMap/DockBatch.png) and simulation can consider competing lots in different orders. A permit also precedes a builder winning work. |
| [Diagonal frontage](../Citystate%20Metropolis/images/04-zoning/lots-on-diagonal-road_22m48s.jpg) and [narrow back gardens](../Citystate%20Metropolis/images/04-zoning/narrow-lots-with-backyards_32m12s.jpg) | [Turns work](../Build/Phase18/1600/Eighteen121Curve1.png). A spare strip can remain open, but that gives the next house no garden. The year-long trial bought a right-angle site even in the case with diagonal neighbours. |
| [A steel frame](../Citystate%20Metropolis/images/05-growth/steel-frame-under-construction_20m00s.jpg) and [building scores](../Citystate%20Metropolis/images/06-buildings/panel-2-scores_18m06s.jpg) | [Construction stages exist](../Assets/Scripts/Architecture/Projects.cs). The [capture](../Build/Phase18/1600/Seventeen117Build.png) shows a slab. It leaves the fit of the frame, roof and final entrances on irregular sites unverified. |
| [A painted school](../Citystate%20Metropolis/images/07-services/school-lot-trees-painted_45m00s.jpg), [staff and seats](../Citystate%20Metropolis/images/07-services/service-panel-capacity-expand_46m36s.jpg) and [a mapped trip](../Citystate%20Metropolis/images/14-citizens/commute-on-map_40m24s.jpg) | Connect the purchase to pupils actually served and the effect on other facilities. In the previous walking test closing the passage changed **0 of 141** sampled shop route lengths. Its everyday value remains an open question. |

## Recommended build order

### 127 · Make competing lots agree across previews and simulation

[ZoneSurvey](../Assets/Scripts/ZoneSurvey.cs) and [RowReview](../Assets/Scripts/RowReview.cs) order proposals by address. [ZoneShares](../Assets/Scripts/Simulation/ZoneShares.cs) prioritises construction, then existing listings, then new ones, with local market share before address. Extend the ranked replay used by [OpeningOutlook](../Assets/Scripts/OpeningOutlook.cs) and [ProjectRevision](../Assets/Scripts/ProjectRevision.cs) to include the whole draft and existing applicants together.

**Pass** — Give two new lots unequal local demand and room for only one. Put the stronger one at the higher address. Include an older listing and active construction. With identical market inputs, reverse the drag and compare each allocation and refusal across survey, stage, revision and daily allocation. Check ties, save/load and a road joining two districts. Previewing spends nothing and reserves nothing.

### 128 · Explain who can actually start in the compact tool

Bring [Stage](../Assets/Scripts/StagedBlock.cs) into the [zoning dock](../Assets/Scripts/ZoneDock.cs) in one action. Keep the purchase total visible. Separate review, permit eligibility, deferred lots and actual starts. Show the limiting group or builder objection through [ProjectBoard](../Assets/Scripts/ProjectBoard.cs). Distinguish [builder interest](../Assets/Scripts/Simulation/NewBuildings.cs) from [crew and credit allocation](../Assets/Scripts/Simulation/Upgrades.cs).

**Pass** — Follow a shop from drawing to sign to construction. Let a repair win the last crew. Explain why the eligible shop waited, with the date of the decision. Avoid predicting a winner before the bids run. Keep selection, keyboard purchase and undo working.

### 129 · Fix a waiting street by cause

Extend [Street](../Assets/Scripts/BlockStreetView.cs) and [MarketFit](../Assets/Scripts/MarketFit.cs) beyond smaller listings. Compare leaving a site alone, reducing it, dividing it or fixing access. Recheck the whole street after each proposed change. For staff, customers, costs, prior failures or credit, show what must change and link to the relevant evidence.

**Pass** — On one street, fix an oversized home without promising a smaller shop will cure a staffing shortage. Show displaced applicants, changed titles, parking and fees. Require approval for divisions. Invalidate stale quotes and restore cash, rules and paint on undo.

### 130 · Follow a bend and give leftover land a purpose

Extend [CornerRow](../Assets/Scripts/CornerRow.cs) and [ZoneBatch](../Assets/Scripts/ZoneBatch.cs) with a continuous straight-to-diagonal stroke. Allow unequal widths and depths. Offer a legal adjoining yard, a public passage or an explicit gap. Keep the shop entrance and pinned boundaries fixed.

**Pass** — Buy on the diagonal itself. Draw in both directions past an occupied neighbour and an acute corner. Check ownership, buildable area, doors, parking, trees and fences after reload. A yard follows its title and creates no extra listing. Reject disconnected arms.

### 131 · Show the planned building becoming an occupied address

Keep the same outline, setbacks and entry through excavation, framing, inspection and occupation. Use [lot plans](../Assets/Scripts/Architecture/LotPlans.cs) and existing construction progress. Show the first occupants or staff and the local factors affecting the next upgrade. Keep household income separate from height.

**Pass** — Capture one narrow home, one corner shop and one larger irregular site from fixed cameras through each stage. Orbit the roof at completion. Check for overhang onto neighbours, floating fittings, lost planting and repeated identical façades. Verify a waiting neighbour stays visibly for sale.

### 132 · Size the first school for the families moving in

Connect the painted site and [workforce controls](../Assets/Scripts/WorkforcePanel.cs) to [service outcomes](../Assets/Scripts/ServiceOutcomes.cs). Compare hiring, moving staff and expanding. Show nearby unassigned pupils, seats at current staffing, full capacity, monthly cost and coverage lost at the sending facility.

**Pass** — Hold the homes constant. Compare an understaffed school, a transfer and an expansion after 30 and 90 days. Count distinct pupils served across both schools. Preserve the site and paint. Show when more space alone helped nobody.

### 133 · Trace an ordinary trip from bay to door

Use [walking routes](../Assets/Scripts/Walking/WalkRoutes.cs) and the [loading curb](../Assets/Scripts/ServiceCurb.cs) to connect the selected door, time, booking and actual path. Keep the public entrance estimate separate from an assigned bay. Phase 18 measured 49 m and 68 m from different origins.

**Pass** — Find a scheduled traveller whose route can use the new passage. Replay the same departure with it open and closed, plus an unaffected control. Show any detour or failure. For a delivery, record the handoff or missed stop with the curb blocked. A passing van alone proves neither.

### 134 · Compare two years on the same street

Repeat the [original comparison](../Build/Phase18/player1600.csv) on both junctions. Keep a no-build control and compare immediate, staged and repaired purchases under matching debt, tax, seed and access conditions. Run forced conflicts separately. Record days 30, 90, 360 and 720.

**Pass** — Reconcile occupied frontage, residents, jobs, pupils, visits, walking trips, vacancies and cost per occupied address. Separate local outcomes from city operations, debt service and cash. The previous standard staged run housed 152 versus 52 for immediate purchase at equal spend, yet the city still lost $111 a month after debt. Report reversals as well as gains. Use these historical numbers to explain what changed and why.

## Delivery checks

Build one item at a time, enabled by default. Use the shared Mac player and temporary cities. For each item capture the player at 1600 × 960 and 1280 × 720 with large text, exercise the visible controls, compare simulation results and load an older save. Keep reference material out of the game. Defer new city rankings and extra map modes until this street works end to end.
