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
