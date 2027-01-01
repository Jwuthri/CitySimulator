"""Offline experiment for complementary calibrated pinhole façade observations.

Only cached licensed sources are considered. Candidate coverage is projected
onto the surveyed wall plane. No image is filled, shifted or published.
"""
import argparse
import collections
import json
from pathlib import Path

import cv2
import numpy as np
import pyarrow.parquet as pq
from scipy.spatial import cKDTree

from paris_photo_index import DIR
from paris_photo_match import gps, inventories
from paris_photo_planar import FOCAL
from paris_photo_perspective import basis, camera, project_to_sensor

cv2.setNumThreads(2)


def read(path):
    with path.open() as f:
        for line in f:
            if line.strip():
                yield json.loads(line)


def interval(site, eye, mat, focal, height, margin):
    """Exact t interval whose entire vertical wall is inside the sensor."""
    a, b = np.asarray(site["left"]), np.asarray(site["right"])
    corners = np.array([[*(p-eye[:2]), z-eye[2]] for z in (.08, height) for p in (a, b)])
    x, y, z = (corners @ mat.T).T.reshape(3, 2, 2)
    rx, ry = (1023.5-margin)/focal, (539.5-margin)/focal
    constraints = np.stack((z-1, rx*z+x, rx*z-x, ry*z+y, ry*z-y))
    f0, f1 = constraints[:, :, 0], constraints[:, :, 1]
    slope = f1-f0
    if np.any((abs(slope) < 1e-9) & (f0 < 0)):
        return None
    lo, hi = 0., 1.
    pos, neg = slope > 1e-9, slope < -1e-9
    if pos.any():
        lo = max(lo, float(np.max(-f0[pos]/slope[pos])))
    if neg.any():
        hi = min(hi, float(np.min(-f0[neg]/slope[neg])))
    return (lo, hi) if hi > lo else None


def compatible(l, r, width):
    # The two views must reach the respective outer edges and overlap in
    # physical space, with a margin for registration evidence.
    return l[0] <= 1e-6 and r[1] >= 1-1e-6 and (l[1]-r[0])*width >= max(0.8, .12*width)


def nominal(sites, sources, positions, margin):
    if not len(sources):
        return []
    tree = cKDTree(positions)
    mats = np.array([basis(s["az"]) for s in sources])
    result = []
    for start in range(0, len(sites), 256):
        part = sites[start:start+256]
        a, b, normal = [np.asarray([s[k] for s in part]) for k in ("left", "right", "normal")]
        width = np.asarray([s["width"] for s in part])
        height = np.asarray([s["h"] for s in part])
        mid = (a+b)/2
        near = tree.query_ball_point(mid, 72, return_sorted=True)
        lens = [len(q) for q in near]
        if not sum(lens):
            continue
        i = np.repeat(np.arange(len(part)), lens)
        j = np.concatenate(near).astype(int)
        delta = positions[j]-mid[i]
        back = np.sum(delta*normal[i], axis=1)
        dist = np.linalg.norm(delta, axis=1)
        cosine = back / np.maximum(.1, dist)
        good = (back >= 3.5) & (cosine >= .25)
        i, j, cosine, dist = (v[good] for v in (i, j, cosine, dist))
        if not len(i):
            continue
        corners = np.empty((len(i), 2, 2, 3))
        corners[:, :, 0, :2] = a[i, None] - positions[j, None]
        corners[:, :, 1, :2] = b[i, None] - positions[j, None]
        corners[:, 0, :, 2] = .08-2.5
        corners[:, 1, :, 2] = height[i, None]-2.5
        xyz = np.einsum("nhpc,nkc->nhpk", corners, mats[j])
        x, y, z = np.moveaxis(xyz, -1, 0)
        rx, ry = (1023.5-margin)/FOCAL, (539.5-margin)/FOCAL
        f = np.stack((z-1, rx*z+x, rx*z-x, ry*z+y, ry*z-y), axis=2)
        f0, f1 = f[:, :, :, 0], f[:, :, :, 1]
        slope = f1-f0
        roots = -f0 / np.where(abs(slope) > 1e-9, slope, 1)
        lo = np.maximum(0, np.max(np.where(slope > 1e-9, roots, -np.inf), axis=(1, 2)))
        hi = np.minimum(1, np.min(np.where(slope < -1e-9, roots, np.inf), axis=(1, 2)))
        good = (~np.any((abs(slope) <= 1e-9) & (f0 < 0), axis=(1, 2))
                & (hi > lo) & ((hi-lo)*width[i] >= np.maximum(2, .18*width[i])))
        i, j, lo, hi, cosine, dist = (v[good] for v in (i, j, lo, hi, cosine, dist))
        if not len(i):
            continue
        full = np.zeros(len(part), bool)
        np.logical_or.at(full, i, (lo <= 1e-6) & (hi >= 1-1e-6))
        keep = ~full[i] & ((lo <= 1e-6) | (hi >= 1-1e-6))
        i, j, lo, hi, cosine, dist = (v[keep] for v in (i, j, lo, hi, cosine, dist))
        if not len(i):
            continue
        order = np.argsort(i, kind="stable")
        i, j, lo, hi, cosine, dist = (v[order] for v in (i, j, lo, hi, cosine, dist))
        starts = np.flatnonzero(np.r_[True, i[1:] != i[:-1]])
        ends = np.r_[starts[1:], len(i)]
        for s, e in zip(starts, ends):
            n = int(i[s])
            lefts = [k for k in range(s, e) if lo[k] <= 1e-6]
            rights = [k for k in range(s, e) if hi[k] >= 1-1e-6]
            pairs = [(float(4-2*(cosine[l]+cosine[r])+.01*(dist[l]+dist[r])), int(j[l]), int(j[r]))
                     for l in lefts for r in rights
                     if j[l] != j[r] and (hi[l]-lo[r])*width[n] >= max(.8, .12*width[n])]
            if pairs:
                pairs.sort()
                result.append((start+n, pairs[:3]))
    return result


