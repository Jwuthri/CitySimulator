# Street materials across all cities

The detailed building, lobby and road materials follow the camera in all generated cities, scenarios, empty landscapes and imported maps. Far blocks use the standard material and switch back on approach, including when the game reuses a cached mesh. No save data changes.

One shared variant of the district material uses world coordinates to apply textures to existing faces. It selects the flat road, paint, curb and sidewalk colors used by Streets and Curves. Warm plaster variants get brick, and pale vertical surfaces get concrete. Geo.Finish resolves the palette into material IDs when a detailed block is built. The four pilot chunks encode these tags in the existing color stream. Alpha values 2 through 7 identify flat materials. Values 8 through 11 identify pane corners, with style, night lighting and gradient intensity in RGB. The distant mesh skips the close-up materials. If the procedural palette changes, check the color matches in Geo.Finish.

The vertex shader reconstructs window and lobby coordinates from these corner tags. District.shader draws frames, blinds, curtains and a view-dependent interior effect on the existing quads. Fine details fade as the pane approaches a few pixels wide. Each detailed apartment entry adds six quads for wood panels, the intercom and the canopy strip. No new submeshes or light sources are needed.

## Imported cities

The seven real maps use the same five texture assets and the functions in `UrbanSurfaces.cginc`. Their close districts use the detailed AtlasGeometry material. The renderer retains the local wall palettes, bay spacing, roofs, rail tracks, landmark models and painted lane markings. Atlas tags 22, 24 and 25 identify paving, entrance glass and timber panels. Midrange and distant geometry use the standard map shader. The mapped detail setting selects the nearest districts in High mode.

## Compare the riverside pilot with citywide coverage

Build the Mac player with `Tools/mac.sh build`, then run `bash Tools/plant-benchmark.sh --city-surfaces`. Optional arguments after the flag select the app and output directory. Open `Build/EastbankCity/Comparison/Compare.html` for the default report.

Each run starts a fresh 100,000-resident Eastbank simulation. Runs one and four use `-pilotSurfaces` to limit the new material to the four original 128 m chunks, lots (96, 72) through (111, 87). Runs two and three use citywide coverage. The Lobby, West and East views show streets outside the original neighborhood. The first ten sweeps use 1× speed. FastDays measures accelerated calendar updates separately. Each screenshot precedes its timed camera sweep, so moving traffic can differ.

For a comparison against the original untextured city, use `--surfaces`. That test uses the seven original views and FastDays. The player flag `-originalSurfaces` turns off detailed materials without changing vegetation.

## Source maps

All five maps are unmodified 1K diffuse JPEGs from [Poly Haven](https://polyhaven.com/license) under CC0. Unity generates compressed mipmaps on import.

- [Asphalt 02](https://polyhaven.com/a/asphalt_02) supplies the worn surface.
- [Asphalt 04](https://polyhaven.com/a/asphalt_04) varies the grain, wear and painted markings.
- [Concrete Pavement 02](https://polyhaven.com/a/concrete_pavement_02) covers sidewalks and paved lot aprons.
- [Concrete Wall 004](https://polyhaven.com/a/concrete_wall_004) covers pale walls and curb tops.
- [Red Brick 03](https://polyhaven.com/a/red_brick_03) covers selected warm façades.

Mapped cities also use `fabric.jpg`, a sheet of four more Poly Haven CC0 scans packed by `Tools/fabric-sheet.py`. It evens out large stains and stores each scan around mid grey, so walls and roofs keep their own colors.

- [Sandstone Blocks 08](https://polyhaven.com/a/sandstone_blocks_08) covers cut stone walls.
- [Painted Plaster Wall](https://polyhaven.com/a/painted_plaster_wall) covers plaster walls.
- [Roof Slates 03](https://polyhaven.com/a/roof_slates_03) covers slate roofs.
- [Clay Roof Tiles 03](https://polyhaven.com/a/clay_roof_tiles_03) covers clay roofs.

Zinc roofs are drawn in `AtlasGeometry.shader`. Where a building has no surveyed material, `MappedArt.cs` chooses one from its city, height and seed.
