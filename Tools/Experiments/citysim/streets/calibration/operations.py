"""Access-aware background assignment. No reserved observations enter the fit."""

import json

import numpy as np
from numba import njit
from scipy.spatial import cKDTree

from ...gtfs.census import digest
from .. import ROOT
from ..routing import Router
from ..traffic import read
from . import od
from .fit import SEED, Samples, evaluate
from .network_fit import OUTPUT, WORK, matrix
from .reconstruct import load_inputs
from .street_data import FOLDER, unproject


def network():
    r, d, cfg, items, t, city = load_inputs()
    supply = read(FOLDER / "context.npz")
    previous = read(od.FOLDER / "spatial.npz")
    extra = read(od.FOLDER / "pool.npz")
    if (
        str(supply.road) != digest(ROOT / "roads.npz")
        or str(previous.pool) != digest(od.FOLDER / "pool.npz")
        or str(extra.trace) != digest(WORK / "trace.npz")
    ):
        raise ValueError("Stale street graph")
    od.apply_links(r, extra.changes)
    r.rate = r.rate.astype(float)
    r.rate[supply.edges] *= supply.factors
    d.ptr = np.r_[d.ptr, len(d.path) + extra.ptr[1:]]
    d.path = np.r_[d.path, extra.path]
    return r, d, cfg, items, t, city, supply, previous


@njit(cache=True)
def affected(path, ptr, ids, src, dst, blocked, zone, inside):
    flags = np.zeros(len(ids), np.int8)
    for i, q in enumerate(ids):
        a, b = ptr[q], ptr[q + 1]
        if a == b:
            continue
        through = not (inside[src[path[a]]] or inside[dst[path[b - 1]]])
        for j in range(a, b):
            if blocked[path[j]]:
                flags[i] |= 1
            if through and zone[path[j]]:
                flags[i] |= 2
    return flags


def freight(supply, router):
    # Sample commercial legs from industrial areas to kerbside loading bays,
    # and between nearby delivery stops. Weights represent vehicles, not parcels.
    rng = np.random.default_rng(SEED)
    bays = supply.bays
    hubs = supply.hubs
    destination = np.tile(bays, (2, 1))
    near = cKDTree(hubs).query(bays, k=10)[1]
    depot = hubs[near[np.arange(len(bays)), rng.integers(10, size=len(bays))]]
    local = bays[cKDTree(bays).query(bays + rng.normal(0, 1250, bays.shape))[1]]
    xy = np.stack((np.vstack([depot, local]), destination), axis=1)
    lon, lat = unproject.transform(xy[:, :, 0], xy[:, :, 1])
    pairs, gap = router.snap(np.stack((lat, lon), axis=2))
    mask = (gap.max(1) < 250) & (pairs[:, 0] != pairs[:, 1])
    depart = rng.integers(6 * 3600, 10 * 3600 + 1800, len(pairs), dtype="i4")
    return pairs[mask], depart[mask]


