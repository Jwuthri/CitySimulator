"""Separate errors in predicted demand, assigned trips and final discharges."""

import gzip
import json
from collections import defaultdict
from urllib.request import urlopen

import numpy as np

from ...gtfs.census import digest
from ..traffic import read
from . import DATA, accessibility, network_fit, operations
from .network_fit import OUTPUT, WORK
from .observations import DAYS, paris_url
from .street_data import FOLDER

CHECK = OUTPUT / "diagnosis"
FEEDBACK = OUTPUT / "feedback"
WEDNESDAYS = ("2026-11-25", "2026-12-09")


def fetch(offline):
    CHECK.mkdir(exist_ok=True)
    sources = {}
    for day in WEDNESDAYS:
        if day in (*DAYS, *network_fit.PRIOR, *network_fit.LATER):
            raise ValueError("Dates must be outside the development sample")
        path = CHECK / (day + ".json.gz")
        url = paris_url(day, False)
        if not path.exists():
            if offline:
                raise FileNotFoundError(path)
            with urlopen(url, timeout=90) as f:
                raw = f.read()
            if raw.startswith(b"\x1f\x8b"):
                raw = gzip.decompress(raw)
            if not json.loads(raw):
                raise ValueError("Missing observation date " + day)
            path.write_bytes(gzip.compress(raw, mtime=0))
        sources[day] = {"url": url, "sha256": digest(path)}
    return sources


def breakdown(sites):
    """Net each road's hourly residuals before taking absolute values."""
    observed = absolute = net = excess = missing = estimate = assigned = 0.0
    shared = 0.0
    by_site = []
    n = 0
    for site in sites:
        rows = site["rows"]
        n += len(rows)
        before = absolute
        bias = 0.0
        for row in rows:
            y = row["observed"]
            observed += y
            estimate += abs(row["prior"] - y)
            assigned += abs(row["assigned"] - y)
            error = row["local"] - y
            # Portion of the absolute miss already present with the same sign
            # before allocating trips. This is descriptive, not causal.
            prior_error = row["prior"] - y
            if error * prior_error > 0:
                shared += min(abs(error), abs(prior_error))
            bias += error
            absolute += abs(error)
        by_site.append(absolute - before)
        net += bias
        excess += max(0, bias)
        missing += max(0, -bias)
    if observed <= 0:
        raise ValueError("Need positive observed volume")
    return {
        "n": n,
        "sites": len(sites),
        "bias": net / observed,
        "wape": absolute / observed,
        "over": excess / observed,
        "under": missing / observed,
        "shared": shared / absolute if absolute else 0.0,
        "top20": sum(sorted(by_site)[-20:]) / absolute if absolute else 0.0,
        "timing": (absolute - excess - missing) / observed,
        "estimate": estimate / observed,
        "assignment": assigned / observed,
    }


def urban(site):
    return site["department"] == "75" and not site["label"].startswith(("PI ", "PE "))


def inputs():
    with gzip.open(DATA / "predictions.json.gz") as f:
        items = json.load(f)
    lookup = {(x["edge"], x["start"]): i for i, x in enumerate(items)}
    base = read(WORK / "spatial.npz")
    keys = list(zip(base.edges, base.hours, strict=True))
    z = read(FOLDER / "trace.npz")
    city = np.isin(z.edges, [x["edge"] for x in items if x["department"] == "75"])
    weight = json.loads((OUTPUT / "operations-spatial.json").read_text())["paths"]["weight"]
    rows = np.repeat(z.edges, np.where(city, 5, 1))
    if not np.array_equal(rows, base.edges) or not np.array_equal(
        base.hours, np.concatenate([np.arange(6, 11) if c else [6] for c in city])
    ):
        raise ValueError("Assignment and forecast windows differ")
    a = network_fit.matrix(z, city)
    s = read(FOLDER / "spatial.npz")
    if (
        str(s.routes) != str(z.routes)
        or str(s.routes) != digest(FOLDER / "routes.npz")
        or not np.array_equal(z.ids[s.ix], s.ids)
    ):
        raise ValueError("Replay and assignment use different paths")
    # The assignment optimizer uses the first trace's clocks, before rounding,
    # departure jitter and recomputing queue times for the final vehicle mix.
    raw = weight * (a @ np.bincount(s.ix, minlength=a.shape[1]))
    return items, lookup, keys, s, raw


def feedback():
    _, lookup, keys, s, raw = inputs()
    p = read(FOLDER / "prior.npz")
    urban_edges = set(p.edges[~p.ring])
    prior = p.prior.copy()
    for j, k in enumerate(keys):
        if k in lookup and k[0] in urban_edges:
            # Correct only simulated shifts, never the residual to observed counts.
            prior[j] += np.clip(raw[j] - s.pred[0, lookup[k]], -0.25 * prior[j], 0.25 * prior[j])
    FEEDBACK.mkdir(exist_ok=True)
    np.savez(FEEDBACK / "prior.npz", **dict(vars(p), prior=prior))
    operations.trial(FEEDBACK)


