#!/usr/bin/env python3
"""Aggregate ONISR BAAC characteristics in memory. See docs/PARIS-ROAD-RISK.md."""
import csv
import hashlib
import io
import json
import math
from pathlib import Path
import urllib.request

OUTPUT = Path(__file__).resolve().parents[2] / "Assets/StreamingAssets/Regions/ParisRoadRisk.json"
SOURCES = {
    2024: ("https://static.data.gouv.fr/resources/bases-de-donnees-annuelles-des-accidents-corporels-de-la-circulation-routiere-annees-de-2005-a-2024/20251021-115900/caract-2024.csv",
           "45a69360aeb566f9065e079c5e9840fb1068e71cd4e6fcc34cb9fdcaff04b391"),
    2025: ("https://static.data.gouv.fr/resources/bases-de-donnees-annuelles-des-accidents-corporels-de-la-circulation-routiere-annees-de-2005-a-2025/20261030-141517/caract-2025.csv",
           "2e2451b411ba40d05ff1cd455b63619b54f7356b7e8b543af97a004b7f3dcdf7"),
}
RADIUS = 6378137 * math.cos(math.radians(48.859))


def mercator(lat):
    return math.asinh(math.tan(math.radians(lat)))


def cell(lat, lon):
    x = 4096 + RADIUS * math.radians(lon - 2.326)
    z = 4096 + RADIUS * (mercator(lat) - mercator(48.859))
    if 0 <= x < 8192 and 0 <= z < 8192:
        return int(z // 1024) * 8 + int(x // 1024)


def build():
    areas = {}
    hours = [0] * 24
    totals = []
    for year, (url, digest) in SOURCES.items():
        with urllib.request.urlopen(url, timeout=60) as response:
            data = response.read()
        if hashlib.sha256(data).hexdigest() != digest:
            raise ValueError(f"Review changed BAAC {year} source")
        ids = set()
        count = 0
        for row in csv.DictReader(io.StringIO(data.decode("utf-8-sig")), delimiter=";"):
            if row["dep"] != "75":
                continue
            if row["Num_Acc"] in ids or int(row["an"]) != year:
                raise ValueError("Duplicate or wrong year")
            ids.add(row["Num_Acc"])
            index = cell(*(float(row[k].replace(",", ".")) for k in ("lat", "long")))
            if index is None:
                continue
            count += 1
            hour = int(row["hrmn"].split(":")[0])
            area = areas.setdefault(index, dict(index=index, periods=[0]*4, wet=0, recent=0))
            area["periods"][hour // 6] += 1
            area["wet"] += row["atm"] in ("2", "3")
            if year == 2025:
                area["recent"] += 1
                hours[hour] += 1
        totals.append((len(ids), count))
    if totals[-1] != (3681, 2568):
        raise ValueError(totals)
    return dict(department24=totals[0][0], mapped24=totals[0][1],
                department25=totals[1][0], mapped25=totals[1][1],
                hours=hours, areas=[areas[i] for i in sorted(areas)])


def encode(data):
    return json.dumps(data, separators=(",", ":")) + "\n"


if __name__ == "__main__":
    OUTPUT.write_text(encode(build()), encoding="utf-8")
