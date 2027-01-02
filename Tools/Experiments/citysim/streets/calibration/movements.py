"""Withheld-street experiment with independent OD, turns and busway sensitivity."""

import gzip
import json
from types import SimpleNamespace

import numpy as np

from ...gtfs.census import digest, project
from .. import ROOT
from ..routing import headings, offsets, roads, turns
from ..traffic import read
from . import DATA, od
from .fit import SEED
from .network_fit import WORK, matrix, samples
from .od import FOLDER
from .reconstruct import OUT, corridors, load_inputs, proposals


def combine(r, t, city, d, external):
    base = read(OUT / "pool.npz")
    if str(base.trace) != digest(WORK / "trace.npz"):
        raise ValueError("Stale original candidates")
    uncovered = city & ~np.isin(t.edges, base.path)
    gap = corridors(r, d, t, uncovered, headings(r))
    # Keep the complete path even when it passes multiple Paris links.
    hit = np.zeros(len(r.src), bool)
    hit[t.edges[city]] = True
    positions = np.flatnonzero(hit[external.path])
    route, first = np.unique(
        np.searchsorted(external.ptr, positions, side="right") - 1, return_index=True
    )
    anchor = np.full(len(external.ok), -1, dtype="i4")
    anchor[route] = external.path[positions[first]]
    mask = external.ok[external.row] & (anchor[external.row] >= 0)
    rows = external.row[mask]
    lengths = np.diff(external.ptr)[rows]
    ptr = np.r_[0, lengths.cumsum()]
    idx = np.repeat(external.ptr[rows] - ptr[:-1], lengths) + np.arange(ptr[-1])
    n = len(base.source) + len(gap.source)
    return SimpleNamespace(
        path=np.r_[base.path, gap.path, external.path[idx]],
        ptr=np.r_[base.ptr, gap.ptr[1:] + base.ptr[-1], ptr[1:] + base.ptr[-1] + gap.ptr[-1]],
        anchor=np.r_[base.anchor, gap.anchor, anchor[rows]],
        source=np.r_[base.source, gap.source, np.full(len(rows), -1, dtype="i4")],
        scheduled=np.r_[np.zeros(n, dtype="i4"), external.depart[mask]],
        kind=np.r_[
            np.zeros(len(base.source), dtype="i1"),
            np.ones(len(gap.source), dtype="i1"),
            2 + external.study[mask].astype("i1"),
        ],
        changes=external.changes,
    )


def pool():
    r, d, _, _, t, city = load_inputs()
    external = read(FOLDER / "independent.npz")
    if str(external.road) != digest(ROOT / "roads.npz") or str(external.sources) != json.dumps(
        od.SOURCES
    ):
        raise ValueError("Rebuild independent routes")
    od.apply_links(r, external.changes)
    extra = combine(r, t, city, d, external)
    print(
        "Routes by source",
        np.bincount(extra.kind),
        "uncovered",
        sum(~np.isin(t.edges[city], extra.path)),
        flush=True,
    )
    np.savez(
        FOLDER / "pool.npz",
        **vars(extra),
        trace=digest(WORK / "trace.npz"),
        independent=digest(FOLDER / "independent.npz"),
    )


def angles(bearings, before, after):
    return (bearings[after, 0] - bearings[before, 1] + np.pi) % (2 * np.pi) - np.pi


def route_features(r, pool, edges, bearings):
    """Approach, through and turn volumes from independent modelled trips."""
    lookup = np.full(len(r.src), -1, dtype="i4")
    lookup[edges] = np.arange(len(edges))
    hit = np.flatnonzero(lookup[pool.path] >= 0)
    edge = lookup[pool.path[hit]]
    trip = np.searchsorted(pool.ptr, hit, side="right") - 1
    features = []
    for kind in (0, 2, 3):
        selected = pool.kind[trip] == kind

        def count(mask, selected=selected):
            return np.bincount(edge[mask & selected], minlength=len(edges))

        total = count(True)
        features.append(total)
        for start, end, boundary in [
            (hit - 1, hit, hit == pool.ptr[trip]),
            (hit, hit + 1, hit == pool.ptr[trip + 1] - 1),
        ]:
            angle = angles(
                bearings, pool.path[start], pool.path[np.minimum(end, len(pool.path) - 1)]
            )
            through = (abs(angle) < np.pi / 5) & ~boundary
            features.extend(
                [
                    count(through),
                    count(through) / np.maximum(1, total),
                    count(boundary),
                    count((angle < -np.pi / 5) & ~boundary),
                    count((angle > np.pi / 5) & ~boundary),
                ]
            )
    return np.column_stack(features)


