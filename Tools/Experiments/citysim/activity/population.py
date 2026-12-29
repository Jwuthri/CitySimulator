"""Generate representative resident days. All saved locations are synthetic."""

from collections import defaultdict

import numpy as np
from scipy.spatial import cKDTree

from . import AGES, MODES, PURPOSES, REGIONS
from .sources import DEPTS, diaries, facilities, geography

SEED = 4512022
WEIGHT = 20


def groups(values):
    order = np.argsort(values, kind="stable")
    for ids in np.split(order, np.flatnonzero(np.diff(values[order])) + 1):
        if len(ids):
            yield values[ids[0]], ids


def sample(zones, ages, rng, weight):
    patterns, rates, stats = diaries()
    regions = np.array([DEPTS[z[:2]] for z in zones])
    people = []
    legs = []
    lengths = [0]
    for r in range(len(REGIONS)):
        for a in range(len(AGES)):
            mass = ages[:, a] * (regions == r)
            n = int(np.ceil(mass.sum() / weight))
            # A random start preserves fractional cell counts even outside dense areas.
            home = np.searchsorted(
                mass.cumsum(),
                (np.arange(n) + rng.random()) * mass.sum() / n,
                side="right",
            )
            choices, templates = zip(*patterns[r, a])
            choices = (1 - rates[r, a]) * np.asarray(choices) / sum(choices)
            donor = rng.choice(
                np.r_[0, len(lengths) + np.arange(len(templates))],
                size=n,
                p=np.r_[rates[r, a], choices],
            )
            people.append(
                np.column_stack(
                    [
                        home,
                        np.full(n, r),
                        np.full(n, a),
                        np.full(n, mass.sum() / n),
                        donor,
                    ]
                )
            )
            for template in templates:
                legs.extend(template)
                lengths.append(len(template))
    cell, region, age, mass, donor = np.vstack(people).T
    count = np.array(lengths)[donor.astype(int)]
    start = np.cumsum(count) - count
    person = np.repeat(np.arange(len(count)), count)
    step = np.arange(len(person)) - start[person]
    leg = (np.cumsum(lengths) - lengths)[donor.astype(int)[person]] + step
    dep, arr, kind, mode, dist, fixed, escort = np.array(legs)[leg].T
    return {
        "cell": cell.astype("i4"),
        "region": region.astype("u1"),
        "age": age.astype("u1"),
        "mass": mass,
        "offsets": np.r_[start, len(person)].astype("i4"),
        "person": person.astype("i4"),
        "step": step.astype("u1"),
        "depart": dep.astype("i2"),
        "arrive": arr.astype("i2"),
        "purpose": kind.astype("u1"),
        "mode": mode.astype("u1"),
        "metres": dist.astype("f4"),
        "fixed": fixed.astype(bool),
        "escort": escort.astype(bool),
    }, stats


def workplaces(p, homes, zones, flows, sites, rng, centres):
    # Draw jobs from the census OD marginal, then pair longer journeys to
    # farther workplaces within each origin commune, with noise to avoid ranks
    # assigning every walk or drive the same distance.
    fixed = np.flatnonzero(p["fixed"])
    workers, first = np.unique(p["person"][fixed], return_index=True)
    lengths = p["metres"][fixed[first]]
    by_zone = defaultdict(list)
    places, _, towns = sites
    for i, z in enumerate(towns):
        by_zone[z].append(i)
    # For communes with no listed facilities use a residential cell.
    fallback = {}
    for i, z in enumerate(zones):
        fallback.setdefault(z, i)
    names, home = np.unique(zones[p["cell"][workers]], return_inverse=True)
    work = homes.copy()
    assigned = 0
    for origin, ids in groups(home):
        choices = flows[names[origin]]
        dest = [z for z in choices if z in by_zone or z in fallback]
        if not dest:
            continue
        w = np.array([choices[z] for z in dest])
        jobs = rng.choice(dest, size=len(ids), p=w / w.sum())
        xy = np.array(
            [
                places[by_zone[j][rng.integers(len(by_zone[j]))]]
                if j in by_zone
                else centres[fallback[j]]
                for j in jobs
            ]
        )
        centre = homes[workers[ids]].mean(0)
        rank = np.argsort(lengths[ids] * rng.lognormal(0, 0.35, len(ids)))
        work[workers[ids[rank]]] = xy[np.argsort(np.linalg.norm(xy - centre, axis=1))]
        assigned += len(ids)
    return work, assigned


