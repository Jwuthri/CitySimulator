# Paris street elevations

The player reads four local files in Assets/StreamingAssets/Regions. No model, account or download is required while playing. ParisStreetVision.idx gives the seed, outer edge, outline signature, wall length, eave, roof, colour, address and byte range. ParisStreetVision.bin stores a length and independent raw DEFLATE stream for each wall. ParisStreetBoundary.json contains walls, fences, gates and roadside trees. ParisStreetSources.tsv identifies source photographs and contributors. See NOTICE.txt for attribution.

## What the game knows

* The original map supplies the streets and footprints. Central 5.city outlines are reconciled with the fitted 5.fit shapes. The exterior inventory uses ParisWorld.bin. The target is street-facing edges with midpoint inside the 20 official districts, with a minimum four-metre width. A building can have many edges and may have several fitted pieces. A municipal building census cannot be inferred from the edge count.
* The inventory preserves the existing bespoke sites and monuments. The separate 16-wall Rue des Beaux-Arts pilot participates in the release. Assignments use visible sides, actual segment lengths and geometry checks, including the result of street fitting.
* Overture, IGN BD TOPO and Apur matches constrain roof shape, eaves, material and construction period where available. Attachments are spatial estimates. BAN address points within a footprint and nearby addresses have separate statuses. Place names come from mapped records. Campus context can disambiguate a hospital or school from a neighbouring residential building.
* The photography inputs are licensed Panoramax shots. The projection uses source coordinates, calibration, pose, lens type and a wall plane. Its error depends on GPS, image registration and how well a flat wall approximates the real building. Trees, vehicles, curved corners, recessed façades and old imagery can mislead the reconstruction.
* A Codex Luna survey reports per-floor geometry and ground openings. A separate reading identifies glass walls, ribbon glazing and shop spans, paint, awnings and public signs. Selected unreadable shop bands get higher-resolution crops from the same camera. Labels marked photo or detail are transcriptions, not a commercial directory. They may be wrong or outdated. Mapped names require an in-footprint point of interest that projects onto or near a real or inferred shop bay. Filters exclude explicit non-ground floors, non-store tags and strong address conflicts. Blanks are allowed. The sign-conflicts report lists potentially ambiguous neighboring names. The gallery flags these when a featured wall is involved.
* The compiler fits the observations to the image and reconciles all edges of a polygon to one roof and common floor heights. A photo-based elevation can have an adjusted floor count. Edges marked inferred get their own mapped envelope and locally sampled bay proportions and details. No address or label is inherited from a donor. An inferred wall can have separately surveyed storefronts or glazing. Upper openings are suppressed where the shop survey observes a blind wall and the geometry would otherwise be borrowed. The shader draws glass reflections from a stylized opposite streetscape and a 6 × 6 grid of sampled panel tints when observed. Tall, unusual or conflicting shapes that cannot be reliably replaced keep the existing renderer.
* The terrain mesh, lighting, sky and vegetation belong to Tidehaven. In the viewer, camera replay checks require the selected target to be generated, a matching position, lens and angles, and a nonblank image. This does not measure similarity to the photograph.

## Release procedure

All commands are run from the repository root. The recorded observations and original inputs are under Build/inputs/StreetVisionParis. The scripts use the LiveAtlas Python environment plus Build/inputs/StreetVision/lib. Source maps, photography edition and imagery hashes must match the survey. Inference tools are separate and have an explicit expiry. These commands reuse completed records only.

```bash
S=Tools/Maps/StreetVision
"$S/paris_stage.sh" my-result stage
"$S/paris_stage.sh" my-result publish
"$S/paris_preview.sh" Build/StreetVisionParis/my-result arr14-street arr16-street arr17-street
```

Use a fresh result name. The stage retains direct observations, exclusions, constraints, validation findings, a searchable SQLite inventory, a compressed package and a SHA-256 manifest. It reuses the 40 frozen reference views from Build/StreetVisionParis/ground. For a new comparison cohort, paris_qa.py can produce poses with route --both instead. Keep the reference image bytes and poses identical across tests. The install step checks the package, uses Tools/mac.sh build and verifies the single signed player. Capture uses Tools/mac.sh play twice with the street survey disabled and enabled. Avoid active interactive or benchmark sessions. Inspect checks.json and frames.json together with the actual images.

```bash
python3 Tools/Maps/StreetVision/paris_lookup.py Build/StreetVisionParis/my-result --address "109 boulevard de Port-Royal"
python3 Tools/Maps/StreetVision/paris_lookup.py Build/StreetVisionParis/my-result --search "Pressing"
python3 Tools/Maps/StreetVision/paris_lookup.py Build/StreetVisionParis/my-result --near 48.83836 2.34070 --radius 40
```

The main route reuses both original poses in each arrondissement. The storefront sample adds two views per district from different panoramas, selected by a fixed hash from photo-based walls with a sign at least 2.5 metres wide, adequate visibility from the camera and a usable viewing distance. It tests visible shop renditions and cannot estimate how many stores were missed. The comparison gallery links to the two sets. An exact surface fit is not implied by a successful replay.

The local publish step installs the four verified data files, updates the Mac app with Tools/mac.sh and performs the paired camera replay under the shared build gate. It does not upload anything. Open compare.html for the same-angle views or finder.html to search across all indexed walls. The finder uses an embedded compressed copy of the local database and the sign conflict report. The replay checks include the frozen photo hashes and both sets of game image hashes.

The before and after frame times use 120 real intervals per stationary oblique street view, after warmup, with rendering uncapped and simulation paused. Streaming, active gameplay, moving traffic and other applications change the result. The runtime decodes nearby buildings only, caches up to 2,048 building groups and reduces fine relief farther down the street. The explicit package check parses every wall for QA only.
