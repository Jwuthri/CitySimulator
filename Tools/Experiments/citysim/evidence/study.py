"""Lock every model on unseen route changes, then open the ticket counts once."""

import json
import sys
import time
from concurrent.futures import ProcessPoolExecutor
from hashlib import sha256
from pathlib import Path
from tempfile import TemporaryDirectory

import numpy as np
from scipy.stats import spearmanr

from ..full_day import behavior, calendar, demand, paths
from ..full_day import study as full_day
from ..gtfs.census import digest
from ..journeys import model as morning
from ..journeys import study as journeys
from ..journeys import trips
from ..line11.forecast import load, seal
from ..shifts import supply
from . import HERE, REFERENCE, ROOT, effects, features, panel, registry, simulate

MODELS = {
    "zero": "No change",
    "rule": "Catchment rule used before (0.55 coverage + 0.30 service)",
    "morning": "Frozen morning commute model",
    "fullDay": "Frozen full-day agent model",
    "service": "Fitted service elasticity",
    "supply": "Fitted service and coverage",
    "agents": "Full-day agents, rescaled on development routes",
    "integrated": "Service elasticity, plus agents where stops moved",
}
PRIMARY = "integrated"
SHRINK = 0.3  # share of a typical corridor added to both sides of the agent ratio
PROTOCOL = (
    "Primary: mean absolute error in log points over all scored holdout steps, integrated model "
    "against no change and against the catchment rule. 95% intervals resample whole ticket groups. "
    "A step is scored when its route had 50 or more weekday taps before it. Each step counts once, "
    "averaged over its year pairs. Peer growth is locked here, before the held routes are read."
)


def moved(row):
    return not row["kind"].startswith("frequency")


def cohorts():
    """Development, retrospective holdout and prospective steps. Supply only."""
    split, _ = panel.reserve()
    first = {r["group"]: r["start"] for r in split["cases"] if r["sample"] == "holdout"}
    seen = registry.ledger()
    opened = {(g, m) for part in seen.values() for g, v in part.items() for _, m in v}
    past = registry.steps(registry.months())
    dev = [r for r in past if r["group"] not in first]
    hold = [
        r
        for r in past
        if r["group"] in first
        and all(e > first[r["group"]] and (r["group"], e) not in opened for _, e in r["pairs"])
    ]
    later = registry.steps(registry.months(True))
    new = [r for r in later if r["between"] == ["202606", "202609"]]
    return dev, hold, new, set(first)


def _month(task):
    month, p, pop, batches, tmp = task
    registry.fetch(month)
    names, keys, days, works = zip(*batches)
    flat = [k for k, d in zip(keys, days) for _ in d]
    x, _ = paths.route(month, p, np.concatenate(days), flat)
    split = np.cumsum([len(d) for d in days])[:-1]
    np.savez(tmp / f"{month}-paths.npz", **dict(zip(names, np.split(x, split))))
    y = trips.simulate(month, list(zip(keys, works)), pop)
    split = np.cumsum([len(w) for w in works])[:-1]
    np.savez(tmp / f"{month}.npz", **dict(zip(names, np.split(y, split))))
    print(month, len(x), flush=True)


def agents(rows):
    """Run the two frozen agent models unchanged on the first year pair of each step."""
    cases = []
    for r in rows:
        name = f"{r['key']}{r['between']}"
        seed = int(sha256(name.encode()).hexdigest(), 16) % 10**9
        start, end = r["pairs"][0]
        registry.fetch(end)
        cases.append({"key": r["key"], "group": f"A{seed}", "start": start, "end": end})
    assert len({c["group"] for c in cases}) == len(cases)
    p, _ = demand.generate()
    pop = trips.population()
    drawn, commuters = paths.sample(cases, p), trips.samples(cases, pop)
    locked = full_day.study(blind=True)["run"]
    early = journeys.study(blind=True)["run"]
    with TemporaryDirectory() as folder:
        tmp = Path(folder)
        np.savez(tmp / "samples.npz", **{k: np.array(v) for k, v in drawn.items()})
        tasks = []
        for m in sorted({c[k] for c in cases for k in ("start", "end")}):
            use = [c for c in cases if m in (c["start"], c["end"])]
            batches = [
                (c["group"], c["key"], drawn[c["group"]][0], commuters[c["group"]]) for c in use
            ]
            tasks.append((m, p, pop, batches, tmp))
        with ProcessPoolExecutor(3) as pool:
            list(pool.map(_month, tasks))
        days = calendar.schedules(cases)
        for r, c in zip(rows, cases):
            stats, _, change = behavior.estimate(c, p, tmp, locked["fit"]["beta"], days)
            blank = {**c, "pred": {"previous": 0, "development": 0}}
            y, _ = morning.estimate(blank, tmp, early["calibration"]["beta"])
            r["riders"] = [stats["before"]["users"], stats["after"]["users"]]
            r["frozen"] = {
                "morning": y["choice"] * early["scales"]["choice"],
                "fullDay": change * locked["factors"][1],
            }


