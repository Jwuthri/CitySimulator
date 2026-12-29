# Greater Paris

Choose **Cities → Real maps → Paris**. Press **U** and click **Greater Paris / Regional map**. The Paris in Original cities has a different street layout and keeps its starter services.

## Explore the suburbs in 3D

Pan with WASD or the middle mouse button. The main camera continues across the old city boundary. Paris buildings, streets, parks and waterways stream in from the offline map. For a quicker start, open **U → Greater Paris / Regional map → RER → A**, select **Vincennes**, then click **Visit in 3D**. Use **Station** above the main view to reopen the nearest station.

Choose **Roads** for a street, **Zone** for homes and workplaces, or a service from the regular toolbar. Outside the central grid, street strokes make right-angle connections and zones use rectangular groups of 16 m lots. Green indicates available land. Clear existing buildings with the bulldozer, or use ⌘Z while outside the centre to undo recent suburban construction. Rail corridors, waterways and occupied streets restrict placement. Wait for the local survey to finish loading before placing a lot.

## Residents and services

Choose **Inspect** and click a suburban address, a moving person or a car. Use **Residents & services** above the main view to browse the district. The arrows switch people. An occupied building lists residents, workers and scheduled visitors. The district list starts with someone in transit when possible. **Follow in 3D** stays with that individual. The city bar counts central and suburban residents once each. The **Census** tab shows the central service figures on the left and regional totals on the right.

Mapped streets connect 492,162 candidate addresses across 743 suburban station catchments. Building uses, occupancy, ages and jobs are simulated at game scale. Smaller features, structures outside the street network and most buildings within the same 43 m block remain scenery. The camera streams the scenery independently of the daily census. Residents have stable home and household slot identifiers. Birthdays, job matching and service quality update on the simulation day. A person’s work schedule is generated for each simulated weekday. The save stores construction, cleared addresses and district health, medical handovers and occupancy. Reloading reconstructs the roster and matches the available jobs.

New homes need street access, power and water. A connected home starts with one resident and can take in three more per day until full. A street within 80 m can provide frontage. Connected roads you build can extend it. Each utility plant supplies addresses along the street network, up to 12 km within its station district. A small local feeder supplies another 180 units of each utility. Public facilities have supply priority. Select a provider on an address card to locate it and check its load. A grey label means the address has no assignment for that service. Some assignments, such as school places, require eligible residents.

Hiring fills civic posts first. Teachers supply school places. Clinics, parks, waste, police and fire coverage depend on access, staff, reach and available capacity. Coverage affects health and migration. Uncollected waste accumulates at individual addresses. Spare capacity clears previous balances after the current day’s demand. A landfill’s remaining storage limits its daily intake. The address inspector shows outstanding waste or landfill storage. Construction uses the city treasury. The city receives 1% of existing districts’ taxes and pays the same share of their upkeep, plus all taxes and upkeep on your own sites.

### Street traffic and dispatch

The daily timetable uses road branch loads to estimate congestion. Long station approaches use a car. Near the camera, individual cars and pedestrians route along connected streets, including alternative links. Through traffic varies with time of day and shares queues, street signals, crossings and emergency yielding. Traffic outside the active view follows the timetable. Skipping time or jumping across the region reconstructs vehicles at their scheduled positions. Local delays do not reschedule train reservations. Building frontage, signal placement and station entrances are approximations.

Use the arrows under **Dispatch** to select a call, then **Follow** to watch the unit. For a queued call, the time button advances to dispatch. Switch to **Crew** to stay with the responding worker or **Patient** for a medical pickup. A completed call offers the same people from the inspector. Police, fire and waste assignments reserve an on-duty worker and vehicle for travel, time on site and return. Calls without coverage or an available shift count as unanswered. Calls and service addresses are simulated.

Clinics share the central triage and care scheduler. Patients have an acuity, travel time, department and treatment schedule. Emergency calls need an ambulance and a staffed shift. Room availability and ward beds affect waiting times. Unfinished treatment and health effects carry into subsequent days. A closed clinic discharges its remaining patients.

### Go indoors

Select **Inside** on an occupant or on a followed person at a building. The floor plan offers stairs, elevators, room selection and replay. Use **People** to inspect others present on this floor, then **Follow** to switch people. **Map view** or Escape returns to the street. When a person leaves, the camera resumes their journey. Outdoor parks have no indoor view.

Survey buildings use adapted floor plans based on their measured bounding boxes and heights. These interiors are generated. Full central household finances and persistent social ties remain local to the centre. Suburban service searches stay within station catchments. Job assignments can change after growth, demolition or a new day.

## Follow a commuter

1. Select **RER → A** in the morning. A white circle marks a station. A gold square marks a train. Scroll to zoom, right-drag or use WASD to pan. **Fit** frames the selected line and **All** overlays the other routes.
2. Click a running train or a station departure. **Track** centres the regional map on the train. **3D train** moves the main camera to the service. Scheduled trains wait for their departure time.
3. Use the arrows next to the passenger name to browse individual riders. **Follow in 3D** tracks the trip from the home address, through station access and any transfers, to work and back. At home or work the camera stays at that building. **Skip to** advances the city clock to a later departure today. The regular speed controls also work.
4. During a ride, **Route** returns to its timetable. **Release** or **Esc** leaves the camera at the current location. Use the regular 3D building tools there. **Platform** on the timetable opens the separate illustrative station model.

