"""Reproject blank storefront labels from original open-licensed camera files.

Prepare a ranked shortlist offline with --plan. Use --collect for the separate,
budgeted storage pass. CAMERA IDs must also occur in the immutable wall journal
and the catalog entry must advertise the exact same Etalab HD URL. No search
requests, no other viewpoints, no text generation or model calls here.
"""

import argparse
import collections
import concurrent.futures as cf
import datetime
import fcntl
import hashlib
import json
import math
import re
import shutil
import threading
import time

import cv2
import numpy as np
import pyarrow as pa
import pyarrow.compute as pc
import pyarrow.parquet as pq
import requests
from draw import digest
from paris_photo_index import DIR, HOST, UA, ParquetBlock, groups
from paris_photo_match import compact, inventories
from paris_photo_perspective import project_to_sensor
from paris_photo_report import atomic, records
from paris_photos import Limit
from project import project
from urllib3.exceptions import HTTPError

ACTIVE = DIR
CACHE_ONLY = False
PLAN_ONLY = False
PLANS = [DIR / "schedule.jsonl"]
CROPS = DIR / "letters"
HD = DIR / "hd"
LOG = DIR / "letters.jsonl"
REQUESTS = DIR / "letter-requests.jsonl"
DONE = DIR / "letters-finished"
STOP = DIR / "stop-letters"
END = datetime.datetime.fromisoformat("2027-01-01T16:56:30-08:00").timestamp()
MIN_FREE = 35 * 1024**3
RATE = DIR / "letters-rpm"
SINGLE = 16_000_000
LOW, HIGH = 1.8, 5.2
LOCAL = threading.local()
PAUSE = DIR / "pano-retry-until"


def configure_pass(folder, plans, until):
    """Select the append-only journals for another survey, sharing only original images."""
    global ACTIVE, PLANS, CROPS, LOG, REQUESTS, DONE, STOP, RATE, END
    ACTIVE, PLANS, END = folder, plans, until
    CROPS = folder / "letters"
    LOG = folder / "letters.jsonl"
    REQUESTS = folder / "letter-requests.jsonl"
    DONE = folder / "letters-finished"
    STOP = folder / "stop-letters"
    RATE = folder / "letters-rpm"


def pause_epoch():
    try:
        value = float(PAUSE.read_text().strip())
        return value if math.isfinite(value) else time.time() + 1
    except FileNotFoundError:
        return 0.0
    except ValueError:
        return time.time() + 1


class SharedLimit(Limit):
    """Observe the same epoch backoff as the independent SD queue."""

    def wait(self):
        while True:
            delay = pause_epoch() - time.time()
            if delay > 0:
                if self.halted or STOP.exists() or time.time() >= self.end:
                    raise InterruptedError("HD queue stopped while paused")
                time.sleep(min(1.0, delay))
                continue
            super().wait()
            if pause_epoch() <= time.time():
                return

    def slowdown(self, response):
        super().slowdown(response)
        with self.lock:
            epoch = time.time() + max(60.0, self.next - time.monotonic())
            with (DIR / "pano-retry.lock").open("a") as fp:
                fcntl.flock(fp, fcntl.LOCK_EX)
                tmp = DIR / "pano-retry-until.hd.tmp"
                tmp.write_text(str(max(epoch, pause_epoch())) + "\n")
                tmp.replace(PAUSE)


