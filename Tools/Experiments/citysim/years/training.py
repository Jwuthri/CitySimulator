"""Collect untreated series and pre-opening baselines. Outcomes have a separate reader."""

import numpy as np

from .design import gates, projects
from .tickets import read


def nearby(cases, stations):
    result = {}
    for start, end, g, a, b, edge, kind in cases:
        if start < 2023:
            continue
        points = np.array(b["xy"])[edge]
        distances = sorted(
            (np.linalg.norm(points - xy, axis=1).min(), k) for k, xy in stations.items()
        )
        d, k = distances[0]
        if d <= 650:
            result[g] = (k, round(float(d)))
    return result


def train(panel):
    cases, _groups = projects(panel)
    stations = gates()
    local = nearby(cases, stations)
    first = {g: start for start, _, g, *_ in cases}
    gate_year = {}
    for g, (k, _) in local.items():
        gate_year[k] = min(first[g], gate_year.get(k, 2025))
    surface, rail, hashes = {}, {}, {}
    for y in [2015, 2016, 2017, 2018, 2022, 2023, 2024]:
        surface[y], hashes[f"s{y}"] = read(y, lambda g, y=y: y <= first.get(g, 2025))
    for y in [2023, 2024]:
        rail[y], hashes[f"r{y}"] = read(
            y, lambda k, y=y: y <= gate_year.get(k, 2025), rail=True
        )
    return surface, rail, hashes
