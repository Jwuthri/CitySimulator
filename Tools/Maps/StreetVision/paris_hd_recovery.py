"""Offline HD recovery of release-inferred Paris elevations.

Uses only the cached original of the exact camera used for the rejected SD wall.
The immutable candidate manifest binds the prior prediction, calibration, raw
frame digests, static catalogue and survey geometry. Never fetches or infers.
"""
import argparse
import hashlib
import json
import re
import sqlite3
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import cv2
import numpy as np

from paris_photo_index import DIR, HOST
from paris_photo_match import compact, inventories
from paris_photo_perspective import project_to_sensor

DEFAULT = DIR / "evening/hdtrial"
RELEASE = DIR.parents[1] / "StreetVisionParis/release"


def rows(path):
    with path.open() as f:
        for line in f:
            if not line.endswith("\n"):
                break  # Other survey passes may still be appending.
            yield json.loads(line)


def sha(data):
    return hashlib.sha256(data).hexdigest()


def atomic(path, data):
    tmp = path.with_suffix(".part")
    tmp.write_bytes(data)
    tmp.replace(path)


def full_successes():
    return {
        r["key"] for path in (DIR / "evening").glob("*/photos.jsonl")
        if path.parent.name.startswith(("pass", "visible"))
        for r in rows(path) if r["status"] == "ok" and r.get("extent") != "lower"
    }


def candidates(release, excluded_trials=()):
    path = release / "ParisBuildings.sqlite"
    db = sqlite3.connect(path.resolve().as_uri() + "?mode=ro", uri=True)
    inferred = {r[0] for r in db.execute("SELECT key FROM walls WHERE basis='inferred'")}
    db.close()
    inferred -= full_successes()
    # The same frozen key/sid was already screened in those trials, including
    # any that failed the image tests. Never enqueue it again as "new" evidence.
    excluded = {
        (r["prior"]["key"], r["prior"]["sid"])
        for trial in excluded_trials for r in rows(trial / "candidates.jsonl")
    }
    prior_keys = {r["key"] for trial in excluded_trials for r in rows(trial / "photos.jsonl")}
    inferred -= prior_keys
    catalog = json.loads((DIR / "letter-catalog.json").read_text())["items"]
    hd = {p.stem for p in (DIR / "hd").glob("*.jpg")}
    known = {}
    for path in [DIR / "letters.jsonl", *sorted((DIR / "evening").glob("*/letters.jsonl"))]:
        for r in rows(path):
            if r.get("status") != "ok":
                continue
            s = r["source"]
            sid = s["id"]
            if known.setdefault(sid, s["sha256"]) != s["sha256"]:
                raise ValueError("HD hash conflict " + sid)
    pred = {r["key"]: r for r in rows(DIR / "luna/predictions.jsonl")}
    selected = {}
    for r in rows(DIR / "photos.jsonl"):
        k, sid = r["key"], r["sid"]
        if k not in inferred or (k, sid) in excluded or sid not in hd or sid not in catalog or "matrix" not in r:
            continue
        p = pred.get(k)
        if r["status"] == "ok":
            if not p or p["sha256"] != r["sha256"]:
                continue
            reason = "X" if p["line"] == "X" else "non_X_inferred"
        elif r.get("reason") in ("weak_detail", "unclear"):
            reason = r["reason"]
        else:
            continue  # No reconstruction of missing sensor coverage.
        src, item = r["source"], catalog[sid]
        pin = src.get("projection") == "pinhole"
        if (src["id"] != sid or not re.fullmatch("[a-f0-9-]{36}", sid)
                or src["path"] != ("rect/" if pin else "sd/") + sid + ".jpg"
                or src["licence"] != "etalab-2.0" or src["hd"] != item["url"]
                or not src["hd"].startswith(HOST + "main-pictures/") or not src["author"]
                or not src["url"].startswith(HOST + "derivates/")):
            raise ValueError("Unexpected image origin " + k)
        if item["w"] < 2048 * 1.6 or item["h"] * 2048 != item["w"] * (1080 if pin else 1024):
            continue
        if k in selected:
            raise ValueError("Duplicate original observation " + k)
        selected[k] = dict(prior=r, reason=reason, prior_job=(p or {}).get("job"), item=item,
                           hd_sha256=known.get(sid))
    eaves = {r["key"]: r.get("eave") for r in rows(DIR / "attributes.jsonl") if r["key"] in selected}
    for site in inventories(True):
        k = site["key"]
        if k in selected:
            yield selected[k] | {"site": site, "eave": eaves.get(k)}