def catalog():
    """Pin original picture URL, sensor dimensions and size estimate from the offline catalog."""
    if ACTIVE.name.startswith("visible") and not PLAN_ONLY:
        items = {}
        # Only camera metadata. Shop bounds and poses must come exclusively
        # from the current survey's own sign and photo journals.
        for archive in [DIR, *sorted((DIR / "evening").glob("pass*"))]:
            cat = archive / "letter-catalog.json"
            if cat.is_file():
                items.update(json.loads(cat.read_text())["items"])
        return items
    path = ACTIVE / "letter-catalog.json"
    version = ":".join(digest(plan) for plan in PLANS)
    if path.exists():
        prior = json.loads(path.read_text())
        if prior["schedule"] == version:
            return prior["items"]
    sources = {row["source"]["id"]: row["source"] for plan in PLANS for row in records(plan)}
    wanted = pa.array(sorted(sources))
    meta = pq.ParquetFile(DIR / "footer.bin").metadata
    items = {}
    for i, ofs, _ in groups(meta):
        block = ParquetBlock(DIR / f"block-{i}.bin", ofs)
        table = pq.ParquetFile(block, metadata=meta).read_row_group(
            i,
            columns=["id", "license", "assets", "original_file:size", "pers:interior_orientation"],
            use_threads=False,
        )
        table = table.filter(pc.is_in(table["id"], value_set=wanted))
        for row in table.to_pylist():
            sid = row["id"]
            src = sources[sid]
            url = src["hd"]
            cam = row["pers:interior_orientation"]
            w, h = cam["sensor_array_dimensions"]
            if (
                row["license"] != "etalab-2.0"
                or row["assets"][0]["href"] != url
                or row["assets"][0]["title"] != "HD picture"
                or not re.fullmatch("[a-f0-9-]{36}", sid)
                or not url.startswith(HOST + "main-pictures/")
                or not url.endswith(".jpg")
                or cam["field_of_view"] != (95 if src.get("projection") == "pinhole" else 360)
            ):
                raise ValueError("Catalog mismatch " + sid)
            items[sid] = {"url": url, "size": row["original_file:size"], "w": w, "h": h}
    if set(items) != set(sources):
        raise ValueError("Incomplete original catalog")
    atomic(path, {"schedule": version, "items": items})
    return items


def extent(site, shop):
    # Percentages were measured on the published wall, including 1.5% side margins.
    lo, hi = shop["left"] * 0.0103 - 0.015, shop["right"] * 0.0103 - 0.015
    edge = np.subtract(site["right"], site["left"])
    origin = np.array(site["left"])
    return origin + edge * lo, origin + edge * hi, site["width"] * (hi - lo)


def sampling(p, site, shop, item):
    """Estimate native HD sign width and px/m, penalizing strongly oblique views."""
    src = p["source"]
    a, b, width = extent(site, shop)
    m = np.asarray(p["matrix"])
    rays = np.empty((2, 9, 3))
    rays[:, :, :2] = np.linspace(a, b, 9) - src["gps"]
    rays[:, :, 2] = np.array([2.6, 3.6])[:, None] - src["height"]
    gain = item["w"] / 2048
    if src.get("projection") == "pinhole":
        x, y = project_to_sensor(rays, m, src["focal"])
        if x.min() < 0 or x.max() > 2047 or y.min() < 0 or y.max() > 1079:
            return 0, 0
        x, y = x * gain, y * gain
    else:
        r, s, t = np.moveaxis(rays @ m.T, -1, 0)
        x = np.unwrap(np.arctan2(r, s), axis=1) * item["w"] / (2 * np.pi)
        y = np.arctan2(t, np.hypot(r, s)) * item["h"] / np.pi
    dx = np.hypot(np.diff(x, axis=1), np.diff(y, axis=1)).mean(0)
    dy = np.hypot(np.diff(x, axis=0), np.diff(y, axis=0))
    return float(dx.sum()), min(float(np.quantile(dx, 0.35)) * 8 / width, float(np.median(dy)))


def evidence(patch):
    """Compact alternating strokes in a horizontal band are likelier to be type than a cornice."""
    if patch.size == 0 or min(patch.shape) < 8:
        return 0.0
    smooth = cv2.GaussianBlur(patch, (3, 3), 0.65)
    dx = cv2.Sobel(smooth, cv2.CV_32F, 1, 0)
    dy = cv2.Sobel(smooth, cv2.CV_32F, 0, 1)
    strong = (abs(dx) > 45) & (abs(dx) > abs(dy) * 0.72)
    kernel = cv2.getStructuringElement(cv2.MORPH_RECT, (9, 1))
    pair = cv2.dilate((dx > 45).astype("uint8"), kernel) & cv2.dilate((dx < -45).astype("uint8"), kernel)
    # Reject uniform vertical slats and isolated long structural edges.
    edge = strong.astype("uint8")
    edge -= cv2.morphologyEx(edge, cv2.MORPH_OPEN, np.ones((21, 1), np.uint8))
    local = cv2.boxFilter((pair * edge).astype("f"), -1, (min(72, patch.shape[1]), 10))
    return round(float(np.quantile(local, 0.97) * 0.7 + np.max(local) * 0.3), 4)


