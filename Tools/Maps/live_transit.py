"""Compile the IDFM timetable and route shapes for the Live Paris player.

Run from the project root with Python 3.10+, numpy and shapely 2.
The optional argument names an already downloaded IDFM GTFS zip.
"""
import collections
import csv
import datetime as dt
import functools
import gzip
import io
import itertools
import re
import shutil
import struct
import sys
import urllib.request
import zipfile
from pathlib import Path

import numpy as np
from shapely.geometry import LineString

ROOT = Path(__file__).resolve().parents[2]
CACHE = ROOT / "Build/inputs/ParisTransit"
OUT = ROOT / "Assets/StreamingAssets/Regions/ParisTransit.bin"
URL = "https://eu.ftp.opendatasoft.com/stif/GTFS/IDFM-gtfs.zip"
WEEK = "monday tuesday wednesday thursday friday saturday sunday".split()
TRANSILIEN = set("HJKLNPRUV")
TRAMS = {"T"+str(i) for i in range(1, 15) if i != 3} | {"T3a", "T3b"}


def mode_for(kind, code):
    # These indices are also read by ParisTransit.cs. Type 0 includes the
    # airport shuttles. The bus replacing T4 has the same name as the tram.
    if kind == "1":
        return 0
    if kind == "2":
        if code in set("ABCDE"):
            return 1
        if code in TRANSILIEN:
            return 4
    if kind == "3":
        return 2
    if kind == "0" and re.fullmatch(r"T[0-9]+[ab]?", code, re.I):
        return 3
    return None


def download():
    CACHE.mkdir(parents=True, exist_ok=True)
    temp = CACHE / "IDFM.part"
    with urllib.request.urlopen(URL, timeout=180) as source, temp.open("wb") as dest:
        shutil.copyfileobj(source, dest)
    with zipfile.ZipFile(temp) as z:
        if "shapes.txt" not in z.namelist() or z.testzip():
            raise ValueError("Incomplete IDFM timetable")
    return temp.replace(CACHE / "IDFM.zip")


def rows(z, table):
    with io.TextIOWrapper(z.open(table+".txt"), encoding="utf-8-sig", newline="") as stream:
        yield from csv.DictReader(stream)


def date(s):
    return dt.datetime.strptime(s, "%Y%m%d").date()


def calendar(z):
    base = list(rows(z, "calendar"))
    exceptions = list(rows(z, "calendar_dates"))
    first = min([date(r["start_date"]) for r in base]+[date(r["date"]) for r in exceptions])
    last = max([date(r["end_date"]) for r in base]+[date(r["date"]) for r in exceptions])
    days = [first + dt.timedelta(days=k) for k in range((last-first).days+1)]
    if not 8 <= len(days) <= 64:
        raise ValueError(f"Unexpected calendar {first} to {last}")
    masks = collections.defaultdict(int)
    for r in base:
        a, b = date(r["start_date"]), date(r["end_date"])
        masks[r["service_id"]] |= sum(1 << j for j, d in enumerate(days)
                                     if a <= d <= b and r[WEEK[d.weekday()]] == "1")
    for r in exceptions:
        bit = 1 << (date(r["date"])-first).days
        if r["exception_type"] == "1":
            masks[r["service_id"]] |= bit
        else:
            masks[r["service_id"]] &= ~bit
    return days, masks


def world(lonlat):
    # Same local scale and Mercator origin as ParisGeo.World.
    lon, lat = np.radians(np.array(lonlat, dtype=float)).T
    x, y = np.radians([2.326, 48.859])
    return 4088 + 6378137*np.cos(y)*np.column_stack(
        (lon-x, np.arcsinh(np.tan(lat))-np.arcsinh(np.tan(y))))


def project(path, stops):
    """Minimum total squared platform error in stop order, including loops.

    Consider every point's projection onto every segment. Prefix minima find
    the best non-reversing chain, so two visits to a terminus stay distinct.
    """
    v = np.diff(path, axis=0)
    sq = (v*v).sum(axis=1)
    along = np.r_[0., np.sqrt(sq).cumsum()]
    offsets = stops[:, None, :] - path[:-1]
    frac = np.clip((offsets*v).sum(axis=2)/sq, 0, 1)
    dist = along[:-1] + frac*np.sqrt(sq)
    cost = ((offsets-frac[:, :, None]*v)**2).sum(axis=2)
    best = cost[0].copy()
    prev = []
    indices = np.arange(len(v))
    for i in range(1, len(stops)):
        mins = np.minimum.accumulate(best)
        idx = np.maximum.accumulate(np.where(best == mins, indices, 0))
        valid = np.searchsorted(dist[i-1], dist[i]-0.1, side="right") - 1
        prev.append(idx[valid])
        best = cost[i] + np.where(valid < 0, np.inf, mins[valid])
    if not np.isfinite(best.min()):
        return None
    chain = [best.argmin()]
    for idx in reversed(prev):
        chain.append(idx[chain[-1]])
    pick = (np.arange(len(stops)), chain[::-1])
    if cost[pick].max() > 350**2:
        return None
    return dist[pick]


@functools.lru_cache(None)
def seconds(t):
    h, m, s = map(int, t.split(":"))
    return 3600*h + 60*m + s


def groups(z, table):
    with io.TextIOWrapper(z.open(table+".txt"), encoding="utf-8-sig", newline="") as f:
        reader = csv.reader(f)
        header = next(reader)
        for key, group in itertools.groupby(reader, lambda r: r[0]):
            yield key, header, group


