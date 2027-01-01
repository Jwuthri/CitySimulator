"""Constrained replay search. Validation does not enter selection or feature scaling."""

import gzip
import json
from concurrent.futures import ThreadPoolExecutor

import numpy as np
from scipy.optimize import minimize
from scipy.special import expit

from .. import ROOT
from ..queues import BINS, assign
from ..routing import roads
from ..traffic import read
from . import DATA

SEED = 741
BASE = {"extra": 0.0, "capacity": 1.0, "spread": 0.0}


def background(d, params):
    """Keep real commute representatives. Draw additional background ODs
    from their paths and vary how much traffic is spread outside the peak."""
    if "diary" in params:
        from .local import supplement

        base = {key: params[key] for key in BASE}
        return supplement(d, params, *background(d, base))
    n = len(d.depart)
    extra = round(n * params["extra"])
    if not extra:
        return d.row[:n], d.depart
    # The same random numbers are used for overlapping samples in every trial.
    rng = np.random.default_rng(SEED)
    ix = rng.integers(n, size=n)
    time = rng.integers(5 * 3600, 11 * 3600, size=n, dtype="i4")
    spread = rng.random(n) < params["spread"]
    shifted = np.where(spread, time, d.depart[ix])
    return np.r_[d.row[:n], d.row[ix[:extra]]], np.r_[d.depart, shifted[:extra]]


class Samples:
    def __init__(self, items):
        self.edge = np.array([x["edge"] for x in items])
        self.h = np.array([x["start"] for x in items])
        self.span = np.array([x["end"] - x["start"] for x in items])
        self.city = self.span == 1
        self.target = np.array([x["observed"] for x in items])
        self.labels = np.array([x["jam"] if x["jam"] is not None else -1 for x in items])
        self.split = np.array([x["split"] for x in items])
        self.train = self.split == "train"
        for group in (self.city, ~self.city):
            if not np.any(self.train & group) or not np.any((self.split == "test") & group):
                raise ValueError("Empty training or test subset")

    def aggregate(self, values):
        # Paris hourly. Regional weekday morning peak total.
        k = (self.h - 4) * 2
        total = values[self.edge, k].astype(float) + values[self.edge, k + 1]
        for j in range(2, 8):
            mask = ~self.city
            total[mask] += values[self.edge[mask], k[mask] + j]
        return total


def jam_features(flow, queue, rate, signal, hour):
    # Detector labels have no one-to-one equivalent in a point queue.
    # Fit a probability of Saturé / Bloqué, never convert occupancy to speed.
    ratio = flow / np.maximum(1, rate)
    return np.column_stack(
        (np.ones(len(flow)), np.log1p(queue), ratio, ratio**2, signal, hour - 8, (hour - 8) ** 2)
    )


def probabilities(x, label, mask):
    # Only the labels at fitting sites and dates are visible to the optimizer.
    a, b = x[mask], label[mask]

    def objective(beta):
        z = a @ beta
        penalty = np.r_[0.0, beta[1:]]
        return (np.logaddexp(0, z) - b * z).sum() + np.dot(penalty, penalty), a.T @ (
            expit(z) - b
        ) + 2 * penalty

    result = minimize(
        objective,
        np.zeros(a.shape[1]),
        jac=True,
        method="L-BFGS-B",
        bounds=[(None, None), (0, None)] + [(None, None)] * (a.shape[1] - 2),
    )
    if not result.success:
        raise ValueError(result.message)
    return expit(x @ result.x), result.x


def evaluate(params, r, d, s, weight):
    ids, start = background(d, params)
    crossings = np.zeros((len(r.src), BINS), dtype="i4")
    wait_by_link = np.zeros(len(r.src))
    durations, volume, area = assign(
        r,
        d,
        ids,
        start,
        weight,
        crossings=crossings,
        capacity=params["capacity"],
        peak_wait=wait_by_link,
    )
    # Diagnostic only. Approximate the non-concession network by road class.
    major = r.major
    seconds = np.maximum(1, np.rint(r.free[major]))
    free_time = float((volume[major, 4:12].sum(1) * seconds).sum())
    index = 1.0 + float(wait_by_link[major].sum()) / free_time
    pred = s.aggregate(crossings)
    wait = s.aggregate(area) / (s.span * 2)
    lit = r.control[s.edge] == 1
    rate = r.rate[s.edge] * params["capacity"] * np.where(lit, 0.5, 1.0)
    features = jam_features(pred / s.span, wait, rate, lit, s.h)
    prob, coefficients = probabilities(features, s.labels, s.train & s.city)

    def error(group):
        a = s.train & group
        return float(abs(pred[a] - s.target[a]).sum() / s.target[a].sum())

    city, outer = error(s.city), error(~s.city)
    train = s.train & s.city
    brier = float(np.mean((prob[train] - s.labels[train]) ** 2))
    # Penalize severe queue artifacts and implausible jumps in service rate.
    p95 = float(np.percentile(durations[: len(d.depart)], 95) / 60)
    score = (city + outer) / 2 + brier + max(0, p95 - 75) * 0.004 + 0.05 * (params["capacity"] - 1) ** 2
    trial = {
        "index": index,
        "params": params,
        "score": score,
        "city": city,
        "suburbs": outer,
        "brier": brier,
        "p95": p95,
        "vehicles": len(ids) * weight,
        "detector": coefficients.tolist(),
    }
    print(params, [round(v, 5) for v in (score, city, outer, brier, p95)], flush=True)
    return trial, np.array([pred, wait, prob])


def candidates():
    yield BASE
    for spread in (1.0, 0.55):
        for extra in (0.30, 0.60, 0.90):
            for capacity in (1.0, 1.20):
                yield {"extra": extra, "capacity": capacity, "spread": spread}


def search(folder=DATA, workers=2, network=ROOT):
    with gzip.open(folder / "counts.json.gz") as f:
        obs = json.load(f)
    r = roads(network)
    names = json.loads((network / "names.json").read_text())
    ring = np.array(["périphérique" in x.casefold() for x in names])
    r.major = np.isin(r.kind, [0, 1, 5, 6]) & ~ring[r.label]
    d = read(network / "driving.npz")
    paths = json.loads((network / "paths.json").read_text())
    s = Samples(obs["observations"])
    with ThreadPoolExecutor(workers) as pool:
        results = list(pool.map(lambda z: evaluate(z, r, d, s, paths["weight"]), candidates()))
    trials = [x[0] for x in results]
    best = min(range(len(trials)), key=lambda i: trials[i]["score"])
    return (
        {"trials": trials, "best": best, "paths": paths, "seed": SEED},
        results[0][1],
        results[best][1],
    )
