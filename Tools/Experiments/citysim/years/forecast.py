"""Forecast and seal every eligible intervention in one pass."""

import json
from math import log

import numpy as np

from ..gtfs.census import digest
from ..line11.forecast import seal
from . import HERE, city, design, metrics, network, tickets, training


def code():
    return {
        f: digest(HERE / f)
        for f in [
            "forecast.py",
            "training.py",
            "tickets.py",
            "design.py",
            "metrics.py",
            "city.py",
            "network.py",
            "archives.json",
            "__init__.py",
        ]
    }


def build(group, base, history, pool, center, pred):
    val = base.get(group)
    if not val:
        return {"group": group, "base": None}
    usable = {k: p for k, p in pool.items() if base.get(k, 0) >= 50 and k != group}

    def match(k):
        # Size, geography, and pre-period trends where available.
        spatial = np.linalg.norm(center - usable[k]) / 35000
        prior = history.get(k)
        trend = (
            abs(log(base[k] / prior) - log(val / history[group]))
            if prior and history.get(group)
            else 0
        )
        return abs(log(base[k] / val)) + spatial + 0.6 * trend

    controls = {k: base[k] for k in sorted(usable, key=match)[:12]}
    return {
        "group": group,
        "base": val,
        "controls": controls,
        "prediction": float(pred),
        "point": float(val * (1 + pred)),
        "width": metrics.width(usable, history, base),
    }


def predict(panel, stocks, names, pre):
    surface, rail, _ = pre
    cases, groups = design.projects(panel)
    stations = design.gates()
    links = training.nearby(cases, stations)
    geo = design.Geography(stocks)
    exclude = {e[2] for e in cases} | {"A01757"}
    output = []
    for start, end, g, a, b, edge, kind in cases:
        center = np.mean(a["xy"], axis=0)
        peers = design.stable(panel, groups, end, exclude)
        if kind == "tram":
            # Contemporaneous legacy trams, with bus placebos only for uncertainty.
            pool = {
                k: center for k in ["A01192", "A01760", "A02134", "A02150", "A01193"]
            }
        else:
            pool = peers
        # Within-line expansion. Attenuate new catchments for competition
        # and allow diminishing returns to higher scheduled frequency.
        gain, places = geo.exposure(a, b, edge, start)
        ratio = b["runs"] / a["runs"]
        pred = (1 + gain) ** 0.55 * ratio**0.30 - 1
        hist = surface.get(start - (end - start), {})
        row = build(g, surface[start], hist, pool, center, pred)
        if kind == "tram" and row["base"]:
            row["width"] = metrics.width(peers, hist, surface[start])
        row.update(
            start=start,
            end=end,
            kind=kind,
            name=b["line"],
            old=a["line"],
            operator=b["operator"],
            added=[b["names"][j] for j in edge],
            runs=ratio,
            gain=gain,
            zones=[
                {"code": k, "name": names.get(k, k), "weight": v}
                for k, v in places.items()
            ],
        )
        if g in links and row["base"]:
            k, d = links[g]
            normal = {
                j: p
                for j, p in stations.items()
                if j not in {x[0] for x in links.values()}
                and np.linalg.norm(p - stations[k]) > 1800
            }
            if rail[start].get(k):
                # One fifth of added validations connect at the nearest rail gate,
                # with linear distance decay. A testable transfer assumption.
                transfer = 0.20 * pred * row["base"] * (1 - d / 650) / rail[start][k]
                row["station"] = build(
                    k,
                    rail[start],
                    rail.get(start - 1, {}),
                    normal,
                    stations[k],
                    transfer,
                )
                row["station"].update(
                    metres=d,
                    stop=b["names"][
                        edge[
                            int(
                                np.argmin(
                                    np.linalg.norm(
                                        np.array(b["xy"])[edge] - stations[k], axis=1
                                    )
                                )
                            )
                        ]
                    ],
                )
        output.append(row)
    return output


def run(folder):
    if folder.exists():
        raise FileExistsError("Choose a new folder")
    hashes = city.acquire()
    names, stocks = city.stocks()
    panel = {y: network.routes(y) for y in [2023, 2024, 2025]}
    pre = training.train(panel)
    rows = predict(panel, stocks, names, pre)
    record = {
        "code": code(),
        "rows": rows,
        "sources": {**hashes, **pre[2]},
        "years": {y: city.totals(stocks[y]) for y in city.YEARS},
        "supply": {
            y: {
                "routes": len(p["routes"]),
                "runs": sum(r["runs"] for r in p["routes"].values()),
            }
            for y, p in panel.items()
        },
        "dates": {y: tickets.dates(y) for y in city.YEARS},
        "protocol": "Primary mean absolute gap in peer-adjusted percentage points versus zero change across all scoreable, unshared targets. Report trams, detected bus patterns, renumberings and rail spillovers separately. No outcome fitting.",
    }
    sha = seal(folder, record)
    (folder / "municipalities.json").write_text(
        json.dumps({"names": names, "stocks": stocks}, ensure_ascii=False)
    )
    return sha
