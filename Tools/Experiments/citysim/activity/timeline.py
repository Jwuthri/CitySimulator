"""Occupancy through the day. The saved diary is immutable across queries."""

from functools import lru_cache

import numpy as np

from . import PURPOSES, REGIONS
from .population import itinerary, origins

STATES = [*PURPOSES, "In transit"]


def occupancy(p):
    """Weighted residents at each local minute by home region and current activity."""
    mass = p["mass"]
    resident = p["region"]
    who = p["person"]
    weight = mass[who]
    ring = resident[who]
    changes = np.zeros((len(REGIONS), len(STATES), 1440))
    previous = np.roll(p["purpose"], 1)
    previous[p["step"] == 0] = 0
    changes[:, 0, 0] = np.bincount(resident, weights=mass, minlength=len(REGIONS))
    np.add.at(changes, (ring, previous, p["depart"]), -weight)
    np.add.at(changes, (ring, -1, p["depart"]), weight)
    np.add.at(changes, (ring, -1, p["arrive"]), -weight)
    np.add.at(changes, (ring, p["purpose"], p["arrive"]), weight)
    totals = changes.cumsum(2)
    if totals.min() < -1e-4 or not np.allclose(totals.sum((0, 1)), mass.sum()):
        raise ValueError("Resident balance failed")
    return totals.clip(0)


def check_walks(p):
    """Audit the synthetic endpoints without adjusting the sealed experiment."""
    walk = p["mode"] == 0
    distance = np.linalg.norm(p["destination"][walk] - origins(p)[walk], axis=1)
    minutes = p["arrive"][walk] - p["depart"][walk]
    weights = p["mass"][p["person"][walk]]
    return float(weights[distance * 0.06 > 10 * minutes].sum() / max(1, weights.sum()))


def snapshot(timeline, minute):
    if not 0 <= minute < 1440:
        raise ValueError("Choose a local minute in [0,1440)")
    return {
        name: dict(zip(STATES, row.tolist()))
        for name, row in zip(REGIONS, timeline[:, :, minute])
    }


@lru_cache(maxsize=1)
def _load(path, revision):
    with np.load(path, allow_pickle=False) as f:
        return {
            k: f[k]
            for k in (
                "home",
                "destination",
                "mass",
                "region",
                "age",
                "zone",
                "purpose",
                "mode",
                "offsets",
                "person",
                "step",
                "depart",
                "arrive",
            )
        }


def population(folder):
    path = folder / "population.npz"
    return _load(path, path.stat().st_mtime_ns)


def resident(folder, person):
    try:
        p = population(folder)
        info = itinerary(p, person)
        previous = p["home"][person]
        for j, trip in enumerate(info["trips"], start=p["offsets"][person]):
            point = p["destination"][j]
            trip["directMetres"] = round(float(np.linalg.norm(point - previous)))
            previous = point
        return info
    except IndexError as exc:
        raise ValueError("Unknown synthetic resident") from exc
