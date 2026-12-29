"""Unseal predictions, then (and only then) load historical Métro outcomes."""

import json
import math
from pathlib import Path

from ..activity import RAIL
from ..gtfs.census import digest
from ..line11.forecast import canonical, load
from ..line11.inputs import fetch
from . import DATA, GATES, MODELS, YEARS
from .forecast import PROTOCOL, SHARED_FILES, TRAIN

TESTS = {
    2015: RAIL + "85a9c79a1fc4ee27ac8f4199be336a4d",
    2016: RAIL + "03dbbf888b1bb2386a2e5452861c5028",
}


def verify(folder):
    run, sha = load(folder)
    if run["protocol"] != PROTOCOL or set(run["stations"]) != set(GATES):
        raise ValueError("Unexpected protocol or holdout")
    if (
        set(run["sources"]) != set(TRAIN) | set(SHARED_FILES) | {"roads.npz", "EGT"}
        or run["sources"]["train.json"]["sha256"] != TRAIN["train.json"][1]
    ):
        raise ValueError("Check the training sources")
    if run["controls"].keys() & GATES.keys() or len(run["controls"]) != 300:
        raise ValueError("Overlapping or missing controls")
    for k, row in run["stations"].items():
        if (row["line"], row["name"]) != GATES[k]:
            raise ValueError("Wrong terminal")
        for m in MODELS:
            low, high = row[m]["range80"]
            if not 0 < low <= row[m]["annual"] <= high < math.inf:
                raise ValueError("Check prediction bands")
    return run, sha


def compare(run, records, *, stable_only=False):
    if set(records) != {str(y) for y in YEARS}:
        raise ValueError("Missing a test year")
    output = {}
    for year, values in records.items():
        n = values["days"]
        if n <= 0:
            raise ValueError("Empty archive")
        actual = {}
        for k, item in values["stations"].items():
            if not 0 < item["days"] <= n or not 0 <= item["total"] < math.inf:
                raise ValueError("Invalid validations or coverage")
            if item["days"] >= 0.9 * n:
                actual[k] = item["total"] / item["days"]
        controls = sorted(actual.keys() & run["controls"].keys())
        if stable_only:
            controls = [k for k in controls if k not in ALIASES.values()]
        if len(controls) < 240 or any(actual.get(k, 0) <= 0 for k in GATES):
            raise ValueError("Insufficient control or target coverage")
        base = sum(run["controls"][k]["annual"] for k in controls)
        observed = sum(actual[k] for k in controls)
        if min(base, observed) <= 0:
            raise ValueError("Missing comparison market")
        rows = {}
        for k in GATES:
            row = {"actual": actual[k] * 1e5 / observed}
            for m in MODELS:
                pred = run["stations"][k][m]
                point = pred["annual"] * 1e5 / base
                row[m] = {
                    "point": point,
                    "range80": [v * 1e5 / base for v in pred["range80"]],
                    "error": point - row["actual"],
                }
            rows[k] = row
        total = sum(r["actual"] for r in rows.values())
        metrics = {}
        for m in MODELS:
            absolute = sum(abs(r[m]["error"]) for r in rows.values())
            metrics[m] = {
                "wape": absolute / total,
                "mae": absolute / len(rows),
                "inside80": sum(
                    r[m]["range80"][0] <= r["actual"] <= r[m]["range80"][1]
                    for r in rows.values()
                ),
            }
        output[year] = {
            "count": len(controls),
            "base": base,
            "observed": observed,
            "rows": rows,
            "metrics": metrics,
            "improvementPP": 100
            * (metrics["household"]["wape"] - metrics["calibrated"]["wape"]),
        }
    return output


def score(folder):
    run, sha = verify(folder)
    data = {"forecast": sha, "sources": {}, "observations": {}}
    for y in YEARS:
        path = DATA / f"ferre-{y}.zip"
        data["sources"][path.name] = {"url": TESTS[y], "sha256": fetch(path, TESTS[y])}
        data["observations"][str(y)] = collect(path, y, run["controls"])
    data["scores"] = compare(run, data["observations"])
    data["stable"] = compare(run, data["observations"], stable_only=True)
    path = folder / "outcomes.json"
    body = canonical(data)
    if not path.exists():
        with path.open("xb") as f:
            f.write(body)
    elif path.read_bytes() != body:
        raise ValueError("Existing scores differ")
    return data


