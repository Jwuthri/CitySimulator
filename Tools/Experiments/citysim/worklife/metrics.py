"""Primary comparison fixed before scoring. Each workday has equal weight."""

from statistics import mean


def metrics(run, observed):
    actual = observed["mean"]
    initial = mean(run["train"]["mean"])
    if len(actual) != 5 or min(actual) <= 0:
        raise ValueError("Invalid weekday totals")
    rows = {}
    for k, r in run["models"].items():
        errors = [abs(x - y) for x, y in zip(r["prediction"], actual, strict=True)]
        rows[k] = {
            "wape": 100 * sum(errors) / sum(actual),
            "mae": mean(errors),
            "bias": r["mean"] - mean(actual),
            "uplift": 100 * (r["mean"] / initial - 1),
            "upliftError": 100 * abs(r["mean"] - mean(actual)) / initial,
            "errors": errors,
        }
    diff = rows["economic"]["wape"] - rows["full"]["wape"]
    return {
        "mean": mean(actual),
        "uplift": 100 * (mean(actual) / initial - 1),
        "scores": rows,
        "gain": diff,
        "weekdayWins": sum(
            a < b for a, b in zip(rows["full"]["errors"], rows["economic"]["errors"])
        ),
    }
