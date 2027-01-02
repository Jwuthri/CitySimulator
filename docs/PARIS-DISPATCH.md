# Live Paris emergency dispatch

Every call, crew, travel time, street closure, treatment space and patient in this layer is fictional. The model runs locally in the game. No dispatches, reports or changes go to public services. Dispatch uses its own queues. [Consequences](PARIS-EMERGENCY-MAP.md#city-consequences) use the city’s residents, housing ledger and treasury.

## What drives a call

[ParisEmergency.cs](../Assets/Scripts/LiveParis/ParisEmergency.cs) loads the shipped [BSPP station and activity data](PARIS-FIRE.md), [hospital and AED directory](PARIS-HOSPITALS.md) and [health profile](PARIS-HEALTH.md). Stations and emergency departments need a mapped street within 300 m. AEDs use their recorded positions. Directory coverage extends beyond the playable area, so map counts can be smaller.

[ParisDispatch.cs](../Assets/Scripts/LiveParis/ParisDispatch.cs) divides annual BSPP interventions by the days in the report year and scales by 1.45 million modeled people divided by the report catchment. The result, limited to 80–420 interventions per day, is a reference rate. The 1.45 million assumption approximates central map exposure. Only selected categories enter the game.

Each game minute gets independent seeded draws for the categories below. For categories other than crashes, divide the reference rate by 1,440 and multiply by the category factor and hour weight for each probability. The weights are 0.55 from midnight, 1.05 from 06:00, 1.25 from 10:00, 1.20 from 18:00 and 0.85 from 22:00. Their daily mean is one.

| Call | Factor |
| --- | --- |
| Medical | BSPP medical share × modeled health demand |
| Fire | Annual fires divided by annual interventions |
| Crash | Separate [BAAC model](PARIS-ROAD-RISK.md) using 2,568 / 365 × hourly factor / 1,440 per minute. Traffic calming multiplies this by 0.88. |
| Flood | 0.35 × rain² |
| Additional medical call at a crowd hotspot | 0.46 × strongest mapped event load |

Rain shifts simulated crashes toward sectors with a high share of recorded rainy collisions while preserving the daily mean. The emergency engine uses its legacy 0.052 × (1 + rain) factor only without a district risk model. [Cooling access](PARIS-COOLING.md) can reduce and redistribute heat-related medical calls.

Rain and event load range from zero to one. The live inputs include recent precipitation and the strongest active crowd hotspot. Historical replay and baseline mode remove those two modifiers. The health profile supplies calendar factors and eligible live health and environmental signals. Random calls sample mapped street tiles. Hotspot calls and player exercises seek a nearby street within 800 m. A player fire requests a rescue and a player medical call tests the cardiac scenario. These rules and all timings below are gameplay assumptions.

## Resources, movement and road effects

- Each fire station shares three crews across firefighting, rescue and ambulance calls. Reinforcement adds one crew per station. Rescue and cardiac requests get first access to free units during queue processing.
- Each hospital with a recorded SMUR service supplies one simulated mobile team for cardiac calls and medical rescues. The dispatcher includes those sites alongside fire stations in its distance ordering. The SAMU designation appears in the facility inspector. No dispatch centre activity is observed.
- Dispatch tries up to three eligible sites per attempt, ordered by direct distance. Each movement needs a street route. Failed searches rotate through candidates every three minutes. Responding and transport vehicles get priority, with a 40 km/h base speed and reduced congestion penalties. Return trips use 28 km/h. Rain adds up to 25% to travel time. Each leg keeps its route and timing once assigned.
- Fire, flood and crash calls block the incident road from queue entry through scene work, including any crash transfer wait. They release it on departure or timeout. The game publishes the set of affected roads to Paris mobility. Multiple calls can share a road.
- Scene work takes 65 minutes for fires, 42 for flooding, 35 for crashes and 27 for medical calls, plus 0–14 minutes. A 35% draw on fires requests a separate medical crew on arrival. Eight percent of ordinary medical calls use the cardiac scenario. An AED point within 175 m reduces its scene timer by five minutes. This proximity test does not establish device access or clinical benefit.
- Crews stay busy during transport, a ten-minute hospital handover and return to station. If a return path fails, the crew spends 30 minutes repositioning with no invented route drawn on the map.

## Emergency department pressure

Medical and crash transfers require a reachable emergency department. Fourteen percent of medical calls require pediatric care. Adult transfers skip child-only sites. A nearer eligible department at capacity can cause a diversion. A treatment space is reserved before departure and remains occupied for 90–270 minutes after arrival. Base spaces equal rounded annual visits divided by 3,000, limited to 8–40, or 18 when activity is unknown. Expansion adds 25% rounded up. Ending either capacity boost honors work in progress.

Routine activity competes for these spaces. The model scales citywide daily visits by 1.45 / 2.1 for map coverage and 0.70 for visits using a modeled space. It subtracts 0.72 times the daily intervention reference rate to allow for crew transfers, then multiplies by health demand and limits the result to 0–1,900 routine arrivals per day. These use the same hourly weights, take the least loaded available spaces after crew transfers, and leave the model if all departments are full.

## Reading results

**Waiting** combines requests for a crew and transfers awaiting a space or route. **Served** counts arrivals at scenes. Mean response time includes crew queue time. **Admitted** counts completed transports to the emergency department, without implying inpatient admission. **Missed** counts dispatch or transfer requests still unresolved after roughly an hour. A served call can later miss a transfer. The model makes no inference about patient outcomes.

The simulation advances in whole game minutes and interpolates vehicle positions between ticks. Daily counters reset at midnight while crews and treatment reservations carry over. Entering the simulation, rewinding or jumping forward over 180 minutes initializes routine occupancy and simulates a 75-minute window with current conditions. Daily counters therefore describe only the simulated period since the latest reset. The layer has no historical incident archive.

[ParisRescueOutcomes.cs](../Assets/Scripts/LiveParis/ParisRescueOutcomes.cs) posts each new call once. Fire and flood losses settle at first arrival or timeout. Medical and crash outcomes settle on handover or timeout. Historical calls used to populate the map are excluded. Operating costs, optional coverage and prior settlements use separate counters in the saved ledger. [City consequences](PARIS-EMERGENCY-MAP.md#city-consequences) links to the five sets of rules and checks.

[ParisDispatchChecks.cs](../Assets/Scripts/LiveParis/ParisDispatchChecks.cs) exercises the state machine with controlled routes, including disconnected stations, queueing, priority, expansion, child-only departments, diversion, rescue, unserved calls and resource release. [ParisEmergencyFlight.cs](../Assets/Scripts/LiveParis/ParisEmergencyFlight.cs) also drives the playable map, checks street closures and release, exercises the inspector and scenario switches, and follows two simulated hours of dispatches. A targeted residential fire tests the connection to the housing ledger. It also verifies cash reconciliation, treatment, repair timing, compact serialization of a representative resident and pending outcomes, and a seeded death at the following census. Run from the project root after building the shared player.

```sh
mkdir -p Build/ParisRescue
./Tools/mac.sh play --no-build --foreground -screen-fullscreen 0 -screen-width 1600 -screen-height 960 \
    -liveParisQA -mappedWalkQA -parisGameQA -parisEmergencyQA -runInBackground \
    -logFile "$PWD/Build/ParisRescue/qa.log"
```

The current central map admitted 20 stations, 9 emergency departments and 200 AEDs on 2 January 2027. The selected hospitals include one SAMU site and four SMUR sites. Counts can change with map coverage or imports.
