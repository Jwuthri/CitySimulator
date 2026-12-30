"""Independent follow-up on full service footprints. Fit only on the first cohort."""

import json
from collections import Counter, defaultdict
from datetime import date
from statistics import mean

import numpy as np
from scipy.spatial import cKDTree

from ..gtfs.census import digest
from ..line11 import BUSES
from ..line11.forecast import seal
from . import HERE, REFERENCE, comparison, forecast, score, supply, tickets


def detect(panel, exclude):
    groups, old = supply.registry()
    multi = Counter(groups.values())
    seen = old | exclude
    cases = []
    for end in sorted(panel):
        start = str(int(end) - 100)
        if start not in panel:
            continue
        for k, b in sorted(panel[end]["routes"].items()):
            a = panel[start]["routes"].get(k)
            g = groups.get(k)
            if (
                not g
                or g in seen
                or multi[g] != 1
                or not a
                or b["mode"] != "bus"
                or a["mode"] != "bus"
            ):
                continue
            if min(a["runs"], b["runs"]) < 16 or (
                a["operator"] == "RATP" and a["line"] in BUSES
            ):
                continue
            x, y = np.array(a["calls"]), np.array(b["calls"])
            if len(y) < len(x) + 2:
                continue
            if (cKDTree(y[:, :2]).query(x[:, :2])[0] < 220).mean() < 0.8:
                continue
            distance = cKDTree(x[:, :2]).query(y[:, :2])[0]
            edge = np.where((distance > 450) & (y[:, 2:].sum(1) >= 6))[0]
            if len(edge) < 2:
                continue
            far = y[edge, :2]
            if np.linalg.norm(far - far[0], axis=1).max() < 250:
                continue
            # Compare the old estimator on the same added stops, including
            # service branches outside the earlier representative pattern.
            i = int(np.argmax(distance[edge]))
            nearest = np.linalg.norm(np.array(b["xy"]) - far[i], axis=1).argmin()
            cases.append(
                {
                    "key": k,
                    "group": g,
                    "start": start,
                    "end": end,
                    "edge": edge.tolist(),
                    "newArea": True,
                    "shared": False,
                    "line": b["line"],
                    "old": a["line"],
                    "terminal": b["names"][nearest],
                }
            )
            seen.add(g)
    return cases


def fit(first, k):
    xy = [
        (r["pred"][k], s["impact"])
        for r, s in zip(first["run"]["rows"], first["results"]["rows"], strict=True)
        if r["newArea"] and not r["shared"] and "impact" in s
    ]
    x, y = np.array(xy).T
    return float(np.clip(x @ y / (x @ x), 0, 1)) if x @ x > 0 else 0.0


def window(month, end):
    # New ticket months, distinct from earlier control pools. June 2026 is
    # the last release, and those targets were excluded from earlier scores.
    m = month if end == "202606" else str(int(month) + 1)
    return [
        date(int(m[:4]), int(m[4:]), d)
        for d in range(2, 21)
        if date(int(m[:4]), int(m[4:]), d).weekday() < 5
    ]


def collect(rows, after=False):
    allowed = defaultdict(lambda: defaultdict(set))
    labels = {}
    for r in rows:
        k = r["end" if after else "start"]
        if after and "base" not in r:
            continue
        ds = window(k, r["end"])
        q = tickets.quarter(ds[0].strftime("%Y%m"))
        for d in ds:
            allowed[q][d.isoformat()].update([r["group"], *r["controls"]])
            labels[d.isoformat()] = k
    daily = defaultdict(lambda: defaultdict(Counter))
    hashes = {}
    for q, days in sorted(allowed.items()):
        with tickets.records(*q) as (sha, h, it):
            hashes[str(q)] = sha
            h = ["idgroupoflines" if k == "idgroupofligne" else k for k in h]
            i, j, z = [h.index(k) for k in ("jour", "idgroupoflines", "nbvald")]
            for row in it:
                if not row or not row[i]:
                    continue
                when = tickets.stamp(row[i])
                if when not in days:
                    continue
                g = tickets.clean(row[j])
                if g not in days[when]:
                    continue
                raw = tickets.clean(row[z])
                if raw.isdigit():
                    n = int(raw)
                elif "5" in raw and ("<" in raw or "moins" in raw.lower()):
                    n = 2.5
                else:
                    raise ValueError(raw)
                daily[labels[when]][g][when] += n
    values = defaultdict(dict)
    for r in rows:
        k = r["end" if after else "start"]
        ds = window(k, r["end"])
        for g in [r["group"], *r["controls"]]:
            c = daily[k][g]
            groups = [
                [
                    c[d.isoformat()]
                    for d in ds
                    if d.weekday() == i and d.isoformat() in c
                ]
                for i in range(5)
            ]
            if min(map(len, groups)) >= 2 and len(c) >= 0.8 * len(ds):
                values[k][g] = round(mean(mean(x) for x in groups), 4)
    return values, hashes


def code():
    return {
        **forecast.code(),
        "followup.py": digest(HERE / "followup.py"),
        "training": digest(REFERENCE / "outcomes.json"),
    }


def run(folder):
    if folder.exists():
        raise FileExistsError(folder)
    first = score.study(REFERENCE)
    excluded = {r["group"] for r in first["run"]["rows"]}
    excluded.update(
        g
        for t in json.loads((REFERENCE / "outcomes.json").read_bytes())[
            "observations"
        ].values()
        for g in t
    )
    panel = {m: supply.network(m) for m in supply.FEEDS}
    cases = detect(panel, excluded)
    pools = comparison.pools(panel, cases)
    for r in cases:
        r["controls"] = sorted(set(pools[r["end"]]) - excluded)
    observed, hashes = collect(cases)
    for r in cases:
        r.pop("controls")
        # Geometry for the previous catchment estimator and the status flag.
        for m in (r["start"], r["end"]):
            route = panel[m]["routes"][r["key"]]
            route["xy"] = [p[:2] for p in route["calls"]]
    rows = forecast.predictions(panel, cases, pools, observed)
    scales = {k: fit(first, k) for k in ("previous", "development")}
    for r in rows:
        if "pred" not in r:
            continue
        for k, v in scales.items():
            r["pred"][k + "Fit"] = v * r["pred"][k]
    return seal(
        folder,
        {
            "code": code(),
            "rows": rows,
            "fit": scales,
            "training": first["sha"],
            "sources": hashes,
            "protocol": "New branch and corridor groups. Same month in successive years following each timetable snapshot, except June 2026 pair. Compare raw and separately calibrated previous and development MAE.",
        },
    )
