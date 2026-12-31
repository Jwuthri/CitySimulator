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

## Follow street cleaning

Inspect a drivable road and look at **Cleanliness** for its condition and today's pass time. Click the row while its route is active to follow the sweeper. Hover a road with the **Waste** overlay open for the same time. An individual waste yard's report shows its own routes and the number of street sections scheduled citywide.

Public works operates a basic rotation. Powered, connected waste facilities with water, workers and available capacity add routes from their street access. Bus and metro stops, traffic, pollution and passenger counts increase daily buildup. Dirtier streets take priority, so a quiet road can go several days between visits. Submerged roads and pedestrian streets are excluded. Resurfacing still repairs pavement damage. The sweeper only clears loose dirt.

Each pass removes about seven eighths of a section's accumulated dirt. The simulation uses scheduled pass times even if a visible truck is delayed in traffic. Overlapping routes count once per section per day. The morning balance is saved and the route timetable is rebuilt on load. The day closes even when you never visit a street.

At a school gate, watch for a guardian and pupil greeting each other. At a park, the child and adult take turns throwing and catching. A cashier passes a bag near the end of an eligible visit. These scenes follow residents' plans. Terrace diners in Live mode are estimated.

### Check the street simulation on Mac

Run `./Tools/mac.sh motion` for rig, brush, road closure, depot, daily balance and paired gesture tests. To replay all 13 city setups in the built player, run the following from the project root.

```sh
mkdir -p Build/Sweep
./Tools/mac.sh play --no-build --foreground -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/Build/Sweep/streets.log" -havenQA -cleaningQA
```

The flight writes `AzureSweep.png` and `ParisSweep.png` beside the log. Check for `Sweeping finished` and a successful exit. The Port Azure test uses a temporary save file and removes it after replay.

## Where the update applies

All editable cities share street comparisons, renewal and activity tools, walking tours, optional local styles and passenger-car paint variations. The compact HUD keeps its small-screen switch for two addresses. The original city layouts, regional houses, hand-designed plans, protected buildings and mapped structures keep their own architecture. Original Paris retains its custom frontage rules. New eligible construction uses the current models where it fits. Live Paris retains its separate viewing controls and transport feeds.

The Mac checks use the single player. Run `./Tools/mac.sh renewal` for the playtest and `./Tools/mac.sh renewal -cityRollout` for the city selection checks. Use `./Tools/mac.sh survey -otherStreets` to check generated terrain and the Paris architecture boundaries.

## Neighbourhood life at street level

Two household members can share a couch or a sufficiently wide bed when their schedules place them at the same address. Clinic and workshop staff use the corresponding furniture. Street-facing rooms reuse their cached views when addresses change rank during a pan. Paused interiors retain the last frame until the camera or building changes.

At a crossing, waiting walkers glance at the closest predicted approach using the previous frame's visible vehicles. The test considers up to 48 moving cars within 64 metres of the camera. A siren takes priority. This affects only the pose, leaving right of way and the simulation route intact.

In an editable city, follow a resident to a park or watch a taxi stop at the kerb. Park companions need an existing relationship and overlapping visits. Only a subset of fares carry luggage. Cyclists leave bikes at eligible workplaces or schools during their scheduled stay. During rain, watch for umbrellas and walkers stepping around puddles. Passing offsets affect the visible pose and preserve the crossing reservation. Active resurfacing and crashes affect route costs for new motor trips. Approaching local drivers, taxis and freight can change course before reaching an obstruction. The driver retains the travelled part of the journey and the original destination. Select a driver to see “Taking a detour” during a diversion. Drivers keep their original approach when a safe alternative cannot be found, including on dead ends. Buses and trains keep their service routes.

Live diversion checks look up to 185 metres ahead. Each frame scans at most 12 eligible vehicles (five under load) and can start one replacement search for those trips. Existing background traffic also retains its own congestion checks.

At dusk, compare an occupied apartment with a workplace after closing. Window scenes use a moving 24 × 24 grid of parcel roots. Each home samples up to eight scheduled residents. Workplaces use staffing and shutter times. Lighting depends on power. At close range up to three addresses in view show furniture from the indoor tour behind their own glass. Selecting a nearby address gives it priority. Compact buildings can include the adjacent floors. Under load the renderer first drops the secondary views. Neighbouring buildings use smaller buffers with staggered updates. At a desk, kitchen, couch or bed the pose depends on room function and local time. Indoor restaurant customers come from the table bookings, excluding diners already outside. Each view renders up to six scheduled residents, diners or workers, sampling up to 32 resident and worker slots per group. Indoor movements are illustrative. Shoppers use the same table reservations as the terrace. Large floor plans with over 90 rooms and more distant windows use simplified silhouettes and furnishings. The renderer refreshes up to 32 eligible addresses per frame, falling to 12 under load. At high altitude it skips this work. The nearest sweeper within 82 metres shows the fresh brush track. The cleaning timetable remains authoritative for each road.

The same street simulation runs in Port Azure, Eastbank and the editable city maps. Live Paris uses its own viewing clock and estimated activity. Neither the window pass nor the street behaviours replace mapped architecture, stations, service lines or live transit data.

Watch the bus queue during boarding. Only passengers with a reserved slot behind the lead passenger and a clear path should step forward. Waiting pedestrians alternate between idle poses and checking a watch or phone. Walkers can greet a friend from their existing social network as they pass. These gestures preserve trip times and social scores.

Up to four headlight cones illuminate nearby surfaces after dusk or in heavy rain. The limit drops to two under load. No shadow camera is attached to a vehicle. Paving covers fade at distance. New gutters follow eligible exposed parcel walls and exclude mapped, historic and custom Paris facades.

### Checking the player

Run the following commands from the project root after a successful build.

```sh
./Tools/mac.sh motion
mkdir -p Build/Neighbourhood
./Tools/mac.sh play --no-build --foreground -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/Build/Neighbourhood/areas.log" -havenQA -neighbourhoodQA
./Tools/mac.sh play --no-build --foreground -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/Build/Neighbourhood/Azure.log" -havenQA -havenStreetLoad
./Tools/mac.sh play --no-build --foreground -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/Build/Neighbourhood/Eastbank.log" -havenDense -havenStreetLoad
```

Inspect the day and dusk screenshots for missing ground, facades, or broken materials in both Paris views as well as Port Azure and Eastbank. The neighbourhood check looks for schedule samples, rendered floor pixels and magenta error pixels. It also tests a temporary road restriction in Port Azure, verifies that a moving driver keeps the original endpoints, checks that the original route returns after reopening and times a 120-frame camera move. Files ending in `Floor.png` show the room camera before the facade masks it. Use the matching street screenshot to check window alignment. It cannot detect all incorrect materials. The load checks measure a moving camera, then stationary High and Cinematic views, and test picking a driver and a pedestrian.
