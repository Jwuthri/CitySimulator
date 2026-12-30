"""Supply changes around each route, from distinct trips only. No ticket counts."""

import json
from concurrent.futures import ProcessPoolExecutor
from functools import lru_cache

import numpy as np
from scipy.spatial import cKDTree

from ..shifts import market, supply
from ..years import REFERENCE as YEARS
from . import registry

NAMES = (
    "service",  # log ratio of distinct weekday runs
    "sparse",  # the same, where the old service ran less than every 30 minutes
    "peak",  # extra change in peak departures beyond the daily change
    "coverage",  # log change in residents and jobs within reach of a stop
    "rivalBus",  # log change in competing bus access along the corridor
    "rivalRail",  # log change in competing rail access along the corridor
)


@lru_cache(None)
def geography():
    data = json.loads((YEARS / "municipalities.json").read_bytes())
    return market.Experiment({int(k): v for k, v in data["stocks"].items()}).geo


@lru_cache(2)
def network(month):
    """Scale each route's departures so that duplicated trips count once."""
    runs = registry.service(month)
    routes = {}
    for key, r in supply.network(month)["routes"].items():
        calls = np.array(r["calls"], float)
        listed, distinct = runs[key][:2]
        calls[:, 2:] *= distinct / listed
        routes[key] = {**r, "calls": calls, "runs": distinct}
    return market.Network(routes)


def describe(case, left, right, mass):
    k = case["key"]
    a, b = left.calls[k], right.calls[k]
    geo = geography()
    points = np.vstack([a[:, :2], b[:, :2]])
    ids = np.unique(np.concatenate(geo.tree.query_ball_point(points, 650))).astype(int)
    if not len(ids):
        return None
    xy = geo.xy[ids]
    weight = mass[ids].sum(axis=1)

    def reach(calls):
        near = np.maximum(0, 1 - cKDTree(calls[:, :2]).query(xy)[0] / 650) ** 1.35
        return near, float(weight @ near)

    near_a, cover_a = reach(a)
    near_b, cover_b = reach(b)
    served = weight * np.maximum(near_a, near_b)

    def rival(net):
        _, bus, rail = net.market(k, xy)
        return [float(served @ (v @ market.BANDS)) / served.sum() for v in (bus, rail)]

    bus_a, rail_a = rival(left)
    bus_b, rail_b = rival(right)
    ratio = np.log(case["runs"][1] / case["runs"][0])

    def peak(calls):
        return (calls[:, 2:4].sum() + 1) / (calls[:, 2:].sum() + 2)

    return [
        ratio,
        ratio if case["runs"][0] < 60 else 0.0,
        float(np.log(peak(b) / peak(a))),
        float(np.log(cover_b / cover_a)) if min(cover_a, cover_b) > 0 else 0.0,
        float(np.log((bus_b + 0.3) / (bus_a + 0.3))),
        float(np.log((rail_b + 0.3) / (rail_a + 0.3))),
    ]


def _window(task):
    (start, end), rows = task
    registry.fetch(end)
    left, right = network(start), network(end)
    mass, _ = market.activity(geography(), start)
    return [describe(r, left, right, mass) for r in rows]


def build(rows):
    """Mean features over each row's year pairs, in input order."""
    jobs = {}
    for i, r in enumerate(rows):
        for pair in r["pairs"]:
            jobs.setdefault(tuple(pair), []).append(i)
    found = [[] for _ in rows]
    with ProcessPoolExecutor(6) as pool:
        tasks = [(pair, [rows[i] for i in ids]) for pair, ids in jobs.items()]
        for ids, values in zip(jobs.values(), pool.map(_window, tasks)):
            for i, x in zip(ids, values):
                if x is not None:
                    found[i].append(x)
    return [np.mean(x, axis=0).tolist() if x else None for x in found]
