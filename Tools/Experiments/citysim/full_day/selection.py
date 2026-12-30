import json
from collections import Counter
from pathlib import Path

import numpy as np
from scipy.spatial import cKDTree

from ..journeys import cases, study
from ..line11 import BUSES
from ..line11.forecast import load
from ..shifts import REFERENCE, comparison, forecast, supply, tickets

EVENTS = json.loads(Path(__file__).with_name("events.json").read_bytes())


def detect(panel):
    groups, used = supply.registry()
    counts = Counter(groups.values())
    targets = used.copy()
    accessed = set()
    for folder in [REFERENCE, REFERENCE / "branches", study.REFERENCE]:
        run, _ = load(folder)
        used.update(run.get("excluded", []))
        for r in run["rows"]:
            targets.add(r["group"])
            accessed.update((g, r["end"]) for g in r.get("controls", {}))
            used.add(r["group"])
            used.update(r.get("controls", {}))
    prior = study.prior_pool(panel)
    earlier = cases.detect(panel)
    for m, gs in tickets.training(earlier, comparison.pools(panel, earlier)).items():
        prior.setdefault(m, set()).update(gs)
    selected = {}
    for end in sorted(panel):
        start = str(int(end) - 100)
        if start not in panel:
            continue
        for key, b in panel[end]["routes"].items():
            g = groups.get(key)
            a = panel[start]["routes"].get(key)
            official = key in EVENTS["openings"] and end == "202603"
            if (
                not g
                or g in targets
                or (g, end) in accessed
                or (g in used and not official)
                or g in prior.get(end, set())
                or counts[g] != 1
                or not a
                or b["mode"] != "bus"
                or a["mode"] != "bus"
            ):
                continue
            if a["operator"] == "RATP" and a["line"] in BUSES:
                continue
            x, y = np.array(a["calls"]), np.array(b["calls"])
            retain = float((cKDTree(y[:, :2]).query(x[:, :2])[0] < 220).mean())
            if not official and (min(a["runs"], b["runs"]) < 6 or retain < 0.6):
                continue
            d = cKDTree(x[:, :2]).query(y[:, :2])[0]
            edge = np.where((d >= 300) & (y[:, 2:].sum(1) >= 3))[0]
            if not len(edge):
                continue
            far = y[edge[d[edge].argmax()], :2]
            idx = np.linalg.norm(np.array(b["xy"]) - far, axis=1).argmin()
            row = {
                "key": key,
                "line": b["line"],
                "old": a["line"],
                "group": g,
                "start": start,
                "end": end,
                "edge": edge.tolist(),
                "newArea": True,
                "shared": False,
                "terminal": b["names"][idx],
                "distance": int(d[edge].max()),
                "retained": retain,
                "added": len(y) - len(x),
            }
            if official:
                row["opening"], row["terminal"], row["source"] = EVENTS["openings"][key]
                assert panel[start]["date"] < row["opening"] <= panel[end]["date"]
            if (
                official
                or g not in selected
                or (row["added"] > 0, row["distance"])
                > (selected[g]["added"] > 0, selected[g]["distance"])
            ):
                selected[g] = row
    return sorted(selected.values(), key=lambda r: (r["end"], r["group"]))


def prepare():
    panel = {m: supply.network(m) for m in supply.FEEDS}
    rows = detect(panel)
    pools = comparison.pools(panel, rows)
    base, hashes = tickets.batches(tickets.training(rows, pools))
    for r in rows:
        for m in (r["start"], r["end"]):
            a = panel[m]["routes"][r["key"]]
            a["xy"] = [p[:2] for p in a["calls"]]
    return forecast.predictions(panel, rows, pools, base), hashes
