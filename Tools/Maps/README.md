# Offline region importer

The Mac player contains the compiled data. These steps are for rebuilding the extracts. Run them from the Tidehaven project root with Python 3.12. See the [external data reference](../../docs/EXTERNAL-DATA.md) for the source and update path of each file, including the difference between an installed extract, a cached update and a live request.

```sh
python3 -m venv Build/py
Build/py/bin/python -m pip install -r Tools/Maps/requirements.txt
Build/py/bin/python Tools/Maps/regions.py
Build/py/bin/python Tools/Maps/compile.py
```

The downloader reads the current OpenFreeMap planet manifest once. Keep the input cache with its manifest to reuse one release. A new release may change building counts, road connectivity and save compatibility. The original release identifier and extracted counts are in [regions.json](../../Assets/StreamingAssets/Regions/regions.json). Use a fresh cache for a different release.

## Data

Each region is a local projection of a square centered on the coordinates in the manifest. At zoom 14, the program uses the cosine of the center latitude to convert Web Mercator tile coordinates into approximate ground meters. Positive X is east and positive Z is north. Coordinates are local and have no terrain elevation. Building parts and tile-edge fragments can produce multiple building records. Roads and lots are projected onto a 512 × 512 grid for the simulation. The individual polygons and road centerlines are rendered separately from that grid.

The program reads building, transportation, transportation_name, landcover and water layers, selects surface features, clips off the vector tile buffer, preserves courtyards, simplifies shapes and triangulates roofs. It generates a signed shoreline field at four samples per lot. Occupancy, service provision, jobs and budgets are deterministic simulated values. The initial passenger lines are generated from the simulation. The railway layer also contains mapped tracks that are scenery.

## Reading a database

Read the little-endian stream in [RealRegion.cs](../../Assets/Scripts/RealRegion.cs). The 36-byte header contains the THA1 signature, region ID and seven floats for center latitude, longitude, opening X and Z, angle, tilt and distance. A 2048-square signed-distance field stored as bytes with offset 128 precedes five 512-square byte arrays for water, lot kind, level, design and initial residents. Next are 32-bit building owner indices and float pairs for snapped road positions, one per lot.

The address section starts with a 32-bit count. Each entry has a signed 32-bit lot index, a byte string length and that many UTF-8 bytes. A 32-bit record count precedes the geometry. Each record header uses Python struct format `<Bii3fHHi`. The fields are feature type, anchor cell, stable style seed, height, base, width, number of points, ring count and triangle index count. The body contains 32-bit float XZ pairs, then 16-bit ring starts and 16-bit triangle indices. Type values 1 to 5 denote building, street, planting, railway and footpath. Triangles use local zero-based point indices.

The base field of a street record stores the signed one-way direction relative to point order. Zero means two-way or unspecified. An optional BLD1 section follows the last feature. A little-endian 32-bit count gives the number of multipart buildings. Each group contains a 32-bit part count followed by that many zero-based 32-bit indices in building record order. The importer joins clipped edges of matching height and base, and parts covered by the same hidden building outline. Coincident lot ownership by itself never joins buildings. Older readers that stop after the geometry can still read the map.

Map data © OpenStreetMap contributors, from OpenFreeMap and © OpenMapTiles. Adapted databases are available under the [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/). See [map credits](../../Assets/StreamingAssets/Regions/NOTICE.txt).

## Greater Paris

The detailed centre is still `5.city`. It shares its projection and clock with the [regional simulation](../../docs/PARIS-RAIL.md). From the project root, use the following order with the Python dependencies from `requirements.txt` and the feed snapshots in `Build/ParisImport`.

```sh
python3 Tools/Maps/paris.py
python3 Tools/Maps/regional.py
python3 Tools/Maps/suburbs.py
python3 Tools/Maps/check_region.py
```

The current timetable date is 8 January 2027. The GTFS files rotate. Keep the original IDFM and SNCF zip files for a reproducible build. When changing dates, update both timetables together, clear the dated extracted calls if replacing the IDFM feed, and review line IDs and station order. District upgrades in game saves use the hub index. The map tiles are cached independently of the timetable.

### ParisEntries.bin

Run `uv run --with openpyxl python Tools/Maps/paris_ridership.py` after building the regional railway. Use the same `Build/ParisImport/idf.zip`, `stations.geojson` and `calls-20270108.json` as the regional map. The cache of dated calls can be regenerated from that GTFS. The five profiles use 8 January 2027, 29 December 2026, 23 January 2027, 2 January 2027 and 17 January 2027 as representative weekdays and Saturdays outside and inside school holidays, and a Sunday. Service calendars affect the per-train estimates. They do not change the game's own clock or fleet.

Keep these data in `Build/inputs/ParisHistory` alongside the paired Q2 2026 IDFM daily and hourly exports.

