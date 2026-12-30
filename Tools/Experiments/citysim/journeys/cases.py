import json
from collections import Counter

import numpy as np
from scipy.spatial import cKDTree

from ..line11 import BUSES
from ..shifts import REFERENCE, comparison, forecast, supply, tickets


def detect(panel):
    groups, used = supply.registry()
    counts = Counter(groups.values())
    for f in [REFERENCE, REFERENCE / "branches"]:
        for r in json.loads((f / "forecast.json").read_bytes())["rows"]:
            used.add(r["group"])
            used.update(r.get("controls", {}))
    cases = []
    for end in sorted(panel):
        start = str(int(end) - 100)
        if start not in panel:
            continue
        for k, b in sorted(panel[end]["routes"].items()):
            g = groups.get(k)
            a = panel[start]["routes"].get(k)
            if (
                not g
                or g in used
                or counts[g] != 1
                or not a
                or a["mode"] != "bus"
                or b["mode"] != "bus"
            ):
                continue
            if min(a["runs"], b["runs"]) < 8 or (
                a["operator"] == "RATP" and a["line"] in BUSES
            ):
                continue
            x, y = np.array(a["calls"]), np.array(b["calls"])
            if (
                len(y) <= len(x)
                or (cKDTree(y[:, :2]).query(x[:, :2])[0] < 220).mean() < 0.75
            ):
                continue
            d = cKDTree(x[:, :2]).query(y[:, :2])[0]
            edge = np.where((d >= 350) & (y[:, 2:].sum(1) >= 4))[0]
            if len(edge) < 1:
                continue
            cases.append(
                {
                    "start": start,
                    "end": end,
                    "key": k,
                    "group": g,
                    "line": b["line"],
                    "old": a["line"],
                    "edge": edge.tolist(),
                    "shared": False,
                    "newArea": True,
                    "terminal": b["names"][
                        np.linalg.norm(
                            np.array(b["xy"]) - y[edge[d[edge].argmax()], :2], axis=1
                        ).argmin()
                    ],
                    "distance": int(d[edge].max()),
                }
            )
            used.add(g)
    return cases


def prepare():
    panel = {m: supply.network(m) for m in supply.FEEDS}
    cases = detect(panel)
    print(len(cases), Counter(r["end"] for r in cases), flush=True)
    pools = comparison.pools(panel, cases)
    baseline, hashes = tickets.batches(tickets.training(cases, pools))
    for r in cases:
        for m in [r["start"], r["end"]]:
            route = panel[m]["routes"][r["key"]]
            route["xy"] = [p[:2] for p in route["calls"]]
    return forecast.predictions(panel, cases, pools, baseline), hashes
