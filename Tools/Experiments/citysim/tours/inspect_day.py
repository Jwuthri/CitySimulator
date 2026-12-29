"""Inspect household members together and compare three simulated network states."""

from functools import lru_cache

import numpy as np

from ..activity import AGES, MODES, PURPOSES, REGIONS
from . import DATES


@lru_cache(maxsize=1)
def _load(file, revision):
    with np.load(file, allow_pickle=False) as arr:
        return dict(arr)


def load_day(folder):
    file = folder / "households.npz"
    return _load(file, file.stat().st_mtime_ns)


def household(p, who):
    if not 0 <= who < len(p["mass"]):
        raise ValueError("Unknown resident")
    group = p["household"][who]
    family = []
    for member in np.flatnonzero(p["household"] == group):
        trips = []
        first, stop = p["offsets"][member : member + 2]
        for i in range(first, stop):
            leg = {
                "purpose": PURPOSES[p["purpose"][i]],
                "joint": int(p["joint"][member]) if i == first else -1,
            }
            for window in ("train", *DATES):
                locations = p[window + "_destination"]
                origin = p["home"][member] if i == first else locations[i - 1]
                leg[window] = {
                    "mode": MODES[p[window + "_mode"][i]],
                    "depart": int(p[window + "_depart"][i]),
                    "arrive": int(p[window + "_arrive"][i]),
                    "vehicle": int(p[window + "_slot"][i]) + 1,
                    "metres": int(np.linalg.norm(locations[i] - origin).round()),
                    "moved": bool(
                        np.linalg.norm(locations[i] - p["train_destination"][i]) > 1
                    ),
                }
            trips.append(leg)
        family.append(
            {"id": int(member), "age": AGES[p["age"][member]], "trips": trips}
        )
    return {
        "id": int(group),
        "region": REGIONS[p["region"][who]],
        "commune": str(p["zone"][who]),
        "vehicles": int(p["cars"][who]),
        "members": family,
    }


def examples(p):
    person = np.repeat(np.arange(len(p["mass"])), np.diff(p["offsets"]))
    altered = (
        np.linalg.norm(p["spring_destination"] - p["train_destination"], axis=1) > 1
    )
    switch = (p["spring_mode"] == 4) & (p["train_mode"] != 4)
    shift = p["spring_depart"] != p["train_depart"]
    escort = p["joint"][person] >= 0
    driver = (p["spring_slot"] >= 0) & (p["age"][person] != 0)
    motorists = np.unique(person[driver])
    shared = np.bincount(p["household"][motorists], minlength=len(p["mass"])) >= 2
    car = driver & shared[p["household"][person]] & (p["cars"][person] == 1)
    selected = {}
    for key, mask in [
        ("School drop-off", escort),
        ("One car, two drivers", car),
        ("New rail trip", switch),
        ("Different destination", altered),
        ("Departure shift", shift),
    ]:
        candidates = np.unique(person[mask])
        if not len(candidates):
            continue
        # Favor a compact example with an observable change.
        sizes = np.bincount(p["household"], minlength=len(p["mass"]))
        two = sizes[p["household"][candidates]] == 2
        change = np.isin(
            p["household"][candidates], p["household"][person[shift | switch | altered]]
        )
        region = 2 if key == "One car, two drivers" else 1
        index = np.argmax(
            4 * two + 2 * change.astype(int) + (p["region"][candidates] == region)
        )
        selected[key] = household(p, candidates[index])
    return selected
