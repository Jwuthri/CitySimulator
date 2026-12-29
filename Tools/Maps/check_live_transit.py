"""Cross-check the tram and Transilien database against its source IDFM zip."""
import collections
import datetime as dt
import gzip
import itertools
import struct
import sys
import zipfile
from pathlib import Path

import numpy as np
from shapely.geometry import LineString

from live_transit import CACHE, OUT, TRAMS, TRANSILIEN, calendar, groups, rows, seconds, world


def unpack(path):
    payload = gzip.decompress(path.read_bytes())
    pos = 0

    def read(fmt):
        nonlocal pos
        result = struct.unpack_from("<" + fmt, payload, pos)
        pos += struct.calcsize("<" + fmt)
        return result

    def text():
        return read(str(read("H")[0]) + "s")[0].decode()

    magic, day, first, last, count = read("4siBBH")
    assert magic == b"LPT1"
    lines = [read("Bi") + (text(),) for _ in range(count)]
    assert {name for mode, _, name in lines if mode == 3} == TRAMS
    assert {name for mode, _, name in lines if mode == 4} == TRANSILIEN
    npatterns, ntrips = read("ii")
    journeys = collections.Counter()
    for _ in range(npatterns):
        line, points, n = read("HHH")
        mode, _, code = lines[line]
        shape = payload[pos:pos + 8 * points] if mode in (3, 4) else None
        pos += 8 * points
        stations = tuple((text(), read("f")[0]) for _ in range(n))
        count, = read("i")
        ntrips -= count
        if mode not in (3, 4):
            pos += count * (14 + 4 * (n - 2))
            continue
        assert points >= 2 and n >= 2
        assert all(a[1] < b[1] for a, b in itertools.pairwise(stations))
        names = tuple(a for a, _ in stations)
        for _ in range(count):
            mask, start, duration = read("QIH")
            times = (start, *(start + t for t in read(str((n-2)*2) + "H")), start + duration)
            assert all(a <= b for a, b in itertools.pairwise(times))
            journeys[mode, code, names, mask, times, shape] += 1
    assert ntrips == 0 and pos == len(payload)
    return day, journeys


def verify(feed):
    day, journeys = unpack(OUT)
    with zipfile.ZipFile(feed) as z:
        days, masks = calendar(z)
        assert days[0] == dt.datetime.strptime(str(day), "%Y%m%d").date()
        lines = {}
        for r in rows(z, "routes"):
            code = r["route_short_name"]
            if r["route_type"] == "0" and code in TRAMS:
                lines[r["route_id"]] = 3, code
            if r["route_type"] == "2" and code in TRANSILIEN:
                lines[r["route_id"]] = 4, code
        stops = {r["stop_id"]: r["stop_name"] for r in rows(z, "stops")}
        trips = {r["trip_id"]: (*lines[r["route_id"]], masks[r["service_id"]], r["shape_id"])
                 for r in rows(z, "trips") if r["route_id"] in lines and masks[r["service_id"]]}
        needed = {t[-1] for t in trips.values()}
        shapes = {}
        for key, header, group in groups(z, "shapes"):
            if key not in needed:
                continue
            ordered = sorted(group, key=lambda r: int(r[header.index("shape_pt_sequence")]))
            coords = world([(r[header.index("shape_pt_lon")], r[header.index("shape_pt_lat")]) for r in ordered])
            # Check the complete directed polyline assigned to each trip,
            # even when two branches have the same stop names and times.
            line = LineString(coords).simplify(.85, preserve_topology=False)
            xy = np.round(line.coords, 1)
            shapes[key] = xy[np.r_[True, np.any(xy[1:] != xy[:-1], axis=1)]].astype("<f4").tobytes()
        assert shapes.keys() == needed
        counts = collections.Counter()
        for key, header, group in groups(z, "stop_times"):
            if key not in trips:
                continue
            mode, code, mask, shape = trips.pop(key)
            calls = sorted(group, key=lambda r: int(r[header.index("stop_sequence")]))
            names = tuple(stops[r[header.index("stop_id")]] for r in calls)
            times = tuple(seconds(r[header.index(t)]) for r in calls
                          for t in ("arrival_time", "departure_time"))[1:-1]
            index = mode, code, names, mask, times, shapes[shape]
            assert journeys[index] > 0, (key, code, names[0], names[-1])
            journeys[index] -= 1
            counts[mode] += 1
        assert not trips and not any(journeys.values())
        print(f"Verified {counts[3]} tram and {counts[4]} Transilien trips, including "
              f"{len(shapes)} directed shapes, all calendar masks, ordered stops and scheduled times.")


if __name__ == "__main__":
    verify(Path(sys.argv[1]) if len(sys.argv) > 1 else CACHE / "IDFM.zip")
