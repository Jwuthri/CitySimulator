"""Predict five morning intervals from physical approaches and other streets."""

import gzip
import json

import numpy as np
import shapely as geo
from scipy.sparse import csr_matrix
from sklearn.ensemble import ExtraTreesRegressor
from sklearn.model_selection import GroupKFold

from ...gtfs.census import digest, project
from ..routing import roads
from ..traffic import read
from . import DATA, movements, od
from .fit import SEED
from .network_fit import WORK, samples
from .street_data import FOLDER, polygons, records


def widths(c, idx):
    # Three probes crossing the mapped carriageway. Keep only the piece
    # containing the probe point, avoiding the far side of a median.
    road = polygons(records("streets"))
    tree = geo.STRtree(road)
    along = c.unit[idx]
    across = along[:, ::-1] * [1, -1]
    features = []
    for shift in (-12, 0, 12):
        p = c.mid[idx] + shift * along
        rays = geo.linestrings(np.stack([p - 30 * across, p + 30 * across], axis=1))
        points = geo.points(p)
        a, b = tree.query(points, predicate="within")
        cut, ix = geo.get_parts(
            geo.intersection(geo.make_valid(road[b]), rays[a]), return_index=True
        )
        good = geo.distance(cut, points[a[ix]]) < 0.01
        w = np.zeros(len(p))
        np.maximum.at(w, a[ix[good]], geo.length(cut[good]))
        features.append(w)
    return np.column_stack([*features, np.median(features, axis=0)])


def approach_geometry(items, edges):
    # Topology only. No flow, occupancy or traffic state.
    ids = {x["edge"]: x["site"][1:] for x in items if x["department"] == "75"}
    ref = {x["iu_ac"]: x for x in records("road") if x["geo_shape"]}
    use = [ref[ids[e]] for e in edges if ids[e] in ref]
    length = geo.length(polygons(use))
    nodes = np.array([(x["iu_nd_amont"], x["iu_nd_aval"]) for x in use])
    degrees = []
    for column in nodes.T:
        _, inverse, counts = np.unique(column, return_inverse=True, return_counts=True)
        degrees.append(counts[inverse])
    features = np.column_stack([length, *degrees])
    out = np.zeros((len(edges), features.shape[1]))
    out[[ids[e] in ref for e in edges]] = features
    return out


def features(r, t, city, items, c, z, pool):
    basic, net, route, ring = movements.features(r, t, city, pool, items)
    edges = t.edges[city]
    idx = np.searchsorted(c.edges, edges)
    if np.any(idx >= len(c.edges)) or not np.array_equal(c.edges[idx], edges):
        raise ValueError("Street coverage incomplete")
    physical = np.c_[c.extra[idx], widths(c, idx), approach_geometry(items, edges)]
    cargo = z.source >= len(read(od.FOLDER / "spatial.npz").ids)
    trips = np.repeat(np.arange(len(z.ids)), np.diff(z.ptr))
    arrivals = np.bincount(z.visits[cargo[trips]], minlength=len(t.edges))[city]
    # Do not use fitted movement traffic or its queue timings as new features.
    # Count only independent delivery paths grouped by scheduled departure.
    hour = z.depart[trips] // 3600
    by_hour = [
        np.bincount(z.visits[cargo[trips] & (hour == h)], minlength=len(t.edges))[city]
        for h in range(6, 11)
    ]
    change = np.column_stack((arrivals, *by_hour))
    return [
        np.c_[basic, net, route],
        np.c_[basic, net, route, physical],
        np.c_[basic, net, route, physical, change],
    ], ring


def corridors(r, edges):
    """Directional covariance based solely on mapped geometry and street names."""
    from scipy.spatial.distance import cdist

    from .. import ROOT
    from ..routing import headings

    xy = project(r.pos[r.dst[edges]])
    distance = cdist(xy, xy)
    labels = np.array(json.loads((ROOT / "names.json").read_text()))[r.label[edges]]
    bearing = headings(r)[edges, 0]
    alignment = (1 + np.cos(bearing[:, None] - bearing[None, :])) * 0.5
    same = (labels[:, None] == labels[None, :]) & (labels[:, None] != "")
    return same * np.exp(-distance / 1100) * alignment**3, np.exp(-distance / 800) * alignment


