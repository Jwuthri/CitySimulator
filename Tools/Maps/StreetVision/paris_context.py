"""Offline Paris campus types and street-edge boundaries, with no façade edits.

PYTHONPATH=Build/ParisImport/env/lib/python3.12/site-packages \
 Build/inputs/LiveAtlas/venv/bin/python Tools/Maps/StreetVision/paris_context.py

Requires pyosmium, shapely 2, pyproj and the StreetVision inventory environment.
Locations from OpenStreetMap contributors, ODbL, and IGN BD TOPO, Licence
Ouverte 2.0. Heights without tags are estimates. Keep gates clear for passage.
"""

import argparse
import collections
import io
import itertools
import json
import math
import re
import sqlite3
import struct
import time

import numpy as np
import shapely as shp
from draw import ROOT, xy
from paris_attributes import assign, project_ll, repair, targets
from paris_inventory import (
    CITY,
    OUTPUT,
    REGIONS,
    districts,
    geometry,
    records,
    world_features,
)
from pyproj import Transformer

OSM = ROOT / "Build/inputs/paris-utilities/idf.osm.pbf"
GPKG = OUTPUT / "attributes/B-75.gpkg"
HOSPITAL = {"Hôpital", "Etablissement hospitalier"}
SCHOOL = {"Enseignement primaire", "Collège", "Lycée", "Enseignement supérieur"}
BARRIERS = {"wall", "fence", "hedge", "gate"}
ENTRIES = {
    "gate",
    "lift_gate",
    "swing_gate",
    "kissing_gate",
    "entrance",
    "stile",
    "cycle_barrier",
}


def compact(item):
    return json.dumps(item, ensure_ascii=False, allow_nan=False, separators=(",", ":"))


def campuses():
    # Ignore POI pins and administrative addresses. Test only actual site polygons.
    geoms, attrs = [], []
    with sqlite3.connect(f"file:{GPKG}?mode=ro", uri=True) as db:
        for data, nature, name, ref in db.execute(
            """SELECT geometrie,nature,toponyme,cleabs FROM zone_d_activite_ou_d_interet
               WHERE etat_de_l_objet='En service' ORDER BY fid"""
        ):
            if nature not in HOSPITAL | SCHOOL or not data:
                continue
            start = 8 + (0, 32, 48, 48, 64)[(data[3] >> 1) & 7]
            poly = shp.from_wkb(data[start:])
            if poly.area < 100:
                continue
            geoms.append(poly)
            attrs.append(
                {
                    "usage": "medical" if nature in HOSPITAL else "education",
                    "campus": name,
                    "source": ref,
                }
            )
    to_ll = Transformer.from_crs(2154, 4326, always_xy=True)
    local = repair(
        shp.transform(
            np.array(geoms),
            lambda p: project_ll(np.stack(to_ll.transform(*p.T), axis=1)),
        )
    )
    return local, attrs


def context():
    polys, attrs = campuses()
    mapping, _ = assign(targets(), polys, attrs)
    counts = collections.Counter()
    target = OUTPUT / "context.jsonl"
    temp = target.with_suffix(".tmp")
    with (
        temp.open("w", encoding="utf-8") as out,
        (OUTPUT / "attributes.jsonl").open() as src,
    ):
        for line in src:
            existing = json.loads(line)
            key = existing["key"]
            if key not in mapping:
                continue
            campus, votes = mapping[key]
            if votes < 12:
                continue
            # A chapel, service building or home inside an estate keeps its
            # own typology. Never manufacture a campus name for a building.
            if existing.get("usage") not in (
                None,
                "commercial",
                "civic",
                campus["usage"],
            ):
                continue
            print(compact(dict(key=key, **campus, votes=votes)), file=out)
            counts[campus["usage"]] += 1
    if not counts:
        raise ValueError("No mapped campuses")
    temp.replace(target)
    print("Campus matches", dict(counts), flush=True)


