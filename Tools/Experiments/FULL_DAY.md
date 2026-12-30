# Full-day validation in Île-de-France

[Dashboard](http://127.0.0.1:8765/full-day) · [Morning comparator](JOURNEYS.md) · [Validation archives](SHIFTS.md)

## Reading the results

The experiment predicts weekday ticket taps relative to median growth on matched controls. Each route has equal weight. On 33 fresh groups the morning estimator scored 31.24 percentage points of mean absolute error and the full-day model 28.92. The earlier catchment model scored 28.60. The full-day model won 17 paired comparisons against morning. The 95% bootstrap interval for the improvement spans −0.29 to +5.19 points across 20,000 paired resamples. Shared comparison lines and correlated service changes can make this interval optimistic.

Only seven fresh cases added net boarding points and retained the new service in a later snapshot. Their average error fell from 37.18 to 35.93 points but only two improved. Other cases include restorations, service diversions and shifts between branches. These observations cannot identify the causal effect of a new station.

Two separately confirmed openings have unused March 2026 outcomes. Both lines previously appeared as controls in different months. Their forecasts compare March 2025 with March 2026.

| Extension | Opening | Morning | Full day | Raw growth | Peer-adjusted change |
|---|---|---:|---:|---:|---:|
| [239 to Saint-Denis Résistance](https://www.saintdenis.fr/media/7e371355-4fd2-4313-8905-492326f3df2e/download) | 15 Dec 2025 | −1.6% | +4.1% | +3.3% | −2.1% |
| [6216 to Les Clos](https://www.iledefrance-mobilites.fr/actualites/locales/detail/ligne-6216-septembre-2025-versailles) | 1 Sep 2025 | −0.5% | −3.2% | −37.8% | −36.5% |

The 239 extension coincided with [launch of line 240](https://presse.iledefrance-mobilites.fr/lancement-de-la-nouvelle-ligne-de-bus-240-et-prolongement-de-la-ligne-239/?lang=fr). The 6216 extension was experimental. The small verified sample gives no basis to promote the new model.

## Simulation

- The [EMP survey](https://www.statistiques.developpement-durable.gouv.fr/media/5052/download?inline) supplies weekday chains, age and area-specific patterns and nontravel rates. A 03:00 boundary recovers 44 additional overnight diaries. Preserve chronological order through midnight and group departures by clock hour. The 367,012 synthetic residents aged six and older generate 1,107,249 legs, representing about 33.2 million trips. This covers local resident weekdays. Visitors, freight and weekends are outside the population.
- Fixed jobs draw destination communes using [2022 INSEE home-to-work flows](https://www.insee.fr/fr/statistiques/8589904). Assign workers to geocoded sites from the [2021 facilities inventory](https://static.data.gouv.fr/resources/equipements-geolocalises-commerce-services-sante-en-2021/20230131-181325/bpe21-ensemble-xy-csv.zip), pairing longer commutes with more distant sites. Site locations are real, employee assignments and headcounts are synthetic. A populated cell fills in for towns without facilities. Other destinations depend on purpose, survey distance and previous location.
- Draw up to 512 daytime and 128 late or early trips per corridor. Reweight both strata to a combined mass of 512 for comparability. Route identical endpoints and clock times on paired archived timetables within an 800 m walk and 120 minute horizon. The second search excludes the target line if used, otherwise the longest ride. Probability weights penalize waits, access, changes and ride time. They omit vehicle crowding and real-time reliability.
- Fit transit participation on 6,000 simulated trips using survey mode labels and check a 1,243-trip person-level split. Fit final coefficients on reachable examples. The route-choice penalties remain assumptions. Scale responses on 46 earlier changes using the same constrained regression as the morning model. Both fitted multipliers reached 1.
- [Olympic station closures](https://events.parisinfo.com/adherents/Circulation_avant_les_jeux_fr.pdf) block boarding and alighting at Concorde and Tuileries on the specified lines and dates while preserving through trips. Weight line demand using the square root of scheduled weekday runs relative to the snapshot over published days inside the validation window. This captures planned variations and does not reconstruct every incident. Without that weekday adjustment the primary error was 28.80 points.
- Screen unique bus groups with at least six runs, at least 60% of old platforms retained within 220 m and a boarding point at least 300 m away with three departures. Review verified notices separately. Of 47 candidates, 10 lacked baseline data or adequate controls and two lacked scorable outcomes. These outcome months are now development data.

## Replay

From Tools/Experiments in the existing experiment environment with the Paris input caches available, choose a fresh folder. The report command alone exports the bundled study if no trial exists.

~~~sh
python3 -m citysim.full_day report
python3 -m citysim.full_day forecast --folder /tmp/weekday-replay
python3 -m citysim.full_day report --blind --folder /tmp/weekday-replay
python3 -m citysim.full_day score --folder /tmp/weekday-replay
python3 -m unittest -q test_full_day
~~~

The reference forecast starts with ccc84060cd1f. CSV changes use fractions. The HTML report uses percentages and percentage points. The hourly CSV contains expanded estimates by destination purpose. The bundled reference is available offline via citysim.full_day.study.study().
