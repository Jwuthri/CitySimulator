"""Parallel contextual search. Fit a shared response surface after each batch."""

import json
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import numpy as np
from scipy.spatial.distance import cdist

from ..gtfs.census import project


def features(sites):
    return np.asarray(
        [
            [
                s["nearby"] / 50000,
                min(len(s["hubs"]), 3),
                s["platforms"] / 25,
                np.log1p(np.sum(s["service"])) / 1.5,
                min(np.hypot(48.855 - s["lat"], 0.66 * (2.35 - s["lon"])) * 25, 1.5),
            ]
            for s in sites
        ]
    )


def coords(sites):
    return project([[s["lat"], s["lon"]] for s in sites])


def kernel(left, right):
    space = cdist(coords(left), coords(right))
    similar = cdist(features(left), features(right))
    pattern = np.equal.outer([s["track"] for s in left], [s["track"] for s in right])
    return (
        0.45 * np.exp(-0.5 * similar**2)
        + 0.35 * pattern
        + 0.20 * np.exp(-0.5 * (space / 450) ** 2)
    )


def learn(history, sites):
    """Kernel ridge posterior, with separate sampling noise for every trial."""
    if not history:
        return np.zeros(len(sites)), np.ones(len(sites))
    train = [h["site"] for h in history]
    hours = np.array([h["hours"] for h in history])
    scale = max(80.0, float(np.std(hours)))
    noise = (np.array([h["se"] for h in history]) / scale) ** 2 + 0.025
    k = kernel(train, train) + np.diag(noise)
    cross = kernel(sites, train)
    roots = np.linalg.cholesky(k)
    # Avoid matrix inversion. Use the same posterior to rank an entire batch.
    f = np.linalg.solve(roots, cross.T)
    pred = hours.mean() + f.T @ np.linalg.solve(roots, hours - hours.mean())
    sigma = scale * np.sqrt(np.maximum(0, 1 - (f * f).sum(0)))
    return pred, sigma


def design(atlas, pool, history, batch, round_id, seed):
    # After each round, let the agents move the most promising stops in
    # either direction. Coordinates are snapped to the actual line geometry.
    candidates = list(pool)
    rng = np.random.default_rng(seed + round_id)
    for h in sorted(history, key=lambda h: h["hours"] - 0.5 * h["se"], reverse=True)[
        :6
    ]:
        parent = h["site"]
        for sign in [-1, 1]:
            offset = sign * rng.uniform(55, 170)
            s = atlas.propose(parent["track"], parent["at"] + offset)
            if s:
                s["parent"] = h["id"]
                candidates.append(s)
    candidates = [
        s
        for s in candidates
        if not any(
            x["site"]["track"] == s["track"] and abs(x["site"]["at"] - s["at"]) < 45
            for x in history
        )
    ]
    if not candidates:
        return []
    X = features(candidates)
    mu, sd = learn(history, candidates)
    scale = max(1.0, np.std(mu), np.mean(sd))
    benefit = (mu - np.mean(mu)) / scale
    uncertainty = sd / scale
    # Specialists share observations but use distinct acquisition functions.
    policies = [
        ("Access", benefit + uncertainty * 0.55 + X[:, 0] * 0.65 - X[:, 3] * 0.32),
        ("Interchange", benefit + uncertainty * 0.7 + X[:, 1] * 0.60 + X[:, 2] * 0.25),
        (
            "Explorer",
            benefit * 0.35 + uncertainty * 1.6 + rng.gumbel(size=len(mu)) * 0.27,
        ),
        (
            "Refiner",
            benefit
            - uncertainty * 0.25
            + np.array([0.45 if "parent" in s else 0 for s in candidates]),
        ),
    ]
    xy = coords(candidates)
    chosen = []
    blocked = np.zeros(len(candidates), bool)
    for j in range(batch):
        who, values = policies[(j + round_id - 1) % len(policies)]
        if blocked.all():
            break
        k = int(np.argmax(np.where(blocked, -np.inf, values)))
        site = candidates[k]
        chosen.append(
            {
                "id": len(history) + len(chosen),
                "agent": who,
                "round": round_id,
                "site": site,
                "prediction": round(float(mu[k]), 2) if history else None,
                "uncertainty": round(float(sd[k]), 2) if history else None,
            }
        )
        blocked |= np.linalg.norm(xy - xy[k], axis=1) < 400
    return chosen


