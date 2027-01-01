"""Blind draw from mapped street segments, filtering only by geometry and available data."""

import collections
import gzip
import hashlib
import json
import math
import random
import struct
import time
from pathlib import Path

import numpy as np
import requests

ROOT = Path(__file__).resolve().parents[3]
C = ROOT / "Build/inputs/StreetVision"
D = ROOT / "Build/StreetVision"
SEED = 278290035499465
R = 6378137 * math.cos(math.radians(48.859))
Z = math.asinh(math.tan(math.radians(48.859)))


def xy(lon, lat):
    return np.array(
        [4088 + R * math.radians(lon - 2.326), 4088 + R * (math.asinh(math.tan(math.radians(lat))) - Z)]
    )


def ll(p):
    return [
        2.326 + math.degrees((p[0] - 4088) / R),
        math.degrees(math.atan(math.sinh((p[1] - 4088) / R + Z))),
    ]


def save(path, d):
    path.write_text(json.dumps(d, ensure_ascii=False, indent=2, default=lambda o: o.tolist()))


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def buildings():
    with (ROOT / "Assets/StreamingAssets/Regions/5.city").open("rb") as f:

        def read(fmt):
            return struct.unpack("<" + fmt, f.read(struct.calcsize("<" + fmt)))

        f.seek(36 + 2048**2 + 512**2 * 17)
        for _ in range(read("i")[0]):
            f.seek(read("iB")[1], 1)
        for _ in range(read("i")[0]):
            typ, _tile, seed, h, base, _w, n, r, k = read("Bii3fHHi")
            if typ != 1 or base > 0.25:
                f.seek(8 * n + 2 * (r + k), 1)
                continue
            pts = np.frombuffer(f.read(8 * n), "<f4").reshape(-1, 2).astype(float)
            rings = read(str(r) + "H")
            f.seek(2 * k, 1)
            yield seed, h, pts, rings[1] if r > 1 else n


def candidates():
    with gzip.open(ROOT / "Build/inputs/CityLife/roads5.gz") as stream:
        roads = json.load(stream)["elements"]
    sections = {}
    for way in roads:
        name = way["tags"].get("name", "")
        if not name.startswith("Rue ") or way["tags"].get("highway") not in (
            "residential",
            "tertiary",
            "unclassified",
            "living_street",
            "secondary",
        ):
            continue
        points = np.array([xy(p["lon"], p["lat"]) for p in way.get("geometry", []) if p])
        if len(points) < 2:
            continue
        vec = points[-1] - points[0]
        length = np.linalg.norm(vec)
        mid = (points[-1] + points[0]) / 2
        if length < 82 or min(mid) < 450 or max(mid) > 7720 or np.linalg.norm(mid - [4335, 5030]) < 400:
            continue
        u = vec / length
        v = np.array([-u[1], u[0]])
        if max(abs((points - mid) @ v)) > 1.8:
            continue
        if name not in sections or sections[name]["length"] < length:
            sections[name] = {
                "street": name,
                "osm": way["id"],
                "mid": mid,
                "u": u,
                "v": v,
                "length": length,
            }
    pool = sorted(sections.values(), key=lambda a: a["street"])
    random.Random(SEED).shuffle(pool)
    return pool