def topology(r, edges, bearings):
    """Follow the straightest legal continuation in each direction, up to 500 m."""
    valid = np.flatnonzero(r.lanes > r.bus)
    forbid, banned = turns(r)
    lanes = r.lanes - r.bus
    out = []
    for reverse in (False, True):
        u, v = (r.dst, r.src) if reverse else (r.src, r.dst)
        order = valid[np.argsort(u[valid])]
        ptr = offsets(u[order], len(r.node))
        side = []
        for start in edges:
            e = start
            path = [e]
            length = 0.0
            turns_count = []
            straight = []
            while length < 500 and len(path) < 24:
                options = order[ptr[v[e]] : ptr[v[e] + 1]]
                scores = []
                for f in options:
                    a, b = (f, e) if reverse else (e, f)
                    if v[f] == u[e] or f in path or b in banned[forbid[a] : forbid[a + 1]]:
                        continue
                    angle = abs(angles(bearings, a, b))
                    scores.append(
                        (
                            angle
                            + 0.35 * (r.label[f] != r.label[e])
                            + 0.2 * (r.kind[f] != r.kind[e]),
                            f,
                            angle,
                        )
                    )
                turns_count.append(len(scores))
                if not scores:
                    break
                _, f, angle = min(scores)
                straight.append(angle)
                if angle > 1.25:
                    break
                path.append(f)
                e = f
                length += r.metres[e]
            side.append(
                [
                    length,
                    len(path),
                    turns_count[0],
                    max(turns_count),
                    np.mean(turns_count),
                    straight[0] if straight else np.pi,
                    np.sum(straight),
                    np.mean(lanes[path]),
                    min(lanes[path]),
                    max(lanes[path]),
                    np.mean(r.lanes[path]),
                    np.mean(r.bus[path]),
                    np.mean(r.speed[path]),
                    sum(r.control[path] == 1),
                    np.mean(r.label[path] == r.label[start]),
                    np.mean(r.kind[path] == r.kind[start]),
                ]
            )
        out.append(np.asarray(side))
    return np.column_stack(out)


def features(r, t, city, pool, items):
    edges = t.edges[city]
    bearings = headings(r)
    base = project(r.pos[r.dst[edges]]) - project([48.8566, 2.3522])
    direction = np.column_stack((np.cos(bearings[edges, 0]), np.sin(bearings[edges, 0])))
    hourly = t.crossings[city, 4:14].reshape(-1, 5, 2).sum(2)
    names = json.loads((ROOT / "names.json").read_text())
    street = [names[j].casefold() for j in r.label[edges]]
    types = np.column_stack(
        [
            [x.startswith(kind) for x in street]
            for kind in (
                "rue ",
                "avenue ",
                "boulevard ",
                "quai ",
                "place ",
                "pont ",
                "cours ",
                "passage ",
            )
        ]
    )
    labels = {x["edge"]: x["label"] for x in items}
    ring = np.array([labels[e].startswith(("PI ", "PE ")) for e in edges])
    basic = np.column_stack(
        (
            base,
            np.linalg.norm(base, axis=1),
            direction,
            (base * direction).sum(1),
            r.metres[edges],
            r.speed[edges],
            r.lanes[edges],
            r.bus[edges],
            r.lanes[edges] - r.bus[edges],
            r.mapped[edges],
            r.control[edges],
            np.eye(14)[r.kind[edges]],
            ring,
            ["périphérique" in x for x in street],
            types,
            hourly,
            hourly.mean(1),
            t.area[city, 4:14].mean(1),
        )
    )
    return basic, topology(r, edges, bearings), route_features(r, pool, edges, bearings), ring


def similarity(t, city, pool):
    """Link covariance from shared complete routes, preserving travel direction."""
    from scipy.sparse import csr_matrix

    def kernel(rows, cols):
        a = csr_matrix(
            (np.ones(len(rows)), (rows, cols)), shape=(len(t.edges), int(cols.max()) + 1)
        )[city]
        a.data[:] = 1
        scale = np.sqrt(np.asarray(a.sum(1)).ravel() + 10)
        norm = a.multiply(1 / scale[:, None])
        return (norm @ norm.T).toarray()

    original = kernel(t.visits, np.repeat(np.arange(len(t.ids)), np.diff(t.ptr)))
    ix = np.flatnonzero(np.isin(pool.path, t.edges))
    trip = np.searchsorted(pool.ptr, ix, side="right") - 1
    keep = pool.kind[trip] >= 2
    external = kernel(np.searchsorted(t.edges, pool.path[ix[keep]]), trip[keep])
    return (original**2 + external**2) / 2


