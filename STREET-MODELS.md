# Street models

Mint Modeler generated these assets. Mint distributes these textured glTF models under CC0. Each link points to the corresponding model and license. The models are static source meshes. CitySim builds the rigs, animation, vehicle parts, lighting and levels of detail.

The project includes converted geometry and texture maps. To regenerate them, download the GLBs using their listed names and run `python3 Tools/street-models.py PATH_TO_GLBS`. Dimensions are in metres, in width, height, length order. A single number scales the entire figure to that height.

| ID | Mint source | Dimensions |
| --- | --- | --- |
| 0 | [blue-hatchback-car](https://mint.gg/free-3d-models/blue-hatchback-car) | 1.83 1.47 3.86 |
| 1 | [red-sports-car](https://mint.gg/free-3d-models/red-sports-car) | 1.94 1.27 4.39 |
| 2 | [gray-station-wagon](https://mint.gg/free-3d-models/gray-station-wagon) | 1.88 1.48 4.40 |
| 3 | [black-crossover-suv](https://mint.gg/free-3d-models/black-crossover-suv) | 1.95 1.70 4.43 |
| 4 | [yellow-taxi-cab](https://mint.gg/free-3d-models/yellow-taxi-cab) | 1.86 1.57 4.25 |
| 5 | [realistic-modern-car](https://mint.gg/free-3d-models/realistic-modern-car) | 1.91 1.45 4.48 |
| 6 | [white-box-truck](https://mint.gg/free-3d-models/white-box-truck) | 2.12 2.65 5.32 |
| 7 | [white-delivery-van](https://mint.gg/free-3d-models/white-delivery-van) | 2.05 2.22 5.32 |
| 8 | [man-in-denim-jacket](https://mint.gg/free-3d-models/man-in-denim-jacket) | 1.79 |
| 9 | [woman-in-blazer-and-jeans](https://mint.gg/free-3d-models/woman-in-blazer-and-jeans) | 1.71 |
| 10 | [woman-in-sweater](https://mint.gg/free-3d-models/woman-in-sweater) | 1.66 |
| 11 | [man-in-business-suit](https://mint.gg/free-3d-models/man-in-business-suit) | 1.83 |
| 12 | [man-in-gym-clothes](https://mint.gg/free-3d-models/man-in-gym-clothes) | 1.78 |
| 13 | [filipino-woman-in-casual-clothes](https://mint.gg/free-3d-models/filipino-woman-in-casual-clothes) | 1.70 |
| 14 | [teenage-boy-character](https://mint.gg/free-3d-models/teenage-boy-character) | 1.39 |
| 15 | [elderly-black-man](https://mint.gg/free-3d-models/elderly-black-man) | 1.68 |
| 16 | [brick-bungalow-house](https://mint.gg/free-3d-models/brick-bungalow-house) | 9.5 5.2 8.8 |
| 17 | [modern-bungalow-house](https://mint.gg/free-3d-models/modern-bungalow-house) | 10.5 4.4 10 |
| 18 | [white-suburban-house](https://mint.gg/free-3d-models/white-suburban-house) | 10.8 8.2 8.1 |
| 19 | [red-brick-house](https://mint.gg/free-3d-models/red-brick-house) | 8.7 8.4 8.6 |
| 20 | [gray-suburban-house](https://mint.gg/free-3d-models/gray-suburban-house) | 10.4 8.2 9.3 |
| 21 | [realistic-house](https://mint.gg/free-3d-models/realistic-house) | 9.1 8.5 8.1 |
| 22 | [small-apartment-building](https://mint.gg/free-3d-models/small-apartment-building) | 11 11.7 10.7 |
| 23 | [brick-apartment-building](https://mint.gg/free-3d-models/brick-apartment-building) | 12.6 16 10.7 |
| 24 | [modern-apartment-building](https://mint.gg/free-3d-models/modern-apartment-building) | 12 17 10.9 |
| 25 | [mid-rise-office-building](https://mint.gg/free-3d-models/mid-rise-office-building) | 13 20.4 12.4 |
| 26 | [glass-office-building](https://mint.gg/free-3d-models/glass-office-building) | 12.2 24 11.7 |
| 27 | [bookstore-storefront](https://mint.gg/free-3d-models/bookstore-storefront) | 8.7 11.1 8.8 |
| 28 | [supermarket-building](https://mint.gg/free-3d-models/supermarket-building) | 13.6 5 9.4 |
| 29 | [ranch-style-house](https://mint.gg/free-3d-models/ranch-style-house) | 10.4 4.2 8.6 |
| 30 | [cottage-house](https://mint.gg/free-3d-models/cottage-house) | 8.7 7.8 8.1 |
| 31 | [modern-coffee-shop](https://mint.gg/free-3d-models/modern-coffee-shop) | 10.7 4.55 8.3 |
| 32 | [corner-grocery-store](https://mint.gg/free-3d-models/corner-grocery-store) | 8.5 8.6 9.3 |
| 33 | [department-store](https://mint.gg/free-3d-models/department-store) | 12.7 16.2 11.2 |
| 34 | [fast-food-restaurant](https://mint.gg/free-3d-models/fast-food-restaurant) | 11.8 6.1 9.3 |
| 35 | [apartment-tower-block](https://mint.gg/free-3d-models/apartment-tower-block) | 13 39 11.5 |
| 36 | [modern-office-skyscraper](https://mint.gg/free-3d-models/modern-office-skyscraper) | 13.2 62 12 |

## Scope and verification

The high-detail street view uses the imported figures for walking and standing residents and the imported vehicles for traffic and parking. Both vehicle meshes carry rigid fittings baked by the importer. Eight distinct silhouettes continue into the distant traffic renderer. The street kit builds generic homes, businesses, schools and clinics from procedural geometry. The textured house and shop meshes remain available to the classic renderer. The [City Collection](docs/CITY-COLLECTION.md) describes model selection, regional exceptions and verification.

## Street motion

The source GLBs are static. The citymesh importer fits a 21-joint body rig to each figure and splits welded garment seams. The pelvis, spine, shoulders, arms, hands, neck, head, legs, feet and toes use a custom skeletal animation system. It does not require a Unity Animator on each resident. ResidentRig.cs solves the knees from hip and ankle positions, counter-rotates the torso and articulates the feet. The authored walk is procedural. Hand and foot placements are approximate, particularly for figures originally posed with crossed legs, loose clothing or hands in pockets.

Each rig bakes a 48-sample cycle into a 64 × 48 half-float joint palette shared by both mesh levels. The last texel in each row tracks the hand for carried items. The route advances the cycle once per 1.25 metres scaled by the resident's stride. The motion data is shared between color and shadow passes. Standing and distant street proxies, specialized indoor scenes and the platform cutaway retain their separate poses.

CarParts.cs separates wheel faces from the body at import. Near vehicles use the original wheels rotating about measured axles. Tinted windows blend over simplified seats and dashboard panels. Glass is drawn last within the car mesh, so overlapping vehicles can show sorting artifacts. The skyline reflection is approximate. The detailed traffic models use running, brake and headlight emission. At dusk and night, up to 128 nearby vehicles share an additive batch for road illumination. These beams are flat projections without dynamic shadows. Parked cars keep their lights off. Moving cars use the detailed mesh within approximately 48 metres. Walkers use the detailed mesh within approximately 32 metres. Beyond those distances the lighter car mesh drops the cabin and rotating wheels, and the lighter pedestrian mesh uses the same skeleton. Cars keep the reduced mesh of the same textured model at longer distances, including in the indirect renderer. Pedestrians switch to simple proxies beyond roughly 94 metres. The indirect renderer staggers detail changes slightly per actor. Model selection uses the same lot seed and rotation for drawing and picking.

Run Unity in batch mode with `-executeMethod StreetMotionChecks.Verify` to check both mesh levels, joint transforms, ankle travel, wheel groups and light masks. Run the built player with `-batchmode -havenDense -havenRender -havenStreetLoad` for a full-resolution rush-hour check. Add `-cpuActors` to exercise the fallback path.

After building on macOS, run the following from the project root to load both mesh levels and textures, capture in-game views and check residential picking. This uses a GPU render texture and requires graphics support.

```sh
cd Build/Fusion-Master
./Tidehaven.app/Contents/MacOS/Tidehaven -batchmode -havenQA -streetModels -logFile "$PWD/street-models.log"
```

The capture writes Walker.png, Driver.png and Residence.png alongside the app. Look for `Street models finished` in the log.
