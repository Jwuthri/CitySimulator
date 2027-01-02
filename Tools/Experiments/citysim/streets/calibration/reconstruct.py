"""Generate traffic alternatives from directed catchments of monitored corridors."""

import heapq
import json
from types import SimpleNamespace

import numpy as np
from numba import njit

from ...gtfs.census import digest, project
from ..routing import offsets, turn_delay, turns
from ..traffic import read
from .fit import SEED, background
from .network_fit import OUTPUT, WORK, inputs, matrix

OUT = OUTPUT / "routes"


@njit(cache=True)
def tree(seed, reverse, src, dst, ptr, adj, cost, forbid, invalid, marked, limit, bearings=None):
    """Dijkstra on incoming arcs. Parent indexes point back toward the seed."""
    links = np.empty(limit, np.int32)
    parent = np.empty(limit, np.int32)
    seconds = np.empty(limit)
    heap = [(0.0, np.int64(seed), np.int64(-1))]
    n = 0
    while heap and n < limit:
        elapsed, e, prev = heapq.heappop(heap)
        if marked[e]:
            continue
        if elapsed > 540:
            break
        marked[e] = True
        links[n], parent[n], seconds[n] = e, prev, elapsed
        v = dst[e]
        for j in range(ptr[v], ptr[v + 1]):
            f = adj[j]
            if marked[f] or dst[f] == src[e]:
                continue
            a, b = (f, e) if reverse else (e, f)
            blocked = False
            for k in range(forbid[a], forbid[a + 1]):
                if invalid[k] == b:
                    blocked = True
                    break
            if not blocked:
                delay = 0.0
                if bearings is not None and ptr[v + 1] - ptr[v] > 1:
                    delay = turn_delay(bearings, a, b)
                heapq.heappush(heap, (elapsed + cost[f] + delay, np.int64(f), np.int64(n)))
        n += 1
    for k in range(n):
        marked[links[k]] = False
    return links[:n], parent[:n], seconds[:n]


def branch(i, links, parent):
    path = []
    while i > 0:
        path.append(links[i])
        i = parent[i]
    return path


def endpoints(nodes, mass):
    # Use the cheapest arrival at each candidate node.
    ix = np.flatnonzero(mass[nodes])
    distinct, first = np.unique(nodes[ix], return_index=True)
    return distinct, ix[first]


def corridors(r, d, t, city, bearings=None):
    rng = np.random.default_rng(SEED)
    xy = project(r.pos)
    car = np.flatnonzero(r.lanes > r.bus).astype("i4")
    marked = np.zeros(len(r.src), bool)
    forbid, invalid = turns(r)
    cost = r.cost.copy()
    cost[t.edges] += np.minimum(90, t.area[:, 4:14].mean(1))

    def args(u, v):
        order = car[np.argsort(u[car], kind="stable")]
        return (
            u,
            v,
            offsets(u[order], len(xy)),
            order,
            cost,
            forbid,
            invalid,
            marked,
            1600,
            bearings,
        )

    forward = args(r.src, r.dst)
    backward = args(r.dst, r.src)
    # Only background groups have mass. Passenger probes are never a demand source.
    available = np.flatnonzero(np.diff(d.ptr)[t.ids] > 0)
    starts = r.src[d.path[d.ptr[t.ids[available]]]]
    ends = r.dst[d.path[d.ptr[t.ids[available] + 1] - 1]]
    origins = np.bincount(starts, minlength=len(xy))
    destinations = np.bincount(ends, minlength=len(xy))
    order = np.argsort(starts, kind="stable")
    index = offsets(starts, len(xy))
    paths = []
    source = []
    anchors = []
    seen = set()
    for e in t.edges[city]:
        if r.lanes[e] <= r.bus[e]:
            continue
        left = tree(e, True, *backward)
        right = tree(e, False, *forward)
        u, ui = endpoints(r.src[left[0]], origins)
        v, vi = endpoints(r.dst[right[0]], destinations)
        if not len(u) or not len(v):
            continue
        # Find existing trips whose actual OD can use this corridor.
        ix = order[
            np.repeat(index[u] - np.r_[0, origins[u].cumsum()[:-1]], origins[u])
            + np.arange(origins[u].sum())
        ]
        j = np.searchsorted(v, ends[ix]).clip(max=len(v) - 1)
        match = np.flatnonzero(v[j] == ends[ix])
        candidates = []
        for k in rng.permutation(match)[:100]:
            a, b = ui[np.searchsorted(u, starts[ix[k]])], vi[j[k]]
            group = available[ix[k]]
            q = t.ids[group]
            original = d.path[d.ptr[q] : d.ptr[q + 1]]
            if (
                e in original
                or left[2][a] + right[2][b] + cost[e] > cost[original].sum() * 1.35 + 45
            ):
                continue
            candidates.append((a, b, group))
        # Recombine trip ends with probability proportional to the modelled
        # number of departures and arrivals. Reject short, circuitous journeys.
        a = rng.choice(ui, 200, p=origins[u] / origins[u].sum())
        b = rng.choice(vi, 200, p=destinations[v] / destinations[v].sum())
        candidates.extend(zip(a, b, [-1] * len(a)))
        count = 0
        for a, b, group in candidates:
            path = branch(a, *left[:2]) + [e] + branch(b, *right[:2])[::-1]
            if tuple(path) in seen:
                continue
            nodes = r.src[path]
            end = r.dst[path[-1]]
            if end in nodes or len(set(nodes)) != len(path):
                continue
            if group < 0:
                length = r.metres[path].sum()
                direct = np.linalg.norm(xy[nodes[0]] - xy[end])
                if direct < 700 or length > 1.65 * direct + 150:
                    continue
                count += 1
            seen.add(tuple(path))
            paths.append(path)
            anchors.append(e)
            source.append(group)
            if count >= 36:
                break
    return SimpleNamespace(
        path=np.array([e for path in paths for e in path], dtype="i4"),
        ptr=np.r_[0, np.cumsum([len(p) for p in paths], dtype="i8")],
        source=np.array(source, dtype="i4"),
        anchor=np.array(anchors, dtype="i4"),
    )


