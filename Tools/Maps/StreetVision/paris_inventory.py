"""Rebuild the Paris façade inventory from the same geometry the player sees.

Only an uncached district boundary download uses the network. Run this before
photo matching. inventory.jsonl is the entire central square, inventory_paris
and inventory_world together cover the municipality. Keys are stable for the
pinned survey editions. Coordinates are local X,Z in metres, endpoints ordered
left to right from the street. Use --verify to check geometry without rematching.
"""

from __future__ import annotations

import argparse
import collections
import csv
import gzip
import hashlib
import io
import json
import re
import struct
import time
from dataclasses import dataclass

import numpy as np
import requests
import shapely as shp
from draw import ROOT, C, digest, ll, xy
from prepare import key as normalized

REGIONS = ROOT / "Assets/StreamingAssets/Regions"
OUTPUT = ROOT / "Build/inputs/StreetVisionParis"
CITY = REGIONS / "5.city"
FIT = REGIONS / "5.fit"
WORLD = REGIONS / "ParisWorld.bin"
ARRONDISSEMENTS = OUTPUT / "arrondissements.geojson"
ARRONDISSEMENTS_URL = "https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/arrondissements/exports/geojson"
LIFE = ROOT / "Build/inputs/CityLife"


@dataclass(slots=True)
class Part:
    seed: int
    idx: int
    piece: int
    pts: np.ndarray
    rings: np.ndarray
    height: float
    base: float
    kind: int
    source: str
    protect: str = ""

    def poly(self):
        shell, *holes = np.split(self.pts, self.rings[1:])
        p = shp.Polygon(shell, holes)
        return p if p.is_valid else shp.make_valid(p)


def records(reader, fmt):
    return struct.unpack("<" + fmt, reader.read(struct.calcsize("<" + fmt)))


def geometry(reader, n, rings, indices):
    pts = np.frombuffer(reader.read(8 * n), "<f4").reshape((-1, 2)).astype(float)
    offsets = np.frombuffer(reader.read(2 * rings), "<u2")
    reader.seek(indices * 2, 1)
    return pts, offsets


def read_patches(city):
    reader = io.BytesIO(gzip.decompress(FIT.read_bytes()))
    fmt = reader.read(4)
    if (
        fmt not in (b"FIT1", b"FIT2")
        or reader.read(32) != hashlib.sha256(city).digest()
    ):
        raise ValueError("5.fit is not paired with 5.city")
    patches = {}
    for _ in range(records(reader, "I")[0]):
        idx, count = records(reader, "iH")
        items = []
        for j in range(count):
            kind = reader.read(1)[0] if fmt == b"FIT2" else 0
            if kind == 4:
                reader.seek(16, 1)
            base, top, n, rings, indices = records(reader, "ffHHi")
            items.append(
                Part(
                    0,
                    idx,
                    j,
                    *geometry(reader, n, rings, indices),
                    top,
                    base,
                    kind,
                    "5.fit",
                )
            )
        patches[idx] = items
    if reader.read():
        raise ValueError("Trailing fit data")
    return patches


def protected_sites():
    scripts = ROOT / "Assets/Scripts/Mapped"
    survey = {}
    for name in ("Vendome", "VendomeSurvey", "StreetVisionData"):
        src = (scripts / f"{name}.cs").read_text()
        for key in re.findall(
            r"(?:\[|sites\.Add\()(-?\d+)(?=\]\s*=\s*new|,\s*new)", src
        ):
            survey[int(key)] = name
    return survey


def central(stats):
    raw = CITY.read_bytes()
    patches = read_patches(raw)
    reader = io.BytesIO(raw)
    magic, city, _, _, landmark_x, landmark_z, *_ = records(reader, "4si7f")
    if (magic, city) != (b"THA1", 5):
        raise ValueError("Expected Paris .city")
    reader.seek(36 + 2048**2 + 512**2 * 17)
    for _ in range(records(reader, "i")[0]):
        reader.seek(records(reader, "iB")[1], 1)
    special = protected_sites()
    parts, roads = [], []
    idx = 0
    for _ in range(records(reader, "i")[0]):
        typ, _, seed, h, base, _width, n, r, k = records(reader, "Bii3fHHi")
        if typ not in (1, 2, 5):
            reader.seek(8 * n + 2 * (r + k), 1)
            continue
        pts, offsets = geometry(reader, n, r, k)
        if typ != 1:
            if h == 0 and len(pts) > 1:
                roads.append((pts, "", 0, "mapped_walk" if typ == 5 else "mapped_road"))
            continue
        protected = special.get(seed, "")
        if ((pts.mean(axis=0) - [landmark_x, landmark_z]) ** 2).sum() < 68**2:
            protected = "landmark"
        if protected:
            stats["reserved_" + protected] += 1
        if idx in patches and not protected:
            items = patches[idx]
            if not items:
                stats["covered_by_fit"] += 1
            for part in items:
                part.seed = seed
                parts.append(part)
        else:
            parts.append(
                Part(seed, idx, 0, pts, offsets, h, base, 0, "5.city", protected)
            )
        idx += 1
    stats["raw_records"] = idx
    stats["fit_records"] = len(patches)
    stats["post_fit_parts"] = len(parts)
    return parts, roads


