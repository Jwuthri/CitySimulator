# Offline region importer

The Mac player contains the compiled data. These steps are for rebuilding the extracts. Run them from the Atlas project root with Python 3.12.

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

Run `python3 Tools/Maps/paris_ridership.py` after building the rail network and station profiles. The importer uses the paired Q2 2026 IDFM exports `daily.json` and `hourly.json` from `Build/inputs/ParisHistory`, the calendar in `ParisFootfall.json`, and `Build/ParisImport/calls-20270108.json`. Keep these snapshots together. When updating the edition, change the period checks and the dated GTFS filename in the importer. The packaged file is tied to the hub indices and route order in the corresponding regional and central databases.

The importer joins GTFS parent stops to the IDFM station cluster ID. Mean daily counts are scaled by normalized hourly shares for each of the five day types. Missing day categories use the companion school period or weekday. Every hourly entry with eligible service is divided among that hub's departures, including all lines at an interchange. Unmatched origins produce no new entries. Trains can still carry through riders. This omits unobserved transfers and cannot recover actual destinations.

The model assumes a mean ride of seven stops by Métro and five by regional rail with reference capacities of 700 and 1,500 respectively. It averages the resulting load and boarding fractions per directed link and hour. The game scales them to its own vehicles. One-way track on the simplified return path uses the nearest directed link on that line. This affects Javel – André Citroën to Mirabeau on M10. M18 has no measured line-level history in this snapshot. Only shared Massy entries can contribute to its synthetic service. Separate TER trains have no IDFM allocation.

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

Run `Build/inputs/ParisUpdater/env/bin/python -B Tools/check-live-district.py` after building the Mac player to test all seven seed sets offline. For a visual pass launch `./Tools/mac.sh play --no-build --foreground -liveParisQA -streetLifeQA -liveMapTest 5` and repeat for IDs 6 through 11.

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
