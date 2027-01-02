# Live cities data guide

See the [external data reference](../../../docs/EXTERNAL-DATA.md) for the complete file inventory, city coverage, refresh schedule, optional inputs and cache locations. This guide gives individual endpoints, interpretation and test procedures.

Open **Cities → Real maps**, choose a map, then click its **Live** card. Paris opens in the game. **My city** returns to the previous city. **All feeds** opens the activity browser. Other cities use **Return to my city**. See the [player guide](../../../docs/LIVE-PARIS.md) and [distribution notice](../../StreamingAssets/Regions/NOTICE.txt).

All eight maps support airport weather, aircraft and local history. District surveys, timetable and bike sections cover IDs 5–11. Amsterdam (12) has mapped places, drainage and rain data, with no district or pulse jobs. All times shown in the viewer are local to the selected city. The game uses fixed offsets in Tokyo and Dubai, European changes in Paris, Barcelona, Amsterdam and London, and US changes in New York and San Francisco. The estimates are for visualization. Use operator information for travel.

## What changes the city

Open the weather card to inspect the atmospheric model, water level, estimated residents per km², relative night brightness and road speed multiplier. The last three values refer to the camera location or citywide weather. Click a notice to cycle through notices. Hover for details. The chevrons page through arrivals and events. Select a geolocated report or event to visit it. Mint transit labels on the regional map indicate operator reports. Gold rings mark active venues and events starting within an hour.

### Street detail

Open **Weather → Streets → Street life → Street detail**. **Shop** visits a business, **Parking** visits a mapped bay or curb, and **Local** cycles through the city's own survey. Turn on pins and zoom in to see business names. **Indoor routes** visits a mapped link and opens a north-up plan. Pan the city to move the plan, use **− / +** to change floors and select **Close floor plan** to return. White dots show simulated movement on individual segments. Some buildings have only a single mapped floor or no indoor survey.

The ten layers below apply to the selected city within the existing 8.192 km square. Aircraft use a wider region. See the [source notice](../../StreamingAssets/Regions/NOTICE.txt) for credits and licence links.

