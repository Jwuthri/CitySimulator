# Tidehaven Fusion 0.20.4

This build combines the five Phase 2 milestones. Launch **Build → Fusion-0.20.4 → Tidehaven.app**. Start in Port Azure, pause the clock and try these experiments. Save to a separate slot before continuing an older city. Family history starts accumulating as the simulation runs.

## 1. Change a bus route

Open **Buses** and select line 1. Click the turquoise **Timetable** area to see departures for one stop, demand in each direction and the current queue. The arrows select another stop. Departures use the same timetable as the simulated buses.

Return to the line and switch **Local** to **Express**. This loop keeps the first and last stops and serves every other intermediate stop. Residents must use the remaining stops or find another route. Compare the new rider count with the original. Switch back to Local to restore the stops or edit the route.

Click **Auto** to cycle through Frequent, Reduced and Auto. The game adjusts the fleet and monthly cost. The interval beside the button is the planned spacing. Congestion can delay arrivals. Use **Watch boarding** to follow a rider. Service changes support undo.

## 2. Follow two commuters

Open **People**. Click **Walk / cycle** for a cyclist or **Drive / taxi** for a passenger. Their profiles show the trip and household budget. Use **Daily routine** to follow a trip. The cycling animation advances with distance.

Cyclists share the pedestrian routing network. Taxis move through road traffic without a reserved parking bay. A taxi trip includes pickup time and a distance-related household expense. This first version models individual paid trips. Dedicated bike lanes, a dispatchable taxi fleet and rail express patterns remain future work.

## 3. Follow a family

Choose a resident and open **Friends & plans → Family**. A relationship can become a marriage after 18 days of contact and sufficient trust. A birth needs a free household place and an eligible parent. Some single adults can also raise children. Each parent can have two children, at least a game year apart.

A year lasts 360 city days. Residents retire at 65. When a resident dies, their share of savings passes to a surviving spouse or child when one is available. A transfer inside the same household leaves the combined balance unchanged. The wedding and birth counters link to recent family events.

## 4. Run a business

Select a shop and open **Operations → Supply** from its building or staff panel. Try local buying, imported goods or automatic sourcing. Automatic purchasing fills shortfalls with imports. Local purchasing can leave an order unfilled. Check inventory and profit, then visit a supplier to see the same deliveries from the factory’s side.

Raise the company wage premium in five-point increments. Compare payroll, staff satisfaction and profit. A business that runs out of capital closes for 14 days. Its workers lose their jobs and can start applying again after two days. Wholesale quantities and costs are recorded in the ledger. Each delivery does not spawn a separate truck.

## 5. Negotiate a lease

Open **Housing → Browse homes → Household budget → Terms**. Ask for 5% or 12% off the rent for six months. The owner can reject the offer. Buyers need savings for a 10% down payment and enough room in the monthly budget. Owners can prepay principal.

Three missed payments can trigger foreclosure or displacement. A household in temporary lodging retains its registered address and commute. It may regain a lease or secure shared housing when it can afford it. The housing overview links to households in difficulty and flags low- and middle-income lots where rents rose at least 10% from the initial listing.

## 6. Watch a rush hour

Use **Tab → Traffic** around 08:30 or 17:30. Pink roads indicate temporary accidents. **Find accident** locates one when present. Hover to check the remaining clearance time. A green signal can still hold cars if the exit is blocked. On straight grid roads, through drivers can pass slower freight when there is room. Passing is disabled on mapped roads, bridges, junctions and bus corridors.

Press **F3** after the map loads to inspect frame time, the worst frame and the active traffic renderer.

## Verification

Unity 6000.3.24f1 built the universal Mac app from `be77e64`. The editor suite exercised traffic conflicts, a family save replay, estate balances, supply accounting, business closures, leases, foreclosure, rehousing, transit and all original city checks. The player replay followed a cyclist and a taxi passenger, opened the new panels, changed bus service, verified its temporary save and undid both changes.

The extracted release ran on an Apple M5 Pro at 1600 × 960. The camera route pans and zooms after loading each city. These times come from the wall-clock intervals in the CSV traces.

| Windowed run | Frames | Average FPS | P95 | Longest frame |
| --- | ---: | ---: | ---: | ---: |
| Eastbank camera | 600 | 118.7 | 10.1 ms | 18.8 ms |
| Tokyo camera | 600 | 70.8 | 18.6 ms | 36.6 ms |
| Eastbank forced GPU traffic | 240 | 119.3 | 9.6 ms | 17.3 ms |

The GPU traffic test also checked walker and driver picking. The separate offscreen tests covered one million residents and 64 midnight transitions. The longest measured frame across the midnight transitions was 9.42 ms. The 100,000-resident editor benchmark measured a median simulation step of 21.19 ms over 20 days. Editor and offscreen timings exclude window presentation.

From the project root, run `bash Tools/mac.sh test` for editor checks and `bash Tools/mac.sh build` to rebuild. To replay the Phase 2 tour with screenshots, close the app first and run the following command from the project root.

```sh
Build/Fusion-Master/Tidehaven.app/Contents/MacOS/Tidehaven -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -havenQA -phase2QA -logFile "$PWD/city-life.log"
```
