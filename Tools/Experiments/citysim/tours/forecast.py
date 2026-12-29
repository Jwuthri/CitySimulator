"""Freeze three models on the same 2019 tickets before reading the two test windows."""

import json
from pathlib import Path
from statistics import NormalDist

import numpy as np

from ..activity import SHARED as SUPPLY
from ..activity import archive
from ..activity.forecast import area, exposures
from ..activity.population import SEED, WEIGHT, simulate
from ..activity.rail import allocate
from ..activity.tickets import validations
from ..activity.timeline import check_walks
from ..benchmark.calibrate import regional
from ..benchmark.network import features
from ..gtfs import compile_feed
from ..gtfs.census import digest
from ..line11 import BEFORE
from ..line11.agents import AGENTS
from ..line11.forecast import seal
from ..line11.inputs import fetch, sample_days
from ..streets import importer
from . import DATES, GATES, MODELS, SHARED, TRAIN, targets
from .destinations import candidates
from .households import family, reserve
from .network import services
from .simulate import adapt, audit, changes, entries, seed_day
from .travel import Roads


def prepare():
    manifest = {
        name: {"url": url, "sha256": fetch(archive(name), url)}
        for name, url in TRAIN.items()
    }
    timetable = SUPPLY / "network"
    if not timetable.exists():
        compile_feed(archive("paris-2023.zip"), timetable)
    if (
        json.loads((timetable / "manifest.json").read_bytes())["sha256"]
        != manifest["paris-2023.zip"]["sha256"]
    ):
        raise ValueError("Changed GTFS archive")
    roads = importer.ROOT / "roads.npz"
    if not roads.exists():
        importer.compile_roads(importer.fetch())
    manifest["roads.npz"] = {
        "url": importer.URL,
        "sha256": digest(roads),
        "map": json.loads((roads.parent / "roads.json").read_bytes()),
    }
    return manifest


def estimate(values, key, window, counts):
    # The benchmark's fixed input slot 2023 denotes the pre-project network.
    # Only 2019 counts enter this run. Shared gates already had Line 13 users.
    raw = np.array(values[window][key])
    if key in SHARED:
        raw -= values[2023][key]
    uptake = np.array([a["adoption"] for a in AGENTS])
    return max(0.0, counts.get(key, 0.0) + float(np.mean(raw * uptake)))


def predict(nets, cells, counts, demand):
    if (GATES.keys() & counts.keys()) != SHARED:
        raise ValueError("Check training labels")
    if GATES.keys() & set(nets["train"].keys) != SHARED:
        raise ValueError("Check cut network")
    networks = {2023: nets["train"], **{k: nets[k] for k in DATES}}
    land = {k: features(net, cells, AGENTS) for k, net in networks.items()}
    diagnostics = {}
    rows = {
        w: {
            k: {"name": GATES[k], "base": counts.get(k, 0.0), "shared": k in SHARED}
            for k in targets(w)
        }
        for w in DATES
    }
    for model in MODELS:
        design = land.copy()
        if model != "regional":
            for k, predictors in land.items():
                extra = exposures(demand[model]["train" if k == 2023 else k])
                design[k] = np.concatenate(
                    (predictors, np.broadcast_to(extra, (len(AGENTS), *extra.shape))),
                    axis=2,
                )
        values, info = regional(networks, design, counts)
        diagnostics[model] = info
        for window, gates in rows.items():
            for key, row in gates.items():
                point = estimate(values, key, window, counts)
                width = info["log_rms"]["M"] * NormalDist().inv_cdf(0.9)
                row[model] = {
                    "daily": point,
                    "range80": (point * np.exp([-width, width])).tolist(),
                }
    return rows, diagnostics


def controls(net, counts):
    # Use observed control changes only for a secondary market diagnostic.
    return {
        k: counts[k]
        for i, k in enumerate(net.keys)
        if k.startswith("M")
        and k in counts
        and counts[k] > 500
        and k not in GATES
        and net.distance[i] <= 12
        and not any(net.service.get((r, k)) for r in ("13", "14"))
    }


def simulate_all(p, seed, nets, traffic=1, iterations=2):
    roads = Roads()
    members = {**p, **family(p, seed)}
    members["slot"], blocked = reserve(members)
    options = candidates(members, seed)
    base, free = seed_day(members, options, nets["train"], roads)
    stats = {"denied": blocked, "oldWalk": check_walks(p), "free": audit(free)}
    days = {}
    demand = {"activity": {}, "household": {}}
    for k, s in nets.items():
        day, travel = adapt(
            base, free, options, s, roads, traffic=traffic, iterations=iterations
        )
        days[k] = day
        stats[k] = audit(day)
        stats[k]["effect"] = changes(days["train"] if k != "train" else free, day)
        demand["household"][k] = entries(day, travel)
        demand["activity"][k] = allocate(p, s)
    return days, demand, stats


def evidence(days):
    p = days["train"]
    keep = {
        k: p[k]
        for k in (
            "home",
            "zone",
            "age",
            "region",
            "household",
            "joint",
            "cars",
            "purpose",
            "offsets",
            "mass",
        )
    }
    for k, day in days.items():
        for field in ("mode", "depart", "arrive", "destination", "slot"):
            keep[k + "_" + field] = day[field]
    return keep


def run(folder, weight=WEIGHT, seed=SEED):
    if folder.exists():
        raise FileExistsError("Use an unused experiment folder")
    manifest = prepare()
    train = validations(archive("ferre-2019.zip"), 2019, area)
    counts = {k: v["actual"] for k, v in train.items()}
    p, stats, cells = simulate(weight, seed)
    service = services()
    days, demand, behavior = simulate_all(p, seed, service)
    nets = {k: s.net for k, s in service.items()}
    predictions, training = predict(nets, cells, counts, demand)
    files = [
        "tours/" + k + ".py"
        for k in (
            "__init__",
            "network",
            "travel",
            "simulate",
            "destinations",
            "households",
            "forecast",
        )
    ]
    files += [
        "activity/" + k + ".py"
        for k in (
            "__init__",
            "population",
            "sources",
            "tickets",
            "forecast",
            "rail",
            "timeline",
        )
    ]
    files += [
        "benchmark/calibrate.py",
        "benchmark/network.py",
        "line11/agents.py",
        "line11/inputs.py",
        "gtfs/census.py",
        "gtfs/network.py",
    ]
    root = Path(__file__).parent.parent
    result = {
        "version": 1,
        "sources": manifest,
        "timetable": BEFORE,
        "code": {f: digest(root / f) for f in files},
        "trainingDays": sample_days(2019),
        "training": training,
        "dates": DATES,
        "stations": predictions,
        "primary": "Opening window WAPE of mean daily validations across the two newly served Metro gate areas. Compare household with activity.",
        "secondary": "March WAPE for the same two stations. Shared Line 13 gates are scored separately. The control index describes the market, without changing predictions.",
        "controls": controls(nets["train"], counts),
        "population": stats,
        "behavior": behavior,
    }
    sha = seal(folder, result)
    np.savez_compressed(folder / "households.npz", **evidence(days))
    return result, sha
