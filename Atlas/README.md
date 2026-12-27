# Tidehaven • Atlas 0.3.4

A playable city builder for Apple silicon Macs built with Unity, Entities, Burst and the Job System. In Finder, open **Build → Atlas-0.3.4 → Tidehaven.app**. The game starts in Port Azure. **Space** pauses time and **F1** opens the guide. Press **Cmd + S** to save your city before you quit.

Open **Build → Atlas-0.3.4 → Tour.html** to explore construction, cities and transit in screenshots from the Mac player.

## Spring in the real cities

Choose **Cities → Real maps → Paris**. Zoom toward the river to find the striped market stalls on Quai Jacques Chirac, ferries on the Seine and the lamps on Pont d’Iéna. Press **N** twice to see the Eiffel Tower after dark. **H** restores the opening view and **F2** hides the interface.

Try Tokyo for the brick station, moving trains and cherry blossoms. Look for red double-deckers in London, yellow cabs in New York, jacaranda colors in San Francisco, rooftop gardens in Barcelona and palms in Dubai. These are artistic interpretations of the mapped districts. The spring planting, market, terraces, ferries and station trains are scenery. They leave service capacity, jobs and budgets unchanged.

## Check a building’s use

On any of the seven real maps, press **0** and click a building. The heading identifies the use of the selected structure. Check **Use based on** to see how it was assigned.

- **On-site place** uses a place inside the outline, such as a shop, hotel or clinic. A ground-floor tenant may only occupy part of the building.
- **Land use** uses the surrounding district or campus boundary. This can distinguish a school campus or hospital from the shops nearby.
- **Landmark** identifies a structure modeled specifically for that city.
- **Estimated** uses the building’s size, height and city when stronger evidence is missing. The importer does not know the legal ownership or income of a household.

The game assigns one simulated activity to each 16 m lot. A small building can share the lot with another structure. The heading follows the one you clicked. **Shared lot** identifies the building use that supplies the lot’s jobs, residents or services. **Apartments + retail** has a storefront and counts as housing. Civic workplaces without a dedicated simulation category count as office jobs. Coverage varies by city and some addresses can be misclassified.

## Demolish and rebuild

Press **0** or click **Inspect**. Click a roof, wall or rooftop unit to see the whole building outlined in turquoise. Orbit with the right mouse button. Press **Esc** to clear the selection. A click on an empty lot still shows the ground grid cell.

1. In **Inspect**, click **Demolish**. Check the red outline and confirm. The **B** shortcut clears the red building in one click without confirmation. A drag cannot clear imported buildings.
2. On a real map, a **Cleared site** panel opens when you remove a mapped building. Choose Homes, Shops, Industry, Parks, Power, Water, School or Clinic. Pick a design on the left. For housing, choose the household income too.
3. Check the price and click **Build here**. Construction starts with the previous address’s street access. Unpause with **Space** if needed. On a regular grid lot, use the usual building tools and development rules.
4. To leave the site vacant, close the panel. Inspect the paved area later to reopen it. **Command + Z** reverses one edit at a time. Undo the replacement and then the demolition to restore the original.

This version can read earlier Atlas saves. Save and quit earlier versions before playing, since they share the same manual save and autosave files. Saves written by this release use version 5 and require the updated game. Press **F9** for your manual save or use the city menu to restore the autosave.

## Start in a real city

1. Click **Cities** in the top bar. Select **Real maps**, choose a city and press **Start**. The original scenarios are still under **Original cities**.
2. Use **H** to return to the opening view or **M** to see all 67.1 km². Each region is 8,192 m square with 512 × 512 simulation lots. Click the minimap to zoom to a district.
3. Open **Rail** with **L**. Switch between Metro and Regional trains. Choose an unused line, then click two or more streets on land. Metro tunnels go directly between stations. Elevated trains follow streets. The buttons set the time between departures. Suspend a line to see how riders and costs change.
4. Press **P**, choose a metro rider or train rider and preview their morning trip. Press Space to unpause. **V** edits buses. Use **Command + Z** to undo station changes.
5. Use **0** to inspect a building. Its panel can show a nearby street and height. Click **Demolish**, confirm, then choose a replacement. Existing mapped streets and special landmark sites are protected. Extend existing roads, add links, or try an empty landscape for unrestricted street planning.

| Playable map | Opening district | Building polygons | Initial simulated residents |
| --- | --- | ---: | ---: |
| Tokyo | Marunouchi | 129,819 | 108,927 |
| Barcelona | Eixample | 116,171 | 94,095 |
| Dubai | Downtown | 28,288 | 41,499 |
| Paris | Champ de Mars | 84,381 | 111,019 |
| San Francisco | Financial District | 53,705 | 69,672 |
| New York | Midtown | 62,811 | 73,555 |
| London | Westminster | 81,375 | 88,489 |

