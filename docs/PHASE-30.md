# Tidehaven · Phase 30 · Neighborhood jobs and household outcomes · 215–222

**Can a neighborhood lose jobs while every opening is filled?** Start in **City history → Compare**, find the month and affected buildings, then return to today to decide whether to act. Keep this on the existing map and cards.

This follows [Phase 29](PHASE-29.md) in the ordinary city builder. The [regional campaign](PHASES-22-30.md) uses separate numbering.

## How to use the comparison

Choose **1 mo**, **1 yr** or **10 yrs** and step through the ending months. The two dates above the figures show the actual interval. Click either date to see that map when available.

* **Jobs** gives the neighborhood totals. The sector tabs filter changed addresses. Use the lower arrows to pick a change, then **Before** and **After** to see the two maps. The signs show staff gains and losses, or changed posts when staff stayed level. A replacement records both the outgoing and incoming employer even when the net change is zero. **Any** means the business can serve either market.
* **Workers** counts people at home and distinguishes commuters. Local workers and commuters into the neighborhood include public services. Only private business positions count in **Jobs**.
* **Wages** compares two snapshots of households with three consecutive settlements in the area. A sustained jump from low to high counts once. Pending households include new arrivals. Avoid adding the two snapshots together because they can overlap.
* **Housing** shows the share of households under pressure at each date. Only recorded moves, evictions and departures contribute to displacement during the interval.
* Follow the current hiring, business or housing link to leave history. **Back to comparison** restores the selection, dates and camera while the records are still available.

The [monthly records](../Assets/Scripts/Simulation/LocalWork.cs) retain address changes for 24 months. [Neighborhood history](../Assets/Scripts/Simulation/Neighborhoods.cs) retains ten years of monthly totals and older quarters. Older saves retain their original totals. Missing rosters, gaps and shorter intervals are marked. A comparison of two closes cannot establish the order of events between them or identify every worker who changed jobs.

## What happened in neighborhood 120

Both layouts reproduced the [22 annual observations](../Build/Block30/decade.csv) from Phase 29. The [monthly ledger](../Build/Block30/months.csv) resolves the housing-heavy town's last year.

| Day | Filled / posts | Employed residents | Changes |
| ---: | ---: | ---: | --- |
| 3270 | 24 / 27 | 32 | Three vacancies |
| 3300 | 24 / 27 | 32 | One firm lost a worker and another gained one |
| 3480 | 23 / 23 | 32 | Lot 122617 lost four staff and four posts. Two other firms gained three staff between them |
| 3510 | 22 / 23 | 31 | Lot 122617 lost one more worker |
| 3600 | 22 / 23 | 32 | Resident employment recovered |
| 3630 | 19 / 19 | 32 | Lot 122617 closed, removing three filled posts and one vacancy |

The area lost five filled positions and eight posts. Vacancies fell from three to zero. Employed residents ended the year unchanged. Two of thirteen households were paying over 30% at the end, up from one.

### One decision before the first decline

The [decision records](../Build/Block30/decisions.csv) compare waiting with recruiting one eligible person, starting from the same save. The first monthly decline came well before the last year. Both towns had an eligible transfer. The columns below show waiting → transfer. Resident employment, housing burden and displacement were equal across those two branches at each checkpoint.

| Town and decision day | Days later | Filled / posts | Residents employed | Burdened | Displaced | City cash | Staff at source |
| --- | ---: | --- | ---: | ---: | ---: | --- | --- |
| Mixed · 360 | 30 | 22/28 → 22/29 | 23 | 0 | 0 | $21,619 → $21,619 | 8 → 7 |
| Mixed · 360 | 90 | 22/27 → 22/27 | 23 | 0 | 0 | $21,034 → $21,034 | 7 → 7 |
| Mixed · 360 | 360 | 21/29 → 21/29 | 22 | 1 | 0 | $18,445 → $18,445 | 6 → 6 |
| Housing-heavy · 300 | 30 | 25/27 → 27/27 | 31 | 0 | 0 | $25,934 → $25,955 | 3 → 2 |
| Housing-heavy · 300 | 90 | 25/27 → 27/27 | 31 | 0 | 0 | $25,223 → $25,286 | 3 → 2 |
| Housing-heavy · 300 | 360 | 25/27 → 27/27 | 31 | 1 | 0 | $24,854 → $25,108 | 3 → 2 |

