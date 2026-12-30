"""Ticket windows by group. Sealed outcomes cannot be loaded without a locked forecast."""

import json
from collections import Counter
from concurrent.futures import ProcessPoolExecutor

from ..line11.forecast import load
from ..shifts import supply, tickets
from . import REFERENCE, ROOT, registry


def reserve(folder=REFERENCE / "split"):
    """Groups set aside on 29 December 2026, before the first ticket count was read.

    The rule: one group per bus route with a 20% service change, held when
    registry.held() is true and no earlier study had opened that group. The
    first-pass service counts it used still held duplicated trips, so the list
    is loaded rather than rebuilt. Later rules may only drop cases from it.
    """
    return load(folder)


def permitted(cases):
    """Every bus group in every window, minus holdout groups after their baseline."""
    groups, _ = supply.registry()
    count = Counter(groups.values())
    everyone = {g for g, n in count.items() if n == 1}
    stop = {r["group"]: r["start"] for r in cases if r["sample"] == "holdout"}
    return {
        m: {g for g in everyone if g not in stop or m <= stop[g]} for m in supply.FEEDS
    }


def _quarter(task):
    return tickets.extract(*task)


def collect(permit):
    byquarter = {}
    for m in permit:
        byquarter.setdefault(tickets.quarter(m), []).append(m)
    levels, hashes = {}, {}
    with ProcessPoolExecutor(6) as pool:
        tasks = [(keys, {k: permit[k] for k in keys}) for keys in byquarter.values()]
        for keys, (found, sha) in zip(byquarter.values(), pool.map(_quarter, tasks)):
            levels.update(found)
            hashes.update(dict.fromkeys(keys, sha))
    return levels, hashes


def development():
    """Counts available for fitting. Cached, and bound to the sealed split."""
    split, sha = reserve()
    path = ROOT / "development.json"
    if path.exists():
        saved = json.loads(path.read_bytes())
        if saved["split"] == sha:
            return split, saved["levels"], saved["sources"]
    levels, sources = collect(permitted(split["cases"]))
    path.write_text(json.dumps({"split": sha, "levels": levels, "sources": sources}))
    return split, levels, sources


def outcomes(forecast):
    """Open every window of the held groups. Requires a forecast sealed on this split."""
    record, sha = load(forecast)
    split, split_sha = reserve()
    if record["split"] != split_sha:
        raise ValueError("Forecast was not made for this split")
    groups = {r["group"] for r in split["cases"] if r["sample"] == "holdout"}
    levels, sources = collect({m: groups for m in registry.months()})
    if any(record["sources"][m] != v for m, v in sources.items()):
        raise ValueError("Ticket archive revision")
    return {"forecast": sha, "levels": levels, "sources": sources}
