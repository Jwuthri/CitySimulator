"""Fit the regional model, then learn extension effects on Line 11 only."""

import numpy as np

from ..line11.agents import AGENTS
from . import CALIBRATION, MODEL, RAW, SHARED, SIMPLE

LEVELS = (80, 95)
DRAWS = 16384
SEED = 114014
# November 2023 airport passengers from Groupe ADP.
AIR_TRAFFIC = {"Orly": 2233879, "CDG": 5106426}


def wape(pred, actual):
    return float(np.abs(np.asarray(pred) - actual).sum() / np.sum(actual))


def regression(x, y):
    """Regularized log demand and exact leave-one-row residuals at fixed scaling."""
    mu = x.mean(0)
    scale = x.std(0).clip(0.01)

    def design(rows):
        return np.column_stack((np.ones(len(rows)), (rows - mu) / scale))

    features = design(x)
    penalty = np.diag([0.0] + [12.0] * x.shape[1])
    inverse = np.linalg.solve(features.T @ features + penalty, features.T)
    coefficient = inverse @ np.log(y)
    leverage = np.sum(inverse.T * features, axis=1)
    errors = (np.log(y) - features @ coefficient) / (1 - leverage)
    return lambda z: np.exp(design(z) @ coefficient), errors


def regional(networks, features, counts):
    """Estimate three behavioral scenarios from established 2023 station areas."""
    pre = networks[2023]
    keep = [
        i
        for i, k in enumerate(pre.keys)
        if k in counts
        and counts[k] > 100
        and pre.distance[i] < 24
        and pre.departures[i] >= 20
    ]
    keys = np.array(pre.keys)[keep]
    y = np.array([counts[k] for k in keys])
    codes = np.array([k[0] for k in keys])
    # Exclude central interchanges when defining the simple comparator.
    medians = {
        c: float(np.median(y[(codes == c) & (pre.distance[keep] >= 5)]))
        for c in ("S", "M")
    }
    mean = {}
    for year in networks:
        mean[year] = {}
    loo = []
    for j, _ in enumerate(AGENTS):
        predict, residual = regression(features[2023][j, keep], y)
        loo.append(residual)
        for year, net in networks.items():
            for k, v in zip(net.keys, predict(features[year][j])):
                mean[year].setdefault(k, []).append(float(v))
    rms = {
        c: float(np.sqrt(np.mean(np.mean(loo, axis=0)[codes == c] ** 2)))
        for c in medians
    }
    simple = {
        c: float(np.sqrt(np.mean(np.log(y[codes == c] / medians[c]) ** 2)))
        for c in medians
    }
    return mean, {
        "stations": len(keep),
        "simple_rms": simple,
        "median": medians,
        "log_rms": rms,
    }


def inputs(net, mean, counts, key, year):
    i = net.keys.index(key)
    hub = net.other[i] > 0 or net.lines[i] > 1
    # Shared stops keep their previously measured base. Model the incremental
    # effect in the same gate family, even when it is negative.
    old = counts[key] if key in SHARED else 0.0
    new = np.array(mean[year][key])
    if key in SHARED:
        new -= mean[2023][key]
    if key == "M63284":
        new += (
            (counts["R73596"] + counts["R73699"])
            * AIR_TRAFFIC["Orly"]
            / AIR_TRAFFIC["CDG"]
        )
    adoption = np.array([a["adoption"] if year == 2024 else 1 for a in AGENTS])
    return old, new * adoption, np.array([1.0, float(year == 2024), float(hub)])


def fit(x, raw, actual):
    # Pool November 2024 and 2025 with weak priors toward unchanged response.
    # Each agent learns a common scale, first-year adjustment and interchange lift.
    penalty = np.diag([1.0, 2.0, 2.0])
    return np.linalg.solve(x.T @ x + penalty, x.T @ np.log(actual[:, None] / raw))


