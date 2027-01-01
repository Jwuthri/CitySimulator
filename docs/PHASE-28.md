# Tidehaven · Phase 28 · 199–206

**Can someone who needs work fill this opening and get to the first shift?** Start at either roof warning, pick a home and an employer on the map, compare waiting with one change, then come back to see who went to work. Keep the street visible and use the existing building and employee cards.

This follows [Phase 27](PHASE-27.md) in the normal city builder. The [regional campaign](PHASES-22-30.md) has separate numbering.

## Implementation and checks

Items 199–206 are implemented. The [Edit Mode results](../Build/Block28/Results.md) trace both workers from the two lost jobs to the same school. All 96 monthly controls match Phase 27. A separate manual hire attended 83 of 90 shifts. Live input, layout, camera return and full player saves remain unverified.

- Choose **Find work** or **Find staff** from a roof alert or the building’s **Why** card. On a mixed building, the shop staff row opens the employer side.
- Pick a highlighted address or use the arrows. Select a name or workplace to locate it. The time shown is a one-way estimate. Clearing the automatic threshold does not guarantee selection.
- **Review offer** shows pay and staffing at both doors. A transfer may leave the previous employer empty. **Wait** leaves the decision unmade.
- Follow-up is on by default for a new case while space remains in the eight-address street list. An existing follow-up is protected unless replacement is selected. Reopen it from the workplace’s **Why → Follow hire**. It records the first shift and the 30- and 90-day results.

The original comparison and acceptance criteria follow.

## The question left by Phase 27

I summed the jobs across the same 20 addresses in the [door records](../Build/Block27/doors.csv) and compared them with the [city totals](../Build/Block27/comparison.csv) for the mixed four-lot town, run 4, left alone.

| Day after purchase | Occupied frontage | Filled jobs on the two streets | Employed residents citywide | Population |
|---:|---:|---:|---:|---:|
| 210 | 309 m | 26 | 29 | 49 |
| 240 | 268 m | 24 | 29 | 49 |
| 720 | 268 m | 23 | 28 | 49 |

Shop 126699 became vacant with 58% fire damage. Industrial site 127217 returned to market. Each lost one filled job between days 210 and 240. Neither change proves there is an open position to fill. The two measures also count different things. We cannot tell whether the same residents stayed employed, changed jobs or left town. Even the [paid repairs](../Build/Block27/Results.md) recovered no extra frontage by day 720.

That makes this street a useful test of when **to withhold hiring advice**. For the opposite case, [LaborChecks.Access](../Assets/Scripts/Simulation/LaborChecks.cs) already defines a connected street with eight jobseekers and open posts too far away for the pay. It also defines shorter journeys, disconnected roads and people who become willing to travel farther after waiting. Use those cases before changing any economic rules.

## What remains after comparing the reference with the code

Reviewed the [README](../Citystate%20Metropolis/README.md), all 100 screenshots across 17 topics, 20 archived Tidehaven views and current source. The reference covers one early build. The two warnings appear at different times. They show the advice a player receives. Pairing specific residents and employers and checking later outcomes are Tidehaven proposals. Our [archived alerts](../Build/StreetToolsFinal/AzureAlerts.png) and [hiring view](../Build/StreetToolsFinal/Candidates.png) predate Phase 27, so current visual quality remains unverified.

