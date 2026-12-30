"""Classify timetable changes from supply alone, and list every window already opened."""

import json
from collections import Counter, defaultdict
from hashlib import sha256

import numpy as np
from scipy.spatial import cKDTree

from ..full_day.study import REFERENCE as FULL_DAY
from ..gtfs import TransitNetwork
from ..journeys.study import REFERENCE as JOURNEYS
from ..shifts import REFERENCE as SHIFTS
from ..shifts import supply
from ..years import REFERENCE as YEARS
from . import HERE, ROOT

STUDIES = {
    "years": YEARS,
    "shifts": SHIFTS,
    "branches": SHIFTS / "branches",
    "journeys": JOURNEYS,
    "full_day": FULL_DAY,
}
NEAR = 220  # metres, same tolerance as the earlier studies
CHANGE = 1.2  # a service change is at least 20% more, or the inverse
HELD = 0.6  # share of never-tested groups reserved for the blind test
STEP = 1.15  # smallest persistent step scored
SAME = 1.1  # two snapshots within this ratio run the same service
LAST_TICKETS = "202606"  # surface counts after June 2026 are not published yet


def ledger():
    """Every ticket group already opened as a target or a control, per window."""
    seen = {"target": defaultdict(set), "control": defaultdict(set)}
    for name, folder in STUDIES.items():
        for r in json.loads((folder / "forecast.json").read_bytes())["rows"]:
            seen["target"][r["group"]].add((name, str(r["end"])))
            for g in r.get("controls") or {}:
                seen["control"][g].add((name, str(r["end"])))
    return seen


def service(month):
    """Listed and distinct weekday runs per route on the reference Tuesday.

    Several archived feeds publish the same trip under two service IDs (whole
    networks in June 2024), so count departures by route, first and last stop
    and times, never trip IDs.
    """
    path = supply.COMMON / "design" if month == "202406" else supply.ROOT / month
    cache = ROOT / f"service2-{month}.json"
    feed = supply.network(month)
    if cache.exists():
        saved = json.loads(cache.read_bytes())
        if saved["sha"] == feed["sha"]:
            return saved["runs"]
    with TransitNetwork(path) as n:
        g = n._graph(feed["date"])
        g = g[np.lexsort((g[:, 7], g[:, 4]))]
        _, first, size = np.unique(g[:, 4], return_index=True, return_counts=True)
        a, z = g[first], g[first + size - 1]
        trips = np.unique(np.column_stack([a[:, 5], a[:, 2], a[:, 0], z[:, 3], z[:, 1]]), axis=0)
        listed, distinct = (
            np.bincount(v, minlength=len(n.routes)) for v in (a[:, 5], trips[:, 0])
        )
        runs = {
            r["id"]: [int(listed[i]), int(distinct[i])]
            for i, r in enumerate(n.routes)
            if listed[i]
        }
    ROOT.mkdir(parents=True, exist_ok=True)
    cache.write_text(json.dumps({"sha": feed["sha"], "runs": runs}))
    return runs


def classify(a, b, ratio):
    """Name the change from supply alone. Calls hold x, y and departures per band."""
    x, y = np.array(a["calls"])[:, :2], np.array(b["calls"])[:, :2]
    keep = float((cKDTree(y).query(x)[0] < NEAR).mean())
    old = float((cKDTree(x).query(y)[0] < NEAR).mean())
    if min(keep, old) >= 0.95:
        kind = (
            "frequency_increase"
            if ratio >= CHANGE
            else "frequency_decrease"
            if ratio <= 1 / CHANGE
            else "unchanged"
            if 0.95 < ratio < 1 / 0.95
            else "minor"
        )
    elif keep >= 0.9:
        kind = "extension"
    elif old >= 0.9:
        kind = "truncation"
    else:
        kind = "restructuring"
    return kind, {"kept": keep, "old": old, "ratio": ratio}


