"""Seal the historical comparison before opening evaluation data."""

import json

from ..access.economy import panel
from ..gtfs.census import digest
from ..line11.forecast import load, seal
from . import BASE, MODELS, YEARS, model, population, sources, supply, tickets


def code():
    paths = [
        BASE / f
        for f in (
            "__init__.py",
            "forecast.py",
            "model.py",
            "population.py",
            "supply.py",
            "sources.py",
            "tickets.py",
            "economy2023.json",
            "metrics.py",
        )
    ]
    paths += [
        BASE.parent / f
        for f in (
            "access/economy.py",
            "activity/rail.py",
            "activity/population.py",
            "activity/sources.py",
            "tours/households.py",
            "benchmark/network.py",
            "gtfs/network.py",
            "gtfs/census.py",
            "line11/inputs.py",
            "line11/forecast.py",
            "line11/__init__.py",
        )
    ]
    return {str(path.relative_to(BASE.parent)): digest(path) for path in paths}


def simulate(baseline, frozen=None):
    current = frozen is not None
    macro = panel(
        BASE.parent / "access" / "economy2026.json"
        if current
        else BASE / "economy2023.json"
    )
    matrix, data, c = sources.prepare(current, macro)
    p, stats = population.households()
    stats["fallbackZones"] = population.locate_income(p, data)
    updated, stats["work"] = population.assign_jobs(p, matrix)
    lines, trains, hashes = supply.supply()
    if current and (
        frozen["population"]["plans"] != stats["plans"] or frozen["supply"] != hashes
    ):
        raise ValueError("Changed population or service")
    factors = frozen["models"]["full"]["factors"] if current else None
    result = model.experiment(p, updated, (lines, trains), baseline, macro, c, factors)
    return {
        "models": result,
        "macro": macro,
        "controls": c,
        "population": stats,
        "supply": hashes,
        "service": [{"stops": t.stops, "trips": t.trips} for t in lines],
    }


def run(folder):
    if folder.exists():
        raise FileExistsError("Choose a new study folder")
    locked = code()
    train = tickets.read(2023)
    result = simulate(train["mean"])
    if code() != locked or list(result["models"]) != list(MODELS):
        raise ValueError("Model changed during forecast")
    result.update(
        code=locked,
        train=train,
        years=list(YEARS),
        dates={str(y): [d.isoformat() for d in tickets.days(y)] for y in YEARS},
        protocol="T3b line validations, mean of Monday through Friday daily means. Primary metric WAPE across five weekday means in November 2025. Secondary replication in 2024. Identical forecasts. Compare full with economic. No post-opening fitting.",
    )
    return result, seal(folder, result)


def latest(folder):
    frozen, sha = load(folder)
    if frozen["code"] != code():
        raise ValueError("Forecast code changed")
    result = simulate(frozen["train"]["mean"], frozen)
    result["forecast"] = sha
    with (folder / "current.json").open("w") as out:
        json.dump(result, out, allow_nan=False)
    return result
