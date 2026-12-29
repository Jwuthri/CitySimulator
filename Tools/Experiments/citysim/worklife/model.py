"""Paired tram demand simulations using a common travel choice model."""

import numpy as np
from scipy.special import expit

from ..access.economy import costs
from ..activity import REGIONS
from ..activity.population import origins
from .population import attendance, employment
from .supply import route


def purchasing_power(p, start, macro, c, growth=None):
    """Adapt the Access budget to regional shares and local changes in real income."""
    head = p["household"][p["person"][start]]
    income = p["income"][head]
    poverty = p["poverty"][head]
    shares = c["shares"]
    income_index = 1 if growth is None else growth[head] / c["deflator"]
    # Use the projected local cost shares once. Payroll changes are already
    # deflated to base-year purchasing power. Return cash in current euros.
    essentials = shares["food"] + shares["housing"] + shares["travel"] + 0.12 * poverty
    base = np.maximum(0.15, 1 - essentials)
    remaining = np.maximum(0.08, income_index - essentials)
    free = income * c["deflator"] * remaining
    kind = p["purpose"][start]
    discretionary = np.isin(kind, [3, 5, 6, 8, 9])
    mix = np.where(
        kind == 9,
        shares["meals"] / 0.09,
        np.where(kind == 8, shares["leisure"] / 0.084, 1),
    )
    spend = np.clip(remaining / base * mix, 0.35, 1.8) ** 0.55
    # Elasticity with respect to a change in discretionary purchasing power.
    return free, np.where(discretionary, spend, 1)


def market(p, nets):
    ids, times, rail = route(p, origins(p), *nets)
    tour = p["tour"][ids]
    selected, rev = np.unique(tour, return_inverse=True)
    who = p["person"][ids]
    duration = p.get("duration", p["arrive"] - p["depart"])[ids]
    prior = np.isin(p["mode"][ids], [3, 4]).astype(float)
    # Same 36-minute inertia and 6-minute scale as Access, counting tram
    # and rail diary travel as public transport. Tram boardings are per leg.
    # Inertia applies to switching modes, never to switching between
    # public routes. Competing rail service is fixed at 2023 levels.
    utility = np.minimum(duration + 36 * (prior - 0.5), rail)
    utility = np.minimum(utility, np.where(prior == 1, duration, np.inf))
    return {
        "ids": ids,
        "who": who,
        "times": times,
        "utility": utility,
        "selected": selected,
        "rev": rev,
    }


def inputs(p, market, macro, c, *, basket=True, growth=None, rate=None, days=None):
    t = market["selected"]
    a, b = p["start"][t], p["end"][t]
    burden, demand, free = costs(p, (a, b), macro, macro["values"])
    if basket:
        updated, spend = purchasing_power(p, a, macro, c, growth)
        burden *= np.clip(6000 / updated, 2, 14) / np.clip(6000 / free, 2, 14)
        demand = np.where(np.isin(p["purpose"][a], [3, 5, 6, 8, 9]), spend, demand)
    w = market["who"]
    rev = market["rev"]
    work = p["work"][t][rev]
    presence = (
        np.ones((5, len(w)))
        if rate is None
        else attendance(work, rate[w], c["days"] if days is None else days)
    )
    weight = p["mass"][w] * demand[rev] * presence
    return (
        market["utility"] - burden[rev] - market["times"],
        weight,
        work,
        p["region"][w],
    )


def estimate(args, baseline, factors=None):
    utility, weight, work, ring = args
    variants = []
    for scale in (6, 5, 7):
        trips = expit(utility / scale)
        raw = weight @ trips.T
        # The pre-project validation-to-trip ratio is held fixed across
        # network states. Contemporary scenarios also retain this ratio.
        if np.min(raw[:, 0]) <= 0:
            raise ValueError("No baseline demand")
        multiplier = (
            np.asarray(baseline) / raw[:, 0]
            if factors is None
            else np.asarray(factors[str(scale)])
        )
        post = multiplier * raw[:, 1]
        variants.append((post, multiplier, scale))
        if scale == 6:
            calibrated = trips[1] * (weight.T @ multiplier) / 5
            detail = {
                "origin": {
                    label: float(calibrated[ring == i].sum())
                    for i, label in enumerate(REGIONS)
                },
                "commute": float(calibrated[work].sum()),
                "raw": raw.mean(0).tolist(),
                "before": (raw[:, 0] * multiplier).tolist(),
            }
    main = variants[0][0]
    return dict(
        prediction=main.tolist(),
        mean=float(main.mean()),
        sensitivity=[float(row.mean()) for row, _, _ in variants],
        factors={str(s): m.tolist() for _, m, s in variants},
        **detail,
    )


def experiment(p, updated, nets, base, macro, c, factors=None):
    rate, growth = employment(updated, c)
    if factors is not None:
        routed = market(updated, nets)

        def scenario(**changes):
            options = {"rate": rate, "growth": growth}
            options.update(changes)
            return estimate(inputs(updated, routed, macro, c, **options), base, factors)

        return {
            "latest": scenario(),
            "office": scenario(days=0),
            "three": scenario(days=3),
            "squeeze": scenario(growth=growth * 0.95),
            "noGrowth": scenario(growth=np.full_like(growth, c["deflator"])),
        }
    old = market(p, nets)
    result = {"flat": {"prediction": base, "mean": float(np.mean(base))}}
    result["economic"] = estimate(inputs(p, old, macro, c, basket=False), base)
    result["basket"] = estimate(inputs(p, old, macro, c), base)
    new = market(updated, nets)
    for key, changes in [
        ("jobs", {}),
        ("hybrid", {"rate": rate}),
        ("full", {"rate": rate, "growth": growth}),
    ]:
        result[key] = estimate(inputs(updated, new, macro, c, **changes), base)
    return result
