"""Parking destinations and route choice for the withheld-link morning experiment."""

import json
from urllib.request import urlopen

import numpy as np
from scipy.spatial import cKDTree

from ...gtfs.census import digest
from ..queues import assign
from ..routing import Router, turns
from ..traffic import read
from . import operations, street_data
from .fit import SEED
from .network_fit import OUTPUT

OUT = OUTPUT / "mobility"
GARAGES = street_data.PARIS + "stationnement-en-ouvrage/exports/json"


def garage_data(offline):
    OUT.mkdir(exist_ok=True)
    path = OUT / "garages.json"
    if not path.exists():
        if offline:
            raise FileNotFoundError(path)
        with urlopen(GARAGES, timeout=90) as f:
            raw = f.read()
        if not json.loads(raw):
            raise ValueError("No garages")
        path.write_bytes(raw)
    sites = {
        x["id"]: x
        for x in json.loads(path.read_text())
        if x.get("nb_places") and x.get("xlong") and x.get("ylat")
    }
    point = np.array([[x["ylat"], x["xlong"]] for x in sites.values()])
    return point, np.array([x["nb_places"] for x in sites.values()])


def park(work, entrance, capacity, rng):
    # A short walk is more attractive. Sample without exceeding one full
    # turnover of the municipal sites. Each representative stands for a group of cars.
    free = capacity.copy()
    dist, indices = cKDTree(entrance).query(work, k=min(6, len(entrance)))
    result = np.full(len(work), -1, dtype=int)
    for i in rng.permutation(len(work)):
        ix = np.atleast_1d(indices[i])
        gap = np.atleast_1d(dist[i])
        weight = np.where((gap <= 650) & (free[ix] > 0), free[ix] * np.exp(-gap / 210), 0.0)
        if weight.sum():
            j = rng.choice(ix, p=weight / weight.sum())
            result[i] = j
            free[j] -= 1
    return result


def validate(r, c, path, ptr):
    # Validate every movement, including the join between successive ways.
    if np.any(np.diff(ptr) <= 0):
        raise ValueError("Empty path")
    a = np.delete(path[:-1], ptr[1:-1] - 1).astype(np.int64)
    b = np.delete(path[1:], ptr[1:-1] - 1)
    forbid, invalid = turns(r)
    m = len(r.src)
    banned = np.repeat(np.arange(m), np.diff(forbid)) * m + invalid
    if (
        np.any(r.dst[a] != r.src[b])
        or np.any(r.src[a] == r.dst[b])
        or np.isin(a * m + b, banned).any()
        or np.any(r.lanes[path] <= r.bus[path])
    ):
        raise ValueError("Illegal movement")
    blocked = np.zeros(m, bool)
    zone = blocked.copy()
    blocked[c.blocked] = True
    zone[c.zone] = True
    if operations.affected(
        path, ptr, np.arange(len(ptr) - 1), r.src, r.dst, blocked, zone, c.inside
    ).any():
        raise ValueError("Access violation")
    return len(a)


def generate(offline=False, wide=False):
    garages, capacity = garage_data(offline)
    r, d, cfg, _, _, _, ids, times, _ = operations.model()
    c = read(street_data.FOLDER / "context.npz")
    weight = cfg["paths"]["weight"]
    rng = np.random.default_rng(SEED)
    # Simulate a previous morning on the regional network for navigation.
    # Use the same congestion field on all roads, including unmonitored ones.
    _, _, area = assign(r, d, ids, times, weight, capacity=cfg["params"]["capacity"])
    delay = area[:, 4:14].mean(1).clip(0, 100)
    del area
    r.bus[c.blocked] = r.lanes[c.blocked]
    router = Router(r, workers=2, movements=True)
    node, gap = router.snap(garages)
    ok = gap <= 100
    garage = node[ok]
    # Unweighted home-work sample from the original INSEE paths, before
    # any link-specific assignment. Retain original departure times.
    trips = d.row[: len(d.depart)]
    valid = np.flatnonzero(np.diff(d.ptr)[trips] > 0)
    rows = trips[valid]
    origin = r.src[d.path[d.ptr[rows]]]
    work = r.dst[d.path[d.ptr[rows + 1] - 1]]
    xy = c.xy[work]
    choices = park(xy, c.xy[garage], capacity[ok] // weight, rng)
    parked = choices >= 0
    work[parked] = garage[choices[parked]]
    pairs = np.column_stack([origin, work])
    urban = cKDTree(c.xy[garage]).query(c.xy[pairs])[0].min(1) < 2500
    take = np.flatnonzero(urban & ~parked)
    if wide:
        print("Wider sample", len(take), flush=True)
    selected = np.r_[
        np.flatnonzero(parked),
        rng.choice(take, min(90000 if wide else 22000, len(take)), replace=False),
    ]
    selected = selected[origin[selected] != work[selected]]
    pairs = pairs[selected]
    inside = c.inside[pairs].any(1)
    # Drivers with navigation react more strongly to estimated delay.
    # Habitual drivers prefer higher-class streets.
    nav = rng.random(len(selected)) < 0.55
    parts = []
    for guided in (False, True):
        cost = r.cost + delay * (0.85 if guided else 0.25)
        if not guided:
            cost *= np.where(np.isin(r.kind, [3, 4, 8, 9, 10, 11, 12, 13]), 1.32, 1.0)
        cost[c.edges] /= np.minimum(1, c.factors)
        router.cost[:] = cost
        for local in (True, False):
            if not local:
                router.cost[c.zone] = 1e7
            group = np.flatnonzero((guided == nav) & (local == inside))
            if not len(group):
                continue
            result = router.route(pairs[group])
            keep = result["ok"][result["row"]]
            ix = group[keep]
            row = result["row"][keep]
            length = np.diff(result["ptr"])[row]
            ptr = np.r_[0, length.cumsum()]
            at = np.repeat(result["ptr"][row] - ptr[:-1], length) + np.arange(ptr[-1])
            parts.append((ix, length, result["path"][at]))
    use, length, path = map(np.concatenate, zip(*parts))
    ptr = np.r_[0, length.cumsum()]
    # The router permits reversing at a dead end. Exclude those alternatives.
    reverse = r.src[path[:-1]] == r.dst[path[1:]]
    reverse[ptr[1:-1] - 1] = False
    keep = ~np.logical_or.reduceat(np.r_[reverse, False], ptr[:-1])
    print("Dead end reversals excluded", int(sum(~keep)))
    use, path = use[keep], path[np.repeat(keep, length)]
    ptr = np.r_[0, length[keep].cumsum()]
    checks = validate(r, c, path, ptr)
    if not np.array_equal(np.c_[r.src[path[ptr[:-1]]], r.dst[path[ptr[1:] - 1]]], pairs[use]):
        raise ValueError("Lost journey endpoints")
    print(
        "Drivers",
        len(use),
        "park",
        parked[selected[use]].sum(),
        "navigation",
        nav[use].sum(),
        "turns",
        checks,
    )
    np.savez(
        OUT / ("wide_choices.npz" if wide else "choices.npz"),
        ptr=ptr,
        path=path,
        depart=d.depart[valid[selected[use]]],
        original=valid[selected[use]],
        parked=parked[selected[use]],
        guided=nav[use],
        proposed=len(selected),
        garages=ok.sum(),
        checks=checks,
        garage_hash=digest(OUT / "garages.json"),
        trace=digest(street_data.FOLDER / "trace.npz"),
    )
