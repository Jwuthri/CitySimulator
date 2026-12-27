# Tidehaven development plan

The goal is a city builder where a choice at street level changes daily life and the city budget. A player should be able to pick a resident, see why they chose their commute, change a street or service, and check what improved.

## Atlas • playable scope

| Area | What to try | What it models |
| --- | --- | --- |
| Regions | Choose Cities or press M | Seven mapped centers, six original starts and two empty landscapes on 262,144 lots |
| Streets | Drag a road or click three points with R | Straight streets, curves, junctions, bridges, traffic and access to utilities |
| Rail | Press L | Four metro and four regional train lines, fares, headways, live trains, station access and travel choices |
| Buses | Press V and choose a line | Eight editable loops with up to 24 stops each, fleets, fares, loads, route breaks and service costs |
| People | Press P or inspect a home or workplace | Persistent individuals with ages, jobs, school, income, needs, routines and travel choices |
| Development | Open Homes, Shops or Industry | Choose a building type and economic tier independently, then watch demand and services affect growth |
| Construction | Choose Build preview or open J | Rotatable models, day controls, active projects, local development issues and a timeline for each site |
| Stress testing | Start Eastbank | A playable city with 100,000 initial residents and eight bus routes, plus editor and in-game benchmarks |
| Services | Open tools 5 through 9 | Three choices per service with different prices, maintenance, supply or coverage |
| City management | Open T, C or G | Taxes, policy effects, coverage, demand, finances and grant milestones |

## Mapped regions

Atlas covers 8.192 km square in each of Tokyo, Barcelona, Dubai, Paris, San Francisco, New York and London. Future work includes larger streamed regional boundaries, terrain elevation, calibrated land uses and GTFS timetables for the existing transit systems. See the [importer](Tools/Maps/README.md) and [user guide](README.md) for data sources, assumptions and limitations.

## Original world scenarios

Each city is an original compressed interpretation. The river or bay, a few districts, streets and a signature landmark help orient the player. A city starts with residents and a bus network, and the player can expand into surrounding land.

| City | Focal point | First playtest |
| --- | --- | --- |
| Paris | Eiffel Tower and the Seine | Compare bus routes between opposite banks |
| San Francisco | Golden Gate Bridge and the bay | Inspect north–south commuter access |
| New York | Statue of Liberty and Manhattan | Check whether transit reaches high-density offices |
| London | Elizabeth Tower and the Thames | Connect a residential district to a workplace across the river |

## Next milestones

The items below are proposals. They are outside the current build.

1. **Make growth easier to understand.** Add construction history, filters, district totals and a before-and-after breakdown of income and expenses. Add multiple named save slots with city thumbnails and recovery. A test city should explain every vacant lot and resume mid-build from any slot.
2. **Deepen the housing economy.** Group residents into households, simulate rents and ownership costs, and give households spending limits. Add townhouses, mixed-use buildings, social housing and detailed unit availability. Track income, vacancy and displacement by neighborhood. Check that adding affordable housing actually improves access for lower-income residents.
3. **Improve roads and mobility.** Add movable spline handles, curved frontage lots, avenue widths, intersection rules, cycle paths, pedestrian crossings and parking. Add transfers, line timetables, trams and passenger ferries. Measure waiting time, route reliability and mode share before and after a closure.
4. **Expand city services and industry.** Add fire response, waste collection, emergency care, freight deliveries and balancing for imports and exports. Model service vehicles, response times and queues. Simulate an isolated district to check that shortages and recovery make sense.
5. **Expand the world catalog.** Refine each starter with further landmarks, regional streets, parks and building sets. Candidate next maps include Amsterdam, Rio de Janeiro, Singapore and Sydney. Build an authoring tool for coastlines, roads, districts, landmarks and route validation. If real geographic data is used, record its license, source, date and attribution with the map.
6. **Improve long-term play.** Add district budgets and ordinances, election goals, optional disasters, scenario objectives, a guided first city and a sandbox mode with editable starting conditions. Test a profitable year from empty land and a recovery scenario in every populated start.
7. **Prepare for distribution.** Add remappable controls, accessible colors and text scaling, controller support, localization, signed builds and testing on additional machines. Windows and other platforms require separate builds and validation.

## Performance and quality checks

- Run deterministic simulation checks after changes to growth, networks, employment, bus trips, taxes and saves. Check that unfinished buildings do not house residents, fill jobs or deliver services.
- Compare the same flyover at normal and accelerated simulation speeds. Report frame-time spikes as well as averages. Test each city, both graphics presets and multiple zoom levels.
- Expand the three CPU benchmark sizes and Eastbank flyover with real, player-developed cities. Track memory, startup, save latency, road editing and simulation time. A starter-city frame rate alone cannot establish the maximum sustainable population.
- Keep simulation work independent of drawing. Continue batching geometry by district, caching detail levels, reusing visible vehicles and skipping empty parcels. Profile before increasing map size again.
- Maintain a migration test for every public save format and keep the previous release playable until the replacement passes its checks.
