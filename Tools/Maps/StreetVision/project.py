"""Fit Manhattan directions from straight lines in each spherical panorama.
Emit the local VLM input, comparison views and camera poses, without point annotations.
"""

import json
import math

import cv2
import numpy as np
from draw import C, D, digest, save
from scipy.optimize import least_squares
from scipy.spatial.transform import Rotation

cv2.setNumThreads(2)


def normal(x):
    return x / np.maximum(np.linalg.norm(x, axis=-1, keepdims=True), 1e-8)


def basis(forward):
    f = normal(forward)
    right = normal(np.cross(f, [0.0, 0.0, 1.0]))
    return np.array([right, np.cross(right, f), f])


def project(image, rot, rays):
    a, b, c = np.moveaxis(rays @ rot.T, -1, 0)
    h, w = image.shape[:2]
    x = ((np.arctan2(a, b) / (2 * np.pi) + 0.5) * w - 0.5).astype("f")
    y = ((0.5 - np.arctan2(c, np.hypot(a, b)) / np.pi) * h - 0.5).astype("f")
    return cv2.remap(image, x, y, cv2.INTER_LINEAR, borderMode=cv2.BORDER_WRAP)


def pinhole(w, h, fov):
    k = h / 2 / math.tan(math.radians(fov / 2))
    x, y = np.meshgrid((np.arange(w) + 0.5 - w / 2) / k, (h / 2 - np.arange(h) - 0.5) / k)
    return np.dstack([x, y, np.ones_like(x)])


def camera(im, s, u, v):
    r0 = Rotation.from_rotvec([0, 0, math.radians(s["az"])]).as_matrix()
    detector = cv2.createLineSegmentDetector(cv2.LSD_REFINE_STD)
    rays = pinhole(800, 640, 73)
    planes = []
    weights = []
    for side in [-1, 1]:
        for altitude in [0, 47]:
            patch = rays @ basis(np.r_[side * v, np.tan(np.deg2rad(altitude))])
            gray = cv2.cvtColor(project(im, r0, patch), cv2.COLOR_BGR2GRAY)
            lines = detector.detect(gray)[0]
            if lines is None:
                continue
            lines = lines.reshape(-1, 2, 2)
            for line in lines:
                length = np.linalg.norm(line[1] - line[0])
                if length < 37:
                    continue
                (x, y), (a, b) = np.clip(np.rint(line).astype(int), [0, 0], [799, 639])
                planes.append(np.cross(patch[y, x], patch[b, a]))
                weights.append(min(length / 85, 3))
    if len(planes) < 20:
        raise ValueError("Not enough structural lines")
    ns = normal(np.array(planes))
    axes = np.array([np.r_[u, 0], np.r_[v, 0], [0, 0, 1]])

    # The normal to the ray plane of each window jamb or cornice is
    # orthogonal to the corresponding world axis. Trim trees and oblique lines.
    def errs(p):
        return ns @ Rotation.from_rotvec(np.deg2rad(p)).as_matrix() @ axes.T

    q = np.zeros(3)
    for cutoff in [0.19, 0.10, 0.055, 0.035]:
        e = abs(errs(q))
        j = np.argmin(e, axis=1)
        mask = e.min(1) < cutoff

        def residual(p, j=j, mask=mask):
            return np.r_[
                errs(p)[np.arange(len(j)), j][mask] * np.sqrt(np.array(weights)[mask]),
                np.array(p) * 0.002,
            ]

        q = least_squares(residual, q, bounds=(-13, 13), loss="soft_l1", f_scale=0.012).x
    e = abs(errs(q)).min(1)
    return r0 @ Rotation.from_rotvec(np.deg2rad(q)).as_matrix(), {
        "angles": q,
        "lines": len(planes),
        "inliers": int((e < 0.035).sum()),
        "median": float(np.degrees(np.arcsin(np.median(e)))),
    }


def run():
    d = json.loads((D / "draw.json").read_text())
    faces = json.loads((D / "sites.json").read_text())
    hashes = json.loads((D / "sources.json").read_text())
    u, v = np.array(d["u"]), np.array(d["v"])
    poses = []
    scores = {}
    for f in faces:
        src = f["source"]
        k = f["key"]
        path = C / (src["id"] + ".jpg")
        if digest(path) != hashes[src["id"]]:
            raise ValueError("Changed source")
        im = cv2.imread(str(path), cv2.IMREAD_COLOR | cv2.IMREAD_IGNORE_ORIENTATION)
        if im is None or im.shape[1] != 2 * im.shape[0]:
            raise ValueError("Expected equirectangular panorama")
        rotation, stats = camera(im, src, u, v)
        eye = np.r_[src["gps"], 2.5]
        l, r = map(np.array, (f["left"], f["right"]))
        w = f["width"]
        mid = (l + r) / 2
        # Project a vertical section into the wall plane at constant metric scale.
        # Report ellipsoid-free map distances in metres, heights relative to street.
        width = int(np.clip(round(w * 39), 280, 1080))
        x = np.linspace(-0.015, 1.015, width)
        h = 25.0
        xyz = np.empty((round(width * h / (1.03 * w)), width, 3))
        xyz[:, :, :2] = l + x[:, None] * (r - l)
        xyz[:, :, 2] = np.linspace(h, 0.08, len(xyz))[:, None]
        strip = project(im, rotation, xyz - eye)
        cv2.imwrite(str(C / (k + "-wall.jpg")), strip, [cv2.IMWRITE_JPEG_QUALITY, 95])
        # One upward view and one oblique street view per frontage.
        dist = np.linalg.norm(mid - eye[:2])
        high = np.degrees(np.arctan2(18 - eye[2], dist))
        low = np.degrees(np.arctan2(-eye[2], dist))
        for style in ["front", "street"]:
            if style == "front":
                pitch = (high + low) / 2
                fov = float(np.clip(high - low + 6, 86, 118))
                aim = np.r_[mid, eye[2] + dist * math.tan(math.radians(pitch))]
            else:
                along = -1 if f["cx"] > 0 else 1
                aim = np.r_[mid + u * along * dist * 1.28, eye[2] + dist * 0.58]
                fov = 75.0
            tag = k + "-" + style
            rays = pinhole(1440, 960, fov) @ basis(aim - eye)
            frame = project(im, rotation, rays)
            cv2.imwrite(str(D / f"photo-{tag}.jpg"), frame, [cv2.IMWRITE_JPEG_QUALITY, 96])
            poses.append(
                {"key": tag, "site": k, "eye": eye, "aim": aim, "fov": fov, "panorama": src["id"]}
            )
        scores[k] = dict(**stats, matrix=rotation)
        print(
            k,
            stats["lines"],
            stats["inliers"],
            np.round(stats["angles"], 1),
            round(stats["median"], 2),
            flush=True,
        )
        del im
    save(D / "poses.json", poses)
    save(D / "calibration.json", scores)


if __name__ == "__main__":
    run()
