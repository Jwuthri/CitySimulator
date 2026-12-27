"""Budget-constrained policy search over isolated counterfactual replays."""

import json
from dataclasses import asdict
from itertools import combinations

import numpy as np

from .population import ACTIVITY
from .services import Shock
from .world import COST, LABEL

# Explicit preferences in person-hour equivalents. These are choices, not
# monetary valuations. Each planner compares to the same no-action incident.
GOALS = {
    "Balanced": {
        "travel": 1,
        "stranded": 6,
        "blackout": 0.3,
        "water": 0.2,
        "work": 0.7,
        "school": 0.4,
        "housing": 0.1,
        "medical": 30,
        "urgent_late": 60,
        "idle_kg": 0.01,
    },
    "Mobility": {"travel": 1, "stranded": 6, "idle_kg": 0.05},
    "Emergency care": {"medical": 1, "urgent_late": 5},
    "Utilities": {
        "blackout": 1,
        "water": 1,
        "housing": 0.5,
        "work": 0.75,
        "school": 0.5,
    },
}


def proposals(incident, budget):
    """Propose only interventions for failures visible in the control."""
    m = incident.metrics
    choices = []
    if m["areas"]:
        choices += ["reserve", "isolate", "crews"]
    if m["dark_crossings"]:
        choices += ["signals"]
    if m["water"]:
        choices += ["water"]
    if incident.system.restricted.any():
        choices += ["hospital"]
    if m["spill_hours"]:
        choices += ["retime"]
    for size in range(1, len(choices) + 1):
        for plan in combinations(choices, size):
            if sum(COST[k] for k in plan) <= budget:
                yield plan


def evaluate(reference, trial, limit):
    diff = {k: reference[k] - trial[k] for k in set().union(*GOALS.values())}
    scores = {
        name: round(sum(w * diff[k] for k, w in weights.items()), 3)
        for name, weights in GOALS.items()
    }
    safe = trial["income_minutes"][0] <= reference["income_minutes"][0] + limit
    return scores, safe


def rank(trials, goal):
    return min(
        (i for i in range(1, len(trials)) if trials[i]["eligible"]),
        key=lambda i: (-trials[i]["scores"][goal], trials[i]["cost"], i),
    )


def optimize(world, shock=None, budget=7, goal="Balanced", max_low_income_delay=0.25):
    if (
        not 0 <= budget <= sum(COST.values())
        or goal not in GOALS
        or not 0 <= max_low_income_delay < 1440
    ):
        raise ValueError("Invalid policy objective, budget or delay limit")
    if shock is None:
        shock = Shock()
    normal = world.run()
    incident = world.run(shock)
    runs = [normal, incident]
    for package in proposals(incident, budget):
        runs.append(world.run(shock, package))
    trials = []
    for result in runs:
        scores, eligible = evaluate(
            incident.metrics, result.metrics, max_low_income_delay
        )
        trials.append(
            {
                "actions": result.actions,
                "cost": result.cost,
                "scores": scores,
                "eligible": bool(eligible),
                "key": result.model.key,
                "metrics": result.metrics,
            }
        )
    winners = {name: rank(trials, name) for name in GOALS}
    return {
        "goal": goal,
        "budget": budget,
        "shock": asdict(shock),
        "winners": winners,
        "preferences": GOALS,
        "limit": max_low_income_delay,
        "trials": trials,
        "chosen": winners[goal],
    }, runs


def publish(world, report, runs):
    pop = world.pop
    folder = world.folder
    # Keep every action set auditable. Share mobility artifacts only where
    # the intervention had the same effect on signal and closure states.
    for key, m in world.memo.items():
        np.savez_compressed(
            folder / (key + "-areas.npz"), occ=m.occ, stats=m.stats, trips=m.trips
        )
    for i, r in enumerate(runs):
        np.savez_compressed(
            folder / f"policy-{i}.npz",
            off=r.system.off,
            dark=r.system.dark,
            pumps=r.system.water,
            restricted=r.system.restricted,
            **r.locations,
            response=r.response,
            wait=r.wait,
        )
    c = world.calls
    np.savez_compressed(folder / "incidents.npz", **vars(c))
    np.save(folder / "demand.npy", world.demand)
    city = pop.codes.index(report["shock"]["zone"])
    healthy, failed = runs[:2]
    t = np.load(folder / (healthy.model.key + ".npy"), mmap_mode="r")
    f = np.load(folder / (failed.model.key + ".npy"), mmap_mode="r")
    affected = np.where(
        (pop.person["mode"] == 3) & (f[:, 3, 1] > t[:, 3, 1]) & (f[:, 3, 1] < 86400),
        f[:, 3, 1] - t[:, 3, 1],
        -1,
    )
    examples = [int(affected.argmax())]
    for role in (0, 2, 4, 5, 3):
        ix = np.flatnonzero(
            (pop.person["role"] == role)
            & (pop.anchor[pop.person["home"]] == city)
            & (pop.person["shop"] >= 0)
        )
        if len(ix):
            examples.append(int(ix[0]))
    report.update(
        meta=world.meta,
        codes=pop.codes,
        names=pop.names,
        centers=pop.centers.tolist(),
        totals=pop.totals.tolist(),
        population=int(pop.totals.sum()),
        representatives=len(pop.person),
        activities=ACTIVITY,
        labels=LABEL,
        costs=COST,
        examples=examples,
        assignments=len(world.memo),
    )
    part = folder / "report.tmp"
    part.write_text(json.dumps(report, ensure_ascii=False, allow_nan=False))
    part.replace(folder / "report.json")
    return report


def plan(world, **kwargs):
    return publish(world, *optimize(world, **kwargs))