def shortlist(p, site, shops, item):
    if item["size"] >= SINGLE or item["w"] * item["h"] > 100_000_000:
        return []
    blank = [
        (n, s) for n, s in enumerate(shops) if not s["sign"].strip() and 0 <= s["left"] < s["right"] <= 100
    ]
    if not blank:
        return []
    path = ACTIVE / "walls" / (p["key"] + ".jpg")
    frame = cv2.imread(str(path), cv2.IMREAD_GRAYSCALE)
    h, w = frame.shape
    selected = []
    for index, s in blank:
        _, _, width = extent(site, s)
        if not (1.1 <= width <= 28):
            continue
        x0, x1 = round(s["left"] * w / 100), round(s["right"] * w / 100)
        y0, y1 = round(h * (25 - 4.7) / 24.92), round(h * (25 - 2) / 24.92)
        edges = evidence(frame[y0:y1, x0:x1])
        span, ppm = sampling(p, site, s, item)
        if edges < 0.038 or ppm < 17 or span < 86:
            continue
        gain = item["w"] / 2048
        score = (0.1 + edges) * min(1.8, math.sqrt(ppm / 65)) * min(1.4, math.sqrt(span / 285))
        score *= math.sqrt(gain) * min(1.2, max(0.75, math.sqrt(175 / max(1, x1 - x0))))
        selected.append(
            {
                "key": p["key"] + "~" + str(index),
                "wall": p["key"],
                "index": index,
                "arr": p["arr"],
                "bounds": [s["left"], s["right"]],
                "width": width,
                "score": round(score, 5),
                "native_width": round(span),
                "px_per_m": round(ppm, 2),
                "gain": gain,
                "edge_density": edges,
            }
        )
    return selected


class Candidates:
    def __init__(self):
        self.items = catalog()
        self.sites = (
            {s["key"]: {k: s[k] for k in ("left", "right", "width")} for s in inventories(True)}
            if ACTIVE != DIR
            else {s["key"]: s for g in records(DIR / "schedule.jsonl") for s in g["sites"]}
        )
        self.photos = {}
        self.finished = set()
        self.choices = collections.defaultdict(list)
        self.streams = {}
        self.count = 0
        self.blanks = 0
        self.by_wall = {}

    def tail(self, path):
        if not path.exists():
            return
        if path not in self.streams:
            self.streams[path] = path.open()
        stream = self.streams[path]
        while True:
            start = stream.tell()
            line = stream.readline()
            if not line.endswith("\n"):
                stream.seek(start)
                return
            yield json.loads(line)

    def refresh(self):
        for p in self.tail(ACTIVE / "photos.jsonl"):
            if p["status"] == "ok":
                self.photos[p["key"]] = p
        for row in self.tail(ACTIVE / "signs/predictions.jsonl"):
            key = row["key"]
            if not row.get("line") or key in self.finished:
                continue
            p = self.photos[key]
            if p["sha256"] != row["sha256"] or p["source"]["licence"] != "etalab-2.0":
                raise ValueError("Changed wall " + key)
            sid = p["sid"]
            if ACTIVE.name.startswith("visible") and not PLAN_ONLY and sid not in self.items:
                continue
            item = self.items[sid]
            if p["source"]["hd"] != item["url"]:
                raise ValueError("Changed URL " + key)
            shops = json.loads(row["line"])["shops"]
            self.finished.add(key)
            self.blanks += sum(not s["sign"].strip() for s in shops)
            for hit in shortlist(p, self.sites[key], shops, item):
                hit["sign_job"] = row["job"]
                self.choices[sid].append(hit)
                self.by_wall[hit["key"]] = hit
                self.count += 1


