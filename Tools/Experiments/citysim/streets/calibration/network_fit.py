"""Estimate background demand using prior measurements and whole driving paths."""

import gzip
import json

import numpy as np
from scipy.sparse import csr_matrix

from ...gtfs.census import digest
from .. import ROOT
from ..queues import BINS, assign
from ..routing import roads
from ..traffic import read
from . import DATA
from .fit import background
from .local import OUTPUT, extend

WORK = OUTPUT / "forecast"


def inputs():
    profile = json.loads((OUTPUT / "profile.json").read_text())
    r = roads()
    d = read(ROOT / "driving.npz")
    path = OUTPUT / ("balanced.npz" if profile["balanced"] else "journeys.npz")
    meta = json.loads((ROOT / "paths.json").read_text())
    if profile["paths"] != meta or digest(path) != profile["journeys_hash"]:
        raise ValueError("Rebuild the local traffic profile")
    extend(d, path, meta, len(r.src))
    with gzip.open(DATA / "predictions.json.gz") as f:
        items = json.load(f)
    return r, d, profile, items


def trace_routes(r, d, profile, edges):
    ids, start = background(d, profile["params"])
    lookup = np.full(len(r.src), -1, dtype="i4")
    lookup[edges] = np.arange(len(edges))
    counts = np.r_[0, np.cumsum(lookup[d.path] >= 0, dtype="i4")]
    ptr = np.r_[0, np.diff(counts[d.ptr])[ids].cumsum()]
    visits = np.empty(ptr[-1], dtype="i4")
    clock = np.empty_like(visits)
    trace = lookup, ptr[:-1].copy(), visits, clock
    crossings = np.zeros((len(r.src), BINS), dtype="i4")
    durations, _volume, area = assign(
        r,
        d,
        ids,
        start,
        profile["paths"]["weight"],
        capacity=profile["params"]["capacity"],
        crossings=crossings,
        trace=trace,
    )
    if not np.array_equal(trace[1], ptr[1:]):
        raise ValueError("Incomplete trip traces")
    return {
        "ids": ids,
        "depart": start,
        "ptr": ptr,
        "visits": visits,
        "clock": clock,
        "edges": edges,
        "crossings": crossings[edges],
        "area": area[edges],
        "duration": durations,
        "source": digest(OUTPUT / "profile.json"),
    }


def capture():
    WORK.mkdir(exist_ok=True)
    r, d, profile, items = inputs()
    edges = np.unique([x["edge"] for x in items])
    result = trace_routes(r, d, profile, edges)
    print("Trace", len(result["visits"]), len(edges))
    np.savez(WORK / "trace.npz", **result)


PRIOR = (
    "2026-03-17",
    "2026-04-07",
    "2026-05-12",
    "2026-05-19",
    "2026-06-02",
    "2026-06-09",
    "2026-06-16",
    "2026-09-08",
    "2026-11-03",
    "2026-11-10",
)
LATER = ("2026-12-08", "2026-12-15")


def readings(items, dates, folder=WORK):
    from .observations import hour

    sites = {x["site"]: x for x in items if x["department"] == "75"}
    for day in dates:
        seen = set()
        with gzip.open(folder / (day + ".json.gz")) as f:
            for rec in json.load(f):
                site = "P" + rec["iu_ac"]
                if site not in sites:
                    continue
                dt, h = hour(rec["t_1h"])
                q, k, status = rec["q"], rec["k"], rec["etat_trafic"]
                if dt != day or h not in range(6, 11):
                    raise ValueError("Incorrect time")
                if (
                    (site, h) in seen
                    or rec["etat_barre"] != "Ouvert"
                    or status not in ("Fluide", "Pré-saturé", "Saturé", "Bloqué")
                    or not (0 <= k <= 100 and 0 <= q <= 15000)
                    or q == k == 0
                ):
                    continue
                seen.add((site, h))
                x = sites[site]
                yield {
                    "site": site,
                    "edge": x["edge"],
                    "reserved": x["reserved"],
                    "day": day,
                    "start": h,
                    "observed": q,
                    "jam": int(status in ("Saturé", "Bloqué")),
                }


