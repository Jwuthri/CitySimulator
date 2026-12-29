"""An extra outing can use a genuine free interval in a resident's day."""

import numpy as np
from scipy.spatial import cKDTree

from ..activity.sources import facilities
from .economy import costs


def opportunities(p, seed):
    # Sample one previously unmade shopping or leisure outing per available
    # adult. Reserve 45 minutes each way and one hour on site. Use only
    # time at home. Include people without any trips in their original diary.
    rng = np.random.default_rng(seed + 718)
    who = p["person"]
    start = np.full(len(p["mass"]), -1)
    for hour in rng.permutation([10, 13, 16, 18]):
        t = hour * 60
        away = ((p["depart"] < t + 150) & (p["arrive"] > t)) | (
            (p["purpose"] != 0) & (p["arrive"] <= t) & (np.roll(p["depart"], -1) > t)
        )
        present = np.bincount(who[away], minlength=len(start)) == 0
        start[(start < 0) & present] = t
    keep = np.flatnonzero((p["age"] > 0) & (start >= 0) & (p["joint"] < 0))
    home = p["home"][keep]
    places, kinds, _ = facilities()
    kind = rng.choice([3, 8], len(home))
    angle = rng.uniform(0, 2 * np.pi, len(home))
    radius = np.clip(rng.lognormal(8.15, 0.7, len(home)), 600, 14000)
    probe = home + np.column_stack([np.sin(angle), np.cos(angle)]) * radius[:, None]
    site = home.copy()
    for k in [3, 8]:
        tree = cKDTree(places[kinds == k])
        site[kind == k] = tree.data[tree.query(probe[kind == k])[1]]
    n = len(keep)
    sub = {
        k: p[k][keep]
        for k in ("age", "mass", "home", "income", "poverty", "owners", "cars")
    }

    def legs(x, y):
        return np.column_stack([x, y]).ravel()

    sub.update(
        person=np.repeat(np.arange(n), 2),
        purpose=legs(kind, np.zeros(n, int)),
        step=np.tile([0, 1], n),
        offsets=np.arange(n + 1) * 2,
        destination=np.stack([site, home], axis=1).reshape(-1, 2),
        joint=np.full(n, -1),
        household=np.arange(n),
        slot=np.full(2 * n, -1),
        mode=np.full(2 * n, 0),
        depart=legs(start[keep], start[keep] + 105),
        arrive=legs(start[keep] + 25, start[keep] + 130),
    )
    # Arrive +20 min is the latest acceptable time in the access router.
    return sub


def latent(day, routes, base, values=None, exposure=0, elasticity=0.65):
    # Competing activity / no-trip choice. A new rail journey qualifies only
    # to the extent that it increases the total chance of leaving home.
    a = np.arange(0, len(day["person"]), 2)
    if values is not None:
        price, volume, _ = costs(day, (a, a + 1), base, values, exposure)
    else:
        price, volume = 0, 1
    metres = np.linalg.norm(day["destination"][a] - day["home"], axis=1)
    outside = np.minimum(
        metres / 70, np.where(day["cars"] > 0, 9 + metres / 330, 12 + metres / 185)
    )

    def probability(r):
        # 18 min time budget and a 7 min logit scale, both assumptions.
        odds = np.exp((18 - outside) / 7) + np.exp((18 - r.minutes - price) / 7)
        return odds / (1 + odds)

    delta = np.maximum(0, probability(routes["feeder"]) - probability(routes["prior"]))
    return day["mass"] * np.minimum(0.33, elasticity * volume * delta)
