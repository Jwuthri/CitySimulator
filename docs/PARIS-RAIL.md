# Greater Paris

Choose **Cities → Real maps → Paris**. Press **U** and click **Greater Paris / Regional map**. The Paris in Original cities has a different street layout and keeps its starter services.

## Follow a commuter

1. Select **RER → A** in the morning. A white circle marks a station. A gold square marks a train. Scroll to zoom, right-drag or use WASD to pan. **Fit** frames the selected line and **All** overlays the other routes.
2. Click a station and choose an upcoming departure. The number on the right gives the booked load leaving that station. Choose a train already on the map for **Follow train**.
3. Use the arrows next to a passenger to browse groups sharing an itinerary. Select a leg under **Outbound** or **Return** to open the connecting train. The station arrows browse the whole line alphabetically. Coloured chips at a station switch lines at that interchange.
4. Choose **3D platform** to see the nearest train at the selected station. **Platform view** brings the camera closer. A quiet platform between trains is normal. **Space** pauses or resumes. **Esc** leaves the regional map.

The two scales share the city clock, treasury and save. The detailed 8.2 km square is outlined on the regional map. The wider territory uses station districts, an offline geographic map and representative 3D platforms. Buildings and passenger figures at these platforms illustrate the district and a sample of its riders. Continuous street editing and individually tracked city residents remain inside the detailed map.

## Service and demand

| Network | Regional operation |
| --- | --- |
| Métro | Lines 1–14, 3bis, 7bis and a four-stop simulated service on 18. The survey includes 18 but the imported timetable has no runs for it. |
| RER | A, B, C, D and E, including branches and different stopping patterns. |
| Transilien | H, J, K, L, N, P, R, U and V. |
| TER | 308 trains leaving Paris and 300 arriving, across eight departure halls. Seven halls have street-level views. Bercy is on the regional map. |

The simulation repeats the weekday of 8 January 2027. The timetable covers 961 station hubs and 18,482 train runs, including 294 generated runs on line 18. Positions between scheduled stops are interpolated. The lines show connections between successive calls and express services can skip stations. This is a game timetable, with no real-time changes or weekend calendar.

Central districts draw on occupied homes and jobs within 800 metres of a station. Outer district capacity starts from service frequency. Add 200 homes or jobs for $1,600 per block, up to four of each per station. Capacity creates opportunities for new journeys. A commuter still needs space at both ends, a usable outward journey, and seats all the way home. District investments persist in Paris saves.

Regional demand uses passenger groups with simulated names, destinations and activities. The regional model books both directions together and enforces pickup, drop-off and capacity restrictions on every segment. Interchanges need at least five minutes, or ten minutes across a TER concourse. The game includes journeys into the detailed centre, out to the suburbs and between outer districts. The city receives a monthly share of through fares, one dollar per twelve cross-boundary commuters rounded down. The transit pass waives those fares.

## Streets and construction

Use **U** for the local rail catalogue. **Visit** jumps to a street entrance, **Map** opens a regional station and **Watch boarding** follows a local rider. Selecting a TER departure opens its train. **Find platform** visits a mapped terminal track. The nearby 3D train follows regional arrivals and departures.

The detailed centre keeps its 24 local service sections with 302 station calls across 15 Métro lines, all five RER lines and Transilien L. Local riders use street entrances, surveyed rail traces and simulated intervals. This simulation handles city journeys separately from the regional passenger groups. **Build local line** adds up to six player lines. **Y** opens Atlas Rail for four editable subway and four regional lines. Existing city routes and custom Paris buildings stay in place.

## Buildings and street detail

The current build reads the supplied mesh and texture exports from compiled city kits. The selection is deterministic per address and targets three quarters of eligible generic homes. Regional facades, surveyed buildings, landmarks, custom finishes, mixed-use buildings and specialist structures keep their own designs. Schools, clinics, police stations, waste facilities and selected water and power designs use dedicated modules. Fire stations use the project's own model.

The original street fleet shares traffic with additional vehicles. The sports car, taxi and luxury EV retain their existing models. Some service vehicles are parked scenery. Riders use the pedestrian skeletons with seated pedalling poses. Prebuilt cities retain detailed meshes farther from the camera. City-wide views still use simpler shapes.

## Rebuild and verify

The player is offline. Run `python3 Tools/Maps/paris.py` from the project root with the dependencies in `Tools/Maps/requirements.txt` to rebuild the rail catalogue from cached files in `Build/ParisImport`. If absent, the importer downloads current feeds. Then run `python3 Tools/Maps/regional.py` for the timetable and bookings and `python3 Tools/Maps/suburbs.py` for the three map scales. Rebuilding this edition requires feeds that include 8 January 2027. When updating, align the service date in both importers and verify the route order and station IDs against saved districts. Run `python3 Tools/compile-models.py` with the five supplied archives in `citystate-metropolis-full-package/citystate-models-zips` to regenerate the desktop model library.

See the [Île-de-France Mobilités timetable](https://transport.data.gouv.fr/datasets/reseau-urbain-et-interurbain-dile-de-france-mobilites), [station dataset](https://data.iledefrance-mobilites.fr/explore/dataset/emplacement-des-gares-idf/), [rail alignments](https://data.iledefrance-mobilites.fr/explore/dataset/traces-du-reseau-ferre-idf/), [SNCF timetable](https://transport.data.gouv.fr/datasets/horaires-sncf) and [data credits](../Assets/StreamingAssets/Regions/NOTICE.txt). The derived data includes the [local catalogue](../Assets/StreamingAssets/Regions/ParisRail.json) and [regional database](../Assets/StreamingAssets/Regions/ParisRegion.bin).

Run `bash Tools/mac.sh test`, then `bash Tools/mac.sh build`. The `metropolis`, `maps`, `street` and `metro` scenarios capture the player, exercise route editing and check passenger service.
