"""Calibrate equirectangular street cameras and measure mapped facade planes."""

import argparse
import json
import math
import struct
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter1d, map_coordinates
from scipy.optimize import least_squares
from scipy.spatial.transform import Rotation

ROOT = Path(__file__).resolve().parents[3]
ORIGIN = np.array([4335, 5030])
# Points in the Paris player, east/north. Ordered clockwise, starting at
# Rue de Castiglione. Marked cornice tips and pavement contacts (negative ids).
CORNERS = np.array(
    [
        [-60.2, -76.8],
        [-43, -50],
        [-72.88, -30],
        [-77.21, -9.57],
        [-17.10, 81.58],
        [3.33, 85.51],
        [33.59, 65.87],
        [52.44, 52.51],
        [85.45, 16.76],
        [26.91, -79.11],
        [6.48, -83.03],
        [-23.38, -63],
        [44.6, 82.8],
        [54, 97.3],
    ]
)
# Cornice and street contacts on the 2880 px preview. Y measured from row 405.
CONTROLS = {
    364: {
        2: (471, -23),
        3: (570, 207),
        4: (669, 252),
        5: (1100, 357),
        6: (1163, 360),
        7: (1279, 353),
        8: (1360, 346),
        -2: (365, 350),
        -3: (535, 362),
        -7: (1282, 410),
    },
    320: {
        2: (211, 41),
        3: (420, 163),
        4: (540, 202),
        5: (1031, 345),
        6: (1104, 356),
        8: (1331, 356),
        -2: (174, 261),
        -3: (405, 294),
        -4: (511, 310),
        -8: (1334, 423),
    },
    347: {
        2: (256, 81),
        3: (461, 166),
        4: (577, 202),
        5: (1090, 332),
        6: (1176, 347),
        7: (1314, 344),
        8: (1424, 345),
        -2: (227, 257),
        -3: (445, 279),
        -4: (556, 297),
        -8: (1428, 417),
    },
    628: {
        4: (382, 153),
        5: (912, 280),
        6: (1034, 294),
        7: (1258, 269),
        8: (1494, 253),
        -7: (1238, 454),
        -8: (1511, 450),
    },
    593: {
        4: (327, 177),
        5: (846, 268),
        6: (970, 274),
        7: (1211, 215),
        8: (1518, 182),
        -7: (1198, 448),
        -8: (1542, 441),
    },
}


def camera(i, meta):
    lon, lat = meta["geometry"]["coordinates"][:2]
    radius = 6378137 * math.cos(math.radians(48.859))
    xy = (
        4088
        - ORIGIN
        + radius
        * np.array(
            [
                math.radians(lon - 2.326),
                np.arcsinh(np.tan(np.radians(lat))) - np.arcsinh(np.tan(np.radians(48.859))),
            ]
        )
    )
    controls = CONTROLS[i]
    keys = np.array(list(controls))
    x, y = np.array(list(controls.values())).T
    az, el = (x - 1440) * np.pi / 1440, (315 - y) * np.pi / 1440
    rays = np.stack([np.sin(az) * np.cos(el), np.cos(az) * np.cos(el), np.sin(el)], axis=1)

    def error(p):
        loc = np.array([*p[:2], p[2]])
        world = np.column_stack((CORNERS[abs(keys) - 1], np.where(keys > 0, p[3], 0.1))) - loc
        unit = world / np.linalg.norm(world, axis=1)[:, None]
        delta = Rotation.from_rotvec(p[4:]).apply(unit) - rays
        return np.r_[
            delta.flatten() * 1000 / (2 * np.pi),
            (p[:2] - xy) / 4,
            (p[2] - 1.9) / 0.19,
            (p[3] - 18) / 0.8,
        ]

    fit = least_squares(
        error,
        [*xy, 1.9, 16.6, 0, 0, np.radians(meta["properties"]["view:azimuth"])],
        loss="soft_l1",
        f_scale=1.8,
    )
    p = fit.x
    res = np.linalg.norm(error(p)[:-4].reshape(-1, 3), axis=1)
    print(i, p[:4].round(2), dict(zip(controls, res.round(1).tolist())))
    return p[:3], Rotation.from_rotvec(p[4:]).as_matrix(), p[3], res


