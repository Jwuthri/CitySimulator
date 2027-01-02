# Live Paris provider checks

These follow-up tests ran on 2 January 2027 UTC using public sources. A successful download establishes availability at the time of the check. The date of an observation, timetable or survey can be much older.

| Source | What the importer received | What players get |
| --- | --- | --- |
| [Île-de-France open data](https://opendata.iledefrance.fr/) | 23 previously failed spatial queries returned usable first pages. 21 found nearby records and two returned zero. The check used the game's 10 km query, up to 100 rows, and validated coordinates and selected fields. | The installed catalogue now has 4,068 entries across 12 portals. Of 1,622 mapped layers, 1,382 found records and 240 returned zero at the test origin. Another 20 spatial queries were unavailable and 2,426 entries have directory links only. Observations are still fetched on selection. |
| [Overture Maps](https://docs.overturemaps.org/getting-data/cloud-sources/) | The old STAC collections returned HTTP 410. Anonymous S3 listings and GeoParquet bounds identified 16 place and 512 building partitions for the 16 December 2026 release. Reading Paris row groups produced 55,042 storefronts and 54,711 building records. The façade binary matched the installed file byte for byte. | The place importer discovers the latest published edition. The building importer keeps its pinned edition and reuses a complete local index when available. Shared data files were left in place. |
| [Météo-France department 75 archives](https://meteofrance.s3.sbg.io.cloud.ovh.net/?prefix=data/synchro_ftp/BASE/MIN/MN_75_) | The annual filename changed. The listing identified `MN_75_latest-2026-2027.csv.gz`, modified 1 January 2027 at 06:51 UTC. The new file reproduced all 120 readings for 10 May 2026 starting at 13:00 UTC. | The original three-hour storm remains a replay with four gauges. Current weather has a separate feed. |
| [Batobus](https://www.batobus.com/fr/informations-pratiques) and [Bateaux-Mouches](https://www.bateaux-mouches.fr/fr/croisiere/informations) | Both parsed 21 days starting 2 January. | Published service hours and frequencies drive modelled departures. These schedules provide no measured positions. |
| [Bateaux Parisiens](https://www.bateauxparisiens.com/fr/croisieres-promenade.html) | The helper received HTTP 403 on both the operator page and the [winter PDF](https://www.bateauxparisiens.com/upload/pdf/1320/4_New%20FR%20Horaires%202026-2027.fr.pdf). | The helper retains a previously fetched day if available. Otherwise the existing published winter table covers 2 November 2026 through 25 March 2027. Departures outside that window are estimated. The next calendar refresh reports the affected operator and fallback. |
| [Enedis network and consumption data](https://www.data.gouv.fr/dataservices/lignes-electriques-souterraines-basse-tension-bt-1) | No live export passed. The six official DataFair queries returned 404s or timed out. Cached pages contained 179,552 low-voltage lines, 80,479 medium-voltage lines, 7,726 substations, 49,958 residential rows, 25,657 business rows and 15,401 IRIS rows. | The installed snapshot retains the 2025 consumption reference. A fully offline rebuild from preserved sources matched all 12,311,723 bytes of the installed file. |

## Rechecking and refreshing

Run from the project root with [the Maps updater dependencies](../Tools/Maps/updater-requirements.txt). The catalogue and Enedis checks also require the original inputs under `Build/inputs`. These checks run offline, except for the last command, which makes a one-row request to each Enedis source and exits unsuccessfully if any source is unavailable.

```sh
python Tools/check-paris-provider-repairs.py
python Tools/Maps/check_live_update.py
python Tools/Maps/check_live_layers.py
python Tools/Maps/check_drainage.py
python Tools/check-live-district.py
python Tools/Maps/paris_utilities.py --check-enedis
```

- **Catalogue** — `python Tools/Maps/live_layers.py --cached` rebuilds from the saved catalogues and probes. [Supplementary counts](../Tools/Maps/ParisLayerProbes.json) apply only when both original inputs match their SHA-256 digests. The game immediately restores verified links in older catalogues in memory, preserving already mapped queries and newer dataset metadata. A read-only comparison with the 30 December player cache found all 23 eligible. A weekly refresh reuses verified samples only for matching query fields.
- **Rain** — `python Tools/Maps/storm_rain.py --refresh-paris` looks up the file covering the original storm year, validates the four time series and replaces the Paris replay in the shared storm file. Other cities retain their existing records.
- **Utilities** — `python Tools/Maps/paris_utilities.py --refresh-enedis` stages all six exports together. A missing page, inconsistent count, invalid geometry, missing required column or drop in row count exceeding 20% prevents activation. Previous sources remain available. After a successful refresh, `python Tools/Maps/paris_utilities.py` separately rebuilds the static game binary. The reporting year remains pinned so address and IRIS consumption cover the same period.
