"""Build a historical street maintenance profile. No individual records on disk."""
import argparse
import csv
import datetime as dt
import io
import json
import math
from pathlib import Path
import tempfile


ROOT = Path(__file__).resolve().parents[2]
OUTPUT = ROOT / "Assets/StreamingAssets/Regions/ParisUpkeep.json"
API = "https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/dans-ma-rue"
SOURCE = "Ville de Paris · Dans Ma Rue · ODbL 1.0"
GROUP = {
    "Propreté": 0,
    "Graffitis, tags, affiches et autocollants": 0,
    "Objets abandonnés": 1,
    "Mobiliers urbains": 2,
    "Voirie et espace public": 2,
}
RADIUS = 6378137 * math.cos(math.radians(48.859))


def north(lat):
    return RADIUS * math.asinh(math.tan(math.radians(lat)))


def cell(lat, lon):
    # Convert in the same projection as ParisGeo.World. The playable map
    # starts at -8 m and covers 512 tiles of 16 m each.
    if not (48 < lat < 50 and 1 < lon < 4):
        raise ValueError("Unexpected Dans Ma Rue coordinates")
    x = math.floor((4096 + RADIUS * math.radians(lon - 2.326)) / 512)
    y = math.floor((4096 + north(lat) - north(48.859)) / 512)
    return y * 16 + x if 0 <= x < 16 and 0 <= y < 16 else None


def bounds(quarter):
    year, q = map(int, quarter.split("-Q"))
    if q not in range(1, 5):
        raise ValueError("Use a calendar quarter such as 2026-Q3")
    first = dt.date(year, 3 * q - 2, 1)
    end = dt.date(year + int(q == 4), 3 * (q % 4) + 1, 1)
    return first, end


def aggregate(quarter, rows, counts):
    first, end = bounds(quarter)
    bins = [[0, 0, 0] for _ in range(256)]
    seen = dict.fromkeys(GROUP, 0)
    for row in rows:
        kind = row["type"]
        seen[kind] += 1
        point = row["geo_point_2d"]
        if not point:
            continue
        i = cell(*map(float, point.split(",")))
        if i is not None:
            bins[i][GROUP[kind]] += 1
    if seen != counts or not all(seen.values()):
        raise ValueError("Export differs from counts by category")
    # Keep only bins with at least twenty reports across the quarter.
    cells = [dict(index=i, cleaning=a, bulky=b, repairs=c)
             for i, (a, b, c) in enumerate(bins) if a + b + c >= 20]
    included = sum(c["cleaning"] + c["bulky"] + c["repairs"] for c in cells)
    return dict(version=1, source=SOURCE, edition=quarter, days=(end-first).days,
                records=sum(seen.values()), included=included, cells=cells)


def fetch(quarter):
    import requests
    first, end = bounds(quarter)
    session = requests.Session()
    session.headers["User-Agent"] = "Tidehaven Paris upkeep importer/1.0"

    def query(path, **params):
        r = session.get(API + path, timeout=(8, 120), params=params)
        r.raise_for_status()
        return r

    latest = query("/records", select="datedecl", order_by="datedecl desc", limit=1)
    if dt.date.fromisoformat(latest.json()["results"][0]["datedecl"]) < end:
        raise ValueError("Quarter is still inside reporting delay")
    where = (f"datedecl>=date'{first}' and datedecl<date'{end}' and type in (" +
             ",".join(f"'{key}'" for key in GROUP) + ")")
    total = query("/records", group_by="type", select="type,count(*) as n", where=where)
    expected = {row["type"]: row["n"] for row in total.json()["results"]}
    response = query("/exports/csv", select="geo_point_2d,type", where=where, delimiter=";")
    rows = csv.DictReader(io.StringIO(response.content.decode("utf-8-sig")), delimiter=";")
    doc = aggregate(quarter, rows, expected)
    if not (170 <= len(doc["cells"]) <= 256 and 20000 < doc["included"] < doc["records"]):
        raise ValueError("Unexpected coverage, check the geography and source categories")
    return doc


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--quarter", default="2026-Q3")
    parser.add_argument("--check", action="store_true", help="Compare without overwriting")
    args = parser.parse_args()
    data = fetch(args.quarter)
    raw = json.dumps(data, separators=(",", ":"), ensure_ascii=False) + "\n"
    if args.check:
        if OUTPUT.read_text(encoding="utf8") != raw:
            raise SystemExit("Download differs from packaged data")
    else:
        with tempfile.NamedTemporaryFile("w", encoding="utf8", dir=OUTPUT.parent, delete=False) as f:
            f.write(raw)
        Path(f.name).chmod(0o644)
        Path(f.name).replace(OUTPUT)
    print(data["edition"], data["included"], "of", data["records"], "reports in", len(data["cells"]), "cells")
