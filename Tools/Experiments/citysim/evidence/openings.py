"""Weekday taps on a new line, forecast from existing trams and buses, then opened once."""

import csv
import json
import shutil
import sys
from collections import Counter, defaultdict
from functools import lru_cache
from pathlib import Path
from urllib.request import urlopen
from zipfile import ZipFile

import numpy as np
from scipy.spatial import cKDTree
from scipy.stats import t as student

from ..full_day import demand
from ..full_day import study as full_day
from ..gtfs import TransitNetwork
from ..gtfs.census import digest, project
from ..gtfs.network import fold
from ..line11 import ROOT as ARCHIVE
from ..line11.forecast import load, seal
from ..line11.score import clean, outcome_rows, stamp
from ..shifts import market, supply, tickets
from . import HERE, REFERENCE, ROOT, effects, features, panel, registry, simulate
from .study import robust

FOLDER = REFERENCE / "openings"
YEARS = ("202306", "202406")  # June windows used to fit
LINES = {r["group"]: r for r in json.loads((HERE / "openings.json").read_bytes())}
# First June at least five months after opening that the archives cover.
TARGETS = {
    "A02371": ("IDFM:C02317", "202306"),
    "A02373": ("IDFM:C02344", "202306"),
    "A02527": ("IDFM:C02528", "202406"),
    "A02708": ("IDFM:C02529", "202406"),
    "A02710": ("IDFM:C02666", "202606"),
}
# T4 shares its two busiest stops with other lines and T14 shares Esbly.
SKIP = {"A01761", "A02945"}
# Station codes of lines counted at stations. T12 took over four RER C stations with their codes.
T13 = ("48090", "48092", "48093", "48094")
GATED = {
    "A02225": {f"800|800|{i}" for i in range(1201, 1208)},
    "A02373": {f"800|800|{i}" for i in T13},
    "A02708": {f"800|854|{i}" for i in range(1208, 1224)}
    | {f"800|803|{i}" for i in (184, 335, 474, 639)},
}
STOPS = {"A02225": 7, "A02373": 12, "A02708": 16}
MASSY = {"800|803|522", "800|854|1208"}  # RER C gates at Massy, relabelled T12 in July 2023
OFFICIAL = json.loads((HERE / "projections.json").read_bytes())
PROTOCOL = (
    "Mean weekday taps in the first June window at least five months after opening, given the timetable "
    "of that window. Error is the absolute log ratio of forecast to taps, averaged over lines. The model with "
    "the lowest leave-one-line-out error on existing trams is primary. Ranges use those errors. T12 counts "
    "only what was added at the Massy gates it shares with the RER C. C1 has no published "
    "counts, and its ten-seat cabins are not tram runs, so only the agents apply there. Bus routes "
    "near T10 and T12 are secondary and not blind: their counts were loaded for the earlier study."
)
MODELS = {
    "runs": "Typical taps per tram run",
    "direct": "Fitted runs and catchment",
    "agents": "Full-day agents, one scale",
    "blend": "Mean of agents and fitted runs and catchment",
}


def rail(month, codes):
    """Mean weekday taps per station. One station can switch codes inside the window."""
    year, m = month[:4], int(month[4:])
    if m != 6:
        raise ValueError("June windows only")
    if year == "2026":
        path = ROOT / "rail-2026-2.csv"
        if not path.exists():
            url = "https://data.iledefrance-mobilites.fr/api/explore/v2.1/catalog/datasets/validations-reseau-ferre-nombre-validations-par-jour-2eme-trimestre/exports/csv"
            with urlopen(url, timeout=300) as f, path.with_suffix(".part").open("wb") as out:
                shutil.copyfileobj(f, out)
            path.with_suffix(".part").replace(path)
        source = path.open(encoding="utf-8-sig")
        rows = csv.reader(source, delimiter=";")
        header = [k.replace("_", "") for k in next(rows)]
    else:
        path = ARCHIVE / f"raw/ferre-{year}.zip"
        source = ZipFile(path)
        (member,) = [n for n in source.namelist() if ("S1_NB" in n or "T2_NB" in n)]
        rows = outcome_rows(source, member)
        header = [k.replace("_", "") for k in next(rows)]
    day = header.index("jour" if "jour" in header else "date")
    ids = [header.index(k) for k in ("codestiftrns", "codestifres", "codestifarret", "libellearret")]
    value = header.index("nbvald")
    window = {d.isoformat() for d in tickets.dates(month)}
    daily = defaultdict(Counter)
    with source:
        for row in rows:
            if not row or not row[day]:
                continue
            *code, label = (clean(row[i]) for i in ids)
            code = "|".join(code)
            if code not in codes:
                continue
            if code == "800|854|1214":  # the RER C station next to it has another code
                label = "EPINAY T12"
            when = stamp(row[day])
            if when in window:
                raw = clean(row[value])
                if not raw.isdigit() and "5" not in raw:
                    raise ValueError(raw)
                daily[fold(label.removesuffix(" T12"))][when] += int(raw) if raw.isdigit() else 2.5
    return {k: v for k, c in daily.items() if (v := tickets.average(month, c)) is not None}, digest(path)