def metres(value):
    m = re.fullmatch(r"([0-9]+(?:[,.][0-9]+)?)\s*(?:m|mètres?)?", value or "")
    return float(m[1].replace(",", ".")) if m else 0


def material(tags):
    raw = tags.get("material", tags.get("wall:material", tags.get("fence_type", "")))
    for kind, names in (
        ("stone", ("stone", "limestone", "sandstone", "granite", "natural_stone")),
        (
            "metal",
            (
                "iron",
                "metal",
                "bars",
                "steel",
                "chain_link",
                "wire",
                "wire_mesh",
                "wrought_iron",
                "railing",
            ),
        ),
        ("wood", ("wood", "wooden", "picket")),
        ("brick", ("brick", "bricks")),
        ("concrete", ("concrete",)),
    ):
        if raw in names:
            return kind
    return ""


def osm(scope):
    import osmium as o

    tags = [("barrier", v) for v in sorted(BARRIERS | ENTRIES)]
    tags += [("natural", "tree"), ("amenity", "hospital"), ("amenity", "school")]
    stream = (
        o.FileProcessor(OSM).with_locations().with_filter(o.filter.TagFilter(*tags))
    )
    ll = shp.union_all(districts()).bounds
    trees, ways, history = [], [], []
    gates = {}
    for obj in stream:
        if obj.is_node():
            if not obj.location.valid():
                continue
            lon, lat = obj.location.lon, obj.location.lat
        elif obj.is_way() and len(obj.nodes) > 1 and obj.nodes[0].location.valid():
            lon, lat = obj.nodes[0].lon, obj.nodes[0].lat
        else:
            continue
        if (
            not ll[0] - 0.01 <= lon <= ll[2] + 0.01
            or not ll[1] - 0.007 <= lat <= ll[3] + 0.007
        ):
            continue
        kind = obj.tags.get("barrier", "")
        if obj.is_node():
            if obj.tags.get("natural") == "tree":
                p = xy(lon, lat)
                height = metres(obj.tags.get("height"))
                genus = obj.tags.get("genus")
                trees.append(
                    (
                        *p,
                        height
                        if 2 <= height <= 30
                        else 10
                        if genus == "Platanus"
                        else 7.5,
                    )
                )
            if kind in ENTRIES:
                width = metres(obj.tags.get("width"))
                gates[obj.id] = width if 1.0 <= width <= 12 else 3.4
            continue
        if kind not in BARRIERS and not (
            obj.tags.get("heritage") or obj.tags.get("historic")
        ):
            continue
        if (
            obj.tags.get("indoor") == "yes"
            or obj.tags.get("bridge") == "yes"
            or obj.tags.get("layer", "0") != "0"
            or obj.tags.get("area") == "yes"
        ):
            continue
        if any(not p.location.valid() for p in obj.nodes):
            continue
        coords = [(p.lon, p.lat) for p in obj.nodes]
        if (
            (obj.tags.get("heritage") or obj.tags.get("historic"))
            and len(coords) >= 4
            and coords[0] == coords[-1]
        ):
            history.append(shp.Polygon(project_ll(np.array(coords))))
        if kind in BARRIERS:
            wall = metres(obj.tags.get("height"))
            ways.append(
                (kind, material(obj.tags), wall, coords, [n.ref for n in obj.nodes])
            )
    print("OSM bounding box", len(ways), "boundaries", len(trees), "trees", flush=True)
    # Explicit corridor openings are cut out of adjacent line segments, so a
    # gate post cannot accidentally close a mapped entrance or driveway.
    rows = []
    for kind, mat, h, coords, nodes in ways:
        points = project_ll(np.array(coords))
        for j, (a, b) in enumerate(itertools.pairwise(points)):
            length = math.dist(a, b)
            start = gates.get(nodes[j], 0) / 2 if kind != "gate" else 0
            end = gates.get(nodes[j + 1], 0) / 2 if kind != "gate" else 0
            if length - start - end < 0.35:
                continue
            u = (b - a) / length
            n = math.ceil((length - start - end) / 20)
            p = a + start * u
            for step in range(1, n + 1):
                q = a + (start + (length - start - end) * step / n) * u
                rows.append((*p, *q, kind, mat, h))
                p = q
    coords = np.array([r[:4] for r in rows]).reshape((-1, 2, 2))
    mid = coords.mean(axis=1)
    ok = shp.intersects_xy(scope, *mid.T)
    info = [r[4:] for r, take in zip(rows, ok, strict=True) if take]
    trees = np.array(trees)
    trees = trees[shp.intersects_xy(scope, *trees[:, :2].T)]
    return coords[ok], info, trees, repair(np.array(history, dtype=object))


