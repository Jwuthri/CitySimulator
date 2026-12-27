# Tidehaven • Fusion Link 0.7.0

Open **Build → Fusion-Link → Tidehaven.app** on an Apple silicon Mac. You start in Port Azure. **Space** pauses the game and **F1** opens the guide. To continue a previous Fusion city, press **F9**. If you played Streets or Atlas, use **Esc → Import Streets** or **Import Atlas** to bring a copy here.

## Watch someone take a trip

1. In **Port Azure** press **V**, choose line **1**, then **Watch boarding**. The game moves to the next departure and follows a resident to a bus door. **Space** pauses the action. Look for the name, stop numbers, vehicle and seat in the street panel.
2. Once aboard, choose **Watch exit** to move to the destination stop. Keep watching as the same person steps down and walks to their destination. **Daily routine** shows their schedule. **Follow home** joins the return trip.
3. Press **U** for Streets Metro or try **Cities → Real maps → Tokyo** and press **Y** for the subway and regional trains. Choose a line with regular riders, then **Watch boarding**. A subway ride opens the underground view automatically.
4. On a resident profile, **Watch boarding** follows that person at their next scheduled stop. All these shortcuts advance city time. Going past midnight advances the date and the simulation.

Each departure has a fixed number of seats. A rider keeps their seat until they exit and another rider can take it at that stop. When the preferred run fills up, commuters can leave for work earlier or wait longer for the ride home. The route panels show live queues and onboard counts. Regular riders count people, while daily boardings count both directions.

## Design wings on the map

Press **0**, click a home, shop, industrial building, school or clinic, then choose **Design wings**. A new design starts with the building’s existing layout as a guide. A saved custom design opens exactly as you left it. To begin from a different shape, choose **Improve & expand** first, pick **Block**, **L-wing** or **Courtyard**, then choose **Design wings**.

- **Move a wing** by dragging it across the site, either on the 3D model or on the small site plan. Click a letter to select a wing hidden behind another. The plan snaps to a 16 × 16 grid within the site. Wings may touch and must stay inside the lot.
- **Resize** with the four white roof handles or use the Width and Depth buttons. Drag the **Floors** slider or use its buttons to set 1–24 floors on the selected wing. The building, floor area and project cost update live.
- **Add wing** uses free space for up to six wings. Shrink an existing wing if you need room. **Remove** deletes the selected wing from the draft. Keep at least one wing.
- **Top view** looks down into the site. **Center** returns to the building. Right-drag to orbit or drag empty ground to pan. **Lot options** keeps your plan and returns to the expansion and upgrade controls. Choosing a preset there replaces the custom plan.
- **Undo** and **Redo** step through the draft. Right-click during a drag to cancel that movement. **Reset** returns to the starting plan. Press **Esc** or the close button to discard the draft. **Apply** charges the displayed price once. On imported maps **Replace** removes all mapped structures assigned to the address.

More floor area can add space for residents or jobs. A design must fit the existing residents and workers of a custom building. A building under construction shows its proposed finished shape in the editor and follows the normal construction schedule afterward. Parks and utilities use their outdoor layout controls.

## Spring in Paris

Save first, then choose **Cities → Real maps → Paris → Start**. Follow the Seine to the bridge below the Eiffel Tower. Look for the market on the quay, boats on the river and blossoms around the gardens. Try **K** for a boat ride. Tokyo has trains passing its brick station, London has red double-deckers and New York has yellow cabs. The seasonal scenery and station trains leave player services and the city budget unchanged.

## Size a building

Open **Build → Fusion-Link → Tour.html** for a walkthrough of building and expanding a hospital.

Press **2–9** and pick a design. For example, a clinic starts at **1 × 1**, a hospital at **2 × 2** and a medical center at **3 × 2**. Set **Width** and **Depth** with the buttons, or drag between opposite corners anywhere on open land. Either side can be 1–6 tiles. The preview shows the whole price. Release to commit, or right-click during the drag to cancel. Click to repeat the size. Choose **Paint lots** to zone separate 1 × 1 buildings.

