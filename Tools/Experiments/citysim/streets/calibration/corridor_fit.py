"""Learn how flows continue between junctions using only training links."""

import gzip
import json

import numpy as np
from scipy.linalg import solve
from scipy.sparse import csr_matrix
from scipy.spatial.distance import cdist
from sklearn.ensemble import ExtraTreesRegressor
from sklearn.model_selection import GroupKFold

from ...gtfs.census import digest, project
from ..routing import roads
from ..traffic import read
from . import DATA, approaches, movements, network_fit, od, street_data
from .driver_choice import OUT
from .fit import SEED
from .observations import midpoint


def geometry(items, edges, r, c):
    # The municipal node reference describes an older network. Treat joins
    # as soft constraints and check the directed match independently.
    by_edge = {x["edge"]: x for x in items}
    arcs = {x["iu_ac"]: x for x in street_data.records("road") if x["geo_shape"]}
    names = []
    nodes = []
    xy = []
    direction = []
    audit = []
    for i, e in enumerate(edges):
        site = by_edge[e]
        a = arcs.get(site["site"][1:])
        names.append(street_data.normalized(site["label"]))
        pair = (
            midpoint(a["geo_shape"]["geometry"]["coordinates"])
            if a and a["geo_shape"]["geometry"]["type"] == "LineString"
            else None
        )
        if pair is None:
            pair = (project(r.pos[[r.src[e], r.dst[e]]]).mean(0), np.zeros(2))
        p, v = pair
        xy.append(p)
        direction.append(v)
        nodes.append((a["iu_nd_amont"], a["iu_nd_aval"]) if a else (-2 * i - 1, -2 * i - 2))
        ix = np.searchsorted(c.edges, e)
        ign = c.extra[ix]
        audit.append(
            {
                "id": site["site"],
                "edge": int(e),
                "gap": site["gap"],
                "alignment": site["alignment"],
                "car_lanes": int(r.lanes[e] - r.bus[e]),
                "ign_lanes": int(ign[1]),
                "direction_conflict": bool(ign[4]),
                "restricted": bool(ign[6]),
                "matched": bool(ign[8]),
                "closed": bool(e in c.blocked),
            }
        )
    (OUT / "matches.json").write_text(json.dumps(audit))
    names = np.array(names)
    xy = np.array(xy)
    direction = np.array(direction)
    dist = cdist(xy, xy)
    cosine = np.clip(direction @ direction.T, -1, 1)
    same = (names[:, None] == names[None, :]) & (names[:, None] != "")
    # Perpendicular distance to the two tangent lines suppresses parallel streets.
    cross = direction[:, ::-1] * [1, -1]
    err = np.abs(np.einsum("ijk,ik->ij", xy[None, :, :] - xy[:, None, :], cross))
    align = ((1 + cosine) * 0.5) ** 3
    straight = np.exp(-dist / 950 - (err + err.T) / 230) * align
    corridor = align * np.exp(-dist / 1350) * same
    nodes = np.array(nodes)
    _, ij = np.unique(nodes, return_inverse=True)
    u, v = ij.reshape(-1, 2).T
    incidence = np.eye(len(edges), dtype=float)
    connected = v[:, None] == u[None, :]
    follow = connected * (0.1 + align) * (0.5 + same)
    # Symmetric affinity from forward and reverse continuations.
    W = follow + follow.T
    S = np.sqrt(np.maximum(0.5, W.sum(1)))
    G = W / S[:, None] / S[None, :]
    continuity = solve(incidence - 0.90 * G, incidence, assume_a="pos")
    continuity /= np.sqrt(np.outer(continuity.diagonal(), continuity.diagonal()))
    features = np.c_[
        np.sum(connected, 0),
        np.sum(connected, 1),
        np.sum(same, 1),
        np.sum(corridor, 1),
        np.sum(straight, 1),
        np.sum(continuity, 1),
    ]
    return features, straight, corridor, continuity


def routes(path, ptr, edges):
    hits = np.flatnonzero(np.isin(path, edges))
    trips = np.searchsorted(ptr, hits, side="right") - 1
    a = csr_matrix(
        (np.ones(len(hits)), (np.searchsorted(edges, path[hits]), trips)),
        shape=(len(edges), len(ptr) - 1),
    )
    total = np.asarray(a.sum(1)).ravel()
    return (a @ a.T).toarray() / np.sqrt(np.outer(total + 3, total + 3)), a