def train():
    r = roads()
    pool = read(od.FOLDER / "pool.npz")
    od.apply_links(r, pool.changes)
    t = read(WORK / "trace.npz")
    z = read(FOLDER / "trace.npz")
    c = read(FOLDER / "context.npz")
    with gzip.open(DATA / "predictions.json.gz") as f:
        items = json.load(f)
    city, ii, _h, target, _ = samples(items, t.edges, False)
    edges = t.edges[city]
    reserved = np.isin(edges, [x["edge"] for x in items if x["reserved"]])
    y = target[city[ii]].reshape(-1, 5)
    if np.isfinite(y[reserved]).any():
        raise ValueError("Reserved counts in training")
    train = (~reserved) & np.isfinite(y).all(1)
    fit = np.flatnonzero(train)
    configs, ring = features(r, t, city, items, c, z, pool)
    continuity = circulation(r, c, edges)
    configs.extend([np.c_[configs[1], continuity], np.c_[configs[2], continuity]])
    cells = np.floor(project(r.pos[r.dst[edges]]) / 2000)
    groups = np.unique(cells, axis=0, return_inverse=True)[1].ravel()
    kernel = movements.similarity(t, city, pool)
    same, near = corridors(r, edges)
    variants = [(x, kernel) for x in configs]
    variants.extend(
        (configs[1], k)
        for k in (kernel + 0.5 * same, kernel + 0.2 * near, kernel + 0.45 * same + 0.15 * near)
    )
    score = train & ~ring
    predictions, scores = fit_variants(variants, y, fit, groups, score)
    best = np.unravel_index(np.argmin(scores), np.shape(scores))
    result = np.array(predictions)[best]
    prior = read(od.FOLDER / "spatial.npz").prior.copy()
    local = prior[city[ii]].reshape(-1, 5)
    use = reserved & ~ring
    local[use] = result[use]
    prior[city[ii]] = local.ravel()
    np.savez(
        FOLDER / "prior.npz",
        prior=prior,
        edges=edges,
        ring=ring,
        reserved=reserved,
        scores=scores,
        best=best,
        predictions=predictions,
        trace=digest(FOLDER / "trace.npz"),
    )


def fit_variants(variants, y, fit, groups, score):
    """Compare feature sets on the same grouped folds before refitting."""
    predictions = []
    scores = []
    for i, (x, kernel) in enumerate(variants):
        model = ExtraTreesRegressor(
            n_estimators=180, random_state=SEED, n_jobs=2, min_samples_leaf=3, max_features=0.72
        )
        oof = np.zeros((3, *y.shape))
        for a, b in GroupKFold(5).split(fit, groups=groups[fit]):
            model.fit(x[fit[a]], np.sqrt(y[fit[a]]))
            oof[:, fit[b]] = movements.smooth(model, x, y, fit[a], fit[b], kernel)
        error = abs(oof[:, score] - y[score]).sum((1, 2)) / y[score].sum()
        scores.append(error)
        model.fit(x[fit], np.sqrt(y[fit]))
        predictions.append(movements.smooth(model, x, y, fit, np.arange(len(x)), kernel))
        print("Physical features", i, x.shape, error, flush=True)
    return predictions, scores


def transitions(r, usable):
    """Directed continuations excluding reversals and banned turns."""
    from ..routing import offsets, turns

    order = usable[np.argsort(r.src[usable])]
    ptr = offsets(r.src[order], len(r.node))
    n = np.diff(ptr)[r.dst[usable]]
    a = np.repeat(usable, n)
    b = order[np.repeat(ptr[r.dst[usable]] - np.r_[0, np.cumsum(n)[:-1]], n) + np.arange(len(a))]
    forbid, banned = turns(r)
    m = len(r.src)
    pairs = np.repeat(np.arange(m), np.diff(forbid)) * m + banned
    ok = (r.src[a] != r.dst[b]) & ~np.isin(a * m + b, pairs)
    return a[ok], b[ok]


def circulation(r, c, edges):
    """Estimate corridor continuity without counts, including approaches
    bypassed by the single fastest path. A turn draws a share proportional
    to downstream supply, with penalties for deflection and changing streets."""
    from ..routing import headings

    usable = np.setdiff1d(c.edges, c.blocked)
    a, b = transitions(r, usable)
    m = len(r.src)
    angle = abs(movements.angles(headings(r), a, b))
    supply = np.maximum(1.0, (r.lanes - r.bus) * 1.0)
    supply[c.edges] *= c.factors
    protected = np.ones(m)
    protected[c.zone] = 0.35
    protected[c.edges[c.extra[:, 6] > 0]] *= 0.25
    rank = np.array(
        [3.0, 2.6, 2.0, 1.5, 1.0, 1.4, 1.3, 1.0, 1.0, 1.0, 0.8, 0.65, 0.5, 0.2, 0.0, 0.0]
    )[r.kind]
    start = np.zeros(m)
    start[usable] = np.minimum(200, r.metres[usable])
    out = []
    for src, dst in [(a, b), (b, a)]:
        for slope in (0.75, 2.25):
            w = (
                supply[dst]
                * rank[dst]
                * protected[dst]
                * np.exp(-slope * angle + 0.7 * (r.label[src] == r.label[dst]))
            )
            w /= np.maximum(1e-8, np.bincount(src, w, minlength=m)[src])
            transition = csr_matrix((w, (dst, src)), shape=(m, m))[c.edges][:, c.edges]
            flow = start[c.edges]
            for j in range(55):
                flow = start[c.edges] + 0.96 * (transition @ flow)
                if j in (3, 15, 54):
                    out.append(flow[np.searchsorted(c.edges, edges)])
    return np.column_stack(out)
