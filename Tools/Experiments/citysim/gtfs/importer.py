"""Compile IDFM's scheduled GTFS into a versioned, immutable regional timetable."""

import collections
import csv
import hashlib
import io
import json
import shutil
import sqlite3
import tempfile
from datetime import UTC, date, datetime, timedelta
from pathlib import Path
from urllib.request import urlopen
from zipfile import ZipFile

import numpy as np

from ..lab import ROOT

SOURCE = "https://eu.ftp.opendatasoft.com/stif/GTFS/IDFM-gtfs.zip"
HOME = ROOT / "Build/Research/idfm"
CATALOG = "https://transport.data.gouv.fr/datasets/reseau-urbain-et-interurbain-dile-de-france-mobilites"
# The trip and stop columns are compact local keys. Source IDs are preserved in SQLite.
CALL = np.dtype(
    [
        ("trip", "<i4"),
        ("seq", "<i4"),
        ("stop", "<i4"),
        ("arr", "<i4"),
        ("dep", "<i4"),
        ("pickup", "u1"),
        ("dropoff", "u1"),
    ]
)
TRIP = np.dtype([("route", "<i4"), ("service", "<i4"), ("direction", "i1")])
WEEK = ["monday", "tuesday", "wednesday", "thursday", "friday", "saturday", "sunday"]


def fetch(path=HOME / "feed.zip"):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=path.parent) as d:
        temp = Path(d) / "feed.zip"
        with urlopen(SOURCE, timeout=180) as stream, temp.open("wb") as output:
            shutil.copyfileobj(stream, output)
        with ZipFile(temp) as z:
            if "stop_times.txt" not in z.namelist() or z.testzip():
                raise ValueError("Incomplete IDFM feed")
        temp.replace(path)
    return path


def rows(z, table):
    name = table + ".txt"
    if name in z.namelist():
        with io.TextIOWrapper(z.open(name), encoding="utf-8-sig", newline="") as stream:
            yield from csv.DictReader(stream)


def seconds(value):
    parts = [int(v) for v in value.split(":")]
    if len(parts) == 2:
        parts.append(0)
    h, m, s = parts
    if not (0 <= h < 72 and 0 <= m < 60 and 0 <= s < 60):
        raise ValueError(f"Invalid clock {value}")
    return h * 3600 + m * 60 + s


def clock(t):
    h, n = divmod(int(t), 3600)
    return f"{h:02}:{n // 60:02}:{n % 60:02}"


def mode(row):
    t, name = row["route_type"], row["route_short_name"]
    if t == "2":
        return "rer" if name in ("A", "B", "C", "D", "E") else "train"
    if t == "0" and name in ("ORLYVAL", "CDG VAL"):
        return "shuttle"
    return {"0": "tram", "1": "metro", "3": "bus", "6": "cable", "7": "funicular"}[t]


def calendars(z):
    active = collections.defaultdict(set)
    for r in rows(z, "calendar"):
        service = active[r["service_id"]]
        d, end = date.fromisoformat(r["start_date"]), date.fromisoformat(r["end_date"])
        while d <= end:
            if r[WEEK[d.weekday()]] == "1":
                service.add(d)
            d += timedelta(days=1)
    for r in rows(z, "calendar_dates"):
        service = active[r["service_id"]]
        day = date.fromisoformat(r["date"])
        if r["exception_type"] == "1":
            service.add(day)
        elif r["exception_type"] == "2":
            service.discard(day)
        else:
            raise ValueError("Unsupported calendar exception")
    return active


def compile_feed(source=HOME / "feed.zip", destination=HOME / "network"):
    source, dest = Path(source), Path(destination)
    if dest.exists():
        raise FileExistsError(f"Choose a new directory for the next version: {dest}")
    dest.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=dest.parent) as tmp:
        target = Path(tmp) / "data"
        target.mkdir()
        with ZipFile(source) as z, source.open("rb") as stream:
            digest = hashlib.file_digest(stream, "sha256").hexdigest()
            db = sqlite3.connect(target / "network.sqlite")
            try:
                meta = _compile(z, target, db)
                db.commit()
            finally:
                db.close()
        meta.update(
            version=1,
            sha256=digest,
            compiled=datetime.now(UTC).isoformat(),
            publisher="Île-de-France Mobilités",
            source=SOURCE,
            catalog=CATALOG,
            license="Mobility Licence",
            timezone="Europe/Paris",
        )
        (target / "manifest.json").write_text(json.dumps(meta, ensure_ascii=False, indent=2))
        target.rename(dest)
    return meta


