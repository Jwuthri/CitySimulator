# Cooling in playable Paris

The **Cool streets** policy costs $60 per simulation day. Above 28 °C it adds up to three hours to the last opening window of participating parks, capped at 22:00. Parks flagged for heatwave opening instead stay open to midnight. The policy also funds simulated refill crews at working fountains. They double hourly throughput and increase the benefit of a drink. Closed days, midday breaks and recorded water outages still apply. These are gameplay assumptions.

## Inventory

The bundled database is derived from Paris Data and distributed under [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/). Captured 2027-01-02 UTC.

| Source | Publisher update (UTC) | Export rows | Central sites |
|---|---|---:|---:|
| [Îlots de fraîcheur](https://opendata.paris.fr/explore/dataset/ilots-de-fraicheur-espaces-verts-frais/information/) · Ville de Paris, Direction de la Transition Écologique et du Climat | 2027-01-01 | 984 | 391 |
| [Fontaines à boire](https://opendata.paris.fr/explore/dataset/fontaines-a-boire/information/) · Eau de Paris | 2026-12-28 | 1,323 | 695 |

The importer clips published points to the 0–8,176 m playable square. Green sites use public promenades and state gardens with hours or 24-hour access. Duplicate coordinates collapse to one point. Other categories, including ornamental and private spaces, are excluded. Points can represent polygon centres far from entrances.

Only 648 fountains report availability. The other 47 stay offline until a new import, even if a projected repair date passes. Of all taps, 382 lie inside included park polygons and inherit their hours. Unmatched FONTAINE_BOIS taps use an estimated 09:00–17:00 gate and other unmatched taps assume all-day access. These assumptions can miss access restrictions.

The simulation uses local game minutes and the Paris weekday from the UTC clock. Opening is inclusive and closing exclusive. Published 24-hour flags or continuous weekly windows count as all-day. Otherwise, outside the published period or without a bounded period, the captured weekday schedule repeats with an estimated label. Most windows describe winter. No live closure, holiday or exceptional access feed is implied. Policy extensions are simulated. Missing or invalid inventory disables the layer. Missing temperature suppresses excess demand.

## Model and checks

Every five game minutes, on policy changes or significant temperature changes, each 128 m cell sends estimated walks to its nearest open site within 540 walking metres. Distance is 1.2 times straight-line distance. No pedestrian agents, street routing, river barriers or queues carry over. Each cell gets 24 ambient users plus hourly sampled tile residents and jobs. This proxy includes low-activity and water cells. Hourly demand is 12% from 08:00 to 21:00 and 4% otherwise, scaled linearly from zero at 28 °C to full at 43 °C.

A park supports 240 rests per hour, a tap 60 drinks or 120 under policy. Each cell's relief equals the fraction served times (1 − walking metres / 900) times 0.72 for rest, 0.48 for water or 0.68 for staffed water. LocalExposure returns the residual fraction. HeatRelief is the demand-weighted average relief applied only to excess heat-related medical demand. These are simulated effects without clinical calibration.

Run `python3 Tools/check-paris-cooling.py` offline. It checks provenance, bounds, schedules, gates and a uniform synthetic Saturday at 19:00 and 38 °C. In this fixture 437 open sites reach 3,543 cells without policy and 952 reach 3,885 with it. Simulated relief rises from 16.8% to 45.2%. The layer's Check method separately exercises game tiles, weather, closures and policy reversal in the player check.

Run `python3 Tools/Maps/paris_cooling.py` with curl and network access to refresh. The importer records publisher timestamps and SHA-256 hashes of both JSON exports, checks completeness and atomically replaces the packaged file. A later export may differ. Retain the packaged snapshot to replay these numbers.
