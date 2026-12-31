# City vegetation

The main Fusion game draws textured trees, shrubs, hedges and lawns across Port Azure and the other generated cities. A block is eight lots wide. Its planting shares one mesh and one material. Camera distance controls which mesh the game builds. Hysteresis keeps the camera from repeatedly switching detail near a boundary.

| Plant | Close | Medium | Distant |
| --- | ---: | ---: | ---: |
| Tree | about 750 triangles | 114 | 12 |
| Shrub | 10 triangles | 6 | 4 |
| Grass tuft | 10 triangles | 4 | 0 |

Lawns use two triangles per rectangle. Open grass uses the existing terrain. No planting data is added to save files.

## Imported maps

The seven real cities use the same branch, bark, hedge and lawn textures. Each map district has an optional planting mesh. The renderer swaps and evicts it alongside the streets and buildings, counting both meshes against the same cache budget. Near districts use detailed trees in High mode. Midrange districts use lightweight textured trees. Distant skyline silhouettes stay simple. Dubai and Barcelona retain their palm shapes with textured trunks and cutout fronds. The Eiffel Tower and Westminster gardens share the same planting material.

Run `Tools/mac.sh maps` after building to check the seven cities. The test zooms in after each aerial pass, checks that textured plant batches exist and writes `AtlasPlants5.png` through `AtlasPlants11.png` next to the player. Launch with `-atlasQA -originalPlants` to capture the old version at the same positions. Copy the first screenshots before running the second pass.

## Compare in the Mac player

Build with `Tools/mac.sh build`. Run `Tools/plant-benchmark.sh` from the project root or pass a path to a built Tidehaven.app as its first argument. The optional second argument selects the output folder. The default report is `Build/PlantComparison/Compare.html`. The script uses Python 3 and launches four fresh games in original, textured, textured, original order. The game uses temporary storage for this test.

Each run uses the same starter city at 1×. The normal street pacing, walking, parking and transit updates stay active. The sun stays fixed for comparison. Each camera settles for 90 frames before capture and 45 more before a timed sweep of 360 frames. The sixth sweep enables fast days to test daily updates. Frame time includes the running simulation. Loading, file writes and screenshot capture are excluded. Real elapsed time drives the city, so traffic positions and the number of daily updates can vary.

Launch with `-originalPlants` for the previous vegetation. Normal play uses the textured version with the usual FPS limit.

## Texture sources

These textures are from [Poly Haven](https://polyhaven.com/license) under CC0. The tree and hedge geometry is generated in the game.

- [Island Tree 01](https://polyhaven.com/a/island_tree_01) supplies leaf color and opacity for the baked branch in ParkBranch.png.
- [Jolcham Oak Bark 01](https://polyhaven.com/a/jolcham_oak_bark_01) supplies ParkBark.png.
- [Shrub 04](https://polyhaven.com/a/shrub_04) supplies the leaves baked into GardenHedge.png.
- [Grass Ground](https://polyhaven.com/a/grass_ground) supplies GardenGrass.jpg and MeadowSlope.jpg.
- [Asphalt 04](https://polyhaven.com/a/asphalt_04) supplies AggregateSlope.jpg.
- [Concrete Pavement 02](https://polyhaven.com/a/concrete_pavement_02) supplies PaverSlope.jpg.

## Ground and daylight

The three slope textures are Poly Haven's 1K OpenGL normal maps, imported as linear data with mipmaps. Ground.cginc uses the same projection as each color map, including the rotated asphalt grain. Detail fades between 15 and 60 metres from the camera and switches off in the faster graphics mode. A coarse sample of the lawn breaks up the repeating fine texture across lots. Tree branches use their existing vertex colors for inner shade. Geometry budgets, mesh switching distances and shadow atlas sizes stay unchanged.

The finish pass uses four opposed depth pairs at rest and three while panning above street level. The daytime curve skips planning and transit colors. Compare the street and garden with `Tools/mac.sh plants` and check the three sky conditions with `Tools/mac.sh skyline`. For a full-resolution moving camera test use `-batchmode -havenDense -havenRender -havenPan` on the Mac player.

## Port Azure measurements

Apple M5 Pro, 1600 × 960, Metal, 4× MSAA, VSync off, uncapped. Four fresh Fusion player launches included street traffic and transit. Each entry pools 720 frames per version. Normal gameplay retains its 90 FPS cap.

| Camera | Original FPS | Textured FPS | Original p95 ms | Textured p95 ms |
| --- | ---: | ---: | ---: | ---: |
| Street | 132.3 | 142.4 | 9.83 | 8.75 |
| Garden | 239.1 | 225.6 | 5.18 | 5.47 |
| Block | 202.2 | 186.0 | 5.91 | 6.75 |
| District | 189.7 | 195.1 | 6.25 | 6.06 |
| City | 298.5 | 294.8 | 6.67 | 6.02 |

Across the five views at 1×, the pooled frame rate was 197.6 FPS before and 197.2 FPS after. The difference is smaller than the variation between runs. The block view had the largest slowdown, about 8%. At the city viewpoint the static block meshes went from 3,698,788 triangles to 2,411,952, excluding the terrain and moving objects.

The separate fast-days run averaged 209.3 FPS before and 272.2 FPS after. The original runs crossed three midnights in total and the textured runs crossed two. Those samples include different numbers of daily updates and cannot establish a speedup. These results cover the starter city only.


## Eastbank with 100,000 residents

Run `Tools/plant-benchmark.sh --eastbank` after building the player. The optional app and output paths follow the flag. The default report is `Build/EastbankComparison/Compare.html`. Each run checks for 100,000 residents and active bus and metro ridership. Five normal-speed views cover downtown, the riverside park and the full city. The last sweep enables fast days, so population may change.

In the earlier test on revision 6757c69, the five normal-speed sweeps on Apple M5 Pro averaged 114.0 FPS with original vegetation and 112.6 FPS with textured vegetation. At street level the result was 62.4 to 55.9 FPS. The city overview went from 196.7 to 210.9 FPS. These measurements predate the latest traffic and staffing changes.
