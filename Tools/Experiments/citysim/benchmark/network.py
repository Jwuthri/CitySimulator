"""Regional gate choice for the benchmark using 2023 demand and scheduled service."""

from collections import Counter, defaultdict
from dataclasses import dataclass
from zipfile import ZipFile

import numpy as np
from scipy.sparse import csr_matrix
from scipy.sparse.csgraph import dijkstra
from scipy.spatial import cKDTree

from ..gtfs import TransitNetwork
from ..gtfs.census import project
from ..line11 import ROOT as OLD
from ..line11.inputs import rows, sample_days

CENTER = project([[48.855, 2.35]])[0]
DESTINATIONS = ["71264", "71370", "73626", "71517", "71311"]


def baseline():
    """Never route 2024/25 archives through this reader."""
    days = set(sample_days(2023))
    daily = defaultdict(Counter)
    with ZipFile(OLD / "raw/ferre-2023.zip") as z:
        it = rows(z, next(f for f in z.namelist() if "S2_NB" in f))
        header = next(it)
        if header[:6] != [
            "jour",
            "codestiftrns",
            "codestifres",
            "codestifarret",
            "libellearret",
            "idzdc",
        ]:
            raise ValueError("Check 2023 schema")
        for day, op, net, _, _, zone, _, value in it:
            if "/" in day:
                day = "-".join(reversed(day.split("/")))
            if day not in days or not zone.isdigit():
                continue
            family = {"800": "S", "810": "R", "100": "M"}.get(op)
            if not family or (op == "100" and net != "110"):
                continue
            if value.isdigit():
                count = int(value)
            elif "5" in value and ("<" in value or "moins" in value.lower()):
                count = 2.5
            else:
                raise ValueError(value)
            daily[family + zone][day] += count
    return {k: sum(v.values()) / len(days) for k, v in daily.items() if set(v) == days}


@dataclass
class Network:
    keys: list
    xy: np.ndarray
    departures: np.ndarray
    connectors: np.ndarray
    other: np.ndarray
    lines: np.ndarray
    minutes: np.ndarray
    distance: np.ndarray
    service: dict


def network(path, day):
    with TransitNetwork(path) as n:
        g = n._graph(day)
        types = np.array([s["mode"] for s in n.routes])
        rail = np.isin(types, ["metro", "rer", "train"]) & np.array(
            [r["agency"] != "TER" for r in n.routes]
        )
        road = np.isin(types, ["bus", "tram"])
        board = g[:, 6] & 1 == 0
        feeders = np.bincount(g[board & road[g[:, 5]], 2], minlength=len(n.stops))
        graph = g[rail[g[:, 5]]]
        del g
        return assemble(n, graph, feeders)


