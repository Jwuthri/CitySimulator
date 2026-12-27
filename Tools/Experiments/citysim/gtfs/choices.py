"""Generate feasible alternatives for riders who have experienced crowding."""

import numpy as np
from numba import njit

from .assignment import access_links, scan
from .census import project

ORIGINAL, EARLY, LATE, DETOUR, WALK, BIKE, CAR = range(7)
OPTIONS = ("Original", "Earlier", "Later", "Other route", "Walk", "Bike", "Car")
MODES = (
    "bus",
    "metro",
    "train",
    "rer",
    "tram",
    "shuttle",
    "cable",
    "funicular",
    "walk",
    "bike",
    "car",
    "none",
)


def pressure(plans, baseline):
    """Find the most crowded planned boarding, favoring the first denial."""
    rider = np.repeat(np.arange(len(plans.requests)), np.diff(plans.offsets))
    board = plans.legs[:, 0]
    g = plans.graph
    ratio = baseline.load[board] / baseline.capacity[g[board, 5]]
    avoid = np.full(len(plans.requests), -1, dtype="i4")
    ix = np.flatnonzero(ratio >= 0.9)
    # Stable tie-break by leg order.
    if len(ix):
        idx = ix[np.lexsort((ix, -ratio[ix], rider[ix]))]
        first = idx[np.r_[True, np.diff(rider[idx]) != 0]]
        avoid[rider[first]] = g[board[first], 5]
    for j in sorted(baseline.rejections, reverse=True):
        avoid[rider[j]] = g[board[j], 5]
    return avoid


def alternatives(p, access, avoid, workers):
    riders = np.flatnonzero(avoid >= 0).astype("i4")
    requests = np.repeat(p.requests[riders], 3, axis=0)
    forbidden = np.full(len(requests), -1, dtype="i4")
    forbidden[2::3] = avoid[riders]
    requests[::3, 4] -= 900
    requests[1::3, 4] += 600
    # Reject options outside the frozen timetable rather than silently moving
    # their requested departure to the edge of the service window.
    valid = (requests[:, 4] >= p.meta["start"]) & (
        requests[:, 4] + p.meta["horizon"] * 60 <= p.meta["end"]
    )
    offsets, legs, arrivals = scan(p.graph, requests, access, p.meta["horizon"], workers, forbidden)
    arrivals[~valid] = -1
    return {
        "riders": riders,
        "avoid": avoid[riders],
        "depart": requests[:, 4],
        "offsets": offsets,
        "legs": legs,
        "arrivals": arrivals,
    }


@njit(cache=True)
def _describe(
    graph, legs, first, last, modes, departure, arrival, ids, option, primary, changed, effort
):
    for i in ids:
        a, b = first[i, option], last[i, option]
        if arrival[i, option] < 0 or a == b:
            continue
        old = first[i, 0]
        different = (b - a) != (last[i, 0] - old)
        longest = -1
        previous = departure[i, option]
        cost = 0.0
        for j in range(a, b):
            x, y, walk = legs[j]
            line = graph[x, 5]
            if not different and line != graph[legs[old + j - a, 0], 5]:
                different = True
            duration = graph[y, 1] - graph[x, 0]
            if duration > longest:
                primary[i, option] = modes[line]
                longest = duration
            cost += 0.30 * walk + 0.4 * (graph[x, 0] - previous - walk)
            previous = graph[y, 1]
        effort[i, option] = cost + 0.30 * (arrival[i, option] - previous) + 90 * (b - a - 1)
        changed[i, option] = different