def encode(s):
    b = s.encode("utf8")
    return struct.pack("<H", len(b)) + b


def compile_feed(z, target):
    days, masks = calendar(z)
    routes = {}
    for r in rows(z, "routes"):
        code = r["route_short_name"] or r["route_long_name"]
        kind = r["route_type"]
        mode = mode_for(kind, code)
        if mode is not None:
            routes[r["route_id"]] = (mode, code, int(r["route_color"] or "62B3CD", 16))
    stops = {s["stop_id"]: (s["stop_name"], s["stop_lon"], s["stop_lat"]) for s in rows(z, "stops")}
    trips = {}
    omitted = collections.Counter()
    for r in rows(z, "trips"):
        route = r["route_id"]
        if route in routes and masks[r["service_id"]]:
            if r["shape_id"]:
                trips[r["trip_id"]] = (route, r["shape_id"], masks[r["service_id"]])
            else:
                omitted["no shape"] += 1
    print("Reading", len(trips), "trips", flush=True)
    patterns = collections.defaultdict(list)
    for key, header, group in groups(z, "stop_times"):
        if key not in trips:
            continue
        route, shape, mask = trips.pop(key)
        row = sorted(group, key=lambda r: int(r[header.index("stop_sequence")]))
        times = [(seconds(r[1]), seconds(r[2])) for r in row if r[1] and r[2]]
        if len(times) < 2 or len(times) != len(row):
            omitted["missing times"] += 1
            continue
        zero, end = times[0][1], times[-1][0]
        if not 0 < end-zero <= 65535 or any(a > d or d > b for (a,d),(b,_) in zip(times,times[1:])):
            omitted["invalid times"] += 1
            continue
        calls = tuple(r[header.index("stop_id")] for r in row)
        ticks = [t-zero for pair in times[1:-1] for t in pair]
        data = struct.pack("<QIH"+"H"*len(ticks), mask, zero, end-zero, *ticks)
        patterns[route, shape, calls].append(data)
    if trips:
        raise ValueError(f"Missing stop_times for {len(trips)} journeys")
    needed = {k[1] for k in patterns}
    print(len(patterns), "patterns,", len(needed), "shapes", flush=True)
    shapes = {}
    for key, header, group in groups(z, "shapes"):
        if key not in needed:
            continue
        row = sorted(group, key=lambda r: int(r[3]))
        if len(row) < 2:
            continue
        raw = world([(r[2], r[1]) for r in row])
        pts = np.array(LineString(raw).simplify(.85, preserve_topology=False).coords).round(1)
        pts = pts[np.r_[True, (np.diff(pts,axis=0)!=0).any(axis=1)]]
        if len(pts) >= 2:
            shapes[key] = pts
    lines = {}
    blobs = []
    usage = collections.Counter()
    service = np.zeros((len(days), 5), dtype=int)
    for (route, shape, calls), records in patterns.items():
        pts = shapes.get(shape)
        platforms = world([stops[i][1:] for i in calls])
        pos = project(pts, platforms) if pts is not None else None
        mode, name, colour = routes[route]
        if pos is None:
            omitted["unmatched "+str(mode)] += len(records)
            continue
        line = lines.setdefault(route, len(lines))
        usage[mode] += len(records)
        for bits, n in collections.Counter(struct.unpack_from("<Q", r)[0] for r in records).items():
            for i in range(len(days)):
                if bits & (1 << i):
                    service[i,mode] += n
        data = bytearray(struct.pack("<HHH", line, len(pts), len(calls)))
        data.extend(pts.astype("<f4").tobytes())
        for code, metres in zip(calls,pos):
            data.extend(encode(stops[code][0]) + struct.pack("<f",metres))
        data.extend(struct.pack("<i",len(records)))
        blobs.append(data+b"".join(records))
    coverage = np.flatnonzero((service > [1000, 500, 10000, 500, 100]).all(axis=1))
    print("Daily trips by mode:", *zip(days,service.tolist()), sep="\n")
    print("Patterns", len(blobs), "trips", usage, "omitted", omitted)
    modes = collections.Counter(routes[key][0] for key in lines)
    if modes[0] < 16 or modes[1] != 5 or modes[2] < 300 or len(coverage) < 8:
        raise ValueError("Incomplete network")
    for kind, expected in ((3, TRAMS), (4, TRANSILIEN)):
        missing = expected - {routes[k][1] for k in lines if routes[k][0] == kind}
        if missing:
            raise ValueError(f"Missing scheduled lines: {sorted(missing)}")
    print("Lines", modes, "calendar", days[coverage[0]], days[coverage[-1]])
    with target.open("wb") as raw, gzip.GzipFile(filename="", fileobj=raw, mode="wb", compresslevel=5, mtime=0) as f:
        f.write(struct.pack("<4siBBH", b"LPT1", int(days[0].strftime("%Y%m%d")), coverage[0], coverage[-1], len(lines)))
        for route in lines:
            mode,name,colour = routes[route]
            f.write(struct.pack("<Bi",mode,colour)+encode(name))
        f.write(struct.pack("<ii",len(blobs),sum(usage.values())))
        for blob in blobs:
            f.write(blob)


if __name__ == "__main__":
    path = Path(sys.argv[1]) if len(sys.argv)>1 else download()
    CACHE.mkdir(parents=True,exist_ok=True)
    temp = CACHE / "transit.part"
    with zipfile.ZipFile(path) as archive:
        compile_feed(archive,temp)
    temp.replace(OUT)
    print(OUT, OUT.stat().st_size)
