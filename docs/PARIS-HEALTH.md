# Paris emergency department demand

The game uses historical emergency department visits to estimate the pattern of a typical day. In live mode, weekly flu activity, heat, rain and particulate pollution can raise simulated demand. The inputs describe groups of people. Every individual call, patient and dispatch is fictional.

## Installed historical profile

[ParisHealth.json](../Assets/StreamingAssets/Regions/ParisHealth.json) contains the citywide mean, 84 calendar factors and 12 seasonal flu reference rates. It contains no patient locations, individual records or credentials.

| Publisher | Input for département 75 | Role |
| --- | --- | --- |
| DREES, [Séries longues corrigées du nombre de passages aux urgences 2017 à 2023](https://data.drees.solidarites-sante.gouv.fr/explore/assets/series_longues_passages_urgences_2017_2023/), Licence Ouverte 2.0 | 2,556 daily corrected estimates across seven full years. The department identifies where services recorded the visits. | The 2023 mean was 2,089.806 visits per day. These include walk-ins and visits that ended without admission. They cannot be read as ambulance demand, bed use or calls to SAMU. |
| Santé publique France, [Odissé, SurSaUD / OSCOUR](https://odisse.santepubliquefrance.fr/explore/assets/grippe-passages-aux-urgences-et-actes-sos-medecins-departement/view/), Licence Ouverte 2.0 | 156 Monday-based weeks in 2021–2023. Only the Paris **Tous âges** row for each week. | Median flu or flu-like illness visits per 100,000 visits with a diagnosis in each calendar month. The denominator includes only emergency visits with a recorded diagnosis. |

[The importer](../Tools/Maps/paris_health.py) normalizes each day by its own year's mean, then calculates the median for each month and weekday. A final adjustment gives the 2023 calendar a mean multiplier of one. This limits the influence of unusually busy or quiet dates. The calendar is indexed from January Monday to December Sunday. The flu references use the month in which each reporting week starts.

Both archives were checked on 2 January 2027. Rebuilding the installed profile is a maintainer action. The script validates dates, scope, completeness and numeric ranges before replacing the JSON. A new player build picks up the replacement.

## Weekly activity

[The pulse helper](../Tools/Maps/live_pulse.py) checks the [Odissé API](https://odisse.santepubliquefrance.fr/api/explore/v2.1/catalog/datasets/grippe-passages-aux-urgences-et-actes-sos-medecins-departement/records) on Paris only. It requests the latest non-null all-age Paris value for a completed week, using the Europe/Paris clock. It checks daily so that a publication delayed by a day does not have to wait an additional week.

- The helper writes `History/5/flu.json` atomically in the local Live Paris data directory. A failed request leaves the last good file in place, and a local attempt marker limits retries to once per hour. A regressing week cannot displace a more recent eligible week.
- `observed` and `rows[0].at` are Unix seconds for Monday 00:00 Paris time at the start of the reporting week. `received` records the download. The source does not supply per-row publication timestamps. `rows[0].value` is the rate per 100,000 diagnosed emergency visits.
- [CityPulse](../Assets/Scripts/LiveParis/CityPulse.cs) reads the file independently of the static profile. [ParisHealth](../Assets/Scripts/LiveParis/ParisHealth.cs) rejects incomplete weeks, values outside 0–100,000, malformed dates, observations over 21 days old and downloads over eight days old. A simulated calendar date cannot turn an old bulletin into a current one.
- An expired or missing bulletin removes the flu adjustment. Temperature, rain and PM2.5 can still contribute independently if available. Disabling live inputs uses only the historical calendar. If the installed profile is missing or unreadable, the game retains the 2023 mean, skips the calendar and flu adjustments and reports the fallback.

The 2 January 2027 check found the week beginning 21 December 2026. The reported flu rate was 3,106.83 per 100,000 diagnosed emergency visits. It was a weekly observation with publication lag.

## Simulation assumptions

The game multiplies the seasonal factor by one plus the combined adjustments below, capped at +35% overall. These coefficients are game tuning choices. They have no clinical or official use.

| Input | Extra simulated demand |
| --- | --- |
| Weekly flu rate above the reporting month's historical median | +2 percentage points per 1,000 excess visits per 100,000, up to +12% |
| Temperature above 28 °C | +1.2 points per degree, up to +18% before [cooling relief](PARIS-COOLING.md) |
| Rain intensity from 0 to 1 | Up to +4% |
| PM2.5 above 20 µg/m³ | +0.15 points per additional µg/m³, up to +10% |

Above 28 °C the model scales the heat increment by the share of exposure remaining after access to parks and fountains. It applies the overall demand cap after the reduction. Only additional heat calls use local exposure to weight the choice of road.

For example, Saturday 2 January 2027 has a historical multiplier of 0.943346. The December bulletin above raised it to 0.979994 before any weather or pollution inputs. The resulting figure describes relative demand. Other game logic determines how many calls are represented, where they occur and which resources can respond.

## Checks and rebuild

From the project root with the Mac updater Python environment available, use the first command for offline tests. The second also re-fetches both archives and one weekly observation in temporary storage. The final command deliberately replaces the installed profile.

```sh
PY=Build/inputs/ParisUpdater/env/bin/python
"$PY" -B Tools/check-paris-health.py
"$PY" -B Tools/check-paris-health.py --live
"$PY" -B Tools/Maps/paris_health.py
```
