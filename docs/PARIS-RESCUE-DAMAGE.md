# Live Paris building damage

A simulated **Fire** or **Flood** can put one surveyed home or business under repair. [ParisRescueDamage.cs](../Assets/Scripts/LiveParis/ParisRescueDamage.cs) selects the nearest mapped building anchor within five grid cells (80 m) of the incident road. A seeded draw resolves equal distances. Civic and player-built sites, protected landmarks, historic districts and retained shells are excluded. An active repair at the selected address prevents a second claim. Calls with no eligible address carry no property loss.

All damage, costs and durations are game assumptions. No incident is attributed to a real building by any public source.

## Costs and timing

| Event | Damage in the simulation |
| --- | --- |
| Fire | Existing [fire severity](../Assets/Scripts/FireLoss.cs) starts at 12% and adds two points per response minute up to 54%. A missed response uses 58%. Missing water service adds 20 points. |
| Flood | 8% plus one point per response minute up to 40%. A missed response uses 45%. |

The loss follows the city's [repair quote](../Assets/Scripts/Renewal.cs) before discounts. It uses one third of the catalog price with a $150 minimum, plus $3 to $23 per point of damage depending on the lot's area. The returned loss goes to the Rescue settlement code. Recording damage itself does not debit the city.

## Recovery and saves

Damage enters the same lot condition used by [property appraisal and mood](../Assets/Scripts/Simulation/Development.cs) and [business service limits](../Assets/Scripts/Simulation/Operations.cs). Those effects appear at the next simulation assessment. The unsafe-space count is capped at half of physical capacity and at a home's vacant space. Surveyed addresses retain their protected capacity and residents.

Ordinary owner upgrades skip mapped buildings. Rescue therefore schedules [the existing repair duration](../Assets/Scripts/Simulation/Viability.cs) of 14 days plus one day per four full percentage points. Completion clears the temporary damage and work fields. The compact save holds outstanding repairs and their original game day in `CityState.parisRepairs`. On reload, only matching surveyed sites receive the remaining work. Older saves have no pending tickets.

The Paris player check exercises a real street and lot, loss, duplicate protection, save restoration, repair timing, a missed response and flood damage.
