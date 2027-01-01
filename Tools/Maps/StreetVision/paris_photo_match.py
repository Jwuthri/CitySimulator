"""Match the two Paris municipal inventory layers to licensed visible cameras."""

import collections
import json

import numpy as np
import pyarrow.parquet as pq
import shapely as shp
from draw import R, Z, digest
from paris_photo_index import DIR
from scipy.spatial import cKDTree


def compact(obj):
    return json.dumps(obj, separators=(",", ":"), ensure_ascii=False, allow_nan=False)


def inventories(world):
    layers = ["inventory_paris"] + (["inventory_world"] if world else [])
    for name in layers:
        with (DIR / (name + ".jsonl")).open() as stream:
            for line in stream:
                s = json.loads(line)
                # A central fit can split a single record into multiple parts.
                yield {
                    k: s[k]
                    for k in ["key", "left", "right", "width", "normal", "road", "u", "rank", "arr", "h"]
                } | {
                    "building": (name, s.get("building", s["seed"]), s.get("piece", 0)),
                    "named": bool(s["street"]),
                }


def gps(data):
    lon = data["lon"].to_numpy()
    lat = data["lat"].to_numpy()
    return 4088 + R * np.column_stack((np.radians(lon - 2.326), np.arcsinh(np.tan(np.radians(lat))) - Z))


def candidates(sites, photos):
    # Rank camera positions relative to the façade plane and its visible road.
    positions = gps(photos)
    tree = cKDTree(positions)
    car = np.array([v == "immergis" for v in photos["author"].to_pylist()])
    year = photos["date"].to_numpy().astype("datetime64[Y]").astype(int) + 1970
    gathered = []
    for start in range(0, len(sites), 4096):
        part = sites[start : start + 4096]
        a, b, road, normal, axis = [
            np.array([s[k] for s in part]) for k in ("left", "right", "road", "normal", "u")
        ]
        mid = (a + b) / 2
        width = np.linalg.norm(b - a, axis=1)
        along = (b - a) / width[:, None]
        _, jj = tree.query(road, k=32)
        i = np.repeat(np.arange(len(road)), jj.shape[1])
        j = jj.ravel()
        ray = positions[j] - mid[i]
        back = (normal[i] * ray).sum(1)
        offset = abs((along[i] * ray).sum(1))
        deviation = abs((axis[i][:, ::-1] * [1, -1] * (positions[j] - road[i])).sum(1))
        # Distortion in the rectified strip rises rapidly at low incidence angles.
        ratio = offset / np.maximum(back, 1)
        valid = (
            (back >= 2.7)
            & (back <= 37)
            & (deviation <= np.clip(0.5 * back + 2.75, 4.7, 11))
            & (ratio <= 0.93)
            & (offset <= 14)
            & (width[i] / back > 0.21)
            & (width[i] <= 50)
        )
        cost = (
            ratio * 3
            + deviation * 0.23
            + np.maximum(4.5 - back, 0) * 0.50
            + np.maximum(back - 14, 0) * 0.09
            + np.maximum(width[i] / back - 2.3, 0) * 0.3
            + (~car[j]) * 0.94
            + np.clip(2024 - year[j], 0, 7) * 0.16
        )
        if valid.any():
            gathered.append((i[valid] + start, j[valid], cost[valid]))
    face, cam, cost = [np.concatenate(c) for c in zip(*gathered)]
    best = np.full(len(sites), np.inf)
    np.minimum.at(best, face, cost)
    # Reuse spherical views across visible walls when the loss is modest.
    within = cost <= best[face] + 1.35
    face, cam, cost = (v[within] for v in (face, cam, cost))
    popularity = np.bincount(cam, weights=np.exp(-(cost - best[face])), minlength=len(positions))
    merit = cost - 0.48 * np.minimum(4, popularity[cam])
    order = np.lexsort((cam, merit, face))
    return positions, face[order], cam[order], cost[order]