| Layer | Download and use | Limits |
| --- | --- | --- |
| 1. Businesses | [Overture Places](https://docs.overturemaps.org/guides/places/) via the [release catalogue](../../../Tools/Maps/overture_catalog.py), anonymous S3 Parquet range reads and OpenStreetMap (OSM) named shops. The importer filters categories, skips closure flags and requires Overture confidence ≥ 0.62. The player matches walls within 16 m and prefers OSM records in the same 5 m cell. | Labels, panels, lit windows and estimated demand. Only recognized OSM weekly hours use the local half-hour clock. Other hours use category defaults. Matching can pick a neighbouring unit. |
| 2. Access | [OSM](https://www.openstreetmap.org/copyright) Overpass JSON for doors, main and service entrances, garages, lifts and kerbs. Doors match nearby ground-level walls. | Simulated arrivals and departures, no person tracking. Private access tags are excluded. |
| 3. Roofs | OSM shape, pitch, bearing, material, solar, chimney and roof window tags are matched against building polygons. | Simple geometry approximates roof forms. Complex buildings keep safer caps and custom landmark meshes take precedence. Unmapped equipment is unknown. |
| 4. Sidewalks | Mapped footways and widths, stair treads and ramp tags guide paving and nearby walkers. New York adds surveyed polygons. | Missing widths default to 1.85 m. Steps and ramps are visual cues. No accessible-routing guarantee. |
| 5. Indoor routes | OSM corridors, underground paths, stairs, conveyors and Tokyo station maps feed the floor viewer. | Segment animation estimates movement. Floor outlines do not carry walkers. Links without a level use ground or B1 for tunnels. |
| 6. Parking | OSM spaces, accessible bays and side-specific parallel, diagonal and perpendicular curb tags replace nearby generic parking. | Vehicle occupancy is seeded by time of day. Nearby restrictions and sweeping windows suppress parked cars. |
| 7. Land cover | [ESA WorldCover 2021](https://worldcover2021.esa.int/) via Planetary Computer, 10 m classes sampled every 16 m. Shrubs, grass and wetland patches use these classes. | A dated land classification independent of the existing seasonal greenness feed. |
| 8. Surface heat | [USGS Landsat Collection 2](https://www.usgs.gov/landsat-missions/landsat-collection-2-surface-temperature) via Planetary Computer. Select a clear April–October scene, mask poor QA pixels, fill holes from neighbours and smooth the difference from the city median on a 32 m grid. | A historical spatial pattern in °C, distinct from current air temperature. Warm sunny weather increases shimmer and the probability of pedestrians near shade. |
| 9. Water | [Open-Meteo Marine](https://open-meteo.com/en/docs/marine-weather-api) hourly model JSON at one open-water point near SF, NYC, Tokyo, Barcelona and Dubai. Waves, swell, period and current affect shading. Paris and London use wind. Seine boats use sheltered wave motion. | Samples expire after 90 minutes. The model supplies a rolling week for replay. Offshore conditions are illustrative inside harbours. The free hosted service is for non-commercial use. |
| 10. Runways | [OurAirports](https://ourairports.com/data/) CSV supplies open runway endpoints and elevations within about 95 km. The aerial view adds strips and lights. The game compares heading, lateral distance, height, climb and local wind. | A likely runway is inferred. Only the short extrapolation of a low ADS-B track is blended toward the centreline and climb or descent profile. The 30 s freeze still applies. No ATC clearance, fabricated flight or taxi route. |

#### City-specific detail

These are input record counts in the shipped snapshot. Some points have no matching building. A single site may span many records. Scene dates are the original Landsat acquisitions.

| City | Overture records | Thermal scene | Local source and effect |
| --- | ---: | --- | --- |
| Paris | 55,042 | 2025-04-07 | [Ville de Paris lighting](https://opendata.paris.fr/explore/dataset/eclairage-public/) CSV, 73,424 points. Pole height, lamp colour, output and lighting regime inform night fixtures. |
| San Francisco | 13,585 | 2026-10-13 | [Public Works Street Tree List](https://data.sfgov.org/d/tkzw-k3nq) CSV, 69,759 points. Species family and trunk diameter inform canopy shape and size. |
| New York | 48,355 | 2026-05-12 | [NYC planimetric sidewalks](https://data.cityofnewyork.us/d/52n9-sdep) JSON, 4,177 clipped and triangulated polygons including holes. |
| London | 34,992 | 2026-07-29 | [GLA Cultural Infrastructure Map](https://data.london.gov.uk/dataset/cultural-infrastructure-data-2025-and-2026-2rj5o) 2026 workbook, 557 destinations. Evening attractions receive later visitor estimates. |
| Tokyo | 74,775 | 2025-04-27 | [MLIT indoor maps via shiwaku](https://github.com/shiwaku/mlit-tokyo-indoor-3dmap-on-maplibre) GeoJSON, 8,145 link and B1 perimeter segments around Tokyo Station. |
| Barcelona | 27,407 | 2026-09-03 | [Generalitat beach reports](https://analisi.transparenciacatalunya.cat/d/4baz-cjv2) JSON, 10 sites. Local displays flag, sea state and jellyfish only for reports within three hours of the displayed time. Coverage is seasonal. |
| Dubai | 4,472 | 2026-10-10 | [Dubai Land Department via DataDubai](https://github.com/datadubai/dubai-real-estate-dld) CSV, 21 geolocated projects. Local shows published completion. Active projects also appear on the works tour. |

The public GIS downloads require internet access and no user key. Planetary Computer issues temporary read tokens automatically. The Mac helper includes PyArrow, Rasterio and projection libraries. London, Tokyo and WorldCover check specific editions, so checking for updates cannot discover a new publication URL. Overture, MLIT and DLD coverage depends on their publishers and mirrors. Inspect [distribution terms](https://docs.overturemaps.org/attribution/) before shipping a public or commercial edition.

### Street life

Choose **Weather → Streets → Street life** in 3D. **Café**, **Station** and **School** move the camera through surveyed locations. Look close to the ground. Try a dry noon for outdoor tables or a weekday morning for school traffic. Closed terraces can be empty. The displayed counts describe the central survey unless marked nearby. Nearby totals count objects sent to the renderer, including those behind buildings.

The player reads compact local files first. A bundled background helper requests JSON, CSV, GeoJSON and 3D Tiles depending on the publisher. No manual downloads, Python installation, rebuild or API key are needed to use these layers. The sky changes during the session. Larger surveys load on the next city entry after a successful refresh. The same local clock drives replay. Replaying an earlier date uses the currently installed street map and profiles.

| What appears | What the data actually says |
| --- | --- |
| Outdoor dining | OpenStreetMap outdoor seating and the Paris permits below are snapped to nearby curbs. The viewer groups nearby records and fits up to five tables using permit dimensions where present. Supported weekly hours control seating. Missing hours use venue type, with a 09–23 window for Paris permits and April through October for summer permits. Exposure affects occupancy. Radiation and weather govern parasols. |
| Road finishes | OpenStreetMap surface tags select asphalt, paving blocks, setts, concrete or gravel on matched, detailed road strips shorter than 127 m. Longer or unclassified roads keep the default finish. The existing weather shader supplies wet highlights. |
| Crossings | Mapped crossings and signals supply marking types, tactile paving, islands and button boxes. Missing markings use zebra stripes. Walkers pause near a controlled junction along their path. The delay is simulated and independent of the actual signal phase. |
| Schools and holidays | Mapped campuses, available capacity and the [Holidays library](https://github.com/vacanza/holidays) adjust footfall and vehicle demand. Regional calendars cover California, New York, England and Catalonia. France, Japan and the UAE use country calendars. Pickup and drop-off peaks are estimated. Paris also uses the station calendar’s school vacations. Broad summer breaks outside Dubai and a spring break in Tokyo approximate closures. Individual school timetables and attendance are unavailable. |
| Deliveries | Open shops, restaurants, takeaway and delivery tags raise the local likelihood of scooters with boxes and delivery vehicles. Parcel vans pause and follow connected roads near pickup points. Packages, stops and assignments are simulated. |
| Passengers | The active local timetable supplies recent non-bus arrivals. Groups emerge near mapped entrances or station points, then walk toward and along a nearby sidewalk. Where a mapped exit is inside a solid building, the renderer searches up to 18 m for a visible outdoor position. Local demand scales the group. Airport, intercity and street bus crowds have no separate arrival model. |
| Signs | Lane arrows, bus strips, destination and height-limit labels use matched road tags. Turn options are grouped by road. Missing destinations fall back to a tunnel label where mapped. Close 3D labels follow the pins toggle. Curb prohibitions conservatively exclude parking along the matched span. |
| Cleaning | Mapped recycling and waste sites add containers. Morning refuse runs near sites and businesses are estimated on rotating days. Outside San Francisco, sweepers follow simulated cleaning routes on measured street segments at the displayed local time. No live sanitation vehicle feed is involved. |
| Light and clouds | [Open-Meteo](https://open-meteo.com/en/docs) hourly low, middle and high cloud cover, direct and diffuse radiation and 10 m gusts drive cloud layers, sunlight and wind. The helper checks hourly and asks for seven previous days plus two forecast days. Samples expire after 90 minutes. In gaps the game retains its usual airport weather or neutral fallback. These are model estimates. The [free hosted API](https://open-meteo.com/en/terms) is for non-commercial use. |
| Wildlife | [GBIF occurrence API](https://techdocs.gbif.org/en/openapi/v1/occurrence) species facets for birds near each centre, limited to CC0 and CC BY records. January, April, July and October are proxies for four seasons. Observation counts affect group sizes. The game picks local species and animates grouped bird models by water, trees, parks and in the air. Counts reflect reporting effort. No individual sightings or live positions are stored. |

#### City-specific street data

These are input record counts for the bundled survey. The number of usable or visible objects varies with road matches, time, camera distance and overlap.

| City | Local public source | Use in the game |
| --- | --- | --- |
| Paris | [Ville de Paris terrace authorizations](https://opendata.paris.fr/explore/assets/terrasses-autorisations/explore/) | 14,258 outdoor permit rows. Width, length, seasonal status and parking-lane designation affect table layout. A permit does not confirm that a business is open. |
| San Francisco | [Public Works street sweeping schedule](https://data.sfgov.org/d/yhqp-riqs) | 28,586 line segments. The weekday, week of month, holiday flag, start and end hours and block side restrict parked cars and place simulated sweepers. A single block can have many segments and windows. |
| New York | [MTA hourly ridership](https://data.ny.gov/d/5wq4-mkjj) | 70 Manhattan station locations. Aggregate the 14 days preceding the latest published day by weekday and hour. The 168 typical entry counts per location affect nearby traffic and pedestrians. |
| London | [TfL Cycling Infrastructure Database](https://data.london.gov.uk/dataset/cycling-infrastructure-database-23n1k) | 9,719 lane segments, 203 crossing segments, 6,540 parking records and 17,212 sign points. Draw track markings, crossing dots, racks and signs near the street. This survey adds infrastructure to the existing cycling network. |
| Tokyo | [MLIT S12 station use](https://nlftp.mlit.go.jp/ksj/gml/datalist/KsjTmplt-S12-2024.html) and [PLATEAU](https://api.plateauview.mlit.go.jp/datacatalog/plateau-datasets) | 159 station records with published daily averages. Estimated hourly peaks distribute demand. Another 112,345 candidate building meshes cover parts of Chuo, Minato, Shinjuku, Bunkyo, Taito, Sumida, Koto and Shibuya. Only compatible footprint matches replace geometry. |
| Barcelona | [Municipal street trees](https://datos.gob.es/en/catalogo/l01080193-arbolado-viario-de-la-ciudad-de-barcelona) | 112,335 coordinates. Genus groups select broadleaf, palm, conifer or flowering forms. Nearby canopy duplicates are suppressed. The bundled CSV came from a [public mirror](https://github.com/ariannabalducci/barcelona-heat-relief-kg/blob/HEAD/csv/arbrat-viari.csv) after the municipal download returned HTTP 403. The updater retries the municipal file and keeps an installed copy if that fails. |
| Dubai | [KHDA 2025/26 statistics](https://web.khda.gov.ae/en/Resources/Publications/Papers-and-Statistics/Dubai-private-school-landscape-2025-26) and [school calendar](https://web.khda.gov.ae/en/Resources/academic-calendar-dubai-private-schools) | 39 mapped education sites in the central survey. The private-school mean of 388,731 students across 227 schools estimates missing sizes. The school-level workbook was unavailable. Selected September-start break windows through summer 2027 and an earlier Friday pickup approximate the private system. The fixed calendar and report edition need review when new editions appear. |

### District surveys and local activity

Open **Weather → Streets** inside the central map. The panel shows the selected city's observation source, current count of places scheduled open, speed-limit coverage, parking, local relief, relative work intensity and vegetation index. Use **Works** to cycle through mapped sites. Camera location affects the three environmental values. The other totals cover the central survey.

These layers apply to Live mode in Paris, San Francisco, New York, London, Tokyo, Barcelona and Dubai. Local movement is simulated. The viewer never receives individual car or phone locations. A timestamped road report measures the condition of a section. A payment or bike count describes demand. A building survey describes a particular edition of the map.

| Layer | Input and use | Limitations |
| --- | --- | --- |
| Relief | [Shared elevation grids](#terrain-in-the-regular-game-and-live-mode) in Paris, San Francisco, New York, London, Tokyo, Barcelona and Dubai. | The 3D view uses full-scale filtered heights at every zoom. The flat regional diagram, timetables and planar route graph keep their original coordinates. |
| Road rules | [OpenStreetMap via Overpass](https://overpass-api.de/) ways matched by distance and bearing. Speed including mph, lane count, motor access, one-way tags and simple from/to turn restrictions affect local traffic. Mapped signals guide junction placement. | Lane counts change capacity. Signal timing is simulated. Complex via-way, conditional and lane-specific rules are omitted. The underlying graph can override a direction. Missing sections use the road-class estimate. |
| Hours | OpenStreetMap shops and amenities with opening_hours, evaluated in local civil time. A weekly 30-minute mask supports recurring day ranges, split shifts, overnight hours, off and 24/7. | Unsupported clauses, holidays and exceptional closures can be missed. The open count covers only parsed records. Clusters attract walkers and deliveries. |
| Commuting | [JRC GHS-BUILT-S R2023A](https://human-settlement.emergency.copernicus.eu/ghs_buS2023.php) non-residential built surface for 2025, compared with residential density on a 64 m grid. Weekday morning turns favour work areas and evening turns favour homes. | Relative land use is a proxy for destinations. These are simulated trips and the work percentage is a normalized surface index. |
| Street objects | Mapped benches, lights, bins, bollards, crossings, drinking water, fountains, bike stands, shelters, bus stops, signs, parking entrances and charging points. | Simplified models use surveyed coordinates. Orientation, exact designs and operating status vary. Small objects render only at close range. |
| Seasonal greenery | [NASA GIBS](https://gibs.earthdata.nasa.gov/wmts/epsg3857/best/1.0.0/WMTSCapabilities.xml) VIIRS_NOAA20_NDVI_8Day, sampled near January, April, July and October. The helper converts the product colour table to approximate NDVI, fills gaps and interpolates the four seasons. | Leaf colour and seasonal intensity follow the camera neighbourhood. The observations are much coarser than individual trees. |
| Night lighting | NOAA-20 VIIRS gap-filled, BRDF-corrected day/night band radiance from recent GIBS images. Median, smoothing and a local brightness stretch drive the window and ground shaders. | Relative brightness within this map. The underlying rendered imagery can saturate. Lights are simulated. |
| Parking | Mapped entrances, lots, reported capacities and local businesses influence hourly curb occupancy. San Francisco also uses nearby meter payments. | Cars appear beside eligible wide streets. The count does not indicate actual garage vacancies or legal spaces. |
| Vehicles | Taxi stands, motorcycle parking, chargers, loading docks, opening hours and time of day weight taxis, scooters, EVs, vans and trucks. New York adds taxi trip counts. | Model weights are estimates from local infrastructure and activity. The game has no complete vehicle registration or live fleet feed. |
| Building changes | Mapped construction, brownfields and demolition tags drive work areas and occasional cranes. Dated building outlines from the current and three preceding years fill gaps in the base map. Tagged demolitions suppress closely matching simple footprints. | A construction tag does not establish that a crane is present. Roof heights use height, floor count or a 10 m default. Overlapping additions are skipped. Older replay uses the current survey. |

#### Local public sources

| City | Observation | How it changes the scene |
| --- | --- | --- |
| Paris | [Ville de Paris bicycle counters](https://opendata.paris.fr/explore/dataset/comptage-velo-donnees-compteurs/) refreshed weekly from the latest roughly two weeks of hourly counts | Weekday and weekend hourly means near 53 locations in the bundled sample scale additional simulated riders on existing bike routes. A nearby station supplies route geometry. Those riders do not affect dock balances or inferred Vélib’ rentals. |
| San Francisco | [SFMTA meters](https://data.sfgov.org/d/8vzz-qzz9) and [meter sessions](https://data.sfgov.org/d/imvp-dq3v), refreshed weekly | Join post IDs with counts over the latest eight days. The bundled sample has 8,899 paid locations. Meter popularity weights nearby curb use. A payment is not a measured stay. |
| New York | [TLC yellow taxi records](https://data.cityofnewyork.us/d/irx2-vgm4) and [taxi zone boundaries](https://www.nyc.gov/site/tlc/about/tlc-trip-record-data.page), refreshed every 30 days | Find the newest available annual Socrata dataset, aggregate seven days into pickup zone, drop-off zone and hour, retain the top 50,000 groups and use central zone representative points. The included 2,524 pairs weight taxi origins and turn direction. |
| London | [TfL NUMBAT](https://crowding.data.tfl.gov.uk/) and [station coordinates](https://api.tfl.gov.uk/StopPoint/Mode/tube,dlr,elizabeth-line,overground), checked every 90 days | The installed 2025 workbooks match 69 stations. Estimated entries and exits in 15-minute intervals boost nearby pedestrians. Separate profiles cover Monday, Tuesday–Thursday, Friday, Saturday and Sunday. |
| Tokyo | [MLIT PLATEAU](https://api.plateauview.mlit.go.jp/datacatalog/plateau-datasets) Chiyoda untextured LOD2, checked every 90 days | Decode 3D Tiles and match footprint centres and dimensions. The Chiyoda-only trial yielded 11,387 candidates and 7,580 matches. The nine-ward test matched 85,391 buildings. Station façades, custom models and unmatched buildings keep their other geometry. |
| Barcelona | [Municipal section geometry](https://opendata-ajuntament.barcelona.cat/data/api/3/action/datastore_search?resource_id=c97072a3-3619-4547-84dd-f1999d2a3fec) every 30 days and [road reports](https://www.bcn.cat/transit/dades/dadestrams.dat) about every five minutes | The current state field adjusts speed and demand. Unknown values are ignored and state 6 closes the matched span. Reports older than 20 minutes expire. The player records accepted samples for local replay. Coverage depends on the time of day. |
| Dubai | Mapped gantries refreshed monthly and [Salik regular pricing periods](https://ar2025.salik.ae/en/strategic-review/operational-review) | Nearby demand changes at the published 01–06, 06–10 and 16–20 boundaries, with Sunday handling. The AED 0/4/6 schedule is a fixed rule. Ramadan, special dates and changes to tariffs require a rule update. Toll transactions are unavailable. |

#### Terrain in the regular game and Live mode

Open either 3D mode and look along the streets north of central Paris, on San Francisco’s hills or around Park Güell in Barcelona. The ground keeps its relief as you zoom to street level. Buildings, traffic, water, shadows and the walking camera use a common height reference. The renderer subtracts the height at the camera focus to keep local coordinates small. Distances between elevations retain their full scale.

| City | Source used by the installed grid |
| --- | --- |
| Paris | [IGN RGE ALTI](https://www.data.gouv.fr/datasets/rge-alti-r) 1 m bare-earth D075 survey, 2020-07-30, reprojected from Lambert 93. It covers 98.24% of this map after validation. Mapzen fills gaps. |
| San Francisco and New York | [USGS 3DEP](https://www.usgs.gov/3d-elevation-program) elevation service, requested at the game's grid spacing. Input detail varies with survey coverage. |
| London and Dubai | [Mapzen Terrain Tiles](https://registry.opendata.aws/terrain-tiles/) in Terrarium format at zoom 14. [Source credits](https://github.com/tilezen/joerd/blob/master/docs/attribution.md). The grid can be finer than the underlying surveys. |
| Tokyo | [GSI Japan DEM5A](https://maps.gsi.go.jp/help/use.html) elevation tiles at zoom 15. Missing samples use the nearest valid ground before water correction. |
| Barcelona | [Spain IGN MDT05](https://pnoa.ign.es/pnoa-lidar/productos-a-descarga), 5 m terrain served through WCS as Elevacion4258_5. |

Each `GradesN.bin` stores a 1,024 × 1,024 grid of unsigned little-endian centimetres. The first sample is at local (−4, −4) metres. Rows run south to north and columns west to east at 8 m intervals. Each file uses 2 MiB. Heights are relative to the game's low-water reference, with no negative seabed elevations. The exporter smooths survey noise, limits abrupt changes and blends banks toward the mapped water. Inland ponds use a local water level. These are processed ground estimates. The 8 m spacing does not imply 8 m source accuracy, and the 1 cm storage increment does not imply 1 cm survey accuracy.

* Roads and paths use shorter mesh sections to follow the surface. Existing bridge deck profiles and tunnel cuts sit on top of the ground model. The closest four eligible tunnel approaches receive the detailed cut. Deck clearances, piers and tunnel depths remain estimates.
* Surveyed building shells use one floor reference with segmented plinths on the low side. Covered passages retain their lower opening. Entrances and retaining walls are inferred. Large sites, custom landmarks and player-built structures can still differ from the real site.
* Local traffic adjusts acceleration, braking and target speed by direction of travel. Car bodies tilt with the ground. Walking speed responds to the slope. The packaged [OpenStreetMap](https://www.openstreetmap.org/copyright) `AccessN.bin` data provides exterior stair segments. Live mode uses its refreshed copy when available. Tread counts are estimated. Steep narrow footways can also receive inferred steps. Published transit times and route distances are unchanged.
* Ground picking, surveyed mesh picking, street actor picking, camera clearance and the visible and shadow passes use the elevation field. The existing rain model samples it for basin and road heights. Runoff, pipe capacities and flooding remain simulations.

**Updates and reproduction**

The seven grids ship with the game and load automatically when the map opens. They are static surveys, with no network request during play. The annual `ReliefN.bin` refresh still supplies the work layer. If a grades file is missing or the wrong size, the game can use the bundled 256 × 256 Copernicus fallback. The annual job does not replace the higher-resolution surveys.

From the repository root, use Python with NumPy, SciPy, Requests, Rasterio and Pillow, plus a tar implementation that supports 7z. The exporter requires the installed `.city` files for land and water masks. It reuses downloads in `Build/inputs/grades`. To fetch a newer survey, move the corresponding cached files aside first, including extracted IGN tiles for Paris. Pass `--check` to reproduce and compare the grids without overwriting them. Repackage the player to distribute regenerated grids.

```sh
python3 Tools/Maps/city_grades.py 5 6 7 8 9 10 11
python3 Tools/Maps/check_grades.py
./Tools/mac.sh build
```

The player accepts `-atlasQA -hillsQA N` for regular mode, with optional `-hillsFlat` for a flat comparison, or `-liveParisQA -mappedWalkQA -liveMapTest N -hillsQA N` for Live mode. Use a separate `-logFile` path for each run under `<root>/<flat|regular|live>/<N>/flight.log`. The QA camera takes four images per run. Run `python3 Tools/Maps/check_grades.py --captures <root>` to check projection errors, compare mode heights and generate a local HTML gallery. These checks sample selected streets. They do not validate every intersection or a full flood event.

#### District coverage

The December 2026 in-game checks counted the following records in the bundled surveys. Road spans are short pieces of the rendered network. A single named road can contribute hundreds. Signal cells are distinct 16 m squares with a mapped signal. Features include street objects, controls, parking and work sites. The opening hours column counts places with a usable schedule, including amenities.

| City | Matched road spans | With speed limit | Signal cells | Opening hours | Features | Work sites |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Paris | 70,158 | 66,957 | 3,197 | 20,496 | 85,786 | 197 |
| San Francisco | 46,236 | 17,283 | 1,304 | 2,669 | 24,068 | 88 |
| New York | 53,613 | 36,702 | 3,083 | 7,209 | 39,690 | 279 |
| London | 79,584 | 76,332 | 3,217 | 4,844 | 41,178 | 313 |
| Tokyo | 95,208 | 31,122 | 2,716 | 4,528 | 30,201 | 426 |
| Barcelona | 66,047 | 61,835 | 4,978 | 5,011 | 45,127 | 201 |
| Dubai | 61,396 | 21,287 | 379 | 397 | 4,020 | 389 |

#### Automatic district refresh

The packaged **ParisData** helper checks the selected city on entry and daily while active. The district job has its own lock under `Application.persistentDataPath/LiveParis/History/<ID>/District`. It uses the file modification time of the installed or cached edition. It downloads only due groups, validates minimum coverage, then replaces each binary atomically. Failed requests retain the previous edition and are retried on a later check after 24 hours. Overpass is rate-limited. A raw response can be reused for up to a week during recovery. Inspect `District/update.log` for the latest run. No keys or GIS installation are required.

| Files in StreamingAssets/Regions or the district cache | Interval |
| --- | --- |
| Access, Fronts and Locale followed by the city ID and .bin | 30 days for street geometry, businesses and the local survey |
| Climate and Runways followed by the city ID and .bin | 90 days for cover, thermal patterns and airfields |
| swell.json and beaches.json in the city history folder | Hourly offshore model and 30-minute Barcelona report checks, reloaded during play |
| Life5.bin through Life11.bin | 30 days for OSM objects, rules, road finishes, hours, street activity and changes |
| StreetLocal5.bin through StreetLocal11.bin | 14 days in New York and 30 days elsewhere, including a check of the fixed KHDA publication and MLIT station edition |
| Almanac5.bin through Almanac11.bin | 90 days for GBIF, the public holiday year range and packaged school rules |
| TokyoWards.bin and wards.json | 90 days for the PLATEAU catalogue. Download the eight-ward group again only when the URLs change or the index is missing. |
| Season5.bin through Season11.bin | 28 days for NDVI and radiance |
| Relief5.bin through Relief11.bin | 365 days for the same DEM and JRC product editions |
| Profile5/6/7/8/10.bin and Chiyoda.bin | Per-city intervals above |

Each new visit reads the latest complete survey. If a background refresh finishes after entry, reopen the city to apply it. Barcelona road reports update during the session via the separate pulse job. Weather, clocks and historical replays continue to use the existing live pipeline. A rebuild is needed for changes to code, fixed product versions or source formats. The release seed remains available offline. See the [import instructions](../../../Tools/Maps/README.md#district-data) and [notices](../../StreamingAssets/Regions/NOTICE.txt).

### Installed geographic data

The 8,192 m square around each city centre uses metres east and north. The [atlas importer](../../../Tools/Maps/live_atlas.py) reads cloud-optimized GeoTIFF windows and NASA image tiles. The [building importer](../../../Tools/Maps/live_buildings.py) reads only intersecting row groups and selected attributes from GeoParquet. Both run during data preparation. The game opens the resulting compact files directly. Reopening the viewer refreshes time-sensitive feeds, while these fixed survey editions remain installed until replaced. No GIS software, Python installation or API key is needed to play the bundled Mac build.

| Layer | Public data | What the game does |
| --- | --- | --- |
| Trees | [Meta and WRI canopy height V2](https://datasets.wri.org/datasets/meta-tree-canopy-height) | Sample the height model at 4 m, find local maxima over 3 m and infer crown heights. The renderer checks the shore, roads, structures and transit clearance. Local species, trunks and foliage are illustrative. A canopy peak can represent several trees. |
| Residents | [JRC GHS-POP R2023A, 2025 epoch](https://human-settlement.emergency.copernicus.eu/ghs_pop2023.php) | Convert 3-arcsecond population cells to people per km², smooth and sample on a 64 m grid. Residential density shifts baseline foot traffic alongside station usage, shops and time of day. These are estimates of where people live. |
| Night | [NASA GIBS NOAA-20 VIIRS](https://www.earthdata.nasa.gov/learn/find-data/near-real-time/gibs) | The district file supplies recent local brightness. The older 2012 atlas is retained as an offline fallback. |
| Architecture | [Overture buildings](https://docs.overturemaps.org/guides/buildings/) from the 2026-12-16.0 release | Match footprint centres and widths against the existing map. Use reported materials, colours, roof families and compatible low-rise heights or floor counts. Retain existing photo models, landmarks and generic façades for gaps. A shape family selects a procedural roof. Buildings with only a height may already agree with the base map. |

The December 2026 player test found the following coverage. The middle column counts canopy positions on dry ground before the renderer applies street and building exclusions. A matched building can have as little information as its floor count. Totals can change when a base map updates.

| City | Canopy positions | Matched building footprints |
| --- | ---: | ---: |
| Paris | 52,936 | 50,860 |
| San Francisco | 28,038 | 43,171 |
| New York | 43,938 | 48,017 |
| London | 57,543 | 32,380 |
| Tokyo | 26,789 | 12,753 |
| Barcelona | 62,908 | 23,794 |
| Dubai | 22,284 | 1,530 |

### Paris utility networks

Run `python3 Tools/Maps/paris_utilities.py` from the project root with requests, numpy, scipy, shapely and osmium. The importer caches raw files in `Build/inputs/paris-utilities`. For a new vintage, use a fresh input directory and update the years, annual totals and verification targets together. The bundled `ParisUtilities.bin` is an offline snapshot. The live updater handles other datasets independently. Source URLs and credits are in [NOTICE.txt](../../StreamingAssets/Regions/NOTICE.txt).

The importer joins Enedis aggregated address records to unique Base Adresse Nationale entries in the same arrondissement. It infers unknown IRIS neighbourhoods from nearby matches. Published sector totals bound address amounts. The remaining MWh are distributed over unmatched addresses in each neighbourhood, or throughout the arrondissement for masked codes. Address strings stay out of the game asset. Annual MWh become average kW over 8,760 hours.

The drinking-water estimate assigns 75% of Paris's 2024 volume by neighbourhood population weighted by dwelling counts. The other 25% uses non-residential electricity demand as a proxy. The annual average uses all 366 days. The hourly curve is illustrative. The five reservoir locations, supply aqueduct sections and named northern main are geographic references. Main alignment follows one carriageway through the documented corridor. Inferred routes use street centrelines, prioritising the main and major streets. Reservoir access costs approximate the reach of distant sources. Raw-water aqueducts carry no assigned consumer flow.

For both networks, a shortest-path forest assigns each demand point to a source. Summing downstream withdrawals in reverse distance order preserves demand through branches. Nearby dangling cable ends can be joined across gaps of up to 8 m. Disconnected components use the nearest supply point. Inferred cable connections to sources over 45 m are omitted from the drawing. Transformer totals become demand on the medium-voltage network. Physical connectivity, radial routing and source shares are model assumptions. This omits losses, hydraulic pressure, voltage drops and equipment limits.

The game scales all branches together using the time profile or fresh regional demand. The compact resource stores the RTE mean and 48 normalized half-hour factors, sites and oriented line segments. The Unity player indexes segments in 320 m cells for inspection. It groups each network into 1,024 m blocks for drawing and uploads the lines to a single GPU buffer on first use. The camera skips offscreen blocks. Zoom controls stroke width and opacity without filtering by load. Exiting the session releases the buffer. Run `-liveParisQA -parisGameQA` to verify totals, non-stale RTE readings, map controls, the combined section and return to the previous city. Add `-parisFlowPerf` for a separate uncapped benchmark with a centred hover probe. It writes 180 frame times per camera path and network mode to `frames.csv` beside the player log.

### Paris rescue

[Rescue](../../../docs/PARIS-EMERGENCY-MAP.md) combines [installed stations and hospitals](../../../docs/EXTERNAL-DATA.md#playable-paris) with a [daily health profile](../../../docs/PARIS-HEALTH.md). The helper checks for a completed Odissé flu week daily and writes `flu.json` to the Paris pulse directory. Heat, rain, PM2.5 and crowd estimates can change [simulated calls](../../../docs/PARIS-DISPATCH.md). Closures feed into city traffic. [Impact](../../../docs/PARIS-EMERGENCY-MAP.md#city-consequences) connects resolved calls to resident health, mortality, repairs, insurance and city cash. No private patient or dispatch feed is involved.

### Weather, air and water

The packaged [helper](../../../Tools/Maps/live_pulse.py) requests these network layers when the viewer opens and rechecks them while focused. It writes complete files to the city's history directory by atomic replacement. A failed download leaves the last valid file in place. The player checks for changes every two seconds and takes the last eligible sample at the displayed time. It can be a few seconds before the first download finishes.

- **Roads and pedestrians** use the selected airport report. Rain, snow, low visibility, mist and residual wetness reduce target driving speed to as little as 55%. Rain, snow and strong winds thin pedestrian activity and increase walking speed. People can carry umbrellas in rain below 50 km/h wind. The multipliers are simulation assumptions. Paris traffic counts still use the matching weekday and hour from the latest available reference week.
- **Air** comes from [Open-Meteo and CAMS ENSEMBLE](https://open-meteo.com/en/docs/air-quality-api). Hourly PM2.5, PM10, dust and aerosol optical depth control distance haze and dust tint. The viewer samples one city location every three hours, requests the previous seven days as well, and omits readings over 90 minutes old. This is a regional model. The concentration displayed is PM2.5 in µg/m³.
- **Gauges** cover [Austerlitz in Paris](https://hubeau.eaufrance.fr/page/api-hydrometrie), [San Francisco 9414290](https://tidesandcurrents.noaa.gov/stationhome.html?id=9414290), [The Battery 8518750](https://tidesandcurrents.noaa.gov/stationhome.html?id=8518750) and [Tower Pier in London](https://environment.data.gov.uk/flood-monitoring/id/stations/0007). Requests include recent history and are due every ten minutes. The level is relative to the local gauge zero in Paris, mean sea level in the US and Ordnance Datum in London. A two-hour age limit allows for publication delays.
- **Coastal models** use [Open-Meteo and Copernicus Marine](https://open-meteo.com/en/docs/marine-weather-api) hourly sea-level height relative to mean sea level near Tokyo Bay (35.49, 139.86), Barcelona (41.36, 2.26) and Dubai (25.25, 55.20). Requests are due hourly, with seven days of history and a 90-minute age limit. All water layers show metres in the card. Water geometry moves by at most 32 cm to fit the fixed banks. The Seine fleet and its wakes follow the offset. There is no flood extent or navigation model.
- The [free Open-Meteo endpoint](https://open-meteo.com/en/pricing) is for noncommercial use. Before commercial deployment arrange compatible service access and review the redistribution terms of every provider, including the public endpoints below. See [credits](../../StreamingAssets/Regions/NOTICE.txt).

### Live transit and events

The helper checks for service updates roughly every 75 seconds while the city is focused. An operator outage can leave partial coverage. The panel labels a partial response, and reports expire after three minutes. An empty result means no applicable reports were returned. Live adjustments are disabled on archived substitute weekdays. Published train and station reports have their own labels. Most moving vehicles follow the timetable between stops.

| City | Transit source and extent | Scheduled activity |
| --- | --- | --- |
| Paris | [SNCF trip updates](https://proxy.transport.data.gouv.fr/resource/sncf-gtfs-rt-trip-updates) and [service alerts](https://proxy.transport.data.gouv.fr/resource/sncf-gtfs-rt-service-alerts). Paris stop delays and cancellations change matching mainline runs by train number and service date. Regional services use published timetables with estimated reductions for matching disruptions. | [Que faire à Paris](https://opendata.paris.fr/explore/dataset/que-faire-a-paris-/) geolocated single windows plus [Marché Bastille](https://www.paris.fr/lieux/marche-bastille-5477). |
| San Francisco | [BART GTFS-RT](https://www.bart.gov/schedules/developers/gtfs-realtime) station arrival forecasts and advisories. | [Oracle Park](https://www.mlb.com/giants/schedule) home games from MLB when in season, with a three-hour assumed duration, and [Ferry Plaza](https://foodwise.org/markets/ferry-plaza-farmers-market/visitor-info/). |
| New York | [Subway Now](https://api.subwaynow.app/routes) service classifications and [Times Square 7 Av](https://api.subwaynow.app/stops/127) arrival estimates. Third-party estimates derived from MTA data. | [NYC permitted events](https://data.cityofnewyork.us/resource/tvpp-9vvx.json) at recognized Manhattan plazas and parks plus [Union Square](https://grownyc.org/locations/union-square-greenmarket/). |
| London | [TfL status](https://api.tfl.gov.uk/Line/Mode/tube,dlr,overground,elizabeth-line,tram/Status) and [Oxford Circus](https://api.tfl.gov.uk/StopPoint/940GZZLUOXC/Arrivals) predictions. A fully suspended line is suppressed on an exact line-name match. Partial closures remain advisory. | [Borough Market](https://boroughmarket.org.uk/events/bank-holiday-opening-times/). |
| Tokyo | [Toei via ODPT](https://api-public.odpt.org/api/v4/odpt:Train?odpt:operator=odpt.Operator:Toei) reports the last station or segment. Station markers locate the origin of the reported segment. Three or more valid train reports permit a median delay estimate per line. | [Tsukiji](https://www.gotokyo.org/en/spot/65/index.html) visitor hours. |
| Barcelona | [FGC](https://dadesobertes.fgc.cat/explore/dataset/posicionament-dels-trens/) positions inside the map and off-schedule flags. A report can be missing its observation time. The age shown is the download age. TRAM uses the timetable. | [Mercat dels Encants](https://encantsbarcelona.com/calendario/). |
| Dubai | Archived service only by default. No verified free keyless real-time RTA source. | [Dubai Fountain](https://www.emaar.com/en/dubai-fountain) typical evening shows every half hour from 18:00 through 23:00. |

The general calendar refreshes every three hours. Paris adds the event sources below. Recurring visitor windows follow local civil time and may miss exceptional closures. General public listings are samples of up to 16 hours. Paris accepts suburban locations around the central grid. Attendance is unknown. Estimated foot traffic and car demand build within 400 m of the venue during the prior hour, persist during the event and fade over 45 minutes. The simulation recalculates crowd activity in five-minute intervals.

Optional process environment variables are inherited by the bundled helper. Leave them unset for the keyless setup. Set **TIDEHAVEN_TICKETMASTER** to a [Discovery API](https://developer.ticketmaster.com/products-and-docs/apis/discovery-api/v2/) key to add geolocated shows and sports fixtures across the cities. Their duration defaults to 150 minutes. **TIDEHAVEN_GTFS_RT_11** accepts an authorized HTTPS GTFS-Realtime protobuf URL with vehicle positions or service alerts for Dubai. Replace 11 with an ID from 5 through 10 to supplement another supported city. The URL must be directly readable without custom headers. Keep credentials outside the repository.

The [pulse files](../../../docs/EXTERNAL-DATA.md#repeated-helper-requests) include `sunlight.json`, `atmosphere.json`, `level.json`, `agenda.json`, `service.json`, coastal `swell.json`, Barcelona’s `roadstate.json` and `beaches.json`, plus the Paris event files below. Successful service and Barcelona road samples can create `service-<seconds>.gz` and `roadstate-<seconds>.gz` replay entries. The white timeline segments show coverage. Sunlight, air and water use timestamped series from the latest download. Event schedules use the latest calendar, which can include revisions and cannot recover past attendance. A first visit has no earlier local live transit, flight, road or bicycle snapshots.

#### Paris crime map

In playable Paris, open **Crime** beside **Events**. Pick a numbered arrondissement, then select a category to colour the map. The table compares 2024 and 2025. Colours show the 2025 count in five equal intervals from zero to the largest district count for that category. The counts describe recorded volume. They cannot establish personal risk or an incident address.

The [Ministry of the Interior / SSMSI](https://www.data.gouv.fr/datasets/bases-statistiques-communale-departementale-et-regionale-de-la-delinquance-enregistree-par-la-police-et-la-gendarmerie-nationales) published the municipal and departmental files on 9 July 2026 under Licence Ouverte 2.0. The year refers to registration and the district to where the offence occurred. Each series keeps its own unit. Only complete series are shown. [Ville de Paris arrondissement boundaries](https://opendata.paris.fr/explore/dataset/arrondissements/) are simplified and projected for the game under [ODbL](https://opendatacommons.org/licenses/odbl/1-0/). The derived district data is available in [ParisCrime.json](../../StreamingAssets/Regions/ParisCrime.json).

**Simulated alerts** shows the last six fictional reports within 24 game hours. Over 365 game days, each arrondissement receives its published 2025 number of home burglaries, unarmed robberies and criminal damage offences. Timing is synthetic and reproducible. Selecting a report frames the district. The previous hour’s fictional reports can steer existing 08:00–20:00 patrols toward a district with staffed, connected police coverage. There is no live police feed, incident address or automatic closure. See [playable effects](../../../docs/PARIS-DATA-GAMEPLAY.md).

With the map importer environment, run `python Tools/Maps/paris_crime.py --fetch --check` to compare the packaged map against the pinned sources. Omit `--fetch` to use the cache and omit `--check` to regenerate. After building, run `./Tools/mac.sh play --no-build --foreground -liveParisQA -parisGameQA -parisCrimeQA -mappedWalkQA -logFile "$PWD/Build/ParisCrime.log"`.

#### Paris event sources

The helper writes separate snapshots under `~/Library/Application Support/Harbor Works/Tidehaven/LiveParis/History/5/`. Each successful empty response can clear expired notices. A timeout preserves the last good snapshot until its age limit. Public coverage is partial. The municipal agenda and Ticketmaster can miss events. Web pages may change or omit individual games.

| File | Provider | Refresh and age limit |
| --- | --- | --- |
| `agenda.json` | [Que faire à Paris](https://opendata.paris.fr/explore/dataset/que-faire-a-paris-/), market hours and optional Ticketmaster | 3 hours, 48 hours |
| `stadiums.json` | [PSG](https://www.psg.fr/football-masculin/calendrier) home fixtures with timed kickoffs in the published month, [Stade de France](https://www.stadefrance.com/fr/billetteries) date listings within 100 days | 6 hours, 72 hours. PSG duration 115 minutes. Stade de France assumes 20:00 and 150 minutes. |
| `civic.json` | [RadarManif](https://radarmanif.fr) and the original organizer named on each item. The source button links to the announcement. [Reuse conditions](https://radarmanif.fr/api#conditions) include noncommercial limits. | 15 minutes, 6 hours. Department 75, local announcements. Missing end times assume two hours or one day for all-day notices. |
| `idfm.json` | [Île-de-France Mobilités PRIM](https://prim.iledefrance-mobilites.fr/fr/apis/idfm-disruptions_bulk), optional process variable `TIDEHAVEN_PRIM` for your own API key | 5 minutes, 1 hour. Only direct Métro and RER line matches with dated disruption periods. Stop-only reports do not suspend a line. |

Transport strikes increase expected waits at affected peaks and remove capacity on individual departures. The model withholds alternating runs and about one third of the remaining seats during the strike. General disruptions reduce capacity. A nontransport strike is treated as a gathering. The real-time viewer estimates a reduction of about one quarter of departures during a service disruption. Playable buses can be delayed or held at a blocked approach. Drivers seek alternative routes. Regional seat limits preserve existing employment contracts. Visitor reservations model occupancy by segment. They do not identify individual spectators or collect ticket revenue.

The game uses active Paris and Bison Futé notices for reported traffic impacts. It recognizes explicit mentions of a march, strike or urban unrest in road descriptions. Road reports alone cannot establish the size of a crowd or a march route. There is no comprehensive real-time riot feed. For historical scenarios, run `python3 Tools/Maps/paris_history_events.py /path/to/export.csv` with an authorized [ACLED](https://acleddata.com/methodology/acled-codebook) event-level CSV. The importer selects up to 2,000 dated protests and riots around Paris. They appear only in **All listings** and require **Try now**. Their two-hour duration is illustrative. No ACLED data ships with the game.

For a dated local event, place `events.json` beside the snapshots. Use Unix seconds for `at` and `until`, and a demand weight `value` in (0, 5]. This example is a fictional moving demonstration. The optional `route` is alternating latitude and longitude, sampled in order over equal time intervals. Leave it out for a stationary gathering. Use `area: true` for citywide estimates and `line` (for example `M9` or `RER B`) to scope a strike or disruption.

```json
{"rows":[{"kind":"march","text":"Sample march","at":1798808400,"until":1798815600,"lat":48.8675,"lon":2.3639,"value":2,"route":[48.8675,2.3639,48.864,2.367,48.8591,2.3701,48.8532,2.3691]}]}
```

Run `Tools/check-paris-events.py` and `Tools/check-live-pulse.py` with the updater Python environment. After `./Tools/mac.sh build`, exercise the signed player with `./Tools/mac.sh play --no-build --foreground -liveParisQA -parisGameQA -parisEventQA -mappedWalkQA -logFile "$PWD/Build/ParisEvents.log"`.


## Weather, pedestrians and the last seven days

| Layer | What comes from the provider | How the viewer uses it |
| --- | --- | --- |
| Weather | [NOAA Aviation Weather Center METAR](https://aviationweather.gov/data/api/) returns JSON for three airports in overlapping 48-hour windows. A single query can stop at 400 records. The game checks current conditions on entry and every ten minutes while focused. Three additional queries ending 43, 86 and 129 hours ago refresh every three hours. Records merge by airport and UTC timestamp. | [ParisWeather.cs](ParisWeather.cs) selects the newest report at or before the displayed time, preferring the first station in the table below for ties. It ignores reports over 90 minutes old. A neutral sky and a gap label cover missing observations. |
| Sky and roads | Temperature in °C, sky cover codes, visibility in statute miles, wind direction and knots, present weather codes. | Wind converts to km/h and steers the particles. Visibility and fog codes set mist. Rain, drizzle and snow codes set precipitation intensity. Wetness fades for two hours after nearby precipitation. These airport readings approximate the whole map. Sky cover, intensity and wetness are visual estimates. |
| Paris pedestrians | [IDFM station locations](https://data.iledefrance-mobilites.fr/explore/assets/emplacement-des-gares-idf/), [daily ticket validations](https://data.iledefrance-mobilites.fr/explore/assets/validations-reseau-ferre-nombre-validations-par-jour-2eme-trimestre/) and [hourly shares](https://data.iledefrance-mobilites.fr/explore/assets/validations-reseau-ferre-profils-horaires-par-jour-type-2eme-trimestre/). The installed profiles cover 475 station complexes in 2026 Q2. | [live_footfall.py](../../../Tools/Maps/live_footfall.py) finds the latest paired quarter, joins station IDs, averages daily entries and normalizes hourly shares. Five day types separate weekdays and Saturdays during or outside [school holidays](https://data.education.gouv.fr/explore/assets/fr-en-calendrier-scolaire/) plus Sundays and [public holidays](https://calendrier.api.gouv.fr/jours-feries/metropole.json). Missing categories borrow a related profile. |
| Street activity | Mapped footpaths, sidewalks and land uses. The other six maps also include named OpenStreetMap points of interest. | [ParisWalks.cs](ParisWalks.cs) weights density by hour, station proximity, businesses, parks and precipitation. Walkers follow connected paths and turn back at the ends. Busier daytime streets get more walkers. The crowd setting caps nearby routes at 384 on low, 736 on standard and 960 on high within the 8.2 km core. The displayed count is the local model population. Ticket validations measure station entries. No individual is tracked. |

### Replay and storage

**Replay · 7 d** starts paused one hour back. Drag the time bar or step 15 minutes. Playback speeds are 1×, 10×, 60×, 300×, 900× and 3600×. The window slides forward with real UTC time. The city clock, sun, weather selection, transit, boat service, hourly traffic reference and walker positions follow it. Cars are a local simulation reseeded after seeking, with bounded physics steps at high speed. An individual car's path cannot be recovered.

[ParisHistory.cs](ParisHistory.cs) stores successful observations in `~/Library/Application Support/Harbor Works/Tidehaven/LiveParis/History/<map id>/`. Each `<channel>-<UTC receipt seconds>.gz` contains a validated public snapshot. Air and bike snapshots contain provider JSON, while road snapshots contain filtered local bulletins. The weather cache uses `weather.json` plus `.1`, `.2` and `.3` for older windows. Old log entries expire on entry and as new samples arrive. The per-map files can be removed with the app closed to clear the local history. They are independent of city saves. No telemetry from the player's city is uploaded.

- A first visit can reconstruct scheduled service, the matching weekday and hour of the prior week in Paris, pedestrian estimates, daylight and weather returned by NOAA. Actual observations have gaps whenever the game was closed, polling paused, a request failed or the source had no coverage.
- The time bar shows aircraft in blue, bikes in green and public road feeds in gold. A check means an eligible snapshot exists. A dash means no usable recording. Playback takes the latest sample received by the cursor. Flight samples expire after 100 seconds and estimated motion stops after 30 seconds per fix. The daily ADS-B request allowance is shared across the seven maps.
- A bike inventory can be up to 195 seconds old. Replay compares it to the preceding recorded frame only if they are 30–180 seconds apart. The two inventories give possible departures. Real trip endpoints, route, rider and GPS are unknown. The separate Vélib example never fills global replay gaps.
- Paris city, national and cycle-work samples expire after 20, 15 and 120 minutes respectively. Notices are also checked against their published active interval. Live Batobus countdowns, the separate live boat gauge panel, catalogue searches and the independent preview modes stay out of historical playback. Incoming live observations continue to be recorded while replaying.
- Daylight preview changes lighting only. The installed timetable may be used for the equivalent weekday if a date lies outside its coverage. Archive mode is labeled. Timetables do not contain actual delays. Activity counts and flight tracks cannot establish the absence of incidents.

## Streets at close range

Paris, San Francisco, New York, London, Tokyo, Barcelona and Dubai share the same driving and street rendering code. The base map uses OpenStreetMap geometry via OpenFreeMap. The [street importer](../../../Tools/Maps/street_extract.py) joins an independent OSM survey of rules, crossings and facilities to it. The game ships a compressed snapshot for each city. The updater checks the local copy when the city opens, refreshes the road survey after 30 days and retries failures after a day. A successful download replaces the file atomically. Reopening the city loads the new geometry and road attributes. It takes no player rebuild. Coverage differs by neighbourhood and city.

| Input | What you see | What is estimated |
|---|---|---|
| Mapped bridges, tunnel portals, terrain grid and road widths | Graded decks, abutments, railings, piers, a shallow dip into longer bores and level covered passages | The closest bank controls the bridge profile. A long span rises up to 5.15 m over 114 m. Up to four nearby approaches descend 1.18 m over 26 m. A crossing immediately over a portal keeps the approach level. These are visual profiles, not engineering surveys. |
| Street direction, turn restrictions, way class, surface, lanes, cycle facilities, width, signed percent incline and smoothness | Curved corners, stop bars, markings, rough patches, access restrictions and lower speeds on rough surfaces and grades | Kerb geometry, drain locations, patch and pothole decals and tyre wear are procedural. A missing tag does not establish a condition. |
| OSM crossings, local signals and transit footfall | Small groups cross together. At a matching signal the group waits for a red phase for the conflicting traffic and a sufficient gap. Occasional unmarked crossings use narrow streets. Moving people enter the same proximity checks as drivers. | Signal timing, individual walkers, routes and driver decisions are simulated. |
| Street parking, parking meters, local inventories and loading activity | Cars line eligible curbs. Some signed spaces get a reversing manoeuvre when the adjacent space and lane are clear. Vans can occupy a lane to unload. | Space occupancy, double parking, vehicle makes, taxi trim, deliveries and individual trips are inferred. A local taxi, charger or motorcycle facility influences the mix. |
| Local traffic feeds, public road incidents and weather | Cars steer, slow for turns and queues and can move around slow vehicles on sufficiently long unrestricted multilane one-way streets. Rain affects braking and spray. Lights, wet headlight reflections and indicators follow the car. | No individual car tracking. Roadside vehicles, cones and flashing lights illustrate matched reports. A permit does not confirm that a crew is present. Rare simulated breakdowns and crash scenes can also occur. They never enter the report list or history. No emergency dispatch locations are observed. |

[StreetDriving](StreetDriving.cs) uses nearby active crash, hazard, closure and roadwork records with a road match within 11 m. It skips underground segments and unsuitable sites. Drivers prefer other turns around obstructions. They can queue behind a stopped vehicle when there is no clear passing path. Existing explicit road closures remain in effect. The reports tab lists only the feed records. Source and refresh details for each city appear below.

### Repeating the street audit

Use a signed Mac build and run this from the checkout, setting `id` to each number from 5 through 11.

```sh
id=5
out="$PWD/Build/Roads/audit/$id"
mkdir -p "$out"
./Tools/mac.sh play --no-build --foreground -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$out/flight.log" -liveParisQA -streetQA -liveMapTest "$id"
```

[StreetAudit](StreetAudit.cs) drives the tunnel probes, checks the graded deck slopes and exports a spatial review list to `review.csv`. The file records lane midpoint and building centre tests against nearby building footprints. The local car router avoids affected surface lanes when choosing a new route. A 2D overlap can be an archway, canopy, courtyard or a nested building part. Inspect these candidates before changing the map. Compare `live-junction.png`, `live-bridge.png`, `live-portal.png` and `live-night.png` with the visible vehicle counts, vertical offsets and tree exclusions in `flight.log`. A separate controlled traffic test checks a pedestrian stop and restart, a blocked merge, an overtaking manoeuvre and response vehicle placement. These are sampled camera views. The test cannot certify every point of every route.

## Building fit and road markings

For maps 5 through 11, [fit_blocks.py](../../../Tools/Maps/fit_blocks.py) compares the projected building polygons, including courtyards, and their surveyed base and roof heights. The source is the same OpenStreetMap / OpenFreeMap survey as the city file. It leaves touching walls and separate storeys alone. Where two solids intersect, the higher roof wins, then the higher base, area and source order break ties. A lower building can continue underneath an elevated one. Cuts allow a 14 mm seam, with extra clearance for rounding slivers. Very small fragments (below 0.75 m²) and narrow remnants are discarded. These are estimated visual corrections. They do not change the addresses, occupants, parcel IDs or saved city.

[street_fit.py](../../../Tools/Maps/street_fit.py) then checks low walls against the paths of both traffic lanes along ground-level motor roads at least 4 m wide. The offset follows the driving model, including centred traffic on narrow one-way roads. Where a lane reaches a wall, the compiler clears the larger of half the road width plus 18 cm or the lane offset plus 1.31 m. It also checks nearby party walls at the same location. A shallow overlap moves the façade back. On these walls the renderer shortens awnings and entrance hoods, pulls signs inward and uses shallow balcony rails near the street. For a deeper crossing in a tall enough building, the ground floor splits around an opening and the upper floors keep their footprint above 4.60 m. [StreetPassages](../Mapped/StreetPassages.cs) adds a plinth, panel joints and light strips. A detached canopy gets a steel frame with both posts outside the road. These openings and heights are inferred. They do not establish a real vehicle height limit or public right of way.

The compiler writes a gzip-compressed `<id>.fit` next to each `.city`. [BlockFit](../Mapped/BlockFit.cs) checks the FIT2 header and SHA-256 of the exact city file before applying replacements. It also reads older FIT1 files. Each record carries a building index and a count of replacement shells. FIT2 adds a treatment byte per shell (original, setback, support, overhead or canopy). A canopy adds two X/Z post positions. Heights, ring offsets, points and roof triangles follow. A fully covered shell has no visible replacement. Missing or mismatched data leaves the original geometry intact. Hand-built landmarks and individually registered façade surveys keep their own geometry.

This is derived map geometry. Traffic refreshes leave it unchanged. Paris publishes corrections with the central map. On the next updater run, a current cached edition with `5.roads` can generate a missing or older `5.fit` offline without changing the survey date. Reopen Live Paris to load the new edition. The other six maps use the installed files.

[RoadPaint](../Mapped/RoadPaint.cs) clips road strips against neighbouring carriageways at the same level in a spatial grid when loading the map. At intersections the asphalt continues while paint stops. Parallel duplicate strips defer to one set of lines. The [live street index](StreetActivity.cs) snaps mapped crossings to roads, merges duplicate observations and clears space for zebra stripes. Surveyed crossings take precedence over inferred crossings. Turn arrows, cycle markings and stop bars use the available space. Paint and access signs are inferred from geometry and tags, not camera observations.

Run from the repository root with the map dependencies installed. Omitting city IDs processes all seven regions.

```sh
python3 Tools/Maps/fit_blocks.py
python3 Tools/Maps/check_fit_blocks.py
python3 Tools/Maps/check_live_update.py
```

The second command reads back the shipped float coordinates. It checks for positive-height polygon intersections over 0.0001 m², walls within the continuous lane offsets and canopy footings on roads.

### Rechecking the 1,106 street sites

[The reference list](../../../Tools/Maps/lane_sites.csv) contains original projected lane midpoints, grouped by city and local site number. Multiple directions and consecutive spans can share a building. Run the first command once, then run the street audit above for every city using the same output directory. Run the second command after the seven players have exited.

```sh
python3 Tools/Maps/check_lane_clearance.py Build/Roads/audit --stage
# Run the signed player with -streetQA for IDs 5 through 11.
python3 Tools/Maps/check_lane_clearance.py Build/Roads/audit
```

With `lane-sites.csv` beside the player log, [LaneClearanceAudit](LaneClearanceAudit.cs) matches each sample to a drivable lane within 12 cm, allowing for the original rounding. It tests the centre and positions 1.05 m to either side, checks the route obstacle flag and clips nearby building triangles against a 4.10 × 2.06 m box from 0.15 to 2.05 m above grade. Review `lane-results.csv` and the numbered `lanes/*.jpg` views. The test isolates nearby streets and building meshes on level ground with a stationary taxi. It omits live vehicles, terrain displacement and most street furniture. For paired captures, optionally place the original `<id>.fit` and a link to its matching `<id>.city` in the city output directory under `before/`. The audit renders the original geometry to `lanes/*-before.jpg` without switching the active city. A changed map can move a lane. Investigate missing matches before changing the reference list. Passing these checks does not certify every turning path, vehicle size or overhead clearance.

### Bus and truck clearance

[HeavyRoads](HeavyRoads.cs) checks mapped building meshes on the seven Live maps. The coach envelope includes mirrors on the 12 m bus and the upper deck in London. The truck envelope also covers the delivery van, parcel vehicle and refuse lorry. Staged loading and response vehicles also get a stationary fit check. The compact street sweeper checks each displayed pose on its separate curb animation.

[HeavyTurns](HeavyTurns.cs) shares the position and heading at each directed road midpoint. It tries progressively more central lane positions and several steering curves, tests the nose, sides, tail and roof over each interval, and rules out turns too tight for the vehicle. [ParisFlow](ParisFlow.cs) slows trucks before corners. A rejected turn is unavailable to that body size. An elevated roof alone does not block a lane if the vehicle fits between the walls and under its beams.

[RoadArcades](../Mapped/RoadArcades.cs) limits estimated deck heights at covered streets and carries the grade back to the approach. It fits local openings in the lower walls along mapped roads. All three levels of building detail use the same cuts. The road widths and headroom are model estimates.

[BusStreets](BusStreets.cs) matches each installed bus shape at load and on timetable refresh. It builds a directed graph of checked lane poses and steering curves. It selects a mutually reachable group of lanes along the shape, then searches between successive route points. It can reconsider a previous turn when a one-way street causes a long detour. Difficult routes get additional searches with wider anchor spacing and a penalty for large differences in journey length. The solver compares the positions along each candidate at the same points on the timetable. Short joins across split junctions sample pavement, with a limited allowance for missing paint between aligned bridge decks. All joins must pass the vehicle sweep.

The schedule keeps its original stop order and time axis. The default is a continuous drive between the first and last survey intersections. Moving the bus along that drive can shift it away from the published stop or change its speed, especially where a road is missing, a route leaves the survey and comes back, or there is a long detour. No additional feed is required. The player only draws a scheduled bus within its mapped trip. All seven maps include scheduled bus paths. New York loads directed lane positions and checked turning links from `Coach7.bin` before fitting the current timetable. [CoachSurvey](CoachSurvey.cs) fingerprints the street spans, building geometry, vehicle dimensions and turn restrictions. Schedule changes alone reuse the graph. Missing or incompatible files trigger a sequential rebuild to avoid the concurrent clearance operation implicated in the native crash. Fitting still checks steering when constructing each selected drive.

Dubai imports the RTA distance along each shape (`shape_dist_traveled`) for both stops and route vertices. The importer converts this to distance in game coordinates. This distinguishes a return to the terminal from the first departure on a loop. When distances are missing, it projects stops onto the shape in the usual way. The importer retains intermediate stops outside the survey to preserve the clock. The player compares candidate lanes against the published shape at approximately 55 m intervals. It searches from the destination over incoming links as well when the first fit is poor. Vehicles still drive forward. The matcher can follow directed streets outside the largest connected loop and keeps the original fit when it scores better.

In Dubai, scheduled buses can follow a mapped tunnel through connected lanes if the road has a verified exit and the lane is wide enough. They use the same grade profile as road traffic. The matcher also searches the surrounding directed streets when following successive points misses a junction. Through a tunnel only graph connections are allowed.

The archived E100 inbound shape `3051:3` makes two crossings over open water without a stop. For that specific broken section the importer estimates the highway alignment from RTA shape `3051:11` in reverse order and blends it into the station approach. The game chooses legal lanes in the direction of travel. This is an estimated corridor. Stops and times come from the inbound timetable. The repair checks the affected coordinates and the absence of intervening calls so a replacement shape can supersede it.

The imported Dubai survey uses a directional ramp from OpenStreetMap via OpenFreeMap tile 14/10709/7005 for the outdated interchange on 55 and 61. This applies only where the legacy line matches both ends in order and has no intermediate stop. This changes distance along the road without changing call times.

If the Dubai route leaves the survey for more than 70 m and then returns, the matcher can compare separate drives on either side of the boundary. Both ends must be in the open. A lane more than 25 m from the crossing must also point across the correct map edge and lie in a narrow strip at that edge, within 225 m of the reported crossing. This handles divided roads crossing the boundary at a shallow angle. The same trip follows the source geometry outside the survey and resumes on the mapped lane at re-entry. The street view draws only the surveyed portions. The player audit checks the off-map interval every two metres and reports these crossings separately as `excursions`. Missing roads and clipped approaches can still force deviations.

Trucks extend their route before its end. If a closure cuts off a future segment, the truck keeps its current position and changes course at a safe lane midpoint. If it cannot proceed it brakes and retries. Sanitation and parcel runs use closed circuits or back along a checked approach at a blind loading bay. At a tight bay, the solver can search small steering steps on the mapped carriageway from the road cross-section to daylight. An access manoeuvre returns to the same open end and is counted separately from a through drive. The coach test checks that manoeuvre as a clearance probe. Scheduled buses use the connected road graph.

#### Reproducing the checks

Build with `./Tools/mac.sh build`. For each city ID from 5 through 11, create a separate output folder named after the ID. Copy [heavy_sites.csv](../../../Tools/Maps/heavy_sites.csv) into each folder before running the signed player. For example, with the folder for Paris in `$out/5` and an absolute output path, run

```sh
./Tools/mac.sh play --no-build --foreground -logFile "$out/5/flight.log" -liveParisQA -streetQA -heavyQA -liveMapTest 5
```

After all seven runs, use `python3 Tools/Maps/check_heavy.py "$out"`. [HeavyAudit](HeavyAudit.cs) checks bus timing, headings and swept sections. It records the distance from the original shape every 45 m in `coach-fit.csv` as per-route maximum and mean errors. Each city also writes truck and coach passage results, approach diagnostics, `heavy.csv` and twelve inspection frames. The checker compares all 551 original vehicle, direction and location combinations and writes `regression.csv`. After a change of bridge grade, a split road may receive a new edge number. The checker matches location and travel direction and keeps both numbers. A clear passage needs the nose, centre and tail back in the open. The checks use the local building and raised railing meshes before terrain displacement. They cannot guarantee clearance from every moving vehicle, prop or future map edit.

## Road tunnels and street connections

The seven playable surveys (Paris, San Francisco, New York, London, Tokyo, Barcelona and Dubai) read `Regions/<id>.roads` alongside `<id>.city`. [The map compiler](../../../Tools/Maps/compile.py) takes drivable lines tagged `brunnel=tunnel` from OpenStreetMap via OpenFreeMap (ODbL). It retains the projected centreline, one-way direction, layer and a width estimate from the road class. Footpaths, railways, indoor ways and service drives are excluded from the underground import. A surface service drive that meets a tunnel endpoint can complete a route. The small binary file begins with `TUN1`, the map ID and a section count. Each section stores width, direction, layer, point count and X/Z pairs in metres. A section can be one part of a longer road.

- Paris refreshes this file with the monthly central map. Older verified caches can use the installed companion until the next refresh. The other six maps ship their geometry with the game. The extended Paris overview has no local driving simulation.
- [TunnelSurvey](../Transport/TunnelSurvey.cs) joins clipped sections and places entrances where they meet streets. [MappedStreets](../Transport/MappedStreets.cs) keeps the underground network separate at overhead crossings. [TunnelRoutes](../Transport/TunnelRoutes.cs) checks directed exits and repairs small gaps between compatible surface roads within 0.81 m. It prefers an on-map surface exit. When the survey cuts off a continuing tunnel, a car can travel to the actual map edge. A blind local passage gets an access gate and a no-through-road sign. Where the far road only allows incoming vehicles, the entrance shows a red cross. The signs and gates are visual interpretations.
- [ParisFlow](ParisFlow.cs) checks direction, turn rules and closures before entering. [ThroughTraffic](../Transport/ThroughTraffic.cs) uses the same connected paths in playable mapped cities. A car keeps its identity, distance, speed and queue state inside. The exterior model is hidden under cover and drawn again on exit. Short covered streets can remain open to daylight. The portals, lighting and vertical profile are procedural estimates. The map has no measured interior scan or underground driving camera.
- To regenerate just the companions, run `python3 Tools/Maps/tunnels.py` from the repository root with the map import dependencies and cached vector tiles. Full map compilation also writes the companions. In the Mac player, run `./Tools/mac.sh play --no-build --foreground -liveParisQA -tunnelQA -liveMapTest 5 -logFile "$PWD/tunnel.log"` and repeat for IDs 6 through 11 in separate output directories. [The test](TunnelFlight.cs) drives an isolated car from an approach across each eligible directed entrance, checks identity and motion through the exit, and records `crossings.csv`, `road-ends.csv`, `tunnel-ends.csv` and three camera views beside the log. The street audit above produces the same CSVs. Run `python3 Tools/Maps/check_tunnel_approaches.py Build/Roads/audit` on those seven numbered directories to recheck the 34 original problem locations and write `approaches.csv`. The check distinguishes on-map drives, outbound drives, access restrictions and local passages. It reports blocked or incomplete routes separately. This test does not model a full rush-hour queue.

## Coverage by map

| ID and map | Weather stations | Public schedules used | Bike network | Extra road data |
| --- | --- | --- | --- | --- |
| 5 Paris | LFPB, LFPO, LFPG | IDFM, SNCF, Eurostar, Seine operators | Vélib’ | Paris Data and Bison Futé, detailed below |
| 6 San Francisco | KSFO, KOAK, KSQL | [Muni](https://www.sfmta.com/reports/gtfs-transit-data) and [BART](https://www.bart.gov/dev/schedules) when calendar dates overlap | Bay Wheels | [CHP public logs](https://media.chp.ca.gov/sa_xml/sa.xml) every 3 minutes. The time indicates observation by the viewer. |
| 7 New York | KLGA, KEWR, KJFK | [MTA subway and Manhattan bus](https://www.mta.info/developers) and [NYC Ferry](https://nycferry.connexionz.net/rtt/public/utility/gtfs.aspx) | Citi Bike | [NYC DOT street closures](https://data.cityofnewyork.us/d/i6b5-j7bu) hourly. Permitted date range, actual work hours unknown. [Manhattan counts](https://data.cityofnewyork.us/d/7ym2-wayt) from 2022–25. |
| 8 London | EGLC, EGLL, EGKB | [Greater London GTFS](https://github.com/catenarytransit/gtfs-gb-splitter) including Tube and buses | Santander Cycles | [TfL road disruptions](https://api.tfl.gov.uk/Road/all/Disruption) every 3 minutes and [DfT annual average daily flows](https://roadtraffic.dft.gov.uk/downloads) |
| 9 Tokyo | RJTT, RJAA, RJTY | [Toei rail via ODPT](https://api-public.odpt.org/api/v4/files/Toei/data/Toei-Train-GTFS.zip), plus [Toei buses](https://api-public.odpt.org/api/v4/files/Toei/data/ToeiBus-GTFS.zip) | Docomo Bike Share | [MLIT through JARTIC](https://www.jartic-open-traffic.org/), five-minute volumes queried about 20 minutes behind local time. Indicative regional readings. MLIT does not guarantee this visualization. |
| 10 Barcelona | LEBL, LELL, LEGE | [FGC](https://dadesobertes.fgc.cat/explore/assets/gtfs_zip/) and [TRAM](https://opendata.tram.cat/) Trambesòs and Trambaix, [AMB buses](https://www.ambmobilitat.cat/OpenData/google_transit.zip) and [TMB buses via Mobility Database](https://mobilitydatabase.org/feeds/gtfs/mdb-2359) | Bicing | Municipal traffic state every five minutes. No separate incident list |
| 11 Dubai | OMDB, OMDW, OMSJ | [RTA via Dubai Pulse and public GTFS conversion](https://mobilitydatabase.org/feeds/gtfs/mdb-3359). Installed edition ends 31 December 2025 and uses the corresponding archived weekday. On 2 January 2027 local time, all 136 weekday, Saturday and Sunday E201 runs matched the published minute at every retained stop in [both](https://moovitapp.com/index/en/public_transit-time-e201-Dubai_Abu_Dhabi-3824-3782452-300730475-9925720-0) [directions](https://moovitapp.com/index/en/public_transit-time-e201-Dubai_Abu_Dhabi-3824-3782452-300730475-9925773-0). The [SH1 daily schedule](https://moovitapp.com/index/en/public_transit-time-sh1-Dubai_Abu_Dhabi-3824-3782452-300730460-9925712-0) also matched the departure and four intermediate minutes on all 18 trips. These checks do not extend the GTFS calendar or verify other lines. | Careem Bike | Salik demand model. No road incident feed connected |
| 12 Amsterdam | EHAM, EHRD | Weather, aviation and local history. No timetable | None | Installed drainage and Schiphol rain. No road incident feed connected |

### How the six additional maps work

These network imports cover San Francisco through Dubai (IDs 6–11). [Amsterdam](../../../Tools/Maps/amsterdam.py) builds its own places index from map tiles.

- [LiveLocation.cs](LiveLocation.cs) defines the map origin, local time rules, providers and airport order. [CityBikes](https://citybik.es/) supplies aggregate station inventories via `https://api.citybik.es/v2/networks/{network}` every 90 seconds when focused. Service IDs in map order are `bay-wheels`, `citi-bike-nyc`, `santander-cycles`, `docomo-cycle-tokyo`, `bicing` and `dubai-careem-bike`. Coverage varies. These totals combine bike types. Each provider retains its own terms.
- [world_streets.py](../../../Tools/Maps/world_streets.py) reads [OpenFreeMap](https://tiles.openfreemap.org/planet) vector tiles, filters eight categories of named places and builds a directed network from cycleways and selected streets. It links nearby docks using shortest paths weighted towards cycleways. `Places<ID>.json` and `Bikes<ID>.bin` cover the core. They are approximations and may miss restrictions, disconnected paths and grade separation. The Places list is a local map extract. The twelve-portal catalogue below applies to Paris only.
- [live_world.py](../../../Tools/Maps/live_world.py) downloads GTFS ZIP files, reads the route, stop, weekday, calendar exception, trip and stop time CSVs, clips service to the city and compiles `World<ID>.bin`. Operator shapes are preferred. When they are absent or cannot be aligned, land routes interpolate between stops. Ferries require a shape. The active period is limited to the primary feed window. Secondary operators can have shorter coverage. Generic game vehicles represent the service. The schedule file contains no live positions. Separate [operator feeds](#live-transit-and-events) can supply reported positions or predictions.
- [world_counts.py](../../../Tools/Maps/world_counts.py) builds `Counts7.json` and `Counts8.json`. Manhattan uses average quarter-hour samples scaled to hourly equivalents at 41 locations in the installed edition, with [New York Long Island coordinates](https://epsg.io/2263) converted to geographic positions. London uses 402 sites from the 2025 annual averages. These affect density within 550 m. Elsewhere traffic uses road width and local time. Tokyo counters are regional map observations. None of these gives real-time speeds or individual car positions. CHP and TfL snapshots expire after 10 minutes, NYC after two hours, Tokyo after 15 minutes.
- On entry, the Mac helper checks the local date for that map. It refreshes timetables daily and bike routes, mapped places and count extracts weekly. A large regional download can take minutes. It stages each edition in `LiveParis/World/<ID>/`, then switches `current.txt`. The game adopts new data after a selected trip or dock is cleared. Files already installed remain available offline. The six underlying street and building maps and `Atlas<ID>_<zoom>.png` textures are bundled surveys. These do not refresh on entry.
- To regenerate the six installed editions with the map Python environment from the project root, run `python Tools/Maps/live_world.py 6 7 8 9 10 11` with fresh inputs under `Build/inputs/World`. The script reuses downloaded ZIPs there. For the complete network, places and timetable job, run the packaged helper with a separate empty data cache, the absolute path to the installed Regions folder, `--world 6 --refresh-transit`, substituting the ID. Use `TIDEHAVEN_ATLAS=6 python Tools/Maps/suburbs.py` for that city's regional atlas. Test in the existing Mac build with `./Tools/mac.sh play --no-build --foreground -liveParisQA -liveMapTest 6`.

### Verifying installed data

Run `python3 -B Tools/check-live-cities.py` from the project root to check all seven editions offline. It validates the route and timetable binaries, checks that station keys are unique, and verifies all 120 hourly estimates per Paris station. The six international extracts originally contained the following data. Counts vary after a refresh. A line number represents one service label within a mode. A path represents a possible trip between docks.

| City | Named places | Bike docks | Possible bike paths | Transit lines | Last day in installed primary timetable |
| --- | ---: | ---: | ---: | ---: | --- |
| San Francisco | 6,798 | 274 | 4,240 | 67 | 15 Jan 2027 |
| New York | 12,198 | 568 | 8,514 | 67 | 27 Jan 2027 |
| London | 16,141 | 466 | 7,809 | 218 | 27 Jan 2027 |
| Tokyo | 19,268 | 600 | 8,815 | 84 | 31 Jan 2027 |
| Barcelona | 15,003 | 469 | 8,467 | 179 | 31 Jan 2027 |
| Dubai | 1,573 | 35 | 54 | 69 | 31 Dec 2025 |

For example, the BART edition begins on 11 January 2027. In December the installed San Francisco timetable can show Muni without BART. Tokyo covers Toei bus and rail services in the core. Barcelona covers FGC, TRAM, AMB and TMB buses. The daily importer uses published GTFS calendars, exceptions, stop times and route shapes. When a Tokyo or Barcelona bus visits the same street twice, independently projecting stops can reverse their order. In that case the importer looks for the closest sequence of forward projections within 80 m of each stop. If it cannot use the shape, it retains the ordered stop coordinates and the game fits those to the road network. Outside a bus feed’s date range it repeats the nearest matching weekday in that feed. The [TMB download](https://files.mobilitydatabase.org/mdb-2359/latest.zip) fetched on 2 January 2027 local time declares 29 December 2026 to 25 August 2027. The game packs a rolling window, currently through 31 January 2027. The primary calendar date above does not extend the operator’s validity. AMB has a separate current calendar. No live bus GPS is implied. Whole networks operated by other agencies can be absent. The [import instructions](../../../Tools/Maps/README.md#live-city-layers) include the exact helper command, manual regeneration steps and test flags.

## Paris data and updates on Mac

**Open Live Paris normally.** On each entry the game checks which data is due. The installed Mac player includes the updater. You do not need Unity, Python, a terminal, an API key or an account to get new data. Use **Data updates** at the top of the right panel to see the dates and progress. The label changes while the updater is running. **Sources & accuracy** covers the separate runtime feeds.

| Group | Checked on entry when due | What changes |
| --- | --- | --- |
| Public transport | Daily | IDFM routes, stops, colours, shapes and service calendars for Métro, RER, buses, trams and Transilien. |
| Mainline rail | Daily | SNCF and Eurostar schedules and Train Nomade geometry. If the route server fails, the updater can compile new times against the packaged alignments. Unsupported approaches are counted and omitted within the [importer’s coverage limits](../../../Tools/Maps/live_trains.py). |
| Boat calendars | Every 7 days | Up to 21 days of dated departures, using [Batobus](https://www.batobus.com/fr/informations-pratiques), [Bateaux-Mouches](https://www.bateaux-mouches.fr/fr/croisiere/informations), the [Paris school calendar](https://data.education.gouv.fr/explore/assets/fr-en-calendrier-scolaire/) and [Bateaux Parisiens](https://www.bateauxparisiens.com/fr/croisieres-promenade.html) timetable PDFs. |
| Traffic archive | Every 7 days | Seven complete days starting two Mondays before the current week, moving back a further week if there is a clock change. The normal last-week query still takes priority. |
| Open data | Every 7 days | The twelve portal catalogues. Unchanged map field selections reuse prior eligibility and central-Paris probe results. New, changed or previously unavailable candidates are tested. |
| Vélib’ routes | Every 7 days | Station list, OSM network, mapped facilities, four complete weeks of counters ending the Monday before this week, and a new replay from six public snapshots taken 62 seconds apart. |
| Pedestrian model | Every 30 days | IDFM daily entries, hourly shares, station locations, public and school holidays in `ParisFootfall.json`. |
| Streets and buildings | Every 30 days | The Paris centre, extended street and building survey, address and link indices, three atlas images and Seine paths from a single [OpenFreeMap](https://tiles.openfreemap.org/planet) edition. |

The check uses **calendar dates in Paris**. In Data updates the first date is the last successful check. ‘Through’ gives the last service day for a timetable. ‘Week of’ gives the first day of the traffic archive. The cycling date after the separator is the exclusive end of the four-week counter window. A map edition is identified by the provider’s tile version. The installed edition dates are defined in the updater’s `SEED` table. A first run downloads the operator calendar and any groups already due. If you skip several days the next opening checks once. Keeping the game open past midnight does not start a second maintenance run. The independent runtime feeds continue polling. Refreshing the timetable cannot add real-time transit delays.

**While exploring** the player keeps using the last verified files. New timetables, boat calendars, Vélib’ data and catalogues load when their corresponding activity is inactive. Switch to Traffic or Data updates to release the view. The traffic archive waits until you finish inspecting a road. A new street survey becomes active **the next time you enter Live Paris** so all map indices switch together. Playable Live Paris selects that map group on entry. The ordinary **Start** option uses its installed survey. The [playable railway, passenger, crime and utility files](../../../docs/EXTERNAL-DATA.md#playable-paris) remain installed in both cases. Refreshing a viewer timetable leaves saved route IDs alone.

**Partial coverage.** The operator sites can block downloads or change their page layout. The Bateaux Parisiens site returned HTTP 403 during the 30 December 2026 check. A count such as **2/3 operators** means only two calendars were refreshed. The updater retains usable dated entries for the other operator. When none match the date, the game falls back to its seasonal estimates. Sightseeing schedules and holiday adjustments are estimates. Lunch and dinner cruises, special dates, pier positions and vessel models still use built-in rules. A calendar refresh cannot determine exact boat locations.

**Network and storage.** The updater runs in the background at reduced priority and can finish after you leave the mode or quit. A fresh check skips groups still within their interval. Due groups can download entire files even when the final data matches the previous edition. In testing the IDFM ZIP was about 148 MB, the cycling extract about 326 MB plus lane data, and the monthly survey used over 1,400 tiles. A bike or map refresh can take several minutes and substantial memory. Allow several GB free for temporary data. The updater fetches public Paris data over HTTPS. It does not upload save files.

### Storage and recovery

- [ParisUpdates.cs](ParisUpdates.cs) starts the packaged helper at `Tidehaven.app/Contents/Helpers/ParisData` and reads `Application.persistentDataPath/LiveParis/v1`. On this Mac the directory is `~/Library/Application Support/Harbor Works/Tidehaven/LiveParis/v1/`.
- [live_update.py](../../../Tools/Maps/live_update.py) holds a process lock, stages each group separately and checks it before replacing `state.json` atomically. The file records successful check dates, active group, errors, retry deadlines, output sizes and CRC32 checksums. `update.log` contains the latest check. An unchanged group reuses its existing directory. Incomplete work stays out of the index. Obsolete directories are eligible for cleanup after seven days.
- The player verifies cached sizes and checksums off the rendering thread. Corrupt groups fall back to installed data and are eligible for repair. If a download or validation fails, the last working group stays usable. The next entry at least an hour later can retry. Other groups continue independently. Live feed outages have their own expiry rules below.
- [update_boats.py](../../../Tools/Maps/update_boats.py) parses the operator pages. [update_map.py](../../../Tools/Maps/update_map.py) regenerates the survey using the installed regional hubs and the fixed sampling extent in `paris_corridors.json`. The updated map does not alter the installation or previous city.
- The helper always writes outside the signed app. New data needs **no game rebuild**. Changes to code, parsers, supported sources or the offline files shipped with the app still require a new build.

## What's live?

| What you see | Data the game actually gets | What the game adds |
| --- | --- | --- |
| Weather | Airport METAR observations every 10 minutes. | Citywide sky, rain, snow, fog and surface moisture. |
| Pedestrians | IDFM quarterly station profiles. | Walking routes, density and animation. |
| Cars | Once an hour it asks Paris Data for the **same hour seven local calendar days ago**. Monday 08:42 in Paris uses last Monday 08:00–09:00. | Individual cars, lane changes, routes and speeds. No driver GPS, Google Maps or Waze. |
| Incidents | City road reports, national road bulletins and cycling works. | Active-time filtering, map markers and effects on matching roads. Coverage is partial. A blank map cannot establish that there were no accidents. |
| Aircraft | Recent ADS-B aircraft observations. | Short motion estimates, models, paint, gear and smoothing. No scheduled flights are invented to fill gaps. |
| Métro, RER, bus, tram, Transilien | A snapshot of the operator's timetable and route shapes. | Interpolation between stops, dwell time, track height and vehicle models. Regional disruption reports can reduce simulated service. Most vehicles follow the timetable. |
| TGV, TER, Intercités, Eurostar | Timetables and rail geometry compiled by the local updater. SNCF delays and cancellations can apply to a train number and service date match. | Approximate movement along the first or last 65 km of Paris terminal services. |
| Seine | Operator timetables, occasional Batobus predictions and a separate Austerlitz gauge. | Courses along the river, speeds, intermediate departures and boat positions. No vessel GPS or AIS. |
| Vélib’ | Current station totals, plus a recorded sample for replay. | Possible trips on mapped cycling links. Origin–destination pairing, departure time, path and rider are estimates. |
| Playable electricity | RTE regional consumption and net exchanges, checked hourly. | Network demand and flows. Profiles cover missing or stale readings. |
| Playable events | Public listings, optional disruptions, local files and an installed season archive. | Timed attendance, passenger demand, road pressure and service effects. |
| Crime | Installed 2024 and 2025 SSMSI counts by arrondissement. | The game schedules fictional reports. No incident feed. |
| Open data | A local searchable directory. Selecting a map layer fetches a spatial sample from its publisher. | Representative pins and summaries. These records are for inspection and do not change simulation behaviour. |

**CSV example.** The transit importer downloads a GTFS ZIP. Inside it are comma-separated text files for routes, stops, trips, shapes, stop times and calendars. Python matches stops to paths and writes a compact binary timetable. When a bus moves on screen, Unity reads that timetable locally. The Vélib’ client asks for JSON station totals roughly once a minute and compares two snapshots. Neither needs a file from the player.

## Runtime observation requests

The player needs the bundled region files, a correct clock and HTTPS access for online layers. The default feeds need no personal key, account or local server. [Optional integrations](../../../docs/EXTERNAL-DATA.md#optional-sources) can use keys or a configured URL. The direct observation feeds use outbound GET requests. Providers can see the client's IP. Standard feeds use fixed Paris queries. A map search sends the **in-game** map centre, radius, field list and page to the chosen host. Text search runs locally. No city saves, device GPS, rider identity or search text are uploaded.

[ParisFeeds.cs](ParisFeeds.cs) owns the shared request wrapper and the main timers. [ParisData.cs](ParisData.cs) defines URLs, conversion, time handling and decoding. Times below are polling intervals in the running player. A publisher may update less frequently. The footer shows time since successful retrieval. Consult an observation's own timestamp for its age.

| Provider and exact endpoint | Format and request policy | Failure and ageing |
| --- | --- | --- |
| [Paris counts](https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/comptages-routiers-permanents/exports/json) | JSON export, filtered on the hour-ending timestamp `t_1h`. Fetch on entry and at the Paris hour boundary. Match by directed section `iu_ac`. | Retry failed requests every 15 minutes. An empty or skipped hour triggers one query for the same local hour two to four weeks earlier. Choose the nearest available week. Fill gaps from the archive, initially 7–13 Dec 2026, and keep any newer valid archive reading over an older substitute. For the duplicated autumn hour, the game prefers the current offset. No valid reading means no measured flow. |
| [Paris road events](https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/circulation_evenement/exports/json) | JSON every 5 minutes. | Discard after 20 minutes without a successful fetch. |
| [Bison Futé / DGITM](https://tipi.bison-fute.gouv.fr/bison-fute-ouvert/publicationsDIR/Evenementiel-DIR/grt/RRN/content.xml) | DATEX II XML every 3 minutes. Non-concession national roads within 60 km. | Reject bulletins dated more than 30 minutes away from the current time. Discard after 15 minutes without a successful fetch. |
| [Disruptive works](https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/chantiers-perturbants/exports/json) | JSON every 30 minutes when active. Filter for cycle impacts. | Discard after 2 hours. Works can reduce the likelihood of inferred rides nearby. |
| [adsb.lol](https://api.adsb.lol/v2/point/48.859/2.326/65) | JSON within 65 nautical miles, normally every 20 seconds while focused. The client also tries to get its first fix at startup. | Reject snapshots more than two minutes from now and position reports over 45 seconds old on arrival. Extrapolate up to 30 seconds and drop aircraft after 100 seconds. Sky coverage varies by receiver. |
| [Vélib’ Métropole / Smovengo](https://velib-metropole-opendata.smovengo.cloud/opendata/Velib_Metropole/station_status.json) | GBFS JSON every 62 seconds when focused, including while other tabs are open. | Reject out-of-order, duplicate, over 195 s old or more than 30 s future snapshots. Check each station’s last report before inferring rides from successive samples 30–180 s apart. |
| [Paris Vélib’ mirror](https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/velib-disponibilite-en-temps-reel/exports/json) | JSON every 180 seconds if the primary feed fails or stalls. | Station view only, backup and individual station reports valid for up to 420 seconds. The mirror must match at least 70% of installed stations and contain a report timestamp. Never drives ride estimates. |
| [Hub’Eau hydrometry](https://hubeau.eaufrance.fr/api/v2/hydrometrie/observations_tr?code_entite=F700000103&size=36&grandeur_hydro=H,Q&sort=desc) | JSON every 10 minutes with focus in playable Paris or the Boats tab outside preview and replay. [SeineGauge.cs](SeineGauge.cs) pairs H and Q at the same timestamp for [Austerlitz F700000103](https://www.hydro.eaufrance.fr/stationhydro/F700000103/fiche). Converts mm to metres above gauge zero and L/s to m³/s. | Hide readings older than 2 hours. Times are Paris local. Preliminary gauge height measures the level relative to a reference mark and cannot give boat clearance or water depth. |
| [Batobus](https://www.batobus.com/fr) | HTML countdowns every 90 seconds from 09:54 to 21:45 Paris time while Boats is open and focused. Disabled in preview and automated QA. | Only recent matching countdowns adjust the estimate, by up to 8 minutes. Fall back to schedule within 165 seconds. HTML changes can interrupt this source. |
| [Huwise Explore v2.1](https://developer.huwise.com/apis/explore/v2.1/index.html) | JSON records on selection, **Search here** or a new batch. Endpoint and filters below. | No automatic polling. A failed request shows an error. The catalogue remains searchable offline. |

The shared wrapper allows one in-flight request per feed, a 22-second timeout and a 16,000,000-byte payload limit before and after gzip decoding. It parses off the rendering thread, publishes completed snapshots and cancels pending requests on exit. Automatic feeds honour HTTP 429 backoff using integer Retry-After seconds with a 60-second minimum and 900-second default. Aircraft polling slows after 360 requests and stops at 480 per UTC day. Unity stores the local counter in PlayerPrefs under `LiveParis.AirDay` and `LiveParis.AirCredits`. A shared IP may exhaust the provider allowance earlier. Observations stay in session memory. The installed archives are separate.

[ParisFlow.cs](ParisFlow.cs) converts volume, occupancy and traffic class into simulated traffic. A nearby point report alone cannot close a road. Direction and line geometry must match. [ParisSky.cs](ParisSky.cs) and [Airframe.cs](Airframe.cs) render the observed flights. [ParisVelib.cs](ParisVelib.cs) filters changes such as disabled docks, changes in capacity and large rebalancing jumps. [VelibRide.cs](VelibRide.cs) animates the resulting possibilities. A qualifying station must stay open with the same capacity and flags. The combined absolute change may be at most three bikes, and the two bike types cannot change in opposite directions. Station counts can change for reasons other than rentals. **Replay** uses the bundled sample until enough fresh changes arrive or when manually selected.

## Installed fallback files and original editions

For the installed gameplay files, see [Playable Paris](../../../docs/EXTERNAL-DATA.md#playable-paris). The first-run and fallback files come from [Assets/StreamingAssets/Regions](../../StreamingAssets/Regions/). Importers are in [Tools/Maps](../../../Tools/Maps/). The paths in the cache column are under `Build/inputs/` and are only needed for reproducing imports. Keep the original snapshots when a provider rotates its files. The installed map, traffic archive, timetables, scheduled boats, Vélib’ replay and catalogue can all work offline. The dates and counts below describe the original files. Cached editions can differ. Flights, live incident reports and on-demand records need a connection. Running the Unity build alone packages the existing files. It does not refresh them.

| Bundled file | Raw input and transformation | Importer and cache |
| --- | --- | --- |
| `5.city`, `5.roads`, `5.fit`, `Paris7.png`, `Paris9.png`, `Paris11.png`, `ParisWorld.bin` | OpenStreetMap via OpenFreeMap and OpenMapTiles. Project, clip, simplify and triangulate roads, water and buildings. Some heights are estimated. | [Base and regional map instructions](../../../Tools/Maps/README.md). Base map inputs and the earlier Greater Paris pipeline have their own caches. |
| `ParisRail.json`, `ParisRegion.bin`, `ParisTracks.bin`, `ParisLife.bin`, `ParisLinks.bin` | Shared regional city assets, including station alignments, simulated passenger activity and a separate 8 Jan 2027 timetable. Live vehicle timing comes from the two timetable files below. | [Regional model](../../../docs/PARIS-RAIL.md), `Build/ParisImport` and the map importers. |
| `ParisCounts.bin` | Seven daily compressed JSON exports of the [city counts](https://opendata.paris.fr/explore/assets/comptages-routiers-permanents/). Directed geometry and 168 hourly slots per road section. | [live_paris.py](../../../Tools/Maps/live_paris.py), `ParisCounts/` |
| `ParisTransit.bin` | [Île-de-France Mobilités GTFS ZIP](https://eu.ftp.opendatasoft.com/stif/GTFS/IDFM-gtfs.zip). Service dates 29 Dec 2026–27 Jan 2027. Stop order, shapes, colours, branches, calendar exceptions and overnight trips. Trips without usable paths can be omitted. | [live_transit.py](../../../Tools/Maps/live_transit.py), `ParisTransit/IDFM.zip` |
| `ParisMainline.bin` | [SNCF GTFS](https://eu.ftp.opendatasoft.com/sncf/plandata/Export_OpenData_SNCF_GTFS_NewTripId.zip), [Eurostar GTFS](https://integration-storage.dm.eurostar.com/gtfs-prod/gtfs_static_commercial_v2.zip) and [Train Nomade GeoJSON](https://api.trainnomade.fr/donnees/v1/traces-ferroviaires.geojson). 29 Dec 2026–26 Feb 2027, including previous-day context. Lyria and OUIGO are grouped under TGV. Trains bypassing Paris terminals are excluded. | [live_trains.py](../../../Tools/Maps/live_trains.py), `ParisRail/` |
| `ParisSeine.json` | Pier locations and navigable paths estimated from the shoreline in `5.city`. [ParisSeine.cs](ParisSeine.cs) contains the operating rules for [Batobus](https://www.batobus.com/fr/parcours), [Bateaux Mouches](https://www.bateaux-mouches.fr/fr/croisiere/informations) and [Bateaux Parisiens](https://www.bateauxparisiens.com/fr/croisieres-promenade.html). Seasonal estimates outside 2 Nov 2026–25 Mar 2027. | [live_seine.py](../../../Tools/Maps/live_seine.py), local geometry. The cache adds ParisBoats.json for dated sailings. |
| `ParisVelib.bin` | [Station metadata](https://velib-metropole-opendata.smovengo.cloud/opendata/Velib_Metropole/station_information.json), [cycle infrastructure GeoJSON](https://opendata.paris.fr/explore/assets/amenagements-cyclables/) and [Geofabrik Île-de-France OSM PBF](https://download.geofabrik.de/europe/france/ile-de-france.html). Precomputed directed cycling paths for 1,526 stations. | [live_velib.py](../../../Tools/Maps/live_velib.py), `ParisVelib/` |
| `ParisVelibSample.bin` | Recorded station status JSON for the sample. Only station totals are observed. | Same importer, `ParisVelib/samples/` |
| `ParisLayers.json` | Publisher metadata and selected field definitions. No underlying maps, record values or media are included in this index. | [live_layers.py](../../../Tools/Maps/live_layers.py), `ParisLayers/` |

[ParisTransit.cs](ParisTransit.cs) selects a valid service day in Paris local time. Outside the coverage window it reuses a matching weekday and labels the date **Archive**. Changing the clock or opening a new session cannot extend the installed calendar. The route data and moving vehicle models are separate.

The cycling importer also reads the city's [bike counter locations](https://opendata.paris.fr/explore/assets/comptage-velo-compteurs/), [counter readings](https://opendata.paris.fr/explore/assets/comptage-velo-donnees-compteurs/), [multimodal trajectories](https://opendata.paris.fr/explore/assets/comptage-multimodal-sites-et-trajectoires-de-comptage/) and [multimodal measurements](https://opendata.paris.fr/explore/assets/comptage-multimodal-comptages/) as JSON. In the bundled edition, cycle counts from 23 Nov through 20 Dec 2026 influence path weighting. They include private bikes and cannot identify individual trips.

## How Open data works

1. The importer pages through each configured host's `/api/explore/v2.1/catalog/datasets` in groups of 100. It records the publisher, original French title, ID, theme, licence and processing date (falling back to modified date). Each host and dataset ID is a separate entry. Different portals may mirror the same data.
2. **Map layers** considers datasets with visible records, an explicit supported open licence, a `geo_point_2d` field and at least one usable scalar field. Known bounding boxes must overlap the regional search area. **All sources** also lists non-spatial archives, files without an API and entries with unconfirmed terms. These have publisher links only. The list includes national collections where only part of the data may concern Paris.
3. [ParisLayers.cs](ParisLayers.cs) searches titles, English shortcuts, IDs, themes, publishers and hosts locally, ignoring case and accents. Try `belib`, `fontaines`, `arbres` or `jardins`. [LayerHud.cs](LayerHud.cs) displays one dataset at a time. Select **Source** for the original description and conditions of reuse.
4. Selecting a map layer queries `https://{host}/api/explore/v2.1/catalog/datasets/{id}/records` for the nearest 100 records within 10 km of the view centre. The request uses `within_distance`, distance ordering, a point and up to nine selected fields. **Next 100** changes the server offset up to 9,900. **Prev** and **Next** browse the current batch locally. Pan and choose **Search here** to refresh or move the query.
5. Pins represent published points. A street or park may have only a representative point. Multiple rows can share coordinates or report different dates for the same place. Use the list to inspect overlapping points. A spatial query can return historical or future records. **Catalogue date** belongs to the index snapshot. **Fetched** measures time since download. Neither is the record's observation date.

### Coverage of the installed index on 29 December 2026

On the original import, the importer tested 1,642 spatial queries. It kept 43 failed or rate-limited queries as catalogue links alongside 2,426 entries without a qualifying map query. The other 1,599 endpoints responded, including 238 that returned zero nearby results.

On **2 January 2027** a new probe recovered 23 Île-de-France queries, 21 with nearby results. The shipped index now has **1,622 map layers**, **1,382** with nearby results, 240 with empty pages, 20 unavailable and 2,426 directory-only. The updated Île-de-France row is 1,042 entries, 647 map layers and 544 with nearby results. The table below preserves the original import. [Provider checks](../../../docs/PROVIDER-REPAIRS.md) cover recovery and cached editions.

**Central Paris** is the subset that returned at least one row within 10 km of 48.859° N, 2.326° E at import time. **Map layers** also includes successful queries with zero rows there, useful after panning to the suburbs. An inaccessible, timed-out or rejected query stays under **All sources**. These are portal entries, including mirrors and historical editions. The index covers the twelve configured catalogues. Other French open-data services and some datasets with custom formats require their own integration.

| Catalogue host | All entries | Map layers | Central Paris |
| --- | ---: | ---: | ---: |
| opendata.paris.fr | 489 | 267 | 266 |
| data.iledefrance-mobilites.fr | 94 | 31 | 30 |
| data.ratp.fr | 17 | 4 | 4 |
| data.sncf.com | 166 | 35 | 32 |
| opendata.iledefrance.fr | 1042 | 624 | 523 |
| opendata.hauts-de-seine.fr | 261 | 193 | 187 |
| data.seinesaintdenis.fr | 77 | 49 | 48 |
| data.issy.com | 329 | 129 | 123 |
| data.grandparissud.fr | 429 | 85 | 6 |
| opendata.reseaux-energies.fr | 184 | 53 | 20 |
| data.education.gouv.fr | 342 | 103 | 98 |
| data.economie.gouv.fr | 638 | 26 | 24 |
| **Total** | 4068 | 1599 | 1361 |

Bélib’ groups connectors at the same coordinates in the current batch. Green means at least one listed connector was reported available, pink means none reported available. Select a station for individual statuses and Paris update times. Pagination can split a station. A reported status can be several hours old. For example, use the [Bélib’ dataset page](https://opendata.paris.fr/explore/assets/belib-points-de-recharge-pour-vehicules-electriques-disponibilite-temps-reel/) to check the field definitions.

## Developer build and verification

Use the repository root on macOS. The current project uses Unity **6000.3.24f1** with Mac build support. Use the single project player in `Build/Fusion-Master/Tidehaven.app`. The [launcher](../../../Tools/LiveParis.command) opens that app and builds it if missing. Run the following after a code change or to replace the bundled fallback edition.

```sh
./Tools/mac.sh build
./Tools/mac.sh play --no-build --foreground -liveParis
```

[build_updater.sh](../../../Tools/Maps/build_updater.sh) uses Python 3.12, pip and the [pinned helper packages](../../../Tools/Maps/updater-requirements.txt) to create a private build environment under `Build/inputs/ParisUpdater/`. It packages the console helper with PyInstaller for the build Mac architecture. The first build needs network access for missing dependencies and the fallback Train Nomade alignments. Unchanged inputs reuse the packaged helper. `Tools/mac.sh build` installs the helper and signs the single Mac app. Running the Unity editor alone does not package it.

Run `Build/inputs/ParisUpdater/env/bin/python -B Tools/check-live-pulse.py` for offline checks of feed parsing, service dates, calendar coverage and failed downloads. Run `Build/inputs/ParisUpdater/env/bin/python -B Tools/Maps/check_live_update.py` for offline tests of interrupted writes, cache reuse, damaged files and sailing dates. The update helper accepts the cache and installed Regions directories as its two arguments. Its optional `--force` flag takes one or more of `boats trains transit counts layers bikes map` for targeted developer testing. Avoid running expensive imports on every test.

### Regenerating installed fallback data

Only maintainers regenerating the installed editions need these commands. The tested environment uses Python 3.12, the [map requirements](../../../Tools/Maps/requirements.txt), osmium for the cycling network, curl for the catalogue, and Europe/Paris time zone data. Reuse the project environment if present. For a fresh setup run

```sh
python3.12 -m venv Build/ParisImport/env
source Build/ParisImport/env/bin/activate
python -m pip install -r Tools/Maps/requirements.txt osmium==4.4.0
```

Run only the imports you want to update, then rebuild. Use an ordinary Monday with seven complete days and no clock change for the traffic example. The historical example requires its cached daily files once the publisher rotates them out.

```sh
source Build/ParisImport/env/bin/activate
python Tools/Maps/live_paris.py 2026-12-07

python Tools/Maps/live_transit.py
python Tools/Maps/check_live_transit.py
python Tools/Maps/live_trains.py
python Tools/Maps/check_live_trains.py

python Tools/Maps/live_seine.py
python Tools/Maps/live_velib.py
python Tools/Maps/check_live_velib.py

python Tools/Maps/live_layers.py --probe
python Tools/Maps/check_live_layers.py
./Tools/mac.sh build
```

- **Public transport.** Pass a saved IDFM ZIP path to both transit commands to reuse it. Use `live_trains.py --cached` for the saved mainline feeds. `./Tools/LiveParis.command --refresh-transit` opens the existing player and requests immediate timetable updates in its normal cache. Run the checkers separately.
- **Boats.** The route importer needs `5.city`. It validates pier and hull clearance. Review the operator calendars independently. The gauge is informational and never moves the shoreline or changes a boat's route.
- **Vélib’.** Review the four complete weeks in `WINDOW` before fetching fresh counters. `--cached` reuses raw inputs and `--routes-only` reuses the directed graph. The replay file is separate. Use `python Tools/Maps/live_velib.py --record 15` for 15 station snapshots 61 seconds apart, or `--sample` to pack existing snapshots. Check the station and sample versions together. The regional OSM graph can require substantial memory.
- **Catalogue.** `--probe` downloads metadata and requests one row per map candidate. Run this deliberately because it makes over a thousand requests across the portals. It saves counts or error codes in `*.checks`, discarding sampled record values. `--cached` rebuilds from saved metadata and probe results without network access. `--cached --retry-errors` retries only missing and failed queries. After a quota response wait for the provider allowance to reset. `--cached --probe` repeats the entire check against cached catalogues. When changing query fields, rerun the full probe. Refresh the coverage table above from the printed totals.
- **Licensing.** Keep the [notice](../../StreamingAssets/Regions/NOTICE.txt) and publisher credits with the build. The index carries each publisher's licence label. Check the source page for current terms, especially for photos and attached files. The catalogue only requests selected fields. It does not download linked media.

### End-to-end test

```sh
mkdir -p Build/LiveParis/layers
./Tools/mac.sh play --no-build --foreground \
  -screen-fullscreen 0 -screen-width 1600 -screen-height 960 \
  -liveParisQA -logFile "$PWD/Build/LiveParis/layers/player.log"
```

Add `-parisGameQA` to the Paris test to exercise the game toolbar, utility section, metro interior, feeds and city restoration. Look for `Paris game QA finished · passed`.

For the browser test look for `Live Paris QA finished` and review the log and screenshots in that directory. The test exercises the update panel, the activity tabs, the gauge conversion, catalogue search, aircraft motion, Paris time changes, fallback data and return to the previous city. Provider outages can skip online samples. Verify the actual counts in the log before declaring a live feed healthy. If a panel is missing, look for a missing or incompatible region file. If the map is empty, check the query centre, report date, licensing, response size and HTTP status. If trains show **Archive**, refresh the timetables.

### Sewers and street drains

Open **Drains** in the Live Cities activity panel. In playable Paris, **Water → Drains** opens the same view. Use **Find** to center the nearest feature of a given type, click a dot or line for its source and coordinates, and choose **Street view** for a close look with the overlay hidden. The 3D overlay follows the surface for legibility. The street renderer adds generic grates and lids in central close-detail tiles. Hardware size, orientation and finish are illustrative. Positions may disagree with road edges from other map editions.

Coverage varies by city. Paris includes selected OpenStreetMap collectors and the departmental network in nearby Hauts-de-Seine. San Francisco and New York have municipal inlet registers. Amsterdam uses Waternet's in-service mains, drains, manholes and gullies. London, Barcelona and Tokyo have sparse OpenStreetMap records. Open drains are separate from pipes, and unclassified covers may serve other utilities. Dubai had no matching features in this extract. Totals count source points and sum projected segment lengths across the extract. Lines can overlap. Wide views thin dense point symbols.

Run `python3 Tools/Maps/drainage.py` from the root with requests installed. Optional numeric city IDs limit generation. Use a fresh `Build/inputs/drainage` cache for a new vintage and update the credits in [NOTICE.txt](../../StreamingAssets/Regions/NOTICE.txt). The gzip-compressed DRN1 files ship separately from the live updater. For a player check, supply `-liveParisQA -drainageQA -liveMapTest 5` to `./Tools/mac.sh play --no-build --foreground` with a dedicated absolute `-logFile` path. Substitute IDs 6–12 for the other cities.


### Rain and flooding

Choose **Drains → Rain & flooding**. **Recorded storm** opens a three-hour station replay at the time of maximum modeled street water. Click a rainfall bar to inspect an interval or play through six-minute steps. The chart uses the city's local time, independently of the live scene clock. Each reading ends at the displayed time. The chart shows the mean rate across stations. In Paris the solver interpolates four Météo-France gauges by inverse squared distance, with a 50 m minimum distance. Other cities apply one station uniformly. Half-hourly and hourly totals are spread evenly over the source interval. Run `python3 Tools/Maps/storm_rain.py` to rebuild the station excerpts, then `python3 Tools/Maps/check_drainage.py` to check the packaged data.

**Live gauge** opens the most recent completed station interval at its last step. This is a separate run from dry conditions. The bars divide the measured total evenly over that interval. Tokyo uses five-minute steps. The source interval and local end time are displayed. Return to live time to use the gauge. Recorded storm works offline. See [NOTICE.txt](../../StreamingAssets/Regions/NOTICE.txt) for sources.

Moving white chevrons follow estimated flow. Amber marks at least 96% of capacity. Red dots mark local spill during the interval. Blue shows road segments holding at least 1 cm of water at the end of the interval. Counts refer to spill points and drainage areas with ponding. Select a point, line or wet street for the local flow rate, assumed capacity and maximum pool depth in its drainage area. **Deepest pool** and **Next** center the camera on the low road in each affected area.

Choose **3D street** to look along a flooded road. **Next** keeps the low camera and **Overhead** brings back the pipe diagram. Hiding the diagram leaves the depth-tested water in view. Close up, the surface follows the asphalt and terrain, blends successive depths over 0.46 seconds and tapers toward dry ends and curbs. Rain ripples, reflections and wakes are visual effects. The replay uses the chart's rain for scene wetness and umbrellas. The live clock and weather report remain independent.

Local traffic and walkers respond while the rain simulation is open in the Live Cities viewer. Vehicles favor dry turns, slow on wet spans and brake before entering 12 cm of water. Cars caught inside a rising pool can crawl out. Walkers slow and move away from the wet curb, wait before crossing 8 cm of water and resume when it drains. The panel counts affected agents in the nearby simulation, including those outside the camera frame. Paris uses the game's estimated traffic for streets with missing counter data during the scenario. These thresholds describe game behavior only. The experiment does not change saved city traffic, recorded counts or public transport schedules.

This is an uncalibrated game scenario for the central map. It starts dry. It cannot establish actual inundation or safe routes. The model excludes river and tidal flooding, pump schedules, pipe backwater, blockages, soil saturation, wastewater base flow and flood spread through buildings. Blank space may lack data.

- The solver connects matching line types on a 20 cm endpoint grid. Each component routes toward a low terminal using a shortest path by segment count. Loops outside the tree are omitted. Paris OSM sewer collectors are assumed to accept runoff. Dedicated foul-water pipes and unclassified lids are excluded. Inlets feed the closest eligible junction within 45 m or act as local drains. The model invents no pipe paths between disconnected components. Amsterdam assumes flat ground where no terrain is loaded.
- A road midpoint within 75 m contributes its width plus 22 m of adjacent land, with 80% runoff. Areas, pipe diameters, grades and directions are inferred. Each minute the solver routes water through volume-limited storage with a travel lag. Full-pipe Manning capacity uses roughness 0.014, grades 0.15–1.8% and assumed diameters 0.24–2.4 m. Inlets accept 14 L/s. Flow leaving the modeled network counts as discharge.
- Surcharge can pond on mapped pavement, drain back into available capacity or move downhill across connected street ends. Within a basin, the ponding model uses 15% of the sampled road height differences, limited to 18 cm. This cap applies only to water storage. Water above a nominal 15 cm curb leaves the street model. For every frame the solver checks cumulative runoff against discharge, stored pipe water, surface water and water lost over curbs.

### Rain in playable cities

In **Auto**, mapped games with drainage and playable Live Paris use the latest measured precipitation at one station per city. Open **Traffic** with **Shift + T** to see the station, total in mm, interval length and UTC end time. The provider may report less often than the accumulation interval, particularly at Orly. A station can miss rain elsewhere in a city. Reports are provisional and may include water-equivalent precipitation. Live Paris skips input during reported snowfall.

| City | Station | Accumulation | Expires after |
| --- | --- | --- | --- |
| Paris | Orly, DWD 07149 | 1 hour | 4 hours |
| San Francisco | SFO, Iowa Environmental Mesonet | 1 hour | 2 hours |
| New York | Central Park, IEM NYC | 1 hour | 2 hours |
| London | Heathrow, DWD 03772 | 1 hour | 2 hours |
| Tokyo | JMA AMeDAS 44132 | 10 minutes | 30 minutes |
| Barcelona | Observatori Fabra, Meteocat D5 | 30 minutes | 90 minutes |
| Amsterdam | Schiphol, DWD 06240 | 1 hour | 2 hours |

The game checks every ten real minutes while focused, every five in Tokyo. Each new accumulation is distributed uniformly across its duration on the running city clock. A newer observation supersedes the previous one. Each report supplies at most its measured total regardless of game speed or reloads. Missed intervals are not filled in. Water continues draining between reports and during outages. The archived storm is independent. Fictional cities and explicit **Shift + N** weather presets retain the simulated rate of 54 × liquid intensity² mm/h.

Manual saves, autosaves and the checkpoint used when visiting another city keep the water in pipes, ponded volume at drain nodes, built-road depths, fractional minute of input and the outstanding part of the current gauge observation. Reloading restores water and routing restrictions before dispatch. No off-screen time passes while a save is closed. A stale reading cannot add new water. Older saves start dry. If the drainage survey no longer matches, the game skips the incompatible pipe and pond records and logs a warning. Terrain-tool water remains independent.

Mapped streets use the available drainage data, with a uniform rainfall field. On player-built ground-level roads a separate local runoff estimate uses adjacent road grades and a repeatable inlet capacity per tile. This approximation excludes bridges, curved alignments, ramps, medians and metro stops. The terrain editor continues to manage its own flood closures.

Open **Traffic** with **Shift + T** to see affected road tiles in blue and choose **View flood** to look along a flooded street. Detours are favored from 8 cm for walking and 12 cm for driving. New journeys consider these costs on both the mapped and grid networks. Nearby drivers can change the remaining route, and walkers on ordinary trips can take a short dry path around water while retaining their destination. If a dry path cannot be found, the local agents can wait at the water. Vehicles caught in a rising pool can clear it slowly. These thresholds describe game behavior only.

Player checks use `-havenQA -rainGameQA` for the starter network and `-liveParisQA -parisGameQA -rainGameQA` for playable Paris. Each test advances a controlled shower, writes and reopens a temporary city save and verifies water, detours and reopening. Use `-havenQA -rainGameQA -rainGaugeQA` for the separate online station checks.
