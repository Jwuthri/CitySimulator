"""Batched directed road routing. Landmark bounds share one search index per mode."""

import heapq
import json
from concurrent.futures import ThreadPoolExecutor
from types import SimpleNamespace

import numpy as np
from numba import njit
from scipy.sparse import csr_matrix
from scipy.sparse.csgraph import connected_components, dijkstra
from scipy.spatial import cKDTree

from ..gtfs.census import project
from . import ROOT
from .importer import DEFAULTS


def roads(folder=ROOT):
    with np.load(folder / "roads.npz") as f:
        r = SimpleNamespace(**f)
    r.continued = continue_lanes(r)
    r.free = r.metres * 3.6 / (0.85 * r.speed)
    r.rate = np.array([v[2] for v in DEFAULTS.values()])[r.kind] * (r.lanes - r.bus)
    # Uniform arrival at an 80-second traffic light, 40 seconds green.
    r.cost = (r.free + np.array([0.0, 10.0, 4.0, 2.0])[r.control] + (r.kind == 13) * 6).astype("f4")
    return r


def continue_lanes(r):
    """A one-in, one-out join between same-class carriageways often just
    marks a change of OSM way. Borrow a tagged cross section for one way
    only. No transfer across a fork, merge, two-way road or bus lane."""
    indegree = np.bincount(r.dst, minlength=len(r.node))
    outdegree = np.bincount(r.src, minlength=len(r.node))
    join = (indegree == 1) & (outdegree == 1)
    before = np.empty(len(join), dtype="i4")
    before[r.dst] = np.arange(len(r.dst))
    b = np.flatnonzero(join[r.src])
    a = before[r.src[b]]
    same = (
        (r.way[a] != r.way[b])
        & (r.kind[a] == r.kind[b])
        & (r.src[a] != r.dst[b])
        & (r.bus[a] == 0)
        & (r.bus[b] == 0)
    )
    a, b = a[same], b[same]
    candidates = {}
    for source, target in ((a, b), (b, a)):
        ok = r.mapped[source] & ~r.mapped[target]
        for i, j in zip(source[ok], target[ok]):
            key = r.way[j], r.begin[j] < r.end[j]
            candidates[key] = min(candidates.get(key, 12), r.lanes[i])
    continued = np.zeros(len(r.lanes), bool)
    if candidates:
        ways = np.fromiter((k[0] for k in candidates), dtype="i8")
        for e in np.flatnonzero(~r.mapped & np.isin(r.way, ways) & (r.bus == 0)):
            lanes = candidates.get((r.way[e], r.begin[e] < r.end[e]))
            if lanes and lanes > r.lanes[e]:
                r.lanes[e] = lanes
                continued[e] = True
    return continued


def turns(r):
    """Compile simple no/only via-node relations into prohibited edge transitions."""
    nodes = {int(n): i for i, n in enumerate(r.node)}
    via = np.array([nodes.get(int(row[1]), -1) for row in r.restrictions])
    marked = np.zeros(len(nodes) + 1, bool)
    marked[via] = True

    def by_node(keys):
        out = {}
        for e in np.flatnonzero(marked[keys]):
            out.setdefault(keys[e], []).append(e)
        return out

    incoming = by_node(r.dst)
    outgoing = by_node(r.src)
    banned = set()
    for v, (a, _, b, only, uturn) in zip(via, r.restrictions):
        for e in incoming.get(v, ()):
            if r.way[e] != a:
                continue
            for f in outgoing.get(v, ()):
                if (r.way[f] == b) != bool(only) and (not uturn or r.dst[f] == r.src[e]):
                    banned.add((e, f))
    pairs = np.asarray(sorted(banned), dtype="i4").reshape(-1, 2)
    return offsets(pairs[:, 0], len(r.src)), pairs[:, 1].copy()


def offsets(keys, n):
    return np.r_[0, np.cumsum(np.bincount(keys, minlength=n))].astype("i4")


def landmarks(size, u, v, cost, xy, workers):
    # Reduce parallel links by minimum before constructing sparse matrices.
    key = u.astype("i8") * size + v
    order = np.argsort(key)
    starts = np.r_[0, np.flatnonzero(np.diff(key[order])) + 1]
    ij = order[starts]
    graph = csr_matrix(
        (np.minimum.reduceat(cost[order], starts), (u[ij], v[ij])), shape=(size, size)
    )
    _, labels = connected_components(graph, connection="strong")
    main = labels == np.argmax(np.bincount(labels))
    pts = xy[main]
    tree = cKDTree(pts)
    angles = np.arange(12) * np.pi / 6
    probes = xy[main].mean(0) + np.vstack(
        [rad * np.column_stack((np.sin(angles), np.cos(angles))) for rad in (12000, 48000)]
    )
    marks = np.unique(np.flatnonzero(main)[tree.query(probes)[1]])

    def distances(g):
        with ThreadPoolExecutor(workers) as pool:
            result = np.asarray(list(pool.map(lambda i: dijkstra(g, indices=i), marks)), dtype="f4")
        result[:, ~main] = 0
        return result

    bounds = np.stack([distances(graph), -distances(graph.T.tocsr())], axis=1).reshape(-1, size)
    return main, np.ascontiguousarray(bounds.T)


