# Paris investment review

Open [Costs & reinvestment](http://127.0.0.1:8765/investment) from the [control center](PLANNING.md) or use the [saved study](../../Build/Research/idfm/investment/20261228-045407-38c8d4/report.html). The €348M figure identifies the original package. It came from five-year allowances. The follow-up freezes all nine service changes, checks the timetable and both passenger cohorts against the archived hashes, and reprices each line. Both the €500M overall limit and €152M extension limit apply to the five-year totals, including in the overrun case.

## Investment decision

| Investment | Capital | Annual operations | Five years | Overrun |
| --- | ---: | ---: | ---: | ---: |
| Original nine | €239.00M | €10.01M | €289.06M | €344.37M |
| Extension #2 | €66.90M | €12.45M | €129.15M | €151.87M |
| Combined | €305.90M | €22.46M | €418.21M | €496.23M |

The original nine increase capacity on Transilien R and buses 77, 112, 144, 175, 244, 263 and 6423, plus peak departures on bus 258. The extension adds two groups of projects.

| Change | Bus lines | Modeled procurement | Five years |
| --- | --- | --- | ---: |
| 50% more places per vehicle | 157, 241, 275, 372, 559A, 1440, 4115, 6425, 6426, 6432 | 80 articulated buses | €53.20M |
| Extra peak departures | 114, 118, 141, 191, 201, 277, 310, 402, 486, 492 | 83 standard buses, 1.29M extra service-km/year | €75.95M |

That preserves €22.85M of the extension allowance. The repricing difference of €58.94M stays unallocated, leaving €81.79M in total. If upfront costs rise 20% and running costs rise 15%, just €3.77M remains overall and €0.13M within the extension. These are assumed sensitivities. They do not bound all possible costs.

## What the simulator measured

| Test | Original nine vs unchanged | Extension vs original nine | Combined vs unchanged |
| --- | ---: | ---: | ---: |
| Wednesday, January 13 | 31,113 h | 20,420 h | 51,533 h |
| Saturday, January 16 | 2,818 h | 2,787 h | 5,605 h |
| Tuesday, January 12, combined disruption | 52,505 h | 40,774 h | 93,279 h |

Wednesday's extension comparison has 3,564,725 represented journeys. Waiting falls by 15,892 hours. 33,405 trips improve, 1,980 get worse, 3,560 newly receive service and 40 lose it. Simulated unserved trips fall from 56,200 to 49,935 with the core, then to 46,415 with the extension. The change in the set of unserved trips is included in passenger-hours saved, using a four-hour penalty per unserved journey. The dashboard shows three- and five-hour sensitivity too.

The mean across 16 independent stress draws was 40,406 hours for the core and another 30,639 hours for #2, combining to 71,045 hours. The 95% Student interval on the incremental mean was 27,669–33,609 hours. Suburban residents accounted for 28,281 of the 30,639 additional hours. Both the core and extension improved net time in Paris and the suburbs on every held-out day. These are simulated stress days. Extrapolating the numbers to a year would require a justified distribution of real disruptions and demand.

| Finalist | Five-year extension | Whole plan under overruns | Mean extra hours on stress days |
| --- | ---: | ---: | ---: |
| #1 | €150.68M | €521.38M | 31,966 |
| #2 | €129.15M | €496.23M | 30,639 |
| #3 | €75.62M | €433.14M | 23,958 |
| #4 | €37.90M | €389.10M | 17,244 |

Package #2 retains about 96% of the largest held-out gain and meets both spending limits. Package #3 is an option if the unpriced engineering risks require a larger reserve. The choice follows training rank among eligible packages. The stress results are reported after the choice of candidates. This is a search over selected routes, with no proof of global optimality.

## Search and independent validation

1. Keep the nine actions fixed. Identify 32 bus routes and four trams by simulated boarding pressure. Exclude routes already in the core and any single addition that exceeds the available budget. Only buses, trams and the original line R change have prices. New stations, metro upgrades and other train projects remain outside the extension library.
2. Replay 65 individual additions on January 11, 2027. Use the measured gains in a multiple-choice knapsack calculation, with one design per line. Seed packages under central and overrun prices, half and quarter budgets. Run eight rounds of the [planning agents](PLANNING.md#search-measurement-and-uncertainty) independently proposing at both prices, sharing eligible results. Every proposed combination gets a joint capacity and timetable replay. The ranking uses 65% average and 35% worst-case hours, with deductions for losses in either region.
3. Train on January 11, an extra 24% suburban demand that Monday and January 14 with 18% slower buses and 45 extra transfer seconds. Of 68 packages, 37 met both overrun limits. Lock eight finalists including cheaper options. Withhold January 13, January 16 and January 12 from training. Wednesday resamples commuters. Saturday uses 40% of commuters. The Tuesday disruption adds 35% suburban demand, increases bus runtimes by 25%, adds 60 seconds per transfer and cuts rail capacity by 35%.
4. Generate 16 additional draws using those weekday schedules. Draw extra suburban demand from 5–30%, rail capacity loss from 8–30% and dry or disrupted buses with equal probability. Cluster returns with their sampled morning commuter. Use identical requests in the unchanged, core and extension branches. Each group represents five journeys. Keep route choices fixed and replay waiting, missed transfers and capacity. A positive lower confidence bound on the stress mean and nonnegative gains in both regions in all held-out cases are required. Keep cash if no eligible extension passes.
5. Check the scheduled service before using a date. The same day type must retain all expected study routes and at least 95% of all runs and of bus runs against the pricing calendar. A preliminary run using January 20, 21 and 23 was excluded for incomplete coverage. The corrected run reproduced all 68 packages and the same shortlist with the same seed. The earlier [pilot](../../Build/Research/idfm/investment/20261228-044642-62b9a9/report.html) used January 17–19 and a different seed. It chose the same service changes.

The final 443 comparisons comprise 22 core tests, 65 single additions, 204 package training tests and 152 held-out package tests. See the [machine-readable study](../../Build/Research/idfm/investment/20261228-045407-38c8d4/state.json) for each case, the price per unit, service counts, capital and annual costs, forecasts, ranked results and uncertainty. The archive contains no individual passenger records.

## Sources and transformations

All rates are converted to constant 2025 euros using [INSEE 011813530](https://www.insee.fr/en/statistiques/serie/011813530), multiplying by 100 divided by the annual index. General consumer inflation is an approximation for equipment and works. Prices include gross new procurement with no resale proceeds. No fare revenue, financing, discounting or residual value is modeled.

- [Mulhouse bus procurement, 2021](https://www.m2a.fr/wp-content/uploads/2021/10/2021-05-Mobilites-DP-Lancement-BUS-BIOGAZ.pdf#page=7) supplies €350k standard and €520k articulated biogas bus prices. Divide tax-inclusive purchases by an assumed 1.20. Apply the articulated proxy to bus 258 and full-fleet replacements. These vehicles are cost proxies for Paris.
- [Île-de-France Mobilités, Bus Entre Seine](https://www.iledefrance-mobilites.fr/medias/portail-idfm-projets/c951edef-3ddf-4402-aa0e-2cf896024173_F.pdf) supplies €6.50 per additional bus-km. Larger vehicles with unchanged driver hours incur an assumed 15% of that rate on baseline km. Dedicated-lane projects scale €120.2M of works including land and €200k/year upkeep over [8.2 km](https://www.iledefrance-mobilites.fr/le-reseau/projets/bus-entre-seine/en-chiffres). Price the full length of the longest observed run once. Apply 2020 prices to both capital and operations. A 12% reduction in segment times is a modeled intervention, with no road reallocation feedback.
- [The line R Regio 2N project](https://www.iledefrance-mobilites.fr/actualites/decouvrez-regio-2n-nouveau-train-de-grande-couronne/) supplies a €589M benchmark for 42 units, priced at the 2017 announcement year. Model a 25% capacity increase as 11 unit equivalents and 25% of [regional train energy and maintenance](https://www.trans-missions.eu/quels-couts-dexploitation-pour-les-futurs-serm/) at €1.04 and €3.94 per train-km in 2022. This proxy accounts for €207.94M of the core. Verify permissible train lengths, platform works, fleet diagrams and actual Transilien rates before relying on it.
- [T1 fleet order](https://www.iledefrance-mobilites.fr/medias/portail-idfm/Zn0R95bWFbowe7qq_RAA_158-1.pdf#page=76) supplies €88.62M for 28 trams, treated as 2024 euros. [T1 operating estimate](https://www.iledefrance-mobilites.fr/medias/portail-idfm-projets/410bbe27-d0cb-4544-a64a-6213398b0ac1_T1NR_Schema_Principe-3.pdf#page=58) supplies €7.57M per 797,000 annual km in 2017. Use single tram equivalents, paired on T2, with 25% extra stock for upsizing and an assumed 7.5% operating premium.

The timetable supplies service distances by full trip shape. A stop-to-stop fallback is recorded for absent shapes. January 5, 9 and 10 are weighted by 261, 52 and 52 days. Full service days avoid double-counting overlap between simulation windows. Extra trips use the same alternating peak-gap insertion as the boarding model. Size the fleet from maximum concurrent trips plus ten minutes at the terminal and 15% spares, rounded up. Counts exclude detailed circulation constraints, depot investment, deadheading and staff rostering.

## Reproduce

Prepare the [regional inputs](PLANNING.md#reproduce), then run from the repository root.

```sh
export PYTHONPATH="$PWD/Tools/Experiments"
source Build/Research/idfm/venv/bin/activate
python3 -m citysim.investment --seed 108731 --workers 5 --rounds 8 --repeats 16
python3 -m citysim.gtfs serve --port 8765
```

The Python entry point is `citysim.investment.runner.run`. It returns the same aggregate state saved in `Build/Research/idfm/investment/<study>/state.json`. Use `python3 -m citysim.investment.report` to export the latest completed study. The browser can start fresh seeds and follow progress. Each run preserves its own report, using the pinned feed and commuter cohort. The archive also contains an earlier pilot on other dates. Package numbers are local to each study.