def rectified(im, site, eye, mat, focal, height, ppm=24):
    a, b = np.array(site["left"]), np.array(site["right"])
    w, h = max(2, round(site["width"]*ppm)), max(2, round(height*ppm))
    t = np.linspace(0, 1, w)
    rays = np.empty((h, w, 3), np.float32)
    rays[:, :, :2] = a + t[:, None]*(b-a) - eye[:2]
    rays[:, :, 2] = np.linspace(height, .08, h)[:, None]-eye[2]
    x, y = project_to_sensor(rays, mat, focal)
    depth = (rays @ mat.T)[:, :, 2]
    mask = (x >= 2) & (x <= 2045) & (y >= 2) & (y <= 1077) & (depth > 1)
    img = cv2.remap(im, x, y, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT)
    return img, mask


def overlap_quality(a, b, mask, ppm=24):
    """Check alignment without applying a fitted displacement."""
    gray = [cv2.cvtColor(im, cv2.COLOR_BGR2GRAY) for im in (a, b)]
    m = cv2.erode(mask.astype(np.uint8)*255, np.ones((9, 9), np.uint8))
    # Street-level vehicles and signs are unreliable registration evidence.
    m[int(len(m)*.81):] = 0
    sift = cv2.SIFT_create(nfeatures=1600)
    features = [sift.detectAndCompute(g, m) for g in gray]
    if any(d is None or len(d) < 12 for _, d in features):
        return {"accepted": False, "reason": "texture"}
    (ka, da), (kb, db) = features
    matcher = cv2.BFMatcher()
    def ratio(d1, d2):
        return {m.queryIdx: m.trainIdx for m, n in matcher.knnMatch(d1, d2, k=2)
                if m.distance < .72*n.distance}
    ab, ba = ratio(da, db), ratio(db, da)
    mutual = [(i, j) for i, j in ab.items() if ba.get(j) == i]
    if not mutual:
        return {"accepted": False, "reason": "matches"}
    pa = np.array([ka[i].pt for i, _ in mutual])
    pb = np.array([kb[j].pt for _, j in mutual])
    err = np.linalg.norm(pa-pb, axis=1)
    close = err <= 3
    count = int(close.sum())
    bins = len(set(np.minimum((pa[close, 1]/max(1, len(m))*4).astype(int), 3)))
    xs = pa[close, 0]
    xbins = len(set(np.minimum(((xs-xs.min())/max(1, xs.max()-xs.min())*2).astype(int), 1))) if count else 0
    median = float(np.median(err)) if len(err) else 1e9
    p90 = float(np.percentile(err[close], 90)) if count else 1e9
    good = count >= 12 and bins >= 3 and xbins >= 2 and count >= .65*len(err) and median <= 1.5 and p90 <= 2.5
    return {"accepted": bool(good), "reason": "ok" if good else "alignment",
            "mutual": len(err), "within_3px": count, "vertical_bands": bins, "horizontal_bands": xbins,
            "median_px": median, "p90_inliers_px": p90}


