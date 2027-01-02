"""Measure which directed streets connect many destinations without using traffic readings."""

import heapq

import numpy as np
from numba import njit

from ...gtfs.census import digest
from ..routing import headings, offsets, roads
from ..traffic import read
from . import approaches, movements, od, street_data
from .fit import SEED

OUT = street_data.FOLDER.parent / "accessibility"


@njit(cache=True)
def load_paths(ptr, to, price, origins, metres, seed):
    """Sample shortest path trees. Accumulate destination mass in reverse settlement order."""
    np.random.seed(seed)
    size = len(metres)
    order = np.empty(size, np.int32)
    total = np.zeros((size, 3))
    for start in origins:
        parent = np.full(size, -1, np.int32)
        dist = np.full(size, np.inf)
        dist[start] = 0.0
        heap = [(0.0, int(start))]
        n = 0
        # Each tree represents one set of drivers' perceived costs.
        cost = price * (0.6 + 0.8 * np.random.random(len(price)))
        while heap:
            d, u = heapq.heappop(heap)
            if d > dist[u]:
                continue
            order[n] = u
            n += 1
            for j in range(ptr[u], ptr[u + 1]):
                v = int(to[j])
                value = d + cost[j]
                if value < dist[v]:
                    dist[v] = value
                    parent[v] = u
                    heapq.heappush(heap, (value, v))
        flow = np.zeros_like(total)
        for i in range(n - 1, 0, -1):
            e = order[i]
            w = min(150.0, metres[e])
            flow[e, 0] += w * np.exp(-dist[e] / 150)
            flow[e, 1] += w * np.exp(-dist[e] / 500)
            flow[e, 2] += w
            for k in range(3):
                total[e, k] += flow[e, k]
                flow[parent[e], k] += flow[e, k]
    return total


def calculate(draws=384):
    OUT.mkdir(exist_ok=True)
    r = roads()
    c = read(street_data.FOLDER / "context.npz")
    od.apply_links(r, read(od.FOLDER / "pool.npz").changes)
    # Keep service roads as terminals only in the original commuter simulation.
    # The auxiliary probes travel only on the local through network.
    allowed = np.setdiff1d(c.edges[r.kind[c.edges] < 13], np.union1d(c.blocked, c.zone))
    a, b = approaches.transitions(r, allowed)
    delta = movements.angles(headings(r), a, b)
    angle = np.abs(delta)
    turns_cost = np.select(
        [angle < np.pi / 5, angle > 5 * np.pi / 6, delta > 0], [0.0, 30.0, 5.0], default=13.0
    )
    supply = (r.lanes[b] - r.bus[b]) * c.factors[np.searchsorted(c.edges, b)]
    priority = np.array([1.0, 1.0, 1.0, 1.15, 1.35, 1.0, 1.0, 1.0, 1.15, 1.35, 1.7, 2.0, 2.5])[
        r.kind[b]
    ]
    costs = [
        r.metres[b] / 8 + turns_cost * 0.35,
        r.cost[b] + turns_cost,
        r.cost[b] * priority / np.sqrt(supply.clip(0.5, 3.0))
        + turns_cost
        + 4.0 * (r.label[a] != r.label[b]),
    ]
    length = r.metres[allowed].astype(float)
    prob = length.clip(1, 150)
    origins = np.random.default_rng(SEED).choice(len(length), draws, p=prob / prob.sum())
    p = offsets(np.searchsorted(allowed, a), len(allowed))
    to = np.searchsorted(allowed, b)
    out = np.zeros((len(r.src), 9))
    for j, cost in enumerate(costs):
        out[allowed, 3 * j : 3 * j + 3] = load_paths(p, to, cost.clip(0.1), origins, length, SEED)
        print("Scored route cost", j, flush=True)
    np.savez(
        OUT / "access.npz",
        edges=c.edges,
        features=out[c.edges],
        draws=draws,
        context=digest(street_data.FOLDER / "context.npz"),
    )


def street_features(r, edges):
    import json

    from .. import ROOT

    tags = json.loads((od.FOLDER / "tags.json").read_text())
    rows = []
    for e in edges:
        t = tags.get(str(r.way[e]), {})
        rows.append(
            [
                t.get("oneway") in ("yes", "1", "-1"),
                t.get("dual_carriageway") == "yes",
                "ref" in t,
                "grande_circulation" in t,
                "enforcement:operator" in t,
                "turn:lanes" in t,
                "zone:traffic" in t,
                "lane_markings" in t,
                "busway:right" in t,
                any(k.startswith("parking:") for k in t),
                any(k.startswith("cycleway") for k in t),
                "psv:lanes" in t,
                "junction" in t,
                "bridge" in t,
                "tunnel" in t,
            ]
        )
    bus = read(ROOT / "buses.npz")
    trips = np.bincount(bus.key[bus.key >= 0], minlength=len(bus.ptr) - 1)
    frequency = np.bincount(bus.path, np.repeat(trips, np.diff(bus.ptr)), minlength=len(r.src))
    return np.c_[rows, frequency[edges]]


def train():
    import gzip
    import json

    from ...gtfs.census import project
    from . import DATA, network_fit

    folder = street_data.FOLDER
    r = roads()
    pool = read(od.FOLDER / "pool.npz")
    od.apply_links(r, pool.changes)
    t = read(network_fit.WORK / "trace.npz")
    c = read(folder / "context.npz")
    z = read(folder / "trace.npz")
    ac = read(OUT / "access.npz")
    if str(ac.context) != digest(folder / "context.npz") or not np.array_equal(c.edges, ac.edges):
        raise ValueError("Recalculate accessibility for the current network")
    with gzip.open(DATA / "predictions.json.gz") as f:
        items = json.load(f)
    city, ii, _, target, _ = network_fit.samples(items, t.edges, False)
    edges = t.edges[city]
    reserved = np.isin(edges, [x["edge"] for x in items if x["reserved"]])
    y = target[city[ii]].reshape(-1, 5)
    if np.isfinite(y[reserved]).any():
        raise ValueError("Reserved counts in training")
    fit = np.flatnonzero(~reserved & np.isfinite(y).all(1))
    features, ring = approaches.features(r, t, city, items, c, z, pool)
    x = features[1]
    same, near = approaches.corridors(r, edges)
    kernel = movements.similarity(t, city, pool) + 0.45 * same + 0.15 * near
    street = street_features(r, edges)
    probe = ac.features[np.searchsorted(ac.edges, edges)]
    groups = np.unique(np.floor(project(r.pos[r.dst[edges]]) / 2000), axis=0, return_inverse=True)[
        1
    ].ravel()
    score = fit[~ring[fit]]
    names = ["street operations", "metadata", "route probes", "both"]
    variants = [
        (a, kernel) for a in [x, np.c_[x, street], np.c_[x, probe], np.c_[x, street, probe]]
    ]
    predictions, scores = approaches.fit_variants(variants, y, fit, groups, score)
    best = np.unravel_index(np.argmin(scores), np.shape(scores))
    result = np.array(predictions)[best]
    prior = read(folder / "prior.npz").prior.copy()
    local = prior[city[ii]].reshape(-1, 5)
    use = reserved & ~ring
    np.testing.assert_allclose(local[use], predictions[0][2, use], atol=1e-8, rtol=0)
    local[use] = result[use]
    prior[city[ii]] = local.ravel()
    np.savez(
        OUT / "prior.npz",
        prior=prior,
        edges=edges,
        ring=ring,
        reserved=reserved,
        scores=scores,
        best=best,
        names=names,
        trace=digest(folder / "trace.npz"),
        access=digest(OUT / "access.npz"),
    )