def _compile(z, out, db):
    # IDFM publishes explicit stop calls. Do not silently flatten a future frequency feed.
    if next(rows(z, "frequencies"), None):
        raise ValueError("Frequency templates require expansion before import")
    db.executescript("""
    PRAGMA journal_mode=OFF;
    PRAGMA synchronous=OFF;
    CREATE TABLE stops(i INTEGER PRIMARY KEY,id TEXT UNIQUE,name TEXT,lat REAL,lon REAL,
                       type INTEGER,parent TEXT,platform TEXT,wheelchair INTEGER);
    CREATE TABLE routes(i INTEGER PRIMARY KEY,id TEXT UNIQUE,name TEXT,description TEXT,mode TEXT,
                        agency TEXT,color TEXT);
    CREATE TABLE transfers(src INTEGER,dst INTEGER,kind INTEGER,seconds INTEGER);
    CREATE INDEX transfers_from ON transfers(src);
    CREATE TABLE pathways(src INTEGER,dst INTEGER,mode INTEGER,bidirectional INTEGER,seconds INTEGER);
    CREATE TABLE trips(i INTEGER PRIMARY KEY,id TEXT UNIQUE,headsign TEXT,shape TEXT,block TEXT);
    CREATE TABLE windows(trip INTEGER,stop INTEGER,seq INTEGER,start TEXT,end TEXT,pickup TEXT,dropoff TEXT);
    CREATE INDEX windows_stop ON windows(stop);
    CREATE TABLE shapes(id TEXT PRIMARY KEY,points TEXT);
    """)
    agencies = {r["agency_id"]: r["agency_name"] for r in rows(z, "agency")}
    stops, routes, trips = {}, {}, {}
    counts = collections.Counter()
    for r in rows(z, "stops"):
        i = len(stops)
        stops[r["stop_id"]] = i
        kind = int(r.get("location_type") or 0)
        counts[{0: "platforms", 1: "stations", 2: "entrances"}.get(kind, "other_nodes")] += 1
        db.execute(
            "INSERT INTO stops VALUES (?,?,?,?,?,?,?,?,?)",
            (
                i,
                r["stop_id"],
                r["stop_name"],
                float(r["stop_lat"]),
                float(r["stop_lon"]),
                kind,
                r.get("parent_station"),
                r.get("platform_code"),
                int(r.get("wheelchair_boarding") or 0),
            ),
        )
    modes = collections.Counter()
    for r in rows(z, "routes"):
        i = len(routes)
        routes[r["route_id"]] = i
        m = mode(r)
        modes[m] += 1
        db.execute(
            "INSERT INTO routes VALUES (?,?,?,?,?,?,?)",
            (
                i,
                r["route_id"],
                r["route_short_name"],
                r["route_long_name"],
                m,
                agencies[r["agency_id"]],
                r["route_color"],
            ),
        )
    for r in rows(z, "transfers"):
        if any(r.get(k) for k in ("from_trip_id", "to_trip_id", "from_route_id", "to_route_id")):
            raise ValueError("Route-specific transfer rule outside IDFM profile")
        kind = int(r.get("transfer_type") or 0)
        if kind not in (0, 1, 2, 3):
            raise ValueError("Unsupported transfer type")
        db.execute(
            "INSERT INTO transfers VALUES (?,?,?,?)",
            (
                stops[r["from_stop_id"]],
                stops[r["to_stop_id"]],
                kind,
                int(r.get("min_transfer_time") or 0),
            ),
        )
        counts["transfers"] += 1
    for r in rows(z, "pathways"):
        db.execute(
            "INSERT INTO pathways VALUES (?,?,?,?,?)",
            (
                stops[r["from_stop_id"]],
                stops[r["to_stop_id"]],
                int(r["pathway_mode"]),
                int(r["is_bidirectional"]),
                int(r["traversal_time"]) if r.get("traversal_time") else None,
            ),
        )
        counts["pathways"] += 1
    service_days = calendars(z)
    service = {key: i for i, key in enumerate(service_days)}
    (out / "calendar.json").write_text(
        json.dumps({k: sorted(d.isoformat() for d in v) for k, v in service_days.items()})
    )
    days = set().union(*service_days.values())
    schedule = []
    for r in rows(z, "trips"):
        i = len(trips)
        trips[r["trip_id"]] = i
        schedule.append(
            (routes[r["route_id"]], service[r["service_id"]], int(r.get("direction_id") or 0))
        )
        db.execute(
            "INSERT INTO trips VALUES (?,?,?,?,?)",
            (i, r["trip_id"], r.get("trip_headsign"), r.get("shape_id"), r.get("block_id")),
        )
    np.save(out / "trips.npy", np.array(schedule, dtype=TRIP))
    del schedule
    _calls(z, out, trips, stops, counts, db)
    del trips
    _shapes(z, db, counts)
    return dict(
        start=min(days).isoformat(),
        end=max(days).isoformat(),
        days=len(days),
        routes=len(routes),
        by_mode=modes,
        stops=len(stops),
        **counts,
    )


