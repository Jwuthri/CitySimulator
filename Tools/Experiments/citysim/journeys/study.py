import json
from collections import defaultdict
from pathlib import Path
from statistics import mean, median
from tempfile import TemporaryDirectory

from ..gtfs.census import DATA, digest
from ..line11.forecast import load, seal
from ..shifts import REFERENCE as PRIOR
from ..shifts import comparison, followup, metrics, supply, tickets
from . import cases, model, runner

HERE = Path(__file__).parent
REFERENCE = HERE / "reference"
MODELS = ("previous", "development", "doors", "choice")
KEYS = MODELS + tuple(k + "Fit" for k in MODELS)


def code():
    paths = [
        HERE / k for k in ["cases.py", "model.py", "runner.py", "trips.py", "study.py"]
    ]
    paths.extend(
        [
            HERE.parent / "gtfs/assignment.py",
            PRIOR / "branches/outcomes.json",
            PRIOR / "branches/forecast.json",
        ]
    )
    return {
        **followup.code(),
        **{str(p.relative_to(HERE.parent)): digest(p) for p in paths},
    }


def prior_pool(panel):
    first = supply.candidates(panel)
    return tickets.training(first, comparison.pools(panel, first))


def freeze(rows, sources, tmp, folder):
    panel = {m: supply.network(m) for m in supply.FEEDS}
    seen = prior_pool(panel)
    calibration = model.calibrate(tmp)
    beta = calibration["beta"]
    train = runner.training()
    inputs = [model.estimate(r, tmp, beta)[0] for r, _ in train]
    scales = {
        k: model.scale([x[k] for x in inputs], [y for _, y in train]) for k in MODELS
    }
    omitted = []
    kept = []
    for r in rows:
        if r["group"] in seen.get(r["end"], set()):
            omitted.append(r["group"])
            continue
        if "base" in r:
            pred, stats = model.estimate(r, tmp, beta)
            r = {
                **r,
                "trips": stats,
                "pred": {
                    **r["pred"],
                    **pred,
                    **{k + "Fit": v * scales[k] for k, v in pred.items()},
                },
            }
        kept.append(r)
    return seal(
        folder,
        {
            "rows": kept,
            "excluded": omitted,
            "scales": scales,
            "training": len(train),
            "calibration": calibration,
            "code": code(),
            "sources": sources,
            "feeds": {m: t["sha"] for m, t in panel.items()},
            "inputs": {
                k: digest(DATA / k)
                for k in ["flows.csv", "hourly.json", "manifest.json"]
            },
            "protocol": "Primary paired MAE of choiceFit vs previousFit, including all eligible new ticket groups. Also compare unscaled changes and persistent additions.",
        },
    )


def forecast(folder):
    if folder.exists():
        raise FileExistsError(folder)
    rows, sources = cases.prepare()
    with TemporaryDirectory() as tmp:
        runner.run(rows, Path(tmp))
        return freeze(rows, sources, Path(tmp), folder)


def calculate(rows, obs):
    results = [metrics.evaluate(r, obs.get(r["end"], {})) for r in rows]
    for r, s in zip(rows, results):
        if "impact" in s:
            s["errors"] = {k: abs(s["impact"] - r["pred"][k]) for k in KEYS}

    def report(persistent):
        sample = [
            s
            for r, s in zip(rows, results)
            if "impact" in s and (not persistent or r["status"] == "Persistent")
        ]
        if not sample:
            return {"n": 0}
        gains = [s["errors"]["previousFit"] - s["errors"]["choiceFit"] for s in sample]
        return {
            "n": len(sample),
            "mae": {k: mean(s["errors"][k] for s in sample) for k in KEYS},
            "median": {k: median(s["errors"][k] for s in sample) for k in KEYS},
            "wins": sum(g > 0 for g in gains),
            "gain": mean(gains),
            "zero": mean(abs(s["impact"]) for s in sample),
        }

    return {"rows": results, "primary": report(False), "persistent": report(True)}


def study(folder=REFERENCE, blind=False):
    run, sha = load(folder)
    results = None
    if not blind and (folder / "outcomes.json").exists():
        saved = json.loads((folder / "outcomes.json").read_bytes())
        results = calculate(run["rows"], saved["observations"])
        if saved["forecast"] != sha or results != saved["results"]:
            raise ValueError("Results mismatch")
    return {"run": run, "sha": sha, "results": results}


def score(folder):
    run, sha = load(folder)
    if run["code"] != code():
        raise ValueError("Changed implementation")
    path = folder / "outcomes.json"
    if path.exists():
        return study(folder)["results"]
    permit = defaultdict(set)
    for r in run["rows"]:
        if "base" in r:
            permit[r["end"]].update([r["group"], *r["controls"]])
    obs, sources = tickets.batches(permit)
    if any(k in run["sources"] and v != run["sources"][k] for k, v in sources.items()):
        raise ValueError("Archive revision")
    results = calculate(run["rows"], obs)
    with path.open("x") as f:
        json.dump(
            {
                "forecast": sha,
                "sources": sources,
                "observations": obs,
                "results": results,
            },
            f,
            allow_nan=False,
        )
    return results
