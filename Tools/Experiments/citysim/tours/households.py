"""Combine weighted EMP household marginals with the same resident-day sample."""

import csv
import io
from collections import Counter
from zipfile import ZipFile

import numpy as np
from scipy.spatial import cKDTree

from ..activity import archive
from ..activity.sources import DEPTS


def distributions():
    with ZipFile(archive("emp.zip")) as z:

        def rows(prefix):
            name = next(v for v in z.namelist() if v.lower().startswith(prefix))
            with io.TextIOWrapper(z.open(name), encoding="latin1") as f:
                yield from csv.DictReader(
                    f, delimiter=";" if prefix != "tcm_men" else ","
                )

        region = {
            r["ident_men"]: DEPTS[r["DEP_RES"]]
            for r in rows("tcm_men")
            if r["DEP_RES"] in DEPTS
        }
        members = Counter(
            (r["ident_men"], r["tr_age"].startswith("Moins"))
            for r in rows("tcm_ind_public")
        )
        cars = np.zeros((3, 2, 2, 3))
        for r in rows("q_menage"):
            key = r["IDENT_MEN"]
            if key not in region:
                continue
            adults = members[key, False]
            if not adults:
                continue
            vehicles = int(r["JNBVEH"]) - sum(
                int(r[k] or 0) for k in ("JNBVPHS", "JNBCCHS", "JNBVULHS")
            )
            cars[
                region[key],
                int(adults >= 2),
                int(members[key, True] > 0),
                np.clip(vehicles, 0, 2),
            ] += float(r["pond_menC"])
    adults = cars.sum((2, 3))
    paired = 2 * adults[:, 1] / (adults[:, 0] + 2 * adults[:, 1])
    return paired, cars / cars.sum(3, keepdims=True)


def family(p, seed):
    rng = np.random.default_rng(seed)
    paired, cars = distributions()
    home = p["home"].copy()
    age = p["age"]
    first = p["offsets"][:-1]
    # Include stay-at-home adults. Match adults inside one home cell.
    guardian = np.arange(len(age))
    adult = np.flatnonzero(age != 0)
    order = adult[np.lexsort((rng.random(len(adult)), p["cell"][adult]))]
    same = p["cell"][order]
    start = np.maximum.accumulate(
        np.where(np.r_[True, np.diff(same) != 0], np.arange(len(order)), 0)
    )
    pick = (np.arange(len(order)) - start) % 2 == 1
    pick &= rng.random(len(order)) < paired[p["region"][order]]
    guardian[order[pick]] = order[np.flatnonzero(pick) - 1]
    # Match only compatible morning drop-offs. Both members must be at home,
    # traveling to school within 30 min of one another and in the same commune.
    active = np.flatnonzero(np.diff(p["offsets"]) > 0)
    i = first[active]
    parents = active[
        (age[active] == 2)
        & (p["purpose"][i] == 7)
        & ~p["escort"][i]
        & (p["depart"][i] < 630)
    ]
    sons = active[(age[active] == 0) & (p["purpose"][i] == 2) & (p["depart"][i] < 630)]
    partner = np.full(len(age), -1, dtype="i4")
    if len(parents) and len(sons):

        def where(ids):
            return np.column_stack([home[ids], p["depart"][first[ids]] * 15])

        distance, nearest = cKDTree(where(parents)).query(
            where(sons), k=min(5, len(parents))
        )
        if distance.ndim == 1:
            distance, nearest = distance[:, None], nearest[:, None]
        a, b = np.where(distance <= 450)
        for j in np.argsort(distance[a, b]):
            child, driver = sons[a[j]], parents[nearest[a[j], b[j]]]
            if (
                partner[child] >= 0
                or partner[driver] >= 0
                or p["zone"][driver] != p["zone"][child]
            ):
                continue
            partner[child], partner[driver] = driver, child
            guardian[child] = guardian[driver]
    # Place remaining children with a nearby working-age adult in their commune
    # where possible. Preserve their census area if no local match exists.
    children = np.flatnonzero((age == 0) & (partner < 0))
    pool = np.flatnonzero(age == 2)
    if len(children) and len(pool):
        dist, idx = cKDTree(home[pool]).query(home[children], k=min(len(pool), 6))
        dist, idx = dist.reshape(len(children), -1), idx.reshape(len(children), -1)
        assigned = np.bincount(guardian[age == 0], minlength=len(age))
        for j, child in enumerate(children):
            for d, candidate in zip(dist[j], pool[idx[j]]):
                head = guardian[candidate]
                if (
                    d <= 500
                    and assigned[head] < 3
                    and p["zone"][head] == p["zone"][child]
                ):
                    guardian[child] = head
                    assigned[head] += 1
                    break
    has_child = np.bincount(guardian[age == 0], minlength=len(age)) > 0
    two = np.bincount(guardian[adult], minlength=len(age)) > 1
    prob = cars[p["region"], two.astype(int), has_child.astype(int)]
    vehicles = (rng.random((len(age), 1)) > prob.cumsum(1)[:, :2]).sum(1).astype("i1")
    vehicles[age == 0] = 0
    return {
        "household": guardian.astype("i4"),
        "joint": partner,
        "home": home[guardian],
        "cars": vehicles[guardian],
    }


def tours(p):
    # Each vehicle is booked from a departure from home to the next home arrival.
    starts = np.flatnonzero((p["step"] == 0) | (np.roll(p["purpose"], 1) == 0))
    ends = np.r_[starts[1:] - 1, len(p["person"]) - 1]
    return starts, ends, np.repeat(np.arange(len(starts)), ends - starts + 1)


def reserve(p):
    start, end, tour = tours(p)
    person = p["person"][start]
    household = p["household"][person]
    wants = np.maximum.reduceat(p["mode"] == 2, start) & (p["age"][person] > 0)
    # Reserve a buffer for time changes. Bookings are checked again after delays.
    slot = np.full(len(start), -1, dtype="i1")
    free = np.full((len(p["age"]), 2), -100, dtype="i2")
    priority = np.where(p["joint"][person] >= 0, 0, 1)
    usable = np.flatnonzero(wants & (p["cars"][person] > 0))
    for t in usable[np.lexsort((priority[usable], p["depart"][start[usable]]))]:
        h = household[t]
        k = 0 if free[h, 0] <= p["depart"][start[t]] - 40 else 1
        if k < p["cars"][person[t]] and free[h, k] <= p["depart"][start[t]] - 40:
            free[h, k] = p["arrive"][end[t]] + 40
            slot[t] = k
    return slot[tour], int(np.sum(wants & (slot < 0)))


def conflicts(p):
    start, end, tour = tours(p)
    people = p["person"][start]
    active = np.flatnonzero((p["slot"][start] >= 0) & (p["age"][people] > 0))
    key = p["household"][people] * 2 + p["slot"][start]
    order = active[np.lexsort((p["depart"][start[active]], key[active]))]
    overlap = (np.diff(key[order]) == 0) & (
        p["arrive"][end[order[:-1]]] > p["depart"][start[order[1:]]]
    )
    return (
        np.isin(tour, order[1:][overlap])
        if overlap.any()
        else np.zeros(len(tour), bool)
    )
