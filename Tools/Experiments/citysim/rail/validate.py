"""Replan every regional request, then validate the resulting boarding queues."""

import json
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import numpy as np

from .search import coords, write


def shortlist(history, limit):
    if not 1 <= limit <= 12:
        raise ValueError("Use between one and twelve finalists")
    selected = []
    ordered = sorted(history, key=lambda h: h["hours"] - 0.75 * h["se"], reverse=True)
    # Prefer distinct lines. If fewer lines are available than slots,
    # use additional locations along the same corridor.
    for unique in (True, False):
        for h in ordered:
            if unique and any(x["site"]["line"] == h["site"]["line"] for x in selected):
                continue
            if selected:
                distance = np.linalg.norm(
                    coords([s["site"] for s in selected]) - coords([h["site"]]), axis=1
                )
                if min(distance) < 650:
                    continue
            selected.append(h)
            if len(selected) >= limit:
                return selected
    return selected


def portfolio(record, limit):
    """Retain previously validated locations when learning is resumed."""
    seen = {i for batch in record["rounds"] for i in batch.get("validated", [])}
    known = [h for h in record["history"] if h["id"] in seen]
    fresh = [h for h in record["history"] if h["id"] not in seen]
    return known + shortlist(fresh, limit)


def score(peaks, pairs, unit):
    total = {}
    for k in peaks[0]:
        v = np.sum([p[k] for p in peaks], axis=0)
        total[k] = v.tolist()
    total["zones"] = []
    areas = np.concatenate([r["home"] // 1000 for r in pairs])
    changes = np.concatenate([r["seconds"] for r in pairs])
    for dept in np.unique(areas):
        d = changes[areas == dept]
        total["zones"].append(
            {
                "dept": int(dept),
                "hours": float(d.sum()) * unit / 3600,
                "faster": int(np.count_nonzero(d > 0)) * unit,
                "slower": int(np.count_nonzero(d < 0)) * unit,
            }
        )
    # Alternate costs of an unserved request. The four-hour convention
    # is fixed for proposal generation and ranking.
    lost = total["lost_access"] - total["gained_access"]
    total["sensitivity"] = [
        total["hours"] + lost,
        total["hours"],
        total["hours"] - lost,
    ]
    return total


def validate(lab, record, folder, workers=10, finalists=3):
    path = Path(folder)
    if not 1 <= workers <= 16:
        raise ValueError("Use 1 to 16 workers")
    if record["meta"]["seconds"] != lab.seconds or record["meta"]["plans"] != [
        p.meta["plan_hash"] for p in lab.plans
    ]:
        raise ValueError("Search and validation inputs must match")
    lab.baseline()
    choices = portfolio(record, finalists)
    if not choices:
        raise ValueError("No proposals to validate")
    parallel = min(3, len(choices), workers)

    def run(h):
        name = "trial-" + str(h["id"])
        saved = path / (name + ".json")
        if saved.is_file() and (path / (name + ".npz")).is_file():
            entry = json.loads(saved.read_text())
            if entry["meta"] == record["meta"] and entry["proposal"] == h:
                return entry
        print(
            f"Validating all requests for proposal {h['id']} at {h['site']['name']}",
            flush=True,
        )
        peaks, pairs = lab.validate(h["site"], workers // parallel)
        total = score(peaks, pairs, lab.plans[0].meta["weight"])
        entry = {"meta": record["meta"], "proposal": h, "peaks": peaks, "total": total}
        data = {
            window + "_" + key: value
            for window, pair in zip(("am", "pm"), pairs)
            for key, value in pair.items()
        }
        temp = path / (name + ".part.npz")
        np.savez_compressed(temp, **data)
        temp.replace(path / (name + ".npz"))
        write(saved, entry)
        print(
            "Validated",
            h["id"],
            round(total["hours"], 2),
            "net hours saved",
            flush=True,
        )
        return entry

    with ThreadPoolExecutor(parallel) as pool:
        return sorted(pool.map(run, choices), key=lambda f: -f["total"]["hours"])
