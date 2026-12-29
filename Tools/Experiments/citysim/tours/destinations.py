"""Time-constrained choices at real sites, with repeat visits to stable anchors."""

import io
from zipfile import ZipFile

import numpy as np
from scipy.spatial import cKDTree

from ..activity import archive
from ..activity.population import groups, origins
from ..activity.sources import coordinates, facilities
from ..gtfs.census import project
from .travel import choose


def schools():
    rows = []
    with (
        ZipFile(archive("bpe.zip")) as z,
        io.TextIOWrapper(z.open("bpe21_ensemble_xy.csv"), encoding="latin1") as stream,
    ):
        head = next(stream).strip().split(";")
        code, x, y, region = [
            head.index(k) for k in ("TYPEQU", "LAMBERT_X", "LAMBERT_Y", "REG")
        ]
        for line in stream:
            r = line.split(";")
            if (
                r[region] != "11"
                or r[code][:2] not in ("C1", "C2", "C3", "C4", "C5", "C6")
                or r[code] in ("C101", "C102")
            ):
                continue
            try:
                rows.append((float(r[x]), float(r[y]), int(r[code][1]) <= 3))
            except ValueError:
                continue
    x, y, young = zip(*rows)
    xy = project(coordinates(x, y, 2154))
    return [cKDTree(xy[np.array(young) == value]) for value in (True, False)]


def candidates(p, seed):
    rng = np.random.default_rng(seed)
    sites, kinds, zones = facilities()
    trees = {k: cKDTree(sites[kinds == k]) for k in np.unique(kinds)}
    trees[6] = cKDTree(p["home"])
    trees[1] = cKDTree(sites)
    grade, college = schools()
    choices = np.repeat(p["destination"][:, None], 4, axis=1)
    home = p["home"]
    # The old workplace is a draw from the census commute matrix. Keep its
    # municipality, but include alternative sites near home and the diary radius.
    fixed = np.flatnonzero(p["fixed"])
    who, ix = np.unique(p["person"][fixed], return_index=True)
    work = fixed[ix]
    _, town = np.unique(zones, return_inverse=True)
    groups_by_town = {k: v for k, v in groups(town)}
    destination = town[trees[1].query(p["destination"][work])[1]]
    for k, ids in groups(destination):
        tree = cKDTree(sites[groups_by_town[k]])
        places = tree.data[
            tree.query(home[who[ids]], k=[1, min(tree.n, 8), min(tree.n, 32)])[1]
        ]
        choices[work[ids], 1:] = places
    before = origins(p)
    kind = p["purpose"].astype(int)
    kind[(kind == 7) & ~p["escort"]] = 10
    kind[(kind == 2) & (p["age"][p["person"]] > 0)] = 11
    trees.update({2: grade, 10: grade, 11: college})
    for k, ids in groups(kind):
        if k == 0:
            continue
        ids = ids[~p["fixed"][ids]]
        tree = trees[k]
        a = before[ids]
        phi = rng.uniform(0, 2 * np.pi, len(ids))
        target = (
            a
            + np.column_stack((np.cos(phi), np.sin(phi)))
            * p["metres"][ids, None]
            * 0.76
        )
        nearest = tree.query(a, k=5)[1]
        choices[ids, 1:3] = tree.data[nearest[:, [0, 4]]]
        choices[ids, 3] = tree.data[tree.query(target)[1]]
        if k in (2, 10, 11):
            choices[ids, 0] = tree.data[nearest[:, 2]]
    return choices


def place(p, options, travel, flexible=False):
    last = p["home"].copy()
    work = np.full_like(last, np.nan)
    school = np.full_like(last, np.nan)
    xy = p["destination"].copy()
    # Drop-off site is the child's school. Joint journeys are replayed below.
    joint = p["joint"]
    child = np.flatnonzero((p["age"] == 0) & (joint >= 0))
    child_leg = p["offsets"][child]
    adult_leg = p["offsets"][joint[child]]
    kinds = p["purpose"]
    for step, idx in groups(p["step"]):
        who = p["person"][idx]
        at_home = kinds[idx] == 0
        xy[idx[at_home]] = p["home"][who[at_home]]
        eligible = ~at_home
        if flexible:
            eligible &= np.isin(kinds[idx], [3, 4, 5, 6, 8, 9])
        else:
            for store, mask in ((work, p["fixed"][idx]), (school, kinds[idx] == 2)):
                repeat = mask & np.isfinite(store[who, 0])
                xy[idx[repeat]] = store[who[repeat]]
                eligible &= ~repeat
        ids = idx[eligible]
        for start in range(0, len(ids), 20000):
            i = ids[start : start + 20000]
            loc = options[i]
            # Both outbound feasibility and the next activity constrain a site.
            prev = last[p["person"][i]]
            next_stop = xy[i + 1]
            duration = p["arrive"][i] - p["depart"][i]
            cand = loc.reshape(-1, 2)
            car = p["slot"][i] >= 0
            time = travel.costs(prev.repeat(4, 0), cand, p["depart"][i].repeat(4))
            mode, actual = choose(time, p["mode"][i].repeat(4), car.repeat(4))
            actual = actual.reshape(-1, 4)
            # Penalize breaking a mode habit and overshooting a travel budget.
            cost = (
                actual
                + 12 * np.maximum(actual - duration[:, None], 0)
                + 8 * (mode.reshape(-1, 4) != p["mode"][i, None])
            )
            km = np.linalg.norm(loc - prev[:, None], axis=2)
            cost += (
                np.abs(np.log((km + 100) / (p["metres"][i, None] * 0.76 + 100))) * 10
            )
            onward = np.linalg.norm(loc - next_stop[:, None], axis=2)
            cost += (
                0.002 * onward
                + np.maximum(0, onward - 1.2 * p["metres"][i + 1, None]) * 0.004
            )
            if flexible:
                cost += 4 * (np.linalg.norm(loc - xy[i, None], axis=2) > 1)
            xy[i] = loc[np.arange(len(i)), cost.argmin(1)]
        if step == 0:
            xy[adult_leg] = xy[child_leg]
        if not flexible:
            for store, mask in ((work, p["fixed"][idx]), (school, kinds[idx] == 2)):
                store[who[mask]] = xy[idx[mask]]
        last[who] = xy[idx]
    return xy
