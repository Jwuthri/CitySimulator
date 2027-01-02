# Check Tidehaven public feeds

Run [check-data-health.py](../Tools/check-data-health.py) from the project root with Python 3.12 and the [updater dependencies](../Tools/Maps/updater-requirements.txt). An existing Mac updater environment works directly.

```sh
PY=Build/inputs/ParisUpdater/env/bin/python
"$PY" -B Tools/check-data-health.py
"$PY" -B Tools/check-data-health.py --city 5 --feed bikes --feed bike_mirror --out Build/DataHealth/bikes
"$PY" -B Tools/check-data-health.py --city 6 --city 7 --feed service --out Build/DataHealth/transit
"$PY" -B Tools/check-data-health.py --feed timetable --strict --out Build/DataHealth/calendars
"$PY" -B Tools/test-data-health.py
```

The first command replaces `health.html`, `health.json` and `health.csv` in `Build/DataHealth/cli`. Choose a different `--out` for follow-ups. Repeat `--city` or `--feed` to narrow the run. The timetable check and tests work offline. A completed report exits 0 by default. With `--strict`, anything outside `success`, `scheduled` and `unsupported` exits 1 after writing the report. Invalid arguments or no matching checks exit 2.

Open [the local report](../Build/DataHealth/cli/health.html) in a browser and filter by city, status or search text. **Needs review** includes empty, expired, archived, partial and failed checks. Expand a row to see the URLs and response codes. The report works offline.

Run on demand. The CLI uses up to three city workers, with concurrent requests inside some transit adapters. It makes one pass without automatic retries. Respect publisher limits, including the aircraft budget shared with other users of the same connection. For HTTP 429 follow Retry-After or wait at least 15 minutes if absent. The CLI does not read the player's quota counter.

## Coverage and interpretation

| Checks | What is tested |
| --- | --- |
| `weather`, `aircraft`, `rain`, `bikes`, `roads` | Current METAR window and aircraft feed on all eight maps. Station rainfall, bike inventories and incident or count feeds where configured. Barcelona road conditions use `roadstate`. |
| `bike_mirror`, `cycle_works`, `national`, `power`, `gauge`, `batobus`, `road_counts`, `road_reference` | Paris secondary inventory, cycling works, national road bulletin, complete regional power readings, paired Seine measurements, countdowns, previous-week traffic and nearest matching survey two to four weeks back. Both traffic queries run for diagnostics. The game only makes the second request when needed. |
| `sunlight`, `atmosphere`, `level`, `swell`, `service`, `agenda`, `stadiums`, `civic`, `vigilance`, `localweather`, `roadstate`, `beaches` | [live_pulse.py](../Tools/Maps/live_pulse.py) adapters and snapshot writer in temporary directories on maps 5–11 where configured. Workers remove Tidehaven environment overrides, including PRIM, Ticketmaster and custom GTFS-RT URLs. |
| `charging` (Paris) | [Bélib’](PARIS-CHARGING.md) export joined to installed playable IDs. The detail gives the recent fraction. Partial means some connector states are unknown or older than 20 minutes even if the download succeeded. |
| `flu` (Paris) | Latest complete OSCOUR flu week, dated by Monday local time. The adapter checks the reporting window. Game snapshots also expire eight days after retrieval. |
| `timetable` | Compressed timetable headers under Assets/StreamingAssets/Regions. Compare the local date with each declared service window, including both Paris files. Show line count and selected weekday. Use [check-live-cities.py](../Tools/check-live-cities.py) for detailed world file integrity. |

Each CSV row is one check. JSON also lists request URLs, HTTP status, receipt time, elapsed milliseconds, decoded bytes, retry headers and available GTFS-RT header ages. Request counts represent logical GETs, excluding redirect hops. `checked_utc` records the check time. `clock` describes the meaning of `source_utc`. An unknown source age stays blank. Calendar coverage uses local dates. Model series use the latest valid interval at or before the check. Future forecasts cannot conceal a missing current hour.