def design(rows, scale):
    """Inputs of the fitted models, in logs."""
    x = np.array([r["inputs"] for r in rows])
    a, b = np.array([r["riders"] for r in rows]).T + SHRINK * scale
    ride = np.log(b / a)
    shift = np.array([moved(r) for r in rows])
    return {
        "service": x[:, [0]],
        "supply": x[:, [0, 3]],
        "agents": ride[:, None],
        "integrated": np.column_stack([x[:, 0], ride * shift]),
    }


def fixed(rows):
    x = np.array([r["inputs"] for r in rows])
    log = {k: np.log1p([max(r["frozen"][k], -0.95) for r in rows]) for k in ("morning", "fullDay")}
    return {"zero": np.zeros(len(rows)), "rule": 0.55 * x[:, 3] + 0.30 * x[:, 0], **log}


def robust(x, y, s, ridge=4.0, cut=1.5):
    """Huber-weighted ridge through the origin. No service change means no effect."""
    b = np.zeros(x.shape[1])
    for _ in range(100):
        e = (y - x @ b) / s
        w = np.minimum(1, cut / np.maximum(np.abs(e), 1e-9)) / s**2
        b = np.linalg.solve(x.T @ (x * w[:, None]) + ridge * np.eye(len(b)), x.T @ (w * y))
    return b


def fold(group):
    return int(sha256(group.encode()).hexdigest(), 16) % 10


def cluster(values, groups, seed=63, draws=20000):
    """Mean and 95% interval, resampling whole ticket groups."""
    _, at = np.unique(groups, return_inverse=True)
    total, size = np.bincount(at, values), np.bincount(at)
    pick = np.random.default_rng(seed).integers(len(size), size=(draws, len(size)))
    means = total[pick].sum(axis=1) / size[pick].sum(axis=1)
    return float(np.mean(values)), np.quantile(means, [0.025, 0.975]).tolist()


def assess(rows, curve):
    """Every number shown for a set of scored steps."""
    if not rows:
        return {"n": 0}
    y = np.array([r["observed"]["effect"] for r in rows])
    base = np.array([r["observed"]["base"] for r in rows])
    groups = np.array([r["group"] for r in rows])
    pred = {k: np.array([r["pred"][k] for r in rows]) for k in MODELS}
    error = {k: np.abs(y - v) for k, v in pred.items()}
    big = np.abs(pred["rule"]) > 0.02
    out = {
        "n": len(rows),
        "groups": len(set(groups)),
        "noise": 100 * float(effects.typical(curve, base, "mean").mean()),
        "effect": 100 * float(y.mean()),
        "models": {},
        "gain": {},
    }
    for k in MODELS:
        rank = spearmanr(y, pred[k])[0] if np.ptp(pred[k]) > 0 else None
        out["models"][k] = {
            "mae": 100 * float(error[k].mean()),
            "median": 100 * float(np.median(error[k])),
            "bias": 100 * float((pred[k] - y).mean()),
            "rank": None if rank is None or np.isnan(rank) else float(rank),
            "sign": float((np.sign(pred[k]) == np.sign(y))[big].mean()) if k != "zero" and big.any() else None,
        }
    for k in MODELS:
        if k != PRIMARY:
            mean, interval = cluster(100 * (error[k] - error[PRIMARY]), groups)
            out["gain"][k] = {"mean": mean, "interval": interval}
    for level in ("80", "95"):
        half = np.array([r["half"][level] for r in rows])
        out["coverage" + level] = float((error[PRIMARY] <= half).mean())
    return out


