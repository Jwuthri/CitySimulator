"""Read the two held-out results only after a complete paired forecast is locked."""

import argparse
from collections import Counter
from pathlib import Path
from zipfile import ZipFile

import numpy as np

from ..gtfs.network import fold
from ..line11 import ROOT as OLD
from ..line11 import validation_url
from ..line11.forecast import canonical, load
from ..line11.inputs import fetch, sample_days
from ..line11.score import clean, outcome_rows, stamp
from . import MODEL, RAW, ROOT, SHARED, SIMPLE, TESTS, YEARS, targets

# Discovered during record linkage after freezing. Retain separate scores for
# the initially specified 100/110 and 800 codes. Some ID_ZDC fields are blank.
ADDITIONAL = {
    ("760", "490909"): ("M63284", "aeroportdorly"),
    ("761", "490907"): ("M478860", "villejuifgustavero"),
    ("762", "490775"): ("M490784", "saintdenispleyel"),
}


def verify(folder):
    run, sha = load(folder)
    if set(run["projects"]) != set(TESTS) or run["levels"] != [80, 95]:
        raise ValueError("Both projects and both intervals must be locked")
    expected = {MODEL, RAW, SIMPLE, *(a["name"] for a in run["agents"])}
    for project in TESTS:
        for year in YEARS:
            group = run["projects"][project][str(year)]
            if run["days"][str(year)] != sample_days(year):
                raise ValueError("Changed evaluation days")
            if [r["key"] for r in group["rows"]] != list(targets(project, year)):
                raise ValueError("Incomplete station list")
            for row in [*group["rows"], group["total"]]:
                if set(row["predictions"]) != expected:
                    raise ValueError("Missing comparator")
                for name, p in row["predictions"].items():
                    bounds = row["ranges"][name]
                    if not (
                        0
                        <= bounds["95"][0]
                        <= bounds["80"][0]
                        <= p
                        <= bounds["80"][1]
                        <= bounds["95"][1]
                        < float("inf")
                    ):
                        raise ValueError("Invalid forecast interval")
            for name in expected:
                total = sum(r["predictions"][name] for r in group["rows"])
                if not np.isclose(total, group["total"]["predictions"][name]):
                    raise ValueError("Inconsistent total")
    return run, sha


def collect(iterator, days, keys):
    fields = next(iterator)
    names = [
        "jour",
        "codestiftrns",
        "codestifres",
        "codestifarret",
        "libellearret",
        "idzdc",
        "nbvald",
    ]
    indices = [fields.index(k) for k in names]
    dates = set(days)
    daily = {k: Counter() for k in keys}
    provenance = {k: set() for k in keys}
    components = {k: {} for k in keys}
    extra = set()
    censored = 0
    for row in iterator:
        if not row or row[indices[0]] is None:
            continue
        day = stamp(row[indices[0]])
        if day not in dates:
            continue
        op, net, code, label, zone, v = [clean(row[i]) for i in indices[1:]]
        if op == "100" and net == "110":
            key = "M" + zone
        elif op == "800":
            key = "S" + zone
        elif op == net and (op, code.lstrip("0")) in ADDITIONAL:
            key, expected = ADDITIONAL[op, code.lstrip("0")]
            if fold(label) != expected or zone not in ("", "-1", "None", key[1:]):
                raise ValueError("Check Line 14 stop identity")
            extra.add(key)
        else:
            continue
        if key not in daily:
            continue
        if v.isdigit():
            value = int(v)
        elif "5" in v and ("<" in v or "moins" in v.lower()):
            value = 2.5
            censored += 1
        else:
            raise ValueError("Unknown count " + v)
        daily[key][day] += value
        source = f"{op}/{net}/{code} · {label}"
        provenance[key].add(source)
        components[key].setdefault(source, Counter())[day] += value
    return {
        key: {
            "days": dict(row),
            "sources": sorted(provenance[key]),
            "components": components[key],
            "additional": key in extra,
            "actual": sum(row.values()) / len(dates) if set(row) == dates else None,
            "missing": sorted(dates - row.keys()),
        }
        for key, row in daily.items()
    }, censored


