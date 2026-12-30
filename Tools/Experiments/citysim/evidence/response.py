"""Agents that know where people live and may shift their departure, refitted and locked."""

import json
import sys
from hashlib import sha256
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from numba import njit
from scipy.optimize import minimize
from scipy.special import expit
from scipy.stats import t as student

from ..activity import population as pop
from ..activity import sources as src
from ..full_day import demand
from ..full_day import study as full_day
from ..full_day.paths import disruptions
from ..gtfs import TransitNetwork
from ..gtfs.assignment import access_links, scan
from ..gtfs.census import digest, project
from ..line11.forecast import load, seal
from ..shifts import supply
from . import HERE, REFERENCE, ROOT, effects, openings, panel, registry, simulate
from . import study as changes
from .study import fold, robust

FOLDER = REFERENCE / "response"

NAMES = ("slope", "early", "headway", "change", "spread")
START = ((0.4, 0.6, 0.1, 6, 20), (0.8, 0.3, 0.4, 12, 35))
STEP = (0.3, 0.4, 0.2, 5, 12)
HIGH = (3, 3, 2, 30, 60)
SMALL = 3  # riders added before a logarithm, in sampled units of 30 residents
MODELS = {
    "direct": "Runs and catchment",
    "frozen": "Frozen agents, one scale",
    "agents": "Refitted agents, one scale",
    "stack": "Runs, catchment and refitted agents",
}
PROTOCOL = (
    "Five behaviour weights are fitted on half of the bus groups, from 2023 taps and from past service "
    "changes. The other half and the nine existing trams check them. The home region effect comes from the "
    "travel survey. The primary level model is the one with the lowest error on the bus groups held out. T9, "
    "T10, T12 and T13 were opened before this work and motivated it, so they are not a test. C1 and the "
    "June to September 2026 changes are unseen. C1 is forecast by the refitted agents alone, because ten-seat "
    "cabins are not tram runs. The changes compare refitted with frozen agents by mean absolute error in log "
    "points, on routes whose stops moved."
)
SHIFTS = (-900, 0, 900)  # seconds around the wanted departure
# Option columns: access, shift of departure, wait at changes, ride, changes, found, uses the line, headway.


def region(p):
    """Home region of each trip: Paris, inner ring, outer ring. Repeats the first draw of demand.generate."""
    _, _, zones, _, ages = zip(*src.read_grid())
    q, _ = pop.sample(np.array(zones), np.array(ages), np.random.default_rng(421), 30)
    if len(q["region"]) <= p["person"].max():
        raise ValueError("Population draw changed")
    return q["region"][p["person"]].astype(int)


@njit(cache=True)
def _describe(rows, freq, at, offsets, legs, arrivals, target):
    out = np.zeros((len(at), 8), np.float32)
    avoid = np.full(len(at), -1, np.int32)
    for i in range(len(at)):
        if arrivals[i] < 0:
            continue
        now, longest = at[i], -1
        for j in range(offsets[i], offsets[i + 1]):
            start, end, access = legs[j]
            dep, line, arr = rows[start, 0], rows[start, 5], rows[end, 1]
            out[i, 0] += access
            out[i, 1 if j == offsets[i] else 2] += dep - now - access
            out[i, 3] += arr - dep
            out[i, 7] = max(out[i, 7], freq[start])
            if arr - dep > longest:
                avoid[i], longest = line, arr - dep
            if line == target[i]:
                out[i, 6] = 1
            now = arr
        out[i, 0] += arrivals[i] - now
        out[i, 4] = offsets[i + 1] - offsets[i] - 1
        out[i, 5] = 1
        if out[i, 6]:
            avoid[i] = target[i]
    out[:, :4] /= 60
    return out, avoid


def headways(graph):
    """Minutes between departures of the same line at the same stop, over the surrounding hour."""
    key = graph[:, 5].astype("i8") << 32 | graph[:, 2].astype("i8")
    code = np.unique(key, return_inverse=True)[1].astype("i8") * 400000 + graph[:, 0]
    seen = np.unique(code)  # a trip published twice counts once
    count = np.searchsorted(seen, code + 1800) - np.searchsorted(seen, code - 1800)
    return (60 / np.maximum(count, 1)).astype("f4")


