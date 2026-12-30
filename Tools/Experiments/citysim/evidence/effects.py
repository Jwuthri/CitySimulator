"""Peer-adjusted log changes with an error bar measured on untouched routes."""

import numpy as np

FLOOR = 50  # weekday taps needed before the change


class Peers:
    """Growth of unchanged routes, shrunk from the same operator toward the region.

    On 6,522 unchanged route-years this had the smallest error among nine
    rules, including the 12 nearest-in-size peers used by earlier studies.
    """

    def __init__(self, levels, unchanged, exclude=()):
        self.growth = {}
        exclude = set(exclude)
        for g, end, operator in unchanged:
            before = levels[str(int(end) - 100)].get(g, 0)
            after = levels.get(end, {}).get(g, 0)
            if g not in exclude and before >= FLOOR and after > 0:
                self.growth.setdefault(end, {})[g] = np.log(after / before), operator, before

    def expected(self, group, end, operator):
        rows = [v for g, v in self.growth[end].items() if g != group]
        region = np.median([y for y, _, _ in rows])
        local = [y for y, o, _ in rows if o == operator]
        if not local:
            return region
        return region + (np.median(local) - region) * len(local) / (len(local) + 3)

    def placebo(self):
        """Leave-one-out effects on unchanged routes. The true answer is about zero."""
        return [
            {"group": g, "end": e, "base": b, "effect": float(y - self.expected(g, e, o))}
            for e, rows in self.growth.items()
            for g, (y, o, b) in rows.items()
        ]


def noise(placebo):
    """Absolute placebo error by route size, in six bands."""
    size = np.log([p["base"] for p in placebo])
    error = np.abs([p["effect"] for p in placebo])
    edges = np.quantile(size, np.linspace(0, 1, 7))
    bins = np.clip(np.searchsorted(edges, size, side="right") - 1, 0, 5)
    bands = [error[bins == i] for i in range(6)]
    return {
        "size": ((edges[1:] + edges[:-1]) / 2).tolist(),
        "mean": [float(b.mean()) for b in bands],
        "median": [float(np.median(b)) for b in bands],
        "p95": [float(np.quantile(b, 0.95)) for b in bands],
    }


def typical(curve, base, stat="median"):
    return np.interp(np.log(base), curve["size"], curve[stat])


def observe(row, levels):
    """Mean effect over the year pairs of one step. Peer growth is already in the row."""
    values, bases = [], []
    for start, end in row["pairs"]:
        before = levels[start].get(row["group"], 0)
        after = levels.get(end, {}).get(row["group"], 0)
        if before >= FLOOR and after > 0:
            values.append(np.log(after / before) - row["peers"][end])
            bases.append(before)
    if not values:
        return None
    return {"effect": float(np.mean(values)), "base": float(np.mean(bases)), "pairs": len(values)}
