# Île-de-France day lab

Open [Day lab](http://127.0.0.1:8765/day) with [ParisTransit.command](ParisTransit.command) running. The regional Python simulator and its read-only local viewer are separate from the Unity game. This experiment follows one synthetic weekday. The original [morning](TRAFFIC.md), [learning](LEARNING.md) and [calibration](CALIBRATION.md) runs are preserved.

## Read the saved experiment

- **Daily life** shows activity in 15-minute samples. Play the day, click the chart or move the time control. Select a commune or Paris arrondissement to see local activity and road flows. People in motion count at home for the activity chart and are excluded from utility demand. The bottom panels distinguish local hourly traffic from regional day totals.
- **Failures** traces the loss and recovery of each service. Orange marks an interruption or reduced treatment capacity. A person-hour means one person exposed for an hour, or four people for 15 minutes. The same emergency call appears in every branch, chosen for the largest combined increase in dispatch-to-scene time and treatment wait in the uncontrolled disruption. This is an extreme example.
- **Planning agents** compares feasible action combinations with the same unmitigated incident. Switch objectives and lower the available budget to rerank the completed experiments. Inspect a result to load its time series and diaries. The star in the scenario selector marks the initially saved winner.
- **One resident** accepts a zero-based representative ID. The driver example has the largest increase in return arrival time among returning car commuters who arrive by midnight. Compare total travel time and the day's sequence of activities. IDs are synthetic and specific to this day build.

The worked example removes the modeled local power supply in the 12th arrondissement of Paris from 17:00 to 20:00 on the January 5, 2027 timetable. This is a hypothetical event. The illustrative budget is seven points. No real incident, equipment locations, switching procedures or project prices are implied.

| Regional outcome | Typical day | Disruption | Feeder protection and pump backup |
| --- | ---: | ---: | ---: |
| Areas with a power loss | 0 | 3 | 1 |
| Person-hours without power | 0 | 613,493 | 435,421 |
| Person-hours without water pressure | 0 | 507,163 | 0 |
| Crossings at unpowered signals | 0 | 138,805 | 12,415 |
| Evening riders missing a connection | 8,545 | 20,380 | 15,350 |
| Patients who waited for a treatment place | 390 | 414 | 412 |

The model links the 12th to Saint-Mandé and Vincennes by proximity. The balanced plan keeps both neighboring areas online and maintains pump service. The primary outage continues. The mobility agent instead selects signal backup. The emergency-care agent combines extra crews, hospital power and pump backup. The selected answers depend on model assumptions, scenario, scoring weights and the tested action set.

## Reproduce and branch

Start with the [regional street build and paired impact experiment](TRAFFIC.md), including its corresponding learning checkpoint. The local workspace has the prepared day, cached inputs and report. Run from the repository root with Python 3.11 or newer.

```sh
export PYTHONPATH="$PWD/Tools/Experiments"
base=Build/Research/idfm
source "$base/venv/bin/activate"
python3 -m pip install -r Tools/Experiments/requirements-passengers.txt

# Fresh build only. Omit these two steps to keep the prepared day and lab.
python3 -m citysim.day prepare --workers 6 --seed 42
python3 -m citysim.day plan

# Another disruption in the same population and timetable
python3 -m citysim.day plan --zone 93066 --start 420 --end 570 --loss 0.8 \
    --budget 6 --goal Mobility --output "$base/day/morning-test"
python3 -m citysim.gtfs serve --open
```

Preparation downloads the population archive once and builds the evening timetable plans and car paths. Use `--offline` with the cached archive. Preparation replaces shared path inputs, so archive them before changing the seed or the original experiment. Use the same seed for preparation and planning. The planner requires a new or empty output folder and never replaces the saved lab. The viewer reads `day/lab`. Additional branches are available in Python and JSON.

Times are local minutes after midnight, aligned to 15 minutes in one day. Loss ranges from 0 to 1. The optional `--closure EDGE` stops discharge on one directed street edge during the same window. Set loss to zero for a traffic-only event. The lower income group's mean daily travel time can rise by at most `--max-low-income-delay` minutes over the unchecked disruption, default 0.25. This regional average can hide local harms.

```python
from citysim.day import DATA
from citysim.day.planner import plan
from citysim.day.services import Shock
from citysim.day.world import World

world = World(DATA / "comparison", seed=42)
event = Shock(zone="75112", start=1020, end=1200, loss=1.0)
unchecked = world.run(event)
protected = world.run(event, actions=("signals", "water"))
print(unchecked.metrics["stranded"], protected.metrics["stranded"])
report = plan(world, shock=event, budget=6, goal="Emergency care")
winner = report["trials"][report["chosen"]]
print(winner["actions"], winner["metrics"])
```

A world holds one fixed population, street assignment inputs, schedules and emergency sample. Each call starts from these inputs. Treat returned arrays as read-only. A planning run enumerates demand-triggered interventions and all their affordable combinations. The four deterministic agents score improvements relative to the unchecked disruption with separate additive preferences. Lower cost breaks score ties. Doing nothing remains an option. The agents use search over a fixed action library. They do not train a policy, call an LLM or execute changes outside the simulation.

| Action | Points | Assumed change |
| --- | ---: | --- |
| signals | 4 | Maintain power at affected lights throughout the test |
| water | 2 | Extend pump autonomy from 30 minutes to four hours |
| hospital | 3 | Extend backup power from 15 minutes to four hours, subject to water availability |
| crews | 2 | Pre-position an extra crew for the day at each impacted service hub |
| isolate | 5 | Limit transfer to spare capacity on each neighboring feeder |
| reserve | 8 | Add 55% of the primary rating as temporary supply |
| retime | 3 | Change the primary area's north–south green from 40 to 48 seconds in an 80-second cycle for the day |

## Inputs and limits

**People.** The [INSEE 2022 municipal populations](https://www.insee.fr/fr/statistiques/8290591) give 12,380,964 residents across 1,286 areas. The [INSEE work flows and IDFM morning model](PASSENGERS.md) supply the original commuters, including people who learned to drive instead of taking transit. The simulator fills each area's remaining population with groups of five plus one partial group when needed. The saved run has 2,476,722 representatives. Local workers, home workers, overnight shifts, students, households, income groups and visits are synthetic. Remaining job participation follows area worker totals in expectation. Household members share an anchor and income band, with one possible shopper. Nearby activity destinations are synthetic anchors. Walking and cycling use distance and constant speeds. Errands and leisure can be postponed or dropped. The accounting check requires every resident to occupy one state at all 96 samples. The simulation has no weekend, consecutive-day carryover, visitor population or household finances.

**Mobility.** Car commuters take directed outward and return paths through [OpenStreetMap](https://www.openstreetmap.org/copyright) roads. Each trip waits for its predecessor and minimum dwell. FIFO links have packet storage based on length and general lanes, with two packets minimum. Turning angles change service gaps at lights. Unpowered lights impose slower stop-controlled service. Full links impede upstream discharge. A circular wait or at least 90 seconds in the queue permits vertical overflow, still counted on the receiving link. Reported overflow counts are packet entries. In the saved healthy run about 0.43% of crossings used overflow. Routes remain fixed. There are no collision trajectories, dynamic detours or individual lane changes. The model drains trips past midnight for road accounting, while diaries clip to the day.

**Transit.** [Île-de-France Mobilités](https://transport.data.gouv.fr/resources/80921) supplies the service timetable. Return requests reverse workplace and home anchors for successful transit commutes in the original road branch. The route scan finds new scheduled paths home, then replays vehicle capacity, queues and retries. Both peaks retain the same planned paths across scenarios. The timetable represents normal traffic. Shared-lane buses receive changes in mean road wait by hour against the healthy day. 1,279,222 of 1,312,344 return-window bus segments match morning stop pairs. The model reorders vehicle events after delays. It does not dispatch all off-peak riders. Tiny timing changes can break tightly planned transfers. Bus effects within an hour are approximate. Interpret missed connections as sensitivity results. The optional morning calibration profile is excluded.

**Infrastructure.** Demand comes from the healthy day's activity by area. Synthetic feeder capacity is 112% of peak load. Each primary has two nearest-center neighbors. Excess transfer can trip a neighbor for an hour. The simplified model stops after one neighboring layer. Road controls use the nearest area center. The day includes pump autonomy, reduced staffed treatment capacity, emergency dispatch, shift changes and a severity-prioritized treatment queue. Calls are held fixed across branches. Responses use area congestion and hub distance. Ambulances are not separately routed vehicles. Medical scores combine dispatch-to-scene time and treatment waiting, excluding transport and treatment itself. Work, school and housing exposure measure affected time. Housing counts residents at home from the eighth continuous outage slot. The idle emissions proxy assumes 1.8 kg CO₂ per queue hour. This is a scenario model with synthetic utilities and care resources, without independent validation of these relationships.

## Audit a run

- `report.json` includes preferences, actions, costs, scores, winners, input identities, service day and data coverage. All 20 packages in the example plus the untreated incident and healthy day use five distinct traffic replays.
- `people.npy`, `anchor.npy`, `local.npy` and the per-replay time arrays support individual diaries. Each time pair contains departure and arrival in seconds. Unused slots contain -1.
- `*-areas.npz` stores occupancy, hourly road output and per-income travel outcomes. `policy-*.npz` contains utility states, response and wait times. `incidents.npz` preserves the common emergency sample. The road cache is keyed by the actual vehicle arrays, road inputs, simulation source and interventions.
- The local viewer serves `/day-data`, `/day-area?trial=1&area=-1` and `/day-person?trial=1&id=317254`. Area is an index into the report's codes, with -1 for the whole region. Branch 0 is the healthy day and 1 is the unchecked disruption.
- Run `python3 -m unittest discover -s Tools/Experiments -v` after setting the environment above. Set `CITYSIM_INTEGRATION=1` to include the independent Unity worker test.
