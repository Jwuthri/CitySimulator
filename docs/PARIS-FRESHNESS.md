# Paris source freshness

## Transit contract for the game

[The pulse helper](../Tools/Maps/live_pulse.py) refreshes Paris `service.json` when due after 55 seconds. It fetches [SNCF trip updates](https://proxy.transport.data.gouv.fr/resource/sncf-gtfs-rt-trip-updates) and [service alerts](https://proxy.transport.data.gouv.fr/resource/sncf-gtfs-rt-service-alerts) independently. An authorized HTTPS `TIDEHAVEN_GTFS_RT_5` adds one snapshot shared by both parsers. The changes below apply to Paris only.

| Field | Meaning |
| --- | --- |
| `received` | Existing Unix seconds at local publication. Keep this for retrieval age and replay indexing. |
| `observed` | Unix seconds from the newest accepted GTFS-Realtime `FeedHeader.timestamp`. This dates feed production. Individual predictions, train locations and alert start times can differ. Never substitute the clock, HTTP date or next arrival. Treat zero or absent in older files as unknown. |
| `partial` | True when at least one configured feed succeeded and at least one failed. |
| `failed` | String array of failed feed IDs in request order. Empty on complete success. |
| `sources` | Array of objects with string `id` (`sncf-trip-updates`, `sncf-service-alerts` or `custom`), integer `observed` (header seconds, zero if unavailable or invalid) and string `error`. Empty error means accepted. A rejected stale or future timestamp remains visible here only. |
| `source` | Display label naming available providers and any unavailable feeds. This also reaches readers that ignore the new arrays. |
| `rows`, `alerts`, `adjust` | Existing predictions, notices and timetable adjustments from accepted feeds only. A successful feed can have zero matching items. |

Reject absent or zero timestamps, invalid messages and header times more than 600 seconds either side of the helper clock. Errors use `missing-timestamp`, `invalid`, `stale`, `future` or an exception class. URLs and exception messages stay out of diagnostics. A failed parser contributes no rows. **On total failure**, log the feed IDs and reasons, leave the previous file and its timestamps untouched and allow the 180-second receipt window to expire. The file describes the last published snapshot, so consult the helper log for later failed attempts.

Use `sources` to judge the age of trips and alerts independently. A new alert bulletin cannot establish that train predictions are current. SNCF train number and service day still need a timetable match. These are not systemwide Métro observations.

## Read-only checks on 2 January 2027

Samples taken around 01:00–01:06 UTC. These extend the [previous local audit](../Build/ParisAPI/2027-01-01T2350Z/Paris-findings.csv). They document individual responses without guaranteeing future availability or permission to redistribute. The initial tests used no credentials. Follow-up checks at 01:10 UTC validated two additions to the Paris helper. See [runtime feeds](EXTERNAL-DATA.md#repeated-helper-requests).

| Coverage | Result and interpretation |
| --- | --- |
| SNCF | Both protobuf headers advanced between checks. The temporary file received at 01:04:52 UTC contained trip updates dated 01:04:25 and alerts dated 01:03:53. It had 2 near-term rows, 10 alert texts and 28 adjustments. These counts precede game matching. |
| Road volumes | [Paris permanent counters](https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/comptages-routiers-permanents/records?select=q,k,t_1h&where=q%20is%20not%20null%20and%20k%20is%20not%20null&order_by=t_1h%20desc&limit=1) returned 31 December 23:00 UTC as the latest hour ending with flow and occupancy. Keep the reference-week label. The [national speed and flow inventory](https://transport.data.gouv.fr/datasets/etat-de-circulation-en-temps-reel-sur-le-reseau-national-routier-non-concede) had no DIRIF source in [refDir.csv](https://tipi.bison-fute.gouv.fr/bison-fute-ouvert/publicationsDIR/QTV-DIR/refDir.csv) and no obvious Paris directory in TRAFICOLOR. No verified Paris replacement. |
| Road incidents | [Municipal notices](https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/circulation_evenement/records?limit=1) returned 60 total records with a dated works example. [Bison Futé DATEX](https://tipi.bison-fute.gouv.fr/bison-fute-ouvert/publicationsDIR/Evenementiel-DIR/grt/RRN/content.xml) still published 1 January 21:24:33 UTC, beyond the 30-minute limit. Neither is a vehicle counter. |
| Emergency bulletins | [Vigicrues RSS](https://www.vigicrues.gouv.fr/categorie/4) returned [IF5, Seine à Paris](https://www.vigicrues.gouv.fr/territoire/rss?CdEntVigiCru=IF5), with a green item published 1 January 13:10:31 UTC. Retain reach and bulletin time separately from Austerlitz gauge measurements. Data health now checks the reach every 15 minutes and shows its publication time. The colour expires after 24 hours in the game. It has no emergency-response function. |
| Police and public alerts | [FR-Alert history](https://www.fr-alert.gouv.fr/les-alertes) includes exercises. Direct helper requests failed TLS validation. A [Préfecture de Police announcement](https://www.prefecturedepolice.interieur.gouv.fr/actualites-et-presse/actualites/evenement/festivites-du-31-decembre-2026) returned a JavaScript redirect. No verified structured live dispatch feed. Keep TLS checks, civic listings and historical police statistics separate. Do not infer incidents from crowds or missing alerts. |
| Local weather | [Open-Meteo](https://api.open-meteo.com/v1/forecast?latitude=48.859,48.875&longitude=2.326,2.36&minutely_15=precipitation,temperature_2m&forecast_minutely_15=3&timezone=UTC) returned two distinct grid points with 15-minute precipitation and temperature forecasts. These are model valid times. The [Météo-France six-minute catalogue](https://ecologie.data.gouv.fr/datasets/donnees-climatologiques-de-base-6-minutes) exposed rainfall archive metadata. The live panel uses the Open-Meteo model at the centre point. The separate [Météo-France archive check](PROVIDER-REPAIRS.md) reproduced the historical storm. |
| Air quality | [CAMS via Open-Meteo](https://air-quality-api.open-meteo.com/v1/air-quality?latitude=48.859&longitude=2.326&hourly=pm2_5,pm10,nitrogen_dioxide&forecast_hours=2) returned hourly model values for PM2.5, PM10 and NO₂ at 48.9, 2.3. The [Airparif catalogue](https://www.data.gouv.fr/datasets/concentrations-horaires-de-polluants-dans-lair-ambiant-issues-du-reseau-permanent-de-mesures-automatiques-en-region-ile-de-france) NO₂ WFS example with maxFeatures=1 returned HTTP 200 and zero features. No verified street-level reading. |
| Cycling and walking | [Bike counters](https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/comptage-velo-donnees-compteurs/records?select=date&order_by=date%20desc&limit=1) ended 13 December 23:00 UTC. [Multimodal counts](https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/comptage-multimodal-comptages/records?group_by=mode&select=mode,max%28t%29%20as%20latest&where=t%3Edate%272026-12-30%27) ended 31 December 22:00 UTC. Seven modes since 30 December included bikes and no pedestrian category. Keep station-based walking profiles labelled estimates. |

## IDFM access and static refresh

Unauthenticated GETs to PRIM `disruptions_bulk` and `stop-monitoring` both returned HTTP 401. For optional disruptions, use an authorized [PRIM account and global traffic API key](https://prim.iledefrance-mobilites.fr/fr/apis/idfm-disruptions_bulk). Provide the key privately as `TIDEHAVEN_PRIM` in the launching game's environment so the helper inherits it. Leave it unset for keyless operation. [The adapter](../Tools/Maps/paris_events.py) sends the `apikey` header with redirects disabled, checking every five minutes when active. A continuous five-minute cadence would use 288 requests a day before retries. Respect the account's quota. Check `idfm.json` for dated line-level Métro/RER disruptions. Stop arrivals are a separate API and are not connected. No authenticated response was tested.

A HEAD request to the [IDFM static GTFS ZIP](https://eu.ftp.opendatasoft.com/stif/GTFS/IDFM-gtfs.zip) returned HTTP 200 and Last-Modified 1 January 06:23:57 UTC. The header cannot verify timetable coverage. Keep the [existing updater](../Tools/Maps/live_update.py) in charge of daily transit and trains, weekly boats, counts, layers and bikes, and 30-day footfall and map groups. It validates staged groups, retains the previous group on failure and retries after an hour. Check service dates and [group activation rules](EXTERNAL-DATA.md) separately. The public-feed probes use temporary files. The installed helper manages the player cache separately.

## Offline checks

Run from the project root with the updater dependencies installed.

```sh
python3 -B Tools/Maps/check_paris_freshness.py
python3 -B Tools/check-paris-events.py
python3 -B Tools/Maps/check_live_update.py
```
