"""Supplement scarce 360° coverage with municipal rear-facing 95° street views.

Candidate visibility requires useful upper-storey resolution and a clear line
across the projected wall. Partial sightings are tracked separately and never
turned into complete frontages by filling in missing floors.
"""

import collections
import json
import math

import numpy as np
import pyarrow.parquet as pq
import shapely as shp
from draw import digest
from paris_inventory import load_obstacles
from paris_photo_index import DIR
from paris_photo_match import compact, gps, inventories
from scipy.spatial import cKDTree

ANGLE = 95
FOCAL = 1024 / math.tan(math.radians(ANGLE / 2))
CAM_HEIGHT = 2.5
PITCH = -1.0


def expected_height(site):
    if "estimate" in site:
        return float(np.clip(site["estimate"], 6, 25))
    # 5 m is the importer's unknown-height bucket. Do not treat it as a
    # measured one-storey building. Never require more than the 25 m survey.
    return 22 if site["h"] <= 5 else np.clip(site["h"], 10, 25)


def candidates(sites, photos):
    positions = gps(photos)
    tree = cKDTree(positions)
    bearing = np.deg2rad(photos["az"].to_numpy())
    forward = np.stack([np.sin(bearing), np.cos(bearing)], axis=1)
    year = photos["date"].to_numpy().astype("datetime64[Y]").astype(int) + 1970
    month = photos["date"].to_numpy().astype("datetime64[M]").astype(int) % 12 + 1
    with np.load(DIR.parent / "LiveAtlas/atlas5.npz") as f:
        heights = f["ch"]
    gathered = []
    partial = set()
    # Each pass bounds RAM even when the panorama survey doubled back at crossings.
    for start in range(0, len(sites), 1024):
        part = sites[start : start + 1024]
        a, b, normal = [np.array([s[k] for s in part]) for k in ("left", "right", "normal")]
        target_height = np.array([expected_height(s) for s in part])
        mid = (a + b) * 0.5
        width = np.linalg.norm(b - a, axis=1)
        near = tree.query_ball_point(mid, 72.0, return_sorted=True)
        sizes = np.array(list(map(len, near)))
        i = np.repeat(np.arange(len(mid)), sizes)
        j = np.concatenate(near).astype(int)
        if not len(j):
            continue
        gap = mid[i] - positions[j]
        back = -np.sum(gap * normal[i], axis=1)
        incidence = back / np.maximum(0.1, np.linalg.norm(gap, axis=1))
        center = np.sum(gap * forward[j], axis=1)
        good = (incidence > 0.16) & (back > 3.5) & (center > 9.0)
        i, j, back, incidence, center = [v[good] for v in (i, j, back, incidence, center)]
        if not len(j):
            continue
        left, right = a[i] - positions[j], b[i] - positions[j]
        z1, z2 = [np.sum(v * forward[j], axis=1) for v in (left, right)]
        lateral = forward[j, ::-1] * [1, -1]
        x1, x2 = [
            np.sum(v * lateral, axis=1) * FOCAL / np.maximum(z, 1) for v, z in ((left, z1), (right, z2))
        ]
        zmin = np.minimum(z1, z2)
        extreme = np.maximum(abs(x1), abs(x2))
        horizontal_span = x2 - x1
        if np.median(horizontal_span) < 0:
            raise ValueError("Facade winding mismatch")
        pm = horizontal_span / width[i]
        # Pitch and angular field of view are refined after decoding. This is
        # deliberately looser than the publication threshold to allow adjustment.
        visible = CAM_HEIGHT + zmin * math.tan(math.atan(540 / FOCAL) + math.radians(PITCH))
        basic = (zmin > 10) & (extreme < 1010) & (horizontal_span > 36) & (pm > 3.2)
        valid = (
            basic
            & (visible >= target_height[i] * 0.91)
            & (pm >= 4.4)
            & (horizontal_span > 54)
            & (incidence > 0.20)
        )
        partial.update((i[basic] + start).tolist())
        if not valid.any():
            continue
        # Favour legible, near-frontal shots and sufficient space over the roof.
        cost = (
            1.35 * (1 - incidence)
            + np.maximum(0, extreme - 890) / 160
            + np.maximum(target_height[i] + 1.8 - visible, 0) * 0.38
        )
        cost += 14 / np.maximum(pm, 1) + 65 / np.maximum(horizontal_span, 1) + 0.12 * (2025 - year[j])
        # Within the detailed square, prefer cameras with less overhead vegetation
        # on the viewing ray, particularly in summer. The canopy layer is a soft
        # ranking cue only. It cannot veto observations outside its footprint.
        mids = mid[i[valid]]
        eyes = positions[j[valid]]
        shade = np.zeros(len(eyes))
        for t in np.linspace(0.12, 0.89, 8):
            u, v = ((mids * (1 - t) + eyes * t) / 4).astype(int).T
            g = (u >= 0) & (v >= 0) & (u < 2048) & (v < 2048)
            shade[g] += np.clip((heights[v[g], u[g]] - 4) / 8, 0, 1)
        leaf = (month >= 4) & (month <= 10)
        cost[valid] += np.where(leaf[j[valid]], 0.92 + shade * 0.58, shade * 0.09)
        gathered.append((i[valid] + start, j[valid], cost[valid]))
    face, cam, cost = [np.concatenate(c) for c in zip(*gathered)]
    print(
        "perspective candidates",
        len(face),
        "distinct walls",
        len(set(face)),
        "partial or better",
        len(partial),
        flush=True,
    )
    best = np.full(len(sites), np.inf)
    np.minimum.at(best, face, cost)
    viable = cost <= best[face] + 1.45
    face, cam, cost = (v[viable] for v in (face, cam, cost))
    popularity = np.bincount(cam, weights=np.exp(-(cost - best[face])), minlength=len(positions))
    merit = cost - 0.27 * np.minimum(3, popularity[cam])
    order = np.lexsort((cam, merit, face))
    return positions, face[order], cam[order], cost[order], partial