def osm_roads():
    with gzip.open(LIFE / "roads5.gz") as stream:
        ways = json.load(stream)["elements"]
    roads = []
    for way in ways:
        tags = way["tags"]
        if (
            tags.get("tunnel", "no") != "no"
            or tags.get("bridge", "no") != "no"
            or tags.get("covered") == "yes"
        ):
            continue
        pts = np.array([xy(p["lon"], p["lat"]) for p in way["geometry"] if p])
        if len(pts) > 1:
            roads.append((pts, tags.get("name", ""), way["id"], tags["highway"]))
    return roads


def road_segments(roads):
    a, b, ids = [], [], []
    for i, (pts, *_) in enumerate(roads):
        a.extend(pts[:-1])
        b.extend(pts[1:])
        ids.extend([i] * (len(pts) - 1))
    a, b, ids = map(np.array, (a, b, ids))
    length = np.linalg.norm(b - a, axis=1)
    mask = length > 0.05
    return a[mask], b[mask], ids[mask], length[mask]


def corners(parts, stats):
    points, indexes, edges = [], [], []
    for i, part in enumerate(parts):
        if part.protect or part.kind > 1 or part.base > 0.25 or part.height < 4.5:
            continue
        pts = part.pts
        n = int(part.rings[1]) if len(part.rings) > 1 else len(pts)
        points.append(np.stack([np.roll(pts[:n], -1, axis=0), pts[:n]], axis=1))
        indexes.extend([i] * n)
        edges.extend(range(n))
    segments = np.concatenate(points)
    width = np.linalg.norm(segments[:, 1] - segments[:, 0], axis=1)
    take = width >= 4.0
    stats["eligible_height_parts"] = len(points)
    stats["eligible_edges"] = int(take.sum())
    return (
        segments[take],
        np.asarray(indexes)[take],
        np.asarray(edges)[take],
        width[take],
    )


