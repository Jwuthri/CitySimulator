# Paris road injury collisions

The [ONISR BAAC open dataset](https://www.data.gouv.fr/datasets/bases-de-donnees-annuelles-des-accidents-corporels-de-la-circulation-routiere-annees-de-2005-a-2025) (Licence Ouverte) counts recorded injury collisions on public roads. Each characteristics row represents one collision. It cannot measure unreported crashes, property damage alone, ambulance calls or casualties per crash.

| Characteristics file | Department 75 | In playable square |
| --- | ---: | ---: |
| [2024](https://static.data.gouv.fr/resources/bases-de-donnees-annuelles-des-accidents-corporels-de-la-circulation-routiere-annees-de-2005-a-2024/20251021-115900/caract-2024.csv) | 4,191 | 2,883 |
| [2025](https://static.data.gouv.fr/resources/bases-de-donnees-annuelles-des-accidents-corporels-de-la-circulation-routiere-annees-de-2005-a-2025/20261030-141517/caract-2025.csv) | 3,681 | 2,568 |

The importer verifies pinned SHA-256 hashes and unique accident IDs in department 75. It applies ParisGeo's scaled Web Mercator projection around 48.859 N, 2.326 E at world (4088, 4088), retaining both axes in [-8, 8184). This excludes neighboring departments even within the square. Only counts and grid indices ship. No addresses, individual coordinates, accident IDs or timestamps enter the player.

## Simulation

Use DailyCrashes(rain) × HourFactor(localHour) / 1440 once per simulated minute. The baseline is 2,568 / 365, about 7.04 per day. The 24 local hourly factors use 2025 counts divided by 107, their mean. The peak is 09:00–09:59 with 190. The optional Calm traffic policy costs 60 game dollars per day and reduces expected crashes by 12% to 6.19 per day. Cost and reduction are game assumptions.

CrashPoint pools both years for location. The 8 × 8 grid has 1,024 m sectors, A–H west to east and 1–8 north to south. The 63 occupied sectors have stable centre markers. For each draw, 75% of the probability comes from the current six-hour period's distribution and 25% from all hours. At full rain, half of the all-hours component shifts to the distribution of 799 collisions coded light or heavy rain (atm 2 or 3, [ONISR field guide](https://static.data.gouv.fr/resources/bases-de-donnees-annuelles-des-accidents-corporels-de-la-circulation-routiere-annees-de-2005-a-2025/20261030-133723/description-des-bases-de-donnees-annuelles.pdf)). Linear interpolation preserves some weight for sparse sectors. These smoothing weights are modeling choices. BAAC supplies no traffic or weather exposure denominator, so rain leaves the daily total unchanged.

Seeded jitter stays within 496 m of the centre on each axis. Dispatch looks for a mapped road within 800 m. Snapping can cross a sector boundary and unavailable roads or dispatch limits can lower realized counts. The model estimates historical frequency, with no street-level risk inference, seasonal adjustment or live incident feed. If loading or validation fails, the map retains the 2025 mean with uniform hours and locations and a single labelled fallback marker.

## Reproduction

Run from the project root with Python 3 and the standard library.

- `python3 Tools/Maps/paris_road_risk.py` downloads both files into memory and writes ParisRoadRisk.json.
- `python3 Tools/check-paris-road-risk.py` verifies offline totals, schema, bounds and normalized spatial weights at three rain levels.
- `python3 Tools/check-paris-road-risk.py --source` also compares the packaged JSON against a fresh in-memory rebuild.
- ParisRoadRisk.Check exercises the loaded data, policy, hourly normalization and seeded samples in the player checks.