- **success** means the probe found records and passed any applicable freshness test. Source time can be unknown. Aircraft counts precede flight filters. Road counts may include records outside the map. Station freshness uses the newest report, and bike detail includes the number within the limit. Paris also checks the file timestamp. GTFS-RT uses the oldest available header across the requests and the helper's 600-second limit.
- **scheduled** identifies a covered timetable, typical hours or a matching prior-week query. **archived** means the local date falls outside the timetable window. **unsupported** marks selected known gaps, including Amsterdam's missing pulse job and Dubai's lack of default live service.
- **empty** means no qualifying rows, including a quiet event window. Recurring hours are excluded from publisher event counts. **stale** means the source exceeded the indicated age. Follow `next_step` for the affected feed.
- **http_failure**, **network_failure**, **invalid** and **partial** distinguish HTTP errors, transport errors, unusable payloads or dependencies, and incomplete results. Inspect `diagnostic` and individual requests before acting.

The direct probes implement selected field and time checks in Python. They do not run the Unity parsers, match all map geometry, inspect player caches or establish whether a live observation appears on screen. The checker skips bulk imports, optional authenticated feeds, spatial catalogue sweeps, historical METAR pages and replay. See [External data](EXTERNAL-DATA.md) for refresh policies and in-game fallbacks.

## Snapshot on 2 January 2027

The consolidated [JSON](../Build/DataHealth/cli/health.json) and [CSV](../Build/DataHealth/cli/health.csv) cover 01:03–01:21 UTC. They contain 103 checks with 92 associated requests. The initial pass is preserved under `initial/`. The consolidated report replaces the initial CHP result with a targeted XML request after removing a JSON-only Accept header that caused HTTP 406. It also uses the targeted SNCF and timetable rechecks under `sncf/` and `schedules/`. The final Paris rechecks added the IF5 bulletin, the quarter-hour model and an earlier matching road survey. After the rate-limit wait, the eight stale or failed rows were checked again. The [earlier report](../Build/DataHealth/before-rechecks/health.html) captures the SFO HTTP 429 and both stale bike sources. Bison Futé uses a 30-minute publication limit independent of the 15-minute receipt window. These local build results change on rerun.

| Map | Success | Scheduled | Findings |
| --- | ---: | ---: | --- |
| 5 Paris | 15 | 3 | Orly rain, the bike mirror and Bison Futé were stale. The primary Vélib’ feed recovered with 851 of 1,526 station reports within 195 seconds. No countdowns outside operating hours, prior-week traffic readings or qualifying civic events. The 19 December fallback returned 1,623 qualifying sections before map matching. |
| 6 San Francisco | 10 | 1 | SFO rainfall recovered after HTTP 429. No qualifying Giants games. CHP returned 401 geocoded logs on recheck. |
| 7 New York | 10 | 1 | No matching agenda permits. |
| 8 London | 8 | 2 | Heathrow rain exceeded two hours. |
| 9 Tokyo | 10 | 2 | All sampled sources passed. Rail service covers Toei. |
| 10 Barcelona | 10 | 2 | Beach reports exceeded three hours. Check seasonal availability. |
| 11 Dubai | 7 | 1 | The archived timetable selected 27 December 2025. No default live service, rain or road incident source. |
| 12 Amsterdam | 2 | 0 | Schiphol rain exceeded two hours. No pulse, bikes, timetable or road incident source. |

Across the eight maps, 72 checks succeeded, 12 were scheduled, six stale, five empty, one archived and seven unsupported. No HTTP failure remained in this public runtime selection. Bulk importers have [separate limitations](PROVIDER-REPAIRS.md). These observations describe one sampling window. A later run can differ.

The [later player checks](../Build/DataHealth/verification.md) showed why timestamps matter. At 01:39 UTC the primary Vélib’ report was already 18 minutes old again, so the game paused trip estimates. Paris matched 1,606 of the 1,623 earlier-week road readings. San Francisco rejected an incomplete CHP XML response on the first run and accepted a later response.
