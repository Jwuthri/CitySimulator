# Resident health in Live Paris

When a simulated medical or crash call reaches an emergency department or times out, [Rescue](PARIS-EMERGENCY-MAP.md) can change one simulated resident's health. A fire that needs medical assistance requests its own medical call. The fire itself applies no additional patient charge. Incoming weather and [aggregate health data](PARIS-HEALTH.md) influence how often calls occur. Matching a patient uses only the game's population and the fictional scene. No real patient information enters this calculation.

## Finding a resident

[ParisRescueCare.cs](../Assets/Scripts/LiveParis/ParisRescueCare.cs) chooses the closest eligible home address within 32 grid cells (512 m) of the incident road. Distance uses grid coordinates. The address represents local exposure, so a selected resident might be elsewhere on their simulated schedule. A seeded draw based on resident ID breaks equal-distance ties. Pediatric calls target residents under 18. Other calls target adults.

The search skips people with a booked clinic visit, a recovery day, a job in the regional commuter system, or an active civic rescue. It also excludes people at or below one health point, those pending a fatal outcome, and anyone already treated by Rescue on the same game day. If no one qualifies, the call still contributes to dispatch activity and costs. No resident loses health.

## How the score changes

The values below are game balance assumptions. All times are game minutes from the call to admission or timeout, including time on scene.

| Health point calculation | Ordinary medical call | Cardiac, rescue or crash |
| --- | --- | --- |
| Initial loss | 8–12 | 15–19 |
| Additional delay loss | 1 per full 6 minutes beyond 35 | 1 per full 3 minutes beyond 20 |
| On admission | Reduce loss by 5 | Reduce loss by 8 |
| On timeout | Increase loss by 8 | Increase loss by 8 |
| Simulated AED assist | No change | Reduce loss by 4 |

The incident seed fixes the initial loss. Delay counts up to 180 minutes and adds at most 24 points. Health stays at or above one. A separate [mortality model](../Assets/Scripts/LiveParis/ParisRescueMortality.cs) evaluates the pre-incident health and circumstances.

The health and mood change immediately on the resident's roster entry. The next daily routine uses the new health value and applies its normal recovery rules. Rescue never books an extra appointment in the existing clinic scheduler. City averages update at the next census.

## Save and verification

The existing citizen record saves health. The city stores a sorted list of stable patient IDs for the most recent day with a match. The first match on a new day replaces the previous day's list. This avoids relying on a roster slot that could change after a move or refresh. Save snapshots keep the previous array while the city updates its copy.

The Rescue player flight calls `CheckParisCare` on the disposable test city. It exercises age matching, admission and delay, AED effects, bounds, daily exclusions and the health field in a saved citizen record. The [dispatch guide](PARIS-DISPATCH.md) covers the player command and city simulation controls.
