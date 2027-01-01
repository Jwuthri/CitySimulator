"""Fit model opening coordinates to image contrast, without address-specific geometry."""

import argparse
import json

import cv2
import numpy as np
from draw import C, digest, save
from elevations import A
from emit import parameters
from luna import output
from scipy.ndimage import gaussian_filter1d
from trials import MODELS, T, load, read, trial


def detail(name, k):
    folder = A / name / "predictions"
    record = load(folder / (k + ".json"))
    raw = load(folder / (k + ".response.json"))
    result = output(raw) if name == "luna" else json.loads(raw["choices"][0]["message"]["content"])
    if (
        record["result"] != result
        or raw["model"] != MODELS[name]
        or record["model"] != MODELS[name]
        or record["key"] != k
        or record["wall_sha256"] != digest(C / (k + "-wall.jpg"))
    ):
        raise ValueError((name, k))
    return result


def spacing(values, room):
    # Project centres onto a non-overlapping grid with a minimum gap, retaining order.
    a = np.sort(np.asarray(values, dtype=float))
    gap = min(room, 0.82 / len(a))
    shifted = np.arange(len(a)) * gap
    return np.maximum.accumulate(np.clip(a - shifted, gap / 2, 1 - gap / 2 - shifted[-1])) + shifted


def horizontal(gray, centres, y0, y1, width):
    # Locate a dark sash between two lighter masonry strips in the model's search interval.
    src = gray[int(y0 * len(gray) / 25) : max(1, int(y1 * len(gray) / 25))]
    if not len(src):
        return spacing(centres, 1.48 / width)
    cols = src.shape[1]
    pitch = cols / len(centres)
    mean = src.mean(axis=0)
    signal = gaussian_filter1d(mean, pitch * 0.46) - gaussian_filter1d(mean, pitch * 0.12)
    axis = (np.arange(cols) + 0.5) / cols
    adjusted = []
    for x in centres:
        radius = min(0.31 / len(centres), 0.84 / width)
        merit = signal - 16 * ((axis - x) / radius) ** 2
        peak = axis[np.argmax(merit)]
        adjusted.append(x + 0.72 * np.clip(peak - x, -radius, radius))
    return spacing(adjusted, 1.48 / width)


def fit(site, control, plan, image=None):
    width = site["width"]
    path = C / (site["key"] + "-wall.jpg")
    rgb = (cv2.imread(str(path)) if image is None else image)[::-1, :, ::-1].copy()
    gray = cv2.cvtColor(rgb, cv2.COLOR_RGB2GRAY).astype(float)
    n = len(plan["floors"])
    base = site["model"] | {"upper_floors": n}
    g = parameters(site, base, None if image is None else gray[::-1])
    h = g["eave"]
    ppm = len(gray) / 25
    # Peak horizontal gradients at cornices and shop fascias. Limit movement of each floor.
    energy = gaussian_filter1d(abs(np.gradient(gray, axis=0)).mean(1), max(0.5, 0.044 * ppm))
    metres = np.arange(len(gray)) / ppm

    def snap(y, r):
        score = energy - 12 * ((metres - y) / r) ** 2
        return y + 0.78 * np.clip(metres[np.argmax(score)] - y, -r, r)

    bounds = [
        snap(y, 0.52 if i == 0 else 0.70) for i, y in enumerate(np.linspace(g["ground"], h, n + 1))
    ]
    rows = []
    for i, row in enumerate(plan["floors"]):
        bottom, top = bounds[i : i + 2]
        pitch = top - bottom
        centres = spacing(np.array(row["centres"]) / 100, 1.48 / width)
        xs = horizontal(gray, centres, bottom + 0.18 * pitch, top - 0.18 * pitch, width)
        # Per-window width from paired vertical edges, bounded by the adjacent pier.
        flank = np.minimum(np.diff(np.r_[0, xs]), np.diff(np.r_[xs, 1]))
        strip = gray[round((bottom + 0.23 * pitch) * ppm) : round((top - 0.24 * pitch) * ppm)]
        # The 25 m photograph can end inside the top row of a tall building.
        edges = (gaussian_filter1d(abs(np.gradient(strip, axis=1)).mean(0), 1.4)
                 if len(strip) else np.zeros(gray.shape[1]))
        axis = np.linspace(0, width, len(edges))
        sizes = []
        for x, available in zip(xs, flank, strict=True):
            unit = width / len(xs)
            w = min(1.54, 0.48 * unit)
            halves = []
            for sign in [-1, 1]:
                delta = (axis - x * width) * sign
                peak = np.argmax(edges - 22 * ((delta - w * 0.5) / (0.24 * w)) ** 2)
                halves.append(np.clip(delta[peak], 0.32 * w, 0.68 * w))
            sizes.append(min(available * width * 0.78, w * 0.45 + 0.55 * sum(halves)))
        l, r = sorted([row["balcony_left"] * 0.01, row["balcony_right"] * 0.01])
        if r - l < 0.09:
            l, r = 0.018, 0.982
        rows.append(
            {
                "x": xs,
                "w": sizes,
                "bottom": bottom,
                "top": top,
                "left": l,
                "right": r,
                **{k: row[k] for k in ("rail", "crown", "shutters", "shape")},
            }
        )
    # Separate openings at the midline of any overlaps. Keep stone between windows.
    shops = sorted(plan["street"], key=lambda t: t["left"] + t["right"])
    mid = spacing([(t["left"] + t["right"]) / 200 for t in shops], 0.95 / width)
    parts = []
    for i, t in enumerate(shops):
        lo = (mid[i] + mid[i - 1]) / 2 if i else 0
        hi = (mid[i] + mid[i + 1]) / 2 if i + 1 < len(mid) else 1
        lo = max(lo, min(mid[i] - 0.34 / width, min(t["left"], t["right"]) / 100))
        hi = min(hi, max(mid[i] + 0.34 / width, max(t["left"], t["right"]) / 100))
        gap = min((hi - lo) * 0.16, (0.065 if t["kind"] in ("display", "shutter") else 0.13) / width)
        parts.append(t | {"left": lo + gap, "right": hi - gap})
    # Bright middle tones estimate the stone colour, discarding sky/glass and clipping sun glare.
    patch = rgb[round(ppm * bounds[0]) : round(ppm * bounds[-1])]
    light = patch.mean(2)
    valid = (light >= np.percentile(light, 55)) & (light < 246) & (patch[:, :, 0] >= patch[:, :, 2])
    tint = np.median(patch[valid], axis=0) if valid.any() else np.array([233, 220, 201])
    tint = np.clip(tint / max(tint.mean(), 1) * 222, 164, 250).astype(int).tolist()
    return control | {
        "ground": bounds[0],
        "eave": bounds[-1],
        "upper_floors": n,
        "rows": rows,
        "openings": parts,
        "tint": tint,
        "cornice": plan["cornice"],
        "joints": plan["joints"],
        "pilasters": plan["pilasters"],
    }


