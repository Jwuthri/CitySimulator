"""Merge disjoint wall plans by source without re-downloading the same image."""

import argparse
import collections
import json

from draw import digest
from paris_photo_index import DIR
from paris_photo_match import compact


def schedule(reuse=False):
    reasons = {}
    for name in ("matches", "pinhole"):
        with (DIR / (name + ".skipped.jsonl")).open() as stream:
            for row in map(json.loads, stream):
                reasons[row["key"]] = row
    named = {}
    groups = {}
    selected = {}
    inputs = {}
    plans = ("matches", "pinhole", "extra") + (("reuse",) if reuse else ())
    for stage, plan in enumerate(plans):
        path = DIR / (plan + ".jsonl")
        inputs[path.name] = digest(path)
        with path.open() as stream:
            for index, entry in enumerate(map(json.loads, stream)):
                src = entry["source"]
                sid = src["id"]
                if sid not in groups:
                    if plan == "reuse":
                        raise ValueError("Additional camera in reuse " + sid)
                    groups[sid] = (src, [])
                owner, targets = groups[sid]
                if src["url"] != owner["url"] or src["path"] != owner["path"]:
                    raise ValueError("Inconsistent source " + sid)
                for site in entry["sites"]:
                    key = site["key"]
                    if key in named:
                        raise ValueError("Duplicate " + key)
                    reasons.pop(key, None)
                    site["plan"] = plan
                    named[key] = site
                    targets.append(site)
                    building = tuple(site["building"])
                    order = (stage, site["rank"], site["score"], key)
                    selected[building] = min(selected.get(building, order), order)
    arr = collections.defaultdict(collections.Counter)
    counts = collections.Counter()
    districts = collections.defaultdict(list)
    for sid, (src, sites) in groups.items():
        for s in sites:
            s["first"] = s["key"] == selected[tuple(s["building"])][-1]
            arr[s["arr"]][s["plan"]] += 1
            counts[s["plan"]] += 1
        primary = [s for s in sites if s["first"]]
        best = min(primary or sites, key=lambda s: s["score"] + 0.65 * (not s["named"]))
        cost = best["score"] + 0.65 * (not best["named"]) - 0.35 * min(len(primary), 4)
        districts[not bool(primary), best["arr"], src.get("projection", "sphere")].append((cost, sid))
    order = []
    for (extra, area, kind), rows in districts.items():
        for n, (cost, sid) in enumerate(sorted(rows)):
            # Spherical exposures tend to give clearer observations. Give them
            # slightly higher priority while still starting in all 20 districts.
            order.append((extra, n * (1.25 if kind == "pinhole" else 1.0), cost, sid))
    order.sort()
    with (DIR / "schedule.part").open("w") as stream:
        for *_, sid in order:
            src, sites = groups[sid]
            stream.write(compact({"source": src, "sites": sites}) + "\n")
    with (DIR / "schedule.skipped.jsonl").open("w") as stream:
        for row in reasons.values():
            counts[row["reason"]] += 1
            arr[row["arr"]][row["reason"]] += 1
            stream.write(compact(row) + "\n")
    allkeys = set()
    for name in ("inventory_paris.jsonl", "inventory_world.jsonl"):
        with (DIR / name).open() as stream:
            allkeys.update(row["key"] for row in map(json.loads, stream))
    if set(named) | set(reasons) != allkeys or set(named) & set(reasons):
        raise ValueError("Plan coverage discrepancy")
    (DIR / "schedule.part").replace(DIR / "schedule.jsonl")
    summary = {
        "mapped": len(allkeys),
        "planned": len(named),
        "building_parts": len(selected),
        "cameras": len(groups),
        "counts": counts,
        "arr": arr,
        "hashes": inputs | {"schedule.jsonl": digest(DIR / "schedule.jsonl")},
    }
    (DIR / "schedule.summary.json").write_text(json.dumps(summary, indent=2))
    print("matched", len(named), "building parts", len(selected), "cameras", len(groups), "counts", counts)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--reuse", action="store_true")
    schedule(parser.parse_args().reuse)
