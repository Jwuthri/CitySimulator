import numpy as np
from scipy.spatial import cKDTree

from ..gtfs import TransitNetwork
from ..gtfs.assignment import access_links, scan
from ..gtfs.census import project
from ..shifts import supply
from .selection import EVENTS


def sample(rows, p):
    trees = [cKDTree(p[k]) for k in ["origin", "dest"]]
    sets = {}
    feeds = {m: supply.network(m)["routes"] for m in supply.FEEDS}
    for r in rows:
        xy = np.vstack(
            [
                np.asarray(feeds[m][r["key"]]["calls"])[:, :2]
                for m in [r["start"], r["end"]]
            ]
        )
        ids = np.unique(
            np.concatenate(
                [v for tree in trees for v in tree.query_ball_point(xy, 800)]
            )
        ).astype(int)
        rng = np.random.default_rng(int(r["group"][1:]))
        night = (p["time"][ids] < 18000) | (p["time"][ids] >= 79200)
        chunks = []
        weights = []
        for pool, limit in [(ids[night], 128), (ids[~night], 512)]:
            size = min(len(pool), limit)
            if size:
                chunks.append(rng.choice(pool, size, replace=False))
                weights.extend([len(pool) / size] * size)
        sets[r["group"]] = np.concatenate(chunks), np.array(weights) * 512 / len(ids)
    return sets


def disruptions(graph, n, date):
    affected = 0
    for start, end, name, lines, url in EVENTS["closures"]:
        if not start <= date <= end:
            continue
        stations = np.array([s["name"] == name for s in n.stops])
        routes = np.array(
            [r["mode"] == "metro" and r["name"] in lines for r in n.routes]
        )
        mask = routes[graph[:, 5]]
        for col, flag in [(2, 1), (3, 2)]:
            block = mask & stations[graph[:, col]]
            affected += int(np.sum(block & (graph[:, 6] & flag == 0)))
            graph[block, 6] |= flag
    return affected


def features(graph, requests, paths, target):
    offsets, legs, arrivals = paths
    out = np.zeros((len(requests), 7))
    avoid = np.full(len(out), -1, "i4")
    for i in np.flatnonzero(arrivals >= 0):
        at = requests[i, 4]
        longest = -1
        a, b = offsets[i : i + 2]
        for start, end, access in legs[a:b]:
            dep, line = graph[start, 0], graph[start, 5]
            arr = graph[end, 1]
            out[i, 0] += access
            out[i, 1] += dep - at - access
            out[i, 2] += arr - dep
            if arr - dep > longest:
                avoid[i] = line
                longest = arr - dep
            if line == target[i]:
                out[i, 5] = 1
            at = arr
        out[i, 0] += arrivals[i] - at
        out[i, 3] = b - a - 1
        out[i, 4] = 1
        out[i, 6] = arrivals[i] - requests[i, 4]
        if out[i, 5]:
            avoid[i] = target[i]
    out[:, [0, 1, 2, 6]] /= 60
    return out, avoid


def route(month, p, ids, keys):
    feed = supply.network(month)
    day = feed["date"]
    path = supply.COMMON / "design" if month == "202406" else supply.ROOT / month
    with TransitNetwork(path) as n:
        if n.meta["sha256"] != feed["sha"]:
            raise ValueError(month)
        graph = n.interval(n._date(day), 0, 93601).copy()
        affected = disruptions(graph, n, day)
        points = np.vstack([p["origin"][ids], p["dest"][ids]]) / project([[1.0, 1.0]])
        access = access_links(n, points, 800)
        idx = np.arange(len(ids))
        requests = np.column_stack(
            [idx, idx, idx, idx + len(ids), p["time"][ids]]
        ).astype("i4")
        target = np.array([n.route_key.get(k, -2) for k in keys])
        first, avoid = features(
            graph, requests, scan(graph, requests, access, 120, 6), target
        )
        second, _ = features(
            graph, requests, scan(graph, requests, access, 120, 6, avoid), target
        )
        return np.stack([first, second], axis=1), affected