def project(rays, matrix, image):
    x, z, y = np.moveaxis(rays @ matrix.T, -1, 0)
    u = (np.arctan2(x, z) / (2 * np.pi) + 0.5) * image.shape[1] - 0.5
    v = (0.5 - np.arctan2(y, np.hypot(x, z)) / np.pi) * image.shape[0] - 0.5
    return np.stack(
        [
            map_coordinates(channel, [v, u], order=1, mode="grid-wrap")
            for channel in image.transpose(2, 0, 1)
        ],
        axis=-1,
    )


# Left and right control ids for each street plane, cameras in viewing order.
PLANES = {
    "Castiglione": (1, 2, [364, 320, 347]),
    "South": (2, 3, [347, 320]),
    "Southwest": (3, 4, [347, 320, 364]),
    "West": (4, 5, [347, 320, 593, 628, 364]),
    "Northwest": (5, 6, [593, 628]),
    "North": (6, 7, [593, 628]),
    "Paix": (7, 13, [593, 628]),
    "Paix return": (13, 14, [593, 628]),
}
PPM = 20


def measure(label, cams):
    from scipy.signal import find_peaks, peak_widths

    first, last, indices = PLANES[label]
    start, end = CORNERS[[first - 1, last - 1]]
    length = np.linalg.norm(end - start)
    t = np.arange(round(length * PPM)) / PPM
    y = np.arange(0, 22, 1 / PPM)
    points = np.empty((len(y), len(t), 3))
    points[:, :, :2] = start + (end - start) * t[:, None] / length
    points[:, :, 2] = y[:, None]
    scans = []
    for idx in indices:
        eye, rot, _h, _res, im = cams[idx]
        photo = project(points - eye, rot, im)
        luma = photo @ [0.23, 0.67, 0.10]

        # Local illumination correction removes the sun/shade boundary.
        def smooth(a, sig):
            return gaussian_filter1d(a, sig * PPM, axis=-1)

        diff = smooth(luma, 0.77) - smooth(luma, 0.18)
        profile = np.mean(np.clip(diff[(y > 7.8) & (y < 15.3)], -30, 43), axis=0)
        profile = profile / (smooth(abs(profile), 2.5) + 1)
        peaks, _ = find_peaks(profile, distance=int(2.7 * PPM), prominence=0.86)
        widths = peak_widths(profile, peaks, rel_height=0.5)[0] / PPM
        scans.append((profile, photo, peaks, widths))
    return scans


# Bind to outer-ring index pairs, left to right from the street. The
# classical pediments and street-level uses are semantic survey annotations.
PARCELS = {
    "Castiglione": [(677544298, 0, 3, "P", ""), (1035538631, 5, 3, "P", "")],
    "South": [(1035538631, 3, 2, "P", "")],
    "Southwest": [(760381083, 22, 19, "F", "")],
    "West": [
        (489820110, 1, 0, "P", ""),
        (88198367, 6, 5, "P", ""),
        (88198367, 4, 1, "F", ""),
        (579694430, 1, 0, "P", "RITZ"),
        (375565094, 25, 24, "P", ""),
        (170191630, 4, 3, "P", ""),
    ],
    "Northwest": [(170191630, 3, 1, "P", ""), (895008205, 5, 4, "F", "")],
    "North": [(644641531, 2, 1, "P", ""), (1063787649, 3, 1, "P", "BVLGARI")],
    "Paix": [(1063787649, 1, 0, "P", "")],
    "Paix return": [(195340558, 2, 1, "P", "")],
}