def fragment_quality(img, mask):
    """Require structural evidence in the actual visible part of each view."""
    valid = cv2.erode(mask.astype(np.uint8), np.ones((9, 9), np.uint8)).astype(bool)
    if not valid.any():
        return {"accepted": False, "reason": "empty"}
    gray = cv2.cvtColor(img, cv2.COLOR_BGR2GRAY)
    hsv = cv2.cvtColor(img, cv2.COLOR_BGR2HSV)
    green = (hsv[:, :, 0] > 20) & (hsv[:, :, 0] < 89) & (hsv[:, :, 1] > 55)
    lines = cv2.createLineSegmentDetector(cv2.LSD_REFINE_STD).detect(gray)[0]
    vertical = 0
    if lines is not None:
        lines = lines.reshape(-1, 4)
        mid = np.rint((lines[:, :2] + lines[:, 2:])/2).astype(int)
        mid[:, 0] = np.clip(mid[:, 0], 0, gray.shape[1]-1)
        mid[:, 1] = np.clip(mid[:, 1], 0, gray.shape[0]-1)
        dx, dy = abs(lines[:, 2]-lines[:, 0]), abs(lines[:, 3]-lines[:, 1])
        vertical = int(np.sum((dy > 20) & (dx < .18*dy) & valid[mid[:, 1], mid[:, 0]]))
    vegetation = float(green[valid].mean())
    contrast = float(gray[valid].std())
    return {"accepted": bool(vertical >= 5 and vegetation <= .23 and contrast >= 15),
            "vertical": vertical, "vegetation": vegetation, "contrast": contrast}


def verify(site, pair, sources, positions, obstacles, out, sample_id, calibration_cache=None):
    images, masks, intervals = [], [], []
    for j in pair:
        src = sources[j]
        path = DIR / "rect" / (src["id"]+".jpg")
        im = cv2.imread(str(path), cv2.IMREAD_COLOR | cv2.IMREAD_IGNORE_ORIENTATION)
        if im is None or im.shape[:2] != (1080, 2048):
            return {"accepted": False, "reason": "image"}
        src = dict(src, gps=positions[j].tolist(), height=2.5)
        key = (site["key"], src["id"])
        if calibration_cache is not None and key in calibration_cache:
            fitted = calibration_cache[key]
        else:
            try:
                fitted = camera(im, src, site)
            except (ValueError, ArithmeticError, np.linalg.LinAlgError, cv2.error):
                fitted = None
            if calibration_cache is not None:
                calibration_cache[key] = fitted
        if fitted is None:
            return {"accepted": False, "reason": "calibration"}
        mat, focal, stats = fitted
        if stats["inliers"] < 35 or stats["median"] > 3.7:
            return {"accepted": False, "reason": "calibration"}
        eye = np.r_[positions[j], 2.5]
        iv = interval(site, eye, mat, focal, site["h"], 3)
        if iv is None:
            return {"accepted": False, "reason": "calibrated_bounds"}
        img, mask = rectified(im, site, eye, mat, focal, site["h"])
        images.append(img)
        masks.append(mask)
        intervals.append(iv)
    l, r = intervals
    # Pair order can reverse after calibration.
    if l[0] > r[0]:
        images.reverse(); masks.reverse(); intervals.reverse()
        pair = pair[::-1]
        l, r = intervals
    if not compatible(l, r, site["width"]):
        return {"accepted": False, "reason": "calibrated_bounds"}
    # Ray tests apply to each view's visible section, including the overlap.
    a, b, normal = (np.asarray(site[k]) for k in ("left", "right", "normal"))
    for j, (lo, hi) in zip(pair, intervals):
        ts = np.linspace(lo, hi, 17)
        origins = a+ts[:, None]*(b-a)+normal*.08
        ends = np.repeat(positions[j][None, :], len(ts), axis=0)
        rays = __import__("shapely").linestrings(np.stack((origins, ends), axis=1))
        if len(obstacles.query(rays, predicate="intersects")[0]):
            return {"accepted": False, "reason": "occluded"}
    overlap = masks[0] & masks[1]
    q = overlap_quality(images[0], images[1], overlap)
    fragments = [fragment_quality(im, mask) for im, mask in zip(images, masks)]
    q["fragments"] = fragments
    if q["accepted"] and not all(f["accepted"] for f in fragments):
        q.update(accepted=False, reason="fragment_quality")
    q["overlap_m"] = float((l[1]-r[0])*site["width"])
    if sample_id < 12:
        pic = np.concatenate(images, axis=0)
        cv2.imwrite(str(out / f"sample-{sample_id:03d}.jpg"), pic)
    return q


