"""Read comparable IDFM S2 counts and working-day hourly percentages."""

from collections import Counter, defaultdict
from zipfile import ZipFile

import numpy as np

from ..line11.inputs import day_key, rows, sample_days


def split(file, tag):
    matches = [f for f in file.namelist() if "S2_" + tag in f.upper()]
    if len(matches) != 1:
        raise ValueError(f"Ambiguous S2 {tag} archive")
    return rows(file, matches[0])


def validations(path, year, identify):
    days = sample_days(year)
    daily = defaultdict(Counter)
    clock = defaultdict(lambda: np.zeros(24))
    labels = defaultdict(set)
    with ZipFile(path) as z:
        it = split(z, "NB")
        head = next(it)
        if (
            head[:5]
            != ["jour", "codestiftrns", "codestifres", "codestifarret", "libellearret"]
            or head[-1] != "nbvald"
        ):
            raise ValueError("Unrecognized counts")
        for day, op, net, stop, label, zone, _, raw in it:
            day = day_key(day).isoformat()
            if day not in days:
                continue
            key = identify(op, net, label, zone)
            if key is None:
                continue
            if raw.isdigit():
                count = int(raw)
            elif "5" in raw and ("<" in raw or "moins" in raw.lower()):
                count = 2.5
            else:
                raise ValueError(raw)
            daily[key, stop][day] += count
            labels[key].add((op, net, stop, label, zone))
        it = split(z, "PROFIL")
        if next(it)[-3:] != ["catjour", "trnchorr60", "pourcvalidations"]:
            raise ValueError("Unrecognized timing")
        for op, net, stop, label, zone, category, slot, raw in it:
            if category != "JOHV" or slot == "ND":
                continue
            key = identify(op, net, label, zone)
            if key is not None:
                clock[key, stop][int(slot.split("H")[0])] += float(
                    raw.replace(",", ".")
                )
    result = {}
    for key in labels:
        ids = [k for k in daily if k[0] == key]
        if any(set(daily[k]) != set(days) for k in ids):
            continue
        obs = np.array([[daily[k][d] for d in days] for k in ids])
        mix = np.zeros(24)
        for k, count in zip(ids, obs.mean(1)):
            if not 98 <= clock[k].sum() <= 102:
                break
            mix += count * clock[k] / clock[k].sum()
        else:
            if mix.sum():
                mix /= mix.sum()
            result[key] = {
                "days": obs.sum(0).tolist(),
                "actual": float(obs.sum(0).mean()),
                "hours": mix.tolist(),
                "labels": sorted(labels[key]),
            }
    return result