def taps(month, groups):
    """Mean weekday taps per ticket group, from line files or station files."""
    found, sha = tickets.extract([month], {month: set(groups) - GATED.keys()})
    out = {g: {"taps": v} for g, v in found[month].items()}
    sources = {month: sha}
    for g in groups & GATED.keys():
        stops, sources[month + "-rail"] = rail(month, GATED[g])
        total = sum(stops.values())
        out[g] = {"taps": total, "stops": stops, "missing": STOPS[g] - len(stops)}
        if g == "A02708":  # keep only what the tram added at the shared RER C gates
            shared = sum(rail("202306", MASSY)[0].values())
            out[g].update(shared=shared, taps=total - shared)
    return out, sources


@lru_cache(None)
def routes(month):
    """Cached bus and rail routes with distinct runs, plus the cable car they leave out."""
    registry.fetch(month)
    found = dict(features.network(month).routes)
    key, first = TARGETS["A02710"]
    if month == first:
        found[key] = cable(month, key)
    return found


def cable(month, key):
    feed = supply.network(month)
    with TransitNetwork(supply.ROOT / month) as n:
        g = n._graph(feed["date"])
        g = g[g[:, 5] == n.route_key[key]]
        stops, at = np.unique(g[:, 2], return_inverse=True)
        hour = g[:, 0] // 3600 % 24
        band = np.where((hour >= 7) & (hour < 10), 0, np.where((hour >= 16) & (hour < 20), 1, 2))
        freq = np.zeros((len(stops), 3))
        np.add.at(freq, (at, band), 1)
        calls = np.column_stack([project(n._positions)[stops], freq])
        return {"line": "C1", "mode": "cable", "operator": "", "runs": len(np.unique(g[:, 4])), "calls": calls}


def catchment(month, key):
    """Residents and jobs near a stop, with the distance decay of the earlier studies."""
    geo = features.geography()
    mass, _ = _activity(month)
    xy = np.asarray(routes(month)[key]["calls"])[:, :2]
    ids = np.unique(np.concatenate(geo.tree.query_ball_point(xy, 650))).astype(int)
    far = np.linalg.norm(geo.xy[ids][:, None] - xy[None], axis=2).min(axis=1)
    return float(mass[ids].sum(axis=1) @ np.maximum(0, 1 - far / 650) ** 1.35)


@lru_cache(None)
def _activity(month):
    return market.activity(features.geography(), month)


def existing():
    """Trams and buses already open in both June windows. No reserved line."""
    groups, _ = supply.registry()
    single = Counter(groups.values())
    out = []
    for month in YEARS:
        for key, r in routes(month).items():
            g = groups.get(key)
            tram = r["mode"] == "tram"
            if not g or g in LINES or g in SKIP or not (tram or r["mode"] == "bus" and single[g] == 1):
                continue
            if r["runs"] >= 8:
                out.append({"key": key, "group": g, "line": r["line"], "month": month, "tram": tram, "runs": r["runs"]})
    return out


def describe(rows):
    for r in rows:
        r["catchment"] = catchment(r["month"], r["key"])
    return [r for r in rows if r["catchment"] > 0]


def simulated(rows):
    """Expected boardings of each line from the frozen full-day agents."""
    p, _ = demand.generate()
    beta = np.array(full_day.study(blind=True)["run"]["fit"]["beta"])
    cases = [{"key": r["key"], "group": r["group"], "pairs": [[r["month"]] * 2]} for r in rows]
    extra = {m: {TARGETS["A02710"][0]: routes(m)[TARGETS["A02710"][0]]} for m in {r["month"] for r in rows} if m == "202606"}
    totals = simulate.run(cases, p, beta, extra)
    for r, v in zip(rows, totals[1, :, 0]):  # two itineraries, as in the frozen model
        r["riders"] = float(v)


