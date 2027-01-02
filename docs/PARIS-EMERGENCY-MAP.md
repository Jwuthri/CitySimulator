# Paris rescue map

Open **Rescue** beside **Crime** in playable Live Paris. Select **Overview** to return to the citywide view. Selecting **Rescue** again closes the inspector. The exercise runs on the game clock. All calls, patient journeys, crews, road incidents and available beds are fictional. This map is unsuitable for real emergency decisions.

## Try a response

1. Pan to a neighbourhood and select **Fire**, **Medical**, **Crash** or **Flood** under **Calls**. The game looks for a street near the centre of the map. A practice fire requests a medical rescue once the crew arrives. A practice medical call tests the model for a nearby defibrillator.
2. Advance the clock. Select a scene or use the arrows to change calls. **View scene** centres on the incident. **Locate unit** centres on the responder's current position. The white vehicle moves along the selected leg of the route. The line disappears when the unit stops or has no route.
3. Select **Facilities** and choose **Pompiers**, **Hospitals** or **AEDs**. Select a marker to inspect it and **Locate on map** to zoom in. The arrows reach sites whose markers overlap or lie outside the current view. The inspector shows the playable subset of the installed directories. Stations and hospitals need street access. AED points can appear without a road connection.
4. Select **Impact** to review [city consequences](#city-consequences).
5. Check **Sources** for the installed editions, weekly health data and model results. **Week of** dates the observation in Paris time. **Fetched** dates the download. Hover over a shortened record for its full text.

| Map symbol | Calls | Facilities |
| --- | --- | --- |
| Coral flame | Fire | Fire station |
| Mint cross | Medical response or rescue | Hospital |
| Gold road | Crash | |
| Blue drop | Flood | |
| Gold lightning | | Mapped defibrillator |

A filled marker indicates the selection. When a call is selected, the dispatch station and assigned hospital can also appear. Select either endpoint to open its facility record. Crowded markers yield to the selected unit.

## Reading the results

- **Active calls** includes queued calls, units working at a scene, transfers and crews returning to their station. Hover for the numbers waiting and missed. A crew remains busy through its return trip.
- **Avg. response** measures game minutes from the initial call to the first crew's arrival, including queuing. It remains blank until an arrival. Daily counters reset at game midnight.
- **Bed load** includes simulated walk-ins, treatment and places reserved en route. Hospital records distinguish adult, child-only and mixed emergency care. The inspector also shows SAMU and SMUR designations when present. A busy SMUR team is a simulated resource. The dispatcher checks age eligibility and capacity. A diversion counts when a closer eligible hospital is full. A long wait for a crew or treatment space can result in a missed call.
- **Live inputs** lets recent aggregate public conditions modify demand. **Baseline** uses a historical calendar. An expired or missing weekly bulletin contributes no flu adjustment. Other eligible signals can still apply in live mode. Recent rain can slow simulated units and increase crash and flood calls. A large event can draw medical calls to its vicinity.
- **+1 unit** adds a simulated crew at each connected dispatch station. **+25% beds** increases treatment capacity at eligible hospitals, rounding up. The city pays $160 per game day for reinforcements and $100 for extra beds. Each price covers the whole map. Settings carry into a saved Paris branch. Switching them off leaves current assignments in place, so load can exceed the reduced capacity until those assignments finish.

## City consequences

**Impact** lists outcomes posted since the city began using Rescue, including previous days. **Calls** and **Sources** show daily dispatch statistics that can include the short history used to initialize the map. Those earlier calls can make the totals differ. Both automatic and manually added calls can have consequences. Selecting **Baseline** changes demand and keeps consequences active.

| Outcome | What changes |
| --- | --- |
| [Building damage](PARIS-RESCUE-DAMAGE.md) | A fire or flood can damage an eligible mapped property within 80 m. Late or missed responses raise the loss. Select a repair marker for a closer view of damage and days remaining. **Locate property** returns to the last affected lot. Medical incidents have no patient address marker. |
| [Resident health](PARIS-RESCUE-CARE.md) | At handover or timeout, the simulation looks for an eligible adult or child who lives nearby. Travel, delays, missed care and AED assistance affect health. A resident can be matched once per city day. |
| [Mortality](PARIS-RESCUE-MORTALITY.md) | A seeded game rule can give an incident a fatal outcome. The city resolves the resident's departure and estate at the next daily census. Normal population replacement can keep the headline population unchanged. |
| [Insurance](PARIS-RESCUE-INSURANCE.md) | For eligible mapped homes, the mutual pays 90% of the repair cost, rounded down. Owners pay the balance. Other property damage counts toward loss without an insurance transfer. |
| [Municipal budget](PARIS-RESCUE-BUDGET.md) | Resolved calls and missed responses cost money. Uninsured damage can raise the city's response cost. The two upgrades accrue by game minute. Review debits in **Budget → Cash movements**. |

The game saves the financial totals, resident health, pending deaths, repairs and extra coverage settings with the city. Loading that branch resumes Rescue with offline demand. In-flight routes, calls and hospital queues restart from a short simulated history. This history incurs no cost or new injury. Rewinding cannot post the same interval twice. A clock jump over three hours restarts dispatch without charging for skipped time. The original city you left when entering Live Paris retains its own state.

## Data behind the map

The [fire directory](PARIS-FIRE.md) combines 2016 locations with 2024 brigade totals. The [hospital and AED directory](PARIS-HOSPITALS.md) uses annual emergency visits as an input for estimating capacity. AED locations come from RATP and SNCF Gares & Connexions, including the SNCF subset under ODbL. Device availability is unknown. The [health model](PARIS-HEALTH.md) describes how the game combines DREES historical demand, weekly Odissé observations and local conditions. None of these sources provides individual emergency calls or vehicle tracking.
