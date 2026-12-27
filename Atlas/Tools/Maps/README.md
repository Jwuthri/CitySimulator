# Offline region importer

The Mac player contains the compiled data. These steps are for rebuilding the extracts. Run them from the Atlas project root with Python 3.12.

```sh
python3 -m venv Build/py
Build/py/bin/python -m pip install -r Tools/Maps/requirements.txt
Build/py/bin/python Tools/Maps/regions.py
Build/py/bin/python Tools/Maps/compile.py
Build/py/bin/python Tools/Maps/check_uses.py
```

The downloader reads the current OpenFreeMap planet manifest once. Keep the input cache with its manifest to reuse one release. A new release may change building counts, road connectivity and save compatibility. The original release identifier and extracted counts are in [regions.json](../../Assets/StreamingAssets/Regions/regions.json). Use a fresh cache for a different release.

## Data

Each region is a local projection of a square centered on the coordinates in the manifest. At zoom 14, the program uses the cosine of the center latitude to convert Web Mercator tile coordinates into approximate ground meters. Positive X is east and positive Z is north. Coordinates are local and have no terrain elevation. Building parts and tile-edge fragments can produce multiple building records. Roads and lots are projected onto a 512 × 512 grid for the simulation. The individual polygons and road centerlines are rendered separately from that grid.

The program reads building, transportation, transportation_name, landcover, water, landuse and poi layers, selects surface features, clips off the vector tile buffer, preserves courtyards, simplifies shapes and triangulates roofs. It trims grass around water polygons with a four-metre margin so that lawns cannot conceal ornamental basins. It generates a signed shoreline field at four samples per lot. Occupancy, service provision, jobs and budgets are deterministic simulated values. The initial passenger lines are generated from the simulation. The railway layer also contains mapped tracks that are scenery.

## Building uses

[uses.py](uses.py) projects the cached points and land-use polygons into the same coordinates as the building outlines. It assigns a point to the smallest covering footprint, excluding holes. Clipped fragments and wings share the same classification. Specific campus boundaries take precedence over a tenant such as a café. Broader district zoning, building height and floor area help interpret other points. Unclassified properties receive an estimate. The source does not provide authoritative building-use, occupancy, tenure or income data. The manifest counts assignments by evidence for each group or standalone building. No business directory or personal details are shipped.

The strongest use on each simulation tile determines its activity. The score incorporates floor area, height and mapping evidence. Demolishing one address updates the primary use from the surviving structures. The importer distributes a fixed game population budget among homes using their size and game capacity. A mixed-use property contributes housing. This version models one principal use per lot.

## Reading a database

Read the little-endian stream in [RealRegion.cs](../../Assets/Scripts/RealRegion.cs). The 36-byte header contains the THA1 signature, region ID and seven floats for center latitude, longitude, opening X and Z, angle, tilt and distance. A 2048-square signed-distance field stored as bytes with offset 128 precedes five 512-square byte arrays for water, lot kind, level, design and initial residents. Next are 32-bit building owner indices and float pairs for snapped road positions, one per lot.

The address section starts with a 32-bit count. Each entry has a signed 32-bit lot index, a byte string length and that many UTF-8 bytes. A 32-bit record count precedes the geometry. Each record header uses Python struct format `<Bii3fHHi`. The fields are feature type, anchor cell, stable style seed, height, base, width, number of points, ring count and triangle index count. The body contains 32-bit float XZ pairs, then 16-bit ring starts and 16-bit triangle indices. Type values 1 to 5 denote building, street, planting, railway and footpath. Triangles use local zero-based point indices.

The base field of a street record stores the signed one-way direction relative to point order. Zero means two-way or unspecified. An optional BLD1 section follows the last feature. A little-endian 32-bit count gives the number of multipart buildings. Each group contains a 32-bit part count followed by that many zero-based 32-bit indices in building record order. The importer joins clipped edges of matching height and base, and parts covered by the same hidden building outline. Coincident lot ownership by itself never joins buildings. Older readers that stop after the geometry can still read the map.

After BLD1, USE1 contains a 32-bit building count and six unsigned bytes per building in ordinal order. They represent Kind, Catalog design, evidence, display subtype, lot priority and simulation level. Evidence values are 1 for estimates, 2 for land use, 3 for places inside the outline and 4 for custom landmarks. [BuildingUses.cs](../../Assets/Scripts/BuildingUses.cs) reads these fields. Older databases without the use table fall back to the original lot type.

Map data © OpenStreetMap contributors, from OpenFreeMap and © OpenMapTiles. Adapted databases are available under the [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/). See [map credits](../../Assets/StreamingAssets/Regions/NOTICE.txt).