def samples(items, edges, known):
    """An edge-hour is one calibration unit, a suburban edge one peak total."""
    groups = {x["edge"]: x["department"] == "75" for x in items}
    if any(groups[x["edge"]] != (x["department"] == "75") for x in items):
        raise ValueError("Conflicting observation windows for one link")
    reserved = {x["edge"] for x in items if x["reserved"]}
    if any(x["edge"] in reserved and not x["reserved"] for x in items):
        raise ValueError("Link crosses the geographic split")
    city = np.array([groups[e] for e in edges])
    ii = np.repeat(np.arange(len(edges)), np.where(city, 5, 1))
    h = np.array([j for e in edges for j in (range(6, 11) if groups[e] else (6,))])
    keys = {(int(edges[i]), int(hour)): k for k, (i, hour) in enumerate(zip(ii, h))}
    values = [[] for _ in keys]
    labels = [[] for _ in keys]
    for x in items:
        if x["split"] == "train" or (known and x["split"] == "unused"):
            k = keys[x["edge"], x["start"]]
            values[k].append(x["observed"])
            if x["jam"] is not None:
                labels[k].append(x["jam"])
    for x in readings(items, PRIOR):
        if x["reserved"] and not known:
            continue
        k = keys[x["edge"], x["start"]]
        values[k].append(x["observed"])
        labels[k].append(x["jam"])
    target = np.array([np.median(v) if v else np.nan for v in values])
    risk = np.array([np.mean(v) if v else np.nan for v in labels])
    return city, ii, h, target, risk


def estimate(r, t, city, ii, h, target, risk):
    """Learn typical counts from road attributes and simulated discharge."""
    from sklearn.ensemble import ExtraTreesRegressor

    from ...gtfs.census import project

    e = t.edges[ii]
    latlon = r.pos[r.dst[e]]
    xy = project(latlon) - project([48.8566, 2.3522])
    delta = project(r.pos[r.dst[e]]) - project(r.pos[r.src[e]])
    unit = delta / np.maximum(1, np.linalg.norm(delta, axis=1, keepdims=True))
    hourly = t.crossings[:, 4:14].reshape(-1, 5, 2).sum(2)
    flow = hourly[ii, h - 6]
    lanes = r.lanes[e] - r.bus[e]
    names = json.loads((ROOT / "names.json").read_text())
    ring = np.array(["périphérique" in names[j].lower() for j in r.label[e]])
    kinds = np.eye(16)[r.kind[e]]
    x = np.column_stack(
        (
            xy,
            unit,
            np.linalg.norm(xy, axis=1),
            (xy * unit).sum(1),
            r.metres[e],
            r.speed[e],
            lanes,
            r.lanes[e],
            r.bus[e],
            r.control[e],
            kinds,
            ring,
            h,
            flow,
            hourly[ii],
            hourly[ii].mean(1),
            flow / lanes,
            t.area[ii, 4:14].mean(1),
            np.bincount(r.src, minlength=len(r.node))[r.dst[e]],
        )
    )
    y = np.zeros(len(h))
    prob = y.copy()
    for group in (city[ii], ~city[ii]):
        train = group & np.isfinite(target)
        model = ExtraTreesRegressor(
            n_estimators=120, min_samples_leaf=5, random_state=741, n_jobs=2
        )
        model.fit(x[train], np.sqrt(target[train]))
        y[group] = model.predict(x[group]) ** 2
    train = np.isfinite(risk)
    model = ExtraTreesRegressor(n_estimators=100, min_samples_leaf=24, random_state=741, n_jobs=2)
    model.fit(x[train], risk[train])
    prob[city[ii]] = model.predict(x[city[ii]])
    return np.where(np.isfinite(target), target, y), prob


def matrix(t, city):
    """Sparse counter interval × trip incidence at the actual discharge times."""
    edge = t.visits
    hour = t.clock // 3600
    mask = (hour >= 6) & (hour < np.where(city[edge], 11, 10))
    offset = np.r_[0, np.cumsum(np.where(city, 5, 1))]
    row = offset[edge] + np.where(city[edge], hour - 6, 0)
    col = np.repeat(np.arange(len(t.ids)), np.diff(t.ptr))
    return csr_matrix((np.ones(mask.sum()), (row[mask], col[mask])), shape=(offset[-1], len(t.ids)))


def balance(a, target, n, weight, lower=0.3):
    """Damped proportional fitting. Penalize large changes to census commutes."""
    w = np.ones(a.shape[1])
    hits = np.asarray(a.sum(axis=0)).ravel()
    for _ in range(18):
        ratio = (target + 20) / (weight * (a @ w) + 20)
        adjustment = (a.T @ np.log(ratio.clip(0.15, 6))) / (hits + 0.35)
        w *= np.exp(0.65 * adjustment)
        w[:n] = w[:n].clip(lower, 2)
        w[n:] = w[n:].clip(0.05, 8)
        w[hits == 0] = 1
    # Systematic rounding in input order keeps expected mass within one group.
    return np.repeat(np.arange(len(w)), np.diff(np.rint(np.r_[0, w.cumsum()])).astype(int))


