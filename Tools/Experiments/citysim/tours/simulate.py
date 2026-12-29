"""A coordinated weekday responds to changed travel times and shared resources."""

import numpy as np

from ..activity import PURPOSES
from ..activity.population import groups, origins, validate
from ..activity.timeline import check_walks
from .destinations import place
from .households import conflicts, tours
from .travel import Travel, choose


def joint_legs(p):
    child = np.flatnonzero((p["age"] == 0) & (p["joint"] >= 0))
    return p["offsets"][child], p["offsets"][p["joint"][child]]


def schedule(p, travel, *, retries=4):
    """Keep arrival commitments, consider earlier/later starts and propagate delays."""
    dep = p["depart"].astype("i4")
    arr = p["arrive"].astype("i4")
    mode = p["mode"].copy()
    start = origins(p)
    child, adult = joint_legs(p)
    desired = p["depart"].astype("i4")
    for step, ids in groups(p["step"]):
        for offset in range(0, len(ids), 40000):
            i = ids[offset : offset + 40000]
            # A downstream stop cannot start before arrival. Preserve a minimum
            # dwell at each visited site even if the previous leg ran late.
            dwell = np.clip(desired[i] - p["arrive"][i - 1], 0, 15)
            ready = arr[i - 1] + dwell if step else np.zeros(len(i), dtype=int)
            depart = np.maximum(ready, desired[i])
            car = p["slot"][i] >= 0
            prior = p["mode"][i]

            def evaluate(j, t, i=i, car=car, prior=prior):
                cost = travel.costs(start[i[j]], p["destination"][i[j]], t)
                m, duration = choose(cost, prior[j], car[j])
                # Arrival lateness has higher cost at work, school and drop-offs.
                hard = np.isin(p["purpose"][i[j]], [1, 2, 7])
                late = np.maximum(0, t + duration - p["arrive"][i[j]])
                loss = (
                    duration
                    + late * np.where(hard, 2, 0.25)
                    + 0.22 * np.abs(t - desired[i[j]])
                    + 6 * (prior[j] != m)
                )
                return m, np.ceil(duration).astype("i4"), loss

            m, duration, best = evaluate(slice(None), depart)
            # Clock shifts matter for motorized journeys and fixed start times.
            for shift in (-20, 20):
                t = desired[i] + shift
                j = np.flatnonzero(
                    (t >= ready)
                    & (t < 1440)
                    & ((m >= 2) | (depart + duration > p["arrive"][i]))
                )
                if not len(j):
                    continue
                other, minutes, score = evaluate(j, t[j])
                better = score + 0.25 < best[j]
                keep = j[better]
                m[keep], duration[keep], best[keep], depart[keep] = (
                    other[better],
                    minutes[better],
                    score[better],
                    t[keep],
                )
            dep[i], arr[i], mode[i] = depart, depart + duration, m
        if not step:
            dep[child], arr[child], mode[child] = dep[adult], arr[adult], mode[adult]
    # Bring late returns inside the modeled day without shortening journeys.
    # Joint travelers shift together, retaining the same drop-off time.
    advance = np.zeros(len(p["mass"]), dtype="i4")
    np.maximum.at(advance, p["person"], arr - 1439)
    a, b = p["person"][adult], p["person"][child]
    advance[a] = advance[b] = np.maximum(advance[a], advance[b])
    if advance.any():
        if not retries:
            raise ValueError("Unable to fit a complete tour in the local day")
        # A clock change can cross a service boundary. Replan just these
        # people, including both members of any affected school escort.
        people = np.flatnonzero(advance)
        legs = np.flatnonzero(advance[p["person"]])
        sub = {k: p[k][people] for k in ("home", "joint", "age", "mass")}
        partner = sub["joint"]
        sub["joint"] = np.where(partner < 0, -1, np.searchsorted(people, partner))
        sub.update(
            {k: p[k][legs] for k in ("step", "slot", "mode", "destination", "purpose")}
        )
        sub["person"] = np.searchsorted(people, p["person"][legs])
        sub["offsets"] = np.r_[np.flatnonzero(sub["step"] == 0), len(legs)]
        for k in ("depart", "arrive"):
            sub[k] = p[k][legs] - advance[p["person"][legs]] - 10
        revised = schedule(sub, travel, retries=retries - 1)
        dep[legs], arr[legs], mode[legs] = (
            revised["depart"],
            revised["arrive"],
            revised["mode"],
        )
    day = {**p, "depart": dep, "arrive": arr, "mode": mode}
    validate(day)
    return day


