# Tidehaven regional compact

For housing, hiring and the five million resident stress test, see [phases 31–33](PHASES-31-33.md).

Open the city report with **G**, then choose **City Hall**. You can inspect transit before signing. Signing starts a second campaign in the current save, alongside the city charter. It also enables severe weather, repair bills and economic disruption. Save your city first if you want to keep the original starting point.

## What each phase adds

| Phase | Where to try it | Scope |
|---|---|---|
| 22 · Stability | Run an established city, then save with **F5** or **⌘S** | Staffed referrals, larger buses, employer recovery and faster placement of displaced families. Large passive cities can write a save in the background. |
| 23 · Transportation | Transit and the road inspector | Dispatch can switch to another service at the same fare. Add two or four connecting roads to a raised crossing or tunnel. |
| 24 · Resident life | Families | Host a park holiday, then schedule repeat invitations around work, family and appointments. |
| 25 · Regional economy | Region | Two towns compete for jobs and trade. Rail ridership reduces the shared infrastructure bill. |
| 26 · Government | Council → Assembly | Ward polls allocate seats. A council vote can fund lease access in all four wards. |
| 27 · Climate | Climate and the Gazette | Households leave for shelter and return when the emergency ends. Follow their stays in the emergency desk. |
| 28 · Visuals | Street view and road inspection | Building lights reflect occupancy. Proposed approach roads appear as lot outlines. |
| 29 · Live cities | Real maps → Amsterdam → Explore online | Follow weather reports, aircraft when available, local places and recorded weather in the eighth real city. |
| 30 · Campaign | Campaign → Awards | Five chapters, four additional distinctions, local scenario settings and release checks. |

## Five chapters

Complete these objectives in order. Earlier actions still affect the city, but an objective only counts while that chapter is active.

1. **Trade.** Choose Bayport for larger contracts or Highfield for lower fees. Keep a workforce employed through a 30-day settlement. The city collects trade revenue and pays the shared infrastructure fee. Each regional commuter and train rider reduces the current bill by $1, up to $40 per population tier. The neighboring towns update population, employment and orders monthly. Relative employment rates shift demand for new housing. The towns are simulated markets, without individual neighboring residents or a separate playable map.
2. **Families.** Make sure residents can reach a park, then send invitations. Three days later, residents try to arrive at noon or 6:50 pm. Their walks, shifts, shopping, medical appointments and property viewings still have to fit. The counter includes residents scheduled in the park at either meeting time. Turn on repeat invitations to schedule future events. The city pays when invitations go out, three days before each event. Insufficient funds stop the series.
3. **Council.** Select a populated ward and call a referendum. Votes use the latest ward poll weighted by residents, with a preference for local spending and a penalty for weak oversight. A majority and enough cash at the vote fund 30 days of assistance. The district helps households in temporary lodging secure year-long shared leases at two thirds of asking rent. Applicants must clear arrears, cover the deposit and afford the lease. Contracts lower integrity over time. Audits improve it. A scandal reduces public support.
4. **Climate.** Prepare before the next event. Flood, heat, drought and storm exposure depend on infrastructure, parks, water supply and environmental quality respectively. Readiness reduces repair bills and shortens the disruption to three days. Shelter assignments keep households together. The city looks for a connected school or park with water and power and uses the street frontage as a fallback. The lease or deed stays in place. A fire at home supersedes the shelter order. The forecast affects rain, snow and bicycle choices. Live cities keep observed weather.
5. **Employment.** Meet the adult employment target and maintain positive cash for 30 consecutive days. The Gazette records milestones. You can continue running the city after the last chapter.

## Assembly and housing

On the first poll after signing and at later polls, each populated ward assigns three seats proportionally using the highest averages method. The incumbent's share comes from ward approval. Rivals compete on infrastructure and integrity, park access and unemployment. The largest opposition bloc takes office if the mayor loses. Ties use party order starting after the incumbent.

The Labour League supports a citywide lease ordinance. The Green Alliance requires at least 70 contract integrity and the Civic Union requires 90. More than half the seats and four ward grants’ worth of cash provide shared lease access citywide for 30 days. The next vote opens after 30 days. The ordinance does not replace the chapter’s ward referendum. Overlapping grants do not stack benefits.

After a first missed payment, a renter can receive a six-month lease reduction if the new rent covers at least 40% of asking rent and the household can repay its arrears within the term. Existing debt, receipts and deposits stay on the books.

A separate rent allowance applies even without the compact. Eligible non-owner households without wages or tax liability can receive up to $900 towards the gap between their disposable budget and an affordable lease. Payments count toward the city benefits bill. Households still need to repay arrears and cover the deposit.

## Transport and buildings

City Hall shows unassigned legs, transfers and the bus line with the most misses. A single failed connection can leave multiple legs unassigned. The reservation system books a direction only if every connection works. Before assigning seats, it can replace one unavailable service with another at the same platforms, mode and fare if both journeys fit. Tomorrow's route search takes the failed service into account for four days. The fare and minutes still come from the selected route. This does not redirect a rider mid-journey.

Buses carry 60 passengers. Hospitals and health campuses have three beds per room. New inpatient requests can be referred to staffed facilities with shorter queues on the same road network. Existing patients keep their place.