def render(im, src, pose, site, hit):
    lo, hi = hit["bounds"]
    a, b, width = extent(site, {"left": lo, "right": hi})
    ppm = min(150.0, max(95.0, hit["px_per_m"] * 1.15), 1440 / width)
    height, cols = round(ppm * (HIGH - LOW)), round(ppm * width)
    rays = np.empty((height, cols, 3), "f")
    rays[:, :, :2] = np.linspace(a, b, cols) - src["gps"]
    rays[:, :, 2] = np.linspace(HIGH, LOW, height)[:, None] - src["height"]
    matrix = np.asarray(pose["matrix"])
    if src.get("projection") == "pinhole":
        x, y = project_to_sensor(rays, matrix, src["focal"])
        scale = im.shape[1] / 2048
        x, y = (x + 0.5) * scale - 0.5, (y + 0.5) * scale - 0.5
        valid = (x >= 0) & (x < im.shape[1]) & (y >= 0) & (y < im.shape[0])
        if valid.mean() < 0.985:
            return None
        patch = cv2.remap(
            im, x, y, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(220, 220, 220)
        )
    else:
        patch = project(im, matrix.astype("f"), rays)
    if patch.std() < 8:
        return None
    ok, data = cv2.imencode(".jpg", patch, [cv2.IMWRITE_JPEG_QUALITY, 97])
    if not ok:
        raise ValueError("JPEG encoder")
    sha = hashlib.sha256(data).hexdigest()
    path = CROPS / (hit["key"] + ".jpg")
    if path.exists():
        if digest(path) != sha:
            raise ValueError("Crop changed " + hit["key"])
    else:
        tmp = path.with_suffix(".part")
        tmp.write_bytes(data)
        tmp.replace(path)
    return hit | {
        "status": "ok",
        "sha256": sha,
        "path": str(path.relative_to(ACTIVE)),
        "source": src,
        "matrix": pose["matrix"],
        "sid": src["id"],
        "wall_sha256": pose["sha256"],
        "shape": [height, cols],
        "elevation": [LOW, HIGH],
    }


def download(item, limit):
    if CACHE_ONLY:
        raise RuntimeError("Cache-only projection cannot issue storage requests")
    # Reuse one connection per worker. All four share a single start gate,
    # including after an HTTP 429 or 503. The adapter never retries.
    if not hasattr(LOCAL, "session"):
        session = requests.Session()
        session.mount(
            "https://",
            requests.adapters.HTTPAdapter(pool_connections=1, pool_maxsize=1, max_retries=0, pool_block=True),
        )
        LOCAL.session = session
    limit.wait()
    deadline = min(time.time() + 60, END + 18)
    with LOCAL.session.get(
        item["url"],
        headers={"User-Agent": UA, "Accept": "image/jpeg", "Accept-Encoding": "identity"},
        timeout=(11, 20),
        stream=True,
        allow_redirects=False,
    ) as resp:
        if resp.status_code in (429, 503):
            limit.slowdown(resp)
        if resp.status_code in (401, 403):
            limit.halted = True
        resp.raise_for_status()
        n = int(resp.headers.get("Content-Length", 0))
        if resp.status_code != 200 or not 0 < n <= SINGLE:
            raise OSError("Missing or excessive Content-Length")
        data = bytearray()
        while len(data) < n:
            if time.time() >= deadline:
                raise TimeoutError("Original transfer exceeded its time budget")
            chunk = resp.raw.read1(min(256_000, n - len(data)), decode_content=False)
            if not chunk:
                break
            data.extend(chunk)
        if len(data) != n or data[:2] != b"\xff\xd8":
            raise OSError("Incomplete JPEG")
        return data