def resolve(p, travel):
    # A reserved driver can leave the car at home if a complete alternative
    # beats driving, including the cost of changing travel habits.
    start, _, tour = tours(p)
    car = np.flatnonzero(p["slot"] >= 0)
    delta = np.zeros(len(tour))
    a = origins(p)
    for offset in range(0, len(car), 40000):
        i = car[offset : offset + 40000]
        cost = travel.costs(a[i], p["destination"][i], p["depart"][i])
        _, alternative = choose(cost, p["mode"][i], np.zeros(len(i), bool))
        delta[i] = cost[:, 2] - alternative - 7
    leave = np.add.reduceat(delta, start) > 0
    p = {**p, "slot": np.where(leave[tour], -1, p["slot"])}
    while True:
        day = schedule(p, travel)
        overlap = conflicts(day)
        if not overlap.any():
            return day
        p = {**p, "slot": np.where(overlap, -1, p["slot"])}


def seed_day(family, options, service, roads):
    travel = Travel(service, roads)
    base = {**family, "destination": place(family, options, travel)}
    free = resolve(base, travel)
    return base, free


def adapt(
    base, free, options, service, roads, *, delay=None, traffic=1.0, iterations=2
):
    """Branch from the same initial household plan, always using the same choice set."""
    if iterations < 1 or not np.isfinite(traffic) or traffic < 0:
        raise ValueError("Invalid scenario")
    travel = Travel(service, roads, delay)
    travel.load = roads.load(free, traffic)
    for _ in range(iterations):
        xy = place(base, options, travel, flexible=True)
        day = resolve({**base, "destination": xy}, travel)
        travel.load = 0.5 * travel.load + 0.5 * roads.load(day, traffic)
    return day, travel


def entries(p, travel):
    out = np.zeros((len(travel.s.net.keys), len(PURPOSES), 24))
    a = origins(p)
    rail = np.flatnonzero(p["mode"] == 4)
    for offset in range(0, len(rail), 40000):
        i = rail[offset : offset + 40000]
        cost, gate, hour = travel.rail(a[i], p["destination"][i], p["depart"][i])
        valid = np.isfinite(cost)
        if not valid.all():
            raise ValueError("Scheduled rail journey without a boarding")
        np.add.at(
            out,
            (gate[valid], p["purpose"][i[valid]], hour[valid]),
            p["mass"][p["person"][i[valid]]],
        )
    return out


def changes(before, after):
    return {
        "destination": int(
            np.sum(
                np.linalg.norm(before["destination"] - after["destination"], axis=1) > 1
            )
        ),
        "mode": int(np.sum(before["mode"] != after["mode"])),
        "departure": int(np.sum(before["depart"] != after["depart"])),
        "minutes": float(
            np.average(
                (after["arrive"] - after["depart"])
                - (before["arrive"] - before["depart"]),
                weights=after["mass"][after["person"]],
            )
        ),
    }


def audit(p):
    validate(p)
    child, adult = joint_legs(p)
    if any(
        not np.array_equal(p[k][child], p[k][adult])
        for k in ("destination", "mode", "depart", "arrive")
    ):
        raise ValueError("Broken school trip")
    if conflicts(p).any():
        raise ValueError("Vehicle conflict")
    driver = (p["mode"] == 2) & (p["age"][p["person"]] != 0)
    if np.any(p["slot"][driver] < 0) or np.any(
        p["slot"][driver] >= p["cars"][p["person"][driver]]
    ):
        raise ValueError("Unreserved car")
    return {
        "walk": check_walks(p),
        "drivers": int(driver.sum()),
        "joint": len(child),
        "households": len(np.unique(p["household"])),
        "unmatched": int(
            np.sum((p["age"] == 0) & (p["household"] == np.arange(len(p["mass"]))))
        ),
        "modes": np.bincount(p["mode"], minlength=5).tolist(),
    }