def summarize(rows, curve):
    return {
        "all": assess(rows, curve),
        "frequency": assess([r for r in rows if not moved(r)], curve),
        "stops": assess([r for r in rows if moved(r)], curve),
    }


def interval(row, base, record):
    """Half-widths in logs, from development errors on routes of the same type."""
    unit = float(effects.typical(record["noise"], base))
    return {k: v * unit for k, v in record["widths"]["stops" if moved(row) else "frequency"].items()}


def code():
    files = [HERE / k for k in ("registry.py", "panel.py", "effects.py", "features.py", "study.py", "feeds.json")]
    return {**full_day.code(), **{"evidence/" + f.name: digest(f) for f in files}}


def forecast(folder):
    """Fit on development routes, predict the others, seal. Reads no held count."""
    if folder.exists():
        raise FileExistsError(folder)
    began = time.time()
    dev, hold, new, held = cohorts()
    _, levels, sources = panel.development()
    leaked = [(m, g) for r in hold for _, m in r["pairs"] for g in [r["group"]] if g in levels[m]]
    if leaked:
        raise ValueError(f"Held counts already loaded: {leaked[:3]}")
    same = registry.unchanged(registry.months())
    peers = effects.Peers(levels, same, held)
    placebo = peers.placebo()
    curve = effects.noise(placebo)
    earlier = {}
    for g, end, operator in same:
        earlier.setdefault(g, []).append((end, operator))
    for r in dev + hold:
        r["peers"] = {e: float(peers.expected(r["group"], e, r["operator"])) for _, e in r["pairs"]}
        r["before"] = {
            e: float(peers.expected(r["group"], e, o))
            for e, o in earlier.get(r["group"], [])
            if e <= r["between"][0]
        }
    for r in dev:
        r["observed"] = effects.observe(r, levels)
        r["trend"] = trend(r, levels)
    dev = [r for r in dev if r["observed"]]
    rows = dev + hold + new
    for r, x in zip(rows, features.build(rows)):
        r["inputs"] = x
    dev, hold, new = ([r for r in part if r["inputs"]] for part in (dev, hold, new))
    rows = dev + hold + new
    agents(rows)

    scale = max(1.0, float(np.median([r["riders"][0] for r in dev])))
    y = np.array([r["observed"]["effect"] for r in dev])
    base = np.array([r["observed"]["base"] for r in dev])
    unit = effects.typical(curve, base)
    folds = np.array([fold(r["group"]) for r in dev])
    fits, crossed = {}, fixed(dev)
    for k, x in design(dev, scale).items():
        guess = np.zeros(len(y))
        for f in range(10):
            out = folds == f
            guess[out] = x[out] @ robust(x[~out], y[~out], 1.48 * unit[~out])
        crossed[k] = guess
        fits[k] = robust(x, y, 1.48 * unit).tolist()
    later = fixed(hold + new)
    for k, x in design(hold + new, scale).items():
        later[k] = x @ np.array(fits[k])
    for part, guess in ((dev, crossed), (hold + new, later)):
        for i, r in enumerate(part):
            r["pred"] = {k: float(guess[k][i]) for k in MODELS}
    score = np.abs(y - crossed[PRIMARY]) / unit
    kinds = np.array([moved(r) for r in dev])
    record = {
        "protocol": PROTOCOL,
        "primary": PRIMARY,
        "split": panel.reserve()[1],
        "sources": sources,
        "feeds": {m: supply.network(m)["sha"] for m in registry.months(True)},
        "code": code(),
        "cutoff": registry.LAST_TICKETS,
        "noise": curve,
        "placebo": {
            "n": len(placebo),
            "mae": 100 * float(np.mean([abs(p["effect"]) for p in placebo])),
            "median": 100 * float(np.median([abs(p["effect"]) for p in placebo])),
        },
        "scale": scale,
        "fits": fits,
        "widths": {
            name: {str(q): float(np.quantile(score[mask], q / 100)) for q in (80, 95)}
            for name, mask in (("stops", kinds), ("frequency", ~kinds))
        },
        "development": dev,
        "holdout": hold,
        "prospective": new,
        "runtime": time.time() - began,
    }
    for r in dev:
        r["half"] = interval(r, r["observed"]["base"], record)
    gains = [
        abs(r["observed"]["effect"]) - abs(r["observed"]["effect"] - r["pred"][PRIMARY]) for r in dev
    ]
    record["expected"] = {
        "gain": 100 * float(np.mean(gains)),
        "error": 100 * float(np.std(gains) / np.sqrt(len(hold))),
    }
    return seal(folder, record)