def routes():
    r, d, _cfg, _items, t, _city, c, prev = network()
    blocked = np.zeros(len(r.src), bool)
    blocked[c.blocked] = True
    zone = np.zeros_like(blocked)
    zone[c.zone] = True
    flags = affected(d.path, d.ptr, prev.ids, r.src, r.dst, blocked, zone, c.inside)
    ix = np.flatnonzero(flags)
    bad = prev.ids[ix]
    # Suppress unavailable links for this route search only.
    r.bus[c.blocked] = r.lanes[c.blocked]
    cost = r.cost.copy()
    cost[c.edges] /= np.minimum(1, c.factors)
    cost[t.edges] += np.minimum(90, t.area[:, 4:14].mean(1))
    print("Affected", np.bincount(flags), flush=True)
    router = Router(r, workers=2, movements=True, cost=cost)
    endpoints = np.column_stack([r.src[d.path[d.ptr[bad]]], r.dst[d.path[d.ptr[bad + 1] - 1]]])
    cargo, depart = freight(c, router)
    pairs = np.vstack([endpoints, cargo])
    transit = ~c.inside[pairs].any(1)
    print("Proposed delivery legs", len(cargo), flush=True)
    # Only trips with an endpoint in the zone can use its interior roads.
    local_cost = router.cost[c.zone].copy()
    parts = []
    row = np.zeros(len(pairs), dtype="i4")
    n = 0
    for through in (False, True):
        if through:
            router.cost[c.zone] = 1e7
        selected = np.flatnonzero(transit == through)
        result = router.route(pairs[selected])
        row[selected] = n + result["row"]
        n += len(result["ok"])
        parts.append(result)
    ptr = np.r_[0, np.concatenate([np.diff(z["ptr"]) for z in parts]).cumsum()]
    path = np.concatenate([z["path"] for z in parts])
    ok = np.concatenate([z["ok"] for z in parts])[row]
    # Some old endpoints lie inside a worksite or on an isolated approach.
    # Retry from the nearest usable access within 250 m on the same side
    # of the restricted-zone boundary. Keep the original destination purpose.
    gaps = np.zeros((len(pairs), 2))
    for through in (False, True):
        retry = np.flatnonzero(~ok & (transit == through))
        if not len(retry):
            continue
        router.cost[c.zone] = 1e7 if through else local_cost
        near = router.near
        if through:
            near = near[~c.inside[near]]
        tree = cKDTree(c.xy[near])
        dist, node = tree.query(c.xy[pairs[retry]], k=12)
        for k in range(12):
            alt = near[node[:, :, k]]
            usable = (
                (~ok[retry])
                & (dist[:, :, k].max(1) <= 250)
                & (alt[:, 0] != alt[:, 1])
                & (c.inside[alt] == c.inside[pairs[retry]]).all(1)
            )
            if not usable.any():
                continue
            result = router.route(alt[usable])
            keep = result["ok"][result["row"]]
            chosen = retry[usable][keep]
            gaps[chosen] = dist[usable, :, k][keep]
            ok[chosen] = True
            row[chosen] = len(ptr) - 1 + result["row"][keep]
            ptr = np.r_[ptr, len(path) + result["ptr"][1:]]
            path = np.r_[path, result["path"]]
    print("Access moved", sum(gaps.max(1) > 0), "largest", gaps.max(), flush=True)
    if np.any(affected(path, ptr, row, r.src, r.dst, blocked, zone, c.inside)):
        raise ValueError("Detour violates access")
    print("Unroutable detours, delivery legs", sum(~ok[: len(ix)]), sum(~ok[len(ix) :]), flush=True)
    np.savez(
        FOLDER / "routes.npz",
        ptr=ptr,
        path=path,
        row=row,
        ok=ok,
        ix=ix,
        depart=depart,
        flags=flags,
        gaps=gaps,
        context=digest(FOLDER / "context.npz"),
        base=digest(od.FOLDER / "spatial.npz"),
    )


def extend(r, d, rows, times, c, z):
    if (
        len(z.flags) != len(rows)
        or not np.array_equal(z.ix, np.flatnonzero(z.flags))
        or len(z.row) != len(z.ix) + len(z.depart)
        or len(z.ok) != len(z.row)
        or not z.ok[: len(z.ix)].all()
        or z.ptr[0] != 0
        or z.ptr[-1] != len(z.path)
        or np.any(np.diff(z.ptr) < 0)
        or np.any((z.path < 0) | (z.path >= len(r.src)))
        or np.any((z.row < 0) | (z.row >= len(z.ptr) - 1))
        or np.any(np.diff(z.ptr)[z.row[z.ok]] <= 0)
        or np.any((z.depart < 21600) | (z.depart >= 37800))
    ):
        raise ValueError("Invalid detours")
    ids = np.r_[rows, np.zeros(len(z.depart), dtype="i4")]
    index = np.r_[z.ix, len(rows) + np.arange(len(z.depart))]
    keep = np.ones(len(ids), bool)
    keep[index] = z.ok
    ids[index] = z.row + len(d.ptr) - 1
    d.ptr = np.r_[d.ptr, len(d.path) + z.ptr[1:]]
    d.path = np.r_[d.path, z.path]
    ids = ids[keep]
    blocked = np.zeros(len(r.src), bool)
    blocked[c.blocked] = True
    zone = np.zeros_like(blocked)
    zone[c.zone] = True
    if affected(d.path, d.ptr, ids, r.src, r.dst, blocked, zone, c.inside).any():
        raise ValueError("Through trip violates restricted road or closure")
    return ids, np.r_[times, z.depart][keep], np.flatnonzero(keep)


