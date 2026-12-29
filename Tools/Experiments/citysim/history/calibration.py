"""Fit weekday behavior to EGT and gate choice to spatial folds of older stations."""

from itertools import product

import numpy as np
from scipy.optimize import least_squares

from ..activity import PURPOSES, REGIONS
from ..activity.forecast import exposures
from ..activity.population import origins
from ..benchmark.calibrate import regression
from ..benchmark.network import CENTER
from .demand import POPULATION, TRIPS


def balance(p):
    """Fit one survey expansion factor per household on pre-extension travel only."""
    heads, group = np.unique(p["household"], return_inverse=True)
    ring = p["region"][heads]
    if not np.array_equal(ring[group], p["region"]):
        raise ValueError("Household straddles regions")
    resident = np.bincount(group, p["mass"])
    classes = np.array([0, 1, 2, 3, 3, 2])[p["mode"]]
    totals = np.bincount(
        4 * group[p["person"]] + classes,
        p["mass"][p["person"]],
        minlength=len(heads) * 4,
    ).reshape(-1, 4)
    factor = np.empty(len(heads))
    diagnostics = []
    for r, label in enumerate(REGIONS):
        pick = ring == r
        mass = resident[pick]
        # Trip rates, not totals, prevent a size bias toward large households.
        rates = totals[pick] / mass[:, None]
        target = TRIPS[r] / POPULATION[r]
        centred = rates - target

        def weights(beta, mass=mass, x=centred):
            w = np.exp(np.clip(x @ beta, -3, 2.3))
            return w * (mass.sum() / (w @ mass))

        def residual(beta, mass=mass, x=centred, target=target, weights=weights):
            return ((mass * weights(beta)) @ x) / mass.sum() / target

        fit = least_squares(residual, np.zeros(4), bounds=(-3.0, 3.0))
        if not fit.success or np.max(np.abs(fit.fun)) > 0.01:
            raise ValueError(f"Insufficient household mix for {label}")
        w = weights(fit.x)
        factor[pick] = w
        diagnostics.append(
            {
                "region": label,
                "before": (mass @ rates).tolist(),
                "after": ((mass * w) @ rates).tolist(),
                "targets": TRIPS[r].tolist(),
                "coefficients": fit.x.tolist(),
                "effective": float(w.sum() ** 2 / (w @ w)),
                "households": len(mass),
            }
        )
    return p["mass"] * factor[group], diagnostics


def alternatives(day, travel, mass):
    """Valid boarding hours and fastest onward path for each candidate entry."""
    rail = np.flatnonzero(day["mode"] == 4)
    i, first = travel.gates(origins(day)[rail])
    j, last = travel.gates(day["destination"][rail])
    hour = ((day["depart"][rail, None] + first) // 60).astype(int) % 24
    runs = travel.s.hourly[i, hour]
    onward = travel.s.minutes[i[:, :, None], j[:, None, :]]
    onward[i[:, :, None] == j[:, None, :]] = np.inf
    onward = (onward + last[:, None, :]).min(2)
    onward[(runs == 0) | (first > 55) | (last.min(1)[:, None] > 55)] = np.inf
    if not np.isfinite(onward).any(1).all():
        raise ValueError("Rail trip without a feasible gate")
    wait = np.clip(60 / np.maximum(1, runs), 1, 25)
    cells = (i * len(PURPOSES) + day["purpose"][rail, None]) * 24 + hour
    return {
        "cells": cells,
        "mass": mass[day["person"][rail]],
        "onward": onward,
        "access": first,
        "wait": wait,
        "gates": len(travel.s.net.keys),
    }


def allocate(options, access, wait, temperature):
    cost = options["onward"] + access * options["access"] + wait * options["wait"]
    if temperature == 0:
        probability = cost.argmin(1)[:, None] == np.arange(cost.shape[1])
    else:
        probability = np.exp(-(cost - cost.min(1)[:, None]) / temperature)
        probability /= probability.sum(1)[:, None]
    weights = probability * options["mass"][:, None]
    shape = (options["gates"], len(PURPOSES), 24)
    return np.bincount(
        options["cells"].ravel(), weights.ravel(), minlength=np.prod(shape)
    ).reshape(shape)


def design(land, demand):
    if demand is None:
        return land
    x = exposures(demand)
    return np.concatenate([land, np.broadcast_to(x, (len(land), *x.shape))], axis=2)


def folds(xy):
    # Hold out contiguous sectors of the city instead of random adjacent stops.
    dx, dy = (xy - CENTER).T
    return (np.arctan2(dx, dy) % (2 * np.pi) * 5 / (2 * np.pi)).astype(int)


def errors(x, y, sector):
    prediction = np.empty_like(y, dtype=float)
    for k in range(5):
        test = sector == k
        if not test.any():
            raise ValueError("Empty spatial fold")
        prediction[test] = np.mean(
            [regression(a[~test], y[~test])[0](a[test]) for a in x], axis=0
        )
    return np.log(prediction / y)


def fit(options, land, ids, y, sector):
    # Include the incumbent deterministic rule in the same search.
    trials = []
    for params in [
        (1.0, 1.0, 0.0),
        *product((0.75, 1.25, 2.0), (0.5, 1.0, 2.0), (1.5, 4.0, 8.0)),
    ]:
        predictors = design(land, allocate(options, *params))
        loss = float(np.sqrt(np.mean(errors(predictors[:, ids], y, sector) ** 2)))
        trials.append({"params": list(params), "loss": loss})
    return min(trials, key=lambda t: t["loss"])["params"], trials
