"""Parallel scheduled route choice, before boarding limits are imposed."""

import hashlib
import json
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass

import numpy as np
from numba import njit

from .census import DATA, generate, walking


@njit(cache=True, nogil=True)
def _scan(rows, run, requests, walk_index, walk, link_index, links, horizon, paths, arrivals, avoid):
    """Independent connection scans. One scratchpad per thread.

    A reached run retains its original boarding row and incoming leg. A later
    improvement at that platform must not change the history of a passenger
    who has already left on the run.
    """
    n = len(link_index) - 1
    count = int(run.max()) + 1
    seen = np.full(count, -1, np.int32)
    first = np.empty(count, np.int32)
    previous = np.empty(count, np.int32)
    walk_time = np.empty(count, np.int32)
    ready = np.empty(n, np.int32)
    reached = np.empty(n, np.int32)
    parent = np.empty(n, np.int32)
    egress = np.full(n, -1, np.int32)
    for i in range(len(requests)):
        a, b, t = requests[i, 2], requests[i, 3], requests[i, 4]
        if walk_index[a] == walk_index[a + 1] or walk_index[b] == walk_index[b + 1]:
            arrivals[i] = -2
            continue
        best = t + horizon + 1
        ready.fill(best)
        reached.fill(best)
        for j in range(walk_index[a], walk_index[a + 1]):
            s, c = walk[j, 0], walk[j, 1]
            ready[s], parent[s] = t + c, -1
        for j in range(walk_index[b], walk_index[b + 1]):
            egress[walk[j, 0]] = walk[j, 1]
        final = -1
        for j in range(np.searchsorted(rows[:, 0], t), len(rows)):
            dep = rows[j, 0]
            if dep >= best:
                break
            if rows[j, 5] == avoid[i]:
                continue
            trip = run[j]
            src = rows[j, 2]
            if seen[trip] != i:
                if ready[src] > dep or rows[j, 6] & 1:
                    continue
                seen[trip] = i
                first[trip] = j
                p = parent[src]
                previous[trip] = p
                walk_time[trip] = ready[src] - (rows[p, 1] if p >= 0 else t)
            arr = rows[j, 1]
            dst = rows[j, 3]
            if arr >= reached[dst] or arr >= best or rows[j, 6] & 2:
                continue
            reached[dst] = arr
            if egress[dst] >= 0 and arr + egress[dst] < best:
                best, final = arr + egress[dst], j
            for k in range(link_index[dst], link_index[dst + 1]):
                s = links[k, 0]
                when = arr + links[k, 1]
                if when < ready[s]:
                    ready[s], parent[s] = when, j
        for j in range(walk_index[b], walk_index[b + 1]):
            egress[walk[j, 0]] = -1
        if final == -1:
            continue
        arrivals[i] = best
        pos = paths.shape[1]
        while final >= 0:
            pos -= 1
            if pos < 0:
                raise ValueError("Too many transfers for route buffer")
            trip = run[final]
            paths[i, pos, 0] = first[trip]
            paths[i, pos, 1] = final
            paths[i, pos, 2] = walk_time[trip]
            final = previous[trip]


@dataclass
class Plans:
    meta: dict
    points: np.ndarray
    requests: np.ndarray  # INSEE home, workplace, access index, egress index, request time
    offsets: np.ndarray  # each request owns legs[offsets[i]:offsets[i+1]]
    legs: np.ndarray  # index of boarding arc, last ridden arc, seconds to reach platform
    arrivals: np.ndarray  # includes egress, -1 no itinerary, -2 no access
    graph: np.ndarray

    def __post_init__(self):
        identity = hashlib.sha256()
        for data in (self.points, self.requests, self.offsets, self.legs, self.arrivals):
            identity.update(np.ascontiguousarray(data))
        value = identity.hexdigest()
        if self.meta.setdefault("plan_hash", value) != value:
            raise ValueError("Journey plans changed")

    def save(self, path):
        np.savez_compressed(
            path,
            meta=json.dumps(self.meta),
            points=self.points,
            requests=self.requests,
            offsets=self.offsets,
            legs=self.legs,
            arrivals=self.arrivals,
        )

    @classmethod
    def load(cls, n, path):
        with np.load(path, allow_pickle=False) as z:
            meta = json.loads(str(z["meta"]))
            if n.meta["sha256"] != meta["timetable"] or meta["format"] != 1:
                raise ValueError("Wrong feed or plan version")
            graph = connections(n, meta)
            if hashlib.sha256(graph).hexdigest() != meta["graph_hash"]:
                raise ValueError("Timetable ordering changed. Recompute plans.")
            return cls(meta, z["points"], z["requests"], z["offsets"], z["legs"], z["arrivals"], graph)