def prepare():
    r = roads()
    pool = read(od.FOLDER / "pool.npz")
    od.apply_links(r, pool.changes)
    t = read(network_fit.WORK / "trace.npz")
    c = read(street_data.FOLDER / "context.npz")
    z = read(street_data.FOLDER / "trace.npz")
    with gzip.open(DATA / "predictions.json.gz") as f:
        items = json.load(f)
    city, ii, _, target, _ = network_fit.samples(items, t.edges, False)
    edges = t.edges[city]
    prior = read(street_data.FOLDER / "prior.npz")
    y = target[city[ii]].reshape(-1, 5)
    if not np.array_equal(edges, prior.edges) or np.any(np.isfinite(y[prior.reserved])):
        raise ValueError("Reserved street in estimation")
    features, ring = approaches.features(r, t, city, items, c, z, pool)
    same, near = approaches.corridors(r, edges)
    base = movements.similarity(t, city, pool) + 0.45 * same + 0.15 * near
    shape, line, label, continuity = geometry(items, edges, r, c)
    choices = read(OUT / "choices.npz")
    kin, a = routes(choices.path, choices.ptr, edges)
    load = np.column_stack(
        [
            a @ np.ones(len(choices.depart)),
            a @ choices.parked.astype(float),
            a @ choices.guided.astype(float),
        ]
    )
    cells = np.floor(project(r.pos[r.dst[edges]]) / 2000)
    groups = np.unique(cells, axis=0, return_inverse=True)[1].ravel()
    np.savez(
        OUT / "features.npz",
        x=features[1],
        extra=np.c_[shape, load],
        groups=groups,
        y=y,
        edges=edges,
        reserved=prior.reserved,
        ring=ring,
        cityrows=city[ii],
        base=base,
        line=line,
        label=label,
        kin=kin,
        continuity=continuity,
        choices=digest(OUT / "choices.npz"),
    )


def fit():
    d = read(OUT / "features.npz")
    eligible = ~d.reserved & np.isfinite(d.y).all(1)
    if np.isfinite(d.y[d.reserved]).any():
        raise ValueError("Reserved targets")
    ix = np.flatnonzero(eligible)
    train = ix[~d.ring[ix]]
    query = np.flatnonzero(d.reserved & ~d.ring)
    kernels = [
        d.base,
        d.base + 0.6 * d.kin**2,
        d.base + 0.6 * d.label + 0.35 * d.continuity,
        d.base + 0.7 * d.line + 0.5 * d.label + 0.55 * d.kin**2 + 0.4 * d.continuity,
        0.4 * d.base + d.label + 0.7 * d.line + 0.45 * d.kin**2,
    ]
    # Spatial cross-validation. Fit the tree and the residual correction
    # separately inside each fold, then refit using all eligible streets.
    results = []
    scores = []
    folds = [(ix[a], ix[b]) for a, b in GroupKFold(5).split(ix, groups=d.groups[ix])]
    for j, x in enumerate((d.x, np.c_[d.x, d.extra])):
        pred = np.zeros((len(kernels), 4, *d.y.shape))
        for a, b in folds + [(ix, query)]:
            model = ExtraTreesRegressor(
                n_estimators=180, random_state=SEED, n_jobs=2, min_samples_leaf=3, max_features=0.72
            )
            model.fit(x[a], np.sqrt(d.y[a]))
            residual = np.sqrt(d.y[a]) - model.predict(x[a])
            base = model.predict(x[b])
            for k, m in enumerate(kernels):
                coef = solve(m[np.ix_(a, a)] + 0.3 * np.eye(len(a)), residual, assume_a="sym")
                delta = m[np.ix_(b, a)] @ coef
                for f, strength in enumerate((1.0, 1.5, 2.0, 2.5)):
                    pred[k, f, b] = np.maximum(0, base + strength * delta) ** 2
        error = abs(pred[:, :, train] - d.y[train]).sum((2, 3)) / d.y[train].sum()
        print("Training blocks", j, error, flush=True)
        scores.append(error)
        results.append(pred[:, :, query])
    winner = np.unravel_index(np.argmin(scores), np.shape(scores))
    p = read(street_data.FOLDER / "prior.npz")
    prior = p.prior.copy()
    urban = prior[d.cityrows].reshape(-1, 5)
    np.testing.assert_allclose(results[0][0, 2], urban[query], atol=1.0e-7, rtol=0)
    urban[query] = np.asarray(results)[winner]
    prior[d.cityrows] = urban.ravel()
    np.savez(
        OUT / "prior.npz",
        prior=prior,
        best=winner,
        scores=scores,
        edges=d.edges,
        ring=d.ring,
        reserved=d.reserved,
        choices=d.choices,
        trace=p.trace,
    )
    print("Selected", winner)
