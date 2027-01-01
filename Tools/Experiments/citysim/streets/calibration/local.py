"""Additional weekday journeys for the regional traffic experiment."""

import json

import numpy as np

from ...gtfs.census import digest
from .. import ROOT
from ..routing import Router, count_flow, lengths, roads
from ..traffic import read
from .fit import SEED

OUTPUT = ROOT.parent / "accuracy"


def journeys(p, places, rng):
    # Non-work motor legs only. The survey includes passengers, so these are
    # candidate paths, not an estimate of the number of vehicles.
    pick = (p["mode"] == 2) & (p["kind"] != 1) & (p["time"] >= 5 * 3600) & (p["time"] < 11 * 3600)
    ids = rng.permutation(np.flatnonzero(pick))
    times = p["time"][ids] + rng.integers(-150, 150, size=len(ids))
    n = len(ids)
    # Proxy for service calls: a pair of mapped facilities, the second
    # near a sampled offset from the first. No sensor locations used.
    from scipy.spatial import cKDTree

    a = places[rng.integers(len(places), size=n)]
    b = places[cKDTree(places).query(a + rng.normal(0, 4500, a.shape))[1]]
    return (
        np.vstack((p["origin"][ids], a)),
        np.vstack((p["dest"][ids], b)),
        np.r_[times, rng.integers(5 * 3600, 11 * 3600, size=n)].astype("i4"),
    )


def prepare(folder=OUTPUT, workers=3):
    from ...activity import archive
    from ...activity.sources import facilities
    from ...full_day.demand import generate

    folder.mkdir(parents=True, exist_ok=True)
    path = folder / "journeys.npz"
    if path.exists():
        raise FileExistsError(path)
    print("Drawing morning trips from weekday diaries", flush=True)
    p, _ = generate()
    a, b, depart = journeys(p, facilities()[0], np.random.default_rng(SEED))
    del p
    r = roads()
    d = read(ROOT / "driving.npz")
    meta = json.loads((ROOT / "paths.json").read_text())
    flow = np.zeros(len(r.src))
    count_flow(d.path, d.ptr, d.row[: len(d.depart)], flow, meta["weight"])
    # Same peak cost adjustment as the final commuter route search.
    capacity = np.maximum(1, r.rate) * np.where(r.control == 1, 0.5, 1.0)
    penalty = np.minimum(600.0, np.maximum(25.0, r.cost) * 0.50 * (flow * 0.30 / capacity) ** 4)
    router = Router(r, workers, cost=r.cost + penalty)
    dist, near = router.tree.query(np.vstack((a, b)))
    pairs = router.near[near].reshape(2, -1).T
    keep = (dist.reshape(2, -1).max(0) <= 500) & (pairs[:, 0] != pairs[:, 1])
    paths = router.route(pairs[keep])
    # A turn restriction can still disconnect a pair in the node component.
    routed = paths["ok"][paths["row"]]
    keep[keep] = routed
    paths["row"] = paths["row"][routed]
    print("Unroutable pairs excluded", int((~routed).sum()), flush=True)
    n = len(depart) // 2
    sources = {name: digest(archive(name)) for name in ("emp.zip", "bpe.zip", "grid.zip")}
    sources["flows.csv"] = digest(ROOT.parent / "demand/flows.csv")
    np.savez(
        folder / "journeys.tmp.npz",
        **paths,
        depart=depart[keep],
        split=int(keep[:n].sum()),
        candidates=n,
        km=lengths(paths, r.metres) / 1000,
        paths=json.dumps(meta),
        sources=json.dumps(sources),
    )
    (folder / "journeys.tmp.npz").replace(path)
    print("Usable diary and service paths", keep[:n].sum(), keep[n:].sum(), flush=True)


def extend(d, path, meta, edge_count):
    """Append candidate paths once. Passenger probes keep their original row IDs."""
    local = read(path)
    # Check the extra indexes before passing them to the compiled queue.
    if (
        json.loads(str(local.paths)) != meta
        or any(
            a.ndim != 1 or a.dtype.kind != "i"
            for a in (local.row, local.ptr, local.path, local.depart)
        )
        or len(local.ptr) != len(local.ok) + 1
        or local.ptr[0] != 0
        or local.ptr[-1] != len(local.path)
        or np.any(local.ptr[1:] < local.ptr[:-1])
        or len(local.row) != len(local.depart)
        or not 0 < int(local.split) < len(local.row)
        or np.any((local.row < 0) | (local.row >= len(local.ok)))
        or np.any((local.path < 0) | (local.path >= edge_count))
        or not local.ok[local.row].all()
    ):
        raise ValueError("Rebuild local journeys for this street network")
    d.local = local
    local.row += len(d.ptr) - 1
    d.ptr = np.r_[d.ptr, len(d.path) + local.ptr[1:]]
    d.path = np.r_[d.path, local.path]


def supplement(d, params, rows, times):
    local = d.local
    k = int(local.split)
    rng = np.random.default_rng(SEED)
    extra, start = [rows], [times]
    for key, first, end in (("diary", 0, k), ("service", k, len(local.row))):
        n = round(len(d.depart) * params[key])
        if not 0 <= n <= 6 * (end - first):
            raise ValueError("Invalid additional trip volume")
        if n:
            ix = first + np.arange(n) % (end - first)
            extra.append(local.row[ix])
            start.append(local.depart[ix] + rng.integers(-300, 300, n, dtype="i4"))
    return np.concatenate(extra), np.concatenate(start)


def diversify(folder=OUTPUT, workers=2):
    """Reassign half the local trips once after loading their initial routes."""
    local = read(folder / "journeys.npz")
    meta = json.loads(str(local.paths))
    if meta != json.loads((ROOT / "paths.json").read_text()):
        raise ValueError("Stale journey paths")
    r = roads()
    d = read(ROOT / "driving.npz")
    flow = np.zeros(len(r.src))
    count_flow(d.path, d.ptr, d.row[: len(d.depart)], flow, meta["weight"])
    # Approximate the shoulder hour by 20% of the candidate volume.
    added = np.zeros_like(flow)
    count_flow(local.path, local.ptr, local.row, added, meta["weight"])
    capacity = np.maximum(1, r.rate) * np.where(r.control == 1, 0.5, 1.0)
    ratio = (0.30 * flow + 0.20 * added) / capacity
    penalty = np.minimum(600.0, np.maximum(25.0, r.cost) * 0.50 * ratio**4)
    router = Router(r, workers, cost=r.cost + penalty)
    rows = local.row[1::2]
    src = r.src[local.path[local.ptr[rows]]]
    dst = r.dst[local.path[local.ptr[rows + 1] - 1]]
    paths = router.route(np.column_stack((src, dst)))
    if not paths["ok"].all():
        raise ValueError("Previously reachable trip failed in second assignment")
    local.row[1::2] = paths["row"] + len(local.ok)
    local.ok = np.r_[local.ok, paths["ok"]]
    local.ptr = np.r_[local.ptr, len(local.path) + paths["ptr"][1:]]
    local.path = np.r_[local.path, paths["path"]]
    local.km = lengths(vars(local), r.metres) / 1000
    np.savez(folder / "balanced.tmp.npz", **vars(local))
    (folder / "balanced.tmp.npz").replace(folder / "balanced.npz")
