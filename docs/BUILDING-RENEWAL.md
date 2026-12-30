# Building renewal and street activity

[Guide](GUIDE.md) · [Street comparisons](PORT-AZURE-STREETS.md) · [Local test results](../Build/Phase6/results.md)

## Find a building

Use the compact HUD. Open **Map layers → Street → Renewal**. Gold means a warning. Orange marks distress or closed space. Blue marks work underway. Select a row to inspect the address. The list covers the city even if you have never tracked an address.

Choose **Why → Track** to save a baseline before changing a street. Under **Street map → Change** you can check land value, residents, filled jobs and service gaps against that baseline. A conversion changes the use and retires the old comparison.

## Read a warning

An apartment can be full and healthy while the next development level is unavailable. A warning uses the current building's needs. Newly built levels receive a 30-day settling period. The simulation considers two separate indicators on serviced properties with stable mood.

- From level two, the land value needed to support the current level is 43, 55, 67 or 79 out of 100.
- Demand below 8% counts when fewer than 70% of places are occupied. The simulation counts each cause separately.

After 30 consecutive days, the building receives a warning. During the second review at day 60, new lettings can fill up to 90% of a home’s capacity. At 90 days it can withhold up to a quarter of its capacity. At 120 days the limit rises to half. Only vacant space can close. A healthy month reopens it automatically. Upper windows go dark where a floor closes.

Serious road, power, water and mood problems still use the existing distress rules. A flooded access road affects routing. There is no second flood charge. **Access** distinguishes a missing street from a flooded road or a missing loading route. Address that problem before ordering work.

## Compare options

Choose **Why → Rescue**. Select an option for its current price, capacity, residents, staff, work duration and upkeep. Cancel closes the quote at no cost. Confirming the order checks the live site again.

| Option | Effect |
| --- | --- |
| Wait | Inspect current pressure or the recovery period for free. |
| Repair | Keep the building open for 14 days under scaffolding. Restore all closed space, receive a one-time five-point property value bonus and start 90 days of relief. Repeat repairs cannot stack the bonus. |
| Reopen | Return half the closed space, rounded up, after five days. Start 90 days of relief. |
| Convert | Change an eligible vacant single lot to offices, or offices to shops. Conversion takes effect immediately. Occupied sites, active closures, protected buildings, custom or planned lots, district-controlled sites and industry have restrictions. |

Repair and reopening charge the work order once. City accounts, hiring and household finances keep running normally. The regular edit undo is available until the day changes. A shortage can still cause serious distress during relief.

## Follow the day's activity

Open **Activity → Trace** on a workplace or public building.

- **Staff** shows a worker's current commute, transit bookings and shift status. **Next** changes the sample. Click a line to inspect its boarding point, or open the person. Vacancy links lead to the staff roster.
- **Goods** shows the loading street, imports, local cases and scheduled delivery times. Find the bay or follow an available shipment. A delivery after closing is next-day stock.
- **Visits** shows an assigned pupil or a scheduled shopper. Their profile links back to their home. Follow a school trip to watch the journey.
- **Gate** shows staffing, plant supply, enrolment, assigned collections or response capacity as appropriate. Locate the gate or follow an active vehicle. A parked display vehicle carries no assignment.

Commute times refer to one simulated journey in today's schedule, including transit tickets or a parking stay when available. They are not city averages or a permanent trip history. Missing and unfinished journeys display **No completed trip**. Following a journey can advance the city clock.

## Where the update applies

All editable cities share street comparisons, renewal and activity tools, walking tours, optional local styles and passenger-car paint variations. The compact HUD keeps its small-screen switch for two addresses. The original city layouts, regional houses, hand-designed plans, protected buildings and mapped structures keep their own architecture. Original Paris retains its custom frontage rules. New eligible construction uses the current models where it fits. Live Paris retains its separate viewing controls and transport feeds.

The Mac checks use the single player. Run `./Tools/mac.sh renewal` for the playtest and `./Tools/mac.sh renewal -cityRollout` for the city selection checks. Use `./Tools/mac.sh survey -otherStreets` to check generated terrain and the Paris architecture boundaries.