def cached_plan(s, base):
    """Renderer-only control. Recover shop runs and separators using local image pixels."""
    m = s["model"]
    rows = []
    paint = {"green": "sage", "white": "ivory", "blue": "dark"}.get(m["shutters"], m["shutters"])
    for j in range(1, m["upper_floors"] + 1):
        shared = j == m["long_balcony_floor"] or (m["top_balcony"] and j == m["upper_floors"])
        rail = (
            "continuous" if shared else "guards" if m["railings"] in ("individual", "both") else "none"
        )
        shape = "short" if m["window_shape"] == "wide" else m["window_shape"]
        rows.append(
            {
                "centres": [100 * x for x in base["centres"]],
                "shape": shape,
                "shutters": paint,
                "rail": rail,
                "balcony_left": 2,
                "balcony_right": 98,
                "crown": {"minimal": "plain", "moulded": "ledge", "ornate": "keystone"}[m["ornament"]],
            }
        )
    im = cv2.imread(str(C / (s["key"] + "-wall.jpg")))[::-1]
    y = round(len(im) * base["ground"] / 25)
    band = im[round(0.37 * y) : round(0.87 * y)]
    cols = im.shape[1]
    gray = cv2.cvtColor(band, cv2.COLOR_BGR2GRAY)
    # Split groups at bright stone piers. Limit shop width even in a dark exposure.
    level = gaussian_filter1d(np.median(gray, axis=0), max(1, cols / s["width"] * 0.085))
    step = 1 / m["bays"]
    parts = []
    for i, x in enumerate(base["centres"]):
        isdoor = i + 1 == m["door_bay"]
        kind = "gate" if isdoor else "window" if m["ground"] == "residential" else "display"
        l, r = max(0.01, x - step * 0.45), min(0.99, x + step * 0.45)
        if kind == "window":
            l, r = x - 0.26 * step, x + 0.26 * step
        trim = m["door_color"] if isdoor else m["shop_trim"]
        crop = band[:, round(cols * l) : round(cols * r)]
        # A broad, consistently painted blind is distinct from a glazed display.
        hsv = cv2.cvtColor(crop, cv2.COLOR_BGR2HSV)
        paint = hsv[(hsv[:, :, 1] > 95) & (hsv[:, :, 2] > 48)]
        if kind == "display" and len(paint) > 0.33 * crop.shape[0] * crop.shape[1]:
            hues = np.array([0, 16, 60, 115])
            delta = np.abs(paint[:, 0, None].astype(float) - hues)
            votes = np.bincount(np.argmin(np.minimum(delta, 180 - delta), axis=1))
            if max(votes) > 0.82 * len(paint):
                trim = ["red", "brown", "green", "blue"][np.argmax(votes)]
                if np.std(paint[:, 2]) < 40:
                    kind = "shutter"
        item = {
            "kind": kind,
            "left": 100 * l,
            "right": 100 * r,
            "trim": trim,
            "arch": m["arched_ground"],
            "canopy": m["awning"] if kind == "display" else "none",
        }
        border = level[round(cols * max(0.0, l - 0.06 * step)) : round(cols * (l + 0.06 * step)) + 1]
        if (
            parts
            and kind in ("display", "shutter")
            and parts[-1]["kind"] == kind
            and not item["arch"]
            and (r - parts[-1]["left"] / 100) * s["width"] < 6.6
            and border.mean() < np.percentile(level, 72)
        ):
            parts[-1]["right"] = 100 * r
        else:
            parts.append(item)
    return {
        "floors": rows,
        "street": parts,
        "cornice": "moulded" if m["ornament"] == "minimal" else "dentils",
        "joints": "base" if m["masonry"] == "smooth" else "all",
        "pilasters": m["ornament"] == "ornate",
    }


