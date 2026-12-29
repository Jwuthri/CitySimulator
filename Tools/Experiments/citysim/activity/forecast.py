"""Paired locked forecasts. No held-out files or post-opening ticket labels."""

import json
from pathlib import Path
from statistics import NormalDist

import numpy as np

from ..benchmark.calibrate import regional, regression
from ..benchmark.network import features
from ..gtfs import compile_feed
from ..gtfs.census import digest
from ..line11 import BEFORE
from ..line11.agents import AGENTS
from ..line11.forecast import seal
from ..line11.inputs import fetch, sample_days
from . import PURPOSES, SHARED, SOURCES, TARGETS, archive
from .population import SEED, WEIGHT, describe, simulate
from .rail import allocate, networks
from .tickets import validations


def prepare():
    provenance = {
        name: {"url": url, "sha256": fetch(archive(name), url)}
        for name, url in SOURCES.items()
    }
    network = SHARED / "network"
    if not network.exists():
        compile_feed(archive("paris-2023.zip"), network)
    if (
        json.loads((network / "manifest.json").read_text())["sha256"]
        != provenance["paris-2023.zip"]["sha256"]
    ):
        raise ValueError("Mismatched timetable")
    return provenance


def area(op, net, label, zone):
    family = {"800": "S", "810": "R", "100": "M"}.get(op)
    if family and zone.isdigit() and (op != "100" or net == "110"):
        return family + zone


def exposures(entries):
    # Add linked journeys to exactly the same land-use and service predictors.
    trips = entries.sum(2)
    return np.log(
        100
        + np.column_stack(
            [
                trips.sum(1),
                trips[:, 0],
                trips[:, 1],
                trips[:, 2],
                trips[:, 3:].sum(1),
                entries[:, :, 7:10].sum((1, 2)),
                entries[:, :, 16:20].sum((1, 2)),
            ]
        )
    )


def timing(pre, post, training, prior, future):
    # The existing benchmark predicts daily entries only. Give its timing
    # comparator a fixed 2021 profile from established outlying Métro gates.
    keep = [
        i
        for i, k in enumerate(pre.keys)
        if k.startswith("M")
        and k in training
        and training[k]["actual"] > 100
        and pre.departures[i] >= 20
    ]
    observed = np.array([training[pre.keys[i]]["hours"] for i in keep])
    base = observed[pre.distance[keep] >= 5].mean(0)

    def shape(a):
        hours = a.sum(1)
        smooth = 0.5 * hours + 0.25 * (np.roll(hours, 1, 1) + np.roll(hours, -1, 1))
        return smooth / (1 + hours.sum(1, keepdims=True))

    before, after = shape(prior), shape(future)
    design, query = exposures(prior), exposures(future)
    # Learn survey-to-gate time corrections separately at each local hour.
    fitted = []
    for h in range(24):
        fit, _ = regression(
            np.column_stack([design, before[:, h], pre.distance])[keep],
            observed[:, h] + 0.001,
        )
        fitted.append(
            np.maximum(
                0, fit(np.column_stack([query, after[:, h], post.distance])) - 0.001
            )
        )
    hourly = np.column_stack(fitted)
    return base, hourly / hourly.sum(1, keepdims=True)


def fit(pre, post, cells, training, prior, future):
    if set(training) & set(TARGETS):
        raise ValueError("Target labels in training data")
    counts = {key: v["actual"] for key, v in training.items()}
    # regional() names its pre-intervention slot 2023. Only the 2021 records
    # and the cut network enter that slot here. Neither model loads 2023 counts.
    nets = {2023: pre, 2024: post}
    x = {k: features(net, cells, AGENTS) for k, net in nets.items()}
    z = {}
    for k, a in [(2023, prior), (2024, future)]:
        extra = exposures(a)
        z[k] = np.concatenate(
            [x[k], np.broadcast_to(extra, (len(AGENTS), *extra.shape))], axis=2
        )
    base, base_info = regional(nets, x, counts)
    activity, act_info = regional(nets, z, counts)
    adopters = np.array([a["adoption"] for a in AGENTS])
    typical, hours = timing(pre, post, training, prior, future)
    stations = {}
    for key, (line, name) in TARGETS.items():
        i = post.keys.index(key)
        row = {
            "line": line,
            "name": name,
            "trains": int(post.service[line, key]),
            "mix": (future[i].sum(1) / future[i].sum()).tolist(),
        }
        for model, means, info, profile in [
            ("current", base, base_info, typical),
            ("activity", activity, act_info, hours[i]),
        ]:
            value = float(np.mean(adopters * means[2024][key]))
            sigma = info["log_rms"]["M"]
            ranges = {
                str(level): (
                    value
                    * np.exp(
                        np.array([-1, 1])
                        * sigma
                        * NormalDist().inv_cdf(0.5 + level / 200)
                    )
                ).tolist()
                for level in (80, 95)
            }
            row[model] = {"daily": value, "ranges": ranges, "hours": profile.tolist()}
        stations[key] = row
    return stations, {"current": base_info, "activity": act_info}


def run(folder, weight=WEIGHT, seed=SEED):
    if folder.exists():
        raise FileExistsError("Use a fresh forecast directory")
    sources = prepare()
    training = validations(archive("ferre-2021.zip"), 2021, area)
    population, stats, cells = simulate(weight, seed)
    before, after = networks()
    prior = allocate(population, before)
    future = allocate(population, after)
    stations, training_stats = fit(
        before.net, after.net, cells, training, prior, future
    )
    root = Path(__file__).parent.parent
    files = [
        "activity/" + f + ".py"
        for f in ("__init__", "forecast", "population", "rail", "sources", "tickets")
    ]
    files += [
        "benchmark/calibrate.py",
        "benchmark/network.py",
        "line11/agents.py",
        "line11/inputs.py",
        "gtfs/census.py",
        "gtfs/network.py",
    ]
    record = {
        "version": 1,
        "sources": sources,
        "code": {f: digest(root / f) for f in files},
        "timetable": BEFORE,
        "training": training_stats,
        "train_days": sample_days(2021),
        "test_days": sample_days(2022),
        "primary": "Sum of absolute errors over four station daily means divided by sum of observed daily means",
        "secondary": "Mean across stations of half the absolute hourly share differences summed over 24 hours, S2 JOHV",
        "purposes": PURPOSES,
        "population": stats,
        "regions": describe(population),
        "stations": stations,
    }
    sha = seal(folder, record)
    np.savez_compressed(folder / "population.npz", **population)
    return record, sha
