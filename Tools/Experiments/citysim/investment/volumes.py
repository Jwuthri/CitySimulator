"""Size rolling stock and annual service from entire GTFS service days."""

import json
from functools import lru_cache
from math import ceil

import numpy as np

from ..gtfs.census import project
from ..planning.timetable import run_blocks, services

# A common pre-validation week, including timetable exceptions on those days.
CALENDAR = {"2027-01-05": 261, "2027-01-09": 52, "2027-01-10": 52}
LAYOVER = 600
RESERVE = 0.15


def fleet(intervals):
    """Peak simultaneous trips including turnaround and a spare fleet."""
    if not intervals:
        return 0
    events = sorted(
        event for a, b in intervals for event in ((a, 1), (b + LAYOVER, -1))
    )
    return ceil(int(np.cumsum([d for _, d in events]).max()) * (1 + RESERVE))


def distance(points):
    return float(np.linalg.norm(np.diff(project(points), axis=0), axis=1).sum()) / 1000


def volumes(n, routes):
    @lru_cache(None)
    def length(shape):
        raw = n.db.execute("SELECT points FROM shapes WHERE id=?", (shape,)).fetchone()
        return distance(json.loads(raw[0])) if raw else 0

    def measure(graph, blocks):
        km, spans, fallback = [], [], 0
        for block in blocks:
            a, b = graph[block[0]], graph[block[-1]]
            shape = shapes[int(a[4] % len(n._trips))]
            d = length(shape)
            if not d:
                fallback += 1
                d = distance(n._positions[np.r_[graph[block, 2], b[3]]])
            km.append(d)
            spans.append((int(a[0]), int(b[1])))
        return {
            "km": round(sum(km), 3),
            "runs": len(km),
            "fleet": fleet(spans),
            "longest": round(max(km, default=0), 3),
            "fallback": fallback,
        }

    result = {r: {} for r in sorted(set(routes))}
    indices = [n.route_key[r] for r in result]
    shapes = dict(n.db.execute("SELECT i,shape FROM trips"))
    for day in CALENDAR:
        # Read service days, including late runs. Avoid overlapping AM/PM retry windows.
        g = n._graph(day)
        g = g[np.isin(g[:, 5], indices)]
        for route, i in zip(result, indices):
            rows = np.flatnonzero(g[:, 5] == i)
            extra = services(g, rows, 4 * len(n._trips))
            result[route][day] = {
                "scheduled": measure(g, run_blocks(g, rows)),
                "extra": measure(extra, run_blocks(extra, np.arange(len(extra)))),
            }
    return result


def annual(days, kind):
    key = "extra" if kind == "frequency" else "scheduled"
    entries = [days[d][key] for d in CALENDAR]
    return {
        "km": round(sum(a["km"] * w for a, w in zip(entries, CALENDAR.values()))),
        "fleet": max(x["fleet"] for x in entries),
        "corridor": max(x["longest"] for x in entries),
    }


def coverage(n, routes, cases):
    """Screen edge-of-feed service loss against the same day type before ranking."""
    from datetime import date

    lines = n._trips["route"]
    bus = np.array([r["mode"] == "bus" for r in n.routes])
    indices = np.array([n.route_key[r] for r in sorted(set(routes))], dtype=int)

    @lru_cache(None)
    def counts(day):
        return np.bincount(lines[n._active(day)], minlength=len(n.routes))

    checks = {}
    for day in sorted({case["date"] for case in cases}):
        dow = date.fromisoformat(day).weekday()
        ref = list(CALENDAR)[max(0, dow - 4)]
        normal = counts(ref)
        current = counts(day)
        missing = indices[(current[indices] == 0) & (normal[indices] > 0)]
        checks[day] = {
            "reference": ref,
            "buses": int(current[bus].sum()),
            "reference_buses": int(normal[bus].sum()),
            "runs": int(current.sum()),
            "reference_runs": int(normal.sum()),
        }
        if (
            len(missing)
            or current.sum() < 0.95 * normal.sum()
            or current[bus].sum() < 0.95 * normal[bus].sum()
        ):
            raise ValueError(
                f"Incomplete GTFS coverage on {day} vs {ref}: {len(missing)} missing study lines, {current[bus].sum():,}/{normal[bus].sum():,} bus runs"
            )
    return checks
