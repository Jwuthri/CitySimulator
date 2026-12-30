# Parks, junctions and water

Open **Parks & venues** with **5**. The bottom row has **Trace park**, **Terrain**, and **Planting**. To change a junction, leave construction mode and click the street where three or four arms meet.

## Trace a park

1. Choose **Trace park** and drag the perimeter or click corners. The gold line previews the closing edge. Right-click removes the latest point. Click near the first point, press Enter or choose **Design this park** to close.
2. The dots preview which 4 m cells the outline encloses. Red dots mark lots to avoid. You can enclose up to six by six 16 m lots. Leave at least one connected band of cells through each narrow part.
3. Choose **Garden**, **Plaza** or **Paths only** to lay out a route within the shape. Adjust the gates and paths, plant trees or place furniture. Check the quote and commission the site.
4. Select the completed park to reopen the design. You can trim and extend the design within its original bounds. Keep its address inside and give every paved path access to an entrance.

![Tracing the boundary in Port Azure](images/works-ParkBoundary.jpg)

A lot containing any park cell belongs to the park. A fully excluded lot can stay occupied. Park purchase, access, demolition and undo follow that ownership. Rectangle mode still reserves its entire site.

![A traced park beside an occupied lot](images/works-TracedGarden.jpg)

## Route vehicles through a junction

Select **Turns → Individual lane connectors**. Choose an incoming street by its compass position and the street you want to exit onto. Rows are incoming lanes and columns are outgoing lanes. Lane 1 is the rightmost travel lane, looking in the direction of travel. Sidewalks, green strips, cycle tracks and parking are excluded.

* Select a pair to direct that turn through it. Enable more pairs to distribute vehicles among them. **Reset this turn** restores automatic choice.
* Use **Turns** to close a movement entirely. The existing detour and bus-line checks still apply. Changing the lane layout removes pairs whose lanes have disappeared.
* For multiple options, build multi-lane approaches using the road designer. Standard road profiles have one path per direction. The connector editor uses level grid junctions.

![A custom turn through a junction](images/works-LaneConnectors.jpg)

Choose **Mini roundabout** on a level junction clear of stops and elevated tracks. Vehicles enter a single counterclockwise lane around a planted island and yield to circulating traffic. **Restore original junction** brings back the earlier signals or signs. The roundabout uses the existing 16 m junction. It needs no adjoining property.

![The mini roundabout](images/works-Roundabout.jpg)

## Shape a basin and run water through it

Select **Terrain** from **Parks & venues**. Set the brush diameter in lots. Drag to preview and release to apply. Right-click cancels an unfinished stroke. The brush works across district boundaries on open land. Roads, foundations, surveyed properties, protected landmarks, reserved tracks and the existing sea stay in place.

| Control | What it does |
| --- | --- |
| Raise and Lower | Change height with a softer edge. Excavation reaches 24 m below city grade. |
| Level | Match the first height of a stroke. Hold Shift at the start for city grade. |
| Smooth | Blend neighbouring heights. |
| Restore | Return to the original ground and construction eligibility. A dry single plot can also use a [terrace foundation](WATERFRONT.md). |
| Pour | Add a finite volume at the selected depth. |
| Spring | Feed the selected lots while their local depth is below 3 m. |
| Drain | Empty the selected lots and remove incoming water. |
| Dry | Clear water and remove springs and drains inside the brush. Other water can flow back. |

Try lowering a nine-lot-wide basin by 8 m and adding a spring just off centre. Run the clock to watch it fill. Place a drain at the low point. Undo restores the land, existing water and flow controls as they were before the stroke.

![Surface water in a sculpted basin](images/works-WaterBasin.jpg)

The simulation stores water depth on 16 m lots. Each step moves water to lower neighbouring surfaces, limited by the available volume. One metre of depth stores 256 m³. Pausing stops flow. Springs, drains and outflow to the sea change the total. Occupied lots block flow. The sea remains at its existing level. Construction displaces water and any spring or drain in the occupied lots. Undoing the construction restores them. The model covers local runoff and ponds. Sewer capacity, structural flood damage and tidal inundation are outside its scope.

Run `bash Tools/mac.sh works` against a fresh Mac build to exercise the tools, undo and save recovery in a diagnostic city. Captures and the log are in `Build/Fusion-Master`.
