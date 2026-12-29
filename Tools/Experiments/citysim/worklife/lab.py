"""Read-only current scenarios. No post-opening ticket data or recalibration."""

from functools import lru_cache

import numpy as np

from ..access.economy import panel
from ..activity.sources import facilities
from ..line11.forecast import load
from . import BASE, REFERENCE, model, population, sources, supply
from .forecast import code


def adjust_shares(original, changes):
    """Absolute budget shares. Other spending absorbs the difference."""
    if not changes.keys() <= original.keys() - {"other"}:
        raise ValueError("Unknown spending category")
    shares = {**original, **changes}
    shares["other"] = 1 - sum(v for k, v in shares.items() if k != "other")
    if not all(0 <= s <= 1 for s in shares.values()):
        raise ValueError("Invalid budget")
    return shares


def regular_mix(p, controls, regular):
    rates, growth = population.employment(p, controls)
    if regular is None:
        return rates, growth
    if not 0 <= regular <= 1:
        raise ValueError("Regular share requires a fraction from zero to one")
    workers = p["workers"]
    mass = p["mass"][workers]
    if regular == 1:
        return np.ones_like(rates), growth
    if regular == 0:
        return np.zeros_like(rates), growth
    # Cap at 100% within any department, then redistribute the residual.
    low, high = 0, 1 / rates.min()
    for _ in range(36):
        mid = (low + high) * 0.5
        if np.average(np.minimum(1, mid * rates[workers]), weights=mass) < regular:
            low = mid
        else:
            high = mid
    return np.minimum(1, high * rates), growth


class WorkLifeLab:
    """Reuse the resident panel, network and last two workplace allocations."""

    def __init__(self, folder=REFERENCE):
        frozen, self.forecast = load(folder)
        if frozen["code"] != code():
            raise ValueError("Forecast code mismatch")
        self.baseline = frozen["train"]["mean"]
        self.factors = frozen["models"]["full"]["factors"]
        self.macro = panel(BASE.parent / "access" / "economy2026.json")
        self.flows, incomes, self.controls = sources.prepare(True, self.macro)
        self.panel, stats = population.households()
        population.locate_income(self.panel, incomes)
        self.sites = facilities()
        self.destinations = {z for row in self.flows.values() for z in row}
        lines, trains, hashes = supply.supply()
        if (
            hashes != frozen["supply"]
            or stats["plans"] != frozen["population"]["plans"]
        ):
            raise ValueError("Changed population or service")
        self.network = lines, trains
        self.routing = lru_cache(maxsize=2)(self._route)

    def _route(self, items):
        matrix = self.flows
        if items:
            factors = dict(items)
            matrix = {
                origin: {zone: n * factors.get(zone, 1) for zone, n in row.items()}
                for origin, row in self.flows.items()
            }
        day, _ = population.assign_jobs(self.panel, matrix, self.sites)
        return day, model.market(day, self.network)

    def run(self, *, jobs=None, shares=None, regular=None, days=None, real_income=1.0):
        """Vary destination weights, budget shares, telework and real income.

        Jobs maps five-digit INSEE workplace codes to positive multipliers.
        Regular is a worker fraction. Days is weekly days per regular remote
        worker. Real income is a multiplier on projected purchasing power.
        """
        if not np.isfinite(real_income) or real_income <= 0:
            raise ValueError("Invalid income multiplier")
        if days is not None and not 0 <= days <= 5:
            raise ValueError("Invalid number of days")
        jobs = jobs or {}
        if any(
            z not in self.destinations or not np.isfinite(f) or f <= 0
            for z, f in jobs.items()
        ):
            raise ValueError("Invalid workplace code or multiplier")
        c = self.controls
        if shares:
            c = {**c, "shares": adjust_shares(c["shares"], shares)}
        p, routed = self.routing(tuple(sorted(jobs.items())))
        rate, growth = regular_mix(p, c, regular)
        args = model.inputs(
            p, routed, self.macro, c, rate=rate, days=days, growth=growth * real_income
        )
        result = model.estimate(args, self.baseline, self.factors)
        return {
            **result,
            "forecast": self.forecast,
            "scenario": {
                "jobs": jobs,
                "shares": shares or {},
                "regular": c["remote"] if regular is None else regular,
                "days": c["days"] if days is None else days,
                "real_income": real_income,
            },
        }
