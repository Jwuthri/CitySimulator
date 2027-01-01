# Tidehaven player guide

Open **G → Charter** to start the [seven-chapter campaign](CITY-CHARTER.md), read resident letters or review family assets. **Shift + G** opens the Gazette.

See [City reviews and local styles](CITY-REVIEWS.md) for annual accounts, branch comparisons, graphics and version 2 packs.

See [Waterfront and street life](WATERFRONT.md) for terraces, merges and exits, bus peaks and live walking.

See [Building renewal and street activity](BUILDING-RENEWAL.md) for repairs, closures, workplaces and civic vehicles across cities.

See [Run services](AZURE-10.md) for network outages, service history, fire dispatch, civic sites and local effects.

See [Market streets and raised crossings](AZURE-11-12.md) for deliveries, loading hours, stop history, stepped rows and the two-way crossing prototype.

See [Port Azure street comparisons](PORT-AZURE-STREETS.md) for the Why tab, tracked addresses, fitted apartments and vehicle colors.

See [Port Azure player tools and walking tour](PORT-AZURE-EXPLORATION.md) for lessons, shortcut changes, audio, local styles and save warnings.

See [Port Azure neighborhood connections](PORT-AZURE-CONNECTIONS.md) for promenades, gate access, park use, storm closures, school places and waste rounds.

See [Port Azure city decisions](PORT-AZURE-DECISIONS.md) for budget trends, zoning codes, road widths, junction timing and bus fares.

See [Parks, junctions and water](CIVIL-WORKS.md) for traced boundaries, lane connectors, mini roundabouts, terrain brushes and water flow.

