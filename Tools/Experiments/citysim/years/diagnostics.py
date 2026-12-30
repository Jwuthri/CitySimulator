"""Post-score diagnostics, kept outside the locked comparison."""

import json
from math import ceil
from statistics import median

from . import metrics, tickets


def historical_band(pairs):
    # A chronological replay. Use only earlier scored projects when setting
    # a common error radius. No model selection or prediction changes.
    history = [
        v["error"]
        for row, v in pairs
        if row["end"] < 2025 and "error" in v and row["kind"] != "shared"
    ]
    later = [
        v["error"]
        for row, v in pairs
        if row["end"] == 2025 and "error" in v and row["kind"] != "shared"
    ]
    if len(history) < 9 or not later:
        return None
    width = sorted(history)[ceil(0.8 * (1 + len(history))) - 1]
    return {
        "earlier": len(history),
        "later": len(later),
        "width": width,
        "covered": sum(e <= width for e in later),
    }


def checks(data):
    pairs = [
        (row, s["line"])
        for row, s in zip(data["run"]["rows"], data["results"]["rows"], strict=True)
    ]
    stable = [s for r, s in pairs if r["kind"] in ("tram", "pattern")]
    return {"replay": historical_band(pairs), "stable": metrics.summary(stable)}


def context(folder, sha):
    path = folder / "context.json"
    if path.exists():
        return
    series = {}
    previous = None
    for y in range(2015, 2026):
        current, _ = tickets.read(y, lambda k: k.startswith("A") and k[1:].isdigit())
        ratios = (
            []
            if previous is None
            else [
                current[k] / v for k, v in previous.items() if v >= 50 and k in current
            ]
        )
        series[y] = {
            "reporting": len(current),
            "sum": round(sum(current.values())),
            "growth": median(ratios) - 1 if ratios else None,
            "pairs": len(ratios),
        }
        previous = current
    path.write_text(json.dumps({"sha": sha, "series": series}))
