"""Source-specific loaders. One aggregate per day and station or bus line."""

import csv
import io
from collections import Counter, defaultdict
from datetime import date
from functools import lru_cache
from pathlib import Path
from zipfile import ZipFile

import numpy as np

from ..gtfs import compile_feed
from ..gtfs.census import digest
from ..gtfs.network import fold
from . import BUS_TEST, CONTROLS, GATES, ROOT, SOURCES


def fetch(file, url):
    if not file.exists():
        import shutil
        from urllib.request import urlopen

        file.parent.mkdir(parents=True, exist_ok=True)
        part = file.with_suffix(".part")
        with urlopen(url, timeout=300) as stream, part.open("wb") as out:
            shutil.copyfileobj(stream, out)
        with ZipFile(part) as z:
            if z.testzip():
                raise ValueError(f"Corrupt archive {file}")
        part.replace(file)
    return digest(file)


def prepare():
    hashes = {k: fetch(ROOT / "raw" / k, v) for k, v in SOURCES.items()}
    for folder, file in [("network", "paris-2023.zip"), ("design", "design.zip")]:
        if not (ROOT / folder).exists():
            compile_feed(ROOT / "raw" / file, ROOT / folder)
        import json

        if (
            json.loads((ROOT / folder / "manifest.json").read_text())["sha256"]
            != hashes[file]
        ):
            raise ValueError("Timetable hash mismatch")
    return hashes


def rows(z, file):
    with z.open(file) as f:
        sample = f.read(512)
    encoding = "utf16" if sample[:2] in (b"\xff\xfe", b"\xfe\xff") else "utf-8-sig"
    with io.TextIOWrapper(z.open(file), encoding=encoding, errors="replace") as stream:
        head = stream.readline()
        sep = max("\t;,", key=head.count)
        yield [fold(s.strip('"')) for s in head.strip().split(sep)]
        yield from csv.reader(stream, delimiter=sep)


@lru_cache(2000)
def day_key(value):
    v = value[:10].replace("/", "-").split("-")
    return date(*map(int, v if len(v[0]) == 4 else v[::-1]))


def sample_days(year):
    return [
        date(year, 11, i).isoformat()
        for i in range(13, 31)
        if date(year, 11, i).weekday() in (1, 2, 3)
    ]


def validations(archive, year, bus=False):
    days = set(sample_days(year))
    counts = defaultdict(Counter)
    labels = defaultdict(set)
    censored = 0
    with ZipFile(archive) as z:
        for file in z.namelist():
            name = Path(file).name.upper()
            if (
                not name.endswith((".TXT", ".CSV"))
                or "PROFIL" in name
                or "NB" not in name
            ):
                continue
            if any(s in name for s in ("_T1", "_T2", "_T3", "_S1")):
                continue
            stream = rows(z, file)
            header = next(stream)
            index = [
                header.index(k)
                for k in (
                    "jour",
                    "codestiftrns",
                    "codestifres",
                    "codestifligne" if bus else "idzdc",
                    "libelleligne" if bus else "libellearret",
                    "nbvald",
                )
            ]
            for row in stream:
                if not row:
                    continue
                stamp = day_key(row[index[0]].strip()).isoformat()
                if stamp not in days:
                    continue
                _, operator, network, key, label, raw = (row[i].strip() for i in index)
                if bus:
                    if operator != "100" or key not in BUS_TEST:
                        continue
                    key = "Bus " + key
                else:
                    if not key.isdigit():
                        continue
                    key = ("M" if operator == "100" and network == "110" else "R") + key
                if raw.isdigit():
                    value = int(raw)
                elif "5" in raw and ("<" in raw or "moins" in raw.lower()):
                    value = 2.5
                    censored += 1
                else:
                    raise ValueError(f"Unknown validation count {raw}")
                counts[key][stamp] += value
                labels[key].add(label)
    if not counts:
        raise ValueError(f"No daily data found in {archive}")
    return {
        k: {"days": dict(v), "labels": sorted(labels[k])} for k, v in counts.items()
    }, censored


def key(name):
    return ("R" if name in list(GATES)[17:] else "M") + str(GATES[name])


def mean(record, year):
    if set(record["days"]) != set(sample_days(year)):
        raise ValueError(f"Incomplete observations {record['labels']}")
    return float(np.mean(list(record["days"].values())))


def baseline():
    rail, cr = validations(ROOT / "raw/ferre-2023.zip", 2023)
    bus, cb = validations(ROOT / "raw/surface-2023.zip", 2023, True)
    result = {name: mean(rail[key(name)], 2023) for name in GATES}
    result.update({k: mean(v, 2023) for k, v in bus.items()})
    controls = {str(i): mean(rail["M" + str(i)], 2023) for i in CONTROLS}
    return result, controls, cr + cb


def profiles():
    hourly = defaultdict(lambda: np.zeros(24))
    with ZipFile(ROOT / "raw/ferre-2023.zip") as z:
        file = next(f for f in z.namelist() if "S2_PROFIL" in f)
        it = rows(z, file)
        next(it)
        for r in it:
            if r[5] == "JOHV" and r[1] == "110":
                h = int(r[6].split("H")[0]) % 24
                hourly[r[4]][h] += float(r[7].replace(",", "."))
    return {
        name: hourly[str(k)] / hourly[str(k)].sum()
        for name, k in GATES.items()
        if str(k) in hourly
    }
