# Planning in Tidehaven

Use the **Compact HUD** in the city menu. The controls described here run inside the game. **High contrast**, **Larger text** and **Motion** are independent settings. Larger text uses the available space in each label.

| In-game example | What to look for |
|---|---|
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

## Plan a district along a bend

Choose **Zone → Homes → Follow**. Select a tier, frontage width, depth, storey limits, building share and parking share. Drag beside the street. The quick **Single** tool can also snap to a bend. Hold Shift with **Follow** to measure without buying.

- **City demand** reflects the selected market. **Local demand** comes from the road network serving each proposed address. A range means the sites have different readings.
- **Development outlook** counts actual sites and measured land area. Capacity runs from the opening level to the design limit. Future occupancy and upgrades depend on access, utility headroom and demand.
- A permit needs street access, spare utilities, sufficient demand and a review. A site can be legal to purchase while it waits. Red stripes identify blocked footprints.
- **Save layout** remembers one design per zone type on this computer. **Use saved** recalls its dimensions, income or market, floor and parking rules and repeat mode. Hand-drawn boundaries remain local to their sites.
- Switch between land use, value, pollution and traffic or choose **Hide map** to inspect the street in daylight. The active tool has its own overlay.

## Design streets

Open **Roads**. Select straight, curve or upgrade. Click a segment of the 16 m cross-section to switch to a compatible road profile. Click **Reverse** on a one-way road to flip its travel direction. The quote shows changed tiles, length, construction price, cash remaining and the change in monthly upkeep. Bridges cost five times the usual price.

**Furniture** offers automatic pavement, trees, parking, benches, lamps, planters, cycle racks and bins. For an existing street, choose **Upgrade** and drag across several tiles or click a bend. Decorations use the available pavement and are included in the street price. A furniture choice on an incompatible profile switches to a two-lane road. Inspect the resulting price and parking changes before applying it.

Gold marks lost functional curb spaces. The parking count follows the parking search, which uses straight curb bays. Decorative parking on bends is visual. Stops, crossings and driveways can leave individual segments clear. Each stroke uses the standard construction history and can be undone.

## Inspect, travel and budget

- **Inspect → Architecture** shows the chosen model in a rotatable studio. Wall and trim swatches keep compatible modular buildings. Custom window geometry and the integral roof of a small house may require the local model. The preview identifies the active model before you apply a change. Surveyed buildings, regional architecture and landmarks retain their existing protections.
- **Transit → Visit stop** opens the largest current queue. The waiting count in a row focuses that line's busiest stop. The seat total covers the fleet. Regular rider counts are per line and can include transfers. [Paris rail](PARIS-RAIL.md) retains its separate services and route permissions.
- **T → Cash outlook** compares one, three or twelve months at current staffing or with every funded post filled. It includes reducing loan principal and interest and holds other receipts and expenses constant. It excludes new loans and future construction.
- Manual saves and autosaves have a small optional map preview beside the city file. Older saves work without it. Preview data is ignored when its timestamp differs from the city file.

## Verification

Run `bash Tools/mac.sh test`, then `bash Tools/mac.sh build`. Use `bash Tools/mac.sh planning` for the isolated placement, staffing, model, budget and reload checks. The `metropolis` and `lots` suites cover both Paris variants, curved frontage, buildings, renovations and transit.