def process(c, sid, hits, limit, online):
    path = HD / (sid + ".jpg")
    item = c.items[sid]
    charge = SINGLE if online else 0
    records = []
    try:
        data = download(item, limit) if online else path.read_bytes()
        if online:
            charge = len(data)
        im = cv2.imdecode(np.frombuffer(data, np.uint8), cv2.IMREAD_COLOR | cv2.IMREAD_IGNORE_ORIENTATION)
        if im is None or im.shape[:2] != (item["h"], item["w"]):
            raise ValueError("Unexpected HD dimensions")
        if online:
            tmp = path.with_suffix(".part")
            tmp.write_bytes(data)
            tmp.replace(path)
        sha = hashlib.sha256(data).hexdigest()
        for hit in hits:
            p = c.photos[hit["wall"]]
            full = p["source"] | {
                "path": str(path.relative_to(DIR)),
                "sd": p["source"]["url"],
                "url": item["url"],
                "bytes": len(data),
                "sha256": sha,
                "shape": list(im.shape[:2]),
            }
            out = render(im, full, p, c.sites[hit["wall"]], hit)
            if out:
                records.append(out)
        return charge, records, None
    except (ValueError, OSError, cv2.error, requests.RequestException, HTTPError) as exc:
        return charge, records, str(exc)[:240]


