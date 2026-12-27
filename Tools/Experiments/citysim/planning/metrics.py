"""Paired effects on journeys, with regional and scenario uncertainty."""

import numpy as np
from scipy.stats import t

FAIL = 14400


def summary(m, case, sample, baseline, trial):
    weight = m.weight
    factor = weight / 3600
    groups = np.zeros((100, 4))
    peaks = []
    for j, (a, b) in enumerate(zip(baseline, trial)):
        before, after = a[:, 0], b[:, 0]
        depart = m.plans[j].requests[sample[j], j] // 1000
        delta = np.where(before < 0, FAIL, before) - np.where(after < 0, FAIL, after)
        groups[:, 0] += np.bincount(depart, weights=delta, minlength=100) * factor
        groups[:, 1] += np.bincount(depart, minlength=100) * weight
        groups[:, 2] += np.bincount(depart[delta > 0], minlength=100) * weight
        groups[:, 3] += np.bincount(depart[delta < 0], minlength=100) * weight

        def count(mask):
            return int(np.count_nonzero(mask)) * weight

        peaks.append(
            {
                "hours": float(delta.sum()) * factor,
                "waiting": float((a[:, 1] - b[:, 1]).sum()) * factor,
                "faster": count(delta > 0),
                "slower": count(delta < 0),
                "requests": len(a) * weight,
                "gained": count((before < 0) & (after >= 0)),
                "lost": count((before >= 0) & (after < 0)),
                "denied": [count(x[:, 3] > 0) for x in (a, b)],
                "missed": [count(x[:, 2] > 0) for x in (a, b)],
                "crowded": [count(x[:, 4] >= 900) for x in (a, b)],
                "unserved": [count(x[:, 0] < 0) for x in (a, b)],
                "trip_hours": [
                    float(np.where(x[:, 0] < 0, FAIL, x[:, 0]).sum()) * factor
                    for x in (a, b)
                ],
            }
        )
    combined = {k: np.sum([x[k] for x in peaks], axis=0).tolist() for k in peaks[0]}
    combined["paris"] = float(groups[75, 0])
    combined["suburbs"] = combined["hours"] - combined["paris"]
    cost = combined["gained"] - combined["lost"]
    combined["penalties"] = [combined["hours"] + x * cost for x in (-1, 0, 1)]
    combined["byhome"] = {
        str(i): [round(float(row[0]), 3), *map(int, row[1:])]
        for i, row in enumerate(groups)
        if row[1]
    }
    combined["peaks"] = peaks
    return combined


def training(results, goal="commute"):
    vals = [results[x] for x in ("base", "growth", "rain")]
    hours = [x["hours"] for x in vals]
    mean = sum(hours) / 3
    weakest = min(hours)
    paris = min(x["paris"] for x in vals)
    suburbs = min(x["suburbs"] for x in vals)
    # Deduct a local loss from the risk-adjusted benefit.
    score = 0.65 * mean + 0.35 * weakest + min(0, paris) + min(0, suburbs)
    # Alternative priorities affect acquisition and ranking, never raw time saved.
    if goal == "suburbs":
        score += sum(x["suburbs"] for x in vals) / 3
    elif goal == "access":
        score += sum(x["gained"] - x["lost"] for x in vals) / 3
    elif goal == "connections":
        score += sum(x["missed"][0] - x["missed"][1] for x in vals) / 6
    elif goal != "commute":
        raise ValueError("Unknown goal")
    return {"mean": mean, "worst": weakest, "score": score}


def uncertainty(results):
    trials = [r for k, r in sorted(results.items()) if k.startswith("draw")]
    if len(trials) < 2:
        raise ValueError("At least two independent stress draws required")
    values = np.array([r["hours"] for r in trials])
    mean = float(values.mean())
    half = float(
        t.ppf(0.975, len(trials) - 1) * values.std(ddof=1) / np.sqrt(len(trials))
    )
    protected = all(
        min(x["paris"], x["suburbs"], x["hours"]) >= 0 for x in results.values()
    )
    success = int((values > 0).sum())
    return {
        "low": mean - half,
        "high": mean + half,
        "mean": mean,
        "worst": float(values.min()),
        "n": len(values),
        "wins": success,
        "passes": bool(protected and mean > half and results["sat"]["hours"] >= 0),
    }
