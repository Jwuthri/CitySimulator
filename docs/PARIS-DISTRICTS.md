# Paris districts

Open **Cities → Real maps → Paris → Live** and select **Districts** beside **Rescue**. Select a marker for local numbers. **Prev** and **Next** include locations hidden by overlapping markers. **Locate** moves the camera to the selection. **Overview** returns to central Paris.

The selected marker gives context for a **citywide** decision. Toggle the policy at the bottom of each tab. The daily total covers all five tabs. The sources describe historical activity, infrastructure and recent conditions. The game creates the individual events and estimates the effects of each policy.

| Tab and source | What changes in the city | Optional policy per game day |
| --- | --- | --- |
| [Safety · ONISR BAAC](PARIS-ROAD-RISK.md) | 2,568 recorded injury collisions in the playable area in 2025 set a baseline of 7.04 simulated crashes per day. Hour, sector and rain affect placement. Rescue vehicles respond and streets can close. | **Calm traffic** costs $60 and lowers the expected rate by 12% to 6.19 a day. |
| [Rent · DVF and Paris reference rents](PARIS-PRICES.md) | 9,633 sales and 80 quartier benchmarks influence home prices and asking rents. The map intersects 74 quartiers. The displayed euros per m² are historical references. | **Rent relief** costs $60 and cuts surveyed asking rents by 8% at appraisal, subject to rounding, floors and freezes. Existing leases change on renewal. |
| [Streets · Dans Ma Rue](PARIS-UPKEEP.md) | 182,945 reports in 240 sectors inform simulated cleaning, collection and repair queues. Waiting jobs and active works add traffic pressure on nearby roads. | **+4 street crews** costs $80. More crews can work at once, clearing backlogs over time. |
| [Heat · Parks and drinking water](PARIS-COOLING.md) | 391 green sites and 695 fountains provide relief above 28 °C. Hours, walking distance and capacity affect excess medical demand. The 47 fountains unavailable at import remain offline. | **Cool streets** costs $60 and extends eligible opening hours and increases simulated water service. |
| [EVs · Bélib’](PARIS-CHARGING.md) | 1,620 connectors at 323 sites receive simulated drivers. Recent reports reserve or remove capacity. Queues add road pressure and charging adds estimated grid load. | **Extra EV bays** costs $80 and adds one simulated bay at each site. Shorter queues can mean higher peak electricity demand. |

## What updates

The five inventories and historical profiles ship with the player. Each source page above links the origin, filters, importer and checks. Regenerate and rebuild to change an edition. The [background updater](EXTERNAL-DATA.md#background-updates) handles other surveys separately.

For a source check, select **Paris clock → Districts → Bélib’ reports**. The [command-line checker](DATA-HEALTH-CLI.md) also supports `--city 5 --feed charging`.

During focused Live Paris play, the game requests connector states every five minutes. **EVs** shows the number of recent observations and their newest age. A report older than 20 minutes cannot describe current availability. The charging model uses simulated capacity for unknown states. The heat model uses the existing weather input, allowing observations up to two hours old. Missing temperature switches off heat demand. Replay and reopened offline branches have no live inputs for these layers.

**Rescue → Baseline** excludes weather effects from dispatch. Cooling applies only to the extra medical demand from heat. The model samples up to four roads and weights the choice by remaining exposure. [Dispatch](PARIS-DISPATCH.md) handles resulting calls. Street and EV queues feed the traffic model on its next update. The power model distributes the estimated charging load proportionally over existing cables. The displayed RTE regional observation stays unchanged. This estimates a game scenario and can overlap with charging already present in aggregate consumption.

## Costs and saves

All five policies together cost **$340 per game day**. The city pays in whole dollars for elapsed game minutes, carrying the fractional balance. Payments stop at available cash. Initial history, paused frames, previously billed minutes and clock jumps larger than three hours incur no new charge. See **Paris district policies** in the cash statement.

A saved playable Paris branch keeps decisions, payments and the billing clock. Reopening regenerates queues from the installed inputs and game time. No live report is saved as a current observation. Ordinary cities continue to use their own prices and simulation rules.

## Verify in the player

Run from the project root when the shared player is available.

```sh
mkdir -p Build/ParisDistricts
./Tools/mac.sh build
./Tools/mac.sh play --no-build --foreground -screen-fullscreen 0 -screen-width 1600 -screen-height 960 \
  -liveParisQA -mappedWalkQA -parisGameQA -parisLocalQA -runInBackground \
  -logFile "$PWD/Build/ParisDistricts/qa.log"
```

The [player check](../Assets/Scripts/LiveParis/ParisLocalFlight.cs) selects the five tabs, exercises policies, compares a simulated 38 °C evening, advances two hours and checks the treasury, a compact save and a rewind. Source checks and the player exercise use separate fixtures. Simulated changes are gameplay assumptions and cannot establish how a real intervention would perform.