| Reference evidence | Current Tidehaven behavior | Remaining gap |
|---|---|---|
| [Homes seeking work](../Citystate%20Metropolis/images/08-problem-icons/unemployment-tooltip_09m12s.jpg) and [missing workers](../Citystate%20Metropolis/images/08-problem-icons/missing-workers-tooltip_45m48s.jpg) suggest jobs, homes, roads or transit. | [ProjectStatus](../Assets/Scripts/Simulation/ProjectStatus.cs) picks a priority warning. Both employment warnings in [ProblemPins](../Assets/Scripts/ProblemPins.cs) lead to general facts. Parking already opens a relevant tool. | Give both warnings a direct next step and explain when adding buildings would miss the problem. |
| [Home and workplace jumps](../Citystate%20Metropolis/images/14-citizens/jump-to-home-or-work_40m06s.jpg) and [commute on the map](../Citystate%20Metropolis/images/14-citizens/commute-on-map_40m24s.jpg) connect people to places. | [CommutePanel](../Assets/Scripts/CommutePanel.cs) summarizes existing flows. [StaffActions](../Assets/Scripts/StaffActions.cs) lists candidates by workplace. [WorkforcePanel](../Assets/Scripts/WorkforcePanel.cs) reports distant jobseekers citywide. | Start from a person without a job and show which openings could work, or reverse the search from a door. |
| [Staff and school capacity](../Citystate%20Metropolis/images/07-services/service-panel-capacity-expand_46m36s.jpg) and [staffing detail](../Citystate%20Metropolis/images/07-services/service-panel-tooltip_46m06s.jpg) make hiring consequential. | School and waste offers already preview some losses. [StreetCrew](../Assets/Scripts/StreetCrew.cs) tests up to two yard hires. Other offers can simply suggest adjusting pay after hiring. | Show both workplaces before moving a worker, especially the last worker on a shift. |
| [Transit service](../Citystate%20Metropolis/images/15-transit/line-table_55m54s.jpg) and [historical indicators](../Citystate%20Metropolis/images/10-stats/stats-history-and-social-ladder_44m12s.jpg) give context for a change. | [StreetTrace](../Assets/Scripts/StreetTrace.cs) follows booked trips and absences. [FrontageHistory](../Assets/Scripts/FrontageHistory.cs) keeps counts by door. | Follow one decision through attendance and turnover. A workplace can replace someone without changing its headcount. |

The original gap table predates [budget controls](../Assets/Scripts/Budget.cs), [service controls](../Assets/Scripts/ServicePanel.cs), [junction lanes](../Assets/Scripts/Transport/LaneConnections.cs), [map generation](../Assets/Scripts/MapDesigner.cs) and the [parcel tools](../Build/ParcelTools/ToolsDiagonal.png). Keep them. Revisit [street materials and skyline variety](../Citystate%20Metropolis/images/17-final-city/downtown-and-rows_58m36s.jpg) with fresh matched views when approved. A [country GDP ranking](../Citystate%20Metropolis/images/02-hud/gdp-ranking_48m30s.jpg) still needs a dated dataset and comparable economic units. Both can wait.

## Build order

### 199 · Open the right question from each roof · S–M

Add **Find work** at a home and **Find staff** at a workplace. Start with the selected door's jobseekers or its filled, reserved and locally open posts. Keep on-duty staff separate. Show both sides on mixed sites even if another warning has priority. Offer the same entry from the street's **Why** card and return to the same group and camera.

**Pass** — A school with a higher-priority warning still exposes staffing. A fully staffed night shift is never shown as a daytime vacancy. A listed industrial site opens its listing, and an inactive damaged site opens the relevant recovery action.

### 200 · Explain who can take an opening · M

Reuse [Staffing](../Assets/Scripts/Simulation/Staffing.cs) for eligibility, local vacancies and a short explanation when the list is empty. Distinguish disconnected streets, utilities, bankruptcy, regional reservations, temporary absence from the labor market and an existing job. Separate transfers from new hires. Explain manual hiring mode without treating it as a closed workplace.

**Pass** — Each displayed candidate can reach the existing offer review. Recheck the original employer and opening on confirmation. A stale offer changes nothing. A group with eight seekers and one opening shows eight candidates for one post.

### 201 · Compare homes and workplaces on the map · M–L

From either end, highlight the other end on the employment layer. Select one resident and one workplace, with a small strip for cycling choices, swapping direction and returning. Use [CityInsights](../Assets/Scripts/CityInsights.cs) and existing location jumps. Show a reason for a blocked nearby choice. Cache results for the selection and simulation revision, avoiding a citywide search every frame.

