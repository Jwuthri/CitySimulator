"""Open post-change validation windows only after checking the complete lock."""

import json
from collections import defaultdict

from ..line11.forecast import load
from . import metrics, tickets


def score(folder):
    from .forecast import code

    record, sha = load(folder)
    if record["code"] != code():
        raise ValueError("Forecast implementation changed")
    path = folder / "outcomes.json"
    if path.exists():
        return study(folder)["results"]
    permit = defaultdict(set)
    for r in record["rows"]:
        if "base" in r:
            permit[r["end"]].update([r["group"], *r["controls"]])
    observations, sources = tickets.batches(permit)
    for k, source in sources.items():
        if k in record["tickets"] and record["tickets"][k] != source:
            raise ValueError("Ticket archive revision")
    results = metrics.aggregate(record["rows"], observations)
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
    path = folder / "outcomes.json"
    results = None
    if path.exists() and not blind:
        saved = json.loads(path.read_bytes())
        results = metrics.aggregate(run["rows"], saved["observations"])
        if saved["forecast"] != sha or saved["results"] != results:
            raise ValueError("Outcome mismatch")
    return {"run": run, "sha": sha, "results": results}
