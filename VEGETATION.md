# City vegetation

The main Fusion game draws textured trees, shrubs, hedges and lawns across Port Azure and the other generated cities. A block is eight lots wide. Its planting shares one mesh and one material. Camera distance controls which mesh the game builds. Hysteresis keeps the camera from repeatedly switching detail near a boundary.

| Plant | Close | Medium | Distant |
| --- | ---: | ---: | ---: |
| Tree | 460 triangles | 114 | 12 |
| Shrub | 10 triangles | 6 | 4 |
| Grass tuft | 10 triangles | 4 | 0 |

Lawns use two triangles per rectangle. Open grass uses the existing terrain. The hand-authored features on imported real maps keep their separate renderer. No planting data is added to save files.

## Compare in the Mac player

Build with `Tools/mac.sh build`. Run `Tools/plant-benchmark.sh` from the project root or pass a path to a built Tidehaven.app as its first argument. The optional second argument selects the output folder. The default report is `Build/PlantComparison/Compare.html`. The script uses Python 3 and launches four fresh games in original, textured, textured, original order. The game uses temporary storage for this test.

Each run uses the same starter city at 1×. The normal street pacing, walking, parking and transit updates stay active. The sun stays fixed for comparison. Each camera settles for 90 frames before capture and 45 more before a timed sweep of 360 frames. The sixth sweep enables fast days to test daily updates. Frame time includes the running simulation. Loading, file writes and screenshot capture are excluded. Real elapsed time drives the city, so traffic positions and the number of daily updates can vary.

Launch with `-originalPlants` for the previous vegetation. Normal play uses the textured version with the usual FPS limit.

## Texture sources

These textures are from [Poly Haven](https://polyhaven.com/license) under CC0. The tree and hedge geometry is generated in the game.

- [Island Tree 01](https://polyhaven.com/a/island_tree_01) supplies leaf color and opacity for the baked branch in ParkBranch.png.
- [Jolcham Oak Bark 01](https://polyhaven.com/a/jolcham_oak_bark_01) supplies ParkBark.png.
- [Shrub 04](https://polyhaven.com/a/shrub_04) supplies the leaves baked into GardenHedge.png.
- [Grass Ground](https://polyhaven.com/a/grass_ground) supplies GardenGrass.jpg.
