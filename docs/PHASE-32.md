# Tidehaven · Phase 32 · School instruction and first jobs · 231–238

**What did the school actually deliver?** A mayor should be able to pick a home, see what limited a child's education, compare remedies at the school and follow the result through a first job.

This follows [Phase 31](PHASE-31.md) in the ordinary city builder. The [large-city benchmark](PHASES-31-33.md) has separate numbering.

## What changed

| Item | Where to look | How to read it |
| --- | --- | --- |
| 231–232 | School → **On site** and staff efficiency | Rated seats describe the building. Funding limits the posts, hires supply 24 seats each, and teacher output determines how much of the day's attendance becomes instruction. The leading measured loss suggests a response. Children in medical care keep their seats. |
| 233 | Block → street → **School age** and **Layers → Education** | Choose a pupil at this address. The trip, assigned school and lesson share follow that resident ID. Site quality and funding give context. Reach stays on the ground. Staff columns use rated posts, while home columns divide lessons by all children aged 6–17, including children without a seat. A home without children has no column. |
| 234 | Classroom options, staffing offers, block costs and second-site placement | Compare the same queue against local funding, expansion, a hire, a transfer or another site. Admission bounds assume available staff. Changes to existing lessons hold attendance fixed. Estimates precede reassignment. Transferring a teacher removes 24 staffed seats at the source. |
| 235 | **Track waiting** or make a decision, then open the alert journal → **Service outcomes** | The latest school decision replaces the previous study. Review opening and days 30, 90 and 360 after opening. Cumulative figures start at the decision, including construction. “Here” means the target site. The group includes the source queue, its classmates and any donor class. Moves and school switches can overlap. A missing ID is distinct from reaching 18. After one year only summaries remain. |
| 236 | [Career](../Assets/Scripts/Simulation/Workforce.cs) and [save tables](../Assets/Scripts/LargeCitySave.cs) | At settlement each attending child receives the accepting school's delivered share, rounded to the nearest 1/65,536 day. Refreshes earn nothing. Older attendance remains credited and carries an asterisk where classroom detail is unavailable. JSON uses additive fields. THB3 adds two integer columns and reads THB1 and THB2. |
| 237 | Resident → merit line → company review, and Education score breakdown | Each 30 completed equivalents gives one first-job practice shift, capped at 10. Every four equivalents give one merit point. The weekly review still needs merit, room in the pay band and enough profit. Individual contracts and manual company terms block automatic promotions. The education score, stars and GDP formulas are unchanged. |

## 238 · Edit Mode results

The [pre-change replay](../Build/Block32/prior/decade.csv) and [post-change replay](../Build/Block32/decade.csv) matched all 22 annual records from Phase 31, including cash. These annual totals cannot establish what individual pupils received.

[School checks](../Assets/Scripts/StreetChecks32.cs) start each choice from one serialized town. One school has 24 enrolled and 13 waiting, another has 19 enrolled. The two existing schools use manual hiring. The new site can recruit automatically. The fixture applies site edits directly and charges catalogue prices. It releases an industrial employer to hire on day 60 when 12 pupils reach working age.

| Choice | City lessons by day 30 | Day 90 | Day 360 | Graduates ever hired by day 360 / 12 | Employed residents | Households over 30% | City cash |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Wait | 1,181 | 3,418 | 8,790 | 7 | 63 | 37 | $86,405 |
| Hire | 1,772 | 5,165 | 15,540 | 12 | 64 | 38 | $87,465 |
| Transfer | 1,167 | 3,369 | 8,739 | 7 | 63 | 37 | $86,402 |
| Restore funding | 1,181 | 3,418 | 8,790 | 12 | 68 | 43 | $92,322 |
| Expand | 1,181 | 3,418 | 8,790 | 7 | 63 | 38 | $84,976 |
| Second school | 1,741 | 5,394 | 14,147 | 12 | 78 | 38 | $95,748 |

The final four columns refer to day 360 after the decision. The second school opened on day 9. Its one-year study closes on day 369. The [18 observations](../Build/Block32/schools.csv) also give scheduled outbound pupil minutes, payroll, entry credit, donor lessons, costs and debt. Divide schoolCost30 by 30 for accrued upkeep across the affected sites. Cohort totals include 19 extra pupils in the transfer case, so use the **city** totals to compare choices.