The bright outline marks the land one building occupies. The lighter tint shows the possible service radius from the middle of the site. Stronger shading marks land on the appropriate network. Schools and clinics need power and water. Road access can come from any edge. The building has one schedule, one address and one upkeep bill. Extra tiles raise the price, capacity and utility requirements. **B** clears the entire building from any tile. **Command + Z** undoes the last edit.

## Improve an existing building

Press **0** and click a roof or any part of the lot. Select **Improve & expand**. Drag onto neighboring land to enlarge the site, choose a layout and use the arrows to turn it. Preview a change with **Upgrade** or use **Grow** for the next level of a completed home, shop or industrial building. Upgrades increase local value and mood for zoned buildings, service reach for parks, schools and clinics, or output for utility plants.

**Apply** charges the displayed total immediately. **Reset** discards the draft. Buildings awaiting development or under construction can change shape, with upgrades available after completion. A protected monument or shared fairground keeps its original shape. On imported maps, **Redevelop lot** replaces all mapped parts assigned to that address with one editable building. Check the proposal before choosing **Replace**.

Fusion Link reads earlier Fusion saves and uses the same manual and automatic save slots. New saves include the wing layouts and require version 0.6.0 or newer. Close other running copies before playing.

## Choose a city

Click **Cities** or **Esc → New city**. Pick a tab, select a city and click **Start**. Save your current city first. Starting a new one replaces unsaved progress.

| Tab | Places to try |
| --- | --- |
| **Real maps** | Tokyo, Barcelona, Dubai, New York, Paris, London and San Francisco. These seven offline Atlas regions each cover an 8,192 m square around the city center. |
| **Original cities** | Port Azure, four stylized versions of Paris, San Francisco, New York and London, the Eastbank scenario, and two empty landscapes called New Haven and Delta Reach. |

