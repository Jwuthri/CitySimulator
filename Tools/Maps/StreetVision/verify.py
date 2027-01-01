"""Check player poses, model provenance and coverage before publishing the comparison."""

import json
import re
from pathlib import Path

import numpy as np
from draw import ROOT, C, D, digest, ll, save
from PIL import Image

SHOT = re.compile(r"^StreetVision shot ([\w-]+) \((.+?)\) \((.+?)\) ([.\d]+)$", re.MULTILINE)


def read(name):
    return json.loads((D / name).read_text())


def export_frontages(data):
    """GeoJSON uses longitude, latitude. Keep survey data separate from inferred attributes."""
    features = []
    for s in data["sites"]:
        source = s["source"]
        features.append(
            {
                "type": "Feature",
                "id": s["key"],
                "geometry": {
                    "type": "LineString",
                    "coordinates": [ll(s["left"]), ll(s["right"])],
                },
                "properties": {
                    "street": data["street"],
                    "osm_way": data["osm"],
                    "midpoint": s["location"],
                    "addresses": s["addresses"],
                    "building_names": s["names"],
                    "places": s["places"],
                    "panorama": source["id"],
                    "photo_date": source["date"],
                    "camera": ll(source["gps"]),
                    "estimate": s["model"],
                },
            }
        )
    save(
        D / "frontages.geojson",
        {
            "type": "FeatureCollection",
            "features": features,
            "attribution": "© OpenStreetMap contributors (ODbL), Base Adresse Nationale and Immergis pour la Ville de Paris via Panoramax (Licence Ouverte 2.0)",
        },
    )


def check_frames(data, folder):
    sites = {s["key"]: s for s in data["sites"]}
    log = (folder / "player.log").read_text()
    if "StreetVision survey finished" not in log or re.search(
        r"Exception:|StreetVision .*failed|Native Crash Reporting", log
    ):
        raise ValueError("Incomplete run or player error")
    counts = re.search(r"StreetVision sites (\d+) triangles (\d+)/(\d+)/(\d+)", log)
    n, high, mid, far = map(int, counts.groups())
    ids = re.findall(r"^StreetVision site (\w+) ", log, re.MULTILINE)
    if not high > mid > far or n != len(sites) or sorted(ids) != sorted(sites):
        raise ValueError("Player coverage or LOD mismatch")
    if digest(ROOT / "Assets/Scripts/Mapped/StreetVisionData.cs") != data["geometry_sha256"]:
        raise ValueError("Generated data changed")
    poses = SHOT.findall(log)
    if (
        len(poses) != len(data["poses"])
        or {p[0] for p in poses} != {k + "-" + v for k in sites for v in ("front", "street")}
        or len(poses) != 2 * n
    ):
        raise ValueError("Incomplete camera coverage")
    results = {}
    seen = set()
    for v, (key, pos, angles, fov) in zip(data["poses"], poses, strict=True):
        if key != v["key"] or sites[v["site"]]["source"]["id"] != v["panorama"]:
            raise ValueError(key)
        x, z, y = v["eye"]
        dx, dz, dy = np.subtract(v["aim"], v["eye"])
        expected = np.degrees([-np.arctan2(dy, np.hypot(dx, dz)), np.arctan2(dx, dz), 0])
        error = (np.fromstring(angles, sep=",") - expected + 180) % 360 - 180
        offset = np.fromstring(pos, sep=",") - [x, y, z]
        if np.max(abs(error)) > 0.03 or np.max(abs(offset)) > 0.02 or abs(float(fov) - v["fov"]) > 0.001:
            raise ValueError(f"Camera mismatch {key}, {error}, {offset}, {fov}")
        files = {}
        for path in (folder / f"game-{key}.png", D / f"photo-{key}.jpg"):
            with Image.open(path) as im:
                if im.size != (1440, 960) or np.asarray(im.convert("L")).std() < 12:
                    raise ValueError(f"Bad frame {path}")
            sha = digest(path)
            if sha in seen:
                raise ValueError("Duplicate frame " + path.name)
            seen.add(sha)
            files[path.name] = sha
        results[key] = {"camera_error_deg": error, "offset_m": offset, "hashes": files}
    return results, [high, mid, far]


def validate():
    data = read("manifest.json")
    sites = {s["key"]: s for s in data["sites"]}
    elapsed = 0
    for src, sha in read("sources.json").items():
        if digest(C / (src + ".jpg")) != sha:
            raise ValueError(src)
    for k, s in sites.items():
        raw = read("predictions/" + k + ".response.json")
        record = read("predictions/" + k + ".json")
        if (
            json.loads(raw["choices"][0]["message"]["content"]) != s["model"]
            or record["result"] != s["model"]
            or raw["model"] != data["model"]
            or digest(C / (k + "-wall.jpg")) != record["wall_sha256"]
        ):
            raise ValueError("Changed prediction " + k)
        elapsed += record["seconds"]
    results, (high, mid, far) = check_frames(data, D)
    n = len(sites)
    save(D / "checks.json", {"views": results, "triangles": [high, mid, far], "seconds": elapsed})
    export_frontages(data)
    html = Path(__file__).with_name("compare.html").read_text()
    (D / "compare.html").write_text(html.replace("__DATA__", json.dumps(data).replace("</", "<\\/")))
    print(f"{n} sites, {len(results)} pairs, {elapsed:.2f}s, triangles {high}/{mid}/{far}")


if __name__ == "__main__":
    validate()
