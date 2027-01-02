#!/usr/bin/env python3
"""One bounded, public-only Tidehaven feed check. See docs/DATA-HEALTH-CLI.md."""

import argparse
import csv
import datetime as dt
import gzip
import io
import json
import os
import re
import struct
import sys
import tempfile
import time
import xml.etree.ElementTree as ET
from collections import Counter
from concurrent.futures import ProcessPoolExecutor
from contextlib import redirect_stdout
from pathlib import Path
from unittest.mock import patch
from urllib.parse import quote
from zoneinfo import ZoneInfo

import requests

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "Tools/Maps"))
import live_pulse as pulse
import paris_charging
from regions import regions

UTC = dt.UTC
PARIS = "https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/"
ACTION = {
    "success": "No action. Recheck at the normal refresh interval.",
    "empty": "Check service hours, season and geographic filters before treating absence as an outage.",
    "stale": "Check publisher lag and clock. Keep stale observations out of live estimates.",
    "scheduled": "Use as scheduled coverage only. Confirm exceptions separately.",
    "archived": "Refresh timetable. Label the fallback weekday as archival.",
    "unsupported": "No default public source configured.",
    "http_failure": "Check publisher status and URL. Respect Retry-After and avoid rapid retries.",
    "network_failure": "Check connectivity, TLS and provider reachability before retrying.",
    "invalid": "Check response format, adapter dependencies and expected fields.",
    "partial": "Inspect individual requests and adapter diagnostics for missing sources.",
}


def iso(t):
    return dt.datetime.fromtimestamp(t, UTC).isoformat(timespec="seconds")


def stamp(s):
    value = dt.datetime.fromisoformat(s.replace("+00:00Z", "Z"))
    if value.tzinfo is None:
        raise ValueError("source timestamp has no offset")
    return value.timestamp()


def sample(count, times=(), limit=None, clock="", detail="", at=None):
    at = time.time() if at is None else at
    valid = [t for t in times if t and t <= at]
    latest = max(valid, default=None)
    status = "success" if count else "empty"
    if count and limit is not None:
        if not latest:
            status = "invalid"
        elif at - latest > limit:
            status = "stale"
    return {
        "status": status,
        "records": count,
        "clock": clock or "source time unknown",
        "source_utc": iso(latest) if latest else None,
        "limit_s": limit,
        "age_s": round(at - latest, 1) if latest else None,
        "detail": detail,
    }


def schedule(i, filename):
    with gzip.open(ROOT / "Assets/StreamingAssets/Regions" / filename) as f:
        magic, epoch, first, last, lines = struct.unpack("<4siBBH", f.read(12))
    if magic not in (b"LPT1", b"LPT2") or not lines or not first <= last < 64:
        raise ValueError("bad timetable")
    base = dt.datetime.strptime(str(epoch), "%Y%m%d").date()
    start, end = (base + dt.timedelta(days=n) for n in (first, last))
    today = dt.datetime.now(ZoneInfo(pulse.ZONES[i - 5])).date()
    current = start <= today <= end
    selected = today if current else end - dt.timedelta(days=(end.weekday() - today.weekday()) % 7)
    return {
        "status": "scheduled" if current else "archived",
        "records": lines,
        "clock": "local service dates",
        "coverage_start": str(start),
        "coverage_end": str(end),
        "detail": f"{filename}, lines, local date {today}, selected date {selected}",
    }


def rain_url(i):
    if i == 9:
        t = dt.datetime.now(ZoneInfo("Asia/Tokyo")) - dt.timedelta(minutes=15)
        return f"https://www.jma.go.jp/bosai/amedas/data/point/44132/{t:%Y%m%d}_{t.hour // 3 * 3:02}.json"
    if i == 10:
        return "https://analisi.transparenciacatalunya.cat/resource/nzvn-apee.json?codi_estacio=D5&codi_variable=35&$order=data_lectura%20DESC&$limit=6"
    if i in (6, 7):
        site, state = ("SFO", "CA") if i == 6 else ("NYC", "NY")
        return f"https://mesonet.agron.iastate.edu/cgi-bin/request/asos.py?station={site}&network={state}_ASOS&data=p01i&hours=6&tz=Etc/UTC&format=onlycomma&report_type=3&trace=T&missing=M"
    code = {5: "07149", 8: "03772", 12: "06240"}[i]
    return f"https://opendata.dwd.de/weather/weather_reports/poi/{code}-BEOB.csv"