def load_inputs():
    r, d, cfg, items = inputs()
    t = read(WORK / "trace.npz")
    ids, depart = background(d, cfg["params"])
    if (
        str(t.source) != digest(OUTPUT / "profile.json")
        or not np.array_equal(ids, t.ids)
        or not np.array_equal(depart, t.depart)
        or not np.array_equal(t.edges, np.unique([x["edge"] for x in items]))
    ):
        raise ValueError("Rebuild forecast trace")
    city = np.isin(t.edges, [x["edge"] for x in items if x["department"] == "75"])
    return r, d, cfg, items, t, city


def generate():
    OUT.mkdir(exist_ok=True)
    r, d, _cfg, _items, t, city = load_inputs()
    print("Paris links", city.sum(), flush=True)
    extra = corridors(r, d, t, city)
    print(
        "Alternative routes",
        sum(extra.source >= 0),
        "recombined",
        sum(extra.source < 0),
        "links",
        len(np.unique(extra.anchor)),
        flush=True,
    )
    np.savez(OUT / "pool.npz", **vars(extra), trace=digest(WORK / "trace.npz"))


def proposals(r, t, extra, city):
    """Estimate passage times only for fitting. Final counts use FIFO discharge."""
    lookup = np.full(len(r.src), -1, dtype="i4")
    lookup[t.edges] = np.arange(len(t.edges))
    cost = r.cost.copy()
    cost[t.edges] += np.minimum(t.area[:, 4:14].mean(1), 90)
    elapsed = np.r_[0.0, np.cumsum(cost[extra.path], dtype="f8")]
    group = np.repeat(np.arange(len(extra.source)), np.diff(extra.ptr))
    clock = elapsed[1:] - elapsed[extra.ptr[group]]
    # Independent routes can revisit an anchor. Only the first arrival
    # schedules a generated trip. Retain all visits in the incidence matrix.
    at = np.flatnonzero(extra.path == extra.anchor[group])
    starts, first = np.unique(group[at], return_index=True)
    if not np.array_equal(starts, np.arange(len(extra.source))):
        raise ValueError("Missing route anchor")
    seed_time = clock[at[first]]
    rng = np.random.default_rng(SEED)
    scheduled = getattr(extra, "scheduled", np.zeros(len(extra.source), dtype="i4"))
    fresh = (extra.source < 0) & (scheduled == 0)
    routes = np.repeat(np.arange(len(fresh), dtype="i4"), np.where(fresh, 5, 1))
    depart = t.depart[extra.source[routes]].copy()
    timed = scheduled[routes] > 0
    depart[timed] = scheduled[routes[timed]]
    # Stratify proposed trips over five hours of demand.
    depart[fresh[routes]] = (
        np.tile(np.arange(6, 11), fresh.sum()) * 3600
        + rng.integers(180, 3420, 5 * fresh.sum())
        - np.repeat(seed_time[fresh], 5)
    ).astype("i4")
    hit = lookup[extra.path] >= 0
    ptr = np.r_[0, hit.cumsum()][extra.ptr]
    counts = np.diff(ptr)[routes]
    starts = np.r_[0, counts.cumsum()]
    idx = np.repeat(ptr[routes] - starts[:-1], counts) + np.arange(starts[-1])
    trace = SimpleNamespace(
        ids=routes,
        ptr=starts,
        visits=lookup[extra.path[hit]][idx],
        clock=np.repeat(depart, counts) + clock[hit][idx].astype(int),
    )
    return routes, depart, matrix(trace, city)


