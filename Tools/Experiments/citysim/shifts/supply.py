"""Use the active calendar, every variant and departures by time of day."""

import json
from collections import Counter

import numpy as np
from scipy.spatial import cKDTree

from ..gtfs import TransitNetwork, compile_feed
from ..gtfs.census import digest, project
from ..line11 import BUSES
from ..line11 import ROOT as COMMON
from ..line11.forecast import load
from ..line11.inputs import fetch
from ..years import RAW
from ..years import REFERENCE as EARLIER
from ..years.network import change
from . import HERE, ROOT

FEEDS = json.loads((HERE / "feeds.json").read_bytes())
TUESDAY = {
    "202306": 13,
    "202309": 19,
    "202401": 16,
    "202403": 19,
    "202406": 18,
    "202409": 17,
    "202501": 21,
    "202503": 18,
    "202506": 17,
    "202509": 16,
    "202601": 20,
    "202603": 17,
    "202606": 16,
}


def network(month):
    archive = (
        COMMON / "raw/design.zip" if month == "202406" else ROOT / (month + ".zip")
    )
    path = COMMON / "design" if month == "202406" else ROOT / month
    sha = fetch(archive, FEEDS[month])
    if not path.exists():
        compile_feed(archive, path)
    cache = ROOT / (month + ".json")
    source = digest(HERE / "supply.py")
    date = f"{month[:4]}-{month[4:]}-{TUESDAY[month]}"
    if cache.exists():
        data = json.loads(cache.read_bytes())
        if data["source"] == source and data["sha"] == sha:
            return data
    with TransitNetwork(path) as n:
        if n.meta["sha256"] != sha:
            raise ValueError("Feed changed")
        g = n._graph(date)
        if not len(g):
            raise ValueError(date)
        xyz = project(n._positions).round().astype(int)
        g = g[np.lexsort((g[:, 7], g[:, 4], g[:, 5]))]
        routes = {}
        for block in np.split(g, np.flatnonzero(np.diff(g[:, 5])) + 1):
            r = n.routes[block[0, 5]]
            if r["mode"] not in ("bus", "tram", "metro", "rer", "train"):
                continue
            trips, first, count = np.unique(
                block[:, 4], return_index=True, return_counts=True
            )
            i = count.argsort()[int(0.8 * len(first))]
            pattern = block[first[i] : first[i] + count[i]]
            idx = np.r_[pattern[:, 2], pattern[-1, 3]]
            board = block[block[:, 6] & 1 == 0]
            if not len(board):
                continue
            stops, inv = np.unique(board[:, 2], return_inverse=True)
            hour = board[:, 0] // 3600 % 24
            band = np.where(
                (hour >= 7) & (hour < 10), 0, np.where((hour >= 16) & (hour < 20), 1, 2)
            )
            freq = np.zeros((len(stops), 3), int)
            np.add.at(freq, (inv, band), 1)
            routes[r["id"]] = {
                "line": r["name"],
                "operator": r["agency"],
                "mode": r["mode"],
                "runs": len(trips),
                "xy": xyz[idx].tolist(),
                "names": [n.stops[j]["name"] for j in idx],
                "calls": np.column_stack((xyz[stops], freq)).tolist(),
            }
    if len(routes) < 1200:
        raise ValueError("Incomplete schedule " + date)
    result = {"sha": sha, "date": date, "source": source, "routes": routes}
    cache.write_text(json.dumps(result, ensure_ascii=False))
    return result


def registry():
    rows = json.loads((RAW / "lines").read_bytes())
    groups = {"IDFM:" + r["id_line"]: r["id_groupoflines"] for r in rows}
    prior, _ = load(EARLIER)
    exclude = {r["group"] for r in prior["rows"]}
    return groups, exclude


def detection(a, b):
    if min(a["runs"], b["runs"]) < 16 or min(len(a["xy"]), len(b["xy"])) < 4:
        return None
    edge = change(a, b)
    if not edge:
        return None
    old = np.array(a["calls"])
    new = np.array(b["calls"])
    # Check whether the apparent terminal was already served by a branch.
    added = np.array(b["xy"])[edge]
    distance = cKDTree(old[:, :2]).query(added)[0]
    daily = np.array(
        [new[np.linalg.norm(new[:, :2] - x, axis=1) < 210, 2:].sum() for x in added]
    )
    return edge, bool(np.any((distance >= 350) & (daily >= 5)))


def candidates(panel):
    groups, exclude = registry()
    counts = Counter(groups.values())
    selected = {}
    for end in sorted(panel):
        start = str(int(end) - 100)
        if start not in panel:
            continue
        before = panel[start]["routes"]
        for key, b in sorted(panel[end]["routes"].items()):
            a = before.get(key)
            g = groups.get(key)
            if (
                not g
                or g in exclude
                or not a
                or b["mode"] != "bus"
                or a["mode"] != "bus"
            ):
                continue
            if a["operator"] == "RATP" and a["line"] in BUSES:
                continue
            match = detection(a, b)
            if not match:
                continue
            edge, verified = match
            # One comparison per ticket group. Prefer an actual expansion of
            # the set of boarding points, then the earliest qualifying month.
            if g in selected and (selected[g]["newArea"] or not verified):
                continue
            selected[g] = {
                "key": key,
                "group": g,
                "start": start,
                "end": end,
                "edge": edge,
                "newArea": verified,
                "shared": counts[g] != 1,
                "line": b["line"],
                "old": a["line"],
                "terminal": b["names"][edge[-1]],
            }
    return sorted(selected.values(), key=lambda x: (x["end"], x["group"]))
