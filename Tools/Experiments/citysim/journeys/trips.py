"""Paired schedule scans on a reproducible sample of INSEE workers."""

import csv
import json

import numpy as np
from scipy.spatial import cKDTree

from ..activity.sources import coordinates, read_grid
from ..gtfs import TransitNetwork
from ..gtfs.assignment import route
from ..gtfs.census import DATA, project
from ..shifts import supply


def population(size=700000, seed=451):
    rng = np.random.default_rng(seed)
    east, north, zones, people, _ = zip(*read_grid())
    points = coordinates(east, north, 3035)
    labels, index = np.unique(zones, return_inverse=True)
    mapping = dict(zip(labels, range(len(labels))))
    with (DATA / "flows.csv").open() as f:
        flows = np.array(
            [
                (mapping[h], mapping[w], float(n), float(t))
                for h, w, n, t in list(csv.reader(f))[1:]
                if h in mapping and w in mapping and float(n) > 0
            ]
        )
    prob = flows[:, 2] / flows[:, 2].sum()
    pairs = rng.choice(len(flows), size, p=prob)

    def sample(zone, weight):
        # Inverse CDF inside each municipality, including small communes.
        order = index.argsort()
        mass = np.cumsum(weight[order])
        bounds = np.r_[0, mass[np.cumsum(np.bincount(index)) - 1]]
        return points[
            order[
                np.searchsorted(
                    mass,
                    bounds[zone] + rng.random(size) * np.diff(bounds)[zone],
                    side="right",
                )
            ]
        ]

    residential = np.array(people) / np.bincount(index, people)[index].clip(1)
    home = sample(flows[pairs, 0].astype(int), residential)
    work = sample(
        flows[pairs, 1].astype(int), 0.5 * residential + 0.5 / np.bincount(index)[index]
    )
    hours = np.mean(
        list(json.loads((DATA / "hourly.json").read_bytes()).values()), axis=0
    )
    times = rng.choice(
        np.arange(5, 11), size, p=hours / hours.sum()
    ) * 3600 + rng.integers(0, 3600, size)
    return home, work, times, pairs, flows


def samples(rows, pop):
    home, work, _, _, _ = pop
    trees = [cKDTree(project(x)) for x in (home, work)]
    cache = {}
    sets = {}
    for r in rows:
        calls = []
        for m in [r["start"], r["end"]]:
            if m not in cache:
                cache[m] = supply.network(m)
            calls.extend(cache[m]["routes"][r["key"]]["calls"])
        ids = np.unique(
            np.concatenate(
                [
                    a
                    for t in trees
                    for a in t.query_ball_point(np.array(calls)[:, :2], 800)
                ]
            )
        ).astype(int)
        rng = np.random.default_rng(int(r["group"][1:]))
        sets[r["group"]] = rng.choice(ids, min(len(ids), 512), replace=False)
    return sets


def simulate(month, batches, pop):
    home, work, times, pairs, _flows = pop
    ids = np.concatenate([v for k, v in batches])
    count = len(ids)
    points = np.vstack([home[ids], work[ids]])
    idx = np.arange(count)
    requests = np.column_stack((pairs[ids], pairs[ids], idx, idx + count, times[ids]))
    path = supply.COMMON / "design" if month == "202406" else supply.ROOT / month
    source = supply.network(month)
    distance = np.linalg.norm(project(home[ids]) - project(work[ids]), axis=1)
    with TransitNetwork(path) as n:
        if n.meta["sha256"] != source["sha"]:
            raise ValueError(month)
        plans = route(
            n, source["date"], points, requests, radius=800, horizon=120, grace=0
        )
        out = []
        for i, key in enumerate(k for k, v in batches for _ in v):
            legs = plans.legs[plans.offsets[i] : plans.offsets[i + 1]]
            walk = wait = ride = used = 0
            at = int(times[ids[i]])
            for first, last, access in legs:
                departure, arrival = (
                    int(plans.graph[first, 0]),
                    int(plans.graph[last, 1]),
                )
                walk += int(access)
                wait += departure - at - int(access)
                ride += arrival - departure
                at = arrival
                used |= int(plans.graph[first, 5] == n.route_key.get(key, -1))
            if len(legs):
                walk += int(plans.arrivals[i]) - at
            out.append(
                [
                    distance[i] / 1000,
                    walk / 60,
                    wait / 60,
                    ride / 60,
                    max(len(legs) - 1, 0),
                    int(bool(len(legs))),
                    used,
                ]
            )
    return np.array(out)
