"""Fixed calendar and identities. No access to a test archive in the training reader."""

from collections import Counter, defaultdict
from datetime import date
from zipfile import ZipFile

from ..history.score import ALIASES
from ..line11.inputs import day_key, rows
from . import DATA, GATES, METRO, TARGETS


def dates(year):
    return {
        date(year, 11, i)
        for i in range(13, 31)
        if date(year, 11, i).weekday() in (1, 2, 3)
    }


def read(path, year, *, training):
    if training != (year == 2016) or path.name != f"ferre-{year}.zip":
        raise ValueError("Wrong validation vintage")
    days = dates(year)
    daily = defaultdict(Counter)
    ids = defaultdict(set)
    with ZipFile(path) as z:
        files = [name for name in z.namelist() if "S2_NB" in name.upper()]
        if len(files) != 1:
            raise ValueError("Check S2 file")
        it = rows(z, files[0])
        head = next(it)
        if head[0] != "jour" or head[-1] != "nbvald" or len(head) != 8:
            raise ValueError("Check counts schema")
        for day, op, network, stop, label, area, _, value in it:
            d = day_key(day)
            if d not in days:
                continue
            code = (stop.strip(), label.strip())
            if op == "100" and network == "110":
                key = ALIASES.get(code, "M" + area.strip())
            elif op == "800":
                key = "S" + area.strip()
            else:
                continue
            if training and key in TARGETS:
                continue
            if not training and key not in TARGETS:
                continue
            if (
                key in GATES
                and stop.strip()
                != {"S72396": "1203", "S426083": "1205", "S426093": "1206"}[key]
            ):
                raise ValueError("Check tram-train IDs")
            if key == METRO and "LAC" not in label.upper():
                raise ValueError("Check Line 8")
            value = value.strip()
            if value.isdigit():
                n = int(value)
            elif "5" in value and ("<" in value or "moins" in value.lower()):
                n = 2.5
            else:
                raise ValueError(value)
            daily[key][d] += n
            ids[key].add(code)
    return {
        k: {
            "values": [counts.get(d) for d in sorted(days)],
            "ids": sorted([list(x) for x in ids[k]]),
        }
        for k, counts in daily.items()
    }


def training_counts(net):
    data = read(DATA / "ferre-2016.zip", 2016, training=True)
    counts = {}
    for i, k in enumerate(net.keys):
        if k not in data or net.distance[i] > 32 or net.departures[i] < 20:
            continue
        v = data[k]["values"]
        if None not in v and sum(v) / len(v) > 100:
            counts[k] = sum(v) / len(v)
    if TARGETS.keys() & counts.keys() or len(counts) < 350:
        raise ValueError("Check training panel")
    return counts
