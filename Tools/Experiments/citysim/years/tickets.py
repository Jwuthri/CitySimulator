"""Classify the series before parsing numerical values. Never read a held-out value during fitting."""

import json
from collections import Counter, defaultdict
from datetime import date
from statistics import mean
from zipfile import ZipFile

from ..line11 import ROOT as SHARED
from ..line11.inputs import fetch
from ..line11.score import clean, outcome_rows, stamp
from . import HERE, RAW


def dates(y):
    return {
        date(y, 11, i).isoformat(): date(y, 11, i).weekday()
        for i in range(13, 31)
        if date(y, 11, i).weekday() < 5
    }


def aggregate(daily, y):
    picked = dates(y)
    results = {}
    for k, values in daily.items():
        groups = [[n for d, n in values.items() if picked[d] == i] for i in range(5)]
        if min(map(len, groups)) < 2 or len(values) < 0.8 * len(picked):
            continue
        results[k] = round(mean(mean(g) for g in groups), 3)
    return results


def read(y, allowed, rail=False):
    file = (
        SHARED / "raw" / f"ferre-{y}.zip"
        if rail
        else SHARED / "raw" / f"surface-{y}.zip"
        if y >= 2023
        else RAW / f"{y}.zip"
    )
    url = json.loads((HERE / "archives.json").read_text())[str(y)]
    if rail:
        from ..line11 import validation_url

        url = validation_url("ferre", y)
    sha = fetch(file, url)
    wanted = dates(y)
    daily = defaultdict(Counter)
    with ZipFile(file) as z:
        files = [
            f for f in z.namelist() if "T4_NB" in f.upper() or "S2_NB" in f.upper()
        ]
        if len(files) != 1:
            raise ValueError(files)
        it = outcome_rows(z, files[0])
        h = next(it)
        group = h.index("idzdc" if rail else "idgroupoflines")
        val = h.index("nbvald")
        day = h.index("jour")
        for row in it:
            if not row or row[day] is None:
                continue
            key = clean(row[group])
            if not allowed(key):
                continue
            d = stamp(row[day])
            if d not in wanted:
                continue
            raw = clean(row[val])
            if raw.isdigit():
                n = int(raw)
            elif "5" in raw and ("<" in raw or "moins" in raw.lower()):
                n = 2.5
            else:
                raise ValueError(raw)
            daily[key][d] += n
    return aggregate(daily, y), sha
