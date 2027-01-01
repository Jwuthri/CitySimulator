"""Extend a draw along its full OSM way, retaining every original frontage."""

import concurrent.futures
import csv
import gzip
import json
import unicodedata

import numpy as np
import requests
from draw import ROOT, C, D, buildings, digest, ll, save, xy
from shapely.geometry import LineString, Point, Polygon


def key(s):
    return "".join(c for c in unicodedata.normalize("NFKD", s.lower()) if c.isalnum())


def extend(d):
    p, u, v = [np.array(d[k]) for k in ["mid", "u", "v"]]
    limit = d["length"] / 2
    span = limit + 5
    file = C / f"coverage-{d['osm']}.json"
    if not file.exists():
        delta = np.abs(u) * span + np.abs(v) * 8
        box = ",".join(f"{x:.7f}" for x in (*ll(p - delta), *ll(p + delta)))
        r = requests.get(
            "https://api.panoramax.xyz/api/search", params={"bbox": box, "limit": 750}, timeout=30
        )
        r.raise_for_status()
        rows = {item["id"]: item for item in d["photos"]}
        for it in r.json()["features"]:
            props = it["properties"]
            if it["collection"] != d["photos"][0]["collection"] or props["license"] != "etalab-2.0":
                continue
            pt = xy(*it["geometry"]["coordinates"][:2])
            t = (pt - p) @ u
            offset = (pt - p) @ v
            if abs(t) > span or abs(offset) > 7.5:
                continue
            rows[it["id"]] = {
                "id": it["id"],
                "collection": it["collection"],
                "t": t,
                "d": offset,
                "az": props["view:azimuth"],
                "url": props["geovisio:image"],
                "date": props["datetime"],
                "author": props["geovisio:producer"],
                "licence": props["license"],
                "gps": pt,
            }
        save(file, sorted(rows.values(), key=lambda row: row["t"]))
    photos = json.loads(file.read_text())
    lots = {s: (h, pts, n) for s, h, pts, n in buildings() if np.linalg.norm(pts[0] - p) < 200}
    faces = d["fronts"]
    extra = []
    for seed, (h, pts, n) in lots.items():
        local = (pts[:n] - p) @ np.column_stack([u, v])
        for j, (a, b) in enumerate(zip(local, np.roll(local, -1, axis=0))):
            vec = b - a
            w = np.linalg.norm(vec)
            cx, cy = (a + b) / 2
            if not (
                4 <= w <= 45
                and abs(vec[1]) < 0.23 * w
                and abs(cx) < limit
                and 3.2 < abs(cy) < 16
                and vec[0] * cy < 0
            ):
                continue
            if min(abs(row["t"] - cx) for row in photos) > 6:
                continue
            extra.append(
                {
                    "seed": seed,
                    "h": h,
                    "start": pts[0],
                    "n": len(pts),
                    "edge": j,
                    "left": pts[(j + 1) % n],
                    "right": pts[j],
                    "cx": cx,
                    "cy": cy,
                    "width": w,
                }
            )
    for f in sorted(extra, key=lambda f: abs(f["cy"])):
        if any(
            f["cy"] * x["cy"] > 0 and abs(f["cx"] - x["cx"]) < (x["width"] + f["width"]) / 2 - 1
            for x in faces
        ):
            continue
        faces.append(f)
    faces.sort(key=lambda f: (f["cx"], f["cy"]))
    for i, f in enumerate(faces):
        f["key"] = f"v{i + 1:02d}"
        f["source"] = min(photos, key=lambda x: abs(x["t"] - f["cx"]))
        f["location"] = ll((np.array(f["left"]) + f["right"]) / 2)
        f["polygon"] = lots[f["seed"]][1][: lots[f["seed"]][2]]
        f["addresses"] = []
        f["names"] = []
        f["places"] = []
    return faces


def labels(d, faces):
    origin, u, v = [np.array(d[k]) for k in ["mid", "u", "v"]]
    polygons = [Polygon(f["polygon"]).buffer(0) for f in faces]
    edges = [LineString([f["left"], f["right"]]) for f in faces]

    # Score both parcel membership and distance from the facing wall.
    def assign(pt, field, meta):
        side = (pt - origin) @ v
        q = Point(pt)
        ranks = []
        for i, f in enumerate(faces):
            if f["cy"] * side <= 0:
                continue
            dp = polygons[i].distance(q)
            de = edges[i].distance(q)
            if field == "addresses":
                t = (pt - origin) @ u
                if abs(t - f["cx"]) > f["width"] / 2 + 1.6 or dp > 4 or de > 26:
                    continue
            elif dp > 0.15 or de > 20:
                continue
            ranks.append((dp * 3 + de, i, dp, de))
        if not ranks:
            return
        _, j, dist, front = min(ranks)
        faces[j][field].append(
            dict(
                **meta,
                offset=round(dist, 2),
                frontDistance=round(front, 2),
                match="inside" if dist < 0.01 else "nearby",
            )
        )

    path = C / "paris.csv.gz"
    if not path.exists():
        r = requests.get(
            "https://adresse.data.gouv.fr/data/ban/adresses/latest/csv/adresses-75.csv.gz", timeout=90
        )
        r.raise_for_status()
        path.write_bytes(r.content)
    with gzip.open(path, "rt") as stream:
        for row in csv.DictReader(stream, delimiter=";"):
            if key(row["nom_voie"]) != key(d["street"]):
                continue
            pt = xy(float(row["lon"]), float(row["lat"]))
            address = " ".join(
                filter(None, [row["numero"], row["rep"], row["nom_voie"], row["code_postal"], "Paris"])
            )
            assign(
                pt,
                "addresses",
                {
                    "text": address,
                    "id": row["id"],
                    "type": row["type_position"],
                    "lon": float(row["lon"]),
                    "lat": float(row["lat"]),
                },
            )
    with (ROOT / "Assets/StreamingAssets/Regions/BuildingNames.tsv").open() as fh:
        for line in fh:
            if not line.startswith("5\t13\t"):
                continue
            _, _, x, z, name = line.strip().split("\t", 4)
            pt = np.array([float(x), float(z)])
            if np.linalg.norm(pt - origin) < 110:
                assign(pt, "names", {"text": name})
    with gzip.open(ROOT / "Build/inputs/CityLife/shops5.gz") as stream:
        shops = json.load(stream)["elements"]
    for el in shops:
        tags = el.get("tags", {})
        pt = el.get("center", el)
        if "name" not in tags or "lon" not in pt:
            continue
        a = xy(pt["lon"], pt["lat"])
        if np.linalg.norm(a - origin) < 110:
            assign(
                a,
                "places",
                {
                    "text": tags["name"],
                    "source": f"https://www.openstreetmap.org/{el['type']}/{el['id']}",
                },
            )
    for f in faces:
        for field in ["addresses", "names", "places"]:
            f[field].sort(key=lambda item: item["frontDistance"])


def download(src):
    path = C / (src["id"] + ".jpg")
    if not path.exists():
        r = requests.get(src["url"], timeout=65)
        r.raise_for_status()
        path.write_bytes(r.content)
    return digest(path)


if __name__ == "__main__":
    d = json.loads((D / "draw.json").read_text())
    faces = extend(d)
    labels(d, faces)
    print("fronts", len(faces), "distinct parts", len({f["seed"] for f in faces}), flush=True)
    sources = {f["source"]["id"]: f["source"] for f in faces}
    save(D / "sites.json", faces)
    with concurrent.futures.ThreadPoolExecutor(3) as pool:
        hashes = dict(zip(sources, pool.map(download, sources.values()), strict=True))
    save(D / "sources.json", hashes)
