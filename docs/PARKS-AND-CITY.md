# Parks, buildings and city operations

[Park editor](images/city-GardenDesigner.jpg) · [Plaza](images/city-PlazaDesigner.jpg) · [Tower roofs](images/city-TowerTops.jpg) · [Model coverage](model-coverage.csv)

## Build a park in Port Azure

1. Choose **Parks** or press **5**, then select **Design park**. Click for the default 32 × 32 m site or drag a rectangle. The editor pauses the clock. The reservation covers the whole rectangle, including areas removed with **Cut border**.
2. Start with **Garden**, **Plaza** or **Paths only**. A cell spans 4 m. Drag to paint. Right-click to erase, use **R** to rotate objects or switch a tree between a single planting and a grove, and use **Undo stroke** or **⌘Z** to go back. Pan with WASD, orbit with Q and E, zoom with the wheel and recenter with Home.
3. Put **Entrance** on the outside edge. A gate leaves an opening in the fence. The street gate count shows how many face a road. Connect every entrance and path. The editor rejects disconnected paving. Choose a 1.5 m walk, 3 m walk, boardwalk or paved plaza. Place a bench, stone seat or picnic table beside a reachable path.
4. Use **Terrain** for tree types, berms and low hills. Adjacent raised cells share corners. The ground stays level where it meets a path or the edge of the lot. Use **Ground → Pond** to paint a static pool. These changes stay inside the park.
5. Check the score, reach, purchase cost and upkeep. **Build park** starts construction. **Esc** exits without buying. Inspect a completed ordinary park to edit it. **Copy lot** carries a custom plan to a site of the same size. Check the entrances against the new streets.

The park uses residents' daytime and leisure schedules. Visitors enter from a gate close to the street serving the address, follow paved cells, stay and return. A reachable seat site accepts one visitor at a time. Other visitors stop along the path. The editor reports scheduled visits for the day and the number present at the current time. Decorative items do not book activities. The park is a destination, with no public shortcut routing between unrelated addresses.

![A resident at a bench in Port Azure](images/city-ParkVisitor.jpg)

## What changes elsewhere

| In the game | Behavior |
|---|---|
| [Building assembly](images/city-TowerRow.jpg) | Building families keep stable address seeds. Ground, upper and roof rows have separate roles. Narrow wings use end and through pieces. Large, eligible towers can step back. Selected attachment points add signs, planters, railings, vents and rooftop equipment. Distant meshes omit fine details. |
| [Demand](images/city-Pipeline.jpg) | Select a dial. A white mark models currently funded construction at full occupancy with current taxes. Daily changes use the previous day. The three gauges link to the corresponding maps. Capacity warnings trigger when the system crosses 90%. |
| Schools and clinics | A site preview estimates newly covered residents from service reach and street access. Seats or rooms use a local hiring estimate. Attendance and admission still depend on actual staffing. |
| [Maps → Insights](images/city-EmploymentMap.jpg) | Employment shows adult job matches at homes and occupied jobs at workplaces. Productivity uses crew output per position. Net assets include savings and equity less arrears. Travel time uses planned commute legs and scheduled deliveries. Noise is a relative proximity index. Mobility requires three continuing household accounts at a lot and a monthly settlement. |
| [Junction control → Turns](images/city-TurnRules.jpg) | Inspect an editable intersection. Green allows a movement, red blocks it. A closure must leave an exit, an alternate road route and a path for existing bus lines. The signal control offsets the 32-second cycle in four-second steps. Turns apply per approach. |
| [Transit → Bus depot](images/city-DepotBuilt.jpg) | Contracted operation is the default. Municipal operation keeps one contracted bus per active line and assigns additional buses in line order using accessible depots. A line can use the city coach, campus shuttle or school bus. Vehicle choice changes appearance. The two imported exteriors use the same public routes and rider rules. |
| [Services → Waste](images/city-LandfillBuilt.jpg) | Service crews allocate capacity to current demand before clearing backlogs. Recycling, recovery and collection sites show previous-day throughput. A landfill fills and stops accepting waste when full. Visible pickups use sample served addresses. The daily ledger determines actual service. |
| [City → Save branches](images/city-SaveBranches.jpg) | Create a named branch from the current city. Each branch gets its own manual and automatic save paths. Browse thumbnails and version numbers, choose whether to pause on load and switch autosaves on or off. The two toggles last for the current session. |

## Model coverage and preservation

The five local archives supplied 39 building families, 13 vehicles, 56 props and 13 fence or path sets. The [verification table](model-coverage.csv) lists each set, its source archive, mesh count, attachment count and runtime check. The mesh bank has 2,069 slots including alternative detail levels. The companion bank contains 1,346 attachment records and 52 material layers. Only compatible attachment points are used. The landfill uses the shared prop texture layer.

The original vehicles and buildings remain in rotation. The selector protects mapped buildings, regional home designs and mixed-use shells. The park tools do not replace the Paris Métro, regional rail or TER. A family being available does not imply that every city will display it.

## What the test city showed

The Port Azure park received 46 scheduled visits. Of those, 34 had a seat reservation. The test purchased the layout, read it from disk, redeveloped it, undid the changes and recovered the original balance. The junction test blocked a turn from the panel, found another route and restored the original rule. A separate 31-day run showed uncollected waste accumulating and 113 residential lots with enough continuing accounts to display the mobility measure.

The supplied kit selector chose 42 of 55 eligible standard homes in Port Azure and 93 of 114 in compact Paris. These are samples of the standard-home selector. Custom and surveyed buildings are excluded. The full Paris map reported 60,283 mapped buildings. The Paris transport test reported 24 sections, 302 station calls and 308 TER departures.

## Reproduce the checks

Run these commands from the project root with the project editor closed.

```sh
bash Tools/mac.sh test
bash Tools/mac.sh build
bash Tools/mac.sh garden
python3 Tools/check-city-models.py
bash Tools/mac.sh junction
bash Tools/mac.sh planning
bash Tools/mac.sh metropolis
```

The garden flight uses an isolated diagnostic save folder. Its screenshots and log go to `Build/Fusion-Master`. To regenerate the extra material and attachment bank from the supplied archives, run `python3 Tools/compile-models.py --details` with NumPy and Pillow 12.

## Further work

A freehand park parcel would require independent land ownership for the trimmed areas. The current tool keeps the site's rectangular reservation. Other remaining work includes per-lane turning connectors, variable-width streets, roundabouts, citywide height editing, drainage and flooding, calibrated noise measurements, full collection tours and school-only transport assignments.
