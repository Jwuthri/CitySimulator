"""Pair identical mornings, shift bus events, then replay the capacity queue."""

import json
from types import SimpleNamespace

import numpy as np
from numba import njit

from ..gtfs.choices import CAR
from ..gtfs.replay import index, replay
from . import ROOT
from .queues import BIN, BINS, START, assign
from .routing import roads


@njit(cache=True)
def shift(graph, order, key, path, ptr, reserved, change):
    """Use the timetable as the reference traffic condition. Carry delay
    down a trip, allowing modest recovery and no early departures."""
    g = graph.copy()
    lag = 0.0
    trip = -1
    for i in order:
        if graph[i, 4] != trip:
            trip = graph[i, 4]
            lag = 0.0
        g[i, 0] += round(lag)
        if key[i] >= 0:
            s = max(0, min(BINS - 1, (g[i, 0] - START) // BIN))
            extra = 0.0
            for j in range(ptr[key[i]], ptr[key[i] + 1]):
                e = path[j]
                if not reserved[e]:
                    extra += change[e, s]
            duration = graph[i, 1] - graph[i, 0]
            lag = max(0.0, lag + max(-0.25 * duration, extra - lag * 0.05))
        g[i, 1] += round(lag)
    return g


def board(w, chosen, shifted=None):
    """Rebuild next departures after overtakes. Align final arrival corrections
    and segment loads with the original timetable used by the learning engine."""
    k = w.ids, chosen
    m = w.menu
    g = w.p.graph
    ix = w.ix
    legs = m.legs
    first, last = m.first[k], m.last[k]
    scheduled = m.arrival[k]
    if shifted is not None:
        order = np.argsort(shifted[:, 0], kind="stable")
        inv = np.empty(len(order), dtype="i4")
        inv[order] = np.arange(len(order))
        valid = last > first
        end = legs[last[valid] - 1, 1]
        scheduled[valid] += shifted[end, 1] - g[end, 1]
        g = shifted[order]
        ix = index(w.n, g)
        legs = legs.copy()
        legs[:, :2] = inv[legs[:, :2]]
    result = replay(
        g, *ix, w.cap, w.weight, w.p.meta["grace"] * 60, legs, first, last, m.depart[k], scheduled
    )
    if shifted is not None:
        result = (*result[:6], result[6][inv], result[7][inv])
    return result


def read(path):
    with np.load(path) as z:
        return SimpleNamespace(**z)


class Streets:
    """One immutable background plus a daily assignment of people choosing car.
    A shadow control observes congestion but doesn't contribute any new traffic."""

    def __init__(self, w, folder=ROOT, cycle=80, *, profile=None):
        self.p = w.p
        self.cycle = cycle
        self.meta = json.loads((folder / "paths.json").read_text())
        if self.meta.get("version") != 2:
            raise ValueError("Rebuild the street paths using the current street model.")
        self.network = json.loads((folder / "roads.json").read_text())
        if (self.meta["plan"], self.meta["graph"], self.meta["road"], self.meta["weight"]) != (
            w.p.meta["plan_hash"],
            w.p.meta["graph_hash"],
            self.network["sha256"],
            w.weight,
        ):
            raise ValueError("Road or trip data changed. Rebuild the street paths.")
        self.roads = roads(folder)
        self.bus = read(folder / "buses.npz")
        d = self.d = read(folder / "driving.npz")
        if not np.all(d.ok):
            raise ValueError("Unroutable vehicle trips. Check network connectivity.")
        self.capacity = 1.0
        self.reference = None
        self.profile = None
        if profile is not None:
            from .calibration.profile import apply

            apply(profile, self, w)
        self.n = n = len(d.depart)
        self.time = w.menu.depart[:, CAR].copy()
        # Drive non-interacting probes through the same queues once. No
        # synthetic demand is reassigned to transit in the control.
        self.base, self.volume, self.area = assign(
            self.roads,
            d,
            d.row,
            np.r_[d.depart, self.time],
            w.weight,
            cycle,
            active=n,
            capacity=self.capacity,
        )
        self.control = False

    def run(self, w, chosen, capture=False):
        if w.p is not self.p or not np.array_equal(self.time, w.menu.depart[:, CAR]):
            raise ValueError("Incompatible commute menu")
        d, n, weight = self.d, self.n, w.weight
        drivers = np.flatnonzero(chosen == CAR)
        starts = self.time[drivers]
        ids = n + drivers
        shift_graph = self.reference
        duration = self.base[ids]
        diff = np.zeros(n, dtype="i4")
        lag = np.zeros(len(w.lines), dtype="i4")
        volume, area = self.volume, self.area
        if len(ids) and not self.control:
            times, volume, area = assign(
                self.roads,
                d,
                np.r_[d.row[:n], d.row[ids]],
                np.r_[d.depart, starts],
                weight,
                self.cycle,
                capacity=self.capacity,
            )
            duration = times[n:]
            diff = times[:n] - self.base[:n]
            b = self.bus
            shift_graph = shift(
                w.p.graph if self.reference is None else self.reference,
                w.ix[0],
                b.key,
                b.path,
                b.ptr,
                self.roads.bus,
                area - self.area,
            )
            # The bus impact is relative to the same fitted baseline. Count
            # existing bus timing corrections in both passenger replays.
            reference = w.p.graph if self.reference is None else self.reference
            lag = shift_graph[:, 1] - reference[:, 1]
        result = board(w, chosen, shift_graph)
        result[0][drivers] = starts + duration + 480
        if capture:
            self.snapshot = (volume, area, lag, diff)
        stats = {
            "added_car_trips": len(ids) * weight,
            "peak_added_halfhour": int(np.bincount(starts // 1800, minlength=48).max()) * weight,
            "extra_car_km": round(float(d.km[ids].sum()) * weight, 2),
            "background_hours": round(float(diff.sum()) * weight / 3600, 2),
            "car_minutes": round(float(duration.mean()) / 60, 2) if len(ids) else None,
            "bus_stops_late": int((lag >= 60).sum()),
            "bus_seconds": round(float(lag.sum()) / self.meta["bus_segments"], 3),
        }
        return result, stats
