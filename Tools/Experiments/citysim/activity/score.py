"""Reveal the 2022 outcomes only after checking a paired forecast."""

import json
import math
from pathlib import Path

import numpy as np

from ..gtfs.census import digest
from ..line11.forecast import canonical, load
from ..line11.inputs import fetch, sample_days
from . import RAIL, TARGETS, archive
from .tickets import validations

URL = RAIL + "2a6afefb59a0ccd657ba46962c96d90b"
MODELS = ("current", "activity")


def valid_clock(values):
    return len(values) == 24 and min(values) >= 0 and math.isclose(sum(values), 1)


def verify(folder):
    run, sha = load(folder)
    if (
        set(run["stations"]) != set(TARGETS)
        or run["test_days"] != sample_days(2022)
        or run["train_days"] != sample_days(2021)
    ):
        raise ValueError("Incomplete extension study")
    for key, (line, name) in TARGETS.items():
        row = run["stations"][key]
        if (row["line"], row["name"]) != (line, name):
            raise ValueError("Incorrect extension")
        for m in MODELS:
            prediction = row[m]
            if not valid_clock(prediction["hours"]):
                raise ValueError("Invalid forecast profile")
            for level in ("80", "95"):
                low, high = prediction["ranges"][level]
                if not 0 < low <= prediction["daily"] <= high < math.inf:
                    raise ValueError("Invalid prediction interval")
    return run, sha


def identify(op, net, label, zone):
    if (op, net) == ("100", "110") and "M" + zone in TARGETS:
        return "M" + zone


def metrics(run, records, keys):
    actual = np.array([records[k]["actual"] for k in keys])
    result = {"observed": float(actual.sum())}
    for m in MODELS:
        pred = [run["stations"][k][m] for k in keys]
        point = np.array([row["daily"] for row in pred])
        delta = point - actual
        tv = [
            np.abs(np.array(row["hours"]) - records[k]["hours"]).sum() / 2
            for row, k in zip(pred, keys)
        ]
        coverage = {}
        for level in ("80", "95"):
            coverage[level] = sum(
                int(p["ranges"][level][0] <= v <= p["ranges"][level][1])
                for p, v in zip(pred, actual)
            )
        result[m] = {
            "predicted": float(point.sum()),
            "wape": float(np.abs(delta).sum() / actual.sum()),
            "mae": float(np.abs(delta).mean()),
            "tv": float(np.mean(tv)),
            "inside": coverage,
        }
    return result


def compare(run, records):
    if set(records) != set(TARGETS):
        raise ValueError("Missing station or incomplete ticket data")
    for k, v in records.items():
        if (
            len(v["days"]) != len(run["test_days"])
            or min(v["days"]) <= 0
            or sum(v["days"]) / len(v["days"]) != v["actual"]
            or not valid_clock(v["hours"])
        ):
            raise ValueError(f"Check observations for {k}")
        if not v["labels"] or any(
            identify(op, net, label, zone) != k
            for op, net, _, label, zone in v["labels"]
        ):
            raise ValueError("Unexpected gate identity")
    return {
        line: metrics(
            run,
            records,
            [k for k, (route, _) in TARGETS.items() if route == line or line == "all"],
        )
        for line in ("all", "4", "12")
    }


def score(folder):
    run, sha = verify(folder)
    path = archive("ferre-2022.zip")
    source = fetch(path, URL)
    records = validations(path, 2022, identify)
    result = {
        "forecast": sha,
        "source": URL,
        "sha256": source,
        "observations": records,
        "scores": compare(run, records),
    }
    output = folder / "outcomes.json"
    data = canonical(result)
    if output.exists():
        if output.read_bytes() != data:
            raise ValueError("Conflicting score already exists")
    else:
        with output.open("xb") as f:
            f.write(data)
    return result


def study(folder, blind=False):
    run, sha = verify(folder)
    path = folder / "outcomes.json"
    scores = None
    if not blind and path.is_file():
        scores = json.loads(path.read_bytes())
        if scores["forecast"] != sha or scores["scores"] != compare(
            run, scores["observations"]
        ):
            raise ValueError("Outcomes do not match this forecast")
    root = Path(__file__).parent.parent
    return {
        "run": run,
        "sha": sha,
        "result": scores,
        "sourcesMatch": all(
            (root / f).exists() and digest(root / f) == sha
            for f, sha in run["code"].items()
        ),
    }