def smooth(model, x, y, fit, query, kernel):
    # Fit corrections on training links only. Regularization dampens
    # duplicated measurements along a single corridor.
    residual = np.sqrt(y[fit]) - model.predict(x[fit])
    k = kernel[np.ix_(fit, fit)]
    weights = np.linalg.solve(k + 0.3 * np.eye(len(fit)), residual)
    base = model.predict(x[query])
    delta = kernel[np.ix_(query, fit)] @ weights
    return np.stack([np.maximum(0, base + fraction * delta) ** 2 for fraction in (0, 1, 2)])


def training():
    from sklearn.ensemble import ExtraTreesRegressor
    from sklearn.model_selection import GroupKFold

    r = roads()
    pool = read(FOLDER / "pool.npz")
    od.apply_links(r, pool.changes)
    t = read(WORK / "trace.npz")
    with gzip.open(DATA / "predictions.json.gz") as f:
        items = json.load(f)
    city, ii, _, target, _ = samples(items, t.edges, False)
    edges = t.edges[city]
    reserve = np.isin(edges, [x["edge"] for x in items if x["reserved"]])
    y = target[city[ii]].reshape(-1, 5)
    if np.isfinite(y[reserve]).any():
        raise ValueError("Withheld readings entered training")
    train = (~reserve) & np.isfinite(y).all(axis=1)
    basic, network, route, ring = features(r, t, city, pool, items)
    print("training", train.sum(), "held out", reserve.sum(), "ring", ring.sum(), flush=True)
    cells = np.floor(project(r.pos[r.dst[edges]]) / 2000)
    groups = np.unique(cells, axis=0, return_inverse=True)[1].ravel()
    # Whole 2 km training cells withheld together. Predict a full morning
    # vector so trees cannot use another hour of the same site.
    fit = np.flatnonzero(train)
    configs = [
        basic,
        np.c_[basic, network],
        np.c_[basic, network, route[:, :11]],
        np.c_[basic, network, route],
    ]
    stats = []
    kernel = similarity(t, city, pool)
    adjusted = np.zeros((3, *y.shape))
    for x in configs:
        pred = np.zeros_like(y)
        model = ExtraTreesRegressor(
            n_estimators=180, random_state=SEED, n_jobs=2, min_samples_leaf=3, max_features=0.72
        )
        for a, b in GroupKFold(5).split(fit, groups=groups[fit]):
            model.fit(x[fit[a]], np.sqrt(y[fit[a]]))
            pred[fit[b]] = model.predict(x[fit[b]]) ** 2
            if x is configs[-1]:
                adjusted[:, fit[b]] = smooth(model, x, y, fit[a], fit[b], kernel)
        score = train & ~ring
        stats.append(float(abs(pred[score] - y[score]).sum() / y[score].sum()))
        print(x.shape, "training blocks", stats[-1], flush=True)
    x = configs[-1]
    model.fit(x[train], np.sqrt(y[train]))
    validation = abs(adjusted[:, score] - y[score]).sum((1, 2)) / y[score].sum()
    best = int(np.argmin(validation))
    print("Shared-trip adjustments on training blocks", validation, "selected", best, flush=True)
    estimate = smooth(model, x, y, fit, np.arange(len(x)), kernel)[best]
    old = read(OUT / "spatial.npz")
    prior = old.prior.copy()
    local = prior[city[ii]].reshape(-1, 5)
    use = reserve & ~ring
    local[use] = estimate[use]
    prior[city[ii]] = local.ravel()
    np.savez(
        FOLDER / "prior.npz",
        prior=prior,
        stats=stats,
        validation=validation,
        best=best,
        edges=edges,
        held=reserve,
        ring=ring,
        pool=digest(FOLDER / "pool.npz"),
    )


