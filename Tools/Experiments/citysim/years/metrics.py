"""Group-relative effects and coverage. Inputs in validations per weekday."""

from math import ceil
from statistics import mean, median


def width(controls, prior, base):
    # Historical placebo shocks around the median. No target outcomes.
    ratios = [
        base[k] / prior[k]
        for k in controls
        if prior.get(k, 0) >= 50 and base.get(k, 0) >= 50
    ]
    if len(ratios) < 20:
        return None
    mid = median(ratios)
    residuals = sorted(abs(r / mid - 1) for r in ratios)
    return residuals[ceil(0.8 * (len(residuals) + 1)) - 1]


def assess(row, actual):
    if not row.get("base"):
        return {"reason": "Missing baseline coverage"}
    key = row["group"]
    if not actual.get(key):
        return {"reason": "Missing outcome coverage"}
    ratios = [actual[k] / v for k, v in row["controls"].items() if actual.get(k)]
    if len(ratios) < 4:
        return {"reason": "Fewer than four reporting peers"}
    growth = median(ratios)
    ref = row["base"] * growth
    impact = actual[key] / ref - 1
    error = abs(row["prediction"] - impact)
    deviation = row["width"]
    return {
        "observed": actual[key],
        "without": ref,
        "impact": impact,
        "error": error,
        "raw": actual[key] / row["base"] - 1,
        "reporting": len(ratios),
        "hit": None if deviation is None else error <= deviation,
        "difference": actual[key] - ref,
        "forecastError": abs(row["point"] - actual[key]),
        "controlSpread": [
            actual[key] / (row["base"] * r) - 1 for r in [max(ratios), min(ratios)]
        ],
    }


def summary(rows):
    scores = [r for r in rows if "error" in r]
    if not scores:
        return {"n": 0}
    covered = [r["hit"] for r in scores if r["hit"] is not None]
    return {
        "n": len(scores),
        "mae": mean(r["error"] for r in scores),
        "median": median(r["error"] for r in scores),
        "zero": mean(abs(r["impact"]) for r in scores),
        "wins": sum(r["error"] < abs(r["impact"]) for r in scores),
        "coverage": mean(covered) if covered else None,
        "bands": len(covered),
        "wape": sum(r["forecastError"] for r in scores)
        / sum(r["observed"] for r in scores),
    }
