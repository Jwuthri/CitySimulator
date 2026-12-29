"""Expected weekday tours. Separate switching, extra outings and vehicle limits."""

from collections import Counter

import numpy as np
from scipy.special import expit

from ..tours.simulate import entries
from . import TARGETS
from .economy import costs
from .latent import latent


def parking(first, mode, weighted, capacity):
    load = np.bincount(first, weights=weighted * (mode == 2), minlength=len(capacity))
    scale = np.minimum(1, capacity / np.maximum(load, 1e-9))
    return np.where(mode == 2, scale[first], 1)


def fixed(day, travel, tour):
    # Multi-stop tours, linked escorts and children retain their original plans.
    mode = day["mode"].copy()
    mode[np.concatenate(tour)] = 0
    return entries({**day, "mode": mode}, travel)


def assign(
    day,
    tour,
    routes,
    net,
    largest,
    bus,
    spaces,
    retained,
    *,
    feed=True,
    extra=None,
    economy=None,
    exposure=0,
    elasticity=0.65,
):
    a, b = tour
    r = routes["feeder" if feed else "access"]
    map_ids = {k: i for i, k in enumerate(net.keys)}
    to = np.array([map_ids.get(k, -1) for k in largest.keys])
    available = np.isfinite(r.minutes)
    if np.any(available & ((to[r.first] < 0) | (to[r.last] < 0))):
        raise ValueError("Absent gate")
    prior = ((day["mode"][a] == 4).astype(float) + (day["mode"][b] == 4)) * 0.5
    duration = (
        (day["arrive"][a] - day["depart"][a]) + (day["arrive"][b] - day["depart"][b])
    ) * 0.5
    purpose = day["purpose"][a]
    mass = day["mass"][day["person"][a]]
    burden = np.zeros(len(a))
    multiplier = np.ones(len(a))
    free = None
    if economy:
        burden, multiplier, free = costs(day, tour, *economy, exposure)
    # Keep inertia around scheduled diary modes. Infeasible travel cannot
    # earn a boarding, even when a survey respondent used rail.
    preference = duration - r.minutes + 36 * (prior - 0.5) - burden
    share = expit(preference / 6)
    base = mass * multiplier
    normal = base * share
    normal *= parking(r.first, r.mode, normal, spaces)
    all_weight = normal
    out = retained.copy()
    for gate, kind, hour in [
        (r.first, purpose, r.out_hour),
        (r.last, day["purpose"][b], r.back_hour),
    ]:
        np.add.at(
            out,
            (to[gate[available]], kind[available], hour[available]),
            all_weight[available],
        )
    if not np.isclose(out.sum() - retained.sum(), 2 * all_weight.sum()):
        raise ValueError("Boarding imbalance")
    added = np.zeros(len(out))
    additional_modes = np.zeros((len(out), 4))
    if extra is not None:
        if not 0 <= elasticity <= 2:
            raise ValueError("Invalid trip elasticity")
        latent_day, opportunities = extra
        latent_path = opportunities["feeder"]
        weight = latent(
            latent_day, opportunities, *(economy or (None, None)), exposure, elasticity
        )
        ids = np.flatnonzero(weight > 0)
        f = to[latent_path.first[ids]]
        t = to[latent_path.last[ids]]
        if np.any((f < 0) | (t < 0)):
            raise ValueError("Unavailable induced gate")
        np.add.at(
            out,
            (f, latent_day["purpose"][2 * ids], latent_path.out_hour[ids]),
            weight[ids],
        )
        np.add.at(out, (t, np.zeros_like(t), latent_path.back_hour[ids]), weight[ids])
        np.add.at(added, f, weight[ids])
        np.add.at(additional_modes, (f, latent_path.mode[ids]), weight[ids])
        if not np.isclose(
            out.sum() - retained.sum(), 2 * (all_weight.sum() + added.sum())
        ):
            raise ValueError("Unpaired extra outing")

    def mix(mask):
        return np.bincount(r.mode, weights=all_weight * mask, minlength=4).tolist()

    diagnostics = {
        "tours": len(a),
        "eligible": int(available.sum()),
        "modes": (mix(1) + additional_modes.sum(0)).tolist(),
        "new": float(added.sum()),
        "switched": float((normal * (1 - prior)).sum()),
        "lost": float(((base - normal) * prior).sum()),
        "gates": {},
    }
    if free is not None:
        diagnostics["spend"] = float(np.average(free, weights=mass))
        diagnostics["pressure"] = float(np.average(multiplier, weights=mass))
    for key in TARGETS:
        if key not in map_ids:
            continue
        i = largest.keys.index(key)
        at = r.first == i
        counts = Counter()
        for line, v in zip(r.route[at & (r.mode == 3)], all_weight[at & (r.mode == 3)]):
            if v > 0:
                counts[bus.names[int(line)]] += float(v)
        diagnostics["gates"][key] = {
            "modes": (mix(at) + additional_modes[map_ids[key]]).tolist(),
            "new": float(added[map_ids[key]]),
            "routes": counts.most_common(4),
            "boardings": float(out[map_ids[key]].sum()),
        }
    return out, diagnostics