### Accuracy and limits

These offline extracts cover central districts. The game uses projected street centerlines, building footprints, parks, bodies of water and mapped heights where available. Some heights are estimates. Counts include separate building parts and clipped polygons. The city boundary cuts through features. Terrain is flat, and slopes, tunnels, smaller features and multi-level junctions can be missing or simplified. Special landmark models and procedural facades approximate the architecture.

Building selection uses the rendered geometry. The map importer links sections within a common mapped outline and matching fragments across map edges. Missing outlines can leave sections separate. Demolition removes the linked parts of the selected building. After demolition the remaining buildings keep their shared lot. Its activity follows the strongest surviving use. A replacement gets an available simulation lot and is drawn within one usable section of the actual footprint. Each cleared site supports one replacement. The player cannot move a replacement around the site. Residents, employers, coverage, budgets, timetables and transit routes are simulated. The player can create four metro and four regional lines with up to sixteen stations per line. Mapped rail tracks outside those lines are scenery. Traffic demand uses the simulation grid. Local cars and pedestrians follow mapped streets and paths. Buses use the directed street network where connected and fall back to projected positions for incomplete or mixed routes. Vehicles at junctions can still overlap. Existing structures start with municipal infrastructure and a fixed spare utility reserve. Player construction consumes that reserve and pays normal upkeep.