- [OMNIL 2025 annual workbook](https://omnil.cdn.prismic.io/omnil/fdfm3pcW5A1c7mmE_TCC_trafic_annuel_2025-1-.xlsx) and [daily workbook](https://omnil.cdn.prismic.io/omnil/kNYhneHHSLTIoglw_TCC_trafic_journalier_2025-1-.xlsx), using the original filenames. The annual metro line table counts direct journeys. Transfers within the metro are excluded. The daily workbook gives journeys in five time bands, including 717,999 on a typical Saturday from 20:00 through close. Midnight to 03:00 is grouped with the evening.
- [SNCF train boardings](https://ressources.data.sncf.com/api/explore/v2.1/catalog/datasets/comptage-voyageurs-trains-transilien/exports/csv) as `montants.csv`. The snapshot contains surveys from 2019–2026. Line V is the V axis of C. Line E has gained stops since its survey so larger IDFM estimates are preserved. The SNCF counts for A and B omit the RATP sector. We estimate their combined volume by applying the annual RATP/SNCF ratio to a typical week, then retain the IDFM split by line and hour.

Allocate station validations to eligible departures once. Fit line shares and time-band volumes for a 5 weekday, 1 Saturday, 1 Sunday week by iterative proportional fitting. Apply the same corrections to the corresponding school holiday profiles, retaining their local hourly differences. Where SNCF provides complete line counts use those bands instead. The carry-over probability per stop is fitted to 5.31 km per metro journey and 13.95 km per regional journey. Distances are straight lines between station centres. This approximates transfers and alightings without identifying individual journeys.

PEN2 stores the line and hub IDs, a reference seat count and 120 pairs of unsigned 16-bit headcounts (mean onboard and boarding, before clipping). In the playable city, scale by the ratio of simulated seats to reference seats before applying capacity. Each car has 54 seats and 18 standing places. The excess joins a directional queue or switches mode. The regional view applies its own train capacity directly to the headcount. Never add the two views together.

The reference table in `paris_instruments.py` uses representative formations, including folding seats where available. Sources include the [MF01 specification, p. 65](https://www.iledefrance-mobilites.fr/medias/portail-idfm/5cf1614b-a0e1-4c8f-bb5b-8705bf34c4ae_raa_109_-_partie_1_pages_1_a_758r.pdf#page=65), [OMNIL fleet tables](https://www.omnil.fr/medias/omnil/f643274e-d4f7-4ec6-9da7-03b6877d96c6_transports_en_commun_en_chiffres_edition_2000-2009.pdf#page=36), [AUT fleet comparison](https://www.aut-idf.org/wp-content/uploads/2025/05/Aut-infos-5.pdf#page=2), [MP14 on M14](https://www.alstom.com/sites/alstom.com/files/2024/06/24/20240624_PR_Metro_Line_14_Extension_FR.pdf#page=2) and [Francilien](https://www.iledefrance-mobilites.fr/actualites/la-300eme-rame-du-francilien-est-arrivee). Mixed fleets, shorter formations and regional services use approximations. No consist assignment is implied. The simplified return from Javel to Mirabeau on M10 uses the nearest directed link. M18 has only shared Massy entries and synthetic service. Separate TER trains have no IDFM allocation.

Run `python3 Tools/check-paris-ridership.py` to validate network coverage. To also check the player, pass the folder containing `match.csv` and `lines.csv` recorded with `-liveParisQA -parisGameQA -psgShow -mappedWalkQA`. This test pairs the same 72 times, with and without the game, and checks the vehicle capacities and panel counts. The selected match date determines the passenger day type. Lighting is held constant across captures.

### ParisRegion.bin

All integers are little endian. Line IDs index the route array in `ParisRail.json`, with TER appended as the last service. The service-day times retain both GTFS after-midnight conventions. No trip crosses the game’s 03:00 service boundary.

| Section | Layout |
| --- | --- |
| Header | Four 32-bit integers for magic 0x50525331, hub count, run count and simulated service mask |
| Hub | Signed 32-bit X and Z in metres, 16-bit UTF-8 byte count, 8-bit Paris TER hall flag and name bytes |
| Train | 8-bit line, 16-bit call count and consecutive calls |
| Call | 16-bit hub, two 32-bit arrival and departure times in seconds, 8-bit permissions with bit 0 for pickup and bit 1 for drop-off |
| Itineraries | 32-bit count, then an 8-bit length per itinerary followed by two or four legs. The first half is outward, the second half returns home. |
| Leg | 16-bit train index, 8-bit origin and destination call ordinals |

The game allocates passengers and seats at runtime. The file contains feasible itineraries. It contains no individual passenger identities or recorded ridership.

### Paris crime statistics

[paris_crime.py](paris_crime.py) reads the SSMSI municipal CSV archive, departmental CSV and Paris arrondissement GeoJSON. It checks pinned source hashes, the reporting units and departmental totals, then triangulates arrondissement boundaries for the [crime map](../../Assets/Scripts/LiveParis/README.md#paris-crime-map). The installed extract holds 2024 and 2025 counts. The game generates fictional alerts separately.

Run `Build/py/bin/python Tools/Maps/paris_crime.py --fetch --check` to populate `Build/inputs/ParisCrime/` and compare with `ParisCrime.json`. Omit `--fetch` for an offline comparison. Omitting `--check` writes the extract. A new reporting year requires reviewing the pinned release, hashes, boundaries and complete series before regenerating and rebuilding.

## Continuous Paris street view

Run the following commands after compiling the timetable and offline terrain.

```sh
python3 Tools/Maps/paris_tracks.py
python3 Tools/Maps/paris_world.py fetch build
python3 Tools/Maps/paris_life.py
python3 Tools/Maps/check_paris_world.py
```

The track compiler needs the IDFM rail-trace GeoJSON and timetable from the previous steps. It writes the corridor tile list to `Build/ParisImport/corridors.json` and the route lookup to `ParisTracks.bin`. The street compiler uses the OpenFreeMap tile template saved by the terrain importer. It combines a continuous 23 × 23 tile survey around Paris with the station and Île-de-France line corridors. Each source tile is clipped to its unbuffered bounds and the original street grid is subtracted. Use a fresh `Build/ParisImport/world` cache when changing source versions or the feature encoding. Removed building IDs are byte offsets specific to this release.

* `ParisTracks.bin` starts with little-endian UInt32 magic 0x52544b31 and link count. Each link has a byte line ID, UInt16 hub A, hub B and point count, then float32 X/Z pairs. Links may be traversed backwards. Track heights are assigned at runtime.
* `ParisWorld.bin` starts with little-endian UInt32 magic 0x57504d31 and chunk count. Each directory entry has signed Int32 X and Z indices for a 512 metre square followed by its UInt32 payload size. Payloads follow in directory order. A feature has a byte type, UInt16 height or width and minimum height in decimetres, UInt16 point and ring counts, and UInt32 triangle index count. Point pairs are signed Int16 in sixteenths of a metre from the chunk origin. Ring starts and triangle indices are UInt16. The chunk containing the first point owns the feature.

* `ParisLife.bin` is built offline from these street and station archives. Regenerate it whenever either changes. Its five little-endian UInt32 values are magic 0x504c4631, source survey byte length, hub count, node count and address count. Each node is five Int32 values giving half-metre X/Z, parent index (−1 for a station approach), station and road width in decimetres. Each site has five Int32 values giving the original building byte offset, quarter-metre X/Z, access node and simulated slot count. Parents precede children. Sites are grouped by station. The checker validates links, source buildings, frontage distance and order.
* `ParisLinks.bin` is generated alongside `ParisLife.bin` by `paris_life.py`. Keep the pair together. Its little-endian UInt32 header contains magic 0x50475231, node count, address count and alternate edge count. Each alternate edge contains two Int32 node indices. Each address has three UInt16 values for bounding width and depth in sixteenths of a metre and height in decimetres. The checker rejects duplicate or invalid links, mismatched counts and zero-sized buildings.

After a player build, run `bash Tools/mac.sh metropolis -parisWorldQA` to exercise individual road and rail return journeys, service outages, employment conservation, the Vincennes construction tools, demolition, undo and reload.

## Live city layers

See the [Live cities data guide](../../Assets/Scripts/LiveParis/README.md) for sources, attribution, cache layout, coverage and gameplay. The player updates these feeds automatically. The following commands regenerate the installed fallbacks from the project root using the Python environment created by `Tools/Maps/build_updater.sh`.

```sh
python=Build/inputs/ParisUpdater/env/bin/python
"$python" Tools/Maps/live_footfall.py
"$python" Tools/Maps/live_world.py 6 7 8 9 10 11
"$python" Tools/Maps/world_streets.py
# With Paris z14 tiles in Build/ParisImport/world or Build/inputs/World
"$python" Tools/Maps/place_labels.py
"$python" Tools/Maps/world_counts.py
for id in 6 7 8 9 10 11
do
    TIDEHAVEN_ATLAS=$id "$python" Tools/Maps/suburbs.py
done
"$python" -B Tools/check-live-cities.py
"$python" -B Tools/Maps/check_live_update.py
```

`live_world.py` reuses ZIP files under `Build/inputs/World`. For a full refresh with new downloads, use the installed Mac helper and a dedicated cache. For example, the following command compiles a new Barcelona edition into the user's Live mode cache. The last good file remains available if a download fails.

```sh
app="$PWD/Build/Fusion-Master/Tidehaven.app/Contents"
root="$HOME/Library/Application Support/Harbor Works/Tidehaven/LiveParis/World/10"
"$app/Helpers/ParisData" "$root" "$app/Resources/Data/StreamingAssets/Regions" --world 10 --refresh-transit
```

The New York coach graph ships as `Assets/StreamingAssets/Regions/Coach7.bin`. It carries directed road links and poses independently of trip times. Rebuild it after a geometry or restriction change. Bump `SurveyVersion` in `CoachSurvey.cs` if the steering or clearance algorithm changes. Run the following after building the player with the new code or data.

```sh
mkdir -p Build/CoachSurvey
cp Tools/Maps/heavy_sites.csv Build/CoachSurvey/
./Tools/mac.sh play --no-build --foreground -liveMapTest 7 -liveParisQA -streetQA -heavyQA -logFile "$PWD/Build/CoachSurvey/flight.log" -exportCoachSurvey "$PWD/Build/CoachSurvey"
```

Check that the log contains `Street audit passed city=7` with zero timetable misses and contacts. Copy the resulting `Coach7.bin` to the Regions folder and run `python3 Tools/check-live-cities.py`. Rebuild and repeat the audit without the export flag. Verify `Coach survey loaded 7` and compare the per-route distances in `coach-fit.csv`. Changed data can invalidate the survey and safely trigger a slower sequential graph build.

The offline checks validate packed timetable sizes, dates, trip masks, stop offsets, duplicate station keys, route indices, point categories, atlas headers and pedestrian day profiles. In-game checks exercise the selector, feed parsing, 3D street view, regional view, replay and restoration. Use `./Tools/mac.sh play --no-build --foreground -liveParisQA` for Paris or add `-liveMapTest 10` for Barcelona. Give each test a separate log path with `-logFile` to keep the screenshots alongside its log.

## Live city surveys and network updates

The [Live Cities data guide](../../Assets/Scripts/LiveParis/README.md#what-changes-the-city) lists endpoints, usage limits, cache locations and runtime behavior. These two offline jobs prepare fixed geographic editions for all seven maps. Keep their additional GIS dependencies outside the packaged helper.

```sh
python3.12 -m venv Build/inputs/LiveAtlas/venv
py=Build/inputs/LiveAtlas/venv/bin/python
"$py" -m pip install requests certifi pillow numpy scipy rasterio pyarrow
"$py" Tools/Maps/live_atlas.py
"$py" Tools/Maps/live_buildings.py
"$py" Tools/Maps/building_names.py
python3 -B Tools/check-live-cities.py
```

The last importer reads primary building names for the same Overture row groups and writes `BuildingNames.tsv`. Search pins use the centers of the buildings’ bounding boxes.

The first job caches processed grids in `Build/inputs/LiveAtlas/atlas<ID>.npz`. Move that derived file out of the cache before requesting a fresh edition. The second job reads STAC metadata and anonymous S3 Parquet ranges by release. Overture rotates its hosted releases. To use a newer one, change `edition` in the importer, confirm the schema and update credits. Both jobs write to `Assets/StreamingAssets/Regions`. The ATL1 files contain 128² little-endian uint16 population values in multiples of three people/km², 128² relative brightness bytes, a uint32 count and three uint16 values per canopy candidate (east and north metres from the southwest corner, height in decimetres). FAC1 uses 31-byte records with format `<fffffBBBII` as read by [LiveAtlas.cs](../../Assets/Scripts/LiveParis/LiveAtlas.cs).

The normal Mac build packages [live_pulse.py](live_pulse.py) and the [Toei station lookup](toei_stations.json) with ParisData. The lookup contains public ODPT Toei station identifiers and latitude/longitude inside the map. The helper accepts `<history folder> <installed Regions folder> --pulse <5–11>`. It checks only the selected city's due feeds and keeps working data separate from the normal map and timetable updater. No build is needed to fetch a new observation.

### Street detail in the seven live cities

Read the [player and source guide](../../Assets/Scripts/LiveParis/README.md#street-detail) for layers, editions, licences, limits and refresh intervals. The Mac build packages these modules into ParisData. Players need no Python installation. Background district refresh writes to the city's District cache. Reload the city to pick up new geometry. Marine observations and beach reports update during play.

- [detail_osm.py](detail_osm.py) reads two Overpass extracts and the shared roads and shops responses. Access contains ACT1 classes 42–47 and 49.
- [detail_places.py](detail_places.py) selects Overture row groups by geographic bounds. Fronts uses class 41. Use the pinned updater requirements including PyArrow. Reads on each Parquet reader are sequential.
- [detail_local.py](detail_local.py) produces Runways class 48 and Locale classes 50–56 from the seven local sources. NYC polygons store paired eighth-metre coordinates followed by triangle indices.
- [detail_ground.py](detail_ground.py) writes gzip ENV1 with a little-endian YYYYMMDD integer, 512 × 512 class bytes and 256 × 256 relative thermal bytes. Subtract 128 and divide by 8 to recover °C relative to the scene median. Rows run south to north.
- [live_pulse.py](live_pulse.py) handles the smaller rolling JSON files. [city_survey.py](city_survey.py) manages the five heavier binaries per city, per-source retry stamps, coverage checks and atomic replacement.

Run `Build/inputs/ParisUpdater/env/bin/python -B Tools/check-live-district.py` after building the Mac player to test all seven district seed sets and Amsterdam’s city, places and drainage files offline. For a visual pass launch `./Tools/mac.sh play --no-build --foreground -liveParisQA -streetLifeQA -liveMapTest 5` and repeat for IDs 6 through 11.

### District data

[Live cities data guide](../../Assets/Scripts/LiveParis/README.md#district-surveys-and-local-activity) covers sources, feature behaviour, gaps and update intervals. In the Mac build, `ParisData <district-cache> <installed-Regions> --district <ID>` checks age and keeps good files after a failed download. This cache is separate from transit, replay and short-lived observations. Use a separate scratch directory when testing. The live helper handles Barcelona reports through `--pulse 10`.

The game reads the installed files immediately and checks for replacements in the background. Run the following from the project root only to prepare **new bundled editions**. The ordinary build creates the Python 3.12 environment. Supplemental datasets use the installed region projections. City IDs run from 5 through 11 in the order Paris, San Francisco, New York, London, Tokyo, Barcelona and Dubai.

```sh
py=Build/inputs/ParisUpdater/env/bin/python
"$py" -B Tools/Maps/city_survey.py
"$py" -B Tools/Maps/street_sources.py
"$py" -B Tools/Maps/street_almanac.py
"$py" -B Tools/Maps/city_seasons.py
"$py" -B Tools/Maps/city_profiles.py
"$py" -B Tools/Maps/city_relief.py
"$py" -B Tools/Maps/city_relief.py tokyo
"$py" -B Tools/check-live-district.py
```

The street importer reuses downloaded Overpass JSON in `Build/inputs/CityLife` and waits between requests. The survey, street, almanac, season and profile commands accept trailing city IDs. For manual local imports, named raw inputs in `Build/inputs/PublicLife` take priority. The packaged updater queries publishers directly. Profiles exist for IDs 5, 6, 7, 8 and 10. Local TfL workbooks named MON, TWT, FRI, SAT and SUN in this scratch folder take precedence during manual preparation. Automatic downloads use the player's cache. The bundled `taxi_zones.json` contains representative latitudes and longitudes for TLC polygons transformed from EPSG:2263, clipped to the central survey. The helper has no need for raw trip files.

| Signature | Little-endian layout |
| --- | --- |
| LIF4 | Gzip. LIF3 uses the same layout without the extended way tags. Five counted groups of road polylines, turns, mapped objects, business locations with a 42-byte weekly bitset and dated triangulated footprints. The sixth group is the counted activity block below. LIF2 lacks activity and LIF1 also lacks footprints. |
| ACT1 | Gzip. StreetLocal and Almanac each carry one counted activity block. |
| RLF1 | 128² normalized non-residential bytes and 256² unsigned 16-bit centimetre elevations. |
| SAT1 | Five 128² byte grids for local brightness, then January, April, July and October greenness. |
| PRF1 | Counted location, identifier, destination and unsigned 16-bit time bins. The local adapter supplies the bin meanings. |
| CHI1 | Counted meshes, signed centimetre coordinates and unsigned 16-bit triangle indices from PLATEAU. |

An activity block starts with an int32 record count. Each row is Python struct `<BffffiiH` for kind, projected X and Z, secondary X and Z or dimensions, two integer attributes and UTF-8 byte count. Name bytes follow, then a uint16 count and that many uint16 values. [street_extract.py](street_extract.py) assigns 1–8 to places, 11 to a road way and 12 to crossing details. Road indices are internal to one LIF4 snapshot. For kind 11, the two secondary floats store width in metres and signed incline in percent, each zero when unknown. The low 11 bits of the second integer retain the old surface, movement and sign flags. Bits 11 through 22 respectively record smooth, rough, bridge, circular junction, unlit, traffic calming, link, cycle facility, expressway, absent sidewalk, restricted passing and curb parking. The reader accepts older files and prefers the current installed seed over a stale cache. The updater replaces older Life caches on a successful refresh. [street_almanac.py](street_almanac.py) assigns 20–23 to holidays, closures and quarterly bird profiles. [street_sources.py](street_sources.py) assigns 31–40 to city-specific rows. [StreetActivity.cs](../../Assets/Scripts/LiveParis/StreetActivity.cs) decodes these records. [StreetScene.cs](../../Assets/Scripts/LiveParis/StreetScene.cs) batches nearby actors, while [StreetFurniture.cs](../../Assets/Scripts/LiveParis/StreetFurniture.cs) streams static geometry.

The eight additional Tokyo wards use `ward_tiles.build(folder,current)`. To refresh the bundled data explicitly run this in the project root. The catalogue check avoids downloading unchanged tiles.

```sh
PYTHONPATH=Tools/Maps "$py" -B - <<'WARD'
import json, ward_tiles
from regions import out, cache
work = cache / "PublicLife"
work.mkdir(exist_ok=True, parents=True)
data, urls = ward_tiles.build(work, out / "TokyoWards.bin")
(out / "TokyoWards.bin").write_bytes(data)
(out / "wards.json").write_text(json.dumps(urls))
WARD
```

Test the packaged updater using `Build/inputs/ParisUpdater/bin/ParisData "$scratch" "$PWD/Assets/StreamingAssets/Regions" --pulse 5` with a disposable, writable absolute scratch path. Inspect `sunlight.json` for timestamped hourly rows. Repeat with `--district 5` for due survey groups. The Mac app schedules both automatically. The [street guide](../../Assets/Scripts/LiveParis/README.md#street-life) explains refresh intervals, licenses and approximations. The player logs a Street QA summary and writes a café screenshot during the city test.

For a shorter smoke test, run the following after a build. It clicks the three shortcuts, saves a screenshot of each, checks a holiday and a school morning and verifies a scheduled San Francisco sweep. Inspect the logs for `Street visits passed`. Review the screenshots for visual obstructions that data tests cannot detect.

```sh
folder="$PWD/Build/LiveParis/visits"
mkdir -p "$folder"
for id in 5 6 7 8 9 10 11
do
    ./Tools/mac.sh play --no-build --foreground -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -liveParisQA -streetLifeQA -liveMapTest "$id" -logFile "$folder/city$id.log" || break
done
```

Read [DistrictLife.cs](../../Assets/Scripts/LiveParis/DistrictLife.cs) for the loader and road matching, [DistrictMobility.cs](../../Assets/Scripts/LiveParis/DistrictMobility.cs) for demand, and [DistrictArt.cs](../../Assets/Scripts/LiveParis/DistrictArt.cs) for streamed objects. Use `./Tools/mac.sh build` for the single player and `./Tools/mac.sh play --no-build --foreground -liveParisQA -liveMapTest 7` to exercise New York. Change the ID to test the other cities. The log includes a District QA summary.

### Playable demand and PSG–Lorient replay

Run `uv run --with shapely python Tools/Maps/paris_mobility.py --fetch` from the project root after generating ParisRegion and the Q2 2026 IDFM profiles. Omit `--fetch` to rebuild from the cached snapshot. The GTFS service days match ParisEntries. Use `python3 Tools/Maps/paris_connections.py` to refresh only the timetable index after an IDFM zip change. Rebuild ParisEntries with the accompanying ridership script to keep match days out of its baseline. Archive the raw exports when updating the data, since PRIM rolls its quarterly identifiers.

- [Île-de-France Mobilités daily surface validations](https://prim.iledefrance-mobilites.fr/fr/jeux-de-donnees/validations-reseau-surface-nombre-validations-par-jour-2eme-trimestre) and [hourly profiles](https://prim.iledefrance-mobilites.fr/jeux-de-donnees/validation-reseau-surface-profils-horaires-par-jour-type-2eme-trimestre) join to GTFS via the administrative group in the line reference. Count each group once. Use the common stop pattern in each direction, GTFS minimum connections and estimated even spacing within the service hour. Trip lengths, vehicle capacities, within-hour spacing and the final walk are model assumptions.
- [INSEE 2022](https://www.insee.fr/fr/statistiques/8582949) flows use the [commune contours](https://geo.api.gouv.fr/decoupage-administratif/communes) and [Paris arrondissement boundaries](https://opendata.paris.fr/explore/dataset/arrondissements/). Divide observed flows among available itineraries, smooth and normalize within the home hub. Trips outside the covered zones keep their original weight.
- The [PSG calendar](https://www.psg.fr/football-masculin/calendrier/season/2025-26) supplies three April home games on 8, 19 and 28 April. The reference is the median difference from other days of the same weekday. Each rail entrance and nearby surface group has a separate nonnegative increment. The post-match gate wave lasts 75 minutes, with estimated walk-in time. It reserves space on regional departures. Central train loads use the relative sizes of the two catchments. The estimates have no individual fan identifiers.
- [Permanent counters](https://opendata.paris.fr/explore/assets/comptages-routiers-permanents/) measure hourly passages and loop occupancy. Select open arcs on the central grid with complete April Saturday baselines within 1,200 m of the western gateway. Apply signed hourly deviations around kickoff. The hourly forecasts are inputs to road pressure. They are not a census of cars rendered by the camera. The held-out evaluation excludes missing or invalid observations and keeps zero counts.

#### Holiday weekends and scoring

The second version of ParisMobility uses 4 April, 9 May and 16 May as comparison Saturdays for long weekends. This is a retrospective replay. Two reference weekends follow the fixture. A holiday on the preceding Thursday or Friday or the following Monday activates this profile on Saturdays. The model keeps 2 May daily counts and road measurements out of calibration. The Q2 hourly profiles may include that date.

- For each bus group, estimate the weekend change against its school-break Saturday median. Pool ratios outside 0.5–1.5 or missing counts toward a typical ratio from consistently reported groups. Use two observations of prior weight. Missing labels can represent an operator or reporting change. The game does not assume service stopped. The player counts modeled transfers within each hourly boarding estimate and keeps any excess above that estimate. Reservations still consume capacity. Shrink the estimated PSG increment toward zero in proportion to ordinary Saturday variation.
- Use the median of at least two control Saturdays for each road and hour, falling back to April's Saturday profile. Estimate signed changes in both flow and the percentage of time a vehicle occupies the detector. Discount sparse and variable effects across the three April matches. On covered cells, use the local model once. Elsewhere on the approach, scale the arrival and departure waves by the root mean square relative peak increase across reporting locations. The pedestrian wave remains independent.
- The [city's detector documentation](https://opendata.paris.fr/api/v2/catalog/datasets/comptages-routiers-permanents-historique/attachments/notice_donnes_trafic_capteurs_permanents_version_20190607_pdf) defines `t_1h` as the end of the interval. Subtract one hour in the local April and May exports and include the following midnight. This also applies when estimating effects relative to kickoff. The comparison rescores the original game's predictions at the original simulation time against the corrected observations. The published version-one error used the wrong hour.
- Road observations apply to arcs. Some arcs share a detector. The corrected timetable adds one eligible arc. Keep the 34 common arcs and 746 valid hourly observations for the paired comparison. The output compares the model driving the city's queues against the observed passages and occupancy, with no conversion of the game congestion score into a measured speed or delay.

After rebuilding with `./Tools/mac.sh build`, keep the first run in `Build/ParisEvents/Lorient` and run the updated player separately.

```sh
out=Build/ParisEvents/LorientCalibrated
mkdir -p "$out"
./Tools/mac.sh play --no-build --foreground -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/$out/psg.log" -liveParisQA -parisGameQA -psgShow -psgLorient -mappedWalkQA -runInBackground
python3 Tools/check-paris-replay.py "$out"
python3 Tools/compare-paris-replays.py "$out"
```

The player samples a full day twice at five-minute intervals with and without [PSG–Lorient](https://www.psg.fr/matchs/football-masculin/20252026/paris-vs-lorient-2026-05-02). It uses representative timetables and fixed lighting. The comparison script requires the original run and checks identical observations before scoring. Weighted absolute percentage error is the sum of absolute residuals divided by the sum of measured counts, expressed as a percentage. Occupancy uses mean absolute error in percentage points. The original occupancy inputs are reconstructed from the four April Saturdays and checked against the archived profile when available.

#### Paris season calibration

Run the following after the mobility import. The fetch step needs the updater Python environment and only fills missing exports in `Build/inputs/ParisSeason`. Preserve dated snapshots since both Paris and IDFM rotate public data.

```sh
Build/inputs/ParisUpdater/env/bin/python Tools/fetch-paris-season.py
python3 Tools/Maps/paris_season.py
python3 Tools/check-paris-season.py
```

The player loads `ParisSeason.json`. For the paired replay use the same Lorient launch above with `out=Build/ParisEvents/LorientSeason`. Run `python3 Tools/check-paris-replay.py "$out"`, then `python3 Tools/check-paris-season.py "$out"` to compare against LorientCalibrated on the exact same segment-hours. Use `-parisHistoryDay 2026-05-02` on an ordinary playable Paris launch for a dated start. With Calendar enabled, this date includes the home game. In the paired QA run, calendar feeds stay disabled and only the game toggles between passes. Scheduled works stay in both.

- [PSG 2025–26](https://www.psg.fr/en/mens-football/fixtures/season/2025-26) and [2026–27](https://www.psg.fr/en/mens-football/fixtures/season/2026-27) provide kickoff, opponent and reported attendance. The [Nantes reschedule](https://www.psg.fr/content/programmation-de-la-26e-journee-de-ligue-1-2025-2026-paris-saint-germain-fc-nantes) lacks enough uncontaminated comparison dates. The neutral final is excluded. The road fit has 22 training games and three tests (2 May, 10 May, 12 December). At least two non-game controls from the same weekday within two weeks are required per segment and hour. The estimator scales by attendance, gives additional weight to repeat opponents or similar kickoffs on the same weekday and shrinks the median effect toward zero. The player blends 35% of this estimate with 65% of the local April model. Excess pressure spills over one adjacent road cell. This approximates intersection queues without reconstructing historical signal phases.
- In `audit.json`, flow is weighted absolute percentage error and occupancy is mean absolute error in percentage points. Pairs compare the local weekday control with the season estimate alone. These are offline tests of the road component. The date-specific player also includes demand, weather, pickup traffic and construction. Fixtures ending late use only observations before midnight. This is retrospective because attendance and later control dates are available.
- [IDFM](https://prim.iledefrance-mobilites.fr/fr/jeux-de-donnees/validations-reseau-surface-nombre-validations-par-jour-2eme-trimestre) operator, network and line codes are recorded in `bus-audit.json`. Group identifiers join to the existing service inventories. For long weekends use a bounded blend with typical Saturdays, requiring five later non-match observations and a median above 45% of the spring reference before using later data. Missing codes do not establish cancellations. The three tests exclude day-specific validations. Quarter-level hourly profiles may still contain those days.
- [Open-Meteo historical weather](https://open-meteo.com/en/docs/historical-weather-api) supplies Paris hourly precipitation, temperature and wind. [Iowa Environmental Mesonet](https://mesonet.agron.iastate.edu/request/download.phtml) supplies LFPO visibility in Q2, converted from miles to kilometres. Missing visibility contributes no penalty. Outside the archive, use the corresponding month's mean hourly conditions. Effects on walking, bus demand, commuter bicycle cost, passing vehicle speed and road pressure are bounded assumptions.
- [Paris circulation notices](https://opendata.paris.fr/explore/dataset/circulation_evenement/) supply known construction points and start/end times. This snapshot omits expired notices that the city had already removed. Bus detours use proximity to stops and an estimated daily capacity penalty. The [RATP weekend bulletin](https://www.bonjour-ratp.fr/actualites/articles/bulletin-travaux-2-mai/) and [May Day notice](https://www.bonjour-ratp.fr/actualites/articles/iv-travaux-1ermai-2026/) supply selected restrictions. Service loss uses line and approximate catchment, preserving existing reservations. The M3 replacement demand is a proxy on nearby services. This is not a complete historical vehicle or closure archive.

### Bus service on 2 May 2026

After ParisMobility and ParisSeason, run the following from the project root.

```sh
uv run --with shapely python Tools/Maps/paris_bus.py --fetch
uv run --with shapely python Tools/check-paris-bus-data.py
```

The compiler caches the [30 April GTFS](https://transport.data.gouv.fr/resources/80921), IDFM bus lanes, Q1 daily validations and Q2 unassigned validations by operator. Keep the 2026 extracts in Build/inputs/ParisBus because the quarterly endpoints roll over. The check rebuilds the trip patterns and refits after removing all three evaluation dates. The service calendar includes overnight departures from 1 May. Stop offsets are pattern medians. Lane proximity uses three samples on each straight segment and does not establish actual right of way.

Build and launch the paired Lorient command above with out=Build/ParisEvents/LorientBus. Score using the same archived LorientSeason baseline.

```sh
python3 Tools/check-paris-replay.py "$out"
python3 Tools/check-paris-buses.py "$out" Build/ParisEvents/LorientSeason
```

The physical comparison uses daily.csv. The separate reporting model in labels.csv estimates which validations would retain their line ID after the operator change. Agency links 1095/543, 1096/541 and 1094/544 are inferred. Each retention estimate is the geometric mean of named shares on 1 and 3 May across that concession, including routes outside the playable area. No unknown validations are added to a measured line. The reporting model uses hindsight and cannot validate physical ridership. The benchmark includes all 136 previously matched IDs. busloads.csv samples the scheduled fleet on the hour and includes whole routes beyond the street grid.

#### Optional bus observation import

Use complete operator exports in Build/inputs/ParisBus. Normalize local dates to YYYY-MM-DD. Supply provenance in source. Group is the IDFM group ID. Only Saturdays before 2 May 2026 enter the fit.

* apc.csv uses date,source,group,complete,boardings. One daily whole-line total per group with complete=1. Three or more complete Saturdays replace the Saturday factor with the median divided by baseline demand. Do not use ticket validations as passenger counts.
* avl.csv uses date,source,group,direction,trip,x,z,next_x,next_z,departure_s,arrival_s. Match GPS observations to consecutive GTFS stops first. Use their integer coordinates from paris_bus.point, direction 0 or 1, and actual departure and following arrival in seconds from local midnight. At least three observations replace a segment's reference running time. The player still simulates additional traffic and dwell. Raw device traces require operator-specific preprocessing.

Run the bus compiler and data check above with --observations on both commands, then rebuild the player. Without this flag the compiler uses the original inputs. Test the importer with python3 Tools/check-paris-observations.py. Synthetic records never enter the player.