def fit(rows):
    """Tram rows weigh as much as all bus rows together, so buses inform the slopes only."""
    tram = np.array([r["tram"] for r in rows])
    y = np.log([r["taps"] for r in rows])
    x = np.column_stack([~tram, tram, np.log([r["runs"] for r in rows]), np.log([r["catchment"] for r in rows])]).astype(float)
    w = np.sqrt(np.where(tram, 1 / tram.sum(), 1 / max(1, (~tram).sum())))
    own = [r for r in rows if r["tram"]]
    return {
        "direct": np.linalg.lstsq(x * w[:, None], y * w, rcond=None)[0].tolist(),
        "runs": float(np.median([np.log(r["taps"] / r["runs"]) for r in own])),
        "agents": float(np.median([np.log(r["taps"] / r["riders"]) for r in own])),
    }


def predict(r, model):
    _, tram, runs, near = model["direct"]
    direct = tram + runs * np.log(r["runs"]) + near * np.log(r["catchment"])
    agents = model["agents"] + np.log(r["riders"])
    logs = {"runs": model["runs"] + np.log(r["runs"]), "direct": direct, "agents": agents, "blend": (direct + agents) / 2}
    return {k: float(np.exp(v)) for k, v in logs.items()}


def crossed(rows):
    """Predict each tram from the other trams."""
    out = []
    for g in sorted({r["group"] for r in rows if r["tram"]}):
        model = fit([r for r in rows if r["group"] != g])
        out += [{**r, "pred": predict(r, model)} for r in rows if r["group"] == g]
    return out


def errors(rows):
    """Mean absolute log error per line, then across lines, so no line counts twice."""
    out = {}
    for k in MODELS:
        by = defaultdict(list)
        for r in rows:
            by[r["group"]].append(abs(np.log(r["pred"][k] / r["taps"])))
        out[k] = float(np.mean([np.mean(v) for v in by.values()]))
    return out


def training():
    rows = describe(existing())
    sources = {}
    for month in YEARS:
        use = {r["group"] for r in rows if r["month"] == month}
        found, sha = taps(month, use)
        sources.update(sha)
        for r in rows:
            if r["month"] == month:
                r["taps"] = found.get(r["group"], {}).get("taps", 0)
    rows = [r for r in rows if r["taps"] >= 50]
    simulated([r for r in rows if r["tram"]])
    return rows, sources


def nearby(ends, levels):
    """Existing bus routes with stops within 500 m of new rail stops, and their peers' growth."""
    groups, _ = supply.registry()
    single = Counter(groups.values())
    out = []
    for end in ends:
        start = str(int(end) - 100)
        old, new = routes(start), routes(end)
        stops = {}
        for key, r in new.items():
            if r["mode"] in ("bus", "train"):
                continue
            same = [x["calls"][:, :2] for x in old.values() if x["mode"] != "bus" and x["line"] == r["line"]]
            xy = r["calls"][:, :2]
            if same:
                xy = xy[cKDTree(np.vstack(same)).query(xy)[0] > 400]
            if len(xy):
                stops[r["line"]] = cKDTree(xy)
        for key in old.keys() & new.keys():
            a, b, g = old[key], new[key], groups.get(key)
            if not g or single[g] > 1 or a["mode"] != "bus" or min(a["runs"], b["runs"]) < 8:
                continue
            near = {
                k: max(float((t.query(r["calls"][:, :2])[0] < 500).mean()) for r in (a, b))
                for k, t in stops.items()
            }
            if near and max(near.values()) >= 0.05:
                line = max(near, key=near.get)
                out.append({
                    "group": g, "line": b["line"], "operator": b["operator"], "end": end, "rail": line,
                    "near": near[line], "reserved": max(near.get(k, 0) for k in ("T10", "T12")) >= 0.05,
                    "service": float(np.log(b["runs"] / a["runs"])),
                })
    peers = effects.Peers(levels, registry.unchanged(registry.months()), {r["group"] for r in out})
    for r in out:
        r["peers"] = {r["end"]: float(peers.expected(r["group"], r["end"], r["operator"]))}
        r["pairs"] = [[str(int(r["end"]) - 100), r["end"]]]
    return out


def buses(noise):
    """Fit the bus response on other openings, then predict the reserved corridors."""
    _, levels, _ = panel.development()
    rows = nearby(("202406", "202409", "202501", "202503"), levels)
    train = []
    for r in rows:
        if not r["reserved"] and not (r["end"] == "202406" and r["rail"] != "T3b"):  # M11 and M14 opened that month
            seen = effects.observe(r, levels)
            if seen:
                train.append({**r, **seen})
    x = np.array([[r["service"], r["near"]] for r in train])
    s = 1.48 * effects.typical(noise, [r["base"] for r in train])
    beta = robust(x, np.array([r["effect"] for r in train]), s)
    held = [r for r in rows if r["end"] == "202406" and r["rail"] in ("T10", "T12") and r["near"] >= 0.3]
    for r in held:
        r["pred"] = float(beta @ [r["service"], r["near"]])
    return {"beta": beta.tolist(), "n": len(train), "routes": held}