def weights(a, y, n, weight, source, initial=None):
    """Fit route shares, constraining the total across alternatives for each OD."""
    base = a.shape[1] - len(source)
    parent = np.r_[np.arange(base), source]
    matched = parent >= 0
    groups = parent[matched]
    cap = np.where(np.arange(base) < n, 2.0, 8.0)
    floor = np.where(np.arange(base) < n, 0.3, 0.05)
    hits = np.asarray(a.sum(axis=0)).ravel()
    w = np.where(matched, 1.0, 0.12)
    w[base:][source >= 0] = 0.25
    if initial is not None:
        w[base:] = initial
    w[base:][hits[base:] == 0] = 0
    for _ in range(36):
        ratio = (y + 20) / (weight * (a @ w) + 20)
        w *= np.exp(0.65 * (a.T @ np.log(ratio.clip(0.15, 6))) / (hits + 0.35))
        total = np.bincount(groups, w[matched])
        scale = total.clip(floor, cap) / total
        w[matched] *= scale[groups]
        w[~matched] = np.minimum(w[~matched], 8.0)
    # Round each family of alternatives together so the cap survives rounding.
    order = np.argsort(np.where(matched, parent, base), kind="stable")
    repeats = np.diff(np.rint(np.r_[0, w[order].cumsum()])).astype(int)
    return np.sort(np.repeat(order, repeats))


def transfer(t, city, old, items):
    """Blend estimates on unseen Paris links with training corridors sharing trips."""
    from scipy.sparse import csr_matrix

    from .network_fit import samples

    _, ii, hours, target, _ = samples(items, t.edges, False)
    if not np.array_equal(t.edges[ii], old.edges) or not np.array_equal(hours, old.hours):
        raise ValueError("Forecast intervals changed")
    # One vote per group, including trips outside the observation window.
    trips = csr_matrix(
        (np.ones(len(t.visits)), (t.visits, np.repeat(np.arange(len(t.ids)), np.diff(t.ptr)))),
        shape=(len(t.edges), len(t.ids)),
    )[city]
    trips.data[:] = 1.0
    size = np.asarray(trips.sum(1)).ravel()
    norm = trips.multiply(1 / np.sqrt(np.maximum(1, size[:, None])))
    overlap = (norm @ norm.T).toarray()
    estimates = old.y[city[ii]].reshape(-1, 5).copy()
    past = target[city[ii]].reshape(-1, 5)
    for hour in range(5):
        for i in np.flatnonzero(~np.isfinite(past[:, hour])):
            # Low overlap and small samples carry little evidence of continuity.
            neighbors = np.flatnonzero((overlap[i] > 0.55) & np.isfinite(past[:, hour]))
            if len(neighbors) == 0:
                continue
            best = neighbors[np.argsort(overlap[i, neighbors])[-4:]]
            w = overlap[i, best] ** 6
            share = min(0.85, 1.6 * (overlap[i, best].max() - 0.55)) * min(1, size[i] / 150)
            estimates[i, hour] += share * (
                np.average(past[best, hour], weights=w) - estimates[i, hour]
            )
    y = old.y.copy()
    y[city[ii]] = estimates.ravel()
    return y


