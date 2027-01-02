# How Paris data affects play

In playable Paris, **Events** shows estimated local impacts when a matched SNCF departure is disrupted or riders switch to Vélib’. **Crime → Simulated alerts** shows the current patrol priority during daytime hours. Both panels describe model outcomes. The game receives no police dispatches, passenger manifests or individual bike journeys.

## Live travel inputs

The simulation takes the latest accepted data from the existing Live Paris session. It applies these two effects only while the game date matches today's Paris date, the calendar is enabled and no history playback or scripted event is active. The game clock can run faster than Paris time. The latest stock therefore models what riders could use on this game day, even when the simulated hour differs from the current hour. The model clears unavailable inputs and retains the ordinary transit and road simulation.

| Input | Ingestion and freshness | Gameplay effect |
| --- | --- | --- |
| SNCF updates | The service feed supplies dated train numbers, cancellations and delay seconds. CityPulse supplies ParisTransit with a sheet received within the last 180 seconds. Receipt time alone does not timestamp each change. ParisMainline.bin supplies the timetable and station geometry. The matching key is the exact service date and train number, including the calendar mask and the Paris clock change. | Outbound TGV, TER and Intercités cancellations or delays of at least ten minutes add pickup pressure within 380 m of the station and increase local footfall. A cancellation takes precedence over duplicate delay rows. Inbound services, Eurostar, unmatched numbers and fallback weekdays are excluded. |
| Vélib’ inventory | The primary GBFS station feed supplies bike counts, open flags and available return spaces. The installed ParisVelib.bin supplies station coordinates and routes. The snapshot and both station reports must each be at most 195 seconds old, with 30 seconds of tolerance for clocks ahead. The backup map and recorded examples never supply this model. | After alternatives by transit have been tried, about a third of each remaining car or taxi cohort can switch to bikes. Each end needs a compatible dock within 350 m, a connecting route and a trip of at least 500 m between stops. Simultaneous groups share the available bikes and return spaces. The model subtracts those riders from taxi demand. |

The SNCF effect begins ten game minutes before departure and lasts until the delayed departure, capped at 45 minutes after schedule, or 30 minutes after a cancellation's scheduled departure. The game uses a pressure score of 5–12 for delays and 18 for a cancellation. This is an assumption for traffic and pedestrian simulation. The existing local transit disruption model separately handles Métro and RER capacity. A delayed TGV does not remove Métro seats.

The bike model uses the same onward stop proxy as the existing transfer calculation. Each ten-minute rider window is evaluated against one stock snapshot. It never edits measured inventory or generates purported live trips. The line detail's road total includes cyclists. The Events count is the bicycle subset. Daily pickup planning totals describe demand before stock allocation.

## District policies

[Districts](PARIS-DISTRICTS.md) connects historical collisions to dispatch, property benchmarks to housing, street maintenance to traffic, cooling access to excess medical demand, and EV queues to traffic and electricity. Each tab shows the source edition and cost of a citywide intervention. Connector observations have their own freshness checks. City policy spending and decisions travel with the saved branch.

## Paris rescue

[Rescue](PARIS-EMERGENCY-MAP.md) generates calls from aggregate inputs. Fires, crashes and floods temporarily close mapped streets to city traffic. The [dispatch engine](PARIS-DISPATCH.md) tracks crews, treatment capacity, transfers and diversions. The [Impact tab](PARIS-EMERGENCY-MAP.md#city-consequences) shows how local response times affect simulated health, mortality, repairs and insurance. The city pays for calls and optional extra crews or treatment capacity. These outcomes persist in the saved city.

## Annual crime statistics

The installed ParisCrime.json contains SSMSI annual counts and simplified Paris district boundaries. The existing deterministic schedule spreads the eligible 2025 offences over 365 game days. For each hourly patrol from 08:00 through 19:00, the game ranks districts by simulated reports during the previous completed hour, breaking ties by recency. It chooses a drivable road inside the highest-ranked eligible district within 1.2 km of its centre. If no such road exists, it tries the next district, then the ordinary rotating patrol.

The existing dispatcher still requires an available, staffed police station and a viable route. Emergency calls keep priority. The destination is a patrol area. It does not represent an incident address or a prediction of personal risk.

## Reproducible player checks

Use the standard Mac player after building from this project.

```sh
./Tools/mac.sh play --no-build --foreground -liveParisQA -parisGameQA -parisCrimeQA -mappedWalkQA -logFile "$PWD/Build/ParisCrime.log"
```

The flight checks district geometry, patrol routing eligibility and annual totals. It selects an outbound trip from the installed timetable and injects synthetic corrections into a separate network. It checks delay and cancellation semantics, service dates, expiry, road pressure, bike and dock limits, closure, stale station data and rider conservation. Look for `Paris crime QA passed` and a zero exit status. The fixtures exercise the game model without requiring an actual interruption or a working live endpoint.
