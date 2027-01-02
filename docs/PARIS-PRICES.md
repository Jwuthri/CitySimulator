# Paris housing benchmarks

Live Paris and saved Paris branches with Rescue enabled load [ParisPrices.json](../Assets/StreamingAssets/Regions/ParisPrices.json) from the installed Regions folder. The player reads this static 2025 snapshot offline. There are no runtime requests or address-level sale records in the asset. The annual data does not change with the simulation clock or live replay.

## Sources and sample

- [Ville de Paris, Encadrement des loyers](https://opendata.paris.fr/explore/dataset/logement-encadrement-des-loyers/) supplies ODbL quartier boundaries and 2025 reference and upper rents in euros per m² per month. We compare one profile across all 80 quartiers, an unfurnished two-room home built in 1946–1970. The median across those 80 reference values is €26.00. These are regulatory benchmarks. They cannot establish actual rents paid or a cap for any particular home.
- [DGFiP, geolocated DVF via data.gouv.fr](https://www.data.gouv.fr/datasets/demandes-de-valeurs-foncieres-geolocalisees) supplies the [2025 Paris sales file](https://files.data.gouv.fr/geo-dvf/latest/csv/2025/departements/75.csv.gz) under Licence Ouverte 2.0. Its coordinates locate parcels. The importer retains single-row apartment sales marked `Vente`, 9–300 m² and €1,500–40,000 per m², falling strictly within one quartier. Rejecting entire multi-row transactions avoids repeatedly assigning the full price to each apartment. This also excludes apartments sold with separate parking or storage records, so sample composition affects the medians.
- The sample spans all 12 months and includes 9,633 qualifying sales at a citywide median of €9,722/m². Four quartiers have fewer than 20 qualifying sales. St-Germain-l’Auxerrois, Gaillon, Champs-Elysées and Bercy receive a neutral price factor and retain their local rent reference. The asset omits their sale medians.
- The importer assigns each 16 m tile centre to a quartier using the inverse of ParisGeo.World and stores run lengths and IDs. The playable grid intersects 74 quartiers and covers 244,239 matched tile centres out of 262,144. Markers label the covered portion of each quartier. Prices come from the tile lookup, independent of marker distance. The remaining grid and regional suburbs use the ordinary game formulas.

## Simulation

The existing game economy still determines the price of a home from its quality, access, local demand, borrowing rates and other attributes. The survey modifies two inputs at appraisal.

| Input | Adjustment |
| --- | --- |
| Sale target, including developer estimates | Half the quartier's relative deviation from the citywide DVF median, rounded to percentage points and limited to ±15%. Existing homes follow normal price smoothing. |
| Gross rental yield | Half the relative deviation of the local rent reference from €26, rounded and limited to ±10%. Applied to the simulated price. |
| Rent relief | A player policy costing 60 game currency per day reduces modeled asking rents by 8% before rounding, minimum rent and rent freezes. |

The district view separates euro benchmarks from the modeled multipliers. The upper reference rent is informational. Price and yield effects combine, and all financial accounts remain in game units. Policy changes take effect at the next appraisal, including edits, construction and monthly settlements. Existing leases follow normal renewal rules. Saved anchors and leases survive loading. Missing or malformed survey data disables this layer and its billing, leaving standard valuation rules in place.

## Refresh and verification

Use Python 3 with requests, NumPy and Shapely 2 for rebuilding. The offline check uses the standard library.

```sh
python3 Tools/check-paris-prices.py
Build/inputs/ParisUpdater/env/bin/python Tools/check-paris-prices.py --live
Build/inputs/ParisUpdater/env/bin/python Tools/Maps/paris_prices.py
```

The live check rebuilds in memory, verifies the installed aggregate against both publishers and exercises transaction exclusions. The final command overwrites the installed source asset. DVF revises historical data. Review changes to year, coverage, medians and tests before redistributing a refresh. Player checks exercise the housing job, low-sample fallback, malformed input, policy, renewal and preserved save valuations in the Paris district test.
