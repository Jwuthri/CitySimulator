# Live Paris

Open **Cities → Real maps → Live Paris → Explore online**. On macOS, [LiveParis.command](../Tools/LiveParis.command) opens the existing Tidehaven app straight into this view. It builds the app only if missing. Use `./Tools/mac.sh build` to pick up source changes. The normal Paris card still starts a playable city.

Live Paris is a spectator mode. It keeps a checkpoint of your current city in memory and stops city time, construction and automatic saves. Use **Return to my city** to resume. Save your city before switching if you might quit the game while exploring. Closing the app discards the in-memory checkpoint.

## Explore

- **Traffic** lists nearby directed road sections. Select a row to fly to the street, or click a colored lane to inspect its observation date, volume, occupancy, reported traffic class and estimated speed. Switch **Flow off** for an unobstructed view of the cars.
- **Transit** shows scheduled Métro, RER, bus, tram, Transilien, TGV, TER, Intercités and Eurostar movements. Pick a network, then select a line badge or enter a bus line number. Click a vehicle or a row to follow it.
- **Incidents** lists reported crashes, hazards, queues, closures and roadworks. Select a pin or a report to see its source, description and active period. Reports outside the street survey open on the regional map.
- **Flights** lists airborne aircraft by distance from central Paris. Select one to follow it. The camera adjusts for size and turns with the aircraft. Right-drag for a different angle. The small map shows its ground track. Select the map to return to the region. **CDG**, **ORY** and **LBG** mark Charles de Gaulle, Orly and Le Bourget.
- **Sources & accuracy** explains the age and coverage of each layer. The bottom bar reports the time since each successful download. Individual observation times can be older.

| Control | Action |
| --- | --- |
| Drag or WASD | Pan |
| Wheel or trackpad | Zoom |
| Right drag or Q / E | Orbit in 3D |
| M | Toggle the regional map |
| H | Return to central Paris |
| N | Switch between Paris sunlight and a daylight preview. Observation times stay the same. |
| F2 | Hide or show the 3D controls |
| Escape | Show hidden controls, leave the regional map or flight view, then return to your city |

## Following public transport

