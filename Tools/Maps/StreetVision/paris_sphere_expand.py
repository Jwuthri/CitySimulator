"""Plan additional licensed spherical observations for unphotographed Paris walls.

Offline only. Outputs one paris_photos.py-compatible plan per attempt round.
A plan contains at most one observation per wall and one group per source.
Run with the LiveAtlas venv and PYTHONPATH=Build/inputs/StreetVision/lib:Tools/Maps/StreetVision.
"""
import argparse
import collections
import json
import os
from pathlib import Path

import numpy as np
import pyarrow.parquet as pq
import shapely as shp
from scipy.spatial import cKDTree

from paris_inventory import load_obstacles
from paris_photo_index import DIR, HOST
from paris_photo_match import compact, gps, inventories


def rows(path):
    with path.open() as stream:
        for line in stream:
            if line.strip():
                yield json.loads(line)


def plan(release, out, rounds, shortlist):
    out.mkdir(parents=True, exist_ok=True)
    target = {r["key"] for r in rows(release / "ParisStreetVision.jsonl") if r.get("basis") != "photo"}
    retained = {r["key"] for r in rows(release / "retained.jsonl")}
    target.difference_update(retained)
    attempted = collections.defaultdict(set)
    for r in rows(DIR / "photos.jsonl"):
        if r["key"] in target:
            attempted[r["key"]].update(x for x in (r.get("sid"), r.get("primary_sid")) if x)
            attempted[r["key"]].update(x[0] for x in r.get("alternate_attempts", []) if x)
    sites = [s for s in inventories(True) if s["key"] in target]
    # A key may appear only once in the physical inventory.
    if len({s["key"] for s in sites}) != len(sites):
        raise ValueError("Duplicate inventory key")
    eligible = [s for s in sites if s["width"] <= 50 and s["h"] <= 35]
    photos = pq.read_table(DIR / "cameras.parquet")
    srcs = photos.to_pylist()
    pos = gps(photos)
    tree = cKDTree(pos)
    ids = [s["id"] for s in srcs]
    valid = np.array([s["licence"] == "etalab-2.0" and s["url"].startswith(HOST + "derivates/")
                      and s["url"].endswith("/sd.jpg") for s in srcs])
    with os.scandir(DIR / "sd") as it:
        cache = {e.name[:-4] for e in it if e.name.endswith(".jpg") and e.is_file()}
    cached = np.array([sid in cache for sid in ids])
    car = np.array([s["author"] == "immergis" for s in srcs])
    year = photos["date"].to_numpy().astype("datetime64[Y]").astype(int) + 1970
    obstacles = load_obstacles()
    stats = collections.Counter(target=len(target), retained=len(retained), inventory=len(sites),
                                eligible=len(eligible), cameras=len(srcs), cached_cameras=len(cache))
    # Per round, store just the selected (site, camera, score, clear rays).
    groups = [collections.defaultdict(list) for _ in range(rounds)]
    for start in range(0, len(eligible), 384):
        part = eligible[start:start + 384]
        a, b, n, road = [np.asarray([s[k] for s in part]) for k in ("left", "right", "normal", "road")]
        mid = (a + b) / 2
        width = np.linalg.norm(b - a, axis=1)
        along = (b - a) / width[:, None]
        near = tree.query_ball_point(mid, 51, return_sorted=True)
        lens = np.asarray([len(q) for q in near])
        if not lens.sum():
            continue
        i = np.repeat(np.arange(len(part)), lens)
        j = np.concatenate(near).astype(int)
        delta = pos[j] - mid[i]
        back = np.sum(n[i] * delta, axis=1)
        off = abs(np.sum(along[i] * delta, axis=1))
        dist = np.linalg.norm(delta, axis=1)
        axis = np.asarray([s["u"] for s in part])
        deviation = abs(np.sum(axis[i, ::-1] * [1, -1] * (pos[j] - road[i]), axis=1))
        cosine = back / np.maximum(dist, 0.01)
        l = a[i] - pos[j]
        r = b[i] - pos[j]
        ld = np.linalg.norm(l, axis=1)
        rd = np.linalg.norm(r, axis=1)
        angle = np.arccos(np.clip(np.sum(l * r, axis=1) / np.maximum(ld * rd, .01), -1, 1))
        pixels = angle * (2048 / (2 * np.pi))
        rate = pixels / width[i]
        # Slightly wider than the original road-centre gate, while retaining
        # front-facing, spatially aligned, sufficiently resolved observations.
        ok = (valid[j] & (back >= 2.7) & (cosine >= .42) & (back <= 42)
              & (deviation <= np.clip(.5 * back + 3.5, 5.5, 15))
              & (pixels >= 76) & (rate > 5.6) & (np.maximum(ld, rd) < back * 5))
        i, j, back, off, cosine, pixels, rate, deviation = [
            v[ok] for v in (i, j, back, off, cosine, pixels, rate, deviation)]
        # Penalize grazing angles, poor angular resolution and old imagery.
        # Cached frames receive a small tie-break advantage only.
        cost = (2.2 * (1 - cosine) + 85 / pixels + 12 / rate + .15 * deviation
                + .16 * np.clip(2024 - year[j], 0, 7) + .35 * (~car[j]) - .08 * cached[j])
        fresh = np.asarray([ids[c] not in attempted.get(part[f]["key"], ())
                            for f, c in zip(i, j)], dtype=bool)
        i, j, cost = (v[fresh] for v in (i, j, cost))
        if not len(i):
            continue
        order = np.lexsort((j, cost, i))
        i, j, cost = (v[order] for v in (i, j, cost))
        starts = np.flatnonzero(np.r_[True, i[1:] != i[:-1]])
        ends = np.r_[starts[1:], len(i)]
        pick = np.concatenate([np.arange(s, min(e, s + shortlist)) for s, e in zip(starts, ends)])
        i, j, cost = (v[pick] for v in (i, j, cost))
        # As in paris_photo_reuse.through, test 9 lines against all surveyed
        # ground silhouettes, including buildings absent from the target set.
        origins = mid[i, None] + n[i, None] * .08 + (b[i] - a[i])[:, None] * np.linspace(-.425, .425, 9)[None, :, None]
        rays = shp.linestrings(np.stack((origins.reshape(-1, 2), np.repeat(pos[j], 9, axis=0)), axis=1))
        hit = obstacles.query(rays, predicate="intersects")[0]
        clear = np.ones(len(i) * 9, bool)
        clear[hit] = False
        clear = clear.reshape(-1, 9)
        visible = clear[:, 2:-2].all(1) & (clear.sum(1) >= 8)
        i, j, cost, clear = (v[visible] for v in (i, j, cost, clear))
        cost += .9 * (~clear.all(1))
        if not len(i):
            continue
        order = np.lexsort((j, cost, i))
        i, j, cost, clear = (v[order] for v in (i, j, cost, clear))
        starts = np.flatnonzero(np.r_[True, i[1:] != i[:-1]])
        ends = np.r_[starts[1:], len(i)]
        for s, e in zip(starts, ends):
            f = i[s]
            selected = []
            for k in range(s, e):
                cam = j[k]
                # Nearby frames often share the same obstruction. Prefer a
                # distinct viewpoint for a later attempt, when available.
                if any(np.linalg.norm(pos[cam] - pos[p]) < 1.8 for p in selected):
                    continue
                rnd = len(selected)
                site = dict(part[f], score=round(float(cost[k]), 4), first=(rnd == 0),
                            plan="extra_sphere", clear_rays=int(clear[k].sum()),
                            novel=part[f]["key"] not in attempted)
                groups[rnd][int(cam)].append(site)
                selected.append(cam)
                stats["round_" + str(rnd + 1)] += 1
                stats["round_" + str(rnd + 1) + "_novel"] += site["novel"]
                if len(selected) == rounds:
                    break
        if start % (384 * 50) == 0:
            print("processed", min(start + len(part), len(eligible)), "/", len(eligible), flush=True)
    for rnd, group in enumerate(groups):
        # A source shared by many walls is downloaded once. Favor good
        # primary views and cached sources within comparable quality.
        def merit(item):
            cam, ss = item
            return (min(s["score"] - .25 * s["novel"] for s in ss) - .12 * min(len(ss), 4),
                    not cached[cam], ids[cam])
        ordered = sorted(group.items(), key=merit)
        path = out / ("schedule.jsonl" if rnd == 0 else f"schedule-{rnd + 1}.jsonl")
        tmp = path.with_suffix(".part")
        with tmp.open("w") as stream:
            for cam, ss in ordered:
                src = dict(srcs[cam])
                src["date"] = src["date"].isoformat() + "Z"
                src["gps"] = pos[cam].tolist()
                src["height"] = 2.5 if src["author"] == "immergis" else 1.9
                src["path"] = "sd/" + src["id"] + ".jpg"
                stream.write(compact({"source": src, "sites": ss}) + "\n")
        tmp.replace(path)
        stats["round_" + str(rnd + 1) + "_cameras"] = len(group)
        stats["round_" + str(rnd + 1) + "_cached_cameras"] = sum(bool(cached[c]) for c in group)
    (out / "summary.json").write_text(json.dumps(dict(stats), indent=2) + "\n")
    print(json.dumps(dict(stats), indent=2), flush=True)


if __name__ == "__main__":
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--release", type=Path, default=Path("Build/StreetVisionParis/release"))
    ap.add_argument("--out", type=Path, default=DIR / "extra_sphere")
    ap.add_argument("--rounds", type=int, default=3)
    ap.add_argument("--shortlist", type=int, default=24)
    args = ap.parse_args()
    if not 1 <= args.rounds <= 8 or args.shortlist < args.rounds:
        ap.error("Invalid rounds or shortlist")
    plan(args.release, args.out, args.rounds, args.shortlist)
