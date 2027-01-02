# Live cities and Live Paris

Open **Cities → Real maps**. Select a city, then click the **Live** card at the lower right of the grid. **Start** opens a normal playable city. The detailed Live layers below cover Paris, San Francisco, New York, London, Tokyo, Barcelona and Dubai. Amsterdam also has a Live view with airport weather, flights, local replay and mapped places. It skips the district surveys, bike inventories and transit timetables described below. See [external data by city](EXTERNAL-DATA.md#city-coverage).

**Play Live Paris** opens the city with the regular game controls. Press **Space** to start the simulation. The top bar uses Paris local time for public data. The game clock controls residents, trains, construction and budgets. Open **All feeds** for the activities and replay controls below. **Back to game** resumes the same Paris session.

## Weather, people and replay

Open **Weather → Streets** for the district survey, shops scheduled open, mapped parking, speed-limit coverage and a shortcut to construction sites. Relief fades near street level. Vehicle movement, parking and street crowds are estimates. [See the seven local sources and update intervals](../Assets/Scripts/LiveParis/README.md#district-surveys-and-local-activity).

Select **Weather → Streets → Street life** to visit a café, station or school. Look for outdoor tables at noon, crowds after train arrivals, delivery scooters, sweepers and seasonal birds. Road materials, signs, crossings and street trees appear as you zoom in. These scenes combine mapped objects, schedules and estimated activity. Cloud and sunlight data refresh in the background. Reopen a city to load refreshed surveys. The [street life guide](../Assets/Scripts/LiveParis/README.md#street-life) covers sources, coverage, local clocks and offline behavior.

The **weather card** also opens a local conditions panel. Check modeled PM2.5, water levels, estimated population density and the effect of weather on traffic speed. Light percentages compare nearby areas using satellite imagery. Click a notice to cycle through transit bulletins. Use the arrows to browse station reports and events. Select a location to visit it.

All seven cities use canopy estimates and building attributes matched to the map. Water levels come from gauges in Paris, San Francisco, New York and London and coastal models in Tokyo, Barcelona and Dubai. Scheduled crowds include markets, shows and selected event listings. Transit updates depend on the operator. Dubai uses an archived timetable. See the [full source and accuracy guide](../Assets/Scripts/LiveParis/README.md#what-changes-the-city) for coverage, refresh intervals and optional feeds.

- **Weather** in the upper left shows the local airport report. Click it for the station, observation time, estimated road wetness, pedestrian controls and a shortcut to street level. The sky and precipitation follow the report. Press **N** for a daylight preview.
- **Pedestrians** appear when you zoom within 360 m of the ground in the central map. Paris uses typical hourly station entries from Île-de-France Mobilités. All seven cities also use mapped hours, work areas and residents. London adds TfL station profiles. The people are simulated.
- **Replay · 7 d** opens one hour ago, paused. Click or drag across the bar, step 15 minutes, or play at 1×, 10×, 60×, 300×, 900× or 3600×. **Go live** returns to now. The date and clock follow the city, including time changes.
- Weather history, scheduled service, daylight and simulated street activity can be available on the first visit. White, blue, green and gold bars show locally recorded transit reports, aircraft, bike inventories and road reports. A dash indicates a gap. Leave Live mode open to collect more. Closing the game stops recording. The separate Paris Vélib sample and afternoon boat preview are available outside global replay.

Use **Find a place** (**⌘G** or **Ctrl+G**) to search the seven city centers. Type `sf union square` and press **Return** to jump to the square. **M** switches between the pin on the regional map and the 3D view. Click the coordinates to recenter or **×** to remove the pin. The [place finder](GUIDE.md#search-the-city) uses the bundled map data.

Outside Paris, **Places** lists nearby mapped landmarks, stations and businesses by category. Click a place to visit it. In San Francisco, New York, London, Tokyo, Barcelona and Dubai, **Transit** uses the local timetable and **Bikes** opens station inventories from [CityBikes](https://citybik.es/). Use **Sources and coverage** for the local operators and dates. London and San Francisco have road bulletins, New York has permitted construction closures, and Tokyo shows regional traffic counters. An empty list never establishes that a street is safe or clear.

## Paris

Select Paris for the full regional network, Seine boats, public catalogues and traffic overlays. On macOS, [LiveParis.command](../Tools/LiveParis.command) opens the existing Tidehaven app straight into this view. It builds the app only if missing. Use `./Tools/mac.sh build` to pick up source changes. The normal Paris card still starts a playable city.

Use the shortcuts on the Paris bar or the usual **Maps** menu (**Tab**) and **Métro** (**U**).

| View | Public data in the game | Game controls |
| --- | --- | --- |
| Métro | The selected line shows the estimated next stop of the nearest scheduled service. Archived schedules are dated. | Choose a line with a local run. **View train now** opens the closest train on the selected branch at the current game time. Use **Map view** or Escape to return. **Ride with resident** jumps to a booked journey. **Watch boarding** follows a rider from the platform. |
| Pollution | The Paris PM2.5 estimate in µg/m³ comes from CAMS via Open-Meteo. | The coloured field shows simulated exposure at buildings. |
| Water | Five reservoir sites, mapped aqueduct sections, the documented inner main corridor and 2024 drinking-water consumption. The separate Hub’Eau gauge reports the Seine at Austerlitz. | **Ceinture intérieure** jumps to the northern main. Select a reservoir marker or use **Next source** and **Locate**. |
| Power | Enedis underground distribution lines, transformer sites and 2025 consumption. [RTE éCO2mix](https://odre.opendatasoft.com/explore/dataset/eco2mix-regional-tr/) reports Île-de-France demand and net exchanges. | **Local transformer** goes to the nearest site. Hover over a cable for voltage class and estimated kW or MW. |
| Traffic | Counter lines use last week’s matching hour and an archived fallback. | Toggle the lines to compare with the game’s congestion and traffic arrows. |
| Crime | SSMSI annual counts for each arrondissement. | Select a category to compare years or open the fictional alert feed. |

### Everyday rail passengers in playable Paris

Select **Métro** and a line to see the current estimates aboard and waiting on the central service. The regional map has separate full-length train manifests. Do not add the two views together. The top live timetable clock and the playable city's boarding clock can differ.

The normal demand curve uses Île-de-France Mobilités [daily station entries](https://data.iledefrance-mobilites.fr/explore/dataset/validations-reseau-ferre-nombre-validations-par-jour-2eme-trimestre/) and [hourly profiles](https://data.iledefrance-mobilites.fr/explore/dataset/validations-reseau-ferre-profils-horaires-par-jour-type-2eme-trimestre/) for April through June 2026. Weekdays and Saturdays during and outside school holidays have distinct profiles. Sundays and public holidays share a fifth profile. The game retains its fixed service timetable. Counts depend on the simulation date and hour.

[OMNIL's 2025 annual and daily totals](https://omnil.fr/trafic-annuel-et-journalier) and [SNCF train boardings](https://ressources.data.sncf.com/explore/dataset/comptage-voyageurs-trains-transilien/) calibrate the estimates. The model uses representative weekday, Saturday and Sunday departures, station profiles and average trip lengths. Existing residents count toward demand. Visitors add to it within capacity. Anonymous passengers occupy simulated seats without creating households, jobs or fare revenue.

In the playable city each short car has 54 seats and room for 18 people standing. M9 has 162 seats and 54 standing places. Its demand scale uses 158 reference seats on the MF01. The standing limit reflects the game’s aisle geometry. Exact train loads, transfers, directions and seating choices are estimates. Regional manifests use estimated headcounts up to train capacity. M18 uses a synthetic schedule and only the shared Massy interchange has source data. TER and player-built lines keep their existing bookings.

When a train fills, riders who stay on the platform get priority on the next departure in their direction. Boarding and alighting can add up to 30 seconds at a stop. Trains can recover some of that time between stops and at terminals. The line panel shows standing passengers, people still waiting after a missed boarding and the longest current delay. Hover over the crowd figures for the last ten minutes of retries and changes of route.

Some anonymous riders switch after a missed departure. The model estimates their destination from the next few stops and checks for a nearby train or bus with spare capacity over the whole leg. Other riders walk or seek a pickup, increasing foot traffic and road pressure near the station for ten minutes. These are aggregate estimates. Individual residents consider crowding when planning a commute and keep their booked seats.

### Trips across Paris

The **Events** card shows estimated bus and tram boardings for the current hour. Hover over the counts for daily transfer plans and demand above capacity. The city uses IDFM validations by line, timetable service volumes and timed links from rail platforms to surface stops. It allocates anonymous transfers to spare capacity and generates pedestrian activity near stops. The line totals are estimates across the service area. They do not represent a count of individual passengers inside a particular rendered bus. Player-built buses retain their own seat inventories.

Paris uses [INSEE commuter flows](https://www.insee.fr/fr/statistiques/8582949) to weight job offers and group sizes across served communes and Paris arrondissements. Trips must fit the outward and return timetables. Existing work contracts are retained. The proportions describe work trips and do not identify where a particular person lives.

Paris traffic uses the [city's multimodal counts](https://opendata.paris.fr/explore/assets/comptage-multimodal-comptages/) by hour and type of day. They influence background traffic density and the proportions of vans, trucks and two-wheelers. Measured traffic and road occupancy on the western approach also affect playable congestion and crossing time. Hourly vehicle counts, road occupancy and the city's 0–100 congestion score have different units.

On long-weekend Saturdays, bus demand and western road conditions use comparable holiday weekends. Rail passengers changing to a bus count toward its expected boardings, with any excess added to the total. At the Parc des Princes, covered streets use historical changes in vehicle flow and detector occupancy. Other approach streets follow a scaled arrival and departure wave. The pedestrian crowd can remain large even when road traffic stays light.

### Events in playable Paris

Close open tools and select **Events** in the upper right. This works in a normal Paris game and in the playable **Live Paris** branch. A normal game reads the local calendar cache. Open Live Paris to refresh it. **Highlights** prioritizes upcoming stadium dates and disruption reports. Switch to **All listings** for the municipal calendar and imported history. Use **Locate** to visit a venue or **Try now** to simulate it at the current game time.

**PSG**, **Stade**, **Grève**, **March**, **Émeute**, **Bercy** and **Festival** let you run one scenario at a time without a connection. For a controlled comparison, pause, turn **Calendar off**, start a scenario, then use **Clear** to remove it. A scenario changes the current simulation, including reservations. Clearing it leaves elapsed game time and past decisions intact. Replanning a large city can take a few seconds.

- The city starts from the current Paris date when opened. Dates advance with game days. The top Paris bar and All feeds viewer follow the real Paris clock. The bottom clock drives the playable simulation. Scenario and calendar controls are temporary. Saving the city preserves the normal consequences of play.
- The event card shows estimated extra road pressure, blocked map cells, extra local passengers on board and unfilled transit legs for the whole city. The number of affected services covers the game day. Zoom in within 360 metres to see additional walkers. Click the active event name for its main approach. The PSG model connects the Parc des Princes to western Paris and lines 9 and 10. The Stade de France model uses the northern approaches, Métro 13 and 14 and RER B and D.
- Marches move only when an itinerary is supplied. The **March** scenario follows a sample République–Bastille route. The **Émeute** scenario is fictional. Published citywide announcements cannot establish a particular blocked street. Figures for demand, queues, passenger loads and service reductions are estimates.
- Stadium and concert arrivals reserve spaces in nearby public lots and garages. Fees and distance affect demand. These bays are unavailable to residents until the visitors leave. The parking panel lists visitor occupancy separately. Estimated visits generate no city revenue.
- In the Traffic view, the measured counter overlay remains independent. Use the game's traffic colours and vehicle movements to see simulation effects.

See [sources, access and local event formats](../Assets/Scripts/LiveParis/README.md#paris-event-sources) for coverage.

The installed [season archive](EXTERNAL-DATA.md#playable-paris) combines past matches, attendance, weather, works, service notices and counters. The simulation uses it to estimate demand. The current event calendar refreshes separately.

### Crime in playable Paris

Open **Crime** beside **Events** and select **Recorded**. Choose a category and an arrondissement to compare annual police and gendarmerie statistics for 2024 and 2025. Units vary by category. The numbers describe recorded offences, people or vehicles.

**Simulated alerts** shows fictional reports on the game clock. Neither the time nor the location of an alert comes from a police dispatch. The [crime map guide](../Assets/Scripts/LiveParis/README.md#paris-crime-map) explains the source and how the game schedules reports.

### Reading water and power

Open **Water** or **Power** directly on the Paris bar. **Overview** shows the network across Paris. All branches in view stay on the map at every zoom level. Lines get thinner as you zoom out. Overlapping cables can share a pixel. Zoom in or choose **Find a line** to separate them. Solid lines follow published alignments or documented corridors. Dashes mark inferred connections. The moving arrows show estimated direction. Thicker lines carry more simulated demand. A faint line with no arrows has no assigned flow in the model. Hover over a line for an estimate and select a supply marker to read its modelled output.

**Pipes and cables** or **Shift U** shows both networks on the underground map. **Coverage** returns to the game's lot supply, capacity and bottlenecks. **Show Paris network flows** restores the historical demand model. Changing buildings or service budgets affects the game simulation independently of this reference network. Public data cannot tell us the actual pressure, switch settings, outages or current flow on an individual branch.

- **Water** uses [Apur’s study of Eau de Paris records](https://www.apur.org/fr/climat-environnement/sol-eau/consommation-eau-potable-paris), 150.8 million m³ consumed in 2024. The model distributes that volume across the city and varies it with game time. [Eau de Paris describes the inner main](https://www.eaudeparis.fr/actualit%C3%A9s/avec-la-ceinture-interieure-eau-de-paris-securise-lalimentation-en-eau-potable-de-la) by boulevard. Its position is approximate. Most other local routes follow street geometry.
- **Power** starts with [Enedis neighbourhood totals](https://opendata.enedis.fr/datasets/consommation-electrique-par-secteur-dactivite-iris), about 11.11 TWh in Paris in 2025. The game checks RTE hourly. A reading aged up to three hours scales local estimates by the ratio of regional demand to its 2025 mean. Otherwise the game uses the regional 2025 half-hour profile at game time. The regional reading and the modelled city total cover different areas.

Choose **Station air ratings**, **Fountains** or **EV chargers** in the matching view to place public records directly on the game map. Select a pin to inspect the site. **Search here** requests up to 100 records near the camera. The Île-de-France Mobilités survey classifies station particles as low (mint), medium (gold) or high (red). Grey includes open-air stations and missing ratings. These are published assessments. Charger counts cover the listed connectors in the response.

Paris starts paused. Your previous city stays in memory. Paris saves and autosaves use a separate **Live Paris** branch. **My city** returns to the paused city and offers to save Paris if you made changes. Return before changing maps or loading another save. A saved branch loads as a regular game. Open the Live card to start a fresh session with public feeds.

## Automatic updates

Each time you enter Live Paris, the Mac app checks timetables daily, boat schedules, traffic archives, Vélib’ routes and the public catalogue weekly, and pedestrian profiles, streets and buildings every 30 days. Open **Data updates** in the right panel to check progress. Leave a selected activity to let it switch to the new data. Re-enter Live Paris to load a new street survey. The last working copy stays available offline. Large downloads may continue after leaving Live Paris. Ordinary updates require no game build. The playable railway, passenger model, crime statistics and season archive ship with the game. The six other timetable cities check schedules daily and street data weekly. [Update intervals and cache behavior](EXTERNAL-DATA.md#background-updates)

## Explore

For close-up exploration select **Weather → Streets → Street life → Street detail**. Try **Shop** with pins enabled, **Local** for a city-specific site, or **Indoor routes** for a floor plan with simulated walkers. The [street detail guide](../Assets/Scripts/LiveParis/README.md#street-detail) describes the input surveys and how estimates are made.

For a source-by-source explanation of polling, bundled files, estimates, prerequisites and refresh commands, see the [Live Paris data guide](../Assets/Scripts/LiveParis/README.md).

- **Traffic** lists nearby directed road sections. Select a row to fly to the street, or click a colored lane to inspect its observation date, volume, occupancy, reported traffic class and estimated speed. Switch **Flow off** for an unobstructed view of the cars.
- **Transit** shows scheduled Métro, RER, bus, tram, Transilien, TGV, TER, Intercités and Eurostar movements. Pick a network, then select a line badge or enter a bus line number. Click a vehicle or a row to follow it.
- **Vélib** shows station inventory and estimated rides. Select a green mechanical bike or a blue electric bike to follow it. **Stations** shows bike counts and available docks. **Replay** uses recorded changes.
- **Boats** opens the Seine map. Select a marker or departure to follow the boat in 3D. **Preview at 14:00** lets you explore the afternoon service after the last boat has returned.
- **Incidents** lists reported crashes, hazards, queues, closures and roadworks. Select a pin or a report to see its source, description and active period. Reports outside the street survey open on the regional map.
- **Flights** lists airborne aircraft by distance from central Paris. Select one to follow it. The camera adjusts for size and turns with the aircraft. Right-drag for a different angle. The small map shows its ground track. Select the map to return to the region. **CDG**, **ORY** and **LBG** mark Charles de Gaulle, Orly and Le Bourget.
- **Open data** searches public datasets by French title, theme or provider. **Central Paris** filters for datasets with a result near the centre at import time. Choose a map layer to fetch up to 100 nearby records, then pan and select **Search here** to refresh. Click a pin or list row for details. **All sources** includes entries with a publisher link only.
- **Sources & accuracy** explains the age and coverage of each layer. The bottom bar reports the time since each successful download. Individual observation times can be older.

| Control | Action |
| --- | --- |
| Drag or WASD | Pan |
| Wheel or trackpad | Zoom |
| Right drag or Q / E | Orbit in 3D |
| M | Toggle the regional map |
| H | Return to the selected city centre |
| N | Switch between local sunlight and a daylight preview. Observation times stay the same. |
| F2 | Hide or show the 3D controls |
| Escape | Show hidden controls, leave the regional map or flight view, then return to your city |

## Following public transport

For the local networks, the line colours, stops, paths and times come from the [Île-de-France Mobilités timetable](https://prim.iledefrance-mobilites.fr/jeux-de-donnees/offre-horaires-tc-gtfs-idfm). The onboard display shows the destination and progress toward the next stop. The countdown changes to departure time during a scheduled stop. The vehicle follows its own trip pattern, including branches, express sections and early termini.

The game estimates positions between scheduled stops. Matched SNCF trips can receive real delays or cancellations. Most regional services follow the timetable. A simulated service reduction is labelled in the vehicle card. A cutaway view keeps trains and the selected tram visible behind buildings. Articulated trams and buses also appear in close street views. They follow the published route separately from simulated traffic. Track heights, vehicle lengths, liveries and train compositions are approximate.

Choose **Tram** or **Transilien** for a regional overview. Click a coloured line badge to frame that line’s active branches, then select a vehicle or its destination in the list to follow it. **All** restores the network view. The Tram filter includes T1, T2, T3a, T3b and T4 through T14, including tram-trains. Transilien covers H, J, K, L, N, P, R, U and V. A replacement bus with the same line number appears under **Bus**.

Switch between **City 3D** and **Regional map** with **M**. Following continues on the map outside the 3D survey. Drag the map to pause the camera. **Follow vehicle** resumes tracking, while **Stop following** clears the selection. **Routes** and **Labels** toggle the overlays. For the full bus network, the game draws nearby paths to keep the map legible. Select a line to isolate it.

The bundled Île-de-France Mobilités feed covers **29 December 2026 to 27 January 2027**. It includes 16 Métro lines, RER A–E, 15 tram lines, nine Transilien train lines and 1,956 bus routes across Île-de-France. The importer excludes 116 bus trips without shapes and 412 whose stops could not be reliably matched in order. Duplicate bus numbers across operators can match more than one route. Outside the coverage period, the game uses the latest matching weekday and shows **Archive** and its date.

### Trains into and out of Paris

Choose **TGV**, **TER**, **Intercités** or **Eurostar**, then **Arrivals** or **Departures**. **All** shows both directions. Each badge gives the train number. Each row shows the other end of the journey, the Paris station and its scheduled Paris time. Select a train to follow it and see its next scheduled call. All clocks use Paris time, including services to and from London. Between trains the panel shows when the next service is expected to enter the map.

The bundled mainline timetable covers **29 December 2026 through 26 February 2027**. It includes TGV INOUI, Lyria and OUIGO under TGV, regional TER trains, daytime and overnight Intercités, and Eurostar trains using Gare du Nord. It includes journeys that start or end at a Paris terminal. Trains bypassing the city, replacement coaches, ICE and other operators are outside this selection. After the timetable expires the nearest previous matching weekday in the file is labelled **Archive**.

The map shows up to 65 km along the railway from the Paris terminal. Each train enters or leaves the map at that boundary. The next scheduled stop may lie beyond it. The position estimate allows for slower approaches to the terminals, acceleration, braking and scheduled stops. SNCF routes use Train Nomade rail geometry derived from OpenStreetMap. Some express services share another train’s mapped approach. Eurostar publishes its continental routes, and London services use the same LGV Nord approach within this area. The map cannot identify the exact track, platform or train set. Services running together may overlap.

On this Mac, run `./Tools/LiveParis.command --refresh-transit` from the project folder to request an immediate timetable refresh. Ordinary launches update automatically when due.

## Boats on the Seine

Select **Batobus**, **Mouches** or **Parisiens** to isolate an operator. The times at the right of the sailing list are departures from the initial pier, in Paris time. The detail card shows progress to the next stop or the return pier. Drag to pause the camera, use **Follow boat** to resume and press **M** to switch views. Boats also appear on the water while you explore Paris in 3D.

- [Batobus](https://www.batobus.com/fr/parcours) follows the nine stops from the Eiffel Tower along the left bank to Jardin des Plantes, then back along the right bank. The [published service window](https://www.batobus.com/fr/informations-pratiques) sets the first and last departures. Intermediate starts are spaced about 25–26 minutes apart. The [Batobus FAQ](https://www.batobus.com/fr/faq) gives a 102-minute loop. Its individual leg times add up to 109 minutes, so the game keeps the first 13-minute leg and scales the rest to fit, including short pauses at the piers.
- [Bateaux-Mouches](https://www.bateaux-mouches.fr/fr/croisiere/informations) runs sightseeing trips from Port de la Conférence, weekend lunch cruises and evening dinner cruises. Times use the operator’s seasonal frequencies and cruise durations.
- [Bateaux Parisiens](https://www.bateauxparisiens.com/upload/pdf/1320/4_New%20FR%20Horaires%202026-2027.fr.pdf) follows the published sightseeing departures from Port de la Bourdonnais, including the December holiday exceptions. Beyond the 2 November 2026 to 25 March 2027 table, the app labels the recurring service patterns as seasonal estimates.

Positions are estimates. Routes follow the operators’ itineraries on the game’s mapped river, with modeled lanes, turnarounds and pier approaches. The app has no vessel GPS feed. It cannot confirm cancellations, temporary route changes or unscheduled traffic such as private boats and barges. The afternoon preview starts at 14:00 on the displayed date and advances at normal speed, using the schedules alone. The other data sources keep their own observation times. Select **End preview** or leave Boats to return to the Paris clock.

## Vélib bikes

The public [Vélib’ Métropole GBFS service](https://www.velib-metropole.fr/fr/donnees-open-data-gbfs-du-service-velib-metropole) gives station totals. The game checks the status feed every 62 seconds while Live Paris has focus. **Stations** lists nearby docks and shows mechanical and electric bikes separately. The footer distinguishes the publication time of the network snapshot from the most recent individual station timestamp. These can differ substantially even when bike counts are changing.

**Rides** needs two distinct, recent snapshots. A decrease in bikes with corresponding free space gives an estimated departure. The game skips closed stations, changes between bike types, changed dock capacity and large inventory changes. It rejects old or repeated snapshots and gaps over three minutes. The first minute can show a labelled replay from 29 December 2026. Selecting **Replay** keeps the recorded sample open. Select **Rides** to return to the feed.

The destination is a prediction. The model favours connected stations with free docks and recent returns, along paths with more cycling infrastructure. It accounts for the type of bike and approximate riding distance. A short-lived return and checkout at the same station can cancel out. Maintenance and operator rebalancing can look like rides. Counts cannot identify individual customers, true origin and destination pairs or GPS positions. The game does not subtract its estimates from observed inventory.

The bundled network covers 1,526 stations. All except Île de la Jatte have candidate rides. Its nearest connected link was over 200 m away. Routes begin and end at the nearest usable street segment. The median gap from a dock is 4.6 m. On a selected route, coloured stretches mark mapped bike lanes, tracks and greenways. Pale stretches indicate street, contraflow or shared links. Lane offsets, signal waits and speeds are simulated. The regional map follows rides outside the surveyed 3D area. This is a visualization and cannot supply navigation directions.

## Traffic from last week

Live Paris uses Paris Open Data for road traffic counts. At 08:42 on Monday in Paris, it uses the previous Monday’s 08:00–09:00 measurements. At 09:00 it switches to the next hour. This follows the Paris clock even when the clocks change or your computer is in another time zone.

**Last week** marks roads with a reading from seven days earlier. **Archive** marks roads using the same weekday and hour from the most recent available reference week. This also covers the missing hour after the spring clock change. Select a road to see its observation date and estimated speed. Flights and incident reports keep their own update schedules.

## Where the data comes from

Live Paris requests public data directly from each provider without an account or key. The standard feeds use a fixed area around Paris. Open data queries use your in-game map centre. They contain no save data or device location.

| Layer | Data and timing | Interpretation |
| --- | --- | --- |
| [Vélib inventory](https://transport.data.gouv.fr/datasets/velib-velos-et-bornes-disponibilite-temps-reel) | Station metadata refreshed weekly. Station status refreshed every 62 seconds. | Trip estimates use the original GBFS feed. If the feed stalls, the [Paris Data mirror](https://opendata.paris.fr/explore/assets/velib-disponibilite-en-temps-reel/) supplies station counts. Its reports never generate rides. |
| [Paris cycle infrastructure](https://opendata.paris.fr/explore/assets/amenagements-cyclables/) and [OpenStreetMap via Geofabrik](https://download.geofabrik.de/europe/france/ile-de-france.html) | Paris inventory of 9 December 2026 and the Île-de-France extract downloaded on 29 December. | Directed links, bike access, contraflow, tracks, lanes, bridges and junction signals. |
| [Bike counters](https://opendata.paris.fr/explore/assets/comptage-velo-donnees-compteurs/) and [multimodal counts](https://opendata.paris.fr/explore/assets/comptage-multimodal-comptages/) | 113 sites for the four weeks beginning 23 November 2026. Only cycling counts contribute. | A modest preference for popular routes. These counts include private cycles and never generate Vélib departures. |
| [Paris roadworks](https://opendata.paris.fr/explore/assets/chantiers-perturbants/) | Active notices mentioning cycling, checked every 30 minutes. | Gold exclamation marks link to the report. The game lowers the chance of estimating new trips nearby because some notices describe temporary changes. |
| [Hub’Eau at Austerlitz](https://www.hydro.eaufrance.fr/stationhydro/F700000103/fiche) | Every 10 minutes with focus in playable Paris or the Boats view outside preview and replay. | Gauge height and flow at the displayed observation time. Readings older than two hours are hidden. |
| [Batobus station countdowns](https://www.batobus.com/fr#traffic) | Checked every 90 seconds during service hours while Boats is open and the app has focus. | Recent matching predictions can adjust the shuttle estimate by up to eight minutes. Missing, closed or unchanged boards fall back to the schedule after at most 165 seconds. |
| [Île-de-France Mobilités GTFS](https://transport.data.gouv.fr/datasets/reseau-urbain-et-interurbain-dile-de-france-mobilites) | Timetable snapshot refreshed daily. The Paris clock selects active services and calendar exceptions. | Positions follow published shapes. Timing includes previous-day service after midnight. Equal rounded stop times are interpolated. |
| [SNCF Voyageurs](https://transport.data.gouv.fr/datasets/horaires-sncf) and [Eurostar](https://transport.data.gouv.fr/datasets/eurostar-gtfs-plan-de-transport-et-temps-reel) | Scheduled Paris arrivals and departures, train numbers and intermediate calls. | Estimated positions. SNCF delay and cancellation reports can change mainline runs matched by train number and service date. |
| [Train Nomade](https://trainnomade.fr/donnees/traces-ferroviaires/) and Eurostar | Rail paths near Paris. | Inferred routes and shared approaches. Credits and licences are in the bundled notice. |
| [Ville de Paris permanent traffic counts](https://opendata.paris.fr/explore/assets/comptages-routiers-permanents/) | Same weekday and hour last week in Paris. Retry every 15 minutes if unavailable. | A detector measures hourly volume and occupancy. The game estimates density, speed, routes and individual vehicle motion. The closest 3D vehicles use the game's mapped street network, traffic signals and following rules. Distant traces use the published section shapes. |
| [Ville de Paris road events](https://opendata.paris.fr/explore/assets/circulation_evenement/) | Every 5 minutes. Expire after 20 minutes without a fresh download. | Reports are filtered by start and end time. Matching directed closures block simulated routes. Nearby works can lower modeled speeds. |
| [Bison Futé / DGITM](https://transport.data.gouv.fr/datasets/evenements-routiers-sur-le-reseau-routier-national-non-concede) | Every 3 minutes. Non-concession national roads within 60 km. Expire after 15 minutes without an update. | One priority report per situation. Point reports place a marker without guessing which lane to close. Coverage is partial. There is no emergency dispatch feed. |
| [adsb.lol](https://www.adsb.lol/docs/open-data/api) | ADS-B observations within 65 nautical miles. Usually every 20 seconds in the foreground. | The game uses reported coordinates, track, speed, altitude, climb rate and bank angle when available. It estimates motion up to 30 seconds from each fix and drops positions older than 100 seconds. Ground targets and flights outside receiver coverage may be absent. |

The four aircraft families cover twinjets, four-engine jets, regional turboprops and light planes. The game chooses a family and approximate size using the reported aircraft type. Unknown types use a twinjet. Paint schemes are original. Landing gear position is estimated from height, speed and climb rate.

The anonymous aircraft allowance is shared by IP. The game slows requests after 360 and caps local use at 480 per UTC day, leaving headroom under the provider's 500-request limit. On a shared network the feed may reach its limit earlier. Source errors are displayed separately. Missing flights and incidents are never filled with fictional records.

The offline traffic reference contains 1,656 directed sections for 7–13 December 2026. When last week’s reading is missing, the game uses the matching weekday and hour in that week. Sections with no valid reading in either source are omitted. The core 3D street network spans about 8.2 km per side, with additional surveyed areas around it. Regional flight views use the game's map textures. This mode is intended for exploration only.

## Development

The instructions below cover the original editions bundled for offline use. [Automatic refresh and cache recovery](../Assets/Scripts/LiveParis/README.md#paris-data-and-updates-on-mac) are separate.

To replace the installed public transport fallback, run the [transit importer](../Tools/Maps/live_transit.py) with Python 3.10+, NumPy and Shapely 2, then rebuild the main app. The importer downloads the current IDFM feed, validates coverage and replaces the bundled timetable. To reuse a local feed, add the ZIP path as the first argument.

```sh
python3 Tools/Maps/live_transit.py
python3 Tools/Maps/check_live_transit.py
python3 Tools/Maps/live_trains.py
python3 Tools/Maps/check_live_trains.py
./Tools/mac.sh build
```

The second command checks each tram and Transilien trip against the downloaded ZIP, including its route geometry, service dates, stops and times. Pass the same ZIP path to both scripts when using a local feed.

The [mainline importer](../Tools/Maps/live_trains.py) downloads both operators’ GTFS feeds and Train Nomade geometry. Use `--cached` to replay the saved inputs. It collects 60 service days plus the previous day for overnight arrivals. The checker compares the timetable with the original files, including train numbers, service masks, station order, local call times, Paris terminal times and platform distances. A missing corridor fails the import before replacing the bundled database.

Use the [Vélib importer](../Tools/Maps/live_velib.py) with the map dependencies and Python package `osmium` (tested with 4.4.0). Run `python3 Tools/Maps/live_velib.py` to download the inputs and compile candidate paths. Update the four-week counter window in the importer when refreshing the data. `--cached` keeps the local source files and `--routes-only` reuses the cached directed graph. To replace the recorded example, run `python3 Tools/Maps/live_velib.py --record 15` before rebuilding. The recording stores public station totals. Run `python3 Tools/Maps/check_live_velib.py` with the cached inputs to verify the route lengths, facility shares, station locations and every saved count against the raw snapshots. The Live Paris QA checks the network, filtered deltas, both bike models, station selection and duplicate updates.

Run `python3 Tools/Maps/live_seine.py` with NumPy, SciPy and Shapely to rebuild `ParisSeine.json` from the shoreline in `5.city`. The script checks pier distances, measures the gangways, excludes berths beneath bridges and samples hull clearance every two metres before writing the routes. Update the operator calendars in [ParisSeine.cs](../Assets/Scripts/LiveParis/ParisSeine.cs) when new timetables are published. The Live Paris test covers the Boats tab, movement for all three operators, a Batobus stop, end of service and preview mode.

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

### Playable Paris buses

On 2 May 2026 the simulation uses archived departures and ordered stops. Other dates use their own frequency with representative routes by direction. Lines without a pattern keep their aggregate service. Stop demand varies with nearby homes and jobs. Trips reserve space for timed rail connections, carry cohorts between stops and leave overflow for a following service or another mode. Trip times account for boarding, alighting, road queues, traffic lights and mapped bus lanes. Active buses contribute local road pressure. The fleet readout represents simulated service, including sections outside the playable grid. Individual street meshes are illustrative.

Daily line totals use the departure hour of each trip. Stop destinations, passenger counts, congestion effects and delays are estimates. Archived schedules cannot identify actual skipped services or measure passengers aboard. See Tools/Maps/README.md for the paired game-day test and reporting coverage assumptions.
