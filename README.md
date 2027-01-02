<div align="center">

<img src="Assets/Tidehaven.png" width="96" alt="Tidehaven icon">

# Tidehaven

**A city builder where every resident has a name, a home and somewhere to be.**

![Version](https://img.shields.io/badge/version-Fusion_0.20.5-2dd4bf?style=flat-square)
![Unity](https://img.shields.io/badge/Unity-6000.3.24f1-1f2937?style=flat-square&logo=unity)
![Platform](https://img.shields.io/badge/macOS-Apple_silicon-1f2937?style=flat-square&logo=apple)

[Features](#features) · [Cities](#cities) · [Get started](#get-started) · [Controls](#controls) · [Development](#development) · [Player guide](docs/GUIDE.md)

<img src="docs/images/eastbank.jpg" alt="Eastbank, a river city of 100,000 residents, seen from above">

</div>

Zone a street, run a metro line under it, then click someone on the pavement and follow them to work. Their commute, rent, health and friendships come from the same simulation that runs the city, so you can change a service and see what it does to one person's day.

**[City terrain](Assets/Scripts/LiveParis/README.md#terrain-in-the-regular-game-and-live-mode)** · Paris, San Francisco, New York, London, Tokyo, Barcelona and Dubai use the same public elevation grids in the regular game and Live mode, including at street level.

**[Live cities](docs/LIVE-PARIS.md)** · Choose **Cities → Real maps**, select a city and open its **Live** card. Paris opens as a playable city. Use **All feeds** to explore observations and replay, **Crime** to compare recorded counts and simulated alerts, or [**Rescue**](docs/PARIS-EMERGENCY-MAP.md) to follow pompiers and emergency transfers. [External data](#external-data) explains what the app downloads, what works offline and which results the game simulates.

**[New in Fusion 0.20.5](FUSION-0205.md)** · Build bike lanes, follow taxi pickups and shop deliveries, move a family and inspect the metro ramps.

**[Phase 2 player guide](FUSION-0204.md)** · Try a rush-hour express bus, follow a cyclist or taxi passenger, visit a family, negotiate a lease or choose a shop’s suppliers.

## Features

<table>
<tr>
<td width="50%"><img src="docs/images/metro.jpg" alt="Two metro lines crossing at a platform"></td>
<td width="50%"><img src="docs/images/floors.jpg" alt="Cutaway of an apartment floor"></td>
</tr>
<tr>
<td valign="top"><b>Transit you can ride</b><br>Draw bus, metro and regional rail lines. Riders book a seat and change lines. When a service fills up, they leave earlier, wait or walk.</td>
<td valign="top"><b>Buildings you can enter</b><br>Open a floor plan, take the stairs or lift, and watch neighbors talk in their rooms.</td>
</tr>
<tr>
<td><img src="docs/images/household.jpg" alt="Household budget panel beside a mixed-use street"></td>
<td><img src="docs/images/matchday.jpg" alt="Football match in a stadium"></td>
</tr>
<tr>
<td valign="top"><b>Household budgets</b><br>Wages, tax, rent, mortgages and transport settle every month for each home.</td>
<td valign="top"><b>Match days</b><br>Fans arrive on foot, by car or by rail, fill the stands and travel home after full time.</td>
</tr>
</table>

There is more to manage once the city grows:

- **Construction.** Size a building from 1 × 1 to 6 × 6 lots, design its wings on the map and paint its parking.
- **Streets.** Cars queue at signals, stop for pedestrians and look for a parking space.
- **Healthcare.** Hospitals run three shifts, with triage, ambulances and beds that fill up.
- **Workplaces.** Hire, train, transfer or dismiss staff, and set their pay and shifts.
- **Map layers.** Check traffic, land value, pollution, utilities and service coverage across the city.

## Cities

Eight real city centers built from OpenStreetMap data work offline. Each covers about 8 × 8 km. Paris, San Francisco, New York, London, Tokyo, Barcelona and Dubai have detailed Live layers. Amsterdam has a smaller set of feeds for weather, aviation and recorded history. The Union Square reconstruction shares San Francisco’s feeds.

<table>
<tr>
<td width="33%"><img src="docs/images/paris.jpg" alt="Paris and the Eiffel Tower"></td>
<td width="33%"><img src="docs/images/london.jpg" alt="London and Westminster"></td>
<td width="33%"><img src="docs/images/barcelona.jpg" alt="Barcelona and the Sagrada Família"></td>
</tr>
<tr>
<td align="center">Paris</td>
<td align="center">London</td>
<td align="center">Barcelona</td>
</tr>
<tr>
<td><img src="docs/images/dubai.jpg" alt="Dubai and the Burj Khalifa"></td>
<td><img src="docs/images/tokyo.jpg" alt="Tokyo and its central station"></td>
<td><img src="docs/images/sanfrancisco.jpg" alt="San Francisco waterfront"></td>
</tr>
<tr>
<td align="center">Dubai</td>
<td align="center">Tokyo</td>
<td align="center">San Francisco</td>
</tr>
</table>

<sub>New York and Amsterdam are also available. Map data © <a href="https://www.openstreetmap.org/copyright">OpenStreetMap contributors</a>.</sub>

Press **X** to toggle street names. Select a building and open **Details → Studio** to [fit a photo, describe a facade, add a storefront or restyle a neighborhood](docs/GUIDE.md#architecture-studio). The offline tools work without an API key. Luna and Sol require OpenAI access.

In **Real maps → Paris**, press **U → Greater Paris / Regional map** to explore the [Paris rail network](docs/PARIS-RAIL.md). Use **Visit in 3D** to build in the suburbs, or **Follow in 3D** on a passenger itinerary to ride across the city boundary. Press **Y** to edit Atlas Rail.

There are also nine original maps:

| Map | Best for |
| --- | --- |
| **Willow Bay** | Build a City starts in a small waterfront village. |
| **Port Azure** | Become Mayor starts with a working city. |
| **Crossbay** | Commutes that combine bus, train and metro |
| **Eastbank** | Choose 100,000, 250,000, 500,000 or 1,000,000 residents |
| **New Haven**, **Delta Reach** | Building from empty land |
| **Paris**, **London**, **New York**, **San Francisco** | Compact, stylized versions of each city |

## Get started

You need a Mac with Apple silicon, [Unity 6000.3.24f1](https://unity.com/releases/editor/archive) with Mac Build Support, and [Git LFS](https://git-lfs.com/) for the Greater Paris map. If you already have a clone, run `git lfs install` and `git lfs pull` inside the repository before building.

```sh
git lfs install
git clone https://github.com/Jwuthri/CitySimulator.git
cd CitySimulator
./Tools/mac.sh build
./Tools/mac.sh play
```

Close the Unity Editor before building. To run the game in the editor instead, open `Assets/Scenes/Port Azure.unity` and press Play.

All game launchers use [Build/Fusion-Master/Tidehaven.app](Build/Fusion-Master/Tidehaven.app). `./Tools/mac.sh play` reuses the app and rebuilds it if it is missing or the project has changed. After a successful build and signature check, the script removes older Tidehaven app bundles from the build folders. Saves stay in Application Support.

**Your first five minutes**

1. Choose **Build a City** for a small town, **Become Mayor** for Port Azure, or **Sandbox** to build freely.
2. Select the first project. Click near a street to move the preview, press **R** to rotate and **Enter** to build.
3. Watch the block open, visit your neighbor and decide how to spend the next grant.
4. Use **All tools** for individual roads, zoning and landscaping. Choose **District view** to return.
5. **Save** records your city and its council decisions. Choose **Load saved city** on the opening screen to return.

See the [first-term guide and playtest checklist](docs/PHASES-39-48.md) for the six districts, clinic deadline and election.

## Controls

| Explore | | Build and manage | |
| --- | --- | --- | --- |
| Pan | <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> | Inspect | <kbd>0</kbd> |
| Rotate | <kbd>Q</kbd> <kbd>E</kbd> or right-drag | Straight or curved road | <kbd>1</kbd> or <kbd>R</kbd> |
| Zoom | Scroll | Homes, shops, industry | <kbd>2</kbd> <kbd>3</kbd> <kbd>4</kbd> |
| Downtown or whole region | <kbd>H</kbd> or <kbd>M</kbd> | Parks, power, water | <kbd>5</kbd> <kbd>6</kbd> <kbd>7</kbd> |
| Follow a person or vehicle | <kbd>L</kbd> | Schools, clinics | <kbd>8</kbd> <kbd>9</kbd> |
| Follow a boat | <kbd>K</kbd> | Buses, metro, rail | <kbd>V</kbd> <kbd>U</kbd> <kbd>Y</kbd> |
| Search | <kbd>Ctrl</kbd> <kbd>F</kbd> | People, housing, projects | <kbd>P</kbd> <kbd>F</kbd> <kbd>J</kbd> |
| Floor plan | <kbd>O</kbd> | Budget, statistics, goals | <kbd>T</kbd> <kbd>C</kbd> <kbd>G</kbd> |
| Map layers | <kbd>Tab</kbd> | Bulldoze | <kbd>B</kbd> |
| Lighting | <kbd>N</kbd> | Undo | <kbd>⌘</kbd> <kbd>Z</kbd> |
| Hide the interface | <kbd>F2</kbd> | Save or load | <kbd>⌘</kbd> <kbd>S</kbd> or <kbd>F9</kbd> |
| In-game guide | <kbd>F1</kbd> | Pause | <kbd>Space</kbd> |

While zoning, press <kbd>Z</kbd> to switch between **Plan** and **Buildings** without releasing a drag. Choose **Show map** for land use, value, pollution or traffic.

Press **F3** to see frame times, memory, the traffic renderer and the last day’s main-thread cost. The bottom row shows the worst frame and counts frames of at least 100 ms since opening the panel. See the [0.19.5 Mac camera results](FUSION-0195.md), [0.19.4 camera and traffic tests](FUSION-0194.md) and [0.19.3 midnight replays](FUSION-0193.md).

The [player guide](docs/GUIDE.md) covers every tool, panel and simulation rule. It also explains [saves and imports](docs/GUIDE.md#saves-and-imports) from earlier editions.

## Development

The simulation runs on Unity Entities with Burst jobs over a 512 × 512 grid of 16 m lots. Residents keep their schedules when the camera is far away, and the renderer simplifies distant districts.

| Path | Contents |
| --- | --- |
| [`Assets/Scripts/Simulation`](Assets/Scripts/Simulation) | Population, jobs, health, finances and events |
| [`Assets/Scripts/Transport`](Assets/Scripts/Transport) | Streets, traffic, parking and seat reservations |
| [`Assets/Scripts/Architecture`](Assets/Scripts/Architecture) | Procedural buildings and street details |
| [`Assets/StreamingAssets/Regions`](Assets/StreamingAssets/Regions) | Bundled maps, timetables, surveys and reference data for eight cities |
| [`Tools/Maps`](Tools/Maps/README.md) | Importer that compiles those regions |
| [`Tools/Experiments`](Tools/Experiments/README.md) | Python API for headless policy and transit experiments |
| [`Atlas`](Atlas) | The earlier Atlas edition, kept as its own project |

### Tests

Run these from the project root. `check-fusion.sh` makes its own build. The player checks (`smoke`, `maps`, `lots` and `flow`) need one first.

| Command | Checks |
| --- | --- |
| `./Tools/mac.sh test` | Simulation rules, in the editor |
| `./Tools/mac.sh smoke` | Original cities, editing, passengers and saves |
| `./Tools/mac.sh maps` | The eight real cities |
| `./Tools/mac.sh maps -photoQA` | Street labels, photo building preview, undo and save round trip |
| `./Tools/mac.sh lots` | Building design, parking and construction |
| `./Tools/mac.sh planning -zoningQA` | Zoning on bends, night markers, building previews, purchase and undo |
| `./Tools/mac.sh flow` | Rush hour and bus timing |
| `./Tools/mac.sh crowd` | Dense traffic, visible actors and selection |
| `./Tools/mac.sh camera` | Two camera passes each over Eastbank and Tokyo |
| `./Tools/mac.sh events` | Six nights of venue bookings, parking, tickets and gate receipts |
| `./Tools/mac.sh calendar` | 44 days of serial and asynchronous simulation compared |
| `./Tools/mac.sh stress` | 64 midnight transitions and 1,920 transit samples |
| `./Tools/mac.sh 250k`, `500k` or `1000k` | Larger cities, census, service access and bookings |
| `./Tools/mac.sh skyline` | Daylight, sunset and night captures |
| `./Tools/check-fusion.sh` | The full release sequence |

Run `./Tools/mac.sh help` to list every target. Set `UNITY_EDITOR` if Unity is installed somewhere else.

### Further reading

- [Roadmap](ROADMAP.md)
- Performance: [0.18.5 simulation](PULSE.md), [midnight updates](MIDNIGHT.md), [camera movement](CAMERA-PERFORMANCE.md), [accelerated days](ACCELERATED-DAYS.md) and [playtest](PERFORMANCE.md)
- Rendering: [street materials](EASTBANK-SURFACES.md), [vegetation](VEGETATION.md) and [street models](STREET-MODELS.md)
- Paris research: [transit](Tools/Experiments/TRANSIT.md), [passengers](Tools/Experiments/PASSENGERS.md), [traffic](Tools/Experiments/TRAFFIC.md) and [commuter learning](Tools/Experiments/LEARNING.md)

## External data

The [external data reference](docs/EXTERNAL-DATA.md) lists the providers, input formats, files, refresh intervals and fallback rules for each city. The [Live data guide](Assets/Scripts/LiveParis/README.md) gives endpoint and layer details. For a concrete example, a bus in Paris can follow a published timetable, carry simulated riders and pass a road counter showing last week’s traffic.

| Data type | Examples | How it reaches the game |
| --- | --- | --- |
| **Static** | Installed maps, playable Paris rail and commuter model, crime statistics, fire stations, hospitals, AEDs, historical health profiles, [district datasets](docs/PARIS-DISTRICTS.md), utility infrastructure, drainage, photo-derived façades | [Import scripts](Tools/Maps/README.md) convert source files into [bundled assets](Assets/StreamingAssets/Regions). The installed copy changes with a new build. |
| **Periodically refreshed** | Viewer timetables, bike networks, traffic archives, Live Paris map, district surveys, public data catalogue | The bundled Mac helper checks for due updates and writes local replacements. The app can use the installed edition offline. [Update schedule](docs/EXTERNAL-DATA.md#background-updates) |
| **Dynamic** | Aircraft, airport weather, road notices, bike inventories, rain gauges, Bélib’ connector states, regional power, service alerts and a weekly Paris flu indicator | Unity requests observations directly. The helper also retrieves forecasts, calendars and transit reports. [Polling and expiry](docs/EXTERNAL-DATA.md#runtime-feeds) vary by source. |
| **On demand** | Paris **Open data** pins | Searching the catalogue is local. Selecting a layer or requesting another page sends a spatial query to its publisher. [Catalogue and queries](docs/EXTERNAL-DATA.md#on-demand-and-optional-inputs) |
| **Simulated** | Individual journeys, passenger loads, flood depths, crime alerts, emergency calls, crew movements, hospital occupancy, maintenance jobs and charging queues | Game rules use the inputs above. Changing every frame does not make a value a live observation. |

### Checking data health

Select the **Paris clock ›** during play or **Data health** at the bottom of any live map. Select a row to see observation and retrieval times, scheduled coverage, errors or fallback behavior. **Models & events** shows forecast hours and calendar downloads. **Stored data** shows local editions. In Paris, **Emergency** shows facility editions and the reporting week for flu. **Districts** lists the five installed datasets and shows Bélib’ coverage, including the newest report and download time. **Close** returns to the same activity. In Paris, **Back to game** resumes play.

For a repeatable eight-city check, run [the public feed checker](docs/DATA-HEALTH-CLI.md). It writes a searchable HTML report plus CSV and JSON with timestamps and next steps. See [Paris source checks](docs/PARIS-FRESHNESS.md), [provider repairs](docs/PROVIDER-REPAIRS.md) and [how the data affects play](docs/PARIS-DATA-GAMEPLAY.md).

### Reading the Paris layers

- **Traffic** requests the same weekday and hour seven days ago. If the entire hour is missing, the game tries the nearest matching hour two to four weeks earlier. Remaining gaps use the archive. Active road notices are a separate feed.
- The **Métro** viewer and **All feeds → Transit** use refreshed operator schedules. The playable railway, passenger demand and commuter network have their own [installed data](docs/EXTERNAL-DATA.md#playable-paris).
- **Crime → Recorded** compares official 2024 and 2025 figures for eight categories across all 20 arrondissements. **Simulated alerts** creates district-level reports on the game clock that can guide staffed patrols. The app has no live police dispatch feed.
- [**Districts**](docs/PARIS-DISTRICTS.md) connects road injury statistics, home sales and reference rents, Dans Ma Rue reports, parks, fountains and Bélib’ charging to the playable city. Inspect locations and try five citywide policies. The **EVs** tab shows how many connectors have recent reports. The other inventories ship with the game. Policy costs appear in the cash statement.
- [**Rescue**](docs/PARIS-EMERGENCY-MAP.md) routes crews to fictional fires, crashes, floods and medical calls on the playable road network. Try a fire near the map centre, watch the street close, then follow the rescue transfer. Open **Impact** to see resident health changes, fatal outcomes, property damage, insurance payouts and city spending. Additional crews cost $160 per game day and extra treatment capacity costs $100. [City consequences](docs/PARIS-EMERGENCY-MAP.md#city-consequences) persist when you save the branch. [Dispatch rules](docs/PARIS-DISPATCH.md) explain how traffic, weather, health and crowds affect the result. No live emergency calls or patient records enter the game.
- **Replay** can use up to seven days of locally recorded observations. Coverage depends on what the player received. A first visit can have gaps.

The Mac app includes the updater. Normal use requires no Python installation. See [storage and troubleshooting](docs/EXTERNAL-DATA.md#storage-and-recovery) for cache paths, update logs and offline behavior.

## Map data and credits

Map data © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright). Vector tiles from [OpenFreeMap](https://openfreemap.org/), © [OpenMapTiles](https://openmaptiles.org/). The adapted map databases are distributed separately from the game under the [Open Data Commons Open Database License 1.0](https://opendatacommons.org/licenses/odbl/1-0/). See the [data notice](Assets/StreamingAssets/Regions/NOTICE.txt) and [source release, coordinates and record counts](Assets/StreamingAssets/Regions/regions.json).

Some building heights are estimates. Published schedules inform the transit views, while the game estimates movement and occupancy. Use the operators’ own services for travel planning. Open **Cities → Real maps → Map sources** for map credits.

- Vehicles, people and some buildings adapted from [Mint models](STREET-MODELS.md), CC0
- Resident head adapted from the [MakeHuman base mesh](ResidentHead.md), CC0
- Inter typeface under the [SIL Open Font License](Assets/Resources/Inter-License.txt)

### Live district data

Choose **Weather → Streets** in any of the seven cities with district surveys. The [data guide](Assets/Scripts/LiveParis/README.md#district-surveys-and-local-activity) covers elevation, road rules, businesses, commuting, street objects, vegetation, night lighting, parking, vehicles, changing buildings and each city’s local sources. The Mac app checks for updates automatically.

Open **Weather → Streets → Street life → Street detail** in any of the seven cities with district surveys. Visit shops, parking and local survey sites, explore indoor routes by floor, and inspect surface heat and coastal conditions. The [street detail guide](Assets/Scripts/LiveParis/README.md#street-detail) covers all ten layers, measured and estimated values, city coverage, automatic updates and usage terms.

Select **Weather → Streets → Street life** to visit a café, station or school. Look for outdoor tables at noon, crowds after train arrivals, delivery scooters, sweepers and seasonal birds. Road materials, signs, crossings and street trees appear as you zoom in. These scenes combine mapped objects, schedules and estimated activity. Cloud and sunlight data refresh in the background. Reopen a city to load refreshed surveys. The [street life guide](Assets/Scripts/LiveParis/README.md#street-life) covers sources, coverage, local clocks and offline behavior.