def route(month, p, ids, keys, workers=5):
    """Options for each trip when it may leave a quarter of an hour earlier or later.

    Leaving at one exact minute lets a line win only when its vehicle comes next,
    so riders fall almost in step with departures whatever the waiting penalty is.
    Column "first" becomes minutes between the wanted departure and the real one.
    """
    registry.fetch(month)
    feed = supply.network(month)
    path = supply.COMMON / "design" if month == "202406" else supply.ROOT / month
    with TransitNetwork(path) as n:
        graph = n.interval(n._date(feed["date"]), 0, 93601).copy()
        disruptions(graph, n, feed["date"])
        points = np.vstack([p["origin"][ids], p["dest"][ids]]) / project([[1.0, 1.0]])
        access = access_links(n, points, simulate.RADIUS)
        i, wanted = np.arange(len(ids)), p["time"][ids]
        target = np.array([n.route_key.get(k, -2) for k in keys])
        freq, found = headways(graph), []
        for shift in SHIFTS:
            leave, avoid = np.clip(wanted + shift, 0, 86399), None
            requests = np.column_stack([i, i, i, i + len(ids), leave]).astype("i4")
            for _ in range(2):
                x, avoid = _describe(graph, freq, requests[:, 4], *scan(graph, requests, access, 120, workers, avoid), target)
                x[:, 1] += (leave - wanted) / 60
                found.append(x)
        return np.stack(found, axis=1)


def _month(task):
    month, folder, name, ids, keys = task
    path = folder / name
    if not path.exists():
        with np.load(folder / "people.npz") as f:
            p = {k: f[k] for k in f.files}
        part = path.with_suffix(".part.npy")
        np.save(part, route(month, p, ids, keys))
        part.replace(path)


def gather(cases, p, limits, folder):
    """Options before and after for each case, one process per month and a cache per month."""
    folder.mkdir(parents=True, exist_ok=True)
    if not (folder / "people.npz").exists():
        np.savez(folder / "people.npz", **p)
    extra = {"202606": {k: openings.routes("202606")[k] for k, m in openings.TARGETS.values() if m == "202606"}}
    drawn, saved = [None] * len(cases), simulate.LIMITS
    try:
        for size in set(limits):
            use = [i for i, v in enumerate(limits) if v == size]
            simulate.LIMITS = size
            for i, d in zip(use, simulate.sample([cases[i] for i in use], p, extra)):
                drawn[i] = d
    finally:
        simulate.LIMITS = saved
    tasks, uses, files = [], {}, {}
    survey = np.random.default_rng(50).choice(len(p["time"]), 60000, replace=False)[:30000]
    for m in sorted({m for c in cases for m in c["pairs"][0]}):
        use = uses[m] = [i for i, c in enumerate(cases) if m in c["pairs"][0] and len(drawn[i][0])]
        ids = np.concatenate([drawn[i][0] for i in use])
        keys = [cases[i]["key"] for i in use for _ in drawn[i][0]]
        files[m] = f"{m}-{sha256(ids.tobytes() + json.dumps(keys).encode()).hexdigest()[:12]}.npy"
        tasks.append((m, folder, files[m], ids, keys))
    tasks.append(("202306", folder, "survey.npy", survey, [None] * len(survey)))
    tasks.sort(key=lambda t: -len(t[3]))
    with ProcessPoolExecutor(5) as pool:
        list(pool.map(_month, tasks))
    options = [{} for _ in cases]
    for m, use in uses.items():
        split = np.cumsum([len(drawn[i][0]) for i in use])[:-1]
        for i, x in zip(use, np.split(np.load(folder / files[m]), split)):
            options[i][m] = x
    return drawn, options, (survey, np.load(folder / "survey.npy"))


