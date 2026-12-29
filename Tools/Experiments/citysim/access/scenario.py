"""Run contemporary price and employment stress tests after sealing. Never fit to outcomes."""

import numpy as np

from ..gtfs.census import digest
from ..line11.forecast import canonical, load
from .economy import BASE, budget, panel
from .routing import pairs


def stress(experiment, now):
    base = panel()
    values = now["values"]
    day = experiment.plans["after"].day
    first = pairs(day)[0]
    who = day["household"][day["person"][first]]

    def case(label, prices, exposure=0):
        _, info = experiment.branch(prices=prices, exposure=exposure)
        free, _ = budget(
            day["income"][who],
            day["poverty"][who],
            day["owners"][who],
            base,
            prices,
            exposure,
        )
        quantiles = np.percentile(free, [10, 50, 90]).tolist()
        return {
            "label": label,
            "prices": prices,
            "exposure": exposure,
            "pockets": quantiles,
            "info": info,
        }

    def shock(**changes):
        return {**values, **{k: values[k] * v for k, v in changes.items()}}

    return {
        "historic": case("2016 economy", base["values"]),
        "today": case(now["month"] + " economy", values),
        "rent": case("Rent +10%", shock(rent=1.10)),
        "energy": case("Energy +20%", shock(energy=1.20)),
        "fuel": case("Fuel +20%", shock(petrol=1.20, diesel=1.20)),
        "food": case("Food +10%", shock(food=1.10)),
        "pass": case("Pass −25%", shock(**{"pass": 0.75})),
        "pay": case("Wage index +5%", shock(wage=1.05)),
        "jobs": case(
            "Unemployment +2 pp", {**values, "unemployment": values["unemployment"] + 2}
        ),
        "exposed": case("Equity exposure", values, 1),
        "market": case("CAC 40 −30%", shock(cac=0.7), 1),
    }


def save(folder, experiment, source=BASE / "economy2026.json"):
    r, sha = load(folder)
    if (
        r["population"]["agents"] != experiment.stats["agents"]
        or experiment.sources != r["sources"]
    ):
        raise ValueError("Check experiment identity")
    now = panel(source)
    data = {
        "forecast": sha,
        "sha256": digest(source),
        "current": now,
        "cases": stress(experiment, now),
    }
    path = folder / "scenarios.json"
    raw = canonical(data)
    if not path.exists():
        with path.open("xb") as f:
            f.write(raw)
    elif raw != path.read_bytes():
        raise ValueError("Existing scenarios differ")
    return data
