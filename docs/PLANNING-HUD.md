# Planning in Tidehaven

[Compare monthly trends, save zoning codes, widen a street, edit junctions or revise a bus line](PORT-AZURE-DECISIONS.md)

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

[Compare two addresses, read the new maps and track outcomes](STREET-SURVEY.md)

## Try a fire alert in Port Azure

1. Pause and click a flame pin. If several alerts share a pin, select the address. **Coverage map** shows where protection falls short. Closing the map takes you back to the issue.
2. Choose **Compare fixes**. The left panel shows a nearby station when one exists. Check its road network, utility connection, funded staffing and capacity. **Inspect** opens that facility's real controls. Expanding or changing funding is a separate action.
3. Select a fire post, station or rescue centre. Move the pointer to an open site. The map highlights gains in mint and losses in coral. The footer shows the selected address's current and projected protection. One response unit covers one resident or filled job, with extra demand for some industrial services.
4. Try other sizes and designs. The estimate assumes an open, staffed and supplied facility. It uses the same order as the daily allocation, including capacity already claimed by nearby properties. The utility figures identify shortages that could prevent this outcome. A disconnected site supplies no new protection.
5. Click a valid site to buy. Esc before purchase returns to the building. **G → Headlines** follows the most recent response project. **Alert history** keeps up to eight tracked cases across saves. Actual service can take several days to arrive.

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

[See the completed buildings on a test street](images/neighborhood-MetricHomes.jpg). Generated urban buildings can meet their neighbours at the side boundaries. The street edge determines the front wall and the surveyed polygon clips the roof. The floor cutaway follows the same boundary. Parking bays still use the clear rectangle inside the property. Use **Site brush** to paint the interior before paying. Different parcels may touch the same map cell and still have separate addresses. The map still requires a free address within each property.

For a bend use **Follow**, or use **Free** to draw the corners yourself. Manual sites away from a street and legacy tile presets still use the land grid. Existing buildings and older saves retain their property lines.

## Set district rules

Open a zoning tool and select [**Districts**](images/DistrictBrush.jpg). Choose a local style or pick Parisian, Terrace, Riviera or Modern. Set the floor range and extra setback, then drag over the land. Use **Remove rules** and drag again to release a protected site. Undo reverses a stroke.

For [a shopping street](images/DistrictFront.jpg), try five to seven floors, 40% commercial floor share, continuous façades and a 3 m extra setback. Return to the housing tool and lay out a 36 × 40 m lot along the street. At five storeys, the first two floors are shops. A café needs a sufficiently wide, clear frontage. Look in the courtyard and on the roof for details that depend on the available space.

Parking minimums count reachable bays. Try one bay with underground parking, then inspect the basement. If the preview reports too few spaces, enlarge the lot or reduce the minimum. Underground access uses a lift.

Existing properties keep their use. Historic protection locks eligible buildings against growth, renovation and demolition. Painted footprints, custom wings and mapped architecture retain their designs. Paris keeps its own architecture and transit.

## Grow a perimeter block

Start a fresh Port Azure to see [courtyard blocks and angled corners](images/neighborhood-Courtyard.jpg). Existing saves keep their property boundaries. Generated buildings on eligible surveyed lots use the new façades on reload. Mapped buildings, custom wing layouts, painted plans and the Paris starter architecture stay in place.

1. Zone a row along a straight road or [follow a bend](images/neighborhood-CurveStreet.jpg). Use apartments or shops for a continuous street wall. Smaller detached homes keep space on both sides.
2. For a courtyard, try a 32 × 36 m apartment plot at medium density. The automatic layout looks for at least 23 m of frontage and depth with 42% or more building coverage. Narrower plots can grow an L-shaped wing or a single terrace.
3. Leave enough width for parking. Marked bays can pass under the upper floors. On suitable house lots, the rear garden can include a patio or pool. Industrial sites can have a covered loading area and stacked freight.

