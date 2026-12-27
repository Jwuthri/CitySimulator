# Street models

Mint Modeler generated these assets. Mint distributes these textured glTF models under CC0. Each link points to the corresponding model and license. The models are static source meshes. CitySim supplies walk deformation, lighting and level of detail.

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

The high-detail street view uses the imported figures for walking and standing residents, imported vehicles for traffic and parking, and textured exteriors on ordinary single-lot homes and businesses. Custom wings, mixed-use buildings, public facilities, mapped footprints, distant districts and specialized interior scenes retain their existing geometry. The models do not change simulation data.

The source GLBs have no skeleton or separate wheel meshes. Walking poses use the game's stride phase in the vertex shader for both visible and shadow passes. The window reflections approximate a street skyline. Model selection uses the same lot seed and rotation for drawing and picking.

After building on macOS, run the following from the project root to load both mesh levels and textures, capture in-game views and check residential picking. This uses a GPU render texture and requires graphics support.

```sh
cd Build/Fusion-Master
./Tidehaven.app/Contents/MacOS/Tidehaven -batchmode -havenQA -streetModels -logFile "$PWD/street-models.log"
```

The capture writes Walker.png, Driver.png and Residence.png alongside the app. Look for `Street models finished` in the log.