def signs_ready():
    lock = ACTIVE / "signs/run.lock"
    if not (ACTIVE / "signs/photos-finished").exists() or not lock.exists():
        return False
    with lock.open("r") as fp:
        try:
            fcntl.flock(fp, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except BlockingIOError:
            return False
    return True


def ranked(c, processed, requested):
    # Queue the best available observations in each district. One camera can
    # cover multiple wall keys even when the associated sign batches differ.
    choices = collections.defaultdict(list)
    cached = []
    for sid, group in c.choices.items():
        hits = [hit for hit in group if hit["key"] not in processed]
        if not hits:
            continue
        if (HD / (sid + ".jpg")).exists():
            cached.append((sid, hits))
            continue
        if sid in requested:
            continue
        best = max(hits, key=lambda h: h["score"])
        cost = c.items[sid]["size"] / 1e6
        benefit = best["score"] + 0.28 * (sum(h["score"] for h in hits) - best["score"])
        merit = benefit / max(0.9, cost) ** 0.38
        choices[best["arr"]].append((merit, sid, hits))
    for group in choices.values():
        group.sort()
    return cached, choices


def journal(fp, obj):
    fp.write(compact(obj) + "\n")
    fp.flush()


def collect(c, extension=None):
    HD.mkdir(exist_ok=True)
    CROPS.mkdir(exist_ok=True)
    charged = {}
    district = collections.Counter()
    processed = set()
    accepted = collections.Counter()
    errors = 0
    closed = set()
    for row in records(REQUESTS):
        sid = row["sid"]
        if row["event"] == "reserve":
            if sid in charged:
                raise ValueError("Duplicate request " + sid)
            charged[sid] = SINGLE
            district[row["arr"]] += 1
        else:
            processed.update(row["keys"])
            errors += bool(row["error"])
            if row["online"]:
                closed.add(sid)
                charged[sid] = row["charge"]
    # Acquiring the process lease means no earlier transfer can still be publishing.
    # Charge the full allowance and never repeat a request if a process was interrupted.
    with REQUESTS.open("a") as log:
        for sid in sorted(set(charged) - closed):
            journal(
                log,
                {
                    "sid": sid,
                    "event": "finish",
                    "online": True,
                    "charge": SINGLE,
                    "keys": [],
                    "error": "Interrupted before completion",
                    "accepted": 0,
                },
            )
            errors += 1
    for row in records(LOG):
        processed.add(row["key"])
        accepted[row["arr"]] += 1
    rpm = 90
    limit = extension or SharedLimit(rpm, END)
    pending = {}
    recent = collections.deque(maxlen=16)
    next_refresh = 0
    reason = None
    last = 0

    with cf.ThreadPoolExecutor(max_workers=4) as pool, REQUESTS.open("a") as req, LOG.open("a") as dst:
        while True:
            now = time.time()
            for future in list(pending):
                if not future.done():
                    continue
                sid, hits, online = pending.pop(future)
                charge, rows, error = future.result()
                for row in rows:
                    journal(dst, row)
                    accepted[row["arr"]] += 1
                if online:
                    charged[sid] = charge
                    recent.append(bool(error))
                if error:
                    print("failed", sid, error, flush=True)
                    errors += 1
                journal(
                    req,
                    {
                        "sid": sid,
                        "event": "finish",
                        "online": online,
                        "charge": charge,
                        "keys": [hit["key"] for hit in hits],
                        "error": error,
                        "accepted": len(rows),
                    },
                )
            if STOP.exists() or limit.halted or sum(recent) >= 8:
                reason = "stopped"
            elif now >= END:
                reason = "deadline"
            elif shutil.disk_usage(DIR).free < MIN_FREE + 4 * SINGLE:
                reason = "storage_floor"
            if not reason and now >= next_refresh:
                snapshot = CACHE_ONLY and getattr(extension, "snapshot", False)
                ready = snapshot or signs_ready()
                c.refresh()
                excluded = extension.reserved() if extension else set()
                cached, choices = ranked(c, processed, charged.keys() | excluded)
                remaining = [sid for g in choices.values() for _, sid, _ in g]
                plan = {
                    "remaining_requests": len(remaining),
                    "estimated_bytes": sum(c.items[s]["size"] for s in remaining),
                    "eligible_remaining": sum(len(h) for g in choices.values() for _, _, h in g),
                    "cached": len(cached),
                }
                atomic(ACTIVE / "letters-plan.json", plan)
                print("plan", plan, flush=True)
                next_refresh = float("inf") if snapshot or (ready and not extension) else now + 40
            while not reason and len(pending) < 4:
                if cached:
                    sid, hits = cached.pop()
                    online = False
                elif not any(choices.values()):
                    if ready and not pending and (not extension or extension.complete(c, processed, charged)):
                        reason = "exhausted"
                    break
                else:
                    if extension and not extension.may_submit():
                        break
                    area = min((a for a, g in choices.items() if g), key=lambda a: (district[a], a))
                    _, sid, hits = choices[area].pop()
                    online = True
                    if sid in charged:
                        raise ValueError("Camera already reserved")
                    if extension and not extension.claim(sid):
                        continue
                    charged[sid] = SINGLE
                    district[area] += 1
                    journal(req, {"event": "reserve", "sid": sid, "arr": area, "time": now, "bytes": SINGLE})
                processed.update(h["key"] for h in hits)
                pending[pool.submit(process, c, sid, hits, limit, online)] = (sid, hits, online)
            if now - last > 25 or (reason and not pending):
                if not extension and RATE.is_file():
                    target = RATE.read_text().strip()
                    if target.isdecimal() and 1 <= int(target) <= 90:
                        with limit.lock:
                            if limit.delay == 60 / rpm:
                                rpm = int(target)
                                limit.delay = 60 / rpm
                status = {
                    "updated": datetime.datetime.now(datetime.UTC).isoformat(timespec="seconds"),
                    "sign_rows": len(c.finished),
                    "blank_shops": c.blanks,
                    "eligible": c.count,
                    "requests": len(charged),
                    "charged_including_reserved": sum(charged.values()),
                    "min_free": MIN_FREE,
                    "rpm": extension.rate() if extension else 60 / limit.delay,
                    "ready": sum(accepted.values()),
                    "districts": accepted,
                    "active": len(pending),
                    "errors": errors,
                    "stop": reason,
                    "processed": len(processed),
                }
                atomic(ACTIVE / "letters-status.json", status)
                print(
                    status["updated"],
                    "requests",
                    len(charged),
                    "reserved",
                    sum(charged.values()),
                    "ready",
                    sum(accepted.values()),
                    "errors",
                    errors,
                    "stop",
                    reason,
                    flush=True,
                )
                last = now
            if reason and not pending:
                break
            time.sleep(0.15 if pending or (extension and any(choices.values())) else 2.0)
    if reason in ("exhausted", "deadline"):
        atomic(DONE, status)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--plan", action="store_true")
    mode.add_argument("--collect", action="store_true")
    args = parser.parse_args()
    cv2.setNumThreads(1)
    lease = (DIR / "letters.lock").open("a")
    fcntl.flock(lease, fcntl.LOCK_EX | fcntl.LOCK_NB)
    c = Candidates()
    if args.plan:
        c.refresh()
        print("signed", len(c.finished), "blank", c.blanks, "eligible", c.count, "cameras", len(c.choices))
    else:
        if DONE.exists():
            raise SystemExit("Already finished")
        collect(c)
