"""Paired blind predictions. The score module is not used for estimation."""

import json

import numpy as np
from scipy.spatial import cKDTree

from ..gtfs.census import digest
from ..line11.forecast import seal
from ..years import RAW
from ..years import REFERENCE as EARLIER
from ..years.forecast import build
from . import HERE, MODELS, comparison, market, supply, tickets


def code():
    files = [
        "shifts/" + k
        for k in (
            "__init__.py",
            "feeds.json",
            "supply.py",
            "forecast.py",
            "comparison.py",
            "market.py",
            "metrics.py",
            "tickets.py",
        )
    ]
    files += [
        "years/" + k
        for k in (
            "forecast.py",
            "network.py",
            "design.py",
            "reference/municipalities.json",
            "reference/forecast.json",
        )
    ]
    files += [
        "gtfs/network.py",
        "gtfs/census.py",
        "gtfs/importer.py",
        "activity/sources.py",
        "line11/score.py",
        "line11/inputs.py",
    ]
    return {k: digest(HERE.parent / k) for k in files}


def status(panel, r):
    # A diagnostic tag only. Predictions never use later timetables.
    if r["shared"]:
        return "Shared"
    if not r["newArea"]:
        return "Branch"
    k = r["key"]
    b = panel[r["end"]]["routes"][k]
    a = panel[r["start"]]["routes"][k]
    end = np.array(b["xy"])[r["edge"]]
    old = cKDTree(np.array(a["calls"])[:, :2])
    location = end[old.query(end)[0].argmax()]

    def served(route):
        x = np.array(route["calls"])
        return x[np.linalg.norm(x[:, :2] - location, axis=1) < 250, 2:].sum() >= 5

    earlier = [
        t["routes"][k] for m, t in panel.items() if m < r["start"] and k in t["routes"]
    ]
    later = [
        panel[m]["routes"][k]
        for m in sorted(panel)
        if m > r["end"] and k in panel[m]["routes"]
    ]
    if any(map(served, earlier)):
        return "Previously served"
    if not later:
        return "Pending"
    return "Persistent" if served(later[0]) else "Temporary"


def prepare():
    if not (RAW / "lines").exists():
        from ..years.city import acquire

        acquire()
    panel = {m: supply.network(m) for m in supply.FEEDS}
    cases = supply.candidates(panel)
    pools = comparison.pools(panel, cases)
    return panel, cases, pools


def predictions(panel, cases, pools, baseline):
    data = json.loads((EARLIER / "municipalities.json").read_bytes())
    experiment = market.Experiment({int(k): v for k, v in data["stocks"].items()})
    out = []
    for end in sorted(pools):
        start = str(int(end) - 100)
        weights = market.activity(experiment.geo, start)
        left = market.Network(panel[start]["routes"])
        right = market.Network(panel[end]["routes"])
        for case in cases:
            if case["end"] != end:
                continue
            a = left.routes[case["key"]]
            b = right.routes[case["key"]]
            row = {
                **case,
                "status": status(panel, case),
                "runs": [a["runs"], b["runs"]],
                "operator": b["operator"],
            }
            x = build(
                case["group"],
                baseline[start],
                {},
                pools[end],
                np.mean(a["xy"], axis=0),
                0,
            )
            if not x["base"]:
                row["reason"] = "Incomplete before window"
            elif len(x["controls"]) < 4:
                row["reason"] = "Too few comparison routes"
            else:
                ratios, flows, zones = experiment.run(case, left, right, weights)
                if set(ratios) != set(MODELS):
                    raise ValueError("Missing model")
                row.update(
                    base=x["base"],
                    controls=x["controls"],
                    pred=ratios,
                    flows=flows,
                    zones=[data["names"].get(k, k) for k in zones],
                )
            out.append(row)
    return out


def freeze(folder, panel, cases, pools, baseline, sources):
    if folder.exists():
        raise FileExistsError("Select an unused folder")
    allowed = tickets.training(cases, pools)
    if set(allowed) != set(baseline) or any(
        set(m) - allowed[k] for k, m in baseline.items()
    ):
        raise ValueError("Unexpected training series")
    rows = predictions(panel, cases, pools, baseline)
    feeds = {
        m: {
            "sha": v["sha"],
            "date": v["date"],
            "routes": len(v["routes"]),
            "runs": sum(r["runs"] for r in v["routes"].values()),
        }
        for m, v in panel.items()
    }
    record = {
        "code": code(),
        "models": list(MODELS),
        "rows": rows,
        "schedules": feeds,
        "tickets": sources,
        "registry": digest(RAW / "lines"),
        "protocol": "Primary MAE of peer-adjusted effects on all unshared, newly served terminal areas with adequate before and after coverage. One case per ticket group. Compare development vs previous. Persistence is a sensitivity check only.",
    }
    return seal(folder, record)


def run(folder):
    if folder.exists():
        raise FileExistsError("Select an unused folder")
    panel, cases, pools = prepare()
    baseline, sources = tickets.batches(tickets.training(cases, pools))
    return freeze(folder, panel, cases, pools, baseline, sources)