def study(folder, blind=False):
    run, sha = verify(folder)
    result = None
    file = folder / "outcomes.json"
    if not blind and file.exists():
        result = json.loads(file.read_bytes())
        if (
            result["forecast"] != sha
            or result["scores"] != compare(run, result["observations"])
            or result["stable"]
            != compare(run, result["observations"], stable_only=True)
        ):
            raise ValueError("Outcomes do not match forecast")
    source = Path(__file__).parent.parent
    matches = all(
        (source / k).is_file() and digest(source / k) == v
        for k, v in run["code"].items()
    )
    return {"run": run, "sha": sha, "result": result, "matches": matches}


# Old station areas are not stable across the 2015–16 and GTFS vintages.
# Check the operator stop and label together. In particular, area 71697
# identified Buzenval then, but identifies Avron in the modern feed.
ALIASES = {
    ("682", "PORTE DAUPHINE"): "M474152",
    ("171", "CHATILLON-MONTROUGE"): "M461505",
    ("75", "BIR-HAKEIM (GRENELLE)"): "M473829",
    ("423", "LA MUETTE"): "M474150",
    ("273", "ETIENNE-MARCEL"): "M479068",
    ("463", "LES SABLONS (JARDIN D'ACCLIMATATION)"): "M425779",
    ("44", "AVRON"): "M71697",
    ("121", "BUZENVAL"): "M479928",
    ("54", "BASTILLE"): "M463564",
    ("690", "PORTE DE CLIGNANCOURT"): "M478883",
    ("161", "CHATEAU-LANDON"): "M474149",
    ("443", "LE PELETIER"): "M478885",
    ("344", "HAVRE-CAUMARTIN"): "M482368",
    ("562", "MONTPARNASSE"): "M71139",
}


def station(area, stop, label):
    identity = (stop.strip(), label.strip())
    expected = {"M74041": ("1073", "FR. POPULAIRE"), "M70586": ("1134", "M. MONTROUGE")}
    key = ALIASES.get(identity, "M" + area.strip())
    if (
        key in expected
        and identity != expected[key]
        or (key in ALIASES.values() and identity not in ALIASES)
    ):
        raise ValueError("Review historical station crosswalk")
    return key, identity


def collect(path, year, controls):
    from collections import Counter, defaultdict
    from zipfile import ZipFile

    from ..line11.inputs import day_key, rows

    totals = defaultdict(Counter)
    identities = defaultdict(set)
    dates = set()
    suppressed = Counter()
    keys = GATES.keys() | controls.keys()
    with ZipFile(path) as z:
        for semester in (1, 2):
            files = [f for f in z.namelist() if f"{year}S{semester}_NB_FER" in f]
            if len(files) != 1:
                raise ValueError("Expected one file per semester")
            records = rows(z, files[0])
            if next(records) != [
                "jour",
                "codestiftrns",
                "codestifres",
                "codestifarret",
                "libellearret",
                "idrefalda",
                "categorietitre",
                "nbvald",
            ]:
                raise ValueError("Unknown validation schema")
            for day, op, net, stop, label, area, _, count in records:
                if op != "100" or net != "110":
                    continue
                date = day_key(day)
                if date.year != year or 1 + (date.month > 6) != semester:
                    raise ValueError("Invalid validation date")
                dates.add(date)
                k, identity = station(area, stop, label)
                if k not in keys:
                    continue
                identities[k].add(identity)
                v = count.strip()
                if v.isdigit():
                    value = int(v)
                elif "<5" in v.replace(" ", "") or "moins de 5" in v.lower():
                    value = 2.5
                    suppressed[k] += 1
                else:
                    raise ValueError(f"Unknown count {v!r}")
                totals[k][date] += value
    if len(dates) < 330:
        raise ValueError("Missing months of Metro validation data")
    return {
        "days": len(dates),
        "stations": {
            k: {
                "days": len(daily),
                "total": sum(daily.values()),
                "ids": sorted([list(pair) for pair in identities[k]]),
                "suppressed": suppressed[k],
            }
            for k, daily in totals.items()
        },
    }
