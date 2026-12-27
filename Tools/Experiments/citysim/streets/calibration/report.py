"""Score frozen predictions on training sites and independent holdouts."""

import gzip
import json

import numpy as np

from ...gtfs.census import digest
from .. import ROOT
from ..routing import roads
from . import DATA
from .bus import fit_bus
from .fit import Samples, search
from .observations import DAYS, prepare


def errors(y, x):
    y, x = np.asarray(y), np.asarray(x)
    if not len(y) or x.shape != y.shape or not np.isfinite(x + y).all():
        raise ValueError("Invalid prediction series")
    residual = x - y
    return {
        "n": len(y),
        "observed": float(y.mean()),
        "predicted": float(x.mean()),
        "bias": float(residual.mean()),
        "mae": float(np.mean(abs(residual))),
        "rmse": float(np.mean(residual**2) ** 0.5),
        "wape": float(abs(residual).sum() / y.sum()) if y.sum() > 0 else None,
    }


def result(row, base, tuned, mask):
    return {key: errors(row[mask], v[mask]) for key, v in (("before", base), ("after", tuned))}


def export(folder, fit, base, tuned, bus, areas, p):
    with gzip.open(folder / "counts.json.gz") as f:
        data = json.load(f)
    items = data.pop("observations")
    s = Samples(items)
    win = fit["trials"][fit["best"]]
    profile = {
        "version": 1,
        "paths": fit["paths"],
        "cycle": 80,
        "seed": fit["seed"],
        "params": win["params"],
        "detector": win["detector"],
        "factors": bus["factors"],
        "dates": DAYS[:5],
        "bus_source": bus["source"],
        "sources": data["sources"],
    }
    np.save(folder / "areas.npy", areas)
    profile["areas_hash"] = digest(folder / "areas.npy")
    report = {
        "coverage": data,
        "dates": DAYS,
        "service": p.meta["day"],
        "bus": bus,
        "profile": profile,
        "trials": fit["trials"],
        "best": fit["best"],
        "scores": {},
    }
    # DiRIF monthly dashboard Dec 2024, p.2 red series. Approximate
    # graphical readings, used only as an external sense check.
    report["expressways"] = {
        "source": "https://www.dir.ile-de-france.developpement-durable.gouv.fr/IMG/pdf/barometre_mensuel_no28_decembre_2024_v2_.pdf#page=2",
        "year": 2024,
        "months": [1.62, 1.60, 1.70, 1.57, 1.65, 1.71, 1.44, 1.14, 1.65, 1.62, 1.65, 1.63],
        "before": fit["trials"][0]["index"],
        "after": win["index"],
    }
    places = np.array([x["department"] for x in items])
    for split in ("train", "test", "future"):
        subject = s.split == split
        city = subject & s.city
        score = {
            "paris": result(s.target, base[0], tuned[0], city),
            "congestion": result(s.labels, base[2], tuned[2], city),
            "hourly": [],
            "departments": [],
        }
        for h in range(6, 11):
            mask = city & (s.h == h)
            score["hourly"].append(
                {
                    "hour": h,
                    "volumes": result(s.target, base[0], tuned[0], mask),
                    "congestion": result(s.labels, base[2], tuned[2], mask),
                }
            )
        if split != "future":
            score["suburbs"] = result(s.target, base[0], tuned[0], subject & ~s.city)
            for k in sorted(set(places) - {"75"}):
                mask = subject & (places == k)
                if mask.any():
                    score["departments"].append(
                        dict(department=str(k), **result(s.target, base[0], tuned[0], mask))
                    )
            values = np.asarray(
                [
                    [r[k] for k in ("observed", "before", "after")]
                    for r in bus["rows"]
                    if r["split"] == split
                ]
            )
            score["bus"] = result(*values.T, np.ones(len(values), bool))
        report["scores"][split] = score

    # Individual rows are retained for reproducible diagnostics. Send only
    # compact site aggregates to the browser.
    r = roads()
    sites = {}
    for i, o in enumerate(items):
        for name, values in (("before", base), ("after", tuned)):
            o[name] = float(values[0, i])
            o[name + "_queue"] = float(values[1, i])
            o[name + "_risk"] = float(values[2, i]) if s.city[i] else None
        if o["split"] != "test":
            continue
        loc = o["site"]
        if loc not in sites:
            edge = o["edge"]
            sites[loc] = {
                "id": loc,
                "label": o["label"],
                "department": o["department"],
                "edge": edge,
                "way": int(r.way[edge]),
                "position": r.pos[r.dst[edge]].tolist(),
                "gap": o["gap"],
                "values": [],
            }
        sites[loc]["values"].append(
            [
                o["day"],
                o["start"],
                o["end"],
                o["observed"],
                o["before"],
                o["after"],
                o["jam"],
                o["after_risk"],
            ]
        )
    with gzip.open(folder / "predictions.json.gz", "wt") as f:
        json.dump(items, f, ensure_ascii=False, allow_nan=False)
    for site in sites.values():
        site["values"].sort()
        a = np.array([x[3:6] for x in site["values"]])
        site["means"] = a.mean(0).tolist()
    report["sites"] = list(sites.values())
    for name, value in (("profile", profile), ("report", report)):
        part = folder / (name + ".tmp")
        part.write_text(json.dumps(value, ensure_ascii=False, allow_nan=False))
        part.replace(folder / (name + ".json"))
    return report