def observe(year, days, keys):
    url = validation_url("ferre", year)
    path = OLD / "raw" / f"ferre-{year}.zip"
    sha = fetch(path, url)
    with ZipFile(path) as z:
        (file,) = [f for f in z.namelist() if "T4_NB" in f and not f.endswith("/")]
        data, small = collect(outcome_rows(z, file), days, keys)
    return data, {"url": url, "sha256": sha, "file": file, "censored": small}


def interval_score(bounds, actual, level):
    lower, upper = bounds
    return (
        upper - lower + 2 / (1 - level / 100) * max(lower - actual, actual - upper, 0)
    )


def metrics(pairs, name):
    paired = [(row, obs) for row, obs in pairs if obs is not None]
    if not paired:
        return {"n": 0}
    denom = sum(v for _, v in paired)
    error = np.array([row["predictions"][name] - v for row, v in paired])
    absolute = float(np.abs(error).sum())
    score = {
        "n": len(paired),
        "wape": absolute / denom if denom else None,
        "mae": absolute / len(paired),
        "bias": float(error.sum()),
        "observed": denom,
    }
    for level in (80, 95):
        samples = [(r["ranges"][name][str(level)], v) for r, v in paired]
        score[str(level)] = {
            "hits": sum(a <= v <= b for (a, b), v in samples),
            "width": sum(b - a for (a, b), _ in samples) / len(samples),
            "score": sum(interval_score(bounds, v, level) for bounds, v in samples)
            / len(samples),
        }
    return score


def compare(run, records):
    groups = {}
    all_pairs = []
    original = []
    identified = []
    totals = []
    names = run["projects"]["Line 14"]["2024"]["total"]["predictions"]

    def summaries(pairs):
        return {n: metrics(pairs, n) for n in names}

    for project, years in run["projects"].items():
        groups[project] = {}
        for year, group in years.items():
            pairs = [
                (row, records[year][row["key"]]["actual"]) for row in group["rows"]
            ]
            all_pairs.extend(pairs)
            for r, v in pairs:
                rec = records[year][r["key"]]
                if not rec["additional"]:
                    original.append((r, v))
                if project != "RER E" or any(
                    s.startswith("800/805/") for s in rec["sources"]
                ):
                    identified.append((r, v))
            total = (
                None if any(v is None for _, v in pairs) else sum(v for _, v in pairs)
            )
            totals.append((group["total"], total))
            groups[project][year] = {"scores": summaries(pairs), "total": total}
    return {
        "groups": groups,
        "pooled": summaries(all_pairs),
        "original": summaries(original),
        "identified": summaries(identified),
        "totals": summaries(totals),
        "new": summaries([(r, v) for r, v in all_pairs if r["key"] not in SHARED]),
        "shared": summaries([(r, v) for r, v in all_pairs if r["key"] in SHARED]),
    }


def score(folder):
    run, sha = verify(folder)
    records = {}
    files = {}
    for year in YEARS:
        y = str(year)
        print(f"Scoring {year}", flush=True)
        keys = [k for p in TESTS for k in targets(p, year)]
        records[y], files[y] = observe(year, run["days"][y], keys)
        for k, v in records[y].items():
            print(y, k, v["actual"], v["sources"], v["missing"], flush=True)
    results = compare(run, records)
    if load(folder)[1] != sha:
        raise ValueError("Forecast changed during scoring")
    data = {"forecast": sha, "records": records, "files": files, **results}
    tmp = folder / "outcomes.part"
    tmp.write_bytes(canonical(data))
    tmp.replace(folder / "outcomes.json")
    print(results["pooled"][MODEL])
    return data


if __name__ == "__main__":
    cli = argparse.ArgumentParser()
    cli.add_argument("--folder", type=Path, default=ROOT / "study")
    score(cli.parse_args().folder)
