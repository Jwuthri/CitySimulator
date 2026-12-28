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
