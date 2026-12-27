"""Independent bus checks from instrumented services or observed AVL trips."""

import csv
import gzip
import json
from datetime import date
from pathlib import Path

import numpy as np

from ...gtfs.census import BOUNDARIES, digest, project
from ...gtfs.census import DATA as DEMAND

SOURCE = "https://www.airparif.fr/sites/default/files/pdf/Rapport_diesel_gnv_final.pdf#page=30"
RINGS = ("Paris", "Inner suburbs", "Outer suburbs")
# Airparif, April 2021, fig. 16 (printed p. 29). Labelled distance, measured
# operating speed. Anonymized variants in figure order. No route ID inference.
FIELD = {
    "Paris 1": [(10, 10.8), (9.4, 11.6)],
    "Paris 2": [(9.8, 12.7), (10.1, 12.0)],
    "Paris 3": [(11.2, 12.1), (11.6, 12.2)],
    "Paris 4": [(9.4, 10.0), (10.9, 10.0)],
    "Paris 5": [(10.2, 11.4), (7.3, 12.7), (10.1, 11.6), (7.1, 13.8)],
    "PC 1": [(13.1, 13.4), (12.5, 14.7)],
    "PC 2": [(6.1, 17.7), (11.5, 18.0), (8.9, 16.8), (8.7, 16.9)],
    "PC 3": [(9.9, 17.7), (8.8, 19.1), (6.4, 19.2)],
    "GC 1": [(6.5, 18.3), (6.2, 20.1), (5.0, 18.6)],
    "GC 2": [(20.9, 22.1), (12.6, 21.2), (20.1, 19.7), (12.6, 18.5)],
    "GC 3": [(9.6, 17.4), (10.2, 18.1), (8.2, 19.9)],
}
RESERVED = {"Paris 5", "PC 3", "GC 3"}


def groups(n, p):
    """Determine the zone with the most stop calls on each bus trip."""
    import shapely

    with gzip.open(DEMAND / BOUNDARIES) as f:
        polygons = [x for x in json.load(f)["features"] if x["properties"]["region"] == "11"]
    code = np.array(
        [
            0
            if x["properties"]["departement"] == "75"
            else 1
            if x["properties"]["departement"] in ("92", "93", "94")
            else 2
            for x in polygons
        ]
    )
    hits = shapely.STRtree([shapely.geometry.shape(x["geometry"]) for x in polygons])
    stop, town = hits.query(shapely.points(n._positions[:, ::-1]), predicate="within")
    area = np.full(len(n.stops), -1, dtype="i1")
    area[stop] = code[town]
    g = p.graph
    trip = g[:, 4] % len(n._trips)
    bus = np.array([r["mode"] == "bus" for r in n.routes])[g[:, 5]]
    counts = np.column_stack(
        [np.bincount(trip[bus & (area[g[:, 2]] == i)], minlength=len(n._trips)) for i in range(3)]
    )
    result = counts.argmax(1).astype("i1")
    result[counts.sum(1) == 0] = -1
    return result[trip]


def trips(n, p, region):
    """Complete 06–11 starts only. Use published shape length to compare
    operating pace. Compute elapsed time from first departure to last arrival."""
    g = p.graph
    order = np.flatnonzero(region >= 0)
    order = order[np.lexsort((g[order, 7], g[order, 4]))]
    start = np.r_[0, np.flatnonzero(np.diff(g[order, 4])) + 1]
    a, b = order[start], order[np.r_[start[1:] - 1, len(order) - 1]]
    i = g[a, 4] % len(n._trips)
    full = (
        (g[a, 7] == n._offsets[i])
        & (g[b, 7] + 2 == n._offsets[i + 1])
        & (g[a, 0] >= 6 * 3600)
        & (g[a, 0] < 11 * 3600)
        & (g[b, 1] > g[a, 0])
    )
    a, b, i = a[full], b[full], i[full]
    ids = dict(n.db.execute("SELECT i,shape FROM trips WHERE shape IS NOT NULL"))
    names = [ids.get(k) for k in i]
    wanted = set(names)
    km = {}
    for key, raw in n.db.execute("SELECT id,points FROM shapes"):
        if key not in wanted:
            continue
        points = json.loads(raw)
        if len(points) > 1:
            km[key] = np.linalg.norm(np.diff(project(points), axis=0), axis=1).sum() / 1000
    duration = (g[b, 1] - g[a, 0]) / 60
    length = np.array([km.get(x, 0.0) for x in names])
    return a, b, i, length, duration