class Menu:
    """Fixed options and append-only transit alternatives. No experienced cost is shared."""

    def __init__(self, n, p, seed, workers, car_share, bike_share):
        self.p = p
        self.n = n
        self.workers = workers
        self.access = None
        self.legs = p.legs
        self.size = len(p.requests)
        self.ids = np.arange(self.size, dtype="i4")
        m = self.size
        self.first = np.zeros((m, 7), dtype="i4")
        self.last = self.first.copy()
        self.first[:, 0], self.last[:, 0] = p.offsets[:-1], p.offsets[1:]
        self.depart = np.repeat(p.requests[:, 4, None], 7, axis=1)
        self.arrival = np.full((m, 7), -1, dtype="i4")
        self.arrival[:, 0] = p.arrivals
        self.mode = np.full((m, 7), MODES.index("none"), dtype="i1")
        self.different = np.zeros((m, 7), dtype=bool)
        self.effort = np.zeros((m, 7), dtype="f4")
        self.tried = np.zeros(m, dtype=bool)
        self.routemodes = np.array([MODES.index(r["mode"]) for r in n.routes], dtype="i1")
        self.describe(self.ids, 0)
        rng = np.random.default_rng(seed)
        self.target = np.where(p.arrivals >= 0, p.arrivals, p.requests[:, 4] + 3600) + rng.integers(
            0, 901, m, dtype="i4"
        )
        self.inertia = rng.integers(150, 481, m, dtype="i4")
        self.flex = rng.random(m) < 0.8
        xy = project(p.points)
        d = np.maximum(400, 1.25 * np.linalg.norm(xy[p.requests[:, 2]] - xy[p.requests[:, 3]], axis=1))
        self.distance = d
        for option, mode, duration, penalty, allowed in (
            (WALK, "walk", d / 1.25, 180 + 0.16 * d, d <= 2200),
            (BIKE, "bike", d / 4.0 + 180, 600 + 0.05 * d, (d <= 12000) & (rng.random(m) < bike_share)),
            (CAR, "car", d / 8.0 + 480, 1200 + rng.integers(0, 900, m), rng.random(m) < car_share),
        ):
            # Leave close to the original time while aiming for the work deadline.
            duration = np.ceil(duration).astype("i4")
            depart = np.clip(
                self.target - duration - 300, p.requests[:, 4] - 1200, p.requests[:, 4] + 1200
            )
            self.depart[:, option] = np.clip(depart, 0, 86399)
            self.arrival[:, option] = np.where(allowed, self.depart[:, option] + duration, -1)
            self.effort[:, option] = penalty
            self.mode[:, option] = MODES.index(mode)

    def describe(self, ids, k):
        _describe(
            self.p.graph,
            self.legs,
            self.first,
            self.last,
            self.routemodes,
            self.depart,
            self.arrival,
            ids,
            k,
            self.mode,
            self.different,
            self.effort,
        )

    def extend(self, wanted, cached=None):
        avoid = np.where(self.tried, -1, wanted)
        ids = np.flatnonzero(avoid >= 0)
        if not len(ids):
            return ids
        if (
            cached is not None
            and np.array_equal(cached["riders"], ids)
            and np.array_equal(cached["avoid"], avoid[ids])
        ):
            batch = cached
        else:
            if self.access is None:
                self.access = access_links(self.n, self.p.points, self.p.meta["radius"])
            batch = alternatives(self.p, self.access, avoid, self.workers)
        self.tried[ids] = True
        offset = len(self.legs)
        self.legs = np.concatenate([self.legs, batch["legs"]])
        self.first[ids, 1:4] = batch["offsets"][:-1].reshape(-1, 3) + offset
        self.last[ids, 1:4] = batch["offsets"][1:].reshape(-1, 3) + offset
        self.depart[ids, 1:4] = batch["depart"].reshape(-1, 3)
        self.arrival[ids, 1:4] = batch["arrivals"].reshape(-1, 3)
        self.arrival[ids[~self.flex[ids]], 1:3] = -1
        for k in (EARLY, LATE, DETOUR):
            self.describe(ids, k)
        return ids

    def prior(self, ids):
        finish = self.arrival[ids]
        diff = finish - self.target[ids, None]
        cost = finish - self.depart[ids] + self.effort[ids] + np.maximum(1.8 * diff, -0.24 * diff)
        # Failed original trips must still be selectable if no option is feasible.
        cost[finish < 0] = 1.0e8
        cost[:, 0] = np.where(finish[:, 0] < 0, 14400, cost[:, 0])
        return cost.astype("f4")