def streets(scope):
    # Read the exact widths used by the renderer, including one-way streets.
    data = io.BytesIO(CITY.read_bytes())
    data.seek(36 + 2048**2 + 512**2 * 17)
    for _ in range(records(data, "i")[0]):
        data.seek(records(data, "iB")[1], 1)
    for _ in range(records(data, "i")[0]):
        kind, _, _, y, _, width, n, r, k = records(data, "Bii3fHHi")
        if kind in (2, 5) and y == 0 and n > 1:
            points, _ = geometry(data, n, r, k)
            yield kind, points, width
        else:
            data.seek(n * 8 + 2 * (r + k), 1)
    for kind, _, width, _, points, _ in world_features(scope):
        if kind in (2, 5) and len(points) > 1:
            yield kind, points, width


def roadside(scope, coords, trees):
    roads = list(streets(scope))
    roads = [r for r in roads if r[2] > 0]
    lines = np.array([shp.LineString(p) for _, p, _ in roads])
    driving = np.array([k == 2 for k, _, _ in roads])
    radius = np.array([w * 0.5 if k == 2 else 0.58 for k, _, w in roads])
    visible = shp.STRtree(lines[driving])
    mid = shp.points(coords.mean(axis=1))
    stems = shp.points(trees[:, :2])
    near = np.unique(visible.query(mid, predicate="dwithin", distance=16)[0])
    close = np.unique(visible.query(stems, predicate="dwithin", distance=13)[0])
    # Test the full segment against the roadway, not just its midpoint. Clip
    # crossing lines to clear moving traffic, walkways, and access paths.
    candidates = shp.linestrings(coords[near])
    hits, road = shp.STRtree(lines).query(
        candidates, predicate="dwithin", distance=radius.max() + 0.3
    )
    conflict = shp.distance(candidates[hits], lines[road]) < radius[road] + 0.18
    hits, road = hits[conflict], road[conflict]
    affected, ref = np.unique(road, return_inverse=True)
    cut = shp.buffer(lines[affected], radius[affected] + 0.22, quad_segs=8)
    for i in range(8):
        first, j = np.unique(hits, return_index=True)
        if not len(first):
            break
        candidates[first] = shp.difference(candidates[first], cut[ref[j]])
        remain = np.ones(len(hits), bool)
        remain[j] = False
        hits, ref = hits[remain], ref[remain]
    candidates[hits] = None
    hits, road = shp.STRtree(lines).query(
        stems[close], predicate="dwithin", distance=radius.max() + 0.5
    )
    conflict = shp.distance(stems[close[hits]], lines[road]) < radius[road] + 0.35
    keep = np.ones(len(close), bool)
    keep[hits[conflict]] = False
    pieces, source = shp.get_parts(candidates, return_index=True)
    take = (shp.get_type_id(pieces) == 1) & (shp.length(pieces) > 0.35)
    points = np.stack(
        [shp.get_coordinates(shp.get_point(pieces[take], i)) for i in (0, -1)], axis=1
    )
    return points, near[source[take]], trees[close[keep]]


