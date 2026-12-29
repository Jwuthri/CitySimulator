"""Read test years only after verifying the frozen design and forecast digest."""

import json
import math
from pathlib import Path

from ..activity import RAIL
from ..gtfs.census import digest
from ..line11.forecast import canonical, load
from ..line11.inputs import fetch
from . import DATA, GATES, METRO, MODELS, TARGETS, TRAIN
from .forecast import PROTOCOL
from .tickets import dates, read

TESTS = {
    2018: RAIL + "e1ef1b42c0e0ff7ea62ac76937ff0a60",
    2017: RAIL + "2ac7b336c2e7be2586f20bd8f298ab29",
}


def verify(folder):
    r, sha = load(folder)
    if (
        r["protocol"] != PROTOCOL
        or set(r["stations"]) != set(TARGETS)
        or r["economy"]["month"] != "2016-10"
    ):
        raise ValueError("Changed evaluation or economic vintage")
    if r["controls"].keys() & TARGETS.keys() or set(r["sources"]) != set(TRAIN) | {
        "emp.zip",
        "bpe.zip",
        "paris-2023.zip",
        "roads.npz",
    }:
        raise ValueError("Unexpected label or source")
    if (
        r["sources"]["ferre-2016.zip"]["sha256"]
        != "e3b5e5546f9b10d5dda06e94a56f3eb7ea0a46604dcf34924577650f35be63ae"
    ):
        raise ValueError("Unexpected baseline validation file")
    for k, row in r["stations"].items():
        if row["name"] != TARGETS[k]:
            raise ValueError("Changed gate")
        for m in MODELS:
            lo, hi = row[m]["range80"]
            if not 0 < lo <= row[m]["point"] <= hi < math.inf:
                raise ValueError("Invalid prediction")
    return r, sha


def evaluate(r, observations):
    result = {}
    if set(observations) != {str(y) for y in TESTS}:
        raise ValueError("Missing test year")
    for year, data in observations.items():
        actual = {}
        for key in TARGETS:
            if key not in data:
                raise ValueError(f"Missing station {year}/{key}")
            row = data[key]
            v = [x for x in row["values"] if x is not None]
            if (
                not row["ids"]
                or len(row["values"]) != len(dates(int(year)))
                or len(v) < 0.75 * len(row["values"])
                or not 0 <= min(v) <= max(v) < math.inf
                or not sum(v) > 0
            ):
                raise ValueError(f"Missing coverage {year}/{key}")
            actual[key] = sum(v) / len(v)
        metrics = {}
        for name, keys in [("t11", list(GATES)), ("line8", [METRO])]:
            metrics[name] = {}
            for m in MODELS:
                predicted = [r["stations"][k][m] for k in keys]
                obs = [actual[k] for k in keys]
                errors = [p["point"] - o for p, o in zip(predicted, obs)]
                absolute = sum(map(abs, errors))
                metrics[name][m] = {
                    "wape": absolute / sum(obs),
                    "mae": absolute / len(obs),
                    "bias": sum(errors) / sum(obs),
                    "inside80": sum(
                        p["range80"][0] <= o <= p["range80"][1]
                        for p, o in zip(predicted, obs)
                    ),
                }
        result[year] = {"actual": actual, "metrics": metrics}
    return result


def score(folder):
    r, sha = verify(folder)
    data = {"forecast": sha, "sources": {}, "observations": {}}
    for year, url in TESTS.items():
        name = f"ferre-{year}.zip"
        path = DATA / name
        data["sources"][name] = {"url": url, "sha256": fetch(path, url)}
        data["observations"][str(year)] = read(path, year, training=False)
    data["scores"] = evaluate(r, data["observations"])
    path = folder / "outcomes.json"
    raw = canonical(data)
    if not path.exists():
        with path.open("xb") as f:
            f.write(raw)
    elif raw != path.read_bytes():
        raise ValueError("Existing scores differ")
    return data


def study(folder, blind=False):
    run, sha = verify(folder)
    scores = scenarios = audit = None
    if not blind:
        for name in ("outcomes", "scenarios", "audit"):
            file = folder / f"{name}.json"
            if not file.exists():
                continue
            data = json.loads(file.read_bytes())
            if data["forecast"] != sha:
                raise ValueError("Different forecast")
            if name == "outcomes":
                if data["scores"] != evaluate(run, data["observations"]):
                    raise ValueError("Invalid scores")
                scores = data
            elif name == "scenarios":
                scenarios = data
            else:
                audit = data
    root = Path(__file__).parent.parent
    matches = all(
        (root / k).is_file() and digest(root / k) == v for k, v in run["code"].items()
    )
    return {
        "run": run,
        "sha": sha,
        "scores": scores,
        "scenarios": scenarios,
        "audit": audit,
        "matches": matches,
    }
