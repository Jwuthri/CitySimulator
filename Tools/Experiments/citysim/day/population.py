"""Regional daily activity chains. Times and individual roles are synthetic."""

import json
from types import SimpleNamespace

import numpy as np
from numba import njit

from ..gtfs.census import DATA, project
from ..gtfs.choices import BIKE, CAR, WALK
from .build import residents, returns

ROLES = (
    "Commuter",
    "Local worker",
    "Student",
    "Resident",
    "Night worker",
    "Home worker",
)
MODES = ("Walk", "Cycle", "Transit", "Car")
ACTIVITY = (
    "Home",
    "Work",
    "School",
    "Lunch",
    "Shopping",
    "Leisure",
    "Travelling",
    "Disrupted",
)
PERSON = np.dtype(
    [
        ("home", "i4"),
        ("dest", "i4"),
        ("weight", "i2"),
        ("role", "i1"),
        ("mode", "i1"),
        ("start", "i4"),
        ("back", "i4"),
        ("local", "i4"),
        ("lunch", "i4"),
        ("shop", "i4"),
        ("social", "i4"),
        ("shop_car", "?"),
        ("household", "i4"),
        ("income", "i1"),
    ]
)


def fill(totals, taken, unit):
    """Split each municipal remainder into full packets and one residual."""
    left = totals - taken
    if np.any(left < 0):
        raise ValueError("Commute demand exceeds the home population")
    counts = (left + unit - 1) // unit
    zones = np.repeat(np.arange(len(left)), counts)
    weights = np.full(len(zones), unit, dtype="i2")
    tail = np.flatnonzero(left % unit)
    weights[counts.cumsum()[tail] - 1] = left[tail] % unit
    return zones, weights


def people(p, branch, roads, seed):
    census = json.loads((DATA / "zones.json").read_text())
    population = residents()
    codes = list(census)
    if set(codes) != set(population):
        raise ValueError("Population vintage differs from census anchors")
    totals = np.array([population[k] for k in codes])
    workers = np.array([round(census[k]["resident_workers"]) for k in codes])
    count = np.array([max(1, len(census[k]["stations"])) for k in codes])
    anchor = np.repeat(np.arange(len(count), dtype="i4"), count)
    index = count.cumsum() - count
    if len(anchor) != len(p.points):
        raise ValueError("Wrong station anchors")
    unit = p.meta["weight"]
    rng = np.random.default_rng(seed)
    xy = np.vstack((roads.xy, p.requests[:, 2:4]))
    a, n = len(roads.xy), len(xy)
    taken = np.bincount(anchor[xy[:, 0]], minlength=len(count)) * unit
    z, weights = fill(totals, taken, unit)
    people = np.zeros(n + len(z), dtype=PERSON)
    people["weight"][:n] = unit
    people["weight"][n:] = weights
    people["home"][:n], people["dest"][:n] = xy.T
    people["mode"][:a] = 3
    people["mode"][a:n] = np.select(
        [branch.choice == CAR, branch.choice == BIKE, branch.choice == WALK],
        [3, 1, 0],
        default=2,
    )
    people["start"][:n] = np.r_[roads.depart, branch.depart]
    people["back"][:n] = np.r_[
        returns(roads.depart, seed + 1), returns(branch.depart, seed)
    ]
    ext = people[n:]
    ext["home"] = index[z] + rng.integers(0, count[z])
    available = np.maximum(1, totals - taken)
    job = rng.random(len(z)) < np.clip((workers - taken) / available, 0, 1)[z]
    u = rng.random(len(z))
    ext["role"] = np.where(
        job,
        np.select([u < 0.05, u < 0.35], [4, 5], default=1),
        np.where(u < 0.29, 2, 3),
    )
    role = ext["role"]
    ext["dest"] = np.where(
        (role == 3) | (role == 5), ext["home"], roads.local[0, ext["home"]]
    )
    shift = (role == 1) & (rng.random(len(z)) < 0.16)
    ext["start"] = np.clip(
        rng.normal(
            np.select([role == 4, shift, role == 2], [6, 13, 8], default=8.5), 0.42
        )
        * 3600,
        4 * 3600,
        15 * 3600,
    )
    ext["back"] = np.where(
        role == 4,
        rng.normal(21.5, 0.35, len(z)) * 3600,
        ext["start"] + rng.uniform(7, 9, len(z)) * 3600,
    )
    no_work = role == 3
    ext["start"][no_work] = -1
    ext["back"][no_work] = -1
    ext["mode"] = rng.random(len(z)) < 0.18
    ext["mode"][(role == 5) | no_work] = 0
    xy = project(p.points)
    people["local"] = (
        np.linalg.norm(xy[people["home"]] - xy[people["dest"]], axis=1)
        * 1.2
        / np.where(people["mode"] == 1, 4.1, 1.25)
    ).astype("i4")
    people["lunch"] = np.where(
        (people["start"] >= 0)
        & (people["start"] < 39000)
        & (people["role"] != 4)
        & (rng.random(len(people)) < 0.40),
        rng.integers(41400, 47700, len(people)),
        -1,
    )
    # Household groups are co-located synthetic people, replicated at the survey weight.
    order = np.argsort(people["home"], kind="stable")
    starts = np.r_[
        True,
        (np.diff(people["home"][order]) != 0)
        | (np.diff(people["weight"][order]) != 0)
        | (rng.random(len(order) - 1) < 0.43),
    ]
    household = starts.cumsum() - 1
    people["household"][order] = household
    people["income"] = rng.choice(3, household[-1] + 1, p=[0.30, 0.50, 0.20])[
        people["household"]
    ]
    shopper = order[starts]
    shopping = shopper[rng.random(len(shopper)) < 0.61]
    loose = np.isin(people["role"][shopping], [3, 4])
    people["shop"] = -1
    people["shop"][shopping] = np.where(
        loose,
        rng.integers(32400, 59400, len(loose)),
        rng.integers(57600, 69000, len(loose)),
    )
    people["shop_car"] = (
        (people["weight"] == unit)
        & (people["shop"] >= 0)
        & (
            (people["mode"] == 3)
            | ((people["role"] == 3) & (rng.random(len(people)) < 0.29))
        )
    )
    people["social"] = np.where(
        (people["role"] != 4) & (rng.random(len(people)) < 0.23),
        rng.integers(67200, 79200, len(people)),
        -1,
    )
    return SimpleNamespace(
        person=people,
        anchor=anchor,
        totals=totals,
        codes=codes,
        names=[census[k]["name"] for k in codes],
        unit=unit,
        centers=np.array([census[k]["center"] for k in codes]),
        offset=a,
        xy=xy,
        local=roads.local,
    )


