"""Independent projection, validation and calibration for non-spherical city photos."""

import cv2
import numpy as np
from paris_photo_planar import FOCAL, PITCH, expected_height
from project import normal
from scipy.optimize import least_squares
from scipy.spatial.transform import Rotation


def basis(az, pitch=PITCH):
    theta, phi = np.deg2rad([az, pitch])
    up = np.array([0.0, 0.0, 1.0])
    ahead = np.array([np.sin(theta), np.cos(theta), 0.0])
    right = np.cross(ahead, up)
    forward = ahead * np.cos(phi) + up * np.sin(phi)
    return np.stack([right, np.cross(right, forward), forward])


def patch(src, site, height):
    left, right = np.asarray(site["left"]), np.asarray(site["right"])
    width = int(np.clip(round(site["width"] * 25), 160, 920))
    xs = np.linspace(-0.015, 1.015, width)
    rays = np.empty((round(width * height / (1.03 * site["width"])), width, 3), dtype=np.float32)
    rays[:, :, :2] = left + xs[:, None] * (right - left) - np.asarray(src["gps"])
    rays[:, :, 2] = np.linspace(height, 0.08, len(rays))[:, None] - src["height"]
    return rays


def project_to_sensor(rays, mat, focal):
    x, y, z = np.moveaxis(rays @ mat.T, -1, 0)
    inv = focal / np.maximum(0.01, z)
    return (1023.5 + x * inv).astype("f"), (539.5 - y * inv).astype("f")


def view(im, src, site, mat, focal):
    rays = patch(src, site, 25.0)
    x, y = project_to_sensor(rays, mat, focal)
    mask = (x >= 0) & (x <= 2047) & (y >= 0) & (y <= 1079)
    return cv2.remap(
        im, x, y, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(231, 231, 231)
    ), mask


def camera(im, src, site):
    # Refine the rear-facing imajbox metadata using three orthogonal
    # vanishing directions (the local elevation, normal and vertical).
    initial = basis(src["az"])
    line_detector = cv2.createLineSegmentDetector(cv2.LSD_REFINE_STD)
    gray = cv2.cvtColor(im, cv2.COLOR_BGR2GRAY)
    lines = line_detector.detect(gray)[0]
    if lines is None:
        raise ValueError("No perspective line observations")
    lines = lines.reshape(-1, 2, 2).astype(np.float64)
    lengths = np.linalg.norm(lines[:, 1] - lines[:, 0], axis=1)
    use = lengths >= 34
    if use.sum() < 24:
        raise ValueError("Insufficient perspective line observations")
    pixels = (lines[use] - [1023.5, 539.5]) * [1, -1]
    local = patch(src, site, 25)[::20, ::30]
    xx, yy = project_to_sensor(local, initial, FOCAL)
    mid = (lines[use, 0] + lines[use, 1]) * 0.5
    proximity = (mid[:, 0] > xx.min() - 80) & (mid[:, 0] < xx.max() + 80) & (mid[:, 1] < yy.max() + 60)
    weights = np.sqrt(np.minimum(3, lengths[use] / 70) * np.where(proximity, 2.0, 1.0))
    horizontal = np.subtract(site["right"], site["left"]) / site["width"]
    world = np.array([np.r_[horizontal, 0], np.r_[site["normal"], 0], [0, 0, 1]])
    ray = np.empty((*pixels.shape[:2], 3))
    ray[:, :, :2] = pixels

    def matrix(p):
        return Rotation.from_rotvec(np.radians(p[:3])).as_matrix() @ initial

    def errors(p):
        ray[:, :, 2] = FOCAL * (1.0 + p[3] * 0.01)
        normals = normal(np.cross(ray[:, 0], ray[:, 1]))
        return normals @ matrix(p) @ world.T

    q = np.zeros(4)
    for cutoff in [0.16, 0.078, 0.045, 0.025]:
        e = abs(errors(q))
        keep = np.flatnonzero(e.min(1) < cutoff)
        axis = np.argmin(e, axis=1)[keep]

        def loss(p, keep=keep, axis=axis):
            data = errors(p)[keep, axis] * weights[keep]
            return np.r_[data, p * [0.002, 0.004, 0.004, 0.004]]

        limits = np.array([10, 8, 6, 11])
        q = least_squares(loss, q, loss="soft_l1", f_scale=0.01, bounds=(-limits, limits), max_nfev=22).x
    err = abs(errors(q)).min(1)
    return (
        matrix(q),
        FOCAL * (1.0 + q[3] * 0.01),
        {
            "angles": q[:3].tolist(),
            "lines": len(err),
            "inliers": int((err < 0.035).sum()),
            "median": float(np.degrees(np.arcsin(np.median(err)))),
        },
    )


def visibility(im, mask, site):
    # No extrapolation. Locations above a measured roof can be off the sensor.
    # The wall including upper openings and the ground level must remain on it.
    nrows = int(len(mask) * expected_height(site) / 25.0)
    wall = mask[-nrows:]
    coverage = float(wall.mean())
    bottom = float(mask[-len(mask) // 8 :].mean())
    upper = float(wall[: max(1, nrows // 5)].mean())
    gray = cv2.cvtColor(im, cv2.COLOR_BGR2GRAY)
    hsv = cv2.cvtColor(im, cv2.COLOR_BGR2HSV)
    green = (hsv[:, :, 0] > 20) & (hsv[:, :, 0] < 89) & (hsv[:, :, 1] > 55)
    vegetation = float(green[-nrows:][wall].mean()) if wall.any() else 1.0
    # Reject walls without usable structural detail or dominated by foliage.
    lines = cv2.createLineSegmentDetector(cv2.LSD_REFINE_STD).detect(gray[-nrows:])[0]
    vertical = 0
    if lines is not None:
        lengths = lines.reshape(-1, 4)
        dx = np.abs(lengths[:, 0] - lengths[:, 2])
        dy = np.abs(lengths[:, 1] - lengths[:, 3])
        vertical = int(np.sum((dy > 20) & (dx < 0.18 * dy)))
    return {
        "coverage": coverage,
        "bottom": bottom,
        "upper": upper,
        "vegetation": vegetation,
        "vertical": vertical,
        "wall_std": float(gray[-nrows:].std()),
    }


def rectify(im, src, site):
    mat, focal, stats = camera(im, src, site)
    strip, mask = view(im, src, site, mat, focal)
    stats.update(visibility(strip, mask, site))
    if stats["coverage"] < 0.93 or stats["bottom"] < 0.96 or stats["upper"] < 0.77:
        reason = "partial"
    elif (
        stats["inliers"] < 35
        or stats["median"] > 3.7
        or stats["vertical"] < 5
        or stats["wall_std"] < 15
        or stats["vegetation"] > 0.23
    ):
        reason = "unclear"
    else:
        reason = None
    # Pinhole orientation is local to this wall, because nearby streets can have
    # different axes. x is right, y is up, z is forward in camera coordinates.
    return strip, mat, stats, focal, reason