## Plan a district along a bend

[This Port Azure waterfront example](images/parcels-MixedBend.jpg) fits four lots to the same bend. The sites range from 545 to 1,094 m². The preview shows five marked parking spaces and a combined price of $226.

Choose **Zone → Homes → Follow**. Select a tier, storey limits, building share and parking share. For uniform frontage and depth, choose **Fixed**. Drag beside the street. The quick **Single** tool can also snap to a bend. Hold Shift with **Follow** to measure without buying.

- **City demand** reflects the selected market. **Local demand** comes from the road network serving each proposed address. A range means the sites have different readings.
- **Development outlook** counts actual sites and measured land area. Capacity runs from the opening level to the design limit. Future occupancy and upgrades depend on access, utility headroom and demand.
- A permit needs street access, spare utilities, sufficient demand and a review. A site can be legal to purchase while it waits. Red stripes identify blocked footprints.
- **Save layout** remembers one design per zone type on this computer. **Use saved** recalls its dimensions, income or market, floor and parking rules and repeat mode. Hand-drawn boundaries remain local to their sites.
- **Plan** shows the proposed footprint in the zone color. Cyan rings trace nearby curbs. White stakes mark the surveyed lots, and gold marks the entrance.
- Press **Z** while dragging to switch to **Buildings** and see the proposed opening height, façades and yards. Press **Z** again to return to the plan. Switching views keeps the same lots and price. Press **Esc** before releasing the mouse to cancel the drag.
- Choose **Show map** for land use, value, pollution or traffic. **Hide map** restores the street lighting and colors.

## Weather and street life

Use **City → Weather** or **Shift + N** to cycle through Auto, Fair, Overcast, Rain and Clearing. The weather override lasts for the session. **N** still cycles the lighting. Auto follows the city clock, so pausing freezes the forecast. Moving rain and cloud shadows remain visible. Clearing gives wet pavement in brighter light. Trees change color over a 365-day cycle.

Compare Port Azure in [daylight](images/StreetLife-Courtyard.jpg), [rain](images/StreetLife-AzureRain.jpg) and [twilight](images/StreetLife-AzureBlueHour.jpg). Zoom down to a mixed-use street. At close range, look for café seats, window reveals, intercoms, letterboxes, planters, chimneys and roof machinery. Outdoor seating and gardens quiet down in the rain. Some pedestrians carry umbrellas or briefcases and some park visitors bring dogs. Near active measured construction sites, crews work during dry daytime hours. These details follow existing activity without adding payroll, trips or new households.

**Drop-offs and site shifts** appear in the transport panel. Select a count to inspect a resident, then use Friends & Plans to follow either direction. A child under 13 walking to school can travel with an available adult from their household. Students aged 13–15 who already cycle to school can ride with an eligible adult. Riders follow the same route in single file. For under-13s already commuting by car, an adult with both time slots free can drive the child to school and collect them later. The family shares one car on the two occupied legs. The driver travels alone on the two connecting legs. Each handoff takes three minutes. A stopped car appears only where there is a clear loading space. Friends & Plans switches from drop-off to pickup after the adult gets home. An industrial employee or architect nearby can walk from work to a connected construction site during a shift and return to the employer. Hover over the counts for the walking legs, cycling and driving households and driving time. The normal commute and job count stay the same.

**Season previews** are in the sunlight panel. Cycle Calendar through Spring, Summer, Autumn and Winter, then back to Calendar. The city uses twelve 30-day months. Live Paris follows its displayed date. Automatic snowfall depends on the city and forecast. Choose Snow in Weather to see a snowfall in any city, and Auto to return to the forecast.

**Construction sites** show equipment at close range. Look for the tracked excavator on a measured plot during site preparation and a moving material hoist in the structural stages. Equipment stops overnight and in heavy rain. A hoist requires space outside the wall inside the property. Camera distance and the current frame budget control the amount of detail.