def rain(i, r):
    times = []

    def add(s, fmt, depth, offset=0, factor=1):
        try:
            t = dt.datetime.strptime(s, fmt).replace(tzinfo=UTC).timestamp() + offset
            if 0 <= float(depth) * factor <= 250 and t <= time.time():
                times.append(t)
        except (TypeError, ValueError):
            pass

    if i == 9:
        for s, row in r.json().items():
            depth, quality = row.get("precipitation10m", [None, None])
            if quality == 0:
                add(s, "%Y%m%d%H%M%S", depth, -32400)
    elif i == 10:
        for q in r.json():
            if (
                q["codi_estacio"] == "D5"
                and q["codi_variable"] == "35"
                and q["codi_base"] == "SH"
                and q.get("codi_estat") in ("V", "", None)
            ):
                add(q["data_lectura"].split(".")[0], "%Y-%m-%dT%H:%M:%S", q["valor_lectura"], 1800)
    elif i in (6, 7):
        reader = csv.DictReader(r.text.splitlines())
        if reader.fieldnames != ["station", "valid", "p01i"]:
            raise ValueError("ASOS schema")
        for q in reader:
            if q["station"] == ("SFO" if i == 6 else "NYC"):
                add(q["valid"], "%Y-%m-%d %H:%M", 0 if q["p01i"] == "T" else q["p01i"], factor=25.4)
    else:
        rows = csv.reader(r.text.splitlines(), delimiter=";")
        k = next(rows).index("precipitation_amount_last_hour")
        units = next(rows)
        if units[k] != "mm" or units[0] not in r.url:
            raise ValueError("DWD units")
        next(rows)
        for q in rows:
            if len(q) > k:
                add(q[0] + " " + q[1], "%d.%m.%y %H:%M", q[k].replace(",", "."))
    return sample(len(times), times, {5: 14400, 9: 1800, 10: 5400}.get(i, 7200), "interval end")