def headings(r):
    """Approach and exit bearings from the first and last geometry segments."""
    step = np.sign(r.end - r.begin)
    first = project(r.xy[r.begin + step] - r.xy[r.begin])
    last = project(r.xy[r.end] - r.xy[r.end - step])
    return np.column_stack(
        (np.arctan2(first[:, 1], first[:, 0]), np.arctan2(last[:, 1], last[:, 0]))
    ).astype("f4")


@njit(cache=True)
def turn_delay(bearings, e, f):
    # Seconds of additional route cost, clockwise from north in right-hand traffic.
    delta = (bearings[f, 0] - bearings[e, 1] + np.pi) % (2 * np.pi) - np.pi
    if abs(delta) < np.pi / 5:
        return 0.0
    if abs(delta) > 5 * np.pi / 6:
        return 30.0
    return 5.0 if delta > 0 else 13.0


@njit(cache=True, nogil=True)
def _search(src, dst, adj, idx, cost, forbid, invalid, bounds, pairs, limit, bearings=None):
    # Distances and predecessors are keyed by incoming arc so a banned turn
    # doesn't discard a legal alternative approach to that junction.
    dist = np.full(len(dst), np.inf)
    prev = np.full(len(dst), -1, np.int32)
    touched = np.empty(len(dst), np.int32)
    paths = np.empty(len(pairs) * 128 + 1, np.int32)
    offsets = np.zeros(len(pairs) + 1, np.int64)
    found = np.zeros(len(pairs), np.bool_)
    used = 0
    for i in range(len(pairs)):
        a, b = pairs[i]
        heap = [(0.0, -1)]
        count = 0
        while heap:
            _, e = heapq.heappop(heap)
            u = a if e == -1 else dst[e]
            if u == b:
                found[i] = True
                while e != -1:
                    if used == len(paths):
                        paths = np.concatenate((paths, np.empty(len(paths), np.int32)))
                    paths[used] = e
                    used += 1
                    e = prev[e]
                paths[offsets[i] : used] = paths[offsets[i] : used][::-1].copy()
                break
            base = 0.0 if e == -1 else dist[e]
            if base < 0:
                continue
            if e != -1:
                dist[e] = -base
            for k in range(adj[u], adj[u + 1]):
                f = idx[k]
                v = dst[f]
                if e != -1 and src[e] == v and adj[u + 1] - adj[u] > 1:
                    continue
                new = base + cost[f]
                if bearings is not None and e != -1 and adj[u + 1] - adj[u] > 1:
                    new += turn_delay(bearings, e, f)
                if new >= dist[f] or new > limit:
                    continue
                allowed = True
                if e != -1:
                    for j in range(forbid[e], forbid[e + 1]):
                        if invalid[j] == f:
                            allowed = False
                            break
                if not allowed:
                    continue
                if dist[f] == np.inf:
                    touched[count] = f
                    count += 1
                prev[f] = e
                dist[f] = new
                estimate = 0.0
                for l in range(bounds.shape[1]):
                    estimate = max(estimate, bounds[b, l] - bounds[v, l])
                # Modest bounded heuristic bias for the regional car assignment.
                heapq.heappush(heap, (new + 1.10 * estimate, np.int64(f)))
        offsets[i + 1] = used
        for k in range(count):
            dist[touched[k]] = np.inf
    return paths[:used].copy(), offsets, found


class Router:
    def __init__(self, r, workers=12, bus=False, cost=None, movements=False):
        self.bearings = headings(r) if movements else None
        self.workers = workers
        self.r = r
        cost = r.cost.copy() if cost is None else cost
        valid = r.public if bus else r.lanes > r.bus
        if bus:
            cost = r.metres * (1.0 - 0.25 * (r.bus > 0))
        u, v = r.src[valid], r.dst[valid]
        xy = project(r.pos)
        main, bounds = landmarks(len(xy), u, v, cost[valid], xy, workers)
        local = valid & ~np.isin(r.kind, [0, 1, 5, 6, 13])
        self.near = np.flatnonzero(
            main & (np.bincount(np.r_[r.src[local], r.dst[local]], minlength=len(xy)) > 0)
        )
        self.tree = cKDTree(xy[self.near])
        ids = np.flatnonzero(valid & main[r.src] & main[r.dst]).astype("i4")
        order = ids[np.argsort(r.src[ids], kind="stable")]
        self.cost = cost.astype("f4")
        self.args = (
            r.src,
            r.dst,
            offsets(r.src[order], len(xy)),
            order,
            self.cost,
            *turns(r),
            bounds,
        )
        self.limit = 60000.0 if bus else 8 * 3600.0

    def snap(self, points):
        d, i = self.tree.query(project(points))
        return self.near[i].astype("i4"), d

    def route(self, pairs):
        unique, rows = np.unique(np.asarray(pairs, dtype="i4"), axis=0, return_inverse=True)
        print(f"Routing {len(unique):,} distinct street pairs", flush=True)
        with ThreadPoolExecutor(self.workers) as pool:
            chunks = np.array_split(unique, self.workers)
            results = list(
                pool.map(lambda q: _search(*self.args, q, self.limit, self.bearings), chunks)
            )
        paths, idx, found = zip(*results)
        return {
            "path": np.concatenate(paths),
            "ptr": np.r_[0, np.concatenate([np.diff(x) for x in idx]).cumsum()],
            "ok": np.concatenate(found),
            "row": rows.ravel().astype("i4"),
        }