def model():
    r, d, cfg, items, t, city, c, prev = network()
    z = read(FOLDER / "routes.npz")
    if str(z.context) != digest(FOLDER / "context.npz") or str(z.base) != digest(
        od.FOLDER / "spatial.npz"
    ):
        raise ValueError("Changed background")
    ids, times, source = extend(r, d, prev.ids, prev.depart, c, z)
    return r, d, cfg, items, t, city, ids, times, source


def capture():
    from ..queues import BINS, assign

    r, d, cfg, _items, t, _city, ids, times, source = model()
    lookup = np.full(len(r.src), -1, dtype="i4")
    lookup[t.edges] = np.arange(len(t.edges))
    counts = np.r_[0, np.cumsum(lookup[d.path] >= 0, dtype="i4")]
    ptr = np.r_[0, np.diff(counts[d.ptr])[ids].cumsum()]
    del counts
    visits = np.empty(ptr[-1], dtype="i4")
    clock = np.empty_like(visits)
    trace = lookup, ptr[:-1].copy(), visits, clock
    crossings = np.zeros((len(r.src), BINS), dtype="i4")
    duration, _, area = assign(
        r,
        d,
        ids,
        times,
        cfg["paths"]["weight"],
        capacity=cfg["params"]["capacity"],
        trace=trace,
        crossings=crossings,
    )
    if not np.array_equal(trace[1], ptr[1:]):
        raise ValueError("Truncated operation paths")
    print(len(ids), "trips", len(visits), "passages", flush=True)
    np.savez(
        FOLDER / "trace.npz",
        ptr=ptr,
        clock=clock,
        visits=visits,
        edges=t.edges,
        ids=ids,
        depart=times,
        source=source,
        crossings=crossings[t.edges],
        area=area[t.edges],
        duration=duration,
        routes=digest(FOLDER / "routes.npz"),
    )


def adjust(a, y, delivery, weight):
    """Bounded changes to existing groups, including all additional legs."""
    w = np.where(delivery, 0.35, 1.0)
    changed = np.asarray(a.sum(axis=0)).ravel()
    for _ in range(16):
        ratio = (y + 20) / (weight * (a @ w) + 20)
        w *= np.exp(0.65 * (a.T @ np.log(ratio.clip(0.2, 5))) / (changed + 0.6))
        w = np.clip(w, np.where(delivery, 0.03, 0.4), np.where(delivery, 1.5, 2.0))
    return np.repeat(np.arange(len(w)), np.diff(np.rint(np.r_[0, w.cumsum()])).astype(int))


def target(base, prev, estimate, items):
    """Preserve the previous simulated demand outside the study area."""
    ix = {(x["edge"], x["start"]): i for i, x in enumerate(items)}
    urban = set(estimate.edges[~estimate.ring])
    prior = estimate.prior.copy()
    for j, k in enumerate(zip(base.edges, base.hours)):
        if k[0] not in urban and k in ix:
            prior[j] = prev.pred[0, ix[k]]
    return prior


