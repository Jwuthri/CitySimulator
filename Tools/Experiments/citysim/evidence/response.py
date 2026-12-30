"""How agents respond to service: itineraries for many lines, cached so behaviour can be refitted."""

import numpy as np
from numba import njit

from ..activity import population as pop
from ..activity import sources as src
from ..full_day import demand
from ..full_day.paths import disruptions
from ..gtfs import TransitNetwork
from ..gtfs.assignment import access_links, scan
from ..gtfs.census import project
from ..shifts import supply
from . import registry, simulate

COLUMNS = ("access", "first", "change", "ride", "legs", "found", "target", "headway")


def region(p):
    """Home region of each trip: Paris, inner ring, outer ring. Repeats the first draw of demand.generate."""
    _, _, zones, _, ages = zip(*src.read_grid())
    q, _ = pop.sample(np.array(zones), np.array(ages), np.random.default_rng(421), 30)
    if len(q["region"]) <= p["person"].max():
        raise ValueError("Population draw changed")
    return q["region"][p["person"]].astype(int)


@njit(cache=True)
def _describe(rows, freq, at, offsets, legs, arrivals, target):
    out = np.zeros((len(at), 8), np.float32)
    avoid = np.full(len(at), -1, np.int32)
    for i in range(len(at)):
        if arrivals[i] < 0:
            continue
        now, longest = at[i], -1
        for j in range(offsets[i], offsets[i + 1]):
            start, end, access = legs[j]
            dep, line, arr = rows[start, 0], rows[start, 5], rows[end, 1]
            out[i, 0] += access
            out[i, 1 if j == offsets[i] else 2] += dep - now - access
            out[i, 3] += arr - dep
            out[i, 7] = max(out[i, 7], freq[start])
            if arr - dep > longest:
                avoid[i], longest = line, arr - dep
            if line == target[i]:
                out[i, 6] = 1
            now = arr
        out[i, 0] += arrivals[i] - now
        out[i, 4] = offsets[i + 1] - offsets[i] - 1
        out[i, 5] = 1
        if out[i, 6]:
            avoid[i] = target[i]
    out[:, :4] /= 60
    return out, avoid


def headways(graph):
    """Minutes between departures of the same line at the same stop, over the surrounding hour."""
    key = graph[:, 5].astype("i8") << 32 | graph[:, 2].astype("i8")
    code = np.unique(key, return_inverse=True)[1].astype("i8") * 400000 + graph[:, 0]
    seen = np.unique(code)  # a trip published twice counts once
    count = np.searchsorted(seen, code + 1800) - np.searchsorted(seen, code - 1800)
    return (60 / np.maximum(count, 1)).astype("f4")


def route(month, p, ids, keys, workers=14):
    """Best itinerary and one without its main line, for each trip."""
    registry.fetch(month)
    feed = supply.network(month)
    path = supply.COMMON / "design" if month == "202406" else supply.ROOT / month
    with TransitNetwork(path) as n:
        graph = n.interval(n._date(feed["date"]), 0, 93601).copy()
        disruptions(graph, n, feed["date"])
        points = np.vstack([p["origin"][ids], p["dest"][ids]]) / project([[1.0, 1.0]])
        access = access_links(n, points, simulate.RADIUS)
        i = np.arange(len(ids))
        requests = np.column_stack([i, i, i, i + len(ids), p["time"][ids]]).astype("i4")
        target = np.array([n.route_key.get(k, -2) for k in keys])
        freq, found, avoid = headways(graph), [], None
        for _ in range(2):
            x, avoid = _describe(graph, freq, requests[:, 4], *scan(graph, requests, access, 120, workers, avoid), target)
            found.append(x)
        return np.stack(found, axis=1)


def draw(cases, p, limits):
    """Trips with both ends near the route first, as in simulate.sample, with its sizes replaced."""
    old, simulate.LIMITS = simulate.LIMITS, limits
    try:
        return simulate.sample(cases, p)
    finally:
        simulate.LIMITS = old
