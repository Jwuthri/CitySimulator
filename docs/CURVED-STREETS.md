# Curved Streets

[Open the capture gallery](../Build/Curved-Streets/Gallery.html) · [Compare the same bend over time](../Tools/street-review.html#Development) · [Mac player](../Build/Curved-Streets/Tidehaven.app) · [Mac ZIP](../Build/Curved-Streets/Tidehaven-Curved-Streets-macOS.zip)

## Try the Port Azure waterfront

1. Start a fresh Port Azure. Find the bend southwest of downtown between the neighborhood and the water. You can also make a bend on clear land with **R** and three clicks for the start, handle and end.
2. Choose **Zone → Homes → House → Follow**. For the pictured row, use width 1, depth 2, low density and 10% parking. Start outside the sidewalk near **44 / 47** and drag toward **37 / 48**.
3. Inspect the mint boundaries, building footprints, gold entrances, marked parking and total price. Release to buy up to eight lots. A click buys one. **Shift** measures without buying. A following drag can snap to an existing boundary within 3 m.
4. Supply the street with power and water. Let the city run. Sales and construction use the ordinary demand and permit rules. Select the building or yard for measured area, utility coverage, occupancy and customization.
5. Use **Clear** to remove a site or **Undo** to reverse the entire last action. Removing the street beneath an entrance keeps the property but disconnects it. Undo the removal or redraw the original start, handle and end in the same order.

![Seven measured waterfront sites](../Build/Curved-Streets/AzureWaterfrontPlan.png)

![Port Azure waterfront after 24 simulated days](../Build/Curved-Streets/AzureWaterfront.png)

## Placement and ownership

- **Follow** traces a single continuous edge of a player-built or starter curved road. Width and depth are requested in 16 m increments. The row follows the sidewalk, using the length of that side of the curve. The last lot can be shorter. The solver retries depth in 2 m increments down to 12 m and rejects folds, overlaps and unusable building frames.
- With a density preset, the curve uses the selected floor and coverage rules. **Auto** starts from the low preset for design 1, high for design 3 and medium for the others. The layout favors compact wings in metres on long or narrow sites and may place trees on clear rear lawn.
- The price uses the measured parcel area rounded to square metres. The monthly simulation uses the fitted buildable area and planned floor space for capacity. A parcel has one economic address, one utility link and one account. The existing tax rules still apply.
- The shared spatial index records every cell touched by a parcel. An exact test between surveyed strips permits shared edges. Every property needs its own free primary address. Existing rectangular lots, roads and transit clearances conservatively reserve the grid cells they occupy.
- Architectural wings stay straight. The facade frame is aligned to the street within one degree. Gardens and paving fill gaps around the building. The inspector, ray picking, floor survey, parking, walking barriers, lighting and map layers use the same owner and frame.
- **Improve building** permits changes to wings, storeys and finishes within the fitted frame. Rotation away from the curb and boundary expansion are disabled for these sites. Clear and rezone to change the boundary. Straight streets retain the original grid workflow. Arbitrary freehand boundaries, internal holes and infill against imported map streets remain outside this release.

## Saves

Cities with curved sites write **version 9**. The earlier Port Azure build cannot open these saves. Keep a separate copy if you intend to return to it. The new loader accepts versions 1–9. Without curved ownership, the writer still uses version 7 or version 8 with explicit finishes.

The sparse record stores the address, the street interval serving the door, the original three curve points, the side, two stations in millionths of the curve parameter, depth in centimetres and the ordered centimetre ring. The building plan and style remain on the address. Loading validates the boundary against the street geometry, rejects duplicate owners or overlaps and reconstructs the spatial index before changing the live city. Removing the final curved parcel returns the next save to the previous compatible format.

## Model coverage at the Curved Streets release

See [City Collection](CITY-COLLECTION.md) for the subsequent buildings, traffic, street furniture and current coverage.

These are **completed primary addresses** at the start of the player tests, counted once per site. The low-rise column is a subset of the shared column. The shared column counts buildings using the project’s original modular architecture. Model variation and the number of supplied kits are different measurements.

| Starter city | Shared | Of which low-rise homes | Shophouses | Schools and clinics | Other specialist sites | Regional housing |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Port Azure | 324 | 181 | 4 | 6 | 23 | 0 |
| Paris | 367 | 147 | 0 | 10 | 41 | 146 |
| San Francisco | 253 | 0 | 0 | 12 | 54 | 128 |
| New York | 264 | 22 | 0 | 12 | 41 | 141 |
| London | 269 | 0 | 0 | 12 | 38 | 136 |

The new garden houses, apartment bays, planned retail fronts and several roof forms share the same rendering system. Shophouses use a separate ground-floor shop and upper housing design. Standalone schools, clinics, parks, utilities and specialist infrastructure keep their own models. The original Paris, San Francisco, New York and London housing exceptions stay ahead of generic model selection. Paris Métro keeps its dedicated trains, guideways, station entrances and tunnels.

The seven mapped starters retained surveyed geometry at all counted addresses. The tests recorded Paris 60,283, San Francisco 37,805, New York 40,261, London 48,619, Tokyo 59,196, Barcelona 51,768 and Dubai 22,734. These cities remain distinct from their compact counterparts.

### Source kit status

The supplied [inventory](../Build/StreetStudy/catalog.json) includes 39 building kits, 56 props, 13 fences and 13 vehicle entries. The archives identify the exported files for study and Citystate mods. The player ships project geometry and existing project assets. It does not bundle the exported models, textures or decompiled source. The remaining work includes more distinct house and tower families, civic service buildings, fence and street furniture variants, and specialist vehicles.

| Reference family | Kits | Player coverage |
| --- | ---: | --- |
| Detached housing | 4 | New generic garden houses with street-facing doors, hedges, pitched roofs and balconies |
| Mid-rise and high-rise housing | 13 | Modular apartment and wing geometry with separate floor and roof choices |
| Retail, offices and industry | 10 | Storefronts, commercial bays, signage, awnings and industrial entrances |
| Public services | 12 | Existing service models and custom wings. Some reference services lack a corresponding game system |

## Verification

The [player regression](../Assets/Scripts/MetropolisFlight.cs) runs inside isolated diagnostic cities. The waterfront test bought seven sites totaling 4,294 m². A separate curve in New Haven developed eight homes and six shops over 34 days. A tight diagonal accepted eight office parcels totaling 4,512 m². The test checks purchase cost, same-cell neighbors, selection beyond the primary cell, stale quotes, insufficient funds, individual demolition, undo, lost and restored access, utilities, entrances, floor orientation, renovation constraints, malformed boundaries and reloads with and without saved finishes.

![Homes and shops on opposite sides of a single bend](../Build/Curved-Streets/CurveStreet.png)

Run the following from the project root to reproduce the editor checks, player tests and coverage counts.

```sh
bash Tools/mac.sh test
bash Tools/mac.sh build
for run in metropolis smoke metro maps lots wings life street flow crowd skyline calendar
do
    bash Tools/mac.sh "$run" || break
done
grep -h '^Model coverage' Build/Fusion-Master/{player,metropolis,atlas}.log | sort -u
```

The [editor checks](../Build/Curved-Streets/checks/editor.txt), [curved lot checks](../Build/Curved-Streets/checks/metropolis.log), [city walkthrough](../Build/Curved-Streets/checks/player.log), [mapped city checks](../Build/Curved-Streets/checks/atlas.log) and [metro checks](../Build/Curved-Streets/checks/metro.log) contain the local test results. In the final New Haven run the homes housed 149 residents and the district provided 33 usable bays.

### Rendering comparison

The [local benchmark](../Build/Curved-Streets/bench/report.json) alternated the earlier Port Azure app and this release three times. Each run measured 600 frames per scene at 1600 × 960. The figures are the medians of three 95th-percentile frame intervals. Lower is better.

| Scene | Port Azure | Curved Streets | Change |
| --- | ---: | ---: | ---: |
| Eastbank | 9.535 ms | 9.609 ms | +0.78% |
| Tokyo | 17.784 ms | 17.153 ms | −3.55% |

Peak resident memory across the three runs fell from 2,283.7 to 2,237.2 MiB. One Eastbank frame took 56.253 ms in the new player, compared with a longest frame of 15.795 ms in the earlier player. No frame exceeded 100 ms. The cameras exercise existing city scenes. These measurements exclude interactive zoning and cannot establish the cost of a city made entirely of curved parcels.

The [source gallery](../Tools/street-review.html#Frontage) reads the latest player captures. The [packaged gallery](../Build/Curved-Streets/Gallery.html) keeps a separate copy of this release’s images.
