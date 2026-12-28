# City Collection

This page records the earlier City Collection build. The [Paris Lines update](PARIS-RAIL.md) uses the supplied model exports directly and adds the mapped Paris rail network.

[Open the local gallery](../Build/City-Collection/Gallery.html#Collection) · [Mac player](../Build/City-Collection/Tidehaven-City-Collection-macOS.zip) · [Original vehicle sources](../STREET-MODELS.md)

The collection extends the default building and street renderers. Existing saves use the new geometry when districts rebuild. The update adds no save fields and changes no capacity or operating costs. The gallery uses a diagnostic street in New Haven for side-by-side views. The city and parcel captures use the regular starters and tools.

## What to look for

| In the game | Detail |
| --- | --- |
| Schools and clinics | Window bays, shade fins, entrance clocks, signs, glazing and gates. Compact buildings use the floor survey. Larger campuses and drawn wings use the same windows and respect the planned entrance. Large hospitals have a rooftop pad. |
| Offices and apartments | On automatic roofs, qualifying buildings from seven storeys gain a stepped rooftop plant room and mast, a finned crown, or a planted terrace. Narrow wings retain the smaller roof. Explicit roof selections take precedence. |
| Shophouses and homes | Tall shophouses keep their setbacks and shop entrances. Garden houses vary between hedges, horizontal boards and masonry with railings. |
| Water, electricity and parking | Water tower inspection rails, a ventilated service building and pay stations beside car park signs. These are visual details. |
| Streets and parks | Braced lamps along straight and curved streets, benches with armrests, lanterns, hydrants, bollards, sorting bins and bike stands. Planting bays share the existing placement and clearance rules. |
| Road traffic | Eight vehicle silhouettes at district distance. Close traffic and parked vehicles use the textured fleet with fitted accessories, including a roof case, spoiler, crossbars, ladder rack and refrigeration unit. The ambulance has a separate patient compartment. Single-deck buses have roof fans and stops have illuminated route strips. |

The kit uses original procedural geometry and the project's existing Mint assets. The supplied Citystate Metropolis archive informed the design study. Its exported meshes, textures and decompiled source stay outside the player. Dedicated designs remain in use for stadiums, entertainment venues, landmarks, railways and local transit. The collection adds no new emergency-service or freight simulation roles.

## Starter coverage

The counts below come from the player log. Each completed primary address appears once. The shared column counts addresses accepted by `Architecture.CanFinish`. The shophouses and other specialist sites have separate dispatch paths, even where they use individual new components.

| Starter | Shared | Shophouses | Other specialist sites | Regional housing |
| --- | ---: | ---: | ---: | ---: |
| Port Azure | 330 | 4 | 23 | 0 |
| Paris | 377 | 0 | 41 | 146 |
| San Francisco | 265 | 0 | 54 | 128 |
| New York | 276 | 0 | 41 | 141 |
| London | 281 | 0 | 38 | 136 |

Paris retains its custom housing and Métro renderer. The seven surveyed cities keep their recorded contours, including 60,283 addresses in mapped Paris. Generic furniture and vehicles can appear alongside those buildings.

## Reproduce the checks

Run `bash Tools/mac.sh test` for mesh bounds, zoom consistency, vehicle import checks and simulation tests. Build with `bash Tools/mac.sh build`. Use `bash Tools/mac.sh metropolis` to generate the six collection shots and replay parcel placement and the Paris housing guard. The fleet shots stage the actual vehicles together for inspection. Use `bash Tools/mac.sh metro` and `bash Tools/mac.sh maps` for the separate transit and surveyed map checks.

The [gallery source](../Tools/street-review.html#Collection) reads captures from Build/Fusion-Master. The packaged gallery uses copies next to its HTML file.

## Camera replay

The [paired run](../Build/City-Collection/bench/report.json) compared the Curved Streets and City Collection Mac players at 1600 × 960. A [second run](../Build/City-Collection/bench/repeat.json) repeated the new player. These are whole-player measurements including concurrent metro changes. They cannot isolate the cost of a particular model.

| Measurement | Curved Streets | City Collection | Repeat |
| --- | ---: | ---: | ---: |
| Eastbank 95th percentile frame time | 9.71 ms | 9.40 ms | 9.53 ms |
| Tokyo 95th percentile frame time | 17.53 ms | 17.53 ms | 17.75 ms |
| Peak resident memory | 2,217 MiB | 2,354 MiB | 2,307 MiB |

No sampled frame reached 100 ms. The increase in peak memory warrants further profiling.