def trial(destination=FOLDER):
    r, d, cfg, items, t, city, ids, times, source = model()
    z = read(FOLDER / "trace.npz")
    base = read(WORK / "spatial.npz")
    prev = read(od.FOLDER / "spatial.npz")
    estimate = read(destination / "prior.npz")
    if (
        not np.array_equal(ids, z.ids)
        or not np.array_equal(times, z.depart)
        or str(z.routes) != digest(FOLDER / "routes.npz")
        or str(estimate.trace) != digest(FOLDER / "trace.npz")
    ):
        raise ValueError("Stale operations trace")
    weight = cfg["paths"]["weight"]
    if not np.array_equal(estimate.edges, z.edges[city]) or not np.array_equal(z.edges, t.edges):
        raise ValueError("Road order changed during assignment")
    prior = target(base, prev, estimate, items)
    delivery = source >= len(prev.ids)
    a = matrix(z, city)
    selected = adjust(a, prior, delivery, weight)
    offsets = np.random.default_rng(SEED).integers(-120, 121, len(selected), dtype="i4")
    offsets[np.r_[True, np.diff(selected) != 0]] = 0
    d.row = ids[selected]
    d.depart = times[selected] + offsets
    names = json.loads((ROOT / "names.json").read_text())
    ring = np.array(["périphérique" in s.casefold() for s in names])[r.label]
    r.major = np.isin(r.kind, [0, 1, 5, 6]) & ~ring
    print(
        "Assigned",
        len(selected),
        "including",
        delivery[selected].sum(),
        "delivery groups",
        flush=True,
    )
    s = Samples(items)
    result, pred = evaluate({"extra": 0, "capacity": cfg["params"]["capacity"]}, r, d, s, weight)
    np.savez(
        destination / "spatial.npz",
        ix=selected,
        ids=d.row,
        depart=d.depart,
        prior=estimate.prior,
        pred=pred,
        trial=json.dumps(result),
        delivery=delivery[selected].sum(),
        routes=digest(FOLDER / "routes.npz"),
    )
    for mask in (
        (s.split == "test") & s.city & np.isin(s.edge, estimate.edges[~estimate.ring]),
        (s.split == "test") & s.city,
    ):
        print(
            "WAPE", np.abs(pred[0, mask] - s.target[mask]).sum() / s.target[mask].sum(), flush=True
        )


def apply_background(folder, cfg, r, d, rows, times):
    """Replay the same background detours, capacity changes and selected journeys."""
    for name in ("context", "routes", "spatial"):
        if digest(folder / (name + ".npz")) != cfg["operations"][name]:
            raise ValueError("Street operations inputs changed")
    c = read(folder / "context.npz")
    z = read(folder / "routes.npz")
    result = read(folder / "spatial.npz")
    if (
        str(c.road) != digest(ROOT / "roads.npz")
        or str(z.base) != cfg["assignment_hash"]
        or str(z.context) != cfg["operations"]["context"]
        or str(result.routes) != cfg["operations"]["routes"]
        or c.factors.shape != c.edges.shape
        or not np.all((c.factors > 0) & (c.factors <= 2))
    ):
        raise ValueError("Inconsistent street operations")
    ids, depart, _ = extend(r, d, rows, times, c, z)
    ix = result.ix
    if (
        ix.ndim != 1
        or ix.dtype.kind != "i"
        or not len(ix)
        or ix.min() < 0
        or ix.max() >= len(ids)
        or not np.array_equal(result.ids, ids[ix])
        or result.depart.shape != ix.shape
        or result.depart.dtype != times.dtype
        or np.any(abs(result.depart.astype(float) - depart[ix]) > 120)
    ):
        raise ValueError("Invalid operations assignment")
    r.rate = r.rate.astype(float)
    r.rate[c.edges] *= c.factors
    return result.ids, result.depart


def overlap(data, observations):
    """Audit duplicate sequences after scoring. Never send matches back into fitting."""
    from collections import defaultdict

    from .accuracy import summarize

    def signature(rows):
        return tuple(sorted((x["day"], x["start"], x["observed"]) for x in rows))

    outside = defaultdict(list)
    for x in observations:
        if not x["reserved"] and x.get("department", "75") == "75":
            outside[x["site"]].append(x)
    training = defaultdict(list)
    for key, rows in outside.items():
        if len(rows) >= 4:
            training[signature(rows)].append(key)
    groups = defaultdict(list)
    for s in data["sites"]:
        if s["department"] == "75":
            groups[signature(s["rows"])].append(s)
    clean = []
    matches = urban = 0
    for key, group in groups.items():
        for s in group:
            s["parallel"] = [x["id"] for x in group if x is not s] if len(key) >= 4 else []
            s["outside"] = sorted(training.get(key, []))
            matches += bool(s["outside"])
            if not s["label"].startswith(("PI ", "PE ")):
                if s["outside"]:
                    urban += 1
                else:
                    clean.extend(s["rows"])
    return {"matches": matches, "urban": urban, "separate": summarize(clean) if clean else None}