def corners():
    needed = {seed for run in PARCELS.values() for seed, *_ in run}
    result = {}
    with (ROOT / "Assets/StreamingAssets/Regions/5.city").open("rb") as f:

        def read(fmt):
            return struct.unpack("<" + fmt, f.read(struct.calcsize("<" + fmt)))

        f.seek(36 + 2048**2 + 512**2 * 17)
        for _ in range(read("i")[0]):
            f.seek(read("iB")[1], 1)
        for _ in range(read("i")[0]):
            typ, _tile, seed, _, _, _, n, r, k = read("Bii3fHHi")
            if typ == 1 and seed in needed:
                points = np.frombuffer(f.read(8 * n), "<f4").reshape(-1, 2) - ORIGIN
                if np.linalg.norm(points, axis=1).min() < 160:
                    result[seed] = points
            else:
                f.seek(8 * n, 1)
            f.seek(2 * (r + k), 1)
    if set(result) != needed:
        raise ValueError("Paris parcel geometry changed, review survey bindings")
    return result


def combine(label, scans):
    from collections import Counter

    a, b, indices = PLANES[label]
    length = np.linalg.norm(CORNERS[b - 1] - CORNERS[a - 1])
    votes = [len(s[2]) for s in scans]
    counts = Counter(votes)
    count = max(counts, key=lambda n: (counts[n], -abs(n - length / 4)))
    if not count or not 3.1 < length / count < 4.8:
        raise ValueError(f"Review {label} spacing: {votes}")
    pitch = length / count
    good = [s for s in scans if len(s[2]) == count]
    centres = np.median([s[2] / PPM for s in good], axis=0)
    # Bound drift from street furniture, lens seams and map quantisation.
    grid = (np.arange(count) + 0.5) * pitch
    centres = grid + np.clip(centres - grid, -0.6, 0.6) * 0.68
    widths = np.median([s[3] for s in good], axis=0)
    widths = np.clip(0.65 * widths + 0.35 * np.median(widths), 1.22, 1.94)
    bays = []
    for j in range(count):
        blue = []
        white = []
        for _, im, peaks, _ in good:
            x = int(peaks[j])
            strip = im[:, max(0, x - 11) : x + 12].astype(float)
            r, g, b = strip[20:68].transpose(2, 0, 1)
            blue.append(float(np.mean((b - r > 32) & (b > 75) & (g - r > 15))))
            cloth = strip[72:101]
            white.append(float(np.mean((cloth.min(axis=2) > 183) & (np.ptp(cloth, axis=2) < 36))))
        kind = "B" if np.median(blue) > 0.24 else "W" if np.median(white) > 0.58 else "-"
        bays.append(
            {"x": round(float(centres[j]), 3), "width": round(float(widths[j]), 3), "signal": kind}
        )
    print(label, votes, count, "".join(b["signal"] for b in bays))
    return {
        "length": float(length),
        "votes": votes,
        "bays": bays,
        "raw_centres": {
            str(i): (scan[2] / PPM).tolist() for i, scan in zip(indices, scans, strict=True)
        },
    }


