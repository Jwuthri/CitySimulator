"""Build a regional rail routing graph, scheduled 11 runs and bus access paths."""

from collections import defaultdict
from types import SimpleNamespace

import numpy as np
from scipy.sparse import csr_matrix
from scipy.sparse.csgraph import dijkstra
from scipy.spatial import cKDTree
from scipy.spatial.distance import cdist

from ..gtfs import TransitNetwork
from ..gtfs.census import project
from ..gtfs.network import fold
from ..planning.timetable import run_blocks
from . import BEFORE, BUSES, DESIGN, GATES, NEW, ROOT
from .population import HUBS, population


def services(n, date, design=False):
    g = n._graph(date)
    rail = {}
    buses = {}
    for r in n.routes:
        name = r["name"]
        if r["mode"] == "bus" and r["agency"] == "RATP" and name in BUSES:
            buses[name] = r["i"]
        if r["mode"] in ("rer", "metro") and (not design or name == "11"):
            rail[name] = r["i"]

    def extract(lines):
        out = {}
        for name, i in lines.items():
            seg = g[g[:, 5] == i]
            if not len(seg):
                continue
            runs = []
            for b in run_blocks(seg, np.arange(len(seg))):
                run = seg[b]
                stops = np.r_[run[:, 2], run[-1, 3]]
                runs.append(
                    (
                        [n.stops[j]["name"] for j in stops],
                        n._positions[stops],
                        np.r_[run[:, 0], run[-1, 1]].astype(float) / 60,
                    )
                )
            out[name] = runs
        return out

    return extract(rail), extract(buses)


def rail_times(rail, names):
    # Each line has a separate platform node. Use median observed scheduled
    # link duration and add a walk and half a headway when changing lines.
    nodes = {}
    durations = defaultdict(list)
    coords = {}
    waits = {}
    for line, runs in rail.items():
        dep = defaultdict(list)
        for labels, points, t in runs:
            if not 390 <= t[0] < 630:
                continue
            keys = [nodes.setdefault((line, fold(x)), len(nodes)) for x in labels]
            for j, k in enumerate(keys):
                coords[k] = points[j]
                if j:
                    durations[keys[j - 1], k].append(t[j] - t[j - 1])
                    dep[keys[j - 1], k].append(t[j - 1])
        for (a, b), times in dep.items():
            if len(times) > 2:
                waits[a] = min(waits.get(a, 10), np.median(np.diff(sorted(times))) / 2)
    points = np.stack([coords[k] for k in range(len(nodes))])
    edges = {k: max(0.25, float(np.median(t))) for k, t in durations.items()}
    for a, b in cKDTree(project(points)).query_pairs(230):
        if (a, b) not in edges and (b, a) not in edges:
            walk = np.linalg.norm(project(points[a] - points[b])) / 70 + 3
            edges[a, b] = walk + waits.get(b, 3)
            edges[b, a] = walk + waits.get(a, 3)

    def match(name):
        ids = [
            i
            for (l, label), i in nodes.items()
            if label == fold(name) and (name not in NEW or l == "11")
        ]
        if not ids:
            raise ValueError("Station absent " + name)
        return ids

    a, b = zip(*edges)
    graph = csr_matrix((list(edges.values()), (b, a)), shape=(len(nodes),) * 2)
    paths = np.stack([dijkstra(graph, indices=match(h), min_only=True) for h in HUBS])
    costs = []
    xy = []
    for name in names:
        ids = match(name)
        xy.append(points[ids].mean(0))
        costs.append(np.min(paths[:, ids] + [waits.get(i, 3) for i in ids], axis=1))
    if not np.isfinite(costs).all():
        raise ValueError("Disconnected rail graph")
    return np.array(xy), np.array(costs)


def bus_paths(buses, xy, stations):
    # Direct feeder with the least generalized time at scheduled speed.
    best = np.full((len(xy), len(stations)), np.inf)
    route = np.full_like(best, -1, dtype=int)
    ride = np.zeros_like(best)
    supply = {}
    for i, name in enumerate(BUSES):
        runs = buses.get(name, [])
        peak = [r for r in runs if 420 <= r[2][0] < 540]
        if not peak:
            continue
        supply[name] = {
            "runs": len(runs),
            "peak": len(peak),
            "minutes": round(float(np.median([r[2][-1] - r[2][0] for r in peak])), 1),
        }
        # Group full and short turns separately in each direction.
        patterns = defaultdict(list)
        for labels, points, t in peak:
            patterns[tuple(labels)].append((points, t))
        for trips in patterns.values():
            if len(trips) < 2:
                continue
            points = project(trips[0][0])
            elapsed = np.median(np.stack([t - t[0] for _, t in trips]), axis=0)
            exits = cdist(points, project(stations))
            access = cdist(project(xy), points)
            wait = 60 / len(trips)
            for j, k in zip(*np.where(exits < 330)):
                if not j:
                    continue
                costs = (
                    access[:, :j] * 1.2 / 74
                    + elapsed[j]
                    - elapsed[:j]
                    + exits[j, k] * 1.2 / 74
                    + wait
                    + 2.5
                )
                costs[access[:, :j] > 520] = np.inf
                idx = np.argmin(costs, axis=1)
                value = costs[np.arange(len(idx)), idx]
                take = value < best[:, k]
                best[take, k] = value[take]
                route[take, k] = i
                ride[take, k] = elapsed[j] - elapsed[idx[take]]
    return best, route, ride, supply


