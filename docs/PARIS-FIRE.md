# Paris fire and rescue stations

`Assets/StreamingAssets/Regions/ParisFire.json` contains 24 territorial stations in Paris and 31 in the petite couronne. Five are within 1.5 km of the check point (48.857 N, 2.350 E). The selection extends roughly 12 km from that point. These are historical station locations for simulation. Availability, entrances, vehicle counts, staffing and live dispatch status are unknown.

## Provenance and selection

* The [Ministère de l’Intérieur KML](https://www.data.gouv.fr/datasets/liste-des-casernes-a-paris-et-dans-les-departements-de-la-petite-couronne-551678) supplies identifiers, names and WGS84 positions. The resource is dated 15 January 2016, with catalogue update 16 March 2016. The catalogue lists [Licence Ouverte, fr-lo](https://www.etalab.gouv.fr/licence-ouverte-open-licence/). The importer pins the archive digest, prefixes lower-case CS codes with `bspp-`, normalizes display names and rounds coordinates to six decimals. No contacts or addresses are exported.
* We checked territorial companies against the [BSPP annual report for 2024](https://www.terre.defense.gouv.fr/pompiers-paris/presentation/rapport-annuel-dactivite-bspp-2024) (PDF p. 21) and [BSPP 2025 organization map](https://www.terre.defense.gouv.fr/pompiers-paris/qui-sommes-nous/notre-organisation). The ministry site states [Licence Ouverte 2.0](https://www.etalab.gouv.fr/licence-ouverte-open-licence/). No map artwork is packaged.
* Of 77 records, 15 lie outside the radius. Inside it, La Monnaie, Clichy-la-Garenne and Joinville belong to specialist support. Garches and Sèvres lack territorial roster confirmation. The anonymous code 0 lacks a reliable identifier. Ivry's old position differs from the mapped station by about 229 m. All seven are omitted. The resulting subset cannot represent the entire brigade.
* Independent QA on 2 January 2027 UTC used an Île-de-France extract dated 26 December 2026 UTC, © [OpenStreetMap contributors, ODbL](https://www.openstreetmap.org/copyright). All 55 codes matched fire station areas within 150 m (maximum 139 m from the mean of outer-ring vertices). OSM serves only as a check. Coordinates come entirely from the ministry archive. This tolerance permits approximate block locations and does not establish vehicle access.

## Annual figures

The edition denotes the operating year. The same 2024 report (PDF pp. 18, 52–53) covers **Paris, Hauts-de-Seine, Seine-Saint-Denis and Val-de-Marne together**. It reports approximately 7 million residents, 474,053 interventions and 9,147 fire responses. These totals apply to the full BSPP sector, including places outside the package. They cannot be attributed to Paris alone or divided among these stations as observed workloads.

`medicalShare` uses the 392,309 *secours à victime* interventions divided by 474,053 (82.76% rounded). The chart's broader emergency assistance category is 84.3%. The field uses the explicit victim-assistance count and excludes road rescue. Hospital fields remain zero or false for every station.

## Reproduction

From the repository root, run the first command for offline checks. The second downloads the pinned ZIP and verifies byte equality. Omit `--check` to regenerate, or use `--archive PATH` to supply the ZIP locally. The last command repeats optional spatial validation with the Python osmium package and a local regional extract.

```sh
python3 -B Tools/check-paris-fire.py
python3 -B Tools/Maps/paris_fire.py --check
python3 -B Tools/check-paris-fire.py --osm Build/Research/idfm/streets/idf.osm.pbf
```
