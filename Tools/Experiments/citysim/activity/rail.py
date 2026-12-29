"""Route synthetic journeys through candidate rail gates on the GTFS network."""

from collections import defaultdict
from dataclasses import dataclass

import numpy as np
from scipy.sparse import csr_matrix
from scipy.sparse.csgraph import dijkstra
from scipy.spatial import cKDTree

from ..benchmark.network import assemble
from ..gtfs import TransitNetwork
from ..line11 import BEFORE
from . import PURPOSES, SHARED, TARGETS
from .population import origins


@dataclass
class Service:
    net: object
    minutes: np.ndarray
    hourly: np.ndarray


def service(n, g, feeders):
    net = assemble(n, g, feeders)
    # A node per line at each gate. Adjacent platforms transfer with a penalty.
    index = {key: i for i, key in enumerate(net.keys)}
    nodes = {}
    gates = defaultdict(list)

    def node(route, stop):
        r = n.routes[route]
        family = (
            "M"
            if r["mode"] == "metro"
            else "R"
            if r["mode"] == "rer" and r["name"] in ("A", "B")
            else "S"
        )
        gate = index[family + n.stops[stop]["parent"].split(":")[-1]]
        if (route, gate) not in nodes:
            gates[gate].append(len(nodes))
            nodes[route, gate] = len(nodes)
        return nodes[route, gate]

    pairs = np.vstack([g[:, [5, 2]], g[:, [5, 3]]])
    unique, inv = np.unique(pairs, axis=0, return_inverse=True)
    mapping = np.array([node(*p) for p in unique])
    a, b = np.split(mapping[inv.ravel()], 2)
    station = np.array([k[1] for k in nodes])
    board = g[:, 6] & 1 == 0
    hourly = np.zeros((len(index), 24))
    np.add.at(hourly, (station[a[board]], g[board, 0] // 3600 % 24), 1)
    times = defaultdict(list)
    for i, j, t in zip(a, b, g[:, 1] - g[:, 0]):
        if i != j:
            times[i, j].append(t)
    edges = {k: max(0.25, float(np.median(t)) / 60) for k, t in times.items()}
    wait = np.clip(
        900 / np.maximum(1, np.bincount(a[board], minlength=len(nodes))), 1, 25
    )
    coords = net.xy[station]
    for i, j in cKDTree(coords).query_pairs(250):
        if (i, j) not in edges and (j, i) not in edges:
            transfer = 3 + np.linalg.norm(coords[i] - coords[j]) / 72
            edges[i, j] = transfer + wait[j]
            edges[j, i] = transfer + wait[i]
    u, v = zip(*edges)
    paths = dijkstra(
        csr_matrix((list(edges.values()), (u, v)), shape=(len(nodes),) * 2)
    )
    best = np.stack([paths[gates[i]].min(0) for i in range(len(index))])
    times = np.column_stack([best[:, gates[i]].min(1) for i in range(len(index))])
    return Service(net, times, hourly)


def networks():
    with TransitNetwork(SHARED / "network") as n:
        g = n._graph(BEFORE)
        rail = np.array(
            [
                r["mode"] in ("metro", "rer", "train") and r["agency"] != "TER"
                for r in n.routes
            ]
        )
        road = np.array([r["mode"] in ("bus", "tram") for r in n.routes])
        feeders = np.bincount(
            g[(g[:, 6] & 1 == 0) & road[g[:, 5]], 2], minlength=len(n.stops)
        )
        g = g[rail[g[:, 5]]]
        extension = np.array(
            [r["mode"] == "metro" and r["name"] in ("4", "12") for r in n.routes]
        )
        stop = np.array(["M" + s["parent"].split(":")[-1] in TARGETS for s in n.stops])
        cut = extension[g[:, 5]] & (stop[g[:, 2]] | stop[g[:, 3]])
        before, after = service(n, g[~cut], feeders), service(n, g, feeders)
    if set(after.net.keys) - set(before.net.keys) != set(TARGETS) or set(
        before.net.keys
    ) & set(TARGETS):
        raise ValueError("Review station areas or extension cut")
    for k, (line, _) in TARGETS.items():
        if not after.net.service[line, k]:
            raise ValueError("Missing extension service")
    return before, after


def rail_prior(p):
    # Empirical mode propensity by distance, residential ring and purpose.
    weight = p["mass"][p["person"]]
    rail = p["mode"] == 4
    band = np.searchsorted([800, 2000, 5000, 10000, 20000], p["metres"])
    group = (p["region"][p["person"]] * len(PURPOSES) + p["purpose"]) * 6 + band
    share = np.bincount(group, weights=weight * rail) / np.maximum(
        1, np.bincount(group, weights=weight)
    )
    return 0.5 * (rail + share[group])


def access(distance, links):
    walk = distance * 1.22 / 74
    feeder = 8 + distance / 255 + 9 / np.sqrt(1 + links / 250)
    return np.minimum(walk, feeder)


def allocate(p, s):
    """Fractional rail entries per gate, destination purpose and clock hour."""
    tree = cKDTree(s.net.xy)
    origin = origins(p)
    prop = rail_prior(p)
    use = np.flatnonzero(prop > 0)
    entries = np.zeros((len(s.net.keys), len(PURPOSES), 24))
    for start in range(0, len(use), 40000):
        i = use[start : start + 40000]
        dx, a = tree.query(origin[i], k=4)
        dy, b = tree.query(p["destination"][i], k=4)
        first = access(dx, s.net.connectors[a])
        last = access(dy, s.net.connectors[b])
        hour = ((p["depart"][i, None] + first) // 60).astype(int) % 24
        runs = s.hourly[a, hour]
        wait = np.clip(60 / np.maximum(1, runs), 1, 25)
        path = s.minutes[a[:, :, None], b[:, None, :]]
        path[a[:, :, None] == b[:, None, :]] = np.inf
        cost = first + wait + np.min(path + last[:, None, :], axis=2)
        # Compare a feasible rail itinerary with the diary journey time.
        # A non-rail alternative stays in the denominator for every journey.
        budget = p["arrive"][i] - p["depart"][i]
        utility = np.exp(np.minimum(12, (budget[:, None] - cost) / 8))
        utility[(runs == 0) | (dx > 12000)] = 0
        odds = utility * (prop[i] / np.maximum(0.02, 1 - prop[i]))[:, None]
        shares = odds / (1 + odds.sum(1)[:, None])
        np.add.at(
            entries,
            (a, p["purpose"][i, None], hour),
            shares * p["mass"][p["person"][i], None],
        )
    return entries
