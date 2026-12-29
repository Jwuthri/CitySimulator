"""T3b path choice. Keep the connecting network fixed across both timetables."""

import json
from dataclasses import dataclass

import numpy as np
from scipy.spatial import cKDTree

from ..activity.rail import access, service
from ..gtfs import TransitNetwork, compile_feed
from ..gtfs.census import project
from ..line11 import BEFORE, DESIGN, ROOT, SOURCES
from ..line11.inputs import fetch


@dataclass
class Tram:
    stops: list
    xy: np.ndarray
    ride: np.ndarray
    wait: np.ndarray
    trips: int


def line(n, g):
    (route,) = [r["i"] for r in n.routes if r["mode"] == "tram" and r["name"] == "T3b"]
    g = g[g[:, 5] == route]
    if np.any(g[:, 6]):
        raise ValueError("Check tram boarding restrictions")
    g = g[np.lexsort((g[:, 7], g[:, 4]))]
    runs = np.split(g, np.flatnonzero(np.diff(g[:, 4])) + 1)
    longest = max(runs, key=len)
    ids = [n.stops[i]["parent"] for i in np.r_[longest[:, 2], longest[-1, 3]]]
    coords = project(n._positions)
    platforms = np.unique(g[:, 2:4])
    xy = np.array(
        [
            coords[[s for s in platforms if n.stops[s]["parent"] == k]].mean(0)
            for k in ids
        ]
    )
    names = [n.stops[i]["name"] for i in np.r_[longest[:, 2], longest[-1, 3]]]
    index = {i: ids.index(n.stops[i]["parent"]) for i in platforms}
    size = len(ids)
    duration = np.full((len(runs), size, size), np.nan)
    freq = np.zeros((24, size, 2))
    for i, run in enumerate(runs):
        stops = np.array([index[j] for j in [*run[:, 2], run[-1, 3]]])
        x, y = np.triu_indices(len(stops), 1)
        duration[i, stops[x], stops[y]] = np.maximum(
            0.5, (run[y - 1, 1] - run[x, 0]) / 60
        )
        np.add.at(
            freq,
            (run[:, 0] // 3600 % 24, stops[:-1], (np.diff(stops) > 0).astype(int)),
            1,
        )
    k = np.arange(size)
    duration[:, k, k] = np.inf
    ride = np.nanmedian(duration, axis=0)
    if np.isnan(ride).any():
        raise ValueError("Disconnected tram")
    wait = np.where(freq > 0, 30 / freq.clip(1), np.inf)
    return Tram(names, xy, ride, wait, len(runs))


def supply():
    versions = {}
    lines = []
    for key, archive, date in [
        ("network", "paris-2023.zip", BEFORE),
        ("design", "design.zip", DESIGN),
    ]:
        raw = ROOT / "raw" / archive
        versions[archive] = fetch(raw, SOURCES[archive])
        if not (ROOT / key).exists():
            compile_feed(raw, ROOT / key)
        if (
            json.loads((ROOT / key / "manifest.json").read_bytes())["sha256"]
            != versions[archive]
        ):
            raise ValueError("Timetable mismatch")
        with TransitNetwork(ROOT / key) as n:
            g = n._graph(date)
            lines.append(line(n, g))
            if key == "network":
                types = np.array([r["mode"] for r in n.routes])
                rail = np.isin(types, ["metro", "rer", "train"]) & np.array(
                    [r["agency"] != "TER" for r in n.routes]
                )
                bus = (types == "bus")[g[:, 5]] & (g[:, 6] & 1 == 0)
                links = np.bincount(g[bus, 2], minlength=len(n.stops))
                trains = service(n, g[rail[g[:, 5]]], links)
    if [len(t.stops) for t in lines] != [26, 33] or cKDTree(lines[1].xy).query(
        lines[0].xy
    )[0].max() > 300:
        raise ValueError("Review T3b alignment")
    return lines, trains, versions


def transfer(t, s):
    metres = np.linalg.norm(t.xy[:, None] - s.net.xy, axis=2)
    # Transfer walks plus interchange friction. Rail times include intermediate changes.
    walk = np.where(metres <= 400, 3 + metres / 68, np.inf)
    inward = np.stack([(s.minutes + row).min(1) for row in walk], axis=1)
    outward = np.stack([(s.minutes + row[:, None]).min(0) for row in walk], axis=1)
    return inward, outward


def endpoint(x, t, s, tree, link, depart):
    distance = np.linalg.norm(x[:, None] - t.xy, axis=2)
    direct = np.where(distance <= 2200, access(distance, 250), np.inf)
    d, g = tree.query(x, k=3)
    a = access(d, s.net.connectors[g])
    freq = s.hourly[g, (depart[:, None] // 60) % 24]
    a += np.where((freq > 0) & (d <= 4500), np.clip(60 / freq.clip(1), 1, 20), np.inf)
    rail = (a[:, :, None] + link[g]).min(1)
    return direct, rail


def paths(x, y, depart, t, s):
    """At least one end walks or feeds directly. Board and alight at distinct stops."""
    inward, outward = transfer(t, s)
    tree = cKDTree(s.net.xy)
    result = np.full(len(x), np.inf)
    k = np.arange(len(t.xy))
    direction = (k[:, None] < k).astype(int)
    for i in range(0, len(x), 3000):
        ids = slice(i, i + 3000)
        d = depart[ids]
        a, ar = endpoint(x[ids], t, s, tree, inward, d)
        b, br = endpoint(y[ids], t, s, tree, outward, d)

        def route(first, last, d=d):
            hour = ((d[:, None] + np.where(np.isfinite(first), first, 0)) // 60).astype(
                int
            ) % 24
            wait = t.wait[hour[:, :, None], k[None, :, None], direction]
            return ((first[:, :, None] + wait + t.ride).min(1) + last).min(1)

        result[ids] = np.minimum(route(a, np.minimum(b, br)), route(ar, b))
    return result


def competing(x, y, depart, s):
    """Best competing scheduled rail itinerary, without taking T3b."""
    tree = cKDTree(s.net.xy)
    d, a = tree.query(x, k=3)
    e, b = tree.query(y, k=3)
    first = access(d, s.net.connectors[a])
    last = access(e, s.net.connectors[b])
    hour = ((depart[:, None] + first) // 60).astype(int) % 24
    runs = s.hourly[a, hour]
    first += np.where(
        (runs > 0) & (d <= 4500), np.clip(60 / runs.clip(1), 1, 20), np.inf
    )
    last[e > 4500] = np.inf
    path = s.minutes[a[:, :, None], b[:, None, :]]
    path[a[:, :, None] == b[:, None, :]] = np.inf
    return (first + (path + last[:, None, :]).min(2)).min(1)


def route(day, origin, lines, trains):
    destination = day["destination"]
    near = cKDTree(np.vstack([t.xy for t in lines]))
    ids = np.flatnonzero(
        (near.query(origin)[0] <= 2200) | (near.query(destination)[0] <= 2200)
    )
    times = np.stack(
        [
            paths(origin[ids], destination[ids], day["depart"][ids], t, trains)
            for t in lines
        ]
    )
    keep = np.isfinite(times).any(0)
    idx = ids[keep]
    alternative = competing(origin[idx], destination[idx], day["depart"][idx], trains)
    return idx, times[:, keep], alternative
