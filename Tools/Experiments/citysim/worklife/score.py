"""Open measured outcomes only after checking the forecast and protocol."""

import json
from collections import Counter
from zipfile import ZipFile

from ..line11 import ROOT, validation_url
from ..line11.forecast import load
from ..line11.inputs import fetch
from ..line11.score import clean, outcome_rows, stamp
from . import YEARS, tickets
from .metrics import metrics


def score(folder):
    from .forecast import code

    run, sha = load(folder)
    if run["code"] != code() or run["years"] != list(YEARS):
        raise ValueError("Forecast implementation changed")
    for y in YEARS:
        if run["dates"][str(y)] != [d.isoformat() for d in tickets.days(y)]:
            raise ValueError("Evaluation dates changed")
    path = folder / "outcomes.json"
    if path.exists():
        return study(folder)["outcomes"]
    observed = {str(y): read(y) for y in YEARS}
    result = {
        "forecast": sha,
        "observed": observed,
        "metrics": {k: metrics(run, v) for k, v in observed.items()},
    }
    with path.open("x") as f:
        json.dump(result, f, allow_nan=False)
    return result


def study(folder, blind=False):
    run, sha = load(folder)
    data = {"run": run, "sha": sha}
    for k in ("current", "outcomes"):
        path = folder / (k + ".json")
        data[k] = None
        if blind or not path.exists():
            continue
        record = json.loads(path.read_bytes())
        if record["forecast"] != sha:
            raise ValueError("Different forecast")
        if k == "outcomes":
            for y in run["years"]:
                key = str(y)
                observed = record["observed"][key]
                if (
                    observed["mean"] != tickets.average(observed["values"], y)
                    or metrics(run, observed) != record["metrics"][key]
                ):
                    raise ValueError("Outcome summary mismatch")
        data[k] = record
    return data


def read(year):
    # 2024 uses short years and additional columns. 2025 stores the same
    # series in Excel with zero-padded line codes. Check the group ID too.
    path = ROOT / "raw" / f"surface-{year}.zip"
    url = validation_url("surface", year)
    sha = fetch(path, url)
    days = {d.isoformat() for d in tickets.days(year)}
    with ZipFile(path) as z:
        (member,) = [k for k in z.namelist() if "T4_NB_SURFACE" in k]
        it = outcome_rows(z, member)
        h = next(it)
        fields = [
            "libelleligne",
            "jour",
            "codestiftrns",
            "codestifres",
            "codestifligne",
            "idgroupoflines",
            "nbvald",
        ]
        indices = [h.index(k) for k in fields]
        counts = Counter()
        suppressed = 0
        for row in it:
            if not row or clean(row[indices[0]]).upper() != "T3B":
                continue
            _, date, op, net, code, group, raw = (clean(row[i]) for i in indices)
            if (op, net, code.lstrip("0"), group) != ("100", "112", "3", "A01757"):
                raise ValueError("Check T3b group")
            d = stamp(date)
            if d not in days:
                continue
            if raw.isdigit():
                value = int(raw)
            elif "5" in raw and ("<" in raw or "moins" in raw.lower()):
                value = 2.5
                suppressed += 1
            else:
                raise ValueError(raw)
            counts[d] += value
    return {
        "values": dict(counts),
        "mean": tickets.average(counts, year),
        "suppressed": suppressed,
        "sha256": sha,
        "url": url,
    }