class Agents:
    """Riders of each case for any behaviour weights. Everything but the weights is fixed."""

    def __init__(self, p, drawn, options, survey, pairs):
        self.p, self.n = p, len(drawn)
        self.sides = [self._stack(drawn, options, [q[k] for q in pairs]) for k in (0, 1)]
        ids, x = survey
        served = x[..., 5].any(axis=1)
        self.ids, self.x = ids[served], x[served]
        self.transit = np.isin(p["mode"][self.ids], [3, 4]).astype(float)
        self.traits = self._traits(self.ids)

    def _stack(self, drawn, options, months):
        use = [i for i in range(self.n) if len(drawn[i][0])]
        ids = np.concatenate([drawn[i][0] for i in use]).astype(int)
        at = np.repeat(use, [len(drawn[i][0]) for i in use])
        weights = np.concatenate([drawn[i][1] for i in use])
        return np.concatenate([options[i][months[i]] for i in use]), at, ids, weights, self._traits(ids)

    def _traits(self, ids):
        p = self.p
        km = np.linalg.norm(p["origin"][ids] - p["dest"][ids], axis=1) / 1000
        return np.column_stack([
            np.ones(len(ids)), np.log1p(km), np.eye(10)[p["kind"][ids]],
            np.eye(6)[p["time"][ids] // 14400], np.eye(3)[p["region"][ids]],
        ])

    @staticmethod
    def cost(x, w):
        """Generalised minutes. Infrequent service costs through the longest headway on the way."""
        _, early, headway, change, _ = w
        c = 1.6 * x[..., 0] + early * np.abs(x[..., 1]) + 2 * x[..., 2] + x[..., 3] + change * x[..., 4] + headway * x[..., 7]
        return np.where(x[..., 5] > 0, c, 1e6)

    def survey(self, w):
        """Who uses transit, by home region, trip length, purpose and hour, given the service slope."""
        offset = -w[0] * np.minimum(self.cost(self.x, w).min(axis=1), 240) / 12
        x, y = self.traits, self.transit

        def loss(b):
            z = x @ b + offset
            return np.logaddexp(0, z).sum() - y @ z + b @ b, x.T @ (expit(z) - y) + 2 * b

        return minimize(loss, np.zeros(x.shape[1]), jac=True, method="L-BFGS-B").x

    def riders(self, w):
        """Best option on the line against best option without it, so frequent lines earn no extra copies."""
        b, out = self.survey(w), []
        for x, at, _, weights, traits in self.sides:
            c, on = self.cost(x, w), x[..., 6] > 0
            line, other = np.where(on, c, 1e6).min(axis=1), np.where(on, 1e6, c).min(axis=1)
            use = expit(traits @ b - w[0] * np.minimum(np.minimum(line, other), 240) / 12)
            share = np.where(line < 1e5, expit(np.clip((other - line) / w[4], -500, 500)), 0)
            out.append(np.bincount(at, weights * use * share, self.n))
        return np.column_stack(out)

    def frozen(self):
        """The full-day agents, unchanged. The unshifted options are exactly their two itineraries."""
        beta, out = np.array(full_day.study(blind=True)["run"]["fit"]["beta"]), []
        for x, at, ids, weights, _ in self.sides:
            x = x[:, 2:4]
            old = np.stack([x[..., 0], x[..., 1] + x[..., 2], x[..., 3], x[..., 4], x[..., 5], x[..., 6]], axis=-1)
            d, share = simulate.behavior.features(self.p, ids, simulate.unique(old))
            out.append(np.bincount(at, weights * expit(d @ beta) * (share * old[:, :, 5]).sum(axis=1), self.n))
        return np.column_stack(out)


def response(riders):
    return np.log((riders[:, 1] + 5) / (riders[:, 0] + 5))


def calibrate(agents, level, taps, change, effect):
    """Weights with the lowest error on training buses and training changes, equally weighted."""

    def loss(w):
        if min(w) < 0 or w[4] < 3 or any(a > b for a, b in zip(w, HIGH)):
            return 9.0
        r = agents.riders(w)
        e = np.log(taps) - np.log(r[level, 0] + 1)
        return float(np.abs(e - np.median(e)).mean() + np.abs(effect - response(r[change])).mean())

    best = None
    for start in START:
        simplex = np.vstack([start, np.array(start) + np.diag(STEP)])
        r = minimize(loss, start, method="Nelder-Mead", options={"maxfev": 110, "xatol": 0.02, "fatol": 1e-4, "initial_simplex": simplex})
        best = r if best is None or r.fun < best.fun else best
    return [float(v) for v in best.x], float(best.fun)


def inputs(rows, name):
    """Columns of a level model after the bus and tram intercepts."""
    runs, near = (np.log([r[k] for r in rows]) for k in ("runs", "catchment"))
    new, old = (np.log(np.array([r[k] for r in rows]) + SMALL) for k in ("riders", "old"))
    return {"direct": [runs, near], "frozen": [old], "agents": [new], "stack": [runs, near, new]}[name]


def levels(rows, name):
    """Trams weigh as much as all buses together. Agents alone keep a slope of one."""
    tram = np.array([r["tram"] for r in rows])
    y = np.log([r["taps"] for r in rows])
    x = np.column_stack([~tram, tram, *inputs(rows, name)]).astype(float)
    if name in ("frozen", "agents"):
        return [float(np.median((y - x[:, 2])[v])) if v.any() else 0.0 for v in (~tram, tram)] + [1.0]
    w = np.sqrt(np.where(tram, 1 / max(1, tram.sum()), 1 / max(1, (~tram).sum())))
    return np.linalg.lstsq(x * w[:, None], y * w, rcond=None)[0].tolist()


def apply(rows, name, beta):
    tram = np.array([r["tram"] for r in rows])
    return np.column_stack([~tram, tram, *inputs(rows, name)]).astype(float) @ np.array(beta)


def check(rows):
    """Absolute log errors: held bus groups, then each tram predicted without itself."""
    train = [r for r in rows if r["train"]]
    held = [r for r in rows if not r["train"] and not r["tram"]]
    trams = sorted({r["group"] for r in rows if r["tram"]})
    buses, rail = {}, {}
    for k in MODELS:
        guess = apply(held, k, levels([r for r in train if not r["tram"]], k)) if held else []
        buses[k] = np.abs(guess - np.log([r["taps"] for r in held])).tolist()
        rail[k] = []
        for g in trams:
            beta = levels([r for r in rows if r["group"] != g], k)
            own = [r for r in rows if r["group"] == g]
            rail[k].append(float(np.mean(np.log([r["taps"] for r in own]) - apply(own, k, beta))))
    return buses, rail


def code():
    return {**changes.code(), **openings.code(), "evidence/response.py": digest(HERE / "response.py")}


def existing():
    """Every tram already open and 600 buses, with taps from June 2023 (trams also June 2024)."""
    _, counts, _ = panel.development()
    rows = [r for r in openings.describe(openings.existing()) if r["tram"] or r["month"] == "202306"]
    rows = [r for r in rows if r["tram"] or counts["202306"].get(r["group"], 0) >= effects.FLOOR]
    bus = [i for i, r in enumerate(rows) if not r["tram"]]
    pick = set(np.random.default_rng(7).choice(bus, 600, replace=False).tolist())
    rows = [r for i, r in enumerate(rows) if r["tram"] or i in pick]
    for m in openings.YEARS:
        found, _ = openings.taps(m, {r["group"] for r in rows if r["tram"] and r["month"] == m})
        for r in rows:
            if r["month"] == m:
                r["taps"] = found[r["group"]]["taps"] if r["tram"] else counts[m][r["group"]]
    for r in rows:
        r["train"] = not r["tram"] and fold(r["group"]) % 2 == 0
    return rows


def forecast(folder):
    """Fit, check, predict and seal. Reads no count of C1 or of September 2026."""
    if folder.exists():
        raise FileExistsError(folder)
    rows = existing()
    record, before = load(REFERENCE)
    registry.months(True)
    dev, seen, new = record["development"], record["holdout"], record["prospective"]
    lines = openings.describe([
        {"key": k, "group": g, "line": openings.LINES[g]["name"], "month": m, "tram": True, "runs": openings.routes(m)[k]["runs"]}
        for g, (k, m) in openings.TARGETS.items()
    ])
    p, _ = demand.generate()
    p["region"] = region(p)
    level = [{**r, "pairs": [[r["month"]] * 2]} for r in rows + lines]
    cases = level + dev + seen + new
    sizes = [(1000, 500) if r["tram"] else (300, 150) for r in level] + [(600, 300)] * (len(cases) - len(level))
    drawn, options, survey = gather(cases, p, sizes, ROOT / "response")
    agents = Agents(p, drawn, options, survey, [c["pairs"][0] for c in cases])
    a, b = len(rows), len(level)
    train = np.array([i for i, r in enumerate(rows) if r["train"]])
    half = np.array([b + i for i, r in enumerate(dev) if fold(r["group"]) % 2 == 0])
    effect = np.array([r["observed"]["effect"] for r in dev])
    weights, loss = calibrate(agents, train, np.array([rows[i]["taps"] for i in train]), half, effect[half - b])
    now, old = agents.riders(weights), agents.frozen()
    for r, v, u in zip(rows + lines, now, old):
        r["riders"], r["old"] = float(v[0]), float(u[0])

    buses, rail = check(rows)
    primary = min(MODELS, key=lambda k: np.mean(buses[k]))
    miss = np.array(rail[primary])
    spread = float(np.sqrt(np.mean(miss**2) * (1 + 1 / len(miss))))
    fits = {k: levels(rows, k) for k in MODELS}
    for r in lines:
        r["pred"] = {k: float(np.exp(apply([r], k, fits[k])[0])) for k in MODELS}

    # Changes keep the earlier integrated model and its fit, with the new agents where stops moved.
    unit = 1.48 * effects.typical(record["noise"], [r["observed"]["base"] for r in dev])
    folds = np.array([fold(r["group"]) for r in dev])
    trial = {}
    for name, v in (("frozen", old), ("agents", now)):
        parts = [[{**r, "riders": u.tolist()} for r, u in zip(part, v[i:])] for part, i in ((dev, b), (seen, b + len(dev)), (new, b + len(dev) + len(seen)))]
        scale = float(np.median(v[b : b + len(dev), 0]))
        x, y, z = (changes.design(part, scale)["integrated"] for part in parts)
        guess = np.zeros(len(dev))
        for f in range(10):
            guess[folds == f] = x[folds == f] @ robust(x[folds != f], effect[folds != f], unit[folds != f])
        beta = robust(x, effect, unit)
        trial[name] = {"beta": beta.tolist(), "development": guess.tolist(), "holdout": (y @ beta).tolist(), "prospective": (z @ beta).tolist()}
    still = np.array([not changes.moved(r) for r in dev])
    runs = np.array([np.log(r["runs"][1] / r["runs"][0]) for r in dev])
    slope = {k: float(robust(runs[still][:, None], v[still], unit[still], ridge=0)[0]) for k, v in (
        ("observed", effect), ("frozen", response(old[b : b + len(dev)])), ("agents", response(now[b : b + len(dev)])))}
    return seal(folder, {
        "protocol": PROTOCOL, "models": MODELS, "primary": primary, "code": code(), "changes": before,
        "weights": dict(zip(NAMES, weights)), "loss": loss, "rows": rows, "fits": fits, "buses": buses, "trams": rail,
        "half": {str(q): float(spread * student.ppf(0.5 + q / 200, len(miss))) for q in (80, 95)},
        "lines": lines, "elasticity": slope, "trial": trial,
        "prospective": [{k: r[k] for k in ("group", "line", "operator", "kind", "between", "pairs")} for r in new],
    })


def later(counts, folder=FOLDER):
    """Score the September 2026 changes once published. counts as in register.prospective."""
    from . import register

    record, _ = load(folder)
    at = {(r["group"], tuple(r["between"])): i for i, r in enumerate(record["prospective"])}
    rows = register.prospective(counts)["rows"]
    out = {}
    for name, use in (("stops", [r for r in rows if changes.moved(r)]), ("all", rows)):
        y = np.array([r["observed"]["effect"] for r in use])
        i = [at[r["group"], tuple(r["between"])] for r in use]
        out[name] = {"n": len(use), "zero": 100 * float(np.abs(y).mean())}
        for k, v in record["trial"].items():
            out[name][k] = 100 * float(np.abs(y - np.array(v["prospective"])[i]).mean())
    return out


def study(folder=FOLDER):
    """The locked record with the earlier outcomes. Those were open before the lock."""
    record, sha = load(folder)
    counted = {r["group"]: r["observed"]["taps"] for r in openings.study()["rows"] if r.get("observed")}
    held = changes.study()["results"]["rows"]
    gap = lambda k, rows, y: 100 * float(np.mean([abs(a - b) for a, b in zip(record["trial"][k][rows], y) if b is not None]))
    dev = [r["observed"]["effect"] for r in load(REFERENCE)[0]["development"]]
    late = [r["observed"]["effect"] if r["observed"] else None for r in held]
    out = {
        "sha": sha, "run": record,
        "buses": {k: float(np.exp(np.mean(v))) for k, v in record["buses"].items()},
        "trams": {k: float(np.exp(np.mean(np.abs(v)))) for k, v in record["trams"].items()},
        "opened": {k: float(np.exp(np.mean([abs(np.log(r["pred"][k] / counted[r["group"]])) for r in record["lines"] if r["group"] in counted]))) for k in MODELS},
        "changes": {k: {"development": gap(k, "development", dev), "holdout": gap(k, "holdout", late)} for k in ("frozen", "agents")},
        "gain": {},
    }
    groups = [r["group"] for r in record["rows"] if not r["train"] and not r["tram"]]
    for k in MODELS:
        if k != record["primary"]:
            mean, interval = changes.cluster(np.subtract(record["buses"][k], record["buses"][record["primary"]]), groups)
            out["gain"][k] = [mean, *interval]
    return out


if __name__ == "__main__":
    folder = Path(sys.argv[2]) if len(sys.argv) > 2 else FOLDER
    if sys.argv[1] == "forecast":
        forecast(folder)
    d = study(folder)
    print(json.dumps({**{k: v for k, v in d.items() if k != "run"}, **{k: d["run"][k] for k in ("primary", "weights", "elasticity", "half", "lines", "fits")}}, indent=1))