def code():
    files = ("openings.py", "openings.json", "projections.json", "simulate.py", "effects.py", "features.py", "registry.py")
    return {**full_day.code(), **{"evidence/" + n: digest(HERE / n) for n in files}}


def forecast(folder):
    """Fit on existing lines, predict the reserved ones, seal. Reads no reserved count."""
    if folder.exists():
        raise FileExistsError(folder)
    rows, sources = training()
    trams = crossed(rows)
    scale = errors(trams)
    primary = min(scale, key=scale.get)
    by = defaultdict(list)
    for r in trams:
        by[r["group"]].append(np.log(r["taps"] / r["pred"][primary]))
    miss = np.array([np.mean(v) for v in by.values()])
    spread = float(np.sqrt(np.mean(miss**2) * (1 + 1 / len(miss))))
    half = {str(q): float(spread * student.ppf(0.5 + q / 200, len(miss))) for q in (80, 95)}
    model = fit(rows)
    targets = describe([
        {"key": k, "group": g, "line": LINES[g]["name"], "month": m, "tram": True, "runs": routes(m)[k]["runs"]}
        for g, (k, m) in TARGETS.items()
    ])
    simulated(targets)
    ratio = [
        r["taps"] / (OFFICIAL["existing"][r["line"]] * 1e6 / OFFICIAL["days"]) for r in trams if r["month"] == "202306"
    ]
    for r in targets:
        r["pred"] = predict(r, model)
        r["pred"]["official"] = float(np.median(ratio)) * OFFICIAL["projected"][r["group"]]["perDay"]
    noise = load(REFERENCE)[0]["noise"]
    return seal(folder, {
        "protocol": PROTOCOL, "primary": primary, "models": MODELS, "code": code(), "sources": sources,
        "feeds": {m: supply.network(m)["sha"] for m in (*YEARS, "202606")},
        "fit": model, "half": half, "trams": trams, "error": scale, "lines": len(rows),
        "ratio": {"values": ratio, "median": float(np.median(ratio))}, "targets": targets, "buses": buses(noise),
    })


def score(folder):
    """Open the reserved counts once, against the sealed forecast."""
    record, sha = load(folder)
    if code() != record["code"]:
        raise ValueError("Forecast implementation changed")
    path = folder / "outcomes.json"
    if not path.exists():
        found = {}
        for month in ("202306", "202406", "202506", "202606"):
            use = {g for g, (_, m) in TARGETS.items() if m <= month}
            found[month], _ = taps(month, use)
        before, _ = rail("202306", {f"800|803|{i}" for i in (184, 335, 474, 639)})
        with path.open("x") as f:
            json.dump({"forecast": sha, "taps": found, "before": before}, f, indent=1)
    return study(folder)


def study(folder=FOLDER):
    record, sha = load(folder)
    path, rows = folder / "outcomes.json", record["targets"]
    out = {"run": record, "sha": sha, "rows": rows, "results": None}
    if not path.exists():
        return out
    opened = json.loads(path.read_bytes())
    if opened["forecast"] != sha:
        raise ValueError("Outcomes belong to another forecast")
    for r in rows:
        seen = opened["taps"][r["month"]].get(r["group"])
        r["observed"] = seen if seen and seen["taps"] > 0 else None
        r["later"] = {m: v[r["group"]]["taps"] for m, v in opened["taps"].items() if m > r["month"] and r["group"] in v and v[r["group"]]["taps"] > 0 and v[r["group"]].get("missing", 0) < 3}
    scored = [{**r, "taps": r["observed"]["taps"]} for r in rows if r["observed"]]
    names = [k for k in scored[0]["pred"] if all(k in r["pred"] for r in scored)]
    out["results"] = {
        "n": len(scored),
        "error": {k: float(np.mean([abs(np.log(r["pred"][k] / r["taps"])) for r in scored])) for k in names},
        "bias": {k: float(np.mean([np.log(r["pred"][k] / r["taps"]) for r in scored])) for k in names},
        "covered": {q: sum(abs(np.log(r["taps"] / r["pred"][record["primary"]])) <= h for r in scored) for q, h in record["half"].items()},
        "before": opened["before"],
    }
    return out


if __name__ == "__main__":
    command, folder = sys.argv[1], Path(sys.argv[2]) if len(sys.argv) > 2 else FOLDER
    print(json.dumps({"forecast": forecast, "score": lambda f: score(f)["results"]}[command](folder), indent=1))
