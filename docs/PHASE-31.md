# Tidehaven · Phase 31 · Business survival and recovery · 223–230

A shop can close while its whole workforce finds other jobs. Follow the people and the site separately in **Businesses → Closed**. This phase follows [Phase 30](PHASE-30.md) in the ordinary city builder.

## What changed

| Item | Where to look | What the figures mean |
| --- | --- | --- |
| 223 | **Businesses → In trouble** and the street card | The directory ranks addresses separately so a profitable chain cannot hide a loss at one branch. Low cash means the last week's loss or the current month's average loss, after at least three days, would consume the reserve within 14 days. This is a warning, not a countdown. |
| 224 | **Review costs and pay** | Compare the previous two months of sales, local order share, the weekly result, missed orders and today's sales and costs. The firm's main page still lists rivals. Falling share can accompany losses without proving what caused them. |
| 225 | **Layers → Insights → Productivity** | Select output, firm health or local demand. Demand uses the trade and market rules from the lot's network. No connection means no demand reading. Health includes closed premises. |
| 226 | **Review costs and pay → Review rate** | A five-point pay change uses the current crew's salaries, including personal terms. The daily profit estimate holds sales, staff and other costs fixed. Applying transfers wage decisions to the player. Manual terms also suspend the automatic competitive exit rule. The business can still run out of cash. Cancel leaves pay untouched. |
| 227 | **Businesses → Closed** or **City history → Jobs → Follow former staff** | The closing address and opening date identify the employer. The former team is tracked by resident ID. Someone missing from today's roster is unknown. Earlier saves retain recorded job losses with no invented employees. |
| 228 | **Site today** | Failed viewings retain the actual reason from the letting decision. The next viewing date is provisional. The first subsequent opening records the wait even if a later tenant leaves too. |
| 229 | **Closed → Neighborhood recovery** | Compare the last monthly close before the exit with the closes 1, 3 and 12 months later. Filled positions belong to local businesses. Workers are employed residents. Burden counts households paying over 30%. Missing or future dates are labelled. |
| 230 | [Edit Mode study](../Assets/Scripts/StreetChecks31.cs) | Replay both seed-182 towns through day 3630. Compare the unchanged [annual rows](../Build/Block31/decade.csv) with [Phase 30](../Build/Block30/decade.csv), then compare waiting with taking control of pay from the same save. |

The [reference notes](../Citystate%20Metropolis/README.md) describe demand, warnings and economic overlays. I checked the local frames for the demand dials, lots for sale, missing staff, unemployment, score history and mobility. Tidehaven already had the business directory, payroll, local demand, hiring, competitive exits and tenant selection. The worker follow-up and decision comparison are Tidehaven mechanics. No reference images or interface assets are included.

## How to read the study

The test selects the first eligible monthly observation in the most severe warning category reached in each replay. This retrospective selection makes the exercise useful for checking consequences. It cannot estimate how often a particular strategy would succeed. Both selected firms could reduce pay by five points. They are in separate towns despite sharing an address number.

[Decision records](../Build/Block31/choices.csv) use one row per checkpoint and choice. Empty financial fields mean that the original firm no longer trades there. The [closure records](../Build/Block31/closures.csv) cover the neighborhood's exits still in the city's recent closure list at day 3630. A zero reoccupation date means no later opening has been recorded. Individual records follow the existing recent closure history, normally 100 exits citywide.

### Results

The [graphics-disabled Edit Mode replay](../Build/Block31/Phase31.log) matched all 22 annual rows exactly. The mixed town had 26 monthly address observations with a refusal on record. Repeated observations can describe the same refusal. All three workers from the housing-heavy closure on day 3627 were employed elsewhere by day 3630, including after a save reload.

Each pair below shows **waiting → manual pay**. Employed residents, burdened households and displacement were identical between choices at every checkpoint. Neither neighborhood recorded displacement during the decision windows.

| Town · decision | Days later | Filled / posts | Employed residents | Burdened | Original firm's cash | City cash |
| --- | ---: | --- | ---: | ---: | --- | --- |
| Mixed · day 30 | 30 | 23/40 → 23/40 | 23 | 1 | $14,098 → $14,043 | $24,928 → $24,928 |
| Mixed · day 30 | 90 | 23/41 → 23/41 | 24 | 0 | $22,739 → $21,627 | $24,317 → $24,317 |
| Mixed · day 30 | 360 | 22/28 → 22/30 | 23 | 0 | $59,567 → $27,384 | $21,619 → $21,619 |
| Housing-heavy · day 3510 | 30 | 22/23 → 22/23 | 31 | 2 | $87,593 → $87,124 | $11,826 → $11,826 |
| Housing-heavy · day 3510 | 90 | 22/23 → 22/23 | 32 | 2 | $20,503 → $19,134 | $11,226 → $11,226 |
| Housing-heavy · day 3510 | 360 | 19/23 → 19/19 | 32 | 2 | Closed in both | $8,195 → $8,191 |

In the mixed town, moving from base pay to −5% lowered the initial monthly payroll estimate from $7,573 to $7,194. After one year the firm employed one person with manual pay and three with automatic pay. In the housing-heavy town, removing a 5% premium lowered the initial estimate from $26,908 to $25,626. The firm closed on day 3623 with manual pay and day 3627 with automatic pay. The next business opened 56 days after each closure. The intervention combined a wage cut with manual control, so this comparison cannot isolate the effect of wages alone.

### Verification boundaries

[StreetChecks31](../Assets/Scripts/StreetChecks31.cs) checks alert selection, the daily profit calculation, both mapped readings, stale offers, employer identity, worker links, legacy records, tenant turnover and historical recovery. It runs in an isolated editor project with Burst compilation disabled, without entering Play Mode. The player was not launched. Layout, clicks and camera transitions still need a visual pass.