For the local networks, the line colours, stops, paths and times come from the [Île-de-France Mobilités timetable](https://prim.iledefrance-mobilites.fr/jeux-de-donnees/offre-horaires-tc-gtfs-idfm). The onboard display shows the destination and progress toward the next stop. The countdown changes to departure time during a scheduled stop. The vehicle follows its own trip pattern, including branches, express sections and early termini.

The game estimates positions between scheduled stops. It has no vehicle telemetry or live delays. A cutaway view keeps trains and the selected tram visible behind buildings. Articulated trams and buses also appear in close street views. They follow the published route separately from simulated traffic. Track heights, vehicle lengths, liveries and train compositions are approximate.

Choose **Tram** or **Transilien** for a regional overview. Click a coloured line badge to frame that line’s active branches, then select a vehicle or its destination in the list to follow it. **All** restores the network view. The Tram filter includes T1, T2, T3a, T3b and T4 through T14, including tram-trains. Transilien covers H, J, K, L, N, P, R, U and V. A replacement bus with the same line number appears under **Bus**.

Switch between **City 3D** and **Regional map** with **M**. Following continues on the map outside the 3D survey. Drag the map to pause the camera. **Follow vehicle** resumes tracking, while **Stop following** clears the selection. **Routes** and **Labels** toggle the overlays. For the full bus network, the game draws nearby paths to keep the map legible. Select a line to isolate it.

The Île-de-France Mobilités feed covers **29 December 2026 to 27 January 2027**. It includes 16 Métro lines, RER A–E, 15 tram lines, nine Transilien train lines and 1,956 bus routes across Île-de-France. The importer excludes 116 bus trips without shapes and 412 whose stops could not be reliably matched in order. Duplicate bus numbers across operators can match more than one route. Outside the coverage period, the game uses the latest matching weekday and shows **Archive** and its date.

### Trains into and out of Paris

Choose **TGV**, **TER**, **Intercités** or **Eurostar**, then **Arrivals** or **Departures**. **All** shows both directions. Each badge gives the train number. Each row shows the other end of the journey, the Paris station and its scheduled Paris time. Select a train to follow it and see its next scheduled call. All clocks use Paris time, including services to and from London. Between trains the panel shows when the next service is expected to enter the map.

The mainline timetable covers **29 December 2026 through 26 February 2027**. It includes TGV INOUI, Lyria and OUIGO under TGV, regional TER trains, daytime and overnight Intercités, and Eurostar trains using Gare du Nord. It includes journeys that start or end at a Paris terminal. Trains bypassing the city, replacement coaches, ICE and other operators are outside this selection. After the timetable expires the nearest previous matching weekday in the file is labelled **Archive**.

The map shows up to 65 km along the railway from the Paris terminal. Each train enters or leaves the map at that boundary. The next scheduled stop may lie beyond it. The position estimate allows for slower approaches to the terminals, acceleration, braking and scheduled stops. SNCF routes use Train Nomade rail geometry derived from OpenStreetMap. Some express services share another train’s mapped approach. Eurostar publishes its continental routes, and London services use the same LGV Nord approach within this area. The map cannot identify the exact track, platform or train set. Services running together may overlap.

On this Mac, run `./Tools/LiveParis.command --refresh-transit` from the project folder to download a fresh timetable, update the same app and open Live Paris. Normal launches use the bundled timetable offline.

## Traffic from last week

Live Paris uses Paris Open Data for road traffic counts. At 08:42 on Monday in Paris, it uses the previous Monday’s 08:00–09:00 measurements. At 09:00 it switches to the next hour. This follows the Paris clock even when the clocks change or your computer is in another time zone.

**Last week** marks roads with a reading from seven days earlier. **Archive** marks roads using the same weekday and hour from the bundled reference week. This also covers the missing hour after the spring clock change. Select a road to see its observation date and estimated speed. Flights and incident reports keep their own update schedules.

## Where the data comes from

Live Paris requests public data directly from each provider without an account or key. Requests use a fixed area around Paris. They contain no save data or player location.

| Layer | Data and timing | Interpretation |
| --- | --- | --- |
| [Île-de-France Mobilités GTFS](https://transport.data.gouv.fr/datasets/reseau-urbain-et-interurbain-dile-de-france-mobilites) | Timetable snapshot bundled with the app. The Paris clock selects active services and calendar exceptions. | Positions follow published shapes. Timing includes previous-day service after midnight. Equal rounded stop times are interpolated. |
| [SNCF Voyageurs](https://transport.data.gouv.fr/datasets/horaires-sncf) and [Eurostar](https://transport.data.gouv.fr/datasets/eurostar-gtfs-plan-de-transport-et-temps-reel) | Scheduled Paris arrivals and departures, train numbers and intermediate calls. | Estimates based on published times, without live delays or cancellations. |
| [Train Nomade](https://trainnomade.fr/donnees/traces-ferroviaires/) and Eurostar | Rail paths near Paris. | Inferred routes and shared approaches. Credits and licences are in the bundled notice. |
| [Ville de Paris permanent traffic counts](https://opendata.paris.fr/explore/assets/comptages-routiers-permanents/) | Same weekday and hour last week in Paris. Retry every 15 minutes if unavailable. | A detector measures hourly volume and occupancy. The game estimates density, speed, routes and individual vehicle motion. The closest 3D vehicles use the game's mapped street network, traffic signals and following rules. Distant traces use the published section shapes. |
| [Ville de Paris road events](https://opendata.paris.fr/explore/assets/circulation_evenement/) | Every 5 minutes. Expire after 20 minutes without a fresh download. | Reports are filtered by start and end time. Matching directed closures block simulated routes. Nearby works can lower modeled speeds. |
| [Bison Futé / DGITM](https://transport.data.gouv.fr/datasets/evenements-routiers-sur-le-reseau-routier-national-non-concede) | Every 3 minutes. Non-concession national roads within 60 km. Expire after 15 minutes without an update. | One priority report per situation. Point reports place a marker without guessing which lane to close. Coverage is partial. There is no emergency dispatch feed. |
| [adsb.lol](https://www.adsb.lol/docs/open-data/api) | ADS-B observations within 65 nautical miles. Usually every 20 seconds in the foreground. | The game uses reported coordinates, track, speed, altitude, climb rate and bank angle when available. It estimates motion up to 30 seconds from each fix and drops positions older than 100 seconds. Ground targets and flights outside receiver coverage may be absent. |

The four aircraft families cover twinjets, four-engine jets, regional turboprops and light planes. The game chooses a family and approximate size using the reported aircraft type. Unknown types use a twinjet. Paint schemes are original. Landing gear position is estimated from height, speed and climb rate.

The anonymous aircraft allowance is shared by IP. The game slows requests after 360 and caps local use at 480 per UTC day, leaving headroom under the provider's 500-request limit. On a shared network the feed may reach its limit earlier. Source errors are displayed separately. Missing flights and incidents are never filled with fictional records.

The offline traffic reference contains 1,656 directed sections for 7–13 December 2026. When last week’s reading is missing, the game uses the matching weekday and hour in that week. Sections with no valid reading in either source are omitted. The core 3D street network spans about 8.2 km per side, with additional surveyed areas around it. Regional flight views use the game's map textures. This mode is intended for exploration only.

## Development

To refresh local public transport, run the [transit importer](../Tools/Maps/live_transit.py) with Python 3.10+, NumPy and Shapely 2, then rebuild the main app. The importer downloads the current IDFM feed, validates coverage and replaces the bundled timetable. To reuse a local feed, add the ZIP path as the first argument.

```sh
python3 Tools/Maps/live_transit.py
python3 Tools/Maps/check_live_transit.py
python3 Tools/Maps/live_trains.py
python3 Tools/Maps/check_live_trains.py
./Tools/mac.sh build
```

The second command checks each tram and Transilien trip against the downloaded ZIP, including its route geometry, service dates, stops and times. Pass the same ZIP path to both scripts when using a local feed.

The [mainline importer](../Tools/Maps/live_trains.py) downloads both operators’ GTFS feeds and Train Nomade geometry. Use `--cached` to replay the saved inputs. It collects 60 service days plus the previous day for overnight arrivals. The checker compares the timetable with the original files, including train numbers, service masks, station order, local call times, Paris terminal times and platform distances. A missing corridor fails the import before replacing the bundled database.

The [importer](../Tools/Maps/live_paris.py) regenerates the reference database from the Paris Data API. Use Python 3.9 or later and a Monday in a complete seven-day window with no clock change. Compressed inputs are cached in `Build/inputs/ParisCounts`.

```sh
python3 Tools/Maps/live_paris.py 2026-12-07
Tools/mac.sh build
```

Launch the built player with `-liveParis` to enter directly. With `-liveParisQA` the player exercises menu entry, weekly traffic matching, clock changes, directional closures, bounded aircraft motion, rendering and return to the prior city. It saves screenshots next to the log. Live totals vary by time and provider availability. After building, use `--no-build` to test that exact app even if other source files change.

```sh
mkdir -p Build/LiveParis
./Tools/mac.sh play --no-build --foreground \
    -screen-fullscreen 0 -screen-width 1600 -screen-height 960 \
    -liveParisQA -logFile "$PWD/Build/LiveParis/live-session.log"
```

See [map and data credits](../Assets/StreamingAssets/Regions/NOTICE.txt) for the database licenses.