def decode(path, expected_sha, expected_shape):
    data = path.read_bytes()
    actual = sha(data)
    if expected_sha and actual != expected_sha:
        raise ValueError(f"Source digest changed {path}")
    im = cv2.imdecode(np.frombuffer(data, np.uint8), cv2.IMREAD_COLOR | cv2.IMREAD_IGNORE_ORIENTATION)
    if im is None or im.shape[:2] != expected_shape:
        raise ValueError(f"Unexpected sensor dimensions {path}")
    return im, actual, len(data)


def coordinates(rays, matrix, src):
    if src.get("projection") == "pinhole":
        return project_to_sensor(rays, matrix, src["focal"])
    a, b, c = np.moveaxis(rays @ matrix.T, -1, 0)
    x = (np.arctan2(a, b) / (2 * np.pi) + .5) * 2048 - .5
    y = (.5 - np.arctan2(c, np.hypot(a, b)) / np.pi) * 1024 - .5
    return x, y


def render(site, src, matrix, sd, hd):
    """Sample identical rays. Convert SD centre coordinates to native HD pixel centres."""
    pin = src.get("projection") == "pinhole"
    scale = hd.shape[1] / sd.shape[1]
    width = site["width"]
    ppm = min(66, 1850 / (width * 1.03))
    h, w = round(ppm * (25 - .08)), round(ppm * width * 1.03)
    a, b = np.asarray(site["left"]), np.asarray(site["right"])
    delta = a + np.linspace(-.015, 1.015, w)[:, None] * (b - a) - np.asarray(src["gps"])
    z = np.linspace(25, .08, h) - src["height"]
    low = np.empty((h, w, 3), np.uint8)
    high = np.empty_like(low)
    mask = np.ones((h, w), bool)
    border = cv2.BORDER_CONSTANT if pin else cv2.BORDER_WRAP
    for i in range(0, h, 160):
        chunk = slice(i, min(i + 160, h))
        rays = np.empty((len(z[chunk]), w, 3), "f")
        rays[:, :, :2] = delta
        rays[:, :, 2] = z[chunk, None]
        x, y = coordinates(rays, matrix, src)
        if pin:
            mask[chunk] = (x >= 0) & (x <= 2047) & (y >= 0) & (y <= 1079)
        for image, result, gain in ((sd, low, 1), (hd, high, scale)):
            result[chunk] = cv2.remap(image, (x + .5) * gain - .5, (y + .5) * gain - .5,
                                      cv2.INTER_LINEAR, borderMode=border, borderValue=(231, 231, 231))
    return low, high, mask, ppm


