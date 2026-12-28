"""Three behavioral hypotheses, fitted without any post-opening ticket counts."""

from concurrent.futures import ThreadPoolExecutor

import numpy as np

from . import BUS_TEST, BUSES, GATES, LEGACY, NEW
from .operations import assign, feeder_load, fleet, rail_ops, roads, train_agent, zero

AGENTS = [
    {
        "name": "Walking access",
        "walk": 0.92,
        "transfer": 4.0,
        "dispersion": 3.1,
        "mode": 10.0,
        "adoption": 0.8,
    },
    {
        "name": "Feeder access",
        "walk": 1.18,
        "transfer": 0.0,
        "dispersion": 4.2,
        "mode": 8.0,
        "adoption": 0.92,
    },
    {
        "name": "Habit persistence",
        "walk": 1.0,
        "transfer": 2.0,
        "dispersion": 5.2,
        "mode": 16.0,
        "adoption": 0.68,
    },
]
YEARS = (2024, 2025)


def transition(before, after, base_mass, change):
    """Retain overlapping choice shares and reassign only displaced travelers."""
    prior = np.zeros_like(after)
    prior[:, : before.shape[1]] = before
    anchored = np.zeros_like(after)
    anchored[:, : before.shape[1]] = base_mass
    lost = anchored * np.maximum(0, prior - after) / np.maximum(prior, 1.0e-15)
    pick = np.maximum(0, after - prior)
    pick /= np.maximum(1.0e-15, pick.sum(1, keepdims=True))
    new = anchored - lost + pick * lost.sum(1, keepdims=True)
    # Newly attracted travelers choose fresh paths. Departing travelers leave proportionately.
    return (
        new
        + after * np.maximum(change, 0)[:, None]
        + new * (np.minimum(change, 0) / np.maximum(1.0e-15, new.sum(1)))[:, None]
    )


def connections(s, mass, prob):
    mask = s.route >= 0
    return np.bincount(s.route[mask], weights=(mass * prob)[mask], minlength=len(BUSES))


def solve(d, s, agent, base, ref, counts, profiles, adoption, iterations=9):
    traffic, penalty, waiting = zero(s, d)
    start = base["mass"].sum(axis=1)
    initial = start * d.odds
    car = initial.copy()
    for i in range(iterations):
        choice, cost, prob = assign(s, d, agent, (traffic, penalty, waiting))
        if ref is None:
            mass = base["mass"]
            car = initial
        else:
            benefit = ref["cost"] - cost + traffic * 29
            switch = np.exp(np.clip(benefit / agent["mode"], -3, 3))
            change = (start + initial) * switch / (switch + d.odds) - start
            car = initial - change * adoption
            mass = transition(ref["choice"], choice, base["mass"], change)
            mass *= adoption
            mass[:, : len(GATES)] += (1 - adoption) * base["mass"]
        entries = dict(zip(s.gates, mass.sum(0)))
        feeder = connections(s, mass, prob)
        road, vehicles, pressure = roads(d, car, initial)
        delay, bus = feeder_load(
            s, feeder, ref or {"connections": feeder, "service": s.service}, counts
        )
        wait, ops = rail_ops(s, entries, profiles, 562 if ref else 505)
        # Published headways are already in rail cost. Add excess queue delay only.
        excess = np.maximum(0, wait - s.stats["headway_seconds"] / 120)
        residual = max(
            float(np.max(abs(penalty - delay))),
            float(np.max(abs(waiting - excess))),
            float(np.max(abs(traffic - road))) * 29,
        )
        traffic, penalty, waiting = [
            0.5 * (a + b)
            for a, b in zip((traffic, penalty, waiting), (road, delay, excess))
        ]
    forecast = {name: entries[name] for name in LEGACY + NEW if name in entries}
    forecast.update(bus)
    result = {
        "forecast": forecast,
        "rail": ops,
        "road_time_pct": (100 * pressure).tolist(),
        "car_delta": vehicles,
        "access_minutes": float(np.average(cost, weights=start)),
        "feeder_boardings": feeder.sum(),
        "residual_minutes": residual,
        "iterations": iterations,
    }
    return result, {
        "choice": choice,
        "cost": cost,
        "connections": feeder,
        "service": s.service,
    }


def experiment(agent, d, states, counts, profiles):
    before, rail, package = states
    exposure, wape, cv = train_agent(before, d, agent, counts)
    choice, _, _ = assign(before, d, agent, zero(before, d))
    mass = exposure[:, None] * choice
    mass *= np.array([counts[k] for k in GATES]) / mass.sum(0)
    base = {"mass": mass}
    initial, ref = solve(d, before, agent, base, None, counts, profiles, 1)
    outputs = {}
    for year, adoption in [(2024, agent["adoption"]), (2025, 1.0)]:
        outputs[str(year)] = {
            label: solve(d, s, agent, base, ref, counts, profiles, adoption)[0]
            for label, s in [("metro", rail), ("package", package)]
        }
    from copy import copy

    reduced = copy(package)
    reduced.stamps = reduced.stamps[::2]
    stress, _ = solve(d, reduced, agent, base, ref, counts, profiles, 1.0)
    return {
        "stress": stress,
        "agent": agent,
        "wape": wape,
        "cv": dict(zip(GATES, cv)),
        "initial": initial,
        "outputs": outputs,
    }


def blend(items, weights):
    if isinstance(items[0], dict):
        return {k: blend([d[k] for d in items], weights) for k in items[0]}
    return np.average(items, axis=0, weights=weights).tolist()


def predict(d, states, counts, controls, profiles):
    with ThreadPoolExecutor(max_workers=3) as pool:
        trials = list(
            pool.map(lambda a: experiment(a, d, states, counts, profiles), AGENTS)
        )
    weights = np.array([1 / max(t["wape"], 0.01) ** 2 for t in trials])
    weights /= weights.sum()
    return {
        "stress": blend([t["stress"] for t in trials], weights),
        "counts": counts,
        "controls": controls,
        "agents": trials,
        "weights": weights.tolist(),
        "ensemble": blend([t["outputs"] for t in trials], weights),
        "initial": blend([t["initial"] for t in trials], weights),
        "network": [
            dict(s.stats, minimum_fleet=fleet(s.stamps, s.out), bus=s.service)
            for s in states
        ],
        "stations": {
            k: v.tolist() for k, v in zip(states[-1].gates, states[-1].points)
        },
        "population": float(d.pop.sum()),
        "cells": len(d.pop),
        "lines": BUS_TEST,
    }
