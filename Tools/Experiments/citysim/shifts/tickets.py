"""Outcome-independent selection, fixed weekday windows and strict coverage."""

import csv
import json
import shutil
from collections import Counter, defaultdict
from contextlib import contextmanager
from datetime import date
from statistics import mean
from urllib.request import urlopen
from zipfile import ZipFile

from ..gtfs.census import digest
from ..line11 import ROOT as ARCHIVE
from ..line11.inputs import fetch
from ..line11.score import clean, outcome_rows, stamp
from ..years import HERE as YEARS
from . import ROOT


def dates(key):
    year, month = int(key[:4]), int(key[4:])
    a, b = {1: (12, 30), 3: (10, 28), 6: (2, 20), 9: (10, 28)}[month]
    return [
        date(year, month, d)
        for d in range(a, b + 1)
        if date(year, month, d).weekday() < 5
    ]


def average(key, counter):
    window = dates(key)
    weekdays = [
        [
            counter[d.isoformat()]
            for d in window
            if d.weekday() == i and d.isoformat() in counter
        ]
        for i in range(5)
    ]
    if min(map(len, weekdays)) < 2 or sum(map(len, weekdays)) < 0.8 * len(window):
        return None
    return round(mean(mean(g) for g in weekdays), 4)


def quarter(key):
    return key[:4], (int(key[4:]) - 1) // 3 + 1


@contextmanager
def records(year, q):
    if year == "2026":
        slug = {1: "1er", 2: "2eme"}[q]
        path = ROOT / f"{slug}.csv"
        url = f"https://data.iledefrance-mobilites.fr/api/explore/v2.1/catalog/datasets/validations-reseau-surface-nombre-validations-par-jour-{slug}-trimestre/exports/csv"
        if not path.exists():
            tmp = path.with_suffix(".part")
            with urlopen(url, timeout=300) as f, tmp.open("wb") as out:
                shutil.copyfileobj(f, out)
            tmp.replace(path)
        with path.open(encoding="utf-8-sig") as f:
            it = csv.reader(f, delimiter=";")
            yield digest(path), [k.replace("_", "") for k in next(it)], it
    else:
        file = ARCHIVE / f"raw/surface-{year}.zip"
        sha = fetch(file, json.loads((YEARS / "archives.json").read_bytes())[year])
        with ZipFile(file) as z:
            (member,) = [f for f in z.namelist() if f"T{q}_NB_" in f]
            it = outcome_rows(z, member)
            yield sha, next(it), it


def extract(keys, permit):
    (source,) = set(map(quarter, keys))
    daily = {k: defaultdict(Counter) for k in keys}
    wanted = {d.isoformat(): k for k in keys for d in dates(k)}
    with records(*source) as (sha, h, it):
        h = ["idgroupoflines" if k == "idgroupofligne" else k for k in h]
        d, g, v = [h.index(k) for k in ("jour", "idgroupoflines", "nbvald")]
        for row in it:
            if not row or not row[d]:
                continue
            when = stamp(row[d])
            if when not in wanted:
                continue
            key = wanted[when]
            group = clean(row[g])
            if group not in permit[key]:
                continue
            raw = clean(row[v])
            if raw.isdigit():
                value = int(raw)
            elif "5" in raw and ("<" in raw or "moins" in raw.lower()):
                value = 2.5
            else:
                raise ValueError(raw)
            daily[key][group][when] += value
    return {
        k: {g: avg for g, c in m.items() if (avg := average(k, c)) is not None}
        for k, m in daily.items()
    }, sha


def batches(permit):
    byquarter = defaultdict(list)
    for k in permit:
        byquarter[quarter(k)].append(k)
    hashes = {}
    levels = {}
    for keys in byquarter.values():
        panel, sha = extract(keys, permit)
        levels.update(panel)
        hashes.update(dict.fromkeys(keys, sha))
    return levels, hashes


def training(cases, pools):
    allowed = defaultdict(set)
    held = {r["group"] for r in cases}
    for r in cases:
        k = r["start"]
        allowed[k].update(set(pools[r["end"]]) - held)
        allowed[k].add(r["group"])
    return dict(allowed)
