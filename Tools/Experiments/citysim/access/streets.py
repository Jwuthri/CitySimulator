"""Route station access on OSM streets, with separate driving and active travel."""

import json
from dataclasses import dataclass
from pathlib import Path

import numpy as np
from scipy.sparse import csr_matrix
from scipy.sparse.csgraph import dijkstra
from scipy.spatial import cKDTree

from ..gtfs.census import project
from ..streets import ROOT
from ..streets.importer import KINDS

PARKS = Path(__file__).with_name("parking.json")


@dataclass
class Catchment:
    nodes: cKDTree
    gates: np.ndarray
    active: np.ndarray
    drive: np.ndarray
    spaces: np.ndarray


def graph(x, y, length, n, mask):
    a, b, d = x[mask], y[mask], length[mask]
    order = np.lexsort([d, b, a])
    same = (np.diff(a[order]) == 0) & (np.diff(b[order]) == 0)
    i = order[np.r_[True, ~same]]
    return csr_matrix((d[i], (a[i], b[i])), shape=(n, n))


def build(net):
    with np.load(ROOT / "roads.npz") as data:
        points = project(data["pos"])
        a, b = data["src"], data["dst"]
        slow = ~np.isin(
            data["kind"],
            [
                i
                for i, k in enumerate(KINDS)
                if k.startswith(("trunk", "motorway", "bus"))
            ],
        )
        walk = graph(a, b, data["metres"], len(points), slow)
        drive = graph(a, b, data["metres"], len(points), data["lanes"] > data["bus"])
    nodes = np.unique(np.r_[a[slow], b[slow]])
    tree = cKDTree(points[nodes])
    gates = cKDTree(net.xy).query(tree.data, k=7)[1].astype("i4")
    active = np.full(gates.shape, np.inf, dtype="f4")
    car = active.copy()
    capacity = np.zeros(len(net.keys))
    for p in json.loads(PARKS.read_bytes())["sites"]:
        if p["date"] > "2016-10-31":
            continue
        choices = [i for i, k in enumerate(net.keys) if k[1:] == str(p["area"])]
        if choices:
            capacity[choices] += p["spaces"] / len(choices)
    loc, idx = tree.query(net.xy)
    order = np.argsort(gates, axis=None)
    bins = np.searchsorted(gates.ravel()[order], np.arange(len(net.keys) + 1))
    for i, node in enumerate(nodes[idx]):
        flat = order[bins[i] : bins[i + 1]]
        dest = nodes[flat // gates.shape[1]]
        active.flat[flat] = (
            dijkstra(walk, directed=False, indices=node, limit=5000)[dest] + loc[i]
        )
        if capacity[i] > 0:
            car.flat[flat] = dijkstra(drive.T, indices=node, limit=8000)[dest] + loc[i]
    return Catchment(tree, gates, active, car, capacity)


def paths(catchment, xy):
    d, node = catchment.nodes.query(xy)
    return (
        catchment.gates[node],
        catchment.active[node] + d[:, None],
        catchment.drive[node] + d[:, None],
    )
