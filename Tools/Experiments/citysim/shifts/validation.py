"""Report paired raw and calibrated changes for the second sample."""

import json
from statistics import mean, median

from ..line11.forecast import load
from . import MODELS, followup, metrics


def calculate(rows, observations):
    results = []
    keys = (*MODELS, "previousFit", "developmentFit")
    for row in rows:
        value = metrics.evaluate(row, observations.get(row["end"], {}))
        if "impact" in value:
            for k in keys:
                value["errors"][k] = abs(row["pred"][k] - value["impact"])
        results.append(value)

    def group(items):
        valid = [s for s in items if "errors" in s]
        if not valid:
            return {"n": 0}
        mae = {k: mean(v["errors"][k] for v in valid) for k in keys}
        return {
            "n": len(valid),
            "mae": mae,
            "median": {k: median(v["errors"][k] for v in valid) for k in keys},
            "wins": sum(
                v["errors"]["development"] < v["errors"]["previous"] for v in valid
            ),
            "fitWins": sum(
                v["errors"]["developmentFit"] < v["errors"]["previousFit"]
                for v in valid
            ),
            "zero": mean(abs(v["impact"]) for v in valid),
        }

    return {
        "rows": results,
        "groups": {
            "primary": group(results),
            "persistent": group(
                [s for s, r in zip(results, rows) if r["status"] == "Persistent"]
            ),
        },
    }


def score(folder):
    run, sha = load(folder)
    path = folder / "outcomes.json"
    if run["code"] != followup.code():
        raise ValueError("Follow-up code changed")
    if path.exists():
        return study(folder)["results"]
    observations, sources = followup.collect(
        [r for r in run["rows"] if "base" in r], after=True
    )
    for k, v in sources.items():
        if k in run["sources"] and v != run["sources"][k]:
            raise ValueError("Changed archive")
    results = calculate(run["rows"], observations)
    payload = json.dumps(
        {
            "forecast": sha,
            "sources": sources,
            "observations": observations,
            "results": results,
        },
        allow_nan=False,
    )
    with path.open("x") as f:
        f.write(payload)
    return results


def study(folder, blind=False):
    run, sha = load(folder)
    results = None
    if not blind and (folder / "outcomes.json").exists():
        d = json.loads((folder / "outcomes.json").read_bytes())
        results = calculate(run["rows"], d["observations"])
        if d["forecast"] != sha or results != d["results"]:
            raise ValueError("Follow-up result mismatch")
    return {"run": run, "sha": sha, "results": results}