* A transfer cleared the original queue but put all 19 donor pupils on a waiting list. By day 360 the city had delivered 51 fewer lessons than waiting. Expansion cost $1,266 upfront and added no instruction. Hiring produced the most lessons in this town, with one more household over the housing burden threshold than waiting.
* On day 30 under waiting, pupil 4 had attended 30 times and received 23.54 equivalents. The previous rule would already have offered one shift. The new rule offered zero. At first hire each graduate who found work received one shift. None met promotion eligibility at these checkpoints. Employment and household differences include changes in staffing, new residents and other simulation decisions.
* The [longer mobility regression](../Build/Block32/Wealth32.log) separately checks stable household membership, pay changes and payroll. In its larger jobs scenario 144 workers advanced a pay band and 739 households gained at least 10% income. These count different events in a separate synthetic cohort.

### Verification limits

The [school test log](../Build/Block32/Phase32.log) covers six uninterrupted branches and six matching replays reloaded on day 45. Each pair matched at all three checkpoints. City debt and unexplained cash were zero in all 18 observations. A separate fixture placed children at one address in two classrooms, then checked tuition exclusion, absence, removal and an unreachable home. Synthetic employer checks covered a full band, low profit, individual contract and manual terms.

For the 60-person checkpoint without map tiles, writing the same metadata with the THB2 and THB3 column layouts took 8,473 and 8,505 bytes. Adding the active 56-pupil transfer study took the latter to 8,915 bytes. Its JSON grew by 1,965 characters relative to an empty study. These are small fixture measurements. Mean simulation step times across the six uninterrupted runs ranged from 5.92 to 7.33 ms in a shared, graphics-disabled Editor with Burst compilation disabled. They include the rest of the daily simulation. They do not measure a player frame or isolate the overhead of instruction.

Player and Editor C# compilation passed. No Play Mode, player launch, screenshots or visual checks were performed. In particular, the pupil controls, narrow layouts, journey overlays and camera return still need an interactive review.

## Original findings

In the archived Tidehaven [school view](../Build/Phase20/1280/141-School.png), one teacher staffed 24 seats. All 24 pupils attended, the school could deliver 21 full lessons and 13 more pupils were waiting. In the [expanded view](../Build/Phase20/1280/141-Expanded.png), rated seats rose from 432 to 480. The school still had one teacher, 24 attending and 21 effective seats. The waiting count also changed, so these pictures alone cannot measure the effect of expansion.

Before Phase 32, the following rules applied. [Enrollment](../Assets/Scripts/Simulation/LaborMarket.cs) uses hired teachers × 24. [Operations](../Assets/Scripts/Simulation/Operations.cs) counts actual attendance and derives instruction capacity from crew output. [Career.Complete](../Assets/Scripts/Simulation/Workforce.cs) awarded an enrolled child outside medical care a full school day regardless of instructional capacity. That day counted toward first-job experience and [promotion eligibility](../Assets/Scripts/Simulation/Promotions.cs). The [education score](../Assets/Scripts/Simulation/CitySim.cs) averages enrollment and residential coverage when there are school-age children. It cannot tell these two classrooms apart.

The choice was whether to hire, transfer, expand or improve access. [Phase 28](../Build/Block28/Results.md) already followed two workers to a school, taking it from 24 to 72 staffed seats. [Phase 31](../Build/Block31/choices.csv) showed how the same employment total can hide different outcomes for firms. Neither measured how much instruction those pupils received.

## Reference audit before implementation

I reviewed the [local README](../Citystate%20Metropolis/README.md) and all 100 frames across its 17 topics, then inspected the school and advice frames at larger size. They document one early build. They establish visible features, not hidden formulas. The links below are for internal review only.