def held(group):
    """Fixed by the identifier, so no result can move a route between samples."""
    return int(sha256(b"evidence-1:" + group.encode()).hexdigest(), 16) % 1000 < 1000 * HELD


def fetch(month):
    """Later timetables than the frozen studies use. Their code hashes stay untouched."""
    if month in supply.FEEDS:
        return
    extra = json.loads((HERE / "feeds.json").read_bytes())[month]
    supply.FEEDS[month] = extra["url"]
    supply.TUESDAY[month] = extra["day"]


def months(prospective=False):
    if prospective:
        for m in json.loads((HERE / "feeds.json").read_bytes()):
            fetch(m)
    return sorted(m for m in supply.FEEDS if prospective or m <= LAST_TICKETS)


def pairs(level, periods, i, before, after):
    """Year pairs with the old service at the start and the new service at the end."""
    out = []
    for s in periods[: i + 1]:
        e = str(int(s) + 100)
        if e not in periods[i + 1 :]:
            continue
        a, b = level[periods.index(s)], level[periods.index(e)]
        if max(a / before, before / a) < SAME and max(b / after, after / b) < SAME:
            out.append([s, e])
    return out


def steps(periods, floor=STEP):
    """Service changes that hold for two snapshots on each side.

    A single snapshot can carry a double-published or partial calendar. The
    September 2023 feed doubles a whole network for that month alone.
    """
    groups, _ = supply.registry()
    shared = Counter(groups.values())
    runs = {m: service(m) for m in periods}
    nets = {m: supply.network(m)["routes"] for m in periods}
    out = []
    for key, g in sorted(groups.items()):
        present = [nets[m].get(key) for m in periods]
        if shared[g] > 1 or any(r and r["mode"] != "bus" for r in present):
            continue
        level = np.array([(runs[m].get(key) or [0, 0])[1] for m in periods], float)
        for i in range(1, len(periods) - 2):
            around = level[i - 1 : i + 3]
            if around.min() < 8 or any(r is None for r in present[i - 1 : i + 3]):
                continue
            old, new = around[:2], around[2:]
            if max(old.max() / old.min(), new.max() / new.min()) >= SAME:
                continue
            change = float(new.mean() / old.mean())
            kind, detail = classify(present[i], present[i + 1], change)
            steady = all(
                classify(present[j], present[j + 1], 1)[0] == "unchanged" for j in (i - 1, i + 1)
            )
            moved = kind in ("extension", "truncation", "restructuring")
            if not steady or not (moved or max(change, 1 / change) >= floor):
                continue
            years = pairs(level.clip(1), periods, i, old.mean(), new.mean())
            if years:
                last = present[i + 1]
                out.append(
                    {
                        "key": key,
                        "group": g,
                        "line": last["line"],
                        "operator": last["operator"],
                        "between": [periods[i], periods[i + 1]],
                        "kind": kind
                        if moved
                        else "frequency_increase"
                        if change > 1
                        else "frequency_decrease",
                        "runs": [float(old.mean()), float(new.mean())],
                        "pairs": years,
                        **detail,
                    }
                )
    return out


def unchanged(periods):
    """Route-years with the same stops and service, used as comparisons and placebos."""
    groups, _ = supply.registry()
    shared = Counter(groups.values())
    out = []
    for end in periods:
        start = str(int(end) - 100)
        if start not in periods:
            continue
        old, new = supply.network(start)["routes"], supply.network(end)["routes"]
        before, after = service(start), service(end)
        for key, b in sorted(new.items()):
            a, g = old.get(key), groups.get(key)
            if not a or not g or shared[g] > 1 or {a["mode"], b["mode"]} != {"bus"}:
                continue
            x, y = before.get(key), after.get(key)
            if not x or not y or min(x[1], y[1]) < 8:
                continue
            if classify(a, b, y[1] / x[1])[0] == "unchanged":
                out.append((g, end, b["operator"]))
    return out