def locate(p, centres, zones, flows, sites, rng):
    homes = centres[p["cell"]] + rng.uniform(-100, 100, (len(p["cell"]), 2))
    work, assigned = workplaces(p, homes, zones, flows, sites, rng, centres)
    school = np.full_like(homes, np.nan)
    places, kinds, _ = sites
    trees = {k: cKDTree(places[kinds == k]) for k in np.unique(kinds)}
    trees[6] = cKDTree(centres)
    trees[1] = cKDTree(places)
    xy = np.empty((len(p["person"]), 2))
    current = homes.copy()
    # Each stop starts at the previous destination, including during split shifts.
    for _, idx in groups(p["step"]):
        for kind, sub in groups(p["purpose"][idx]):
            leg = idx[sub]
            who = p["person"][leg]
            if kind == 0:
                xy[leg] = homes[who]
                continue
            if kind == 1:
                fixed = p["fixed"][leg]
                xy[leg[fixed]] = work[who[fixed]]
                leg = leg[~fixed]
            if kind == 2:
                known = np.isfinite(school[who, 0])
                xy[leg[known]] = school[who[known]]
                leg = leg[~known]
            if not len(leg):
                continue
            who = p["person"][leg]
            angle = rng.uniform(0, 2 * np.pi, len(leg))
            # Reported path length to approximate radial displacement.
            aim = (
                current[who]
                + np.column_stack((np.cos(angle), np.sin(angle)))
                * p["metres"][leg, None]
                * 0.76
            )

            def nearest(k, mask, leg=leg, aim=aim):
                tree = trees[k]
                xy[leg[mask]] = tree.data[tree.query(aim[mask])[1]]

            if kind == 7:
                nearest(7, p["escort"][leg])
                nearest(2, ~p["escort"][leg])
            else:
                nearest(kind, slice(None))
            if kind == 2:
                school[who] = xy[leg]
        current[p["person"][idx]] = xy[idx]
    p.update(home=homes, destination=xy)
    return assigned


def origins(p):
    origin = np.roll(p["destination"], 1, axis=0)
    first = p["step"] == 0
    origin[first] = p["home"][p["person"][first]]
    return origin


def validate(p):
    if not np.all(np.isfinite(p["destination"])) or not np.all(p["mass"] > 0):
        raise ValueError("Invalid population")
    if (
        np.any(p["arrive"] <= p["depart"])
        or np.any(p["depart"] < 0)
        or np.any(p["arrive"] >= 1440)
    ):
        raise ValueError("Invalid trip time")
    if np.any((p["step"] > 0) & (np.roll(p["arrive"], 1) > p["depart"])):
        raise ValueError("Overlapping trips")
    last = p["offsets"][1:][np.diff(p["offsets"]) > 0] - 1
    if np.any(p["purpose"][last] != 0) or not np.allclose(
        p["destination"][last], p["home"][p["person"][last]]
    ):
        raise ValueError("Missing return home")


def simulate(weight=WEIGHT, seed=SEED):
    if type(weight) is not int or weight < 1:
        raise ValueError("Weight must be a positive integer")
    rng = np.random.default_rng(seed)
    cells, centres, zones, ages, flows = geography()
    p, stats = sample(zones, ages, rng, weight)
    sites = facilities()
    matched = locate(p, centres, zones, flows, sites, rng)
    p["zone"] = zones[p["cell"]]
    validate(p)
    stats.update(
        seed=seed,
        weight=weight,
        agents=len(p["mass"]),
        legs=len(p["person"]),
        cells=len(zones),
        facilities=len(sites[0]),
        communes=len(set(zones)),
        workers=len(np.unique(p["person"][p["fixed"]])),
        matched=matched,
    )
    return p, stats, cells


def itinerary(p, person):
    if not 0 <= person < len(p["mass"]):
        raise IndexError("Unknown synthetic resident")
    start, stop = p["offsets"][person : person + 2]
    trips = []
    for j in range(start, stop):
        trips.append(
            {
                "depart": int(p["depart"][j]),
                "arrive": int(p["arrive"][j]),
                "purpose": PURPOSES[p["purpose"][j]],
                "mode": MODES[p["mode"][j]],
            }
        )
    return {
        "id": int(person),
        "region": REGIONS[p["region"][person]],
        "age": AGES[p["age"][person]],
        "commune": str(p["zone"][person]),
        "trips": trips,
    }


def describe(p):
    # Departures by region, destination purpose and local hour.
    mass = p["mass"]
    regions = p["region"]
    counts = []
    for r in range(len(REGIONS)):
        residents = regions == r
        mask = residents[p["person"]]
        by_hour = np.zeros((len(PURPOSES), 24))
        np.add.at(
            by_hour,
            (p["purpose"][mask], p["depart"][mask] // 60),
            mass[p["person"][mask]],
        )
        examples = []
        for a in range(len(AGES)):
            options = np.flatnonzero(
                residents & (p["age"] == a) & (np.diff(p["offsets"]) == 4)
            )
            if len(options):
                examples.append(itinerary(p, options[len(options) // 2]))
        counts.append(
            {
                "region": REGIONS[r],
                "population": float(mass[residents].sum()),
                "home": float(mass[residents & (np.diff(p["offsets"]) == 0)].sum()),
                "departures": by_hour.round(2).tolist(),
                "examples": examples,
            }
        )
    return counts