def visible_candidates(sites, positions, face, cam, cost, tree):
    walls = np.array([[s["left"], s["right"]] for s in sites])
    normal = np.array([s["normal"] for s in sites])
    starts = np.flatnonzero(np.r_[True, face[:-1] != face[1:]])
    ends = np.r_[starts[1:], len(face)]
    out = {}
    while len(starts):
        ii = face[starts]
        mid = walls[ii].mean(1) + normal[ii] * 0.08
        side = (walls[ii, 1] - walls[ii, 0]) * 0.405
        origins = np.column_stack([mid - side, mid, mid + side]).reshape(-1, 2)
        targets = np.repeat(positions[cam[starts]], 3, axis=0)
        segments = shp.linestrings(np.stack([origins, targets], axis=1))
        hit = tree.query(segments, predicate="intersects")[0]
        ok = np.ones(len(ii), bool)
        ok[hit // 3] = False
        for k in starts[ok]:
            out[int(face[k])] = (int(cam[k]), float(cost[k]))
        more = (~ok) & (starts + 1 < ends)
        starts, ends = starts[more] + 1, ends[more]
    return out


def plan():
    missing = {
        r["key"]
        for r in map(json.loads, (DIR / "matches.skipped.jsonl").open())
        if r["reason"] in ("no_aligned_camera", "obstructed")
    }
    sites = [s for s in inventories(True) if s["key"] in missing]
    photos = pq.read_table(DIR / "pinhole.parquet")
    positions, face, cam, cost, partial = candidates(sites, photos)
    selected = visible_candidates(sites, positions, face, cam, cost, load_obstacles())
    grouped = collections.defaultdict(list)
    primary = {}
    for i, (idx, score) in selected.items():
        s = sites[i]
        s["score"] = round(score, 4)
        grouped[idx].append(s)
        order = (s["rank"], score, s["key"])
        primary[s["building"]] = min(primary.get(s["building"], order), order)
    stats = collections.defaultdict(collections.Counter)
    viable = set(face)
    with (DIR / "pinhole.skipped.jsonl").open("w") as stream:
        for i, s in enumerate(sites):
            if i in selected:
                stats[s["arr"]]["matched"] += 1
                continue
            why = "obstructed" if i in viable else "partial" if i in partial else "uncovered"
            stats[s["arr"]][why] += 1
            stream.write(compact({"key": s["key"], "arr": s["arr"], "reason": why}) + "\n")
    print(len(selected), "pinhole walls", len(primary), "buildings", len(grouped), "photos", flush=True)
    districts = collections.defaultdict(list)
    for idx, group in grouped.items():
        for s in group:
            s["first"] = s["key"] == primary[s["building"]][2]
        main = [s for s in group if s["first"]]
        best = min(main or group, key=lambda s: s["score"])
        districts[not bool(main), best["arr"]].append((best["score"] - 0.36 * min(len(main), 4), idx))
    schedule = []
    for (extra, arr), entries in districts.items():
        for n, (quality, idx) in enumerate(sorted(entries)):
            schedule.append((extra, n, quality, idx))
    schedule.sort()
    records = photos.take([e[-1] for e in schedule]).to_pylist()
    tmp = DIR / "pinhole.part"
    with tmp.open("w") as stream:
        for (*_, idx), src in zip(schedule, records, strict=True):
            src["date"] = src["date"].isoformat() + "Z"
            src.update(
                gps=positions[idx].tolist(),
                height=CAM_HEIGHT,
                path="rect/" + src["id"] + ".jpg",
                projection="pinhole",
                fov=ANGLE,
            )
            stream.write(compact({"source": src, "sites": grouped[idx]}) + "\n")
    tmp.replace(DIR / "pinhole.jsonl")
    summary = {
        "arr": stats,
        "visible": len(selected),
        "cameras": len(grouped),
        "buildings": len(primary),
        "hashes": {p.name: digest(p) for p in (DIR / "pinhole.parquet", DIR / "matches.skipped.jsonl")},
    }
    (DIR / "pinhole.summary.json").write_text(json.dumps(summary, indent=2))


if __name__ == "__main__":
    plan()
