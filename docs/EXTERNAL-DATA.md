# Tidehaven external data reference

Use this guide to trace a value on screen back to its source. It covers the eight real maps, the Mac player’s online features and optional imports. The tables describe the project’s importers and the current workspace’s bundled files. A configured source may be unavailable, delayed or incomplete. Intervals are the game’s request policy, independent of the publisher’s release schedule.

[By city](#city-coverage) · [Static files](#bundled-geography-and-surveys) · [Playable Paris](#playable-paris) · [Background updates](#background-updates) · [Runtime feeds](#runtime-feeds) · [Optional inputs](#on-demand-and-optional-inputs) · [Cache and replay](#storage-and-recovery) · [Verification](#checking-a-release)

## Follow a value from source to screen

| If you see… | Source and retrieval | Interpretation |
| --- | --- | --- |
| An aircraft moving now | Unity requests recent aircraft fixes from adsb.lol and reads each position’s timestamp. | A measured position with short extrapolation. Aircraft disappear when the fix expires. |
| A train moving now | The helper downloads a GTFS timetable. Unity interpolates between calls and can match some operator updates. | Generally a scheduled position. Check the service label for exceptions. |
| A busy Paris street | Unity requests the matching hour **seven Paris calendar days earlier**, tries weeks two to four if that hour is absent and fills gaps from the archive. | Observed volume and occupancy, simulated vehicles, lanes and speeds. Current closure reports arrive separately. |
| Riders in a playable Métro carriage | Offline importers fit passenger demand to public counts and timetables. The simulation assigns seats and standing room. | Game passengers. The operator does not report this carriage’s current load. |
| A crime alert | The game schedules fictional reports using annual police statistics already in the app. | **Recorded** shows official district counts. **Simulated alerts** uses the game clock. Neither supplies live incident locations. |

**Three clocks matter.** Live observations have a source time and a retrieval time. The viewer uses local civil time or the replay cursor. The playable city runs on its own clock, which can pause or accelerate. Pausing gameplay does not freeze the external feeds. [Play Live Paris](LIVE-PARIS.md#paris) opens the game. **All feeds** opens the viewer. **Start** uses installed city data, although automatic rain can still request a gauge reading on supported maps.

Most data reaches the app in one of three ways.

1. **Offline import.** Python tools in [Tools/Maps](../Tools/Maps/README.md) download or read cached releases, clip and project geometry, join identifiers, aggregate observations and write [StreamingAssets/Regions](../Assets/StreamingAssets/Regions). Unity packages these assets. Rebuilding the app alone does not fetch new editions of every dataset.
2. **Background update.** The Mac build packages [ParisData](../Tools/Maps/build_updater.sh), a standalone helper. Unity starts it with a seed directory and a writable cache. [live_update.py](../Tools/Maps/live_update.py) dispatches the Paris, world, district and short-interval jobs. The player reads completed files. No Python installation is needed to play.
3. **Direct request.** Unity’s [ParisFeed](../Assets/Scripts/LiveParis/ParisFeeds.cs) downloads an observation or requested page, decodes and validates it, then publishes the result. Some channels also record a compressed replay sample. A changing animation alone says nothing about the source’s age.

### Reading Data health

Select the **Paris clock ›** in the playable city or **Data health** in the live viewer. The [panel](../Assets/Scripts/LiveParis/DataHealth.cs) reads the active session once per second while open. It preserves the selected activity, including feeds that refresh only in the Boats or Drains view. The regular viewer pauses playable Paris. Replay has its own coverage indicators.

- **Observations** shows report times when available. A recent download can contain expired observations. “Fetched” measures retrieval age when the publisher supplies no usable time. A station network can have missing or late reports even when its newest report is current.
- **Models & events** uses the applicable forecast interval for models and the file receipt for calendars. A future event date tells you when it takes place. It cannot indicate how recently the listing was checked. Next checks are estimates subject to focus, active tabs, helper wake-ups, rate limits and backoff.
- **Districts** in Paris lists the installed editions and mapped counts. Select **Bélib’ reports** to compare the newest connector update with the last download and check recent coverage.
- **Emergency** in Paris compares the start of the latest complete flu week with the download time and lists the historical health and facility editions. [Rescue → Impact](PARIS-EMERGENCY-MAP.md#city-consequences) shows simulated outcomes during play. Individual injuries, deaths, property losses, insurance claims and municipal costs come from game rules.
- **Stored data** shows update dates, coverage and archive use. A current update date can accompany an old operator schedule. A replacement marked **Ready** waits for the activity to close or the city to reopen.

Use the [public probe](DATA-HEALTH-CLI.md) to check endpoints independently of the player. See [Paris source tests and credential setup](PARIS-FRESHNESS.md), [bulk importer repairs and limitations](PROVIDER-REPAIRS.md) and [playable effects](PARIS-DATA-GAMEPLAY.md). The probe and the player's local session can give different readings.

## City coverage

The number is the map ID used in filenames and cache paths. All eight have an offline city, airport weather, aircraft and local history. IDs 5–11 also have district surveys and the short-interval helper. See [station IDs, data links and road coverage](../Assets/Scripts/LiveParis/README.md#coverage-by-map) and [operator matching rules](../Assets/Scripts/LiveParis/README.md#live-transit-and-events).

| Map | Schedule and service inputs | Bikes, roads and local activity |
| --- | --- | --- |
| 5 Paris | Île-de-France Mobilités (IDFM), SNCF, Eurostar, Train Nomade geometry, Seine operators. SNCF trip updates and service alerts, optional IDFM disruptions. | Vélib’ Métropole, city traffic and cycling counts, works, Bison Futé, terraces, public lighting, events, utility networks and crime statistics. |
| 6 San Francisco | SFMTA Muni and BART schedules, BART real-time predictions and advisories. Union Square uses this city’s feeds. | Bay Wheels, CHP logs (3 min), SFMTA parking meters and sessions, street sweeping, trees and MLB Giants home games. |
| 7 New York | MTA subway, Manhattan buses and NYC Ferry schedules. Subway Now service estimates and Times Square arrivals derived from MTA data. | Citi Bike, NYC DOT closures (hourly) and historical counts, TLC yellow taxi trips and zones, MTA hourly entries, mapped sidewalks and selected Manhattan event permits. |
| 8 London | Greater London GTFS via the GB feed splitter. TfL line status and Oxford Circus arrivals. | Santander Cycles, TfL road disruptions (3 min), DfT annual flows, NUMBAT, cycling infrastructure and cultural venues. |
| 9 Tokyo | Toei rail and bus schedules, reported stations, line information and delay estimates via ODPT. Partial rail coverage. | Docomo Bike Share, MLIT/JARTIC counts (5 min, about 20 min behind), MLIT station use, Tokyo Station indoor plans and PLATEAU buildings. |
| 10 Barcelona | FGC and TRAM schedules plus AMB and TMB buses. FGC positions and status. | Bicing, municipal traffic sections and states, street trees, beach reports and Meteocat rainfall. |
| 11 Dubai | RTA schedule via Dubai Pulse conversion, archived weekday when out of date. Optional GTFS-RT. | Careem Bike, Salik time and toll assumptions, KHDA school statistics and Dubai Land Department projects. No default road incident feed or drainage map. |
| 12 Amsterdam | Schiphol and Rotterdam weather, aircraft and recorded history. No world timetable, bike inventory or district/pulse jobs. | Installed points of interest, Waternet drainage and Schiphol rain. |

## Bundled geography and surveys

These are installed inputs. Rows with a refresh path also have a separately managed local edition. In filenames, `N` means the map ID. See the [source notice](../Assets/StreamingAssets/Regions/NOTICE.txt), [Apache 2.0](../Assets/StreamingAssets/Regions/Apache-2.0.txt), [CDLA](../Assets/StreamingAssets/Regions/CDLA-Permissive-2.0.txt) and [Foursquare notice](../Assets/StreamingAssets/Regions/Foursquare-NOTICE.txt) for credits and terms and the [map manifest](../Assets/StreamingAssets/Regions/regions.json) for origins and counts.

| Source | Preparation and player files | Refresh boundary |
| --- | --- | --- |
| OpenStreetMap via OpenFreeMap / OpenMapTiles | [regions.py](../Tools/Maps/regions.py) and [compile.py](../Tools/Maps/compile.py) decode vector tiles, project coordinates, build lots, roads, water and meshes. `N.city`, `N.png` and atlas images `AtlasN_7/9/11.png` for IDs 6–12. [Amsterdam](../Tools/Maps/amsterdam.py) also produces `Places12.json`. | Base city and preview stay installed. Live Paris can select a newer coherent map group. |
| Mapped road and building geometry | [Tunnel approaches](../Tools/Maps/tunnels.py) and [block fitting](../Tools/Maps/fit_blocks.py) produce `N.roads` and `N.fit` for IDs 5–11. | Bundled, with Live Paris replacements in its map group. |
| Street, place and building names | [MapLabels.tsv](../Tools/Maps/place_labels.py) from OpenFreeMap tiles and [BuildingNames.tsv](../Tools/Maps/building_names.py) from Overture building names for IDs 5–11. Search uses local labels. | Generated offline. The separate activity POIs for IDs 6–11 can refresh. |
| Meta/WRI canopy, JRC GHS-POP, NASA GIBS VIIRS and Overture Buildings | [Atlas](../Tools/Maps/live_atlas.py) samples raster windows. [Buildings](../Tools/Maps/live_buildings.py) reads selected Parquet row groups and matches footprints. `LiveN.bin` and `FacadesN.bin` cover IDs 5–11. | Installed reference. District updates provide more recent vegetation and brightness. Tree positions and unmatched attributes are estimated. |
| OpenStreetMap, Hauts-de-Seine collectors, San Francisco PUC, NYC DEP, Amsterdam Waternet | [drainage.py](../Tools/Maps/drainage.py) projects lines, structures and inlets into `DrainageN.bin` for 5–10 and 12. | Fixed partial surveys. The game computes water movement and road effects. |
| Météo-France, Meteostat, JMA and Meteocat | [storm_rain.py](../Tools/Maps/storm_rain.py) builds `StormRain.json`, seven historical storm excerpts for the drainage maps. | Installed replay scenarios. Current rain is a separate station request. |
| Paris street photography, footprints and attributes | [StreetVision](../Tools/Maps/StreetVision/PARIS.md) combines Panoramax, Overture, IGN BD TOPO, Apur and BAN. `ParisStreetVision.bin` and `ParisStreetVision.idx` hold derived wall data, `ParisStreetBoundary.json` holds roadside features and [ParisStreetSources.tsv](../Assets/StreamingAssets/Regions/ParisStreetSources.tsv) records photo credits. | Offline reconstruction. Coverage depends on matching a wall. No runtime street-photo download. See [Vendôme](VENDOME.md), [Rue des Beaux-Arts](STREET_VISION.md) and the separate [Lavirotte comparison credit](../Assets/StreamingAssets/ParisComparison/Credits.txt). |

## Playable Paris

The simulation reads the files below from the installed Regions folder. Refreshing a viewer timetable does not replace saved rail IDs, refit passenger demand or rewrite the game’s installed railway. Current events and some conditions can still change gameplay.

| Installed files | What goes in | What the game computes |
| --- | --- | --- |
| `ParisRail.json`, `ParisRegion.bin`, `ParisTracks.bin` | IDFM stations, lines, alignments and GTFS, SNCF TER GTFS. [Regional import](../Tools/Maps/README.md#greater-paris) selects 8 January 2027 as its reference service day. [Track builder](../Tools/Maps/paris_tracks.py) links calls to geometry. | Service patterns, transfers, platform use, paths and vehicle motion. M18 includes simulated service. |
| `ParisEntries.bin` | [Ridership import](../Tools/Maps/README.md#parisentriesbin) joins IDFM daily validations and hourly profiles, OMNIL workbooks, SNCF boardings, service calls and rolling-stock references. | Typical boardings and loads by time band, seat limits, standing room and missed boardings. |
| `ParisMobility.json` | [Mobility import](../Tools/Maps/README.md#playable-demand-and-psglorient-replay) joins INSEE 2022 flows, commune and arrondissement polygons, IDFM surface validations, timetable connections, PSG fixtures and Paris road counters. | Commuter destinations, passenger transfers, surface demand and event-related road pressure. |
| `ParisSeason.json` | [Season calibration](../Tools/Maps/README.md#paris-season-calibration) uses dated PSG fixtures and attendance, controls, traffic counts, IDFM line data, city works, selected RATP notices, Open-Meteo archive and Orly visibility via Iowa Environmental Mesonet. | Retrospective match effects, weather adjustments, scheduled restrictions and service demand. This archive is distinct from the satellite file `Season5.bin` and the current event calendar. |
| `ParisUtilities.bin` | [Utility import](../Tools/Maps/paris_utilities.py) combines Enedis infrastructure and demand, Base Adresse Nationale, OSM via Geofabrik, 2025 RTE regional profiles, 2024 Apur/Eau de Paris water totals and reservoir references. | Demand allocation and inferred directions and flows. Current regional MW can scale the model. Seine height is independent of drinking-water demand. |
| [ParisFire.json](PARIS-FIRE.md) | [Importer](../Tools/Maps/paris_fire.py) filters the 2016 Interior Ministry directory to 55 sites and attaches 2024 BSPP activity for the full brigade territory. | Stations within the playable network supply simulated crews. Area totals guide the frequency and mix of fictional calls. |
| [ParisHospitals.json](PARIS-HOSPITALS.md) | [Importer](../Tools/Maps/paris_hospitals.py) joins 2025 DREES SAE emergency services to FINESS and validates 381 RATP and SNCF AED points against rail stops. | 32 emergency sites in the package include 3 SAMU and 11 SMUR sites. The game filters for mapped roads and age eligibility. SMUR sites can supply a simulated mobile team. Annual visits scale simulated treatment capacity. AED proximity affects selected calls. |
| [ParisHealth.json](PARIS-HEALTH.md) | [Importer](../Tools/Maps/paris_health.py) summarizes 2,556 DREES daily counts and 156 Santé publique France weekly flu values for Paris. | The [dispatch model](PARIS-DISPATCH.md) uses the calendar profile offline. Live inputs can raise demand with flu, heat, rain, PM2.5 and event crowds. |
| [ParisRoadRisk.json](PARIS-ROAD-RISK.md) | [Importer](../Tools/Maps/paris_road_risk.py) aggregates ONISR BAAC 2024–25 injury collisions by sector, time and rain. | The [Districts](PARIS-DISTRICTS.md) safety policy changes simulated crash demand. Rescue routes to generated locations. |
| [ParisPrices.json](PARIS-PRICES.md) | [Importer](../Tools/Maps/paris_prices.py) combines geolocated 2025 DGFiP transactions and Paris reference rents into a tile lookup and quartier benchmarks. | Home valuations and asking rents. Existing contracts follow renewal rules. |
| [ParisUpkeep.json](PARIS-UPKEEP.md) | [Importer](../Tools/Maps/paris_upkeep.py) groups July–September 2026 Dans Ma Rue reports into 512 m sectors. | Simulated crews serve queues that affect local traffic. |
| [ParisCooling.json](PARIS-COOLING.md) | [Importer](../Tools/Maps/paris_cooling.py) combines Ville de Paris green spaces and Eau de Paris fountains, captured 2 January 2027. | Estimated walks and cooling capacity reduce heat-related demand when weather is recent. |
| [ParisCharging.json](PARIS-CHARGING.md) | [Importer](../Tools/Maps/paris_charging.py) groups Bélib’ connectors by coordinates, captured 2 January 2027. | Locations and IDs for modeled queues, traffic and cable demand. Connector states refresh separately. |
| [ParisCrime.json](../Assets/StreamingAssets/Regions/ParisCrime.json) | [Importer](../Tools/Maps/paris_crime.py) extracts eight complete series from the [SSMSI municipal release](https://www.data.gouv.fr/datasets/bases-statistiques-communale-departementale-et-regionale-de-la-delinquance-enregistree-par-la-police-et-la-gendarmerie-nationales), checks the departmental totals and joins [Paris polygons](https://opendata.paris.fr/explore/dataset/arrondissements/) by INSEE code. | 320 counts across 20 districts and two years. Each series keeps its own unit. Only burglary, unarmed robbery and criminal damage generate [simulated reports](../Assets/Scripts/LiveParis/README.md#paris-crime-map). During the day, fictional reports from the previous hour can influence patrol destinations for staffed, connected stations. Reports never automatically close streets. |

## Background updates

### Paris on entry

[ParisUpdates.cs](../Assets/Scripts/LiveParis/ParisUpdates.cs) starts the helper on entry to Live Paris. [JOBS, SEED and FILES](../Tools/Maps/live_update.py) define the periods, dates for bundled editions and required outputs. Due dates use Paris calendar days. Keeping a session open past midnight does not start another maintenance pass.

| Due | Inputs and conversion | Published group |
| --- | --- | --- |
| Daily | [IDFM GTFS ZIP](../Tools/Maps/live_transit.py). Join routes, stops, shapes, trips, stop times and service calendars, then verify the compiled timetable. | `transit` → `ParisTransit.bin` |
| Daily | [SNCF and Eurostar GTFS](../Tools/Maps/live_trains.py) plus Train Nomade GeoJSON. Compile terminal calls and paths. A failed geometry request can use packaged alignments. | `trains` → `ParisMainline.bin` |
| 7 days | [Batobus, Bateaux-Mouches and Bateaux Parisiens](../Tools/Maps/update_boats.py) web pages, PDFs and school dates. Partial results retain usable prior entries. Seasonal rules cover missing dates. | `boats` → `ParisBoats.json` in cache, first requested on entry |
| 7 days | [Paris Data permanent counters](../Tools/Maps/live_paris.py). Compile seven days starting two Mondays before the current week. Move back a week to avoid a clock change. | `counts` → `ParisCounts.bin` |
| 7 days | [Twelve public catalogues](../Tools/Maps/live_layers.py). Page through metadata, inspect licences and fields, probe eligible spatial queries. | `layers` → `ParisLayers.json` |
| 7 days | [Vélib’ station list, cycle facilities, OSM and four weeks of counters](../Tools/Maps/live_velib.py). Build cycling paths and a replay sample from six station snapshots 62 seconds apart. | `bikes` → `ParisVelib.bin`, `ParisVelibSample.bin` |
| 30 days | [IDFM station locations, daily validations, hourly shares and holidays](../Tools/Maps/live_footfall.py). Build time profiles for walkers. The bundled edition has 475 station complexes from Q2 2026. | `footfall` → `ParisFootfall.json` |
| 30 days | [One OpenFreeMap edition](../Tools/Maps/update_map.py) for the centre, surrounding streets, address and link indices, shore and Seine paths. Retain the installed rail hub IDs. | `map` → `5.city`, `5.roads`, `5.fit`, `ParisWorld.bin`, `ParisLife.bin`, `ParisLinks.bin`, `ParisSeine.json`, `Paris7.png`, `Paris9.png`, `Paris11.png` |

[LiveParisMode.cs](../Assets/Scripts/LiveParis/LiveParisMode.cs) picks a complete map group on entry **before** creating the playable Live Paris session. Re-enter to load a newer map. Timetables, boats, bikes and catalogues can swap after leaving their activity. Counts wait until no road is selected. Footfall can update during the session. The ordinary Paris start still uses installed map data. When the date falls outside a timetable’s range, the viewer can use a matching archived weekday. Check the service date and **Archive** label before interpreting a train’s position.

### Other cities and district surveys

For IDs 6–11, [live_world.py](../Tools/Maps/live_world.py) checks the city’s local date on entry. A daily job compiles GTFS into `WorldN.bin`. Weekly jobs rebuild [CityBikes stations, OpenFreeMap paths and activity points](../Tools/Maps/world_streets.py) into `BikesN.bin` and `PlacesN.json`. [Road counts](../Tools/Maps/world_counts.py) are weekly for New York and London only (`Counts7.json`, `Counts8.json`). They can keep the previous estimates if retrieval fails. The game waits for active selections to clear before switching editions.

For IDs 5–11, [CityPulse.cs](../Assets/Scripts/LiveParis/CityPulse.cs) checks district file ages on entry and about once a day while active. [city_survey.py](../Tools/Maps/city_survey.py) refreshes individual files. Reopen the city to load them. The period is how often the game checks or regenerates a product. A fixed source edition can still be years old.

| Interval | Products | External inputs and use |
| --- | --- | --- |
| 7, 30 or 90 days | `ProfileN.bin` | Paris cycling counts and SF parking meters weekly. New York TLC taxi zones and trips and Barcelona road sections monthly. London TfL NUMBAT and station coordinates every 90 days. [Local profiles](../Assets/Scripts/LiveParis/README.md#local-public-sources) |
| 14 or 30 days | `StreetLocalN.bin` | New York MTA ridership every 14 days. Paris terraces, SF street sweeping, TfL cycle facilities, Japanese station totals, Barcelona trees and Dubai school data every 30 days. [Street life](../Assets/Scripts/LiveParis/README.md#city-specific-street-data) |
| 28 days | `SeasonN.bin` | NASA GIBS VIIRS seasonal vegetation and night radiance. |
| 30 days | `LifeN.bin`, `AccessN.bin`, `FrontsN.bin`, `LocaleN.bin` | OSM/Overpass roads, restrictions, street furniture, opening hours, building changes, entrances and parking. Overture Places storefronts. Local lighting, trees, sidewalks, culture, indoor mapping, beaches and construction records. [Detail sources](../Assets/Scripts/LiveParis/README.md#city-specific-detail) |
| 90 days | `AlmanacN.bin`, `ClimateN.bin`, `RunwaysN.bin` | GBIF species observations and holiday rules, ESA WorldCover and Landsat surface temperature, OurAirports runway geometry. These are historical or geographic inputs. |
| 90 days | Tokyo `Chiyoda.bin`, `TokyoWards.bin`, `wards.json` | MLIT PLATEAU building geometry. The catalogue identifies releases for eight wards in addition to Chiyoda. |
| Packaged survey | `GradesN.bin` | [Terrain sources and generation](../Assets/Scripts/LiveParis/README.md#terrain-in-the-regular-game-and-live-mode) for maps 5–11 in both modes. |
| 365 days | `ReliefN.bin` | Copernicus GLO-30 fallback and JRC non-residential built surface. This refresh does not regenerate GradesN.bin. |

## Runtime feeds

These are target intervals under normal conditions. Focus, activity, provider backoff, network errors and sample age can change what appears. The [runtime loop](../Assets/Scripts/LiveParis/LiveParisMode.cs) runs in both playable Live Paris and the viewer. The [endpoint guide](../Assets/Scripts/LiveParis/README.md#runtime-observation-requests) lists individual URLs and decoding rules.

### Direct requests from Unity

| Source | Retrieval and freshness | Use and fallback |
| --- | --- | --- |
| [NOAA Aviation Weather](../Assets/Scripts/LiveParis/ParisWeather.cs) | Airport METAR JSON every 10 min while focused. A 48-hour request plus three overlapping historical windows. | Nearest eligible reports in station priority order, up to 90 min old at the selected time. City weather and surface effects are inferred. |
| [adsb.lol](../Assets/Scripts/LiveParis/ParisFeeds.cs) | JSON within 65 nautical miles, first fix then normally 20 s while focused. Local budget slows after 360 requests and stops at 480 per UTC day. | Up to 30 s of extrapolation. Drop fixes older than 100 s. No invented flights to fill coverage gaps. |
| [Paris Data road counters](../Assets/Scripts/LiveParis/ParisData.cs) | Request JSON on entry and at an hour change using the previous week’s hour-ending timestamp. For an empty or skipped hour, query weeks two to four in one request. Retry failures every 15 min. | Match by directed section. Prefer the nearest usable week, keeping a newer archived value when available. Use the same weekday/hour of the loaded archive for missing readings. The bundled week is 7–13 December 2026. No valid source means no measured value. |
| Paris road events, Bison Futé and cycle works | City JSON every 5 min, national DATEX II XML every 3 min, cycling works JSON every 30 min while focused. | Reject national bulletins more than 30 min from now. Discard after 20, 15 and 120 min since receipt respectively. Apply published time windows. Only matching reports affect routing or bike estimates. |
| [Other road feeds](../Assets/Scripts/LiveParis/LiveLocation.cs) | CHP XML and TfL JSON every 3 min, NYC DOT hourly, MLIT/JARTIC every 5 min. | Expire after 10 min for SF/London, 2 h for NYC and 15 min for Tokyo. Permit windows and traffic counts have different meanings from incidents. |
| [Vélib’ GBFS and CityBikes](../Assets/Scripts/LiveParis/ParisVelib.cs) | Station counts every 62 s in Paris or 90 s on maps 6–11 while focused. Paris mirror every 180 s on failure or stall. | Infer possible trips from samples 30–180 s apart. Reject stale live inventories after 195 s. Paris checks individual station report times too. Mirror data can show docks for under 420 s and never supplies trips. |
| [Bélib’ via Paris Data](../Assets/Scripts/LiveParis/ParisCharging.cs) | Every 5 min in focused playable Paris. Match connector reports to installed IDs. **Districts → EVs** shows recent coverage. | A download expires after 15 min. Individual updates expire after 20 min. Missing or unknown states, replay and offline play use modeled capacity. |
| [RTE éCO2mix via ODRÉ](../Assets/Scripts/LiveParis/ParisPower.cs) | Hourly in focused playable Paris. Read complete Île-de-France demand and exchange rows. | Readings older than 3 h are stale. A built-in time profile supplies the network model. |
| [Hub’Eau Austerlitz](../Assets/Scripts/LiveParis/SeineGauge.cs) | Every 10 min in focused playable Paris or the focused Boats view outside preview and replay. Pair height and discharge at one timestamp. | Hide pairs older than 2 h. Height is relative to gauge zero. The helper also requests a separate height series for replay. |
| [Batobus](../Assets/Scripts/LiveParis/ParisSeine.cs) | Parse HTML countdowns every 90 s from 09:54 to 21:45 Paris time in focused Boats outside replay, preview and automated QA. | Adjust a matching scheduled estimate by up to 8 min. Return to schedule when stale. No vessel tracking. |
| [Rain gauges](../Assets/Scripts/LiveParis/RainGauge.cs) | Tokyo JMA every 5 min. Every 10 min for DWD Orly, Heathrow and Schiphol, Iowa Environmental Mesonet SFO and Central Park, and Meteocat Fabra. | [Automatic weather](../Assets/Scripts/CityWeather.cs) requires focus. In viewer mode, open Drainage. Ignore duplicate intervals. Freshness limits are 4 h in Paris, 2 h at other hourly stations, 90 min in Barcelona and 30 min in Tokyo. Flooding is simulated. |

### Repeated helper requests

[CityPulse](../Assets/Scripts/LiveParis/CityPulse.cs) normally invokes [live_pulse.py](../Tools/Maps/live_pulse.py) about every 75 s while focused on IDs 5–11. Dubai without a configured service feed uses an hourly wake-up. Each file has its own minimum age. A 55-second threshold therefore usually means a request on the next 75-second pass. The helper writes completed JSON snapshots by atomic replacement. Unity checks for changes about every two seconds.

| Snapshot | Minimum age | Input and interpretation |
| --- | --- | --- |
| `service.json` | 55 s | GTFS-Realtime protobuf or provider JSON for the operators above. New York uses Subway Now estimates derived from MTA data. Match supported line or train identifiers. Service observations expire 3 min after receipt. Paris checks each feed header within 10 min of the request, reports missing providers and retains the last snapshot on total failure. Schedules can still run. |
| `flu.json` | 24 h | Paris only. [Odissé / OSCOUR](PARIS-HEALTH.md) all-age share of emergency visits for flu. Accept one completed week dated by Monday in Paris, up to 21 days old and fetched within eight days. Missing or expired data removes the flu adjustment. |
| `localweather.json` | 15 min | Paris only. Open-Meteo 15-minute model at 48.859° N, 2.326° E. Data health shows precipitation and temperature for the latest eligible interval up to 15 min old. This estimate never supplies a measured rain interval. |
| `vigilance.json` | 15 min | Paris only. [Vigicrues IF5 RSS](https://www.vigicrues.gouv.fr/territoire/rss?CdEntVigiCru=IF5) supplies a published colour for the Seine à Paris reach. Data health shows the dated bulletin for up to 24 h. It does not generate game floods or issue safety advice. |
| `sunlight.json`, `atmosphere.json` | 1 h, 3 h | Open-Meteo hourly cloud, radiation and gust forecasts, plus CAMS PM2.5, PM10, dust and optical depth. The game samples one city location and estimates local appearance. |
| `level.json` | 10 min on 5–8, 1 h on 9–11 | Hub’Eau at Austerlitz, NOAA Tides and Currents at SF and The Battery, Environment Agency Tower Pier in London. Open-Meteo Marine modeled sea level for Tokyo, Barcelona and Dubai. Vertical references differ. |
| `swell.json` | 1 h | Open-Meteo Marine waves, swell and currents at one offshore point for SF, NYC, Tokyo, Barcelona and Dubai. |
| `roadstate.json`, `beaches.json` | 260 s, 30 min | Barcelona municipal road states and Generalitat de Catalunya beach reports. Road states are limited to 20 min. |
| `agenda.json` | 3 h | Paris city agenda, Giants home games from MLB, selected NYC event permits, typical visitor hours and optional Ticketmaster. Paris accepts this cache for 48 h. |
| `stadiums.json`, `civic.json`, `idfm.json` | 6 h, 15 min, 5 min | [Paris adapters](../Tools/Maps/paris_events.py) read PSG and Stade de France listings, RadarManif and optional IDFM PRIM disruptions. [ParisEvents.cs](../Assets/Scripts/LiveParis/ParisEvents.cs) accepts files for 72 h, 6 h and 1 h respectively, then checks each event’s time and scope. |

For [time series](../Assets/Scripts/LiveParis/CityPulse.cs), the game takes the latest row at or before the selected time. Sunlight, air quality, waves and modeled sea levels allow a 90-minute gap. Measured water levels allow two hours. These limits apply to the sample time, separately from the file refresh interval.

A public listing can change playable crowd estimates, road pressure, transfers and capacity. The game estimates missing durations, attendance and crowd movement. Manual **Events → Try now** scenarios and the crime feed are separate from published reports. [Event behavior and local file format](../Assets/Scripts/LiveParis/README.md#paris-event-sources)

## On demand and optional inputs

### Paris Open data

[ParisLayers.json](../Assets/StreamingAssets/Regions/ParisLayers.json) is an index of datasets. Each entry carries the host, dataset ID, publisher, licence, catalogue date and available query fields. The bundled snapshot covers 12 portals and **4,068 entries**. Of these, **1,622** support a map query, including 1,382 with nearby results. The remaining 2,446 entries include 20 failed probes and 2,426 directory links. The 2 January 2027 repair restored 23 queries. Existing caches can use these field definitions immediately for matching entries with older or equal catalogue dates. Portals can mirror one another. These totals count catalogue entries. A single dataset can contain many observations.

1. [The importer](../Tools/Maps/live_layers.py) pages through Huwise / OpenDataSoft metadata at `/api/explore/v2.1/catalog/datasets` and tests spatial and licence eligibility. The [portal breakdown](../Assets/Scripts/LiveParis/README.md#coverage-of-the-installed-index-on-29-december-2026) identifies the originals.
2. [ParisLayers.cs](../Assets/Scripts/LiveParis/ParisLayers.cs) searches the local index. Selecting a mappable entry, **Search here** or **Next 100** requests a page from `https://{host}/api/explore/v2.1/catalog/datasets/{id}/records`. The publisher receives the in-game map centre, a 10 km radius, field selection and page offset. The search text and device location stay out of the request.
3. Each page contains up to 100 nearby points in distance order with up to nine additional fields. Pins are for inspection only. A row might describe a past survey, a planned project or a representative point. Check the record date separately from the index date and fetch time.

### Optional sources

- The default map feeds work without personal credentials. The helper can read `TIDEHAVEN_PRIM` for IDFM disruptions, `TIDEHAVEN_TICKETMASTER` for Discovery listings and `TIDEHAVEN_GTFS_RT_<id>` for an authorized HTTPS GTFS-Realtime feed on IDs 5–11. [Setup and coverage](../Assets/Scripts/LiveParis/README.md#live-transit-and-events)
- [Paris events](../Assets/Scripts/LiveParis/README.md#paris-event-sources) also accepts local `History/5/events.json`. [paris_history_events.py](../Tools/Maps/paris_history_events.py) converts a user-supplied ACLED CSV to `History/5/acled.json` for manually triggered scenarios. No ACLED records ship in the app.
- [Search and chat](../Assets/Scripts/SearchProvider.cs) and [resident conversations](../Assets/Scripts/Talk/TalkSheet.cs) can send prompts and context to a selected model or local client. Options include Ollama, compatible servers, OpenAI, Anthropic, OpenRouter and command-line clients. [Architecture Studio](../Assets/Scripts/Mapped/PhotoDesign.cs) can send a selected image and instructions to OpenAI for assisted design. These are separate user actions. They are independent of the city updater.
- The optional [Union Square model review](../Assets/Scripts/LiveParis/UnionMeshReview.cs) reads a local [Blender study](../Tools/Maps/union_blender.py) based on Google Earth and Street View imagery from `Build/inputs/UnionSquare/square.usq`. This scan is outside the packaged Regions folder. San Francisco’s regular map and feeds work independently.
- [Local audio](../Assets/Scripts/LocalAudio.cs), [city kits](../Assets/StreamingAssets/CityKits) and [styles](../Assets/StreamingAssets/LocalStyles) read local files. See [art and map credits](../README.md#map-data-and-credits) for other bundled resources.

## Storage and recovery

The installed baseline lives in `Tidehaven.app/Contents/Resources/Data/StreamingAssets/Regions/`. All paths in the table below are relative to `Application.persistentDataPath/LiveParis/`, normally `~/Library/Application Support/Harbor Works/Tidehaven/LiveParis/` on Mac. Updates leave the signed app and existing saves alone.

| Location | Contents and recovery |
| --- | --- |
| `v1/state.json` | Paris group dates, paths, sizes, CRC32 checksums, issues and retries. Each group is staged and validated before the index switches atomically. Failed jobs keep the last working group and become eligible again after an hour. Invalid cached groups fall back to installed files where available. Obsolete group directories become eligible for cleanup after seven days. |
| `World/<id>/current.txt` | Points to a completed edition for IDs 6–11. Its `edition.json` tracks timetable and street dates. The helper changes the pointer after staging the edition. The installed files provide the initial baseline. |
| `History/<id>/District/` | Per-file survey overrides. The helper checks the local file or installed copy, rejects outputs smaller than 35% of the prior size and publishes through a temporary `.part` file. A failed file normally waits 24 hours before retry. |
| `History/<id>/` | Helper JSON, weather windows and compressed snapshots named `<channel>-<Unix seconds>.gz`. [ParisHistory.cs](../Assets/Scripts/LiveParis/ParisHistory.cs) retains up to seven days of successful local samples. |

**Replay.** Aircraft, bike inventories, road observations, transit reports and Barcelona road states can have local recordings. Playback selects the last eligible sample at or before the cursor and applies channel-specific age limits. Some weather history, time series and scheduled services can be available on a first visit. An empty recording period means unknown coverage. A seven-day slider does not guarantee seven days of every channel. Current Batobus countdowns, paired Seine readings, regional power and fictional crime alerts have no such recording stream.

**Troubleshooting.** In Live Paris, open **Data updates** for group dates and **Sources & accuracy** for runtime observations. Check the observation time, focus, selected activity and replay cursor first. Leave the activity or re-enter the city when required by the tables above. For helper failures, inspect the latest `update.log` in the corresponding cache directory. Each helper uses a process lock there. For direct [ParisFeed](../Assets/Scripts/LiveParis/ParisFeeds.cs) requests the timeout is 22 seconds and the payload limit is 16,000,000 bytes. HTTP 429 defers a retry by at least 60 seconds, using 900 seconds when no numeric retry delay is available. Expired observations can disappear even while a timetable or simulation continues.

## Checking a release

For online checks, run [check-data-health.py](DATA-HEALTH-CLI.md). For player verification, use the signed Mac build with `./Tools/mac.sh play --no-build --foreground -liveParisQA -mappedWalkQA -dataHealthQA -liveMapTest 5 -logFile "$PWD/Build/health.log"`. Change 5 to another city ID through 12. Add `-parisGameQA` on map 5 to check the playable clock and return path. The test visits each tab, selects sources, saves screenshots next to the log and exits.

- Compare the [region manifest](../Assets/StreamingAssets/Regions/regions.json), [installed files](../Assets/StreamingAssets/Regions) and [source notices](../Assets/StreamingAssets/Regions/NOTICE.txt) with the app’s Regions folder. Check that `Contents/Helpers/ParisData` is present. The helper is built by [build_updater.sh](../Tools/Maps/build_updater.sh).
- When adding a source, check the importer, the helper’s due interval, the Unity reader’s expiry and the visible label. Update the [README summary](../README.md#external-data), this reference and the [endpoint guide](../Assets/Scripts/LiveParis/README.md). Record any new attribution alongside the shipped data.
- Run these checks from the project root with the [updater dependencies](../Tools/Maps/updater-requirements.txt). The first six use installed files or test fixtures. The last compares the crime extract to the inputs in `Build/inputs/ParisCrime/`. Use `--fetch --check` on first use to retrieve the pinned sources and verify them against the installed extract.

```sh
python3 -B Tools/check-live-cities.py
python3 -B Tools/check-live-district.py
python3 -B Tools/check-live-pulse.py
python3 -B Tools/Maps/check_paris_freshness.py
python3 -B Tools/Maps/check_mainline_gaps.py
python3 -B Tools/check-paris-provider-repairs.py
python3 -B Tools/test-data-health.py
python3 -B Tools/Maps/check_live_update.py
python3 -B Tools/check-paris-events.py
python3 -B Tools/Maps/check_drainage.py
python3 -B Tools/Maps/paris_crime.py --check
```

With the original catalogue cache available, `python3 -B Tools/Maps/check_live_layers.py` also compares every Paris entry to the metadata and spatial probes used to build the index.

These checks cover the seven full Live editions, Amsterdam’s city and place data, drainage and storm files, selected refresh and failure cases, events and the Paris crime extract. They do not test publisher uptime or certify the age of a player’s local cache.