def run(args):
    out = args.out
    out.mkdir(parents=True, exist_ok=True)
    target = {r["key"] for r in read(args.release/"ParisStreetVision.jsonl") if r.get("basis") != "photo"}
    target.difference_update(r["key"] for r in read(args.release/"retained.jsonl"))
    sites = [s for s in inventories(True) if s["key"] in target and 5 < s["h"] <= 25 and s["width"] <= 50]
    photos = pq.read_table(DIR/"pinhole.parquet")
    cache = {p.stem for p in (DIR/"rect").glob("*.jpg")}
    idx = [i for i, s in enumerate(photos["id"].to_pylist()) if s in cache]
    photos = photos.take(idx)
    srcs = photos.to_pylist()
    pos = gps(photos)
    candidates = nominal(sites, srcs, pos, args.margin)
    with (out/"candidates.jsonl").open("w") as f:
        for n, pairs in candidates:
            f.write(json.dumps({"key": sites[n]["key"], "pairs": [
                [srcs[l]["id"], srcs[r]["id"]] for _, l, r in pairs]})+"\n")
    # Sample evenly across the deterministic inventory order.
    sample = np.linspace(0, len(candidates)-1, min(args.verify, len(candidates)), dtype=int) if candidates else []
    counts = collections.Counter()
    details = []
    if len(sample):
        from paris_inventory import load_obstacles
        obstacles = load_obstacles()
        for k, ci in enumerate(sample):
            n, pairs = candidates[ci]
            _, l, r = pairs[0]
            q = verify(sites[n], (l, r), srcs, pos, obstacles, out, k)
            counts[q["reason"]] += 1
            details.append({"key": sites[n]["key"], "sources": [srcs[l]["id"], srcs[r]["id"]], **q})
            print("verified", k+1, "/", len(sample), q["reason"], flush=True)
    summary = {"target": len(target), "eligible_height_width": len(sites), "cached_pinhole": len(srcs),
               "nominal_pair_walls": len(candidates), "sample": len(details), "sample_outcomes": counts,
               "note": "Geometric candidates are not verified coverage. No extrapolation or image correction."}
    (out/"summary.json").write_text(json.dumps(summary, indent=2)+"\n")
    (out/"verification.json").write_text(json.dumps(details, indent=2)+"\n")
    print(json.dumps(summary, indent=2), flush=True)


def recheck(args):
    """Verify all saved alternative pairs without repeating the inventory scan."""
    out = args.out
    out.mkdir(parents=True, exist_ok=True)
    candidates = list(read(args.recheck))
    keys = {r["key"] for r in candidates}
    sites = {s["key"]: s for s in inventories(True) if s["key"] in keys}
    photos = pq.read_table(DIR/"pinhole.parquet")
    ids = photos["id"].to_pylist()
    needed = {sid for r in candidates for p in r["pairs"] for sid in p}
    ix = [i for i, sid in enumerate(ids) if sid in needed]
    photos = photos.take(ix)
    srcs, pos = photos.to_pylist(), gps(photos)
    lookup = {s["id"]: i for i, s in enumerate(srcs)}
    from paris_inventory import load_obstacles
    obstacles = load_obstacles()
    counts = collections.Counter()
    accepted = set()
    details = []
    calibration_cache = {}
    for r in candidates:
        for pair in r["pairs"]:
            q = verify(sites[r["key"]], tuple(lookup[sid] for sid in pair), srcs, pos,
                       obstacles, out, len(details), calibration_cache)
            counts[q["reason"]] += 1
            if q["accepted"]:
                accepted.add(r["key"])
            details.append({"key": r["key"], "sources": pair, **q})
            print("verified", len(details), r["key"], q["reason"], flush=True)
    summary = {"candidate_walls": len(candidates), "pairs_tested": len(details),
               "verified_walls": len(accepted), "outcomes": counts}
    (out/"summary.json").write_text(json.dumps(summary, indent=2)+"\n")
    (out/"verification.json").write_text(json.dumps(details, indent=2)+"\n")
    print(json.dumps(summary, indent=2), flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--release", type=Path, default=Path("Build/StreetVisionParis/release"))
    parser.add_argument("--out", type=Path, default=DIR/"pinhole_pairs")
    parser.add_argument("--verify", type=int, default=32)
    parser.add_argument("--margin", type=float, default=15)
    parser.add_argument("--recheck", type=Path, help="Verify every pair in an existing candidates.jsonl")
    args = parser.parse_args()
    (recheck if args.recheck else run)(args)