def select(parts, roads, polygons, stats):
    segments, ids, edges, width = corners(parts, stats)
    centres = segments.mean(axis=1)
    along = (segments[:, 1] - segments[:, 0]) / width[:, None]
    normal = along[:, ::-1] * [1, -1]
    starts, ends, owners, distances = road_segments(roads)
    directions = (ends - starts) / distances[:, None]
    road_tree = shp.STRtree(shp.linestrings(np.stack([starts, ends], axis=1)))
    # A true through street wins over a parallel sidewalk. Paths still
    # identify pedestrian-only streets absent from the road extract.
    penalty = np.array(
        [
            14
            if kind == "mapped_walk"
            else 6
            if not osm
            else 3
            if kind == "service"
            else 0
            for _, _, osm, kind in roads
        ],
        float,
    )
    screens = polygons[[part.height >= 2.5 and part.base < 2.5 for part in parts]]
    obstacles = shp.STRtree(screens)
    candidates = []
    for start in range(0, len(segments), 8192):
        wall, seg = road_tree.query(
            shp.points(centres[start : start + 8192]), predicate="dwithin", distance=37
        )
        wall += start
        u = directions[seg]
        t = np.clip(((centres[wall] - starts[seg]) * u).sum(1), 0, distances[seg])
        pos = starts[seg] + t[:, None] * u
        to_road = pos - centres[wall]
        ahead = (normal[wall] * to_road).sum(1)
        sideways = abs((along[wall] * to_road).sum(1))
        alignment = abs((along[wall] * u).sum(1))
        ok = (ahead >= 2.5) & (alignment >= 0.50) & (sideways <= 0.78 * ahead)
        score = ahead + sideways * 1.5 + 18 * (1 - alignment) + penalty[owners[seg]]
        wall, seg, pos, score = [v[ok] for v in (wall, seg, pos, score)]
        # Check the centre and both extremities for occlusion by other buildings
        # or a nearer wing of the same parcel. Try other road samples if needed.
        order = np.lexsort((seg, score, wall))
        wall, seg, pos, score = [v[order] for v in (wall, seg, pos, score)]
        while len(wall):
            _, j = np.unique(wall, return_index=True)
            k = wall[j]
            probe = centres[k] + normal[k] * 0.06
            span = (segments[k, 1] - segments[k, 0]) * 0.39
            ends_probe = np.stack([probe, probe + span, probe - span], axis=1).reshape(
                (-1, 2)
            )
            rays = shp.linestrings(
                np.stack([ends_probe, np.repeat(pos[j], 3, axis=0)], axis=1)
            )
            hit = obstacles.query(rays, predicate="intersects")[0]
            clear = np.ones(len(rays), bool)
            clear[hit] = False
            clear = clear.reshape((-1, 3)).all(axis=1)
            chosen = j[clear]
            candidates.extend(
                zip(wall[chosen], seg[chosen], pos[chosen], score[chosen])
            )
            remaining = ~np.isin(wall, k[clear])
            remaining[j] = False
            wall, seg, pos, score = [v[remaining] for v in (wall, seg, pos, score)]
    candidates.sort(
        key=lambda a: (ids[a[0]], a[3] - min(width[a[0]], 28) * 0.55, edges[a[0]])
    )
    rank = collections.Counter()
    seen = set()
    rows = []
    for wi, si, road, _ in candidates:
        i = int(ids[wi])
        part = parts[i]
        edge = int(edges[wi])
        rank[i] += 1
        prefix = "pw" if part.source == "ParisWorld.bin" else "p5"
        key = f"{prefix}-{part.seed}-{edge}"
        if key in seen:
            key += f"-{part.idx}-{part.piece}"
        if key in seen:
            raise ValueError(key)
        seen.add(key)
        _, street, osm, kind = roads[owners[si]]
        rows.append(
            {
                "key": key,
                "seed": part.seed,
                "edge": edge,
                "h": part.height,
                "start": part.pts[0].tolist(),
                "n": len(part.pts),
                "ring": int(part.rings[1]) if len(part.rings) > 1 else len(part.pts),
                "left": segments[wi, 0].tolist(),
                "right": segments[wi, 1].tolist(),
                "width": float(width[wi]),
                "normal": normal[wi].tolist(),
                "location": ll(centres[wi]),
                "street": street,
                "osm": osm,
                "road": road.tolist(),
                "u": directions[si].tolist(),
                "distance": float(np.linalg.norm(road - centres[wi])),
                "road_kind": kind,
                "rank": rank[i],
                "source_map": part.source,
                "building": part.idx,
                "piece": part.piece,
                "addresses": [],
                "names": [],
                "places": [],
                "_index": i,
            }
        )
    stats["visible_fronts"] = len(rows)
    stats["visible_parts"] = len(rank)
    stats["visible_buildings"] = len({r["building"] for r in rows})
    stats["named_road_fronts"] = sum(bool(r["street"]) for r in rows)
    return rows


def records_for_labels():
    with gzip.open(C / "paris.csv.gz", "rt") as file:
        for row in csv.DictReader(file, delimiter=";"):
            lon, lat = float(row["lon"]), float(row["lat"])
            name = row["nom_voie"]
            text = " ".join(
                filter(
                    None, [row["numero"], row["rep"], name, row["code_postal"], "Paris"]
                )
            )
            yield (
                "addresses",
                xy(lon, lat),
                normalized(name),
                {
                    "text": text,
                    "id": row["id"],
                    "type": row["type_position"],
                    "lon": lon,
                    "lat": lat,
                    "street": name,
                },
            )
    with (REGIONS / "BuildingNames.tsv").open() as file:
        for line in file:
            if line.startswith("5\t13\t"):
                _, _, x, z, name = line.rstrip().split("\t", 4)
                yield "names", (float(x), float(z)), "", {"text": name}
    with gzip.open(LIFE / "shops5.gz") as stream:
        for el in json.load(stream)["elements"]:
            pt = el.get("center", el)
            tags = el.get("tags", {})
            if "lon" in pt and tags.get("name"):
                yield (
                    "places",
                    xy(pt["lon"], pt["lat"]),
                    "",
                    {
                        "text": tags["name"],
                        "source": f"https://www.openstreetmap.org/{el['type']}/{el['id']}",
                    },
                )


