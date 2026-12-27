# Eastbank riverside material pilot

Choose Eastbank in the city menu. Follow the avenue west from the metro stop beside the riverside park. The pilot covers four 128 m chunks around that intersection, from lot (96, 72) through (111, 87). Buildings spanning multiple lots follow the chunk containing their root lot. Other neighborhoods and cities retain their existing materials. No save data changes.

One shared variant of the district material uses world coordinates to apply textures to existing faces. It selects the flat road, paint, curb and sidewalk colors used by Streets and Curves. Warm plaster variants get brick, and pale vertical surfaces get concrete. Geo.Finish resolves the palette into material IDs when a detailed block is built. The four pilot chunks encode these tags in the existing color stream. Alpha values 2 through 7 identify flat materials. Values 8 through 11 identify pane corners, with style, night lighting and gradient intensity in RGB. The distant mesh skips the close-up materials. If the procedural palette changes, check the color matches in Geo.Finish.

The vertex shader reconstructs window and lobby coordinates from these corner tags. District.shader draws frames, blinds, curtains and a view-dependent interior effect on the existing quads. Fine details fade as the pane approaches a few pixels wide. Each detailed apartment entry adds six quads for wood panels, the intercom and the canopy strip. No new submeshes or light sources are needed.

## Compare with the original untextured neighborhood

Build the Mac player with `Tools/mac.sh build`, then run `bash Tools/plant-benchmark.sh --surfaces`. Pass a custom app path and output directory after the flag if needed. Open `Build/Surfaces/Eastbank/Compare.html` for the default report.

Each pass starts a fresh Eastbank simulation at 100,000 residents. The four passes use original, textured, textured and original surfaces. The player flag `-originalSurfaces` selects the original material without changing vegetation. The first seven views run at 1×. FastDays measures accelerated calendar updates separately. Each screenshot precedes its timed camera sweep, so moving vehicles and pedestrians can differ.

## Source maps

All five maps are unmodified 1K diffuse JPEGs from [Poly Haven](https://polyhaven.com/license) under CC0. Unity generates compressed mipmaps on import.

- [Asphalt 02](https://polyhaven.com/a/asphalt_02) supplies the worn surface.
- [Asphalt 04](https://polyhaven.com/a/asphalt_04) varies the grain, wear and painted markings.
- [Concrete Pavement 02](https://polyhaven.com/a/concrete_pavement_02) covers sidewalks and paved lot aprons.
- [Concrete Wall 004](https://polyhaven.com/a/concrete_wall_004) covers pale walls and curb tops.
- [Red Brick 03](https://polyhaven.com/a/red_brick_03) covers selected warm façades.