def calibrate(n, p, folder=DATA, workers=2, offline=False, observed_bus=None):
    if not 1 <= workers <= 6:
        raise ValueError("Use 1 to 6 concurrent assignments")
    paths = json.loads((ROOT / "paths.json").read_text())
    if p.meta["timetable"] != n.meta["sha256"]:
        raise ValueError("Rebuild the morning plans for this timetable")
    if (
        paths["plan"] != p.meta["plan_hash"]
        or paths["graph"] != p.meta["graph_hash"]
        or paths["road"] != json.loads((ROOT / "roads.json").read_text())["sha256"]
    ):
        raise ValueError("Rebuild paths for this morning and timetable")
    coverage = prepare(roads(), folder, offline)
    print("Matching", len(coverage["observations"]), "measurements", flush=True)
    bus, areas = fit_bus(n, p, observed_bus)
    fit, base, tuned = search(folder, workers)
    return export(folder, fit, base, tuned, bus, areas, p)


def dashboard(root, timetable):
    artifact = root / "calibration/report.json"
    if not artifact.is_file():
        raise ValueError("Run python3 -m citysim.streets calibrate to generate the comparison.")
    data = json.loads(artifact.read_text())
    paths = data["profile"]["paths"]
    street = root / "streets"
    morning = root / "morning.npz"
    if not all(x.is_file() for x in (morning, street / "paths.json", street / "roads.json")):
        raise ValueError("Missing morning or street data. Rebuild before calibrating.")
    with np.load(morning, allow_pickle=False) as plans:
        meta = json.loads(str(plans["meta"]))
    if (
        meta["timetable"] != timetable
        or paths["graph"] != meta["graph_hash"]
        # Older plans compute this hash on full load only.
        or ("plan_hash" in meta and paths["plan"] != meta["plan_hash"])
        or paths["road"] != json.loads((street / "roads.json").read_text())["sha256"]
        or paths != json.loads((street / "paths.json").read_text())
    ):
        raise ValueError("The network changed. Run calibration again.")
    impact = root / "streets/impact/report.json"
    run = root / "streets/calibrated/report.json"
    if impact.is_file() and run.is_file():
        before, after = [json.loads(x.read_text()) for x in (impact, run)]
        if (
            before["timetable"] == after["timetable"] == timetable
            and before["paths"] == after["paths"] == paths
            and before["cycle"] == after["cycle"] == data["profile"]["cycle"]
            and after.get("calibration") == data["profile"]
            and before["day"] == after["day"]
            and before["added_car_trips"] == after["added_car_trips"]
        ):
            data["experiment"] = [
                {
                    k: d[k]
                    for k in (
                        "added_car_trips",
                        "background",
                        "seconds",
                        "late_trips",
                        "before",
                        "after",
                    )
                }
                for d in (before, after)
            ]
    return data