**Street weather** affects visibility, tyre noise, low beams, cruising speed and stopping distance. Look for ripples on puddles at close range in high quality mode and low mist around dawn. Adults choose bicycles less often in heavy rain, especially on streets without bike infrastructure. Daily travel choices use the forecast, so previewing the weather leaves existing bookings intact.

**Street sound** follows the camera. Enable audio and raise the ambience level to hear passing traffic, rain, café dishes and drilling. The mix uses the visible street scene and fades as you zoom out.

**Restaurant service** follows a shopper’s existing visit. Look for a guest ordering at an open restaurant or seated on a dry terrace. A scheduled employee can step outside to take an order, bring food and collect payment. Select a paired visitor to meet the other resident. These interactions use the existing purchase and do not charge twice.

Try Port Azure around 12:15 with the simulation clock running. Follow a person near a school, shop or workplace to see what they’re doing. Shopping trips can fill café seats, staff take staggered breaks and residents can share a courtyard with a family member. Some destinations have no one outside. The local roster depends on who is present, the weather, camera distance and available space. Changing the lighting preview alone will not send people to lunch.

Delivery receivers come from the shop’s shift. A stopped collection truck can have a depot worker beside it. Construction sites can dispatch an on-duty industrial worker from a nearby employer. The worker walks to the site and back using the pedestrian route planner. These local work trips do not change payroll, create transit bookings or enter citywide commute totals. The renderer plans only a few routes per frame and skips unavailable paths, long routes and heavy rain.

At occupied café tables, look for an employee with a tray during service. Outpatients can wait near clinic doors before check-in. Delivery vans prefer a legal lay-by on the shop side with no conflicting parking reservation over the entire unloading period. Where there is no suitable bay the usual roadside stop remains. Resurfacing marks eligible straight curbs with temporary cones for 45 simulation minutes. These markers do not close lanes.

Zoom to street level for head turns, shop menus, shelves, lamps and furniture behind the glass. Bicycle lean follows the turn and speed on locally simulated paths. Rain adds tire mist behind moving vehicles. At close range the camera lifts shadow detail while preserving highlights. Regional spectators use their own visitor records.

Look for damp masonry near the pavement and weathering on older or distressed properties. High detail displays more rain and moving cloud shadows. Contact shadows fade with distance. When frame times rise the game reduces accessories and the number of additional people at destinations. Distant buildings retain their overall shapes while small fittings disappear. Paris keeps its authored façades and rail networks.

### Resurface a street

Inspect a city road to see its remaining surface condition. Wear increases each day, faster on busy roads. Select the same road design and edge treatment in upgrade mode, then drag over a section at or below 95% condition. Review the price before committing. Resurfacing costs one quarter of the road price per section, rounded down with a minimum charge of $1. Changing the full lane layout also renews the surface. Mapped roads are excluded.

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


## How household budgets shape the street

Open a demand dial and hover over the group count. The three counts show residents by purchasing power. On a finished home, the household earnings card shows spending for that address. An index of 100% means typical spending. A 90% reading means the same number of residents support about a tenth fewer orders before outside demand.

The first overnight update groups whole households at the same address, aiming for 12 residents. A small house can be one group. The group uses money left after taxes, housing, transport and essentials, plus a limited contribution from savings less arrears. New groups start at their current means. Continuing groups can change their spending before their housing band changes at a monthly review. Each group can send one eligible member to shop. A visible trip never creates a second sale.

Street connections determine which businesses compete for orders. More purchasing power favors advanced services. Lower budgets increase demand for affordable housing. Existing housing supply still follows the permitted bands. Group spending and local demand can support more floors on an active frontage. Building rules, land value, utilities, occupancy and historic protections still apply. A change in spending alone cannot evict tenants or remove existing floors.

The group count covers the opening budgets in the playable city. New arrivals enter the next budget round. Individual wages, jobs, commutes, household accounts and scheduled transit seats remain available for inspection.
