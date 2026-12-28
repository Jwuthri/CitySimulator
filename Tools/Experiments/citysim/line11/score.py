"""Read observed outcomes only after checking the archived predictions."""

import argparse
import io
from collections import Counter, defaultdict
from datetime import datetime
from functools import lru_cache
from pathlib import Path
from statistics import median
from zipfile import ZipFile

from ..gtfs.network import fold
from . import ROOT, validation_url
from .forecast import canonical, load
from .inputs import fetch, key, mean, rows

# Métro-only stop codes. ID_ZDC 426280 also covers the pre-existing RER E.
METRO_CODES = {
    "490763": "Serge Gainsbourg",
    "490765": "Romainville-Carnot",
    "490767": "Montreuil - Hôpital",
    "490769": "La Dhuys",
    "490771": "Coteaux Beauclair",
    "490773": "Rosny-Bois-Perrier",
}


def outcome_rows(z, file):
    if file.lower().endswith(".xlsx"):
        from openpyxl import load_workbook

        book = load_workbook(io.BytesIO(z.read(file)), read_only=True, data_only=True)
        try:
            if len(book.worksheets) != 1:
                raise ValueError("Check additional outcome sheets")
            data = iter(book.active.values)
            yield [fold(k) for k in next(data)]
            yield from data
        finally:
            book.close()
    else:
        yield from rows(z, file)


@lru_cache(2048)
def stamp(day):
    if isinstance(day, datetime):
        return day.date().isoformat()
    for fmt in ("%Y-%m-%d", "%d/%m/%Y", "%d/%m/%y"):
        try:
            return datetime.strptime(day.strip(), fmt).date().isoformat()
        except ValueError:
            pass
    raise ValueError("Unrecognized date " + str(day))


def clean(v):
    return str(v).strip().removesuffix(".0")


def collect(it, s, year, bus):
    header = next(it)
    ix = [
        header.index(k)
        for k in (
            "jour",
            "codestiftrns",
            "codestifres",
            "codestifligne" if bus else "codestifarret",
            "libelleligne" if bus else "libellearret",
            "idgroupoflines" if bus else "idzdc",
            "nbvald",
        )
    ]
    expected = {key(n)[1:]: n for n in s["legacy"]}
    expected.update({k: "control " + k for k in s["controls"]})
    dates = set(s["dates"][str(year)])
    daily = defaultdict(Counter)
    labels = defaultdict(set)
    small = 0
    for row in it:
        if not row or row[ix[0]] is None:
            continue
        day = stamp(row[ix[0]])
        if day not in dates:
            continue
        _, operator, network, code, label, area, value = [clean(row[i]) for i in ix]
        if operator != "100":
            continue
        if bus:
            name = "Bus " + code.lstrip("0")
            if name not in s["targets"] or network != "100":
                continue
        else:
            if network != "110":
                continue
            name = METRO_CODES.get(code, expected.get(area))
            if not name:
                continue
        if value.isdigit():
            count = int(value)
        elif "5" in value and ("<" in value or "moins" in value.lower()):
            count = 2.5
            small += 1
        else:
            raise ValueError(f"Unknown count {value}")
        daily[name][day] += count
        labels[name].add(label)
    return {
        k: {"days": dict(v), "labels": sorted(labels[k])} for k, v in daily.items()
    }, small


def observations(s, year):
    records = {}
    files = {}
    for kind in ("ferre", "surface"):
        url = validation_url(kind, year)
        path = ROOT / "raw" / f"{kind}-{year}.zip"
        sha = fetch(path, url)
        with ZipFile(path) as z:
            matches = [f for f in z.namelist() if "T4_NB" in f and not f.endswith("/")]
            if len(matches) != 1:
                raise ValueError("Check outcome archive format")
            data, small = collect(
                outcome_rows(z, matches[0]), s, year, kind == "surface"
            )
            files[kind] = {
                "file": matches[0],
                "sha256": sha,
                "url": url,
                "small": small,
            }
            records.update(data)
    return records, files


def metrics(pred, actual, keys):
    observed = sum(actual[k] for k in keys)
    total = sum(pred[k] for k in keys)
    absolute = sum(abs(pred[k] - actual[k]) for k in keys)
    return {
        "total": total,
        "observed": observed,
        "bias": total - observed,
        "wape": absolute / observed,
        "mae": absolute / len(keys),
    }


def control_panel(s, tables):
    panel = [
        k
        for k in s["controls"]
        if all(
            set(records.get("control " + k, {}).get("days", {}))
            == set(s["dates"][str(year)])
            for year, records in tables.items()
        )
    ]
    if len(panel) < len(s["controls"]) * 0.75:
        raise ValueError("Insufficient complete comparison stations")
    return panel


def compare(s, records, year, panel):
    required = s["targets"] + ["control " + k for k in panel]
    absent = set(required) - records.keys()
    if absent:
        raise ValueError(f"Missing outcomes for {absent}")
    actual = {k: mean(records[k], year) for k in required}
    growth = median(actual["control " + k] / s["controls"][k] for k in panel)
    groups = {
        "new": s["new"],
        "legacy": s["legacy"],
        "bus": ["Bus " + x for x in s["lines"]],
    }
    predictions = {
        "Ensemble": s["ensemble"][str(year)]["package"]["forecast"],
        **{
            t["agent"]["name"]: t["outputs"][str(year)]["package"]["forecast"]
            for t in s["agents"]
        },
        "Simple baseline": s["naive"],
    }
    scores = {
        name: {g: metrics(pred, actual, keys) for g, keys in groups.items()}
        for name, pred in predictions.items()
    }
    effect = {k: actual[k] - growth * s["counts"][k] for k in s["legacy"]}
    return {
        "actual": actual,
        "control_ratio": growth,
        "panel": panel,
        "adjusted": effect,
        "scores": scores,
        "records": records,
    }


def score(folder):
    s, sha = load(folder)
    results = {}
    tables, sources = {}, {}
    for year in (2024, 2025):
        print(f"Reading {year}", flush=True)
        tables[year], sources[year] = observations(s, year)
    panel = control_panel(s, tables)
    for year, records in tables.items():
        results[str(year)] = dict(compare(s, records, year, panel), files=sources[year])
        print(results[str(year)]["scores"]["Ensemble"], flush=True)
    if load(folder)[1] != sha:
        raise ValueError("Forecast changed while scoring")
    path = folder / "outcomes.json"
    tmp = path.with_suffix(".part")
    tmp.write_bytes(canonical({"forecast": sha, "years": results}))
    tmp.replace(path)
    return results


if __name__ == "__main__":
    cli = argparse.ArgumentParser()
    cli.add_argument("--folder", type=Path, default=ROOT / "study")
    score(cli.parse_args().folder)
