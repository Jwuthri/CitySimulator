# Planning in Tidehaven

[Design a park, compare city data, edit turns and manage save branches](PARKS-AND-CITY.md)

Use the **Compact HUD** in the city menu. The controls described here run inside the game. **High contrast**, **Larger text** and **Motion** are independent settings. Larger text uses the available space in each label.

| In-game example | What to look for |
|---|---|
| [Lane preview on a bend](images/planning-LanePreview.jpg) | The proposed 281 m section has a row of trees, two motor lanes and a cycle track. The quote includes $44 in additional monthly upkeep. |
| [Asymmetric street](images/planning-CustomLanes.jpg) | The cycle lane runs opposite the direction of the parking lane. The four-tile extension costs $180. |
| [Individual sidewalk items](images/planning-SingleItem.jpg) | A $12 planter is ready to place near the lamp. The bench across the street will stay put. |
| [Transit history](images/planning-PeakHistory.jpg) | On day one, Bus 2 recorded 380 boardings. Its longest observed queue was eight people at 07:55. |
| [Apartment windows and garden roof](images/planning-WindowBands.jpg) | Ground-floor piers, middle-floor ribbons and top-floor frames share one modular building. Its name appears below the editor. |
| [Fire station at the waterfront](images/planning-Protection.jpg) | Check the bottom left. With full staffing and utilities, this site would cover all eight jobs at the selected shop and improve protection at 35 addresses. |
| [Seven homes on a bend](images/planning-ParcelReview.jpg) | The layout covers 4,294 m², includes 14 marked parking spaces and costs $357. The 28–82 range describes capacity as the homes grow. |
| [Bench upgrade](images/planning-Furniture.jpg) | Gold shows where the new treatment would remove eight parking spaces, even though the construction quote is $0. |
| [Brick apartment preview](images/planning-Finishes.jpg) | Clay walls and pine trim keep the modular apartment. Use the arrows under the model to check each side. |

## Try a fire alert in Port Azure

1. Pause and click a flame pin. If several alerts share a pin, select the address. **Coverage map** shows where protection falls short. Closing the map takes you back to the issue.
2. Choose **Compare fixes**. The left panel shows a nearby station when one exists. Check its road network, utility connection, funded staffing and capacity. **Inspect** opens that facility's real controls. Expanding or changing funding is a separate action.
3. Select a fire post, station or rescue centre. Move the pointer to an open site. The map highlights gains in mint and losses in coral. The footer shows the selected address's current and projected protection. One response unit covers one resident or filled job, with extra demand for some industrial services.
4. Try other sizes and designs. The estimate assumes an open, staffed and supplied facility. It uses the same order as the daily allocation, including capacity already claimed by nearby properties. The utility figures identify shortages that could prevent this outcome. A disconnected site supplies no new protection.
5. Click a valid site to buy. Esc before purchase returns to the building. **G → Headlines** follows the most recent response project during this session. Actual service can take several days to arrive.

Police and waste use the same comparison. Water, power, clinics and schools show their own supply, staffing or capacity information. Service availability can change as people move or the city grows.

## Divide a block

A [fresh Port Azure start](images/parcels-Harbor.jpg) combines neighboring properties of the same use. Existing cities keep their saved boundaries. Paris retains its authored layout and rail services.

Open **Zone → Homes**, leave **Auto parcels** on and select **Fill**. Drag across open ground on both sides of a street. Each outlined site has its own address. The price covers the whole selection. Existing buildings, roads and reserved land stay in place. Undo reverses the whole purchase.

| Tool | How it sizes the land |
|---|---|
| Single | Click open land beside the street. To measure a site, start near the curb and drag diagonally to its opposite rear corner. The street sets the front edge. |
| Row | Drag along a straight curb. Lots share boundaries and extend independently away from the street. Check the preview where the row meets an obstruction. |
| Follow | Start beside a straight or curved street. The strip stops at a blocked frontage or eight properties. Each curved boundary is measured along the street. |
| Fill | Drag a rectangle across a block. The tool surveys the street sides in the selection, up to 128 properties. Inaccessible rear land stays open. |
| Free | Trace one property by its corners, starting with the street edge. |

[This Fill example](images/parcels-MixedBlock.jpg) shows the individual property lines and combined quote. The street remains in place. The development outlook flags missing water and electricity, so construction will wait for utilities.

On a straight road, select **Fixed** to set **W** along the curb and **D** away from it. Each axis runs from 12 to 96 m. Click **+** or **−** to change one metre or hold Shift for five. [A 21 × 29 m house site](images/parcels-FixedMetres.jpg) covers 609 m². **Save layout** remembers the setting. Choose **Auto size** to return to variable frontages.

[See the completed buildings on a test street](images/parcels-MetricHomes.jpg). Each site reserves a one-metre perimeter. The available interior determines the floor plate, entrance path and parking layout. Use **Site brush** to paint the interior before paying. Different parcels may touch the same map cell and still have separate addresses. The map still requires a free address within each property.

For a bend use **Follow**, or use **Free** to draw the corners yourself. Manual sites away from a street and legacy tile presets still use the land grid. Existing buildings and older saves retain their property lines.

## Plan a district along a bend