def _calls(z, out, trips, stops, counts, db):
    # Bounded chunks avoid materialising millions of CSV rows as Python objects.
    scratch = out / "scratch.bin"
    cache = {}

    def sec(t):
        if t not in cache:
            cache[t] = seconds(t)
        return cache[t]

    with (
        scratch.open("wb") as sink,
        io.TextIOWrapper(z.open("stop_times.txt"), encoding="utf-8-sig", newline="") as stream,
    ):
        reader = csv.reader(stream)
        header = next(reader)
        tid, seq, sid, arr, dep, pu, do = [
            header.index(column)
            for column in (
                "trip_id",
                "stop_sequence",
                "stop_id",
                "arrival_time",
                "departure_time",
                "pickup_type",
                "drop_off_type",
            )
        ]
        chunk = []
        for r in reader:
            if not r[arr] or not r[dep]:
                # Demand-responsive service is available within a window, not a scheduled departure.
                v = dict(zip(header, r))
                db.execute(
                    "INSERT INTO windows VALUES (?,?,?,?,?,?,?)",
                    (
                        trips[r[tid]],
                        stops[r[sid]],
                        int(r[seq]),
                        v.get("start_pickup_drop_off_window"),
                        v.get("end_pickup_drop_off_window"),
                        r[pu],
                        r[do],
                    ),
                )
                counts["window_calls"] += 1
                continue
            chunk.append(
                (
                    trips[r[tid]],
                    int(r[seq]),
                    stops[r[sid]],
                    sec(r[arr]),
                    sec(r[dep]),
                    int(r[pu] or 0),
                    int(r[do] or 0),
                )
            )
            if len(chunk) == 100000:
                np.array(chunk, dtype=CALL).tofile(sink)
                chunk.clear()
        np.array(chunk, dtype=CALL).tofile(sink)
    calls = np.fromfile(scratch, dtype=CALL)
    scratch.unlink()
    if not len(calls):
        raise ValueError("No scheduled calls")
    a, b = calls[:-1], calls[1:]
    if np.any(a["trip"] > b["trip"]) or np.any((a["trip"] == b["trip"]) & (a["seq"] >= b["seq"])):
        calls = calls[np.lexsort((calls["seq"], calls["trip"]))]
    a, b = calls[:-1], calls[1:]
    same = a["trip"] == b["trip"]
    if np.any(same & (a["seq"] == b["seq"])):
        raise ValueError("Duplicate stop sequence")
    invalid = np.union1d(
        calls["trip"][calls["arr"] > calls["dep"]], a["trip"][same & (a["dep"] > b["arr"])]
    )
    counts["invalid_trips"] = len(invalid)
    if len(invalid):
        np.save(out / "invalid.npy", invalid)
    counts.update(
        trips=len(trips),
        calls=len(calls),
        after_midnight=int((calls["dep"] >= 86400).sum()),
        latest_departure=int(calls["dep"].max()),
        restricted_calls=int(((calls["pickup"] > 1) | (calls["dropoff"] > 1)).sum()),
    )
    np.save(out / "calls.npy", calls)
    np.save(out / "offsets.npy", np.searchsorted(calls["trip"], np.arange(len(trips) + 1)))
    # Indices into the trip-sorted array, shared read-only across agent processes.
    np.save(out / "departures.npy", np.argsort(calls["dep"], kind="stable").astype("i4"))
    np.save(out / "platforms.npy", np.argsort(calls["stop"], kind="stable").astype("i4"))


def _shapes(z, db, counts):
    points = collections.defaultdict(list)
    for r in rows(z, "shapes"):
        points[r["shape_id"]].append(
            (int(r["shape_pt_sequence"]), float(r["shape_pt_lat"]), float(r["shape_pt_lon"]))
        )
    counts["shapes"] = len(points)
    for name, values in points.items():
        db.execute(
            "INSERT INTO shapes VALUES (?,?)",
            (name, json.dumps([(lat, lon) for _, lat, lon in sorted(values)], separators=(",", ":"))),
        )