def label(rows, polygons, stats):
    owners = np.array([row["_index"] for row in rows])
    street = np.array([normalized(row["street"]) for row in rows], object)
    by_feature = collections.defaultdict(list)
    for i, f in enumerate(owners):
        by_feature[f].append(i)
    tree = shp.STRtree(polygons)
    faces = shp.linestrings([[row["left"], row["right"]] for row in rows])
    data = list(records_for_labels())
    points = shp.points([t[1] for t in data])
    # A nearby address is kept as context only. Do not assign to a neighbouring
    # building when the parcel actually containing it has no visible frontage.
    query, blocks = tree.query(points, predicate="dwithin", distance=3)
    dist = shp.distance(points[query], polygons[blocks])
    best = np.full(len(points), np.inf)
    np.minimum.at(best, query, dist)
    pairs = [
        (q, r, d)
        for q, b, d in zip(query, blocks, dist, strict=True)
        if d <= best[q] + 0.001
        for r in by_feature.get(b, ())
    ]
    q, r, d = map(np.array, zip(*pairs))
    front = shp.distance(points[q], faces[r])
    street_names = np.array([t[2] for t in data], object)
    match = (street[r] == street_names[q]) & (street_names[q] != "")
    valid = ((d < 0.01) | match) & (front <= 26)
    cost = d * 4 + front - match * 8
    order = np.lexsort((r, cost, q))
    good = order[valid[order]]
    _, keep = np.unique(q[good], return_index=True)
    for j in good[keep]:
        field, _, _, meta = data[q[j]]
        rows[r[j]][field].append(
            dict(
                **meta,
                offset=round(float(d[j]), 2),
                frontDistance=round(float(front[j]), 2),
                match="inside" if d[j] < 0.01 else "nearby",
            )
        )
    for field in ("addresses", "places", "names"):
        for row in rows:
            row[field].sort(key=lambda item: item["frontDistance"])
        stats[field + "_fronts"] = sum(bool(row[field]) for row in rows)
        stats[field + "_inside"] = sum(
            any(i["match"] == "inside" for i in row[field]) for row in rows
        )


def run_central():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    start = time.monotonic()
    stats = collections.Counter()
    parts, roads = central(stats)
    roads.extend(osm_roads())
    print("loaded", dict(stats), flush=True)
    polygons = np.array([part.poly() for part in parts], object)
    rows = select(parts, roads, polygons, stats)
    print("selected", dict(stats), flush=True)
    label(rows, polygons, stats)
    write(OUTPUT / "inventory.jsonl", rows, stats, start, [CITY, FIT])
    return rows


def write(dest, rows, stats, start, sources):
    path = dest.with_suffix(".tmp")
    with path.open("w") as stream:
        for row in rows:
            row.pop("_index", None)
            stream.write(
                json.dumps(
                    row, ensure_ascii=False, separators=(",", ":"), allow_nan=False
                )
                + "\n"
            )
    if dest.exists() and digest(path) == digest(dest):
        path.unlink()
    else:
        path.replace(dest)
    summary = {
        "stats": stats,
        "seconds": time.monotonic() - start,
        "hashes": {
            p.name: digest(p)
            for p in [
                *sources,
                dest,
                C / "paris.csv.gz",
                LIFE / "roads5.gz",
                LIFE / "shops5.gz",
                REGIONS / "BuildingNames.tsv",
            ]
        },
        "sources": [
            "© OpenStreetMap contributors via OpenFreeMap and OpenMapTiles",
            "Base Adresse Nationale",
            "Overture Maps buildings",
        ],
    }
    if ARRONDISSEMENTS in sources:
        summary["sources"].append(
            "Ville de Paris / Arrondissements, ODbL: " + ARRONDISSEMENTS_URL
        )
    print(summary, flush=True)
    dest.with_suffix(".summary.json").write_text(
        json.dumps(summary, ensure_ascii=False, indent=2) + "\n"
    )


def districts():
    # Snapshot once, keep local copies of the official Paris boundary layer.
    if not ARRONDISSEMENTS.exists():
        response = requests.get(ARRONDISSEMENTS_URL, timeout=60)
        response.raise_for_status()
        raw = response.content
        if raw[:2] == b"\x1f\x8b":
            raw = gzip.decompress(raw)
        if len(json.loads(raw)["features"]) != 20:
            raise ValueError("Missing Paris districts")
        ARRONDISSEMENTS.write_bytes(raw)
    areas = [None] * 20
    for f in json.loads(ARRONDISSEMENTS.read_text())["features"]:
        areas[f["properties"]["c_ar"] - 1] = shp.geometry.shape(f["geometry"])
    if None in areas or not shp.is_valid(areas).all():
        raise ValueError("Invalid Paris districts")
    return areas