def emit(survey, height):
    lots = corners()
    sites = {}
    lines = []
    for label, run in PARCELS.items():
        plane = survey[label]
        length = plane["length"]
        bays = plane["bays"]
        segments = np.array([np.linalg.norm(lots[s][a] - lots[s][b]) for s, a, b, *_ in run])
        # The last few metres of the Castiglione return are modern infill.
        if label == "Castiglione":
            segments[0] -= sum(segments) - length
        bounds = np.r_[0, np.cumsum(segments)] * length / segments.sum()
        for j, (seed, a, b, style, name) in enumerate(run):
            left, right = bounds[j : j + 2]
            chosen = [(k, bay) for k, bay in enumerate(bays) if left <= bay["x"] < right]
            if not chosen:
                raise ValueError(f"Empty parcel {seed}")
            measure = []
            for i, (k, bay) in enumerate(chosen):
                pos = (bay["x"] - left) / (right - left)
                # Preserve even clearance at parcel seams and a little
                # variation in the spacing of the observed openings.
                n = len(chosen)
                x = (i + 0.5 + np.clip(pos * n - i - 0.5, -0.135, 0.135)) / n
                kind = bay["signal"]
                if kind == "W" and label in ["South", "Southwest", "Castiglione"]:
                    kind = "-"
                # Survey corrections for blue reflections and shuttered windows.
                if label == "Southwest":
                    kind = "-" if k in [1, 2, 3] else "G"
                if label == "Northwest":
                    kind = "-" if k != 4 else "W"
                if label == "West" and seed == 88198367:
                    kind = "-" if style == "F" and i == 2 else "G"
                if label == "South" and k in [2, 6]:
                    kind = "B"
                if label == "North" and k == 6:
                    kind = "B"
                if label == "West" and name == "RITZ" and i < 4:
                    kind = "W"
                if label in ["Paix", "North"] and kind == "-" and (label == "Paix" or k > 0):
                    kind = "A"
                if label in ["South", "Southwest", "Castiglione"] and kind == "-":
                    kind = "G"
                measure.append(f"new Opening({x:.5f}f,{bay['width']:.3f}f,'{kind}')")
            show_name = f'"{name}"' if name else "null"
            line = f"new Front({b},{a},'{style}',{show_name}," + ", ".join(measure) + ")"
            sites.setdefault(seed, []).append(line)
    for seed, faces in sites.items():
        pts = lots[seed]
        lines.append(
            f"            sites.Add({seed},new({pts[0, 0]:.2f}f,{pts[0, 1]:.2f}f,{len(pts)},{height:.2f}f,\n                "
            + ",\n                ".join(faces)
            + "));"
        )
    return lines, len(sites), sum(map(len, sites.values()))


# Photo number, short id, caption, aim point (east, north, height), vertical FOV.
VIEWS = [
    (320, "justice", "South façade and blue gates", (-57, -41, 10.2), 37),
    (347, "pavilion", "Southwest pavilion", (-75, -18, 9.4), 23),
    (320, "west", "West façade", (-56, 19, 9), 24),
    (347, "ritz", "Ministry of Justice and the Ritz", (-44, 42, 9.6), 21),
    (593, "north", "North façade", (17, 76, 10.2), 39),
    (628, "northwest", "Northwest pavilion", (-6, 83, 9.2), 26),
    (593, "paix", "Rue de la Paix corner", (33.6, 66, 9), 43),
    (364, "gate", "Rue de Castiglione", (-49.7, -61, 9.5), 59),
    (364, "approach", "Approach to the square", (-65, -29, 8.6), 35),
    (320, "hotel", "The western wing", (-51, 33, 10), 34),
]


def project_detections(survey, camera_id, eye, forward, right, up, focal):
    """Show the unregularised contrast peaks from this photo only."""
    lines = []
    for label, plane in survey.items():
        a, b, _ = PLANES[label]
        start, end = CORNERS[[a - 1, b - 1]]
        for centre in plane["raw_centres"].get(str(camera_id), []):
            pos = start + (end - start) * centre / plane["length"]
            pixels = []
            for elevation in [7.8, 15.3]:
                ray = np.r_[pos, elevation] - eye
                depth = forward @ ray
                if depth <= 0:
                    break
                pixels.extend(
                    [
                        round(800 + focal * (right @ ray) / depth, 1),
                        round(480 - focal * (up @ ray) / depth, 1),
                    ]
                )
            if len(pixels) == 4 and 0 < (pixels[0] + pixels[2]) / 2 < 1600:
                lines.append(pixels)
    return lines