In the mixed town, worker 4 moved from 122609 to 122603. The staffing difference faded by day 90. In the housing-heavy town, worker 13 moved from 123635 to 122609. After a year the city had $254 more and two more filled business positions, but the source still had one fewer worker. Neither run demonstrates a general benefit from transferring staff.

### Verification

[StreetChecks30](../Assets/Scripts/StreetChecks30.cs) ran in an isolated, graphics-free Unity editor session with Burst compilation disabled. The [run log](../Build/Block30/Phase30.log) records the checks. No player or Play Mode was used. The HUD, map pins and camera return still need a visual check.

* All 240 month-to-month changes reconciled for filled and total positions. All 22 annual rows matched byte for byte. The original uninterrupted runs and the waiting branches agreed on staffing, resident employment and burden at all six checkpoints.
* The saved comparison records round-tripped. Repeating each waiting branch from its save produced the same encoded history after 360 days. Version 1 histories retained their totals without inventing rosters. The existing 40-year check retained 241 records per neighborhood.
* In a separate test, a teacher crossed the neighborhood boundary to work at a shop. Immediately after the transfer the school had no staff, the destination counted one incoming worker, and resident employment at home stayed level. At 30 days the shop no longer employed the worker. The controlled rows report business posts in the home neighborhood and the two workplaces separately.
* At day 3630 the encoded neighborhood history grew from 2,100 to 3,104 bytes in the mixed town and from 1,900 to 2,564 bytes in the housing-heavy town. The full neighborhood recording step averaged 0.197 ms and 0.239 ms respectively across opening and 121 monthly closes. These measurements cover two small towns in a shared editor environment. They do not predict large-city performance.

## Original comparison