def line11(runs, extension):
    length = 19 if extension else 13
    full = [r for r in runs if len(r[0]) == length and r[0][-1] == "Châtelet"]
    if not full:
        raise ValueError("No full Line 11 inbound service")
    labels = full[0][0]
    if extension and labels[:6] != NEW[::-1]:
        raise ValueError("Unexpected six-stop design")
    stamps = np.array(sorted((t for _, _, t in full), key=lambda x: x[0]))
    out = [t for names, _, t in runs if len(t) == length and names[0] == "Châtelet"]
    # Scheduled concurrency, both directions, four minutes to turn at each end.
    events = sorted(
        v for run in [t for _, _, t in runs] for v in [(run[0], 1), (run[-1] + 4, -1)]
    )
    peak = stamps[(stamps[:, 0] >= 420) & (stamps[:, 0] < 540)]
    summary = {
        "stops": length,
        "inbound": len(full),
        "outbound": len(out),
        "peak_runs": len(peak),
        "headway_seconds": round(7200 / len(peak)),
        "runtime": round(float(np.median(peak[:, -1] - peak[:, 0])), 1),
        "active_trains": int(np.max(np.cumsum([v for _, v in events]))),
    }
    return labels, stamps, summary, out


def shorten129(runs):
    # The pre-opening file omits RATP 129. Keep 2023 times on the surviving
    # Vassou–Montreuil section, using the published June 2024 route notice.
    result = []
    for names, points, times in runs:
        if "Vassou - Lénine" not in names:
            continue
        v = names.index("Vassou - Lénine")
        keep = (
            slice(None, v + 1) if names[0] == "Mairie de Montreuil" else slice(v, None)
        )
        if len(names[keep]) > 2:
            result.append((names[keep], points[keep], times[keep]))
    if not result:
        raise ValueError("Cannot reconstruct 129")
    return result


def supply():
    with TransitNetwork(ROOT / "network") as n:
        before, buses = services(n, BEFORE)
    with TransitNetwork(ROOT / "design") as n:
        new, changed = services(n, DESIGN, True)
    if "129" not in changed:
        changed["129"] = shorten129(buses["129"])
    for lines in (buses, changed):
        if not {"48", "76", "105", "129", "322"} <= lines.keys():
            raise ValueError("Missing feeder service")
    rail = {**before, "11": new["11"]}
    gates = list(GATES) + NEW
    points, times = rail_times(rail, gates)
    old_points, old_times = rail_times(before, list(GATES))
    xy, homes, pop, transit, cars = population()
    take = (
        (cdist(project(xy), project(points)).min(1) < 2700)
        & (pop > 0)
        & (xy[:, 1] > 2.375)
    )
    xy, homes, pop, transit, cars = [x[take] for x in (xy, homes, pop, transit, cars)]
    # Match each cell to a Paris destination mix and home-specific car odds.
    trips = transit.sum(1)
    shares = transit / np.maximum(trips[:, None], 1)
    shares[trips == 0] = transit.sum(0) / transit.sum()
    odds = np.clip(cars.sum(1) / np.maximum(trips, 1), 0.03, 1.8)
    groups = np.digitize(xy[:, 0], [48.85, 48.87, 48.89])
    demand = SimpleNamespace(
        xy=xy, home=homes, pop=pop, shares=shares, odds=odds, groups=groups
    )
    states = []
    for extended, lines in [(False, buses), (True, buses), (True, changed)]:
        loc = points if extended else old_points
        best, route, ride, service = bus_paths(lines, xy, loc)
        labels, stamps, stats, out = line11(
            (rail if extended else before)["11"], extended
        )
        states.append(
            SimpleNamespace(
                gates=gates[: len(loc)],
                points=loc,
                cost=times if extended else old_times,
                walk=cdist(project(xy), project(loc)) * 1.22 / 74,
                feeder=best,
                route=route,
                ride=ride,
                service=service,
                labels=labels,
                stamps=stamps,
                stats=stats,
                out=out,
            )
        )
    return demand, states
