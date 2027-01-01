"""Run a paired traffic replay without modifying the original calibration."""

import gzip
import json
from concurrent.futures import ThreadPoolExecutor

import numpy as np

from ...gtfs.census import digest
from .. import ROOT
from ..routing import roads
from ..traffic import read
from . import DATA
from .fit import Samples, evaluate
from .local import OUTPUT, diversify, extend, prepare


def candidates(params):
    yield params
    for extra, diary, service in (
        (0.3, 0.15, 0.15),
        (0.45, 0.15, 0.15),
        (0.45, 0.15, 0.30),
        (0.45, 0, 0.45),
        (0.6, 0.15, 0.15),
        (0.6, 0.15, 0.30),
        (0.6, 0, 0.45),
        (0.6, 0.15, 0.45),
    ):
        yield dict(params, extra=extra, diary=diary, service=service)


def run(folder=OUTPUT, workers=2):
    if folder.resolve() in (DATA.resolve(), ROOT.resolve()):
        raise ValueError("Use a separate accuracy output directory")
    path = folder / "journeys.npz"
    if not path.exists():
        prepare(folder, workers)
    meta = json.loads((ROOT / "paths.json").read_text())
    cfg = json.loads((DATA / "profile.json").read_text())
    if (
        cfg["paths"] != meta
        or meta["road"] != json.loads((ROOT / "roads.json").read_text())["sha256"]
    ):
        raise ValueError("Recalibrate the street network first")
    with gzip.open(DATA / "predictions.json.gz") as f:
        items = json.load(f)
    s = Samples(items)
    r = roads()
    names = json.loads((ROOT / "names.json").read_text())
    ring = np.array(["périphérique" in x.casefold() for x in names])[r.label]
    r.major = np.isin(r.kind, [0, 1, 5, 6]) & ~ring
    d = read(ROOT / "driving.npz")
    extend(d, path, meta, len(r.src))
    with ThreadPoolExecutor(workers) as pool:
        results = list(
            pool.map(lambda z: evaluate(z, r, d, s, meta["weight"]), candidates(cfg["params"]))
        )
    trials = [t for t, _ in results]
    best = min(range(len(trials)), key=lambda k: trials[k]["score"])
    if not np.array_equal(results[0][1][0], [x["after"] for x in items]):
        raise ValueError("Baseline does not reproduce the fitted counts")
    if best:
        # Paired sensitivity check at identical volumes and departures.
        alternate = folder / "balanced.npz"
        if not alternate.exists():
            diversify(folder, workers)
        other = read(ROOT / "driving.npz")
        extend(other, alternate, meta, len(r.src))
        if (
            d.local.split != other.local.split
            or not np.array_equal(d.local.depart, other.local.depart)
            or str(d.local.sources) != str(other.local.sources)
        ):
            raise ValueError("Local demand changed. Rebuild the second assignment.")
        trial, pred = evaluate(trials[best]["params"], r, other, s, meta["weight"])
        trial["balanced"] = True
        results.append((trial, pred))
        if trial["score"] < trials[best]["score"]:
            best = len(results) - 1
            d = other
    print("Training winner", best, results[best][0], flush=True)
    return items, results, best, r, d, cfg


def connected(r):
    from scipy.sparse import csr_matrix
    from scipy.sparse.csgraph import connected_components

    ok = r.lanes > r.bus
    graph = csr_matrix((np.ones(ok.sum()), (r.src[ok], r.dst[ok])), shape=(len(r.node),) * 2)
    _, labels = connected_components(graph, connection="strong")
    main = labels == np.bincount(labels).argmax()
    return main[r.src] & main[r.dst]


def summarize(rows):
    from .report import errors

    observed = [x["observed"] for x in rows]
    return {key: errors(observed, [x[key] for x in rows]) for key in ("baseline", "local")}


