"""Look farther along the same open block for an unclaimed 360° camera.

Only fronts missing both the first spherical and the perspective source qualify.
All three rays must clear the full municipal footprint database and there must
be enough actual sensor pixels across the elevation at the oblique angle.
"""

import collections
import json

import numpy as np
import pyarrow.parquet as pq
from paris_inventory import load_obstacles
from paris_photo_index import DIR
from paris_photo_match import compact, gps, inventories
from paris_photo_planar import visible_candidates
from scipy.spatial import cKDTree


def candidates(sites, photos):
    positions = gps(photos)
    tree = cKDTree(positions)
    car = np.array([name == "immergis" for name in photos["author"].to_pylist()])
    year = photos["date"].to_numpy().astype("datetime64[Y]").astype(int) + 1970
    allocated = {row["source"]["id"] for row in map(json.loads, (DIR / "matches.jsonl").open())}
    existing = np.array([sid in allocated for sid in photos["id"].to_pylist()])
    gathered = []
    for start in range(0, len(sites), 2048):
        part = sites[start : start + 2048]
        a, b, normal = [np.array([s[k] for s in part]) for k in ("left", "right", "normal")]
        mid = (a + b) * 0.5
        near = tree.query_ball_point(mid, 36.0, return_sorted=True)
        i = np.repeat(np.arange(len(part)), list(map(len, near)))
        if not len(i):
            continue
        j = np.concatenate(near).astype(int)
        ray = positions[j] - mid[i]
        dist = np.maximum(np.linalg.norm(ray, axis=1), 0.01)
        back = (normal[i] * ray).sum(1)
        cosine = back / dist
        good = (back > 2.6) & (cosine > 0.46)
        i, j, back, dist, cosine = [v[good] for v in (i, j, back, dist, cosine)]
        along = np.sum(normal[i, ::-1] * [-1, 1] * (positions[j] - mid[i]), axis=1)
        width = np.linalg.norm(b[i] - a[i], axis=1)
        left, right = np.arctan2(along - width * 0.5, back), np.arctan2(along + width * 0.5, back)
        pixels = (right - left) * 2048 / (2 * np.pi)
        ok = (pixels > 70) & (pixels / width > 7) & (np.maximum(abs(left), abs(right)) < 1.42)
        cost = (
            (1 - cosine) * 2.7
            + dist * 0.012
            + 110 / np.maximum(1, pixels)
            + 0.22 * (~car[j])
            + 0.08 * np.maximum(0, 2025 - year[j])
        )
        cost -= existing[j] * 0.12
        if ok.any():
            gathered.append((i[ok] + start, j[ok], cost[ok]))
    face, cam, cost = [np.concatenate(x) for x in zip(*gathered)]
    order = np.lexsort((cam, cost, face))
    return positions, face[order], cam[order], cost[order]


def plan():
    missing = {r["key"] for r in map(json.loads, (DIR / "pinhole.skipped.jsonl").open())}
    sites = [s for s in inventories(True) if s["key"] in missing]
    photos = pq.read_table(DIR / "cameras.parquet")
    positions, face, cam, cost = candidates(sites, photos)
    print("candidates", len(face), len(set(face)), flush=True)
    selected = visible_candidates(sites, positions, face, cam, cost, load_obstacles())
    grouped = collections.defaultdict(list)
    prior = {
        tuple(s["building"])
        for name in ("matches", "pinhole")
        for row in map(json.loads, (DIR / (name + ".jsonl")).open())
        for s in row["sites"]
    }
    for i, (idx, score) in sorted(selected.items(), key=lambda kv: kv[1][1]):
        s = sites[i]
        s["first"] = s["building"] not in prior
        s["score"] = round(score, 4)
        prior.add(s["building"])
        grouped[idx].append(s)
    order = sorted(
        grouped, key=lambda j: (not any(s["first"] for s in grouped[j]), grouped[j][0]["score"], j)
    )
    with (DIR / "extra.jsonl").open("w") as out:
        for idx, src in zip(order, photos.take(order).to_pylist(), strict=True):
            src.update(
                gps=positions[idx].tolist(),
                height=2.5 if src["author"] == "immergis" else 1.9,
                path="sd/" + src["id"] + ".jpg",
                supplemental=True,
            )
            src["date"] = src["date"].isoformat() + "Z"
            out.write(compact({"source": src, "sites": grouped[idx]}) + "\n")
    print(
        "cameras",
        len(order),
        "extra walls",
        len(selected),
        "net new buildings",
        sum(s["first"] for x in grouped.values() for s in x),
        flush=True,
    )


if __name__ == "__main__":
    plan()
