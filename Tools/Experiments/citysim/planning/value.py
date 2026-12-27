"""Check one cheaper alternative after the selection and removal audit."""

from .catalog import budget_of
from .metrics import summary, uncertainty


def economical(model, state, progress, controls=None):
    # The selected portfolio stays frozen. Remove projects saving less than
    # one thousandth of weekday benefit, then *jointly* replay what remains.
    winner = next(p for p in state["trials"] if p["id"] == state["chosen"])
    cutoff = max(0, winner["results"]["base"]["hours"] * 0.001)
    remove = sorted(k for k, h in winner["marginals"].items() if h < cutoff)
    ids = [k for k in winner["ids"] if k not in remove]
    if not remove or not ids:
        return
    result = {
        "ids": ids,
        "removed": remove,
        "cutoff": cutoff,
        "results": {},
        "cost": budget_of(ids, model.library, state["options"]["budget"]),
    }
    state["alternative"] = result
    state["expected"] += len(state["cases"])
    progress("Testing the lower-cost package together")
    for case in state["cases"]:
        key = case["id"]
        if controls and key in controls:
            sample, base = controls[key]
        else:
            model.prepare(case)
            sample = model.sample(case)
            base = model.evaluate([], case, sample)
        trial = model.evaluate(ids, case, sample)
        metrics = summary(model, case, sample, base, trial)
        result["results"][key] = metrics
        state["completed"] += 1
        progress(f"Lower-cost package · {case['label']} · {metrics['hours']:+,.0f} h")
    result["uncertainty"] = uncertainty(result["results"])
    return result
