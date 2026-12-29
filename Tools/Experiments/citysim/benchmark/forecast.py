"""Build both forecasts in one step. No access to held-out ticket records."""

import argparse
import json
from pathlib import Path

import numpy as np

from ..gtfs import compile_feed
from ..gtfs.census import DATA, MOBILITY, digest
from ..gtfs.census import SOURCES as CENSUS
from ..line11 import BEFORE, SOURCES
from ..line11 import ROOT as OLD
from ..line11.agents import AGENTS
from ..line11.forecast import load, seal
from ..line11.inputs import fetch, sample_days
from . import CALIBRATION, MODEL, ROOT, SCHEDULES, SHARED, TESTS, YEARS, targets
from .calibrate import (
    AIR_TRAFFIC,
    DRAWS,
    LEVELS,
    SEED,
    calibrate,
    inputs,
    predict,
    regional,
    uncertainty,
)
from .geography import population
from .network import baseline, features, network


def training():
    ref = Path(__file__).parent.parent / "line11/reference"
    run, sha = load(ref)
    records = json.loads((ref / "outcomes.json").read_text())
    if records["forecast"] != sha or set(run["new"]) != set(CALIBRATION.values()):
        raise ValueError("Line 11 reference mismatch")
    only = {}
    for y in YEARS:
        if run["dates"][str(y)] != sample_days(y):
            raise ValueError("Line 11 sample changed")
        only[y] = {
            k: records["years"][str(y)]["actual"][name]
            for k, name in CALIBRATION.items()
        }
    return only, sha, digest(ref / "outcomes.json")


def prepare():
    files = {
        "paris-2023.zip": (OLD / "raw/paris-2023.zip", SOURCES["paris-2023.zip"]),
        "grid.zip": (OLD / "raw/grid.zip", SOURCES["grid.zip"]),
        MOBILITY: (DATA / MOBILITY, CENSUS[MOBILITY]),
        "ferre-2023.zip": (OLD / "raw/ferre-2023.zip", SOURCES["ferre-2023.zip"]),
    }
    for year, (_, url) in SCHEDULES.items():
        files[f"service-{year}.zip"] = (ROOT / f"service-{year}.zip", url)
    manifest = {
        k: {"url": url, "sha256": fetch(path, url)} for k, (path, url) in files.items()
    }
    service = {2023: (BEFORE, OLD / "network", "paris-2023.zip")}
    service.update(
        {
            y: (d, ROOT / f"service-{y}", f"service-{y}.zip")
            for y, (d, _) in SCHEDULES.items()
        }
    )
    for day, path, key in service.values():
        if not path.exists():
            compile_feed(files[key][0], path)
        if (
            json.loads((path / "manifest.json").read_text())["sha256"]
            != manifest[key]["sha256"]
        ):
            raise ValueError("Recompile changed schedule " + key)
    return manifest, service


def fit_model(training, networks, mean, counts):
    records = []
    raw = []
    design = []
    for year in YEARS:
        for key, name in CALIBRATION.items():
            old, p, x = inputs(networks[year], mean, counts, key, year)
            if old or key in counts:
                raise ValueError("Line 11 needs a new station")
            raw.append(p)
            design.append(x)
            records.append(
                {
                    "year": year,
                    "key": key,
                    "name": name,
                    "actual": training[year][key],
                    "raw": float(p.mean()),
                }
            )
    model = calibrate(
        [r["key"] for r in records],
        np.stack(design),
        np.stack(raw),
        np.array([r["actual"] for r in records]),
    )
    model["records"] = records
    return model


def build():
    training_data, ref_sha, obs_sha = training()
    manifest, service = prepare()
    cells = population()
    counts = baseline()
    nets = {}
    matrices = {}
    for year, (day, path, _) in service.items():
        print("Simulating scheduled access on", day, flush=True)
        nets[year] = network(path, day)
        matrices[year] = features(nets[year], cells, AGENTS)
    mean, prior = regional(nets, matrices, counts)
    model = fit_model(training_data, nets, mean, counts)
    projects = {}
    for project in TESTS:
        runs = {}
        for y in YEARS:
            rows = []
            for k, name in targets(project, y).items():
                if (k in counts) != (k in SHARED):
                    raise ValueError(f"Unexpected 2023 coverage for {k}")
                row = predict(nets[y], mean, counts, model, prior, k, y)
                rows.append(dict(name=name, **row))
            total = uncertainty(rows, SEED + y)
            runs[str(y)] = {"rows": rows, "total": total}
        projects[project] = runs
    folder = Path(__file__).parent
    code = {
        k: digest(folder / k)
        for k in [
            "__init__.py",
            "network.py",
            "geography.py",
            "calibrate.py",
            "forecast.py",
            "../line11/agents.py",
            "../line11/forecast.py",
            "../line11/inputs.py",
            "../gtfs/network.py",
            "../gtfs/census.py",
            "../gtfs/importer.py",
        ]
    }
    return {
        "version": 1,
        "projects": projects,
        "training": ref_sha,
        "training_file": obs_sha,
        "files": manifest,
        "code": code,
        "days": {str(y): sample_days(y) for y in service},
        "service": {str(y): v[0] for y, v in service.items()},
        "airport": AIR_TRAFFIC,
        "agents": AGENTS,
        "model": model,
        "prior": prior,
        "cells": len(cells),
        "residents": float(cells[:, 4].sum()),
        "draws": DRAWS,
        "seed": SEED,
        "levels": LEVELS,
        "protocol": "Daily mean by operator family (100/110 for Métro, 800 for SNCF) and station area. Include all pre-existing services in the same family. Full-day coverage required. Station WAPE, signed bias and 80/95% coverage. No missing-as-zero or incomplete totals.",
    }


def run(folder):
    if folder.exists():
        raise FileExistsError("Select an unused forecast directory")
    data = build()
    sha = seal(folder, data)
    print("Both projects locked", sha)
    for project, years in data["projects"].items():
        for y, result in years.items():
            item = result["total"]
            print(
                project,
                y,
                round(item["predictions"][MODEL]),
                [round(n) for n in item["ranges"][MODEL]["80"]],
            )
    return sha


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--folder", type=Path, default=ROOT / "study")
    run(parser.parse_args().folder)