def prepare(variant):
    name = variant.split("-")[0]
    before = trial(name)
    if before != load(T / name / "trial.json"):
        raise ValueError("Original prediction changed")
    if variant.endswith("-before"):
        return before
    out = []
    for s, b in zip(read("manifest.json")["sites"], before["sites"], strict=True):
        s["model"] = read(f"Models/{name}/predictions/{s['key']}.json")["result"]
        plan = detail(name, s["key"]) if variant.endswith("-rows") else cached_plan(s, b)
        row = fit(s, b, plan)
        if any(min(f["w"]) <= 0 or f["top"] - f["bottom"] < 1.8 for f in row["rows"]):
            raise ValueError(s["key"])
        out.append(row)
    return {"model": MODELS[name], "sites": out}


def variants():
    return ["muse-before", "muse", "luna-before", "luna"] + [
        n + "-rows" for n in ["muse", "luna"] if (A / n / "predictions/v16.json").is_file()
    ]


def prepare_all():
    for name in variants():
        (A / name).mkdir(parents=True, exist_ok=True)
        data = prepare(name)
        save(A / name / "trial.json", data)
        print(name, len(data["sites"]))
    (A / "variants.txt").write_text(" ".join(variants()) + "\n")


def compare_loaded(actual, expected, field):
    if isinstance(expected, dict):
        for k, v in expected.items():
            compare_loaded(actual[k], v, field + "." + k)
    elif isinstance(expected, list):
        for a, b in zip(actual, expected, strict=True):
            compare_loaded(a, b, field)
    elif isinstance(expected, float):
        if not np.isclose(expected, actual, atol=0.00001, rtol=0):
            raise ValueError(field)
    elif actual != expected:
        raise ValueError(field)


def check():
    from verify import check_frames

    data = read("manifest.json")
    report = {}
    tables = {}
    frozen = (A / "variants.txt").read_text().strip().split()
    for n in frozen:
        folder = A / n
        name = n.split("-")[0]
        expected = load(folder / "trial.json")
        compare_loaded(expected, json.loads(json.dumps(prepare(n), default=lambda x: x.tolist())), n)
        actual = load(folder / "loaded.json")
        if actual["model"] != MODELS[name]:
            raise ValueError(n)
        placed = {s["key"]: s for s in actual["sites"]}
        previous = {s["key"]: s for s in load(T / name / "loaded.json")["sites"]}
        for s in expected["sites"]:
            k = s["key"]
            compare_loaded(placed[k], s, k)
            for f in ["address", "places", "edge", "vertices", "startX", "startZ"]:
                compare_loaded(placed[k][f], previous[k][f], f)
        results, triangles = check_frames(data, folder)
        original = load(T / name / "checks.json")
        for k, v in results.items():
            photo = "photo-" + k + ".jpg"
            if v["hashes"][photo] != original["views"][k]["hashes"][photo]:
                raise ValueError(photo)
            if (
                n.endswith("-before")
                and digest(T / name / ("game-" + k + ".png"))
                != original["views"][k]["hashes"]["game-" + k + ".png"]
            ):
                raise ValueError("Archived frame changed")
        if n.endswith("-before") and triangles != original["triangles"]:
            raise ValueError("Control changed")
        if not n.endswith("-before") and triangles[0] == original["triangles"][0]:
            raise ValueError("Relief missing")
        save(
            folder / "checks.json",
            {"views": results, "triangles": triangles, "trial_sha256": digest(folder / "trial.json")},
        )
        report[n] = {"triangles": triangles, "frames": len(results)}
        tables[n] = {s["key"]: s for s in expected["sites"]}
        print(n, len(results), triangles)
    save(A / "summary.json", report)
    return {
        "sites": [
            {
                "key": s["key"],
                "number": " / ".join(x["text"].split(data["street"])[0].strip() for x in s["addresses"]),
                "point": s["location"],
                "width": s["width"],
            }
            for s in data["sites"]
        ],
        "tables": tables,
        "report": report,
    }


def gallery():
    from pathlib import Path

    obj = check()
    template = Path(__file__).with_name("relief.html").read_text()
    (A / "compare.html").write_text(
        template.replace("__RELIEF__", json.dumps(obj).replace("</", "<\\/"))
    )


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("action", choices=["prepare", "gallery"])
    if parser.parse_args().action == "prepare":
        prepare_all()
    else:
        gallery()
