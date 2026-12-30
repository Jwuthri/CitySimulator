"""Synthetic 03:00 to 03:00 resident days, stored in local clock time."""

import csv
import io
from collections import Counter, defaultdict
from zipfile import ZipFile

import numpy as np

from ..activity import PURPOSES, archive
from ..activity import population as pop
from ..activity import sources as src
from ..gtfs.census import DATA, project


def diaries():
    patterns, rates, _ = src.diaries()
    # Recover midnight-crossing diaries rejected by the same-day importer.
    with ZipFile(archive("emp.zip")) as z:

        def rows(name, sep=";"):
            with io.TextIOWrapper(
                z.open(next(s for s in z.namelist() if name in s)), encoding="latin1"
            ) as f:
                yield from csv.DictReader(f, delimiter=sep)

        deps = {r["ident_men"]: r["DEP_RES"] for r in rows("tcm_men", ",")}
        ages = {r["ident_ind"]: int(r["AGE"]) for r in rows("tcm_ind_kish")}
        days = defaultdict(list)
        for r in rows("deploc", ","):
            if r["TYPEJOUR"] == "1" and deps[r["IDENT_MEN"]] in src.DEPTS:
                days[r["IDENT_IND"]].append(r)
    extra = 0
    for pid, day in days.items():
        if src.pattern(day):
            continue
        for r in day:
            for k in ["MORIHDEP", "MDESHARR"]:
                h, m, s = r[k].split(":")
                r[k] = f"{(int(h) - 3) % 24}:{m}:{s}"
        p = src.pattern(day)
        if p:
            w, legs = p
            region = src.DEPTS[deps[day[0]["IDENT_MEN"]]]
            age = np.searchsorted([18, 25, 65], ages[pid], side="right")
            patterns[region, age].append(
                (w, [(a + 180, b + 180, *v) for a, b, *v in legs])
            )
            extra += 1
    return patterns, rates, extra


def generate(weight=30):
    rng = np.random.default_rng(421)
    east, north, zones, _, ages = zip(*src.read_grid())
    centres = project(src.coordinates(east, north, 3035))
    zones = np.array(zones)
    p, _ = pop.sample(zones, np.array(ages), rng, weight)
    patterns, _, extra = diaries()
    # Keep age, home, mass and the survey's inactive share. Redraw entire
    # itineraries from the expanded pool rather than adding unpaired night legs.
    active = np.diff(p["offsets"]) > 0
    donors = np.zeros(len(active), int)
    legs = []
    lengths = [0]
    for (region, age), templates in patterns.items():
        ids = np.flatnonzero(active & (p["region"] == region) & (p["age"] == age))
        weights, chains = zip(*templates)
        donors[ids] = len(lengths) + rng.choice(
            len(chains), size=len(ids), p=np.array(weights) / sum(weights)
        )
        for chain in chains:
            lengths.append(len(chain))
            legs.extend(chain)
    counts = np.array(lengths)[donors]
    offsets = np.r_[0, counts.cumsum()]
    people = np.repeat(np.arange(len(active)), counts)
    step = np.arange(len(people)) - offsets[people]
    data = np.array(legs)[np.r_[0, np.cumsum(lengths)][donors[people]] + step]
    p.update(
        offsets=offsets,
        person=people,
        step=step,
        depart=data[:, 0].astype(int),
        arrive=data[:, 1].astype(int),
        purpose=data[:, 2].astype(int),
        mode=data[:, 3].astype(int),
        metres=data[:, 4],
        fixed=data[:, 5].astype(bool),
        escort=data[:, 6].astype(bool),
    )
    flows = defaultdict(Counter)
    with (DATA / "flows.csv").open() as f:
        for h, j, w, t in list(csv.reader(f))[1:]:
            if float(w) > 0:
                flows[h][j] += float(w)
    sites = src.facilities()
    matched = pop.locate(p, centres, zones, flows, sites, rng)
    origin = pop.origins(p)
    last = offsets[1:][active] - 1
    assert np.allclose(p["destination"][last], p["home"][people[last]])
    assert not np.any((step > 0) & (np.roll(p["arrive"], 1) > p["depart"]))
    hours = p["depart"] % 1440 // 60
    counts = np.zeros((24, len(PURPOSES)))
    np.add.at(counts, (hours, p["purpose"]), p["mass"][people])
    stats = {
        "residents": len(active),
        "legs": len(people),
        "hourly": counts.round().astype(int).tolist(),
        "workers": matched,
        "sites": len(sites[0]),
        "extra": extra,
    }
    return {
        "origin": origin,
        "dest": p["destination"],
        "time": p["depart"] % 1440 * 60,
        "kind": p["purpose"],
        "mode": p["mode"],
        "person": people,
    }, stats
