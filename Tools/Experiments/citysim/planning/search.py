"""Seeded portfolio generation, mutation and batch acquisition."""

import numpy as np

from .catalog import budget_of

AGENTS = ("Interchange", "Capacity", "Frequency", "Explorer")
TARGETS = ("station", "capacity", "frequency", "priority")


def propose(projects, history, number, seed, cap):
    lib = {x["id"]: x for x in projects}
    rng = np.random.default_rng([seed, number])
    costs = np.array([x["cost"] for x in projects])
    prior = np.log1p([x.get("refusals", 0) for x in projects])
    prior /= max(prior.max(), 1)
    past = {tuple(h["ids"]) for h in history}
    elite = sorted(history, key=lambda x: -x["score"])[:4]
    # Build candidates from mutations plus independent portfolios, then learn
    # an additive model with an overlap kernel for interactions between projects.
    pool = {}
    for i in range(440):
        parent = elite[i % len(elite)] if elite and i % 3 else None
        items = []
        if parent:
            items = [x for x in parent["ids"] if rng.random() < 0.74]
        left = cap - sum(lib[x]["cost"] for x in items)
        lines = {lib[x]["route"] for x in items}
        target = TARGETS[(i // 3) % 4]
        ranks = (
            rng.gumbel(size=len(lib))
            + prior * 1.5
            + np.array([x["kind"] == target for x in projects]) * 2
        )
        for j in np.argsort(-ranks):
            x = projects[j]
            if x["route"] in lines or costs[j] > left:
                continue
            if items and left < cap * 0.4 and rng.random() < 0.13:
                break
            items.append(x["id"])
            lines.add(x["route"])
            left -= costs[j]
        # Also measure the effect of dropping one investment.
        if parent and i % 5 == 1:
            items = list(parent["ids"])
            items.pop(int(rng.integers(len(items))))
        ids = tuple(sorted(items))
        if ids and ids not in past:
            pool.setdefault(ids, parent)
    if not pool:
        return []

    def encode(ids):
        return np.array([p["id"] in ids for p in projects], float)

    sets = list(pool)
    X = np.stack([encode(x) for x in sets])

    def kernel(x, y):
        overlap = x @ y.T
        return overlap + 0.1 * overlap**2

    uncertainty = np.ones(len(X))
    forecast = None
    value = X @ prior / np.maximum(1, X.sum(1)) ** 0.6
    if history:
        Y = np.stack([encode(h["ids"]) for h in history])
        scores = np.array([h["score"] for h in history])
        cross = kernel(Y, X)
        inv = np.linalg.solve(kernel(Y, Y) + np.eye(len(Y)) * 0.42, cross)
        forecast = inv.T @ scores
        count = X.sum(1)
        uncertainty = np.sqrt(
            np.maximum(0, count + 0.1 * count**2 - (cross * inv).sum(0))
        )
        value = forecast

    def norm(v):
        return (v - v.mean()) / max(v.std(), 1e-6)

    predictions = norm(value)
    risk = norm(uncertainty)
    trials = []
    blocked = np.zeros(len(X), bool)
    for j, (agent, kind) in enumerate(zip(AGENTS, TARGETS)):
        count = X @ np.array([p["kind"] == kind for p in projects], float)
        if j == 3:
            rank = (
                0.25 * predictions
                + risk
                + 0.33 * norm(count)
                + rng.gumbel(size=len(X)) * 0.45
            )
        else:
            rank = predictions + 0.28 * risk + (0.9 if j == 0 else 0.5) * norm(count)
            if j == 0 and (count > 0).any() and number == 1:
                rank[count == 0] = -np.inf
        rank[blocked] = -np.inf
        if not np.isfinite(rank).any():
            continue
        k = int(rank.argmax())
        ids = sets[k]
        parent = pool[ids]
        baseline = set(parent["ids"]) if parent else set()
        trials.append(
            {
                "id": len(history) + len(trials) + 1,
                "agent": agent,
                "round": number,
                "ids": list(ids),
                "cost": budget_of(ids, lib, cap),
                "parent": parent["id"] if parent else None,
                "added": sorted(set(ids) - baseline),
                "removed": sorted(baseline - set(ids)),
                "prediction": None if forecast is None else float(forecast[k]),
            }
        )
        blocked |= np.abs(X - X[k]).sum(1) < 2
    return trials
