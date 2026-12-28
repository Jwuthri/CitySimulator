# Tidehaven development plan

The goal is to make the effects of a city decision visible in a resident’s daily life and in the public budget. A useful test is to pick a worker, follow their commute, change a service, then check the same person’s travel time, household costs and workplace.

## Phase 2 • Realistic city life

| Version | Focus | Scope |
| --- | --- | --- |
| 0.20.0 | Traffic | Through drivers pass slower freight on eligible roads. Signals check exit clearance. Temporary accidents delay cars and buses. |
| 0.20.1 | Citizens | Families record marriages, births, aging, retirement and transfers of savings. |
| 0.20.2 | Economy | Businesses source goods, set raises, dismiss staff and recover from bankruptcy. |
| 0.20.3 | Housing | Households can negotiate rent, finance a purchase, lose a lease and find shared housing. |
| 0.20.4 | Transport | Bus departure boards include demand. Local and express loops support fleet changes. Residents can cycle or take taxis. |
| 0.20.5 | Streets and households | Protected bike lanes, taxi dispatch, local delivery trucks, household moves and metro clearance fixes. |

See the [0.20.5 tour](FUSION-0205.md) for hands-on tests and simulation limits and the [0.20.4 guide](FUSION-0204.md) for the first five milestones.

### Testing traffic in 0.20.0

- Open **Tab → Traffic** around 08:30 or 17:30 in a busy city. Pink roads mark active accidents. Use **Find accident** when available and hover over the road for the clearance countdown. Accidents depend on traffic pressure and the city day, so some rush hours are clear. The overview repaints every five game minutes.
- Follow a through car on a long straight grid road. Watch for **Overtaking** and **Merging back** when it catches a slow box truck or van. Cars need clear sight in both directions. Passing excludes mapped roads, bridges, junctions and bus corridors.
- Press **Shift + L** and follow a driver at a signal. A stopped queue beyond the far crosswalk can hold a driver at green until there is space to exit.
- Run `bash Tools/mac.sh test` for the Unity editor suite, including deterministic traffic scenarios. Run `bash Tools/mac.sh scale` separately for daily simulation timings. These timings exclude camera rendering and local vehicle motion.

## Fusion 0.18.0 • playable scope

| Area | What to try | What the game models |
| --- | --- | --- |
| Maps | Open Cities and switch between Real maps and Original cities | Seven offline city centers and nine original starts. Each uses 512 × 512 lots. |
| Relationships | Open Friends & plans on a profile | Mutual acquaintances, friends, close friends and adult partnerships, with saved scores and happiness effects |
| Day trips | P → Find an outing | Optional shopping and leisure visits, walking legs, schedule conflicts and venue access |
| Conversations | P → Busy floor, then click a speaker | Up to 32 visible neighbors, paired gestures, turn-taking, clickable partners and a schedule-based roster |
| Junctions | Shift + L | Local traffic lights, pedestrian priority, queues and crosswalks |
| Rush hour | Shift + T, then select a bus | Route congestion, bus queues, signal waits and arrival estimates |
| Staffing | Team → employee → Manage | Contract pay, shifts, training, hiring, transfers and resignations |
| Public garages | Parking → Floors | Paid spaces, bookings, ramps and stairs across up to eight levels |
| Planting | Zoom into Port Azure | Textured foliage and grass with distance-based mesh detail |
| Streets | Drag a straight road or click three points with R | Curves, junctions, bridges, traffic and access to utilities |
| Buses | Press V and select a route | Eight loops with up to 24 stops each, fleets, fares, loads, route breaks and operating costs |
| Atlas Rail | Press Y and choose Subway or Regional trains | Four subway lines S1–S4 and four regional lines R1–R4, up to 16 stations per line, service intervals, queues, fares and suspension |
| Streets Metro | Press U and choose M1–M6 | Six independent underground routes with up to 16 stations each, two-way trains, walking access and service disruptions |
| Crossbay | Open Cities → Original cities → Crossbay | A bus loop, a regional train crossing the river and a local metro link the residential and employment districts. |
| Transfers | Press P and select Follow transfer | One or two interchanges with walking access, up to three booked rides and one through fare |
| Floor plans | Press O on a building or indoor profile | Generated rooms, stair landings, elevator travel, assigned rooms, connected wing tours and scheduled entrances for a selected resident |
| Interiors | Select Inside in a profile or press I while riding | Furnished rooms for home, school and work, and occupied bus and train cabins |
| Pedestrians | Follow a walk near a building | Street-facing endpoints, multi-lot barriers, surveyed building outlines and local detours |
| Passengers | Select Watch boarding, then Watch exit | Riders wait, board a particular departure, stay with a seat on the moving vehicle, leave at a stop and continue on foot. The route panels report the current load. |
| Parking | Paint parking on a site or use P → Watch parking in Crossbay | Assigned spaces, curbside and shared-lot overflow, parking maneuvers, walking access and returns |
| Building sites | Drag a rectangle, then inspect the building and choose Design wings | A site can occupy up to 6 × 6 lots. Edit up to six wings with independent heights. Rotate, preview, grow and undo changes. |
| Travel choices | Compare a direct line and a connection | Residents consider the access walk, wait and train journey. A connecting rider counts on each service and pays once. |
| Daily routines | Select a commuter, open Daily routine and use Follow out or Follow home | A trip in progress can be joined. Otherwise the clock advances to the next departure. The calendar advances at midnight. Days fast accelerates construction and growth. |
| Building services | Inspect a lot and choose Road, Power, Water, Park, School or Clinic | Coverage maps, nearby providers, network loads and construction shortcuts |
| Street life | Press L or inspect a pedestrian, driver or bus | A follow camera, portraits and an explanation of each resident’s happiness |
| People | Press P or inspect a building and open its roster | Persistent residents with ages, jobs, school, income, health, leisure and travel choices |
| Housing | Press F, then choose Prices, Rents or Stress | Per-unit estimates, monthly price changes, a year of market history and rent assistance |
| Households | Choose Household budget and Members | Pooled wages, tax, living costs, travel, savings, unpaid bills, mortgages and equity |
| Mixed-use | Choose Homes and Mixed-use | Apartments over shops, independent employee counts and separate resident and staff rosters |
| Development | Open Homes, Shops or Industry | Choose a building type and economic tier, then watch demand and services affect growth |
| Construction | Choose Build preview or open J | Rotatable models, day controls, active projects, site constraints and a timeline for each building |
| Services | Open tools 5 through 9 | Three choices per service with different prices, maintenance, supply or coverage |
| City management | Open T, C or G | Taxes, policy effects, coverage, demand, finances and grant milestones |
| Saves | Open Esc and import an earlier city | Fusion keeps its own manual and automatic saves. Import reads copies from Atlas, Streets, Urban, Workshop, Metro and 0.1. |