def export_views(cams, meta, out, survey):
    views = []
    calls = []
    w, h = 1600, 960
    for i, key, title, aim, fov in VIEWS:
        eye, rot, _, _, im = cams[i]
        forward = aim - eye
        forward /= np.linalg.norm(forward)
        right = np.cross(forward, [0, 0, 1])
        right /= np.linalg.norm(right)
        up = np.cross(right, forward)
        # Pixel-centre pinhole rays, same vertical FOV as the Unity camera.
        # No planar warp, content filling or retouching of the two views.
        focal = 0.5 * h / np.tan(np.radians(fov / 2))
        x = (np.arange(w) + 0.5 - w / 2) / focal
        y = (h / 2 - 0.5 - np.arange(h)) / focal
        rays = forward + x[None, :, None] * right + y[:, None, None] * up
        perspective = project(rays, rot, im)
        Image.fromarray(perspective).save(out / f"photo-{key}.jpg", quality=96, subsampling=0)
        source = meta[str(i)]
        url = f"https://api.panoramax.xyz/api/collections/{source['collection']}/items/{source['id']}"
        views.append(
            {
                "key": key,
                "title": title,
                "camera": i,
                "eye": eye.tolist(),
                "aim": aim,
                "fov": fov,
                "url": url,
                "guides": project_detections(survey, i, eye, forward, right, up, focal),
                "panorama": source["properties"]["geovisio:image"],
            }
        )
        args = ", ".join(
            f"{v:.5f}f" for v in [eye[0], eye[1], aim[0], aim[1], aim[2], fov, 8.7, eye[2]]
        )
        calls.append(f'                yield return capture("{key}", {args});')
    (out / "views.json").write_text(json.dumps(views, indent=2))
    return calls


def run(cache, out):
    import hashlib

    import requests

    source = Path(__file__).with_name("survey.json")
    meta = json.loads(source.read_text())
    cache.mkdir(exist_ok=True, parents=True)
    out.mkdir(exist_ok=True, parents=True)
    cams = {}
    stats = {}
    for i in CONTROLS:
        item = meta[str(i)]
        p = item["properties"]
        path = cache / (str(i) + ".jpg")
        if p["license"] != "etalab-2.0":
            raise ValueError("Check photo rights")
        if not path.exists():
            r = requests.get(p["geovisio:image"], timeout=60)
            r.raise_for_status()
            path.write_bytes(r.content)
        if hashlib.sha256(path.read_bytes()).hexdigest() != item["sha256"]:
            raise ValueError(f"Photo {i} changed. Review control points.")
        eye, rot, h, res = camera(i, item)
        if np.median(res) > 3 or max(res) > 6:
            raise ValueError(f"Check camera {i}")
        cams[i] = (eye, rot, h, res, np.asarray(Image.open(path)))
        stats[i] = {
            "eye": eye.tolist(),
            "eave": h,
            "errors_degrees": (res * 0.36).tolist(),
            "rotation": rot.tolist(),
        }
    survey = {k: combine(k, measure(k, cams)) for k in PLANES}
    height = round(float(np.median([v[2] for v in cams.values()])), 2)
    lines, sites, faces = emit(survey, height)
    bays = sum(len(rec["bays"]) for rec in survey.values())
    calls = export_views(cams, meta, out, survey)
    (out / "measurements.json").write_text(
        json.dumps(
            {
                "cameras": stats,
                "planes": survey,
                "height": height,
                "sites": sites,
                "faces": faces,
                "bays": bays,
            },
            indent=2,
        )
    )
    script = ROOT / "Assets/Scripts/Mapped/VendomeSurvey.cs"
    geometry = "\n".join(lines)
    flight = "\n".join(calls)
    code = f"""// Generated by Tools/Maps/Vendome/extract.py from survey.json.
// Panoramax, nitot, 15 September 2023. Licence Ouverte 2.0.
using System.Collections;
namespace Haven
{{
    internal static partial class Vendome
    {{
        internal const int SurveySites = {sites}, SurveyFaces = {faces}, SurveyBays = {bays};
        static Vendome(){{
{geometry}
        }}

        internal delegate IEnumerator View(string key,float x,float z,float tx,float tz,float y,float fov,float hour,float height);
        internal static IEnumerator SurveyFlight(View capture){{
{flight}
        }}
    }}
}}
"""
    if not script.exists() or script.read_text() != code:
        script.write_text(code)
    print(sites, faces, bays, height)


if __name__ == "__main__":
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("--cache", type=Path, default=ROOT / "Build/inputs/Vendome")
    args.add_argument("--out", type=Path, default=ROOT / "Build/Vendome/Survey")
    opts = args.parse_args()
    run(opts.cache, opts.out)