In [Phase 29's recorded run](../Build/Block29/decade.csv), the housing-heavy neighborhood ended with **19 of 19 business posts filled**. The same neighborhood started with 24 of 27 filled. It finished with five fewer staffed posts, eight fewer total posts and the same population. The mixed neighborhood shows a different pattern.

| Neighborhood 120 | Day 30 | Day 3270 | Day 3630 |
| --- | ---: | ---: | ---: |
| Housing-heavy · filled / total business posts | 24 / 27 | 24 / 27 | 19 / 19 |
| Housing-heavy · closed / total firms | 0 / 3 | 0 / 3 | 1 / 3 |
| Housing-heavy · people | 53 | 53 | 53 |
| Mixed · filled / total business posts | 23 / 40 | 22 / 30 | 22 / 30 |
| Mixed · closed / total firms | 0 / 6 | 0 / 5 | 0 / 5 |

The annual observations narrow the housing-heavy change to the last year. They cannot identify the month, the employer, the workers affected or the reason. A closed business drops out of the staffed and total post counts in [RecordNeighborhoods](../Assets/Scripts/Simulation/Neighborhoods.cs). A firm closing and another expanding could produce the same totals. A resident can also work across town.

## Reference audit

I reviewed the [reference notes](../Citystate%20Metropolis/README.md) and all 100 local frames. Their original gap table is dated. The screenshots document one early build and do not establish the underlying formulas. These links are for internal comparison only.

| Reference observation | Current Tidehaven code | Remaining opportunity |
| --- | --- | --- |
| [Score history](../Citystate%20Metropolis/images/10-stats/stats-history-and-social-ladder_44m12s.jpg) lists two separate upward income transitions and separate business markets. | [Goals](../Assets/Scripts/Goals.cs) graphs city scores. [BlockAccount](../Assets/Scripts/BlockAccount.cs) counts wage transitions for purchased rows. [CityInsights](../Assets/Scripts/CityInsights.cs) combines upward crossings on the map. | Bring those distinctions to one neighborhood over time. A change in average income can also reflect a change of residents. |
| [Mobility overlay](../Citystate%20Metropolis/images/11-overlays/social-mobility-bars_40m54s.jpg) and [household detail](../Citystate%20Metropolis/images/06-buildings/panel-2-scores-more_18m12s.jpg) connect an area to individual buildings. | [MapLayers](../Assets/Scripts/MapLayers.cs) has gauges and legends. [CityHistory](../Assets/Scripts/CityHistory.cs) compares seven rows across two dates. [FrontageHistory](../Assets/Scripts/FrontageHistory.cs) tracks changes for purchased rows over 24 closes. | Let a player select a change, see the addresses that contributed, and understand how much of the change is documented. |
| [Vacancies](../Citystate%20Metropolis/images/08-problem-icons/missing-workers-tooltip_45m48s.jpg), [unemployment](../Citystate%20Metropolis/images/08-problem-icons/unemployment-tooltip_09m12s.jpg) and [advice](../Citystate%20Metropolis/images/12-milestones/headlines-advice_43m00s.jpg) describe different problems. | [ProblemPins](../Assets/Scripts/ProblemPins.cs) and [JobSearch](../Assets/Scripts/JobSearch.cs) already open hiring from either side. [BusinessDirectory](../Assets/Scripts/BusinessDirectory.cs) lists recent closures. | Distinguish disappearing posts from vacancies before recommending a hire. Keep the selected place and dates when returning from a building. |
| [Lot controls](../Citystate%20Metropolis/images/04-zoning/single-lot-preview_05m54s.jpg), services and finance were major gaps in the original notes. | [ParcelToolbar](../Assets/Scripts/ParcelToolbar.cs), [SitePainter](../Assets/Scripts/SitePainter.cs), [WorkforcePanel](../Assets/Scripts/WorkforcePanel.cs), [Budget](../Assets/Scripts/Budget.cs) and [MapDesigner](../Assets/Scripts/MapDesigner.cs) already cover subdivision, painting, staffing, nine tax groups and seeded maps. | Leave these tools in place. Check their visual clarity and placement interactions in a future authorized player review. |

## Build order and acceptance checks

### 215 · Explain the change on the comparison card

Start with [CityHistory](../Assets/Scripts/CityHistory.cs) and the existing monthly records. Add a one-year shortcut alongside the decade view. Let the player select **Business jobs** to read filled, total and vacant posts plus the change in closed firms. Show actual dates and mark incomplete coverage. Replace the detail rows in place so the map stays visible.

**Pass** — For the housing-heavy case show five fewer filled posts, eight fewer total posts and vacancies falling from three to zero. Zero posts has no fill rate. A younger neighborhood shows its actual span.

### 216 · Account for gains and losses by employer

At each monthly close, compare business addresses with the previous close. Record changes in filled and total posts, with separate evidence for opening, closure, reopening, expansion, cuts, demolition and replacement. Reuse [firm events](../Assets/Scripts/Simulation/Businesses.cs) and the [frontage change pattern](../Assets/Scripts/FrontageHistory.cs). Keep a bounded 24-month change list and longer neighborhood totals. Record the business identity as well as the address. Never infer a past employer from the building standing there today.

**Pass** — Gross gains minus losses reconcile to both monthly totals. Test a closure and another employer expanding in the same month, a mixed-use storefront, a reused address and a save with no prior observations. Show any unexplained remainder.

### 217 · Find the affected doors on the map

Select a month or a change to locate gains and losses with signed counts and a short legend. Let the player switch between shops, offices and industry. Use [ZoneDemand](../Assets/Scripts/Simulation/ZoneDemand.cs) for market eligibility. Keep unrestricted employers identifiable instead of counting the same person in both basic and advanced markets.

**Pass** — A lost employer remains locatable on the earlier map. The later map identifies any replacement. For intervals outside address coverage, offer the recorded totals and a jump to a covered month. Never paint current jobs over old buildings.

### 218 · Separate residents from workplaces

Show how many employed residents work locally, travel out and work in public services. On the employer side show local hires and incoming commuters. Count unique people for resident employment and filled positions for payroll. Keep unavailable rosters explicit. Use [BlockAccount](../Assets/Scripts/BlockAccount.cs) and [JobSearch](../Assets/Scripts/JobSearch.cs) for existing definitions and navigation.

**Pass** — Follow a resident who changes to a job across the neighborhood boundary while staying in the same home. The original workplace loses a worker and resident employment stays level. Do not count a teacher as a private business post.

### 219 · Show who moves up or down

Extend the existing [earnings history](../Assets/Scripts/Prosperity.cs) and wage overlay. Show low-to-middle and middle-to-high changes separately, direct jumps and downward moves, with the eligible household count for each starting band. Keep the three-close confirmation rule. Distinguish continuing households from arrivals, departures and incomplete histories.

**Pass** — A better-paid newcomer can raise the average without producing a local promotion. A single unusual paycheck does not qualify. A direct jump counts once. Do not sum overlapping rolling windows as distinct households.

### 220 · Check whether households can stay

Bring the existing over-30% housing burden and insecure household counts into the comparison. Link the [neighborhood housing sheet](../Assets/Scripts/Housing/NeighborhoodSheet.cs) and [recorded displacement](../Assets/Scripts/Simulation/Gentrification.cs). Show household counts and rates at the two closes, then moves, evictions and departures over the selected interval where recorded.

**Pass** — A rise in average rent alone never becomes an eviction claim. Use household records for burden, distinguish a snapshot from events during a period and label missing history.

### 221 · Give one relevant next step

Use the same evidence in the existing headline, map selection and building card. For a current vacancy offer **Find staff**, for a resident seeking work offer **Find work**, for a closure show the firm history, and for rent pressure open the existing housing options. Offer a return to the comparison with the dates, filter and camera preserved. Recheck the target in the present before enabling any action.

**Pass** — A closed business with no posts never offers hiring. A player can inspect the historical address without changing the city. A replaced firm never inherits its predecessor's action.

### 222 · Replay both towns and test one decision

Extend [StreetChecks29](../Assets/Scripts/StreetChecks29.cs). Replay both seed-182 towns unchanged through day 3630 and compare all 22 archived annual rows. Sample monthly during the last year. Use a save before the first documented decline to compare waiting with one eligible action. If no action is available, record that outcome and exercise the action in a separate controlled case.

**Pass** — Reconcile every monthly change, verify the same results after reload, and report filled posts, resident employment, household burden, displacement and city cash at 30, 90 and 360 days after the decision. Report losses elsewhere, including a transfer that empties another workplace. Measure save growth and monthly processing time. A better staffing percentage by itself does not establish improvement.

## Scope and later work

Keep the ordinary city builder separate from Live Paris and regional campaign numbering. Preserve existing saves, add no feature flags and ship no reference images, text, visual assets or interface. Use an additive versioned record for new history. Keep old totals readable and mark the first reliable observation of each new series.

Two other gaps surfaced in the HUD and economy sections. The [country ranking](../Citystate%20Metropolis/images/02-hud/gdp-ranking_48m30s.jpg) remains a separate candidate once the units, comparison year and reference data are defensible. [Municipal accounts](../Assets/Scripts/MunicipalAccounts.cs) already pay interest on reserves. I found no corresponding loss of purchasing power on idle cash in [treasury settlement](../Assets/Scripts/Simulation/Treasury.cs). Defer that change until a separate balance study can isolate its impact on the two starting layouts.

[Street appearance](../Citystate%20Metropolis/images/17-final-city/downtown-and-rows_58m36s.jpg) also needs matched views of the Phase 29 build before prioritizing new materials or further geometry. No player was launched for this review.