def urls(i):
    _, lat, lon, *_ = regions[i]
    stations = [
        "LFPB,LFPO,LFPG",
        "KSFO,KOAK,KSQL",
        "KLGA,KEWR,KJFK",
        "EGLC,EGLL,EGKB",
        "RJTT,RJAA,RJTY",
        "LEBL,LELL,LEGE",
        "OMDB,OMDW,OMSJ",
        "EHAM,EHRD",
    ][i - 5]
    yield "weather", f"https://aviationweather.gov/api/data/metar?ids={stations}&format=json&hours=48"
    yield "aircraft", f"https://api.adsb.lol/v2/point/{lat}/{lon}/65"
    if i != 11:
        yield "rain", rain_url(i)
    if i == 5:
        yield (
            "bikes",
            "https://velib-metropole-opendata.smovengo.cloud/opendata/Velib_Metropole/station_status.json",
        )
        yield "charging", paris_charging.LIVE
        yield "bike_mirror", PARIS + "velib-disponibilite-en-temps-reel/exports/json"
        yield "roads", PARIS + "circulation_evenement/exports/json"
        yield (
            "cycle_works",
            PARIS
            + "chantiers-perturbants/exports/json?select=identifiant,voie,statut,impact_circulation_detail,geo_point_2d,date_debut,date_fin",
        )
        yield (
            "national",
            "https://tipi.bison-fute.gouv.fr/bison-fute-ouvert/publicationsDIR/Evenementiel-DIR/grt/RRN/content.xml",
        )
        yield (
            "power",
            (
                "https://odre.opendatasoft.com/api/explore/v2.1/catalog/datasets/eco2mix-regional-tr/records?"
                "select=code_insee_region,date_heure,consommation,ech_physiques&where=code_insee_region%3D%2711%27"
                "%20AND%20consommation%20IS%20NOT%20NULL%20AND%20ech_physiques%20IS%20NOT%20NULL&order_by=date_heure%20DESC&limit=4"
            ),
        )
        yield (
            "gauge",
            "https://hubeau.eaufrance.fr/api/v2/hydrometrie/observations_tr?code_entite=F700000103&size=36&grandeur_hydro=H,Q&sort=desc&fields=code_station,grandeur_hydro,resultat_obs,date_obs",
        )
        yield "batobus", "https://www.batobus.com/fr"
        zone = ZoneInfo("Europe/Paris")
        local = dt.datetime.now(zone).replace(minute=0, second=0, microsecond=0)
        for name, weeks in (("road_counts", (1,)), ("road_reference", (2, 3, 4))):
            clauses = []
            for week in weeks:
                target = local - dt.timedelta(weeks=week)
                if target.replace(fold=1).utcoffset() == local.utcoffset():
                    target = target.replace(fold=1)
                if dt.datetime.fromtimestamp(target.timestamp(), zone) == target:
                    end = iso(target.timestamp() + 3600).replace("+00:00", "Z")
                    clauses.append(f"t_1h=date'{end}'")
            if clauses:
                yield (
                    name,
                    PARIS
                    + "comptages-routiers-permanents/exports/json?select=iu_ac%2Cq%2Ck%2Cetat_trafic%2Cetat_barre%2Ct_1h&where="
                    + quote("(" + " or ".join(clauses) + ") and q is not null and k is not null"),
                )
    elif i <= 11:
        network = [
            "bay-wheels",
            "citi-bike-nyc",
            "santander-cycles",
            "docomo-cycle-tokyo",
            "bicing",
            "dubai-careem-bike",
        ][i - 6]
        yield "bikes", "https://api.citybik.es/v2/networks/" + network
        if i in (6, 7, 8):
            yield (
                "roads",
                [
                    "https://media.chp.ca.gov/sa_xml/sa.xml",
                    "https://data.cityofnewyork.us/resource/i6b5-j7bu.json?$limit=5000",
                    "https://api.tfl.gov.uk/Road/all/Disruption",
                ][i - 6],
            )
        if i == 9:
            t = dt.datetime.now(ZoneInfo("Asia/Tokyo")) - dt.timedelta(minutes=20)
            clock = t.replace(minute=t.minute // 5 * 5).strftime("%Y%m%d%H%M")
            yield (
                "roads",
                (
                    "https://api.jartic-open-traffic.org/geoserver?service=WFS&version=2.0.0&request=GetFeature"
                    "&typeNames=t_travospublic_measure_5m&srsName=EPSG:4326&outputFormat=application/json&exceptions=application/json&cql_filter="
                    + quote(f"時間コード={clock} AND BBOX(ジオメトリ,139.59,35.53,139.92,35.83,'EPSG:4326')")
                ),
            )


def direct(i, name, url):
    r = requests.get(url, timeout=(6, 22), headers={"User-Agent": "Tidehaven data health/1.0"})
    r.raise_for_status()
    if len(r.content) > 16_000_000:
        return {"status": "invalid", "detail": "Exceeds Unity payload limit"}
    if not r.content:
        return sample(0)
    if name == "rain":
        return rain(i, r)
    if name == "batobus":
        rows = re.findall(r"<li\b[^>]*data-station=[^>]*>(.*?)</li>", r.text, re.DOTALL)
        if not rows and "batobus" not in r.text.lower():
            raise ValueError("unexpected board")
        return sample(
            sum(
                bool(
                    re.search(
                        r"\b\d{1,2}\s*min", re.sub("<[^>]+>", " ", x).replace("&nbsp;", " "), re.IGNORECASE
                    )
                )
                for x in rows
            ),
            detail="Countdown stops. Normal window 09:54–21:45 Paris.",
        )
    if name == "national":
        root = ET.fromstring(r.content)
        s = root.findtext(".//{*}publicationTime") or root.findtext(".//{*}subscriptionStartTime")
        return sample(len(root.findall(".//{*}situationRecord")), [stamp(s)], 1800, "DATEX publication")
    if name == "roads" and (i == 6 or (i == 8 and r.text.lstrip().startswith("<"))):
        root = ET.fromstring(r.content)
        if i == 6:
            return sample(len(root.findall(".//Log/LATLON")), detail="Statewide CHP logs with coordinates")
        if not root.tag.endswith("ArrayOfRoadDisruption"):
            raise ValueError("TfL XML")
        return sample(len(root), detail="TfL XML")
    data = r.json()
    if name == "weather":
        times = [
            q["obsTime"]
            for q in data
            if q["icaoId"] in url and q.get("temp") is not None and -65 <= float(q["temp"]) <= 60
        ]
        return sample(len(times), times, 5400, "newest METAR")
    if name == "aircraft":
        t = data["now"]
        if t > 1e11:
            t /= 1000
        return sample(len(data["ac"]), [t], 120, "feed timestamp", "Raw targets before flight filters")
    if name in ("bikes", "bike_mirror"):
        if name == "bike_mirror":
            times = [stamp(q["duedate"]) for q in data if q.get("duedate")]
        elif i == 5:
            times = [q["last_reported"] for q in data["data"]["stations"] if q.get("last_reported")]
        else:
            times = [stamp(q["timestamp"]) for q in data["network"]["stations"] if q.get("timestamp")]
        limit = 420 if name == "bike_mirror" else 195
        detail = f"{sum(0 <= time.time() - t <= limit for t in times)} stations within {limit}s"
        published = None
        if name == "bikes" and i == 5:
            published = max(data.get("last_updated", 0), data.get("lastUpdatedOther", 0))
            detail += f", file timestamp {iso(published) if published else 'unknown'}"
        result = sample(len(times), times, limit, "newest station timestamp", detail)
        if published is not None and result["status"] == "success":
            if not published or published > time.time() + 30:
                result["status"] = "invalid"
            elif time.time() - published > limit:
                result["status"] = "stale"
        return result
    if name == "charging":
        sites = json.loads(paris_charging.OUTPUT.read_text())["sites"]
        playable = {port for s in sites if paris_charging.inside(s) for port in s["ids"]}
        ids = {r.get("id_pdc") for r in data}
        if (not 1800 <= len(data) <= 8000 or not all(ids) or len(ids) != len(data)
                or not playable or len(ids & playable) < .9 * len(playable)):
            raise ValueError("Invalid Bélib’ export size, connector IDs or coverage")
        known = {"Disponible", "Occupé (en charge)", "En maintenance", "Mise en service planifiée"}
        times, now = [], time.time()
        for row in data:
            if row["id_pdc"] in playable and row.get("statut_pdc") in known and row.get("last_updated"):
                try:
                    observed = stamp(row["last_updated"])
                except ValueError:
                    continue
                if observed <= now + 60:
                    times.append(observed)
        recent = sum(now - t <= 1200 for t in times)
        result = sample(len(times), times, 1200, "Connector update", at=now,
                        detail=f"{recent}/{len(playable)} playable ports updated within 20 min, {len(data)} exported")
        if times:
            result.update(source_utc=iso(max(times)), age_s=round(now - max(times), 1),
                          status="stale" if not recent else "partial" if recent < len(playable) else "success")
        return result
    if name == "power":
        times = [
            stamp(q["date_heure"])
            for q in data["results"]
            if q["consommation"] is not None and q["ech_physiques"] is not None
        ]
        return sample(len(times), times, 10800, "complete regional reading")
    if name == "gauge":
        h, flow = [
            {
                stamp(q["date_obs"])
                for q in data["data"]
                if q["grandeur_hydro"] == k and q["resultat_obs"] is not None
            }
            for k in ("H", "Q")
        ]
        return sample(len(h & flow), h & flow, 7200, "paired stage and discharge")
    if name in ("road_counts", "road_reference"):
        # Report only the newest qualifying survey, as in ParisData.Traffic.
        surveys = {}
        for q in data:
            if q.get("etat_barre") != "Ouvert" or q.get("etat_trafic") not in ("Fluide", "Pré-saturé", "Saturé", "Bloqué"):
                continue
            flow, occupancy = q["q"], q["k"]
            if not (0 <= flow <= 15000 and 0 <= occupancy <= 100 and (round(flow) or occupancy)):
                continue
            t = stamp(q["t_1h"])
            if quote(iso(t).replace("+00:00", "Z")) in url:
                surveys.setdefault(t, set()).add(int(q["iu_ac"]))
        clock = "prior week hour end" if name == "road_counts" else "comparable hour end (2–4 weeks)"
        if not surveys:
            return sample(0, clock=clock)
        latest = max(surveys)
        result = sample(len(surveys[latest]), [latest], clock=clock, detail="Open road sections before map matching")
        result["status"] = "scheduled"
        return result
    if name == "cycle_works":
        return sample(
            sum(
                q.get("statut") in ("En cours", "Prolongé")
                and bool(re.search("cycl|vélo", q.get("impact_circulation_detail") or "", re.IGNORECASE))
                for q in data
            )
        )
    if name == "roads" and i == 9:
        times = [
            dt.datetime.strptime(str(q["properties"]["時間コード"]), "%Y%m%d%H%M")
            .replace(tzinfo=ZoneInfo("Asia/Tokyo"))
            .timestamp()
            for q in data["features"]
        ]
        return sample(len(times), times, 2700, "5 min interval end", "Requested with 20 min lag")
    key = {5: "polyline", 7: "work_start_date", 8: "point"}[i]
    return sample(
        sum(bool(q.get(key)) for q in data), detail=f"Provider rows with {key}, before local filters"
    )


def adapters(i):
    yield "sunlight", pulse.sunlight
    yield "atmosphere", pulse.air
    yield "level", pulse.water
    if i != 11:
        yield "service", pulse.service
    yield "agenda", pulse.events
    if i == 5:
        yield "stadiums", pulse.paris_events.stadiums
        yield "civic", pulse.paris_events.civic
        yield "vigilance", pulse.paris_river_bulletin
        yield "flu", pulse.paris_flu
        yield "localweather", pulse.paris_quarter_hour
    if i in (6, 7, 9, 10, 11):
        yield "swell", pulse.swell
    if i == 10:
        yield "roadstate", pulse.barcelona
        yield "beaches", pulse.strand


def adapter(i, name, func, folder):
    # Keep the adapter result even when refresh rejects an empty series.
    docs = []

    def run(city):
        doc = func(city)
        docs.append(doc)
        return doc

    pulse.refresh(i, folder, name, run, 0)
    path = folder / (name + ".json")
    if not path.exists():
        if docs and docs[0] and docs[0].get("rows") == []:
            return sample(0, detail="Adapter returned zero usable rows")
        return {"status": "invalid"}
    doc = json.loads(path.read_text())
    rows = doc["rows"]
    times = [q["at"] for q in rows]
    if doc.get("partial"):
        print("Partial", doc.get("failed", []))
    if name == "service":
        alerts, changes = len(doc["alerts"]), len(doc["adjust"])
        return sample(
            len(rows) + alerts + changes,
            detail=f"{doc['source']}, {len(rows)} estimates, {alerts} alerts, {changes} adjustments",
        )
    if name in ("agenda", "stadiums", "civic"):
        regular = sum(q.get("source") == "Typical hours" for q in rows)
        result = sample(
            len(rows) - regular, clock="event windows", detail=f"{regular} recurring rows excluded"
        )
        if i >= 8 and regular:
            result.update(status="scheduled", records=regular, detail="Typical hours only")
        return result
    if name == "vigilance":
        return sample(len(rows), times, 86400, "IF5 publication", doc["source"])
    if name == "flu":
        return sample(len(rows), times, 21 * 86400, "completed week start", doc["source"])
    if name == "localweather":
        return sample(len(rows), times, 900, "model valid quarter hour", doc["source"])
    measured = name in ("beaches", "roadstate") or (name == "level" and i <= 8)
    limit = {"beaches": 10800, "roadstate": 1200, "level": 7200 if measured else 5400}.get(name, 5400)
    result = sample(len(rows), times, limit, "observation" if measured else "model valid hour", doc["source"])
    if times:
        result.update(coverage_start=iso(min(times)), coverage_end=iso(max(times)))
    return result


def inspect(i, name, kind, func, *args):
    calls = []
    original = requests.get

    def get(url, **kwargs):
        start = time.monotonic()
        call = {"url": requests.Request("GET", url, params=kwargs.get("params")).prepare().url}
        calls.append(call)
        try:
            response = original(url, **kwargs)
            call.update(
                http=response.status_code,
                bytes=len(response.content),
                retry_after=response.headers.get("Retry-After"),
            )
            if response.ok and ("gtfsrt/" in url or "sncf-gtfs-rt-" in url):
                from google.transit import gtfs_realtime_pb2

                t = gtfs_realtime_pb2.FeedMessage.FromString(response.content).header.timestamp
                if t:
                    call.update(header_utc=iso(t), header_age_s=round(time.time() - t, 1))
            return response
        except requests.RequestException as exc:
            call["error"] = type(exc).__name__
            raise
        finally:
            call.update(received_utc=iso(time.time()), elapsed_ms=round((time.monotonic() - start) * 1000))

    log = io.StringIO()
    with patch.object(requests, "get", get), redirect_stdout(log):
        try:
            result = func(*args)
        except Exception as exc:  # noqa: BLE001 - isolate each publisher and continue the audit
            result = {"status": "invalid", "detail": type(exc).__name__}
    diagnostic = log.getvalue().strip().replace("\n", " / ")
    return classify(i, name, kind, result, calls, diagnostic, iso(time.time()))


def classify(i, name, kind, result, calls, diagnostic, checked):
    headers = [c for c in calls if c.get("header_utc")]
    if headers:
        oldest = max(headers, key=lambda c: c["header_age_s"])
        result.update(
            clock="oldest GTFS-RT header",
            source_utc=oldest["header_utc"],
            age_s=oldest["header_age_s"],
            limit_s=600,
        )
    errors = [c for c in calls if c.get("http", 0) >= 400 or c.get("error")]
    if errors:
        if len(errors) < len(calls) and result.get("records"):
            result["status"] = "partial"
        else:
            result["status"] = (
                "http_failure" if any(c.get("http", 0) >= 400 for c in errors) else "network_failure"
            )
    elif any(abs(c.get("header_age_s", 0)) > 600 for c in calls):
        result["status"] = "partial" if result.get("records") else "stale"
    elif "Partial" in diagnostic:
        result["status"] = "partial"
    elif re.search(r"Error|Exception|Timeout", diagnostic):
        result["status"] = "partial" if result.get("records") else "invalid"
    action = ACTION[result["status"]]
    if any(c.get("http") == 429 for c in calls):
        action = "Rate limited. Honor Retry-After or wait at least 900s if absent."
    elif name == "charging" and result["status"] in ("partial", "stale"):
        action = "Use recent connector states only. Model all remaining bays, including ports with old state changes."
    elif name == "road_counts" and result["status"] == "empty":
        action = "Check the same local hour two to four weeks earlier, then the reference archive."
    elif name == "batobus" and result["status"] == "empty":
        action = "Check during 09:54–21:45 Paris time. Use scheduled departures meanwhile."
    elif name == "beaches" and result["status"] == "stale":
        action = "Check the bathing season. Suppress expired beach flags."
    elif name in ("bikes", "bike_mirror") and result["status"] == "stale":
        action = "Check station timestamps separately from publication. Avoid inferring trips."
    return dict(
        id=i,
        city=regions[i][0],
        feed=name,
        kind=kind,
        checked_utc=checked,
        requests=calls,
        diagnostic=diagnostic,
        next_step=action,
        **result,
    )


def check(i, feeds):
    for key in list(os.environ):
        if key.startswith("TIDEHAVEN_"):
            del os.environ[key]
    results = []
    for name, url in urls(i):
        if not feeds or name in feeds:
            results.append(inspect(i, name, "direct", direct, i, name, url))
    if i <= 11:
        with tempfile.TemporaryDirectory() as temp:
            for name, func in adapters(i):
                if not feeds or name in feeds:
                    results.append(inspect(i, name, "helper", adapter, i, name, func, Path(temp)))
        for filename in ["ParisTransit.bin", "ParisMainline.bin"] if i == 5 else [f"World{i}.bin"]:
            if not feeds or "timetable" in feeds:
                results.append(inspect(i, filename, "bundle", schedule, i, filename))
    for feed in {11: ["service", "rain", "roads"], 12: ["pulse", "bikes", "timetable", "roads"]}.get(i, []):
        if not feeds or feed in feeds:
            results.append(inspect(i, feed, "coverage", lambda: {"status": "unsupported"}))
    print(regions[i][0], dict(Counter(row["status"] for row in results)), flush=True)
    return results


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--city", type=int, choices=range(5, 13), action="append", help="repeat for selected map IDs"
    )
    parser.add_argument(
        "--feed", action="append", help="repeat for selected feeds, e.g. roads, service, timetable"
    )
    parser.add_argument("--out", type=Path, default=ROOT / "Build/DataHealth/cli")
    parser.add_argument("--strict", action="store_true", help="exit 1 for any degraded or empty source")
    args = parser.parse_args()
    start = iso(time.time())
    cities = sorted(set(args.city or range(5, 13)))
    # Space the two IEM probes apart by starting New York last.
    order = sorted(cities, key=lambda i: i == 7)
    with ProcessPoolExecutor(3) as pool:
        groups = pool.map(check, order, [args.feed] * len(order))
        rows = sorted((row for group in groups for row in group), key=lambda r: r["id"])
    if not rows:
        parser.error("no matching feeds for selected cities")
    summary = write_report(args.out, start, rows)
    return int(args.strict and bool(set(summary) - {"scheduled", "success", "unsupported"}))