def stability(first, second):
    def errors(sites):
        return {s["id"]: np.mean([x["local"] - x["observed"] for x in s["rows"]]) for s in sites}

    a, b = errors(first), errors(second)
    common = sorted(a.keys() & b.keys())
    return {"common": len(common), "same": sum(int(a[k] * b[k] > 0) for k in common)}


def evaluate(offline=False, render_dashboard=True):
    from .accuracy import render

    items, lookup, keys, reference, raw = inputs()
    index = {key: i for i, key in enumerate(keys)}
    experiments = {
        "operations": reference,
        "probes": read(accessibility.OUT / "spatial.npz"),
        "feedback": read(FEEDBACK / "spatial.npz"),
    }
    for folder, run in zip(
        (FOLDER, accessibility.OUT, FEEDBACK), experiments.values(), strict=True
    ):
        control = read(folder / "prior.npz")
        if (
            str(run.routes) != str(reference.routes)
            or str(control.trace) != digest(FOLDER / "trace.npz")
            or not np.allclose(control.prior, run.prior, rtol=0, atol=1e-8)
        ):
            raise ValueError("Inconsistent experiment files")
    sources = fetch(offline)
    report = json.loads((FOLDER / "report.json").read_text())
    if digest(DATA / "predictions.json.gz") != report["previous"]["baseline_hash"]:
        raise ValueError("Rebuild the paired traffic report first")
    periods = {}
    for name, d in report["operations"].items():
        sites = [s for s in d["sites"] if urban(s)]
        for s in sites:
            for x in s["rows"]:
                key = s["edge"], x["start"]
                if (
                    reference.pred[0, lookup[key]] != x["local"]
                    or abs(reference.prior[index[key]] - x["prior"]) > 1e-8
                ):
                    raise ValueError("Stale predictions in traffic report")
                x["assigned"] = float(raw[index[key]])
        detail = breakdown(sites)
        if abs(detail["wape"] - d["urban"]["local"]["wape"]) > 1e-10:
            raise ValueError("Inconsistent scoring population")
        d["diagnosis"] = detail
        periods[name] = sites
    # Use the original reserved geography, including sites that happened
    # to have missing readings on an earlier Tuesday.
    metadata = {x["site"]: x for x in items if x["reserved"] and x["department"] == "75"}
    fresh = defaultdict(list)
    for x in network_fit.readings(items, WEDNESDAYS, CHECK):
        if x["reserved"] and urban(metadata[x["site"]]):
            key = x["edge"], x["start"]
            if key not in lookup:
                raise ValueError("Missing replay hour")
            fresh[x["site"]].append(
                dict(
                    x,
                    local=float(reference.pred[0, lookup[key]]),
                    prior=float(reference.prior[index[key]]),
                    assigned=float(raw[index[key]]),
                )
            )
    if {x["day"] for rows in fresh.values() for x in rows} != set(WEDNESDAYS):
        raise ValueError("Incomplete independent check")
    periods["wednesday"] = [
        {"id": i, "label": metadata[i]["label"], "edge": metadata[i]["edge"], "rows": rows}
        for i, rows in fresh.items()
    ]
    t = read(WORK / "trace.npz")
    if str(t.source) != digest(OUTPUT / "profile.json"):
        raise ValueError("Earlier replay uses a different profile")
    summary = {}
    for period, sites in periods.items():
        for site in sites:
            i = np.searchsorted(t.edges, site["edge"])
            if i == len(t.edges) or t.edges[i] != site["edge"]:
                raise ValueError("Missing earlier replay edge")
            for x in site["rows"]:
                slot = (x["start"] - 4) * 2
                x["initial"] = int(t.crossings[i, slot : slot + 2].sum())
        initial = sum(abs(x["initial"] - x["observed"]) for s in sites for x in s["rows"])
        rows = [(lookup[s["edge"], x["start"]], x["observed"]) for s in sites for x in s["rows"]]
        ids, y = map(np.asarray, zip(*rows))
        scores = {
            name: float(abs(run.pred[0, ids] - y).sum() / y.sum())
            for name, run in experiments.items()
        }
        summary[period] = dict(breakdown(sites), initial=float(initial / y.sum()), scores=scores)
        print(period, summary[period])
    controls = read(accessibility.OUT / "prior.npz")
    audit = {
        "periods": summary,
        "stability": stability(periods["spatial-original"], periods["spatial-later"]),
        "sources": sources,
        "validation": dict(zip(controls.names, controls.scores.tolist(), strict=True)),
        "selected": [str(controls.names[controls.best[0]]), int(controls.best[1])],
        "hashes": {
            p.name: digest(p / "spatial.npz") for p in (FOLDER, accessibility.OUT, FEEDBACK)
        },
    }
    print(audit["stability"])
    report["audit"] = audit
    (CHECK / "summary.json").write_text(json.dumps(audit, allow_nan=False, indent=2))
    (CHECK / "wednesday.json").write_text(
        json.dumps(periods["wednesday"], allow_nan=False, ensure_ascii=False)
    )
    if render_dashboard:
        render(
            OUTPUT, json.dumps(report, ensure_ascii=False, allow_nan=False, separators=(",", ":"))
        )
    return report


def run(offline=False):
    accessibility.calculate()
    accessibility.train()
    operations.trial(accessibility.OUT)
    feedback()
    evaluate(offline)