def detail(low, high, mask, height, ppm):
    """Require new upper-wall detail in the original, not just larger output dimensions."""
    roi = np.s_[-round(height * ppm):-round(3.65 * ppm), round(.025 * mask.shape[1]):round(.975 * mask.shape[1])]
    support = mask[roi]
    coverage = float(support.mean())
    if coverage < .93 or support[:max(1, len(support) // 5)].mean() < .77 or mask[-round(3 * ppm):].mean() < .96:
        return "sensor_cutoff", {}
    valid = cv2.erode(support.astype("uint8"), np.ones((7, 7), np.uint8))
    gray, sharpness = [], []
    for im in (low, high):
        g = cv2.cvtColor(im[roi], cv2.COLOR_BGR2GRAY)
        # Compare the same physical frequencies on both at identical scale.
        residual = cv2.absdiff(g, cv2.GaussianBlur(g, (7, 7), 1.15))
        sharpness.append(cv2.mean(residual, mask=valid)[0])
        gray.append(cv2.GaussianBlur(g, (11, 11), 2.25))
    corr = float(cv2.matchTemplate(gray[0], gray[1], cv2.TM_CCOEFF_NORMED)[0, 0])
    ratio = sharpness[1] / max(.01, sharpness[0])
    metrics = dict(coverage=round(coverage, 4), agreement=round(corr, 4),
                   sd_highpass=round(sharpness[0], 4), hd_highpass=round(sharpness[1], 4),
                   detail_ratio=round(ratio, 4))
    if corr < .89:
        return "unaligned", metrics
    if ratio < 1.15 or sharpness[1] < 1.2:
        return "insufficient_gain", metrics
    # Exclude features explained chiefly by foliage, traffic, highlights or noise.
    patch = cv2.resize(high[roi], None, fx=22 / ppm, fy=22 / ppm, interpolation=cv2.INTER_AREA)
    hsv = cv2.cvtColor(patch, cv2.COLOR_BGR2HSV)
    green = (hsv[:, :, 0] > 20) & (hsv[:, :, 0] < 89) & (hsv[:, :, 1] > 55)
    g = cv2.cvtColor(patch, cv2.COLOR_BGR2GRAY)
    if green.mean() > .20 or g.std() < 15 or np.mean((g < 9) | (g > 246)) > .40:
        return "exposure_or_foliage", metrics
    lines = cv2.createLineSegmentDetector(cv2.LSD_REFINE_STD).detect(g)[0]
    if lines is None:
        return "no_structure", metrics
    x, y, u, v = lines.reshape(-1, 4).T
    dx, dy = abs(u - x), abs(v - y)
    vertical = int(np.sum((dy > 18) & (dx < .15 * dy)))
    horizontal = int(np.sum((dx > 15) & (dy < .15 * dx)))
    metrics.update(upper_vertical=vertical, upper_horizontal=horizontal)
    if min(vertical, horizontal) < 4:
        return "no_structure", metrics
    return "ok", metrics


def recover(row):
    r, site, item = row["prior"], row["site"], row["item"]
    src, key, sid = r["source"], r["key"], r["sid"]
    pin = src.get("projection") == "pinhole"
    fit = r["fit"]
    ref = dict(key=key, sid=sid, prior_reason=row["reason"], projection="pinhole" if pin else "sphere")
    height = row["eave"] or (22 if site["h"] <= 5 else site["h"])
    if height < 7.5:
        return ref | dict(result="short_wall"), None
    if fit["inliers"] < (35 if pin else 24) or fit["median"] > (3.7 if pin else 4.5):
        return ref | dict(result="bad_fit"), None
    sd, _, _ = decode(DIR / src["path"], src["sha256"], (1080 if pin else 1024, 2048))
    path = "hd/" + sid + ".jpg"
    hd, digest, size = decode(DIR / path, row["hd_sha256"], (item["h"], item["w"]))
    scale = hd.shape[1] / sd.shape[1]
    mat = np.asarray(r["matrix"], "f")
    low, high, mask, ppm = render(site, src, mat, sd, hd)
    reason, quality = detail(low, high, mask, min(height, 25), ppm)
    ref.update(result=reason, gain=scale, **quality)
    if reason != "ok":
        return ref, None
    ok, data = cv2.imencode(".jpg", high, [cv2.IMWRITE_JPEG_QUALITY, 96])
    if not ok:
        raise ValueError("JPEG encode " + key)
    # Downstream tools calibrate against a fixed 2048-wide reference sensor.
    # Preserve that focal and separately publish the full-resolution intrinsics.
    full = src | dict(path=path, sd=src["url"], url=src["hd"], bytes=size, sha256=digest,
                      shape=list(hd.shape[:2]), sd_sha256=src["sha256"], sd_path=src["path"])
    if pin:
        full.update(native_focal=src["focal"] * scale, focal_reference_width=2048)
    record = {k: r[k] for k in ("key", "width", "rank", "arr", "first", "score", "sid", "matrix")}
    record.update(status="ok", plan="hd_recovery", projection=ref["projection"], source=full, fit=fit,
                  shape=list(high.shape[:2]), sha256=sha(data), extent="full", gain=scale, quality=quality,
                  estimate=min(height, 25), survey_height=bool(row["eave"]), prior_reason=row["reason"],
                  prior_job=row["prior_job"], prior_wall_sha256=r.get("sha256"))
    return ref, (record, data.tobytes())


def upper_structure(strip, height):
    """Reject detail from foliage, sky and oblique neighbours with no coherent upper window grid."""
    ppm = (strip.shape[0] - 1) / 24.92
    width = strip.shape[1] / ppm
    top, foot = round((25 - min(25, height)) * ppm), round((25 - 3.7) * ppm)
    patch = cv2.resize(strip[top:foot], None, fx=20 / ppm, fy=20 / ppm, interpolation=cv2.INTER_AREA)
    gray = cv2.cvtColor(patch, cv2.COLOR_BGR2GRAY)
    lines = cv2.createLineSegmentDetector(cv2.LSD_REFINE_STD).detect(gray)[0]
    if lines is None:
        return False, {}
    x, y, u, v = lines.reshape(-1, 4).T
    dx, dy = abs(u - x), abs(v - y)
    length = np.hypot(dx, dy)
    vertical = (dy > 16) & (dx < .13 * dy)
    horizontal = (dx > 13) & (dy < .13 * dx)
    long = length > 13
    aligned = vertical | horizontal
    proportion = float(np.sum(length[aligned]) / max(1, np.sum(length[long])))
    # Architectural structure should be present on both sides and not be
    # confined to a roof edge or a single, isolated vertical strip.
    bins = np.clip((4 * (x + u) * .5 / gray.shape[1]).astype(int), 0, 3)
    xcols = np.bincount(bins[vertical], minlength=4)
    row = np.minimum(1, ((y + v) / gray.shape[0]).astype(int))
    bands = np.bincount(row[aligned], minlength=2)
    nv, nh = int(vertical.sum()), int(horizontal.sum())
    ok = (proportion >= .72 and nv >= max(7, .70 * width) and nh >= max(6, .5 * width)
          and np.count_nonzero(xcols) >= 3 and min(bands) >= 4)
    return bool(ok), dict(alignment=round(proportion, 4), vertical=nv, horizontal=nh,
                           vertical_columns=xcols.tolist(), aligned_halves=bands.tolist())


def finalize(out):
    """Publish only projections with distributed architectural evidence."""
    measured = list(rows(out / "measurements.jsonl"))
    done = full_successes()
    accepted, details = [], []
    for r in measured:
        k = r["key"]
        data = (out / "walls" / (k + ".jpg")).read_bytes()
        if sha(data) != r["sha256"]:
            raise ValueError("Changed HD wall " + k)
        strip = cv2.imdecode(np.frombuffer(data, np.uint8), cv2.IMREAD_COLOR)
        ok, structure = upper_structure(strip, r["estimate"])
        result = "already_observed" if k in done else "ok" if ok else "ambiguous_structure"
        details.append(dict(key=k, result=result, **structure))
        if result == "ok":
            r["quality"].update(structure)
            accepted.append(r)
    summary = dict(
        measurements=len(measured), geometry=Counter(d["result"] for d in details),
        qa=Counter(r["result"] for r in rows(out / "qa.jsonl")),
        ready=len(accepted), reasons=Counter(r["prior_reason"] for r in accepted),
        cameras=len({r["sid"] for r in accepted}), projections=Counter(r["projection"] for r in accepted),
    )
    for name, records in (("geometry", details), ("photos", accepted)):
        atomic(out / (name + ".jsonl"), "".join(compact(r) + "\n" for r in records).encode())
    atomic(out / "report.json", (json.dumps(summary, indent=2) + "\n").encode())
    print(compact(summary))


def main(args):
    cv2.setNumThreads(1)
    out = args.out
    for sub in ("walls", "luna", "signs"):
        (out / sub).mkdir(exist_ok=True, parents=True)
    if (out / "photos.jsonl").exists():
        raise FileExistsError("Completed trial already exists. Choose an empty --out directory.")
    if (out / "measurements.jsonl").exists():
        finalize(out)
        return
    for name in ("inventory_paris.jsonl", "inventory_world.jsonl", "attributes.jsonl", "context.jsonl", "hd"):
        if not (out / name).exists():
            (out / name).symlink_to(DIR / name)
    frozen = out / "candidates.jsonl"
    if not frozen.exists():
        atomic(frozen, "".join(compact(r) + "\n" for r in candidates(args.release, args.exclude_trial)).encode())
    records = list(rows(frozen))
    print("HD candidates", len(records), Counter(r["reason"] for r in records), flush=True)
    counts = Counter()
    accepted = []
    with ThreadPoolExecutor(args.workers) as pool, (out / "qa.jsonl").open("w") as audit:
        for index, (quality, result) in enumerate(pool.map(recover, records), 1):
            audit.write(compact(quality) + "\n")
            counts[quality["result"]] += 1
            if result:
                row, data = result
                atomic(out / "walls" / (row["key"] + ".jpg"), data)
                accepted.append(row)
            if index % 100 == 0:
                print(index, counts, flush=True)
    atomic(out / "measurements.jsonl", "".join(compact(r) + "\n" for r in accepted).encode())
    finalize(out)


if __name__ == "__main__":
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--out", type=Path, default=DEFAULT)
    ap.add_argument("--release", type=Path, default=RELEASE)
    ap.add_argument("--exclude-trial", type=Path, action="append", default=[],
                    help="Omit all previous accepted keys and screened camera/wall pairs. Repeatable.")
    ap.add_argument("--workers", type=int, default=2)
    main(ap.parse_args())
