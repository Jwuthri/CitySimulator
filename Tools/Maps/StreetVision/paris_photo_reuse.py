"""Find extra views in the frames already allocated to adjacent façades."""

import collections
import json
import math

import numpy as np
import shapely as shp
from paris_inventory import load_obstacles
from paris_photo_index import DIR
from paris_photo_match import compact, inventories
from paris_photo_planar import FOCAL, expected_height
from scipy.spatial import cKDTree


def scheduled_views(sites, sources):
    pos = np.array([s["gps"] for s in sources])
    tree = cKDTree(pos)
    degree = np.radians([s["az"] for s in sources])
    ahead = np.column_stack((np.sin(degree), np.cos(degree)))
    planar = np.array([s.get("projection") == "pinhole" for s in sources])
    a, b, n = [np.array([s[k] for s in sites]) for k in ("left", "right", "normal")]
    h = np.asarray([expected_height(s) for s in sites])
    w = np.linalg.norm(a - b, axis=1)
    mid = (a + b) / 2
    near = tree.query_ball_point(mid, 74, return_sorted=True)
    i = np.repeat(np.arange(len(sites)), list(map(len, near)))
    j = np.concatenate(near).astype(int)
    delta = mid[i] - pos[j]
    d = np.maximum(np.linalg.norm(delta, axis=1), 0.01)
    back = -(delta * n[i]).sum(1)
    cosine = back / d
    center = (ahead[j] * delta).sum(1)
    gate = ((back >= 2.8) & (cosine > 0.16) & (center >= 9)) & planar[j]
    gate |= (back > 2.5) & (cosine > 0.42) & (d < 51) & ~planar[j]
    i, j, back, d, cosine, delta = [v[gate] for v in (i, j, back, d, cosine, delta)]
    # Project endpoint separation in pixels, independently for both lenses.
    l, r = a[i] - pos[j], b[i] - pos[j]
    z1, z2 = [np.sum(v * ahead[j], axis=1) for v in (l, r)]
    x1, x2 = [
        np.sum(v * ahead[j, ::-1] * [1, -1], axis=1) * FOCAL / np.maximum(z, 1.0)
        for v, z in ((l, z1), (r, z2))
    ]
    zmin = np.minimum(z1, z2)
    xext = np.maximum(abs(x1), abs(x2))
    visible = 2.5 + zmin * math.tan(math.atan(540 / FOCAL) + math.radians(6.0))
    l1 = np.linalg.norm(l, axis=1)
    l2 = np.linalg.norm(r, axis=1)
    angular = np.arccos(np.clip((l * r).sum(1) / np.maximum(0.01, l1 * l2), -1.0, 1.0))
    pixels = np.where(planar[j], x2 - x1, angular * 2048 / (2 * math.pi))
    rate = pixels / w[i]
    # Nominal positions can shift several pixels after camera refinement.
    # Acceptance is tested against the calibrated sensor after decoding.
    ok = planar[j] & (zmin >= 7.0) & (xext < 1090) & (pixels >= 58) & (rate > 5.0) & (visible > 0.89 * h[i])
    ok |= ~planar[j] & (pixels >= 76) & (rate > 5.6) & (np.maximum(l1, l2) < back * 5)
    i, j, cosine, rate, pixels, visible, xext = [v[ok] for v in (i, j, cosine, rate, pixels, visible, xext)]
    cost = 2.2 * (1 - cosine) + 85 / pixels + 12 / rate
    cost += planar[j] * (1.6 + np.maximum(h[i] + 2 - visible, 0) * 0.3 + np.maximum(xext - 900, 0) / 200)
    order = np.lexsort((j, cost, i))
    print("frame candidates", len(i), len(set(i)), flush=True)
    return i[order], j[order], cost[order], pos


def through(sites, face, cam, cost, pos, tree):
    walls = np.array([[s["left"], s["right"]] for s in sites])
    normal = np.array([s["normal"] for s in sites])
    mid = walls.mean(1) + normal * 0.08
    axis = walls[:, 1] - walls[:, 0]
    oblique = np.linspace(-0.425, 0.425, 9)
    test = mid[:, None] + axis[:, None] * oblique[None, :, None]
    found = collections.defaultdict(list)
    for start in range(0, len(face), 4096):
        sl = slice(start, start + 4096)
        origins = test[face[sl]].reshape(-1, 2)
        destinations = np.repeat(pos[cam[sl]], len(oblique), 0)
        rays = shp.linestrings(np.stack([origins, destinations], axis=1))
        hit = tree.query(rays, predicate="intersects")[0]
        clear = np.ones(len(origins), bool)
        clear[hit] = False
        clear = clear.reshape((-1, len(oblique)))
        # Centre five bands plus all but one peripheral band must be visible.
        ok = clear[:, 2:-2].all(1) & (clear.sum(1) >= 8)
        for k in np.flatnonzero(ok):
            f = face[start + k]
            found[f].append(
                (
                    round(float(cost[start + k] + 0.9 * (not clear[k].all())), 4),
                    cam[start + k],
                    int(clear[k].sum()),
                )
            )
    return found


def build():
    summary = json.loads((DIR / "schedule.summary.json").read_text())
    if "reuse" in summary["counts"]:
        raise ValueError("Rebuild the base schedule without --reuse first")
    extra = {
        s["key"]
        for s in map(json.loads, (DIR / "schedule.skipped.jsonl").open())
        if s["reason"] not in ("tall", "wide")
    }
    scheduled = list(map(json.loads, (DIR / "schedule.jsonl").open()))
    sources = [r["source"] for r in scheduled]
    prior = {tuple(s["building"]) for r in scheduled for s in r["sites"]}
    sites = [s for s in inventories(True) if s["key"] in extra]
    face, cam, cost, pos = scheduled_views(sites, sources)
    options = through(sites, face, cam, cost, pos, load_obstacles())
    groups = collections.defaultdict(list)
    counts = collections.Counter()
    for idx, views in sorted(options.items(), key=lambda it: min(it[1])):
        site = sites[idx]
        quality, j, rays = min(views)
        src = sources[j]
        counts[src.get("projection", "sphere")] += 1
        counts["clear_all" if rays == 9 else "edge_clipped"] += 1
        site.update(score=quality, first=site["building"] not in prior, plan="reuse", clear_rays=rays)
        prior.add(site["building"])
        counts["new_part"] += site["first"]
        groups[j].append(site)
    with (DIR / "reuse.jsonl").open("w") as stream:
        for j, group in sorted(groups.items()):
            stream.write(compact({"source": sources[j], "sites": group}) + "\n")
    print("views", len(groups), "walls", len(options), "summary", dict(counts), flush=True)


if __name__ == "__main__":
    build()