def canopy():
    # The Paris LiveAtlas already streams these canopy crowns. Genus-tagged
    # OSM trees are excluded for Paris by street_extract.extras.
    with (REGIONS / "Live5.bin").open("rb") as source:
        if source.read(4) != b"ATL1":
            raise ValueError("Live atlas layout changed")
        source.seek(128 * 128 * 3, 1)
        count = struct.unpack("<i", source.read(4))[0]
        rows = np.frombuffer(source.read(count * 6), "<u2").reshape((-1, 3))
        return rows[:, :2].astype(float) - 8


def filtered_trees(trees, buildings, segments):
    stems = shp.points(trees[:, :2])
    keep = np.ones(len(trees), bool)
    for tree, clearance in (
        (buildings, 1.45),
        (shp.STRtree(shp.points(canopy())), 3.15),
        (shp.STRtree(segments), 0.65),
    ):
        hits, _ = tree.query(stems, predicate="dwithin", distance=clearance)
        keep[hits] = False
    trees = trees[keep]
    # Overlapping inventory entries and colocated duplicate OSM nodes.
    stems = stems[keep]
    a, b = shp.STRtree(stems).query(stems, predicate="dwithin", distance=2.35)
    drop = np.zeros(len(stems), bool)
    drop[b[b > a]] = True
    return [
        {"x": round(x, 2), "z": round(z, 2), "height": round(h, 1)}
        for x, z, h in trees[~drop]
    ]


def boundaries():
    from paris_inventory import load_obstacles

    scope = shp.transform(shp.union_all(districts()), project_ll)
    shp.prepare(scope)
    edges, info, trees, historic = osm(scope)
    edges, idx, trees = roadside(scope, edges, trees)
    buildings = load_obstacles()
    # Discard boundaries embedded in a building. Connecting endpoints may
    # coincide with a surveyed façade because both use the same wall nodes.
    mid = shp.points(edges.mean(axis=1))
    keep = np.ones(len(mid), bool)
    keep[buildings.query(mid, predicate="dwithin", distance=0.19)[0]] = False
    edge_lines = shp.linestrings(edges[keep])
    campus = np.zeros(len(mid), bool)
    campus[
        shp.STRtree(campuses()[0]).query(mid, predicate="dwithin", distance=1.5)[0]
    ] = True
    heritage = np.zeros(len(mid), bool)
    heritage[shp.STRtree(historic).query(mid, predicate="dwithin", distance=1.5)[0]] = (
        True
    )
    emitted = set()
    segments = []
    for j in np.flatnonzero(keep):
        a, b = edges[j]
        kind, mat, h = info[idx[j]]
        position = tuple(sorted((tuple(np.round(a, 2)), tuple(np.round(b, 2)))))
        if position in emitted:
            continue
        emitted.add(position)
        if not 0.35 <= h <= 7:
            h = {
                "wall": 3.1 if campus[j] or heritage[j] else 2.2,
                "gate": 2,
                "hedge": 1.45,
                "fence": 1.8,
            }[kind]
        segment = {
            "x": round(a[0], 2),
            "z": round(a[1], 2),
            "x2": round(b[0], 2),
            "z2": round(b[1], 2),
            "height": round(h, 2),
            "kind": kind,
            "material": mat,
        }
        if heritage[j]:
            segment["historic"] = True
        segments.append(segment)
    trees = filtered_trees(trees, buildings, edge_lines)
    target = OUTPUT / "ParisStreetBoundary.json"
    temp = target.with_suffix(".tmp")
    temp.write_text(compact({"segments": segments, "trees": trees}), encoding="utf-8")
    print(
        "Boundary",
        collections.Counter(s["kind"] for s in segments),
        "historic",
        sum(s.get("historic", False) for s in segments),
        len(trees),
        "trees",
        temp.stat().st_size,
        "bytes",
    )
    if not trees or not segments:
        raise ValueError("Empty boundary export")
    temp.replace(target)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--only", choices=["context", "boundaries"])
    args = parser.parse_args()
    start = time.monotonic()
    if not args.only or args.only == "context":
        context()
    if not args.only or args.only == "boundaries":
        boundaries()
    print("Elapsed seconds", round(time.monotonic() - start, 2))
