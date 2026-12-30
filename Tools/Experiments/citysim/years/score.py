"""Verify the lock, then evaluate each group and its independent gate check."""

import json
from collections import defaultdict

from ..line11.forecast import load
from . import metrics, tickets


def calculate(rows, readings):
    scored = []
    groups = defaultdict(list)
    for row in rows:
        y = str(row["end"])
        result = metrics.assess(row, readings["surface" + y])
        groups[row["kind"]].append(result)
        pair = {"line": result}
        if row["kind"] != "shared":
            groups["primary"].append(result)
        if "station" in row:
            station = metrics.assess(row["station"], readings["rail" + y])
            pair["station"] = station
            if row["kind"] != "shared":
                groups["station"].append(station)
        scored.append(pair)
    return {
        "rows": scored,
        "groups": {k: metrics.summary(v) for k, v in groups.items()},
    }


def score(folder):
    from .forecast import code

    run, sha = load(folder)
    if run["code"] != code():
        raise ValueError("Forecast inputs or implementation changed")
    path = folder / "outcomes.json"
    if path.exists():
        return study(folder)["results"]
    readings = {}
    hashes = {}
    for rail in [False, True]:
        by_year = defaultdict(set)
        for r in run["rows"]:
            target = r.get("station") if rail else r
            if target and target["base"]:
                by_year[r["end"]].update([target["group"], *target["controls"]])
        for year, keys in sorted(by_year.items()):
            label = ("rail" if rail else "surface") + str(year)
            readings[label], hashes[label] = tickets.read(year, keys.__contains__, rail)
    results = calculate(run["rows"], readings)
    with path.open("x") as f:
        json.dump(
            {"sha": sha, "readings": readings, "sources": hashes, "results": results},
            f,
            allow_nan=False,
        )
    return results


def study(folder, blind=False):
    run, sha = load(folder)
    path = folder / "outcomes.json"
    results = None
    if not blind and path.exists():
        data = json.loads(path.read_bytes())
        results = calculate(run["rows"], data["readings"])
        if data["sha"] != sha or results != data["results"]:
            raise ValueError("Outcome record mismatch")
    return {"run": run, "sha": sha, "results": results}