def write(path, obj):
    tmp = path.with_suffix(".part")
    tmp.write_text(json.dumps(obj, ensure_ascii=False, allow_nan=False))
    tmp.replace(path)


def feedback(folder, study):
    """Replace provisional targets only for designs already fully replayed."""
    observations = []
    for h in study["history"]:
        path = folder / ("trial-" + str(h["id"]) + ".json")
        if path.is_file():
            trial = json.loads(path.read_text())
            if trial["meta"] == study["meta"] and trial["proposal"] == h:
                observations.append(
                    {
                        **h,
                        "hours": trial["total"]["hours"],
                        "se": 0.0,
                        "validated": True,
                    }
                )
                continue
        observations.append(h)
    return observations


def suggest(atlas, folder, study):
    """Preview the next round without reserving trial IDs or changing the study."""
    batch = study["meta"]["batch"]
    seed = study["meta"]["seed"]
    j = len(study["rounds"]) + 1
    observations = feedback(Path(folder), study)
    proposals = design(atlas, study["pool"], observations, batch, j, seed)
    return {
        "number": j,
        "validated": [x["id"] for x in observations if x.get("validated")],
        "proposals": proposals,
    }


def search(lab, folder, rounds=6, batch=6, workers=6, sample=1800, seed=204):
    folder = Path(folder)
    folder.mkdir(parents=True, exist_ok=True)
    pool = lab.atlas.seeds()
    if not pool:
        raise ValueError("No bidirectional infill opportunities")
    if not (
        1 <= workers <= 16 and 1 <= rounds <= 100 and 1 <= batch <= 24 and sample >= 4
    ):
        raise ValueError("Invalid trial controls")
    meta = {
        "version": 1,
        "source": lab.n.meta["sha256"],
        "day": lab.plans[0].meta["day"],
        "plans": [p.meta["plan_hash"] for p in lab.plans],
        "graphs": [p.meta["graph_hash"] for p in lab.plans],
        "seconds": lab.seconds,
        "seed": seed,
        "batch": batch,
        "sample": sample,
    }
    file = folder / "search.json"
    result = {"meta": meta, "history": [], "pool": pool, "rounds": []}
    if file.exists():
        result = json.loads(file.read_text())
        if meta != result["meta"] or result["pool"] != pool:
            raise ValueError("Different inputs or model. Use another output directory")
        if rounds < len(result["rounds"]):
            raise ValueError("Cannot discard learned rounds")
    history = result["history"]

    def evaluate(h):
        return {**h, **lab.screen(h["site"], sample, seed + 20000 + 2 * h["id"])}

    with ThreadPoolExecutor(workers) as executor:
        for j in range(len(result["rounds"]) + 1, rounds + 1):
            plan = suggest(lab.atlas, folder, result)
            proposals = plan["proposals"]
            if not proposals:
                break
            t = time.monotonic()
            print(
                "Batch",
                j,
                [(p["site"]["line"], p["site"]["name"]) for p in proposals],
                flush=True,
            )
            observations = list(executor.map(evaluate, proposals))
            history.extend(observations)
            result["rounds"].append(
                {
                    "number": j,
                    "validated": plan["validated"],
                    "workers": min(workers, len(proposals)),
                    "elapsed": round(time.monotonic() - t, 2),
                    "best": max(x["hours"] for x in history),
                }
            )
            write(file, result)
            print(
                "Saved",
                [(x["id"], x["hours"], x["se"]) for x in observations],
                flush=True,
            )
    return result