def trial(known=False):
    from .fit import Samples, evaluate

    r, d, cfg, items = inputs()
    t = read(WORK / "trace.npz")
    ids, start = background(d, cfg["params"])
    if (
        str(t.source) != digest(OUTPUT / "profile.json")
        or not np.array_equal(t.ids, ids)
        or not np.array_equal(t.depart, start)
        or not np.array_equal(t.edges, np.unique([x["edge"] for x in items]))
    ):
        raise ValueError("Rebuild trace")
    city, ii, h, target, risk = samples(items, t.edges, known)
    y, prob = estimate(r, t, city, ii, h, target, risk)
    a = matrix(t, city)
    weight = cfg["paths"]["weight"]
    ix = balance(a, y, len(d.depart), weight)
    print(
        "selected",
        len(ix),
        "original",
        len(t.ids),
        "max multiplicity",
        np.bincount(ix).max(),
        flush=True,
    )
    names = json.loads((ROOT / "names.json").read_text())
    ring = np.array(["périphérique" in s.casefold() for s in names])[r.label]
    r.major = np.isin(r.kind, [0, 1, 5, 6]) & ~ring
    dest = WORK / ("history.npz" if known else "spatial.npz")
    shifts = np.random.default_rng(741).integers(-150, 151, len(ix), dtype="i4")
    shifts[np.r_[True, np.diff(ix) != 0]] = 0
    ids = t.ids[ix]
    depart = t.depart[ix] + shifts
    d.depart = depart
    d.row = ids
    s = Samples(items)
    trial, pred = evaluate({"extra": 0, "capacity": cfg["params"]["capacity"]}, r, d, s, weight)
    np.savez(
        dest,
        ix=ix,
        ids=ids,
        depart=depart,
        edges=t.edges[ii],
        hours=h,
        y=y,
        prob=prob,
        pred=pred,
        simulated=a @ np.ones(a.shape[1]) * weight,
        trial=json.dumps(trial),
    )
    for mask in ((s.split == "test") & s.city, (s.split == "test") & ~s.city, s.split == "future"):
        print(
            "wape", np.abs(s.target[mask] - pred[0, mask]).sum() / s.target[mask].sum(), flush=True
        )


def fetch(offline):
    from urllib.request import urlopen

    from .observations import paris_url

    WORK.mkdir(exist_ok=True)
    for day in PRIOR + LATER:
        path = WORK / (day + ".json.gz")
        if not path.exists():
            if offline:
                raise FileNotFoundError(path)
            with urlopen(paris_url(day, False), timeout=90) as response:
                data = response.read()
            if not json.loads(data):
                raise ValueError(f"No records for {day}. Restore the cached file.")
            path.write_bytes(gzip.compress(data, mtime=0))


def metrics(sites, r):
    from .accuracy import interval, summarize

    paris = [s for s in sites if s["department"] == "75"]
    outer = [s for s in sites if s["department"] != "75"]
    rows = [x for s in paris for x in s["rows"]]
    data = {
        "sites": sites,
        "paris": summarize(rows),
        "suburbs": summarize([x for s in outer for x in s["rows"]]),
        "intervals": {"Paris": interval(paris, r), "Suburbs": interval(outer, r)},
    }
    for k in ("local", "baseline"):
        data[k] = {
            "silent": sum(
                all(x[k] == 0 for x in s["rows"]) and any(x["observed"] for x in s["rows"])
                for s in paris
            ),
            "brier": float(np.mean([(x[k + "_risk"] - x["jam"]) ** 2 for x in rows])),
        }
    from .report import errors

    data["queue_brier"] = float(np.mean([(x["queue_risk"] - x["jam"]) ** 2 for x in rows]))
    for field in ("prior", "mean"):
        available = [x for x in rows if field in x]
        if available:
            data[field] = errors([x["observed"] for x in available], [x[field] for x in available])
    return data


