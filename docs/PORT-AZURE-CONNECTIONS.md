# Port Azure · Neighborhood connections

[Review the player captures](../Tools/street-review.html#Connections) · [Player guide](GUIDE.md) · [Phase 2 controls](PORT-AZURE-DECISIONS.md)

These controls cover items 12–16 of the [neighborhood roadmap](METROPOLIS-NEXT.md#3-connect-the-neighborhood). Port Azure is the test city. Paris keeps its mapped architecture, stations, Métro, regional rail and TER services.

## Draw a public walk

Open **Parks → Promenades & fences**. Select a 1.5, 2.4 or 3.4 m walk, then choose an open edge, timber or iron. Benches and lamps repeat at intervals from 8 to 32 m on open land. The route uses the same 4 m grid as the garden designer.

1. Start on the edge of a straight street. Click open land to add bends.
2. Click an entrance on a designed plaza, then a second entrance. The route follows existing paving around obstacles. A green dot marks a public entrance and red marks a closed one.
3. End at a curb. Check the length, access and cost, then choose **Build**. Right-click removes a point while drawing. Use the arrows to revisit a saved route and update or remove it.
4. For a separate fence, select **Fence**, draw across open land and choose **Snap opening**. Click the desired segment to leave a 4 m gap. Toggle **Open** to close it again.

A route reserves the open lots it crosses. Plaza ownership stays with the original site. Walkers compare a public crossing with their existing foot leg, including walks to and from transit. A closed gate, private garden or flooded curb can rule out that crossing.

## Manage a plaza

Choose **Parks → Design park**, or select a completed park and open **Facts → Edit park & plaza**. In **Access & layout**, use **Lock** to pin items and **Gate** to toggle individual entrances. **Reroll unlocked items** changes planting, seating and decorations. Each reroll advances the saved seed. Pinned cells, paving, ponds, entrances and landform stay in place. **Make private** closes all public access without erasing individual gate settings.

The park inspector shows the design score and current benefit. A new park starts with its design score. Over seven city days, benefit blends toward the observed result. Occupied residential lots in the same street district, scheduled visits, return visitors, seat reservations and season all count. Closing access withdraws public reach immediately. The visit totals cover the last seven completed days.

Shade is an estimate from planting density. Noise is a local index based on nearby streets and industry. Both help explain the location. The gate count identifies how many entrances have a route to a street.

## Run a storm

Open **Parks → Terrain**. Select **Spring**, choose **Continuous** or **60-step storm**, then click open ground or an eligible street. Unpause to advance flow. Choose **Drain** to draw water out or **Dry** to clear a source. Sculpting still protects roads, existing buildings and stations.

The surface panel tracks inflow, released water and storage in cubic metres. One metre of depth on a 16 m square holds 256 m³. Curbs slow sideways flow, planted verges let it through sooner, and raised ground changes the spill level. A road closes to vehicles at 28 cm and reopens at 9 cm. Bus lines reroute where possible and can suspend if a required stop is inaccessible. A save preserves the remaining storm, current depths, closure state and meter readings. Flooding does not demolish buildings.

## Find a school place

Select a child who needs a place and choose **Find a school seat**, or open **School** from the home inspector. Cycle through children with **Next**. The left card lists providers, shows a reason for rejection and offers available remedies. A line on the map connects a resident to the assigned destination. Use it to locate the provider. Streets determine the actual journey.

* **Restore** restores the local budget within the education department limit. A priced expansion pays for additional teaching capacity.
* A classroom needs staff. Choose **Hire** for an eligible applicant or **Transfer** to move a worker from another employer. Hover to see the candidate and current workplace. One teacher supports up to 24 pupils.
* A school’s **Facts** panel can switch it between public and private operation. Public schools admit all income levels. Private primary and secondary schools admit middle and high income households. Tuition replaces operating subsidies, so the city pays no monthly upkeep. The player still pays capital costs. The simulation does not debit an individual tuition bill.

**Clinic** and **Park** distinguish an actual visit from a catchment. **Power** and **Water** show contributing sites, capacity and spare supply or shortfall on the shared network. The nearest plant is a navigation target. The simulation does not assign a particular plant to each home.

## Check collections and street details

Select a waste station to see delivered units, collections of older refuse, stops and loads from the last completed day. A truck takes up to 60 units per round. The city ledger reconciles previous backlog plus new demand with pickups plus remaining backlog. The camera shows vehicles following the stop list. Rendering a truck never credits the collection a second time.

Near street level, watch front wheels turn, compare windows across the day and zoom out to see detail fade. Gas exhaust and treatment aerators follow active supply. Fire stations have detailed bay doors, protective posts and apron lighting. The existing original fleet and the 13 imported vehicles share the streets.

## Verification

Run `./Tools/mac.sh test`, then `./Tools/mac.sh build` and `./Tools/mac.sh connections`. The [Port Azure scenario](../Assets/Scripts/ConnectionsFlight.cs) uses the normal Mac build and temporary save files. The `garden`, `works`, `planning`, `decisions`, `metropolis` and `metro` checks exercise existing tools and regional transit. Use `./Tools/mac.sh play` to open the playable build.