| Reference evidence | Tidehaven before Phase 32 | Gap at the time |
| --- | --- | --- |
| [Capacity tooltip](../Citystate%20Metropolis/images/07-services/service-panel-tooltip_46m06s.jpg) and [expanded controls](../Citystate%20Metropolis/images/07-services/service-panel-capacity-expand_46m36s.jpg) show 51 staff and 510 places, then 57 and 570 in the main readout. | [ServicePanel](../Assets/Scripts/ServicePanel.cs) already distinguishes staffing and expansion. [Workforce](../Assets/Scripts/Simulation/Workforce.cs) records absence, training, fatigue, pay, morale and course losses. | Explain why effective teaching can fall below attendance. Keep Tidehaven's 24-seat rule. The second frame's title and main figures disagree, so do not infer exact timing. |
| [Quality detail](../Citystate%20Metropolis/images/07-services/service-panel-quality-scores_46m48s.jpg) shows funding, site, capacity, travel and social context for a selected pupil. [Advice](../Citystate%20Metropolis/images/12-milestones/headlines-advice_43m00s.jpg) connects schooling to skilled jobs. | [AssignedServices](../Assets/Scripts/AssignedServices.cs) checks admission, fees and catchment. [SiteScore](../Assets/Scripts/SiteScore.cs) rates layout, planting and access. [BlockStreetView](../Assets/Scripts/BlockStreetView.cs) finds pupils and schools. | Put these readings together for the actual pupil and accepting school. Separate measured teaching losses from context. No income penalty or invented effect of landscaping on grades. |
| [Education overlay](../Citystate%20Metropolis/images/11-overlays/education-bars_41m06s.jpg), [milestones](../Citystate%20Metropolis/images/12-milestones/goals-progress_48m06s.jpg) and [mobility history](../Citystate%20Metropolis/images/10-stats/stats-history-and-social-ladder_44m12s.jpg). | [SurveyLayers](../Assets/Scripts/SurveyLayers.cs) draws staffing columns at schools. [StreetWatch](../Assets/Scripts/StreetWatch.cs) colors homes by reach. [Goals](../Assets/Scripts/Goals.cs) graphs up to 240 monthly scores. | Show outcomes at homes, including children without a provider. Follow learning through job entry without promising a promotion. |
| [Painted school](../Citystate%20Metropolis/images/07-services/school-lot-trees-painted_45m00s.jpg), [finished school](../Citystate%20Metropolis/images/07-services/school-built_45m30s.jpg) and [worker shortage](../Citystate%20Metropolis/images/08-problem-icons/missing-workers-tooltip_45m48s.jpg). | [FacilityCompare](../Assets/Scripts/FacilityCompare.cs), [StaffActions](../Assets/Scripts/StaffActions.cs) and [ServiceOutcomes](../Assets/Scripts/ServiceOutcomes.cs) cover reachable seats, transfers and a 30-day queue trial. | Show the change for existing pupils as well as new admissions, including any loss at the school giving up a teacher. |

## Original plan and acceptance criteria

### 231 · Reconcile one school day · S

Build one daily reading from the existing accepting-school roster and operations report. Show rated seats, funded limit, staffed seats, enrolled, present, capacity for full lessons and waiting. Count children with no reachable school separately. Define delivered lesson equivalents as the smaller of attendance and nonnegative teaching capacity.

**Pass** — With 24 attending and capacity for 21, show three lesson equivalents short. Keep 13 waiting separate. With 18 attending, show 18 delivered. Zero attendance has no delivery percentage. Reconcile pupils across overflow schools without double counting siblings.

### 232 · Explain the shortfall on the school card · M

Extend [SiteOperations](../Assets/Scripts/SiteOperations.cs) and [WorkforcePanel](../Assets/Scripts/WorkforcePanel.cs). Show whether the constraint is access, budget, vacancies, attendance or crew output. Give the leading measured reason and one relevant action. Show clinical absences separately from a denied seat. Explain any rounding in equivalent seats.

**Pass** — Two equally staffed schools can deliver different amounts. An absent teacher reduces output. Raising the physical limit without hiring does not promise additional lessons.

### 233 · Trace a pupil from home to the accepting classroom · M

The current family card can select the first school-age child but retain the last enrolled sibling's school and walking route. Key the displayed route and provider to the selected resident ID. Keep the controls on the map. Reuse [StreetTrace](../Assets/Scripts/StreetTrace.cs), [ServiceLookup](../Assets/Scripts/Simulation/ServiceLookup.cs) and the Education layer. Let players switch between reach, staffing and instruction at homes. Show the selected child's actual route, travel time, admission reason, site context and classroom reading. Preserve the camera and selected family on return.

**Pass** — Distinguish no children, no reachable school, tuition exclusion, full classrooms, an alternate school and a pupil absent for care. Two children at the same address can have different providers. Label the direction and denominator of every map scale.

### 234 · Compare the remedies before paying · M

Use the current service options and [block estimates](../Assets/Scripts/BlockOutlook.cs). Compare waiting, funding a post, hiring, transferring, expanding and a second site for the same group of children. Quote upfront cost, monthly city cost, new admissions, possible extra lessons for enrolled pupils and losses at the source. Show a range or an unknown result when staffing is uncertain.

**Pass** — Reproduce the archived [hire](../Build/Phase20/1280/141-Hire.png) and [transfer](../Build/Phase20/1280/141-Transfer.png) distinction. A transfer can put 24 seats at risk elsewhere. Expansion alone adds no teacher. Recheck eligibility at purchase and keep previews free of side effects.