## City catalog

### Real maps

Each Atlas extract covers an 8,192 m square. Streets, waterways and building outlines are based on map data. The simulation assigns people, jobs, services, finances and passenger lines. A lot can include several buildings. These are experiments to try in the simulation.

| City | Opening area | First experiment |
| --- | --- | --- |
| Tokyo | Marunouchi | Compare an S subway line and a regional train serving jobs near the center. |
| Barcelona | Eixample | Add M stations on opposite sides of the grid and see where workers switch lines. |
| Dubai | Downtown | Compare travel times for a short subway ride and a longer regional trip. |
| New York | Midtown | Inspect a workplace and follow one of its commuters home. |
| Paris | Champ de Mars | Add a direct line between banks of the Seine and compare travel choices. |
| London | Westminster | Change a train interval and compare the waiting count with the operating cost. |
| San Francisco | Financial District | Compare the rent and transport costs of two households at different distances from work. |

Map data © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright). Vector tiles from [OpenFreeMap](https://openfreemap.org/), © [OpenMapTiles](https://openmaptiles.org/). The complete adapted databases are distributed under [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/) in [Regions](Assets/StreamingAssets/Regions/). See the [data notice](Assets/StreamingAssets/Regions/NOTICE.txt), [source manifest](Assets/StreamingAssets/Regions/regions.json) and [importer](Tools/Maps/README.md).

### Original cities

- **Port Azure** opens with a working city, a harbor and transit routes. Start here for the street tour, construction tools and household budgets.
- **Paris, San Francisco, New York and London** have separate stylized layouts and protected landmarks. Compare a route across the Seine, a Golden Gate crossing, Manhattan office access or a journey across the Thames with the corresponding real map.
- **New Haven and Delta Reach** start empty. Build from a short street and utility supplies, then add housing and jobs.
- **Eastbank** starts with 100,000 residents. Use the same city to compare street-level and regional views and to test service changes at scale.

## Proposed milestones

The following work is planned beyond Fusion 0.18.0. Each milestone includes a way to judge progress.

1. **Follow a complete day.** Add group outings, invitations and appointments. Model queues for the shared platform lifts. Track one household from breakfast to bedtime and check each member’s location, activity and costs against their profile.
2. **Handle service disruptions.** Model missed connections, rerouting while travelling and journeys with more than two changes. Test whether a delay shifts passengers to later departures without duplicating fares.
3. **Improve roads and street scenes.** Add movable curve handles, lots facing curved streets, avenues, crossings, cycle paths, parking permits and editable intersection priorities. Give entrances and platform access points clearer geometry. Check sight lines and movement through a busy junction at walking height.
4. **Deepen the housing market.** Add leases, listings, offers, moving costs, townhouses and social housing. Give relocating households a choice of homes. Compare vacancies, displacement, total travel costs and rent burdens after a year of assistance or new construction.
5. **Explain growth and public services.** Add project histories, filters, district totals and spending comparisons. Introduce fire response, waste collection, emergency care, freight and trade. Test response times during a utility outage, then verify recovery after restoring service.
6. **Expand the catalog.** Improve landmarks, parks and regional architecture. Candidates for additional extracts include Amsterdam, Rio de Janeiro, Singapore and Sydney. Keep source releases and attributions with each map. Validate coastlines, building links, routes and old saves before changing an existing extract.
7. **Support longer campaigns.** Add named save slots, thumbnails, district budgets, ordinances, scenario objectives, optional disasters and a guided first city. Resume several cities mid-build and verify that each preserves its projects, resident IDs, route settings and housing accounts.
8. **Prepare for wider release.** Add remappable controls, accessible colors, adjustable text, controller support and localization. Validate signed Mac builds on more hardware. Other platforms need their own builds and tests.

## Quality and performance checks

- Run the editor checks after changes to construction, hiring, utility coverage, travel choices, passenger accounting, households and taxes. Include retirement at mixed-use addresses and a competing-service test that reconciles individual schedules with line totals.
- Check a trip in progress, a departure after midnight, a suspended line and a household with no commute. Compare an ordinary date change, **Days fast** and **Step one day**. Verify that only one monthly settlement occurs on each billing date.
- Use the original-city and Atlas player tours, the Eastbank flyover and the editor scale tests in the [project guide](README.md#project-and-tests). Track slow frames, memory, startup, saves, edits and simulation time at street and region scale.
- Keep simulation work independent of drawing. Reuse vehicle and pedestrian models, cache routes and geometry, skip empty lots and profile expensive changes before extending map size.
- Test imports from each earlier release with the source files preserved. Keep a matching copy of the region databases for real-map save tests.