[This Port Azure waterfront example](images/parcels-MixedBend.jpg) fits four lots to the same bend. The sites range from 545 to 1,094 m². The preview shows five marked parking spaces and a combined price of $226.

Choose **Zone → Homes → Follow**. Select a tier, storey limits, building share and parking share. For uniform frontage and depth, choose **Fixed**. Drag beside the street. The quick **Single** tool can also snap to a bend. Hold Shift with **Follow** to measure without buying.

- **City demand** reflects the selected market. **Local demand** comes from the road network serving each proposed address. A range means the sites have different readings.
- **Development outlook** counts actual sites and measured land area. Capacity runs from the opening level to the design limit. Future occupancy and upgrades depend on access, utility headroom and demand.
- A permit needs street access, spare utilities, sufficient demand and a review. A site can be legal to purchase while it waits. Red stripes identify blocked footprints.
- **Save layout** remembers one design per zone type on this computer. **Use saved** recalls its dimensions, income or market, floor and parking rules and repeat mode. Hand-drawn boundaries remain local to their sites.
- Switch between land use, value, pollution and traffic or choose **Hide map** to inspect the street in daylight. The active tool has its own overlay.

## Design streets

Open **Roads**. Select straight, curve or upgrade. Click a segment of the 16 m cross-section to switch to a compatible road profile. Click **Reverse** on a one-way road to flip its travel direction. The quote shows changed tiles, length, construction price, cash remaining and the change in monthly upkeep. Bridges cost five times the usual price.

**Furniture** offers automatic pavement, trees, parking, benches, lamps, planters, cycle racks and bins. For an existing street, choose **Upgrade** and drag across several tiles or click a bend. Decorations use the available pavement and are included in the street price. A furniture choice on an incompatible profile switches to a two-lane road. Inspect the resulting price and parking changes before applying it.

Gold marks lost functional curb spaces. The parking count follows the parking search, which uses straight curb bays. Decorative parking on bends is visual. Stops, crossings and driveways can leave individual segments clear. Each stroke uses the standard construction history and can be undone.

### Build an asymmetric street

Use **Copy street** to load an existing section into the editor. A custom section retains its individual lanes. A preset is converted to the nearest editable starting layout. Copying is free. The mint outline shows where your proposed upgrade will go.

Choose **Roads → Edit lanes** and select one of the four numbered strips. Each strip is 3 m wide and the sidewalks retain 2 m on either side. The up arrow follows the construction stroke. Choose **Mirror** to turn the whole section around, or choose **Four lanes** to start with two motor lanes each way.

Try **Bike · Car ↓ · Car ↑ · Park** from left to right. Cycling and parking use the outer strips. The parking strip needs a motor lane beside it, travelling the same way. One functional parking bay fits on an eligible straight segment. Trees and walking strips can replace motor lanes. Keep opposing traffic to the left of forward traffic. Check the price and flow before dragging. **Upgrade** also works on a bend.

### Place one item

Choose **Roads → Furniture → Place one** and pick a tree, bench, lamp, planter, rack or bin. Zoom in and point at either sidewalk. Click the mint footprint to buy the item. The available positions follow the pavement, with up to four per side on a straight segment and fewer on short curves. Protected streets, station approaches, crossings and driveways stay clear.

Select the same object and switch its facing to turn a placed item for free. **Remove** clears just the selected position. Undo restores the item or refunds the last purchase. An individual placement takes precedence over automatic decoration on that sidewalk. Clear individually placed items before adding a new stop at the same address.

### Read the transit history

Open **Transit → History** or click a line's regular rider count. Switch lines with the arrows and click any recorded day to see its values. **Locate peak** returns the camera to the address of the largest observed stop queue on that day.

The rolling 30-day record follows the line slot. Boardings count separate legs. The queue chart shows the largest observed queue at any one stop and the load chart shows the highest observed total aboard the fleet. The simulation samples during play, so a short peak between samples can be missed. Unassigned bookings reflect the day's latest timetable. Empty columns indicate missing observations, including days before this version first opened a save.

## Inspect, travel and budget

- **Inspect → Architecture** shows the chosen model in a rotatable studio. On modular buildings, wall and trim swatches, roof changes and window treatments keep the selected kit. Choose a different finish for the ground, middle or top floors. **Auto** restores that part of the original design. Surveyed buildings, regional architecture and landmarks retain their existing protections.
- **Transit → Visit stop** opens the largest current queue. The waiting count in a row focuses that line's busiest stop. The seat total covers the fleet. Regular rider counts are per line and can include transfers. [Paris rail](PARIS-RAIL.md) retains its separate services and route permissions.
- **T → Cash outlook** compares one, three or twelve months at current staffing or with every funded post filled. It includes reducing loan principal and interest and holds other receipts and expenses constant. It excludes new loans and future construction.
- Manual saves and autosaves have a small optional map preview beside the city file. Older saves work without it. Preview data is ignored when its timestamp differs from the city file.

## Verification

Run `bash Tools/mac.sh test`, then `bash Tools/mac.sh build`. Use `bash Tools/mac.sh planning` for the isolated placement, staffing, model, budget and reload checks. The `metropolis` and `lots` suites cover both Paris variants, curved frontage, buildings, renovations and transit.