**Pass** — Selecting the same pair from either end gives the same answer. Count a mixed-use address once per role. Changing a road or filling the post invalidates the result. Back restores the original selection.

### 202 · Show why an automatic match might fail · L

Put estimated one-way minutes and offered monthly pay beside the selected pair. Reuse the zone times in [CommuteFlows](../Assets/Scripts/Simulation/CommuteFlows.cs) and the pay, experience and search-duration rules in [LaborMarket](../Assets/Scripts/Simulation/LaborMarket.cs). Explain whether the trip clears the automatic threshold. Keep competition for posts and voluntary [job changes](../Assets/Scripts/Simulation/JobChoice.cs) separate. A manual offer can be valid even when automatic matching would skip it.

**Pass** — Distinguish a disconnected road, a connected trip too long for the pay, a suitable but contested opening and a confirmed hire. Reproduce the access fixtures including the effect of waiting. Label zone times as estimates. Never draw a booked journey before one exists.

### 203 · Show what both workplaces gain and lose · M

Extend the existing offer review with **Wait**, **Hire** or **Transfer** as applicable. Show person, pay, staffing before and after at both doors, and any supported change to staffed capacity or upkeep from Catalog. Flag a source left empty. Keep household pay, business costs and city spending separate. Where only a headcount is known, show that.

**Pass** — Moving a teacher shows the seats at risk. Moving the last shop worker highlights the source shop. A transfer adds zero employed residents at the instant of transfer. Cancel leaves both doors untouched.

### 204 · Follow the first shift and fix the actual obstacle · M–L

After hiring, keep the pair selected through the next scheduled shift. Use the existing attendance record and trip trace. Distinguish off duty, absence, a failed booking and arrival. Link directly to an affected line, parking editor, street connection or hiring control only when supported by the evidence. Preserve normal quotes and confirmation. A missed shift alone gives no reason to build transit.

**Pass** — A denied trip with a successful fallback counts as an arrival if attendance confirms it. A missed connection opens the implicated service. An off-duty employee generates no warning. Returning from a tool restores the pair and any pending follow-up.

### 205 · Check who stayed after 30 and 90 days · M

Extend the bounded [StreetWatch](../Assets/Scripts/StreetWatch.cs) record for a selected case. Save identities, original workplaces, date, first shift result and small outcome summaries. Compare employment, attendance, pay and staffing at both doors. Keep citywide changes separate. Mark a move, replacement, closure or lost record explicitly. Start older saves with no invented history.

**Pass** — A replacement with unchanged headcount is visible. A rebuilt address cannot inherit a success. Saving before the first shift or between checkpoints preserves the result without duplicate reports. Unwatched residents need no new history.

### 206 · Compare one intervention with waiting · L

Extend the [Phase 27 study](../Assets/Scripts/StreetChecks27.cs) on Plains, seed 182. Recheck the mixed and residential-heavy four-lot controls at days 210, 240, 270, 330 and 720. Record when neither door warrants hiring. Separately fork the connected long-commute case from the same save into waiting and one available action. Add disconnected, reserved-post, transfer and missed-shift cases. Hold unrelated policies fixed.

**Pass** — Report the first shift and days 30 and 90 after the decision, identities retained or replaced, occupied frontage, employed residents, vacancies at both doors, service capacity, spend and recurring balance after debt. Reconcile cash and disclose neutral or worse results. Opening the comparison alone must match the untouched simulation.

## Delivery

Ship 199–202 together first. They answer the question before the player spends or transfers anyone. Then add 203–205 and use 206 to judge the result. Keep all changes on by default, preserve existing saves, use original Tidehaven controls and leave reference images outside shipped assets.

After launch approval, capture the same street from both warnings, the offer, the first shift and the reloaded outcome at 1280 × 720 with large text and 1600 × 960. Check pointer selection, map readability, cancellation and return focus separately from simulation checks.