def vehicles(pop, d, reverse, branch):
    """Dispatch chained round trips. No return can precede the actual arrival."""
    people = pop.person
    drivers = np.flatnonzero(people["mode"] == 3)
    shoppers = np.flatnonzero(people["shop_car"])
    m = len(drivers)
    k = len(shoppers)
    if not np.array_equal(d.depart, reverse.depart) or len(drivers) != pop.offset + sum(
        branch.choice == CAR
    ):
        raise ValueError("Street path ordering changed")
    extra = people["home"][shoppers] + len(pop.xy)
    shift = len(d.ptr) - 1
    rows = np.r_[
        d.row[drivers],
        shift + reverse.row[:m],
        shift + reverse.row[m + extra],
        shift + reverse.row[m + extra + 3 * len(pop.xy)],
    ].astype("i4")
    depart = np.r_[
        people["start"][drivers],
        people["back"][drivers],
        people["shop"][shoppers],
        np.zeros(k, dtype="i4"),
    ]
    follow = np.full(len(rows), -1, dtype="i4")
    dwell = np.zeros(len(rows), dtype="i4")
    follow[:m] = np.arange(m, 2 * m)
    dwell[:m] = 4 * 3600
    also = people["mode"][shoppers] == 3
    previous = m + np.searchsorted(drivers, shoppers[also])
    follow[previous] = 2 * m + np.flatnonzero(also)
    dwell[previous] = 600
    follow[2 * m : 2 * m + k] = np.arange(2 * m + k, 2 * m + 2 * k)
    dwell[2 * m : 2 * m + k] = 1800
    args = (
        np.r_[d.path, reverse.path],
        np.r_[d.ptr, reverse.ptr[1:] + len(d.path)],
        rows,
        depart,
        follow,
        dwell,
    )
    return drivers, shoppers, args


