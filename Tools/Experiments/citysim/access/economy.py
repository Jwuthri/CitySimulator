"""Convert observed prices and area incomes into explicit scenario assumptions."""

import json
from pathlib import Path

import numpy as np

BASE = Path(__file__).parent
HISTORICAL = BASE / "economy2016.json"


def panel(source=HISTORICAL):
    record = json.loads(source.read_bytes())
    validate(record["values"])
    return record


def validate(values):
    if (
        any(
            not np.isfinite(v) or v <= 0
            for k, v in values.items()
            if k != "unemployment"
        )
        or not 0 <= values["unemployment"] < 100
    ):
        raise ValueError("Invalid price, wage or unemployment")


def budget(income, poverty, owners, baseline, values, market_exposure=0):
    """Local monthly living standard per consumption unit. National price changes.
    Essential shares, wage pass-through and spending response are assumptions.
    """
    validate(values)
    if not 0 <= market_exposure <= 3:
        raise ValueError("Market exposure must be in [0,3]")
    start = baseline["previous"]
    relative = {k: values[k] / v for k, v in start.items()}
    living = np.clip(income, 500, 10000)
    poverty = np.clip(poverty, 0, 1)
    rent_share = 0.21 + 0.10 * (1 - np.clip(owners, 0, 1)) + 0.05 * poverty
    food = 0.14 + 0.08 * poverty
    energy = 0.065 + 0.025 * poverty
    expenses = (
        rent_share * relative["rent"]
        + food * relative["food"]
        + energy * relative["energy"]
    )
    # Minimum wage index is a wage-growth proxy. Equity exposure is opt-in
    # in units of annual income, with 3% pass-through of cumulative gains.
    earnings = relative["wage"] + 0.03 * market_exposure * (relative["cac"] - 1)
    free = np.maximum(100, living * (earnings - expenses))
    initial = living * (1 - rent_share - food - energy)
    volume = np.clip(free / (initial * relative["prices"]), 0.35, 1.8)
    return free, volume


def costs(day, tour, base, values, market_exposure=0):
    a, _b = tour
    person = day["person"][a]
    head = day["household"][person]
    purpose = day["purpose"][a]
    discretionary = np.isin(purpose, [3, 5, 6, 8, 9])
    free, volume = budget(
        day["income"][head],
        day["poverty"][head],
        day["owners"][head],
        base,
        values,
        market_exposure,
    )
    historic = base["values"]
    fuel = 0.5 * (
        values["diesel"] / historic["diesel"] + values["petrol"] / historic["petrol"]
    )
    # A regular commuter pays an amortised pass. The outside option incurs
    # fuel and non-fuel car costs only if the tour uses a vehicle.
    km = np.linalg.norm(day["destination"][a] - day["home"][person], axis=1) * 0.00125
    rail = np.where(
        purpose == 1, values["pass"] * 0.5 / 42, 1.9 * values["rail"] / historic["rail"]
    )
    road = km * (0.08 * fuel + 0.06 * values["prices"] / historic["prices"])
    incumbent = day["mode"][a]
    alternative = np.where(incumbent == 2, road, np.where(incumbent == 3, rail, 0.0))
    # Translate money to generalised minutes, with stronger effects where
    # remaining income is low. The rail diary prior already captures fares.
    tradeoff = (rail - alternative) * np.clip(6000 / free, 2, 14)
    tradeoff[incumbent == 4] = 0
    work = (100 - values["unemployment"]) / (100 - historic["unemployment"])
    demand = np.where(purpose == 1, work, np.where(discretionary, volume**0.55, 1))
    return tradeoff, demand, free
