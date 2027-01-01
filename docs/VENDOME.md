# Place Vendôme

## Eastern block

The Paris map uses the original building polygons between Rue de la Paix, Rue Danielle Casanova, the Marché Saint-Honoré side, Rue Saint-Honoré and Place Vendôme. The short returns on Impasse Gomboust are included.

[Vendome.cs](../Assets/Scripts/Mapped/Vendome.cs) matches 47 parts of the bundled 5.city survey by feature seed, vertex count and first point. The 63 elevations cover 268 bays. A bay is a repeated vertical division of a façade. One building can have several elevations, or none for an internal wing. Shop names and their placement are approximate. The lettering uses the game's existing alphabet. Photo Studio overrides keep priority.

The dimensions are architectural estimates. The footprint comes from the existing Paris map. The masonry, rhythm of the windows, lanterns and glazing are modelled using [Panoramax street references](https://api.panoramax.xyz/api/collections/dd8a28ba-5719-4737-a190-ed5267f1379f/items/32c1bee9-a748-418f-a9f8-b5f30457f3db) and the game's local business labels. See [credits](../Assets/StreamingAssets/Regions/NOTICE.txt). No LiDAR or photogrammetric mesh was used. Roof backs, courtyards, reliefs, hidden storefronts and display contents are simplified. The model is intended for exterior views.

The district fitter in [BlockFit.cs](../Assets/Scripts/Mapped/BlockFit.cs) leaves matched Vendôme rings intact. Their vertex order is part of the façade mapping. The original cells, selection groups and land uses remain in place. Picking bounds include chimney pots. The district renderer emits detailed, intermediate and distant versions. At distance it retains the roof silhouette and omits individual shop fittings. If the Paris map is recompiled, check the matches and update the edge indices from the new clockwise outer rings. Do not blindly assign an old frontage to a new footprint.

## Reproduce the eastern block comparison

From the project root, run the following with the shared Mac build available. Both runs load the ordinary Paris map, pause the clock, hide the interface and use the same camera sequence. The baseline flag takes effect only in this diagnostic.

```sh
./Tools/mac.sh build
out="$PWD/Build/Vendome"
mkdir -p "$out"
./Tools/mac.sh play --no-build --foreground -atlasQA -vendomeQA -vendomeBefore -screen-fullscreen 0 -screen-width 1800 -screen-height 1080 -logFile "$out/before.log"
./Tools/mac.sh play --no-build --foreground -atlasQA -vendomeQA -screen-fullscreen 0 -screen-width 1800 -screen-height 1080 -logFile "$out/after.log"
```

Check both logs for `Vendome walk finished`. [VendomeFlight.cs](../Assets/Scripts/Mapped/VendomeFlight.cs) reports the site and façade counts, triangle counts for all three detail levels and camera poses. The probe checks height and picking bounds before capturing the reconstructed block.

## Photographic survey of the remaining façades

[The extractor](../Tools/Maps/Vendome/extract.py) uses [five panoramas](../Tools/Maps/Vendome/survey.json) by nitot from 15 September 2023 on [Panoramax](https://api.panoramax.xyz/api/collections/da1fc442-983f-44b4-99ad-1a3679240fa0), under the [Open Licence 2.0](https://ia.numerique.gouv.fr/licence-ouverte-open-licence/). It adds 12 mapped parts and 16 elevations to the eastern block. The survey covers the square-facing frontages and short returns into Rue de Castiglione and Rue de la Paix. It does not model the blocks behind these streets in detail.

| Wall plane | Window counts per photo | Selected |
|---|---|---|
| Rue de Castiglione | 9, 9, 9 | 9 |
| South | 9, 9 | 9 |
| Southwest pavilion | 5, 4, 5 | 5 |
| West | 27, 27, 28, 24, 27 | 27 |
| Northwest pavilion | 5, 5 | 5 |
| North | 9, 9 | 9 |
| Rue de la Paix near the square | 5, 4 | 5 |
| Rue de la Paix continuation | 3, 4 | 4 |

The pilot is semi-automatic. The street planes, parcel bindings, panorama choices, reference marks, camera targets, pediment styles and some ground-floor details are assigned by hand. A robust least-squares fit estimates camera origin, rotation and eave height using marked corners and pavement contacts. It uses weak priors on location, camera height and eave height. The median eave across photos is 18.18 m. That precision describes the generated value only. Distance, roof shape, stonework and ornament are estimates.

The extractor projects each wall onto the panorama at 20 samples per metre. It finds repeated dark openings across the two upper storeys using local contrast, peak prominence and width at half prominence. The most frequent count wins. Ties favour a pitch close to four metres. It combines agreeing views by medians, limits drift at parcel edges and uses colour samples to suggest blue gates and white awnings. The renderer adds architectural details from the existing Paris style. Survey corrections in the emitter address obstructions and false colour matches. A new square needs new control points, a check of the window height and pitch ranges and review of the semantic assignments.

[VendomeSurvey.cs](../Assets/Scripts/Mapped/VendomeSurvey.cs) contains the resulting dimensions and cameras. The player performs no network requests or inference for this reconstruction. The first extraction downloads the five files into Build/inputs/Vendome and checks their hashes. Later runs work offline. Use Python with [the map dependencies](../Tools/Maps/requirements.txt) from the repository root.

```sh
python3 Tools/Maps/Vendome/extract.py
./Tools/mac.sh build
out="$PWD/Build/Vendome/Survey"
./Tools/mac.sh play --no-build --foreground -atlasQA -vendomeQA -vendomeSurvey -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$out/player.log"
python3 Tools/Maps/Vendome/verify.py
open "$out/compare.html"
```

Use **Show detections** to inspect the raw window detections for each source view. These include outliers from individual photos. Use **Zoom both** to inspect corresponding areas or **Drag to compare** to move the divider.

The player uses morning light to make the upper storeys easier to read. The Paris street generator leaves the paved square and the two short approaches clear of its generic tree rows and parasols. The comparison uses rectilinear perspectives from the original panoramas and in-game renders with identical nominal intrinsics and poses. The verifier checks logged player poses, field of view, coverage, image dimensions, duplicate frames and level of detail ordering. The angular residual in measurements.json is computed on the same points used in fitting. A separate physical accuracy survey would require independent checkpoints.