def connections(n, meta):
    graph = n.interval(n._date(meta["day"]), meta["start"], meta["end"])
    if meta["closed"]:
        graph = graph[~np.isin(graph[:, 5], [n.route_key[k] for k in meta["closed"]])]
    return np.ascontiguousarray(graph)


def route(
    n,
    day,
    points,
    requests,
    *,
    weight=1,
    workers=6,
    radius=600,
    horizon=180,
    grace=120,
    closed=(),
    details=None,
):
    """Earliest scheduled paths. Grace reserves timetable coverage for later retries."""
    requests = np.ascontiguousarray(requests, dtype="i4")
    points = np.ascontiguousarray(points, dtype=float)
    if not (
        1 <= workers <= 32
        and 1 <= horizon <= 720
        and 0 <= grace <= 720
        and type(weight) is int
        and weight > 0
    ):
        raise ValueError("Invalid workers, horizon, grace or rider weight")
    if (
        requests.ndim != 2
        or requests.shape[1] != 5
        or not len(requests)
        or np.any(requests[:, 2:4] < 0)
        or np.any(requests[:, 2:4] >= len(points))
        or requests[:, 4].min() < 0
        or requests[:, 4].max() >= 86400
    ):
        raise ValueError("Supply valid endpoint indices and local departure seconds")
    meta = {
        "format": 1,
        "day": day,
        "timetable": n.meta["sha256"],
        "weight": weight,
        "horizon": horizon,
        "grace": grace,
        "radius": radius,
        "closed": sorted(closed),
        "demand": details,
        "start": int(requests[:, 4].min()),
        "end": int(requests[:, 4].max()) + (horizon + grace) * 60 + 1,
    }
    graph = connections(n, meta)
    meta["graph_hash"] = hashlib.sha256(graph).hexdigest()
    offsets, legs, arrivals = scan(graph, requests, access_links(n, points, radius), horizon, workers)
    return Plans(meta, points, requests, offsets, legs, arrivals, graph)


def access_links(n, points, radius):
    wi, w = walking(n, points, radius)
    links = []
    ptr = [0]
    for i in range(len(n.stops)):
        links.append((i, n.self_transfer.get(i, 120)))
        links.extend(n.links.get(i, ()))
        ptr.append(len(links))
    ptr = np.asarray(ptr, dtype="i4")
    links = np.asarray(links, dtype="i4")
    return wi, w, ptr, links


def scan(graph, requests, access, horizon, workers, avoid=None):
    wi, w, ptr, links = access
    if avoid is None:
        avoid = np.full(len(requests), -1, dtype="i4")
    arrivals = np.full(len(requests), -1, dtype="i4")
    paths = np.full((len(requests), 24, 3), -1, dtype="i4")
    if len(graph):
        run = np.unique(graph[:, 4], return_inverse=True)[1].astype("i4")

        def solve(s):
            _scan(
                graph, run, requests[s], wi, w, ptr, links, horizon * 60, paths[s], arrivals[s], avoid[s]
            )

        # Compile once before releasing all the worker threads.
        solve(slice(0, 1))
        with ThreadPoolExecutor(max_workers=workers) as pool:
            chunk = max(256, len(requests) // (workers * 3))
            list(pool.map(solve, [slice(k, k + chunk) for k in range(1, len(requests), chunk)]))
    valid = paths[:, :, 0] >= 0
    offsets = np.r_[0, np.cumsum(valid.sum(axis=1))].astype("i4")
    return offsets, paths[valid], arrivals


def plan(n, day, folder=DATA, *, seed=42, weight=5, participation=0.75, **kwargs):
    points, requests, meta = generate(n, folder, weight=weight, participation=participation, seed=seed)
    return route(n, day, points, requests, weight=weight, details=meta, **kwargs)
