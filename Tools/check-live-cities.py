"""Offline integrity checks for the installed data used by the Live city picker."""
import datetime as dt
import gzip
import json
import math
import struct
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1] / "Assets/StreamingAssets/Regions"


class Reader:
    def __init__(self, filename):
        self.data = gzip.decompress((ROOT / filename).read_bytes())
        self.offset = 0

    def read(self, fmt):
        values = struct.unpack_from("<" + fmt, self.data, self.offset)
        self.offset += struct.calcsize("<" + fmt)
        return values

    def text(self):
        length, = self.read("H")
        return self.read(f"{length}s")[0].decode()


def check_bikes(world):
    r = Reader(f"Bikes{world}.bin")
    magic, edges, docks = r.read("4sii")
    assert magic == b"VEL1" and edges > 0 and docks > 10
    for _ in range(edges):
        x, z, kind, _, _, _ = r.read("ffBBBB")
        assert 0 <= x <= 8176 and 0 <= z <= 8176 and kind in range(6)
    keys = set()
    routes = 0
    for i in range(docks):
        key, = r.read("q")
        assert key not in keys, f"{world} duplicate dock {key}"
        keys.add(key)
        r.text()
        x, z, ax, az, count = r.read("ffffB")
        assert math.hypot(ax - x, az - z) < 151
        for _ in range(count):
            destination, length, _, n = r.read("HHBH")
            assert destination != i and destination < docks and length > 0 and n
            assert all(index in range(edges) for index in r.read(f"{n}I"))
            routes += 1
    assert r.offset == len(r.data) and routes > 0
    return docks, routes


def check_timetable(world):
    r = Reader(f"World{world}.bin")
    magic, date, first, last, lines = r.read("4siBBH")
    assert magic == b"LPT1" and 0 <= first <= last < 64 and lines
    start = dt.datetime.strptime(str(date), "%Y%m%d").date()
    for _ in range(lines):
        mode, _ = r.read("Bi")
        assert mode in range(5) and r.text()
    paths, trips = r.read("ii")
    calendar = 0
    count = 0
    for _ in range(paths):
        line, n, calls = r.read("HHH")
        assert line < lines and min(n, calls) >= 2
        coords = r.read(f"{2*n}f")
        assert all(map(math.isfinite, coords))
        previous = -1
        for _ in range(calls):
            r.text()
            metres, = r.read("f")
            assert previous <= metres
            previous = metres
        runs, = r.read("i")
        count += runs
        for _ in range(runs):
            days, depart, duration, *times = r.read("QiH" + "HH" * (calls-2))
            assert days and depart >= 0 and duration > 0
            assert all(0 <= t <= duration for t in times)
            calendar |= days
    assert r.offset == len(r.data) and count == trips and calendar
    assert calendar.bit_length() <= last + 1
    return lines, trips, start + dt.timedelta(days=last)


def check_atlas(world):
    data=(ROOT/f"Live{world}.bin").read_bytes()
    assert data[:4]==b'ATL1'
    population=struct.unpack_from('<16384H',data,4)
    light=data[32772:49156]
    assert max(population)>1000 and max(light)-min(light)>100
    n,=struct.unpack_from('<I',data,49156)
    assert 1000<n<=300000 and len(data)==49160+n*6
    assert all(x<8192 and z<8192 and 30<=h<=280 for x,z,h in struct.iter_unpack('<HHH',data[49160:]))
    facades=(ROOT/f"Facades{world}.bin").read_bytes()
    assert facades[:4]==b'FAC1' and (len(facades)-4)%31==0 and len(facades)>3100
    for x,z,w,d,h,levels,shape,style,wall,roof in struct.iter_unpack('<fffffBBBII',facades[4:]):
        assert 3<=w<=400 and 3<=d<=400 and 0<=h<950 and 0<=shape<=3 and 0<=style<=11
        assert -450<x<8600 and -450<z<8600 and max(wall,roof)<=0xffffff
    print(world,n,"canopy candidates",len(facades)//31,"building records")


def check():
    for world in range(5,12):
        check_atlas(world)
    profiles = json.loads((ROOT / "ParisFootfall.json").read_bytes())
    assert profiles["holidays"] and profiles["vacation"] and len(profiles["stations"]) >= 240
    for s in profiles["stations"]:
        assert len(s["hours"]) == 120 and min(s["hours"]) >= 0 and max(s["hours"]) > 0
    print("Paris", profiles["edition"], len(profiles["stations"]), "station profiles")
    for world in range(6, 12):
        for zoom in [7, 9, 11]:
            assert (ROOT / f"Atlas{world}_{zoom}.png").read_bytes()[:8] == b"\x89PNG\r\n\x1a\n"
        points = json.loads((ROOT / f"Places{world}.json").read_bytes())["places"]
        assert len(points) > 1000 and all(p["kind"] in range(8) for p in points)
        if world in (7, 8):
            sites = json.loads((ROOT / f"Counts{world}.json").read_bytes())["sites"]
            assert len(sites) >= 10
            for s in sites:
                assert (len(s["hours"]) == 24 if world == 7 else s["daily"] >= 0)
        docks, routes = check_bikes(world)
        lines, trips, end = check_timetable(world)
        print(world, len(points), "places", docks, "stations", routes, "bike paths",
              lines, "lines", trips, "services through", end)


if __name__ == "__main__":
    check()
