"""Aggregate INSEE motor commutes before sampling anonymous morning trips."""

import json
from collections import defaultdict

import numpy as np

from ..gtfs.census import DATA, MOBILITY, read_flows, systematic


def aggregate(folder=DATA):
    zones = json.loads((folder / "zones.json").read_text())
    cars = defaultdict(float)
    read_flows(folder / MOBILITY, zones, car_pairs=cars)
    return np.asarray([(int(i), int(j), v) for (i, j), v in sorted(cars.items()) if v > 0])


def sample(p, flows, seed=72, folder=DATA):
    zones = json.loads((folder / "zones.json").read_text())
    rng = np.random.default_rng(seed)
    unit = p.meta["weight"] / p.meta["demand"]["participation"]
    pairs = flows[systematic(flows[:, 2], unit, rng), :2].astype("i4")
    rng.shuffle(pairs)
    # Same area and anchor order as census.generate. The observed commuting
    # mode says nothing about departure, so bootstrap the regional AM profile.
    offset = np.zeros(100000, dtype="i4")
    count = offset.copy()
    size = 0
    for code, z in zones.items():
        offset[int(code)] = size
        length = max(1, len(z["stations"]))
        count[int(code)] = length
        size += length
    if size != len(p.points):
        raise ValueError("Census anchors changed. Rebuild passenger demand.")
    xy = offset[pairs] + rng.integers(0, count[pairs], dtype="i4")
    same = xy[:, 0] == xy[:, 1]
    zone = pairs[same, 1]
    xy[same, 1] = offset[zone] + (xy[same, 1] - offset[zone] + 1) % count[zone]
    return xy, rng.choice(p.requests[:, 4], size=len(xy))