def write_report(out, start, rows):
    summary = Counter(r["status"] for r in rows)
    calls = [call for r in rows for call in r["requests"]]
    report = {
        "started_utc": start,
        "finished_utc": max(r["checked_utc"] for r in rows),
        "request_count": len(calls),
        "decoded_bytes": sum(c.get("bytes", 0) for c in calls),
        "summary": summary,
        "results": rows,
    }
    out.mkdir(parents=True, exist_ok=True)
    (out / "health.json").write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n")
    template = Path(__file__).with_name("data-health.html").read_text(encoding="utf-8")
    payload = json.dumps(report, ensure_ascii=False).replace("<", "\\u003c")
    (out / "health.html").write_text(template.replace("REPORT_JSON", payload), encoding="utf-8")
    with (out / "health.csv").open("w", newline="", encoding="utf-8") as f:
        writer = csv.DictWriter(
            f,
            fieldnames=[
                "id",
                "city",
                "feed",
                "kind",
                "status",
                "checked_utc",
                "records",
                "clock",
                "source_utc",
                "age_s",
                "limit_s",
                "coverage_start",
                "coverage_end",
                "detail",
                "diagnostic",
                "next_step",
                "http",
                "urls",
            ],
        )
        writer.writeheader()
        for row in rows:
            row = row.copy()
            calls = row.pop("requests")
            writer.writerow(
                dict(
                    row,
                    http=" | ".join(str(c.get("http", c.get("error", "?"))) for c in calls),
                    urls=" | ".join(c["url"] for c in calls),
                )
            )
    print(out, dict(summary))
    return summary


if __name__ == "__main__":
    sys.exit(main())
