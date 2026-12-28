"""Pinned service specification, out-of-sample shocks and constrained proposals."""

from collections import defaultdict

import numpy as np

from ..planning.metrics import uncertainty
from ..planning.runner import ranked
from ..planning.search import propose
from .costs import LIMIT, TOP_UP

SOURCE = "20261227-223336-e41d47"
CORE = [
    "capacity-IDFM:C" + code
    for code in ("00317", "01141", "01169", "01196", "01240", "01731", "02251", "02314")
] + ["frequency-IDFM:C01248"]
IDENTITY = {
    "source": "d130a51b79f031bab35e7d941231e2fe02c316e20d6c73c3e04a21a41f1dea96",
    "plans": [
        "b7b23cfdd13867ed06ec6d5ca3b3815fb99acfabaf8ef839a0cc612ed76f1bcd",
        "30bd7950a697fb181d21850b32ba34f47daea5eb574efeff19361a9a056840cf",
    ],
    "day": "2027-01-05",
    "weight": 5,
}


def scenarios(seed, repeats):
    rng = np.random.default_rng(seed)
    cases = []

    def add(
        key, label, date, *, growth=0, rain=0, buffer=0, loss=0, share=1, shuffle=False
    ):
        cases.append(
            {
                "id": key,
                "label": label,
                "date": f"2027-01-{date}",
                "seed": seed + len(cases) + 1,
                "growth": growth,
                "rain": rain,
                "buffer": buffer,
                "loss": loss,
                "share": share,
                "shuffle": shuffle,
                "hold": len(cases) >= 3,
            }
        )

    add("base", "Monday", 11)
    add("growth", "Suburban surge", 11, growth=24)
    add("rain", "Wet Thursday", 14, rain=18, buffer=45)
    add("weekday", "Fresh Wednesday", 13, shuffle=True)
    add("sat", "Saturday service", 16, share=0.40)
    add(
        "shock",
        "Compound disruption",
        12,
        growth=35,
        rain=25,
        buffer=60,
        loss=35,
        shuffle=True,
    )
    for i in range(repeats):
        wet = bool(rng.integers(2))
        add(
            f"draw{i}",
            f"Stress {i + 1}",
            12 if wet else 13,
            shuffle=True,
            growth=int(rng.integers(5, 31)),
            rain=25 if wet else 0,
            buffer=60 if wet else 0,
            loss=int(rng.integers(8, 31)),
        )
    return cases


def caps(core):
    return max(0, min(TOP_UP, LIMIT - core["cost"])), max(
        0, min(TOP_UP, LIMIT - core["high"])
    )


def pack(options, values, budget, key="cost"):
    """Exact multiple-choice knapsack frontier for additive screening ONLY."""
    groups = defaultdict(list)
    for p in options:
        if values[p["id"]] > 0:
            groups[p["route"]].append(p)
    frontier = [(0, 0, ())]
    for alternatives in groups.values():
        choices = list(frontier)
        for p in alternatives:
            choices.extend(
                (cost + p[key], gain + values[p["id"]], ids + (p["id"],))
                for cost, gain, ids in frontier
                if cost + p[key] <= budget
            )
        frontier = []
        for item in sorted(choices, key=lambda x: (x[0], -x[1])):
            if not frontier or item[1] > frontier[-1][1]:
                frontier.append(item)
    return sorted(frontier[-1][2])


def shortlist(trials, high_cap):
    """Lock winners before seeing new days. Include cheaper alternatives."""
    order = ranked(trials)
    ids = []
    for select in (
        order,
        [p for p in order if p["high"] > high_cap][1:],
        [p for p in order if p["high"] <= high_cap],
        [p for p in order if p["agent"] == "Reserve"],
        [p for p in order if p["cost"] <= TOP_UP // 2],
        [p for p in order if p["cost"] <= TOP_UP // 4],
    ):
        if select and select[0]["id"] not in ids:
            ids.append(select[0]["id"])
    for p in sorted(order, key=lambda p: p["high"] > high_cap):
        if len(ids) >= 8:
            break
        if p["id"] not in ids:
            ids.append(p["id"])
    return ids


def choose(trials, high_cap, core_passes):
    """Return first pre-ranked resilient extension. Zero means reserve all funds."""
    for p in ranked(trials):
        if (
            core_passes
            and p["score"] > 0
            and p["high"] <= high_cap
            and p["validation"]["passes"]
        ):
            return p["id"]
    return 0


def validate(results):
    held = {k: r for k, r in results.items() if k not in ("base", "growth", "rain")}
    return uncertainty(held)


def propose_round(options, trials, number, seed, cap, high_cap):
    """Mutate viable parents under each price basis and jointly replay the union."""
    seen = {tuple(p["ids"]) for p in trials}
    batch = []
    for key, limit in (("high", high_cap), ("cost", cap)):
        pool = [dict(p, cost=p[key]) for p in options if p[key] <= limit]
        if not pool:
            continue
        parents = [p for p in trials if p[key] <= limit]
        designs = propose(pool, parents, number, 2 * seed + int(key == "high"), limit)
        for p in designs:
            ids = tuple(p["ids"])
            if ids in seen:
                continue
            seen.add(ids)
            if p["agent"] == "Interchange":
                p["agent"] = "Generalist"
            p.update(
                id=len(trials) + len(batch) + 1,
                pricing=key,
                cost=sum(x["cost"] for x in options if x["id"] in ids),
            )
            batch.append(p)
    return batch
