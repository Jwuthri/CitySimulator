# Paris emergency facilities

The simulation snapshot in `Assets/StreamingAssets/Regions/ParisHospitals.json` contains 32 hospitals and 381 transport AED points within approximately 12 km of 48.8566 N, 2.3522 E. It is unsuitable for real emergency decisions. It contains no patient, staff or contact records.

## Hospital selection and annual activity

[DREES SAE statistical tables](https://data.drees.solidarites-sante.gouv.fr/explore/dataset/708_bases-statistiques-sae/) for 2025 and the [SAE variable dictionary](https://data.drees.solidarites-sante.gouv.fr/explore/dataset/707_bases-administratives-sae/) are under [Licence Ouverte 2.0](https://www.etalab.gouv.fr/wp-content/uploads/2018/11/open-licence.pdf). The importer joins the geographical FINESS number FI to nofinesset from the [Ministry's regional FINESS extract](https://data.iledefrance.fr/explore/dataset/finess/) processed 2026-12-31, same license. WGS84 coordinates represent establishments and may differ from ambulance entrances.

The curated selection covers 14 Paris sites and 18 nearby hospitals. It excludes eye emergency centres Quinze-Vingts and Fondation Rothschild and omits some suburban providers. See the [AP-HP directory](https://www.aphp.fr/vous-soigner/les-urgences/nos-services-daccueil-des-urgences-generales-et-specialisees) and [Croix Saint-Simon adult ED](https://hopital-dcss.org/service/urgences). Hôtel-Dieu has a [limited clinical scope](https://www.aphp.fr/hotel-dieu/service-d-accueil-des-urgences). The flags cannot encode referral restrictions, diversions or opening hours.

Every hospital has AUTSU and matching URGENCES2 rows for the authorized GEN and/or PED types in URGENCES. The 12 pediatric sites have AUTPED. Trousseau, Necker and Robert-Debré are pediatric-only for this purpose. The other nine also have general EDs. The capacity field sums 2025 PASSU once per service, yielding 875,412 visits in Paris and 1,857,105 across all included sites. This historical activity measure gives no information about available beds, simultaneous patient capacity or staffing.

Among the selected hospitals, SAE 2025 SMURSAMU reports SAMU at Necker, Avicenne and Henri-Mondor. It reports a SMUR presence at those three plus Hôtel-Dieu, Lariboisière, Pitié-Salpêtrière, Robert-Debré, Antoine-Béclère, Beaujon, Louis-Mourier (antenna) and Delafontaine. This is a subset of regional bases. The JSON stores these institutional roles as `samu` and `smur`, alongside `pediatric` and `pediatricOnly`. In play, SAMU labels an institution. Each eligible SMUR site supplies one simulated mobile team for cardiac and fire rescue calls. No private call records, dispatch decisions, staffing or real availability enter the game.

## AED sources and reuse

* [RATP](https://data.iledefrance.fr/explore/dataset/defibrillateurs-du-reseau-ratp/) processed 2026-05-11, [Licence Ouverte](https://www.etalab.gouv.fr/wp-content/uploads/2014/05/Licence_Ouverte.pdf). 300 points retained from 448 rows.
* [SNCF Gares & Connexions](https://data.iledefrance.fr/explore/dataset/defibrillateurs-dans-les-gares-sncf-ile-de-france/) processed 2027-01-01, [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/). 81 points retained from 349 rows. Attribute Gares & Connexions and preserve ODbL notices and share-alike terms when redistributing the derived AED database. The machine-readable SNCF subset is available as all records with the sncf- prefix in the packaged JSON.
* [Île-de-France Mobilités rail stops](https://data.iledefrance.fr/explore/dataset/gares-et-stations-du-reseau-ferre-dile-de-france-par-ligne/) processed 2026-12-21, Licence Ouverte 2.0, used for validation.

A point must have coordinates and share a significant name token with a station within 300 m. This heuristic catches gross mismatches such as Falguière plotted near Saint-Maur but can reject valid stations or accept ambiguous names. No coordinates are inferred. Identical points at six decimals collapse to one marker, favoring RATP. AED IDs use operator and position and change if the point moves. These markers cannot establish device count, indoor access, operating hours or current functionality.

## Refresh

Run `python3 Tools/Maps/paris_hospitals.py` from the project root with curl and macOS bsdtar supporting 7z, then `python3 Tools/check-paris-hospitals.py` offline. The SAE archive is checksum-pinned. Only the legacy-case CSV directory is read because the archive duplicates tables in two naming conventions. Regional exports roll forward. Review printed timestamps, count changes, source terms and the edition label when refreshing. A new SAE year needs a fresh review of IDs, authorizations, service types and expected totals.
