"""Responsible Panoramax storage acquisition and automatic municipal wall rectification.

Uses only direct Etalab 2.0 public static image links indexed by paris_photo_index.
Never queries the interactive search API. Caches each camera, checks content, yields
crop bytes atomically before publishing the corresponding line in photos.jsonl.

Run with the LiveAtlas venv, PYTHONPATH=Build/inputs/StreetVision/lib, after
paris_inventory.py. Obtain the weekly catalog with paris_photo_index.py, then
run paris_photo_match.py, paris_photo_planar.py, paris_photo_extra.py and
paris_photo_schedule.py. To reuse adjacent views with no more camera downloads,
run paris_photo_reuse.py and rerun paris_photo_schedule.py with --reuse.
Finally run paris_photo_alternates.py to allow recovery from cached photos.
Set --until to an ISO 8601 timestamp with UTC offset for a new collection window.
The January run used 4, 8 then 14 workers at 150, 300 then 540 requests/min. A stop-photos file stops the
worker after in-flight requests. Run paris_photo_report.py --verify to check
originals, strips, camera metadata and the append-only assignment log offline.
"""

import argparse
import collections
import datetime
import email.utils
import fcntl
import hashlib
import json
import re
import threading
import time
from concurrent import futures

import cv2
import numpy as np
import requests
from draw import digest
from paris_photo_alternates import read_alternates
from paris_photo_index import DIR, HOST, UA
from paris_photo_match import compact
from project import camera, project

WALLS = DIR / "walls"
OUTPUT = DIR / "photos.jsonl"
STOP = DIR / "stop-photos"
LOCAL = threading.local()
WINDOW = "2027-01-01T13:11:00-08:00"


class Limit:
    """Bound start rate globally, including across concurrent storage connections."""

    def __init__(self, rpm, until):
        self.end = until
        self.lock = threading.Lock()
        self.next = 0
        self.delay = 60 / rpm
        self.halted = False

    def wait(self):
        while True:
            with self.lock:
                if self.halted or STOP.exists() or time.time() >= self.end:
                    raise InterruptedError("Acquisition stopped")
                now = time.monotonic()
                if self.next <= now:
                    self.next = now + self.delay
                    return
                seconds = self.next - now
            time.sleep(min(seconds, 2))

    def slowdown(self, response):
        header = response.headers.get("Retry-After", "60")
        try:
            seconds = int(header)
        except ValueError:
            try:
                seconds = email.utils.parsedate_to_datetime(header).timestamp() - time.time()
            except (TypeError, ValueError):
                seconds = 180
        with self.lock:
            self.delay = max(0.2, min(10, self.delay * 2))
            self.next = max(self.next, time.monotonic() + max(60, seconds))
            print("storage backoff", response.status_code, seconds, flush=True)


def fetch(src, limit):
    sid = src["id"]
    perspective = src.get("projection") == "pinhole"
    prefix = "rect/" if perspective else "sd/"
    if (
        src["licence"] != "etalab-2.0"
        or not src["url"].startswith(HOST + "derivates/")
        or not src["url"].endswith("/sd.jpg")
        or not re.fullmatch("[a-f0-9-]{36}", sid)
        or src["path"] != prefix + sid + ".jpg"
    ):
        raise ValueError("Unexpected storage asset")
    path = DIR / src["path"]
    if path.exists():
        data = path.read_bytes()
    else:
        if limit is None:
            raise FileNotFoundError(path)
        if not hasattr(LOCAL, "session"):
            session = requests.Session()
            session.headers.update({"User-Agent": UA, "Accept": "image/jpeg"})
            LOCAL.session = session
        limit.wait()
        resp = LOCAL.session.get(src["url"], timeout=(8, 28), allow_redirects=False)
        if resp.status_code in (429, 503):
            limit.slowdown(resp)
        if resp.status_code in (401, 403):
            limit.halted = True
        resp.raise_for_status()
        data = resp.content
    if not data.startswith(b"\xff\xd8") or len(data) > 3_000_000:
        raise ValueError("Not a standard JPEG")
    im = cv2.imdecode(np.frombuffer(data, np.uint8), cv2.IMREAD_COLOR | cv2.IMREAD_IGNORE_ORIENTATION)
    if im is None or im.shape[:2] != ((1080, 2048) if perspective else (1024, 2048)):
        raise ValueError("Unexpected panorama size")
    if not path.exists():
        tmp = path.with_suffix(".part")
        tmp.write_bytes(data)
        tmp.replace(path)
    src.update(bytes=len(data), sha256=hashlib.sha256(data).hexdigest())
    return im