def trend(row, levels):
    """Peer-adjusted change in the years before the step. Should be about zero."""
    values = []
    for end, expected in row["before"].items():
        a = levels[str(int(end) - 100)].get(row["group"], 0)
        b = levels[end].get(row["group"], 0)
        if a >= effects.FLOOR and b > 0:
            values.append(np.log(b / a) - expected)
    return float(np.mean(values)) if values else None


def calculate(record, levels):
    rows = []
    for r in record["holdout"]:
        s = {**r, "observed": effects.observe(r, levels), "trend": trend(r, levels)}
        if s["observed"]:
            s["half"] = interval(r, s["observed"]["base"], record)
        rows.append(s)
    scored = [r for r in rows if r["observed"]]
    return {"rows": rows, "summary": summarize(scored, record["noise"])}


def score(folder):
    record, sha = load(folder)
    if code() != record["code"]:
        raise ValueError("Forecast implementation changed")
    path = folder / "outcomes.json"
    if not path.exists():
        opened = panel.outcomes(folder)
        with path.open("x") as f:
            json.dump(opened, f)
    return study(folder)


def study(folder=REFERENCE):
    """The locked record and results recomputed from the opened counts."""
    record, sha = load(folder)
    results, path = None, folder / "outcomes.json"
    if path.exists():
        opened = json.loads(path.read_bytes())
        if opened["forecast"] != sha:
            raise ValueError("Outcomes belong to another forecast")
        results = calculate(record, opened["levels"])
    return {
        "run": record,
        "sha": sha,
        "development": summarize(record["development"], record["noise"]),
        "results": results,
    }


def variants(folder=REFERENCE):
    """Development only: denser sampling and one to three itineraries per trip."""
    record, _ = load(folder)
    dev = record["development"]
    p, _ = demand.generate()
    beta = np.array(full_day.study(blind=True)["run"]["fit"]["beta"])
    totals = simulate.run(dev, p, beta)
    y = np.array([r["observed"]["effect"] for r in dev])
    s = 1.48 * effects.typical(record["noise"], [r["observed"]["base"] for r in dev])
    folds = np.array([fold(r["group"]) for r in dev])
    kinds = np.array([moved(r) for r in dev])
    out = {}
    for k in range(3):
        rows = [{**r, "riders": t.tolist()} for r, t in zip(dev, totals[k])]
        x = design(rows, max(1.0, float(np.median(totals[k][:, 0]))))["integrated"]
        guess = np.zeros(len(y))
        for f in range(10):
            guess[folds == f] = x[folds == f] @ robust(x[folds != f], y[folds != f], s[folds != f])
        error = 100 * np.abs(y - guess)
        out[str(k + 1)] = {
            "stops": float(error[kinds].mean()),
            "frequency": float(error[~kinds].mean()),
            "riders": float(np.median(totals[k][:, 0])),
        }
    (folder / "variants.json").write_text(json.dumps(out, indent=1))
    return out


if __name__ == "__main__":
    command, folder = sys.argv[1], Path(sys.argv[2]) if len(sys.argv) > 2 else ROOT / "study"
    print(json.dumps({"forecast": forecast, "score": lambda f: score(f)["results"]["summary"],
                      "variants": variants}[command](folder), indent=1))