def choose(sites, positions, face, cam, cost):
    # Inventory checks visibility as far as the road centre. Actual camera positions can
    # be displaced, so reject rays cut by any other surveyed façade on the way there.
    walls = np.array([[s["left"], s["right"]] for s in sites])
    front = np.array([s["normal"] for s in sites])
    tree = shp.STRtree(shp.linestrings(walls))
    used = np.zeros(len(positions), bool)
    chosen = {}
    # Avoid duplicate downloads by reusing a high quality alternative in the same
    # candidate set if a nearby façade already has a camera selected.
    starts = np.flatnonzero(np.r_[True, face[:-1] != face[1:]])
    ends = np.r_[starts[1:], len(face)]
    for a, b in zip(starts, ends):
        hits = np.flatnonzero(used[cam[a:b]])
        if len(hits):
            k = a + hits[0]
            cam[a], cam[k] = cam[k], cam[a]
            cost[a], cost[k] = cost[k], cost[a]
        used[cam[a]] = True
    while len(starts):
        ii = face[starts]
        mid = walls[ii].mean(axis=1) + front[ii] * 0.06
        edge = (walls[ii, 1] - walls[ii, 0]) * 0.37
        views = np.column_stack((mid - edge, mid, mid + edge)).reshape(-1, 2)
        lines = shp.linestrings(np.stack([views, np.repeat(positions[cam[starts]], 3, axis=0)], axis=1))
        blocked = tree.query(lines, predicate="intersects")[0]
        keep = np.ones(len(starts), bool)
        keep[blocked // 3] = False
        for k in starts[keep]:
            chosen[int(face[k])] = (int(cam[k]), float(cost[k]))
        next_best = (~keep) & (starts + 1 < ends)
        starts, ends = starts[next_best] + 1, ends[next_best]
    return chosen


def match(world):
    sites = []
    skipped = []
    for s in inventories(world):
        if s["width"] > 50 or s["h"] > 35:
            skipped.append((s, "wide" if s["width"] > 50 else "tall"))
        else:
            sites.append(s)
    photos = pq.read_table(DIR / "cameras.parquet")
    print(f"{len(sites)} mapped façades, {len(photos)} cameras", flush=True)
    positions, face, cam, cost = candidates(sites, photos)
    print("candidate pairs", len(face), flush=True)
    pairs = choose(sites, positions, face, cam, cost)
    groups = collections.defaultdict(list)
    buildings = set()
    stats = collections.defaultdict(collections.Counter)
    usable = set(face.tolist())
    for i, s in enumerate(sites):
        st = stats[s["arr"]]
        st["mapped"] += 1
        if i not in pairs:
            skipped.append((s, "obstructed" if i in usable else "no_aligned_camera"))
            continue
        st["visible"] += 1
        pid, score = pairs[i]
        s["score"] = round(score, 4)
        groups[pid].append(s)
        buildings.add(s["building"])
    # Prioritise one façade per building, even if its rank-1 frontage has no camera.
    primary = {}
    for group in groups.values():
        for s in group:
            score = (s["rank"], s["score"], s["key"])
            primary[s["building"]] = min(primary.get(s["building"], score), score)
    by_district = collections.defaultdict(list)
    for pid, group in groups.items():
        for s in group:
            s["first"] = s["key"] == primary[s["building"]][2]
        with_primary = [s for s in group if s["first"]]
        focus = min(with_primary or group, key=lambda s: s["score"] + 0.5 * (not s["named"]))
        merit = focus["score"] + 0.65 * (not focus["named"]) - 0.41 * min(len(with_primary), 4)
        by_district[(not bool(with_primary), focus["arr"])].append((merit, pid))
    sequence = []
    for (fallback, arr), pg in by_district.items():
        for n, (merit, pid) in enumerate(sorted(pg)):
            sequence.append((fallback, n, merit, pid))
    sequence.sort()
    rows = photos.take([v[-1] for v in sequence]).to_pylist()
    out = DIR / ("matches.jsonl" if world else "matches-paris.jsonl")
    tmp = out.with_suffix(".part")
    producers = collections.Counter()
    with tmp.open("w") as stream:
        for (_, _, _, idx), src in zip(sequence, rows, strict=True):
            src["date"] = src["date"].isoformat() + "Z"
            src["gps"] = positions[idx].tolist()
            src["height"] = 2.5 if src["author"] == "immergis" else 1.9
            src["path"] = "sd/" + src["id"] + ".jpg"
            producers[src["author"]] += 1
            stream.write(compact({"source": src, "sites": groups[idx]}) + "\n")
    tmp.replace(out)
    for s, reason in skipped:
        st = stats[s["arr"]]
        if reason in ("wide", "tall"):
            st["mapped"] += 1
        st[reason] += 1
    with out.with_suffix(".skipped.jsonl").open("w") as stream:
        for s, reason in skipped:
            stream.write(compact({"key": s["key"], "arr": s["arr"], "reason": reason}) + "\n")
    summary = {
        "mapped": len(pairs) + len(skipped),
        "skipped": dict(collections.Counter(r for _, r in skipped)),
        "visible": len(pairs),
        "cameras": len(groups),
        "buildings": len(buildings),
        "arr": stats,
        "producers": producers,
        "inputs": {
            p.name: digest(p)
            for p in [DIR / "inventory_paris.jsonl", DIR / "cameras.parquet"]
            + ([DIR / "inventory_world.jsonl"] if world else [])
        },
    }
    out.with_suffix(".summary.json").write_text(json.dumps(summary, indent=2, ensure_ascii=False))
    print(out, "matched", len(pairs), "buildings", len(buildings), "cameras", len(groups), flush=True)


if __name__ == "__main__":
    import argparse

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--central-only", action="store_true")
    match(not parser.parse_args().central_only)
