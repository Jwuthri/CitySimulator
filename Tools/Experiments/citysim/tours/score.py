"""Read test counts only after verifying the forecast. No outcome adjustment."""

import json
import math
from collections import Counter, defaultdict
from pathlib import Path
from zipfile import ZipFile

import numpy as np

from ..activity import RAIL, archive
from ..gtfs.census import digest
from ..line11.forecast import canonical, load
from ..line11.inputs import day_key, fetch, rows
from . import DATES, MODELS, SHARED, targets

TESTS = {
    "opening": ("ferre-2020.zip", "S2", RAIL + "e6bcf4c994951fc086e31db6819a3448"),
    "spring": ("ferre-2021.zip", "S1", RAIL + "e35b9ec0a183a8f2c7a8537dd43b124c"),
}


def verify(folder):
    r, sha = load(folder)
    if r["dates"] != DATES or set(r["stations"]) != set(DATES):
        raise ValueError("Holdout windows changed")
    if {f for f in r["sources"] if f.startswith("ferre")} != {"ferre-2019.zip"}:
        raise ValueError("Unexpected ticket archive")
    for window, stations in r["stations"].items():
        if set(stations) != set(targets(window)) or set(stations) & set(r["controls"]):
            raise ValueError("Incomplete or overlapping station selection")
        for key, record in stations.items():
            if record["shared"] != (key in SHARED):
                raise ValueError("Shared station mismatch")
            for model in MODELS:
                lo, hi = record[model]["range80"]
                if not 0 <= lo <= record[model]["daily"] <= hi < math.inf:
                    raise ValueError("Invalid range")
    return r, sha


def gate(stop, label, zone):
    # Both test files misassign the Clichy–Saint-Ouen gates to Porte de
    # Clichy. IDFM S2 2022 and S2 2023 list code 1229 with corrected area
    # 72126. Keep the distinct code 689 at Porte de Clichy on both lines.
    if stop == "1229":
        if label.strip() != "CLICHY ST-OUEN" or zone.strip() not in {"71545", "72126"}:
            raise ValueError("Review Saint-Ouen station codes")
        return "M72126"
    return "M" + zone.strip()


def collect(path, window, controls):
    tag = TESTS[window][1]
    dates = DATES[window]
    keep = set(targets(window)) | set(controls)
    amounts = defaultdict(Counter)
    ids = defaultdict(set)
    with ZipFile(path) as z:
        files = [f for f in z.namelist() if tag + "_NB" in f.upper()]
        if len(files) != 1:
            raise ValueError("Check IDFM semester file")
        stream = rows(z, files[0])
        head = next(stream)
        if (
            head[:5]
            != ["jour", "codestiftrns", "codestifres", "codestifarret", "libellearret"]
            or head[-1] != "nbvald"
        ):
            raise ValueError("Check IDFM count schema")
        for date, op, net, stop, label, zone, _, v in stream:
            if (op, net) != ("100", "110"):
                continue
            k = gate(stop, label, zone)
            if k not in keep:
                continue
            day = day_key(date).isoformat()
            if day not in dates:
                continue
            if v.isdigit():
                value = int(v)
            elif "5" in v and ("<" in v or "moins" in v.lower()):
                value = 2.5
            else:
                raise ValueError(v)
            amounts[k][day] += value
            ids[k].add(f"{op}/{net}/{stop} {label.strip()}")
    return {
        k: {"daily": [v[date] for date in dates], "ids": sorted(ids[k])}
        for k, v in amounts.items()
        if set(v) == set(dates)
    }


def metrics(stations, actual, keys):
    observed = np.array([actual[k] for k in keys])
    row = {"observed": float(observed.sum())}
    for model in MODELS:
        predicted = np.array([stations[k][model]["daily"] for k in keys])
        abs_error = np.abs(predicted - observed)
        inside = 0
        for key in keys:
            lo, hi = stations[key][model]["range80"]
            inside += int(lo <= actual[key] <= hi)
        row[model] = {
            "predicted": float(predicted.sum()),
            "wape": float(abs_error.sum() / observed.sum()),
            "mae": float(abs_error.mean()),
            "inside80": inside,
        }
    return row


def compare(r, records):
    output = {}
    for w, dates in DATES.items():
        rows = records[w]
        for v in rows.values():
            if len(v["daily"]) != len(dates) or min(v["daily"]) < 0 or not v["ids"]:
                raise ValueError("Incomplete date coverage")
        actual = {k: sum(row["daily"]) / len(dates) for k, row in rows.items()}
        if any(actual.get(k, 0) <= 0 for k in targets(w)):
            raise ValueError(f"Missing {w} targets {set(targets(w)) - set(actual)}")
        controls = sorted(set(rows) & set(r["controls"]))
        if len(controls) < 0.8 * len(r["controls"]):
            raise ValueError("Incomplete comparison market")
        index = sum(actual[k] for k in controls) / sum(
            r["controls"][k] for k in controls
        )
        output[w] = {
            "market": index,
            "controls": len(controls),
            "means": {k: actual[k] for k in targets(w)},
        }
        for name, shared in [("new", False), ("shared", True)]:
            keys = [k for k in targets(w) if (k in SHARED) == shared]
            output[w][name] = metrics(r["stations"][w], actual, keys)
    return output


def score(folder):
    run, sha = verify(folder)
    data = {"forecast": sha, "sources": {}, "observations": {}}
    for w, (name, _, url) in TESTS.items():
        path = archive(name)
        data["sources"][name] = {"url": url, "sha256": fetch(path, url)}
        data["observations"][w] = collect(path, w, run["controls"])
    data["scores"] = compare(run, data["observations"])
    file = folder / "outcomes.json"
    raw = canonical(data)
    if not file.exists():
        with file.open("xb") as f:
            f.write(raw)
    elif file.read_bytes() != raw:
        raise ValueError("Score already exists with different observations")
    return data


def study(folder, blind=False):
    run, sha = verify(folder)
    data = None
    if not blind and (folder / "outcomes.json").exists():
        data = json.loads((folder / "outcomes.json").read_bytes())
        if data["forecast"] != sha or data["scores"] != compare(
            run, data["observations"]
        ):
            raise ValueError("Check outcomes against the locked predictions")
    root = Path(__file__).parent.parent
    matches = all(
        (root / f).exists() and digest(root / f) == v for f, v in run["code"].items()
    )
    return {"run": run, "sha": sha, "scores": data, "matches": matches}
