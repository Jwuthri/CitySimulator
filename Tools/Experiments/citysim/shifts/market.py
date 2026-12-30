"""Time-of-day network accessibility, competing modes, trip creation and local trends."""

import numpy as np
from scipy.spatial import cKDTree

from ..years.design import Geography

# Scheduled departures per hour in morning, evening and remaining hours.
HOURS = np.array([3, 4, 17])
BANDS = np.array([0.28, 0.29, 0.43])
SCALE = {"bus": 1.0, "tram": 1.2, "metro": 1.35, "train": 1.3, "rer": 1.35}


def access(stops, mode, points):
    """Use the most attractive reachable platform per line and time band."""
    distance = np.linalg.norm(points[:, None] - stops[None, :, :2], axis=2)
    radius = 650 if mode == "bus" else 950
    walk = np.maximum(0, 1 - distance / radius) ** 1.35
    # Four departures/hour is the reference. Zero service has zero attraction.
    freq = (stops[:, 2:] / HOURS / 4) ** 0.40
    return SCALE[mode] * np.maximum.reduce(walk[:, :, None] * freq[None, :, :], axis=1)


class Network:
    def __init__(self, routes):
        self.routes = routes
        self.calls = {key: np.asarray(r["calls"]) for key, r in routes.items()}
        self.keys = np.concatenate([np.full(len(a), k) for k, a in self.calls.items()])
        self.tree = cKDTree(np.vstack([a[:, :2] for a in self.calls.values()]))

    def market(self, target, xy):
        # Direct competition is strongest when other routes also reach
        # destinations along this corridor. Discount mere crossings.
        indices = np.unique(np.concatenate(self.tree.query_ball_point(xy, 950))).astype(
            int
        )
        others = np.unique(self.keys[indices])
        bus = np.zeros((len(xy), 3))
        rail = np.zeros_like(bus)
        own = self.calls[target]
        corridor = cKDTree(own[:, :2])
        for k in others:
            if k == target:
                continue
            stops = self.calls[k]
            mode = self.routes[k]["mode"]
            overlap = (corridor.query(stops[:, :2])[0] < 550).mean()
            share = 0.15 + 0.85 * min(1, overlap * 2)
            alt = bus if mode == "bus" else rail
            alt += access(stops, mode, xy) * share
        return access(own, "bus", xy), bus, rail


def trend(now, old):
    # One-year continuation of two-year log growth, with shrinkage for
    # small communes and a bound on census boundary and employer shocks.
    floor = np.array([1500, 300, 30])
    ratio = np.sqrt((now + floor) / (old + floor))
    return np.clip(ratio, 0.86, 1.14)


def activity(geo, start):
    # Use completed calendar years only. Avoid the 2024 population
    # interpolation that uses a 2025 endpoint.
    y = int(start[:4]) - 1

    def local(yr):
        rows = []
        for z in geo.zones:
            workers, sites = geo.stocks[yr].get(z, [0] * 4)[2:]
            pop = geo.stocks[min(yr, 2023)].get(z, [0] * 4)[0]
            rows.append((pop, workers, sites))
        return np.array(rows, float)

    current = local(y)
    prior = local(y - 2)
    factors = trend(current, prior)

    def mass(data):
        residents, jobs, sites = data[geo.index].T
        homes = geo.res * residents
        work = geo.job * (jobs + sites * 3)
        return (
            homes[:, None] * [1.45, 0.65, 0.95] + work[:, None] * [0.55, 1.35, 1.05]
        ) * BANDS

    base = mass(current)
    projected = mass(current * factors)
    # Background regional growth is already removed by the comparison lines.
    return base, projected * (base.sum() / projected.sum())


def switch(before, after, base, projected, elasticity=0.24):
    """Disaggregate net line changes with conservation across alternatives."""
    old, old_bus, old_rail = before
    new, bus, rail = after
    # Outside option includes walk, car and cycle journeys.
    other = 1.8
    z0 = old + old_bus + old_rail + other
    z1 = new + bus + rail + other
    p0 = old / z0
    p1 = new / z1
    # Compare the new service with the previous one in the same surrounding
    # network to isolate trip creation from other lines' changes.
    expansion = (z1 / (old + bus + rail + other)) ** elasticity
    start = np.sum(base * p0)
    if start <= 0:
        raise ValueError("No baseline market")

    def total(x):
        return float(np.sum(x) / start)

    flows = {}
    for label, a, b in [
        ("otherBus", old_bus, bus),
        ("rail", old_rail, rail),
        ("otherModes", other, other),
    ]:
        flows[label] = total(base * (p1 * a / z0 - p0 * b / z1))
    flows["generated"] = total(base * p1 * (expansion - 1))
    flows["local"] = total((projected - base) * p1 * expansion)
    ratios = {
        "network": float(np.sum(base * new) / np.sum(base * old) - 1),
        "substitution": total(base * p1) - 1,
        "induced": total(base * p1 * expansion) - 1,
        "development": total(projected * p1 * expansion) - 1,
    }
    if not np.isclose(sum(flows.values()), ratios["development"]):
        raise ValueError("Market imbalance")
    return ratios, flows


class Experiment:
    def __init__(self, stocks):
        self.geo = Geography(stocks)

    def run(self, case, left, right, weights):
        g = self.geo
        k = case["key"]
        a = left.routes[k]
        b = right.routes[k]
        yr = int(case["start"][:4])
        gain, zones = g.exposure(a, b, case["edge"], yr)
        previous = (1 + gain) ** 0.55 * (b["runs"] / a["runs"]) ** 0.30 - 1
        stations = np.vstack([left.calls[k][:, :2], right.calls[k][:, :2]])
        ids = np.unique(np.concatenate(g.tree.query_ball_point(stations, 650))).astype(
            int
        )
        if not len(ids):
            raise ValueError("Empty catchment")
        xy = g.xy[ids]
        ratios, flows = switch(
            left.market(k, xy), right.market(k, xy), weights[0][ids], weights[1][ids]
        )
        return {"previous": previous, **ratios}, flows, zones
