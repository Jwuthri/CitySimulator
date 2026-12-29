"""Post-score sensitivity. Never drop low counts or change the primary result."""

from collections import Counter
from statistics import median
from zipfile import ZipFile

from ..gtfs.census import digest
from ..line11.forecast import canonical
from ..line11.inputs import day_key, rows
from . import DATA, GATES, MODELS
from .score import study


def summary(run, series):
    dates = sorted(set.intersection(*(set(series[k]) for k in GATES)))
    if not dates:
        raise ValueError("No common reporting days")
    volume = {k: [series[k][d] for d in dates] for k in GATES}
    out = {"days": len(dates), "fromDate": dates[0], "toDate": dates[-1]}
    for name, fn in (("mean", lambda a: sum(a) / len(a)), ("median", median)):
        actual = {k: fn(v) for k, v in volume.items()}
        wape = {
            m: sum(abs(run["stations"][k][m]["point"] - v) for k, v in actual.items())
            / sum(actual.values())
            for m in MODELS
        }
        out[name] = {"actual": actual, "wape": wape}
    return out


def audit(folder):
    data = study(folder)
    obs = data["scores"]["observations"]
    extra = {"forecast": data["sha"], "periods": {}}
    for y in obs:
        panel = {k: Counter() for k in GATES}
        source = DATA / f"ferre-{y}.zip"
        if digest(source) != data["scores"]["sources"][source.name]["sha256"]:
            raise ValueError("Archive changed")
        with ZipFile(source) as z:
            it = rows(z, next(name for name in z.namelist() if "S2_NB" in name.upper()))
            next(it)
            for day, op, _, stop, label, area, _, v in it:
                key = "S" + area.strip()
                if op != "800" or key not in panel:
                    continue
                if [stop.strip(), label.strip()] not in obs[y][key]["ids"]:
                    raise ValueError("Changed identity")
                d = day_key(day)
                if d.weekday() not in [1, 2, 3]:
                    continue
                if v.strip().isdigit():
                    count = int(v)
                elif "5" in v and ("<" in v or "moins" in v.lower()):
                    count = 2.5
                else:
                    raise ValueError(v)
                panel[key][d.isoformat()] += count
        for k in GATES:
            if obs[y][k]["values"] != [
                panel[k].get(d) for d in data["run"]["protocol"]["dates"][y]
            ]:
                raise ValueError("Daily counts do not reconcile")
        extra["periods"][y] = summary(data["run"], panel)
    path = folder / "audit.json"
    raw = canonical(extra)
    if not path.exists():
        with path.open("xb") as file:
            file.write(raw)
    elif path.read_bytes() != raw:
        raise ValueError("Changed sensitivity check")
    return extra