def world_features(scope):
    # Position is the absolute record offset, matching ParisWorld.Read.
    with WORLD.open("rb") as stream:
        magic, count = records(stream, "II")
        if magic != 0x57504D31:
            raise ValueError("Unknown world version")
        directory = [records(stream, "iiI") for _ in range(count)]
        for x, z, length in directory:
            start = stream.tell()
            origin = np.array([x, z]) * 512
            if not shp.intersects(scope, shp.box(*(origin - 512), *(origin + 1024))):
                stream.seek(length, 1)
                continue
            reader = io.BytesIO(stream.read(length))
            while reader.tell() < length:
                seed = start + reader.tell()
                typ, value, low, n, r, k = records(reader, "BHHHHI")
                pts = (
                    np.frombuffer(reader.read(4 * n), "<i2").reshape((-1, 2)) * 0.0625
                    + origin
                )
                rings = np.frombuffer(reader.read(2 * r), "<u2")
                reader.seek(2 * k, 1)
                if typ in [1, 2, 5] and (
                    shp.intersects_xy(scope, *pts[0])
                    or shp.intersects_xy(scope, pts[:, 0], pts[:, 1]).any()
                ):
                    yield typ, seed, value * 0.1, low * 0.1, pts, rings
            if reader.tell() != length:
                raise ValueError("Malformed ParisWorld chunk")


def municipal(rows, areas, stats):
    # Ignore synthetic cut faces where the two player layers meet.
    points = shp.points([row["location"] for row in rows])
    ix, arr = shp.STRtree(areas).query(points, predicate="intersects")
    lookup = dict(zip(ix, arr + 1))
    seen = collections.Counter()
    out = []
    for i, row in enumerate(rows):
        if i not in lookup:
            stats["outside_paris"] += 1
            continue
        a, b = row["left"], row["right"]
        if any(
            abs(a[j] - v) < 0.03 and abs(b[j] - v) < 0.03
            for j in (0, 1)
            for v in (-8, 8184)
        ):
            stats["cut_faces"] += 1
            continue
        row["arr"] = int(lookup[i])
        k = (row["building"], row["piece"])
        seen[k] += 1
        row["rank"] = seen[k]
        out.append(row)
    stats["municipal_parts"] = len(seen)
    stats["municipal_fronts"] = len(out)
    stats["municipal_buildings"] = len({row["building"] for row in out})
    stats["arrondissements"] = dict(
        sorted(collections.Counter(row["arr"] for row in out).items())
    )
    return out


def world_geometry(areas):
    # Retain a collar of roads and walls for line-of-sight testing. The
    # resulting frontage midpoints must fall inside Paris itself.
    scope = shp.transform(
        shp.union_all(areas), lambda a: np.asarray([xy(*p) for p in a])
    ).buffer(80)
    shp.prepare(scope)
    parts = []
    roads = []
    for typ, seed, h, b, pts, rings in world_features(scope):
        if typ == 1:
            parts.append(Part(seed, seed, 0, pts, rings, h, b, 0, "ParisWorld.bin"))
        elif len(pts) > 1:
            roads.append((pts, "", 0, "mapped_walk" if typ == 5 else "mapped_road"))
    return parts, roads


def run_world(areas):
    start = time.monotonic()
    stats = collections.Counter()
    parts, roads = world_geometry(areas)
    roads.extend(osm_roads())
    stats["world_with_buffer"] = len(parts)
    polygons = np.array([part.poly() for part in parts], object)
    stats["world_in_paris"] = int(
        shp.intersects_xy(
            shp.union_all(areas),
            *np.asarray(
                [ll(p) for p in shp.get_coordinates(shp.point_on_surface(polygons))]
            ).T,
        ).sum()
    )
    rows = municipal(select(parts, roads, polygons, stats), areas, stats)
    label(rows, polygons, stats)
    for row in rows:
        if not row["street"]:
            names = {a["street"] for a in row["addresses"] if a["match"] == "inside"}
            if len(names) == 1:
                row["street"] = next(iter(names))
                row["street_source"] = "BAN"
    write(
        OUTPUT / "inventory_world.jsonl", rows, stats, start, [WORLD, ARRONDISSEMENTS]
    )


def layer_geometry(areas):
    central_parts, _ = central(collections.Counter())
    world_parts, _ = world_geometry(areas)
    return {"inventory_paris": central_parts, "inventory_world": world_parts}


