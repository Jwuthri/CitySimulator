"""Bind tuned parameters to the same population, street graph and timetable."""

import json
from pathlib import Path

import numpy as np
from numba import njit

from ...gtfs.census import digest
from .fit import SEED, background


@njit(cache=True)
def retime(g, order, factors, region):
    """Preserve first departures, scheduled dwell and segment order.
    Round cumulative time, avoiding cumulative per-stop rounding errors."""
    out = g.copy()
    trip = -1
    start = 0
    lag = 0.0
    for i in order:
        if trip != g[i, 4]:
            trip = g[i, 4]
            start = g[i, 0]
            lag = 0.0
        if region[i] < 0:
            continue
        out[i, 0] += round(lag)
        lag = (g[i, 1] - start) * (factors[region[i]] - 1)
        out[i, 1] += round(lag)
    return out


def apply(path, model, w):
    path = Path(path)
    area = path.with_name("areas.npy")
    cfg = json.loads(path.read_text())
    if (
        cfg.get("version") not in (1, 2, 3)
        or cfg["paths"] != model.meta
        or cfg["seed"] != SEED
        or cfg["areas_hash"] != digest(area)
    ):
        raise ValueError("Recalibrate for this timetable, demand and road network")
    params = cfg["params"]
    region = np.load(area, allow_pickle=False)
    factors = np.asarray(cfg["factors"], dtype=float)
    if (
        region.shape != (len(w.lines),)
        or region.dtype != np.int8
        or np.any((region < -1) | (region > 2))
        or factors.shape != (3,)
        or not np.all((1 <= factors) & (factors <= 1.2))
        or not (
            0 <= params["extra"] <= 1
            and 0 <= params["spread"] <= 1
            and 0.75 <= params["capacity"] <= 1.5
        )
    ):
        raise ValueError("Invalid calibration parameters")
    d = model.d
    if cfg["version"] >= 2:
        from .local import extend

        file = path.with_name("balanced.npz" if cfg.get("balanced") else "journeys.npz")
        if cfg.get("journeys_hash") != digest(file) or not all(
            0 <= params.get(key, -1) <= 1 for key in ("diary", "service")
        ):
            raise ValueError("Invalid local journey profile")
        extend(d, file, model.meta, len(model.roads.src))
    elif "diary" in params or "service" in params:
        raise ValueError("Local journeys require a version 2 profile")
    n = len(d.depart)
    bg, d.depart = background(d, params)
    if cfg["version"] == 3:
        bg, d.depart = resample(path, cfg, bg, d.depart)
    d.row = np.r_[bg, d.row[n:]]
    distances = np.r_[0.0, np.cumsum(model.roads.metres[d.path], dtype="f8")]
    d.km = np.diff(distances[d.ptr])[d.row] / 1000
    model.capacity = params["capacity"]
    model.reference = retime(w.p.graph, w.ix[0], factors, region)
    model.profile = cfg


def resample(path, cfg, rows, times):
    """Only resample complete background journeys. Never include passenger probes."""
    name = cfg["assignment"]
    if name not in ("spatial", "history"):
        raise ValueError("Unknown traffic assignment")
    src = path.parent / "forecast" / (name + ".npz")
    if digest(src) != cfg["assignment_hash"]:
        raise ValueError("Traffic assignment changed")
    with np.load(src) as archive:
        ix = archive["ix"]
        ids = archive["ids"]
        start = archive["depart"]
    if (
        ix.ndim != 1
        or not len(ix)
        or ix.dtype.kind != "i"
        or ix.min() < 0
        or ix.max() >= len(rows)
        or not np.array_equal(ids, rows[ix])
        or start.shape != ids.shape
        or start.dtype != times.dtype
        or np.any(abs(start.astype(float) - times[ix]) > 150)
    ):
        raise ValueError("Traffic assignment does not match the source journeys")
    return rows[ix], start