The detailed street survey covers roughly 37 × 37 km around central Paris and additional tiles along the Île-de-France corridors and at regional stations. Outside those tiles the ground can be sparse, especially on distant TER journeys. The 3D trains follow surveyed alignments where available. Unmatched links use a direct connection. Tunnel depths, portals, station platforms and passenger walks are simulated. The map and 3D view share the timetable, with simplified station-to-station lines on the regional map.

## Service and demand

| Network | Regional operation |
| --- | --- |
| Métro | Lines 1–14, 3bis, 7bis and a four-stop simulated service on 18. The survey includes 18 but the imported timetable has no runs for it. |
| RER | A, B, C, D and E, including branches and different stopping patterns. |
| Transilien | H, J, K, L, N, P, R, U and V. |
| TER | 308 trains leaving Paris and 300 arriving, across eight departure halls. Seven halls have street-level views. Bercy is on the regional map. |

The simulation repeats the weekday of 8 January 2027. The timetable covers 961 station hubs and 18,482 train runs, including 294 generated runs on line 18. Positions between scheduled stops are interpolated. The lines show connections between successive calls and express services can skip stations. This is a game timetable, with no real-time changes or weekend calendar.

Central districts draw on homes and job vacancies within 800 metres of a station. Regional offers reserve a local resident and pay into their household. Inbound workers fill remaining vacancies in the regional ledger. Add 200 homes or jobs for $1,600 per block, up to four of each per station. Capacity creates opportunities for new journeys. A commuter still needs space at both ends, a usable outward journey, and seats all the way home. District investments persist in Paris saves.

Each traveller with a regional job has an individual reservation. The regional model books both directions together and enforces pickup, drop-off and capacity restrictions on every segment. Interchanges need at least five minutes, or ten minutes across a TER concourse. The game includes journeys into the detailed centre, out to the suburbs and between outer districts. The city receives a monthly share of through fares, one dollar per twelve cross-boundary commuters rounded down. The transit pass waives those fares.

## Streets and construction

Use **U** for the local rail catalogue. **Visit** jumps to a street entrance, **Map** opens a regional station and **Watch boarding** follows a local rider. Selecting a TER departure opens its train. **Find platform** visits a mapped terminal track. The nearby 3D train follows regional arrivals and departures.

The detailed centre keeps its 24 local service sections with 302 station calls across 15 Métro lines, all five RER lines and Transilien L. Local riders use street entrances, surveyed rail traces and simulated intervals. This simulation handles city journeys separately from regional bookings. **Build local line** adds up to six player lines. **Y** opens Atlas Rail for four editable subway and four regional lines. Existing city routes and custom Paris buildings stay in place.

## Buildings and street detail

The current build reads the supplied mesh and texture exports from compiled city kits. The selection is deterministic per address and targets three quarters of eligible generic homes. Regional facades, surveyed buildings, landmarks, custom finishes, mixed-use buildings and specialist structures keep their own designs. Schools, clinics, police stations, waste facilities and selected water and power designs use dedicated modules. Fire stations use the project's own model.

The original street fleet shares traffic with additional vehicles. The sports car, taxi and luxury EV retain their existing models. Some service vehicles are parked scenery. Riders use the pedestrian skeletons with seated pedalling poses. Prebuilt cities retain detailed meshes farther from the camera. City-wide views still use simpler shapes.

## Rebuild and verify

The player is offline. Run `python3 Tools/Maps/paris.py` from the project root with the dependencies in `Tools/Maps/requirements.txt` to rebuild the rail catalogue from cached files in `Build/ParisImport`. If absent, the importer downloads current feeds. Then run `python3 Tools/Maps/regional.py` for the timetable and bookings and `python3 Tools/Maps/suburbs.py` for the three map scales. Run [the 3D compilers](../Tools/Maps/README.md#continuous-paris-street-view) last. Rebuilding this edition requires feeds that include 8 January 2027. When updating, align the service date in both importers and verify the route order and station IDs against saved districts. Run `python3 Tools/compile-models.py` with the five supplied archives in `citystate-metropolis-full-package/citystate-models-zips` to regenerate the desktop model library.

See the [Île-de-France Mobilités timetable](https://transport.data.gouv.fr/datasets/reseau-urbain-et-interurbain-dile-de-france-mobilites), [station dataset](https://data.iledefrance-mobilites.fr/explore/dataset/emplacement-des-gares-idf/), [rail alignments](https://data.iledefrance-mobilites.fr/explore/dataset/traces-du-reseau-ferre-idf/), [SNCF timetable](https://transport.data.gouv.fr/datasets/horaires-sncf) and [data credits](../Assets/StreamingAssets/Regions/NOTICE.txt). The derived data includes the [local catalogue](../Assets/StreamingAssets/Regions/ParisRail.json) and [regional database](../Assets/StreamingAssets/Regions/ParisRegion.bin).

Run `bash Tools/mac.sh test`, then `bash Tools/mac.sh build`. The `metropolis`, `maps`, `street` and `metro` scenarios capture the player, exercise route editing and check passenger service.
