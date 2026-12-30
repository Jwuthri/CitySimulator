"""Paired, locked full-day assessment. No outcome reads in forecast()."""

import json
from collections import defaultdict
from pathlib import Path
from statistics import mean, median
from tempfile import TemporaryDirectory

import numpy as np

from ..activity import archive
from ..gtfs.census import DATA, digest
from ..journeys import study as previous
from ..journeys.runner import training
from ..line11.forecast import load, seal
from ..shifts import metrics, supply, tickets
from . import baseline, behavior, calendar, demand, run, selection

HERE = Path(__file__).parent
REFERENCE = HERE / "reference"
MODELS = ["previous", "morning", "allDay", "adjusted", "rawDay"]


def code():
    files = [
        HERE / k
        for k in (
            "study.py",
            "paths.py",
            "run.py",
            "behavior.py",
            "calendar.py",
            "selection.py",
            "baseline.py",
            "events.json",
            "demand.py",
        )
    ]
    files.extend(
        [HERE.parent / "activity/population.py", previous.REFERENCE / "forecast.json"]
    )
    return {
        **previous.code(),
        **{str(p.relative_to(HERE.parent)): digest(p) for p in files},
    }


def freeze(folder, rows, hashes, p, stats, tmp, profiles):
    train = training()
    fit, factors = behavior.predict(rows, p, tmp, profiles, train)
    assert not {r["group"] for r in rows} & {t["group"] for t, _ in train}
    assert len({r["group"] for r in rows}) == len(rows)
    assert not {r["group"] for r in rows} & {
        k for r in rows for k in r.get("controls", {})
    }
    events = {}
    for m in profiles:
        with np.load(tmp / (m + "-paths.npz")) as f:
            events[m] = int(f["affected"])
    inputs = {k: digest(archive(k)) for k in ("emp.zip", "grid.zip", "bpe.zip")}
    inputs.update({k: digest(DATA / k) for k in ("flows.csv", "hourly.json")})
    return seal(
        folder,
        {
            "protocol": "Primary paired MAE on all eligible new groups vs locked morning rule. Official dates tested separately on unused outcome months. Growth subset requires net added stops and persistence.",
            "rows": rows,
            "sources": hashes,
            "code": code(),
            "inputs": inputs,
            "feeds": {m: supply.network(m)["sha"] for m in supply.FEEDS},
            "closures": events,
            "fit": fit,
            "factors": factors,
            "population": stats,
            "training": len(train),
        },
    )


def forecast(folder):
    if folder.exists():
        raise FileExistsError(folder)
    rows, hashes = selection.prepare()
    eligible = [r for r in rows if "base" in r]
    with TemporaryDirectory() as temp:
        tmp = Path(temp)
        baseline.morning(eligible, tmp)
        p, stats = demand.generate()
        run.run(rows, p, tmp)
        profiles = calendar.schedules(eligible + [r for r, y in training()])
        return freeze(folder, rows, hashes, p, stats, tmp, profiles)


def summary(scores):
    if not scores:
        return {"n": 0}
    errors = {k: [s["errors"][k] for s in scores] for k in MODELS}
    gains = np.subtract(errors["morning"], errors["adjusted"])
    interval = np.quantile(
        np.random.default_rng(63).choice(gains, (20000, len(gains))).mean(axis=1),
        [0.025, 0.975],
    )
    return {
        "n": len(scores),
        "wins": int((gains > 0).sum()),
        "mae": {k: mean(v) for k, v in errors.items()},
        "median": {k: median(v) for k, v in errors.items()},
        "zero": mean(abs(s["impact"]) for s in scores),
        "gain": float(gains.mean()),
        "interval": interval.tolist(),
    }


def calculate(rows, observations):
    groups = {"primary": [], "growth": [], "verified": [], "all": []}
    results = []
    for r in rows:
        s = metrics.evaluate(r, observations.get(r["end"], {}))
        results.append(s)
        if "impact" not in s:
            continue
        s["errors"] = {k: abs(r["pred"][k] - s["impact"]) for k in MODELS}
        groups["all"].append(s)
        if "opening" in r:
            groups["verified"].append(s)
        else:
            groups["primary"].append(s)
            if r["status"] == "Persistent" and r["added"] > 0:
                groups["growth"].append(s)
    return {"rows": results, "groups": {k: summary(v) for k, v in groups.items()}}


def study(folder=REFERENCE, blind=False):
    record, sha = load(folder)
    path = folder / "outcomes.json"
    results = None
    if not blind and path.exists():
        data = json.loads(path.read_bytes())
        results = calculate(record["rows"], data["observations"])
        if data["forecast"] != sha or data["results"] != results:
            raise ValueError("Results changed")
    return {"run": record, "sha": sha, "results": results}


def score(folder):
    record, sha = load(folder)
    if code() != record["code"]:
        raise ValueError("Forecast implementation changed")
    path = folder / "outcomes.json"
    if path.exists():
        return study(folder)["results"]
    permit = defaultdict(set)
    for r in record["rows"]:
        if "base" in r:
            permit[r["end"]].update([r["group"], *r["controls"]])
    obs, hashes = tickets.batches(permit)
    for k, v in hashes.items():
        if k in record["sources"] and record["sources"][k] != v:
            raise ValueError("Archive revision")
    results = calculate(record["rows"], obs)
    with path.open("x") as f:
        json.dump(
            {
                "forecast": sha,
                "observations": obs,
                "sources": hashes,
                "results": results,
            },
            f,
            allow_nan=False,
        )
    return results
