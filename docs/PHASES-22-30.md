# Tidehaven regional compact

Open the city report with **G**, then choose **City Hall**. You can inspect transit before signing. Signing starts a second campaign in the current save, alongside the city charter. It also enables severe weather, repair bills and economic disruption. Save your city first if you want to keep the original starting point.

## Five chapters

Complete these objectives in order. Earlier actions still affect the city, but an objective only counts while that chapter is active.

1. **Trade.** Choose Bayport for larger contracts or Highfield for lower fees. Keep a workforce employed through a 30-day settlement. The city collects trade revenue and pays the shared infrastructure fee. The neighboring towns update population, employment and orders monthly. Relative employment rates shift demand for new housing. The towns are simulated markets, without individual neighboring residents or a separate playable map.
2. **Families.** Make sure residents can reach a park, then send invitations. Three days later, residents try to arrive at noon or 6:50 pm. Their walks, shifts, shopping, medical appointments and property viewings still have to fit. The counter includes residents scheduled in the park at either meeting time. Existing social and family routines handle meetings.
3. **Council.** Select a populated ward and call a referendum. Votes use the latest ward poll weighted by residents, with a preference for local spending and a penalty for weak oversight. A majority and enough cash at the vote fund 30 days of assistance. The district helps households in temporary lodging secure year-long shared leases at two thirds of asking rent. Applicants must clear arrears, cover the deposit and afford the lease. Contracts lower integrity over time. Audits improve it. A scandal reduces public support.
4. **Climate.** Prepare before the next event. Flood, heat, drought and storm exposure depend on infrastructure, parks, water supply and environmental quality respectively. Readiness reduces repair bills and shortens the disruption to three days. The effect on displacement is an estimate. The model does not move individual evacuees. The forecast affects rain, snow and bicycle choices. Live cities keep observed weather.
5. **Employment.** Meet the adult employment target and maintain positive cash for 30 consecutive days. The Gazette records milestones. You can continue running the city after the last chapter.

## Transport and buildings

City Hall shows unassigned legs, transfers and the bus line with the most misses. A single failed connection can leave multiple legs unassigned. The reservation system books a direction only if every connection works. Tomorrow's route search takes the failed service into account for four days. The fare and minutes still come from the selected route. This does not redirect a rider mid-journey.

Buses carry 60 passengers. Hospitals and health campuses have three beds per room. New inpatient requests can be referred to staffed facilities with shorter queues on the same road network. Existing patients keep their place.

Inspect a straight road and open **Span / tunnel**. Use the [span construction guide](AZURE-11-12.md#build-a-raised-shortcut) to prepare both approach streets. Select **Use tunnel** to put the shortcut below the crossing. Check maximum grade, clearance, costs and upkeep. Cars and freight can take the shorter path. Buses and utilities stay on their surface routes. The portal structures cover the entry and exit. The existing surface detour must remain connected.

Office floors, shops and hospital rooms use different lamp colors. They follow the existing opening hours and occupancy. For recorded weather in a live city, expand weather and choose **Past weather**. Choose a report to replay its timestamp. Each comparison uses the same reporting station and a 24-hour interval, accepting reports up to 90 minutes before the target. A dash means the observation is unavailable. Local recordings, estimate labels and the seven-day window still apply.

## Local scenario rules

Put a file named `compact.json` in the game's Unity persistent data directory before opening City Hall. The employment target accepts 40 through 95. The event interval accepts 30 through 180 days. A file over 4 KiB or rules outside those ranges fall back to the defaults below. A signed campaign keeps its own settings.

```json
{"employmentPercent":65,"daysBetweenEvents":90}
```

## Checks

Use the single installed player. Build with `./Tools/mac.sh build` and run the editor suite with `./Tools/mac.sh test`. The following commands exercise the campaign and the long-running default city independently. The decade run starts with 1,000,000 residents. Population and employment can change. It runs 3,650 days, which includes 50 additional days beyond ten 360-day city calendars.

```sh
mkdir -p Build/Phase22
./Tools/mac.sh play --no-build --foreground -screen-fullscreen 0 -screen-width 1600 -screen-height 960 -logFile "$PWD/Build/Phase22/compact.log" -havenDense -havenCompact
./Tools/check-midnight.sh decade
python3 Tools/decade-report.py Build/Phase22/decade-3650.log
```

The report checks the opening population, every date, monthly census and seat audit markers, the final audit and agreement between the daily and monthly economy totals. Use `--progress` during a run for read-only monitoring. The CSV is produced only after the final checks pass. Use a fresh log filename for a separate comparison run.
