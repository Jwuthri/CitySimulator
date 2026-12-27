"""Regional commute investment experiments."""

from ..gtfs import HOME

DATA = HOME / "planning"
BUDGET = 500  # € million


GOALS = ("commute", "suburbs", "connections", "access")


def options(rounds=4, seed=411, workers=3, budget=BUDGET, repeats=8, goal="commute"):
    if goal not in GOALS:
        raise ValueError("Unsupported planning goal")
    opts = {
        "rounds": rounds,
        "goal": goal,
        "seed": seed,
        "workers": workers,
        "budget": budget,
        "repeats": repeats,
    }
    for k, (low, high) in {
        "rounds": (1, 20),
        "seed": (0, 9999999),
        "workers": (1, 6),
        "budget": (50, BUDGET),
        "repeats": (4, 40),
    }.items():
        if type(opts[k]) != int or not low <= opts[k] <= high:
            raise ValueError(f"{k} must be an integer between {low} and {high}")
    return opts