### 235 · Follow the original pupils after a decision · M

Extend the existing 30-day trial to retain opening, 30, 90 and 360-day results for the original waiting pupils and the affected classrooms. Record delivered lessons over time, travel, actual cost, transfers, pupils served elsewhere, new arrivals, moves, age-outs and missing records separately. Keep compact totals and only the identities needed for active trials.

**Pass** — An empty queue caused by families leaving is visible. Moving children between schools cannot create a citywide gain. A changed tenant or rebuilt site cannot inherit an earlier school's trial. Save and reload midway and reconcile the same children.

### 236 · Carry delivered instruction into career progress · L

Keep attendance days intact. Add a separate cumulative measure of instruction. For a first implementation, share a shortfall proportionally among attendees, carrying fractions across days. Apply the result once at settlement using the same day's roster. Feed completed equivalents into the existing entry-credit and merit rules. Preserve existing thresholds and avoid applying teacher losses twice.

**Pass** — Eight identical 21-of-24 days yield seven equivalent lessons per attendee regardless of roster order. A fully served day earns one, an absence earns zero. Verify both [retained](../Assets/Scripts/Simulation/LaborMarket.cs) and [reassigned](../Assets/Scripts/Simulation/DailyLife.cs) residents. Preserve earned credit on migration, mark older detail unavailable, and version the [large-city save](../Assets/Scripts/LargeCitySave.cs) alongside ordinary saves.

### 237 · Explain the path from school to earnings · M

Show attendance, delivered instruction, entry credit and the next eligibility threshold on the existing resident card. On the scorecard show measured instruction alongside access and enrollment. Keep the current star and GDP formulas for this phase so changes in career outcomes can be isolated. Link employer decisions to [Phase 31's review](../Assets/Scripts/BusinessHealth.cs).

**Pass** — A qualified worker can still be blocked by a full pay band, the firm's margin, a player contract or manual company terms. Explain the actual blocker. The current manual-pay path skips automatic promotions. The pay preview mentions competitive exits only. Show both consequences before applying a rate. Distinguish an individual promotion from a household crossing a wage threshold.

### 238 · Replay the choices and check the trade-offs · L

Extend [StreetChecks31](../Assets/Scripts/StreetChecks31.cs) and [FortuneChecks](../Assets/Scripts/Simulation/FortuneChecks.cs). Before changing career credit, reproduce the [22 archived annual rows](../Build/Block31/decade.csv). After item 236, identify the first divergence and trace it to a changed credit or downstream decision. Use a controlled overcrowded school and near-graduation cohort if the ordinary towns lack enough pupils.

**Pass** — From the same save compare waiting with the eligible options at 30, 90 and 360 days. Follow graduates through a first job and promotion eligibility. Report cumulative lessons, pupil travel, donor losses, employment, pay, household burden, cash and debt. Verify zero unexplained cash, save continuity, repeatability, storage growth and settlement cost. Report neutral or harmful results too. Use Edit Mode for data checks. Leave visual verification for an authorized player review.

## Other gaps and priorities

* **School types** are a separate design decision. [Catalog](../Assets/Scripts/Catalog.cs) names five designs with differences in scale and admissions, while the main assignment path still serves ages 6–17 together. A true preschool, secondary and university progression needs age-specific demand, routes, staffing and a migration plan. The reference frames do not establish those rules.
* **City comparisons and inflation** remain open. I found no ordinary-builder equivalent of the [country comparison](../Citystate%20Metropolis/images/02-hud/gdp-ranking_48m30s.jpg). [Treasury](../Assets/Scripts/Simulation/Treasury.cs) pays reserve earnings but I found no separate inflation adjustment to idle municipal cash. Define compatible units and a comparison year before ranking real economies. Test inflation separately from learning outcomes.
* **The original gap table is dated.** [Parcel editing](../Assets/Scripts/ParcelToolbar.cs), [terrain work](../Assets/Scripts/EarthTools.cs), [roof styles](../Assets/Scripts/Architecture/BuildingStyle.cs), [problem markers](../Assets/Scripts/ProblemPins.cs) and [bus costs](../Assets/Scripts/LineCosts.cs) already exist. Bus cost per boarding includes transfers. Label any future unique-passenger figure separately. The [street reference](../Citystate%20Metropolis/images/17-final-city/downtown-and-rows_58m36s.jpg) still warrants matched views before prioritizing material or HUD changes.

No player was launched for this audit. The archived Tidehaven views are historical evidence. Current visual quality and interaction remain unverified.