@njit(cache=True)
def ledger(person, local, xy, anchor, actual, travel):
    """Each half-open interval has exactly one state and one location.
    Last activity persists until midnight, including stranded travellers."""
    zones = anchor.max() + 1
    occ = np.zeros((zones, 96, 8), np.int32)
    summary = np.zeros((zones, 3, 4), np.int64)
    for i in range(len(person)):
        p = person[i]
        home = p.home
        job = p.dest
        role = p.role
        w = p.weight
        night = role == 4
        state = 1 if night else 0
        point = job if night else home
        clock = 0
        end = actual[i]
        z = anchor[home]
        inc = p.income
        summary[z, inc, 0] += w
        stranded = False
        for seq in range(9):
            j = seq
            if night and 3 <= seq <= 5:
                j = 3 if seq == 5 else seq + 1
            where = point
            activity = state
            a = -1
            b = -1
            if j == 8:
                a = b = 86400
            elif stranded:
                continue
            elif j == 0 or j == 3:
                if role == 3:
                    continue
                out = (j == 0) != night
                where = job if out else home
                activity = (2 if role == 2 else 1) if out else 0
                if p.mode < 2:
                    a = max(clock, p.start if j == 0 else p.back)
                    b = a + p.local
                else:
                    a, b = travel[i, 0 if j == 0 else 1]
                    if a < clock or b < a:
                        # Frozen timetable choice was missed or never had a route.
                        a = b = max(clock, a)
                        activity = 7
                        where = point
                        stranded = True
            elif j in (1, 2):
                if p.lunch < 0 or (j == 2 and end[1, 0] < 0):
                    continue
                distance = np.sqrt(((xy[local[3, job]] - xy[job]) ** 2).sum())
                minutes = int(distance * 1.2 / 1.25)
                if j == 1:
                    a = max(clock + 900, p.lunch)
                    back = travel[i, 1, 0] if p.mode >= 2 else p.back
                    if a + 2 * minutes + 1800 > back:
                        continue
                    where = local[3, job]
                    activity = 3
                else:
                    a = clock + 1800
                    where = job
                    activity = 2 if role == 2 else 1
                b = a + minutes
            else:
                shop = j <= 5
                outward = j % 2 == 0
                visit = p.shop if shop else p.social
                if visit < 0 or (not outward and end[j - 1, 0] < 0):
                    continue
                target = local[1 if shop else 2, home]
                where = target if outward else home
                activity = (4 if shop else 5) if outward else 0
                if shop and p.shop_car:
                    a, b = travel[i, j - 2]
                    if a < clock:
                        raise ValueError("Overlapping vehicle tours")
                else:
                    duration = int(
                        np.sqrt(((xy[target] - xy[home]) ** 2).sum()) * 1.2 / 4.1
                    )
                    stay = 1800 if shop else 3600
                    a = max(visit, clock + 300) if outward else clock + stay
                    if outward and a + duration * 2 + stay > 86400:
                        continue
                    b = a + duration
            if a < clock and j != 8:
                raise ValueError("Overlapping activities")
            for tick in range((clock + 899) // 900, min(96, (a + 899) // 900)):
                occ[anchor[point], tick, state] += w
            if j == 8:
                break
            end[j, 0], end[j, 1] = a, b
            for tick in range((a + 899) // 900, min(96, (b + 899) // 900)):
                occ[z, tick, 6] += w
            if b > a and a < 86400:
                summary[z, inc, 1] += w
                summary[z, inc, 2] += (min(86400, b) - a) * w
            point = where
            state = activity
            clock = b
        if stranded:
            summary[z, inc, 3] += w
    return occ, summary


def schedule(pop, vehicle, commute):
    travel = np.full((len(pop.person), 4, 2), -1, dtype="i4")
    actual = np.full((len(pop.person), 8, 2), -1, dtype="i4")
    drivers, shoppers, depart, finish = vehicle
    m = len(drivers)
    k = len(shoppers)
    travel[pop.offset : pop.offset + len(commute), :2] = commute
    for idx, j, a, b in [
        (drivers, 0, 0, m),
        (drivers, 1, m, 2 * m),
        (shoppers, 2, 2 * m, 2 * m + k),
        (shoppers, 3, 2 * m + k, 2 * m + 2 * k),
    ]:
        travel[idx, j, 0] = depart[a:b]
        travel[idx, j, 1] = finish[a:b]
    occ, summary = ledger(pop.person, pop.local, pop.xy, pop.anchor, actual, travel)
    if not np.all(occ.sum(axis=(0, 2)) == pop.totals.sum()):
        raise RuntimeError("Population not conserved")
    return actual, occ, summary