Inspect a straight road and open **Span / tunnel**. Use the [span construction guide](AZURE-11-12.md#build-a-raised-shortcut) to prepare both approach streets. Select **Use tunnel** to put the shortcut below the crossing. Check maximum grade, clearance, costs and upkeep. Cars and freight can take the shorter path. Buses and utilities stay on their surface routes. The portal structures cover the entry and exit. The existing surface detour must remain connected. Reopen the finished span and select one or both sides, then set spacing from two to five lots. The approach roads run between existing two-way roads. Check the marked lots and quote, then choose **Connect**. Undo removes the batch together. These are surface connections, with normal road intersections and turns.

Office floors, shops and hospital rooms use different lamp colors. They follow the existing opening hours and occupancy. For recorded weather in a live city, expand weather and choose **Past weather**. Choose a report to replay its timestamp. Each comparison uses the same reporting station and a 24-hour interval, accepting reports up to 90 minutes before the target. A dash means the observation is unavailable. Local recordings, estimate labels and the seven-day window still apply.

## Live Amsterdam

Choose **Real maps → Amsterdam**. Starting a city runs the game simulation. **Explore online** uses a separate live view. Use **⌘G** and search for **ams rijksmuseum**. The map contains 90,425 building polygons and 7,453 named activity locations. Streets, buildings, terrain and places come from OpenStreetMap contributors via OpenMapTiles and OpenFreeMap. The import commands are `python3 Tools/Maps/amsterdam.py` and `TIDEHAVEN_ATLAS=12 python3 Tools/Maps/suburbs.py` with the project map dependencies installed.

Live coverage uses airport weather at EHAM and EHRD and available ADS-B reports. Traffic and walking activity are estimates. This map has no live transit timetable or bike-share feed. Empty aircraft coverage does not imply an empty sky.

## Local scenario rules

Put a file named `compact.json` in the game's Unity persistent data directory before opening City Hall. The employment target accepts 40 through 95. The event interval accepts 30 through 180 days. Repeat intervals accept 30 through 720 days. The first hazard can be 1 for flood, 2 for heat, 3 for drought or 4 for storm. A file over 4 KiB or rules outside those ranges fall back to the defaults below. A signed campaign keeps its own settings.

```json
{"employmentPercent":65,"daysBetweenEvents":90,"firstHazard":1,"festivalDays":360}
```

## Large saves

At 100,000 residents and above, saves use the THB1 format. City metadata stays in JSON. Residents, household accounts, family records and social ties use fixed columns in batches of 4,096 rows. The five sections compress independently so the game can write and load them in parallel. Smaller cities still use gzip JSON. This build reads both earlier JSON formats. **Older builds cannot open new THB1 saves.**

Use **F5**, **⌘S** or the Save button. In an idle city the game can keep drawing the last street scene while it captures residents in the background. An open inspector can require the capture to finish on the main thread. Switching cities or saving on exit waits for the write to finish.

At midnight the game can redraw the scene while it updates street trips, reviews firms, ranks candidates for promotion and assigns displaced households. Camera movement with WASD, Q/E and the arrow keys can continue during this work. Starting an edit or inspecting a resident can still require the simulation to finish first.

## Checks

Use the single installed player. The full release script runs the editor tests and builds it. Follow with the two charter calendars and the campaign, housing, shelter, live, save and one-year tests. Run the decade separately for 3,650 days, including 50 additional days beyond ten 360-day city calendars.

```sh
./Tools/check-fusion.sh
./Tools/check-charter.sh all
./Tools/check-compact.sh all
./Tools/check-compact.sh decade
```

The compact script writes test logs, screenshots and assembly digests under `Build/Phase30`. It also accepts `campaign`, `live`, `saves` and `year` individually. The optional decade test starts with 1,000,000 residents. Population and employment can change.

### Isolated decade on Mac

Run `caffeinate -s python3 Tools/isolated-decade.py` directly from the project, outside a Unity job slot. This command waits for both shared slots and the project editor to become available. It runs the economy replay check, builds the Mac player and measures the full decade sequentially. Other launches through `Tools/mac.sh` wait for the benchmark to finish. The runner checks for other Unity editors and Tidehaven players every two seconds. It rejects overlapping processes or a change in the player signature or managed assembly. The temporary sleep assertion applies on AC power.

For an unattended run, use `caffeinate -s python3 Tools/isolated-decade.py --offscreen`. This uses the same Mac app with `-batchmode -havenRender`. It verifies Metal initialization and explicit 1600 × 960 camera rendering. It does not exercise window presentation, HUD interaction or keyboard input. Keep these timings separate from windowed results. To repeat a known signed build without running the editor or rebuilding, add `--installed` followed by the full managed assembly SHA-256 from a previous run.

The results directory under `Build/IsolatedDecade` contains the run log, launch and final digests, process samples, city audits and frame timings. Use `python3 Tools/decade-report.py <path-to-decade.log> --progress` to follow an active test. The `queue` column measures the initial work to start a night. The `review` column includes the time between frames while a weekly review is in progress. The `slowGC` column counts intervals of at least 100 ms in which the managed collection counter increased. This timing alone cannot establish the cause of a pause.

### Reading the checks

The lodging check places families from 180 damaged buildings in a fresh city. It compares each household and every reserved bed with the original search, then repeats the comparison after repairs.

The decade run checks the opening population, every date, monthly census and seat totals, the final audit and agreement between daily and monthly economy totals. After the 3,650 measured nights it tests an autosave and a manual save, switches cities, reloads both saves and advances to day 3,652. These last two days are outside the timing sample.

For read-only monitoring run `python3 Tools/decade-report.py Build/Phase30/decade.log --progress`. A complete run produces `decade.csv` for audited dates and `decade.timings.csv` for every night. The longest interval between frames is `peak`. The longest simulation poll and scene replay are `pollMax` and `replayMax`. The `peakFrame` column identifies the slowest interval, counting from one. The `peakPoll` and `peakReplay` columns measure just those two operations within that interval. A stage that spans several frames can take longer than any single interval. Metal rendering failures fail the check. If a build replaces the player during a run, the script warns and records both assembly digests. The benchmark reuses its log name, so retain results you want to compare under a different name.