def load_obstacles():
    """All surveyed ground silhouettes for panoramic camera line-of-sight tests."""
    layers = layer_geometry(districts())
    return shp.STRtree(
        [
            p.poly()
            for parts in layers.values()
            for p in parts
            if p.height >= 2.5 and p.base < 2.5
        ]
    )


def verify(areas):
    """Check saved edge bindings against the current player data and district snapshot."""
    keys = set()
    bindings = set()
    counts = collections.defaultdict(collections.Counter)
    per_district = collections.defaultdict(collections.Counter)
    hashes = {}
    for name, parts in layer_geometry(areas).items():
        lookup = {(p.idx, p.piece): p for p in parts}
        municipal_file = OUTPUT / (name + ".jsonl")
        hashes[municipal_file.name] = digest(municipal_file)
        stats = counts[name]
        rank = collections.Counter()
        with municipal_file.open() as source:
            for text in source:
                item = json.loads(text)
                key = item["key"]
                shell = (item["building"], item["piece"])
                rank[shell] += 1
                p = lookup[shell]
                ring = int(p.rings[1]) if len(p.rings) > 1 else len(p.pts)
                edge = item["edge"]
                binding = (
                    p.seed,
                    len(p.pts),
                    round(p.pts[0, 0], 2),
                    round(p.pts[0, 1], 2),
                    edge,
                )
                if (
                    key in keys
                    or binding in bindings
                    or rank[shell] != item["rank"]
                    or edge < 0
                    or edge >= ring
                    or item["ring"] != ring
                    or item["seed"] != p.seed
                    or item["n"] != len(p.pts)
                    or item["start"] != p.pts[0].tolist()
                    or p.kind > 1
                    or p.protect
                    or p.base > 0.25
                    or p.height < 4.5
                ):
                    raise ValueError("Invalid or duplicate runtime binding " + key)
                keys.add(key)
                bindings.add(binding)
                l = p.pts[(edge + 1) % ring]
                r = p.pts[edge]
                c = (l + r) / 2
                w = np.linalg.norm(r - l)
                normal = (r - l)[::-1] * np.array([1, -1]) / w
                arr = item["arr"]
                if (
                    l.tolist() != item["left"]
                    or r.tolist() != item["right"]
                    or abs(w - item["width"]) > 1e-5
                    or np.linalg.norm(normal - item["normal"]) > 1e-5
                    or normal @ (item["road"] - c) < 2.49
                    or np.linalg.norm(xy(*item["location"]) - c) > 0.001
                    or not 1 <= arr <= 20
                    or not shp.intersects_xy(areas[arr - 1], *item["location"])
                ):
                    raise ValueError("Invalid real-world position " + key)
                stats["fronts"] += 1
                stats["primary"] += int(rank[shell] == 1)
                per_district[arr]["fronts"] += 1
                per_district[arr]["primary"] += int(rank[shell] == 1)
                for field in ("addresses", "names", "places"):
                    stats[field] += int(bool(item[field]))
                    stats[field + "_inside"] += int(
                        any(a["match"] == "inside" for a in item[field])
                    )
        stats["parts"] = len(rank)
        stats["building_records"] = len({b for b, p in rank})
    result = {
        "layers": counts,
        "districts": dict(sorted(per_district.items())),
        "unique_keys": len(keys),
        "unique_runtime_bindings": len(bindings),
        "inputs": hashes,
    }
    (OUTPUT / "inventory_verification.json").write_text(
        json.dumps(result, indent=2) + "\n"
    )
    print(json.dumps(result))


if __name__ == "__main__":
    options = argparse.ArgumentParser(description=__doc__)
    options.add_argument(
        "--layer", choices=["all", "central", "world", "municipal"], default="all"
    )
    options.add_argument("--verify", action="store_true")
    args = options.parse_args()
    layer = args.layer
    OUTPUT.mkdir(parents=True, exist_ok=True)
    areas = districts()
    if args.verify:
        verify(areas)
        raise SystemExit(0)
    if layer != "world":
        start = time.monotonic()
        stats = collections.Counter()
        if layer == "municipal":
            with (OUTPUT / "inventory.jsonl").open() as fh:
                rows = [json.loads(line) for line in fh]
        else:
            rows = run_central()
        rows = municipal(rows, areas, stats)
        write(
            OUTPUT / "inventory_paris.jsonl",
            rows,
            stats,
            start,
            [CITY, FIT, ARRONDISSEMENTS],
        )
    if layer in ("world", "all"):
        run_world(areas)
