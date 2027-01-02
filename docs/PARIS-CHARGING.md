# Bélib’ charging in playable Paris

**Extra EV bays** adds one simulated charging point at each mapped site for $80 per game day across the city. At a busy site, drivers can leave the queue immediately. More concurrent sessions also raise the electricity estimate. Switching the policy off pauses excess sessions with their remaining energy and place in line intact.

## What comes from Paris

[Ville de Paris, Bélib’ public charging points](https://opendata.paris.fr/explore/dataset/belib-points-de-recharge-pour-vehicules-electriques-disponibilite-temps-reel/) supplies the directory and connector states. The adapted directory in `Assets/StreamingAssets/Regions/ParisCharging.json` is available under the [Open Database License 1.0](https://opendatacommons.org/licenses/odbl/1-0/). This layer uses public infrastructure data only.

| Input | Retrieval | Scope |
| --- | --- | --- |
| Installed locations | `Tools/Maps/paris_charging.py` checks the Paris Data v2.1 catalog count and license, then exports `id_pdc`, `adresse_station` and `coordonneesxy`. It groups ports at identical coordinates and replaces the file only after validation. | The 2027-01-02 UTC import retained 2,073 ports at 410 sites and skipped 46 rows without coordinates. The playable map contains 1,620 ports at 323 sites. The edition is the import date. |
| Connector reports | During online play, `ParisCharging` requests the [Paris Data JSON export](https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/belib-points-de-recharge-pour-vehicules-electriques-disponibilite-temps-reel/exports/json?select=id_pdc,statut_pdc,last_updated) every five minutes through `ParisFeed`. A background parser joins states to the installed IDs. | Kept in memory. Duplicate IDs, unexpected row counts or less than 90% overlap with playable IDs reject a refresh. A previous successful snapshot remains usable for up to 15 minutes while online. |

The panel reports how many playable ports have recent, recognized states and the age of the newest one. The site card gives free ports **among those recent reports**. Age uses each port’s `last_updated`. A fresh download can contain old observations. In a 2027-01-02 UTC probe, 18 of 1,620 playable ports met the freshness test and the newest report was 51 seconds old. The timestamp may reflect a state change, so a quiet port can appear stale even when the API is working.

Only updates within 20 minutes of UTC count, with 60 seconds of future clock tolerance. The game rechecks age every 15 seconds or sooner on simulation or feed changes. `Disponible` contributes to reported free supply. `Occupé (en charge)` reserves a bay and contributes estimated load. `En maintenance` and `Mise en service planifiée` remove bays from service. Missing, stale or unknown states leave capacity to the simulation. Offline or replay play uses the installed directory and modeled demand only. The separate viewer’s nearby connector lookup can show different counts because it displays raw reports for its query area.

## What the simulation adds

- Arrivals vary by simulated hour and installed port count. Each driver requests 4–24 kWh, waits in arrival order and receives 120 Wh per simulated minute while charging. Up to six requests beyond the installed count can stay at a site. Additional arrivals leave the model.
- Each waiting EV adds four points of street pressure on the nearest mapped road within 80 m, capped at 24 per tile. This affects local traffic through the playable city’s road model. It does not track or reroute individual real cars.
- Each occupied bay contributes an assumed 7.2 kW. The city total scales estimated network loads. Regional demand can already include EVs, so this is a gameplay increment and cannot be used to estimate measured cable flows or spare grid capacity.
- Opening the city, rewinding or jumping more than three hours seeds a new queue and partially charged batteries. A pause does not advance sessions. Changing the policy can redistribute capacity during a pause. Session details and observations are transient.

## Refresh and verify

Run from the repository root with Python 3 and curl.

```sh
python3 -B Tools/check-paris-charging.py
python3 -B Tools/check-paris-charging.py --live
python3 -B Tools/Maps/paris_charging.py
```

The first check covers the shipped inventory, playable bounds, duplicate and invalid inputs, and stable ordering. The second adds a network probe and fails when no recent playable observation exists. The last command replaces the directory. Review any changes to inventory counts and update the pinned checks for a new edition. The in-game checks exercise observation expiry, unavailable ports, battery completion, waiting order, road pressure and the reversible policy tradeoff.
