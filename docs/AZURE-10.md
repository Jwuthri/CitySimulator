# Azure 10 · Run services

Use the compact city bar and select a building. The service tabs sit above the address strip. Select the same tab again to collapse the panel, or drag its heading to keep the street visible. The tabs follow your selection across cities and saved games.

## Trace an outage

Select a plant to open **Network**. At a house, open **Network** and choose **Power** or **Water**. Solid lines follow streets sharing the supply. Dashed links show signed transfers through leased metro mains. A positive number means the selected network receives those units. A street connection alone does not guarantee power, water or a drivable route.

- Available supply equals local generation plus the municipal feed plus imports minus exports. Demand covers completed buildings. Construction is shown separately.
- Shortages use the same four-day rotation as the simulation. A site can have power today even when the whole network is short.
- **Lose largest source** previews losing the largest local plant, municipal feed or incoming lease. The simulation replays the other leases in line order. Closing the preview leaves the real contracts, service and budget alone.
- The spare housing estimate uses whole, fully occupied level-one homes and both utilities. An unconnected site has no spare housing estimate.
- Turn **Motion** off in settings for an immediate outline and stationary plant equipment.

## Read the last 30 days

Choose a service under **30 days**. Grey means unobserved, mint means clear and gold means at least one affected address. Hover a column for its day and count. One home without water on two recorded days contributes two water address-days. School and clinic access apply to homes. Police, fire and waste shortages compare allocated coverage to demand.

**Network** follows the selected address's group on each observation date. A later split leaves earlier counts in place. **This site** follows the address alone. Longest run counts consecutive observed days with an outage. Recovery is the first clear observation after a run. The graph does not estimate hours between daily readings. Existing saves begin recording at their next daily update.

## Follow a fire

Open **Fire log** from a building or visit the latest fire through the Gazette's **Dispatch** page. The incident number, destination and route version follow one engine. Arrival and return estimates are separate from recorded times. **Follow engine** works while the vehicle is travelling. If it is outside the active traffic view, the camera can still visit the site.

On arrival **Follow engine** changes to **Watch crew**. If you already follow the engine, the camera shows the cab door, then pulls back to frame the firefighters and roof. The crew connects one hose per on-duty firefighter, up to two. A single line takes 20 city minutes to contain the fire. Two lines take 14 minutes. Low pressure adds six minutes. The crew shuts off the water, retrieves the hoses and boards before the engine returns.

A crew can assist one trapped resident per incident. Only residents who were home at ignition are eligible. One firefighter lays down their hose, extends the ladder and carries the resident to the pavement. A solo crew pauses spraying during the rescue and takes an extra minute to contain the fire. The family retains its temporary accommodation.

**Dispatch → Follow ambulance** tracks the injured resident from pickup to the hospital. The same action appears on an active patient's hospital chart. Paramedics unload a wheeled stretcher, treat the patient, load the ambulance and wheel the patient to admissions. A staffed hospital with a round trip by road must be available. The hospital's ambulance queue, clinical team and beds determine when treatment can begin.

The simulation owns dispatch, work and return, including while fast-forwarding. A changed road can alter the route or block the response. Changing the camera cannot release the crew or put out the fire. The log shows the latest order. The Gazette retains the stories and repair options.

## Read a civic frontage

| Site | What to check |
| --- | --- |
| Plant | Compare rated capacity with funded output. A disconnected plant contributes zero. The meter and moving equipment reflect generation. |
| Clinic, fire or police | Check the duty roster and street access. Medical visits use recorded cases and waits. Emergency markings and side entrances leave the central approach clear. |
| School or university | Check enrollment, attendance, teaching capacity and staff hours. The gate follows the duty roster. |
| Bus depot | Check stands, coach assignments and first-stop queues. Departure times refer to the assigned line's first stop. |
| Waste yard | Read the latest collection balance and scheduled gate queue. The closure preview uses only spare capacity reachable by service vehicles. Landfill storage is counted once. |

A landfill needs at least three delivery days for a time-to-fill range. The short end uses the fastest observed intake. The long end uses the slowest positive intake adjusted for days with no deliveries. Recycling sites report throughput.

## Compare local effects

At a home, open **Local effects**. Air, noise and the current land-value costs are game indices. Read the ranked contributors, then compare industrial filters, clearing waste or halving the trial traffic contribution. Asterisks mark the additional traffic and backlog estimates. These comparisons leave health, mood, land value, pollution and finances unchanged.

The simulated city tools share one implementation. A mapped city's inherited supply is a municipal feed. Live views omit unsupported service readings. Regional architecture, protected buildings, custom wings and historic sites keep their original models. Metro mains transfer utilities only on explicitly leased lines. Train and passenger routes stay separate.
