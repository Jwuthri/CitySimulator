"""Corridor simulation with enough likely riders to measure a change.

The full-day study drew 640 trips per corridor at random. Half of its corridors
then held fewer than seven expected riders. Here trips with both ends near the
route are drawn first, and three distinct itineraries compete instead of two.
"""

import numpy as np
from scipy.spatial import cKDTree
from scipy.special import expit

from ..full_day import behavior
from ..full_day.paths import disruptions, features
from ..gtfs import TransitNetwork
from ..gtfs.assignment import access_links, scan
from ..gtfs.census import project
from ..shifts import supply
from . import registry

RADIUS = 800
LIMITS = (1500, 700)  # both ends near the route, then one end
FAR = 600  # metres between the ends of a trip worth riding


def sample(cases, p, extra=None):
    """Trip ids and expansion weights. Same trips on both timetables.

    extra maps a month to routes that the bus and rail timetable cache leaves out.
    """
    trees = [cKDTree(p[k]) for k in ("origin", "dest")]
    length = np.linalg.norm(p["origin"] - p["dest"], axis=1)
    nets = {}
    for m in {m for r in cases for m in r["pairs"][0]}:
        registry.fetch(m)
        nets[m] = {**supply.network(m)["routes"], **(extra or {}).get(m, {})}
    out = []
    for r in cases:
        stops = np.vstack(
            [np.asarray(nets[m][r["key"]]["calls"])[:, :2] for m in r["pairs"][0]]
        )
        ends = [
            np.unique(np.concatenate(t.query_ball_point(stops, RADIUS))).astype(int) for t in trees
        ]
        both = np.intersect1d(*ends)
        both = both[length[both] > FAR]
        one = np.setdiff1d(np.union1d(*ends), both)
        one = one[length[one] > FAR]
        rng = np.random.default_rng(int(r["group"][1:]))
        ids, weights = [], []
        for pool, limit in zip((both, one), LIMITS):
            n = min(len(pool), limit)
            if n:
                ids.append(rng.choice(pool, n, replace=False))
                weights.append(np.full(n, len(pool) / n))
        out.append((np.concatenate(ids), np.concatenate(weights)) if ids else ([], []))
    return out


def route(month, p, ids, keys, workers=10):
    """Best itinerary, one without its main line, one without that one's main line."""
    registry.fetch(month)
    feed = supply.network(month)
    path = supply.COMMON / "design" if month == "202406" else supply.ROOT / month
    with TransitNetwork(path) as n:
        graph = n.interval(n._date(feed["date"]), 0, 93601).copy()
        disruptions(graph, n, feed["date"])
        points = np.vstack([p["origin"][ids], p["dest"][ids]]) / project([[1.0, 1.0]])
        access = access_links(n, points, RADIUS)
        i = np.arange(len(ids))
        requests = np.column_stack([i, i, i, i + len(ids), p["time"][ids]]).astype("i4")
        target = np.array([n.route_key.get(k, -2) for k in keys])
        found = []
        avoid = None
        for _ in range(3):
            x, avoid = features(
                graph, requests, scan(graph, requests, access, 120, workers, avoid), target
            )
            found.append(x)
        return np.stack(found, axis=1).astype("f4")


def unique(x):
    """Drop a later itinerary that repeats an earlier one, so copies earn no extra share."""
    x = x.copy()
    for j in range(1, x.shape[1]):
        for k in range(j):
            same = (np.abs(x[:, j, :4] - x[:, k, :4]).max(axis=1) < 0.01) & (x[:, k, 4] > 0)
            x[same, j, 4] = 0
    return x


def riders(p, ids, weights, x, beta):
    """Expected boardings of the studied line."""
    d, share = behavior.features(p, ids, x)
    return float(weights @ (expit(d @ beta) * (share * x[:, :, 5]).sum(axis=1)))


def run(cases, p, beta, extra=None):
    """Riders before and after with one, two and three itineraries, first year pair."""
    drawn = sample(cases, p, extra)
    totals = np.zeros((3, len(cases), 2))
    for month in sorted({m for r in cases for m in r["pairs"][0]}):
        use = [i for i, r in enumerate(cases) if month in r["pairs"][0] and len(drawn[i][0])]
        ids = np.concatenate([drawn[i][0] for i in use])
        keys = [cases[i]["key"] for i in use for _ in drawn[i][0]]
        x = route(month, p, ids, keys)
        at = 0
        for i in use:
            block, w = drawn[i]
            chunk = x[at : at + len(block)]
            at += len(block)
            for k in range(3):
                totals[k, i, cases[i]["pairs"][0].index(month)] = riders(
                    p, block, w, unique(chunk[:, : k + 1]), beta
                )
    return totals