def trial(refine=False):
    from scipy.sparse import hstack

    from .reconstruct import replay

    r, d, cfg, items, t, city = load_inputs()
    extra = read(FOLDER / "pool.npz")
    base = read(WORK / "spatial.npz")
    prev = read(OUT / "spatial.npz")
    targets = read(FOLDER / "prior.npz")
    if (
        str(extra.trace) != digest(WORK / "trace.npz")
        or str(targets.pool) != digest(FOLDER / "pool.npz")
        or str(prev.base) != digest(WORK / "spatial.npz")
        or str(prev.pool) != digest(OUT / "pool.npz")
        or not np.array_equal(targets.edges, t.edges[city])
    ):
        raise ValueError("Rebuild movement inputs")
    weight = cfg["paths"]["weight"]
    od.apply_links(r, extra.changes)
    route, depart, add = proposals(r, t, extra, city)
    original = matrix(t, city)
    a = hstack([original, add], format="csr")
    # Retain the previous two-stage queue correction. Only the Paris targets,
    # route pool, approach costs and initial weights change.
    first = read(OUT / "initial-spatial.npz")
    if (
        str(first.pool) != str(prev.pool)
        or str(first.base) != str(prev.base)
        or not np.array_equal(route[: len(first.route)], first.route)
        or not np.array_equal(depart[: len(first.route)], first.starts)
    ):
        raise ValueError("Changed route order or departure schedule")
    lookup = {(x["edge"], x["start"]): i for i, x in enumerate(items)}
    expected = (
        a[:, : len(t.ids) + len(first.route)]
        @ np.bincount(first.ix, minlength=len(t.ids) + len(first.route))
        * weight
    )
    error = np.array(
        [
            expected[j] - first.pred[0, lookup[e, h]] if (e, h) in lookup else 0.0
            for j, (e, h) in enumerate(zip(base.edges, base.hours))
        ]
    )
    prior = targets.prior
    modeled = original @ np.bincount(base.ix, minlength=len(t.ids)) * weight
    y = np.where(
        np.repeat(city, np.where(city, 5, 1)),
        prior + 0.8 * error.clip(-0.5 * prior, 0.5 * prior),
        0.5 * (base.y + modeled),
    )
    if refine:
        start = read(FOLDER / "start.npz")
        if str(start.pool) != digest(FOLDER / "pool.npz") or not np.array_equal(start.prior, prior):
            raise ValueError("Stale movement replay")
        # Follow the residual between the target and actual FIFO discharges.
        # At withheld locations the target is exclusively a model forecast.
        drift = np.array(
            [
                prior[j] - start.pred[0, lookup[e, h]] if (e, h) in lookup else 0.0
                for j, (e, h) in enumerate(zip(base.edges, base.hours))
            ]
        )
        local = np.isin(base.edges, targets.edges[~targets.ring])
        y[local] += 0.65 * drift.clip(-0.30 * prior, 0.30 * prior)[local]
    initial = np.where(extra.source[route] >= 0, 0.25, 0.12)
    # One registered trip does not denote five daily cars. These are
    # candidate shares, not a direct expansion of the sample.
    initial[extra.kind[route] == 2] = 0.04
    initial[extra.kind[route] == 3] = 0.1
    replay(
        FOLDER / ("repeat.npz" if refine else "start.npz"),
        "spatial",
        r,
        d,
        cfg,
        items,
        t,
        extra,
        route,
        depart,
        a,
        prior,
        y,
        initial,
    )


def run(offline=False):
    from .reconstruct import panels

    od.prepare(offline)
    pool()
    training()
    trial()
    trial(refine=True)
    select()
    panels(movement=True)


def select():
    """Match demand targets, excluding all reserved-street observations."""
    import shutil

    with gzip.open(DATA / "predictions.json.gz") as f:
        ix = {(x["edge"], x["start"]): i for i, x in enumerate(json.load(f))}
    targets = read(FOLDER / "prior.npz")
    base = read(WORK / "spatial.npz")
    urban = set(targets.edges[~targets.ring])
    idx = [
        (j, ix[k]) for j, k in enumerate(zip(base.edges, base.hours)) if k[0] in urban and k in ix
    ]
    intervals, rows = np.array(idx).T

    def score(name):
        result = read(FOLDER / name)
        if not np.array_equal(result.prior, targets.prior) or str(result.pool) != str(targets.pool):
            raise ValueError("Inconsistent movement trial")
        return float(np.abs(result.pred[0, rows] - targets.prior[intervals]).mean())

    scores = {name: score(name) for name in ("start.npz", "repeat.npz")}
    winner = min(scores, key=scores.get)
    print("Mean absolute distance from urban demand estimates", scores, winner)
    shutil.copyfile(FOLDER / winner, FOLDER / "spatial.npz")
    (FOLDER / "selection.json").write_text(json.dumps({"scores": scores, "winner": winner}))
