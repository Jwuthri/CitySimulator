# Paris Métro Line 11 retrospective

[Open the control center study](http://127.0.0.1:8765/line11) or [open the offline report](../../Build/Research/idfm/line11/study/report.html). Choose a model and year, then select a station or line to see its daily observations. **Agents** compares the forecasts, **Operations** shows simulated service and queues, and **Evidence** contains the input links and a JSON download.

The [cross-project benchmark](BENCHMARK.md) uses the six new stations as training data for a regional model and evaluates it on Line 14 and RER E. This original study stays frozen.

## What the agents got right and wrong

The [extension to Rosny–Bois-Perrier](https://www.iledefrance-mobilites.fr/actualites/prolongement-ligne-metro-11-rosny-bois-perrier) opened on 13 June 2024. Three agents used 2023 demand and the planned service to predict November 2024 and November 2025. The model predicted growth of **6,981 daily taps** between the two samples. The observed increase was **6,928**. The predicted levels were low in both years.

| New Métro stations | 2024 forecast | 2024 observed | 2025 forecast | 2025 observed |
| --- | ---: | ---: | ---: | ---: |
| Serge Gainsbourg | 6,122 | 5,560 | 7,735 | 5,891 |
| Romainville–Carnot | 6,624 | 7,272 | 8,280 | 8,358 |
| Montreuil–Hôpital | 5,734 | 5,764 | 7,159 | 7,003 |
| La Dhuys | 3,419 | 4,371 | 4,308 | 6,162 |
| Coteaux Beauclair | 2,312 | 2,570 | 2,922 | 2,880 |
| Rosny–Bois-Perrier | 3,061 | 7,545 | 3,849 | 9,715 |
| **Total per sampled day** | **27,272** | **33,082** | **34,253** | **40,010** |
| **Total forecast error** | **−17.6%** | | **−14.4%** | |

Each figure is rounded independently after calculation. In 2025 the forecast missed roughly 5,865 taps per day at Rosny alone. The other five stations together came within 109 taps, masking errors of +1,844 at Serge Gainsbourg and −1,855 at La Dhuys. The next model should test how trips to suburban destinations, transfers and access to the terminus affect Rosny. These are hypotheses. A ticket validation alone cannot identify origin, destination or the reason for a journey.

| Weighted absolute percentage error | 2024 agents | 2024 simple | 2025 agents | 2025 simple |
| --- | ---: | ---: | ---: | ---: |
| Six new stations | 21.0% | 157.2% | 24.6% | 112.7% |
| Six nearby Métro stations | 15.0% | 15.1% | 21.0% | 14.9% |
| Five bus lines | 28.6% | 54.0% | 20.1% | 44.8% |

The simple forecast carries forward 2023 usage on existing services and assigns the median of six nearby stations to each new one. The latter is a weak benchmark. Weighted absolute percentage error divides the sum of absolute errors by the sum of observations, preventing opposite errors from cancelling.

The agents beat the unchanged baseline for buses in both years. **They lost to it at nearby stations in 2025.** At Porte des Lilas, the forecast fell from 11,717 to 9,541 daily taps while actual use rose to 15,719. Take care when using this model to predict where journeys will shift.

## What was measured

- The primary outcome is mean daily ticket validations, counting all ticket types. One traveler can validate more than once. The six new stations measure Métro entries. At Rosny the station area also contains RER E, so scoring filters to the Métro network and the new stop code. A transfer without a validation is invisible.
- All years use Tuesdays, Wednesdays and Thursdays from 13 through 30 November. This gives nine days in 2023, eight in 2024 and seven in 2025. These short samples cover neither an entire year nor every seasonal or disruption pattern. Demand comes from the Île-de-France Mobilités [rail](https://www.data.gouv.fr/datasets/historique-des-donnees-de-validation-sur-le-reseau-ferre-2015-2025) and [surface](https://www.data.gouv.fr/datasets/historique-des-donnees-de-validation-sur-le-reseau-de-surface-2015-2025) historical validation archives (ODbL).
- The scorer requires every sample day for each of 17 targets, including bus lines 48, 76, 105, 129 and 322. These bus counts cover the entire route. Suppressed ticket categories below five are assigned 2.5. Missing days stop scoring.
- A secondary comparison adjusts the six existing stations by the median growth at 11 of 12 preselected comparison stations with complete data in both years. One station lacked a 2025 day. The adjustment was +2.95% for 2024 and +8.49% for 2025. It never enters the primary scores. Concurrent changes to the city and network can affect the counts. These comparisons cannot isolate the causal effect of Line 11.

## What the agents knew

The retrospective baseline uses the 21 November 2023 service day from the [IDFM timetable archive](https://transport.data.gouv.fr/resources/80921) and 2023 gate counts and hourly profiles. The proposed intervention uses the **11 June 2024 pre-opening timetable**, for service on 18 June. The two archives give three scenarios.

1. Keep the 2023 network and demand as the reference.
2. Replace only Line 11, extending service from 13 to 19 stops.
3. Add the planned feeder bus changes. The study includes 17 routes before opening and 18 afterward. The pre-opening file omitted line 129. The [published service plan](https://www.leperreux94.fr/index.php/system/files/2024-06/DepM11_web2.pdf#page=2) informs the shortened Vassou–Lénine to Mairie de Montreuil route, using 2023 times on the retained segment.

The model uses 2,040 occupied 200 m cells representing roughly 1.32 million residents of eastern Paris and adjoining suburbs. [INSEE's 2019 grid](https://www.insee.fr/fr/statistiques/7655475) supplies residential weights. [2022 commuter flows](https://www.insee.fr/fr/statistiques/8589904) give local driving and transit shares and a mix of five Paris job destinations. These are statistical reference years. Some releases became available later. The population is grouped by location and destination. The study does not reconstruct each resident or all trip purposes.

Three parallel agents test different assumptions about walking, feeder buses and travel habits. Each predicts one 2023 station at a time while estimating overall demand from the other 21. The ensemble weights each agent by the inverse square of its resulting error. All 22 station counts then anchor pre-opening demand. The agents assume 80%, 92% and 68% uptake during 2024 respectively, and full uptake in 2025. Both years were predicted together without using either year's observed counts.

## Transport operations

The model uses regional Métro and RER travel times, frequencies and walking transfers. Nine iterations link route choice, driving, road delay, feeder bus loads and train queues. Road delay is estimated in four approach sectors. This does not reproduce historical street-by-street congestion. Simulated car trips, waits, crowding and the isolated effect of the bus changes have no observed validation in this study.

Line 11 uses scheduled inbound trains through Jourdain. Passengers arrive by minute from 06:00 to 10:00 and can board trains dispatched before 10:30. Queues carry over across trains. Excess boarding time delays subsequent calls. Assumptions include an 81-second minimum gap, 87% inbound share, 3% alighting per stop, and the Mairie des Lilas hourly profile at new stations. Capacity is 505 for the 2023 mixed fleet assumption and 562 for the [MP14](https://askip.ratpgroup.com/question/quelles-sont-les-caracteristiques-des-futures-rames-mp14-pour-la-ligne-11/).

The timetable moves from 52 to 53 full inbound runs between 07:00 and 09:00 and from 16 to 26 minutes of median end-to-end running time. The estimated minimum fleet rises from 19 to 29 trains assuming four-minute turns at each end. This lower bound covers full runs in both directions and excludes short turns, reserves, depot moves, maintenance and crews.

A hypothetical stress test removes alternate inbound trains from the 2025 queue simulation. Mean modeled wait increases from 0.81 to 2.41 minutes and denied boardings rise from zero to roughly 1,905. The same passenger can incur multiple denials.

## Reproduce or audit

The bundled [forecast](citysim/line11/reference/forecast.json), [digest](citysim/line11/reference/forecast.sha256) and [matched outcomes](citysim/line11/reference/outcomes.json) let the dashboard display the original experiment on a fresh checkout. The forecast records source hashes, dates, targets, agent weights, individual scenarios and model file hashes. The scorer checks the saved forecast before reading observed counts. The report also checks that both files refer to the same forecast. The digest detects local changes and provides no independent timestamp.

From the repository root, use Python 3.11 or later and `bsdtar` with 7z support. The existing Paris lab environment can be reused. If needed, create it first with `python3 -m venv Build/Research/idfm/venv`.

```sh
export PYTHONPATH="$PWD/Tools/Experiments"
source Build/Research/idfm/venv/bin/activate
python3 -m pip install -r Tools/Experiments/requirements-passengers.txt

mkdir -p Build/Research/idfm/demand
flows=Build/Research/idfm/demand/RP2022_mobpro.zip
if [ ! -f "$flows" ]; then
  curl -fL https://www.insee.fr/fr/statistiques/fichier/8589904/RP2022_mobpro.zip -o "$flows.part" && mv "$flows.part" "$flows"
fi

study="$PWD/Build/Research/idfm/line11/replay"
python3 -m citysim.line11.forecast --folder "$study"
python3 -m citysim.line11.score --folder "$study"
python3 -m citysim.line11.report --folder "$study"
python3 -m unittest discover -s Tools/Experiments -p test_line11.py
```

Open `$study/report.html` in a browser. The forecast command requires an unused folder. It prepares the remaining baseline inputs and pre-opening plans on first use. Only scoring downloads the 2024 and 2025 validation archives. Cache and study data live under `Build/Research/idfm/line11`, separate from the active city.

The [control center](http://127.0.0.1:8765/control) serves the `study` folder when present and otherwise uses the bundled reference. Start it with [ParisTransit.command](ParisTransit.command). For a new model version use a separate folder. Once a result has influenced model design, retest on an unseen intervention before making claims about predictive accuracy.