def spherical(im, src, site):
    a = np.asarray(site["left"])
    b = np.asarray(site["right"])
    w = site["width"]
    u = (b - a) / w
    v = np.asarray(site["normal"])
    mat, stats = camera(im, src, u, v)
    if stats["inliers"] < 24 or stats["median"] > 4.5 or not np.isfinite(mat).all():
        raise ValueError("No reliable structural line fit")
    # Same image-space geometry as project.py. Pixel budget tracks the source
    # angular resolution, avoiding large interpolated blur for narrow frontages.
    width = int(np.clip(round(w * 30), 180, 900))
    x = np.linspace(-0.015, 1.015, width)
    rays = np.empty((round(width * 25 / (1.03 * w)), width, 3), dtype=np.float32)
    rays[:, :, :2] = a + x[:, None] * (b - a) - np.asarray(src["gps"])
    rays[:, :, 2] = np.linspace(25, 0.08, len(rays))[:, None] - src["height"]
    strip = project(im, mat.astype("f"), rays)
    stats["angles"] = stats["angles"].tolist()
    return strip, mat, stats


def visible_detail(strip, gray, site, stats):
    """Reject soft, severely skewed and occluded glimpses along intersections."""
    from paris_photo_planar import expected_height

    h = expected_height(site)
    w = site["width"]
    # Include architectural detail above traffic and storefronts.
    wall = gray[-int(len(gray) * h / 25) :]
    hsv = cv2.cvtColor(strip[-len(wall) :], cv2.COLOR_BGR2HSV)
    vegetation = float(np.mean((hsv[:, :, 0] > 20) & (hsv[:, :, 0] < 89) & (hsv[:, :, 1] > 46)))
    frame = cv2.resize(wall, (round(18 * w), round(18 * h)), interpolation=cv2.INTER_AREA)
    lines = cv2.createLineSegmentDetector(cv2.LSD_REFINE_STD).detect(frame)[0]
    if lines is None:
        return False
    x1, y1, x2, y2 = lines.reshape(-1, 4).T
    dx, dy = abs(x1 - x2), abs(y1 - y2)
    vertical = (dx < 0.13 * dy) & (dy > 14)
    horizontal = (dy < 0.13 * dx) & (dx > 13)
    upper = (y1 + y2) * 0.5 < len(frame) - 18 * 3.7
    long = np.hypot(dx, dy) > 14
    alignment = float(np.sum(upper & (vertical | horizontal)) / max(1, np.sum(upper & long)))
    vx = int((upper & vertical).sum())
    hx = int((upper & horizontal).sum())
    gradx = float(cv2.Sobel(frame, cv2.CV_32F, 1, 0).std())
    grady = float(cv2.Sobel(frame, cv2.CV_32F, 0, 1).std())
    stats.update(
        wall_green=vegetation,
        upper_vertical=vx,
        upper_horizontal=hx,
        alignment=alignment,
        gradx=gradx,
        grady=grady,
        clear_rays=site["clear_rays"],
    )
    return (
        vegetation < 0.14
        and vx >= max(7, 0.7 * w)
        and hx >= max(7, 0.5 * w)
        and alignment >= 0.72
        and min(gradx, grady) > 32
        and 0.50 * grady < gradx < 2.2 * grady
    )


