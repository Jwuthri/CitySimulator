"""Freeze mature demand before loading any post-opening gate counts."""

from pathlib import Path

import numpy as np

from ..activity.population import SEED, WEIGHT
from ..benchmark.calibrate import regression
from ..benchmark.network import features
from ..gtfs.census import digest
from ..history.calibration import design, errors, folds
from ..history.forecast import code as parent_code
from ..line11.agents import AGENTS
from ..line11.forecast import seal
from ..line11.inputs import fetch
from . import DATA, GATES, METRO, MODELS, TARGETS, TRAIN
from .economy import panel
from .experiment import Experiment
from .tickets import dates, training_counts

PROTOCOL = {
    "primary": "November 2018 mean daily validations at three new T11 gates. Compare economic with household by sum of absolute errors divided by observed total.",
    "repeat": "November 2017, same stations and forecasts. The earlier window tests ramp-up sensitivity.",
    "secondary": "Pointe du Lac, a spatial holdout on Line 8. Excluded from fitting. Open by 2016 and used as a control in earlier work.",
    "coverage": "Tuesday through Thursday, 13–30 November. Suppressed counts contribute 2.5. Require 75% of dates per gate and use reporting days only.",
    "dates": {
        str(y): sorted(d.isoformat() for d in dates(y)) for y in [2016, 2017, 2018]
    },
}


def code():
    base = Path(__file__).parent.parent
    files = [
        f"access/{k}.py"
        for k in (
            "__init__",
            "experiment",
            "network",
            "economy",
            "forecast",
            "tickets",
            "choice",
            "population",
            "routing",
            "streets",
            "latent",
        )
    ]
    files += ["access/parking.json", "access/economy2016.json", "history/score.py"]
    return {**parent_code(), **{f: digest(base / f) for f in files}}


def predict(e):
    base = panel()
    if base["month"] != "2016-10":
        raise ValueError("Check price vintage")
    states = ["before", "after"]
    nets = {k: e.services[k].net for k in states}
    if GATES.keys() & set(nets["before"].keys):
        raise ValueError("T11 project present in training")
    y = training_counts(nets["before"])
    keys = sorted(y)
    ids = [nets["before"].keys.index(k) for k in keys]
    families = np.array([k[0] for k in keys])
    observed = np.array([y[k] for k in keys])
    regions = folds(nets["before"].xy[ids])
    land = {k: features(nets[k], e.cells, AGENTS) for k in states}
    training = {}
    diagnostics = {}
    stations = {k: {"name": v} for k, v in TARGETS.items()}
    for model in MODELS:
        predictors = {}
        diagnostics[model] = {}
        for state in states:
            if model == "household":
                raw = e.plans[state].raw
                diag = e.plans[state].audit
            else:
                raw, diag = e.branch(
                    state,
                    feed=model != "access",
                    induced=model in ("induced", "economic"),
                    prices=base["values"] if model == "economic" else None,
                )
            predictors[state] = design(land[state], raw)
            diagnostics[model][state] = diag
        x = predictors["before"][:, ids]
        residual = errors(x, observed, regions)
        training[model] = {}
        for family in ("M", "S"):
            err = residual[families == family]
            training[model][family] = {
                "logRms": float(np.sqrt(np.mean(err**2))),
                "width": float(np.quantile(abs(err), 0.80)),
                "count": len(err),
            }
        fits = [regression(a, observed)[0] for a in x]
        for key in TARGETS:
            state = "before" if key == METRO else "after"
            idx = nets[state].keys.index(key)
            z = predictors[state][:, idx]
            point = float(np.mean([fit(row[None, :])[0] for row, fit in zip(z, fits)]))
            width = training[model][key[0]]["width"]
            stations[key][model] = {
                "point": point,
                "range80": (point * np.exp([-width, width])).tolist(),
            }
    summary = dict(
        e.stats,
        parkGates=int((e.spaces > 0).sum()),
        spaces=int(e.spaces.sum()),
        links=len(e.bus.departures),
        busStops=len(e.bus.xy),
        latent=len(e.plans["after"].extra[0]["mass"]),
    )
    return {
        "protocol": PROTOCOL,
        "stations": stations,
        "training": training,
        "controls": y,
        "diagnostics": diagnostics,
        "population": summary,
        "economy": base,
    }


def run(folder, weight=WEIGHT, seed=SEED):
    if folder.exists():
        raise FileExistsError("Use a new forecast folder")
    hashes = code()
    e = Experiment.build(weight, seed)
    name = "ferre-2016.zip"
    e.sources[name] = {"url": TRAIN[name], "sha256": fetch(DATA / name, TRAIN[name])}
    record = predict(e)
    record.update(seed=seed, weight=weight, code=hashes, sources=e.sources)
    if code() != hashes:
        raise ValueError("Model changed during execution")
    return e, seal(folder, record)