def lengths(data, metres):
    integral = np.r_[0.0, np.cumsum(metres[data["path"]], dtype="f8")]
    return np.diff(integral[data["ptr"]])[data["row"]]


def prepare(n, p, folder=ROOT, workers=12, seed=72):
    from .demand import aggregate, sample

    r = roads(folder)
    flows = aggregate()
    np.save(folder / "cars.npy", flows)
    xy, depart = sample(p, flows, seed)
    router = Router(r, workers)
    anchors, snap = router.snap(p.points)
    pairs = np.vstack((xy, p.requests[:, 2:4]))
    data = incremental(router, anchors[pairs], len(depart), p.meta["weight"])
    np.savez(folder / "driving.npz", **data, depart=depart, km=lengths(data, r.metres) / 1000)
    print("Car paths saved", flush=True)
    del router
    buses = np.array([s["mode"] == "bus" for s in n.routes])[p.graph[:, 5]]
    pairs, inv = np.unique(p.graph[buses, 2:4], axis=0, return_inverse=True)
    bus = Router(r, workers, bus=True)
    stops, d = bus.snap(n._positions)
    legs = bus.route(stops[pairs])
    direct = np.linalg.norm(np.diff(project(n._positions)[pairs], axis=1)[:, 0], axis=1)
    distance = lengths(legs, r.metres)
    valid = (distance > 0) & (d[pairs].max(1) < 300) & (distance < direct * 3 + 500)
    key = np.full(len(buses), -1, dtype="i4")
    key[buses] = np.where(valid, legs["row"], -1)[inv.ravel()]
    np.savez(folder / "buses.npz", **legs, key=key)
    meta = {
        "version": 2,
        "continued": int(r.continued.sum()),
        "seed": seed,
        "plan": p.meta["plan_hash"],
        "graph": p.meta["graph_hash"],
        "road": json.loads((folder / "roads.json").read_text())["sha256"],
        "car_workers": float(flows[:, 2].sum()),
        "weight": p.meta["weight"],
        "anchors": len(snap),
        "snap_p95": round(float(np.percentile(snap, 95)), 1),
        "unrouted": int((~data["ok"][data["row"]]).sum()),
        "bus_segments": int(buses.sum()),
        "matched": int((key >= 0).sum()),
    }
    (folder / "paths.json").write_text(json.dumps(meta, indent=2))
    return meta


@njit(cache=True)
def count_flow(path, ptr, row, flow, weight):
    for i in row:
        for j in range(ptr[i], ptr[i + 1]):
            flow[path[j]] += weight


def incremental(router, pairs, n, weight, groups=8):
    """Load the background in random cohorts. Penalize heavily used links in
    subsequent route searches. Keep the final costs fixed across experiments."""
    r = router.r
    flow = np.zeros(len(r.src))
    # Effective peak hour share (smoothed for spreading along the journey).
    capacity = np.maximum(1, r.rate) * np.where(r.control == 1, 0.5, 1.0)
    edges = []
    sizes = []
    found = []
    keys = []
    offset = 0
    for j, part in enumerate([*np.array_split(pairs[:n], groups), pairs[n:]]):
        if j:
            # Blend observed cohort volume with the unassigned share. All
            # costs are >= the original landmark costs.
            ratio = flow * 0.30 / capacity / (0.25 + 0.75 * j / groups)
            penalty = np.minimum(600.0, np.maximum(25.0, r.cost) * 0.50 * ratio**4)
            if j == groups:
                # Retighten the lower bounds once at background demand.
                router = Router(r, router.workers, cost=r.cost + penalty)
            else:
                router.cost[:] = r.cost + penalty
        result = router.route(part)
        if j < groups:
            count_flow(result["path"], result["ptr"], result["row"], flow, weight)
        edges.append(result["path"])
        sizes.append(np.diff(result["ptr"]))
        found.append(result["ok"])
        keys.append(result["row"] + offset)
        offset += len(result["ok"])
    return {
        "path": np.concatenate(edges),
        "ptr": np.r_[0, np.cumsum(np.concatenate(sizes))],
        "row": np.concatenate(keys),
        "ok": np.concatenate(found),
    }
