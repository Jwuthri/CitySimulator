# Paris street maintenance

[Dans Ma Rue](https://opendata.paris.fr/explore/dataset/dans-ma-rue/) is a public record of issues reported to the Ville de Paris. Publication runs **three months behind**. On 2 January 2027 the newest declaration in the [Paris Data API](https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/dans-ma-rue) was dated 1 October 2026. The game uses the last complete quarter available at that check, 1 July through 30 September 2026.

The reports measure what people chose to flag. Reporting varies by neighborhood and multiple people may flag one problem. The data cannot tell us which streets need attention today, how many crews Paris deploys or how fast the city responds.

## From reports to a playable map

The importer compares grouped counts from the records endpoint with a CSV export limited to `geo_point_2d` and `type` for five categories. Of 240,970 reports matching the date and category filters, 182,945 contribute to 240 sectors in the bundled profile.

| Simulated task | Dans Ma Rue categories | Reports in retained sectors |
| --- | --- | ---: |
| Cleaning | Propreté and Graffitis, tags, affiches et autocollants | 75,579 |
| Collection | Objets abandonnés | 90,284 |
| Repairs | Mobiliers urbains and Voirie et espace public | 17,082 |

The importer uses the playable Paris map's scaled Web Mercator coordinates around 48.859° N, 2.326° E. It divides the 8,192 m square into 16 × 16 sectors of 512 m, numbered from the southwest corner eastward, then north. It skips missing locations, points outside the square and sectors with fewer than 20 reports total. The export stays in memory. Only sector indices, counts and dataset metadata ship in [ParisUpkeep.json](../Assets/StreamingAssets/Regions/ParisUpkeep.json).

Data © Ville de Paris, Dans Ma Rue. The derived aggregate database is available under the [Open Database License 1.0](https://opendatacommons.org/licenses/odbl/1-0/).

## Simulation and player controls

[ParisUpkeep.cs](../Assets/Scripts/LiveParis/ParisUpkeep.cs) loads the static profile offline. Each sector uses the mapped road tile nearest its centre, excluding paths and submerged roads. Sectors without an eligible tile drop out. A marker refers to the whole sector. All jobs, wait times and work sites are simulated.

Every 15 game minutes a seeded draw can add one job per category per sector. For a category count n, the game averages n with the square root of n times the reference mean. The fixed reference means are 315 for cleaning, 376 for collection and 71 for repairs, rounded from Q3. Divide by 10 for cleaning or collection rounds and by 4 for repair jobs, then by 92 days and 96 intervals per day. The chance is multiplied by 1.5 from 07:00 to 19:00 and 0.5 overnight. Each queue holds up to eight jobs.

Nine crews work citywide. The oldest queues gain priority, with extra weight for repairs and bulky items. A sector can host one crew. It starts with repairs (90 minutes), then collection (45 minutes), then cleaning (30 minutes). **+4 street crews** adds four crews for 80 game dollars per simulated day under the district budget. Changes apply at the next dispatch interval. Withdrawing extra crews lets active jobs finish.

Each waiting cleaning round adds 2 road pressure points, collection adds 6 and repairs add 10. A crew at work adds 4. The sector contributes at most 40 points to its road tile in the playable mobility model. A new dispatch can briefly raise pressure even as the queue shrinks. These rates, staffing levels, weights and costs are game assumptions.

The policy persists. Queues rebuild from the preceding 24 simulated hours on load, rewind or jumps longer than a day. Pausing freezes work. A missing or invalid profile disables the layer.

## Refresh and verification

Run from the repository root. The offline test uses standard Python 3. The network commands need Python with `requests`, available in the Paris updater environment.

```sh
python3 -B Tools/check-paris-upkeep.py
Build/inputs/ParisUpdater/env/bin/python -B Tools/Maps/paris_upkeep.py --quarter 2026-Q3 --check
```

The first command checks the packaged totals, schema, projection, low-count suppression, incomplete exports and reporting delay. The second downloads a fresh aggregate and compares it with the packaged file without writing. Omit `--check` to rebuild. For a new edition, specify the fully published quarter, review coverage and update the pinned default, tests and this table together. The importer requires a declaration on or after the first day of the next quarter. The source rolls forward, so older quarters may eventually require the [historical archive](https://parisdata.opendatasoft.com/explore/dataset/dans-ma-rue-historique-anomalies-signalees/information/).

The in-game layer checks exercise mapped roads, pressure, crew capacity, the effect on queue time, pause and replay.
