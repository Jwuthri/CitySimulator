"""Offline reconstruction of survey inputs from source camera poses and inventory edges.

Run in the same OpenCV environment as paris_photos.py. Every published JPEG
must be reproducible byte for byte. This validates pose/crop correspondence,
not geolocation accuracy or the interpretation of a particular photograph.
"""

import argparse
import collections
import datetime
import hashlib
import json
import time

import cv2
import numpy as np
from paris_photo_index import DIR
from paris_photo_match import inventories
from paris_photo_report import atomic
from paris_photos import fetch
from project import project


def reproduce(photo, site, im):
    src = photo["source"]
    height, width = photo["shape"]
    if photo["width"] != site["width"] or photo["arr"] != site["arr"]:
        raise ValueError("Inventory drift " + site["key"])
    left = np.asarray(site["left"])
    right = np.asarray(site["right"])
    # 25 m elevation, 1.5% padding on either side, from cornice to grade.
    edge = left + np.linspace(-0.015, 1.015, width)[:, None] * (right - left) - np.asarray(src["gps"])
    ray = np.empty((height, width, 3), np.float32)
    ray[:, :, :2] = edge
    ray[:, :, 2] = np.linspace(25, 0.08, height)[:, None] - src["height"]
    mat = np.asarray(photo["matrix"])
    if src.get("projection") == "pinhole":
        # A rectilinear pose uses right, up and forward rows with top-left
        # principal pixel coordinates. The rotation is a different convention
        # from the panoramic transform, which uses right, forward and up.
        x, y, z = np.moveaxis(ray @ mat.T, -1, 0)
        if z.min() <= 0:
            raise ValueError("Behind camera " + site["key"])
        focal = src["focal"] / z
        cx, cy = (np.asarray(im.shape[:2][::-1]) - 1) * 0.5
        patch = cv2.remap(
            im,
            (cx + x * focal).astype("f"),
            (cy - y * focal).astype("f"),
            cv2.INTER_LINEAR,
            borderMode=cv2.BORDER_CONSTANT,
            borderValue=(231, 231, 231),
        )
    else:
        patch = project(im, mat.astype("f"), ray)
    ok, jpeg = cv2.imencode(".jpg", patch, [cv2.IMWRITE_JPEG_QUALITY, 94])
    if not ok or hashlib.sha256(jpeg).hexdigest() != photo["sha256"]:
        raise ValueError("Cannot reproduce " + site["key"])


def run(watch):
    cv2.setNumThreads(1)
    sites = {r["key"]: r for r in inventories(True)}
    recovered = collections.Counter()
    districts = collections.Counter()
    planned = json.loads((DIR / "schedule.summary.json").read_text())["planned"]
    seen = set()
    path = DIR / "photos.jsonl"
    with path.open() as f:
        while True:
            current = None
            while True:
                start = f.tell()
                raw = f.readline()
                if not raw.endswith("\n"):
                    f.seek(start)
                    break

                photo = json.loads(raw)
                k = photo["key"]
                if k in seen:
                    raise ValueError("Duplicate " + k)
                seen.add(k)
                if photo["status"] != "ok":
                    continue
                src = photo["source"]
                if current != src["id"]:
                    im = fetch(src.copy(), None)
                    current = src["id"]
                reproduce(photo, sites[k], im)
                recovered[src.get("projection", "sphere")] += 1
                districts[photo["arr"]] += 1
            status = {
                "updated": datetime.datetime.now(datetime.UTC).isoformat(timespec="seconds"),
                "reviewed": len(seen),
                "crops": sum(recovered.values()),
                "by_lens": recovered,
                "districts": districts,
            }
            atomic(DIR / "photo-replay.json", status)
            print(
                status["updated"],
                "reviewed",
                len(seen),
                "crops",
                sum(recovered.values()),
                dict(recovered),
                flush=True,
            )
            if not watch or len(seen) == planned or (DIR / "stop-replay").exists():
                break
            time.sleep(max(30, watch))


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--watch", type=int, default=0)
    run(p.parse_args().watch)