def panels():
    from scipy.special import expit

    from .accuracy import render
    from .fit import jam_features

    r = roads()
    old = json.loads((OUTPUT / "report.json").read_text())
    cfg = old["profile"]
    t = read(WORK / "trace.npz")
    if (
        digest(OUTPUT / "profile.json") != str(t.source)
        or digest(DATA / "predictions.json.gz") != old["baseline_hash"]
    ):
        raise ValueError("Stale traffic replay")
    with gzip.open(DATA / "predictions.json.gz") as f:
        items = json.load(f)
    # The frozen geographic split, including all available reserved locations.
    ix = {(x["edge"], x["start"]): i for i, x in enumerate(items)}
    site_info = {(x["site"], x["edge"]): x for x in items}
    edge_ix = {e: i for i, e in enumerate(t.edges)}
    old_sites = {(s["id"], s["edge"]): s for s in old["sites"]}
    # For the historical forecast only, compare against the simple site-hour mean.
    from collections import defaultdict

    previous = defaultdict(list)
    for x in [x for x in items if x["split"] == "unused"] + list(readings(items, PRIOR)):
        previous[x["site"], x["start"]].append(x["observed"])
    fresh = [x for x in readings(items, LATER) if x["reserved"]]
    if {x["day"] for x in fresh} != set(LATER):
        raise ValueError("Missing later evaluation date")
    primary = [x for x in items if x["split"] == "test"]
    output = {}
    for mode in ("spatial", "history"):
        path = WORK / (mode + ".npz")
        result = read(path)
        lookup = {(e, h): i for i, (e, h) in enumerate(zip(result.edges, result.hours))}
        profile = dict(
            cfg,
            version=3,
            assignment=mode,
            assignment_hash=digest(path),
            detector=json.loads(str(result.trial))["detector"],
        )
        (OUTPUT / (mode + ".json")).write_text(json.dumps(profile, allow_nan=False))
        for period, observations in (
            ("original", primary),
            ("later", fresh + [x for x in primary if x["department"] != "75"]),
        ):
            sites = {}
            omitted = 0
            for x in observations:
                e, h = x["edge"], x["start"]
                site = x["site"], e
                k = e, h
                if k not in ix:
                    omitted += 1
                    continue
                if site not in sites:
                    if site in old_sites:
                        sites[site] = dict(old_sites[site], rows=[])
                    else:
                        o = site_info[site]
                        sites[site] = {
                            "id": x["site"],
                            "label": o["label"],
                            "edge": e,
                            "way": int(r.way[e]),
                            "street": "",
                            "gap": o["gap"],
                            "department": "75",
                            "rows": [],
                            "routes": None,
                            "connected": None,
                        }
                i = lookup[k]
                city = sites[site]["department"] == "75"
                b = (h - 4) * 2
                j = edge_ix[e]
                volume = int(t.crossings[j, b : b + (2 if city else 8)].sum())
                if volume != result.simulated[i]:
                    raise ValueError("Crossing trace mismatch")
                row = {
                    "day": x["day"],
                    "start": h,
                    "end": h + (1 if city else 4),
                    "observed": x["observed"],
                    "baseline": volume,
                    "local": float(result.pred[0, ix[k]]),
                    "jam": x["jam"],
                    "prior": float(result.y[i]),
                }
                if city:
                    if mode == "history" and previous[x["site"], h]:
                        row["mean"] = float(np.mean(previous[x["site"], h]))
                    row["queue_risk"] = float(result.pred[2, ix[k]])
                    lit = r.control[e] == 1
                    rate = r.rate[e] * cfg["params"]["capacity"] * (0.5 if lit else 1)
                    wait = t.area[j, b : b + 2].sum(dtype=float) / 2
                    features = jam_features(*[np.array([v]) for v in (volume, wait, rate, lit, h)])
                    row.update(
                        baseline_risk=float(expit(features @ cfg["detector"])[0]),
                        local_risk=float(result.prob[i]),
                    )
                sites[site]["rows"].append(row)
            data = metrics(list(sites.values()), r)
            data.update(
                mode=mode,
                period=period,
                omitted=omitted,
                vehicles=len(result.ids) * cfg["paths"]["weight"],
            )
            output[mode + "-" + period] = data
            print(
                mode,
                period,
                "Paris WAPE",
                data["paris"]["local"]["wape"],
                "queue Brier",
                data["queue_brier"],
                "omitted",
                omitted,
            )
    payload = json.dumps(
        {
            "views": output,
            "previous": old,
            "dates": PRIOR,
            "sources": {day: digest(WORK / (day + ".json.gz")) for day in PRIOR + LATER},
        },
        ensure_ascii=False,
        allow_nan=False,
        separators=(",", ":"),
    )
    (WORK / "report.json").write_text(payload)
    render(OUTPUT, payload)
    print(OUTPUT / "report.html")


def run(offline=False):
    fetch(offline)
    capture()
    trial()
    trial(known=True)
    panels()