def panels():
    import gzip

    from ..routing import roads
    from . import DATA
    from .accuracy import connected, render
    from .network_fit import LATER, readings
    from .reconstruct import comparison

    report = json.loads((od.FOLDER / "report.json").read_text())
    cfg = json.loads((OUTPUT / "movements-spatial.json").read_text())
    cfg["operations"] = {
        name: digest(FOLDER / (name + ".npz")) for name in ("context", "routes", "spatial")
    }
    c = read(FOLDER / "context.npz")
    z = read(FOLDER / "routes.npz")
    result = read(FOLDER / "spatial.npz")
    trace = read(FOLDER / "trace.npz")
    control = read(FOLDER / "prior.npz")
    if (
        digest(DATA / "predictions.json.gz") != report["previous"]["baseline_hash"]
        or any(
            digest(WORK / (date + ".json.gz")) != value for date, value in report["sources"].items()
        )
        or cfg["assignment_hash"] != digest(od.FOLDER / "spatial.npz")
        or cfg["pool_hash"] != digest(od.FOLDER / "pool.npz")
        or str(z.base) != cfg["assignment_hash"]
        or str(c.road) != digest(ROOT / "roads.npz")
        or str(z.context) != cfg["operations"]["context"]
        or str(result.routes) != cfg["operations"]["routes"]
        or str(trace.routes) != str(result.routes)
        or str(control.trace) != digest(FOLDER / "trace.npz")
        or not np.allclose(result.prior, control.prior, rtol=0, atol=1e-8)
    ):
        raise ValueError("Stale operations replay")
    with gzip.open(DATA / "predictions.json.gz") as f:
        items = json.load(f)
        ix = {(x["edge"], x["start"]): i for i, x in enumerate(items)}
    base = read(WORK / "spatial.npz")
    prior = dict(zip(zip(base.edges, base.hours), result.prior, strict=True))
    r = roads()
    od.apply_links(r, read(od.FOLDER / "pool.npz").changes)
    r.bus[c.blocked] = r.lanes[c.blocked]
    main = connected(r) & (r.bus < r.lanes)
    rates = dict(zip(c.edges, c.factors))
    restricted = set(c.zone)
    closed = set(c.blocked)
    counts = np.zeros(len(r.src), int)
    counts[trace.edges] = np.bincount(trace.visits, minlength=len(trace.edges))
    report["controls"] = {
        "sources": json.loads((FOLDER / "sources.json").read_text()),
        "selection": control.best.tolist(),
        "validation": control.scores.tolist(),
        "adjusted": int(sum(c.factors != 1)),
        "sites": len(json.loads(str(c.matches))),
        "blocked": len(c.blocked),
        "closed": len(c.closed),
        "zone": len(c.zone),
        "bays": len(c.bays),
        "hubs": len(c.hubs),
        "detours": len(z.ix),
        "failed": int(sum(~z.ok)),
        "relocated": int(sum(z.gaps.max(1) > 0)),
        "distance": float(z.gaps.max()),
        "proposed": len(z.depart),
        "delivery": int(result.delivery) * cfg["paths"]["weight"],
    }
    report["operations"] = {}
    for period in ("original", "later"):
        key = "spatial-" + period
        previous = report["movements"][key]
        data = comparison(previous, r, result, prior, ix, counts, "spatial", period, main)
        data["operation"] = True
        for site in data["sites"]:
            e = site["edge"]
            site.update(factor=float(rates.get(e, 1)), limited=e in restricted, blocked=e in closed)
        observations = (
            readings(items, LATER)
            if period == "later"
            else (x for x in items if x["split"] == "future")
        )
        data["overlap"] = overlap(data, observations)
        print("Cross-boundary matches", data["overlap"])
        report["operations"][key] = data
        print(
            key,
            data["urban"],
            data["paris"],
            data["suburbs"],
            data["intervals"]["Other Paris streets"],
            data["baseline"],
            data["local"],
        )
    cfg.update(version=6, detector=json.loads(str(result.trial))["detector"])
    payload = json.dumps(report, ensure_ascii=False, allow_nan=False, separators=(",", ":"))
    (OUTPUT / "operations-spatial.json").write_text(json.dumps(cfg, allow_nan=False))
    (FOLDER / "report.json").write_text(payload)
    render(OUTPUT, payload)
    print(OUTPUT / "report.html")


def run(offline=False):
    from .approaches import train
    from .street_data import context

    context(offline)
    routes()
    capture()
    train()
    trial()
    panels()