def assemble(n, g, feeders):
    # Group by operator and station area, with a separate routing node for each line.
    gates = defaultdict(list)
    nodes = {}
    line_service = Counter()

    def station(route, stop):
        r = n.routes[route]
        area = n.stops[stop]["parent"].split(":")[-1]
        if not area:
            raise ValueError("Missing rail station area")
        family = "M" if r["mode"] == "metro" else "S"
        if r["mode"] == "rer" and r["name"] in ("A", "B"):
            family = "R"
        key = family + area
        if (route, key) not in nodes:
            gates[key].append(len(nodes))
            nodes[route, key] = len(nodes)
        return nodes[route, key]

    pairs = np.vstack([g[:, [5, 2]], g[:, [5, 3]]])
    unique, index = np.unique(pairs, axis=0, return_inverse=True)
    mapping = np.array([station(*p) for p in unique])
    a, b = np.split(mapping[index.ravel()], 2)
    keys = sorted(gates)
    pos = defaultdict(list)
    for (route, stop), node in zip(unique, mapping):
        pos[node].append(n._positions[stop])
    points = project([np.mean(pos[i], axis=0) for i in range(len(nodes))])
    xy = np.array([points[gates[k]].mean(0) for k in keys])
    board = g[:, 6] & 1 == 0
    freq = np.bincount(a[board], minlength=len(nodes))
    for (route, k), i in nodes.items():
        line_service[n.routes[route]["name"], k] += int(freq[i])
    totals = np.array([freq[gates[k]].sum() for k in keys])
    # Approximate typical waiting time over the service span. Use both directions
    # for through stations and one direction for a terminus.
    spans = defaultdict(set)
    duration = defaultdict(list)
    for u, v, t in zip(a, b, g[:, 1] - g[:, 0]):
        if u != v:
            spans[u].add(v)
            duration[u, v].append(t)
    directions = np.array([min(2, max(1, len(spans[i]))) for i in range(len(nodes))])
    wait = np.clip(18 * 60 * directions / np.maximum(1, freq) / 2, 0.65, 30)
    cost = {k: max(0.25, float(np.median(t)) / 60) for k, t in duration.items()}
    for i, j in cKDTree(points).query_pairs(250):
        walk = np.linalg.norm(points[i] - points[j]) / 72 + 3
        if (i, j) not in cost and (j, i) not in cost:
            cost[i, j] = walk + wait[j]
            cost[j, i] = walk + wait[i]
    origin, dest = zip(*cost)
    reverse = csr_matrix(
        (list(cost.values()), (dest, origin)), shape=(len(nodes), len(nodes))
    )
    paths = []
    for zone in DESTINATIONS:
        dest = [i for k in keys if k[1:] == zone for i in gates[k]]
        if not dest:
            raise ValueError(f"Missing job hub {zone}")
        paths.append(dijkstra(reverse, indices=dest, min_only=True) + wait)
    minutes = np.stack([np.min(np.stack(paths)[:, gates[k]], axis=1) for k in keys])
    minutes = np.minimum(100, minutes)
    # Exposure to nearby feeder stops, including trams.
    stops = feeders > 0
    links = cKDTree(xy).query_ball_tree(cKDTree(project(n._positions[stops])), 350)
    runs = feeders[stops]
    connectors = np.array([runs[j].sum() for j in links])
    other = np.array(
        [
            totals[j].sum() - totals[i]
            for i, j in enumerate(cKDTree(xy).query_ball_tree(cKDTree(xy), 350))
        ]
    )
    lines = np.array([len(gates[k]) for k in keys])
    distance = np.linalg.norm(xy - CENTER, axis=1) / 1000
    return Network(
        keys, xy, totals, connectors, other, lines, minutes, distance, line_service
    )


def potential(net, cells, agent, pairs):
    # One unit of exposure can choose one gate, or an outside option. Feeder
    # usefulness changes with scheduled supply and the agent's transfer friction.
    i, j, metres = pairs
    walk = metres * 1.22 / 74 * agent["walk"]
    feeder = (
        6 + agent["transfer"] + metres / 255 + 9 / np.sqrt(1 + net.connectors[j] / 250)
    )
    access = np.minimum(walk, feeder)
    quality = net.minutes.mean(1)
    utility = -(access + 0.22 * (quality[j] - 25)) / agent["dispersion"]
    weight = np.exp(utility)
    outside = np.exp(-15 / agent["dispersion"])
    probability = weight / (
        outside + np.bincount(i, weights=weight, minlength=len(cells))[i]
    )
    return [
        np.bincount(j, weights=probability * cells[i, col], minlength=len(net.keys))
        for col in (2, 3)
    ]


def features(net, cells, agents):
    pairs = cKDTree(project(cells[:, :2])).sparse_distance_matrix(
        cKDTree(net.xy), 4200, output_type="coo_matrix"
    )
    rows = []
    for agent in agents:
        homes, jobs = potential(net, cells, agent, (pairs.row, pairs.col, pairs.data))
        metro = np.array([k[0] == "M" for k in net.keys])
        sncf = np.array([k[0] == "S" for k in net.keys])
        rows.append(
            np.column_stack(
                [
                    np.log(homes + 250),
                    np.log(jobs + 150),
                    # Beyond frequent service, schedule benefits already enter
                    # through path times. Avoid multiplying them by every extra call.
                    np.log(np.minimum(600, net.connectors) + 100),
                    np.log(np.minimum(200, net.departures) + 10),
                    np.log(net.other + 100),
                    np.log(net.lines),
                    net.minutes.mean(1) / 30,
                    metro,
                    sncf,
                ]
            )
        )
    return np.stack(rows)