def calibrate(keys, x, raw, actual):
    keys = np.asarray(keys)
    if set(keys) != set(CALIBRATION) or any(
        np.sum(keys == k) != 2 for k in CALIBRATION
    ):
        raise ValueError("Require exactly two observations for each Line 11 station")
    if not np.all(np.isfinite(actual) & (actual > 0)) or not np.all(
        np.isfinite(raw) & (raw > 0)
    ):
        raise ValueError("Invalid training values")
    held = np.empty_like(raw, dtype=float)
    for k in CALIBRATION:
        # Both years for the held station must stay out of its scale fit.
        test = keys == k
        beta = fit(x[~test], raw[~test], actual[~test])
        held[test] = raw[test] * np.exp(x[test] @ beta)
    losses = np.mean(np.log(held / actual[:, None]) ** 2, axis=0)
    weights = 1 / np.maximum(0.01, losses)
    weights /= weights.sum()
    fitted = fit(x, raw, actual)
    # Equal-weight out-of-fold residuals avoid learning error bars on fitted values.
    cv = held.mean(1)
    residual = np.log(actual / cv)
    return {
        "coefficients": fitted.tolist(),
        "weights": weights.tolist(),
        "raw_wape": wape(raw.mean(1), actual),
        "cv_wape": wape(cv, actual),
        "fit_wape": wape((raw * np.exp(x @ fitted)) @ weights, actual),
        "agent_cv": [wape(pred, actual) for pred in held.T],
        "cv_forecast": cv.tolist(),
        "held": held.tolist(),
        "log_rms": {
            MODEL: float(np.sqrt(np.mean(residual**2))),
            RAW: float(np.sqrt(np.mean(np.log(actual / raw.mean(1)) ** 2))),
            **{a["name"]: float(np.sqrt(v)) for a, v in zip(AGENTS, losses)},
        },
    }


def predict(net, mean, counts, model, prior, key, year):
    old, raw, x = inputs(net, mean, counts, key, year)
    adjusted = np.maximum(0, old + raw * np.exp(x @ model["coefficients"]))
    point = float(adjusted @ model["weights"])
    if point <= 0 or not np.isfinite(point):
        raise ValueError("Invalid gate forecast")
    points = {
        MODEL: point,
        RAW: float(max(0, old + raw.mean())),
        SIMPLE: old or prior["median"][key[0]],
        **{a["name"]: float(p) for a, p in zip(AGENTS, adjusted)},
    }
    # 6 training stations and one opening cannot identify a cross-project variance.
    # Blend with historical errors, increasing their weight for domain shifts.
    transfer = key.startswith("S") or key == "M63284" or key in SHARED
    fraction = 0.70 if transfer else 0.25
    sigma = {}
    for name, p in points.items():
        if name == SIMPLE:
            sigma[name] = 0.15 if old else prior["simple_rms"][key[0]]
            continue
        sigma2 = (1 - fraction) * model["log_rms"][name] ** 2 + fraction * prior[
            "log_rms"
        ][key[0]] ** 2
        if old:
            # The measured 2023 portion has less forecast uncertainty than new demand.
            fraction_new = min(1, abs(p - old) / max(p, 1))
            sigma2 = 0.15**2 + sigma2 * fraction_new**2
        elif key == "M63284":
            sigma2 += 0.35**2
        if name == MODEL:
            sigma2 += np.var(adjusted) / point**2
        sigma[name] = float(np.sqrt(sigma2))
    i = net.keys.index(key)
    route = "14" if key.startswith("M") else "E"
    trains = net.service[route, key]
    if not trains:
        raise ValueError(f"Missing planned service for {key} in {year}")
    return {
        "key": key,
        "base": old,
        "predictions": points,
        "sigma": sigma,
        "transfer": transfer,
        "departures": trains,
        "feeders": int(net.connectors[i]),
        "hub": bool(x[2]),
    }


def bands(draws):
    return {
        str(level): np.quantile(draws, [0.5 - level / 200, 0.5 + level / 200]).tolist()
        for level in LEVELS
    }


def uncertainty(rows, seed):
    """A shared normal shock conservatively retains correlation in project totals."""
    rng = np.random.default_rng(seed)
    common = rng.standard_normal(DRAWS)
    totals = {k: np.zeros(DRAWS) for k in rows[0]["predictions"]}
    for row in rows:
        z = np.sqrt(0.35) * common + np.sqrt(0.65) * rng.standard_normal(DRAWS)
        row["ranges"] = {}
        for name, point in row["predictions"].items():
            draws = point * np.exp(row["sigma"][name] * z)
            row["ranges"][name] = bands(draws)
            totals[name] += draws
    return {
        "base": sum(t["base"] for t in rows),
        "predictions": {
            name: sum(t["predictions"][name] for t in rows) for name in totals
        },
        "ranges": {name: bands(draws) for name, draws in totals.items()},
    }
