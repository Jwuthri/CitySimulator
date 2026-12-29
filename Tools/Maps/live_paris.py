"""Compile the open Paris hourly counts into a small offline reference week.

Usage from the project root: python3 Tools/Maps/live_paris.py [YYYY-MM-DD]
Choose an ordinary Monday within the Paris Data rolling archive. Retain the
compressed originals in Build/inputs/ParisCounts to reproduce exactly the same file.
"""
import collections
import datetime as dt
import gzip
import json
from pathlib import Path
import struct
import sys
import urllib.parse
import urllib.request
from zoneinfo import ZoneInfo

ZONE = ZoneInfo("Europe/Paris")
ROOT = Path(__file__).resolve().parents[2]
CACHE = ROOT / "Build/inputs/ParisCounts"
OUT = ROOT / "Assets/StreamingAssets/Regions/ParisCounts.bin"
URL = "https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/comptages-routiers-permanents/exports/json"
STATES = ("Fluide", "Pré-saturé", "Saturé", "Bloqué")


def fetch(day):
    path = CACHE / (str(day) + ".json.gz")
    if not path.exists():
        start = dt.datetime.combine(day, dt.time(), ZONE)
        stop = start + dt.timedelta(days=1)
        query = urllib.parse.urlencode({
            "select": "iu_ac,libelle,t_1h,q,k,etat_trafic,etat_barre,geo_shape",
            "where": f"t_1h > date'{start.isoformat()}' and t_1h <= date'{stop.isoformat()}' and q is not null and k is not null"
        })
        with urllib.request.urlopen(URL + "?" + query, timeout=90) as src:
            raw = src.read()
        if raw.startswith(b"\x1f\x8b"):
            raw = gzip.decompress(raw)
        if len(json.loads(raw)) < 10000:
            raise ValueError(f"Incomplete archive for {day}")
        path.write_bytes(gzip.compress(raw, mtime=0))
    with gzip.open(path) as src:
        return json.load(src)


def build(monday):
    if monday.weekday():
        raise ValueError("Start the reference week on Monday")
    CACHE.mkdir(exist_ok=True, parents=True)
    locations = {}
    values = collections.defaultdict(lambda: [None] * 168)
    for offset in range(7):
        date = monday + dt.timedelta(days=offset)
        rows = fetch(date)
        print(date, len(rows), flush=True)
        for row in rows:
            arc = int(row["iu_ac"])
            geom = (row.get("geo_shape") or {}).get("geometry") or {}
            if geom.get("type") == "LineString" and len(geom["coordinates"]) >= 2:
                locations[arc] = row["libelle"].replace("_", " "), geom["coordinates"]
            end = dt.datetime.fromisoformat(row["t_1h"]).astimezone(ZONE)
            start = end - dt.timedelta(hours=1)
            if start.date() != date or end.minute or end.second:
                raise ValueError(f"Unexpected end stamp {end}")
            q, k = row["q"], row["k"]
            if (row["etat_barre"] != "Ouvert" or row["etat_trafic"] not in STATES
                    or not 0 <= q <= 15000 or not 0 <= k <= 100 or q == k == 0):
                continue
            values[arc][24 * offset + start.hour] = (round(q), round(k * 100), STATES.index(row["etat_trafic"]))
    keys = sorted(locations.keys() & values.keys())
    if min(sum(values[key][h] is not None for key in keys) for h in range(168)) < 500:
        raise ValueError("Missing hourly coverage")
    with OUT.with_suffix(".tmp").open("wb") as dest:
        dest.write(struct.pack("<4sII", b"LPC1", int(monday.strftime("%Y%m%d")), len(keys)))
        for key in keys:
            name, points = locations[key]
            raw = name.encode()
            dest.write(struct.pack("<IHH", key, len(raw), len(points)) + raw)
            for lon, lat in points:
                dest.write(struct.pack("<ii", round(lon * 1e7), round(lat * 1e7)))
            for record in values[key]:
                dest.write(struct.pack("<HHB", *(record or (0, 0, 255))))
    OUT.with_suffix(".tmp").replace(OUT)
    print(len(keys), "directed arcs,", OUT.stat().st_size, "bytes")


if __name__ == "__main__":
    build(dt.date.fromisoformat(sys.argv[1] if len(sys.argv) > 1 else "2026-12-07"))
