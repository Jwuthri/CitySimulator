"""Candidate investments derived from denied boardings and stop patterns."""

import numpy as np

from ..gtfs.capacity import capacities
from ..gtfs.replay import index, replay

# Five-year illustrative allowances in € millions. These are configurable
# experiment inputs, not construction or fleet price estimates.
RATES = {
    "bus": (24, 30),
    "tram": (68, 80),
    "metro": (140, 165),
    "train": (150, None),
    "rer": (180, None),
}
LIMITS = {"bus": 8, "tram": 4, "metro": 4, "train": 3, "rer": 3}


def route_shape(n, plan, i):
    g = plan.graph
    rows = np.flatnonzero(g[:, 5] == i)
    runs, count = np.unique(g[rows, 4], return_counts=True)
    run = rows[g[rows, 4] == runs[count.argmax()]]
    run = run[np.argsort(g[run, 7])]
    stops = np.r_[g[run, 2], g[run[-1], 3]]
    return n._positions[stops].round(5).tolist(), [
        n.stops[x]["name"] for x in (stops[0], stops[-1])
    ]


def catalog(n, plans, proposals, limits=LIMITS):
    cap = capacities(n, {})
    rejects = np.zeros(len(cap), "i8")
    use = np.zeros(len(cap), "i8")
    for p in plans:
        g = p.graph
        out = replay(
            g,
            *index(n, g),
            cap,
            p.meta["weight"],
            p.meta["grace"] * 60,
            p.legs,
            p.offsets[:-1],
            p.offsets[1:],
            p.requests[:, 4],
            p.arrivals,
        )
        rejects += np.bincount(g[:, 5], weights=out[-1], minlength=len(cap)).astype(
            "i8"
        )
        use += np.bincount(g[p.legs[:, 0], 5], minlength=len(cap)) * p.meta["weight"]
    present = set(np.unique(plans[0].graph[:, 5]))
    projects = []
    for h in proposals:
        s = h["site"]
        projects.append(
            {
                "id": "station-" + str(h["id"]),
                "kind": "station",
                "line": s["line"],
                "route": s["route"],
                "cost": 265,
                "name": s["name"],
                "detail": "New stop · 60 s per call",
                "why": "Finalist in the Paris rail search",
                "ends": s["ends"],
                "points": [[s["lat"], s["lon"]]],
                "site": s,
            }
        )
    for mode, limit in limits.items():
        lines = [
            r
            for r in n.routes
            if r["mode"] == mode
            and r["name"] != "TER"
            and r["i"] in present
            and use[r["i"]] > 0
        ]
        lines.sort(key=lambda r: (-rejects[r["i"]], -use[r["i"]], r["i"]))
        for r in lines[:limit]:
            i = r["i"]
            xy, ends = route_shape(n, plans[0], i)
            label = (
                {
                    "bus": "Bus",
                    "tram": "Tram",
                    "metro": "Metro",
                    "train": "Transilien",
                    "rer": "RER",
                }[mode]
                + " "
                + r["name"]
            )
            why = f"{rejects[i]:,} baseline boarding refusals"
            for kind, cost, text in [
                (
                    "capacity",
                    RATES[mode][0],
                    "+50% vehicle capacity"
                    if mode == "bus"
                    else "+25% vehicle capacity",
                ),
                ("frequency", RATES[mode][1], "Extra peak departures"),
                ("priority", 36 if mode == "bus" else None, "12% faster bus segments"),
            ]:
                if not cost:
                    continue
                projects.append(
                    {
                        "id": f"{kind}-{r['id']}",
                        "kind": kind,
                        "line": label,
                        "route": r["id"],
                        "cost": cost,
                        "name": label,
                        "detail": text,
                        "why": why,
                        "mode": mode,
                        "ends": ends,
                        "points": xy,
                        "refusals": int(rejects[i]),
                        "boardings": int(use[i]),
                    }
                )
    return projects


def budget_of(ids, library, cap):
    if len(set(ids)) != len(ids) or not set(ids) <= library.keys():
        raise ValueError("Supply unique known project IDs")
    selection = [library[x] for x in ids]
    if len({x["route"] for x in selection}) != len(ids):
        raise ValueError("Choose one service design per line")
    if sum(x["kind"] == "station" for x in selection) > 1:
        raise ValueError("Only one new platform supported per portfolio")
    cost = sum(p["cost"] for p in selection)
    if cost > cap:
        raise ValueError("Portfolio exceeds its investment budget")
    return cost
