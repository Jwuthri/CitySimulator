"""Forecast both extensions without opening any validation archives."""

import json
from pathlib import Path
from urllib.request import urlopen

import numpy as np

from ..activity import SHARED, SOURCES, archive
from ..activity.population import SEED, WEIGHT
from ..benchmark.calibrate import regression
from ..benchmark.network import features
from ..gtfs import compile_feed
from ..gtfs.census import digest
from ..line11 import BEFORE
from ..line11.agents import AGENTS
from ..line11.forecast import seal
from ..line11.inputs import fetch
from ..streets import importer
from ..tours.simulate import entries
from . import DATA, GATES, YEARS
from .calibration import allocate, alternatives, balance, design, errors, fit, folds
from .demand import SURVEY, reconstruct, vehicles
from .network import match, services
from .simulation import current, scenarios

TRAIN = {
    "train.json": (
        "https://raw.githubusercontent.com/datapublica/ratp-trafic-map/1fb25932d561d9a8363d62f2225ea3aada64ab33/ratp.json",
        "e9039f17a2bdd06afe9b6657cbe21df8faf3ff95b1296ae5d7f898a90ca0ae3d",
    ),
    "cells.zip": (
        "https://www.insee.fr/fr/statistiques/fichier/2520034/200m-carreaux-metropole.zip",
        "c18053a485aa9dfef9c76ffea28bb8b347b4cf3fd7ed5ce20edc7ef8454f12ae",
    ),
    "commuters.zip": (
        "https://www.insee.fr/fr/statistiques/fichier/2022113/base-texte-flux-mobilite-domicile-lieu-travail-2011.zip",
        "d972101b3df7a48e07004283c296587ddea974553c32a8ee6e70c4c227c12a91",
    ),
}
SHARED_FILES = ("emp.zip", "bpe.zip", "mob.zip", "grid.zip", "paris-2023.zip")
PROTOCOL = {
    "years": list(YEARS),
    "primary": "2015 station WAPE of entries per 100,000 matched older Métro entries, household vs calibrated. Lower is better.",
    "repeat": "Repeat fixed mature-year predictions in 2016. Same stations. No refitting.",
    "coverage": "For each year, average daily validations over reporting dates per station. Require 90% of archive Métro dates per gate and at least 240 matched controls. Use exactly those controls in both denominators. Suppressed <5 counts contribute 2.5.",
    "denominator": "Forecast in 2011 annual entry equivalents divided by 2011 control entries. Observed validations divided by same-year control validations.",
}


def prepare():
    DATA.mkdir(parents=True, exist_ok=True)
    sources = {}
    for name, (url, expected) in TRAIN.items():
        path = DATA / name
        if name.endswith(".zip"):
            fetch(path, url)
        elif not path.exists():
            with urlopen(url, timeout=90) as stream:
                body = stream.read()
            json.loads(body)
            path.write_bytes(body)
        if digest(path) != expected:
            raise ValueError(f"Changed historical source {name}")
        sources[name] = {"url": url, "sha256": expected}
    for name in SHARED_FILES:
        sources[name] = {
            "url": SOURCES[name],
            "sha256": fetch(archive(name), SOURCES[name]),
        }
    timetable = SHARED / "network"
    if not timetable.exists():
        compile_feed(archive("paris-2023.zip"), timetable)
    if (
        json.loads((timetable / "manifest.json").read_bytes())["sha256"]
        != sources["paris-2023.zip"]["sha256"]
    ):
        raise ValueError("Mismatched timetable")
    roads = importer.ROOT / "roads.npz"
    if not roads.exists():
        importer.compile_roads(importer.fetch())
    sources["roads.npz"] = {"url": importer.URL, "sha256": digest(roads)}
    sources["EGT"] = {"url": SURVEY, "pages": [2, 3, 14]}
    return sources


def code():
    base = Path(__file__).parent.parent
    files = {
        "history": "__init__ forecast simulation calibration network demand",
        "activity": "__init__ population sources rail forecast timeline",
        "tours": "__init__ destinations households simulate travel",
        "benchmark": "calibrate network",
        "line11": "__init__ agents forecast inputs",
        "gtfs": "census importer network",
        "streets": "importer",
    }
    return {
        file: digest(base / file)
        for pkg, names in files.items()
        for name in names.split()
        if (file := f"{pkg}/{name}.py")
    }


def forecast(nets, controls, baseline, historical, days):
    pre = nets["train"].net
    post = nets["after"].net
    if controls.keys() & GATES.keys() or set(pre.keys) & GATES.keys():
        raise ValueError("Holdouts cannot appear in training")
    keys = sorted(controls)
    ids = np.array([pre.keys.index(k) for k in keys])
    predict_ids = [post.keys.index(k) for k in GATES]
    y = np.array([controls[k]["annual"] for k in keys], float)
    sector = folds(pre.xy[ids])
    predictions = {k: {"name": name, "line": line} for k, (line, name) in GATES.items()}
    training = {}

    def evaluate(model, land, demand):
        x = design(land["train"], demand.get("train"))[:, ids]
        z = design(land["after"], demand.get("after"))[:, predict_ids]
        err = errors(x, y, sector)
        width = float(np.quantile(abs(err), 0.8))
        training[model] = {"logRms": float(np.sqrt(np.mean(err**2))), "width": width}
        estimate = np.mean([regression(a, y)[0](b) for a, b in zip(x, z)], axis=0)
        for key, value in zip(GATES, estimate):
            predictions[key][model] = {
                "annual": float(value),
                "range80": (value * np.exp([-width, width])).tolist(),
            }

    def predictors(cells):
        return {k: features(s.net, cells, AGENTS) for k, s in nets.items()}

    modern, prior, previous = baseline
    land = predictors(modern)
    evaluate("regional", land, {})
    evaluate("household", land, prior)
    stats, cells = historical
    land = predictors(cells)
    raw, calibrated = {}, {}
    for state, day, travel, audit in days:
        stats[state] = audit
        raw[state] = entries(day, travel)
        if state == "train":
            mass, regions = balance(day)
            options = alternatives(day, travel, mass)
            params, trials = fit(options, land["train"], ids, y, sector)
        else:
            options = alternatives(day, travel, mass)
        calibrated[state] = allocate(options, *params)
    evaluate("history", land, raw)
    evaluate("calibrated", land, calibrated)
    return {
        "stations": predictions,
        "controls": controls,
        "training": training,
        "previous": previous,
        "population": stats,
        "calibration": {
            "regions": regions,
            "parameters": params,
            "trials": trials,
            "folds": np.bincount(sector).tolist(),
        },
    }


def run(folder, weight=WEIGHT, seed=SEED):
    if folder.exists():
        raise FileExistsError("Choose a new study folder")
    if type(weight) is not int or weight < 1:
        raise ValueError("Invalid weight")
    sources = prepare()
    hashes = code()
    nets = services()
    controls = match(nets["train"].net)
    baseline = current(nets, weight, seed)
    p, stats, cells = reconstruct(weight, seed)
    result = forecast(
        nets, controls, baseline, (stats, cells), scenarios(p, nets, seed, vehicles)
    )
    result.update(
        version=1,
        protocol=PROTOCOL,
        code=hashes,
        sources=sources,
        timetable=BEFORE,
        seed=seed,
        weight=weight,
    )
    if hashes != code():
        raise ValueError("Model files changed during run")
    return result, seal(folder, result)