Every map uses a 512 × 512 grid of 16 m lots. On real maps, the renderer draws street lines and building outlines separately from the grid. One lot can represent several structures. The mapped streets, waterways and building shapes come from geographic data. Heights can be estimates. The game assigns buildings their uses and simulates residents, finances, services and passenger networks. See [map sources](#map-sources-and-credits) for details.

## Inspect a building and its services

Press **0**, then click a building. The outline marks the selected structure. Each row with a chevron opens a related view. Click **Filled jobs** or **Worker happiness** to browse individual workers. Select **Design** or **Level / potential** for building details. **Traffic**, **Land value** and **Pollution** open local maps.

Click **Road**, **Power**, **Water**, **Park**, **School** or **Clinic** to check that address. The view marks the lot in turquoise and an available facility in gold. Utilities share supply across a network, so the panel shows its total load and the nearest contributing plant. Imported districts may receive supply from off the map. When a service is missing, use the construction button to open the corresponding tool. **Back to lot** restores the previous view.

## Follow a resident through the day

1. Press **L** for a street tour, or press **0** and click a pedestrian or driver. Choose **Daily routine**. You can also press **P** or pick a resident from a building's occupant list.
2. Pick someone with a commute. Select **Follow out** for the trip to work or school, or **Follow home** for the return. If that journey is underway, the camera joins it. Otherwise the clock advances to the next departure. A trip that has already finished may take you into tomorrow.
3. Watch the time at the top of the screen. Compare the resident's destination, travel mode and journey time with the routine. Pan to leave the follow camera. Use **Space** to pause.
4. Toggle **Days fast** when you want to see construction and growth over several dates. Switch it off to follow individual trips. The city advances at midnight. Households settle bills every 30 game days.

**N** changes the lighting. Under **Esc**, switch **Fixed lighting** to **Sun follows clock** to synchronize daylight with local time. At normal speed a day takes four minutes. **Days fast** advances one day per second at 1×. Inspecting a traveler slows the clock for close-ups.

## Meet the people in your city

- Press **L** or click **Street life** above the minimap. The camera moves in close and follows someone on foot. Press again to find a vehicle. Pan to stop following, right-drag to orbit, or press **H** for the city view.
- Press **0** for Inspect, then click a moving person or vehicle. **Space** pauses the scene, which helps on a busy road. You can also scroll in from downtown and pick someone without pausing.
- A pedestrian or driver shows their name, age, occupation, home, current activity, current need, happiness, health and leisure. **Daily routine** opens their schedule. **Household** opens that resident’s budget. **Follow** moves with the selected person or vehicle while it remains in the street simulation.
- Click **What affects happiness?** to see the weighted score. The home neighborhood supplies 60%, health 20% and leisure 20%. A long commute, unemployment or a missing school can reduce it. A small personal adjustment gives each resident an individual outlook. The final score stays between 0 and 100.
- Click a home, shop or workplace. Choose **Residents** or **Meet workers** to compare the happiness of the people there. On mixed-use lots the **Residents** and **Shop staff** tabs switch between the two groups. Click a name to see their profile.
- Click a bus to see onboard passengers, line demand and stops. **Meet a rider** on an occupied bus opens a profile for someone aboard that vehicle. An empty bus offers **Watch boarding** for the line. Parked cars show the driveway or street where they are parked. Click a boat to begin a harbor tour.

### What the street view represents

Each resident has an ID, a home, a daily schedule and a household account. The street renderer reuses a limited set of models. Following a scheduled journey lets you track a specific person, while the wider street scene shows a sample of city activity. Parked cars are scenery. A recycled model cannot replace the person in an open profile. A passenger follows a particular bus or train with a door position, seat and destination stop. The view follows the exterior during the ride. Train interiors are not modeled. At close range, buses show silhouettes for occupied seats. Dense crowds can share a queue position, and the renderer hides overlapping figures. Streets without a complete measured route use the underlying grid where possible. When no continuous path exists, the profile reports the gap. Occupant rosters show who lives or works at an address, how many are there now and what each person is doing.

## Run trains and buses

The two subway systems have separate line lists, construction tools, costs and fares. Both can serve the same neighborhood.

| Key | Network | What to try |
| --- | --- | --- |
| **Y** | Atlas Rail • **S1–S4** | Choose **Subway**, select a line and click **Fit line**. Try a shorter interval between trains. Compare commuters, waiting passengers, monthly fares and operating cost. |
| **Y** | Atlas Rail • **R1–R4** | Choose **Regional trains**. Use the station arrows and **Locate station** to inspect an elevated route. **Suspend** and **Resume** let you compare service levels. |
| **U** | Streets Metro • **M1–M6** | Choose a line and place stations on dry streets. On a real map you can create your own M lines alongside the initial Atlas services. |
| **V** | Buses • eight routes | Choose a route and click connected streets to create a loop of up to 24 stops. |

On either rail network, choose an empty line and click streets in station order. Service needs at least two stations and supports up to 16 per line. Atlas lets you choose intervals of 4, 6, 8, 12 or 20 minutes. Streets calculates intervals from the route and fleet. Each panel has a shortcut to the other and a button to meet a rider on the selected line.

On **U**, select M1 and click a station number to zoom in. Click a train to select its line. Hold Shift to edit a station under a train. Each M station costs $3,500 plus $8 per lot of new tunnel. Click an existing station on the selected line to remove it, or use **Command + Z** to undo an edit.

A resident needs walking access at both ends of a direct line. Riders compare the walk, wait and ride with other available modes. Only the chosen service records that rider and fare. A transit pass waives passenger fares on buses, both subways and regional trains. Network upkeep continues. Removing a station street can interrupt service until you repair the street or change the route. Transfers are a future feature.

## Explore housing and mixed-use buildings

1. Start in Port Azure. Press **F → Find mixed-use**. The camera moves to a building with apartments over shops. Compare the sale estimate and rent for one home with the number of people and jobs on the entire lot. Click **Shop staff** to meet someone who works there.
2. Return to **F → Find mixed-use → Household budget**. Follow the money from gross income to take-home pay, housing, living expenses, transport and savings. Click **Members** to see who lives there. Select any member for their daily schedule. For an owner, the detail view also splits the mortgage into interest and principal.
3. Press **F** and switch between **Prices**, **Rents** and **Stress**. Click a home to investigate. Toggle **Rent assistance** to compare the cost to the city with the change to a renter’s budget. Hover over the chart points to compare months as the year unfolds.
4. Select a worker and compare the route shown under **Daily routine** with their household's transport costs. Try the transit pass in **T** and check the same budget again.
5. Press **2 → Mixed-use** and pick the income tier. Use **Build preview**, then zone empty land along a connected, serviced street. Press **J** to follow construction. The first completed level makes room for 18 people and six jobs. Larger buildings can reach 66 people and ten jobs.

## How the economy works

**Households.** People at an address share a budget by unit. A newly built detached house has one account. Apartments normally group two or three people. Household membership represents co-residence and does not model family relationships. Income includes wages, pensions and support. Residents pay tax, living costs, housing and transport. Every 30 game days, each established household settles its bills. Savings can cover a deficit. Missed payments build up as unpaid bills or outstanding principal. Financial stress discourages further move-ins.

**Property.** Prices are fictional estimates per home in game dollars. Floor area, building type, income tier, land value, access to jobs and transit, parks, education, waterfront, utility supply, traffic and pollution all matter. Demand and vacancy influence both prices and rents. An edit can move the estimate immediately. Each month, the underlying price moves one fifth of the way to its target, with a change limit of 2.5% or $1,000, whichever is larger. The 12-month chart uses an average weighted by housing units.

**Ownership and aid.** A new owner finances 70–85% of the initial price with a fixed payment based on a 30-year loan at 4.8%. Changing appraisals affect equity and upkeep. Renters earning under $5,000 net per month can receive up to $450 toward rent above 30% of take-home income. The city budget uses a compressed scale of one city dollar per $250 in combined household aid, rounded up.

**Commuting.** Driving costs depend on commute duration. Bus, subway and regional rail have different household fares. Households pay once for their chosen service. The citywide subway total combines S and M riders, while each operator reports its own revenue. Property values reflect subway access once even when both networks serve the same address.

## Try the construction tools

**Preview a design.** Press **2** for Homes. Choose House, Apartment, Condo or Mixed-use and select the household income. Click **Build preview**. The numbered stages jump from site preparation to the finished model. Turn the model with the two arrows, use **Back** and **Next** to change one day at a time or let it play. The preview uses a representative example, costs nothing and leaves the real calendar running at your selected speed. The same controls work in all building tools from 2 through 9.

**Follow a live project.** Open **Projects** above the minimap or press **J**. The badge counts projects that are underway or awaiting development. Choose **Building** and select a site. The camera moves there. Its timeline shows the current phase and expected completion date. **Step one day** advances the entire simulation by one date and pauses it. Press **Space** or **Resume** to continue.

**Check a delay.** Open **Waiting** for undeveloped zones. Select a lot to see what to change. Road access, spare electricity, water and demand are specific to the street network. New zones need at least two days of review. Eligible lots have a daily chance to attract a developer. A start date is never guaranteed.

**Try a large city.** Save your city first. Click **Cities → Original cities → Eastbank → Start Eastbank** for a fictional river metropolis with 100,000 residents, four Streets Metro lines and eight active bus routes. Press **V** to inspect the routes and **P** to meet commuters. Eastbank uses the same simulation as a small town, so occupancy changes as soon as the city runs.

## Take a five-minute tour

1. Click **Cities → Original cities**. Choose **Paris**, **San Francisco**, **New York** or **London**, then click **Start**. These compressed interpretations have custom waterways, streets and protected landmark sites. For a comparison, try the same place under **Real maps**.
2. Press **V**. Choose line 1 and **View first stop** to see a working route. To design one, choose an empty line and click at least two connected streets on dry land in order. The line closes automatically. Each stop costs $250. Click an existing stop on the selected line to remove it. **Command + Z** undoes an edit.
3. Click **Meet a bus rider**. Check their job, health, travel time and current need. Use **Follow out** to join the journey. **P** opens the population panel. A home or workplace also lets you browse its occupants.
4. Press **H** for the opening view. Press **M** for the entire region, then click the minimap to move closer. Use **N** to compare daylight, sunset and night.
5. Try **R** on an empty area. Click a starting lot, a bend handle and an endpoint. The middle point pulls the road toward it. Right-click cancels a partial curve. A straight road uses **1** and a drag. Hold Shift to swap the corner.

## Watch a neighborhood grow

Select **Cities → Original cities → New Haven** for an empty coast or **Delta Reach** for branching rivers. Close the guide. The simulation starts paused on these maps.

- Drag a straight road about 20 lots long. Place a power source and water supply within two lots of it. Each disconnected street network needs its own supply.
- Select **Homes**. Choose **House**, **Apartment**, **Condo**, **Mixed-use** or **Auto**, then select **Low**, **Middle**, **High** or **Mixed** income. Drag a rectangle near the street for one building, or choose **Paint lots** for a row of homes. Try different combinations on neighboring blocks.
- Add shops and industry for jobs. Pick retail, offices or hotels for commerce, and workshops, warehouses or factories for industry. Each has budget, standard, premium and mixed options. Keep the heaviest industry away from homes.
- Press **Space**. A building starts when the lot has access, utilities and demand. Press **0** and click a site. Watch site preparation, foundations, framework and finishing. Residents and workers move in after completion. Service sites also have a construction period.
- Choose between gardens, city parks and courts. Four City parks in a 2 × 2 square make a fairground. Utility and service choices change cost, capacity or coverage. Open **T** for taxes and policies, **C** for citywide results and **G** for grant goals.

## Controls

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
| Parks, electricity, water, schools, clinics | 5, 6, 7, 8, 9 |
| Buses / people | V / P |
| Atlas subway and regional trains / Streets metro | Y / U |
| Housing, property estimates and budgets | F |
| Bulldoze / undo | B / Command + Z or Control + Z, up to 20 edits |
| Pause and speed | Space or the time controls for 1×, 3× and 8× |
| Advance dates faster | Toggle Days fast |
| Overlays | Tab, then choose a map layer. Right-click to leave |
| Budget, statistics, goals | T, C, G |
| Lighting / hide interface | N / F2 |
| Save / load | Command + S or F5 / F9 |
| City menu | Esc or click the city name. Includes Fast graphics, day cycle and sound controls |

## Saves and imports

Fusion uses one manual slot shared across its cities and a separate autosave every three active minutes. Use **Command + S** or **F5** to save, **F9** to load the manual save, or **Esc → Restore autosave** to recover the last automatic save. The usual folder is `~/Library/Application Support/Harbor Works/Tidehaven/`.

| Edition | Manual save | Autosave | How to open in Fusion |
| --- | --- | --- | --- |
| Fusion | `Fusion.tide` | `Fusion-auto.tide` | Load save or Restore autosave |
| Streets / Urban | `Urban.tide` | `Urban-auto.tide` | Import Streets |
| Atlas | `Atlas.tide` | `Atlas-auto.tide` | Import Atlas |
| Workshop / Metro | `Metro.tide` | `Metro-auto.tide` | Import Workshop |
| Original 0.1 | `Harbor.tide` | `Harbor-auto.tide` | Import 0.1 |

The **Esc** menu shows import buttons when matching files exist. Import tries the earlier manual save, its backup, the autosave and its backup in order. It opens a copy and leaves the source files intact. Linked tiles keep the same building address when an older grid is imported. Press **Command + S** to keep the copy in Fusion's manual slot. Replacing a save keeps a `.bak` backup. Keep the bundled map data with the game. A real-map save needs the region database it was created with.

## Map sources and credits

Map data © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright). Vector tiles from [OpenFreeMap](https://openfreemap.org/), © [OpenMapTiles](https://openmaptiles.org/). The adapted map databases are distributed separately from the game under the [Open Data Commons Open Database License 1.0](https://opendatacommons.org/licenses/odbl/1-0/).

The Unity project includes the complete machine-readable `.city` databases in [Assets/StreamingAssets/Regions](Assets/StreamingAssets/Regions/) alongside the [data notice](Assets/StreamingAssets/Regions/NOTICE.txt) and [source release, coordinates and record counts](Assets/StreamingAssets/Regions/regions.json). The [region importer](Tools/Maps/README.md) clips and simplifies geometry, projects it into local meters and maps buildings to simulation lots. The player uses these files offline. In-game, open **Cities → Real maps → Map sources**. The simulated passenger networks are for play and do not provide real schedules or directions.

Inter is included under the [SIL Open Font License](Assets/Resources/Inter-License.txt).

## Project and tests

In Unity Hub, open this project with **6000.3.24f1** and Mac Build Support. Open `Assets/Scenes/Port Azure.unity` and press Play. The camera and game controller generate the scenery, streets and city at runtime. Keep the built-in render pipeline and legacy input enabled.

With the Unity Editor closed, run these from the project root.

```sh
./Tools/mac.sh test
./Tools/mac.sh build
./Tools/mac.sh lots
./Tools/mac.sh smoke
./Tools/mac.sh maps
./Tools/mac.sh play
```

Set `UNITY_EDITOR` to override the editor path. **test** runs the editor checks, including independent rail and metro accounting, schedules, household finances and mixed-use employment. **build** creates the Mac player. **lots** checks direct wing dragging, resizing, floor changes, preview, multi-tile construction, growth, selection, saves, demolition and undo with a temporary city. **smoke** runs the original-city tour, edits, passenger checks and save checks. **maps** runs the Atlas region tour and checks subway and regional passenger trips in Tokyo. All three player tests use temporary saves and write results in `Build/Fusion-Link/`. The optional `-havenLegacyTest` argument to **smoke** accepts a version 0.1 save for a read-only import test.

For optional load tests, use `./Tools/mac.sh scale` for the editor simulation benchmark or `./Tools/mac.sh dense` after building for the Eastbank flyover. See [performance notes](PERFORMANCE.md).

## How it works

- Unity Entities maintains 262,144 parcels and persistent resident identities in a dedicated ECS world. Burst jobs compute networks, coverage, development, employment, needs, travel choices, traffic and finances. The calendar uses 30-day months and 360-day years.
- The simulation keeps individual schedules even when the camera is far away. Street models and transit vehicles are pooled. The trip planner books seats by segment and departure. The renderer updates manifests from the active 12-minute interval. The household and fare models use estimated regular commutes. The clock compresses travel, and a rider without a same-day seat falls back to walking where a continuous street route exists.
- The renderer combines permanent geometry by district, caches different detail levels and instances moving objects. The camera rises above nearby rooftops. Stationary views reuse recent water reflections. Entirely inland views skip the reflection pass, and unchanged routes reuse tunnel meshes. Fast mode skips reflections and full-screen effects. Curved roads use continuous geometry over a parcel grid. Rectangular building sites span up to 36 tiles.
- The project generates its own building materials, interface symbols and sound effects. The reference decompilation stays separate from the game.

See [the full development plan](ROADMAP.md) for proposed features and performance goals.