def fronts(s, lots):
    a, b, origin = map(np.asarray, (s["u"], s["v"], s["mid"]))
    basis = np.column_stack((a, b))
    results = []
    for seed, h, p, n in lots:
        if n < 3 or np.min(np.linalg.norm(p[:n] - origin, axis=1)) > 70:
            continue
        local = (p[:n] - origin) @ basis
        for i, (x, y) in enumerate(zip(local, np.roll(local, -1, axis=0))):
            d = y - x
            length = np.linalg.norm(d)
            cx, cy = (x + y) / 2
            if (
                length < 5.8
                or length > 44
                or abs(d[1]) > 0.19 * length
                or abs(cx) > 40
                or not 5 < abs(cy) < 18
                or d[0] * cy >= 0
            ):
                continue
            results.append(
                {
                    "seed": seed,
                    "h": h,
                    "start": p[0],
                    "n": len(p),
                    "edge": i,
                    "left": p[(i + 1) % n],
                    "right": p[i],
                    "cx": cx,
                    "cy": cy,
                    "width": length,
                }
            )
    output = []
    for side in [-1, 1]:
        taken = []
        for f in sorted(results, key=lambda x: abs(x["cy"])):
            if f["cy"] * side < 0:
                continue
            interval = f["cx"] + np.array([-0.5, 0.5]) * f["width"]
            if any(min(z[1], interval[1]) - max(z[0], interval[0]) > 1 for z in taken):
                continue
            taken.append(interval)
            output.append(f)
    return output


def photos(s):
    origin, a, b = map(np.asarray, (s["mid"], s["u"], s["v"]))
    bounds = np.abs(a) * 45 + np.abs(b) * 7
    bbox = ",".join(f"{z:.7f}" for z in (*ll(origin - bounds), *ll(origin + bounds)))
    file = C / f"search-{s['osm']}.json"
    if not file.exists():
        response = requests.get(
            "https://api.panoramax.xyz/api/search", params={"bbox": bbox, "limit": 500}, timeout=35
        )
        response.raise_for_status()
        data = []
        for it in response.json()["features"]:
            p = it["properties"]
            if (
                p.get("license") != "etalab-2.0"
                or p.get("pers:interior_orientation", {}).get("field_of_view") != 360
            ):
                continue
            pt = xy(*it["geometry"]["coordinates"][:2])
            t = (pt - origin) @ a
            d = (pt - origin) @ b
            if abs(t) > 41 or abs(d) > 7.5:
                continue
            data.append(
                {
                    "id": it["id"],
                    "collection": it["collection"],
                    "t": t,
                    "d": d,
                    "az": p["view:azimuth"],
                    "url": p["geovisio:image"],
                    "date": p["datetime"],
                    "author": p["geovisio:producer"],
                    "licence": p["license"],
                    "gps": pt,
                }
            )
        save(file, data)
    groups = collections.defaultdict(list)
    for row in json.loads(file.read_text()):
        groups[row["collection"]].append(row)
    options = []
    for rows in groups.values():
        rows.sort(key=lambda x: x["t"])
        if len(rows) < 5 or rows[-1]["t"] - rows[0]["t"] < 35:
            continue
        if max(np.diff([r["t"] for r in rows])) > 20:
            continue
        options.append(rows)
    return max(options, key=lambda r: (r[-1]["t"] - r[0]["t"], len(r)), default=[])


def run():
    C.mkdir(parents=True, exist_ok=True)
    D.mkdir(parents=True, exist_ok=True)
    pool = candidates()
    print("eligible straight streets", len(pool))
    lots = list(buildings())
    centres = np.array([x[2].mean(0) for x in lots])
    log = []
    for s in pool:
        nearby = [lots[i] for i in np.flatnonzero(np.linalg.norm(centres - s["mid"], axis=1) < 135)]
        faces = fronts(s, nearby)
        log.append({"street": s["street"], "osm": s["osm"], "fronts": len(faces)})
        if (
            max([sum(f["width"] for f in faces if side * f["cy"] > 0) for side in [-1, 1]]) < 42
            or len(faces) < 5
        ):
            continue
        rows = photos(s)
        log[-1]["panos"] = len(rows)
        print(log[-1], flush=True)
        if not rows:
            time.sleep(0.4)
            continue
        s.update(seed=SEED, eligible=len(pool), trace=log, photos=rows, fronts=faces)
        save(D / "draw.json", s)
        print("selected", s["street"], len(faces), "fronts", len(rows), "panoramas")
        return
    raise ValueError("No eligible panorama sequences")


if __name__ == "__main__":
    run()
