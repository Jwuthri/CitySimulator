"""Retain planned paths. Shift shared-lane bus calls and replay both peaks."""

import json
from types import SimpleNamespace

import numpy as np
from numba import njit

from ..gtfs import HOME
from ..gtfs.assignment import Plans
from ..gtfs.capacity import capacities
from ..gtfs.census import digest
from ..gtfs.choices import WALK
from ..gtfs.replay import index, replay
from ..streets import ROOT
from ..streets.traffic import read
from . import DATA


@njit(cache=True)
def adjust(g, order, key, ptr, path, reserved, change):
    """Hourly changes above the healthy road baseline, no early departures."""
    out = g.copy()
    lag = 0.0
    count = 0
    for k in range(len(order)):
        i = order[k]
        if k == 0 or g[i, 4] != g[order[k - 1], 4]:
            lag = 0.0
        out[i, 0] += round(lag)
        if key[i] >= 0:
            slot = min(23, out[i, 0] // 3600)
            extra = 0.0
            for j in range(ptr[key[i]], ptr[key[i] + 1]):
                edge = path[j]
                if not reserved[edge]:
                    extra += change[edge, slot]
            lag = max(0.0, lag + max(-0.25 * (g[i, 1] - g[i, 0]), extra - 0.05 * lag))
        out[i, 1] += round(lag)
        if k + 1 == len(order) or g[i, 4] != g[order[k + 1], 4]:
            count += lag >= 60
    return out, count


def peak(n, p, b, ids, key, menu):
    if menu is None:
        depart = p.requests[:, 4]
        first, last = p.offsets[:-1], p.offsets[1:]
        legs = p.legs
        arrival = p.arrivals
    else:
        with np.load(HOME / "learning/state.npz") as state:
            if json.loads(str(state["meta"]))["plan"] != p.meta:
                raise ValueError("Workday plans changed")
            indexer = ids, b.choice[ids]
            first = state["first"][indexer]
            last = state["last"][indexer]
            legs = state["legs"]
            depart = b.depart[ids]
            arrival = state["arrival"][indexer]
            if not np.array_equal(depart, state["depart"][indexer]):
                raise ValueError("Commute checkpoint differs from the road run")
    return SimpleNamespace(
        g=p.graph,
        ids=ids,
        key=key,
        first=first,
        last=last,
        legs=legs,
        depart=depart,
        arrival=arrival,
        ix=index(n, p.graph),
    )


class Timetable:
    def __init__(self, n, p, b, seed):
        self.n = n
        self.unit = p.meta["weight"]
        self.cap = capacities(n, {})
        self.bus = read(ROOT / "buses.npz")
        am = np.flatnonzero(b.choice < WALK)
        pm = am[b.after[am] >= 0]
        evening = Plans.load(n, DATA / "evening.npz")
        if evening.meta["demand"] != {
            "seed": seed,
            "morning": digest(ROOT / "impact/people.npz"),
        }:
            raise ValueError(
                "Rebuild the evening plans for the current branch and seed"
            )
        # Map published PM calls via directed stop pairs seen in the morning.
        g = evening.graph
        bus = np.array([r["mode"] == "bus" for r in n.routes])[g[:, 5]]
        pair = lambda graph: graph[:, 2].astype("i8") * len(n.stops) + graph[:, 3]
        ok = self.bus.key >= 0
        keys, src = np.unique(pair(p.graph)[ok], return_index=True)
        selected = pair(g)[bus]
        ix = np.minimum(len(keys) - 1, np.searchsorted(keys, selected))
        key = np.full(len(g), -1, dtype="i4")
        key[bus] = np.where(keys[ix] == selected, self.bus.key[ok][src[ix]], -1)
        self.coverage = [int((key >= 0).sum()), int(bus.sum())]
        self.peaks = [
            peak(n, p, b, am, self.bus.key, True),
            peak(n, evening, b, pm, key, None),
        ]
        self.size = len(b.choice)

    def run(self, reserved, change=None):
        commute = np.full((self.size, 2, 2), -1, dtype="i4")
        logs = []
        for j, x in enumerate(self.peaks):
            g, ix, legs = x.g, x.ix, x.legs
            scheduled = x.arrival.copy()
            late = 0
            if change is not None:
                shifted, late = adjust(
                    g, ix[0], x.key, self.bus.ptr, self.bus.path, reserved, change
                )
                sort = np.argsort(shifted[:, 0], kind="stable")
                inv = np.empty(len(sort), dtype="i4")
                inv[sort] = np.arange(len(sort))
                ok = x.last > x.first
                ends = legs[x.last[ok] - 1, 1]
                scheduled[ok] += shifted[ends, 1] - g[ends, 1]
                g = shifted[sort]
                ix = index(self.n, g)
                legs = legs.copy()
                legs[:, :2] = inv[legs[:, :2]]
            arr, wait, miss, refused, *_ = replay(
                g,
                *ix,
                self.cap,
                self.unit,
                7200,
                legs,
                x.first,
                x.last,
                x.depart,
                scheduled,
            )
            commute[x.ids, j, 0] = x.depart
            commute[x.ids, j, 1] = arr
            logs.append(
                {
                    "requests": len(arr) * self.unit,
                    "unserved": int(sum(arr < 0)) * self.unit,
                    "missed": int(sum(miss > 0)) * self.unit,
                    "denied": int(sum(refused > 0)) * self.unit,
                    "waiting_hours": round(float(wait.sum()) * self.unit / 3600, 1),
                    "delayed_buses": int(late),
                }
            )
        return commute, logs
