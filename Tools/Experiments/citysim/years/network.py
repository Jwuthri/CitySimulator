"""Detect new route ends using scheduled boardable stops, without ticket data."""

import json
from collections import Counter

import numpy as np
from scipy.spatial import cKDTree

from ..gtfs import TransitNetwork, compile_feed
from ..gtfs.census import project
from ..line11 import BUSES
from ..line11 import ROOT as SHARED
from . import RAW, ROOT


def routes(y):
    path = SHARED / "network" if y == 2023 else ROOT / str(y)
    file = SHARED / "raw/paris-2023.zip" if y == 2023 else RAW / f"annual{y}.zip"
    if not path.exists():
        compile_feed(file, path)
    meta = json.loads((path / "manifest.json").read_bytes())
    with TransitNetwork(path) as n:
        g = n._graph(f"{y}-11-" + {2022: "22", 2023: "21", 2024: "19", 2025: "18"}[y])
        counts = Counter()
        routes = {}
        xyz = project(n._positions)
        for r in n.routes:
            if r["mode"] in ("tram", "bus"):
                counts[r["name"]] += 1
        order = g[np.lexsort((g[:, 7], g[:, 4], g[:, 5]))]
        for block in np.split(order, np.flatnonzero(np.diff(order[:, 5])) + 1):
            r = n.routes[block[0, 5]]
            name = r["name"]
            if r["mode"] not in ("tram", "bus"):
                continue
            trips, idx, length = np.unique(
                block[:, 4], return_index=True, return_counts=True
            )
            if len(trips) < 16:
                continue
            # Representative full pattern, excluding exceptional long variants.
            k = length.argsort()[int(len(length) * 0.80)]
            row = block[idx[k] : idx[k] + length[k]]
            stations = np.r_[row[:, 2], row[-1, 3]]
            if len(stations) < 4:
                continue
            routes[r["id"]] = {
                "line": name,
                "operator": r["agency"],
                "unique": counts[name] == 1,
                "mode": r["mode"],
                "runs": len(trips),
                "xy": xyz[stations].round().astype(int).tolist(),
                "names": [n.stops[j]["name"] for j in stations],
            }
    return {"sha": meta["sha256"], "routes": routes}


def change(a, b):
    x, y = (np.array(r["xy"]) for r in (a, b))
    old = cKDTree(x)
    distance = old.query(y)[0]
    retained = (cKDTree(y).query(x)[0] < 210).mean()
    close = np.flatnonzero(distance < 210)
    if retained < 0.78 or not len(close):
        return None
    # Count only contiguous additions beyond an old terminal.
    left, right = int(close[0]), int(close[-1])
    if distance[0] < 450 and distance[-1] < 450:
        return None
    edge = list(range(left)) + list(range(right + 1, len(y)))
    if not edge or len(edge) > len(x) or len(y) < len(x) + 1:
        return None
    if max(np.linalg.norm(np.diff(y, axis=0), axis=1)) > 3500:
        return None
    return edge


def scan(panel):
    seen = set()
    for year in sorted(panel)[1:]:
        prior = panel[year - 1]["routes"]
        for key, b in sorted(panel[year]["routes"].items()):
            a = prior.get(key)
            if not a or a["mode"] != "bus" or b["mode"] != "bus" or key in seen:
                continue
            if a["operator"] == "RATP" and a["line"] in BUSES:
                continue
            extra = change(a, b)
            if extra:
                seen.add(key)
                yield year, key, a, b, extra
