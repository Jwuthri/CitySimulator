"""Counterfactual household days. No ticket information is needed here."""

from collections import defaultdict

import numpy as np

from ..activity.population import groups, origins
from ..activity.sources import facilities
from ..gtfs import HOME
from ..gtfs.census import digest
from ..line11.forecast import load
from ..tours.households import tours


def households(folder=HOME / "tours" / "study"):
    # Use only the pre-project plans. Do not open that study's outcomes.
    if not (folder / "households.npz").exists() and not folder.exists():
        from ..tours.forecast import run

        run(folder)
    source, sha = load(folder)
    path = folder / "households.npz"
    with np.load(path) as f:
        p = {
            k: f[k]
            for k in (
                "zone",
                "home",
                "age",
                "mass",
                "offsets",
                "purpose",
                "region",
                "household",
                "cars",
            )
        }
        for k in ("depart", "arrive", "destination", "mode"):
            p[k] = f["train_" + k]
    p["person"] = np.repeat(np.arange(len(p["home"])), np.diff(p["offsets"]))
    p["step"] = np.arange(len(p["person"])) - p["offsets"][p["person"]]
    p["start"], p["end"], p["tour"] = tours(p)
    p["work"] = np.logical_or.reduceat(p["purpose"] == 1, p["start"])
    if source["timetable"] != "2023-11-21" or source["population"]["agents"] != len(
        p["mass"]
    ):
        raise ValueError("Review household panel")
    return p, {
        "agents": len(p["mass"]),
        "legs": len(p["person"]),
        "tours": len(p["start"]),
        "train": sha,
        "plans": digest(path),
    }


def locate_income(p, data):
    zones, group = np.unique(p["zone"], return_inverse=True)

    def lookup(z, key):
        return data.get(z, {}).get(key, data[z[:2]][key])

    income, poverty = np.array(
        [[lookup(z, "annual") / 12, lookup(z, "poverty") / 100] for z in zones]
    ).T
    p.update(
        income=income[group], poverty=poverty[group], owners=np.full(len(group), 0.5)
    )
    return int(sum(len(data.get(z, {})) != 2 for z in zones))


def assign_jobs(p, matrix, sites=None, seed=4512022):
    rng = np.random.default_rng(seed)
    places, _, towns = facilities() if sites is None else sites
    pool = defaultdict(list)
    for i, name in enumerate(towns):
        pool[name].append(i)
    work = np.flatnonzero(p["purpose"] == 1)
    worker, first = np.unique(p["person"][work], return_index=True)
    length = np.linalg.norm(p["destination"][work[first]] - p["home"][worker], axis=1)
    zones, group = np.unique(p["zone"][worker], return_inverse=True)
    job = p["zone"].copy()
    anchor = p["home"].copy()
    anchor[worker] = p["destination"][work[first]]
    assigned = 0
    for origin, ids in groups(group):
        row = matrix.get(zones[origin], {})
        dest = sorted(z for z in row if z in pool and row[z] > 0)
        if not dest:
            continue
        weights = np.cumsum([row[z] for z in dest])
        # Systematic sampling retains small flows with less noise. Couple by
        # distance so someone walking to work stays close to home when possible.
        draws = np.searchsorted(
            weights, (np.arange(len(ids)) + rng.random()) * weights[-1] / len(ids)
        )
        jobs = np.array(dest)[draws]
        xy = places[[pool[z][rng.integers(len(pool[z]))] for z in jobs]]
        centre = p["home"][worker[ids]].mean(0)
        src = worker[ids[np.argsort(length[ids])]]
        order = np.argsort(np.linalg.norm(xy - centre, axis=1))
        anchor[src] = xy[order]
        job[src] = jobs[order]
        assigned += len(ids)
    out = p["destination"].copy()
    out[work] = anchor[p["person"][work]]
    # Preserve reported clock times. Adjust competing mode durations only for
    # affected legs, including the journey from the new workplace.
    updated = dict(p, destination=out)
    delta = np.linalg.norm(out - origins(updated), axis=1) - np.linalg.norm(
        p["destination"] - origins(p), axis=1
    )
    speed = np.take([74, 220, 370, 230, 420, 270], p["mode"])
    duration = p["arrive"] - p["depart"]
    updated["duration"] = np.maximum(
        1, duration + np.clip(delta / speed, -duration * 0.75, 70)
    )
    updated["job"] = job
    updated["workers"] = worker
    return updated, {
        "workers": len(worker),
        "assigned": assigned,
        "workTrips": len(work),
        "medianKm": float(
            np.median(np.linalg.norm(anchor[worker] - p["home"][worker], axis=1)) / 1000
        ),
    }


def employment(p, c):
    worker = p["workers"]
    dept, group = np.unique(np.array([z[:2] for z in p["job"]]), return_inverse=True)
    sector = np.array([c["sector"][d] for d in dept])[group]
    rate = c["remote"] * sector / np.average(sector[worker], weights=p["mass"][worker])
    if rate.max() > 1 or rate.min() < 0:
        raise ValueError("Check remote work shares")
    # A shared household pool. For households without observed commute days
    # use the residential department's payroll trend.
    wage = np.array([c["payroll"][d] for d in dept])[group]
    head = p["household"]
    n = np.bincount(head[worker], minlength=len(head))
    total = np.bincount(head[worker], wage[worker], minlength=len(head))
    growth = np.where(n > 0, total / n.clip(1), wage)
    return rate, growth


def attendance(work, regular, days):
    # Equal expected weekdays across five working days. Concentration on
    # Mondays and Fridays is a scenario assumption, normalized to mean one.
    profile = np.array([1.15, 0.75, 1.0, 0.75, 1.35])
    if not 0 <= days <= 5 or np.any((regular < 0) | (regular > 1)):
        raise ValueError("Invalid remote mix")
    # Saturate heavy schedules without exceeding one remote day per weekday.
    weights = np.zeros(5)
    for _ in range(5):
        free = profile * (weights < 1)
        if not free.any():
            break
        weights = np.minimum(1, weights + free * (days - weights.sum()) / free.sum())
    return 1 - weights[:, None] * (regular * work)[None, :]