See [Planning in Tidehaven](PLANNING-HUD.md) for alert comparisons, maps, zoning forecasts and architecture. You can also [edit individual lanes](PLANNING-HUD.md#build-an-asymmetric-street), [place one item on a sidewalk](PLANNING-HUD.md#place-one-item) and [check the last 30 days of transit service](PLANNING-HUD.md#read-the-transit-history).

Everything you can do in the game, in detail. For an overview, setup and credits, see the [README](../README.md).

For the development build, see [Port Azure streets and city controls](PORT-AZURE.md). It covers the compact HUD, building styles, road-following lots and version 8 saves.

Open **Build → Fusion-Master → Tidehaven.app** or run `./Tools/mac.sh play` to update and launch the game. Choose **Build a City**, **Become Mayor**, **Sandbox** or **Load saved city**. See the [first-term guide](PHASES-39-48.md) for the district controls. **Space** pauses the game and **F1** opens the in-game guide.

## Contents

- **[Getting started](#getting-started)** · [Choose a city](#choose-a-city) · [Take a five-minute tour](#take-a-five-minute-tour) · [Controls](#controls) · [Search the city](#search-the-city) · [Smoother panning and zooming](#smoother-panning-and-zooming) · [Saves and imports](#saves-and-imports)
- **[Building](#building)** · [Try the construction tools](#try-the-construction-tools) · [Watch a neighborhood grow](#watch-a-neighborhood-grow) · [Size a building](#size-a-building) · [Improve an existing building](#improve-an-existing-building) · [Design wings on the map](#design-wings-on-the-map) · [Paint inside an existing lot](#paint-inside-an-existing-lot) · [Build public parking](#build-public-parking)
- **[Residents](#residents)** · [Meet the people in your city](#meet-the-people-in-your-city) · [Follow a resident through the day](#follow-a-resident-through-the-day) · [Meet friends and follow a day out](#meet-friends-and-follow-a-day-out) · [Explore housing and mixed-use buildings](#explore-housing-and-mixed-use-buildings)
- **[Inside buildings](#inside-buildings)** · [Inspect a building and its services](#inspect-a-building-and-its-services) · [Explore a building](#explore-a-building) · [Visit an occupied floor](#visit-an-occupied-floor) · [Try a wing tour in Crossbay](#try-a-wing-tour-in-crossbay)
- **[Transit](#transit)** · [Run trains and buses](#run-trains-and-buses) · [Watch someone take a trip](#watch-someone-take-a-trip) · [Follow a connection](#follow-a-connection) · [Take three rides with the same person](#take-three-rides-with-the-same-person) · [Visit a room or ride inside](#visit-a-room-or-ride-inside)
- **[Streets and parking](#streets-and-parking)** · [Watch the street](#watch-the-street) · [Watch rush hour](#watch-rush-hour) · [Watch a junction](#watch-a-junction) · [Watch a driver park](#watch-a-driver-park)
- **[Economy and services](#economy-and-services)** · [How the economy works](#how-the-economy-works) · [Workforce and efficiency](#workforce-and-efficiency) · [Inspect staff and patient visits](#inspect-staff-and-patient-visits)
- **[Events and scenery](#events-and-scenery)** · [Match days and events](#match-days-and-events) · [Street names and photo buildings](#street-names-and-photo-buildings) · [Spring in Paris](#spring-in-paris) · [Citywide planting](#citywide-planting)
- **[Under the hood](#under-the-hood)** · [How it works](#how-it-works) · [Accelerated days](#accelerated-days) · [Project and tests](#project-and-tests) · [Headless experiments](#headless-experiments)

## Getting started

### Choose a city

Choose **Classic city menu → New city & maps** from the opening screen or **Esc → New city & maps** while playing. Pick a tab, select a city and click **Start**. Save your current city first. Starting a new one replaces unsaved progress.

| Tab | Places to try |
| --- | --- |
| **Real maps** | Tokyo, Barcelona, Dubai, New York, Paris, London and San Francisco. These seven offline Atlas regions each cover an 8,192 m square around the city center. |
| **Original cities** | Port Azure, four stylized versions of Paris, San Francisco, New York and London, the Eastbank and Crossbay scenarios, and two empty landscapes called New Haven and Delta Reach. |

Every map uses a 512 × 512 grid of 16 m lots. On real maps, the renderer draws street lines and building outlines separately from the grid. One lot can represent several structures. The mapped streets, waterways and building shapes come from geographic data. Heights can be estimates. The game assigns buildings their uses and simulates residents, finances, services and passenger networks. See [map sources](../README.md#map-data-and-credits) for details.

### Take a five-minute tour

1. Click **Cities → Original cities**. Choose **Paris**, **San Francisco**, **New York** or **London**, then click **Start**. These compressed interpretations have custom waterways, streets and protected landmark sites. For a comparison, try the same place under **Real maps**.
2. Press **V**. Choose line 1 and **View first stop** to see a working route. To design one, choose an empty line and click at least two connected streets on dry land in order. The line closes automatically. Each stop costs $250. Click an existing stop on the selected line to remove it. **Command + Z** undoes an edit.
3. Click **Meet a bus rider**. Check their job, health, travel time and current need. Use **Follow out** to join the journey. **P** opens the population panel. A home or workplace also lets you browse its occupants.
4. Press **H** for the opening view. Press **M** for the entire region, then click the minimap to move closer. Use **N** to compare daylight, sunset and night.
5. Try **R** on an empty area. Click a starting lot, a bend handle and an endpoint. The middle point pulls the road toward it. Right-click cancels a partial curve. A straight road uses **1** and a drag. Hold Shift to swap the corner.

### Controls

The table uses the default keys. Open **Esc → Settings → Shortcuts, lessons & audio** to remap 28 actions, replay lessons or adjust sound levels. In Port Azure, **Esc → Walking tour** starts a paused street visit, and **Esc → Local styles** previews building finishes.

| Action | Input |
| --- | --- |
| Pan | WASD, arrows, drag in Inspect mode or use the minimap |
| Orbit and tilt | Right-drag, or Q and E to rotate |
| Zoom | Scroll or use the + and − buttons |
| Return downtown / whole region | H / M |
| Follow a boat | K cycles vessels. Right-drag to orbit. Pan to leave |
| Inspect | 0 then click a person, vehicle, boat or lot |
| Street life | L to follow a pedestrian or driver. Press again to switch |
| View projects and track construction | J or Projects above the minimap |
| Straight / curved roads | 1 and drag / R and three clicks |
| Homes, shops, industry | 2, 3, 4 |
| Parks and venues, electricity, water, schools, clinics | 5, 6, 7, 8, 9 |
| Buses / people | V / P |
| Explore the selected building or indoor resident | O |
| Follow up to two transfers | P → Follow transfer |
| Inside / outside | I |
| Look around inside | Q and E or right-drag |
| Atlas subway and regional trains / Streets metro | Y / U |
| [Paris Métro, RER, Transilien and TER](PARIS-RAIL.md) on the real map | U |
| Housing, property estimates and budgets | F |
| Bulldoze / undo | B / Command + Z or Control + Z, up to 20 edits |
| Pause and speed | Space or the time controls for 1×, 3× and 8× |
| Advance dates faster | Toggle Fast days |
| Overlays | Tab, then choose a map layer. Right-click to leave |
| Budget, statistics, goals | T, C, G |
| Lighting / hide interface | N / F2 |
| Performance panel | F3 |
| Save / load | Command + S or F5 / F9 |
| City menu | Esc or click the city name. Includes Fast graphics, day cycle and sound controls |

### Search the city

On a real map, press **⌘F** or **Ctrl+F** to find places and named buildings in your current city alongside simulated people and lots. In San Francisco, try `Union Square`, `Salesforce Tower` or `Ferry Building`. Select a place to center the camera and drop a pin. The search uses local map data, so buildings without a recorded name won’t appear by name.

In Inspect mode, click **Find a place** or press **⌘G** (**Ctrl+G**). Try `sf union square`, `Times Square, NYC`, a street name, or coordinates like `37.78793, -122.4075`. Use **↑** and **↓** to choose a result, then press **Return**. Click the coordinates to recenter or **×** to clear the pin. The same search is available in **Cities → Real maps** and Live mode.

**Show** moves the camera in the current real map. **Live** pauses your game and opens the other city for a visit. Click **Return to my city** to resume. Search runs locally across the seven mapped city centers. Street pins mark a representative segment. House numbers and places beyond the map edges aren't covered.

[Search the running map from Python](../Tools/Experiments/README.md#search-the-running-game) with `LiveCity().search("engineers eating at macdo now")`. The map follows the game clock until you clear the filter or leave search mode.

In Inspect mode, click the field below the clock or press **Ctrl+F**. Type part of a first or last name, a full name, a job, a resident ID like `#1`, a building type like `clinic`, or a lot number like `lot 12345`. The names come from the current city's simulated population. Select a row or use **↑** and **↓** followed by **Enter** to open the profile or building and move the camera. **Esc** clears search.

Mint dots show matches in view. Gold marks the highlighted result and the minimap shows matches across the city. Nearby dots merge at a distance. For large groups, traveling residents' dots estimate progress between addresses. Selecting a resident uses their live route when available.

Try `engineers at work`, `teachers sleeping`, `macdonald`, or `find me all the ingénieurs eating at MacDo now`. The local parser combines recognized activities, occupations and places. It also understands `walking`, `shopping`, `at home` and `chez`. Results update with city time and can be empty.

McDonald's locations are simulated concessions assigned by address to a subset of developed shops, including on imported maps. A shopping visit there counts as dining from arrival until departure. Staff and people walking there are excluded. This uses existing visits and leaves schedules and spending unchanged.

#### Optional AI translation

Type a question such as `Which teachers are younger than 35?`, click **AI** beside the search bar or press **Ctrl+Shift+F**, choose a provider with **↑** or **↓** and select **Search**. The editable search becomes `resident teacher age:0-34`. Check the filter, then click a result. **Local search** closes the provider panel. Typing in ordinary search never calls a model.

| Provider | Setup |
| --- | --- |
| Ollama | Start Ollama. Enter an installed model name from `ollama list`. The default is `qwen3:4b-instruct-2507-q4_K_M` on port 11434. |
| Codex CLI or Claude Code | Install the current CLI and sign in from Terminal. The game uses the CLI's default model. |
| OpenAI, Claude or OpenRouter | Paste a key in the masked field or launch the game with `OPENAI_API_KEY`, `ANTHROPIC_API_KEY` or `OPENROUTER_API_KEY` in its environment. Change the model ID if needed. |
| Custom | Enter an OpenAI-compatible base URL such as `http://localhost:1234/v1`, a model ID and an optional session key. The game appends `/chat/completions`. Remote servers require HTTPS. |

The game remembers the provider, model and custom URL. Pasted keys last only for this session. The selected service receives your question, including any names you type, and fixed filter instructions. The city's records stay in the game. Provider fees and data policies may apply. For offline use, choose a locally installed Ollama model or use ordinary search.

AI translates into existing search filters, including age ranges. It cannot run code in the game, change the city or answer arbitrary statistics questions. If translation fails, the original query remains available.

### Smoother panning and zooming

The player shares the usual Fusion saves.

Real maps build district geometry on background workers. Generated cities update dense blocks in smaller steps. During a pan the game simplifies shadows and lighting, then restores full detail when you stop. Daily road counts, household budgets, business operations and social matching can run in parallel.

Try moving across Eastbank or Tokyo with **WASD** and zooming with the scroll wheel. For slower machines, open **Esc** and change **Detail** to **Fast**. Leave **Fast days** off while navigating a large city.

See the [0.18.2 camera measurements](../CAMERA-PERFORMANCE.md) for the tested routes, frame times and remaining hitches.

### Saves and imports

Each save branch has a manual slot and a separate autosave. The main slot is shared across cities. Choose **Esc → Save branches** to keep a separate version before experimenting. Autosave runs every three active minutes when enabled. Use **Command + S** or **F5** to save, **F9** to load the manual save, or **Esc → Restore autosave** to recover the last automatic save. The City tab shows the last completed save and warns about unsaved changes. The usual folder is `~/Library/Application Support/Harbor Works/Tidehaven/`.

| Edition | Manual save | Autosave | How to open in Fusion |
| --- | --- | --- | --- |
| Fusion | `Fusion.tide` | `Fusion-auto.tide` | Load save or Restore autosave |
| Streets / Urban | `Urban.tide` | `Urban-auto.tide` | Import Streets |
| Atlas | `Atlas.tide` | `Atlas-auto.tide` | Import Atlas |
| Workshop / Metro | `Metro.tide` | `Metro-auto.tide` | Import Workshop |
| Original 0.1 | `Harbor.tide` | `Harbor-auto.tide` | Import 0.1 |

The **Esc** menu shows import buttons when matching files exist. Import tries the earlier manual save, its backup, the autosave and its backup in order. It opens a copy and leaves the source files intact. Linked tiles keep the same building address when an older grid is imported. Press **Command + S** to keep the copy in Fusion's manual slot. Replacing a save keeps a `.bak` backup. Keep the bundled map data with the game. A real-map save needs the region database it was created with.

## Building

### Try the construction tools

**Choose a road.** Press **1** for Straight or **R** for Curve. Both use the selected road type. Capacity is relative to a Street with the same junction, bend or bridge. All five types use the same footprint and carry power and water.

| Road | Build per tile | Monthly upkeep per tile | Traffic capacity |
| --- | ---: | ---: | ---: |
| Gravel | $12 | $1 | 45% |
| Local | $22 | $1 | 75% |
| Street | $30 | $1 | 100% |
| Avenue | $55 | $2 | 140% |
| Arterial | $95 | $4 | 190% |

Choose **Replace** and drag over roads you built to change their type. This keeps curves and transit stops in place. You pay the new road price for each changed tile. Bridges cost five times the listed build price. Use **Command + Z** to undo.

**Preview a design.** Press **2** for Homes. Choose House, Apartment, Condo, Mixed-use, Row houses or High-rise and select the household income. Click **Build preview**. The numbered stages jump from site preparation to the finished model. Turn the model with the two arrows, use **Back** and **Next** to change one day at a time or let it play. The preview uses a representative example, costs nothing and leaves the real calendar running at your selected speed. The same controls work in all building tools from 2 through 9.

**Follow a live project.** Open **Projects** above the minimap or press **J**. The badge counts projects that are underway or awaiting development. Choose **Building** and select a site. The camera moves there. Its timeline shows the current phase and expected completion date. **Step one day** advances the entire simulation by one date and pauses it. Press **Space** or **Resume** to continue.

**Check a delay.** Open **Waiting** for undeveloped zones. Select a lot to see what to change. Road access, spare electricity, water and demand are specific to the street network. New zones need at least two days of review. Eligible lots have a daily chance to attract a developer. A start date is never guaranteed.

**Connect a home.** Run a street along at least one edge of the property. A corner alone doesn't count. A large property only needs one connection, even if the building sits farther back. Removing the only street pauses construction until access returns. In older saves, some homes behind other buildings have a shared footpath to the sidewalk. Keep that passage clear.

**Try a large city.** Save your city first. Choose **Cities → Original cities → Eastbank**, pick **100k**, **250k**, **500k** or **1M**, and click **Start Eastbank**. The starting city has four Streets Metro lines and eight active bus routes. Press **V** to inspect the routes and **P** to meet commuters. Eastbank uses the same simulation as a small town, so occupancy changes as soon as the city runs.

### Watch a neighborhood grow

Select **Cities → Original cities → New Haven** for an empty coast or **Delta Reach** for branching rivers. Close the guide. The simulation starts paused on these maps.

- Drag a straight road about 20 lots long. Place a power source and water supply within two lots of it. Each disconnected street network needs its own supply.
- Select **Homes**. Choose **House**, **Apartment**, **Condo**, **Mixed-use** or **Auto**, then select **Low**, **Middle**, **High** or **Mixed** income. Click a clear site beside a street to fit one property. Use **Follow** for a row of homes or **Fill** to divide a block. Try different combinations on neighboring blocks.
- Add shops and industry for jobs. Pick retail, offices or hotels for commerce, and workshops, warehouses or factories for industry. Each has budget, standard, premium and mixed options. Keep the heaviest industry away from homes.
- Press **Space**. A building starts when the lot has access, utilities and demand. Press **0** and click a site. Watch site preparation, foundations, framework and finishing. Residents and workers move in after completion. Service sites also have a construction period.
- Open **Overview** in the top bar for an aerial view, monthly population change, transit ridership and park access. Click a highlight to fly there. Use **Visit** to find a park, **Match** or **Events** for a completed venue, or **Build** to select a new one.
- Choose **Zoning → Parks** or press **5** for gardens, city parks, sports courts, stadiums, theaters, cinemas, casinos and museums. Four single-tile city parks in a 2 × 2 square make a fairground. Venues use the civic leisure system. The picker shows construction costs, staffing capacity, coverage and monthly upkeep for the selected footprint.
- Utility and service choices change cost, capacity or coverage. Open **T** for taxes and policies, **C** for citywide results and **G** for grant goals.

### Size a building

Open **Build → Fusion-Master → Tour.html** for a walkthrough of building and expanding a hospital.

### Build beside a curve

Create a street with **R** and three clicks, or try the curved road southwest of Port Azure’s center. Choose **Zone → Homes, Shops, Offices or Industry → Follow**. Point just outside the sidewalk. Click for one lot or drag along one side for up to eight. Choose **Auto parcels** for varied frontage or **Fixed** for metre controls. Depth sets the maximum distance into the block. The mint perimeter shows the land you buy, the white shape shows the initial building, and the gold marker shows the entrance. Check the area and total before releasing. Hold **Shift** to measure without buying. Straight streets still use grid lots.

A tight bend or an obstacle can shorten the row or reduce depth. The planner needs a free address and room for a building. It won't cross water, existing lots, an elevated line or a protected landmark. Adjacent lots can meet in the same map cell. Only the land inside each outline belongs to that property.

On a curved lot, **Improve building** edits the interior of the boundary. The curb fixes the street side. Click the structure or yard to inspect or clear that property. **Undo** reverses one construction action, including an entire row. Removing a property's street section leaves the site without access. Undo that removal or redraw the curve with the original start, handle and end to reconnect.

### Size a grid lot

Press **2–9** and pick a design. For example, a clinic starts at **1 × 1**, a hospital at **2 × 2** and a medical center at **3 × 2**. For these civic buildings, set **Width** and **Depth** with the buttons or drag between opposite corners on open land. Either side can be 1–6 tiles. The preview shows the whole price. Release to commit, or right-click during the drag to cancel. For zoning, **Auto parcels** adapts each site to its building and available space. On straight streets choose **Fixed** to repeat a size from 12 to 96 m in one-metre steps, or **Fill** to divide a block into separate properties. See the [parcel controls](PLANNING-HUD.md#divide-a-block).

The bright outline marks the land one building occupies. The lighter tint shows the possible service radius from the middle of the site. Stronger shading marks land on the appropriate network. Schools and clinics need power and water. Road access can come from any edge. The building has one schedule, one address and one upkeep bill. Extra tiles raise the price, capacity and utility requirements. **B** clears the entire building from any tile. **Command + Z** undoes the last edit.

### Improve an existing building

Press **0** and click a roof or any part of the lot. Select **Improve & expand**. Drag onto neighboring land to enlarge the site, choose a layout and use the arrows to turn it. Preview a change with **Upgrade** or use **Grow** for the next level of a completed home, shop or industrial building. Upgrades increase local value and mood for zoned buildings, service reach for parks, schools and clinics, or output for utility plants.

**Apply** charges the displayed total immediately. **Reset** discards the draft. Buildings awaiting development or under construction can change shape, with upgrades available after completion. A protected monument or shared fairground keeps its original shape. On imported maps, **Redevelop lot** replaces all mapped parts assigned to that address with one editable building. Check the proposal before choosing **Replace**.

Fusion reads earlier Fusion saves and uses the same manual and automatic save slots. New saves include painted sites and require version 0.8.0 or newer. Close other running copies before playing.

### Design wings on the map

Press **0**, click a home, shop, industrial building, school or clinic, then choose **Design wings**. A new design starts with the building’s existing layout as a guide. A saved custom design opens exactly as you left it. To begin from a different shape, choose **Improve & expand** first, pick **Block**, **L-wing** or **Courtyard**, then choose **Design wings**.

- **Move a wing** by dragging it across the site, either on the 3D model or on the small site plan. Click a letter to select a wing hidden behind another. The plan snaps to a 16 × 16 grid within the site. Wings may touch and must stay inside the lot.
- **Resize** with the four white roof handles or use the Width and Depth buttons. Drag the **Floors** slider or use its buttons to set 1–24 floors on the selected wing. The building, floor area and project cost update live.
- **Add wing** uses free space for up to six wings. Shrink an existing wing if you need room. **Remove** deletes the selected wing from the draft. Keep at least one wing.
- **Top view** looks down into the site. **Center** returns to the building. Right-drag to orbit or drag empty ground to pan. **Lot options** keeps your plan and returns to the expansion and upgrade controls. Choosing a preset there replaces the custom plan.
- **Undo** and **Redo** step through the draft. Right-click during a drag to cancel that movement. **Reset** returns to the starting plan. Press **Esc** or the close button to discard the draft. **Apply** charges the displayed price once. On imported maps **Replace** removes all mapped structures assigned to the address.

More floor area can add space for residents or jobs. A design must fit the existing residents and workers of a custom building. A building under construction shows its proposed finished shape in the editor and follows the normal construction schedule afterward. Parks and utilities use their outdoor layout controls.

### Paint inside an existing lot

Press **0**, select a building and choose **Design wings → Paint site**. Paint on the map or drag across the small plan. Both views use the same 16 × 16 grid inside the existing lot boundary. **Top view** helps you reach ground behind the building.

- Choose **Building** to add floor space. Use **Extension floors** to set the height of all painted additions from 1 to 24 floors. The lettered wings keep their own heights. To free space under one of them, select **Edit wings** and shrink or move it.
- Choose **Parking** and drag across the grass. **Auto** fits as many bays as possible in either direction. Choose **Across** or **Along** to set the row direction. Only complete bays count. Drivers use accessible bays once you apply the design.
- Use **Paving** for a walkway or **Grass** to restore green space. Painting over an addition replaces it. The editor keeps the existing building’s occupied homes and jobs in mind before allowing a reduction in capacity.
- **Rectangle** fills between opposite corners. **Brush** draws a continuous line. **Fill open** applies the selected material across the free land while keeping buildings in place. Each stroke takes one undo step. Right-click during a drag to cancel it.
- Check floor area, parking count and price before **Apply**. **Esc** discards the draft. **Lot options** returns to the wider improvement controls. Choosing a new layout preset replaces the entire custom design.

Open **Build → Fusion-Master → Tour.html** to see the additions and parking on a 3 × 3 hospital site.

### Build public parking

Choose **Roads → Parking**. Pick Surface or a 2, 4 or 8 deck preset, adjust the floors and price, then drag a rectangle against a road. A surface lot has one level. Surface lots hold six cars per tile. Garages have two to eight levels with three spaces per tile on each level, including in existing saves. The other row makes room for the ramp. Drivers use the lowest available level for their stay, then take the stairs to street level and walk to their destination. They walk back and drive down to leave.

Select an upper level and choose **Watch arrival** or **Watch departure** to follow a visitor. If that level has no upcoming trip, the camera follows the next one elsewhere in the garage.

Select the facility to see a live count and switch levels. Gold spaces hold a car. Mint spaces are free. Click a gold space to see the driver or choose **Watch arrival**. Change the price from free to $30 per visit. Adding floors costs the difference in construction costs. Removing an empty top floor gives no refund.

Car commuters can park within ten connected road tiles of their destination, including buildings without painted parking. The daily plan considers available spaces, each driver’s price limit, road distance and a clear walk to the entrance. The city collects fees on arrival. Projected receipts reflect today's current bookings, while city parking receipts track money collected across all sites. Changing a price or the street layout replans the schedule.

## Residents

### Meet the people in your city

- Press **L** or click **Street life** above the minimap. The camera moves in close and follows someone on foot. Press again to find a vehicle. Pan to stop following, right-drag to orbit, or press **H** for the city view.
- Press **0** for Inspect, then click a moving person or vehicle. **Space** pauses the scene, which helps on a busy road. You can also scroll in from downtown and pick someone without pausing.
- A pedestrian or driver shows their name, age, occupation, home, current activity, current need, happiness, health and leisure. **Daily routine** opens their schedule. **Household** opens that resident’s budget. **Follow** moves with the selected person or vehicle while it remains in the street simulation.
- Click **What affects happiness?** to see the weighted score. The home neighborhood supplies 60%, health 20% and leisure 20%. A long commute, unemployment or a missing school can reduce it. A small personal adjustment gives each resident an individual outlook. Friends and partners add up to eight points. The final score stays between 0 and 100.
- Click a home, shop or workplace. Choose **Residents** or **Meet workers** to open the roster. On mixed-use lots the **Residents** and **Shop staff** tabs switch between the two groups. Click a name to see their profile.
- Click a bus to see onboard passengers, line demand and stops. **Meet a rider** on an occupied bus opens a profile for someone aboard that vehicle. An empty bus offers **Watch boarding** for the line. Parked cars show the driveway or street where they are parked. Click a boat to begin a harbor tour.

#### What the street view represents

Each resident has an ID, a home, a daily schedule and a household account. The street renderer reuses a limited set of models. Following a scheduled journey lets you track a specific person, while the wider street scene shows a sample of city activity. A recycled model cannot replace the person in an open profile. A passenger follows a particular bus or train with a door position, seat and destination stop. The view switches between the street and the interior during the ride. At close range, buses show silhouettes for occupied seats. Dense crowds can share a queue position, and the renderer hides overlapping figures. Streets without a complete measured route use the underlying grid where possible. When no continuous path exists, the profile reports the gap. Occupant rosters show who lives or works at an address, how many are there now and what each person is doing.

### Follow a resident through the day

1. Press **L** for a street tour, or press **0** and click a pedestrian or driver. Choose **Daily routine**. You can also press **P** or pick a resident from a building's occupant list.
2. Pick someone with a commute. Select **Follow out** for the trip to work or school, or **Follow home** for the return. If that journey is underway, the camera joins it. Otherwise the clock advances to the next departure. A trip that has already finished may take you into tomorrow.
3. Watch the time at the top of the screen. Compare the resident's destination, travel mode and journey time with the routine. Pan to leave the follow camera. Use **Space** to pause.
4. Toggle **Fast days** when you want to see construction and growth over several dates. Switch it off to follow individual trips. The city advances at midnight. Households settle bills every 30 game days.

**Check a one-way commute.** A driver needs a way to reach work and get home. If a one-way street or pedestrian zone cuts off one direction, commuters can walk or take transit. Add a connecting road to give them a way back. The profile shows separate outbound and return times when the game has both routes and their durations differ. Large networks can use a single estimate for both trips.

**N** changes the lighting. Under **Esc**, switch **Fixed lighting** to **Sun follows clock** to synchronize daylight with local time. At the default day length in city view, one real second advances the clock by one game minute. Click the clock or open **Esc → Day length at 1×** to choose 4, 12, 24 or 48 real minutes per game day. The default is **24 min**. Your choice is remembered on this Mac and turns off **Fast days**. **Fast days** advances one day per second at 1×. Inspecting a traveler slows the clock for close-ups.

### Meet friends and follow a day out

1. In Port Azure, press **P → Find an outing** in the morning. The game looks for a resident with both walks still ahead of them. You can also select any resident and open **Friends & plans**.
2. Each scheduled outing shows the full window from leaving home to returning. Click the time to locate the shop or park. **Follow** moves city time to departure. **Join walk** joins a trip in progress. At the destination, **Walk back** skips to the return walk. Starting a later trip can skip an earlier one.
3. Look for a water bottle on a park walk or a grocery bag on the way back from a shop. Shoppers can enter accessible store interiors. Park visits use the outdoor park location. The street camera follows walking legs with a clear path. If the path is blocked, the schedule can still advance.
4. Revisit **Friends & plans** after several simulated days. Each contact shows a relationship score and where they last met. Click a contact for their profile. **Happiness** shows the contribution of relationships.

#### How relationships change

People meet through shared homes, overlapping shifts, school, shopping and leisure. The daily simulation continues without the camera. An observed conversation of at least 1.25 animation seconds can also improve a connection once per day. Pausing does not count toward that time.

Each person can remember four contacts, with one place reserved for a live conversation. Friends start at 30 points and close friends at 60. Compatible, unpartnered adults from different home addresses, no more than 15 years apart, can become partners after at least nine days of contact and 78 points. Scores start to fade after a week apart. A person moving away removes their connections. Relationships add up to eight points of happiness. Partners keep their own homes and budgets.

The game saves shared connections once per pair. Earlier saves can start with acquaintances based on the current city. The simulation plans optional visits from age 14 around the main trip, allowing for return walks, service schedules and health needs. Shopping and park visits support leisure. Shopping uses the existing household spending model without a separate checkout charge.

### Explore housing and mixed-use buildings

1. Start in Port Azure. Press **F → Find mixed-use**. The camera moves to a building with apartments over shops. Compare the sale estimate and rent for one home with the number of people and jobs on the entire lot. Click **Shop staff** to meet someone who works there.
2. Return to **F → Find mixed-use → Household budget**. Follow the money from gross income to take-home pay, housing, living expenses, transport and savings. Click **Members** to see who lives there. Select any member for their daily schedule. For an owner, the detail view also splits the mortgage into interest and principal.
3. Press **F** and switch between **Prices**, **Rents** and **Stress**. Click a home to investigate. Toggle **Rent assistance** to compare the cost to the city with the change to a renter’s budget. Hover over the chart points to compare months as the year unfolds.
4. Select a worker and compare the route shown under **Daily routine** with their household's transport costs. Try the transit pass in **T** and check the same budget again.
5. Press **2 → Mixed-use** and pick the income tier. Use **Build preview**, then zone empty land along a connected, serviced street. Press **J** to follow construction. The first completed level makes room for 18 people and six jobs. Larger buildings can reach 66 people and ten jobs.

## Inside buildings

### Inspect a building and its services

With the **Compact HUD**, click a building to open its floating card. **Pin** one address and click a second to compare them. Select **Activity** for staff and deliveries or **Access** for nearby transit. Choose **Details** for the full inspector described below. [Street inspections and alert history](STREET-SURVEY.md) covers the new maps and supply view.

Press **0**, then click a building. The outline marks the selected structure. Each row with a chevron opens a related view. Click **Filled jobs** or **Worker happiness** to browse individual workers. Select **Design** or **Level / potential** for building details. **Traffic**, **Land value** and **Pollution** open local maps.

Click **Road**, **Power**, **Water**, **Park**, **School** or **Clinic** to check that address. The view marks the lot in turquoise and an available facility in gold. Utilities share supply across a network, so the panel shows its total load and the nearest contributing plant. Imported districts may receive supply from off the map. When a service is missing, use the construction button to open the corresponding tool. **Back to lot** restores the previous view.

### Explore a building

On a generated block, look for **Surveyed** beside the floor count. Compare the [ground floor](images/inside-CourtInterior.jpg) with the [upper storey](images/inside-CourtUpper.jpg). The courtyard remains open on both levels. A driveway can pass below upstairs rooms, so the number of selectable rooms can change between floors. The [street-facing wall on a bend](images/inside-BendInterior.jpg) follows the building’s surveyed frontage.

The game fits furnished rooms inside the walls and keeps a connected route to each door. Narrow buildings may have a lift alone. Very small sites that cannot fit a usable room and circulation space retain the schematic layout. Hand-designed wings and Paris’s custom buildings keep their existing plans.

1. Press **0** and click a completed home, workplace, school or clinic. Choose **Floor plan** or press **O**. Use the plus and minus buttons or click the floor slider. Click a room in the diagram to inspect it. **Wing** cycles through the wings. Without a person the view changes immediately.
2. Select **Find someone inside** or open a resident profile while the person is indoors and press **O**. The gold dot tracks that person. Choose **Walk all wings** for a circuit. Click a room, floor or **Wing** during a walk to queue the next stop. A new selection replaces the queued stop. Choose **Stairs** or **Elevator** for an upper floor. Click the gold timeline to stop at a particular moment. Use **Play** to continue or **Replay** to start again.
3. Hold **Q / E** or drag with the right button to orbit. Scroll to zoom, press **F2** to hide the controls and **Esc** to return to the map. **I** opens the activity close-up when available.
4. For a scheduled commute, use **Follow out** or **Follow home** from a profile. The camera stays with the same person through departure, street travel and arrival at an accessible building. Use **Skip** to finish the indoor part. In a mixed-use building, a resident employed downstairs can travel directly between home and the shop.

The cutaway generates a plan from the building type, dimensions, height and wing layout. The real maps provide exterior geometry. Actual private interiors are unknown. **Adapted fit** means the plan uses adjusted dimensions to fit doors, stairs or an elevator. The displayed measurements describe the original shell. Scheduled trips enter at the main lobby and continue to the assigned room. Household members share a home assignment. Work and school assignments are individual. The allocation takes floor area and eligible storeys into account. Exploring another room does not move a household or change a job.

The game connects wings with generated underground passages and short platform lifts. These are visible in cutaway. The stairs and elevator buttons control ordinary floor changes. Every wing drawn with the wing editor has a plan. Small patches of painted building surface can be too small to form a separate room. Mapped buildings can have up to six inferred sections within one footprint.

You can follow one person through the building while other occupants walk and talk on the current floor. Preview playback has its own controls. Scheduled entrances and exits synchronize with the city clock at the doorway. The camera switches between the street, cutaway and activity scenes. Parks, monuments, unfinished sites and transit stations do not all have playable interiors.

### Visit an occupied floor

1. Press **P → Busy floor** in the starting city, or try **Cities → Original cities → Crossbay**. The shortcut finds an occupied floor at the current time. Leave the city running at **1×** to watch people move. Press **Space** to pause them.
2. Click a person in 3D. The card shows their room, current activity, happiness and need. **Profile** opens their full record. **Follow** puts you in their assigned room with the other occupants. Click another room or **Wing** to start a walk.
3. Choose **People** at the lower left to browse everyone scheduled on this floor. White dots on the plan show the people drawn in 3D. The gold dot tracks the person you are following. Scroll to zoom and hold **Q** or **E** to turn the camera.
4. To choose a specific building, press **0**, click its roof and press **O**. Explore other floors or wings. Try a school at midday and an apartment building at night.

The floor plan shows up to 32 other people on the current floor, subject to space around furnishings and the doorway. A room can have more people in its list than fit safely on screen. Their attendance comes from the daily schedule. Short walks and turns within the room are animated locally. The stairwell, elevator and passage follow one person at a time. The separate **Inside** activity close-up stays focused on that person.

#### Watch a conversation

Click a person under a speech bubble to frame the pair. Their card shows who is speaking and listening. Click **Chatting with** to switch to their partner. Use **Space** to pause and **Q / E** to orbit. Close the card to return to the original view.

People talk when their schedules put them in the same room and they can see each other nearby. These conversations play out on the visible floor. The selected tour leader follows the route you choose. The card shows the relationship and strength between the two speakers.

### Try a wing tour in Crossbay

Save before switching cities. Open **Cities → Original cities → Crossbay → Start Crossbay**. This start includes three furnished courtyard sites, one mixed-use and two commercial. A previous save keeps its own street and site plans.

* **P → Visit wings** starts a round trip with an occupant. Watch them leave their room, take the lift to B1, cross the passage and come up in another wing. The tour returns to the starting room. Press **Space** to pause the city if you want to keep the next scheduled departure from interrupting your tour.
* **P → Watch parking** advances city time to an upcoming arrival. Use it in the morning. It favors a driver going to another wing and a space away from the destination when one exists. Stay with the driver through the parking maneuver, the walk and the indoor trip. A building without painted parking has no such arrival.
* **P → Follow transfer** follows a commute with changes between bus, regional train and metro.
* Open **Build → Fusion-Master → Tour.html** or **Tour.html** beside the app to see each view.

## Transit

### Run trains and buses

The two subway systems have separate line lists, construction tools, costs and fares. Both can serve the same neighborhood.

| Key | Network | What to try |
| --- | --- | --- |
| **Y** | Atlas Rail • **S1–S4** | Choose **Subway**, select a line and click **Fit line**. Try a shorter interval between trains. Compare commuters, waiting passengers, monthly fares and operating cost. |
| **Y** | Atlas Rail • **R1–R4** | Choose **Regional trains**. Use the station arrows and **Locate station** to inspect an elevated route. **Suspend** and **Resume** let you compare service levels. |
| **U** | [Paris rail](PARIS-RAIL.md) • real Paris | Open **Greater Paris / Regional map** for Métro, RER, Transilien and TER. Choose **Visit in 3D** to build in a suburb. Click a train and choose **Follow in 3D** for a passenger round trip. |
| **U** | Streets Metro • **M1–M6** | Choose a line and place stations on dry streets. On a real map you can create your own M lines alongside the initial Atlas services. |
| **V** | Buses • eight routes | Choose a route and click connected streets to create a loop of up to 24 stops. |

For player-built service on either rail network, choose an empty line and click streets in station order. Service needs at least two stations and supports up to 16 per line. Atlas lets you choose intervals of 4, 6, 8, 12 or 20 minutes. Streets calculates intervals from the route and fleet. Each panel has a shortcut to the other and a button to meet a rider on the selected line.

On **U**, select M1 and click a station number to zoom in. Click a train to select its line. Hold Shift to edit a station under a train. Each M station costs $3,500 plus $8 per lot of new track. Click an existing station on the selected line to remove it, or use **Command + Z** to undo an edit.

Expand **Streets Metro** and pick a station number, or expand **Atlas Rail** and use the station arrows on a subway line. Choose **Elevated** or **Underground** for that stop. The track changes level between stops. New stations inherit the level of the last stop. The first stop on a new line starts underground. You can undo level changes with **Command + Z**.

Close the planner to see elevated trains, platforms and riders above the streets. Tunnels show only their entrances in the city view. Try M1 stops 2 and 4 in a new Port Azure, or S1 stops 2 and 3 on the Paris real map. These routes are simulated. Saves from before station levels were added keep their subways underground until you change a stop.

Choose **Watch boarding** to follow a booked passenger. At a station, the arrow on each departure board points to the terminal number. The countdown switches to **NOW** while a train serves that platform. Riders use the escalator on the way in and the stairs on the way out. Where the crossing leaves too little space for a flight, the station uses a lift. Open the subway planner to see passengers below ground.

At night, look for illuminated handrails, warm carriage windows and white headlights on the leading cab. The rear lights are red. On elevated stretches, the street passes under steel girders and stone arches.

Where the line changes level, trains descend between retaining walls and enter a tunnel below street level. On straight avenues, traffic can split around the ramp and rejoin over the tunnel. Leave space for the approach between buildings and intersections. If it does not fit, move the station or keep it underground. You cannot build across an elevated metro. When loading an older route that lacks room for a safe approach, the affected stops go underground.

Residents compare access walks, waiting time, riding time and transfers. A trip can use one, two or three services. The scheduler reserves the entire chain together in each direction. The return trip reverses the lines and follows the correct direction around one-way bus loops. Each service counts its own boarding. The household pays one fare at the higher rate and a transit pass waives it. Network upkeep continues. An edited or closed line can change the next travel plan.

### Watch someone take a trip

1. In **Port Azure** press **V**, choose line **1**, then **Watch boarding**. The game moves to the next departure and follows a resident to a bus door. **Space** pauses the action. Look for the name, stop numbers, vehicle and seat in the street panel.
2. Once aboard, choose **Watch exit** to move to the destination stop. Keep watching as the same person steps down and walks to their destination. **Daily routine** shows their schedule. **Follow home** joins the return trip.
3. Press **U** for Streets Metro or try **Cities → Real maps → Tokyo** and press **Y** for the subway and regional trains. Choose a line with regular riders, then **Watch boarding**. The view switches automatically as the train enters or leaves a tunnel.
4. On a resident profile, **Watch boarding** follows that person at their next scheduled stop. All these shortcuts advance city time. Going past midnight advances the date and the simulation.

Each departure has a fixed number of seats. A rider keeps their seat until they exit and another rider can take it at that stop. When the preferred run fills up, commuters can leave for work earlier or wait longer for the ride home. The route panels show live queues and onboard counts. Regular riders count people, while daily boardings count both directions.

### Follow a connection

1. Start in **Port Azure**, press **P** and select **Follow transfer**. The shortcut looks for a trip with two changes first, then a trip with one. It advances city time to a suitable boarding. Watch the resident step aboard. The highlighted line in the corner changes when they leave for their connection.
2. Choose **Watch transfer** to jump close to the first exit. Watch the resident walk between platforms, then choose **Watch boarding** to move ahead to the second departure. If there is a third service, use **Watch transfer** and **Watch boarding** again. **Watch exit** takes you to the last stop. The shortcuts advance the simulation, including the date when necessary.
3. Try the same controls in **Cities → Real maps → Tokyo**. The daily route shows walking in teal, the connecting walk in gold and the rides in line colors. Available trips depend on the current streets, services, schedules and seat capacity.

### Take three rides with the same person

Save your current city before starting another. Pick **Cities → Original cities → Crossbay → Start Crossbay**. Press **P → Follow transfer**. West-side commuters can take Bus 1 to the station, walk to regional train R1, cross the river, then walk to metro M1. The return trip reverses that order. The line strip, rider profile and seat number update at each change.

The new city uses regular streets and schedules. You can extend a line or add a direct train and see who changes their route. When a full itinerary cannot be booked, the game can fall back to walking. The system does not rebook missed departures in real time.

### Visit a room or ride inside

- Follow a passenger into a bus, metro or train. **I** or **Outside** shows the exterior. Use **Inside** or **I** again to return to the vehicle. The camera follows the rider back onto the platform when they alight. The game switches from a street entrance to the platform level without simulating stairs or lifts.
- Press **P → Meet a resident**. While they are home, at work or at school, choose **Inside**. A followed resident can enter automatically at the end of their trip and return to the street at their next departure. Use **Q / E** or right-drag to look around. **F2** hides the interface.
- The furnished **Inside** close-ups use shared layouts for each activity. **Floor plan** opens the building-specific view. Bus and train seats use the actual departure manifest.
- Walkers start and finish at a reachable frontage. The route checks building outlines, reserved lots and corners with shoulder clearance. On a blocked path the game tries nearby detours. A trip with no safe route can be unavailable for street following. The schedule still advances. Crowds use spacing and visibility limits, without full pedestrian physics.

## Streets and parking

### Watch the street

Leave **Fast days** off and select **1×**. Zoom toward a busy road until **Street pace** appears beside the clock, then move a little closer for the full effect. You can watch an entire block without selecting anyone. Click a walker or driver with **0** to inspect their trip. Use **Skip wait** to advance city time when a selected traveler is waiting at an entrance. Close the trip and zoom out to resume your chosen day length.

The whole city clock slows together so cars, pedestrians, parking and transit connections stay on schedule. Cars take tight bends more slowly and walkers adjust their steps to their stride. At full street zoom, 1× advances 1.25 city seconds per real second on both imported and generated maps. Passing traffic no longer changes the clock. Following a person or riding transit can still adjust playback to the current activity. **Space** still pauses, and **3×** and **8×** speed up the action.

### Watch rush hour

Press **Shift + T** in Port Azure or choose **Tab → Traffic**. At 08:30, follow the red approaches back from a busy junction. Green roads have spare capacity. Amber roads are slowing down. The percentage counts road tiles at 60% congestion or higher. The layer refreshes every five game minutes. Click a road for the current reading. Compare the same street at midday, 17:30 and overnight.

Press **Shift + T** again, zoom in and click a bus. The card shows signal waits, queues and the extra travel time on this circuit. In the line panel, point to a stop for the next arrival. An occupied bus keeps its passengers aboard during a hold. **Shift + L** takes you to a junction.

The street network estimates queues from workplace routes, road capacity and car use. The model updates with the city and applies a daily demand profile. Nearby cars also react to other vehicles and pedestrians. Buses use forecast road delays and the signal cycle across the whole map. A brief obstruction caused by one locally drawn car does not reschedule the entire line.

### Watch a junction

**Shift + L** takes you to a nearby signalized intersection. Press it again to try another one. You can also hold Shift while clicking **Street life**. The shortcut keeps a paused game paused. Otherwise it selects **1×** and turns **Fast days** off. Try the morning commute in Port Azure. Press **0** and click a car to see what it is waiting for or follow it through a turn.

Close to the street, cars brake for red lights, stop for people in their path and queue behind other vehicles. Signal phases use the city clock. Green lasts 12 city seconds, amber lasts 2.2 seconds, and both approaches stay red for 1.8 seconds before the other direction gets green. Drivers too close to stop safely on amber can clear the intersection. A driver checks for a crossing or a blocked exit before proceeding.

Citywide queues and bus timetables stay active at every zoom. Individual nearby cars can regroup after a camera jump or a reload. Through traffic adds non-resident trips at commute hours without adding households or jobs. Traffic lights on imported maps use the road geometry with simulated timings.

Run `bash Tools/mac.sh flow` to check rush hour against the overnight baseline, verify stop times and green departures across a day, and compare a bus at two zoom levels. Add `-recordStreet` to capture its approach, stop and restart at 30 fps.

For a repeatable driving test after building, run `bash Tools/mac.sh junction`. It checks queue spacing, crosswalk priority, the stop line, release on green and live traffic. It uses a separate diagnostic save folder. Add `-recordStreet` to write a 30-second sequence of frames at 30 fps.

### Watch a driver park

Curbside spaces are assigned along eligible straight streets. The game leaves subway entrances and regional rail approaches clear. During street follow, scenery immediately between the camera and the selected pedestrian or driver fades around them. Hold the right mouse button and drag to choose another angle.

Press **0** and click a building with painted parking. The **Parking** row shows how many spaces are occupied out of all marked bays. Open it to see a live plan. Gold bays hold a car, mint bays are available and red bays lack access. Pick a gold bay or click a parked car on the map to see who uses it.

- **Watch arrival** advances city time to a driver entering the site. Follow their car into its bay, then follow the same person walking to the entrance. **Space** pauses the trip.
- **Watch departure** follows a resident walking back, getting into their car and backing out. The bay becomes free as the car starts moving. These controls can advance to the next day.
- **Edit parking** opens the site designer. Start with a row along the street. Use **Paving** to connect inland rows to the road. Leave room for turns and a clear walk to the door. Red dots on the plan mark blocked spaces after you finish a stroke.

Travel schedules determine demand. An empty lot can mean that people are away, walk, take transit or have no trips scheduled there. Cars can stay at home overnight. Employees and visitors can reuse the same bay at different times of day. When a painted lot fills up, drivers look for a marked curb space or a free bay at another property within ten connected road tiles. They park, walk to their original entrance and return to the same vehicle.

- **Watch street** and **Watch other lot** appear when a matching trip is scheduled. Both advance city time. A selected visitor’s car shows the walk distance and destination. **Watch departure** follows the return walk.
- The count at the top is live and belongs to the physical lot. The daily totals below the plan cover drivers who could not park on site. **Missed** means no reachable space was available for the visit. The driver can double back along the road and the trip ends at the usual street endpoint.
- Daily planning gives each property’s own drivers first choice. Visitors can use the remaining intervals. Drivers need a walkable route and enough time in the bay for the whole visit. Street parking uses marked straight sections of local roads. Intersections, bridges, transit stops and driveways stay clear.

## Economy and services

### How the economy works

**Households.** People at an address share a budget by unit. A newly built detached house has one account. Apartments normally group two or three people. Household membership represents co-residence and does not model family relationships. Income includes wages, pensions and support. Residents pay tax, living costs, housing and transport. Every 30 game days, each established household settles its bills. Savings can cover a deficit. Missed payments build up as unpaid bills or outstanding principal. Financial stress discourages further move-ins.

**Property.** Prices are fictional estimates per home in game dollars. Floor area, building type, income tier, land value, access to jobs and transit, parks, education, waterfront, utility supply, traffic and pollution all matter. Demand and vacancy influence both prices and rents. An edit can move the estimate immediately. Each month, the underlying price moves one fifth of the way to its target, with a change limit of 2.5% or $1,000, whichever is larger. The 12-month chart uses an average weighted by housing units.

**Ownership and aid.** A new owner finances 70–85% of the initial price with a fixed payment based on a 30-year loan at 4.8%. Changing appraisals affect equity and upkeep. Renters earning under $5,000 net per month can receive up to $450 toward rent above 30% of take-home income. The city budget uses a compressed scale of one city dollar per $250 in combined household aid, rounded up.

**Commuting.** Driving costs depend on commute duration. Bus, subway and regional rail have different household fares. A through trip costs the higher of the two fares. The household pays once. The citywide subway total combines S and M riders, while each operator reports its own revenue. Property values reflect subway access once even when both networks serve the same address.

### Workforce and efficiency

Press **0** and select a workplace. Click **Staff hired**, **Filled jobs** or **Retail jobs**. From the hospital dashboard choose **Staff roster**. You can also select the name of an employed resident on their profile.

**Team** shows today's scheduled hours and current status. Filter to **On duty** to see who's at work now or **Absent** for the day's missed shifts. A person whose shift has finished still contributes to today's output.

- **Record** shows occupation, qualification grade, shifts of practice, monthly salary, scheduled hours and fatigue. Trainees become trained after 30 completed shifts in their field and senior after 180. New workers start with a simulated amount of prior experience based on age and resident ID. A change of field starts training over. Each grade adds 3% of base pay to monthly income.
- **Attendance** covers today and the previous 29 days, including any previous employers. Hover over a cell for its age and status. A medical visit replaces that day's shift. Strain builds by one point per worked day, plus one for night work and one per 45 commute minutes. At 55 points the next shift becomes a recovery day. Time off removes up to 42 points of strain. Medical and recovery leave are paid.
- **Impact** shows the worker's effective minutes and contribution to the whole building. Eight hours at full efficiency equals 480 effective minutes. Actual shift length stays at eight hours.

#### Managing a workplace

Select **Team → employee → Manage** to preview satisfaction, daily resignation risk, shift output and the building estimate. **Apply** recalculates the current simulated day, including schedules and hospital queues. **Cancel** discards the draft.

- Pay changes range from −30% to +50% of standard salary in 5% steps. Standard pay includes grade and applicable shift premiums.
- **Auto** uses the normal rota. Fixed eight-hour shifts start at midnight, 08:00 or 16:00 in hospitals and 06:00, 08:00 or noon elsewhere. Concentrating clinicians on one shift can leave another uncovered. Rooms still limit simultaneous treatments.
- Training takes 20 percentage points of output for up to five worked shifts. Each earns five extra practice credits. Leave pauses training and reaching senior grade ends it.
- **Fire** requires confirmation and switches hiring to manual. **Hiring → Find candidates** lets you review a local job seeker or transfer someone from a connected employer. The old workplace can refill the vacancy according to its own hiring mode. Transfers retain practice in the same field and reset contract terms. Automatic hiring resumes when selected.
- **Hiring** shows average satisfaction, staff at risk and cumulative resignations, dismissals and outgoing transfers. Satisfaction reflects salary versus base pay, contract adjustments, fatigue, night work and training. Below 60, each three missing points cost one point of productivity. Below 48, a daily resignation chance rises to a maximum of 15%. Dismissed employees and those who quit wait three days before taking another job.

#### Reading efficiency

**Efficiency** compares the whole day's expected work with every position filled at full output. Vacancies and absences each cost one full shift. A trainee loses 15 percentage points, a trained employee loses five and a senior loses none. Fatigue includes accumulated strain, travel, health and night duty. Each four points of fatigue cost one point of output. Each 2% of pay below the employee's income-tier base costs another point, capped at ten. The game totals the remaining output and divides by all positions. Four full shifts out of five positions give 80% efficiency, even after everyone goes home.

Shops and factories can fill up to 18 orders per effective shift, subject to stock and demand. A hospital chooses a clinician by specialty and productivity. Each full ten points below 90% productivity adds five minutes to treatment. School reports show full-lesson capacity at 24 pupils per effective teaching shift. Parks and utilities carry unfinished maintenance hours into the next day. These last two measures do not change school enrollment or utility grid supply. Select **Operations** for historical efficiency, payroll and service figures.

### Inspect staff and patient visits

Clinicians commuting across midnight walk or drive because transit bookings are limited to a single day.

Press **0** and select a hospital, medical center or clinic. Choose **Patient care & wait times**.

- **Overview** shows the city clock, duty coverage, queue, occupied treatment rooms and beds, critical cases and ambulance use. Average and longest waits count arrival to treatment for visits started since midnight. Zero waits count. A dash means no one has started yet.
- **Patients** lists overnight patients and the new day's schedule. Select a name for their timeline, or open **Patient timeline** from the resident profile. Times with a day offset cross midnight. Future times are projections. The delay clock starts when the patient requests help and stops when treatment begins. The queue clock measures only time after arrival. Both clocks stop during treatment.
- **Shifts** shows the midnight, 08:00 and 16:00 teams. Each room has three eight-hour positions. Recruitment fills day, evening and night in rotation. A facility needs three hires to cover all shifts. A gap stops new admissions until the next staffed shift. A treatment in progress continues through handover.
- **Staff roster** shows individual schedules. Open **Operations** for payroll, absences, demand, late care and previous periods. Use **Staff hired**, **Filled jobs** or **Retail jobs** to open a roster from another workplace. A school shows seats, attendance, unplaced pupils and graduates. Shops and factories track modeled demand, stock, sales, costs and operating profit.

#### How the simulation handles care

The service district determines the destination. Critical calls reserve the first available ambulance. Each dispatch includes the drive out, six minutes at the scene, the return drive and ten minutes to prepare for the next call. Travel times use road distance and local traffic. Patients in the waiting room get priority by severity and then arrival time. A patient who needs a bed keeps waiting when the ward is full. Other patients can use a free treatment room. Each room adds two beds. Critical cases and some urgent cases stay in a bed through recovery.

Each shift starts with a generalist. Experienced clinicians in additional rooms specialize in trauma, pediatrics, geriatrics or acute care. When more than one clinician is free, a specialty match has priority and adds two recovery points at discharge. A generalist can still take the case. Departments share rooms and beds. The patient timeline names the admitting clinician.

The following numbers are game balance settings. Hospital demand uses daily probability draws. Critical and urgent cases can displace a shift or school day. Clinicians are exempt from these draws. Routine appointments are for adults without a shift.

| Priority | Treatment | Delay allowance | Health loss after allowance |
| --- | ---: | ---: | --- |
| Critical | 90 min | 20 min | 1 point per 3 min, up to 85 |
| Urgent | 45 min | 60 min | 1 point per 12 min, up to 40 |
| Routine | 30 min | 120 min | 1 point per 30 min, up to 15 |

The timeline shows delay effects as the clock advances. The city settles health changes at midnight, including the benefit of completed care. Delay can extend recovery and raise mortality risk for critical cases. The population model replaces a deceased resident with a newborn. Queues, dispatched vehicles, treatment and occupied beds carry over. City edits recompute the day's plan, preserving commitments from earlier days.

#### Reading the operations report

**Plan** forecasts the current simulation day. **Day**, **Month** and **Year** show the most recent completed period, using the city's 30-day months and 360-day years. Reporting begins when the facility opens or an older save is imported. School capacity uses 24 seats per employed teacher. Graduation counts attendance on the last school day before age 18. Commute, health and night work contribute to fatigue. Household income and workplace payroll share a salary calculation.

Commercial demand is a district estimate. Each sale uses one stock unit. Payroll, deliveries and overhead reduce profit. A business with negative cash closes for 14 simulated days before reopening with fresh capital. Business cash is separate from the municipal budget.

## Events and scenery

### Match days and events

Build a stadium with **5**, connect it to a street and wait for construction to finish. Open **Overview → Stadium → Match** or inspect the stadium and select **Match day / Watch game**. Games take place every third city day at 18:00. Gates open at 17:15. After two 45-minute halves and a 15-minute break, fans leave over the next half hour.

Use **Entrance** to watch the crowd, **Pitch camera** to follow play and **Traffic map** to see the load on nearby streets. The advance buttons, **Next attack** and **Skip to full-time** move the whole city clock forward. Normal play, pause and speed controls work during matches.

The theater opens every other day at 19:00. The cinema screens a film daily at 18:30, the casino holds a gala at 20:00 and the museum runs a gallery tour at 14:00. Inspect any completed, road-connected venue and choose **Events & tickets**, or select **Events** in the city overview. The panel shows admission prices, attendance, gate receipts and traffic.

#### Follow a resident

Select **Walk**, **Car** or **Metro** to follow someone from home. Choose the same mode again during the event to follow that person back if their trip is still available. These controls advance the whole city to the next trip when necessary.

Adults need time for a round trip around work, errands and other commitments. Each resident can attend one ticketed event per day. A direct metro line needs stops near both ends and seats in both directions. Drivers look for parking within ten connected road cells of the entrance. Residents who miss out can walk if distance and time allow.

#### Follow a regional visitor

Choose **Visiting cars** or **Rail visitors** to see a visitor’s name, origin, ticket or seat, and travel reservation. Choose the same mode again during the event to follow that visitor out of town. The trip starts and ends at an outer road or a regional rail terminal. Travel beyond the map is simulated.

Visiting drivers compete with locals for public bays, pay the posted rate, walk to the venue and collect their car afterward. An R line needs an outer terminal, a stop within ten blocks of the venue and seats available in both directions. Visitors leave in time to finish their return trip before midnight.

The city receives the admission price when each attendee enters. The budget lists ticket receipts separately from projected recurring income. Regional visitors do not count toward housing, employment or resident population.

#### Import a real fixture on Mac

Use a [football-data.org](https://www.football-data.org/client/register) token in the environment variable `FOOTBALL_DATA_TOKEN`. From the project folder run `python3 Tools/fixture.py 583`, replacing 583 with your club’s [team ID](https://docs.football-data.org/general/v4/team.html). The script checks the next 90 days for a home game. To use a saved team matches response offline, append `--file matches.json`.

Then select **Import next fixture** on the stadium panel on a day without a home game. One fixture per city can be pending. It runs tomorrow in city time and shows its real date. Local kickoffs outside 09:00–20:00 move to 18:00 so trips finish before midnight. The simulation supplies the play and score. Import again for later matches.

You can also put a single fixture in `~/Library/Application Support/Harbor Works/Tidehaven/fixture.json` without an account. Use names up to 12 characters and minutes since midnight. For example

```json
{"home":"Harbor","away":"Vale","date":"2027-05-22","minute":1080}
```

### Street names and photo buildings

In any of the seven **Real maps** city centers, press **0** for Inspect. Zoom in and tilt down toward the streets. **X** or **Settings → Street names** toggles labels. Click a road to see its mapped name. The building inspector shows a nearby named street. The offline survey has gaps and does not include house numbers.

### Architecture studio

Press **0** for Inspect, click a completed building such as **Rowan Works** in Port Azure, then choose **Details → Studio**. If the inspector is already open, click **Studio** directly. The wall selector at the top cycles through the front, right, rear and left of a generated building. Surveyed buildings use numbered walls because the footprint can have many sides.

**Apply before changing walls or tools.** The top selector opens a different wall and discards an uncommitted preview. In contrast, **Next wall** moves the photo you are currently fitting. Reopen Studio to add another elevation. The newest wall design sets the shared roof.

#### Photo

Choose a method based on what you want to see from the street.

| Method | When to use it | What you need |
| --- | --- | --- |
| **Luna** | A low-cost 3D facade with repeating bays, doors and balconies | OpenAI API access to GPT-6 Luna |
| **Sol** | Distinctive entrances, curved balconies, arches and decorative details | OpenAI API access to GPT-6.2 Sol |
| **Local photo** | Keep the actual surface in the picture and add recessed openings | Just your Mac. This is the offline default. |

1. Select **Choose photo** and pick a JPG, PNG or HEIC file with a clear view of one wall. Use **Rotate** for a sideways photo. Drag the four green handles to the wall corners. Leave out the sky, roof and pavement. Use **Next wall** if the preview lands on the wrong side.
2. The first preview runs locally. In **Local photo**, adjust **Floors**, **Bays** and the roof. For irregular windows, try **Flat windows**.
3. For an AI design, select **Luna** or **Sol**. If needed, choose **Set up OpenAI**, enter an API key and click **Use session key**. The key is shared with AI search for this session. The game also recognizes `OPENAI_API_KEY` in its environment.
4. Only **Generate with Luna** or **Generate with Sol** sends a request. OpenAI receives the fitted image and wall dimensions, including which roof shapes fit. API charges apply. The model describes a layout and Tidehaven builds the geometry. Switch tabs to compare available previews for free. Changing the crop or wall clears those previews. **Compare current** shows the existing building.
5. Choose **Apply building**, then save your city. **Cancel** discards the preview. Use **⌘Z** to undo an edit or reopen **Studio → Photo → Restore original** to clear all edits to the building.

#### Describe

Try “4 floors, 5 bays, red brick with arched windows and curved balconies”. Click **Offline → Preview building** for local keyword-based generation. Try Haussmann, Art Deco, modern Japanese, timber, limestone, shops, awnings, or a hex wall color such as `#c89b78`. For a free-form brief, select Luna or Sol and click **Generate**. That sends the description and wall dimensions to OpenAI and uses API credits. **All free walls** repeats the design on elevations without individual edits. **This wall** limits it to the selected side.

#### Shop

Choose Logo, Sign, Shopfront or Ad, then **Choose image**. Adjust the crop and choose **Apply artwork**. Each wall has one artwork slot, separate from its facade. Use an opaque background. Logos use a square frame, signs a wide fascia, shopfronts the ground floor, and ads a wide panel higher up.

#### Area

Select Haussmann, Art Deco or Modern Japanese and a radius of 32, 64 or 128 metres. Check the count before applying. The preview shows the selected building if eligible. The change covers nearby homes, shops, offices and industry, plus the selected building. Protected sites and individually edited buildings keep their designs. **⌘Z** undoes the batch together.

#### Rooms and saves

Select **Add room** on a photo or design and zoom in. The game furnishes one suitable window on the edited wall, with an animated occupant when viewed up close. On a photo this requires inset windows. Reduce floors or bays if the detected openings are too small. This street view leaves the simulation floor plan, jobs and residents unchanged.

The city save includes the fitted images and applied plans. People who receive the save can see the crops and any saved descriptions. A city supports up to 256 image layers. Applied designs reopen offline. Mapped edits keep the surveyed footprint and height. Generated buildings receive a new shell fitted to their lot and model bounds, so setbacks, irregular wings and roof equipment can change. This tool remodels existing buildings. Protected landmarks, construction sites, parks and the separate Greater Paris suburbs keep their existing models.

### Spring in Paris

Save first, then choose **Cities → Real maps → Paris → Start**. Follow the Seine to the bridge below the Eiffel Tower. Look for the market on the quay, boats on the river and blossoms around the gardens. Try **K** for a boat ride. Tokyo has trains passing its brick station, London has red double-deckers and New York has yellow cabs. The seasonal scenery and station trains leave player services and the city budget unchanged.

### Citywide planting

All cities use the [street materials and entrance details](../EASTBANK-SURFACES.md) introduced in Eastbank. Real maps retain their local architecture, road markings and surveyed building footprints. Use **High** detail to see the closest mapped façades and paving.

Generated cities and the seven imported maps share textured trees, bushes, hedges and grass. The mapped cities also use these plants on roof terraces. See [vegetation settings and the live simulation benchmark](../VEGETATION.md) to compare versions.

## Under the hood

### How it works

- Unity Entities maintains 262,144 parcels and persistent resident identities in a dedicated ECS world. Burst jobs compute networks, coverage, development, employment, needs, travel choices, traffic and finances. The calendar uses 30-day months and 360-day years.
- The simulation keeps individual schedules even when the camera is far away. Street models and transit vehicles are pooled. The trip planner books seats by segment and departure. The renderer updates manifests from the active 12-minute interval. The household and fare models use estimated regular commutes. The clock compresses travel, and a rider without a same-day seat falls back to walking where a continuous street route exists.
- The renderer combines permanent geometry by district, caches different detail levels and instances moving objects. The camera rises above nearby rooftops. Stationary views reuse recent water reflections. Entirely inland views skip the reflection pass, and unchanged routes reuse tunnel meshes. Fast mode skips reflections and full-screen effects. Curved roads use continuous geometry over a parcel grid. Rectangular building sites span up to 36 tiles.
- The project generates its own building materials, interface symbols and sound effects. The reference decompilation stays separate from the game.

See [the full development plan](../ROADMAP.md) for proposed features and performance goals.

### Accelerated days

Fusion 0.18.5 parallelizes timetable searches and daily employment, travel and mood calculations. See [midnight and transit measurements](../PULSE.md) for test results. Run `./Tools/mac.sh stress` after building to test midnight transitions and live passenger counts.

The macOS player now uses Metal display link and follows the screen refresh rate. The old limit was 90 FPS. The [benchmark results](../MIDNIGHT.md) include a run with the old limit for comparison.

In Fusion 0.18.4, cities with 12,000 or more residents can run population jobs while the previous view renders. This applies while navigating with the Inspect tool and no open panel, active search or highlighted resident. Direct interactions still wait for the city to finish its update. See [midnight and camera tests](../MIDNIGHT.md) for the measured results.

Run `./Tools/mac.sh calendar` after building to check 44 midnight transitions against synchronous playback. It compares daily totals and a digest of every booked trip, including seats and boarding times.

Press **F3** to toggle a graph of the last 120 frame times. A lower P95 means fewer slow frames. **Day on main** measures the time the main thread spent scheduling and publishing the last day, including any time waiting for workers. A dash means Unity did not supply a timing. The memory figure covers Unity allocations. See [Fusion 0.19.3](../FUSION-0193.md) for the test conditions.

For a large-city test, select **Cities → Original cities → Eastbank**. Turn on **Fast days** and choose **8×**. Watch the date, construction progress and population as the city grows. Switch **Fast days** off to follow individual journeys at street level.

The daily update plans independent bus lines in parallel, reuses unchanged timetables and transfer searches, and indexes street trips in groups of 64 residents. Hospital queues now keep separate waiting lists for patients who need a bed. Daily overlays update occupied lots and roads while edits still redraw the full map.

Use `./Tools/mac.sh days` after building to measure 40 simulation days after four warmup days. The test logs city checkpoints, checks passenger seats and compares daily overlays with full redraws. Use `./Tools/mac.sh dense` for the separate rotating camera test. See the [measured results and test conditions](../ACCELERATED-DAYS.md).

### Project and tests

In Unity Hub, open this project with **6000.3.24f1** and Mac Build Support. Open `Assets/Scenes/Port Azure.unity` and press Play. The camera and game controller generate the scenery, streets and city at runtime. Keep the built-in render pipeline and legacy input enabled.

With the Unity Editor closed, run these from the project root.

```sh
./Tools/mac.sh test
./Tools/mac.sh build
./Tools/mac.sh camera
./Tools/mac.sh wings
./Tools/mac.sh lots
./Tools/mac.sh flow
./Tools/mac.sh junction
./Tools/mac.sh street
./Tools/mac.sh plants
./Tools/mac.sh smoke
./Tools/mac.sh maps
./Tools/mac.sh play
```

Set `UNITY_EDITOR` to override the editor path. **test** runs the editor checks, including independent rail and metro accounting, schedules, household finances, mixed-use employment, relationships and outings. **build** creates the Mac player. **wings** checks wing travel, parking arrivals and conversations in Crossbay. It also runs twelve days in Port Azure, opens a partner profile, reloads a saved relationship and follows a shopper and park visitor on both round trips. **lots** checks painting, on-site and overflow parking, direct wing dragging, resizing, floor changes, preview, multi-tile construction, growth, selection, saves, demolition and undo with a temporary city. **smoke** runs the original-city tour, edits, passenger checks and save checks. **maps** runs the Atlas region tour and checks subway and regional passenger trips in Tokyo. The player tests use temporary saves and write results in `Build/Fusion-Master/`. The optional `-havenLegacyTest` argument to **smoke** accepts a version 0.1 save for a read-only import test.

Run `./Tools/check-fusion.sh` for the entire sequence, including the load tests and screenshot capture. Python 3 generates the performance report from the logs. The player checks use a dedicated save directory. On macOS, some earlier garage test runs crashed in native code while exiting after completing the route. Check the exit status as well as the route log.

For optional load tests, use `./Tools/mac.sh scale` for the editor simulation benchmark or `./Tools/mac.sh dense` after building for the Eastbank flyover. See [performance notes](../PERFORMANCE.md).

### Headless experiments

Use the [Python API and JSON commands](../Tools/Experiments/README.md) to fork city snapshots, compare parallel policy and rail experiments, import Paris observations and benchmark synthetic populations. The standalone research worker runs without the game window or player saves.