def trial(mode, refine=False):
    from scipy.sparse import hstack

    r, d, cfg, items, t, city = load_inputs()
    extra = read(OUT / "pool.npz")
    if str(extra.trace) != digest(WORK / "trace.npz"):
        raise ValueError("Rebuild candidate routes")
    old = read(WORK / (mode + ".npz"))
    route, depart, add = proposals(r, t, extra, city)
    weight = cfg["paths"]["weight"]
    original = matrix(t, city)
    a = hstack([original, add], format="csr")
    if not np.array_equal(
        np.repeat(t.edges, np.where(city, 5, 1)), old.edges
    ) or not np.array_equal(old.ids, t.ids[old.ix]):
        raise ValueError("Forecast and traces disagree")
    # Compensate partially for discharge moving across time windows in the
    # preceding assignment. Leave windows without simulation output alone.
    ix = {(x["edge"], x["start"]): i for i, x in enumerate(items)}
    modeled = original @ np.bincount(old.ix, minlength=len(t.ids)) * weight
    actual = np.array(
        [
            old.pred[0, ix[e, h]] if (e, h) in ix else modeled[j]
            for j, (e, h) in enumerate(zip(old.edges, old.hours))
        ]
    )
    y = old.y + 0.5 * (modeled - actual).clip(-0.5 * old.y, 0.5 * old.y)
    prior = old.y
    if refine:
        first = read(OUT / ("initial-" + mode + ".npz"))
        if str(first.pool) != digest(OUT / "pool.npz") or str(first.base) != digest(
            WORK / (mode + ".npz")
        ):
            raise ValueError("Rebuild first route fit")
        if mode == "spatial":
            prior = transfer(t, city, old, items)
        # Estimate time-window drift on expanded routes using the first FIFO
        # replay. Dampen feedback and anchor outer windows to the old assignment.
        expected = a @ np.bincount(first.ix, minlength=a.shape[1]) * weight
        error = np.array(
            [
                expected[j] - first.pred[0, ix[e, h]] if (e, h) in ix else 0.0
                for j, (e, h) in enumerate(zip(old.edges, old.hours))
            ]
        )
        local = np.repeat(city, np.where(city, 5, 1))
        y = np.where(
            local, prior + 0.8 * error.clip(-0.5 * prior, 0.5 * prior), 0.5 * (old.y + modeled)
        )
    path = OUT / (("" if refine else "initial-") + mode + ".npz")
    replay(path, mode, r, d, cfg, items, t, extra, route, depart, a, prior, y)


def replay(path, mode, r, d, cfg, items, t, extra, route, depart, a, prior, y, initial=None):
    from .. import ROOT
    from .fit import Samples, evaluate

    weight = cfg["paths"]["weight"]
    selected = weights(a, y, len(d.depart), weight, extra.source[route], initial)
    shifts = np.random.default_rng(SEED).integers(-150, 151, len(selected), dtype="i4")
    shifts[np.r_[True, np.diff(selected) != 0]] = 0
    ids = np.r_[t.ids, route + np.int32(len(d.ptr) - 1)]
    times = np.r_[t.depart, depart]
    d.path = np.r_[d.path, extra.path]
    d.ptr = np.r_[d.ptr, extra.ptr[1:] + d.ptr[-1]]
    d.row = ids[selected]
    d.depart = times[selected] + shifts
    names = json.loads((ROOT / "names.json").read_text())
    ring = np.array(["périphérique" in s.casefold() for s in names])[r.label]
    r.major = np.isin(r.kind, [0, 1, 5, 6]) & ~ring
    take = selected[selected >= len(t.ids)] - len(t.ids)
    print(
        mode,
        "selected",
        len(selected),
        "of which new",
        len(take),
        "matched",
        (extra.source[route[take]] >= 0).sum(),
        flush=True,
    )
    s = Samples(items)
    result, pred = evaluate({"extra": 0, "capacity": cfg["params"]["capacity"]}, r, d, s, weight)
    np.savez(
        path,
        prior=prior,
        ix=selected,
        route=route,
        starts=depart,
        ids=d.row,
        depart=d.depart,
        pred=pred,
        trial=json.dumps(result),
        pool=digest(path.parent / "pool.npz"),
        base=digest(WORK / (mode + ".npz")),
    )
    for mask in ((s.split == "test") & s.city, (s.split == "test") & ~s.city):
        print(mode, np.abs(pred[0, mask] - s.target[mask]).sum() / s.target[mask].sum(), flush=True)


def diagnostics(sites, field):
    paris = [s for s in sites if s["department"] == "75"]
    count = []
    errors = []
    for s in paris:
        observed = np.array([x["observed"] for x in s["rows"]])
        predicted = np.array([x[field] for x in s["rows"]])
        count.append((observed.mean(), predicted.mean()))
        errors.append(np.abs(observed - predicted).mean())
    obs, sim = np.asarray(count).T
    return {
        "within20": int(sum(abs(obs - sim) <= 0.2 * obs)),
        "factor2": int(sum((obs > 2 * sim) | (sim > 2 * obs))),
        "large": int(sum(np.array(errors) >= 500)),
        "p95": float(np.percentile(errors, 95)),
    }