def crop(im, src, site):
    if src.get("projection") == "pinhole":
        from paris_photo_perspective import rectify

        strip, mat, stats, focal, reason = rectify(im, src, site)
        src = dict(src, focal=focal)
        if reason:
            return {"status": "error", "reason": reason, "source": src, "matrix": mat.tolist(), "fit": stats}
    else:
        strip, mat, stats = spherical(im, src, site)
    gray = cv2.cvtColor(strip, cv2.COLOR_BGR2GRAY)
    if gray.std() < 9 or np.mean(gray > 246) > 0.79:
        raise ValueError("Low contrast projection")
    stats["edge_fraction"] = float((cv2.Canny(gray, 45, 95) > 0).mean())
    if site.get("plan") == "reuse" and not visible_detail(strip, gray, site, stats):
        return {
            "status": "error",
            "reason": "weak_detail",
            "source": src,
            "matrix": mat.tolist(),
            "fit": stats,
        }
    ok, jpg = cv2.imencode(".jpg", strip, [cv2.IMWRITE_JPEG_QUALITY, 94])
    if not ok:
        raise ValueError("JPEG encoding failed")
    path = WALLS / (site["key"] + ".jpg")
    if path.exists():
        if digest(path) != hashlib.sha256(jpg).hexdigest():
            raise ValueError("Existing crop changed")
    else:
        tmp = path.with_suffix(".part")
        tmp.write_bytes(jpg.tobytes())
        tmp.replace(path)
    return {
        "status": "ok",
        "sha256": hashlib.sha256(jpg).hexdigest(),
        "source": src,
        "matrix": mat.tolist(),
        "fit": stats,
        "shape": list(strip.shape[:2]),
    }


def attempt(im, src, site):
    try:
        return crop(im, src, site)
    except (ValueError, TypeError, ArithmeticError, RuntimeError, np.linalg.LinAlgError, cv2.error) as exc:
        return {
            "status": "error",
            "reason": "projection",
            "detail": type(exc).__name__ + ": " + str(exc)[:200],
        }


def recover(site, result, choices):
    """Check already available alternatives. No new requests, no duplicate wall records."""
    tried = []
    for source, score in choices:
        other = source.copy()
        try:
            image = fetch(other, None)
        except (OSError, ValueError, cv2.error):
            continue
        alternate = attempt(image, other, site | {"clear_rays": 9, "plan": "reuse"})
        tried.append([other["id"], alternate.get("reason", "ok")])
        if alternate["status"] == "ok":
            alternate.update(
                score=score,
                sid=other["id"],
                projection=other.get("projection", "sphere"),
                primary_reason=result["reason"],
                alternate_attempts=tried,
            )
            return alternate
    if tried:
        result["alternate_attempts"] = tried
    return result


def compute(group, limit):
    src = group["source"]
    try:
        im = fetch(src, limit)
    except InterruptedError:
        return []
    except (OSError, requests.RequestException, ValueError, cv2.error) as exc:
        with limit.lock:
            if limit.delay < 0.2:
                print("Storage error, lowering global rate to 5/s", flush=True)
                limit.delay = 0.2
        im = None
        error = type(exc).__name__ + ": " + str(exc)[:200]
    records = []
    for site in group["sites"]:
        rec = {k: site[k] for k in ("key", "width", "rank", "arr", "first", "score")}
        rec["plan"] = site.get("plan", "matches")
        rec["sid"] = src["id"]
        rec["projection"] = src.get("projection", "sphere")
        if im is None:
            rec.update(status="error", reason="storage", detail=error)
        else:
            result = attempt(im, src, site)
            if result["status"] != "ok" and site.get("alternates"):
                result = recover(site, result, site["alternates"])
                if result["status"] == "ok":
                    rec["primary_sid"] = src["id"]
            rec.update(result)
        records.append(rec)
    return records