Map data © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright), supplied by [OpenFreeMap](https://openfreemap.org/) and © [OpenMapTiles](https://openmaptiles.org/). The compiled region databases are distributed under the [Open Database License 1.0](https://opendatacommons.org/licenses/odbl/1-0/). [Source details and data format](Tools/Maps/README.md) and [map credits](Assets/StreamingAssets/Regions/NOTICE.txt) are included.

## Try the construction tools

**Preview a design.** Press **2** for Homes. Choose House, Apartment or Condo and select the household income. Click **Build preview**. The numbered stages jump from site preparation to the finished model. Turn the model with the two arrows, use **Back** and **Next** to change one day at a time or let it play. The preview uses a representative example, costs nothing and leaves the real calendar running at your selected speed. The same controls work in all building tools from 2 through 9.

**Follow a live project.** Open **Projects** above the minimap or press **J**. The badge counts projects that are underway or awaiting development. Choose **Building** and select a site. The camera moves there. Its timeline shows the current phase and expected completion date. **Step one day** advances the entire simulation by one date and pauses it. Press **Space** or **Resume** to continue.

**Check a delay.** Open **Waiting** for undeveloped zones. Select a lot to see what to change. Road access, spare electricity, water and demand are specific to the street network. New zones need at least two days of review. Eligible lots have a daily chance to attract a developer. A start date is never guaranteed.

**Try a large city.** Save your city first. Click **Cities → Original cities → Eastbank → Start Eastbank** for a fictional river metropolis with 100,000 residents and eight active bus routes. Press **V** to inspect the routes and **P** to meet commuters. Eastbank uses the same simulation as a small town, so occupancy changes as soon as the city runs.

## Take a five-minute tour

1. Choose **Cities → Original cities** to open a fictional region or a compact interpretation of Paris, San Francisco, New York or London. Switch to **Real maps** for the larger mapped districts.
2. Press **V**. Choose line 1 and **View first stop** to see a working route. To design one, choose an empty line and click at least two connected streets on dry land in order. The line closes automatically. Each stop costs $250. Click an existing stop on the selected line to remove it. **Command + Z** undoes an edit.
3. Click **Meet a bus rider**. Check their job, health, travel time and current need. **Preview morning trip** sets the local clock to their trip and pauses. Press **Space** to continue. **P** opens the population panel. A home or workplace also lets you browse its occupants.
4. Press **H** for the opening view. Press **M** for the entire region, then click the minimap to move closer. Use **N** to compare daylight, sunset and night.
5. Try **R** on an empty area. Click a starting lot, a bend handle and an endpoint. The middle point pulls the road toward it. Right-click cancels a partial curve. A straight road uses **1** and a drag. Hold Shift to swap the corner.

## Watch a neighborhood grow

Select **Cities → Original cities → New Haven** for an empty coast or **Delta Reach** for branching rivers. Close the guide. The simulation starts paused on these maps.

- Drag a straight road about 20 lots long. Place a power source and water supply within two lots of it. Each disconnected street network needs its own supply.
- Select **Homes**. Choose **House**, **Apartment**, **Condo** or **Auto**, then select **Low**, **Middle**, **High** or **Mixed** income. Drag across several empty lots near the street. Try different combinations on neighboring blocks.
- Add shops and industry for jobs. Pick retail, offices or hotels for commerce, and workshops, warehouses or factories for industry. Each has budget, standard, premium and mixed options. Keep the heaviest industry away from homes.
- Press **Space**. A building starts when the lot has access, utilities and demand. Press **0** and click a site. Watch site preparation, foundations, framework and finishing. Residents and workers move in after completion. Service sites also have a construction period. A standard game day takes about one second at normal speed.
- Choose between gardens, city parks and courts. Four City parks in a 2 × 2 square make a fairground. Utility and service choices change cost, capacity or coverage. Open **T** for taxes and policies, **C** for citywide results and **G** for grant goals.

## Controls

| Action | Input |
| --- | --- |
| Pan | WASD, arrows, drag in Inspect mode or use the minimap |
| Orbit and tilt | Right-drag, or Q and E to rotate |
| Zoom | Scroll or use the + and − buttons |
| Return downtown / whole region | H / M |
| Inspect | 0 then click a lot |
| View projects and track construction | J or Projects above the minimap |
| Straight / curved roads | 1 and drag / R and three clicks |
| Homes, shops, industry | 2, 3, 4 |
| Parks, electricity, water, schools, clinics | 5, 6, 7, 8, 9 |
| Buses / rail / people | V / L / P |
| Bulldoze / undo | B / Command + Z or Control + Z, up to 20 edits |
| Pause and speed | Space or the time controls for 1×, 3× and 8× |
| Overlays | Tab, then choose a map layer. Right-click to leave |
| Budget, statistics, goals | T, C, G |
| Lighting / hide interface | N / F2 |
| Save / load | Command + S or F5 / F9 |
| City menu | Esc or click the city name. Includes Fast graphics, day cycle and sound controls |

## Saves

Save before starting another city. There is one manual save shared across maps and a separate autosave every three active minutes. The city menu can restore the autosave. F9 loads the manual save. Each launch starts in Port Azure.

Unity's save folder is normally `~/Library/Application Support/Harbor Works/Tidehaven/`. Atlas uses `Atlas.tide` and `Atlas-auto.tide` with a backup on replacement. Use **Import earlier Tidehaven save** for a manual Metro, Workshop or original save. If no manual file exists the importer checks for an autosave. Earlier saves occupy the southwest of the larger map. Atlas keeps the original files intact. Mapped saves depend on the corresponding bundled region database. Loading a version 3 or 4 map applies the updated classifications. Residents may move and change jobs. Player-built lots, cleared addresses and replacements are preserved.

## Project and tests

In Unity Hub, open this project with **6000.3.24f1** and Mac Build Support. Open `Assets/Scenes/Port Azure.unity` and press Play. The camera and game controller generate the scenery, streets and city at runtime. Keep the built-in render pipeline and legacy input enabled.

With the Unity Editor closed, run these from the project root.

```sh
./Tools/mac.sh test
./Tools/mac.sh build
./Tools/mac.sh smoke
./Tools/mac.sh selection
./Tools/mac.sh maps
./Tools/mac.sh play
```

The **selection** test checks angled camera rays, confirmation, multi-wing demolition, shared lots, rebuilding, undo and saved replacements. It captures Paris buildings, gardens, traffic and water. The **maps** test loads all seven regions and checks river traffic in Paris and London, rail service, editing and a save round trip. Set `UNITY_EDITOR` to override the editor path. The player smoke test opens a window, runs an accelerated flyover, tests editing and saves, visits the cities, writes screenshots under `Build/Atlas-0.3.4/` and exits. It uses temporary saves. The optional `-havenLegacyTest` argument accepts the path to a version 0.1 save for a read-only import test.

For optional stress tests use `./Tools/mac.sh scale` for the editor CPU benchmark, or `./Tools/mac.sh dense` after building for three 360-frame camera passes over Eastbank. The second test records a screenshot and frame timings under `Build/Atlas-0.3.4/`. Both run without accessing player saves. See [test results](PERFORMANCE.md) for details.

## How it works

- A dedicated ECS world includes 262,144 parcels and persistent individual resident identities. Burst jobs compute networks, coverage, development, employment, needs, mode choices, traffic and finances. The calendar uses 30-day months and 360-day years. A slower representative 24-hour clock lets you watch daily activities.
- Visible traffic uses a pool of representative vehicles and pedestrians. A selected person's marker follows their scheduled trip along a street or bus route. Bus loads and waiting queues represent demand. A resident is not assigned to a specific rendered seat.
- The renderer combines permanent geometry by district, caches different detail levels and instances moving objects. Fast mode skips reflections and full-screen effects. Curved roads use continuous geometry over a parcel grid. Individual building lots stay square.
- Art, interface symbols and sound effects are generated for this game. Inter is included under the SIL Open Font License in `Assets/Resources/Inter-License.txt`. The reference decompilation is separate from the project.

See [the full development plan](ROADMAP.md) for proposed features and performance goals.