def interval(sites, r):
    """Paired resampling keeps nearby links, both dates and repeated readings together."""
    from collections import defaultdict

    from ...gtfs.census import project
    from .fit import SEED

    cells = defaultdict(lambda: np.zeros(3))
    for site in sites:
        block = tuple(project(r.pos[r.dst[site["edge"]]]) // 2000)
        for row in site["rows"]:
            y = row["observed"]
            cells[block] += [abs(y - row["baseline"]), abs(y - row["local"]), y]
    a = np.array(list(cells.values()))
    rng = np.random.default_rng(SEED)
    totals = a[rng.integers(len(a), size=(10000, len(a)))].sum(axis=1)
    valid = totals[totals[:, 2] > 0]
    if not len(valid):
        return None
    gains = 100 * (valid[:, 0] - valid[:, 1]) / valid[:, 2]
    return {"blocks": len(a), "points": np.percentile(gains, [2.5, 97.5]).tolist()}


def build_report(items, results, best, r, d):
    from ..routing import count_flow

    main = connected(r)
    names = json.loads((ROOT / "names.json").read_text())
    flow = np.zeros(len(r.src))
    count_flow(d.path, d.ptr, d.row[: len(d.depart)], flow, 1)
    sites = {}
    for i, item in enumerate(items):
        if item["split"] != "test":
            continue
        e = item["edge"]
        site = sites.setdefault(
            (item["site"], e),
            {
                "id": item["site"],
                "label": item["label"],
                "department": item["department"],
                "edge": e,
                "street": names[r.label[e]],
                "gap": item["gap"],
                "way": int(r.way[e]),
                "connected": bool(main[e]),
                "routes": int(flow[e]),
                "rows": [],
            },
        )
        row = {k: item[k] for k in ("observed", "day", "start", "end", "jam")}
        for k, j in (("baseline", 0), ("local", best)):
            row[k] = float(results[j][1][0, i])
            if item["jam"] is not None:
                row[k + "_risk"] = float(results[j][1][2, i])
        site["rows"].append(row)
    paris = [s for s in sites.values() if s["department"] == "75"]
    city = [x for s in paris for x in s["rows"]]
    suburbs = [x for s in sites.values() if s["department"] != "75" for x in s["rows"]]

    def score(key):
        return {
            "silent": sum(
                all(x[key] == 0 for x in s["rows"]) and any(x["observed"] for x in s["rows"])
                for s in paris
            ),
            "brier": float(np.mean([(x[key + "_risk"] - x["jam"]) ** 2 for x in city])),
        }

    return {
        "sites": list(sites.values()),
        "intervals": {
            "Paris": interval(paris, r),
            "Suburbs": interval([s for s in sites.values() if s["department"] != "75"], r),
        },
        "paris": summarize(city),
        "suburbs": summarize(suburbs),
        "baseline": score("baseline"),
        "local": score("local"),
        "trials": [t for t, _ in results],
        "best": best,
        "sources": json.loads(str(d.local.sources)),
        "pool": [
            int(d.local.candidates),
            int(d.local.split),
            len(d.local.row) - int(d.local.split),
        ],
    }


def export(folder, items, results, best, r, d, cfg):
    import shutil

    report = build_report(items, results, best, r, d)
    if digest(DATA / "areas.npy") != cfg["areas_hash"]:
        raise ValueError("Invalid bus area file")
    profile = dict(cfg)
    if best:
        winner = report["trials"][best]
        profile.update(
            version=2,
            params=winner["params"],
            detector=winner["detector"],
            balanced=winner.get("balanced", False),
            journeys_hash=digest(
                folder / ("balanced.npz" if winner.get("balanced") else "journeys.npz")
            ),
        )
    shutil.copyfile(DATA / "areas.npy", folder / "areas.npy")
    report["profile"] = profile
    report["baseline_hash"] = digest(DATA / "predictions.json.gz")
    (folder / "profile.json").write_text(json.dumps(profile, allow_nan=False))
    payload = json.dumps(report, ensure_ascii=False, allow_nan=False, separators=(",", ":"))
    (folder / "report.json").write_text(payload)
    render(folder, payload)
    for key in ("paris", "suburbs", "baseline", "local"):
        print(key, report[key])
    print(folder / "report.html")


def render(folder, payload):
    from pathlib import Path

    template = Path(__file__).with_name("accuracy.html").read_text()
    html = template.replace("__PAYLOAD__", payload.replace("<", r"\u003c"))
    (folder / "report.tmp").write_text(html)
    (folder / "report.tmp").replace(folder / "report.html")