def benchmark(region, a, length, duration):
    rows = []
    for line, measures in FIELD.items():
        ring = 0 if line.startswith("Paris") else 1 if line.startswith("PC") else 2
        for j, (km, speed) in enumerate(measures):
            ok = (region[a] == ring) & (abs(length - km) <= km * 0.15)
            if not ok.any():
                raise ValueError("Not enough comparable GTFS bus trips")
            expected = np.median(duration[ok] / length[ok]) * km
            rows.append(
                {
                    "line": line,
                    "variant": j + 1,
                    "ring": ring,
                    "km": km,
                    "observed": km * 60 / speed,
                    "before": float(expected),
                    "peers": int(ok.sum()),
                    "split": "test" if line in RESERVED else "train",
                }
            )
    return rows


def actual(file, n, p, region, a, b, i, duration):
    """An optional independently observed weekday stop-to-stop log. Exact
    feed trip and terminal IDs prevent matching an old route by display name."""
    keys = set(i)
    trips = {trip: k for k, trip in n.db.execute("SELECT i,id FROM trips") if k in keys}
    lookup = {k: j for j, k in enumerate(i)}
    rows = []
    seen = set()
    with Path(file).open(encoding="utf-8-sig") as src:
        for row in csv.DictReader(src):
            j = lookup.get(trips.get(row["trip_id"]))
            if j is None:
                raise ValueError("Unknown or incomplete morning bus trip")
            g = p.graph
            if (
                row["origin"] != n.stops[g[a[j], 2]]["id"]
                or row["destination"] != n.stops[g[b[j], 3]]["id"]
            ):
                raise ValueError("Wrong trip endpoints")
            line = n.routes[g[a[j], 5]]["id"]
            value = float(row["elapsed_seconds"])
            if not 0 < value < 24 * 3600 or row["split"] not in ("train", "test"):
                raise ValueError("Invalid measured timing or split")
            day = date.fromisoformat(row["date"])
            if day.weekday() > 4:
                raise ValueError("Expected weekday bus observations")
            key = (row["trip_id"], day)
            if key in seen:
                raise ValueError("Duplicate bus observation")
            seen.add(key)
            rows.append(
                {
                    "line": line,
                    "ring": int(region[a[j]]),
                    "observed": value / 60.0,
                    "before": float(duration[j]),
                    "split": row["split"],
                }
            )
    return rows


def tune(rows):
    train = {r["line"] for r in rows if r["split"] == "train"}
    test = {r["line"] for r in rows if r["split"] == "test"}
    if not train or not test or train & test:
        raise ValueError("Reserve complete lines for independent testing")
    factors = []
    for zone in range(3):
        group = [r for r in rows if r["ring"] == zone and r["split"] == "train"]
        # Published service is the lower bound. Weight lines equally so many
        # variants on a single line cannot dominate an entire ring.
        ratios = [
            np.median([r["observed"] / r["before"] for r in group if r["line"] == k])
            for k in sorted({r["line"] for r in group})
        ]
        factors.append(float(np.clip(np.median(ratios), 1, 1.20)) if ratios else 1.0)
    for r in rows:
        r["after"] = r["before"] * factors[r["ring"]]
    return factors


def fit_bus(n, p, file=None):
    region = groups(n, p)
    a, b, i, km, duration = trips(n, p, region)
    rows = actual(file, n, p, region, a, b, i, duration) if file else benchmark(region, a, km, duration)
    return {
        "source": SOURCE if not file else digest(Path(file)),
        "direct": bool(file),
        "trips": len(a),
        "rows": rows,
        "factors": tune(rows),
    }, region