def comparison(previous, r, result, prior, ix, candidates, mode, period, main=None):
    """Compare consecutive discharges using the exact same observation rows."""
    from .accuracy import interval, summarize
    from .network_fit import metrics

    trial_data = json.loads(str(result.trial))
    sites = []
    for site in previous["sites"]:
        e = site["edge"]
        rows = []
        for old in site["rows"]:
            j = ix[e, old["start"]]
            row = dict(
                old,
                baseline=old["local"],
                local=float(result.pred[0, j]),
                prior=float(prior[e, old["start"]]),
            )
            if site["department"] == "75":
                prob = float(result.pred[2, j])
                row.update(baseline_risk=old["queue_risk"], local_risk=prob, queue_risk=prob)
            rows.append(row)
        sites.append(dict(site, rows=rows, candidates=int(candidates[e])))
    data = metrics(sites, r)
    data.update(
        mode=mode,
        period=period,
        omitted=previous["omitted"],
        vehicles=trial_data["vehicles"],
        reconstructed=True,
        tail={k: diagnostics(sites, k) for k in ("baseline", "local")},
    )
    if main is not None:
        for s in sites:
            s["updated_connection"] = bool(main[s["edge"]])
        urban = [
            s
            for s in sites
            if s["department"] == "75" and not s["label"].startswith(("PI ", "PE "))
        ]
        data["urban"] = summarize([x for s in urban for x in s["rows"]])
        data["intervals"]["Other Paris streets"] = interval(urban, r)
        data["movement"] = True
    return data


def panels(movement=False):
    import gzip

    from ..routing import roads
    from . import DATA
    from .accuracy import connected, render
    from .od import FOLDER, SOURCES

    folder = FOLDER if movement else OUT
    report = json.loads(((OUT if movement else WORK) / "report.json").read_text())
    if digest(DATA / "predictions.json.gz") != report["previous"]["baseline_hash"] or any(
        digest(WORK / (date + ".json.gz")) != value for date, value in report["sources"].items()
    ):
        raise ValueError("Rebuild forecast observations")
    with gzip.open(DATA / "predictions.json.gz") as f:
        ix = {(x["edge"], x["start"]): i for i, x in enumerate(json.load(f))}
    r = roads()
    extra = read(folder / "pool.npz")
    candidates = np.bincount(extra.path, minlength=len(r.src))
    if movement:
        from .od import apply_links

        apply_links(r, extra.changes)
        main = connected(r)
        controls = read(folder / "prior.npz")
        report["movements"] = {}
        report["inputs"] = {
            "sources": SOURCES,
            "selection": json.loads((folder / "selection.json").read_text()),
            "ambiguous": len(extra.changes),
            "by_source": np.bincount(extra.kind).tolist(),
            "validation": controls.validation.tolist(),
            "strength": int(controls.best),
            "training": controls.stats.tolist(),
        }
    else:
        report["fixed"] = report["views"]
        report["views"] = {}
    for mode in ("spatial",) if movement else ("spatial", "history"):
        path = folder / (mode + ".npz")
        result = read(path)
        base = read(WORK / (mode + ".npz"))
        prior = dict(zip(zip(base.edges, base.hours), result.prior, strict=True))
        profile = json.loads((OUTPUT / (mode + ".json")).read_text())
        if (
            str(result.base) != digest(WORK / (mode + ".npz"))
            or profile["assignment_hash"] != str(result.base)
            or str(result.pool) != digest(folder / "pool.npz")
        ):
            raise ValueError("Stale reconstruction")
        trial_data = json.loads(str(result.trial))
        profile.update(
            version=5 if movement else 4,
            assignment_hash=digest(path),
            pool_hash=str(result.pool),
            detector=trial_data["detector"],
        )
        if movement and (
            not np.array_equal(result.prior, controls.prior)
            or str(controls.pool) != str(result.pool)
            or digest(folder / report["inputs"]["selection"]["winner"]) != digest(path)
            or digest(OUT / "spatial.npz")
            != json.loads((OUTPUT / "routes-spatial.json").read_text())["assignment_hash"]
        ):
            raise ValueError("Stale movement fit")
        name = ("movements-" if movement else "routes-") + mode + ".json"
        (OUTPUT / name).write_text(json.dumps(profile, allow_nan=False))
        for period in ("original", "later"):
            key = mode + "-" + period
            previous = report["views" if movement else "fixed"][key]
            data = comparison(
                previous, r, result, prior, ix, candidates, mode, period, main if movement else None
            )
            report["movements" if movement else "views"][key] = data
            print(
                key,
                data["paris"]["local"]["wape"],
                data["suburbs"]["local"]["wape"],
                data["queue_brier"],
                data["tail"],
                data["local"]["silent"],
                flush=True,
            )
    payload = json.dumps(report, ensure_ascii=False, allow_nan=False, separators=(",", ":"))
    (folder / "report.json").write_text(payload)
    render(OUTPUT, payload)
    print(OUTPUT / "report.html")


def run():
    generate()
    trial("spatial")
    trial("history")
    trial("spatial", refine=True)
    trial("history", refine=True)
    panels()
