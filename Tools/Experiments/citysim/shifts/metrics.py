"""Compare the same events, controls and effect definition across variants."""

from statistics import mean, median

from . import MODELS


def evaluate(case, counts):
    if "reason" in case:
        return {"reason": case["reason"]}
    if not counts.get(case["group"]):
        return {"reason": "Incomplete after window"}
    growth = [counts[k] / v for k, v in case["controls"].items() if counts.get(k)]
    if len(growth) < 4:
        return {"reason": "Too few comparison routes"}
    expected = case["base"] * median(growth)
    actual = counts[case["group"]]
    impact = actual / expected - 1
    return {
        "observed": actual,
        "without": expected,
        "impact": impact,
        "raw": actual / case["base"] - 1,
        "peers": len(growth),
        "errors": {k: abs(case["pred"][k] - impact) for k in MODELS},
    }


def summary(rows):
    scored = [r for r in rows if "impact" in r]
    if not scored:
        return {"n": 0}
    errors = {k: mean(r["errors"][k] for r in scored) for k in MODELS}
    change = errors["previous"] - errors["development"]
    gains = [r["errors"]["previous"] - r["errors"]["development"] for r in scored]
    loo = (
        [(sum(gains) - v) / (len(gains) - 1) for v in gains]
        if len(gains) > 1
        else gains
    )
    return {
        "n": len(scored),
        "mae": errors,
        "gain": change,
        "wins": sum(g > 0 for g in gains),
        "zero": mean(abs(r["impact"]) for r in scored),
        "median": {k: median(r["errors"][k] for r in scored) for k in MODELS},
        "omitOne": [min(loo), max(loo)],
    }


def aggregate(rows, panels):
    result = [evaluate(r, panels.get(r["end"], {})) for r in rows]
    pairs = list(zip(rows, result))
    groups = {
        "primary": summary([s for r, s in pairs if r["newArea"] and not r["shared"]]),
        "all": summary([s for r, s in pairs if not r["shared"]]),
        "persistent": summary(
            [s for r, s in pairs if r["status"] == "Persistent" and not r["shared"]]
        ),
        "recent": summary(
            [
                s
                for r, s in pairs
                if r["newArea"] and not r["shared"] and r["end"].startswith("2026")
            ]
        ),
    }
    return {"rows": result, "groups": groups}