def run(args):
    WALLS.mkdir(parents=True, exist_ok=True)
    (DIR / "sd").mkdir(exist_ok=True)
    (DIR / "rect").mkdir(exist_ok=True)
    lease = (DIR / "photos.lock").open("a")
    fcntl.flock(lease, fcntl.LOCK_EX | fcntl.LOCK_NB)
    cv2.setNumThreads(1)
    done = {}
    if OUTPUT.exists():
        for line in OUTPUT.open():
            rec = json.loads(line)
            if rec["key"] in done:
                raise ValueError("Duplicate completed wall " + rec["key"])
            done[rec["key"]] = rec.get("primary_sid", rec["sid"])
    remaining = []
    covered = set()
    sources = {}
    alternatives = read_alternates(digest(DIR / args.plan))
    with (DIR / args.plan).open() as fp:
        for line in fp:
            group = json.loads(line)
            sid = group["source"]["id"]
            if sid in sources:
                raise ValueError("Duplicate camera " + sid)
            for site in group["sites"]:
                if site["key"] in covered or site["h"] > 35 or site["width"] > 50:
                    raise ValueError("Unexpected site " + site["key"])
                if done.get(site["key"], sid) != sid:
                    raise ValueError("Source changed " + site["key"])
                covered.add(site["key"])
                site["alternates"] = [(sources[x], score) for x, score in alternatives.get(site["key"], [])]
            sources[sid] = group["source"]
            group["sites"] = [s for s in group["sites"] if s["key"] not in done]
            if group["sites"]:
                remaining.append(group)
    if done.keys() - covered:
        raise ValueError("Schedule omits completed walls")
    print("plan", args.plan, digest(DIR / args.plan), "rpm", args.rpm, "workers", args.workers, flush=True)
    print("cameras remaining", len(remaining), "walls done", len(done), flush=True)
    until = datetime.datetime.fromisoformat(args.until)
    if until.tzinfo is None:
        raise ValueError("Provide a UTC offset with --until")
    limit = Limit(args.rpm, until.timestamp())
    start = time.monotonic()
    counts = collections.Counter()
    recent = collections.deque(maxlen=25)
    with futures.ThreadPoolExecutor(max_workers=args.workers) as pool, OUTPUT.open("a") as dst:
        pending = set()
        i = 0
        while pending or i < min(args.max_cameras, len(remaining)):
            while (
                not STOP.exists()
                and not limit.halted
                and time.time() < limit.end
                and len(pending) < args.workers
                and i < min(args.max_cameras, len(remaining))
            ):
                pending.add(pool.submit(compute, remaining[i], limit))
                i += 1
            if not pending:
                break
            ready, pending = futures.wait(pending, return_when=futures.FIRST_COMPLETED)
            for fut in ready:
                records = fut.result()
                for rec in records:
                    dst.write(compact(rec) + "\n")
                    counts[rec.get("reason", "ok")] += 1
                    if "primary_sid" in rec:
                        counts["recovered"] += 1
                dst.flush()
                if records:
                    recent.append(records[0].get("reason") == "storage")
                    counts["panos"] += 1
                    counts[records[0]["projection"]] += 1
                    if sum(recent) >= 15:
                        limit.halted = True
                        print("Stopping after repeated storage errors", flush=True)
                    if counts["panos"] % 100 == 0 or counts["panos"] in (1, 5, 20):
                        print(
                            datetime.datetime.now().isoformat(timespec="seconds"),
                            "elapsed",
                            int(time.monotonic() - start),
                            dict(counts),
                            flush=True,
                        )
    print("finished", dict(counts), "remaining groups", len(remaining) - i, flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--max-cameras", type=int, default=1000000)
    parser.add_argument("--workers", type=int, choices=range(1, 17), default=3)
    parser.add_argument("--rpm", type=int, choices=range(1, 541), default=120)
    parser.add_argument("--until", default=WINDOW)
    parser.add_argument("--plan", default="schedule.jsonl")
    run(parser.parse_args())
